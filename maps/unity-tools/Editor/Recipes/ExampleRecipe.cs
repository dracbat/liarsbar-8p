// ExampleRecipe: the "_example" map, a plain hall built from the template entirely in code ("layout as code",
// design 4.4). It exists to exercise the pipeline end to end and to show a recipe's shape; it is a dev map
// (the leading "_"), never shipped. Every mesh, texture and material is generated here: no third-party assets.
//
//   -executeMethod LB8P.ExampleRecipe.Build      (then LB8P.MapBuild.Build -maps _example)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LB8P
{
    public static class ExampleRecipe
    {
        const string Id = "_example";
        static string Dir => MapPaths.MapDir(Id);

        public static void Build() => Cli.Run("recipe", () => { Make(); return true; });

        public static void Make()
        {
            foreach (var d in new[] { "Textures", "Materials", "Meshes" }) Directory.CreateDirectory($"{Dir}/{d}");
            var tex = MakeTextures();
            var box = SaveMesh(Prim.Box(), "M_Box");
            var cyl = SaveMesh(Prim.Cylinder(32), "M_Cylinder");
            var lit = Shader.Find("HDRP/Lit");
            Material LitNM(string name, Texture2D albedo, Color tint)
            {
                var m = new Material(lit) { name = name, enableInstancing = false };
                m.SetTexture("_BaseColorMap", albedo); m.SetColor("_BaseColor", tint);
                m.SetTexture("_NormalMap", tex["T_Ex_Normal"]);
                m.SetTexture("_MaskMap", tex["T_Ex_Mask"]);
                return SaveMat(m);   // set [_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE]
            }
            var floorM = LitNM("M_ExFloor", tex["T_ExFloor_Albedo"], Color.white);
            var wallM = LitNM("M_ExWall", tex["T_ExWall_Albedo"], new Color(0.85f, 0.85f, 0.9f));
            var tableM = LitNM("M_ExTable", tex["T_ExFloor_Albedo"], new Color(0.55f, 0.35f, 0.2f));
            var glow = new Material(lit) { name = "M_ExGlow", enableInstancing = false };
            glow.SetTexture("_BaseColorMap", tex["T_ExGlow_Albedo"]);
            glow.SetTexture("_EmissiveColorMap", tex["T_ExGlow_Albedo"]);
            glow.SetFloat("_UseEmissiveIntensity", 1f);
            glow.SetFloat("_EmissiveIntensity", 40f);
            glow.SetColor("_EmissiveColorLDR", Color.white);
            glow.SetColor("_EmissiveColor", Color.white * 40f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            SaveMat(glow);   // set [_DISABLE_SSR_TRANSPARENT,_EMISSIVE_COLOR_MAP,_NORMALMAP_TANGENT_SPACE]
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(glow);
            AssetDatabase.SaveAssets();

            string path = MapTemplate.NewMapScene(Id, force: true);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var root = Array.Find(scene.GetRootGameObjects(), g => g.name == "MAP_" + Id).transform;
            var stat = root.Find("Static"); var table = root.Find("Table"); var lights = root.Find("Lights");
            var dressing = root.Find("Tier_MediumUp/TableDressing");

            const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic;
            GameObject Put(string name, Transform parent, Mesh mesh, Material m, Vector3 pos, Vector3 size, float lmScale = 1f, bool isStatic = true, float yaw = 0f)
            {
                var g = new GameObject(name);
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pos;
                g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                g.transform.localScale = size;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                if (isStatic)
                {
                    GameObjectUtility.SetStaticEditorFlags(g, flags);
                    r.receiveGI = ReceiveGI.Lightmaps;
                    var so = new SerializedObject(r);
                    so.FindProperty("m_ScaleInLightmap").floatValue = lmScale;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                return g;
            }

            // The hall: 22 x 22 m, 5 m high. The walls sit at 11 m, beyond every base camera (the WaitingCamera is
            // 8.9 m out), so all the camera corridors stay open.
            Put("Floor", stat, box, floorM, new Vector3(0, -0.05f, 0), new Vector3(22.2f, 0.1f, 22.2f), 0.5f);
            Put("Ceiling", stat, box, wallM, new Vector3(0, 5.05f, 0), new Vector3(22.2f, 0.1f, 22.2f), 0.15f);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 90f, 0);
                Put("Wall_" + i, stat, box, wallM, q * new Vector3(0, 2.5f, 11.05f), new Vector3(22.2f, 5f, 0.1f), 0.2f, yaw: i * 90f);
                Put("Lamp_" + i, stat, box, glow, q * new Vector3(0, 2.4f, 10.95f), new Vector3(0.5f, 0.3f, 0.1f), 1f, yaw: i * 90f);
            }
            // Pillars at r 6.5, at angles clear of the corridors (see BaseBars/Underground.json "cameras").
            foreach (float a in new[] { 10f, 80f, 175f, -100f })
            {
                float rad = a * Mathf.Deg2Rad;
                Put($"Pillar_{a:0}", stat, box, wallM, new Vector3(Mathf.Cos(rad) * 6.5f, 2.5f, Mathf.Sin(rad) * 6.5f), new Vector3(0.6f, 5f, 0.6f), 0.3f);
            }

            // The table: a flat top at +0.830, r 1.05 (the game's disc is ~1.06; the def allows up to 1.12).
            Put("Top", table, cyl, tableM, new Vector3(0, 0.805f, 0), new Vector3(2.1f, 0.05f, 2.1f), 1f);
            Put("Pedestal", table, cyl, tableM, new Vector3(0, 0.39f, 0), new Vector3(0.3f, 0.78f, 0.3f), 1f);
            Put("Foot", table, cyl, tableM, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.04f, 0.9f), 1f);

            // Table dressing (Tier_MediumUp): four short candles at the seat-gap angles, r 0.6.
            for (int k = 0; k < 4; k++)
            {
                float rad = (22.5f + k * 90f) * Mathf.Deg2Rad;
                var c = Put($"Candle_{k}", dressing, cyl, glow, new Vector3(Mathf.Sin(rad) * 0.6f, 0.83f + 0.07f, Mathf.Cos(rad) * 0.6f), new Vector3(0.06f, 0.14f, 0.06f), isStatic: false);
                c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Lights: four baked warm points (free at run time) and one realtime fill without shadows.
            for (int k = 0; k < 4; k++)
            {
                float rad = (45f + k * 90f) * Mathf.Deg2Rad;
                AddLight($"Bake_Warm_{k}", lights, new Vector3(Mathf.Sin(rad) * 5f, 3.6f, Mathf.Cos(rad) * 5f), new Color(1f, 0.75f, 0.5f), 2500f, 12f, LightmapBakeType.Baked, false);
            }
            AddLight("RT_Fill", lights, new Vector3(0, 4.2f, 0), new Color(0.9f, 0.85f, 0.8f), 1200f, 8f, LightmapBakeType.Realtime, false);

            // The template's rig and exposure stay as they are; every renderer and light goes on its light layer.
            Debug.Log("[recipe] " + MapLook.ApplyLayers(root));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[recipe] {path} built");
        }

        static void AddLight(string name, Transform parent, Vector3 pos, Color c, float lumen, float range, LightmapBakeType bake, bool shadows)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            var hd = g.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(hd);
            l.lightmapBakeType = bake;
            l.color = c;
            l.range = range;
            hd.SetIntensity(lumen, LightUnit.Lumen);
            hd.EnableShadows(shadows);
            if (!shadows) l.shadows = LightShadows.None;
        }

        static Material SaveMat(Material m)
        {
            HDMaterial.ValidateMaterial(m);
            string p = $"{Dir}/Materials/{m.name}.mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            m.name = name;
            Unwrapping.GenerateSecondaryUVSet(m);
            string p = $"{Dir}/Meshes/{name}.asset";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Dictionary<string, Texture2D> MakeTextures()
        {
            const int n = 256;
            var names = new List<string>();
            void Write(string name, Func<int, int, Color32> f)
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = f(x, y);
                t.SetPixels32(px); t.Apply();
                string p = $"{Dir}/Textures/{name}.png";
                AssetDatabase.DeleteAsset(p);   // a fresh import, so ImportPresets applies
                File.WriteAllBytes(p, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                names.Add(name);
            }
            float Noise(int x, int y) => Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
            Write("T_ExFloor_Albedo", (x, y) => { float v = 0.45f + 0.25f * Noise(x, y) - ((y % 64) < 2 ? 0.2f : 0f); byte b = (byte)(v * 255); return new Color32(b, (byte)(b * 0.85f), (byte)(b * 0.7f), 255); });
            Write("T_ExWall_Albedo", (x, y) => { float v = 0.5f + 0.2f * Noise(x + 99, y) - (((y % 32) < 2 || ((x + (y / 32) * 32) % 64) < 2) ? 0.25f : 0f); byte b = (byte)(v * 255); return new Color32(b, b, (byte)(b * 0.95f), 255); });
            Write("T_ExGlow_Albedo", (x, y) => new Color32(255, (byte)(150 + 60 * Noise(x, y)), 70, 255));
            Write("T_Ex_Normal", (x, y) =>
            {
                float dx = (x % 64) < 2 ? -0.5f : 0f, dy = (y % 64) < 2 ? -0.5f : 0f;
                var v = new Vector3(dx, dy, 1f).normalized;
                return new Color32((byte)((v.x * 0.5f + 0.5f) * 255), (byte)((v.y * 0.5f + 0.5f) * 255), (byte)((v.z * 0.5f + 0.5f) * 255), 255);
            });
            Write("T_Ex_Mask", (x, y) => new Color32(0, 255, 0, (byte)(60 + 80 * Noise(x + 7, y + 3))));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var res = new Dictionary<string, Texture2D>();
            foreach (var nm in names) res[nm] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/{nm}.png");
            return res;
        }
    }

    /// <summary>Unit primitives with normals, tangents and UVs (lightmap UVs are added on save).</summary>
    public static class Prim
    {
        public static Mesh Box()
        {
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                var up = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up;
                var side = Vector3.Cross(up, d);
                int b = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i == 1 || i == 2) ? 0.5f : -0.5f, sy = i >= 2 ? 0.5f : -0.5f;
                    v.Add(d * 0.5f + side * sx + up * sy); nrm.Add(d); uv.Add(new Vector2(sx + 0.5f, sy + 0.5f));
                }
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });   // clockwise seen from outside
            }
            return Finish(v, nrm, uv, tri);
        }

        public static Mesh Cylinder(int seg)
        {
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * 0.5f + Vector3.down * 0.5f); nrm.Add(d); uv.Add(new Vector2(i / (float)seg, 0));
                v.Add(d * 0.5f + Vector3.up * 0.5f); nrm.Add(d); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int b = i * 2; tri.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 }); }
            foreach (float y in new[] { 0.5f, -0.5f })
            {
                int c = v.Count;
                v.Add(new Vector3(0, y, 0)); nrm.Add(new Vector3(0, Mathf.Sign(y), 0)); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2 / seg;
                    v.Add(new Vector3(Mathf.Sin(a) * 0.5f, y, Mathf.Cos(a) * 0.5f)); nrm.Add(new Vector3(0, Mathf.Sign(y), 0));
                    uv.Add(new Vector2(Mathf.Sin(a) * 0.5f + 0.5f, Mathf.Cos(a) * 0.5f + 0.5f));
                }
                for (int i = 0; i < seg; i++)
                    if (y > 0) tri.AddRange(new[] { c, c + 1 + i, c + 2 + i });
                    else tri.AddRange(new[] { c, c + 2 + i, c + 1 + i });
            }
            return Finish(v, nrm, uv, tri);
        }

        static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
