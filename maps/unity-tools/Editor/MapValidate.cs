// MapValidate: checks a map scene against what the game can load and the map rules (design 1.6, 1.9-1.11, 4.3).
//
//   Run(scene, def)        -> issues; any Error fails the build.
//   Batchmode:  -executeMethod LB8P.MapValidate.Batch -maps <id,id|all>
//               -executeMethod LB8P.MapValidate.SelfTest   (the example map must pass; seeded faults must fail)
//
// Everything that moves is played through its whole loop (MapAnim): no clip may hold a channel at a value the object
// itself does not have (CLIP_PIN) or move something that is not there (CLIP_TARGET), and nothing may enter the players'
// ring round the table (MOTION_CLEAR). The static rules below only ever see the pose the scene was saved in.
//
// The opening shot (INTRO) is checked by MapIntro: the map's own LIAR'S BAR FULLY LOADED sign, the camera that waits in
// front of it, how the sign fills the picture, and that nothing is in the way of the camera's glide to the seats.
//
// Static meshes must store plain floats (VERTEX_FORMAT): the build merges them, and that merge reads nothing smaller, so
// packed normals look right in the editor and come out as zeros in the bundle.
//
// The map's own chair (the definition's "chair" entry, maps:chairs) is checked by MapChair: the entry as the mod reads
// it, the prefab, and the model against the seat (footprint, seat height, what stands in front, cost, parts, materials).
// The textures of every chair are checked and counted here with the room's own, each once.
//
// A dev map (id starting with "_") whose definition says "dev": { "placementWarnings": true } gets the
// clear-zone, corridor, table and floor rules as warnings, because test scenes such as the spike put probes
// inside the clear zone on purpose. Everything else stays an error, and the example map gets no relief.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LB8P
{
    public static class MapValidate
    {
        public enum Sev { Error, Warn }
        public sealed class Issue
        {
            public Sev Sev; public string Code, Where, What;
            public override string ToString() => $"{(Sev == Sev.Error ? "ERROR" : "warn ")} {Code,-16} {Where}: {What}";
        }

        public sealed class Result
        {
            public readonly List<Issue> Issues = new List<Issue>();
            public int Tris, Renderers, Materials, RealtimeLights, ShadowLights, PlayerLights, Textures, Lightmaps, ChairTris;
            public long TextureBytes, MeshBytes, AudioBytes, LightmapBytes;
            public float EstimateZipMB;
            public bool Ok => Issues.All(i => i.Sev != Sev.Error);
            public void Add(Sev s, string code, string where, string what) => Issues.Add(new Issue { Sev = s, Code = code, Where = where, What = what });
            public string Summary() =>
                $"tris {Tris}, renderers {Renderers}, materials {Materials}, textures {Textures} ({TextureBytes / 1048576f:0.0} MB), " +
                $"meshes {MeshBytes / 1048576f:0.0} MB, audio ~{AudioBytes / 1048576f:0.0} MB, lightmaps {Lightmaps} ({LightmapBytes / 1048576f:0.0} MB), " +
                $"realtime lights {RealtimeLights} (shadow {ShadowLights}), player lights {PlayerLights}, zip estimate {EstimateZipMB:0.0} MB" +
                (ChairTris > 0 ? $", chair {ChairTris} tris" : "");
        }

        /// <summary>Components the game can load from a bundle: Unity engine types and the HDRP and Core runtime
        /// types the game ships. No MonoBehaviour of ours (the game has no such script), no colliders (the map is
        /// visual only), no cameras, Terrain, TMP, Cinemachine or Mirror.</summary>
        static readonly HashSet<string> Allowed = new HashSet<string>
        {
            "UnityEngine.Transform", "UnityEngine.MeshFilter", "UnityEngine.MeshRenderer", "UnityEngine.SkinnedMeshRenderer",
            "UnityEngine.LODGroup", "UnityEngine.Light", "UnityEngine.ReflectionProbe", "UnityEngine.LightProbeGroup",
            "UnityEngine.AudioSource", "UnityEngine.AudioReverbZone", "UnityEngine.ParticleSystem",
            "UnityEngine.ParticleSystemRenderer", "UnityEngine.LineRenderer", "UnityEngine.TrailRenderer",
            "UnityEngine.Animator", "UnityEngine.Animation",
            "UnityEngine.Rendering.HighDefinition.HDAdditionalLightData",
            "UnityEngine.Rendering.HighDefinition.HDAdditionalReflectionData",
            "UnityEngine.Rendering.HighDefinition.LocalVolumetricFog",
            "UnityEngine.Rendering.Volume",
        };

        static readonly string[] GameShaders = { "HDRP/Lit", "HDRP/Unlit" };
        static readonly string[] BannedKeywordParts = { "_DETAIL_MAP", "_HEIGHTMAP", "_TESSELLATION", "_ANISOTROPYMAP", "_IRIDESCENCE", "_MAPPING_TRIPLANAR", "INSTANCING_ON" };

        public static Result Run(Scene scene, MapDef def, bool postBake = false)
        {
            var bar = BaseBar.Load(def.Base);
            var r = new Result();
            Sev zoneSev = def.RelaxPlacement ? Sev.Warn : Sev.Error;

            // ---- root and pose
            var roots = scene.GetRootGameObjects();
            var root = roots.FirstOrDefault(g => g.name == def.Root);
            // Hidden roots are HDRP's own bookkeeping (SceneIDMap for baked reflection probes); skip them.
            foreach (var g in roots.Where(g => g != root && !g.CompareTag("EditorOnly") && (g.hideFlags & (HideFlags.HideInHierarchy | HideFlags.DontSaveInBuild)) == 0))
                r.Add(Sev.Error, "EXTRA_ROOT", g.name, $"only {def.Root} (and EditorOnly objects) may be scene roots");
            if (!root) { r.Add(Sev.Error, "ROOT_MISSING", scene.path, $"no root named {def.Root}"); return r; }
            if (!root.activeSelf) r.Add(Sev.Error, "ROOT_INACTIVE", root.name, "the root must be saved ACTIVE, or Unity does not static-batch it");
            var rt = root.transform;
            float yaw = rt.eulerAngles.y, dyaw = Mathf.Abs(Mathf.DeltaAngle(yaw, bar.TableYaw));
            float dpos = Vector3.Distance(rt.position, bar.TablePos);
            if (dpos > bar.PosTol || dyaw > bar.YawTol || Mathf.Abs(rt.eulerAngles.x) > 0.01f || Mathf.Abs(rt.eulerAngles.z) > 0.01f)
                r.Add(Sev.Error, "ROOT_POSE", root.name, $"at {rt.position:F3} yaw {yaw:0.0}; the {bar.Name} table is at {bar.TablePos:F3} yaw {bar.TableYaw:0.0} (tolerance {bar.PosTol} m, {bar.YawTol} deg)");
            if ((rt.lossyScale - Vector3.one).sqrMagnitude > 1e-6f) r.Add(Sev.Error, "ROOT_SCALE", root.name, "the root must have scale 1");

            // ---- anchors
            var centre = rt.Find("Anchors/TableCentre");
            var top = rt.Find("Anchors/TableTop");
            if (!centre) r.Add(Sev.Error, "ANCHOR_MISSING", "Anchors/TableCentre", "missing");
            else if (centre.localPosition.sqrMagnitude > 1e-6f) r.Add(Sev.Error, "ANCHOR_MOVED", "Anchors/TableCentre", "must be at local (0,0,0)");
            if (!top) r.Add(Sev.Error, "ANCHOR_MISSING", "Anchors/TableTop", "missing");
            else if (Mathf.Abs(top.localPosition.y - bar.TopY) > 0.002f || new Vector2(top.localPosition.x, top.localPosition.z).sqrMagnitude > 1e-6f)
                r.Add(Sev.Error, "TABLETOP", "Anchors/TableTop", $"must be at local (0,{bar.TopY:0.000},0), is {top.localPosition:F3}");

            // ---- components (inactive included; EditorOnly subtrees are stripped from builds, so skipped)
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) { r.Add(Sev.Error, "MISSING_SCRIPT", "?", "a missing script"); continue; }
                if (IsEditorOnly(c.transform)) continue;
                string tn = c.GetType().FullName;
                if (!Allowed.Contains(tn))
                    r.Add(Sev.Error, "COMPONENT", PathOf(c.transform, rt), $"{tn} can't be in a map (allowed: Unity renderers, lights, probes, audio, particles, animators and HDRP's light, probe, fog and Volume types)");
            }
            foreach (var go in root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject))
                if (!IsEditorOnly(go.transform) && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0)
                    r.Add(Sev.Error, "MISSING_SCRIPT", PathOf(go.transform, rt), "a missing script");

            // ---- renderers, materials, shaders, textures, layers
            var renderers = root.GetComponentsInChildren<Renderer>(true).Where(x => !IsEditorOnly(x.transform)).ToList();
            r.Renderers = renderers.Count;
            var mats = new HashSet<Material>();
            var meshes = new HashSet<Mesh>();
            foreach (var rd in renderers)
            {
                string where = PathOf(rd.transform, rt);
                if (((bar.CullingMask >> rd.gameObject.layer) & 1) == 0)
                    r.Add(Sev.Error, "LAYER", where, $"layer {rd.gameObject.layer} is not in the game camera's culling mask {bar.CullingMask}; it would never draw");
                foreach (var m in rd.sharedMaterials)
                {
                    if (!m) { r.Add(Sev.Error, "MATERIAL_NULL", where, "an empty material slot"); continue; }
                    mats.Add(m);
                }
                Mesh mesh = rd is SkinnedMeshRenderer smr ? smr.sharedMesh
                    : rd is MeshRenderer && rd.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh)
                {
                    meshes.Add(mesh);
                    // LOD0 count: renderers in LOD1+ of a LODGroup are left out.
                    if (!InLowerLod(rd)) r.Tris += TriCount(mesh);
                }
            }
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
                if (((bar.VolumeLayerMask >> v.gameObject.layer) & 1) == 0)
                    r.Add(Sev.Error, "LAYER", PathOf(v.transform, rt), $"a Volume on layer {v.gameObject.layer} is outside the game camera's volume mask {bar.VolumeLayerMask}");

            r.Materials = mats.Count;
            var textures = new HashSet<Texture>();
            void Textures(Material m) { foreach (int id in m.GetTexturePropertyNameIDs()) { var t = m.GetTexture(id); if (t) textures.Add(t); } }
            foreach (var m in mats)
            {
                string where = AssetDatabase.GetAssetPath(m);
                if (string.IsNullOrEmpty(where)) where = m.name + " (not an asset)";
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m)))
                    r.Add(Sev.Error, "MATERIAL_ASSET", where, "materials must be asset files, so the mod can re-point them before the scene loads");
                var sh = m.shader;
                string sn = sh ? sh.name : "(none)";
                bool game = GameShaders.Contains(sn);
                bool shared = sh && AssetDatabase.GetAssetPath(sh).StartsWith(MapPaths.SharedShadersDir + "/", StringComparison.Ordinal) && sn.StartsWith("LB8P/");
                if (!game && !shared)
                    r.Add(Sev.Error, "SHADER", where, $"shader '{sn}' is not one the game has (HDRP/Lit, HDRP/Unlit) nor one of ours in lb8p_shared ({MapPaths.SharedShadersDir}/LB8P/*)");
                else if (shared && ShaderUtil.ShaderHasError(sh))
                    r.Add(Sev.Error, "SHADER", where, $"our shader '{sn}' does not compile, so lb8p_shared would hold a broken one (Unity's log says why)");
                if (m.enableInstancing) r.Add(Sev.Error, "INSTANCING", where, "GPU instancing is on; the game's Lit has no INSTANCING_ON variant");
                var kws = m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                foreach (var k in kws)
                    if (BannedKeywordParts.Any(b => k.Contains(b)))
                        r.Add(Sev.Error, "KEYWORD", where, $"{k}: detail, height, tessellation, anisotropy, iridescence, triplanar and instancing are not allowed");
                if (game && bar.KeywordSets.TryGetValue(sn, out var sets))
                {
                    string set = string.Join(",", kws);
                    if (!sets.Contains(set))
                        r.Add(Sev.Error, "KEYWORD_SET", where, $"{sn} keyword set [{set}] is not one the game's materials use, so the variant may be missing (route B); pick maps that match a game set");
                }
                Textures(m);
            }
            // The chairs' textures ship with the map too. Their materials are MapChair's business and not in the room's count.
            foreach (var rd in MapChair.FindPrefabs(def).SelectMany(p => p.GetComponentsInChildren<Renderer>(true)))
                foreach (var m in rd.sharedMaterials) if (m) Textures(m);

            int ti = 0;
            foreach (var t in textures)
            {
                ti++;
                string p = AssetDatabase.GetAssetPath(t);
                bool hero = AssetDatabase.GetLabels(t).Contains("hero");
                int max = Mathf.Max(t.width, t.height);
                int cap = hero ? def.Budget.TextureHeroMax : def.Budget.TextureMax;
                if (max > cap) r.Add(Sev.Error, "TEXTURE_SIZE", p, $"{t.width}x{t.height} is over {cap}{(hero ? "" : " (2048 needs the 'hero' label)")}");
                if (t is Texture2D t2)
                {
                    if (!GraphicsFormatUtility_IsCompressed(t2.format)) r.Add(Sev.Warn, "TEXTURE_FORMAT", p, $"{t2.format} is not block-compressed");
                    if (t2.mipmapCount <= 1 && max > 64) r.Add(Sev.Warn, "TEXTURE_MIPS", p, "no mipmaps");
                }
                r.TextureBytes += StorageBytes(t);
            }
            r.Textures = ti;
            foreach (var mesh in meshes)
            {
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh))) r.Add(Sev.Error, "MESH_ASSET", mesh.name, "meshes must be assets (scene-only meshes are lost)");
                r.MeshBytes += (long)mesh.vertexCount * VertexStride(mesh) + (long)IndexCount(mesh) * (mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2);
            }
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true))
                if (a.clip) r.AudioBytes += (long)(a.clip.length * 16000);   // Vorbis q50 ~128 kbit/s: a rough estimate

            // ---- lights (the players' rig under Lights/Players is counted and checked on its own, in MapLook)
            foreach (var l in root.GetComponentsInChildren<Light>(true).Where(l => !IsEditorOnly(l.transform)))
            {
                if (l.lightmapBakeType == LightmapBakeType.Baked) continue;
                if (MapLook.IsPlayerLight(l.transform, rt)) { r.PlayerLights++; continue; }
                r.RealtimeLights++;
                if (l.shadows != LightShadows.None) r.ShadowLights++;
            }
            if (r.RealtimeLights > def.Budget.RealtimeLights) r.Add(Sev.Error, "LIGHTS", root.name, $"{r.RealtimeLights} realtime or mixed lights (max {def.Budget.RealtimeLights})");
            if (r.ShadowLights > def.Budget.ShadowLights) r.Add(Sev.Error, "SHADOW_LIGHTS", root.name, $"{r.ShadowLights} shadow-casting lights (max {def.Budget.ShadowLights})");
            if (root.GetComponentsInChildren<Light>(true).Any(l => l.type == LightType.Directional && l.lightmapBakeType != LightmapBakeType.Baked && !MapLook.IsPlayerLight(l.transform, rt)))
                r.Add(Sev.Warn, "DIRECTIONAL", root.name, "a realtime directional map light also lights the players everywhere; check it in game");

            // ---- the look every map shares: exposure owned, light layers, the players' rig, directional lightmaps
            foreach (var (err, code, where, what) in MapLook.Check(rt, postBake))
                r.Add(err ? Sev.Error : Sev.Warn, code, where, what);

            // ---- placement: floor, table, clear zone, corridors
            var moved = MovedCameras(def, bar, rt, r);
            var inv = rt.worldToLocalMatrix;
            bool floor = false;
            foreach (var rd in renderers)
            {
                if (rd is ParticleSystemRenderer) continue;   // bounds move at run time; checked in game
                var b = LocalBounds(rd, inv);
                string where = PathOf(rd.transform, rt);
                if (Mathf.Abs(b.max.y) <= 0.01f && b.min.x < 0 && b.max.x > 0 && b.min.z < 0 && b.max.z > 0) floor = true;
                if (b.max.y <= 0.02f) continue;                // floor-level: rugs, the floor itself
                bool inTable = Under(rd.transform, rt, "Table");
                bool dressing = rd.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "TableDressing");
                float rxz = MaxRadius(b);
                if (inTable)
                {
                    if (rxz > def.TableRadius + 0.005f) r.Add(zoneSev, "TABLE_SIZE", where, $"reaches r {rxz:0.000} m, over the table radius {def.TableRadius}");
                    if (b.max.y > def.TableTop + 0.015f) r.Add(zoneSev, "TABLE_HEIGHT", where, $"top at {b.max.y:0.000}; nothing in Table may rise above {def.TableTop + 0.015f:0.000}");
                    continue;
                }
                if (dressing)
                {
                    float minR = MinRadius(b);
                    if (rxz > bar.DressRMax || minR < bar.DressRMin - 0.05f || b.max.y > def.TableTop + bar.DressMaxAboveTop || !(Under(rd.transform, rt, "Tier_MediumUp") || Under(rd.transform, rt, "Static")))
                        r.Add(zoneSev, "DRESSING", where, $"table dressing must sit in r {bar.DressRMin}-{bar.DressRMax}, at most {bar.DressMaxAboveTop} m above the top, inside Tier_MediumUp/TableDressing (or Static/TableDressing, when its light and shadow are baked: then it stays on at every quality)");
                    continue;
                }
                float near = MinRadius(b);
                if (near < def.ClearRadius && b.min.y < def.ClearHeight)
                    r.Add(zoneSev, "CLEAR_ZONE", where, $"inside the clear zone (r {near:0.00} m < {def.ClearRadius}, from y {b.min.y:0.00} m < {def.ClearHeight})");
                else if (near < def.ClearRadius && b.min.y < bar.HangMinY)
                    r.Add(zoneSev, "HANG_LOW", where, $"hangs over the table at y {b.min.y:0.00}; the bottom must be at {bar.HangMinY} m or higher");
                else if (near < def.ClearRadius && rd.shadowCastingMode != ShadowCastingMode.Off && b.min.y < 4.5f)
                    r.Add(Sev.Warn, "HANG_SHADOW", where, "hangs over the table and casts shadows");
                foreach (var cam in bar.Cameras.Where(c => c.Corridor))
                {
                    if (moved.Contains(cam.Name) || (cam.Kind == "waiting" && def.WaitingAnchor != null)) continue;
                    if (SightBlocked(b, cam.Local, bar, def))
                        r.Add(zoneSev, "CORRIDOR", where, $"blocks the {cam.Name} sight line to the table (supply an anchor in cameras{{}} or move it)");
                }
            }
            if (!floor) r.Add(zoneSev, "FLOOR", root.name, "no renderer has its top at local y 0 under the table centre");
            if (def.WaitingAnchor != null && !rt.Find(def.WaitingAnchor)) r.Add(Sev.Error, "ANCHOR_MISSING", def.WaitingAnchor, "cameras.waiting names an anchor that is missing");
            if (def.WaitingAnchor == null)
                r.Add(Sev.Warn, "WAITING", rt.Find(MapLook.WaitingAnchor) ? MapLook.WaitingAnchor : root.name,
                    "cameras.waiting is null, so the game's WaitingCamera keeps its own pose, which faces the bar's sign wall (+X), away from the table: " +
                    $"name {MapLook.WaitingAnchor} in the definition, or dress that wall");

            foreach (var g in new[] { "Static", "Table", "Dynamic", "Tier_MediumUp", "Tier_HighOnly", "Lights", "Probes", "Volumes", "Anchors" })
                if (!rt.Find(g)) r.Add(Sev.Warn, "GROUP", g, "a template group is missing");
            // The mod switches the tier groups itself, so what is saved switched off is unchecked here and still shows in the game.
            var tiers = def.Raw.Obj("tiers");
            var tierNames = new[] { tiers?.Str("medium") ?? "Tier_MediumUp", tiers?.Str("high") ?? "Tier_HighOnly" };
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (!t.gameObject.activeSelf && tierNames.Contains(t.name) && !IsEditorOnly(t))
                    r.Add(Sev.Error, "TIER_INACTIVE", PathOf(t, rt), "a quality tier's group must be saved ACTIVE: the mod switches it on and off itself, and what is off here is neither checked nor static-batched");
            foreach (var rd in renderers.Where(x => Under(x.transform, rt, "Static")))
                if (!GameObjectUtility.AreStaticEditorFlagsSet(rd.gameObject, StaticEditorFlags.BatchingStatic))
                    r.Add(Sev.Warn, "NOT_STATIC", PathOf(rd.transform, rt), "under Static but not Batching Static");
            // The build merges the static meshes, and that merge only reads plain floats: normals, tangents and lightmap places
            // stored any smaller come out as zeros or noise in the bundle, while the editor still looks right. Packing by hand wins
            // nothing either: the build halves these itself after the merge.
            var packed = root.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh && !IsEditorOnly(f.transform) && GameObjectUtility.AreStaticEditorFlagsSet(f.gameObject, StaticEditorFlags.BatchingStatic))
                .Select(f => (f, small: Array.FindIndex(FloatOnly, a => f.sharedMesh.HasVertexAttribute(a) && f.sharedMesh.GetVertexAttributeFormat(a) != VertexAttributeFormat.Float32)))
                .Where(x => x.small >= 0).ToList();
            if (packed.Count > 0)
                r.Add(Sev.Error, "VERTEX_FORMAT", PathOf(packed[0].f.transform, rt),
                    $"{packed.Count} static mesh(es) store packed vertices (this one: {FloatOnly[packed[0].small]} as {packed[0].f.sharedMesh.GetVertexAttributeFormat(FloatOnly[packed[0].small])}); " +
                    "the build's merge turns those into zeros, so the room is lit wrongly in the game: store Float32 in every static mesh");
            if (root.GetComponentsInChildren<Volume>(true).All(v => !v.isGlobal || v.priority <= 0))
                r.Add(Sev.Warn, "VOLUME", root.name, "no global Volume above priority 0: the bar's look stays");

            // ---- what moves: every clip, played through on a hidden copy of its object
            foreach (var (owner, clip) in MapAnim.Clips(rt))
            {
                string where = PathOf(owner.transform, rt);
                foreach (var pin in MapAnim.Pins(owner, clip))
                    r.Add(Sev.Error, "CLIP_PIN", where, $"{clip.name}: {pin}, so the object jumps there when the clip plays; build clips with MapAnim.Make, which fills the channels a clip leaves unset");
                foreach (var lost in MapAnim.Lost(owner, clip))
                    r.Add(Sev.Error, "CLIP_TARGET", where, $"{clip.name}: moves '{lost}', which is not under this object, so nothing moves in the game; give the child its old name back, or build the clip again");
                var path = MapAnim.Follow(owner, clip, rt, MapAnim.Samples(clip), bar.BodyTop);
                if (path.NearLow < bar.BodyRing)
                    r.Add(zoneSev, "MOTION_CLEAR", where, $"{clip.name}: at {path.NearLowTime:0.0} s it is {path.NearLow:0.00} m from the table's axis at {path.NearLowAt:F2}; nothing that moves may come within {bar.BodyRing} m below {bar.BodyTop} m");
                else if (!path.Meshes && MapAnim.MovesSkinned(owner, clip))
                    r.Add(zoneSev, "MOTION_CLEAR", where, $"{clip.name}: moves a skinned mesh, whose way cannot be measured: put a still copy of it (MeshFilter and MeshRenderer) under what moves, tagged EditorOnly");
            }

            // ---- the opening shot: the map's own sign, the waiting camera and its glide to the seats
            MapIntro.Check(rt, def, renderers, r);

            // ---- lightmaps (after the bake)
            if (postBake)
            {
                var lms = LightmapSettings.lightmaps;
                r.Lightmaps = lms.Length;
                foreach (var lm in lms)
                {
                    foreach (var tx in new[] { lm.lightmapColor, lm.lightmapDir })
                    {
                        if (!tx) continue;
                        r.LightmapBytes += StorageBytes(tx);
                        if (Mathf.Max(tx.width, tx.height) > def.Budget.LightmapSize)
                            r.Add(Sev.Error, "LIGHTMAP_SIZE", tx.name, $"{tx.width}x{tx.height} over {def.Budget.LightmapSize}");
                    }
                }
                if (lms.Length > def.Budget.Lightmaps) r.Add(Sev.Error, "LIGHTMAPS", root.name, $"{lms.Length} lightmaps (max {def.Budget.Lightmaps})");
            }

            // ---- the chair (maps:chairs): the prefab the mod shows at the seats in place of the game's chair, and its variants
            MapChair.Validate(def, bar, r);

            // ---- the map's own start and match music
            MapSound.Validate(def, root, r);

            // ---- budgets
            if (r.Tris > def.Budget.TrisLod0) r.Add(Sev.Error, "TRIS", root.name, $"{r.Tris} LOD0 triangles (max {def.Budget.TrisLod0})");
            if (r.Renderers > def.Budget.Renderers) r.Add(Sev.Error, "RENDERERS", root.name, $"{r.Renderers} renderers (max {def.Budget.Renderers})");
            if (r.Materials > def.Budget.Materials) r.Add(Sev.Error, "MATERIALS", root.name, $"{r.Materials} materials (max {def.Budget.Materials})");
            if (r.TextureBytes / 1048576f > def.Budget.TextureGpuMB) r.Add(Sev.Error, "TEXTURE_MB", root.name, $"{r.TextureBytes / 1048576f:0.0} MB of textures (max {def.Budget.TextureGpuMB})");
            r.EstimateZipMB = EstimateZip(r.TextureBytes, r.MeshBytes, r.LightmapBytes, r.AudioBytes) / 1048576f;
            CheckSize(r, root.name, def.Budget.ZipMB);
            return r;
        }

        /// <summary>The bar's cameras that cameras.spectators moves, found as the mod finds them (MapCameras.Apply): first the
        /// markers that name a camera, then each of the others takes the nearest far camera that is left.</summary>
        static HashSet<string> MovedCameras(MapDef def, BaseBar bar, Transform root, Result r)
        {
            var moved = new HashSet<string>();
            var free = bar.FarCameras.ToList();
            foreach (var kv in def.CameraAnchors)
            {
                if (!root.Find(kv.Value)) { r.Add(Sev.Error, "ANCHOR_MISSING", kv.Value, "a cameras.spectators anchor is missing"); continue; }
                if (free.RemoveAll(c => c.Name == kv.Key) == 0)
                    r.Add(Sev.Error, "CAMERA_NAME", kv.Value, $"cameras.spectators names '{kv.Key}', which is not a camera a map can move; those are: {string.Join(", ", bar.FarCameras.Select(c => c.Name))}");
                else moved.Add(kv.Key);
            }
            foreach (var a in def.NearestAnchors)
            {
                var t = root.Find(a);
                if (!t) { r.Add(Sev.Error, "ANCHOR_MISSING", a, "a cameras.spectators anchor is missing"); continue; }
                var at = root.InverseTransformPoint(t.position);
                var cam = free.OrderBy(c => Vector3.Distance(c.Local, at)).FirstOrDefault();
                if (cam == null) { r.Add(Sev.Error, "CAMERA_NAME", a, "cameras.spectators has more markers than the bar has far cameras"); continue; }
                free.Remove(cam);
                moved.Add(cam.Name);
            }
            return moved;
        }

        /// <summary>
        /// What a room adds to the release zip, guessed before it is built (LZMA bundles, MapBuild.Packing). The shares are
        /// fitted to the real sizes of 14 builds of the eight finished rooms: the 12 of rooms over 10 MB came out within
        /// GuessOff of the guess, on both sides. A small, plain room (the Crafting Lodge, 2 and 5.6 MB) is guessed much too
        /// high. How well pictures and meshes pack differs that much from room to room, so nothing before the build is
        /// closer; not counted are the chairs' meshes and the copies the build makes of a static mesh used more than once.
        /// </summary>
        public static float EstimateZip(long textures, long meshes, long lightmaps, long audio) =>
            textures * 0.4f + meshes * 0.38f + lightmaps * 0.6f + audio;

        /// <summary>How far the real size of a full room may be from the guess, either way (1.16 at most over the fitted ones).</summary>
        const float GuessOff = 1.2f;

        /// <summary>Only a warning when the room may come out over the budget, because the build measures the real size and fails
        /// on that; an error when it cannot fit even if the guess is as far over as it has ever been.</summary>
        static void CheckSize(Result r, string where, float budget)
        {
            if (r.EstimateZipMB * GuessOff <= budget) return;
            bool hopeless = r.EstimateZipMB > budget * GuessOff;
            r.Add(hopeless ? Sev.Error : Sev.Warn, "SIZE", where, $"estimated {r.EstimateZipMB / GuessOff:0} to {r.EstimateZipMB * GuessOff:0} MB in the zip, " +
                (hopeless ? $"over the {budget} MB per-map budget" : $"and the per-map budget is {budget} MB; the build measures the real size"));
        }

        // ------------------------------------------------------------------ geometry helpers
        static Bounds LocalBounds(Renderer rd, Matrix4x4 inv)
        {
            var b = rd.bounds;
            var lb = new Bounds(inv.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                lb.Encapsulate(inv.MultiplyPoint3x4(c));
            }
            return lb;
        }
        static float MinRadius(Bounds b)
        {
            float x = Mathf.Max(0, Mathf.Max(b.min.x, -b.max.x)), z = Mathf.Max(0, Mathf.Max(b.min.z, -b.max.z));
            return Mathf.Sqrt(x * x + z * z);
        }
        static float MaxRadius(Bounds b)
        {
            float x = Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)), z = Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z));
            // The AABB of a disc of radius R reaches R*sqrt2 at its corners; use the larger axis extent instead.
            return Mathf.Max(x, z);
        }

        /// <summary>The camera's line of sight to the table top, inflated by the corridor half-width, outside the
        /// clear zone (inside it the clear zone already rules).</summary>
        static bool SightBlocked(Bounds b, Vector3 cam, BaseBar bar, MapDef def)
        {
            var target = new Vector3(0, def.TableTop, 0);
            var e = new Bounds(b.center, b.size + Vector3.one * (bar.CorridorHalfWidth * 2));
            const int steps = 64;
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(cam, target, i / (float)steps);
                if (new Vector2(p.x, p.z).magnitude < def.ClearRadius) break;
                if (e.Contains(p)) return true;
            }
            return false;
        }

        /// <summary>What the build's merge of static meshes reads only as plain floats.</summary>
        static readonly VertexAttribute[] FloatOnly = { VertexAttribute.Normal, VertexAttribute.Tangent, VertexAttribute.TexCoord0, VertexAttribute.TexCoord1 };

        static bool Under(Transform t, Transform root, string group)
        {
            for (var p = t; p && p != root; p = p.parent) if (p.parent == root && p.name == group) return true;
            return false;
        }
        static bool IsEditorOnly(Transform t)
        {
            for (var p = t; p; p = p.parent) if (p.CompareTag("EditorOnly")) return true;
            return false;
        }
        static bool InLowerLod(Renderer rd)
        {
            var g = rd.GetComponentInParent<LODGroup>(true);
            if (!g) return false;
            var lods = g.GetLODs();
            for (int i = 1; i < lods.Length; i++) if (lods[i].renderers.Contains(rd) && !lods[0].renderers.Contains(rd)) return true;
            return false;
        }
        public static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var p = t; p && p != root; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return parts.Count == 0 ? root.name : string.Join("/", parts);
        }
        static int TriCount(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }
        static long IndexCount(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return n; }
        static int VertexStride(Mesh m) { int s = 0; for (int i = 0; i < m.vertexBufferCount; i++) s += m.GetVertexBufferStride(i); return s; }

        static bool GraphicsFormatUtility_IsCompressed(TextureFormat f) =>
            UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetGraphicsFormat(f, false));

        static MethodInfo storageSize;
        /// <summary>The texture's on-disk (GPU) size: UnityEditor.TextureUtil.GetStorageMemorySizeLong, or w*h*bpp*4/3.</summary>
        public static long StorageBytes(Texture t)
        {
            try
            {
                storageSize ??= typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil")?.GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (storageSize != null) return (long)storageSize.Invoke(null, new object[] { t });
            }
            catch { }
            return (long)(t.width * t.height * 4 * 1.33f);
        }

        // ------------------------------------------------------------------ batchmode
        public static void Batch() => Cli.Run("validate", () =>
        {
            var ids = Ids(Cli.Arg("maps"));
            bool all = true;
            foreach (var id in ids)
            {
                var def = MapDef.Load(id);
                var scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
                var res = Run(scene, def, postBake: true);
                Log(id, res);
                all &= res.Ok;
            }
            return all;
        });

        /// <summary>The maps -maps names. Never none: a run that looked at nothing must not end with OK.</summary>
        public static List<string> Ids(string arg)
        {
            var ids = string.IsNullOrEmpty(arg) || arg == "all" ? MapDef.AllIds().Where(i => !i.StartsWith("_")).ToList()
                : arg.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (ids.Count == 0) throw new Exception($"no maps to work on (-maps <id,id|all>; the definitions are read from {MapPaths.DefsDir})");
            return ids;
        }

        public static void Log(string id, Result res)
        {
            foreach (var i in res.Issues) (i.Sev == Sev.Error ? (Action<object>)Debug.LogError : Debug.LogWarning)($"[validate] {id}: {i}");
            Debug.Log($"[validate] {id}: {(res.Ok ? "PASS" : "FAIL")} ({res.Issues.Count(i => i.Sev == Sev.Error)} errors, {res.Issues.Count(i => i.Sev == Sev.Warn)} warnings); {res.Summary()}");
        }

        /// <summary>The example map must pass; each seeded fault, applied to a fresh copy of it, must fail with
        /// its own code. Nothing is saved.</summary>
        public static void SelfTest() => Cli.Run("selftest", () =>
        {
            string id = Cli.Arg("map") ?? "_example";
            var def = MapDef.Load(id);
            var faults = new List<(string code, Action<GameObject> seed)>
            {
                ("COMPONENT", root => root.transform.Find("Static").gameObject.AddComponent<BoxCollider>()),
                ("CLEAR_ZONE", root => Cube(root, "Static/Seeded_Crate", new Vector3(1.6f, 0.4f, 0.2f), Vector3.one * 0.6f, FirstMat(root))),
                ("CORRIDOR", root =>
                {
                    var w = BaseBar.Load(def.Base).Cameras.First(c => c.Kind == "waiting").Local;
                    Cube(root, "Static/Seeded_Screen", new Vector3(w.x * 0.6f, 1.9f, w.z * 0.6f), new Vector3(0.4f, 1.2f, 2f), FirstMat(root));
                }),
                ("CAMERA_NAME", root => def.CameraAnchors["SpecCams/SpecCam"] = "Anchors/TableTop"),   // a seat's own camera: the mod never moves it
                ("ANCHOR_MISSING", root => def.NearestAnchors.Add("Anchors/Cam_NoSuch")),
                ("ROOT_POSE", root => root.transform.rotation = Quaternion.Euler(0, 180, 0)),
                ("ROOT_INACTIVE", root => root.SetActive(false)),
                ("TIER_INACTIVE", root => root.transform.Find("Tier_HighOnly").gameObject.SetActive(false)),
                ("SHADER", root => Cube(root, "Dynamic/Seeded_Legacy", new Vector3(0, 1, 8), Vector3.one, new Material(Shader.Find("Unlit/Color")) { name = "Seeded" })),
                ("INSTANCING", root => { var m = FirstMat(root); m.enableInstancing = true; }),
                ("SHADOW_LIGHTS", root =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var g = new GameObject("Seeded_Spot" + i); g.transform.SetParent(root.transform.Find("Lights"), false);
                        var l = g.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.Soft; l.lightmapBakeType = LightmapBakeType.Realtime;
                    }
                }),
                ("LAYER", root => root.transform.Find("Static").GetComponentInChildren<MeshRenderer>().gameObject.layer = 1),
                ("TRIS", root => def.Budget.TrisLod0 = 10),
                // a scene-only profile (never an asset change): the bar's exposure would leak in
                ("EXPOSURE", root => MapLook.MainVolume(root.transform).sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>()),
                ("LIGHT_LAYERS", root => root.transform.Find("Static").GetComponentInChildren<MeshRenderer>().renderingLayerMask = MapLook.PlayerRenderingMask),
                ("PLAYER_LIGHTS", root =>
                {
                    var l = MapLook.PlayerLight(root.transform, "Seeded_Shadowed", LightType.Point, new Vector3(0, 3, 0), Vector3.zero, Color.white, 100f);
                    l.shadows = LightShadows.Soft;
                }),
                // a static mesh with its normals in bytes: right in the editor, zeros in the bundle
                ("VERTEX_FORMAT", root =>
                {
                    Cube(root, "Static/Seeded_Packed", new Vector3(0, 1, 8), Vector3.one, FirstMat(root));
                    var g = root.transform.Find("Static/Seeded_Packed").gameObject;
                    var m = new Mesh { name = "Seeded_Packed" };
                    m.SetVertexBufferParams(3, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4));
                    m.SetTriangles(new[] { 0, 1, 2 }, 0);
                    g.GetComponent<MeshFilter>().sharedMesh = m;
                    GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
                }),
                // the pin without MapAnim: a prop well outside the room whose clip names y and z only, so x plays as 0
                ("CLIP_PIN", root => Drifter(root, "Seeded_Pinned", new Vector3(-30, 5, -40), (g, y, z) =>
                {
                    var clip = new AnimationClip { name = "Seeded_Pinned", legacy = true, wrapMode = WrapMode.Loop };
                    clip.SetCurve("", typeof(Transform), "m_LocalPosition.y", y);
                    clip.SetCurve("", typeof(Transform), "m_LocalPosition.z", z);
                    return clip;
                })),
                // a well-built clip whose path crosses the players' ring half way through the loop
                ("MOTION_CLEAR", root => Drifter(root, "Seeded_Crossing", new Vector3(1.2f, 1.4f, -9),
                    (g, y, z) => MapAnim.Make(g, "Seeded_Crossing", new[] { ("m_LocalPosition.z", z) }))),
                // the same crossing by a skinned mesh, which the measuring does not see
                ("MOTION_CLEAR", root => Drifter(root, "Seeded_Swimmer", new Vector3(1.2f, 1.4f, -9), (g, y, z) =>
                {
                    var mesh = g.GetComponent<MeshFilter>().sharedMesh; var mat = g.GetComponent<MeshRenderer>().sharedMaterial;
                    UnityEngine.Object.DestroyImmediate(g.GetComponent<MeshRenderer>()); UnityEngine.Object.DestroyImmediate(g.GetComponent<MeshFilter>());
                    var skin = g.AddComponent<SkinnedMeshRenderer>(); skin.sharedMesh = mesh; skin.sharedMaterial = mat;
                    return MapAnim.Make(g, "Seeded_Swimmer", new[] { ("m_LocalPosition.z", z) });
                })),
                // sounds the mod would pass over without a word: a source that lost its clip, and a one-shot with neither clip nor place
                ("SOUND_MISSING", root => root.transform.Find("Static").gameObject.AddComponent<AudioSource>()),
                ("SOUND_MISSING", root => def.Raw["audio"] = Json.Parse("{\"oneShots\":[{\"clips\":[\"no_such\"],\"every\":[60,90],\"volume\":0.01,\"at\":\"Anchors/Audio_NoSuch\"}]}")),
                // a clip that also moves a child which is not there (any more)
                ("CLIP_TARGET", root => Drifter(root, "Seeded_Renamed", new Vector3(-30, 5, -40), (g, y, z) =>
                {
                    var clip = MapAnim.Make(g, "Seeded_Renamed", new[] { ("m_LocalPosition.z", z) });
                    clip.SetCurve("Wing", typeof(Transform), "m_LocalPosition.y", y);
                    return clip;
                })),
            };

            var clean = Run(EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single), def);
            Log(id + " (clean)", clean);
            bool ok = clean.Ok;
            foreach (var (code, seed) in faults)
            {
                var d = MapDef.Load(id);
                def = d;
                var scene = EditorSceneManager.OpenScene(d.Scene, OpenSceneMode.Single);
                var root = scene.GetRootGameObjects().First(g => g.name == d.Root);
                var shared = new Dictionary<Material, bool>();
                foreach (var m in root.GetComponentsInChildren<Renderer>(true).SelectMany(x => x.sharedMaterials).Where(m => m)) shared[m] = m.enableInstancing;
                seed(root);
                var res = Run(scene, d);
                foreach (var kv in shared) { kv.Key.enableInstancing = kv.Value; EditorUtility.ClearDirty(kv.Key); }   // never leave a seeded change on an asset, nor a reason to save it
                bool caught = res.Issues.Any(i => i.Sev == Sev.Error && i.Code == code);
                Debug.Log($"[selftest] fault {code}: {(caught ? "REJECTED (good)" : "NOT CAUGHT")}; got " +
                          string.Join(", ", res.Issues.Where(i => i.Sev == Sev.Error).Select(i => i.Code).Distinct()));
                ok &= caught;
            }
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);   // discard the seeded copy
            ok &= ChairSelfTest(id);
            ok &= MapLook.SelfTest();
            ok &= MapLightmaps.SelfTest();
            ok &= MapSound.SelfTest();
            ok &= MapIntro.SelfTest(id, FirstMat(EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single).GetRootGameObjects().First(g => g.name == def.Root)));
            return ok;
        });

        /// <summary>The chair rules (MapChair): a stand-in chair of cubes, on the example's own material, must pass; each
        /// seeded fault must fail with its own code. In memory only: nothing is saved.</summary>
        static bool ChairSelfTest(string id)
        {
            var bar = BaseBar.Load(MapDef.Load(id).Base);
            var first = MapDef.Load(id);
            var scene = EditorSceneManager.OpenScene(first.Scene, OpenSceneMode.Single);
            var mat = FirstMat(scene.GetRootGameObjects().First(g => g.name == first.Root));
            var faults = new List<(string code, Action<GameObject, MapDef> seed)>
            {
                (null, (g, d) => { }),
                ("CHAIR_PARTS", (g, d) => g.transform.Find("Seat").gameObject.AddComponent<BoxCollider>()),
                ("CHAIR_SEAT", (g, d) => g.transform.Find("Seat").localPosition += new Vector3(0, 0.1f, 0)),
                ("CHAIR_SIZE", (g, d) => g.transform.Find("Seat").localScale = new Vector3(0.9f, 0.04f, 0.5f)),
                ("CHAIR_FRONT", (g, d) => ChairBox(g, "Post", new Vector3(0.2f, 0.45f, 0.25f), new Vector3(0.04f, 0.9f, 0.04f), mat)),
                ("CHAIR_BACK", (g, d) => ChairBox(g, "Wing", new Vector3(0.24f, 0.95f, -0.05f), new Vector3(0.04f, 0.3f, 0.3f), mat)),
                ("CHAIR_COST", (g, d) => d.Budget.ChairTris = 10),
                ("CHAIR_PIVOT", (g, d) => g.transform.localPosition = new Vector3(0, 0.1f, 0)),
                ("CHAIR_DEF", (g, d) => { d.ChairWhy = MapDef.ReadChair(Json.Parse("{\"prefab\":\"x\",\"scale\":3}"), out var why) == null ? why : "no fault"; }),
            };
            bool ok = true;
            foreach (var (code, seed) in faults)
            {
                var d = MapDef.Load(id);
                d.Chair = new MapDef.ChairDef { Prefab = "SelfTestChair" };
                var g = StandInChair(mat);
                try
                {
                    seed(g, d);
                    var res = new Result();
                    if (d.ChairWhy != null) MapChair.Validate(d, bar, res);
                    else MapChair.Check(g, d, bar, res);
                    bool good = code == null
                        ? res.Issues.All(i => i.Sev != Sev.Error)
                        : res.Issues.Any(i => i.Sev == Sev.Error && i.Code == code);
                    Debug.Log($"[selftest] chair {code ?? "stand-in"}: {(good ? code == null ? "PASSES (good)" : "REJECTED (good)" : code == null ? "FAILED" : "NOT CAUGHT")}" +
                              (res.Issues.Count > 0 ? "; got " + string.Join(", ", res.Issues.Select(i => i.Code)) : ""));
                    ok &= good;
                }
                finally { UnityEngine.Object.DestroyImmediate(g); }
            }
            return ok & VariantSelfTest(id, bar, mat);
        }

        /// <summary>The variants: a base and two more that pass; then each fault in the last one only, so a validator that
        /// looks at the base alone, or stops at the first good variant, misses it. The issue must name the chair at fault.</summary>
        static bool VariantSelfTest(string id, BaseBar bar, Material mat)
        {
            const string A = "SelfTestChair", B = A + "_B", C = A + "_C";
            string names = $"\"{B}\",\"{C}\"";
            var faults = new List<(string name, string code, string where, string variants, Action<GameObject> seed)>
            {
                ("two good ones", null, null, names, g => { }),
                ("a collider", "CHAIR_PARTS", C, names, g => g.transform.Find("Seat").gameObject.AddComponent<BoxCollider>()),
                ("a high seat", "CHAIR_SEAT", C, names, g => g.transform.Find("Seat").localPosition += new Vector3(0, 0.1f, 0)),
                ("too wide", "CHAIR_SIZE", C, names, g => g.transform.Find("Seat").localScale = new Vector3(0.9f, 0.04f, 0.5f)),
                ("a fifth renderer", "CHAIR_COST", C, names, g => ChairBox(g, "Extra", new Vector3(0, 0.2f, 0), Vector3.one * 0.05f, mat)),
                // LOD0 within its budget, 14,436 triangles with LOD1: the mod counts both
                ("heavy with its LODs", "CHAIR_COST", C, names, g =>
                {
                    var m = new Mesh { name = "Seeded_Lod1", vertices = new[] { Vector3.zero, Vector3.forward * 0.1f, Vector3.up * 0.1f } };
                    m.triangles = Enumerable.Range(0, 14400 * 3).Select(i => i % 3).ToArray();
                    UnityEngine.Object.DestroyImmediate(g.transform.Find("Side_R").gameObject);   // keeps it at four renderers
                    var lod0 = g.GetComponentsInChildren<Renderer>();
                    ChairBox(g, "Low", Vector3.zero, Vector3.one, mat);
                    var low = g.transform.Find("Low"); low.GetComponent<MeshFilter>().sharedMesh = m;
                    g.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.5f, lod0), new LOD(0.1f, new[] { low.GetComponent<Renderer>() }) });
                }),
                ("no such prefab", "CHAIR_MISSING", A + "_D", names + $",\"{A}_D\"", g => { }),
                ("a path for a name", "CHAIR_DEF", null, names + ",\"Assets/D.prefab\"", g => { }),
                ("eight of them", "CHAIR_DEF", null, string.Join(",", Enumerable.Repeat($"\"{B}\"", 8)), g => { }),
                ("no list", "CHAIR_DEF", null, null, g => { }),
            };
            bool ok = true;
            foreach (var (name, code, where, variants, seed) in faults)
            {
                var d = MapDef.Load(id);
                d.Chair = MapDef.ReadChair(Json.Parse($"{{\"prefab\":\"{A}\",\"variants\":{(variants != null ? $"[{variants}]" : $"\"{B}\"")}}}"), out d.ChairWhy);
                var made = new[] { A, B, C }.ToDictionary(n => n, n => { var g = StandInChair(mat); g.name = n; return g; });
                try
                {
                    seed(made[C]);
                    var res = new Result();
                    MapChair.Validate(d, bar, res, n => made.TryGetValue(n, out var g) ? g : null);
                    var errors = res.Issues.Where(i => i.Sev == Sev.Error).ToList();
                    bool good = code == null ? errors.Count == 0
                        : errors.Count > 0 && errors.All(i => i.Code == code && (where == null || i.Where.Contains(where)));
                    Debug.Log($"[selftest] chair variants, {name}: {(good ? code == null ? "PASSES (good)" : "REJECTED (good)" : code == null ? "FAILED" : "NOT CAUGHT")}" +
                              (res.Issues.Count > 0 ? "; got " + string.Join(", ", res.Issues.Select(i => $"{i.Code} {i.Where}")) : ""));
                    ok &= good;
                }
                finally { foreach (var g in made.Values) UnityEngine.Object.DestroyImmediate(g); }
            }
            return ok;
        }

        /// <summary>A chair that passes: seat top 0.49 m, a back behind the sitter, two side panels for legs. 4 renderers.</summary>
        static GameObject StandInChair(Material m)
        {
            var g = new GameObject("SelfTestChair") { hideFlags = HideFlags.HideAndDontSave };
            ChairBox(g, "Seat", new Vector3(0, 0.47f, 0.03f), new Vector3(0.5f, 0.04f, 0.5f), m);
            ChairBox(g, "Back", new Vector3(0, 0.79f, -0.27f), new Vector3(0.5f, 0.6f, 0.05f), m);
            ChairBox(g, "Side_L", new Vector3(-0.23f, 0.225f, 0.03f), new Vector3(0.04f, 0.45f, 0.46f), m);
            ChairBox(g, "Side_R", new Vector3(0.23f, 0.225f, 0.03f), new Vector3(0.04f, 0.45f, 0.46f), m);
            return g;
        }

        static void ChairBox(GameObject parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var g = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            g.transform.SetParent(parent.transform, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        static Material FirstMat(GameObject root) => root.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).First(m => m);
        static void Cube(GameObject root, string path, Vector3 local, Vector3 size, Material m)
        {
            var parent = root.transform.Find(Path.GetDirectoryName(path).Replace('\\', '/'));
            var g = new GameObject(Path.GetFileName(path));
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = FirstMesh(root);
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
        /// <summary>A small cube under Dynamic that drifts along z to the far side of the table and back in 20 s, on the clip
        /// that build makes from the y and z curves.</summary>
        static void Drifter(GameObject root, string name, Vector3 from, Func<GameObject, AnimationCurve, AnimationCurve, AnimationClip> build)
        {
            Cube(root, "Dynamic/" + name, from, Vector3.one * 0.4f, FirstMat(root));
            var g = root.transform.Find("Dynamic/" + name).gameObject;
            var y = new AnimationCurve(new Keyframe(0, from.y), new Keyframe(10, from.y + 0.5f), new Keyframe(20, from.y));
            var z = new AnimationCurve(new Keyframe(0, from.z), new Keyframe(10, -from.z), new Keyframe(20, from.z));
            MapAnim.Play(g, build(g, y, z));
        }
        static Mesh FirstMesh(GameObject root) => root.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).First(m => m);
    }
}
