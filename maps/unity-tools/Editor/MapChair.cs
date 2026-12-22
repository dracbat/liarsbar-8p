// MapChair: a map's own chair (maps:chairs). The mod shows the prefab the definition's "chair" entry names at every
// seat, in place of the game's chair (src/LiarsBar8P/Maps/MapChairs.cs); this checks the model against what fits.
//
// The seat frame is the prefab's own: its ROOT is the pivot, at the chair's base centre on the floor, +Z is the way the
// sitter faces (towards the table), +Y up, +X the sitter's right, metres, scale 1. The mod puts that pivot where the
// game's chair stands under each character (each character and mode sits its own distance back: 0.03 to 0.465 m behind
// the seat point), then applies the definition's offset, rotation and scale (small fine-tunes only).
//
// The rules, measured from the game's own chair (build 27567326: 0.55 m wide, 0.64 m deep, seat top 0.49 m, back
// 1.06 m, no arms, 16,278 triangles, HDRP/Lit) and the seat ring (1.33 m, 45 degrees apart at 8 seats):
//   footprint   x within +-0.32 m, z from -0.40 to +0.34 m   (neighbours stay 0.19 m apart or more at 8 seats)
//   height      from the floor to 1.35 m                     (under the shortest sitter's eyes, 1.30 m)
//   seat        its top 0.47-0.51 m over x +-0.15, z -0.10..+0.20 (the seated pose rests at 0.49 m)
//   in front    nothing above 0.62 m ahead of z +0.10        (arms and finials stay off the cards, hands and gun,
//                                                             and under a map table's edge)
//   back        above 0.75 m only behind z -0.15             (the backrest frames the sitter, never stands beside them)
//   cost        3,000 LOD0 triangles, 4 renderers, 2 materials by default; the definition's budgets (chairTris,
//               chairRenderers, chairMaterials) may raise them. The mod itself never takes more than 12,000 triangles
//               with all LODs, 8 renderers and 4 materials, so neither does this
//   parts       Transform, MeshFilter, MeshRenderer, LODGroup only: no colliders (the game's chair keeps its own, and
//               the dice mode's bottle lands on it), lights, audio, animation, particles or scripts
//   materials   asset files on HDRP/Lit or HDRP/Unlit with a keyword set the game's materials use (route B: the mod
//               re-points them to the game's shaders); never one of our own shaders
//   pivot       the root at position 0, rotation 0, scale 1
//
// A definition may name up to 7 more prefabs ("variants"). Seat n of the game then shows model n modulo (1 + variants),
// the base prefab being 0; every one of them has to pass all of the above by itself, within the same budgets.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LB8P
{
    public static class MapChair
    {
        public const float HalfWidth = 0.32f, Back = -0.40f, Front = 0.34f, Top = 1.35f, Floor = -0.005f, FloatAbove = 0.02f;
        public const float SeatMin = 0.47f, SeatMax = 0.51f, SeatProbeTop = 0.70f;
        public const float FrontLine = 0.10f, FrontMaxY = 0.62f, BackLine = -0.15f, ArmTop = 0.75f;
        /// <summary>The most the mod takes, whatever the budgets say (MaxTriangles, all LODs together, MaxRenderers and
        /// MaxMaterials in src/LiarsBar8P/Maps/MapChairs.cs): above it the seats show the game's chair, or the base for a variant.</summary>
        public const int ModTris = 12000, ModRenderers = 8, ModMaterials = 4;
        /// <summary>Where the seat is sampled: a 3x3 grid under the sitter.</summary>
        static readonly float[] SeatX = { -0.15f, 0f, 0.15f }, SeatZ = { -0.10f, 0.05f, 0.20f };
        /// <summary>Where the previews stand a chair: the pivot of the most common seated character's chair (z -0.121 behind
        /// the seat point on the 1.33 m ring).</summary>
        public const float PreviewRadius = 1.33f + 0.121f;

        static readonly HashSet<string> Allowed = new HashSet<string>
        {
            "UnityEngine.Transform", "UnityEngine.MeshFilter", "UnityEngine.MeshRenderer", "UnityEngine.LODGroup",
        };
        static readonly string[] GameShaders = { "HDRP/Lit", "HDRP/Unlit" };

        /// <summary>The definition's (base) chair prefab, anywhere under the map's folder (Assets/Maps/&lt;Id&gt;), or null.</summary>
        public static GameObject FindPrefab(MapDef def) => def?.Chair == null ? null : FindPrefab(def, def.Chair.Prefab);

        /// <summary>Every chair prefab the definition names that is there, the base first (the variants never go without it).</summary>
        public static List<GameObject> FindPrefabs(MapDef def)
        {
            var list = new List<GameObject>();
            if (!FindPrefab(def)) return list;
            foreach (var name in def.Chair.Names) { var p = FindPrefab(def, name); if (p) list.Add(p); }
            return list;
        }

        static GameObject FindPrefab(MapDef def, string name)
        {
            if (!AssetDatabase.IsValidFolder(MapPaths.MapDir(def.Id))) return null;
            foreach (var guid in AssetDatabase.FindAssets($"t:Prefab {name}", new[] { MapPaths.MapDir(def.Id) }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        /// <summary>The definition's chair and its variants against the rules: the entry, the prefabs and the models. Adds
        /// issues to r. find: where the prefabs come from, by name (the self-test's stand-ins); the map's folder when null.</summary>
        public static void Validate(MapDef def, BaseBar bar, MapValidate.Result r, Func<string, GameObject> find = null)
        {
            string where = def.Path ?? def.Id;
            if (def.ChairWhy != null) { r.Add(MapValidate.Sev.Error, "CHAIR_DEF", where, def.ChairWhy + " (the mod would show the game's chairs)"); return; }
            if (def.Chair == null)
            {
                if (def.NeedsChairs) r.Add(MapValidate.Sev.Error, "CHAIR_DEF", where, "needs lists \"chairs\" but the definition names no chair: the mod would refuse the map");
                return;
            }
            if (def.Chair.VariantsWhy != null) r.Add(MapValidate.Sev.Error, "CHAIR_DEF", where, def.Chair.VariantsWhy + $" (the mod would show {def.Chair.Prefab} instead)");
            foreach (var name in def.Chair.Names)
            {
                var prefab = find != null ? find(name) : FindPrefab(def, name);
                if (prefab) Check(prefab, def, bar, r);
                else r.Add(MapValidate.Sev.Error, "CHAIR_MISSING", name, $"no prefab named {name} under {MapPaths.MapDir(def.Id)}");
            }
        }

        /// <summary>One model's rules (the header), as issues on r. Its LOD0 triangles go into r.ChairTris, which keeps the
        /// most of any chair checked.</summary>
        public static void Check(GameObject prefab, MapDef def, BaseBar bar, MapValidate.Result r)
        {
            var c = def.Chair;
            var root = prefab.transform;
            string at = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(at)) at = prefab.name;
            var E = MapValidate.Sev.Error;
            string Part(Transform t) => $"{prefab.name}/{MapValidate.PathOf(t, root)}";   // which chair, now that a map may have several

            if (root.localPosition.sqrMagnitude > 1e-8f || Quaternion.Angle(root.localRotation, Quaternion.identity) > 0.01f || (root.localScale - Vector3.one).sqrMagnitude > 1e-8f)
                r.Add(E, "CHAIR_PIVOT", at, "the prefab's root is the pivot: position 0, rotation 0, scale 1 (move the meshes under it instead)");

            foreach (var comp in prefab.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) { r.Add(E, "CHAIR_PARTS", at, "a missing script"); continue; }
                string tn = comp.GetType().FullName;
                if (!Allowed.Contains(tn))
                    r.Add(E, "CHAIR_PARTS", Part(comp.transform), $"{tn}: a chair is meshes only (Transform, MeshFilter, MeshRenderer, LODGroup); " +
                          "no colliders (the game's chair keeps its own), lights, audio, animation, particles or scripts");
            }

            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) r.Add(E, "CHAIR_PARTS", at, "no renderer");
            int maxRenderers = Mathf.Min(def.Budget.ChairRenderers, ModRenderers), maxMaterials = Mathf.Min(def.Budget.ChairMaterials, ModMaterials);
            if (renderers.Length > maxRenderers) r.Add(E, "CHAIR_COST", at, $"{renderers.Length} renderers (max {maxRenderers})");
            var mats = new HashSet<Material>();
            foreach (var rd in renderers)
            {
                foreach (var m in rd.sharedMaterials)
                    if (!m) r.Add(E, "CHAIR_MATERIAL", Part(rd.transform), "an empty material slot");
                    else mats.Add(m);
                if (GameObjectUtility.GetStaticEditorFlags(rd.gameObject) != 0)
                    r.Add(MapValidate.Sev.Warn, "CHAIR_STATIC", Part(rd.transform), "static flags mean nothing on a chair the mod makes at run time; clear them");
                if (c.Layers == "own" && (rd.renderingLayerMask & MapLook.LightBits) == (uint)MapLook.MapLayer)
                    r.Add(MapValidate.Sev.Warn, "CHAIR_LAYERS", Part(rd.transform),
                          "layers \"own\" on the map's layer 7 only: the players' rig never lights it and the chair is not lightmapped; \"players\" lights it like the players");
            }
            if (mats.Count > maxMaterials) r.Add(E, "CHAIR_COST", at, $"{mats.Count} materials (max {maxMaterials}): share the map's trim sheet");
            foreach (var m in mats)
            {
                string mp = AssetDatabase.GetAssetPath(m);
                string sn = m.shader ? m.shader.name : "(none)";
                if (string.IsNullOrEmpty(mp)) r.Add(E, "CHAIR_MATERIAL", m.name, "materials must be asset files, so the mod can re-point them to the game's shaders");
                if (!GameShaders.Contains(sn)) r.Add(E, "CHAIR_MATERIAL", mp, $"shader '{sn}': a chair's materials are on the game's HDRP/Lit or HDRP/Unlit, never one of ours");
                if (m.enableInstancing) r.Add(E, "CHAIR_MATERIAL", mp, "GPU instancing is on; the game's Lit has no INSTANCING_ON variant");
                var kws = m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                if (GameShaders.Contains(sn) && bar.KeywordSets.TryGetValue(sn, out var sets) && !sets.Contains(string.Join(",", kws)))
                    r.Add(E, "CHAIR_MATERIAL", mp, $"{sn} keyword set [{string.Join(",", kws)}] is not one the game's materials use (the game's own chair: " +
                          "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE)");
            }

            // LOD0's triangles and shape, in the seat frame after the definition's fine-tune.
            var tris = new List<(Vector3 A, Vector3 B, Vector3 C)>();
            bool unread = false;
            int count = 0, withLods = 0;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (!mesh) { r.Add(E, "CHAIR_PARTS", Part(mf.transform), "a MeshFilter without a mesh"); continue; }
                withLods += TriCount(mesh);   // the mod counts every mesh
                var rd = mf.GetComponent<Renderer>();
                if (rd && InLowerLod(rd)) continue;
                count += TriCount(mesh);
                var toRoot = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3[] v = null; int[] ix = null;
                try { v = mesh.vertices; ix = mesh.triangles; } catch { }
                if (v == null || v.Length == 0 || ix == null || ix.Length == 0)
                {
                    // Not readable: the box only (its 12 triangles), and the seat and the back are left unchecked.
                    unread = true;
                    v = Corners(mesh.bounds);
                    ix = BoxTriangles;
                }
                var p = v.Select(x => c.ToSeat(toRoot.MultiplyPoint3x4(x))).ToArray();
                for (int i = 0; i + 2 < ix.Length; i += 3) tris.Add((p[ix[i]], p[ix[i + 1]], p[ix[i + 2]]));
            }
            r.ChairTris = Mathf.Max(r.ChairTris, count);
            if (count > def.Budget.ChairTris) r.Add(E, "CHAIR_COST", at, $"{count} LOD0 triangles (max {def.Budget.ChairTris}; the game's chair has 16,278, which is why it goes)");
            if (withLods > ModTris) r.Add(E, "CHAIR_COST", at, $"{withLods} triangles with every LOD (max {ModTris}): the mod would refuse this chair");
            if (tris.Count == 0) { r.Add(E, "CHAIR_PARTS", at, "no mesh"); return; }

            var all = tris.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
            var min = all.Aggregate(Vector3.Min);
            var max = all.Aggregate(Vector3.Max);
            if (min.x < -HalfWidth || max.x > HalfWidth || min.z < Back || max.z > Front)
                r.Add(E, "CHAIR_SIZE", at, $"its footprint is x {min.x:0.000} to {max.x:0.000}, z {min.z:0.000} to {max.z:0.000} m; a chair fits x +-{HalfWidth}, z {Back} to +{Front} " +
                      "(neighbours at 8 seats stay 0.19 m apart)");
            if (max.y > Top) r.Add(E, "CHAIR_SIZE", at, $"{max.y:0.000} m tall; at most {Top} m (the shortest sitter's eyes are at 1.30 m)");
            if (min.y < Floor) r.Add(E, "CHAIR_SIZE", at, $"reaches {min.y:0.000} m below the floor: the pivot is the base, on the floor");
            else if (min.y > FloatAbove) r.Add(MapValidate.Sev.Warn, "CHAIR_FLOAT", at, $"its lowest point is {min.y:0.000} m above the floor: it floats");
            if (unread)
            {
                r.Add(MapValidate.Sev.Warn, "CHAIR_UNREAD", at, "a mesh's vertices could not be read, so only its box was checked: enable Read/Write on the model to check the seat, the front and the back");
                return;
            }

            // The seat: the highest surface under the sitter, below arm height.
            var heights = new List<float>();
            foreach (float x in SeatX)
                foreach (float z in SeatZ)
                {
                    float y = HighestAt(tris, x, z, SeatProbeTop);
                    if (!float.IsNegativeInfinity(y)) heights.Add(y);
                }
            if (heights.Count < 6)
                r.Add(E, "CHAIR_SEAT", at, $"only {heights.Count} of 9 points under the sitter (x +-0.15, z -0.10 to +0.20) have a seat below {SeatProbeTop} m: a chair needs a seat there");
            else
            {
                heights.Sort();
                float seat = heights[heights.Count / 2];
                if (seat < SeatMin || seat > SeatMax)
                    r.Add(E, "CHAIR_SEAT", at, $"the seat top is at {seat:0.000} m; the game's seated pose rests at 0.49 m (allowed {SeatMin} to {SeatMax}), or the sitter floats or sinks");
            }

            float front = MaxYBeyondZ(tris, FrontLine);
            if (front > FrontMaxY)
                r.Add(E, "CHAIR_FRONT", at, $"rises to {front:0.000} m ahead of z +{FrontLine}: nothing there above {FrontMaxY} m (arms and finials would cover the cards, hands and gun, and meet the table's edge)");
            float side = MaxZAboveY(tris, ArmTop);
            if (side > BackLine)
                r.Add(E, "CHAIR_BACK", at, $"something above {ArmTop} m reaches z {side:0.000}; above arm height only the backrest, behind z {BackLine}");
        }

        // ------------------------------------------------------------------ geometry
        static bool InLowerLod(Renderer rd)
        {
            var g = rd.GetComponentInParent<LODGroup>(true);
            if (!g) return false;
            var lods = g.GetLODs();
            for (int i = 1; i < lods.Length; i++) if (lods[i].renderers.Contains(rd) && !lods[0].renderers.Contains(rd)) return true;
            return false;
        }

        static int TriCount(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }

        static Vector3[] Corners(Bounds b)
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++)
                v[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            return v;
        }

        /// <summary>A box's 12 triangles over Corners' order.</summary>
        static readonly int[] BoxTriangles =
        {
            0, 2, 1, 1, 2, 3,  4, 5, 6, 5, 7, 6,  0, 1, 4, 1, 5, 4,  2, 6, 3, 3, 6, 7,  0, 4, 2, 2, 4, 6,  1, 3, 5, 3, 7, 5,
        };

        /// <summary>The highest point of the surface straight above (x, z) that is no higher than <paramref name="below"/>,
        /// or -infinity when there is none.</summary>
        public static float HighestAt(List<(Vector3 A, Vector3 B, Vector3 C)> tris, float x, float z, float below)
        {
            float best = float.NegativeInfinity;
            foreach (var (a, b, c) in tris)
            {
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-10f) continue;   // seen edge-on from above
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float w = 1f - u - v;
                if (u < -1e-5f || v < -1e-5f || w < -1e-5f) continue;
                float y = u * a.y + v * b.y + w * c.y;
                if (y <= below && y > best) best = y;
            }
            return best;
        }

        /// <summary>The highest point of any triangle in front of z = <paramref name="line"/> (vertices there, and where
        /// edges cross it), or -infinity.</summary>
        public static float MaxYBeyondZ(List<(Vector3 A, Vector3 B, Vector3 C)> tris, float line)
        {
            float best = float.NegativeInfinity;
            foreach (var (a, b, c) in tris)
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                {
                    if (p.z > line) best = Mathf.Max(best, p.y);
                    if ((p.z - line) * (q.z - line) < 0f) best = Mathf.Max(best, Mathf.Lerp(p.y, q.y, (line - p.z) / (q.z - p.z)));
                }
            return best;
        }

        /// <summary>The furthest forward (largest z) any triangle reaches above y = <paramref name="height"/>, or -infinity.</summary>
        public static float MaxZAboveY(List<(Vector3 A, Vector3 B, Vector3 C)> tris, float height)
        {
            float best = float.NegativeInfinity;
            foreach (var (a, b, c) in tris)
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                {
                    if (p.y > height) best = Mathf.Max(best, p.z);
                    if ((p.y - height) * (q.y - height) < 0f) best = Mathf.Max(best, Mathf.Lerp(p.z, q.z, (height - p.y) / (q.y - p.y)));
                }
            return best;
        }

        // ------------------------------------------------------------------ the previews
        /// <summary>The game's number (from 0) for the stand-in seat at i x 45 degrees from +Z towards +X: at a table of eight
        /// the game's seat 0 is at 180 degrees and its numbers run the other way round, 1 at 135, 4 at 0, 7 at 225.</summary>
        public static int GameSeat(int i) => (12 - i) % 8;

        /// <summary>The chair at the stand-in seats of PreviewRender (editor-only, never saved): seat i at i x 45 degrees,
        /// its pivot PreviewRadius out, facing the table, with the definition's fine-tune. With variants each seat shows the
        /// chair it has at a full table in the game. Null when the map names none.</summary>
        public static List<GameObject> PreviewChairs(MapDef def, Transform root)
        {
            var prefab = FindPrefab(def);
            if (!prefab) return null;
            var models = Enumerable.Range(0, def.Chair.Models).Select(m => FindPrefab(def, def.Chair.ModelName(m))).Select(p => p ? p : prefab).ToArray();
            var list = new List<GameObject>();
            for (int i = 0; i < 8; i++)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(models[def.Chair.ModelAt(GameSeat(i))]);
                PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                var seat = root.rotation * Quaternion.Euler(0, i * 45f + 180f, 0);   // faces the table centre
                var pivot = root.TransformPoint(Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, 0, PreviewRadius));
                g.transform.SetPositionAndRotation(pivot + seat * def.Chair.Offset, seat * def.Chair.Turn);
                g.transform.localScale = def.Chair.Scale;
                if (def.Chair.Layers == "players")
                    foreach (var rd in g.GetComponentsInChildren<Renderer>(true)) rd.renderingLayerMask = 265u;   // the game chair's: default light layer + layer 3, default decal layer
                list.Add(g);
            }
            return list;
        }
    }
}
