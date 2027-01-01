using System;
using System.Reflection;

namespace LiarsBar8P;

/// <summary>
/// Methods the game's 25 Dec 2026 update (build 27674055) added and this mod hooks. A copy of the
/// game from before it does not have them, and one missing target costs a patch class all of its
/// hooks. So each of these is hooked in a class of its own that asks here first and, on an older
/// game, is left out without a word.
/// </summary>
internal static class NewerGame
{
    /// <summary>Every claim at Liar's Slots ends up in one method on the host. Before, a player's own message was the place to look.</summary>
    internal static readonly bool SlotsBid = Has(typeof(SpinGamePlay), "ServerBid");

    /// <summary>The host's request for a seat's all-in at Liar's Poker goes out from a method of its own.</summary>
    internal static readonly bool PokerAllIn = Has(typeof(TexasGamePlay), "ServerAllIn");

    private static bool Has(Type type, string name)
    {
        foreach (var m in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (m.Name == name) return true;
        return false;
    }
}
