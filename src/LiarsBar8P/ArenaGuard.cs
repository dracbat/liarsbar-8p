using System;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// The Arena, Liar's Roulette (the game's mode 7): where every gameplay part of the mod stands
/// aside.
///
/// The Arena is the game's own from end to end. Its seats, bets, rounds, bots and end screen are
/// the game's, so the mod's bots, house rules, seats, fair-play checks, awards, Tab board, match
/// stats and emotes, its patches on the match's start and on the network manager's server calls,
/// and its developer logging all leave the game's code to run there, each by asking
/// <see cref="InArena"/> first. <see cref="Table.Arena"/> is the same question, for the parts that
/// ask it that way. <see cref="ModTicker"/> runs only what belongs on every screen.
///
/// Since the game's 17 Dec 2026 update Liar's Roulette is the game's own, played on the developers'
/// servers, and a copy with the mod never goes there (<see cref="RankedGuard.ArenaLine"/>, which
/// offers to turn the mod off for it instead). The mod's own solo preview of it went with that
/// update. This question stays, so that nothing of the mod's can play there should a way in ever
/// get past the refusal.
///
/// <see cref="InArena"/> answers yes whenever it cannot tell: a read that throws while it looks is
/// taken for the Arena. A part of the question this game does not have at all (a class or a field
/// renamed by an update) is left out of it instead, and said once in the log: a missing class can
/// hold no Arena, and taking it for one would switch the mod off at every table for good.
/// </summary>
internal static class ArenaGuard
{
    private static int _frame = -1;
    private static bool _in;
    private static string _inWhy = "not looked yet";

    private static bool _probed, _modesKnown, _managersKnown;

    // ------------------------------------------------------------------ in the Arena

    /// <summary>
    /// True in the Arena: the Arena's scenes, the game's mode set to the Arena on the network
    /// manager or the lobby, or one of the Arena's managers up. Worked out once a frame. Yes when
    /// unsure.
    /// </summary>
    internal static bool InArena
    {
        get
        {
            int frame;
            try { frame = Time.frameCount; }
            catch { return true; }
            if (frame == _frame) return _in;
            _frame = frame;

            bool was = _in;
            _in = Look(out string why);
            if (_in != was || (_in && why != _inWhy && why.StartsWith("could not", StringComparison.Ordinal)))
                Plugin.Log.LogInfo($"[roulette] in the Arena: {(_in ? "yes" : "no")} - {why}");
            _inWhy = why;
            return _in;
        }
    }

    private static bool Look(out string why)
    {
        try
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == Table.ArenaScene || scene == RankedGuard.ArenaScene) { why = $"the scene is {scene}"; return true; }
        }
        catch (Exception e) { why = $"could not read the scene ({e.GetType().Name})"; return true; }

        Probe();
        try { if (_modesKnown && ModeIsArena()) { why = "the game's mode is the Arena"; return true; } }
        catch (Exception e) { why = $"could not read the game's mode ({e.GetType().Name})"; return true; }

        try { if (_managersKnown && ManagerUp()) { why = "an Arena manager is up"; return true; } }
        catch (Exception e) { why = $"could not look for the Arena's managers ({e.GetType().Name})"; return true; }

        why = "no Arena";
        return false;
    }

    private static bool ModeIsArena()
    {
        var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
        if (nm != null && nm.Mode == CustomNetworkManager.GameMode.Arena) return true;

        var lobby = LobbyController.Instance;
        return lobby != null && lobby.Mode == CustomNetworkManager.GameMode.Arena;
    }

    private static bool ManagerUp() => ArenaRoundManager.Instance != null || ArenaGamePlayManager.Instance != null;

    // ------------------------------------------------------------------ what this game has

    /// <summary>
    /// Once: which parts of the question this game has, by name. Each piece is looked up on its
    /// own, so a class an update renamed costs only the pieces that use it.
    /// </summary>
    private static void Probe()
    {
        if (_probed) return;
        _probed = true;

        _modesKnown = Has(() => AccessTools.Property(typeof(CustomNetworkManager), nameof(CustomNetworkManager.Mode)) != null &&
                                AccessTools.Property(typeof(LobbyController), nameof(LobbyController.Mode)) != null);
        _managersKnown = Has(() => AccessTools.PropertyGetter(typeof(ArenaRoundManager), nameof(ArenaRoundManager.Instance)) != null &&
                                   AccessTools.PropertyGetter(typeof(ArenaGamePlayManager), nameof(ArenaGamePlayManager.Instance)) != null);

        if (!_modesKnown || !_managersKnown)
            Plugin.Log.LogWarning("[roulette] the Arena check reads only the scene" +
                                  (!_modesKnown ? ", not the game's mode" : "") +
                                  (!_managersKnown ? ", not the Arena's managers" : "") + ": this game has not got them");
    }

    private static bool Has(Func<bool> look)
    {
        try { return look(); }
        catch { return false; }
    }

    /// <summary>For the test driver: the answer and why.</summary>
    internal static string Describe() => $"in the Arena {InArena} ({_inWhy})";
}
