namespace LiarsBar8P;

/// <summary>
/// Two-Card Poker is gone. Liar's Bar's Season 6 update (14 Nov 2026) removed the table, its code
/// and its art both, so the mod has nothing left to switch on, and nobody can choose it: the
/// Poker tab is the released Liar's Poker in every lobby. Everything here answers as if that were
/// chosen, so the checks elsewhere that ask about Two-Card Poker stay harmless.
///
/// The Poker tab's arrows and the test driver's step through them went with the table, as there
/// is nothing left to step to; the tab's plate is <see cref="PokerPlate"/>.
/// </summary>
internal static class TwoCardPoker
{
    internal static bool Shown => false;
    internal static bool Playing => false;
    internal static bool RefusesBots => false;

    internal static string Describe() => "gone: the game's 14 Nov 2026 update removed the table";
}
