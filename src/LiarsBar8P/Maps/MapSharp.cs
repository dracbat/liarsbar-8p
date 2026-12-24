using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsBar8P.Maps;

/// <summary>
/// The textures of a map that streams them, as sharp as the game lets them be, from its first frame.
///
/// The maps of the release (v4.1.0) store every texture whole, baked light too: not streamed, and the quality
/// level's own limit ignored. Those arrive at full size at every level, and nothing is asked for here. This is for
/// maps that are stored the old way, as v4.0.1's were and as the import rules of the map tools still do it.
///
/// Of a streamed texture the game loads only as fine a step (mip) as it thinks the camera can see, and starts two
/// steps below the best. It reckons that from the distance and from one number in every mesh, how much surface a
/// whole texture covers there. Meshes built by a script say 1, whatever their size, and for particles and lines
/// the engine never leaves its start: so signs, prints, goods and the views outside stayed up to two steps, with
/// a sixteenth of their pixels, too blurred.
///
/// So the best step of every streamed texture the map brought is asked for once its materials are loaded, before
/// its scene is (HDRP asks the same way for its decals), and let go when the map goes. The engine has the last
/// word: it loads nothing finer than the level's limit (one step off at quality 2, two at 1, three at 0) unless
/// the texture ignores it, and with its memory budget full it takes up to two more steps from every streamed
/// texture, asked for or not. The game's own textures overfill that budget at quality 0 to 2, so what is asked for
/// here comes in full only at quality 3. Measured on ten built maps: at most 8 MB more there than the engine loads
/// by itself, within a few frames.
///
/// Streamed lightmaps are left to the engine: the camera stands inside the meshes they light, so it loads the best
/// it may by itself. A fault here costs only the sharpness, never the map.
/// </summary>
internal static class MapSharp
{
    private static readonly List<Texture2D> _asked = new();
    private static int _whole;

    /// <summary>Test only (<c>map sharp off</c>): the engine picks the steps by itself, as before v4.1.0.</summary>
    internal static bool TestOff;

    /// <summary>Asks for the best step of every texture on these materials. Says what it did.</summary>
    internal static string Ask(IEnumerable<Material> materials)
    {
        Stop();
        try
        {
            var seen = new HashSet<IntPtr>();
            var slots = new Dictionary<IntPtr, List<string>>();
            foreach (var m in materials)
            {
                var shader = m != null ? m.shader : null;
                if (shader == null) continue;
                if (!slots.TryGetValue(shader.Pointer, out var names)) slots[shader.Pointer] = names = Slots(shader);
                foreach (string slot in names)
                {
                    var t = m.GetTexture(slot)?.TryCast<Texture2D>();
                    if (t == null || !seen.Add(t.Pointer)) continue;
                    if (t.streamingMipmaps) _asked.Add(t); else _whole++;
                }
            }
            if (TestOff) return $"textures: {_asked.Count} left to the engine by a test, {_whole} always whole";
            foreach (var t in _asked) t.requestedMipmapLevel = 0;
            return $"textures: the best step of {_asked.Count} asked for, {_whole} always whole";
        }
        catch (Exception e)
        {
            Stop();
            return $"textures: left to the engine ({e.GetType().Name}: {e.Message})";
        }
    }

    /// <summary>A shader's texture slots by name. (Material.GetTexturePropertyNames says the same, but the game's build has it stripped.)</summary>
    private static List<string> Slots(Shader shader)
    {
        var names = new List<string>();
        for (int i = 0, n = shader.GetPropertyCount(); i < n; i++)
            if (shader.GetPropertyType(i) == ShaderPropertyType.Texture) names.Add(shader.GetPropertyName(i));
        return names;
    }

    /// <summary>The map is going: every request back. Before its bundles close, which destroys the textures.</summary>
    internal static void Stop()
    {
        foreach (var t in _asked)
            try { if (t != null) t.ClearRequestedMipmapLevel(); } catch { }
        _asked.Clear();
        _whole = 0;
    }

    /// <summary>How many of them are there at the best step this quality level has.</summary>
    internal static string Describe()
    {
        try
        {
            int there = _asked.Count(t => t != null && t.loadedMipmapLevel <= Best(t));
            return $"textures: {there} of {_asked.Count} at their best step{(TestOff ? " (left to the engine by a test)" : "")}, {_whole} always whole";
        }
        catch (Exception e) { return $"textures: not known ({e.GetType().Name})"; }
    }

    /// <summary>The finest step the quality level lets the engine load: 0 is the texture's own size.</summary>
    private static int Best(Texture2D t) => Math.Min(t.activeMipmapLimit, t.mipmapCount - 1);

    // ------------------------------------------------------------------ the driver's "map sharp ..." (test copies only)

    /// <summary><c>map sharp off</c> and <c>on</c>: as the engine picks by itself, and as the mod asks. For the map that is up as well.</summary>
    internal static string Test(bool off)
    {
        TestOff = off;
        if (_asked.Count == 0) return "from the next map on";
        foreach (var t in _asked)
        {
            if (t == null) continue;
            if (off) t.ClearRequestedMipmapLevel(); else t.requestedMipmapLevel = 0;
        }
        // Let go of, a step stays loaded until the memory is needed, unless the engine is told otherwise.
        string dropped = off ? ", " + Try(() => { Discard(true); return "what is not needed goes"; }) : Try(() => { Discard(false); return ""; });
        return $"{_asked.Count} textures {(off ? "left to the engine" : "asked for")}{dropped}";
    }

    /// <summary><c>map sharp list [n]</c>: the engine's memory, then the map's largest textures, one a line.</summary>
    internal static IEnumerable<string> Lines(int most)
    {
        yield return $"quality {QualitySettings.GetQualityLevel()}, {Describe()}; {Try(Totals)}";
        foreach (var t in _asked.Where(t => t != null).OrderByDescending(t => (long)t.width * t.height).ThenBy(t => t.name, StringComparer.Ordinal).Take(most))
            yield return Try(() => string.Format(CultureInfo.InvariantCulture, "{0}|{1}x{2}|{3}|loaded {4}|desired {5}|requested {6}|limit {7}|calculated {8}",
                t.name, t.width, t.height, t.format, t.loadedMipmapLevel, t.desiredMipmapLevel, t.requestedMipmapLevel, t.activeMipmapLimit, t.calculatedMipmapLevel));
    }

    // Engine calls the game itself does not use: each in a method of its own, so that one this build lacks fails alone.
    private static string Try(Func<string> what)
    {
        try { return what(); }
        catch (Exception e) { return $"not in this game ({e.GetType().Name})"; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Discard(bool on) => Texture.streamingTextureDiscardUnusedMips = on;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Totals() => string.Format(CultureInfo.InvariantCulture,
        "all textures of the game: current {0:F1} MB, target {1:F1}, desired {2:F1}, everything whole {3:F1}, budget {4:F0}",
        Texture.currentTextureMemory / 1048576.0, Texture.targetTextureMemory / 1048576.0, Texture.desiredTextureMemory / 1048576.0,
        Texture.totalTextureMemory / 1048576.0, QualitySettings.streamingMipmapsMemoryBudget);
}
