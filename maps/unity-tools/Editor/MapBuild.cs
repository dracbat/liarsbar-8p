// MapBuild: builds named maps into the files the mod loads (design 4.3).
//
//   -executeMethod LB8P.MapBuild.Build -maps <id,id|all> [-out <dir>] [-nobake] [-noverify] [-lz4]
//
// Per map, in order: validate the scene -> bake (lightmaps, probes, reflection probes) -> save LP_<id> ->
// validate again with the lightmaps -> build the bundles -> hash -> write the definition fragment.
// Then for the whole build: prove our shaders' variants are in lb8p_shared, and (unless -noverify) prove
// static batching by building an uncompressed copy and finding "Combined Mesh (root: MAP_<id>)" in it.
//
// Output (<out>, default Build/maps):
//   lb8p_map_<id>              the scene only (Unity puts scenes in scene-only bundles)
//   lb8p_map_<id>_assets       the map's materials, LP_<id>, one-shot clips and the chair prefabs, if the definition
//                              names any (loaded first, so the mod can re-point the materials to the game's HDRP/Lit
//                              and Unlit before the scene loads; the chairs' materials are in the same table)
//   lb8p_shared                our own shaders (Assets/LB8P/Shaders) + variant carrier materials
//   fragments/<id>.json        maps/defs/<id>.json + the computed fields (files, hash, materials, stats, zip)
//   fragments/_shared.json     lb8p_shared's file entry, and the variants of our own shaders it holds
//   build-report.txt, shader-variants.txt
//   ../<out name>-excluded/    lb8p_hdrp_excluded (HDRP's shaders: built so nothing ships them, never shipped)
// All bundles: LZMA (see Packing), StrictMode, type trees on, StandaloneWindows64, force rebuild.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LB8P
{
    public static class MapBuild
    {
        public const string SharedBundle = "lb8p_shared";
        public const string ExcludedBundle = "lb8p_hdrp_excluded";
        public static string SceneBundle(string id) => "lb8p_map_" + id;
        public static string AssetsBundle(string id) => "lb8p_map_" + id + "_assets";

        public static void Build() => Cli.Run("mapbuild", () =>
        {
            var ids = MapValidate.Ids(Cli.Arg("maps"));
            return BuildMaps(ids, Cli.Arg("out") ?? "Build/maps", !Cli.Flag("nobake"), !Cli.Flag("noverify"), Cli.Flag("lz4"));
        });

        /// <summary>
        /// How every shipped bundle is packed; the one place that says so. LZMA, the engine's default, because the maps have
        /// to fit a release zip of 200 MiB: over seven builds its bundles took 13 to 23 percent less of the zip than
        /// LZ4 ones, which the zip can hardly shrink further. The price: a bundle is unpacked whole into memory when it is
        /// opened, which the mod does ahead of time (src/LiarsBar8P/Maps/MapAhead.cs). -lz4 is for quick trials: it builds
        /// faster, the mod loads it just as well, and it must not ship (assemble-maps.ps1 says so).
        /// </summary>
        public static BuildAssetBundleOptions Packing(bool lz4) =>
            BuildAssetBundleOptions.StrictMode | BuildAssetBundleOptions.ForceRebuildAssetBundle |
            (lz4 ? BuildAssetBundleOptions.ChunkBasedCompression : BuildAssetBundleOptions.None);

        sealed class Item
        {
            public MapDef Def; public MapValidate.Result Val;
            public List<string> Assets = new List<string>();
            public List<Material> Mats = new List<Material>();
        }

        public static bool BuildMaps(List<string> ids, string outDir, bool bake, bool verify, bool lz4 = false)
        {
            var report = new StringBuilder();
            report.AppendLine($"map build {DateTime.UtcNow:u}, Unity {Application.unityVersion}, maps: {string.Join(",", ids)}");
            report.AppendLine(lz4 ? "packing: LZ4 (a trial: do not ship it)" : "packing: LZMA");
            var items = new List<Item>();
            bool ok = true;

            foreach (var id in ids)
            {
                var it = new Item { Def = MapDef.Load(id) };
                var def = it.Def;
                var scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
                var pre = MapValidate.Run(scene, def);
                MapValidate.Log(id + " (before bake)", pre);
                if (!pre.Ok) { report.AppendLine($"{id}: FAILED validation before the bake"); ok = false; continue; }

                if (bake && !Bake(scene, def)) { report.AppendLine($"{id}: the bake failed"); ok = false; continue; }
                it.Val = MapValidate.Run(scene, def, postBake: true);
                MapValidate.Log(id, it.Val);
                report.AppendLine($"{id}: validation {(it.Val.Ok ? "PASS" : "FAIL")}; {it.Val.Summary()}");
                foreach (var i in it.Val.Issues) report.AppendLine("  " + i);
                if (!it.Val.Ok) { ok = false; continue; }

                var root = scene.GetRootGameObjects().First(g => g.name == def.Root);
                // The map's own chairs (maps:chairs), the base and its variants: the validator passed them, so they are
                // there. Their materials join the map's, so maps.json's table re-points them with the scene's, and the
                // prefabs ride in the assets bundle.
                var chairs = MapChair.FindPrefabs(def);
                it.Mats = root.GetComponentsInChildren<Renderer>(true)
                    .Concat(chairs.SelectMany(c => c.GetComponentsInChildren<Renderer>(true)))
                    .SelectMany(r => r.sharedMaterials).Where(m => m).Distinct()
                    .OrderBy(m => m.name, StringComparer.Ordinal).ToList();
                it.Assets.AddRange(it.Mats.Select(AssetDatabase.GetAssetPath));
                it.Assets.AddRange(chairs.Select(AssetDatabase.GetAssetPath));
                string lp = ProbesPath(def);
                if (File.Exists(lp)) it.Assets.Add(lp);
                foreach (var clip in MapSound.ClipPaths(def)) it.Assets.Add(clip);   // one-shots, start music, match music
                it.Assets = it.Assets.Distinct().ToList();
                items.Add(it);
            }
            if (!ok) { File.WriteAllText(Report(outDir), report.ToString()); return false; }

            // Carriers for every map material that uses one of our shaders (all maps, not only these: lb8p_shared
            // is one file for every map).
            var allMats = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Maps" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.Substring("Assets/Maps/".Length).StartsWith("_") || items.Any(i => p.StartsWith(MapPaths.MapDir(i.Def.Id) + "/")))
                .Select(AssetDatabase.LoadAssetAtPath<Material>).ToList();
            var carriers = SharedShaders.MakeCarriers(allMats.Concat(items.SelectMany(i => i.Mats)));

            var builds = new List<AssetBundleBuild>();
            foreach (var it in items)
            {
                builds.Add(new AssetBundleBuild { assetBundleName = SceneBundle(it.Def.Id), assetNames = new[] { it.Def.Scene } });
                builds.Add(new AssetBundleBuild { assetBundleName = AssetsBundle(it.Def.Id), assetNames = it.Assets.ToArray() });
            }
            builds.Add(new AssetBundleBuild { assetBundleName = SharedBundle, assetNames = SharedShaders.ShaderPaths().Concat(carriers).ToArray() });
            builds.Add(ExcludedBuild());

            Directory.CreateDirectory(outDir);
            VariantLog.Start();
            var manifest = BuildPipeline.BuildAssetBundles(outDir, builds.ToArray(), Packing(lz4), BuildTarget.StandaloneWindows64);
            VariantLog.Stop();
            if (manifest == null) throw new Exception("BuildAssetBundles returned null");
            MoveExcluded(outDir);

            File.WriteAllLines(Path.Combine(outDir, "shader-variants.txt"), VariantLog.Lines.Distinct());
            bool variantsOk = VariantLog.Covers(carriers, out var why);
            report.AppendLine($"shared shaders: {SharedShaders.ShaderPaths().Count}, carriers {carriers.Count}, variants logged {VariantLog.Lines.Distinct().Count()}: " +
                              (variantsOk ? "every carrier's keyword set has a forward variant" : "MISSING " + why));
            ok &= variantsOk;

            Dictionary<string, int> combined = null;
            if (verify)
            {
                combined = VerifyBatching(builds.Where(b => b.assetBundleName != ExcludedBundle).ToArray(), items.Select(i => SceneBundle(i.Def.Id)).ToArray(),
                    items.ToDictionary(i => SceneBundle(i.Def.Id), i => i.Def.Root));
            }

            var shared = FileEntry(Path.Combine(outDir, SharedBundle));
            Directory.CreateDirectory(Path.Combine(outDir, "fragments"));
            // Which variants of our own shaders this lb8p_shared holds: the maps are built in several projects and share one
            // copy of it, and assemble-maps.ps1 takes the one that has them all.
            var sharedFrag = new JObj { ["shared"] = shared, ["variants"] = SharedShaders.Variants(carriers) };
            File.WriteAllText(Path.Combine(outDir, "fragments", "_shared.json"), Json.Write(sharedFrag));
            report.AppendLine($"{SharedBundle}: {shared["bytes"]} bytes, zip {shared["zipBytes"]} bytes");

            float allZip = 0f, allGuess = 0f, allBudget = 0f;
            foreach (var it in items)
            {
                var def = it.Def;
                var files = new List<object> { FileEntry(Path.Combine(outDir, AssetsBundle(def.Id))), FileEntry(Path.Combine(outDir, SceneBundle(def.Id))) };
                long zip = files.Cast<JObj>().Sum(f => (long)f.Num("zipBytes"));
                float zipMB = zip / 1048576f;
                var frag = Fragment(it, files, zipMB);
                File.WriteAllText(Path.Combine(outDir, "fragments", def.Id + ".json"), Json.Write(frag));
                int comb = combined != null && combined.TryGetValue(SceneBundle(def.Id), out var c) ? c : -1;
                report.AppendLine($"{def.Id}: hash {frag["hash"]}, bundles {files.Cast<JObj>().Sum(f => (long)f.Num("bytes"))} bytes, " +
                                  $"zip {zip} bytes ({zipMB:0.00} MB of the {def.Budget.ZipMB} MB budget), static batches {(comb < 0 ? "not checked" : comb.ToString())}");
                report.AppendLine($"  size: {string.Join(" + ", files.Cast<JObj>().Select(f => $"{f.Str("file")} {f.Num("zipBytes") / 1048576f:0.00}"))} = {zipMB:0.00} MB in the zip; the validator guessed {it.Val.EstimateZipMB:0.0}");
                if (zipMB > def.Budget.ZipMB) { report.AppendLine($"  ERROR SIZE: {zipMB:0.00} MB in the zip is over the {def.Budget.ZipMB} MB budget (budgets.zipMB in maps/defs/{def.Id}.json)"); ok = false; }
                allZip += zipMB; allGuess += it.Val.EstimateZipMB; allBudget += def.Budget.ZipMB;
                if (comb == 0 && it.Val.Issues.All(i => i.Code != "NOT_STATIC") && HasStatic(def))
                { report.AppendLine("  ERROR BATCHING: no 'Combined Mesh (root: ...)' in the scene bundle"); ok = false; }
            }
            report.AppendLine($"all maps of this build: {items.Count}, {allZip:0.00} MB in the zip (budgets {allBudget:0} MB, guessed {allGuess:0.0}), {SharedBundle} {shared.Num("zipBytes") / 1048576f:0.00} MB");
            report.AppendLine(ok ? "RESULT: OK" : "RESULT: FAILED");
            File.WriteAllText(Report(outDir), report.ToString());
            Debug.Log("[mapbuild] report:\n" + report);
            return ok;
        }

        static string Report(string outDir) { Directory.CreateDirectory(outDir); return Path.Combine(outDir, "build-report.txt"); }

        static bool HasStatic(MapDef def)
        {
            var scene = SceneManager.GetSceneByPath(def.Scene);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == def.Root);
            return root.GetComponentsInChildren<MeshRenderer>(true).Count(r => GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic)) >= 2;
        }

        static JObj Fragment(Item it, List<object> files, float zipMB)
        {
            var def = it.Def;
            var bar = BaseBar.Load(def.Base);
            var f = new JObj();
            foreach (var k in def.Raw.Order) if (k != "budgets") f[k] = def.Raw[k];
            f["files"] = files;
            f["hash"] = Fnv(def.Version + string.Concat(files.Cast<JObj>().Select(x => x.Str("sha256")))).ToString("x8");
            f["scene"] = def.Scene;
            f["root"] = def.Root;
            f["origin"] = new JObj
            {
                ["pos"] = new List<object> { (double)bar.TablePos.x, (double)bar.TablePos.y, (double)bar.TablePos.z },
                ["yaw"] = (double)bar.TableYaw, ["posTol"] = (double)bar.PosTol, ["yawTol"] = (double)bar.YawTol,
            };
            f["materials"] = it.Mats.Select(m => (object)new JObj
            {
                ["name"] = m.name,
                ["bundle"] = AssetsBundle(def.Id),
                ["shader"] = m.shader.name,
                ["keywords"] = m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList(),
                ["queue"] = m.renderQueue,
            }).ToList();
            var v = it.Val;
            f["stats"] = new JObj
            {
                ["trisLod0"] = v.Tris, ["renderers"] = v.Renderers, ["materials"] = v.Materials,
                ["textureMB"] = Math.Round(v.TextureBytes / 1048576.0, 2), ["lightmaps"] = v.Lightmaps,
                ["realtimeLights"] = v.RealtimeLights, ["shadowLights"] = v.ShadowLights,
                ["bundleMB"] = Math.Round(files.Cast<JObj>().Sum(x => x.Num("bytes")) / 1048576.0, 2),
                ["zipMB"] = Math.Round(zipMB, 2),
            };
            if (v.ChairTris > 0) ((JObj)f["stats"])["chairTris"] = v.ChairTris;
            return f;
        }

        // ------------------------------------------------------------------ bake
        public static string ProbesPath(MapDef def) => $"{MapPaths.MapDir(def.Id)}/LP_{def.Id}.asset";

        public static bool Bake(Scene scene, MapDef def)
        {
            var root = scene.GetRootGameObjects().First(g => g.name == def.Root);
            root.SetActive(true);   // the lightmapper ignores inactive objects; maps are saved active anyway
            if (Lightmapping.lightingSettings == null)
                Lightmapping.lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(MapPaths.TemplateLighting);
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
            var t0 = DateTime.UtcNow;
            if (!Lightmapping.Bake()) { Debug.LogError($"[mapbuild] {def.Id}: Lightmapping.Bake returned false"); return false; }
            foreach (var hp in root.GetComponentsInChildren<HDAdditionalReflectionData>(true))
                if (hp.mode == ProbeSettings.Mode.Baked && hp.bakedTexture == null) TryBakeProbe(hp);

            string lp = ProbesPath(def);
            AssetDatabase.DeleteAsset(lp);
            if (LightmapSettings.lightProbes != null && LightmapSettings.lightProbes.count > 0)
            {
                var probes = UnityEngine.Object.Instantiate(LightmapSettings.lightProbes);
                probes.name = "LP_" + def.Id;
                AssetDatabase.CreateAsset(probes, lp);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[mapbuild] {def.Id}: baked in {(DateTime.UtcNow - t0).TotalSeconds:0}s, lightmaps {LightmapSettings.lightmaps.Length}, " +
                      $"probes {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}");
            return true;
        }

        public static void TryBakeProbe(HDProbe probe)
        {
            try
            {
                var t = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(x => x.GetType("UnityEditor.Rendering.HighDefinition.HDBakedReflectionSystem") ?? x.GetType("UnityEngine.Rendering.HighDefinition.HDBakedReflectionSystem"))
                    .FirstOrDefault(x => x != null);
                var m = t?.GetMethod("BakeProbes", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) { Debug.LogWarning("[mapbuild] HDBakedReflectionSystem.BakeProbes not found"); return; }
                // HDRP bakes only with its pipeline alive; one render of a throwaway camera creates it.
                var cam = new GameObject("tmpcam").AddComponent<Camera>();
                var rt = new RenderTexture(64, 64, 24);
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cam.gameObject); rt.Release();
                m.Invoke(null, new object[] { new HDProbe[] { probe } });
                Debug.Log($"[mapbuild] reflection probe {probe.name}: {(probe.bakedTexture ? "baked" : "STILL NOT BAKED")}");
            }
            catch (Exception e) { Debug.LogWarning("[mapbuild] probe bake fallback failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ bundles
        /// <summary>HDRP's Lit and Unlit go to a bundle that is built and never shipped, so no shipped bundle carries
        /// them (route B: the mod re-points our materials to the game's own copies).</summary>
        public static AssetBundleBuild ExcludedBuild()
        {
            var lit = AssetDatabase.GetAssetPath(Shader.Find("HDRP/Lit"));
            var unlit = AssetDatabase.GetAssetPath(Shader.Find("HDRP/Unlit"));
            if (string.IsNullOrEmpty(lit) || string.IsNullOrEmpty(unlit)) throw new Exception("HDRP shader paths not found");
            return new AssetBundleBuild { assetBundleName = ExcludedBundle, assetNames = new[] { lit, unlit } };
        }

        public static void MoveExcluded(string outDir)
        {
            string full = Path.GetFullPath(outDir).TrimEnd('\\', '/');
            string ex = full + "-excluded";
            if (Directory.Exists(ex)) Directory.Delete(ex, true);
            Directory.CreateDirectory(ex);
            foreach (var f in new[] { ExcludedBundle, ExcludedBundle + ".manifest" })
                if (File.Exists(Path.Combine(full, f))) File.Move(Path.Combine(full, f), Path.Combine(ex, f));
        }

        /// <summary>Builds the same bundles uncompressed into a temporary folder and counts the static-batch meshes
        /// ("Combined Mesh (root: &lt;root&gt;)") in each scene bundle. The game can't tell (isPartOfStaticBatch reads
        /// True on everything), so this is the build-time witness; the in-game witness is the renderer's mesh name.</summary>
        public static Dictionary<string, int> VerifyBatching(AssetBundleBuild[] builds, string[] sceneBundles, Dictionary<string, string> roots)
        {
            string tmp = Path.Combine("Temp", "lb8p-batchcheck");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            var all = builds.Concat(new[] { ExcludedBuild() }).ToArray();
            var m = BuildPipeline.BuildAssetBundles(tmp, all,
                BuildAssetBundleOptions.UncompressedAssetBundle | BuildAssetBundleOptions.StrictMode | BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows64);
            var res = new Dictionary<string, int>();
            if (m == null) { Debug.LogError("[mapbuild] the batching check build failed"); return res; }
            foreach (var b in sceneBundles)
            {
                var bytes = File.ReadAllBytes(Path.Combine(tmp, b));
                var names = Names(bytes, "Combined Mesh (root: ");
                res[b] = names.Count;
                Debug.Log($"[mapbuild] batching check {b}: {names.Count} static-batch mesh(es): {string.Join(" | ", names.Distinct())}");
            }
            Directory.Delete(tmp, true);
            return res;
        }

        /// <summary>Every occurrence of prefix in the file, with the text after it up to ')'.</summary>
        static List<string> Names(byte[] hay, string prefix)
        {
            var needle = Encoding.UTF8.GetBytes(prefix);
            var res = new List<string>();
            for (int i = 0; i <= hay.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && hay[i + j] == needle[j]) j++;
                if (j < needle.Length) continue;
                int e = i + j;
                while (e < hay.Length && e - i < 200 && hay[e] != (byte)')') e++;
                res.Add(Encoding.UTF8.GetString(hay, i, Math.Min(e + 1, hay.Length) - i));
                i = e;
            }
            return res;
        }

        // ------------------------------------------------------------------ hashes and sizes
        /// <summary>file, bytes, sha256 and zipBytes (the file deflated at the release zip's level, i.e. what it
        /// adds to the zip; the zip's per-file header, ~100 bytes, is left out).</summary>
        public static JObj FileEntry(string path)
        {
            var data = File.ReadAllBytes(path);
            string sha;
            using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            long zip;
            using (var ms = new MemoryStream())
            {
                using (var d = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) d.Write(data, 0, data.Length);
                zip = ms.Length;
            }
            return new JObj { ["file"] = Path.GetFileName(path), ["bytes"] = (long)data.Length, ["sha256"] = sha, ["zipBytes"] = zip };
        }

        /// <summary>FNV-1a, 32 bits (design 1.3: over the def's version plus every file's SHA-256).</summary>
        public static uint Fnv(string s)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(s)) { h ^= b; h *= 16777619; }
            return h;
        }
    }
}
