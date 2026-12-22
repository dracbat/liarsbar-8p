using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>
/// The map's sound (design §1.12; spike P9). Bundle AudioSources come with no mixer group of the game's,
/// so they would ignore the game's volume sliders: at the swap every one of them is put on the group of
/// the bar's own ambience source (the Underground's SFX/EnvSFX (1), group "Ambience"). The bar's ambience
/// is muted by the hider. The Manager's music is not this class's: a map with its own plays it there (MapMusic).
///
/// One-shots (thunder, creaks) are played by MapFx from clips in the map's bundles, through one pooled
/// AudioSource per anchor, created under the map's root so it goes with the map's scene.
/// </summary>
internal static class MapAudio
{
    // Relative to authored levels, before the player's mixer and volume settings.
    private const float MapGain = 0.7f;
    private static AudioMixerGroup _group;
    private static readonly Dictionary<string, AudioClip> _clips = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, AudioSource> _pool = new(StringComparer.Ordinal);
    private static GameObject _root;

    /// <summary>The clips in the map's non-scene bundles, by name, for the one-shots and the music.</summary>
    internal static void LoadClips(IEnumerable<AssetBundle> bundles)
    {
        _clips.Clear();
        foreach (var ab in bundles)
        {
            if (ab == null || ab.isStreamedSceneAssetBundle) continue;
            var all = ab.LoadAllAssets(Il2CppType.Of<AudioClip>());
            if (all == null) continue;
            foreach (var o in all)
            {
                var c = o != null ? o.TryCast<AudioClip>() : null;
                if (c != null) _clips[c.name] = c;
            }
        }
    }

    internal static AudioClip Clip(string name) => name != null && _clips.TryGetValue(name, out var c) ? c : null;

    /// <summary>At the swap: every map sound on the game's mixer group. Says what it did.</summary>
    internal static string Hook(GameObject root, Scene bar, string mixerFrom)
    {
        bool firstHook = _root != root;
        _root = root;
        _group = null;
        var from = MapScenes.Find(bar, mixerFrom);
        var src = from != null ? from.GetComponent<AudioSource>() : null;
        _group = src != null ? src.outputAudioMixerGroup : null;
        int n = 0;
        foreach (var a in root.GetComponentsInChildren<AudioSource>(true))
        {
            if (a == null) continue;
            if (firstHook) a.volume *= MapGain;
            if (_group != null) a.outputAudioMixerGroup = _group;
            n++;
        }
        string group = _group != null ? _group.name : src == null ? $"NOT FOUND ({mixerFrom} has no AudioSource)" : "none";
        return $"{n} sound(s) on the mixer group {group}, {_clips.Count} one-shot clip(s)";
    }

    /// <summary>One clip, once, at an anchor under the map's root (null: no anchor, heard everywhere).</summary>
    internal static bool Play(string clipName, float volume, string at)
    {
        var clip = Clip(clipName);
        if (clip == null || _root == null) return false;
        string key = at ?? "";
        if (!_pool.TryGetValue(key, out var source) || source == null)
        {
            var anchor = string.IsNullOrEmpty(at) ? _root.transform : _root.transform.Find(at);
            if (anchor == null) return false;
            var go = new GameObject("LB8P_OneShot");
            // Parented under the map, so it moves into the map's scene and goes when it unloads.
            go.transform.SetParent(anchor, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = string.IsNullOrEmpty(at) ? 0f : 1f;
            source.minDistance = 4f;
            source.maxDistance = 60f;
            if (_group != null) source.outputAudioMixerGroup = _group;
            _pool[key] = source;
        }
        source.PlayOneShot(clip, Mathf.Clamp01(volume) * MapGain);
        return true;
    }

    /// <summary>The map is going or gone: forget the sources and the clips (the bundles own them).</summary>
    internal static void Forget()
    {
        foreach (var s in _pool.Values)
            try { if (s != null) s.Stop(); } catch { }
        _pool.Clear();
        _clips.Clear();
        _group = null;
        _root = null;
    }
}
