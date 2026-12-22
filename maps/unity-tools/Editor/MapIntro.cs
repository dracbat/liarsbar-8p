// MapIntro: the opening shot. Before a match starts the game shows the map from Anchors/Cam_Waiting, on the room's own
// LIAR'S BAR FULLY LOADED sign, and then glides to the player's seat: a straight line, easing in and out, in 2 seconds.
//
//   Check(root, def, ...)   the INTRO rule (called by MapValidate): the sign, the camera's pose, how the sign sits in a
//                           16:9 picture, and that the eight glides are clear. Errors for a map, warnings for a dev scene.
//   Batchmode:  -executeMethod LB8P.MapIntro.Batch -maps <id,id> [-out <dir>]      (WITH a GPU)
//               opening.jpg (the shot), opening-guides.jpg (the same with the margins the lettering must stay inside),
//               glide.jpg (eight moments of the glide to the seat nearest the camera, and to the one opposite)
//               and intro.txt (what the rule measured).
//
// How a sign is measured: every mesh under Sign_FullyLoaded, except children whose name says they only hold or light it
// (Lamp, Light, Bracket, Chain, Cable, Rope, Mount, Bolt, Back wall). When some children are named Letter..., only those
// must keep out of the outer margins.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LB8P
{
    public static class MapIntro
    {
        public const string SignName = "Sign_FullyLoaded";
        public const float Fov = 60f, Aspect = 16f / 9f, Seconds = 2f;
        /// <summary>The seat camera the pictures are taken from, seen from the table's centre: every 45 degrees from +Z. It rides
        /// the character's head, so it differs by character. This is one character's (measured 1.44 to 1.52 m out, 1.56 to
        /// 1.57 m high); over the eleven measured it runs from 1.16 to 1.73 m out and from 1.30 to 1.66 m high.</summary>
        public const float SeatRadius = 1.48f, SeatEye = 1.56f;
        /// <summary>The seat cameras a glide is checked to, as metres out and metres high: the one above, a low, a near and a far
        /// one. Every camera measured in the game has its glide within 0.16 m of one of these.</summary>
        static readonly Vector2[] SeatViews = { new Vector2(SeatRadius, SeatEye), new Vector2(1.44f, 1.38f), new Vector2(1.28f, 1.50f), new Vector2(1.64f, 1.58f) };
        public const float SignNear = 7f, SignFar = 13f, CamNear = 3f, CamFar = 6f, CamLow = 1.6f, CamHigh = 2.4f, CamReach = 9.5f;
        public const float WidthMin = 0.55f, WidthMax = 0.75f, Margin = 0.12f, Clear = 0.35f;
        const float HeadRadius = 1.5f, HeadHeight = 1.46f, HeadClear = 0.21f;
        const float Eps = 0.005f;
        static readonly Regex Holder = new Regex("lamp|light|bracket|chain|cable|rope|mount|bolt|backwall|back_wall", RegexOptions.IgnoreCase);

        /// <summary>What the rule measured, in the root's frame.</summary>
        public sealed class Shot
        {
            public bool HasSign, HasCamera;
            public Vector3 Sign, Camera; public Quaternion Look;
            public float SignToTable, CameraToSign, CameraToTable, Width, Hidden, Covered, TurnToTable, TurnToCamera;
            /// <summary>The sign and its lettering in the picture: 0,0 is bottom left, 1,1 top right.</summary>
            public Rect Frame, Letters;
            public readonly float[] GlideClear = Enumerable.Repeat(float.PositiveInfinity, 8).ToArray();
            public readonly string[] GlideNearest = new string[8];
            public override string ToString() => !HasSign ? $"no {SignName}" :
                $"sign {Sign:F2}, {SignToTable:0.0} m from the table, turned {TurnToTable:0} deg from it" + (!HasCamera ? "; no waiting camera" :
                $"; camera {Camera:F2}, {CameraToSign:0.0} m from the sign, {CameraToTable:0.0} m from the table; the sign fills {Width * 100:0} % of the width " +
                $"(x {Frame.xMin:0.00}-{Frame.xMax:0.00}, y {Frame.yMin:0.00}-{Frame.yMax:0.00}), {Hidden * 100:0} % of it hidden, {Covered * 100:0} % of its lettering behind its own parts; " +
                "glide clearance by seat " + string.Join(" ", GlideClear.Select(c => float.IsInfinity(c) ? "1+" : c.ToString("0.00"))));
        }

        public static Vector3 SeatCamera(int seat) => SeatCamera(seat, new Vector2(SeatRadius, SeatEye));
        static Vector3 SeatCamera(int seat, Vector2 view) => Quaternion.Euler(0, seat * 45f, 0) * new Vector3(0, view.y, view.x);

        sealed class Solid { public Renderer R; public string Path; public Vector3[] V; public int[] T; public Bounds B; public bool Clear; }

        /// <summary>The INTRO rule. strict: errors even in a dev scene (the self-test).</summary>
        public static Shot Check(Transform root, MapDef def, IEnumerable<Renderer> renderers, MapValidate.Result r, bool strict = false)
        {
            var sev = def.IsDev && !strict ? MapValidate.Sev.Warn : MapValidate.Sev.Error;
            var shot = new Shot(); var inv = root.worldToLocalMatrix;
            void Say(string where, string what, bool warn = false) => r.Add(warn ? MapValidate.Sev.Warn : sev, "INTRO", where, what);

            var signs = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == SignName).ToList();
            var camera = def.WaitingAnchor != null ? root.Find(def.WaitingAnchor) : null;
            if (def.WaitingAnchor == null) Say(root.name, $"cameras.waiting is null: name {MapLook.WaitingAnchor} in the definition, so the game opens on this map's own sign");
            else if (!camera) Say(def.WaitingAnchor, "the waiting camera's anchor is missing: add an empty object there, 3 to 6 m in front of the sign and looking at it");
            if (signs.Count == 0) Say(root.name, $"no object named {SignName}: every map opens on its own LIAR'S BAR FULLY LOADED sign");
            if (signs.Count > 1) Say(MapValidate.PathOf(signs[1], root), $"{signs.Count} objects are named {SignName}; the first one is measured", true);
            if (camera) { shot.HasCamera = true; shot.Camera = inv.MultiplyPoint3x4(camera.position); shot.Look = Quaternion.Inverse(root.rotation) * camera.rotation; }

            var solids = new List<Solid>();
            foreach (var rd in renderers)
            {
                if (!rd || !rd.enabled || !rd.gameObject.activeInHierarchy || rd is ParticleSystemRenderer) continue;
                Mesh mesh = rd is SkinnedMeshRenderer smr ? smr.sharedMesh : rd.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (!mesh) continue;
                var copy = MeshCopy.Of(mesh); var at = inv * rd.transform.localToWorldMatrix;
                var s = new Solid { R = rd, Path = MapValidate.PathOf(rd.transform, root), V = copy.V.Select(at.MultiplyPoint3x4).ToArray(), T = copy.Tris.SelectMany(t => t).ToArray() };
                if (s.T.Length == 0) continue;
                s.B = new Bounds(s.V[s.T[0]], Vector3.zero); foreach (int i in s.T) s.B.Encapsulate(s.V[i]);
                s.Clear = rd.sharedMaterials.All(m => m && m.HasProperty("_SurfaceType") && m.GetFloat("_SurfaceType") > 0.5f);
                solids.Add(s);
            }

            // ---- the sign
            var sign = signs.FirstOrDefault(); List<Solid> own = null, body = null;
            if (sign)
            {
                string where = MapValidate.PathOf(sign, root);
                own = solids.Where(s => s.R.transform.IsChildOf(sign)).ToList();
                body = own.Where(s => !Holder.IsMatch(Below(s.R.transform, sign))).ToList();
                if (body.Count == 0) { Say(where, own.Count == 0 ? "the sign has nothing to see: no enabled, active mesh under it" : "every mesh under the sign is named as a lamp or a mounting, so there is no sign to measure"); return shot; }
                if (where.StartsWith("Tier_", StringComparison.Ordinal)) Say(where, "the sign sits in a quality tier, so some players would open on a bare wall: move it out");
                shot.HasSign = true;
                var b = body[0].B; foreach (var s in body) b.Encapsulate(s.B);
                shot.Sign = b.center; shot.SignToTable = Flat(b.center).magnitude;
                if (shot.SignToTable < SignNear - Eps || shot.SignToTable > SignFar + Eps)
                    Say(where, $"the sign is {shot.SignToTable:0.0} m from the table's centre; it must hang {SignNear:0} to {SignFar:0} m away");
                var facing = Facing(body); shot.TurnToTable = Turn(facing, -Flat(b.center));
                if (shot.TurnToTable > 60) Say(where, $"the sign is turned {shot.TurnToTable:0} degrees away from the table; players across the table must be able to read it (60 at most)");
                if (camera) shot.TurnToCamera = Turn(facing, Flat(shot.Camera - b.center));
            }

            // ---- the camera, and the sign in its picture
            if (camera)
            {
                string where = def.WaitingAnchor; var c = shot.Camera; shot.CameraToTable = Flat(c).magnitude;
                if (c.y < CamLow - Eps || c.y > CamHigh + Eps) Say(where, $"the camera is {c.y:0.00} m high; it must be {CamLow} to {CamHigh} m");
                if (shot.CameraToTable > CamReach + Eps) Say(where, $"the camera is {shot.CameraToTable:0.0} m from the table's centre; {CamReach} m at most, or the glide gets too fast");
                float roll = Mathf.Abs(Mathf.DeltaAngle(0, shot.Look.eulerAngles.z)); if (roll > 0.5f) Say(where, $"the camera is tilted sideways by {roll:0.0} degrees");
                if (shot.HasSign)
                {
                    shot.CameraToSign = Vector3.Distance(c, shot.Sign);
                    if (shot.CameraToSign < CamNear - Eps || shot.CameraToSign > CamFar + Eps) Say(where, $"the camera is {shot.CameraToSign:0.0} m from the sign; it must be {CamNear:0} to {CamFar:0} m");
                    if (Vector3.Dot(Flat(c - shot.Sign), -Flat(shot.Sign)) <= 0) Say(where, "the camera is behind the sign as seen from the table: put it on the table's side of it");
                    else if (shot.TurnToCamera > 40) Say(where, $"the camera sees the sign {shot.TurnToCamera:0} degrees from the side; stand more in front of it", true);
                    bool all = Frame(body, c, shot.Look, out shot.Frame);
                    var letters = body.Where(s => Regex.IsMatch(Below(s.R.transform, sign), "letter", RegexOptions.IgnoreCase)).ToList();
                    all &= Frame(letters.Count > 0 ? letters : body, c, shot.Look, out shot.Letters);
                    if (!all) Say(where, "part of the sign is behind the camera: the camera must look at the sign");
                    else
                    {
                        shot.Width = shot.Frame.width;
                        if (shot.Width < WidthMin - Eps || shot.Width > WidthMax + Eps)
                            Say(where, $"the sign fills {shot.Width * 100:0} % of a 16:9 picture's width; it must fill {WidthMin * 100:0} to {WidthMax * 100:0} % ({(shot.Width < WidthMin ? "step closer or make it bigger" : "step back or make it smaller")})");
                        var f = shot.Letters;
                        if (f.xMin < Margin - Eps || f.xMax > 1 - Margin + Eps || f.yMin < Margin - Eps || f.yMax > 1 - Margin + Eps)
                            Say(where, $"the {(letters.Count > 0 ? "lettering" : "sign")} reaches x {f.xMin:0.00}-{f.xMax:0.00}, y {f.yMin:0.00}-{f.yMax:0.00} of the picture; it must stay between {Margin} and {1 - Margin} both ways, where the game writes nothing");
                    }
                    shot.Hidden = Hidden(body, solids.Where(s => !s.Clear && !s.R.transform.IsChildOf(sign)).ToList(), c, out var by);
                    if (shot.Hidden > 0.1f) Say(by ?? where, $"stands between the camera and the sign: {shot.Hidden * 100:0} % of the sign is hidden");
                    // Either way round looks the same so far. Back to front, the sign's own board stands before its letters; half of
                    // them may be covered, because letters can be let into the board.
                    if (letters.Count > 0) shot.Covered = Hidden(letters, own.Where(s => !s.Clear && !letters.Contains(s)).ToList(), c, out _);
                    if (shot.Covered > 0.5f) Say(where, $"{shot.Covered * 100:0} % of the lettering is behind the sign's own parts, seen from the camera: the sign is back to front, or its letters are inside its board");
                }

                // ---- the glide to each seat, whoever sits there: the smallest clearance over the seat views
                for (int i = 0; i < 8; i++) foreach (var view in SeatViews)
                {
                    var to = SeatCamera(i, view); var box = new Bounds(c, Vector3.zero); box.Encapsulate(to); box.Expand(2f);
                    foreach (var s in solids)
                    {
                        if (!s.B.Intersects(box)) continue;
                        for (int t = 0; t < s.T.Length; t += 3)
                        {
                            float d = Distance(c, to, s.V[s.T[t]], s.V[s.T[t + 1]], s.V[s.T[t + 2]], Mathf.Min(shot.GlideClear[i], 1f));
                            if (d < shot.GlideClear[i]) { shot.GlideClear[i] = d; shot.GlideNearest[i] = s.Path; }
                        }
                    }
                }
                foreach (var g in Enumerable.Range(0, 8).Where(i => shot.GlideClear[i] < Clear - Eps).GroupBy(i => shot.GlideNearest[i]))
                    Say(g.Key, $"comes within {g.Min(i => shot.GlideClear[i]):0.00} m of the camera's glide to seat {string.Join(", ", g.Select(i => i + 1))}; {Clear} m must stay free along the straight lines from {where} to the seats");
                var heads = new List<string>();
                for (int i = 0; i < 8; i++) for (int k = 0; k < 8; k++)
                    {
                        if (k == i) continue; var h = Quaternion.Euler(0, k * 45f, 0) * new Vector3(0, HeadHeight, HeadRadius);
                        if (Vector3.Distance(h, OnSegment(c, SeatCamera(i), h)) < HeadClear) heads.Add($"{i + 1} (past {k + 1})");
                    }
                if (heads.Count > 0) Say(where, $"the glide passes through a seated player's head on the way to seat {string.Join(", ", heads)}; a camera {CamHigh} m high, in a direction half-way between two seats (22.5, 67.5, ... degrees), clears them all", true);
            }
            return shot;
        }

        // ------------------------------------------------------------------ geometry
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static string Below(Transform t, Transform top) { var o = ""; for (; t && t != top; t = t.parent) o = t.name + "/" + o; return o; }
        static float Turn(Vector3 facing, Vector3 to) { float a = Vector3.Angle(facing, to); return Mathf.Min(a, 180 - a); }

        /// <summary>The way a flat thing faces (either way round): across its thinnest direction, seen from above.</summary>
        static Vector3 Facing(List<Solid> body)
        {
            double mx = 0, mz = 0, xx = 0, zz = 0, xz = 0, w = 0;
            foreach (var s in body)
                for (int t = 0; t < s.T.Length; t += 3)
                {
                    Vector3 a = s.V[s.T[t]], b = s.V[s.T[t + 1]], c = s.V[s.T[t + 2]], m = (a + b + c) / 3; double k = Vector3.Cross(b - a, c - a).magnitude;
                    mx += m.x * k; mz += m.z * k; xx += (double)m.x * m.x * k; zz += (double)m.z * m.z * k; xz += (double)m.x * m.z * k; w += k;
                }
            if (w <= 0) return Vector3.forward;
            mx /= w; mz /= w; xx = xx / w - mx * mx; zz = zz / w - mz * mz; xz = xz / w - mx * mz;
            double along = 0.5 * Math.Atan2(2 * xz, xx - zz);   // the long axis
            return new Vector3(-(float)Math.Sin(along), 0, (float)Math.Cos(along));
        }

        /// <summary>The box a set of meshes fills in a 16:9 picture. False when some of it is behind the camera.</summary>
        static bool Frame(List<Solid> set, Vector3 cam, Quaternion look, out Rect frame)
        {
            var back = Quaternion.Inverse(look); float h = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad); Vector2 lo = Vector2.one * 1e9f, hi = -lo; frame = default;
            foreach (var s in set)
                foreach (int i in s.T)
                {
                    var p = back * (s.V[i] - cam); if (p.z < 0.05f) return false;
                    var q = new Vector2(p.x / (p.z * h * Aspect), p.y / (p.z * h)) * 0.5f + Vector2.one * 0.5f; lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q);
                }
            frame = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y); return true;
        }

        /// <summary>The share of the sign (points spread over the triangles that face the camera) with something solid in front.</summary>
        static float Hidden(List<Solid> sign, List<Solid> others, Vector3 cam, out string by)
        {
            var pts = new List<Vector3>(); var area = new List<float>(); float sum = 0;
            foreach (var s in sign)
                for (int t = 0; t < s.T.Length; t += 3)
                {
                    Vector3 a = s.V[s.T[t]], b = s.V[s.T[t + 1]], c = s.V[s.T[t + 2]], n = Vector3.Cross(b - a, c - a);
                    if (Vector3.Dot(n, cam - a) <= 0) continue; pts.Add(a); pts.Add(b); pts.Add(c); area.Add(sum += n.magnitude);
                }
            by = null; if (area.Count == 0) return 1f;
            const int rays = 240; int hit = 0; var who = new Dictionary<string, int>(); var rnd = new System.Random(7);
            for (int i = 0; i < rays; i++)
            {
                int k = area.BinarySearch((float)((i + 0.5) / rays * sum)); if (k < 0) k = ~k; k = Mathf.Min(k, area.Count - 1);
                float u = (float)rnd.NextDouble(), v = (float)rnd.NextDouble(); if (u + v > 1) { u = 1 - u; v = 1 - v; }
                var p = pts[k * 3] + u * (pts[k * 3 + 1] - pts[k * 3]) + v * (pts[k * 3 + 2] - pts[k * 3]); var end = p + (cam - p).normalized * 0.03f;
                var box = new Bounds(cam, Vector3.zero); box.Encapsulate(end); string first = null;
                foreach (var s in others)
                {
                    if (!s.B.Intersects(box)) continue;
                    for (int t = 0; t < s.T.Length && first == null; t += 3) if (Crosses(cam, end, s.V[s.T[t]], s.V[s.T[t + 1]], s.V[s.T[t + 2]])) first = s.Path;
                    if (first != null) break;
                }
                if (first == null) continue; hit++; who.TryGetValue(first, out int n); who[first] = n + 1;
            }
            if (who.Count > 0) by = who.OrderByDescending(x => x.Value).First().Key; return hit / (float)rays;
        }

        static bool Crosses(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 d = q - p, e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-12f) return false;
            var s = p - a; float u = Vector3.Dot(s, h) / det; if (u < 0 || u > 1) return false; var k = Vector3.Cross(s, e1); float v = Vector3.Dot(d, k) / det; if (v < 0 || u + v > 1) return false;
            float t = Vector3.Dot(e2, k) / det; return t >= 0 && t <= 1;
        }

        static Vector3 OnSegment(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; float l = d.sqrMagnitude; return l < 1e-12f ? a : a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / l); }

        /// <summary>The distance between the segment pq and a triangle; 'far' as soon as it can't be under it.</summary>
        static float Distance(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c, float far)
        {
            Vector3 lo = Vector3.Min(p, q), hi = Vector3.Max(p, q), tl = Vector3.Min(a, Vector3.Min(b, c)), th = Vector3.Max(a, Vector3.Max(b, c));
            if (tl.x > hi.x + far || tl.y > hi.y + far || tl.z > hi.z + far || th.x < lo.x - far || th.y < lo.y - far || th.z < lo.z - far) return far;
            if (Crosses(p, q, a, b, c)) return 0;
            float d = Mathf.Min(Edge(p, q, a, b), Mathf.Min(Edge(p, q, b, c), Edge(p, q, c, a)));
            return Mathf.Min(far, Mathf.Min(d, Mathf.Min(Above(p, a, b, c), Above(q, a, b, c))));
        }
        /// <summary>The height of p over the triangle's plane when it stands right above or below it, else infinity.</summary>
        static float Above(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a); float m = n.magnitude; if (m < 1e-12f) return float.PositiveInfinity; n /= m;
            return Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0 && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0 && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0 ? Mathf.Abs(Vector3.Dot(p - a, n)) : float.PositiveInfinity;
        }
        static float Edge(Vector3 p, Vector3 q, Vector3 a, Vector3 b)
        {
            Vector3 d1 = q - p, d2 = b - a, r = p - a; float A = d1.sqrMagnitude, E = d2.sqrMagnitude, F = Vector3.Dot(d2, r), s, t;
            if (E < 1e-12f) return Vector3.Distance(a, OnSegment(p, q, a)); if (A < 1e-12f) return Vector3.Distance(p, OnSegment(a, b, p));
            float C = Vector3.Dot(d1, r), B = Vector3.Dot(d1, d2), den = A * E - B * B; s = den > 1e-9f * A * E ? Mathf.Clamp01((B * F - C * E) / den) : 0; t = (B * s + F) / E;
            if (t < 0) { t = 0; s = Mathf.Clamp01(-C / A); } else if (t > 1) { t = 1; s = Mathf.Clamp01((B - C) / A); }
            return Vector3.Distance(p + d1 * s, a + d2 * t);
        }

        // ------------------------------------------------------------------ the preview
        public static void Batch() => Cli.Run("intro", () =>
        {
            foreach (var id in MapValidate.Ids(Cli.Arg("maps"))) Render(id, Cli.Arg("out") is string o ? Path.Combine(o, id) : $"Build/previews/{id}/intro");
            return true;
        });

        /// <summary>The glide as the game blends it: position on a straight line, both eased in and out. t in 0..1.</summary>
        public static void Glide(Vector3 from, Quaternion look, Vector3 to, Quaternion seat, float t, out Vector3 pos, out Quaternion rot)
        {
            float k = t * t * (3 - 2 * t); pos = Vector3.Lerp(from, to, k); rot = Quaternion.Slerp(look, seat, k);
        }

        public static void Render(string id, string outDir)
        {
            var def = MapDef.Load(id); var root = PreviewRender.OpenRoot(def); Directory.CreateDirectory(outDir);
            var res = new MapValidate.Result(); var shot = Check(root, def, root.GetComponentsInChildren<Renderer>(true), res); var text = new StringBuilder();
            text.AppendLine($"{id}: {shot}"); foreach (var i in res.Issues) text.AppendLine(i.ToString()); if (res.Issues.Count == 0) text.AppendLine("INTRO: nothing to fix");
            if (!shot.HasCamera) { File.WriteAllText(Path.Combine(outDir, "intro.txt"), text.ToString()); Debug.LogWarning($"[intro] {text}no picture: the map has no waiting camera"); return; }

            int was = QualitySettings.GetQualityLevel(); PreviewRender.Figures figures = null; List<GameObject> chairs = null; var apv = root.Find(MapLook.ApvOnlyGroup); bool apvWas = apv && apv.gameObject.activeSelf;
            try
            {
                if (was != 2 && QualitySettings.names.Length > 2) QualitySettings.SetQualityLevel(2, true);
                figures = new PreviewRender.Figures(root); chairs = MapChair.PreviewChairs(def, root); if (apv) apv.gameObject.SetActive(false);
                using (new PreviewRender.Session(root, null))
                {
                    Vector3 from = root.TransformPoint(shot.Camera); var look = root.rotation * shot.Look;
                    var open = PreviewRender.Shoot(from, look, 1920, 1080, Fov); Save(open, Path.Combine(outDir, "opening.jpg"));
                    Line(open, Rect.MinMaxRect(Margin, Margin, 1 - Margin, 1 - Margin), new Color32(255, 70, 70, 255)); if (shot.HasSign) Line(open, shot.Frame, new Color32(90, 220, 255, 255));
                    Save(open, Path.Combine(outDir, "opening-guides.jpg")); UnityEngine.Object.DestroyImmediate(open);

                    int near = Enumerable.Range(0, 8).OrderBy(i => Vector3.Distance(SeatCamera(i), shot.Camera)).First(); const int n = 8, w = 640, h = 360;
                    var strip = new Texture2D(w * 4, h * 4 + 12, TextureFormat.RGB24, false); strip.SetPixels32(Enumerable.Repeat(new Color32(230, 230, 230, 255), strip.width * strip.height).ToArray());
                    for (int row = 0; row < 2; row++)
                    {
                        int seat = (near + row * 4) % 8; figures.Hide(seat); var to = root.TransformPoint(SeatCamera(seat)); var rot = Quaternion.LookRotation(root.TransformPoint(new Vector3(0, SeatEye, 0)) - to);
                        for (int f = 0; f < n; f++)
                        {
                            Glide(from, look, to, rot, f / (n - 1f), out var p, out var q); var tex = PreviewRender.Shoot(p, q, w, h, Fov);
                            strip.SetPixels32(f % 4 * w, strip.height - h * (row * 2 + f / 4 + 1) - row * 12, w, h, tex.GetPixels32()); UnityEngine.Object.DestroyImmediate(tex);
                        }
                        text.AppendLine($"glide.jpg, {(row == 0 ? "upper" : "lower")} two rows: to seat {seat + 1}, frames at {string.Join(" ", Enumerable.Range(0, n).Select(f => (f * Seconds / (n - 1)).ToString("0.00")))} s");
                    }
                    Save(strip, Path.Combine(outDir, "glide.jpg")); UnityEngine.Object.DestroyImmediate(strip);
                }
            }
            finally
            {
                if (apv) apv.gameObject.SetActive(apvWas); figures?.Dispose(); if (chairs != null) foreach (var g in chairs) if (g) UnityEngine.Object.DestroyImmediate(g);
                if (QualitySettings.GetQualityLevel() != was) QualitySettings.SetQualityLevel(was, true);
            }
            File.WriteAllText(Path.Combine(outDir, "intro.txt"), text.ToString()); Debug.Log($"[intro] {outDir}\n{text}");
        }

        static void Save(Texture2D t, string path) { t.Apply(); File.WriteAllBytes(path, t.EncodeToJPG(88)); }
        static void Line(Texture2D t, Rect r, Color32 c)
        {
            int x0 = (int)(r.xMin * t.width), x1 = (int)(r.xMax * t.width), y0 = (int)(r.yMin * t.height), y1 = (int)(r.yMax * t.height);
            void Dot(int x, int y) { if (x >= 0 && y >= 0 && x < t.width && y < t.height) t.SetPixel(x, y, c); }
            for (int k = 0; k < 3; k++) { for (int x = x0; x <= x1; x++) { Dot(x, y0 + k); Dot(x, y1 - k); } for (int y = y0; y <= y1; y++) { Dot(x0 + k, y); Dot(x1 - k, y); } }
        }

        // ------------------------------------------------------------------ the self-test
        /// <summary>A stand-in sign and camera in the open example scene must pass the rule; each seeded fault must be named.</summary>
        internal static bool SelfTest(string id, Material mat)
        {
            var faults = new List<(string name, string says, Action<Transform, Transform, Transform, MapDef> seed)>
            {
                ("stand-in", null, (root, sign, cam, d) => { }),
                ("no sign", "no object named", (root, sign, cam, d) => sign.name = "Sign"),
                ("hidden sign", "nothing to see", (root, sign, cam, d) => sign.gameObject.SetActive(false)),
                ("no definition entry", "cameras.waiting is null", (root, sign, cam, d) => d.WaitingAnchor = null),
                ("no anchor", "anchor is missing", (root, sign, cam, d) => cam.name = "Cam_Other"),
                ("sign too near the table", "from the table's centre; it must hang", (root, sign, cam, d) => { sign.localPosition -= Out * 4.5f; cam.localPosition -= Out * 4.5f; }),
                ("sign turned away", "away from the table", (root, sign, cam, d) => sign.localRotation *= Quaternion.Euler(0, 80, 0)),
                ("sign back to front", "back to front", (root, sign, cam, d) => sign.localRotation *= Quaternion.Euler(0, 180, 0)),
                ("camera too high", "m high", (root, sign, cam, d) => cam.localPosition += Vector3.up),
                ("camera too far out", "glide gets too fast", (root, sign, cam, d) => { sign.localPosition += Out * 3; cam.localPosition += Out * 3.6f; }),
                ("camera too close to the sign", "m from the sign", (root, sign, cam, d) => cam.localPosition += Out * 2.6f),
                ("sign too small", "step closer", (root, sign, cam, d) => sign.localScale = Vector3.one * 0.6f),
                ("sign too big", "step back", (root, sign, cam, d) => sign.localScale = Vector3.one * 1.4f),
                ("sign off to one side", "must stay between", (root, sign, cam, d) => cam.localRotation = Quaternion.Euler(0, 14, 0) * cam.localRotation),
                ("camera looks at the table", "behind the camera", (root, sign, cam, d) => cam.localRotation = Quaternion.Euler(0, 180, 0) * cam.localRotation),
                ("post before the sign", "stands between", (root, sign, cam, d) => Box(root, "Seeded_Post", cam.localPosition + Out * 1.8f, new Vector3(1.2f, 4f, 1.2f), mat)),
                ("lamp in the glide", "of the camera's glide", (root, sign, cam, d) => Box(root, "Seeded_Lamp", new Vector3(0, 2.3f, 0) + Out * 3f, Vector3.one * 0.3f, mat)),
                // Where the glide ends, in plain numbers, so a wrong seat camera fails here: something at head height right
                // behind the seat opposite spoils the shot, a low lantern on the table's edge does not. The three after it
                // are clear of the usual seat camera and only in the way of a low, a near or a far one.
                ("post behind the seat opposite", "glide to seat 5;", (root, sign, cam, d) => Box(root, "Seeded_Rail", new Vector3(0, 1.56f, -1.75f), Vector3.one * 0.1f, mat)),
                ("lantern on the table's edge", null, (root, sign, cam, d) => Box(root, "Lantern", new Vector3(0, 0.90f, -1.05f), Vector3.one * 0.14f, mat)),
                ("tall lantern, low camera", "glide to seat 5;", (root, sign, cam, d) => Box(root, "Seeded_Lantern", new Vector3(0, 0.98f, -1.05f), new Vector3(0.14f, 0.3f, 0.14f), mat)),
                ("lamp on this side of the table, near camera", "glide to seat 1;", (root, sign, cam, d) => Box(root, "Seeded_Shade", new Vector3(0, 1.20f, 1.05f), Vector3.one * 0.1f, mat)),
                ("shelf behind the seat, far camera", "glide to seat 5;", (root, sign, cam, d) => Box(root, "Seeded_Shelf", new Vector3(0, 1.56f, -1.93f), Vector3.one * 0.1f, mat)),
            };
            bool ok = true;
            foreach (var (name, says, seed) in faults)
            {
                var d = MapDef.Load(id); d.WaitingAnchor = "Cam_Waiting"; var g = new GameObject("IntroSelfTest") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    var sign = new GameObject(SignName).transform; sign.SetParent(g.transform, false); sign.localPosition = Out * 10f + Vector3.up * 2.2f; sign.localRotation = Quaternion.LookRotation(Out);
                    Box(sign, "Board", new Vector3(0, 0, 0.05f), new Vector3(4f, 1.6f, 0.06f), mat); Box(sign, "Letters", Vector3.zero, new Vector3(3.6f, 1.2f, 0.04f), mat);
                    Box(g.transform, "Wall", Out * 10.3f + Vector3.up * 2f, new Vector3(8f, 4f, 0.2f), mat).localRotation = Quaternion.LookRotation(Out);
                    var cam = new GameObject("Cam_Waiting").transform; cam.SetParent(g.transform, false); cam.localPosition = Out * 6.6f + Vector3.up * CamHigh; cam.localRotation = Quaternion.LookRotation(sign.localPosition - cam.localPosition);
                    seed(g.transform, sign, cam, d);
                    var res = new MapValidate.Result(); var shot = Check(g.transform, d, g.GetComponentsInChildren<Renderer>(true), res, true);
                    bool good = says == null ? res.Issues.Count == 0 : res.Issues.Any(i => i.Sev == MapValidate.Sev.Error && i.Code == "INTRO" && i.What.Contains(says));
                    Debug.Log($"[selftest] intro {name}: {(good ? says == null ? "PASSES (good)" : "REJECTED (good)" : says == null ? "FAILED" : "NOT CAUGHT")}; " +
                              (res.Issues.Count > 0 ? "got " + string.Join(" | ", res.Issues.Select(i => i.What)) : shot.ToString())); ok &= good;
                }
                finally { UnityEngine.Object.DestroyImmediate(g); }
            }
            return ok;
        }
        /// <summary>From the table towards the stand-in sign: half-way between two seats.</summary>
        static readonly Vector3 Out = Quaternion.Euler(0, 22.5f, 0) * Vector3.forward;
        static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material m)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); g.AddComponent<MeshRenderer>().sharedMaterial = m; return g.transform;
        }
    }
}
