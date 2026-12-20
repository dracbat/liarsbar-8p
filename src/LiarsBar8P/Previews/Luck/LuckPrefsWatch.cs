using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// For a copy the test kit started only (<see cref="LuckPreview.Patches"/>): counts every write to
/// the game's own PlayerPrefs while the slot machine preview is open, so a test can show that the
/// developers' code it runs saves nothing there (the preview's rule, and what its own checks of their
/// code found). It only counts: each write goes ahead exactly as it would, and the count is said as
/// the preview closes and in its state. A player's copy never has this patch.
///
/// Arguments are taken by position, as <see cref="PreviewPrefs"/> takes them, and the key is never
/// logged: only how many writes there were.
/// </summary>
[HarmonyPatch]
internal static class LuckPrefsWatch
{
    private static bool _watching;

    /// <summary>The patch is on in this copy.</summary>
    internal static bool On { get; private set; }

    /// <summary>The game's own settings writes since the preview last opened.</summary>
    internal static int Count { get; private set; }

    internal static void Start()
    {
        Count = 0;
        _watching = true;
    }

    /// <summary>Stopped; how many writes there were while it watched.</summary>
    internal static int Stop()
    {
        _watching = false;
        return Count;
    }

    private static void Saw()
    {
        On = true;
        if (_watching) Count++;
    }

    [HarmonyPrepare]
    private static bool Prepare()
    {
        On = true;
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetInt))]
    private static void SetInt() => Saw();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetFloat))]
    private static void SetFloat() => Saw();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetString))]
    private static void SetString() => Saw();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.DeleteKey))]
    private static void DeleteKey() => Saw();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.DeleteAll))]
    private static void DeleteAll() => Saw();
}
