// MapAnim: a map's moving props. Every recipe builds its clips here, and the checks on a finished clip live here too.
//
// Unity keeps a Transform's position, its rotation and its scale as ONE curve each. A clip that names only some of the
// channels of one still plays all of them, and a channel nobody gave a curve plays as 0, not as the object's own value.
// A shoal that stands at x -25 and animates only y and z therefore swims at x 0, through the table. So a clip is never
// built with SetCurve alone: Fill gives every channel a touched group leaves unset the object's own local value, and
// the clip moves only what it says it moves.
//
//   Make(owner, name, curves)    a looping legacy clip with every touched group filled (in memory)
//   Store(clip, path)            the clip as an asset, written in place, so the scene's reference to it stays good
//   Play(owner, clip)            the Animation component that loops it from the start, on every tier it is active in
//   Clips(root)                  every clip under a map's root, with the object it moves
//   Pins(owner, clip)            the constant channels that hold an object away from its own value
//   Lost(owner, clip)            the paths a clip moves that are not there (any more)
//   Follow(owner, clip, ...)     plays a clip on a hidden copy and measures where it goes
//   MovesSkinned(owner, clip)    whether it moves a skinned mesh, which Follow cannot measure
//   Samples(clip)                how many moments of a clip show all of its way
//
//   -executeMethod LB8P.MapAnim.Check  -maps <id,id|all>   lists every clip and its pins; fails when there is one
//   -executeMethod LB8P.MapAnim.Repair -maps <id,id|all>   rebuilds, through Make, each clip whose missing channels
//                                                          were written as 0. The scenes are opened, never saved.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LB8P
{
    public static class MapAnim
    {
        /// <summary>The Transform's curve groups and their channels, as an AnimationClip names them.</summary>
        static readonly Dictionary<string, string> Groups = new Dictionary<string, string>
        {
            { "m_LocalPosition", "xyz" }, { "localEulerAnglesRaw", "xyz" }, { "m_LocalScale", "xyz" }, { "m_LocalRotation", "xyzw" },
        };

        /// <summary>How far a constant channel may sit from the object's own value: metres (or scale), and degrees.</summary>
        public const float PinTolerance = 0.001f, PinDegrees = 0.05f;

        // =========================================================================================== building a clip
        /// <summary>A looping legacy clip: the curves as given, plus the owner's own value on every channel of a touched
        /// position, rotation or scale that they leave out. Paths are relative to the owner ("" is the owner itself).</summary>
        public static AnimationClip Make(GameObject owner, string name, IEnumerable<(string path, string property, AnimationCurve curve)> curves, float frameRate = 60f)
        {
            var clip = new AnimationClip { name = name, legacy = true, wrapMode = WrapMode.Loop, frameRate = frameRate };
            foreach (var (path, property, curve) in Fill(owner, curves)) clip.SetCurve(path, typeof(Transform), property, curve);
            return clip;
        }

        /// <summary>The same, for curves on the owner itself.</summary>
        public static AnimationClip Make(GameObject owner, string name, IEnumerable<(string property, AnimationCurve curve)> curves, float frameRate = 60f) =>
            Make(owner, name, curves.Select(c => ("", c.property, c.curve)), frameRate);

        /// <summary>The curves, and a constant one for each channel a touched group leaves unset. The added curves have keys
        /// only at their group's first and last time, so they never add a key to the channels that do move.</summary>
        public static List<(string path, string property, AnimationCurve curve)> Fill(GameObject owner, IEnumerable<(string path, string property, AnimationCurve curve)> curves)
        {
            var all = curves.ToList();
            foreach (var group in all.GroupBy(c => (c.path, name: GroupOf(c.property))).ToList())
            {
                if (group.Key.name == null) continue;   // not one of the Transform's vectors: nothing is implied
                var target = Target(owner, group.Key.path);
                if (!target) throw new ArgumentException($"{owner.name}: the clip moves '{group.Key.path}', which is not under it");
                float from = group.Min(c => c.curve[0].time), to = group.Max(c => c.curve[c.curve.length - 1].time);
                foreach (char channel in Groups[group.Key.name])
                {
                    string property = group.Key.name + "." + channel;
                    if (group.All(c => c.property != property))
                        all.Add((group.Key.path, property, AnimationCurve.Constant(from, to, Own(target, property))));
                }
            }
            return all;
        }

        /// <summary>The clip as the asset at path. An existing asset is overwritten in place and keeps its GUID.</summary>
        public static AnimationClip Store(AnimationClip fresh, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
            EditorUtility.CopySerialized(fresh, clip);
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>Loops the clip on the owner for as long as it is active. Unity's own component: no script ships.</summary>
        public static Animation Play(GameObject owner, AnimationClip clip)
        {
            if (!owner.TryGetComponent(out Animation a)) a = owner.AddComponent<Animation>();
            a.AddClip(clip, clip.name);
            a.clip = clip;
            a.playAutomatically = true;
            a.wrapMode = WrapMode.Loop;
            a.cullingType = AnimationCullingType.AlwaysAnimate;
            return a;
        }

        static string GroupOf(string property)
        {
            int dot = property.LastIndexOf('.');
            return dot > 0 && Groups.ContainsKey(property.Substring(0, dot)) ? property.Substring(0, dot) : null;
        }

        static Transform Target(GameObject owner, string path) => string.IsNullOrEmpty(path) ? owner.transform : owner.transform.Find(path);

        /// <summary>The object's own local value on one channel. Angles come back within +-180, as a recipe writes them.</summary>
        static float Own(Transform t, string property)
        {
            int axis = "xyzw".IndexOf(property[property.Length - 1]);
            switch (GroupOf(property))
            {
                case "m_LocalPosition": return t.localPosition[axis];
                case "m_LocalScale": return t.localScale[axis];
                case "m_LocalRotation": return t.localRotation[axis];
                case "localEulerAnglesRaw": return (float)Math.Round(Mathf.DeltaAngle(0f, t.localEulerAngles[axis]), 4) + 0f;
                default: throw new ArgumentException(property);
            }
        }

        // =========================================================================================== checking a clip
        /// <summary>Every clip that plays under a map's root and the object it is on: Animation components, and the clips
        /// of any Animator's controller. EditorOnly objects are stripped from the build, so they are left out.</summary>
        public static List<(GameObject owner, AnimationClip clip)> Clips(Transform root)
        {
            var list = new List<(GameObject, AnimationClip)>();
            foreach (var a in root.GetComponentsInChildren<Animation>(true))
            {
                if (MapLook.IsEditorOnly(a.transform)) continue;
                foreach (var clip in AnimationUtility.GetAnimationClips(a.gameObject).Where(c => c).Distinct()) list.Add((a.gameObject, clip));
            }
            foreach (var a in root.GetComponentsInChildren<Animator>(true))
                if (a.runtimeAnimatorController && !MapLook.IsEditorOnly(a.transform))
                    foreach (var clip in a.runtimeAnimatorController.animationClips.Where(c => c).Distinct()) list.Add((a.gameObject, clip));
            return list;
        }

        /// <summary>A channel that never moves, and holds the object at Value where the object's own value is Own.</summary>
        public struct Pin
        {
            public string Path, Property;
            public float Value, Own;
            public override string ToString() => $"{(string.IsNullOrEmpty(Path) ? "" : Path + " ")}{Property} held at {Value:0.###}, its own value is {Own:0.###}";
        }

        /// <summary>The constant channels of a clip that differ from the value the object has in the scene. A clip built by
        /// Make has none.</summary>
        public static List<Pin> Pins(GameObject owner, AnimationClip clip)
        {
            var pins = new List<Pin>();
            foreach (var (path, property, curve) in Curves(clip))
            {
                var t = Target(owner, path);
                if (!t || !IsConstant(curve)) continue;
                float value = curve[0].value, own = Own(t, property);
                string group = GroupOf(property);
                float off = group == "localEulerAnglesRaw" ? Mathf.Abs(Mathf.DeltaAngle(value, own)) : Mathf.Abs(value - own);
                if (group == "m_LocalRotation") off = Mathf.Min(off, Mathf.Abs(value + own));   // q and -q are one rotation
                if (off > (group == "localEulerAnglesRaw" ? PinDegrees : PinTolerance)) pins.Add(new Pin { Path = path, Property = property, Value = value, Own = own });
            }
            return pins;
        }

        /// <summary>The Transform curves a clip holds, in the asset's order.</summary>
        public static List<(string path, string property, AnimationCurve curve)> Curves(AnimationClip clip) =>
            AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform) && GroupOf(b.propertyName) != null)
                .Select(b => (b.path, b.propertyName, AnimationUtility.GetEditorCurve(clip, b))).Where(c => c.Item3 != null && c.Item3.length > 0).ToList();

        /// <summary>The paths a clip moves that are not under its object, renamed or gone: nothing moves there in the game.</summary>
        public static List<string> Lost(GameObject owner, AnimationClip clip) =>
            Curves(clip).Select(c => c.path).Distinct().Where(p => !Target(owner, p)).ToList();

        /// <summary>Whether a clip moves a skinned mesh that shows, itself or by its bones.</summary>
        public static bool MovesSkinned(GameObject owner, AnimationClip clip)
        {
            var moved = Curves(clip).Select(c => Target(owner, c.path)).Where(t => t).Distinct().ToList();
            return owner.GetComponentsInChildren<SkinnedMeshRenderer>().Any(s => s.enabled && !MapLook.IsEditorOnly(s.transform) &&
                moved.Any(t => s.transform.IsChildOf(t) || s.bones.Any(b => b && b.IsChildOf(t))));
        }

        static bool IsConstant(AnimationCurve c)
        {
            float v = c[0].value;
            for (int i = 0; i < c.length; i++)
            {
                if (Mathf.Abs(c[i].value - v) > 1e-5f) return false;
                if (i + 1 < c.length && Mathf.Abs(c.Evaluate(Mathf.Lerp(c[i].time, c[i + 1].time, 0.37f)) - v) > 1e-4f) return false;   // a bulge between equal keys
            }
            return true;
        }

        // =========================================================================================== where a clip goes
        /// <summary>One moving mesh of a hidden copy: its triangles, and where its vertices are now, in the map's axes.</summary>
        public sealed class Body
        {
            public string Name;
            public Transform At;
            public Vector3[] Local, Now;
            public int[] Tris;
        }

        /// <summary>Where a clip takes its object, in the map's axes (the table's centre on the floor is the origin).</summary>
        public sealed class Travel
        {
            public string Owner, Clip;
            public float Length;
            public int Samples;
            /// <summary>The closest any part comes to the table's axis, at any height, and where and when.</summary>
            public float Near = float.PositiveInfinity, NearTime;
            public Vector3 NearAt;
            /// <summary>The same, counting only what is below the height given to Follow. Infinite when nothing is.</summary>
            public float NearLow = float.PositiveInfinity, NearLowTime;
            public Vector3 NearLowAt;
            /// <summary>Everything the moving meshes sweep through over the loop.</summary>
            public Bounds Swept;
            public bool Meshes;
        }

        /// <summary>Plays the clip through evenly spaced times on a hidden copy of the owner and measures every triangle it
        /// moves. The scene's own objects are not touched. visit, when given, sees each sample: the time and the moving
        /// meshes with their vertices in the map's axes (reused between samples).</summary>
        public static Travel Follow(GameObject owner, AnimationClip clip, Transform root, int samples, float lowTop, Action<int, float, List<Body>> visit = null)
        {
            var path = new Travel { Owner = MapValidate.PathOf(owner.transform, root), Clip = clip.name, Length = clip.length, Samples = samples };
            var ghost = Object.Instantiate(owner, owner.transform.parent, false);
            try
            {
                foreach (var t in ghost.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                var bodies = new List<Body>();
                foreach (var target in Curves(clip).Select(c => Target(ghost, c.path)).Where(t => t).Distinct().ToList())
                    foreach (var mf in target.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh && mf.GetComponent<MeshRenderer>() && bodies.All(b => b.At != mf.transform)) bodies.Add(ReadBody(mf));
                path.Meshes = bodies.Count > 0;
                bool first = true;
                var poly = new Vector3[8];
                for (int s = 0; s < samples; s++)
                {
                    float time = clip.length * s / samples;
                    clip.SampleAnimation(ghost, time);
                    foreach (var b in bodies)
                    {
                        var m = root.worldToLocalMatrix * b.At.localToWorldMatrix;
                        Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                        for (int i = 0; i < b.Local.Length; i++)
                        {
                            var p = m.MultiplyPoint3x4(b.Local[i]);
                            b.Now[i] = p; lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                        }
                        var box = new Bounds(); box.SetMinMax(lo, hi);
                        if (first) { path.Swept = box; first = false; } else path.Swept.Encapsulate(box);
                        // The box bounds how near its triangles can be, so most meshes are done with one comparison.
                        float atLeast = AxisDistance(box);
                        if (atLeast >= path.Near && (atLeast >= path.NearLow || lo.y >= lowTop)) continue;
                        for (int i = 0; i < b.Tris.Length; i += 3)
                        {
                            poly[0] = b.Now[b.Tris[i]]; poly[1] = b.Now[b.Tris[i + 1]]; poly[2] = b.Now[b.Tris[i + 2]];
                            float d = AxisGap(poly, 3, out var at);
                            if (d < path.Near) { path.Near = d; path.NearAt = at; path.NearTime = time; }
                            if (d >= path.NearLow) continue;
                            int n = Below(poly, 3, lowTop);
                            if (n < 3) continue;
                            d = AxisGap(poly, n, out at);
                            if (d < path.NearLow) { path.NearLow = d; path.NearLowAt = at; path.NearLowTime = time; }
                        }
                    }
                    visit?.Invoke(s, time, bodies);
                }
            }
            finally { Object.DestroyImmediate(ghost); }
            return path;
        }

        /// <summary>How many moments of a clip to look at so that nothing it carries moves more than half a metre between
        /// two of them (120 at least, 1200 at most).</summary>
        public static int Samples(AnimationClip clip)
        {
            float way = 0f;
            foreach (var group in Curves(clip).Where(c => GroupOf(c.property) == "m_LocalPosition").GroupBy(c => c.path))
            {
                float along = 0f; var last = Vector3.zero;
                for (int i = 0; i <= 256; i++)
                {
                    var p = Vector3.zero;
                    foreach (var c in group) p["xyz".IndexOf(c.property[c.property.Length - 1])] = c.curve.Evaluate(clip.length * i / 256f);
                    if (i > 0) along += Vector3.Distance(p, last);
                    last = p;
                }
                way = Mathf.Max(way, along);
            }
            return Mathf.Clamp(Mathf.CeilToInt(way / 0.5f), 120, 1200);
        }

        static Body ReadBody(MeshFilter mf)
        {
            var mesh = MeshCopy.Of(mf.sharedMesh);
            return new Body { Name = mf.name, At = mf.transform, Local = mesh.V, Now = new Vector3[mesh.V.Length], Tris = mesh.Tris.SelectMany(t => t).ToArray() };
        }

        /// <summary>The least horizontal distance from the table's axis to a box.</summary>
        static float AxisDistance(Bounds b)
        {
            float x = Mathf.Max(0, Mathf.Max(b.min.x, -b.max.x)), z = Mathf.Max(0, Mathf.Max(b.min.z, -b.max.z));
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>The least horizontal distance from the table's axis to a flat polygon, and the point it is at.</summary>
        static float AxisGap(Vector3[] poly, int n, out Vector3 at)
        {
            float best = float.PositiveInfinity, area = 0f; bool left = false, right = false; at = poly[0];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = poly[i], b = poly[i + 1 == n ? 0 : i + 1];
                float cross = a.x * b.z - a.z * b.x; area += cross;
                if (cross > 0) left = true; else if (cross < 0) right = true;
                float dx = b.x - a.x, dz = b.z - a.z, len = dx * dx + dz * dz;
                float t = len > 0 ? Mathf.Clamp01(-(a.x * dx + a.z * dz) / len) : 0f;
                var p = Vector3.LerpUnclamped(a, b, t);
                float d = p.x * p.x + p.z * p.z;
                if (d < best) { best = d; at = p; }
            }
            if (Mathf.Abs(area) > 1e-8f && !(left && right)) { at = new Vector3(0, at.y, 0); return 0f; }   // the axis goes through it
            return Mathf.Sqrt(best);
        }

        /// <summary>Cuts a polygon down to what is at or below a height, in place. Returns its corner count (0: nothing).</summary>
        static int Below(Vector3[] poly, int n, float top)
        {
            bool any = false, all = true;
            for (int i = 0; i < n; i++) if (poly[i].y <= top) any = true; else all = false;
            if (all) return n;
            if (!any) return 0;
            var kept = new List<Vector3>(n + 1);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = poly[i], b = poly[i + 1 == n ? 0 : i + 1];
                if (a.y <= top) kept.Add(a);
                if (a.y <= top != b.y <= top) kept.Add(Vector3.Lerp(a, b, (top - a.y) / (b.y - a.y)));
            }
            for (int i = 0; i < kept.Count; i++) poly[i] = kept[i];
            return kept.Count;
        }

        // =========================================================================================== batchmode
        public static void Check() => Cli.Run("anim", () =>
        {
            int clips = 0, pinned = 0;
            foreach (var id in MapValidate.Ids(Cli.Arg("maps")))
                foreach (var (owner, clip) in Clips(OpenRoot(id)))
                {
                    clips++;
                    var pins = Pins(owner, clip);
                    if (pins.Count > 0) pinned++;
                    Debug.Log($"[anim] {id}: {clip.name}: {(pins.Count == 0 ? "every constant channel is at the object's own value" : "PINNED " + string.Join("; ", pins))}");
                }
            Debug.Log($"[anim] {clips} clips, {pinned} pinned");
            return pinned == 0;
        });

        public static void Repair() => Cli.Run("anim", () =>
        {
            bool ok = true;
            foreach (var id in MapValidate.Ids(Cli.Arg("maps")))
                foreach (var (owner, clip) in Clips(OpenRoot(id))) ok &= Repair(id, owner, clip);
            return ok;
        });

        /// <summary>Drops the channels a clip holds at exactly 0 although the object's own value is not 0 (a channel its
        /// builder never set) and rebuilds the clip with Make, in place. A pin at any other value was somebody's choice:
        /// it is reported and left.</summary>
        static bool Repair(string id, GameObject owner, AnimationClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            var pins = Pins(owner, clip);
            var zero = pins.Where(p => p.Value == 0f).ToList();
            foreach (var p in pins.Except(zero)) Debug.LogError($"[anim] {id}: {clip.name}: {p}; not 0, so not repaired");
            if (zero.Count == 0) return pins.Count == 0;
            if (!clip.legacy) { Debug.LogError($"[anim] {id}: {clip.name}: {string.Join("; ", zero)}; an Animator's clip, so build it again with Fill"); return false; }
            var kept = Curves(clip).Where(c => !zero.Any(p => p.Path == c.path && p.Property == c.property)).ToList();
            var fresh = Make(owner, clip.name, kept, clip.frameRate);
            var stored = Store(fresh, path);
            AssetDatabase.SaveAssetIfDirty(stored);
            var left = Pins(owner, stored);
            var sb = new StringBuilder();
            foreach (var p in zero) sb.Append($" {(string.IsNullOrEmpty(p.Path) ? "" : p.Path + " ")}{p.Property} 0 -> {p.Own:0.###};");
            Debug.Log($"[anim] {id}: repaired {path}:{sb} {(left.Count == 0 ? "no pin left" : "STILL PINNED " + string.Join("; ", left))}");
            return left.Count == 0 && pins.Count == zero.Count;
        }

        /// <summary>Opens a map's scene and returns its root.</summary>
        public static Transform OpenRoot(string id)
        {
            var def = MapDef.Load(id);
            var scene = EditorSceneManager.OpenScene(def.Scene, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == def.Root);
            if (!root) throw new Exception($"{def.Scene} has no root {def.Root}");
            return root.transform;
        }
    }
}
