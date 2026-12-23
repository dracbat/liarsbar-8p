// MapCommon: paths, the base-bar data (BaseBars/<name>.json), the map definition (maps/defs/<id>.json) and
// batchmode argument helpers shared by the template, validator, build and audit.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LB8P
{
    public static class MapPaths
    {
        public const string PackageName = "com.lb8p.maptools";
        /// <summary>The package folder on disk (the file: reference resolves to the repo's maps/unity-tools).</summary>
        public static string PackageDir => Path.GetFullPath($"Packages/{PackageName}");
        /// <summary>The repo's maps/ folder.</summary>
        public static string MapsDir => Path.GetFullPath(Path.Combine(PackageDir, ".."));
        public static string DefsDir => Path.Combine(MapsDir, "defs");
        public static string BaseBarsDir => Path.Combine(PackageDir, "BaseBars");
        public const string TemplateDir = "Assets/LB8P/Template";
        public const string TemplateScene = TemplateDir + "/MapTemplate.unity";
        public const string TemplateVolume = TemplateDir + "/MapVolume.asset";
        public const string TemplateLighting = TemplateDir + "/MapLighting.lighting";
        public const string SharedShadersDir = "Assets/LB8P/Shaders";
        public const string CarrierDir = "Assets/LB8P/Generated/VariantCarriers";

        /// <summary>map id "hollow_keep" -> folder name "HollowKeep"; "_example" -> "_Example".</summary>
        public static string Pascal(string id)
        {
            string lead = id.StartsWith("_") ? "_" : "";
            return lead + string.Concat(id.TrimStart('_').Split('_').Where(p => p.Length > 0)
                .Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
        }
        public static string MapDir(string id) => $"Assets/Maps/{Pascal(id)}";
    }

    public sealed class BaseBar
    {
        public string Name;
        public JObj Doc;
        public Vector3 TablePos;
        public float TableYaw, PosTol, YawTol, TopY;
        public float ClearRadius, ClearHeight, HangMinY, CorridorHalfWidth;
        /// <summary>The ring the seated players and their reach fill: nothing that moves may enter it.</summary>
        public float BodyRing, BodyTop;
        public float DressRMin, DressRMax, DressMaxAboveTop;
        public int CullingMask, VolumeLayerMask;
        public readonly List<Cam> Cameras = new List<Cam>();
        public readonly Dictionary<string, HashSet<string>> KeywordSets = new Dictionary<string, HashSet<string>>();

        public sealed class Cam { public string Name, Kind; public Vector3 Local; public float Yaw, Pitch, Distance; public bool Corridor; }

        /// <summary>The spectators' cameras farther from the table than this are the ones a map may move, as in the mod
        /// (BaseBar.FarCamera); the nearer ones are the seats' own.</summary>
        public const float FarCamera = 4f;
        public IEnumerable<Cam> FarCameras => Cameras.Where(c => c.Kind == "spectator" && c.Local.x * c.Local.x + c.Local.z * c.Local.z > FarCamera * FarCamera);

        static readonly Dictionary<string, BaseBar> cache = new Dictionary<string, BaseBar>();

        /// <summary>base scene name in the definition ("Game") or the bar's name ("Underground").</summary>
        public static BaseBar Load(string nameOrScene)
        {
            string name = nameOrScene == "Game" ? "Underground" : nameOrScene;
            if (cache.TryGetValue(name, out var b)) return b;
            string path = Path.Combine(MapPaths.BaseBarsDir, name + ".json");
            if (!File.Exists(path)) throw new FileNotFoundException("no base-bar file", path);
            var d = Json.ParseObj(File.ReadAllText(path));
            b = new BaseBar { Name = name, Doc = d };
            var t = d.Obj("table");
            b.TablePos = V3(t.Arr("pos"));
            b.TableYaw = (float)t.Num("yaw"); b.PosTol = (float)t.Num("posTol", 0.01); b.YawTol = (float)t.Num("yawTol", 0.5);
            b.TopY = (float)t.Num("topLocalY", 0.83);
            var c = d.Obj("clear");
            b.ClearRadius = (float)c.Num("radius", 2.5); b.ClearHeight = (float)c.Num("height", 3.2);
            b.HangMinY = (float)c.Num("hangMinY", 3.4);
            b.BodyRing = (float)c.Num("bodyRing", 2.25); b.BodyTop = (float)c.Num("bodyTop", 2.6);
            b.CorridorHalfWidth = (float)(c.Obj("corridor")?.Num("halfWidth", 0.35) ?? 0.35);
            var dr = c.Obj("dressing");
            b.DressRMin = (float)(dr?.Num("rMin", 0.45) ?? 0.45); b.DressRMax = (float)(dr?.Num("rMax", 0.75) ?? 0.75);
            b.DressMaxAboveTop = (float)(dr?.Num("maxAboveTop", 0.25) ?? 0.25);
            var cam = d.Obj("camera");
            b.CullingMask = (int)cam.Num("cullingMask", -1); b.VolumeLayerMask = (int)cam.Num("volumeLayerMask", 1);
            foreach (JObj o in d.Arr("cameras"))
                b.Cameras.Add(new Cam
                {
                    Name = o.Str("name"), Kind = o.Str("kind"), Local = V3(o.Arr("local")),
                    Yaw = (float)o.Num("yaw"), Pitch = (float)o.Num("pitch"), Distance = (float)o.Num("distance"),
                    Corridor = o.Bool("corridor"),
                });
            var ks = d.Obj("keywordSets");
            if (ks != null)
                foreach (var shader in ks.Order)
                    b.KeywordSets[shader] = new HashSet<string>(ks.Arr(shader).Cast<string>());
            cache[name] = b;
            return b;
        }

        public static Vector3 V3(List<object> a) => new Vector3((float)(double)a[0], (float)(double)a[1], (float)(double)a[2]);
    }

    /// <summary>The human-edited definition, maps/defs/&lt;id&gt;.json. Unknown fields are kept (Raw).</summary>
    public sealed class MapDef
    {
        public static readonly Regex IdPattern = new Regex("^[a-z0-9_]{1,32}$");
        public JObj Raw;
        public string Id, Name, Base, Scene, Root;
        public int Version;
        public float TableRadius = 1.12f, TableTop = 0.83f, ClearRadius = 2.5f, ClearHeight = 3.2f;
        public string WaitingAnchor;
        public readonly Dictionary<string, string> CameraAnchors = new Dictionary<string, string>();   // base camera name -> anchor path
        /// <summary>Anchors in the first form of cameras.spectators, a path without a camera's name: each takes the far spectator
        /// camera nearest to it. Read as the mod reads them (MapSpectator.ReadAll).</summary>
        public readonly List<string> NearestAnchors = new List<string>();
        public Budgets Budget = new Budgets();
        public string Path;
        /// <summary>The map's own chair (maps:chairs), or null: the game's chairs show.</summary>
        public ChairDef Chair;
        /// <summary>Why the definition's chair entry is unusable (the mod would drop it): a validator error.</summary>
        public string ChairWhy;
        /// <summary>"needs" lists "chairs": the mod refuses the map without a usable chair.</summary>
        public bool NeedsChairs;

        public sealed class Budgets
        {
            public int TrisLod0 = 250000, Renderers = 400, Materials = 24, RealtimeLights = 3, ShadowLights = 1;
            public int Lightmaps = 3, LightmapSize = 1024, TextureMax = 1024, TextureHeroMax = 2048;
            public float ZipMB = 20f, TextureGpuMB = 128f;
            /// <summary>The chair, counted once (the mod shows it at up to 8 seats): LOD0 triangles, renderers, materials.</summary>
            public int ChairTris = 3000, ChairRenderers = 4, ChairMaterials = 2;
        }

        /// <summary>
        /// The definition's "chair" entry (maps:chairs): the prefab the mod shows at every seat in place of the game's
        /// chair. The same fields and limits as the mod's reader (src/LiarsBar8P/Maps/MapDefinition.cs, MapIndex.ReadChair),
        /// so a definition the tools accept is one the mod takes. The model's own rules are MapChair's.
        /// </summary>
        public sealed class ChairDef
        {
            public const float MaxShift = 0.15f, MaxLift = 0.05f, MaxTilt = 10f, MinScale = 0.8f, MaxScale = 1.25f;
            public const int MaxNameLength = 64, MaxVariants = 7;
            public string Prefab;
            /// <summary>The other chairs' prefabs: seat n shows model n modulo (1 + variants), the base prefab being 0.
            /// Null for a name the mod could not use: it would show the base there.</summary>
            public List<string> Variants = new List<string>();
            /// <summary>What is wrong with the variants list (the mod would show the base instead): a validator error.</summary>
            public string VariantsWhy;
            public int Models => 1 + Variants.Count;
            /// <summary>Which model a seat of the game shows, by the seat's number (from 0). As the mod's MapChairDef.ModelAt.</summary>
            public int ModelAt(int seat) => seat <= 0 ? 0 : seat % Models;
            /// <summary>A model's prefab name, the base's for a variant without a usable name.</summary>
            public string ModelName(int model) => model == 0 ? Prefab : Variants[model - 1] ?? Prefab;
            /// <summary>Every prefab named, the base first, each once.</summary>
            public IEnumerable<string> Names => Enumerable.Range(0, Models).Select(ModelName).Distinct(StringComparer.OrdinalIgnoreCase);
            public Vector3 Offset = Vector3.zero, Rotation = Vector3.zero, Scale = Vector3.one;
            /// <summary>"players" (the game chair's light and decal layers, the default) or "own".</summary>
            public string Layers = "players";
            public Quaternion Turn => Quaternion.Euler(Rotation);
            /// <summary>A point of the prefab (its root's frame) in the seat frame, after the fine-tune.</summary>
            public Vector3 ToSeat(Vector3 p) => Offset + Turn * Vector3.Scale(Scale, p);
        }

        static readonly Regex ChairName = new Regex(@"^[A-Za-z0-9_.() -]{1,64}$");

        /// <summary>The chair entry, checked as the mod checks it. Null and why when the mod would drop it.</summary>
        public static ChairDef ReadChair(object raw, out string why)
        {
            why = null;
            if (!(raw is JObj o)) { why = "the chair entry is not a JSON object"; return null; }
            var c = new ChairDef { Prefab = o.Str("prefab") };
            if (string.IsNullOrWhiteSpace(c.Prefab)) { why = "the chair names no prefab"; return null; }
            if (!ChairName.IsMatch(c.Prefab) || c.Prefab.Trim().Length != c.Prefab.Length)
            { why = $"the chair's prefab '{c.Prefab}' is not a plain asset name (letters, digits, space, _ - . ( ), at most {ChairDef.MaxNameLength})"; return null; }
            if (o.ContainsKey("offset"))
            {
                if (!Three(o.Arr("offset"), out c.Offset)) { why = "the chair's offset is not three numbers"; return null; }
                if (Mathf.Abs(c.Offset.x) > ChairDef.MaxShift || Mathf.Abs(c.Offset.z) > ChairDef.MaxShift || Mathf.Abs(c.Offset.y) > ChairDef.MaxLift)
                { why = $"the chair's offset {c.Offset:F3} is past the fine-tune limits (x and z within {ChairDef.MaxShift} m, y within {ChairDef.MaxLift} m): make the model fit instead"; return null; }
            }
            if (o.ContainsKey("rotation"))
            {
                if (!Three(o.Arr("rotation"), out c.Rotation)) { why = "the chair's rotation is not three numbers (Euler degrees)"; return null; }
                if (Mathf.Abs(c.Rotation.x) > ChairDef.MaxTilt || Mathf.Abs(c.Rotation.z) > ChairDef.MaxTilt || Mathf.Abs(c.Rotation.y) > 360f)
                { why = $"the chair's rotation {c.Rotation:F1} tilts it more than {ChairDef.MaxTilt} degrees (or turns it past 360): a chair stands upright"; return null; }
            }
            if (o.ContainsKey("scale"))
            {
                var sv = o["scale"];
                if (sv is double one) c.Scale = Vector3.one * (float)one;
                else if (!Three(sv as List<object>, out c.Scale)) { why = "the chair's scale is not one number or three"; return null; }
                if (new[] { c.Scale.x, c.Scale.y, c.Scale.z }.Any(v => v < ChairDef.MinScale || v > ChairDef.MaxScale))
                { why = $"the chair's scale {c.Scale:F3} is outside {ChairDef.MinScale}-{ChairDef.MaxScale}: model the chair at its real size"; return null; }
            }
            if (o.ContainsKey("layers"))
            {
                string l = o["layers"] as string;
                if (l != "players" && l != "own") { why = $"the chair's layers is '{l}', not 'players' or 'own'"; return null; }
                c.Layers = l;
            }
            if (o["variants"] != null) ReadVariants(o["variants"], c);
            return c;
        }

        /// <summary>The chair's "variants", read as the mod reads them: a list that is no list, or too long, is left out
        /// whole; a bad name costs only its own seats.</summary>
        static void ReadVariants(object raw, ChairDef c)
        {
            if (!(raw is List<object> list)) { c.VariantsWhy = "the chair's variants is not a list of prefab names"; return; }
            if (list.Count > ChairDef.MaxVariants) { c.VariantsWhy = $"the chair has {list.Count} variants, at most {ChairDef.MaxVariants}"; return; }
            c.Variants = list.Select(v => v is string n && !string.IsNullOrWhiteSpace(n) && ChairName.IsMatch(n) && n.Trim().Length == n.Length ? n : null).ToList();
            var bad = list.Where((v, i) => c.Variants[i] == null).Select(v => $"'{v}'").ToList();
            if (bad.Count > 0) c.VariantsWhy = $"not a plain asset name in the chair's variants: {string.Join(", ", bad)}";
        }

        static bool Three(List<object> a, out Vector3 v)
        {
            v = Vector3.zero;
            if (a == null || a.Count != 3 || a.Any(x => !(x is double))) return false;
            v = new Vector3((float)(double)a[0], (float)(double)a[1], (float)(double)a[2]);
            return true;
        }

        public bool IsDev => Id.StartsWith("_");
        /// <summary>"dev": { "placementWarnings": true }: clear-zone, corridor, table and floor rules become warnings.
        /// Only for test scenes such as the spike; never for a map that ships.</summary>
        public bool RelaxPlacement => IsDev && (Raw.Obj("dev")?.Bool("placementWarnings") ?? false);

        public static MapDef Load(string id)
        {
            string p = System.IO.Path.Combine(MapPaths.DefsDir, id + ".json");
            if (!File.Exists(p)) throw new FileNotFoundException($"no definition for map '{id}'", p);
            var d = FromJson(File.ReadAllText(p));
            d.Path = p;
            if (d.Id != id) throw new Exception($"{p}: id '{d.Id}' does not match the file name");
            return d;
        }

        public static MapDef FromJson(string text)
        {
            var o = Json.ParseObj(text);
            var d = new MapDef { Raw = o };
            d.Id = o.Str("id") ?? throw new Exception("definition: id missing");
            if (!IdPattern.IsMatch(d.Id) || d.Id == "stock" || d.Id == "random")
                throw new Exception($"definition: id '{d.Id}' is not allowed (pattern [a-z0-9_]{{1,32}}, not stock or random)");
            d.Version = (int)o.Num("version", 1);
            d.Name = o.Str("name", d.Id);
            d.Base = o.Str("base", "Game");
            d.Scene = o.Str("scene") ?? $"{MapPaths.MapDir(d.Id)}/{MapPaths.Pascal(d.Id)}.unity";
            d.Root = o.Str("root") ?? "MAP_" + d.Id;
            var t = o.Obj("table");
            if (t != null) { d.TableRadius = (float)t.Num("radius", 1.12); d.TableTop = (float)t.Num("top", 0.83); }
            var c = o.Obj("clear");
            if (c != null) { d.ClearRadius = (float)c.Num("radius", 2.5); d.ClearHeight = (float)c.Num("height", 3.2); }
            var cams = o.Obj("cameras");
            if (cams != null)
            {
                d.WaitingAnchor = cams.Str("waiting");
                foreach (var s in cams.Arr("spectators") ?? new List<object>())
                {
                    string anchor = s as string ?? (s as JObj)?.Str("anchor"), camera = (s as JObj)?.Str("camera");
                    if (string.IsNullOrEmpty(anchor)) continue;
                    if (string.IsNullOrEmpty(camera)) d.NearestAnchors.Add(anchor); else d.CameraAnchors[camera] = anchor;
                }
            }
            d.NeedsChairs = (o.Arr("needs") ?? new List<object>()).Contains("chairs");
            if (o["chair"] != null) d.Chair = ReadChair(o["chair"], out d.ChairWhy);
            var b = o.Obj("budgets");
            if (b != null)
            {
                var x = d.Budget;
                x.TrisLod0 = (int)b.Num("trisLod0", x.TrisLod0); x.Renderers = (int)b.Num("renderers", x.Renderers);
                x.Materials = (int)b.Num("materials", x.Materials); x.RealtimeLights = (int)b.Num("realtimeLights", x.RealtimeLights);
                x.ShadowLights = (int)b.Num("shadowLights", x.ShadowLights); x.Lightmaps = (int)b.Num("lightmaps", x.Lightmaps);
                x.LightmapSize = (int)b.Num("lightmapSize", x.LightmapSize); x.TextureMax = (int)b.Num("textureMax", x.TextureMax);
                x.TextureHeroMax = (int)b.Num("textureHeroMax", x.TextureHeroMax);
                x.ZipMB = (float)b.Num("zipMB", x.ZipMB); x.TextureGpuMB = (float)b.Num("textureGpuMB", x.TextureGpuMB);
                x.ChairTris = (int)b.Num("chairTris", x.ChairTris); x.ChairRenderers = (int)b.Num("chairRenderers", x.ChairRenderers);
                x.ChairMaterials = (int)b.Num("chairMaterials", x.ChairMaterials);
            }
            return d;
        }

        public static IEnumerable<string> AllIds() =>
            Directory.Exists(MapPaths.DefsDir)
                ? Directory.GetFiles(MapPaths.DefsDir, "*.json").Select(System.IO.Path.GetFileNameWithoutExtension)
                    .Where(n => !n.StartsWith("_schema")).OrderBy(n => n)
                : Enumerable.Empty<string>();
    }

    /// <summary>A mesh's corners, first UV set and triangles by submesh, read also when its Read/Write is off.</summary>
    public sealed class MeshCopy
    {
        public Vector3[] V;
        /// <summary>Null when the mesh has no UVs.</summary>
        public Vector2[] Uv;
        /// <summary>Three corners a triangle; empty for a submesh of lines or points.</summary>
        public int[][] Tris;

        public static MeshCopy Of(Mesh mesh)
        {
            var copy = new MeshCopy();
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var d = data[0];
                using (var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp)) { d.GetVertices(v); copy.V = v.ToArray(); }
                if (d.HasVertexAttribute(VertexAttribute.TexCoord0))
                    using (var uv = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp)) { d.GetUVs(0, uv); copy.Uv = uv.ToArray(); }
                copy.Tris = new int[d.subMeshCount][];
                for (int s = 0; s < d.subMeshCount; s++)
                {
                    var sub = d.GetSubMesh(s);
                    if (sub.topology != MeshTopology.Triangles) { copy.Tris[s] = new int[0]; continue; }
                    using (var ix = new NativeArray<int>(sub.indexCount, Allocator.Temp)) { d.GetIndices(ix, s); copy.Tris[s] = ix.ToArray(); }
                }
            }
            return copy;
        }
    }

    public static class Cli
    {
        /// <summary>The value after "-name" on the command line, or null.</summary>
        public static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], "-" + name, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return null;
        }
        public static bool Flag(string name) =>
            Environment.GetCommandLineArgs().Any(a => string.Equals(a, "-" + name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Runs body; in batchmode exits with 0 on true, 1 on false or an exception.</summary>
        public static void Run(string tag, Func<bool> body)
        {
            bool ok;
            try { ok = body(); }
            catch (Exception e) { Debug.LogError($"[{tag}] failed: {e}"); ok = false; }
            Debug.Log($"[{tag}] {(ok ? "OK" : "FAILED")}");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
