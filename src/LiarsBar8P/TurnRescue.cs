using System;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The last word on a person's turn: a seat still holding the turn well after its clock ran out has
/// had its own copy fail to end it, so the host ends it.
///
/// The owner's copy moves for a person who sits still, as the clock runs out. Should that move not
/// come, the host makes the smallest one at Liar's Poker and Liar's Dice, and passes the turn on at
/// the Chaos deck.
///
/// Since its 25 Dec 2026 update (build 27674055) the game's host steps in itself at Liar's Deck and
/// Liar's Slots, three seconds after nought, so this leaves those two to it and looks after Liar's
/// Poker, Liar's Dice and the Chaos deck. It waits a little longer than any honest copy needs: the
/// last move a player's own copy makes by itself can come about three seconds after nought.
///
/// It never acts while a call is being settled, asked the way <see cref="BotTurnGuard"/> asks it,
/// since a caller keeps the turn, and its clock keeps running down, until the call is settled. If
/// the game cannot be asked, as after an update that renamed a flag, it stands down and says so
/// once. Bots have that guard; this leaves them alone.
///
/// A seat whose copy has gone silent gets longer. Its connection hangs, and the move the player made
/// in time may be on its way already: it counts when it arrives, as it always did. Steam gives a
/// silent connection up after about ten seconds and the game goes on without that player, so this
/// rarely has to step in there; it does for a copy that is frozen but still connected.
///
/// The seat's own move may all the same arrive after the host's. What became of the turn stands: see
/// <see cref="FairTexas.PlayedByHost"/> at Liar's Poker, <see cref="FairBids.HandOn"/> at Liar's Dice
/// and <see cref="FairThrows"/> and <see cref="FairCalls"/> at the Chaos deck.
/// </summary>
internal static class TurnRescue
{
    /// <summary>How long the clock may have run out with a person still holding the turn.</summary>
    internal const float After = 5f;

    /// <summary>
    /// The same for a seat whose own move is under way, or one that has moved already this round and
    /// was handed the turn again: both normally pass by themselves.
    /// </summary>
    internal const float AfterMoved = 12f;

    /// <summary>
    /// The longest one look counts for, so a host that froze for a moment does not pass a turn on
    /// waking. A look comes four times a second (<see cref="ModTicker"/>), not once a frame.
    /// </summary>
    private const float LongestLook = 0.5f;

    /// <summary>A copy that is connected and running sends something at least ten times a second. One that sent nothing for this long is silent.</summary>
    private const float Silence = 1.5f;

    /// <summary>How long a silent copy is waited for in one turn.</summary>
    internal const float LongestSilence = 12f;

    /// <summary>What a copy heard from again has at the least, for whatever it sent while nothing came through.</summary>
    private const float HeardAgain = 2f;

    private static uint _seat;
    private static float _waited, _looked, _from, _silent;
    private static bool _cannotAsk;

    /// <summary>How many turns this copy has moved on this session, for the tests.</summary>
    internal static int Count { get; private set; }

    private static void Forget()
    {
        _seat = 0;
        _waited = 0f;
    }

    /// <summary>From <see cref="ModTicker"/>, after the bots' guard, on the host.</summary>
    internal static void Tick()
    {
        if (_cannotAsk) return;
        if (!NetworkServer.active) { Forget(); return; }

        var m = Manager.Instance;
        if (m == null || !m.GameStarted || m.GameEnd || m.Players == null) { Forget(); return; }

        // The cheap question first: the clock is above nought on nearly every frame of a match.
        if (m.CountDown > 0f) { Forget(); return; }

        var table = TableHand.Playing();
        if (table != TableHand.Kind.Texas && table != TableHand.Kind.Dice && table != TableHand.Kind.ChaosDeck) { Forget(); return; }

        PlayerStats seat = null;
        foreach (var p in m.Players)
            if (p != null && !p.Dead && p.HaveTurn && !BotSeats.Is(p)) { seat = p; break; }
        if (seat == null) { Forget(); return; }

        // Asked inside a try of its own: a renamed flag fails the call that names it as that call is compiled.
        bool settling;
        try { settling = BotTurnGuard.Settling(m, table); }
        catch (Exception e)
        {
            _cannotAsk = true;
            Plugin.Log.LogWarning($"[turnrescue] off until the game restarts: the game could not be asked whether a call is being settled ({e.Message})");
            return;
        }
        if (settling) { Forget(); return; }

        bool moved = table == TableHand.Kind.Texas && PokerMoved(seat);
        float after = moved || (table == TableHand.Kind.Texas && PokerMoving(seat)) ? AfterMoved : After;
        float now = Time.unscaledTime;
        if (_seat != seat.netId)
        {
            _seat = seat.netId;
            _from = now;
            _waited = _silent = 0f;
        }
        else
        {
            float look = Mathf.Min(now - _looked, LongestLook);
            _waited += look;
            if (_silent < LongestSilence && Silent(seat))
            {
                _silent += look;
                _waited = Mathf.Min(_waited, after - HeardAgain);
            }
        }
        _looked = now;

        if (_waited < after) return;

        float waited = now - _from, silent = _silent;
        Forget();
        Count++;
        try
        {
            string how = null;
            // As the host's own call: the fair play checks judge what a player's copy sends, and this is not that.
            Fair.AsSentBy(null, () => how = Pass(m, seat, table, moved));
            Plugin.Log.LogWarning($"[turnrescue] seat {seat.Slot} still held the turn {waited:0} s after its clock ran out at {table}" +
                                  $"{(silent > 0f ? $" (nothing came from its copy for {silent:0} s of them)" : "")}: {how}");
        }
        catch (Exception e) { Plugin.Log.LogError($"[turnrescue] could not move seat {seat.Slot}'s turn on at {table}: {e.Message}"); }
    }

    /// <summary>Nothing has come from the seat's copy for a while: its connection hangs, or it is frozen.</summary>
    private static bool Silent(PlayerStats seat)
    {
        try
        {
            var conn = seat.connectionToClient;
            return Fair.IsRemote(conn) && Time.time - conn.lastMessageTime > Silence;
        }
        catch { return false; }
    }

    /// <summary>
    /// The move the seat's own copy makes when its clock runs out. Each table's is in a method of its
    /// own, so a command a game update renamed costs only that table's.
    /// </summary>
    private static string Pass(Manager m, PlayerStats seat, TableHand.Kind table, bool moved)
    {
        switch (table)
        {
            case TableHand.Kind.Texas: return moved ? PokerOn(m, seat) : PokerCall(seat);
            case TableHand.Kind.Dice: return DiceBid(m, seat);
            default: return Bare(m, seat);
        }
    }

    /// <summary>The turn passed on with no move, as the bots' guard does it at the Chaos deck.</summary>
    private static string Bare(Manager m, PlayerStats seat)
    {
        seat.NetworkHaveTurn = false;
        m.GiveTurn();
        return "its turn was passed on";
    }

    // ---------------------------------------------------------------- Liar's Poker

    /// <summary>The seat has called or folded already, as every copy knows.</summary>
    private static bool PokerMoved(PlayerStats seat)
    {
        try
        {
            var gp = seat.GetComponent<TexasGamePlay>();
            return gp != null && (gp.Rised || gp.Folded);
        }
        catch { return false; }
    }

    /// <summary>The host's own seat, whose copy this is: its call or its fold is still playing out.</summary>
    private static bool PokerMoving(PlayerStats seat)
    {
        try
        {
            var gp = seat.GetComponent<TexasGamePlay>();
            return gp != null && gp.isOwned && (gp._rising || gp._folding);
        }
        catch { return false; }
    }

    /// <summary>
    /// Staying in with a bullet, which is what a person's own copy does. Marked as the host's move,
    /// so one of the seat's own that is still on its way changes nothing.
    /// </summary>
    internal static string PokerCall(PlayerStats seat)
    {
        var gp = seat.GetComponent<TexasGamePlay>();
        gp.UserCode_AddBullet__Boolean(false);
        gp.UserCode_CmdRised__Boolean(false);
        FairTexas.PlayedByHost(seat);
        return "it stayed in with a bullet, as its own game should have done";
    }

    /// <summary>A seat that had already moved: the table's own handing on, with nothing staked.</summary>
    private static string PokerOn(Manager m, PlayerStats seat)
    {
        seat.NetworkHaveTurn = false;
        m.TexasGame.GiveTurnTexas(false);
        return "it had already moved, so the turn went on";
    }

    // ---------------------------------------------------------------- Liar's Dice

    /// <summary>
    /// The smallest raise there is, or the smallest opening bid. A person's own copy sends whatever
    /// its bid buttons stand at, which the host cannot see; they start each turn at the smallest.
    /// </summary>
    internal static (int Count, int Face) SmallestBid(bool standing, int count, int face)
    {
        if (!standing || count < 1) return (1, 2);
        return face >= 2 && face < 6 ? (count, face + 1) : face >= 6 ? (count + 1, 2) : (count, 2);
    }

    internal static string DiceBid(Manager m, PlayerStats seat)
    {
        var d = m.DiceGame;
        var gp = seat.GetComponent<DiceGamePlay>();
        var (count, face) = SmallestBid(d.BetPlaced, d.LastCount, d.LastDice);
        if (d.MaxCount > 0 && count > d.MaxCount) return Bare(m, seat);   // the bid stands at every die on the table

        gp.UserCode_PlaceBet__Int32__Int32(count, face);
        try { gp.UserCode_PlayOnRiseCMD(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[turnrescue] the bid's voice did not play: {e.Message}"); }
        gp.UserCode_ResetTurn();
        gp.UserCode_GiveTurn();
        return $"it bid {count} x {face}, the smallest it could";
    }
}
