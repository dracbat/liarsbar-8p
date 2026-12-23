// MapAudit: looks at a finished map from the places a player looks from, in every direction, and measures what it sees.
// It is for a reviewer: it finds things and changes nothing. The scene is opened, posed and dropped, never saved.
//
//   -executeMethod LB8P.MapAudit.Batch -maps <id,id|all> [-out <dir>] [-only motion,rays,pictures,holes]
//                                      [-rays <n>] [-time <s>] [-quality <0-3>]         (batchmode WITH a GPU)
//
// Everything is in the map root's axes: 0,0,0 is the table's centre on the floor, forward is +Z, right is +X. Three
// viewpoints: "centre", over the table at 1.35 m; "seat", a seated eye at (0, 1.56, 1.48); "low", beside the table at
// (1.9, 0.45, -1.4). Six 90 degree faces from each: forward, right, back, left, up, down. They join into a cube, and the
// mod's "map pano" command takes the same faces in game, so the two can be laid side by side (the bar's own lens effect
// bows the game's a little).
//
// Written to <out>/<id>/ (Build/audit when -out is not given):
//   <view>-<face>.jpg    one face, 1024 px; <view>-sheet.jpg has the six, 640 px each, with their names
//   <view>-holes.jpg     the six again with the sky, the fog and the particles off: what no surface covers is hot pink.
//                        A gap in a wall or a backdrop shows as pink; so does an open sky, which is meant to be there
//   rays.txt, rays.json  what rays in every direction meet (Rays below), worst first; the json has all of it
//   motion.txt           every clip played through its whole loop (Motion below)
//
// The pictures show the map as the game does at quality 2 (-quality): its own exposure, its table and its own chairs, no
// players. Quality 3 has every texture at its full size, 2 at a half, 1 at a quarter and 0 at an eighth, lightmaps too, and
// a lightmap that shrinks lets neighbouring surfaces' light run into small ones. So look at 3 as well as 2.
// Every clip and particle system stands where it is 22.6 s after the map appears (-time), which is well inside every
// loop. Colliders, chairs and the volume over the map are temporary and hidden, and go when the map is done.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace LB8P
{
    public static class MapAudit
    {
        const int FacePx = 1024, CellPx = 640;
        const string Clock = "22.6", RayCount = "120000", Quality = "2";

        static readonly (string Name, Vector3 At)[] Views =
        {
            ("centre", new Vector3(0, 1.35f, 0)), ("seat", MapIntro.SeatCamera(0)), ("low", new Vector3(1.9f, 0.45f, -1.4f)),
        };
        static readonly (string Name, string Axis, Quaternion Turn)[] Faces =
        {
            ("forward", "+Z", Quaternion.identity), ("right", "+X", Quaternion.Euler(0, 90, 0)), ("back", "-Z", Quaternion.Euler(0, 180, 0)),
            ("left", "-X", Quaternion.Euler(0, 270, 0)), ("up", "+Y", Quaternion.Euler(-90, 0, 0)), ("down", "-Y", Quaternion.Euler(90, 0, 0)),
        };

        public static void Batch() => Cli.Run("audit", () =>
        {
            string outDir = Cli.Arg("out") ?? "Build/audit";
            const string Parts = "motion,rays,pictures,holes";
            var only = (Cli.Arg("only") ?? Parts).Split(',').Select(p => p.Trim()).ToArray();
            foreach (var p in only) if (!Parts.Split(',').Contains(p)) throw new Exception($"-only: there is no part '{p}' ({Parts})");
            int rays = int.Parse(Cli.Arg("rays") ?? RayCount, CultureInfo.InvariantCulture);
            float clock = float.Parse(Cli.Arg("time") ?? Clock, CultureInfo.InvariantCulture);
            int quality = int.Parse(Cli.Arg("quality") ?? Quality, CultureInfo.InvariantCulture);
            foreach (var id in MapValidate.Ids(Cli.Arg("maps"))) Audit(id, Path.Combine(outDir, id), only, rays, clock, quality);
            return true;
        });

        static void Audit(string id, string dir, string[] only, int rays, float clock, int quality)
        {
            Directory.CreateDirectory(dir);
            var def = MapDef.Load(id);
            var bar = BaseBar.Load(def.Base);
            var root = MapAnim.OpenRoot(id);
            var watch = Stopwatch.StartNew();
            var took = new StringBuilder();
            void Part(string name, Action run)
            {
                if (Array.IndexOf(only, name) < 0) return;
                double from = watch.Elapsed.TotalSeconds; run();
                took.Append($" {name} {watch.Elapsed.TotalSeconds - from:0.0} s;");
            }
            int level = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(quality, true);
            var shadows = QualitySettings.shadowmaskMode;   // HDRP sets it when it first draws, and the editor would save that
            List<GameObject> chairs = null;
            try
            {
                Part("motion", () => Motion(id, root, bar, dir));   // first: a clip is measured against the pose the scene was saved in
                var fill = root.Find(MapLook.ApvOnlyGroup);
                if (fill) fill.gameObject.SetActive(ProbeVolumes());   // as the mod does: on at quality 0 and 3
                chairs = MapChair.PreviewChairs(def, root);
                Pose(root, clock);
                Part("rays", () => Rays(id, root, chairs, bar, rays, dir));
                Part("pictures", () => Pictures(root, dir));
                Part("holes", () => Holes(id, root, dir));
            }
            finally
            {
                if (chairs != null) foreach (var g in chairs) if (g) Object.DestroyImmediate(g);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);   // drops the posed scene
                QualitySettings.shadowmaskMode = shadows;
                QualitySettings.SetQualityLevel(level, true);
            }
            Debug.Log($"[audit] {id}:{took} {Path.GetFullPath(dir)}");
        }

        /// <summary>Whether this quality level lights what moves with probe volumes, which a map has none of.</summary>
        static bool ProbeVolumes()
        {
            var asset = (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.currentRenderPipeline) as HDRenderPipelineAsset;
            return asset && asset.currentPlatformRenderPipelineSettings.lightProbeSystem == RenderPipelineSettings.LightProbeSystem.ProbeVolumes;
        }

        /// <summary>The open scene as it is so many seconds after the map appears. Particles are seeded, so two runs match.</summary>
        static void Pose(Transform root, float clock)
        {
            foreach (var (owner, clip) in MapAnim.Clips(root))
                if (owner.activeInHierarchy && clip.length > 0) clip.SampleAnimation(owner, Mathf.Repeat(clock, clip.length));
            uint seed = 1;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!ps.gameObject.activeInHierarchy || (ps.transform.parent && ps.transform.parent.GetComponentInParent<ParticleSystem>())) continue;
                foreach (var p in ps.GetComponentsInChildren<ParticleSystem>(true))
                {
                    p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    p.useAutoRandomSeed = false; p.randomSeed = seed++;
                }
                ps.Simulate(clock, true, true);
            }
        }

        // =========================================================================================== pictures
        static void Pictures(Transform root, string dir)
        {
            using (new Over(false))
                foreach (var view in Views)
                {
                    var sheet = new Sheet();
                    for (int f = 0; f < Faces.Length; f++)
                    {
                        var tex = PreviewRender.Shoot(root.TransformPoint(view.At), root.rotation * Faces[f].Turn, FacePx, FacePx, 90f);
                        File.WriteAllBytes(Path.Combine(dir, $"{view.Name}-{Faces[f].Name}.jpg"), tex.EncodeToJPG(90));
                        sheet.Put(f, Sheet.Shrink(tex.GetPixels32(), FacePx, CellPx), view.Name);
                        Object.DestroyImmediate(tex);
                    }
                    sheet.Save(Path.Combine(dir, view.Name + "-sheet.jpg"));
                }
        }

        /// <summary>Each face twice, over black and over white. What differs is the background showing, and by how much.</summary>
        static void Holes(string id, Transform root, string dir)
        {
            var hot = new Color32(255, 0, 170, 255);
            var particles = root.GetComponentsInChildren<ParticleSystemRenderer>(true).Where(r => r.enabled).ToList();
            foreach (var r in particles) r.enabled = false;
            using (new Over(true))
                foreach (var view in Views)
                {
                    var sheet = new Sheet();
                    var open = new StringBuilder();
                    for (int f = 0; f < Faces.Length; f++)
                    {
                        Color32[] Over(Color back)
                        {
                            var tex = PreviewRender.Shoot(root.TransformPoint(view.At), root.rotation * Faces[f].Turn, CellPx, CellPx, 90f, back);
                            var px = tex.GetPixels32(); Object.DestroyImmediate(tex);
                            return px;
                        }
                        Color32[] black = Over(Color.black), white = Over(Color.white);
                        double bare = 0;
                        for (int i = 0; i < black.Length; i++)
                        {
                            float d = Mathf.Clamp01(Mathf.Max(white[i].r - black[i].r, white[i].g - black[i].g, white[i].b - black[i].b) / 200f);
                            black[i] = Color32.Lerp(black[i], hot, d); bare += d;
                        }
                        open.Append($" {Faces[f].Name} {100 * bare / black.Length:0.0}%");
                        sheet.Put(f, black, view.Name);
                    }
                    sheet.Save(Path.Combine(dir, view.Name + "-holes.jpg"));
                    Debug.Log($"[audit] {id}: {view.Name}, not covered:{open}");
                }
            foreach (var r in particles) r.enabled = true;
        }

        /// <summary>A volume over the map's own while pictures are taken: exposure settles at once, and for the holes the fog
        /// and the bloom are off.</summary>
        sealed class Over : IDisposable
        {
            readonly GameObject go; readonly VolumeProfile profile;
            public Over(bool holes)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                profile.Add<Exposure>(false).adaptationMode.Override(AdaptationMode.Fixed);
                if (holes) { profile.Add<Fog>(false).enabled.Override(false); profile.Add<Bloom>(false).intensity.Override(0f); }
                go = new GameObject("_audit_volume") { hideFlags = HideFlags.HideAndDontSave };
                var v = go.AddComponent<Volume>();
                v.isGlobal = true; v.priority = 10000f; v.sharedProfile = profile;
            }
            public void Dispose()
            {
                Object.DestroyImmediate(go);
                foreach (var c in profile.components) Object.DestroyImmediate(c);
                Object.DestroyImmediate(profile);
            }
        }

        /// <summary>Six named faces, three across and two down.</summary>
        sealed class Sheet
        {
            readonly Texture2D tex = new Texture2D(CellPx * 3, CellPx * 2, TextureFormat.RGB24, false);

            public void Put(int face, Color32[] px, string view)
            {
                Write(px, $"{view} {Faces[face].Name} ({Faces[face].Axis})".ToUpperInvariant());
                tex.SetPixels32(face % 3 * CellPx, (1 - face / 3) * CellPx, CellPx, CellPx, px);
            }

            public void Save(string path)
            {
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToJPG(88));
                Object.DestroyImmediate(tex);
            }

            /// <summary>A square picture made smaller; every pixel is the mean of the area it covers.</summary>
            public static Color32[] Shrink(Color32[] px, int from, int to)
            {
                float step = from / (float)to;
                var rows = new Vector3[to * from];
                for (int y = 0; y < from; y++)
                    for (int x = 0; x < to; x++)
                    {
                        float a = x * step, b = a + step; var sum = Vector3.zero;
                        for (int i = (int)a; i < b && i < from; i++) { var c = px[y * from + i]; sum += new Vector3(c.r, c.g, c.b) * (Mathf.Min(b, i + 1) - Mathf.Max(a, i)); }
                        rows[y * to + x] = sum / step;
                    }
                var small = new Color32[to * to];
                for (int y = 0; y < to; y++)
                    for (int x = 0; x < to; x++)
                    {
                        float a = y * step, b = a + step; var sum = Vector3.zero;
                        for (int i = (int)a; i < b && i < from; i++) sum += rows[i * to + x] * (Mathf.Min(b, i + 1) - Mathf.Max(a, i));
                        sum /= step;
                        small[y * to + x] = new Color32((byte)(sum.x + .5f), (byte)(sum.y + .5f), (byte)(sum.z + .5f), 255);
                    }
                return small;
            }

            /// <summary>A 5x7 letter as five columns, the lowest bit at the top: the letters the names need.</summary>
            static readonly Dictionary<char, string> Letters = new Dictionary<char, string>
            {
                { 'A', "7E1111117E" }, { 'B', "7F49494936" }, { 'C', "3E41414122" }, { 'D', "7F4141221C" }, { 'E', "7F49494941" }, { 'F', "7F09090901" },
                { 'G', "3E4149497A" }, { 'H', "7F0808087F" }, { 'I', "00417F4100" }, { 'K', "7F08142241" }, { 'L', "7F40404040" }, { 'N', "7F0408107F" },
                { 'O', "3E4141413E" }, { 'P', "7F09090906" }, { 'R', "7F09192946" }, { 'S', "4649494931" }, { 'T', "01017F0101" }, { 'U', "3F4040403F" },
                { 'W', "3F4038403F" }, { 'X', "6314081463" }, { 'Y', "0708700807" }, { 'Z', "6151494543" }, { '+', "08083E0808" }, { '-', "0808080808" },
                { '(', "001C224100" }, { ')', "0041221C00" }, { ' ', "0000000000" },
            };

            /// <summary>The name in white on black in the top left corner. The pixels run from the bottom row up.</summary>
            static void Write(Color32[] px, string text)
            {
                const int size = 3, pad = 8;
                int wide = text.Length * 6 * size + pad, tall = 7 * size + pad;
                for (int y = 0; y < tall; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        int col = (x - pad / 2) / size, row = (y - pad / 2) / size;
                        bool ink = x >= pad / 2 && y >= pad / 2 && col / 6 < text.Length && col % 6 < 5 && row < 7 &&
                                   (Convert.ToInt32(Letters[text[col / 6]].Substring(col % 6 * 2, 2), 16) >> row & 1) == 1;
                        px[(CellPx - 1 - y) * CellPx + x] = ink ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
                    }
            }
        }

        // =========================================================================================== the map as triangles
        /// <summary>One renderer: its name, its temporary collider and where its triangles start.</summary>
        sealed class Part
        {
            public Renderer R; public string Name; public MeshCollider Body; public int First; public bool Shell;
        }

        /// <summary>A material as a ray meets it.</summary>
        sealed class Skin
        {
            public Part Part;
            public string Name;
            /// <summary>Which side is drawn: 1 the front, -1 the back, 2 both.</summary>
            public int Sides = 1;
            /// <summary>Blended with what is behind it, so it hides nothing.</summary>
            public bool Clear;
            public Color Tint = Color.white;
            /// <summary>The colour texture, or null; its tiling; and the alpha under which the material cuts a hole, 0 for never.</summary>
            public Texture Tex; public Vector2 Tiling = Vector2.one, Offset; public float Cutoff;

            public Skin(Part part, Material m)
            {
                Part = part; Name = m ? m.name : "no material";
                if (!m) return;
                int cull = m.HasProperty("_CullMode") ? m.GetInt("_CullMode") : 2;
                Sides = cull == 0 || (m.HasProperty("_DoubleSidedEnable") && m.GetFloat("_DoubleSidedEnable") > 0) ? 2 : cull == 1 ? -1 : 1;
                Clear = (m.HasProperty("_SurfaceType") && m.GetFloat("_SurfaceType") > 0) || m.renderQueue >= 2900;
                string tint = new[] { "_BaseColor", "_UnlitColor", "_Color" }.FirstOrDefault(m.HasProperty);
                if (tint != null) Tint = m.GetColor(tint);
                string slot = new[] { "_BaseColorMap", "_UnlitColorMap", "_MainTex", "_EmissiveColorMap" }.FirstOrDefault(s => m.HasProperty(s) && m.GetTexture(s));
                if (slot == null) return;
                Tex = m.GetTexture(slot); Tiling = m.GetTextureScale(slot); Offset = m.GetTextureOffset(slot);
                if (m.HasProperty("_AlphaCutoffEnable") && m.GetFloat("_AlphaCutoffEnable") > 0) Cutoff = m.GetFloat("_AlphaCutoff") * 255f;
            }

            public bool HoleAt(Vector2 uv) => Cutoff > 0 && Tex && Pixels.Of(Tex).At(Vector2.Scale(uv, Tiling) + Offset).a < Cutoff;

            /// <summary>Whether this and another surface that lies in the same place look different there.</summary>
            public bool Unlike(Vector2 uv, Skin other, Vector2 otherUv)
            {
                if (Name != other.Name) return true;
                if (!Tex) return false;
                Color32 a = Pixels.Of(Tex).Look(Vector2.Scale(uv, Tiling) + Offset), b = Pixels.Of(Tex).Look(Vector2.Scale(otherUv, Tiling) + Offset);
                return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)) > 24;
            }
        }

        /// <summary>A texture's pixels where code can read them, 1024 a side at most: one copy, however many materials use it.</summary>
        sealed class Pixels
        {
            static readonly Dictionary<Texture, Pixels> read = new Dictionary<Texture, Pixels>();
            public static Pixels Of(Texture t) { if (!read.TryGetValue(t, out var p)) read[t] = p = new Pixels(t); return p; }
            public static void Forget() => read.Clear();

            const int Cells = 8;
            readonly int w, h; readonly Color32[] px, mean;
            Pixels(Texture t)
            {
                w = Mathf.Min(t.width, 1024); h = Mathf.Min(t.height, 1024);
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var was = RenderTexture.active;
                Graphics.Blit(t, rt); RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                px = copy.GetPixels32();
                RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(copy);
                if (t.filterMode == FilterMode.Point) return;
                var sum = new Vector3[Cells * Cells]; var count = new int[Cells * Cells];
                for (int i = 0; i < px.Length; i++) { int c = i / w * Cells / h * Cells + i % w * Cells / w; sum[c] += new Vector3(px[i].r, px[i].g, px[i].b); count[c]++; }
                mean = sum.Select((v, i) => { v /= Mathf.Max(1, count[i]); return new Color32((byte)v.x, (byte)v.y, (byte)v.z, 255); }).ToArray();
            }
            static T Pick<T>(T[] all, int w, int h, Vector2 uv) =>
                all[Mathf.Min(h - 1, (int)(Mathf.Repeat(uv.y, 1f) * h)) * w + Mathf.Min(w - 1, (int)(Mathf.Repeat(uv.x, 1f) * w))];
            public Color32 At(Vector2 uv) => Pick(px, w, h, uv);
            /// <summary>The colour there as the eye takes it: the pixel itself in pixel art, else the mean of that part of the texture.</summary>
            public Color32 Look(Vector2 uv) => mean == null ? At(uv) : Pick(mean, Cells, Cells, uv);
        }

        struct Tri { public Vector3 A, B, C, N; public Vector2 Ua, Ub, Uc; public int Skin; }

        /// <summary>Every surface the game's camera can draw of the open scene (the finest level of detail, no editor-only
        /// objects), as triangles in the map's axes. Each renderer gets a hidden collider, in the same axes, on a layer the
        /// maps do not use. Nothing is added to the scene's own objects.</summary>
        sealed class Solid : IDisposable
        {
            public const int Things = 1 << 8, Shell = 1 << 9;
            public readonly List<Part> Parts = new List<Part>();
            public readonly List<Skin> Skins = new List<Skin>();
            public Tri[] Tris;
            readonly GameObject holder = new GameObject("_audit_solid") { hideFlags = HideFlags.HideAndDontSave };
            readonly Dictionary<int, Part> byBody = new Dictionary<int, Part>();

            public Solid(Transform root, List<GameObject> chairs, int cullingMask)
            {
                var tris = new List<Tri>();
                var coarse = new HashSet<Renderer>();
                foreach (var lod in root.GetComponentsInChildren<LODGroup>(true))
                {
                    var levels = lod.GetLODs();
                    for (int i = 1; i < levels.Length; i++) coarse.UnionWith(levels[i].renderers.Except(levels[0].renderers));
                }
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                    if (!coarse.Contains(r) && (cullingMask >> r.gameObject.layer & 1) == 1 && !MapLook.IsEditorOnly(r.transform)) Add(r, MapValidate.PathOf(r.transform, root), root, tris);
                foreach (var chair in chairs ?? new List<GameObject>())
                    foreach (var r in chair.GetComponentsInChildren<MeshRenderer>()) Add(r, "chairs/" + r.name, root, tris);
                Tris = tris.ToArray();
                Physics.SyncTransforms();
            }

            void Add(MeshRenderer r, string name, Transform root, List<Tri> tris)
            {
                if (!r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || !r.TryGetComponent(out MeshFilter mf) || !mf.sharedMesh) return;
                var part = new Part { R = r, Name = name, First = tris.Count, Shell = name.StartsWith("Static/Shell/") };
                var mesh = MeshCopy.Of(mf.sharedMesh);
                var place = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                bool mirrored = place.determinant < 0;   // Unity turns the winding of a mirrored object round, so its front stays its front
                var v = new Vector3[mesh.V.Length];
                for (int i = 0; i < v.Length; i++) v[i] = place.MultiplyPoint3x4(mesh.V[i]);
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.Tris.Length && s < mats.Length; s++)
                {
                    Skins.Add(new Skin(part, mats[s]));
                    var ix = mesh.Tris[s];
                    for (int i = 0; i < ix.Length; i += 3)
                    {
                        int a = ix[i], b = ix[mirrored ? i + 2 : i + 1], c = ix[mirrored ? i + 1 : i + 2];
                        var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                        float twice = n.magnitude;
                        if (twice < 1e-9f) continue;   // no area: never drawn
                        var t = new Tri { A = v[a], B = v[b], C = v[c], N = n / twice, Skin = Skins.Count - 1 };
                        if (mesh.Uv != null) { t.Ua = mesh.Uv[a]; t.Ub = mesh.Uv[b]; t.Uc = mesh.Uv[c]; }
                        tris.Add(t);
                    }
                }
                int count = tris.Count - part.First;
                if (count == 0) return;
                var corners = new Vector3[count * 3];
                for (int i = 0; i < count; i++) { var t = tris[part.First + i]; corners[i * 3] = t.A; corners[i * 3 + 1] = t.B; corners[i * 3 + 2] = t.C; }
                var body = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32, vertices = corners };
                body.SetIndices(Enumerable.Range(0, corners.Length).ToArray(), MeshTopology.Triangles, 0);
                var g = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = part.Shell ? 9 : 8 };
                g.transform.SetParent(holder.transform, false);
                part.Body = g.AddComponent<MeshCollider>();
                part.Body.cookingOptions = MeshColliderCookingOptions.None;   // keeps every triangle, and its number
                part.Body.sharedMesh = body;
                byBody[part.Body.GetInstanceID()] = part;
                Parts.Add(part);
            }

            public Part Of(int collider) => byBody[collider];

            public void Dispose()
            {
                foreach (var p in Parts) Object.DestroyImmediate(p.Body.sharedMesh);
                Object.DestroyImmediate(holder);
                Pixels.Forget();
            }

            /// <summary>Casts a ray each way from a point and hands over every triangle on its line, near or far, seen from
            /// either side, in no order.</summary>
            public void Cast(Vector3 from, Vector3[] ways, Action<Vector3, List<int>> visit)
            {
                const int batch = 2048, most = 256;
                var met = new List<int>(most);
                using (var casts = new NativeArray<RaycastCommand>(batch, Allocator.TempJob))
                using (var hits = new NativeArray<RaycastHit>(batch * most, Allocator.TempJob))
                    for (int at = 0; at < ways.Length; at += batch)
                    {
                        var write = casts;
                        for (int i = 0; i < batch; i++)
                            write[i] = new RaycastCommand(from, ways[Mathf.Min(at + i, ways.Length - 1)], new QueryParameters(Things | Shell, true, QueryTriggerInteraction.Ignore, true), 4000f);
                        RaycastCommand.ScheduleBatch(casts, hits, 32, most).Complete();
                        for (int i = 0; i < batch && at + i < ways.Length; i++)
                        {
                            met.Clear();
                            for (int h = i * most; h < (i + 1) * most && hits[h].colliderInstanceID != 0; h++) met.Add(byBody[hits[h].colliderInstanceID].First + hits[h].triangleIndex);
                            if (met.Count == most) throw new Exception($"a ray from {from} towards {ways[at + i]} meets {most} or more triangles");
                            visit(ways[at + i], met);
                        }
                    }
            }
        }

        // =========================================================================================== rays
        const float ThinGap = 0.003f, BackedGap = 0.005f, Nearby = 20f;
        /// <summary>Pixels a radian at the middle of a 1080 line screen with the game's 60 degree view.</summary>
        const float ScreenPx = 935.3f;

        /// <summary>One thing a ray met, for the list of an object.</summary>
        struct Sight
        {
            public int View; public Vector3 Way, At; public float Far;
            /// <summary>Texture: pixels a metre (the mean of both ways across the surface), how many times more one way than
            /// the other, screen pixels a texture pixel, and texture pixels a degree the coarse way and the fine way.</summary>
            public float Px, Stretch, Blow, PerDegree, Finer;
            /// <summary>A gap between two surfaces, and whether they look different; or the drop behind a back face, and what is there.</summary>
            public float Gap; public bool Unlike; public string Behind;
        }

        /// <summary>
        /// Rays spread evenly over every direction from each viewpoint, through a temporary collider per renderer. Lists, by
        /// object, each with a place and a direction:
        ///   see-through   the first surface on the ray is the back of one that is drawn on its front only, so the player looks
        ///                 straight through it at whatever is behind;
        ///   flicker       two surfaces drawn on this side within 3 mm of each other and nearly parallel;
        ///   materials     a missing mesh, material, shader or texture;
        ///   textures      pixels a metre on what is nearer than 20 m, pixels a degree on what is further.
        /// </summary>
        static void Rays(string id, Transform root, List<GameObject> chairs, BaseBar bar, int rays, string dir)
        {
            var see = new Dictionary<string, List<Sight>>(); var thin = new Dictionary<string, List<Sight>>();
            var near = new Dictionary<string, List<Sight>>(); var far = new Dictionary<string, List<Sight>>(); var plain = new Dictionary<string, List<Sight>>();
            var open = new int[Views.Length, Faces.Length]; var cast = new int[Views.Length, Faces.Length];
            void Note(Dictionary<string, List<Sight>> list, string key, Sight s) { if (!list.TryGetValue(key, out var l)) list[key] = l = new List<Sight>(); l.Add(s); }

            var ways = new Vector3[rays];
            for (int i = 0; i < rays; i++)
            {
                float y = 1f - (2 * i + 1f) / rays, r = Mathf.Sqrt(1 - y * y); double turn = i * Math.PI * (3 - Math.Sqrt(5));
                ways[i] = new Vector3((float)Math.Cos(turn) * r, y, (float)Math.Sin(turn) * r).normalized;
            }

            int parts, triangles;
            using (var solid = new Solid(root, chairs, bar.CullingMask))
            {
                parts = solid.Parts.Count; triangles = solid.Tris.Length;
                var line = new List<(double T, int Tri, float Cos, bool Drawn)>();
                for (int v = 0; v < Views.Length; v++)
                {
                    int view = v; var from = Views[v].At;
                    solid.Cast(from, ways, (way, met) =>
                    {
                        line.Clear();
                        foreach (int i in met)
                        {
                            ref var t = ref solid.Tris[i]; var skin = solid.Skins[t.Skin];
                            float cos = Vector3.Dot(t.N, way);
                            if (Mathf.Abs(cos) < 1e-5f) continue;
                            double at = Dot(t.N, t.A, from) / Dot(t.N, way, Vector3.zero);
                            if (skin.Cutoff > 0 && skin.HoleAt(UvAt(t, from + way * (float)at))) continue;
                            line.Add((at, i, cos, skin.Sides == 2 || (skin.Sides == 1 ? cos < 0 : cos > 0)));
                        }
                        line.Sort((a, b) => a.T.CompareTo(b.T));
                        int face = FaceOf(way, out _); cast[view, face]++;
                        Skin SkinOf(int k) => solid.Skins[solid.Tris[line[k].Tri].Skin];
                        int seen = line.FindIndex(m => m.Drawn && !solid.Skins[solid.Tris[m.Tri].Skin].Clear);
                        Sight At(int k) => new Sight { View = view, Way = way, At = from + way * (float)line[k].T, Far = (float)line[k].T };

                        int back = line.FindIndex(m => !m.Drawn && !solid.Skins[solid.Tris[m.Tri].Skin].Clear);
                        if (back >= 0 && (seen < 0 || back < seen))
                        {
                            float drop = seen < 0 ? float.PositiveInfinity : (float)(line[seen].T - line[back].T);
                            if (drop * Mathf.Abs(line[back].Cos) > BackedGap)   // else the same sheet, modelled once for each side
                            {
                                var s = At(back); s.Gap = drop; s.Behind = seen < 0 ? "the sky" : SkinOf(seen).Part.Name;
                                Note(see, SkinOf(back).Part.Name + "|" + SkinOf(back).Name, s);
                            }
                        }
                        if (seen < 0) { open[view, face]++; return; }

                        ref var front = ref solid.Tris[line[seen].Tri];
                        for (int k = 0; k < line.Count; k++)
                        {
                            float gap = (float)Math.Abs(line[k].T - line[seen].T) * Mathf.Abs(line[seen].Cos);
                            if (k == seen || !line[k].Drawn || gap > ThinGap) continue;
                            ref var other = ref solid.Tris[line[k].Tri];
                            if (Mathf.Abs(Vector3.Dot(front.N, other.N)) < 0.9986f) continue;                                      // 3 degrees
                            var s = At(seen); var there = from + way * (float)line[k].T;
                            // Two triangles that only share an edge both meet a ray that runs through it: not an overlap.
                            if (InsetOf(front, s.At) < 0.001f || InsetOf(other, there) < 0.001f) continue;
                            s.Gap = gap; s.Unlike = SkinOf(seen).Unlike(UvAt(front, s.At), SkinOf(k), UvAt(other, there));
                            var names = new[] { SkinOf(seen).Part.Name + " [" + SkinOf(seen).Name + "]", SkinOf(k).Part.Name + " [" + SkinOf(k).Name + "]" }.OrderBy(n => n, StringComparer.Ordinal).ToArray();
                            Note(thin, names[0] + "|" + names[1], s);
                        }

                        var look = At(seen); var top = SkinOf(seen); string key = top.Part.Name + "|" + top.Name;
                        if (Texture(top, front, way, ref look)) Note(look.Far < Nearby ? near : far, key, look); else Note(plain, key, look);
                    });
                }
                Report(id, dir, solid, rays, parts, triangles, open, cast, see, thin, near, far, plain, Broken(root, chairs));
            }
        }

        /// <summary>n . (p - from), in doubles: a gap of a hundredth of a millimetre has to survive it.</summary>
        static double Dot(Vector3 n, Vector3 p, Vector3 from) => (double)n.x * ((double)p.x - from.x) + (double)n.y * ((double)p.y - from.y) + (double)n.z * ((double)p.z - from.z);

        static Vector3 Weights(in Tri t, Vector3 p)
        {
            Vector3 u = t.B - t.A, v = t.C - t.A, w = p - t.A;
            float twice = Vector3.Dot(Vector3.Cross(u, v), t.N);
            float b = Vector3.Dot(Vector3.Cross(w, v), t.N) / twice, c = Vector3.Dot(Vector3.Cross(u, w), t.N) / twice;
            return new Vector3(1 - b - c, b, c);
        }
        static Vector2 UvAt(in Tri t, Vector3 p) { var w = Weights(t, p); return t.Ua * w.x + t.Ub * w.y + t.Uc * w.z; }

        /// <summary>How far inside a triangle's edges a point of its plane is, in metres.</summary>
        static float InsetOf(in Tri t, Vector3 p)
        {
            var w = Weights(t, p);
            float twice = Vector3.Cross(t.B - t.A, t.C - t.A).magnitude;
            return Mathf.Min(w.x * twice / (t.C - t.B).magnitude, w.y * twice / (t.C - t.A).magnitude, w.z * twice / (t.B - t.A).magnitude);
        }

        /// <summary>How finely the colour texture lies on the surface there. False when the surface shows one colour: no
        /// texture, a tiny plain one, or a triangle that takes all its corners from one pixel of a palette.</summary>
        static bool Texture(Skin skin, in Tri t, Vector3 way, ref Sight s)
        {
            if (!skin.Tex || skin.Tex.width * skin.Tex.height <= 64) return false;   // 8x8 and smaller are plain fills
            Vector3 e1 = t.B - t.A, e2 = t.C - t.A; float twice = Vector3.Cross(e1, e2).magnitude;
            Vector2 d1 = t.Ub - t.Ua, d2 = t.Uc - t.Ua;
            // How many texture pixels a metre in each direction across the surface, for the texture's x and for its y.
            Vector3 b2 = Vector3.Cross(e2, t.N) / twice, b1 = Vector3.Cross(t.N, e1) / twice;
            Vector3 gx = (b2 * d1.x + b1 * d2.x) * (skin.Tiling.x * skin.Tex.width), gy = (b2 * d1.y + b1 * d2.y) * (skin.Tiling.y * skin.Tex.height);
            Spread(gx, gy, out float most, out float least);
            if (most * Mathf.Max(e1.magnitude, e2.magnitude, (e2 - e1).magnitude) < 1.5f) return false;
            least = Mathf.Max(least, most / 999f);
            s.Px = Mathf.Sqrt(most * least); s.Stretch = most / least;
            // The same a radian of view: a surface seen at a slant packs more of its texture into each degree.
            float cos = Vector3.Dot(t.N, way);
            Spread((gx - t.N * (Vector3.Dot(gx, way) / cos)) * s.Far, (gy - t.N * (Vector3.Dot(gy, way) / cos)) * s.Far, out float wide, out float slim);
            slim = Mathf.Max(slim, wide / 999f);
            s.Blow = ScreenPx / slim; s.PerDegree = slim * Mathf.Deg2Rad; s.Finer = wide * Mathf.Deg2Rad;
            return true;
        }

        /// <summary>The longest and shortest stretch of a 2-row matrix (its singular values).</summary>
        static void Spread(Vector3 x, Vector3 y, out float most, out float least)
        {
            float a = Vector3.Dot(x, x), b = Vector3.Dot(x, y), c = Vector3.Dot(y, y), mid = (a + c) / 2, off = Mathf.Sqrt((a - c) * (a - c) / 4 + b * b);
            most = Mathf.Sqrt(mid + off); least = Mathf.Sqrt(Mathf.Max(0, mid - off));
        }

        /// <summary>The face a direction falls on, and its place there in the 1024 px picture, from the top left.</summary>
        static int FaceOf(Vector3 way, out Vector2Int px)
        {
            int best = 0; float most = -2;
            for (int f = 0; f < Faces.Length; f++) { float d = Vector3.Dot(way, Faces[f].Turn * Vector3.forward); if (d > most) { most = d; best = f; } }
            var p = Quaternion.Inverse(Faces[best].Turn) * way;
            px = new Vector2Int(Mathf.RoundToInt((p.x / p.z + 1) / 2 * (FacePx - 1)), Mathf.RoundToInt((1 - p.y / p.z) / 2 * (FacePx - 1)));
            return best;
        }

        /// <summary>What cannot be drawn as it was meant: no mesh, no material, a shader that is missing or not supported here, or
        /// a texture slot that points at a file that is gone.</summary>
        static List<string> Broken(Transform root, List<GameObject> chairs)
        {
            var list = new List<string>();
            var all = root.GetComponentsInChildren<Renderer>(true).Where(r => !MapLook.IsEditorOnly(r.transform)).Select(r => (r, MapValidate.PathOf(r.transform, root)))
                .Concat((chairs ?? new List<GameObject>()).SelectMany(c => c.GetComponentsInChildren<Renderer>(true).Select(r => (r, $"chairs/{c.name}/{r.name}"))));
            foreach (var (r, name) in all)
            {
                if (r is MeshRenderer && (!r.TryGetComponent(out MeshFilter mf) || !mf.sharedMesh)) list.Add($"{name}: no mesh");
                var mats = r.sharedMaterials;
                if (mats.Length == 0 && !(r is ParticleSystemRenderer)) list.Add($"{name}: no material slot");
                foreach (var m in mats)
                {
                    if (!m) { if (!(r is ParticleSystemRenderer)) list.Add($"{name}: an empty material slot"); continue; }
                    if (!m.shader || m.shader.name.Contains("InternalErrorShader")) { list.Add($"{name}: {m.name} has no shader"); continue; }
                    if (!m.shader.isSupported) list.Add($"{name}: {m.name}'s shader {m.shader.name} is not supported here");
                    var slots = new SerializedObject(m).FindProperty("m_SavedProperties.m_TexEnvs");
                    for (int i = 0; i < slots.arraySize; i++)
                    {
                        var slot = slots.GetArrayElementAtIndex(i); var tex = slot.FindPropertyRelative("second.m_Texture");
                        string prop = slot.FindPropertyRelative("first").stringValue;
                        if (!tex.objectReferenceValue && tex.objectReferenceInstanceIDValue != 0 && m.HasProperty(prop)) list.Add($"{name}: {m.name}'s {prop} points at a texture that is gone");
                    }
                }
            }
            return list.Distinct().ToList();
        }

        // ------------------------------------------------------------------------------------------- the ray report
        static float Median(IEnumerable<float> values) { var l = values.OrderBy(v => v).ToList(); return l[l.Count / 2]; }

        /// <summary>The sighting to send a reviewer to: in the view that has the most of them, the one nearest their middle.</summary>
        static Sight Middle(List<Sight> list)
        {
            var most = list.GroupBy(s => s.View).OrderByDescending(g => g.Count()).First().ToList();
            var mid = most.Aggregate(Vector3.zero, (sum, s) => sum + s.Way).normalized;
            return most.OrderByDescending(s => Vector3.Dot(s.Way, mid)).First();
        }

        static string Where(Sight s) { int f = FaceOf(s.Way, out var px); return $"{Views[s.View].Name} {Faces[f].Name} px ({px.x}, {px.y}), {s.Far:0.0} m away at ({N(s.At.x)}, {N(s.At.y)}, {N(s.At.z)})"; }
        static string N(float v) => (Mathf.Abs(v) < 0.005f ? 0f : v).ToString("0.00", CultureInfo.InvariantCulture);
        static string Name(string key) { int bar = key.IndexOf('|'); return key.Substring(0, bar) + " [" + key.Substring(bar + 1) + "]"; }

        /// <summary>One entry for all whose names differ only in their numbers (Banner_1, Banner_2): the first of them, a word
        /// on how many more there are, and the rays of all together.</summary>
        static List<(T First, string More, int Rays)> Kinds<T>(IEnumerable<T> list, Func<T, string> key, Func<T, int> rays) =>
            list.GroupBy(x => Regex.Replace(key(x), @"-?\d+(\.\d+)?", "#")).Select(g => (g.First(), g.Count() == 1 ? "" : $" and {g.Count() - 1} like it", g.Sum(rays))).ToList();

        static void Report(string id, string dir, Solid solid, int rays, int parts, int triangles, int[,] open, int[,] cast, Dictionary<string, List<Sight>> see,
            Dictionary<string, List<Sight>> thin, Dictionary<string, List<Sight>> near, Dictionary<string, List<Sight>> far, Dictionary<string, List<Sight>> plain, List<string> broken)
        {
            float all = rays * Views.Length / 100f;
            string Share(int n) => n < all * 0.01f ? "<0.01%" : (n / all).ToString("0.00", CultureInfo.InvariantCulture) + "%";
            var sb = new StringBuilder(); var json = new JObj();
            sb.AppendLine($"{id}: {rays} rays a viewpoint ({string.Join(", ", Views.Select(v => v.Name))}) through {parts} renderers, {triangles} triangles. Metres, map axes; px as in the 1024 px faces.");
            sb.AppendLine("Shares are of all rays, so of everything there is to see. The full lists are in rays.json.");
            json["map"] = id; json["raysPerView"] = (double)rays; json["renderers"] = (double)parts; json["triangles"] = (double)triangles;

            // ---- directions with no surface at all
            sb.AppendLine().AppendLine("OPEN: rays that meet no surface (sky, or a gap; compare the -holes pictures)");
            var opened = new JObj(); json["open"] = opened;
            for (int v = 0; v < Views.Length; v++)
            {
                var o = new JObj(); opened[Views[v].Name] = o; sb.Append($"  {Views[v].Name,-7}");
                for (int f = 0; f < Faces.Length; f++) { double p = 100.0 * open[v, f] / cast[v, f]; o[Faces[f].Name] = Math.Round(p, 2); sb.Append($" {Faces[f].Name} {p.ToString("0.0", CultureInfo.InvariantCulture)}%"); }
                sb.AppendLine();
            }

            // ---- see-through
            var backs = see.Select(k => (k.Key, k.Value, Mid: Middle(k.Value))).OrderByDescending(k => k.Value.Count).ToList();
            sb.AppendLine().AppendLine($"SEE-THROUGH: {backs.Count} objects whose undrawn back is the first thing on a ray");
            foreach (var (k, more, n) in Kinds(backs, k => k.Key, k => k.Value.Count).OrderByDescending(k => k.Rays).Take(12))
                sb.AppendLine($"  {Share(n),7}  {Name(k.Key)}{more}: {Where(k.Mid)}; behind it {k.Mid.Behind}{(float.IsInfinity(k.Mid.Gap) ? "" : $", {N(k.Mid.Gap)} m further")}");
            json["seeThrough"] = backs.Select(k => (object)Line(k.Key, k.Value, k.Mid, o => { o["behind"] = k.Mid.Behind; if (!float.IsInfinity(k.Mid.Gap)) o["behindBy"] = Math.Round(k.Mid.Gap, 3); })).ToList();

            // ---- flicker. A 32-bit reversed depth buffer tells surfaces apart that are a few hundredths of a millimetre from
            // each other in a room, so only those that share a plane flicker; the rest of the 3 mm are listed as close.
            bool Shares(Sight s) => s.Gap < Mathf.Max(0.0001f, s.Far * 1e-5f);
            // Two sheets that look alike hide it, so those come after the ones that differ, by material or by colour.
            var pairs = thin.Select(k => (k.Key, k.Value, Same: k.Value.Count(Shares), Shows: k.Value.Count(s => s.Unlike) * 10 > k.Value.Count, Mid: Middle(Best(k.Value))))
                .OrderByDescending(k => k.Same > 0).ThenByDescending(k => k.Shows).ThenByDescending(k => k.Value.Count).ToList();
            List<Sight> Best(List<Sight> l) { foreach (var some in new[] { l.Where(s => Shares(s) && s.Unlike), l.Where(Shares), l.Where(s => s.Unlike) }) if (some.Any()) return some.ToList(); return l; }
            sb.AppendLine().AppendLine($"FLICKER: {pairs.Count(p => p.Same > 0)} pairs of surfaces share a plane, both drawn ({pairs.Count(p => p.Same > 0 && p.Shows)} of them look different there, so it can show); {pairs.Count(p => p.Same == 0)} more pairs within 3 mm");
            foreach (var (k, more, n) in Kinds(pairs, k => k.Key, k => k.Value.Count).Take(12))
            {
                var two = k.Key.Split('|');
                sb.AppendLine($"  {Share(n),7}  {(k.Same > 0 ? "one plane" : $"{(k.Mid.Gap * 1000).ToString("0.0", CultureInfo.InvariantCulture)} mm apart")}{(k.Shows ? "" : ", alike")}: {two[0]} and {(two[1] == two[0] ? "itself" : two[1])}{(more == "" ? "" : "," + more)}: {Where(k.Mid)}");
            }
            json["flicker"] = pairs.Select(k => (object)Line(k.Key, k.Value, k.Mid, o => { o["onePlane"] = (double)k.Same; o["lookDifferent"] = k.Shows; o["gapMm"] = Math.Round(Median(k.Value.Select(s => s.Gap)) * 1000, 3); })).ToList();

            // ---- materials
            sb.AppendLine().AppendLine($"MATERIALS: {(broken.Count == 0 ? "every renderer has its mesh, material, shader and textures" : $"{broken.Count} faults")}");
            foreach (var b in broken.Take(12)) sb.AppendLine("  " + b);
            json["materials"] = broken.Cast<object>().ToList();
            var flat = plain.Select(k => (k.Key, k.Value, Mid: Middle(k.Value))).OrderByDescending(k => k.Value.Count).ToList();
            sb.AppendLine($"  One plain colour, no texture: {Share(flat.Sum(k => k.Value.Count))} of the view. The largest:");
            foreach (var (k, more, n) in Kinds(flat, k => k.Key, k => k.Value.Count).OrderByDescending(k => k.Rays).Take(6)) sb.AppendLine($"  {Share(n),7}  {Name(k.Key)}{more}: {Where(k.Mid)}");
            json["plain"] = flat.Select(k => (object)Line(k.Key, k.Value, k.Mid, null)).ToList();

            // ---- textures
            var skins = solid.Skins.GroupBy(s => s.Part.Name + "|" + s.Name).ToDictionary(g => g.Key, g => g.First());
            string Tex(string key) { var t = skins[key].Tex; return $"{t.name} {t.width}x{t.height}{(t.filterMode == FilterMode.Point ? ", pixel art" : "")}"; }
            JObj Fine(string key, List<Sight> list, Sight mid) => Line(key, list, mid, o =>
            {
                o["texture"] = Tex(key); o["pxPerMetre"] = Math.Round(Median(list.Select(s => s.Px)), 1); o["pxPerDegree"] = Math.Round(Median(list.Select(s => s.PerDegree)), 2);
                o["stretch"] = Math.Round(Median(list.Select(s => s.Stretch)), 2); o["screenPxPerPixel"] = Math.Round(Median(list.Select(s => s.Blow)), 2);
            });
            bool Counts(int n) => n >= all * 0.05f;   // a twentieth of a percent of the view; less is in the json only
            var close = near.Select(k => (k.Key, k.Value, Blow: Median(k.Value.Select(s => s.Blow)), Stretch: Median(k.Value.Select(s => s.Stretch)))).OrderByDescending(k => k.Blow).ToList();
            sb.AppendLine().AppendLine($"TEXTURES nearer than {Nearby:0} m, at their full size: half of what is seen has {(close.Count == 0 ? 0 : Median(near.Values.SelectMany(l => l.Select(s => s.Px)))):0} px/m or more.");
            sb.AppendLine("  Blurriest, as screen pixels to one texture pixel on 1080 lines (twice that at quality 2 for a texture with mipmaps):");
            foreach (var (k, more, n) in Kinds(close, k => k.Key, k => k.Value.Count).Where(k => Counts(k.Rays)).Take(10))
                sb.AppendLine($"  x{k.Blow.ToString("0.0", CultureInfo.InvariantCulture),-5} {Median(k.Value.Select(s => s.Px)),4:0} px/m, {Share(n)}  {Name(k.Key)}{more}, {Tex(k.Key)}: {Where(Middle(k.Value))}");
            var pulled = Kinds(close.Where(k => k.Stretch >= 3).OrderByDescending(k => k.Stretch), k => k.Key, k => k.Value.Count).Where(k => Counts(k.Rays)).ToList();
            sb.AppendLine($"  Stretched 3 to 1 or more:{(pulled.Count == 0 ? " none" : "")}");
            foreach (var (k, more, n) in pulled.Take(8))
                sb.AppendLine($"  {(k.Stretch > 900 ? "one pixel runs its whole length" : $"{k.Stretch.ToString("0.0", CultureInfo.InvariantCulture)} to 1")}, {Median(k.Value.Select(s => s.Px)):0} px/m, {Share(n)}  {Name(k.Key)}{more}, {Tex(k.Key)}: {Where(Middle(k.Value))}");
            json["textures"] = close.Select(k => (object)Fine(k.Key, k.Value, Middle(k.Value))).ToList();

            // A texture laid on far finer one way than the other says so: a planet's rings have a line of pixels across them.
            string Other(List<Sight> l) => Median(l.Select(s => s.Stretch)) < 3 ? "" : $" ({Median(l.Select(s => s.Finer)).ToString("0.0", CultureInfo.InvariantCulture)} the other way)";
            var backdrop = far.Select(k => (k.Key, k.Value, Deg: Median(k.Value.Select(s => s.PerDegree)))).OrderBy(k => k.Deg).ToList();
            sb.AppendLine().AppendLine($"BACKDROP, {Nearby:0} m and further: texture pixels a degree at full size, coarsest first (a 1080 line screen shows 16)");
            foreach (var (k, more, n) in Kinds(backdrop, k => k.Key, k => k.Value.Count).Where(k => Counts(k.Rays)).Take(12))
                sb.AppendLine($"  {k.Deg.ToString("0.0", CultureInfo.InvariantCulture),5} px/deg{Other(k.Value)}, {Share(n)}  {Name(k.Key)}{more}, {Tex(k.Key)}: {Where(Middle(k.Value))}");
            json["backdrop"] = backdrop.Select(k => (object)Fine(k.Key, k.Value, Middle(k.Value))).ToList();

            File.WriteAllText(Path.Combine(dir, "rays.txt"), sb.ToString());
            File.WriteAllText(Path.Combine(dir, "rays.json"), Json.Write(json));
            Debug.Log($"[audit] {id}: see-through {backs.Count}, one plane {pairs.Count(p => p.Same > 0)}, broken {broken.Count}; open " +
                      string.Join("; ", Views.Select((v, i) => v.Name + string.Concat(Faces.Select((f, j) => $" {f.Name} {100.0 * open[i, j] / cast[i, j]:0.0}%")))));

            JObj Line(string key, List<Sight> list, Sight mid, Action<JObj> more)
            {
                var o = new JObj(); int f = FaceOf(mid.Way, out var px); var names = key.Split('|');
                o["object"] = names[0]; o[names[1].Contains(" [") ? "and" : "material"] = names[1];   // a pair names two objects
                o["share"] = Math.Round(list.Count / all, 3); o["rays"] = (double)list.Count;
                o["view"] = Views[mid.View].Name; o["face"] = Faces[f].Name; o["px"] = new List<object> { (double)px.x, (double)px.y };
                o["at"] = V(mid.At, 2); o["direction"] = V(mid.Way, 3); o["distance"] = Math.Round(mid.Far, 2);
                o["nearest"] = Math.Round(list.Min(s => s.Far), 2);
                more?.Invoke(o);
                return o;
            }
        }

        static List<object> V(Vector3 v, int digits) => new List<object> { Math.Round(v.x, digits), Math.Round(v.y, digits), Math.Round(v.z, digits) };

        // =========================================================================================== motion
        /// <summary>
        /// Every clip under the map, played through its whole loop on a hidden copy. For each: the closest it comes to the
        /// table's axis (at any height, and below the players' 2.6 m), the box it sweeps, whether it is outside the room's
        /// outline, how near it comes to the room's shell and to anything else that stands still, how far apart its end and its
        /// start are, and which end goes first. Distances to the shell and the rest are from the moving mesh's corners.
        /// </summary>
        static void Motion(string id, Transform root, BaseBar bar, string dir)
        {
            var rows = new List<string[]>();
            var notes = new List<string>();
            var clips = MapAnim.Clips(root);
            string Moves(AnimationClip c) => string.Concat(MapAnim.Curves(c).Select(k => k.property)).Contains("m_LocalPosition") ? "position" : "";
            using (var solid = new Solid(root, null, bar.CullingMask))
            {
                // What travels is nobody's obstacle; what only turns where it stands (kelp, a sign) is, for the others.
                bool Under(Part p, GameObject owner) => p.R.transform.IsChildOf(owner.transform);
                foreach (var p in solid.Parts) if (clips.Any(c => Moves(c.clip) != "" && Under(p, c.owner))) p.Body.enabled = false;
                var room = Outline(solid, out float floor, out float roof);
                foreach (var (owner, clip) in clips)
                {
                    var own = solid.Parts.Where(p => p.Body.enabled && Under(p, owner)).ToList();
                    foreach (var p in own) p.Body.enabled = false;
                    Physics.SyncTransforms();
                    var shell = new Clear(Solid.Shell); var rest = new Clear(Solid.Things);
                    int inside = 0, corners = 0; float ahead = 0, behind = 0, way = 0, worst = 1; Vector3? was = null; int stride = 1;
                    var path = MapAnim.Follow(owner, clip, root, Mathf.Min(MapAnim.Samples(clip), 480), bar.BodyTop, (s, time, bodies) =>
                    {
                        if (s == 0) stride = Mathf.Max(1, bodies.Sum(b => b.Now.Length) / 400);
                        var mid = Vector3.zero; int n = 0;
                        foreach (var b in bodies)
                            for (int i = 0; i < b.Now.Length; i += stride)
                            {
                                var p = b.Now[i]; mid += p; n++; corners++;
                                if (room != null && p.y > floor && p.y < roof && Inside(room, p)) inside++;
                                shell.Try(p, time); rest.Try(p, time);
                            }
                        if (n == 0) return;
                        mid /= n;
                        if (was.HasValue)
                        {
                            var step = mid - was.Value; float far = step.magnitude; way += far;
                            float along = far > 1e-5f ? Vector3.Dot(step / far, root.InverseTransformDirection(bodies[0].At.forward)) : 0;
                            if (along > 0) ahead += far; else behind += far;
                            worst = Mathf.Min(worst, Mathf.Abs(along));
                        }
                        was = mid;
                    });
                    foreach (var p in own) p.Body.enabled = true;
                    Physics.SyncTransforms();
                    shell.Name(solid); rest.Name(solid);

                    if (!path.Meshes) { notes.Add($"{path.Owner}: moves no mesh"); continue; }
                    var pins = MapAnim.Pins(owner, clip);
                    if (pins.Count > 0) notes.Add($"PINNED {path.Owner}: {string.Join("; ", pins)}");
                    if (path.NearLow < bar.BodyRing) notes.Add($"IN THE PLAYERS' RING {path.Owner}: {path.NearLow:0.00} m from the axis at ({N(path.NearLowAt.x)}, {N(path.NearLowAt.y)}, {N(path.NearLowAt.z)}), {path.NearLowTime:0.0} s");
                    float slip = Mathf.Acos(Mathf.Clamp01(worst)) * Mathf.Rad2Deg;
                    var lo = path.Swept.min; var hi = path.Swept.max;
                    rows.Add(new[]
                    {
                        path.Owner, $"{path.Length:0.0}", path.Samples.ToString(),
                        $"{path.Near:0.00} at ({N(path.NearAt.x)}, {N(path.NearAt.y)}, {N(path.NearAt.z)}), {path.NearTime:0.0} s", float.IsInfinity(path.NearLow) ? "never" : $"{path.NearLow:0.00}",
                        $"x {lo.x:0.0} to {hi.x:0.0}, y {lo.y:0.0} to {hi.y:0.0}, z {lo.z:0.0} to {hi.z:0.0}",
                        room == null ? "-" : inside == 0 ? "outside" : inside == corners ? "inside" : "both", shell.ToString(), rest.ToString(), $"{Seam(clip):0.00}",
                        way < 2f ? "-" : slip > 60 ? "turns over or slides" : ahead < way * 0.01f ? $"-z, within {slip:0} deg" : behind < way * 0.01f ? $"+z, within {slip:0} deg" : $"either: -z for {100 * behind / way:0}%",
                    });
                }
                var sb = new StringBuilder();
                sb.AppendLine($"{id}: {rows.Count} moving props, each played through its whole loop. Metres, map axes: 0,0,0 is the table's centre on the floor.");
                sb.AppendLine($"The players' ring: {bar.BodyRing} m round the table's axis, below {bar.BodyTop} m. " + (room == null ? "No Static/Shell group, so no room outline." :
                    $"The room: the outline of Static/Shell from above (x {room.Min(p => p.x):0.0} to {room.Max(p => p.x):0.0}, z {room.Min(p => p.y):0.0} to {room.Max(p => p.y):0.0}), y {floor:0.0} to {roof:0.0}."));
                sb.AppendLine(notes.Count == 0 ? "Nothing enters the ring. No clip holds a channel away from the object's own value." : string.Join("\n", notes));
                int still = notes.Count(n => n.EndsWith(": moves no mesh")), ring = notes.Count(n => n.StartsWith("IN THE PLAYERS' RING ")), pinned = notes.Count(n => n.StartsWith("PINNED "));
                sb.AppendLine($"Looked at {clips.Count()} clip(s): {rows.Count} followed, {still} without a mesh of their own, {ring} in the players' ring, {pinned} pinned.");   // the last word of the look: a report without it broke off
                if (rows.Count > 0)
                {
                    rows = rows.OrderBy(r => float.Parse(r[3].Split(' ')[0], CultureInfo.InvariantCulture)).ToList();
                    rows.Insert(0, new[] { "object", "loop s", "samples", "closest to the table's axis", "below " + bar.BodyTop, "sweeps", "room", "nearest of the shell", "nearest other thing", "end to start", "goes first" });
                    var wide = Enumerable.Range(0, rows[0].Length).Select(c => rows.Max(r => r[c].Length)).ToArray();
                    sb.AppendLine();
                    foreach (var r in rows) sb.AppendLine(string.Join("  ", r.Select((c, i) => c.PadRight(wide[i]))).TrimEnd());
                }
                File.WriteAllText(Path.Combine(dir, "motion.txt"), sb.ToString());
                Debug.Log($"[audit] {id}: motion\n{sb}");
            }
        }

        /// <summary>The closest a set of points comes to the colliders on a layer: found by asking, for each point, whether
        /// anything is nearer than the best so far.</summary>
        sealed class Clear
        {
            readonly int layers; float gap = 60f, when; Vector3 at; string with;
            public Clear(int layers) { this.layers = layers; }
            public void Try(Vector3 p, float time)
            {
                if (gap < 0.0005f || !Physics.CheckSphere(p, gap * 0.998f, layers)) return;
                float lo = 0, hi = gap;
                for (int i = 0; i < 14; i++) { float mid = (lo + hi) / 2; if (Physics.CheckSphere(p, mid, layers)) hi = mid; else lo = mid; }
                gap = hi; at = p; when = time;
            }
            public void Name(Solid solid)
            {
                var hit = gap < 60f ? Physics.OverlapSphere(at, gap * 1.001f + 0.001f, layers).FirstOrDefault() : null;
                with = hit ? solid.Of(hit.GetInstanceID()).R.name : null;
            }
            public override string ToString() => with == null ? "over 60" : $"{gap:0.00} {with}, {when:0.0} s";
        }

        /// <summary>The shell seen from above, as a convex outline (x and z), and its height. Null without a shell.</summary>
        static List<Vector2> Outline(Solid solid, out float floor, out float roof)
        {
            var points = new List<Vector2>(); floor = float.MaxValue; roof = float.MinValue;
            foreach (var t in solid.Tris)
            {
                if (!solid.Skins[t.Skin].Part.Shell) continue;
                foreach (var p in new[] { t.A, t.B, t.C }) { points.Add(new Vector2(p.x, p.z)); floor = Mathf.Min(floor, p.y); roof = Mathf.Max(roof, p.y); }
            }
            if (points.Count == 0) return null;
            points = points.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToList();
            List<Vector2> Half(IEnumerable<Vector2> from)
            {
                var h = new List<Vector2>();
                foreach (var p in from) { while (h.Count > 1 && Side(h[h.Count - 2], h[h.Count - 1], p) <= 0) h.RemoveAt(h.Count - 1); h.Add(p); }
                h.RemoveAt(h.Count - 1);
                return h;
            }
            return Half(points).Concat(Half(Enumerable.Reverse(points))).ToList();
        }
        static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        static bool Inside(List<Vector2> outline, Vector3 p)
        {
            for (int i = 0; i < outline.Count; i++) if (Side(outline[i], outline[(i + 1) % outline.Count], new Vector2(p.x, p.z)) < 0) return false;
            return true;
        }

        /// <summary>How far the object jumps when the loop starts again.</summary>
        static float Seam(AnimationClip clip)
        {
            float most = 0;
            foreach (var g in MapAnim.Curves(clip).Where(c => c.property.StartsWith("m_LocalPosition")).GroupBy(c => c.path))
                most = Mathf.Max(most, Mathf.Sqrt(g.Sum(c => Mathf.Pow(c.curve.Evaluate(clip.length) - c.curve.Evaluate(0), 2))));
            return most;
        }
    }
}
