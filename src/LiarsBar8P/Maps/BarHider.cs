using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>Small helpers for the bar's scene, shared by the loader's parts.</summary>
internal static class MapScenes
{
    /// <summary>A root GameObject of a loaded scene by its exact name, or null.</summary>
    internal static GameObject Root(Scene scene, string name)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(name)) return null;
        foreach (var go in scene.GetRootGameObjects())
            if (go != null && go.name == name) return go;
        return null;
    }

    /// <summary>"Root/Child/Grandchild" under a scene, or null.</summary>
    internal static Transform Find(Scene scene, string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        int slash = path.IndexOf('/');
        var root = Root(scene, slash < 0 ? path : path.Substring(0, slash));
        if (root == null) return null;
        return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
    }

    /// <summary>The first transform anywhere in the scene with this exact name, inactive ones included.</summary>
    internal static Transform Named(Scene scene, string name)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(name)) return null;
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == null) continue;
            if (go.name == name) return go.transform;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == name) return t;
        }
        return null;
    }

    internal static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (var c = t; c != null; c = c.parent) parts.Add(c.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    /// <summary>The table of a base bar in its loaded scene, or null.</summary>
    internal static Transform Table(Scene bar, BaseBar b)
    {
        var settings = Root(bar, b.SettingsRoot);
        return settings != null ? settings.transform.Find(b.TablePath) : null;
    }
}

/// <summary>
/// Hides the base bar's decoration and puts it back exactly (design §1.7; proven by spike P11).
///
/// Components are switched off, never GameObjects: the game's settings switch whole light roots on and
/// off and hold references into them, the bear and the horse are Mirror scene objects every peer must
/// keep (all their renderers go, bone-parented props included), and the event lights are switched by the
/// game itself. Inactive objects are included, so a seasonal root the game turns on later is already hidden.
///
/// Every change is recorded once, with the value it had before the FIRST change, so restoring puts the
/// bar back as it was even if <see cref="Hide"/> ran again after the game's settings re-enabled
/// something.
/// </summary>
internal static class BarHider
{
    private enum Kind { Renderer, Light, Fog, Probe, ProbeData, Reverb, Mute }

    private sealed class Change
    {
        internal Component Part;
        internal Kind Kind;
        internal bool Was;
    }

    private static readonly List<Change> _changes = new();
    private static readonly Dictionary<(IntPtr, Kind), Change> _byPart = new();
    private static Scene _bar;
    private static BaseBar _base;

    /// <summary>How many components are hidden now (the driver's state line).</summary>
    internal static int Count => _changes.Count;

    /// <summary>
    /// Switch the bar's decoration off. Again after the game's settings applied: anything they turned
    /// back on goes off again, keeping the first recorded value. Returns a one-line summary.
    /// </summary>
    internal static string Hide(Scene bar, BaseBar b, bool hideTable)
    {
        if (_changes.Count > 0 && (_base != b || _bar.handle != bar.handle)) Forget();
        _bar = bar;
        _base = b;
        var counts = new int[Enum.GetValues(typeof(Kind)).Length];

        void Off(Component c, Kind k, bool on, Action off)
        {
            if (c == null || !on) return;
            var key = (c.Pointer, k);
            if (!_byPart.ContainsKey(key))
            {
                var change = new Change { Part = c, Kind = k, Was = true };
                _byPart[key] = change;
                _changes.Add(change);
            }
            off();
            counts[(int)k]++;
        }

        foreach (string name in b.HideRoots)
        {
            var root = MapScenes.Root(bar, name);
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Off(r, Kind.Renderer, r.enabled, () => r.enabled = false);
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (b.KeepLights.Contains(l.name)) continue;
                Off(l, Kind.Light, l.enabled, () => l.enabled = false);
            }
            foreach (var f in root.GetComponentsInChildren<LocalVolumetricFog>(true)) Off(f, Kind.Fog, f.enabled, () => f.enabled = false);
            foreach (var p in root.GetComponentsInChildren<ReflectionProbe>(true)) Off(p, Kind.Probe, p.enabled, () => p.enabled = false);
            foreach (var p in root.GetComponentsInChildren<HDAdditionalReflectionData>(true)) Off(p, Kind.ProbeData, p.enabled, () => p.enabled = false);
            foreach (var z in root.GetComponentsInChildren<AudioReverbZone>(true)) Off(z, Kind.Reverb, z.enabled, () => z.enabled = false);
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) Off(a, Kind.Mute, !a.mute, () => a.mute = true);
        }
        // The actors: every renderer (skinned bodies and the props on their bones) and every sound; never the objects.
        foreach (string name in b.ActorRoots)
        {
            var root = MapScenes.Root(bar, name);
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Off(r, Kind.Renderer, r.enabled, () => r.enabled = false);
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) Off(a, Kind.Mute, !a.mute, () => a.mute = true);
        }
        var sound = MapScenes.Root(bar, b.SoundRoot);
        if (sound != null)
            foreach (var a in sound.GetComponentsInChildren<AudioSource>(true))
                if (b.MutePrefixes.Any(p => a.name.StartsWith(p, StringComparison.Ordinal))) Off(a, Kind.Mute, !a.mute, () => a.mute = true);

        // The visible table: the table's own renderer only, never its children (the turn arrows and circles).
        string table = "kept (the map shows it)";
        if (hideTable)
        {
            var t = MapScenes.Table(bar, b);
            var tr = t != null ? t.GetComponent<MeshRenderer>() : null;
            if (tr != null) Off(tr, Kind.Renderer, tr.enabled, () => tr.enabled = false);
            table = tr == null ? "not found" : tr.enabled ? "STILL ON" : "off";
        }

        return $"hidden {_changes.Count} (this pass: renderers {counts[(int)Kind.Renderer]}, lights {counts[(int)Kind.Light]}, " +
               $"fog {counts[(int)Kind.Fog]}, reflection probes {counts[(int)Kind.Probe]}+{counts[(int)Kind.ProbeData]}, " +
               $"reverb {counts[(int)Kind.Reverb]}, muted {counts[(int)Kind.Mute]}); table renderer {table}";
    }

    /// <summary>Everything hidden back exactly as it was. Says how it went. Never throws.</summary>
    internal static string Restore()
    {
        if (_changes.Count == 0) return "nothing was hidden";
        int restored = 0, gone = 0;
        foreach (var c in _changes)
        {
            try
            {
                if (c.Part == null) { gone++; continue; }
                switch (c.Kind)
                {
                    case Kind.Renderer: c.Part.TryCast<Renderer>().enabled = c.Was; break;
                    case Kind.Light: c.Part.TryCast<Light>().enabled = c.Was; break;
                    case Kind.Fog: c.Part.TryCast<LocalVolumetricFog>().enabled = c.Was; break;
                    case Kind.Probe: c.Part.TryCast<ReflectionProbe>().enabled = c.Was; break;
                    case Kind.ProbeData: c.Part.TryCast<HDAdditionalReflectionData>().enabled = c.Was; break;
                    case Kind.Reverb: c.Part.TryCast<AudioReverbZone>().enabled = c.Was; break;
                    case Kind.Mute: c.Part.TryCast<AudioSource>().mute = !c.Was; break;
                }
                restored++;
            }
            catch { gone++; }
        }
        string said = $"restored {restored} of {_changes.Count}{(gone > 0 ? $", {gone} no longer there" : "")}";
        Forget();
        return said;
    }

    /// <summary>The bar's scene is gone (the match ended): its objects went with it, so nothing to put back.</summary>
    internal static void Forget()
    {
        _changes.Clear();
        _byPart.Clear();
        _base = null;
        _bar = default;
    }

    /// <summary>How many hidden parts are on again (after the game's settings applied), for the log.</summary>
    internal static int BackOn()
    {
        int n = 0;
        foreach (var c in _changes)
        {
            try
            {
                if (c.Part == null) continue;
                bool on = c.Kind switch
                {
                    Kind.Renderer => c.Part.TryCast<Renderer>().enabled,
                    Kind.Light => c.Part.TryCast<Light>().enabled,
                    Kind.Fog => c.Part.TryCast<LocalVolumetricFog>().enabled,
                    Kind.Probe => c.Part.TryCast<ReflectionProbe>().enabled,
                    Kind.ProbeData => c.Part.TryCast<HDAdditionalReflectionData>().enabled,
                    Kind.Reverb => c.Part.TryCast<AudioReverbZone>().enabled,
                    _ => !c.Part.TryCast<AudioSource>().mute,
                };
                if (on) n++;
            }
            catch { }
        }
        return n;
    }

    /// <summary>The key and event lights, untouched by design: for the log after a hide or a settings apply.</summary>
    internal static string KeyLights(Scene bar, BaseBar b)
    {
        var parts = new List<string>();
        if (bar.IsValid() && bar.isLoaded)
            foreach (var root in bar.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                    if (l != null && b.KeepLights.Contains(l.name))
                        parts.Add($"{MapScenes.PathOf(l.transform)} activeSelf {l.gameObject.activeSelf} enabled {l.enabled}");
            }
        return parts.Count == 0 ? "none found" : string.Join("; ", parts);
    }
}
