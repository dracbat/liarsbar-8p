using System;
using HarmonyLib;
using Town;

namespace LiarsBar8P;

/// <summary>
/// The developers' piano asks its server for everything that changes its session, and reports its
/// judged notes and played keys to it. On the preview's own piano, and on no other, each of those
/// is answered on this PC instead (<see cref="PianoRig"/>, the server's own rules with the coins
/// left out), and nothing is sent: with no connection Mirror would refuse each send anyway, with an
/// error in the game's log, and these make sure nothing ever tries.
///
/// Every patch passes straight through for any other piano, so the day the developers release
/// theirs, it is untouched (and the previews are off on any game build they were not checked on).
/// A patch that throws still sends nothing: the request is dropped and said once in the log.
/// Arguments are taken by position, so an update that renames a parameter cannot fail them.
/// </summary>
internal static class PianoServer
{
    private static bool _saidFailure;

    /// <summary>The pianist's four requests. RequestManual's native body is also CmdManual's (the compiler folded the two), so one patch holds both.</summary>
    [HarmonyPatch]
    internal static class Requests
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.RequestPlay))]
        private static bool Play(TownPiano __instance, int __0)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Play(__0); }
            catch (Exception e) { Failed("a song", e); }
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.RequestStop))]
        private static bool Stop(TownPiano __instance)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Stop(); }
            catch (Exception e) { Failed("a stop", e); }
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.RequestContinue))]
        private static bool Continue(TownPiano __instance)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Continue(); }
            catch (Exception e) { Failed("a continue", e); }
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.RequestManual))]
        private static bool Manual(TownPiano __instance, bool __0)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Manual(__0); }
            catch (Exception e) { Failed("free play", e); }
            return false;
        }
    }

    /// <summary>The two reports, every frame while a song or free play runs: kept on this PC.</summary>
    [HarmonyPatch]
    internal static class Reports
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.SendJudged))]
        private static bool Judged(TownPiano __instance)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Judged(); }
            catch (Exception e) { Failed("the judged notes", e); }
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(TownPiano), nameof(TownPiano.FlushKeys))]
        private static bool Keys(TownPiano __instance)
        {
            if (!PianoRig.Owns(__instance)) return true;
            var rig = PianoRig.Current;
            try { rig?.Keys(); }
            catch (Exception e) { Failed("the played keys", e); }
            return false;
        }
    }

    private static void Failed(string what, Exception e)
    {
        if (_saidFailure) return;
        _saidFailure = true;
        Plugin.Log.LogWarning($"[preview] piano: answering {what} on this PC failed, so it was dropped (nothing was sent): {e.GetType().Name}: {e.Message}");
    }
}
