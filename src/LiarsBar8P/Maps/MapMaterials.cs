using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>
/// Route B (design §1.9, proven by spike P3): a map's materials come without HDRP's shaders (the build
/// leaves them in a bundle that never ships), and each is re-pointed to the game's OWN HDRP/Lit or
/// HDRP/Unlit before the scene loads, with its render queue back and only a keyword set the game
/// compiled. The game strips every variant it never used, so asking for one it lacks draws magenta.
///
/// A material whose table entry names another shader keeps its own (the shared bundle's special
/// shaders). If such a shader is unsupported, or Unity later reports one of its variants missing, the
/// renderers that use it are switched off: a missing particle effect is better than a magenta one.
/// </summary>
internal static class MapMaterials
{
    private const string Lit = "HDRP/Lit";
    private const string Unlit = "HDRP/Unlit";

    private static Shader _gameLit, _gameUnlit;
    private static readonly Dictionary<string, HashSet<string>> _keySets = new();

    // The common sets the engine report found in the game's own materials (engine §5). The census adds
    // every set actually loaded, so these only matter if the bar happens to lack one.
    private static readonly string[] KnownLit =
    {
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
    };
    private static readonly string[] KnownUnlit =
    {
        "", "_EMISSIVE_COLOR_MAP", "_SURFACE_TYPE_TRANSPARENT",
        "_ADD_PRECOMPUTED_VELOCITY,_ENABLE_FOG_ON_TRANSPARENT,_SURFACE_TYPE_TRANSPARENT",
    };

    /// <summary>Our own shaders (not the game's) in the loaded map, by name: watched for missing variants.</summary>
    private static readonly HashSet<string> _ownShaders = new(StringComparer.Ordinal);
    /// <summary>Own shaders to switch off on the main thread (set from Unity's log, which may be another thread).</summary>
    private static readonly HashSet<string> _badShaders = new(StringComparer.Ordinal);
    private static readonly object _lock = new();
    private static volatile bool _anyBad;
    private static Application.LogCallback _logHook;
    private static GameObject _root;

    private static string Canon(IEnumerable<string> keys) =>
        string.Join(",", keys.Where(k => !string.IsNullOrEmpty(k)).Distinct().OrderBy(k => k, StringComparer.Ordinal));

    /// <summary>
    /// The game's own Lit and Unlit, taken from the bar's renderers (Shader.Find as a fallback: neither
    /// shader is in our bundles, so the name is unambiguous), and every keyword set the game's loaded
    /// materials use with them. Must run before any of our materials is loaded. Says what it found.
    /// </summary>
    internal static string Census(Scene bar, out int litSets)
    {
        _gameLit = null; _gameUnlit = null;
        if (bar.IsValid() && bar.isLoaded)
            foreach (var root in bar.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    foreach (var m in r.sharedMaterials)
                    {
                        var sh = m != null ? m.shader : null;
                        if (sh == null) continue;
                        if (_gameLit == null && sh.name == Lit) _gameLit = sh;
                        if (_gameUnlit == null && sh.name == Unlit) _gameUnlit = sh;
                    }
                    if (_gameLit != null && _gameUnlit != null) break;
                }
                if (_gameLit != null && _gameUnlit != null) break;
            }
        _gameLit ??= Shader.Find(Lit);
        _gameUnlit ??= Shader.Find(Unlit);

        _keySets.Clear();
        _keySets[Lit] = new HashSet<string>(KnownLit);
        _keySets[Unlit] = new HashSet<string>(KnownUnlit);
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
        {
            var sh = m != null ? m.shader : null;
            if (sh == null) continue;
            bool lit = _gameLit != null && sh.Pointer == _gameLit.Pointer;
            bool unlit = _gameUnlit != null && sh.Pointer == _gameUnlit.Pointer;
            if (!lit && !unlit) continue;
            _keySets[lit ? Lit : Unlit].Add(Canon(m.shaderKeywords));
        }
        litSets = _gameLit != null ? _keySets[Lit].Count : -1;
        return $"the game's {Lit} {(_gameLit != null ? "found" : "MISSING")} ({_keySets[Lit].Count} keyword sets), " +
               $"{Unlit} {(_gameUnlit != null ? "found" : "MISSING")} ({_keySets[Unlit].Count} sets)";
    }

    /// <summary>
    /// The keyword set to give a re-pointed material: its own if the game has it; otherwise the largest
    /// set of the game's that it contains (a feature dropped, never a variant invented); otherwise the
    /// game's set that shares the most with it.
    /// </summary>
    private static (string Set, string Note) PickSet(string shader, string[] wanted)
    {
        string want = Canon(wanted ?? Array.Empty<string>());
        if (!_keySets.TryGetValue(shader, out var sets) || sets.Count == 0) return (want, "no census, kept as is");
        if (sets.Contains(want)) return (want, "the game has it");
        var mine = new HashSet<string>(want.Split(',', StringSplitOptions.RemoveEmptyEntries));
        string best = null; int bestScore = -1; bool subset = false;
        foreach (string s in sets)
        {
            var theirs = s.Split(',', StringSplitOptions.RemoveEmptyEntries);
            bool isSubset = theirs.All(mine.Contains);
            int shared = theirs.Count(mine.Contains);
            int score = (isSubset ? 1000 : 0) + shared * 10 - (theirs.Length - shared);
            if (score > bestScore || (score == bestScore && best != null && s.Length < best.Length)) { best = s; bestScore = score; subset = isSubset; }
        }
        var dropped = mine.Where(k => !best.Split(',').Contains(k));
        return (best, $"{(subset ? "trimmed" : "nearest game set")}, dropped [{string.Join(",", dropped)}]");
    }

    /// <summary>
    /// Every material in the map's non-scene bundles, re-pointed. Returns null when all is well, else
    /// why the map cannot show (a game shader missing or unsupported).
    /// </summary>
    internal static string Repoint(IEnumerable<Material> materials, MapPlan plan, out int repointed, out int own)
    {
        repointed = 0; own = 0;
        _ownShaders.Clear();
        lock (_lock) _badShaders.Clear();
        _anyBad = false;
        foreach (var m in materials)
        {
            if (m == null) continue;
            string was = m.shader != null ? m.shader.name : "none";
            plan.Materials.TryGetValue(m.name, out var entry);
            string target = entry.Shader ?? (was == Lit || was == Unlit ? was : null);
            // No table entry and no usable shader (route B left HDRP's out): Lit is the likely intent.
            bool guessed = false;
            if (target == null && (m.shader == null || !m.shader.isSupported || was.StartsWith("Hidden/", StringComparison.Ordinal))) { target = Lit; guessed = true; }

            if (target != Lit && target != Unlit)
            {
                own++;
                bool ok = m.shader != null && m.shader.isSupported;
                if (m.shader != null) _ownShaders.Add(m.shader.name);
                if (!ok) Bad(m.shader != null ? m.shader.name : m.name, "unsupported");
                MapApi.Log($"material {m.name}: keeps its own shader {was} (supported {ok})");
                continue;
            }

            var shader = target == Lit ? _gameLit : _gameUnlit;
            if (shader == null) return $"the game's {target} was not found for {m.name}";
            if (!shader.isSupported) return $"the game's {target} reports it is not supported";
            string[] wanted = entry.Keywords ?? m.shaderKeywords.Select(k => k).ToArray();
            int queue = entry.Queue != int.MinValue && entry.Shader != null ? entry.Queue : m.renderQueue;
            m.shader = shader;
            var (set, note) = PickSet(target, wanted);
            m.shaderKeywords = new Il2CppStringArray(set.Split(',', StringSplitOptions.RemoveEmptyEntries));
            m.renderQueue = queue;
            repointed++;
            if (note != "the game has it" || guessed)
                MapApi.Log($"material {m.name}: {was} -> the game's {target}, keywords [{set}] ({note}){(guessed ? ", shader guessed: not in maps.json" : "")}");
        }
        return null;
    }

    /// <summary>
    /// The map is on: watch Unity's log for a missing variant of one of our own shaders, and switch off
    /// at once any renderer whose own shader was already unsupported.
    /// </summary>
    internal static void Watch(GameObject root)
    {
        _root = root;
        if (_ownShaders.Count == 0) return;
        if (_logHook == null)
        {
            try
            {
                _logHook = (Action<string, string, LogType>)OnUnityLog;
                Application.add_logMessageReceived(_logHook);
            }
            catch (Exception e) { _logHook = null; MapApi.Log($"the shader watch could not start ({e.GetType().Name}); own shaders are unwatched"); }
        }
        Frame();
    }

    /// <summary>The map is gone: stop watching.</summary>
    internal static void Stop()
    {
        _root = null;
        _ownShaders.Clear();
        lock (_lock) _badShaders.Clear();
        _anyBad = false;
        if (_logHook != null)
        {
            try { Application.remove_logMessageReceived(_logHook); } catch { }
            _logHook = null;
        }
    }

    private static void Bad(string shader, string why)
    {
        lock (_lock)
        {
            if (!_badShaders.Add(shader)) return;
        }
        _anyBad = true;
        MapApi.Log($"own shader {shader}: {why}; its renderers will be switched off");
    }

    // Render-thread errors arrive here once per frame they happen; only the first match per shader counts.
    private static void OnUnityLog(string message, string stack, LogType type)
    {
        try
        {
            if (message == null || type == LogType.Log || message.Contains(MapApi.Tag)) return;
            if (message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) < 0 &&
                message.IndexOf("variant", StringComparison.OrdinalIgnoreCase) < 0) return;
            foreach (string s in _ownShaders)
                if (message.Contains(s, StringComparison.Ordinal))
                {
                    lock (_lock) { if (_badShaders.Contains(s)) return; _badShaders.Add(s); }
                    _anyBad = true;
                    return;
                }
        }
        catch { /* never in Unity's way */ }
    }

    /// <summary>Every frame while a map is on: a shader marked bad has its renderers switched off, once.</summary>
    internal static void Frame()
    {
        if (!_anyBad || _root == null) return;
        _anyBad = false;
        string[] bad;
        lock (_lock) bad = _badShaders.ToArray();
        int off = 0;
        foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            foreach (var m in r.sharedMaterials)
                if (m != null && m.shader != null && bad.Contains(m.shader.name)) { r.enabled = false; off++; break; }
        }
        if (off > 0) MapApi.Log($"{off} renderer(s) using [{string.Join(", ", bad)}] switched off: the game cannot draw them");
    }
}
