using System;
using HarmonyLib;
using Town;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The developers' darts launch a throw on the thrower's own screen and then send it to their town
/// server, which checks it and shows it to everyone else (their throw: launch, send, count). On the
/// preview's own board, and on no other, the throw is launched and counted on this PC and goes no
/// further: nothing is sent. With no connection Mirror would refuse the send anyway, with an error
/// in the game's log for every dart; this makes sure nothing ever tries.
///
/// Every other board passes straight through, so the day the developers release theirs it is
/// untouched (and the previews are off on any game build they were not checked on). Arguments are
/// taken by position, so an update that renames a parameter cannot fail it.
/// </summary>
[HarmonyPatch]
internal static class DartsThrow
{
    private static bool _saidFailure;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(TownDarts), nameof(TownDarts.Throw))]
    private static bool Throw(TownDarts __instance, TownAvatar __0, Vector2 __1)
    {
        if (!DartsStage.Owns(__instance)) return true;
        try
        {
            // What their throw does on the thrower's own screen, without the send in its middle: the
            // dart flies, it is counted, and the next one waits for it to land. The landing is theirs
            // (with no server's answer, a dart stays where it was aimed).
            __instance.Launch(__instance.localThrown, __0, __1);
            __instance.localThrown = __instance.localThrown + 1;
            __instance.lastLandedAt = -1f;
        }
        catch (Exception e)
        {
            if (!_saidFailure) Plugin.Log.LogWarning($"[preview] darts: a throw could not be launched: {e.GetType().Name}: {e.Message}");
            _saidFailure = true;
        }
        return false;
    }
}
