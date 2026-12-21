using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// The framework's three fixed effect kinds (design §1.3 fx, §1.12). Loops are AnimationClips inside the
/// map and need no code; these are the ones that need randomness or the game's mixer:
/// - <c>flicker</c>: light intensity noise on the named lights (braziers, candles);
/// - <c>lightning</c>: a short multi-stroke flash on named lights and emissive renderers, then a thunder
///   one-shot after a delay;
/// - <c>oneShot</c>: a random clip from a list, at random intervals, at an anchor.
/// Names are paths under the map's root, with <c>*</c> matching within one name ("Lights/RT_Brazier_*").
///
/// Light changes multiply each light's own intensity, recorded once, so a light both flickering and
/// flashing is right, and a tier that switched the light off keeps it off. At the LOW tier the light
/// effects rest (the map's realtime lights are off there anyway) and one-shots come half as often.
/// Everything here is the map's own and goes with its scene.
/// </summary>
internal static class MapFx
{
    private sealed class LightState
    {
        internal Light Light;
        internal float Base;
        internal float Factor = 1f;
    }

    private sealed class EmissiveState
    {
        internal Material Material;
        internal Color Base;
        internal float Factor = 1f;
    }

    private sealed class Running
    {
        internal MapPlan.Fx Fx;
        internal readonly List<LightState> Lights = new();
        internal readonly List<EmissiveState> Emissives = new();
        internal float Seed;
        internal float Next;          // the next strike or one-shot (unscaled time)
        internal float FlashStart = -1f;
        internal float ThunderAt = -1f;
    }

    private const string Emissive = "_EmissiveColor";
    private static readonly List<Running> _running = new();
    private static readonly Dictionary<IntPtr, LightState> _lights = new();
    private static readonly Dictionary<IntPtr, EmissiveState> _emissives = new();
    private static readonly System.Random _random = new();

    /// <summary>The flash's strokes: (start, length) in seconds from its start.</summary>
    private static readonly (float At, float For)[] Strokes = { (0f, 0.08f), (0.16f, 0.06f), (0.3f, 0.18f) };

    /// <summary>The map is on: find each effect's lights, renderers and clips. Says what it found.</summary>
    internal static string Start(GameObject root, MapPlan plan)
    {
        Stop();
        var paths = new List<(Transform T, string Path)>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t != root.transform) paths.Add((t, Relative(root.transform, t)));

        var counts = new Dictionary<string, int>();
        var missing = new List<string>();
        float now = Time.unscaledTime;
        foreach (var fx in plan.Effects)
        {
            var run = new Running { Fx = fx, Seed = (float)_random.NextDouble() * 100f };
            if (fx.Lights != null)
            {
                var match = Pattern(fx.Lights);
                foreach (var (t, path) in paths)
                    if (match.IsMatch(path))
                        foreach (var l in t.GetComponents<Light>())
                            if (l != null) run.Lights.Add(LightOf(l));
            }
            if (fx.Renderers != null && fx.Kind == "lightning")
            {
                var match = Pattern(fx.Renderers);
                foreach (var (t, path) in paths)
                    if (match.IsMatch(path))
                        foreach (var r in t.GetComponents<Renderer>())
                            if (r != null)
                                foreach (var m in r.sharedMaterials)
                                    if (m != null && m.HasProperty(Emissive)) run.Emissives.Add(EmissiveOf(m));
            }
            foreach (string c in fx.Clips)
                if (MapAudio.Clip(c) == null) missing.Add(c);
            if (fx.Kind != "flicker") run.Next = now + Wait(fx.Every);
            _running.Add(run);
            counts[fx.Kind] = counts.TryGetValue(fx.Kind, out int n) ? n + 1 : 1;
        }
        if (_running.Count == 0) return "effects: none";
        var sb = new StringBuilder("effects:");
        foreach (var kv in counts) sb.Append($" {kv.Value} {kv.Key}");
        sb.Append($"; {_lights.Count} light(s), {_emissives.Count} emissive material(s)");
        if (missing.Count > 0) sb.Append($"; clips not in the bundles: {string.Join(", ", missing)}");
        return sb.ToString();
    }

    /// <summary>Every frame while the map is on.</summary>
    internal static void Frame()
    {
        if (_running.Count == 0) return;
        float now = Time.unscaledTime;
        bool low = MapTiers.Current == MapTiers.Tier.Low;
        foreach (var s in _lights.Values) s.Factor = 1f;
        foreach (var e in _emissives.Values) e.Factor = 1f;

        foreach (var run in _running)
        {
            var fx = run.Fx;
            switch (fx.Kind)
            {
                case "flicker":
                    if (low) break;
                    {
                        // Two octaves of smooth noise: a slow sway and a quicker flutter.
                        float t = now * fx.Speed + run.Seed;
                        float n = (Mathf.PerlinNoise(t, run.Seed) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 2.7f, run.Seed + 7f) - 0.5f) * 0.6f;
                        float f = Mathf.Max(0f, 1f + fx.Amount * n);
                        foreach (var l in run.Lights) l.Factor *= f;
                    }
                    break;

                case "lightning":
                    if (now >= run.Next && run.FlashStart < 0f)
                    {
                        run.FlashStart = now;
                        run.ThunderAt = now + Wait(fx.Delay);
                        run.Next = now + Wait(fx.Every) * (low ? 2f : 1f);
                    }
                    if (run.FlashStart >= 0f)
                    {
                        float into = now - run.FlashStart;
                        float f = 1f;
                        foreach (var (at, len) in Strokes)
                            if (into >= at && into < at + len) f = 1f + fx.Strength * (1f - (into - at) / len);
                        if (into > 0.6f) run.FlashStart = -1f;
                        if (!low) foreach (var l in run.Lights) l.Factor *= f;
                        foreach (var e in run.Emissives) e.Factor *= f;
                    }
                    if (run.ThunderAt >= 0f && now >= run.ThunderAt)
                    {
                        run.ThunderAt = -1f;
                        PlayOne(fx);
                    }
                    break;

                case "oneShot":
                    if (now >= run.Next)
                    {
                        run.Next = now + Wait(fx.Every) * (low ? 2f : 1f);
                        PlayOne(fx);
                    }
                    break;
            }
        }

        foreach (var s in _lights.Values)
            if (s.Light != null) s.Light.intensity = s.Base * s.Factor;
        foreach (var e in _emissives.Values)
            if (e.Material != null) e.Material.SetColor(Emissive, e.Base * e.Factor);
    }

    /// <summary>Every light and emissive back to its own value, and nothing running. Never throws.</summary>
    internal static void Stop()
    {
        foreach (var s in _lights.Values)
            try { if (s.Light != null) s.Light.intensity = s.Base; } catch { }
        foreach (var e in _emissives.Values)
            try { if (e.Material != null) e.Material.SetColor(Emissive, e.Base); } catch { }
        _lights.Clear();
        _emissives.Clear();
        _running.Clear();
    }

    /// <summary>The map's scene is gone: its lights and materials with it.</summary>
    internal static void Forget()
    {
        _lights.Clear();
        _emissives.Clear();
        _running.Clear();
    }

    internal static int Count => _running.Count;

    private static void PlayOne(MapPlan.Fx fx)
    {
        if (fx.Clips.Length == 0) return;
        string clip = fx.Clips[_random.Next(fx.Clips.Length)];
        MapAudio.Play(clip, fx.Volume, fx.At);
    }

    private static float Wait(Vector2 range) => range.x + (float)_random.NextDouble() * Mathf.Max(0f, range.y - range.x);

    private static LightState LightOf(Light l)
    {
        if (!_lights.TryGetValue(l.Pointer, out var s)) _lights[l.Pointer] = s = new LightState { Light = l, Base = l.intensity };
        return s;
    }

    private static EmissiveState EmissiveOf(Material m)
    {
        if (!_emissives.TryGetValue(m.Pointer, out var s)) _emissives[m.Pointer] = s = new EmissiveState { Material = m, Base = m.GetColor(Emissive) };
        return s;
    }

    private static string Relative(Transform root, Transform t)
    {
        var parts = new List<string>();
        for (var c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    /// <summary>"Lights/RT_Brazier_*" as a regex over a path under the root: * stays within one name.</summary>
    private static Regex Pattern(string glob) =>
        new("^" + Regex.Escape(glob).Replace("\\*", "[^/]*") + "$", RegexOptions.CultureInvariant);
}
