using System;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The piano's settings, read back from the mod's own storage. The developers' piano saves its
/// settings in the game's PlayerPrefs, under keys that start <see cref="PianoPreview.SettingsKeys"/>:
/// the audio and visual delay and the notes-on-the-beat snap from its timing screen, the lane keys,
/// and free play's octave, loudness, touch, key labels, metronome and MIDI keyboard. The hub keeps
/// every such write in the mod's own storage instead (<see cref="IPreview.PrefsPrefixes"/>); this
/// is the other half: while the piano is open, its reads of those keys answer from the same
/// storage, so its code finds the player's settings where it left them, and the game's PlayerPrefs
/// are neither written nor read for them.
///
/// A key the player never set reads as the caller's own default, as PlayerPrefs would, except the
/// MIDI keyboard: unless the player has picked one with CHANGE in free play, it reads as the
/// developers' own "off" ("-"), so no MIDI keyboard is ever opened by itself, taking it from any
/// other program that uses it. Their "any keyboard" ("", which their CHANGE saves when no keyboard
/// is plugged in) counts as not picked. Once the player has picked one, it opens again by itself,
/// as in the developers' game. Every other key, and these keys whenever the piano is shut, go
/// straight to the game's PlayerPrefs, untouched.
///
/// Only the two overloads the piano's code calls (each with a default), taken by position.
/// </summary>
[HarmonyPatch]
internal static class PianoSettings
{
    /// <summary>The developers' MIDI keyboard setting, and their word for none.</summary>
    private const string MidiKey = PianoPreview.SettingsKeys + "Midi";
    private const string MidiOff = "-";

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.GetInt), typeof(string), typeof(int))]
    private static bool GetInt(string __0, int __1, ref int __result)
    {
        var store = Mine(__0);
        if (store == null) return true;
        try { __result = store.GetInt(__0, __1); }
        catch { __result = __1; }
        PianoRig.SettingsRead++;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.GetString), typeof(string), typeof(string))]
    private static bool GetString(string __0, string __1, ref string __result)
    {
        var store = Mine(__0);
        if (store == null) return true;
        string value;
        try { value = store.GetString(__0, null); }
        catch { value = null; }
        if (__0 == MidiKey) __result = string.IsNullOrEmpty(value) ? MidiOff : value;
        else __result = value ?? __1;
        PianoRig.SettingsRead++;
        return false;
    }

    /// <summary>The piano's storage, if this is one of its keys and it is open; else null, and the game's own read goes ahead.</summary>
    private static PreviewStore Mine(string key)
    {
        var store = PianoRig.Settings;
        if (store == null || key == null || !key.StartsWith(PianoPreview.SettingsKeys, StringComparison.Ordinal)) return null;
        return store;
    }
}
