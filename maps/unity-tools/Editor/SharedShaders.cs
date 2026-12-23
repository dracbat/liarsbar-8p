// SharedShaders: keeps our own shaders' variants in lb8p_shared, and records which variants were compiled.
//
// Why: Unity compiles a shader_feature variant into a bundle only when a material IN THAT BUNDLE uses it. Our
// shaders (Assets/LB8P/Shaders, e.g. LB8P/ParticleVC) live in lb8p_shared while the maps' materials live in
// lb8p_map_<id>_assets, so the spike's lb8p_shared held only the default (opaque) variant and the game drew
// the particles magenta ("variant _SURFACE_TYPE_TRANSPARENT not found").
// The fix: for every keyword set any map material uses with one of our shaders, a "carrier" material with
// exactly that set is generated into Assets/LB8P/Generated/VariantCarriers and built into lb8p_shared beside
// the shader. VariantLog (an IPreprocessShaders hook that runs last) then records the variants that survived
// stripping, so the build can prove the transparent variant is in the bundle.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace LB8P
{
    public static class SharedShaders
    {
        /// <summary>Our shaders: every shader asset under Assets/LB8P/Shaders.</summary>
        public static List<string> ShaderPaths() =>
            AssetDatabase.FindAssets("t:Shader", new[] { MapPaths.SharedShadersDir })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();

        public static bool IsShared(Shader s) => s && AssetDatabase.GetAssetPath(s).StartsWith(MapPaths.SharedShadersDir + "/", StringComparison.Ordinal);

        /// <summary>Writes one carrier material per (shared shader, keyword set) used by the given materials and
        /// returns the carrier paths. Old carriers are removed first.</summary>
        public static List<string> MakeCarriers(IEnumerable<Material> used)
        {
            if (AssetDatabase.IsValidFolder(MapPaths.CarrierDir)) AssetDatabase.DeleteAsset(MapPaths.CarrierDir);
            Directory.CreateDirectory(MapPaths.CarrierDir);
            AssetDatabase.Refresh();
            var paths = new List<string>();
            var seen = new HashSet<string>();
            foreach (var m in used.Where(m => m && IsShared(m.shader)).OrderBy(m => m.name, StringComparer.Ordinal))
            {
                var kws = m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                string key = m.shader.name + "|" + string.Join(",", kws) + "|" + m.renderQueue;
                if (!seen.Add(key)) continue;
                var c = new Material(m) { name = $"VC_{m.shader.name.Replace('/', '_')}_{seen.Count:00}" };
                // Textures are not needed to keep a variant; dropping them keeps lb8p_shared small.
                foreach (int id in c.GetTexturePropertyNameIDs()) c.SetTexture(id, null);
                c.shaderKeywords = kws;
                c.enableInstancing = false;
                string p = $"{MapPaths.CarrierDir}/{c.name}.mat";
                AssetDatabase.CreateAsset(c, p);
                paths.Add(p);
                Debug.Log($"[shared] carrier {p}: {m.shader.name} [{string.Join(",", kws)}] queue {m.renderQueue} (from {m.name})");
            }
            AssetDatabase.SaveAssets();
            return paths;
        }

        /// <summary>The carriers as assemble-maps.ps1 compares them with the maps' material tables: shader and sorted keywords.</summary>
        public static List<object> Variants(IEnumerable<string> carriers) =>
            carriers.Select(AssetDatabase.LoadAssetAtPath<Material>)
                .Select(m => (Shader: m.shader.name, Keywords: m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal).ToArray()))
                .GroupBy(v => v.Shader + "|" + string.Join(",", v.Keywords)).Select(g => g.First())
                .Select(v => (object)new JObj { ["shader"] = v.Shader, ["keywords"] = v.Keywords.Cast<object>().ToList() }).ToList();
    }

    /// <summary>Records the shader variants of our own shaders that survive every stripper (callbackOrder is the
    /// highest, so it sees the final list). Start() before a build, Lines after it.</summary>
    public class VariantLog : IPreprocessShaders
    {
        public int callbackOrder => int.MaxValue;
        static bool on;
        public static readonly List<string> Lines = new List<string>();

        public static void Start() { Lines.Clear(); on = true; }
        public static void Stop() => on = false;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (!on || !SharedShaders.IsShared(shader)) return;
            foreach (var d in data)
            {
                var kws = d.shaderKeywordSet.GetShaderKeywords().Select(k => k.name).OrderBy(k => k, StringComparer.Ordinal);
                Lines.Add($"{shader.name}\t{snippet.passName}\t{snippet.shaderType}\t{d.shaderCompilerPlatform}\t{string.Join(",", kws)}");
            }
        }

        /// <summary>True when, for every carrier, each colour forward pass (Forward / ForwardOnly; the depth-only
        /// passes are opaque-only and HDRP strips their transparent variants) has a variant holding all of the
        /// carrier's keywords.</summary>
        public static bool Covers(IEnumerable<string> carriers, out string why)
        {
            var bad = new List<string>();
            var rows = Lines.Distinct().Select(l => l.Split('\t')).ToList();
            foreach (var p in carriers)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                var want = m.shaderKeywords.Where(k => !string.IsNullOrEmpty(k)).ToArray();
                var mine = rows.Where(r => r[0] == m.shader.name).ToList();
                if (mine.Count == 0) { bad.Add($"{m.shader.name}: no variants logged (was the bundle rebuilt?)"); continue; }
                foreach (var pass in mine.Where(r => IsForward(r[1])).Select(r => r[1]).Distinct())
                {
                    bool has = mine.Any(r => r[1] == pass && want.All(k => r[4].Split(',').Contains(k)));
                    if (!has) bad.Add($"{m.shader.name} pass {pass}: no variant with [{string.Join(",", want)}]");
                }
                if (!mine.Any(r => IsForward(r[1]))) bad.Add($"{m.shader.name}: no forward pass logged");
            }
            why = string.Join("; ", bad);
            return bad.Count == 0;
        }

        static bool IsForward(string pass) => pass == "Forward" || pass == "ForwardOnly";
    }
}
