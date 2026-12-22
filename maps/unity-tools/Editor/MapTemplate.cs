// MapTemplate: writes the template scene every map starts from (design 4.4), and copies it for a new map.
//
//   -executeMethod LB8P.MapTemplate.Create              -> Assets/LB8P/Template/MapTemplate.unity (+ volume, lighting)
//   -executeMethod LB8P.MapTemplate.NewMap -id <id>     -> Assets/Maps/<Id>/<Id>.unity with root MAP_<id>
//
// The template:
//   MAP_<id>  at the base table's world pose (Underground: (0.363, 0.309, -8.459), yaw 0), saved ACTIVE so
//             Unity static-batches it at build time. Local (0,0,0) is the table centre on the floor.
//   groups    Static (batching static, lightmapped), Table, Dynamic, Tier_MediumUp (+ TableDressing),
//             Tier_HighOnly, Lights (+ Players: the players' rig, see MapLook), Probes (a LightProbeGroup and one
//             baked reflection probe), Volumes (a global Volume at priority 100 that OWNS exposure: Fixed, every
//             parameter overridden; indirect multipliers neutral; SSR and SSGI off), Audio, Sky, Manual
//   anchors   TableCentre (0,0,0), TableTop (0,0.83,0), Cam_Waiting (the WaitingCamera's view; a map names it in
//             cameras.waiting, or the game's camera keeps facing the bar's sign wall)
//   layers    every map renderer on light layer 7, the rig on the players' layer (MapLook.ApplyLayers)
//   lighting  directional lightmaps (the game has no non-directional variant)
//   EditorOnly (stripped from builds) under _Guides: the game's table disc, 8 ghost seats on r 1.33 with
//             the body ring (r 2.25: the players and their chairs), the clear cylinder (r 2.5, h 3.2), and a marker per base camera (from
//             BaseBars/<bar>.json, pointed at the table) so corridors can be seen in the scene view.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LB8P
{
    public static class MapTemplate
    {
        public const string TemplateRoot = "MAP_template";
        public static readonly string[] Groups =
            { "Static", "Table", "Dynamic", "Tier_MediumUp", "Tier_HighOnly", "Lights", "Probes", "Volumes", "Audio", "Sky", "Manual", "Anchors" };

        public static void Create() => Cli.Run("template", () => { CreateTemplate(Cli.Arg("base") ?? "Underground"); return true; });

        public static void NewMap() => Cli.Run("newmap", () =>
        {
            string id = Cli.Arg("id") ?? throw new Exception("-id <map id> is required");
            NewMapScene(id, Cli.Flag("force"));
            return true;
        });

        [MenuItem("LB8P/Create Map Template")] static void MenuCreate() => CreateTemplate("Underground");

        public static void CreateTemplate(string barName)
        {
            var bar = BaseBar.Load(barName);
            Directory.CreateDirectory(MapPaths.TemplateDir);
            var profile = MakeVolumeProfile(MapPaths.TemplateVolume);
            var lighting = MakeLightingSettings(MapPaths.TemplateLighting);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(TemplateRoot);
            root.transform.SetPositionAndRotation(bar.TablePos, Quaternion.Euler(0, bar.TableYaw, 0));
            foreach (var g in Groups) Child(root.transform, g);
            Child(root.transform.Find("Tier_MediumUp"), "TableDressing");

            var anchors = root.transform.Find("Anchors");
            Child(anchors, "TableCentre");
            Child(anchors, "TableTop").localPosition = new Vector3(0, bar.TopY, 0);

            // Probes: a LightProbeGroup around the table (players and dynamic props at q1/q2) and a baked
            // reflection probe over it. Maps add more where their rooms need them.
            var probes = root.transform.Find("Probes");
            var lpg = Child(probes, "LightProbes").gameObject.AddComponent<LightProbeGroup>();
            var pts = new System.Collections.Generic.List<Vector3> { new Vector3(0, 0.4f, 0), new Vector3(0, 1.2f, 0), new Vector3(0, 2.0f, 0), new Vector3(0, 3.0f, 0) };
            foreach (float r in new[] { 0.9f, 1.6f, 2.4f, 3.6f })
                for (int a = 0; a < 8; a++)
                    foreach (float y in new[] { 0.4f, 1.2f, 2.0f, 3.0f })
                    {
                        float ang = (a * 45f + (r > 2f ? 22.5f : 0f)) * Mathf.Deg2Rad;
                        pts.Add(new Vector3(Mathf.Sin(ang) * r, y, Mathf.Cos(ang) * r));
                    }
            lpg.probePositions = pts.ToArray();
            MakeReflectionProbe(Child(probes, "ReflectionProbe_Table"), new Vector3(0, 1.5f, 0), new Vector3(10, 5, 10));

            var vol = Child(root.transform.Find("Volumes"), "GlobalVolume").gameObject.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 100f; vol.weight = 1f; vol.sharedProfile = profile;

            // The players' rig and the waiting view (MapLook): every map retunes both in its recipe.
            MapLook.DefaultRig(root.transform);
            var waiting = bar.Cameras.FirstOrDefault(c => c.Kind == "waiting");
            if (waiting != null) MapLook.WaitingMarker(root.transform, waiting.Local, new Vector3(0, bar.TopY + 0.3f, 0));
            MapLook.ApplyLayers(root.transform);

            MakeGuides(root.transform, bar);
            Lightmapping.lightingSettings = lighting;
            EditorSceneManager.SaveScene(scene, MapPaths.TemplateScene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[template] {MapPaths.TemplateScene} written at the {bar.Name} table pose {bar.TablePos:F3} yaw {bar.TableYaw}");
        }

        /// <summary>Copies the template to Assets/Maps/&lt;Id&gt;/&lt;Id&gt;.unity, renames the root and gives the map its
        /// own copy of the Volume profile. Returns the scene path.</summary>
        public static string NewMapScene(string id, bool force = false)
        {
            if (!MapDef.IdPattern.IsMatch(id)) throw new Exception($"map id '{id}' must match [a-z0-9_]{{1,32}}");
            if (!File.Exists(MapPaths.TemplateScene)) CreateTemplate("Underground");
            string dir = MapPaths.MapDir(id), name = MapPaths.Pascal(id).TrimStart('_');
            string path = $"{dir}/{(id.StartsWith("_") ? "_" : "")}{name}.unity";
            if (File.Exists(path) && !force) throw new Exception($"{path} exists (use -force to replace it)");
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            AssetDatabase.DeleteAsset(path);
            if (!AssetDatabase.CopyAsset(MapPaths.TemplateScene, path)) throw new Exception("copy failed: " + path);
            string volPath = $"{dir}/Volume_{id}.asset";
            AssetDatabase.DeleteAsset(volPath);
            AssetDatabase.CopyAsset(MapPaths.TemplateVolume, volPath);

            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == TemplateRoot);
            root.name = "MAP_" + id;
            root.transform.Find("Volumes/GlobalVolume").GetComponent<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath);
            Lightmapping.lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(MapPaths.TemplateLighting);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[newmap] {path} with root MAP_{id}");
            return path;
        }

        [MenuItem("LB8P/New Map (id from the clipboard)")]
        static void MenuNew() => NewMapScene(GUIUtility.systemCopyBuffer.Trim());

        static Transform Child(Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        static void MakeReflectionProbe(Transform t, Vector3 pos, Vector3 box)
        {
            t.localPosition = pos;
            var rp = t.gameObject.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            var hd = t.gameObject.AddComponent<HDAdditionalReflectionData>();
            hd.mode = ProbeSettings.Mode.Baked;
            hd.influenceVolume.shape = InfluenceShape.Box;
            hd.influenceVolume.boxSize = box;
            hd.lightLayers = MapLook.PlayersLayer | MapLook.MapLayer;   // the map's surfaces and the players
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ReflectionProbeStatic);
        }

        /// <summary>EditorOnly helpers (no renderers ship): positions, not meshes, so they cost nothing.</summary>
        static void MakeGuides(Transform root, BaseBar bar)
        {
            var g = Child(root, "_Guides");
            g.gameObject.tag = "EditorOnly";
            var disc = Child(g, $"GameTableDisc_r1.06_y{bar.TopY:0.00}");
            disc.localPosition = new Vector3(0, bar.TopY, 0);
            Child(g, $"ClearCylinder_r{bar.ClearRadius}_h{bar.ClearHeight}");
            Child(g, $"BodyRing_r{bar.BodyRing}");
            var seats = Child(g, "Seats");
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var s = Child(seats, $"Seat{i + 1}_{a:0}deg");
                s.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 1.33f);
                s.localRotation = Quaternion.Euler(0, a + 180f, 0);
            }
            var cams = Child(g, "BaseCameras");
            foreach (var c in bar.Cameras)
            {
                var t = Child(cams, $"{c.Kind}: {c.Name.Replace('/', '|')}{(c.Corridor ? " [corridor]" : "")}");
                t.localPosition = c.Local;
                t.localRotation = Quaternion.LookRotation(new Vector3(0, bar.TopY, 0) - c.Local);
            }
        }

        /// <summary>The default Volume. Exposure is OWNED (MapLook.OwnVolume): Fixed at MapLook.DefaultEV with every
        /// parameter overridden. Overriding only the mode (as before) let the bar's Automatic limits, 2.08-4.50 EV,
        /// win, and a hall lit for EV 8 blew out to white in game. Indirect multipliers neutral, SSR and SSGI off.
        /// Fog on; a dim gradient sky. Tonemapping and bloom are left to the game (its default profile: ACES).</summary>
        static VolumeProfile MakeVolumeProfile(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = prof.Add<T>(false);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, prof);
                return c;
            }
            var ve = Add<VisualEnvironment>();
            ve.skyType.Override((int)SkyType.Gradient);
            ve.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky = Add<GradientSky>();
            sky.top.Override(new Color(0.05f, 0.06f, 0.09f));
            sky.middle.Override(new Color(0.09f, 0.08f, 0.07f));
            sky.bottom.Override(new Color(0.03f, 0.03f, 0.03f));
            var fog = Add<Fog>();
            fog.enabled.Override(true);
            fog.meanFreePath.Override(40f);
            fog.maximumHeight.Override(20f);
            MapLook.OwnVolume(prof, MapLook.DefaultEV);
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            return prof;
        }

        /// <summary>Design 4.4: Progressive, Directional, Baked Indirect, max lightmap 1024, ~8 texels per unit,
        /// compressed. The CPU lightmapper keeps bakes the same on every PC.</summary>
        static LightingSettings MakeLightingSettings(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var s = new LightingSettings { name = "MapLighting" };
            s.bakedGI = true;
            s.realtimeGI = false;
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            s.directionalityMode = LightmapsMode.CombinedDirectional;
            s.mixedBakeMode = MixedLightingMode.IndirectOnly;
            s.lightmapMaxSize = 1024;
            s.lightmapResolution = 8f;
            s.lightmapPadding = 4;
            s.lightmapCompression = LightmapCompression.HighQuality;
            s.ao = true;
            s.directSampleCount = 32; s.indirectSampleCount = 256; s.environmentSampleCount = 128;
            s.maxBounces = 2;
            AssetDatabase.CreateAsset(s, path);
            return s;
        }
    }
}
