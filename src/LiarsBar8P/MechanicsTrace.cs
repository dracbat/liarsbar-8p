using System;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Says out loud when a mode's own mechanic fires, and at what size of table.
///
/// "Liar's Deck works at eight players" has meant three different things over this project's
/// life, each weaker than it sounded: the caps were raised, then everyone was seated, then
/// everyone was dealt. None of those is the game. The deck variants a player picks from the
/// lobby arrows differ in exactly one respect - the special card and what it does - so a run
/// that deals eight hands and never once puts a devil or a chaos card on the table has not
/// tested the variant at all, only the parts every variant shares.
///
/// These are the moments where a variant stops being Liar's Deck:
///
/// <list type="bullet">
/// <item>the <b>devil's deal</b>, offered when a liar call or a spot-on call resolves in the
/// Devil deck - the game runs it from inside the resolve routine rather than from any button,
/// so it needs a call to be made and then followed through;</item>
/// <item>a <b>chaos card</b> turned over by a liar call in the Chaos deck, which sends every
/// seat into the aiming phase at once (since the game's 14 Nov 2026 update; before it, throwing
/// the card did that by itself).</item>
/// </list>
///
/// Each is reported with the seat that caused it and how many were at the table, because the
/// question being asked is never "does this work" but "does this still work with eight".
/// </summary>
[HarmonyPatch]
internal static class MechanicsTrace
{
    private static int Seats()
    {
        try
        {
            var m = Manager.Instance;
            return m != null && m.Players != null ? m.Players.Count : -1;
        }
        catch { return -1; }
    }

    private static string Who(Component c)
    {
        try
        {
            if (c == null) return "somebody";
            var stats = c.GetComponent<PlayerStats>();
            if (stats == null) return c.gameObject != null ? c.gameObject.name : "somebody";
            return $"seat {stats.Slot}";
        }
        catch { return "somebody"; }
    }

    // ------------------------------------------------------------------ the devil

    /// <summary>
    /// The devil's deal, taken. Reached from the liar and spot-on resolve routines, so it is
    /// the tail end of a round rather than a move somebody makes.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(DeckGameplay), nameof(DeckGameplay.StartDevilProcesses))]
    private static void DevilsDeal(DeckGameplay __instance)
    {
        try
        {
            Plugin.Log.LogWarning(
                $"[mechanic] DEVIL'S DEAL started for {Who(__instance)} at a table of {Seats()}");
            _devils++;
        }
        catch { }
    }

    /// <summary>The devil collecting. Worth a line of its own: it is the outcome, not the offer.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(DeckGamePlayManager), nameof(DeckGamePlayManager.PlayDevilsDeadSound))]
    private static void DevilTookSomeone()
    {
        try { Plugin.Log.LogWarning($"[mechanic] the devil collected at a table of {Seats()}"); }
        catch { }
    }

    /// <summary>
    /// A devil card was on the table when the round ended - which is what makes the deal
    /// available in the first place.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(DeckGamePlayManager), nameof(DeckGamePlayManager.LastRoundHasDevilCard))]
    private static void DevilCardOnTable(bool __result)
    {
        try
        {
            if (!__result || !Plugin.Verbose.Value) return;
            Plugin.Log.LogInfo($"[mechanic] a devil card was on the table this round (table of {Seats()})");
        }
        catch { }
    }

    // ------------------------------------------------------------------- the chaos

    /// <summary>
    /// A liar call turned the chaos card over and every seat took aim. Since the game's 14 Nov 2026
    /// update this is where chaos starts: a thrown chaos card stays face down like any other until
    /// somebody calls it.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ChaosDeckGamePlayManager), nameof(ChaosDeckGamePlayManager.StartAllPlayersChaosAim))]
    private static void ChaosRevealed(ChaosDeckGamePlayManager __instance)
    {
        try
        {
            var thrower = __instance != null ? __instance.LastBetPlayer : null;
            string who = thrower != null ? Who(thrower.transform) : "somebody";
            Plugin.Log.LogWarning(
                $"[mechanic] CHAOS: a call turned over the chaos card {who} threw, at a table of {Seats()} - every seat aims");
            _chaos++;
        }
        catch { }
    }

    /// <summary>The aiming phase finishing is what says the chaos card resolved rather than hung.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ChaosDeckGamePlayManager), nameof(ChaosDeckGamePlayManager.FinishChaosAimPhase))]
    private static void ChaosResolved()
    {
        try
        {
            Plugin.Log.LogWarning($"[mechanic] chaos aim resolved at a table of {Seats()}");
            _chaosDone++;
        }
        catch { }
    }

    /// <summary>
    /// Who the server decided the shot landed on. The ground truth for the aiming ring.
    ///
    /// The seat a player chose and the seat the game shot are two different claims, and until
    /// this was printed only the first was ever visible. Above four players they came apart:
    /// the aim table had no row for seats four and up, so a choice made by one of them
    /// resolved to nobody and the shot quietly went nowhere. Reporting both is what turns
    /// "the chaos card fired" into "the chaos card hit the person it was pointed at".
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ChaosDeckGameplay), "ServerApplyShotToTarget")]
    private static void ShotLanded(ChaosDeckGameplay __instance, PlayerStats player, bool __result)
    {
        try
        {
            _shots++;
            string who = player != null ? $"seat {player.Slot}" : "nobody";

            Plugin.Log.LogWarning(
                $"[mechanic] the shot from {Who(__instance)} landed on {who}" +
                (__result ? "" : " - and was refused") + $" at a table of {Seats()}");
        }
        catch { }
    }

    // -------------------------------------------------------------------- the dice

    /// <summary>
    /// A bid. Liar's Dice is a bidding game, so this is the move the mode is made of - the
    /// equivalent of a card reaching the table, and the thing that has to be seen happening
    /// at eight players before the mode can be called tested.
    ///
    /// Patched on the server-side body, not on <c>PlaceBet</c> itself. <c>PlaceBet</c> is a
    /// weaved Mirror command whose whole body is "send this to the server", so it runs on the
    /// machine that presses the key and never on the one that resolves the round. Watching it
    /// counted nothing at all here: a table that bid, raised and called liar all the way
    /// through a match reported zero bids, which reads exactly like a mode where nobody moved.
    /// Since the game's 14 Nov 2026 update the body every bid reaches is <c>ApplyBid</c>: Mirror's
    /// handler goes straight to it, past the command's own body.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.ApplyBid))]
    private static void DiceBid(DiceGamePlay __instance, int count, int dice, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            _bids++;
            if (Plugin.Verbose != null && Plugin.Verbose.Value)
                Plugin.Log.LogInfo($"[mechanic] DICE bid {count} x {dice} by {Who(__instance)} " +
                                   $"at a table of {Seats()}");
        }
        catch { }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.UserCode_CallLier))]
    private static void DiceLiar(DiceGamePlay __instance, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            _diceLiar++;
            Plugin.Log.LogWarning($"[mechanic] DICE liar called by {Who(__instance)} at a table of {Seats()}");
        }
        catch { }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.UserCode_CallSpotOn))]
    private static void DiceSpotOn(DiceGamePlay __instance, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            _diceSpotOn++;
            Plugin.Log.LogWarning($"[mechanic] DICE spot-on called by {Who(__instance)} at a table of {Seats()}");
        }
        catch { }
    }

    // ------------------------------------------------------------------- the texas

    /// <summary>
    /// A seat matching the stake, or shoving everything in. The move Liar's Texas is made of.
    ///
    /// Patched on the server-side body rather than on the command, so it counts what the table
    /// actually did with the move rather than what somebody tried to send. A command that
    /// Mirror drops for want of authority never reaches here, which is the point: a run where
    /// every move was refused should not read like a run where every move was made.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.UserCode_CmdRised__Boolean))]
    private static void TexasRaised(TexasGamePlay __instance, bool allIn, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            _raises++;
            if (allIn) _allIns++;
            if (Plugin.Verbose != null && Plugin.Verbose.Value)
                Plugin.Log.LogInfo($"[mechanic] TEXAS {(allIn ? "all in" : "call")} by {Who(__instance)} " +
                                   $"at a table of {Seats()}");
        }
        catch { }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.UserCode_CmdFolded))]
    private static void TexasFolded(TexasGamePlay __instance)
    {
        try
        {
            _folds++;
            if (Plugin.Verbose != null && Plugin.Verbose.Value)
                Plugin.Log.LogInfo($"[mechanic] TEXAS fold by {Who(__instance)} at a table of {Seats()}");
        }
        catch { }
    }

    // -------------------------------------------------------------------- the spin

    /// <summary>In a class of its own: a game from before the 25 Dec 2026 update does not have the method.</summary>
    [HarmonyPatch(typeof(SpinGamePlay), nameof(SpinGamePlay.ServerBid))]
    internal static class SpinClaims
    {
        [HarmonyPrepare]
        private static bool InThisGame() => NewerGame.SlotsBid;

        [HarmonyPostfix]
        private static void After(SpinGamePlay __instance, int count, bool __runOriginal)
        {
            if (!__runOriginal) return;
            try
            {
                _claims++;
                if (Plugin.Verbose != null && Plugin.Verbose.Value)
                    Plugin.Log.LogInfo($"[mechanic] SPIN claim of {count} by {Who(__instance)} " +
                                       $"at a table of {Seats()}");
            }
            catch { }
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SpinGamePlay), nameof(SpinGamePlay.UserCode_CallLiar))]
    private static void SpinLiar(SpinGamePlay __instance, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            _spinLiar++;
            Plugin.Log.LogWarning($"[mechanic] SPIN liar called by {Who(__instance)} at a table of {Seats()}");
        }
        catch { }
    }

    // ------------------------------------------------------------------ the tally

    private static int _devils, _chaos, _chaosDone;
    private static int _bids, _diceLiar, _diceSpotOn;
    private static int _shots;
    private static int _raises, _allIns, _folds, _claims, _spinLiar;

    /// <summary>
    /// What fired during this match, printed once when it ends.
    ///
    /// A run that never reaches a mechanic looks exactly like a run where the mechanic is
    /// broken until somebody says which it was, and a count of zero is the only thing that
    /// can say so.
    /// </summary>
    internal static void MatchOver()
    {
        if (_devils == 0 && _chaos == 0 && _bids == 0 && _diceLiar == 0 && _diceSpotOn == 0 &&
            _shots == 0 && _raises == 0 && _folds == 0 && _claims == 0) return;

        Plugin.Log.LogWarning(
            $"[mechanic] this match: {_devils} devil's deal(s), {_chaos} chaos card(s) turned over " +
            $"({_chaosDone} resolved, {_shots} aimed shot(s)), {_bids} dice bid(s), " + $"{_diceLiar} dice liar call(s), " +
            $"{_diceSpotOn} spot-on call(s), {_raises} texas call(s) ({_allIns} all in), " +
            $"{_folds} fold(s), {_claims} spin claim(s), {_spinLiar} spin liar call(s)");

        _devils = 0;
        _chaos = 0;
        _chaosDone = 0;
        _bids = 0;
        _diceLiar = 0;
        _diceSpotOn = 0;
        _shots = 0;
        _raises = 0;
        _allIns = 0;
        _folds = 0;
        _claims = 0;
        _spinLiar = 0;
    }
}
