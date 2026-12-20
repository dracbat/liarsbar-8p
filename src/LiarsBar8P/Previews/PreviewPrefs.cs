using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The game's own PlayerPrefs, untouched by a preview: the developers' unreleased code saves its
/// settings there (the piano's octave and timing, say), and a preview must never write the game's
/// PlayerPrefs. While a preview that names a key's beginning in <see cref="IPreview.PrefsPrefixes"/>
/// is open, and for a second after it closes (its objects go at the end of that frame; for one with
/// scenes of its own, only until the main menu is up again, whose own settings saves are the game's),
/// a write to such a key stops here and is kept in the preview's own <see cref="PreviewStore"/> under
/// the same key instead. Every other key, and every key at any other time, goes through untouched: the
/// day the developers release the real thing, its settings save as they should.
///
/// Patched only when a preview that needs it first opens (<see cref="PreviewHub"/>), so a copy that
/// never opens one has no patch here at all. The game's code calls these four with the key as a
/// plain string; each read is left alone, so the game's code finds nothing and uses its defaults.
/// Arguments are taken by position: a parameter renamed by an update cannot fail the patch.
/// </summary>
[HarmonyPatch]
internal static class PreviewPrefs
{
    private static readonly HashSet<string> _said = new(StringComparer.Ordinal);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetInt))]
    private static bool SetInt(string __0, int __1) => Through(__0, __1.ToString(CultureInfo.InvariantCulture));

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetFloat))]
    private static bool SetFloat(string __0, float __1) => Through(__0, __1.ToString("R", CultureInfo.InvariantCulture));

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetString))]
    private static bool SetString(string __0, string __1) => Through(__0, __1 ?? "");

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.DeleteKey))]
    private static bool DeleteKey(string __0) => Through(__0, null);

    /// <summary>True: the game's own write goes ahead. False: it was a preview's, and is kept in the preview's own storage.</summary>
    private static bool Through(string key, string value)
    {
        IPreview keeper;
        try { keeper = PreviewHub.PrefsKeeper(key); }
        catch { return true; }
        if (keeper == null) return true;

        try
        {
            var store = PreviewStore.For(keeper.Id);
            if (value == null) store.Remove(key);
            else store.Set(key, value);
            if (_said.Add(key))
                Plugin.Log.LogInfo($"[preview] {keeper.Id}: the game's setting {key} is kept in the mod's own storage, not the game's");
        }
        catch (Exception e)
        {
            // Still never the game's: a key the store cannot keep is only lost for this session.
            if (_said.Add(key)) Plugin.Log.LogWarning($"[preview] {keeper.Id}: the game's setting {key} was not written anywhere: {e.Message}");
        }
        return false;
    }
}
