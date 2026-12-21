// MapCommon: paths, the base-bar data (BaseBars/<name>.json), the map definition (maps/defs/<id>.json) and
// batchmode argument helpers shared by the template, validator and build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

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
        public float DressRMin, DressRMax, DressMaxAboveTop;
        public int CullingMask, VolumeLayerMask;
        public readonly List<Cam> Cameras = new List<Cam>();
        public readonly Dictionary<string, HashSet<string>> KeywordSets = new Dictionary<string, HashSet<string>>();

        public sealed class Cam { public string Name, Kind; public Vector3 Local; public float Yaw, Pitch, Distance; public bool Corridor; }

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
        public Budgets Budget = new Budgets();
        public string Path;

        public sealed class Budgets
        {
            public int TrisLod0 = 250000, Renderers = 400, Materials = 24, RealtimeLights = 3, ShadowLights = 1;
            public int Lightmaps = 3, LightmapSize = 1024, TextureMax = 1024, TextureHeroMax = 2048;
            public float ZipMB = 20f, TextureGpuMB = 128f;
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
                    if (s is JObj so && so.Str("camera") != null && so.Str("anchor") != null) d.CameraAnchors[so.Str("camera")] = so.Str("anchor");
            }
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
            }
            return d;
        }

        public static IEnumerable<string> AllIds() =>
            Directory.Exists(MapPaths.DefsDir)
                ? Directory.GetFiles(MapPaths.DefsDir, "*.json").Select(System.IO.Path.GetFileNameWithoutExtension)
                    .Where(n => !n.StartsWith("_schema")).OrderBy(n => n)
                : Enumerable.Empty<string>();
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
