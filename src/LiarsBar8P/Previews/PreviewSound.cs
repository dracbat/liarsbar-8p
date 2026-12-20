using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Audio;

namespace LiarsBar8P;

/// <summary>
/// Sound for the previews, at the player's own volume.
///
/// The game sets every volume only on its mixer ("Mixer": Master, with Music and SFX under it, and
/// Interface, Piano and the rest under those), never on its sources. A source the mod makes with no
/// mixer group would play at full volume even for a player who has muted the game, so every
/// preview source goes through one of the game's own groups: <see cref="Source"/> does that.
///
/// The main menu's radio (its MusicManager) plays on: <see cref="PreviewWindow.HushMenuMusic"/>
/// pauses it while a preview that makes its own sound is open, and the window plays it on again as
/// it closes, from where it was. That is the radio's own pause, so nothing of the game's is saved.
/// </summary>
internal static class PreviewSound
{
    /// <summary>The game's mixer, by its asset name.</summary>
    private const string MixerName = "Mixer";

    private static readonly Dictionary<string, AudioMixerGroup> _groups = new(StringComparer.Ordinal);
    private static readonly HashSet<string> _saidMissing = new(StringComparer.Ordinal);

    private static AudioSource _hushed;

    /// <summary>
    /// One of the game's mixer groups by name ("Interface", "SFX", "Music", "Piano", "Master"), or
    /// null if the game has none by that name. Found once, then kept while it lives.
    /// </summary>
    internal static AudioMixerGroup Group(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (_groups.TryGetValue(name, out var kept) && kept != null) return kept;

        AudioMixerGroup found = null;
        try
        {
            foreach (var any in Resources.FindObjectsOfTypeAll(Il2CppType.Of<AudioMixerGroup>()))
            {
                var group = any != null ? any.TryCast<AudioMixerGroup>() : null;
                if (group == null || group.name != name) continue;
                if (OfGameMixer(group)) { found = group; break; }
                found ??= group;   // another mixer's group of that name, if the game's own is not loaded
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] could not look for the mixer group {name}: {e.Message}"); }

        _groups[name] = found;
        if (found == null && _saidMissing.Add(name))
            Plugin.Log.LogWarning($"[preview] the game has no mixer group {name} loaded: a preview's sound there would ignore the player's volume, so it gets none");
        return found;
    }

    /// <summary>The group is on the game's own mixer. A mixer that cannot be asked counts as the game's: the name alone has to do.</summary>
    private static bool OfGameMixer(AudioMixerGroup group)
    {
        try
        {
            var mixer = group.audioMixer;
            return mixer != null && mixer.name == MixerName;
        }
        catch { return true; }
    }

    /// <summary>
    /// A flat (2D) sound source on <paramref name="host"/>, quiet until played, through the game's
    /// <paramref name="group"/> so the player's volume settings hold. Null when that group cannot be
    /// found: a preview stays silent rather than play past the player's volume.
    /// </summary>
    internal static AudioSource Source(GameObject host, string group = "Interface")
    {
        if (host == null) return null;
        var output = Group(group);
        if (output == null) return null;

        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = output;
        return source;
    }

    /// <summary>The main menu radio's own source, or null away from the menu.</summary>
    internal static AudioSource MenuMusic
    {
        get
        {
            try
            {
                var radio = UnityEngine.Object.FindObjectOfType<MusicManager>();
                return radio != null ? radio.Music : null;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[preview] could not find the menu's radio: {e.Message}");
                return null;
            }
        }
    }

    /// <summary>The radio, paused if it is playing. True if this paused it.</summary>
    internal static bool Hush()
    {
        if (_hushed != null) return true;
        var music = MenuMusic;
        if (music == null || !music.isPlaying) return false;
        music.Pause();
        _hushed = music;
        Plugin.Log.LogInfo("[preview] the menu's radio is paused");
        return true;
    }

    /// <summary>The radio playing on from where it was, if <see cref="Hush"/> paused it and it is still there.</summary>
    internal static void Unhush()
    {
        var music = _hushed;
        _hushed = null;
        if (music == null) return;
        try
        {
            music.UnPause();
            Plugin.Log.LogInfo("[preview] the menu's radio plays on");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] the menu's radio could not play on: {e.Message}"); }
    }

    /// <summary>For the test driver.</summary>
    internal static string Describe()
    {
        var music = MenuMusic;
        return $"radio {(music == null ? "not found" : music.isPlaying ? "playing" : "not playing")}, paused by a preview: {_hushed != null}";
    }
}
