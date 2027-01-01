using System.Collections.Generic;

namespace LiarsBar8P;

/// <summary>
/// Liar's Slots: the spins of a player who lived through a death spin, shown to everybody again.
///
/// A caller who was wrong and lived takes an extra turn, and may claim in it without pulling the
/// lever. The host tells every copy so, and a copy shows no lever and no reels for a seat with that
/// mark. Only the player's own copy takes the mark down when the turn is over. On every other one it
/// stayed up for the rest of the match, so that player's later spins, which were real and counted,
/// were never seen, and it looked as if they claimed without spinning.
///
/// So every copy takes the mark down once the turn it was given for is over. A seat's own copy is
/// left to the game.
/// </summary>
internal static class SpinFreeClaim
{
    /// <summary>Marked seats seen holding the turn the mark is for. The mark can arrive a moment before the turn does.</summary>
    private static readonly HashSet<uint> _using = new();

    /// <summary>How many marks this copy has taken down, for the tests.</summary>
    internal static int Count { get; private set; }

    /// <summary>From <see cref="ModTicker"/>, on every copy.</summary>
    internal static void Tick()
    {
        var m = Manager.Instance;
        if (m == null || !m.GameStarted || m.Players == null) { _using.Clear(); return; }
        if (TableHand.Playing() != TableHand.Kind.Spin) return;

        foreach (var p in m.Players)
        {
            if (p == null) continue;
            var gp = p.GetComponent<SpinGamePlay>();
            if (gp == null || !gp.CanBidWithoutSpin) { _using.Remove(p.netId); continue; }
            if (p.HaveTurn) { _using.Add(p.netId); continue; }
            if (gp.isOwned || !_using.Remove(p.netId)) continue;

            gp.CanBidWithoutSpin = false;
            Count++;
            Dev.Log("spinfree", $"seat {p.Slot}'s turn without a spin is over: its spins are shown here again");
        }
    }
}
