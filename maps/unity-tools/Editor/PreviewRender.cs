// PreviewRender: pictures of a map from the game's own viewpoints (design 4.3), so a layout can be reviewed without
// launching the game.
//
//   -executeMethod LB8P.PreviewRender.Batch -maps <id,id> [-out <dir>] [-options "<k=v ...>"]  (batchmode WITH a GPU)
//   LB8P.PreviewRender.Render "<id>" "<out dir>"                     (an open editor, e.g. through the bridge)
//   LB8P.PreviewRender.RenderWith "<id>" "<out dir>" "<options>"     (the options below)
//   LB8P.PreviewRender.Thumb "<id>" "<jpg>" "<w>" "<h>" "<x y z yaw pitch fov>"   (world pose; the picker's picture)
//
// Views (the base bar's data, BaseBars/<bar>.json, map-local around the table):
//   seat1..seat8   the 8 seats on the ring, from the usual seat camera measured in the game (MapIntro.SeatCamera: 1.48 m
//                  out, 1.56 m up), looking level at the table's centre; seat1 at +Z, then every 45 deg towards +X
//   waiting        what the game shows while it waits for the first claim: the definition's cameras.waiting marker
//                  (the loader moves the WaitingCamera there; that vcam has no look-at, so the marker's rotation is
//                  the view), else the WaitingCamera's own logged pose, which faces the bar's sign wall (+X)
//   waiting-stock  the logged pose, when a marker replaces it
//   overview, spec-*  the base's overview and spectator cameras (corridor ones), aimed at the table top
//   *-apv          the seats, overview and waiting again with the players' indirect light switched off and the rig's
//                  ApvOnly group on: the game at quality 0 and 3, where the bar's probe volumes light the players
//                  (black at a map's exposure) and the map's light probes never reach them (the normal views have
//                  ApvOnly off and the map's probes on, as the game at quality 1 and 2)
// Plus contact-sheet.png (4 columns, in the order of views.txt) and views.txt with each view's mean luminance.
//
// Stand-in players (editor-only, never saved): 8 grey figures on the seat ring, each with a card fan, on the game
// characters' rendering layers (body and head 265, cards 257), so the pictures show how the players' rig lights them.
// The seat being viewed hides its own figure. A map that names a chair (maps:chairs) gets it at all 8 seats, where the
// mod stands it behind the most common seated character (MapChair.PreviewChairs), on the game chair's layers.
//
// The camera is an HDRP camera with the game's culling mask and volume mask, SMAA, 60 deg vertical FOV. The map's
// own Volume sets the exposure (it owns it); automatic adaptation, if a map used it, is made instant. The quality
// level is set to 2 (Balanced: legacy light probes, as the game at quality 1 and 2) while the views render, then put
// back. Each view renders a few times so it settles; particle systems are simulated so flames show. The bar's own
// post is not in the scene: a map may add an EditorOnly volume that approximates it (stripped from builds).
//
// Options (RenderWith, space-separated): ev=<n> (a calibration run: Fixed exposure over the map's), players=off,
// apv=off, views=<name,name> (only these), q=<level>.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LB8P
{
    public static class PreviewRender
    {
        public const float SeatRadius = MapIntro.SeatRadius, EyeY = MapIntro.SeatEye, Fov = 60f, FigureRadius = 1.5f;
        public const int W = 1280, H = 720, Warm = 6, Cols = 4, CellDiv = 4;

        public static void Batch() => Cli.Run("preview", () =>
        {
            foreach (var id in MapValidate.Ids(Cli.Arg("maps"))) RenderWith(id, Cli.Arg("out") ?? $"Build/previews/{id}", Cli.Arg("options") ?? "");
            return true;
        });

        public sealed class View { public string Name; public Vector3 Pos; public Quaternion Rot; public int Seat = -1; }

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
                list.Add(new View { Name = $"seat{i + 1}", Pos = p, Rot = Quaternion.LookRotation(look), Seat = i });
            }
            foreach (var c in bar.Cameras)
            {
                if (c.Kind != "waiting" && !(c.Corridor && (c.Kind == "spectator" || c.Kind == "overview"))) continue;
                var p = root.TransformPoint(c.Local);
                if (c.Kind == "waiting")
                {
                    var logged = root.rotation * Quaternion.Euler(c.Pitch, c.Yaw, 0);
                    var marker = def.WaitingAnchor != null ? root.Find(def.WaitingAnchor) : null;
                    if (marker)
                    {
                        list.Add(new View { Name = "waiting", Pos = marker.position, Rot = marker.rotation });
                        list.Add(new View { Name = "waiting-stock", Pos = p, Rot = logged });
                    }
                    else list.Add(new View { Name = "waiting", Pos = p, Rot = logged });
                    continue;
                }
                string n = c.Kind == "overview" ? "overview" : "spec-" + new string(c.Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant().Replace("speccams", "").Replace("virtualcamera", "vc");
                list.Add(new View { Name = n, Pos = p, Rot = Quaternion.LookRotation(tableTop - p) });
            }
            return list;
        }

        public static void Render(string id, string outDir) => RenderWith(id, outDir, "");

        public static void RenderWith(string id, string outDir, string options)
        {
            var o = Options(options);
            var def = MapDef.Load(id);
            var root = OpenRoot(def);
            Directory.CreateDirectory(outDir);
            var views = Views(def, root);
            if (o.TryGetValue("views", out var only))
            {
                var keep = only.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                views = views.Where(v => keep.Contains(v.Name)).ToList();
            }
            bool players = !(o.TryGetValue("players", out var pv) && pv == "off");
            bool apv = players && !(o.TryGetValue("apv", out var av) && av == "off");
            float? ev = o.TryGetValue("ev", out var evs) ? float.Parse(evs, CultureInfo.InvariantCulture) : (float?)null;
            int q = o.TryGetValue("q", out var qs) ? int.Parse(qs, CultureInfo.InvariantCulture) : 2;

            var vol = MapLook.MainVolume(root);
            float mapEv = vol ? MapLook.FixedEV(vol.sharedProfile) : float.NaN;
            var sb = new StringBuilder();
            sb.AppendLine($"{id}: {W}x{H}, vertical FOV {Fov}, {DateTime.UtcNow:u}");
            sb.AppendLine($"exposure: {(ev.HasValue ? $"Fixed {ev.Value:0.00} EV (calibration override)" : float.IsNaN(mapEv) ? "the map's (not Fixed)" : $"the map's own, Fixed {mapEv:0.00} EV")}; " +
                          $"quality level {q}; stand-in players {(players ? "on" : "off")}{(apv ? "; *-apv: the players' indirect light off (the game at quality 0 and 3)" : "")}");

            var cells = new List<Texture2D>();
            int qWas = QualitySettings.GetQualityLevel();
            Figures figures = null;
            List<GameObject> chairs = null;
            // The rig's APV-only group: off for the normal views (the map's probes light the players, as at quality 1
            // and 2), on for the *-apv views (as the loader does at quality 0 and 3). Put back afterwards.
            var apvGroup = root.Find(MapLook.ApvOnlyGroup);
            bool apvWas = apvGroup && apvGroup.gameObject.activeSelf;
            try
            {
                if (q >= 0 && q < QualitySettings.names.Length && q != qWas) QualitySettings.SetQualityLevel(q, true);
                if (players) figures = new Figures(root);
                chairs = MapChair.PreviewChairs(def, root);
                sb.AppendLine($"chairs: {(chairs != null ? $"{string.Join(", ", def.Chair.Names)} at the 8 seats" : def.Chair != null ? $"{def.Chair.Prefab} NOT FOUND, none drawn" : "the game's (not drawn)")}");
                if (apvGroup) apvGroup.gameObject.SetActive(false);
                using (var s = new Session(root, ev))
                {
                    void One(View v, string name)
                    {
                        figures?.Hide(v.Seat);
                        var tex = Shoot(v.Pos, v.Rot, W, H, Fov);
                        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                        sb.AppendLine($"{name,-16} pos {v.Pos.ToString("F2")} yaw {v.Rot.eulerAngles.y:0.0} pitch {v.Rot.eulerAngles.x:0.0}  mean luminance {Mean(tex):0.000}");
                        cells.Add(Down(tex, CellDiv));
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                    foreach (var v in views) One(v, v.Name);
                    if (apv)
                    {
                        s.PlayersIndirect(false);
                        if (apvGroup) apvGroup.gameObject.SetActive(true);
                        foreach (var v in views.Where(v => v.Seat >= 0 || v.Name == "overview" || v.Name == "waiting")) One(v, v.Name + "-apv");
                        s.PlayersIndirect(true);
                    }
                }
            }
            finally
            {
                if (apvGroup) apvGroup.gameObject.SetActive(apvWas);
                figures?.Dispose();
                if (chairs != null) foreach (var g in chairs) if (g) UnityEngine.Object.DestroyImmediate(g);
                if (QualitySettings.GetQualityLevel() != qWas) QualitySettings.SetQualityLevel(qWas, true);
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
            Debug.Log($"[preview] {id}: {cells.Count} views and a contact sheet in {outDir}\n{sb}");
        }

        /// <summary>A JPG of one pose (world x y z, yaw, pitch, vertical fov), kept under 150 KB (the registry's limit) by
        /// lowering the quality. No stand-in players: this is the picker's picture of the room, with the map's own chairs at
        /// the 8 seats when it names one (maps:chairs), as the room is played.</summary>
        public static void Thumb(string id, string jpgPath, string w, string h, string pose)
        {
            var def = MapDef.Load(id);
            var root = OpenRoot(def);
            var f = pose.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            int iw = int.Parse(w), ih = int.Parse(h);
            Texture2D tex;
            var chairs = MapChair.PreviewChairs(def, root);
            try
            {
                using (new Session(root, null)) tex = Shoot(new Vector3(f[0], f[1], f[2]), Quaternion.Euler(f[4], f[3], 0), iw, ih, f.Length > 5 ? f[5] : Fov);
            }
            finally { if (chairs != null) foreach (var g in chairs) if (g) UnityEngine.Object.DestroyImmediate(g); }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jpgPath)));
            byte[] jpg = null;
            for (int qy = 90; qy >= 40; qy -= 5) { jpg = tex.EncodeToJPG(qy); if (jpg.Length <= 150 * 1024) break; }
            File.WriteAllBytes(jpgPath, jpg);
            File.WriteAllBytes(Path.ChangeExtension(jpgPath, ".png"), tex.EncodeToPNG());
            Debug.Log($"[preview] {id}: thumbnail {jpgPath} {iw}x{ih}, {jpg.Length} bytes, mean luminance {Mean(tex):0.000}" +
                      (chairs != null ? $", {string.Join(", ", def.Chair.Names)} at the 8 seats" : ""));
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static Dictionary<string, string> Options(string s)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0) d[part.Substring(0, eq)] = part.Substring(eq + 1);
            }
            return d;
        }

        internal static Transform OpenRoot(MapDef def)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != def.Scene) scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == def.Root);
            if (!root) throw new Exception($"{def.Scene} has no root {def.Root}");
            return root.transform;
        }

        /// <summary>Instant exposure adaptation (and a calibration EV), the players' indirect switch and simulated
        /// particles while the views render; undone on dispose.</summary>
        internal sealed class Session : IDisposable
        {
            readonly GameObject vol; readonly VolumeProfile prof; readonly IndirectLightingController ilc;
            public Session(Transform root, float? ev)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                prof.hideFlags = HideFlags.HideAndDontSave;
                var ex = prof.Add<Exposure>(false);
                ex.adaptationMode.Override(AdaptationMode.Fixed);
                if (ev.HasValue) { ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(ev.Value); ex.compensation.Override(0f); }
                ilc = prof.Add<IndirectLightingController>(false);
                ilc.active = false;
                vol = new GameObject("_preview_volume") { hideFlags = HideFlags.HideAndDontSave };
                var v = vol.AddComponent<Volume>();
                v.isGlobal = true; v.priority = 10000f; v.sharedProfile = prof;
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.gameObject.activeInHierarchy) ps.Simulate(2.5f, true, true);
            }
            /// <summary>Off: the players' layer gets no indirect diffuse (the game at its probe-volume levels).</summary>
            public void PlayersIndirect(bool on)
            {
                ilc.active = !on;
                ilc.indirectDiffuseLightingMultiplier.Override(0f);
                ilc.indirectDiffuseLightingLayers.Override(MapLook.PlayersLayer);
            }
            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(vol);
                foreach (var c in prof.components) UnityEngine.Object.DestroyImmediate(c);
                UnityEngine.Object.DestroyImmediate(prof);
            }
        }

        /// <summary>Eight grey stand-in players with card fans, on the game characters' rendering layers.</summary>
        internal sealed class Figures : IDisposable
        {
            readonly List<GameObject> seats = new List<GameObject>();
            readonly Material body, cards;
            public Figures(Transform root)
            {
                body = Mat(new Color(0.40f, 0.33f, 0.28f), 0.35f);
                cards = Mat(new Color(0.86f, 0.84f, 0.78f), 0.3f);
                for (int i = 0; i < 8; i++)
                {
                    var g = new GameObject($"_standin_seat{i + 1}") { hideFlags = HideFlags.HideAndDontSave };
                    g.transform.SetPositionAndRotation(root.TransformPoint(Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, 0, FigureRadius)),
                        root.rotation * Quaternion.Euler(0, i * 45f + 180f, 0));
                    Part(g, PrimitiveType.Capsule, new Vector3(0, 0.86f, 0), Quaternion.identity, new Vector3(0.62f, 0.56f, 0.46f), body, 265u);
                    Part(g, PrimitiveType.Sphere, new Vector3(0, 1.46f, 0.1f), Quaternion.identity, Vector3.one * 0.42f, body, 265u);
                    Part(g, PrimitiveType.Cube, new Vector3(0, 1.0f, 0.42f), Quaternion.Euler(-55f, 0, 0), new Vector3(0.22f, 0.012f, 0.14f), cards, 257u);
                    seats.Add(g);
                }
            }
            public void Hide(int seat)
            {
                for (int i = 0; i < seats.Count; i++) seats[i].SetActive(i != seat);
            }
            static Material Mat(Color c, float smooth)
            {
                var m = new Material(Shader.Find("HDRP/Lit")) { hideFlags = HideFlags.HideAndDontSave };
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                HDMaterial.ValidateMaterial(m);
                return m;
            }
            static void Part(GameObject parent, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material m, uint layers)
            {
                var g = GameObject.CreatePrimitive(type);
                g.hideFlags = HideFlags.HideAndDontSave;
                var col = g.GetComponent<Collider>();
                if (col) UnityEngine.Object.DestroyImmediate(col);
                g.transform.SetParent(parent.transform, false);
                g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = scale;
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.renderingLayerMask = layers;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            public void Dispose()
            {
                foreach (var g in seats) if (g) UnityEngine.Object.DestroyImmediate(g);
                if (body) UnityEngine.Object.DestroyImmediate(body);
                if (cards) UnityEngine.Object.DestroyImmediate(cards);
            }
        }

        /// <summary>One picture of the open scene, as the game's camera takes it. clear, when given, stands in for the sky.</summary>
        public static Texture2D Shoot(Vector3 pos, Quaternion rot, int w, int h, float fov, Color? clear = null)
        {
            var go = new GameObject("_preview_camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.volumeLayerMask = 1;
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            hd.clearColorMode = clear.HasValue ? HDAdditionalCameraData.ClearColorMode.Color : HDAdditionalCameraData.ClearColorMode.Sky;
            if (clear.HasValue) hd.backgroundColorHDR = clear.Value;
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
