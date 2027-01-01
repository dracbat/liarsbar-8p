using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Liar's Poker: a seat's stake, the bullets in its revolver, follows the calls and the folds the
/// host took.
///
/// The game moves a stake in messages of their own: a copy stakes its bullet just before its call, and
/// empties its revolver some seconds after its fold. Each of them counts with the move it belongs to.
///
/// <list type="bullet">
/// <item>The host remembers the stake as it was before each bullet, and puts it back when the call
/// behind that bullet is refused.</item>
/// <item>A revolver is emptied once for each fold the host took. Folds from before a change of host
/// count as well.</item>
/// <item>A fold that came too late (<see cref="FairTexas.FoldIsLate"/>) leaves the seat's cards in
/// its hands.</item>
/// </list>
///
/// A class of its own, so a message some game update renames costs these checks and not the rules
/// for calls and folds. Bots and the host's own seat never send any of this.
/// </summary>
[FairPatch("Liar's Poker: a stake follows the calls and folds the host took")]
[HarmonyPatch]
internal static class FairStake
{
    /// <summary>How long after its bullet a call can come: the game sends the two together.</summary>
    private const float CallFollows = 2f;

    private static int _match = -1;
    private static readonly Dictionary<uint, (int Stake, float At)> _before = new();
    private static readonly Dictionary<uint, int> _folds = new();
    private static readonly HashSet<uint> _dropped = new();

    private static void Fresh()
    {
        if (_match == Fair.Match) return;
        _match = Fair.Match;
        _before.Clear();
        _folds.Clear();
        _dropped.Clear();
    }

    /// <summary>The seat a message is for, when this copy hosts and the seat's own remote player sent it; else null.</summary>
    private static TexasGamePlay Theirs(NetworkBehaviour obj, NetworkConnectionToClient sender)
    {
        if (!Fair.Hosting || obj == null) return null;
        var gp = obj.TryCast<TexasGamePlay>();
        if (FairLegal.RemoteOwner(gp, sender) == null) return null;
        Fresh();
        return gp;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.InvokeUserCode_AddBullet__Boolean))]
    private static void Staked(NetworkBehaviour obj, NetworkConnectionToClient senderConnection)
    {
        try
        {
            var gp = Theirs(obj, senderConnection);
            if (gp != null) _before[gp.netId] = (gp.Bullets, Time.unscaledTime);
        }
        catch { }
    }

    /// <summary>The call behind the seat's last bullet does not count: its stake is what it was before.</summary>
    internal static void TakeBack(TexasGamePlay gp)
    {
        try
        {
            Fresh();
            if (!_before.Remove(gp.netId, out var was) || Time.unscaledTime - was.At > CallFollows) return;
            if (gp.Bullets != was.Stake) gp.NetworkBullets = was.Stake;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"{Fair.Tag} Liar's Poker: a refused call's bullet stayed: {e.Message}"); }
    }

    /// <summary>The call behind the seat's last bullet counts, and so does the bullet.</summary>
    internal static void Stands(TexasGamePlay gp)
    {
        try { _before.Remove(gp.netId); }
        catch { }
    }

    /// <summary>A fold the host took. Its handler is what is patched, as in <see cref="FairTexas"/>.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.InvokeUserCode_CmdFolded))]
    private static void FoldTaken(NetworkBehaviour obj, NetworkConnectionToClient senderConnection, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try
        {
            var gp = Theirs(obj, senderConnection);
            if (gp == null) return;
            _dropped.Remove(gp.netId);
            _folds.TryGetValue(gp.netId, out int n);
            _folds[gp.netId] = Math.Min(n + 1, 4);
        }
        catch { }
    }

    /// <summary>A fold that did not count has ended on its seat's copy, which empties its revolver next: at no table does that count.</summary>
    internal static void FoldDropped(TexasGamePlay gp)
    {
        try
        {
            Fresh();
            _dropped.Add(gp.netId);
        }
        catch { }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.InvokeUserCode_BulletReset))]
    private static bool Emptied(NetworkBehaviour obj, NetworkConnectionToClient senderConnection)
    {
        try
        {
            var gp = Theirs(obj, senderConnection);
            if (gp == null) return true;
            if (!_dropped.Remove(gp.netId))
            {
                if (_folds.TryGetValue(gp.netId, out int n) && n > 0)
                {
                    _folds[gp.netId] = n - 1;
                    return true;
                }
                if (!FairLegal.WatchedWholeMatch) return true;
            }

            var p = FairLegal.SeatOf(gp);
            Fair.Refused($"connection {senderConnection.connectionId}: Liar's Poker stake (seat {(p != null ? p.Slot : -1)}): " +
                         "a revolver emptied without a fold the host took");
            return false;
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"{Fair.Tag} Liar's Poker stake not checked, the game's own handling runs: {e.Message}");
            return true;
        }
    }

    /// <summary>
    /// The cards a folding seat puts down. Its own copy only ever says it puts them down, never that
    /// it takes them up. With its cards already closed the message is a showdown shot's, and the only
    /// one that opens them again for the next hand: a fold that came too late never closed them.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.InvokeUserCode_ChangeHaveCards__Boolean))]
    private static bool CardsDown(NetworkBehaviour obj, NetworkConnectionToClient senderConnection)
    {
        try
        {
            var gp = Theirs(obj, senderConnection);
            return gp == null || gp.CloseCards || !FairTexas.FoldIsLate(gp);
        }
        catch { return true; }
    }
}

/// <summary>
/// The host asks a seat to go all in as an all-in round ends: that seat's all-in is then expected.
///
/// Since the game's 25 Dec 2026 update (build 27674055) the message goes out from inside this, to
/// the seat's own connection, without the call it used to go through: only the call was watched
/// then, so every guest who joined somebody else's all-in had it refused.
/// </summary>
[FairPatch("Liar's Poker: the host's own request for an all-in (only in versions of the game since 25 Dec 2026)")]
[HarmonyPatch(typeof(TexasGamePlay), nameof(TexasGamePlay.ServerAllIn))]
internal static class FairTexasAllIn
{
    [HarmonyPrepare]
    private static bool InThisGame() => NewerGame.PokerAllIn;

    [HarmonyPostfix]
    private static void Asked(TexasGamePlay __instance)
    {
        try { FairTexas.AllInAskedOf(__instance, __instance != null ? __instance.connectionToClient : null); }
        catch { }
    }
}
