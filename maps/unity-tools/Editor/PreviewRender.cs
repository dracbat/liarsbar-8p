// PreviewRender: pictures of a map from the game's own viewpoints (design 4.3), so a layout can be reviewed without
// launching the game.
//
//   -executeMethod LB8P.PreviewRender.Batch -maps <id,id> [-out <dir>]      (batchmode WITH a GPU: no -nographics)
//   LB8P.PreviewRender.Render "<id>" "<out dir>"                            (an open editor, e.g. through the bridge)
//   LB8P.PreviewRender.Thumb "<id>" "<jpg>" "<w>" "<h>" "<x y z yaw pitch fov>"   (world pose; the picker's picture)
//
// Views (the base bar's data, BaseBars/<bar>.json, map-local around the table):
//   seat1..seat8   the 8 seats on the ring, eye 1.31 m up at r 1.15 m (the game's seat vcams sit at r 1.0-1.16,
//                  y 1.311, pitch 0), looking level at the table's centre; seat1 at +Z, then every 45 deg towards +X
//   waiting        the WaitingCamera's position, aimed at the table top
//   waiting-logged the WaitingCamera exactly as the spike logged it (yaw/pitch), in case it does not aim at the table
//   overview, spec-*  the base's overview and spectator cameras (corridor ones), aimed at the table top
// Plus contact-sheet.png (4 columns, in the order of views.txt) and views.txt with each view's mean luminance.
//
// The camera is an HDRP camera with the game's culling mask and volume mask, SMAA, 60 deg vertical FOV. Automatic
// exposure is made instant (adaptation Fixed) by a temporary override volume and each view is rendered a few times so
// it settles; particle systems are simulated so flames show. The bar's own post (tonemapping, bloom) is not in the
// scene: a map may add an EditorOnly volume that approximates it (stripped from builds).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LB8P
{
    public static class PreviewRender
    {
        public const float SeatRadius = 1.15f, EyeY = 1.311f, Fov = 60f;
        public const int W = 1280, H = 720, Warm = 6, Cols = 4, CellDiv = 4;

        public static void Batch() => Cli.Run("preview", () =>
        {
            foreach (var id in MapValidate.Ids(Cli.Arg("maps"))) Render(id, Cli.Arg("out") ?? $"Build/previews/{id}");
            return true;
        });

        public sealed class View { public string Name; public Vector3 Pos; public Quaternion Rot; }

        /// <summary>The viewpoints in world space for a map whose scene is open.</summary>
        public static List<View> Views(MapDef def, Transform root)
        {
            var bar = BaseBar.Load(def.Base);
            var list = new List<View>();
            var tableTop = root.TransformPoint(new Vector3(0, bar.TopY, 0));
            for (int i = 0; i < 8; i++)
            {
                var p = root.TransformPoint(Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, EyeY, SeatRadius));
                var look = root.TransformPoint(new Vector3(0, EyeY, 0)) - p;
                list.Add(new View { Name = $"seat{i + 1}", Pos = p, Rot = Quaternion.LookRotation(look) });
            }
            foreach (var c in bar.Cameras)
            {
                if (c.Kind != "waiting" && !(c.Corridor && (c.Kind == "spectator" || c.Kind == "overview"))) continue;
                var p = root.TransformPoint(c.Local);
                string n = c.Kind == "waiting" ? "waiting" : c.Kind == "overview" ? "overview" : "spec-" + new string(c.Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant().Replace("speccams", "").Replace("virtualcamera", "vc");
                list.Add(new View { Name = n, Pos = p, Rot = Quaternion.LookRotation(tableTop - p) });
                if (c.Kind == "waiting")
                    list.Add(new View { Name = "waiting-logged", Pos = p, Rot = root.rotation * Quaternion.Euler(c.Pitch, c.Yaw, 0) });
            }
            return list;
        }

        public static void Render(string id, string outDir)
        {
            var def = MapDef.Load(id);
            var root = OpenRoot(def);
            Directory.CreateDirectory(outDir);
            var views = Views(def, root);
            var sb = new StringBuilder();
            sb.AppendLine($"{id}: {views.Count} views, {W}x{H}, vertical FOV {Fov}, {DateTime.UtcNow:u}");
            var cells = new List<Texture2D>();
            using (new Session(root))
            {
                foreach (var v in views)
                {
                    var tex = Shoot(v.Pos, v.Rot, W, H, Fov);
                    File.WriteAllBytes(Path.Combine(outDir, v.Name + ".png"), tex.EncodeToPNG());
                    sb.AppendLine($"{v.Name,-16} pos {v.Pos.ToString("F2")} yaw {v.Rot.eulerAngles.y:0.0} pitch {v.Rot.eulerAngles.x:0.0}  mean luminance {Mean(tex):0.000}");
                    cells.Add(Down(tex, CellDiv));
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            int cw = W / CellDiv, ch = H / CellDiv, rows = (cells.Count + Cols - 1) / Cols;
            var sheet = new Texture2D(cw * Cols, ch * rows, TextureFormat.RGB24, false);
            var bg = Enumerable.Repeat(new Color32(12, 12, 14, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(bg);
            for (int i = 0; i < cells.Count; i++)
            {
                int x = (i % Cols) * cw, y = (rows - 1 - i / Cols) * ch;
                sheet.SetPixels32(x, y, cw, ch, cells[i].GetPixels32());
                UnityEngine.Object.DestroyImmediate(cells[i]);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "contact-sheet.png"), sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            sb.AppendLine("contact-sheet.png: the views above, left to right, top to bottom");
            File.WriteAllText(Path.Combine(outDir, "views.txt"), sb.ToString());
            Debug.Log($"[preview] {id}: {views.Count} views and a contact sheet in {outDir}\n{sb}");
        }

        /// <summary>A JPG of one pose (world x y z, yaw, pitch, vertical fov), kept under 150 KB (the registry's limit) by
        /// lowering the quality.</summary>
        public static void Thumb(string id, string jpgPath, string w, string h, string pose)
        {
            var def = MapDef.Load(id);
            var root = OpenRoot(def);
            var f = pose.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            int iw = int.Parse(w), ih = int.Parse(h);
            Texture2D tex;
            using (new Session(root)) tex = Shoot(new Vector3(f[0], f[1], f[2]), Quaternion.Euler(f[4], f[3], 0), iw, ih, f.Length > 5 ? f[5] : Fov);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jpgPath)));
            byte[] jpg = null;
            for (int q = 90; q >= 40; q -= 5) { jpg = tex.EncodeToJPG(q); if (jpg.Length <= 150 * 1024) break; }
            File.WriteAllBytes(jpgPath, jpg);
            File.WriteAllBytes(Path.ChangeExtension(jpgPath, ".png"), tex.EncodeToPNG());
            Debug.Log($"[preview] {id}: thumbnail {jpgPath} {iw}x{ih}, {jpg.Length} bytes, mean luminance {Mean(tex):0.000}");
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static Transform OpenRoot(MapDef def)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != def.Scene) scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == def.Root);
            if (!root) throw new Exception($"{def.Scene} has no root {def.Root}");
            return root.transform;
        }

        /// <summary>Instant exposure adaptation and simulated particles while the views render; undone on dispose.</summary>
        sealed class Session : IDisposable
        {
            readonly GameObject vol; readonly VolumeProfile prof;
            public Session(Transform root)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                var ex = prof.Add<Exposure>(false);
                ex.adaptationMode.Override(AdaptationMode.Fixed);
                vol = new GameObject("_preview_volume") { hideFlags = HideFlags.HideAndDontSave };
                var v = vol.AddComponent<Volume>();
                v.isGlobal = true; v.priority = 10000f; v.sharedProfile = prof;
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.gameObject.activeInHierarchy) ps.Simulate(2.5f, true, true);
            }
            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(vol);
                UnityEngine.Object.DestroyImmediate(prof);
            }
        }

        public static Texture2D Shoot(Vector3 pos, Quaternion rot, int w, int h, float fov)
        {
            var go = new GameObject("_preview_camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.volumeLayerMask = 1;
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            cam.cullingMask = 117;   // the game camera's culling mask (BaseBars/Underground.json)
            cam.fieldOfView = fov; cam.nearClipPlane = 0.03f; cam.farClipPlane = 1000f;
            go.transform.SetPositionAndRotation(pos, rot);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                for (int i = 0; i < Warm; i++) cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
            }
            finally
            {
                RenderTexture.active = active;
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
            return tex;
        }

        static float Mean(Texture2D t)
        {
            var px = t.GetPixels32(); double s = 0;
            for (int i = 0; i < px.Length; i += 7) s += (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / 255.0;
            return (float)(s / ((px.Length + 6) / 7));
        }

        static Texture2D Down(Texture2D t, int f)
        {
            int w = t.width / f, h = t.height / f;
            var src = t.GetPixels32(); var dst = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int j = 0; j < f; j++) for (int i = 0; i < f; i++) { var c = src[(y * f + j) * t.width + x * f + i]; r += c.r; g += c.g; b += c.b; }
                    int n = f * f; dst[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            var o = new Texture2D(w, h, TextureFormat.RGB24, false);
            o.SetPixels32(dst); o.Apply();
            return o;
        }
    }
}
