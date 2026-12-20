namespace LiarsBar8P;

/// <summary>
/// Every word the darts preview puts on the screen itself, in English, each through
/// <see cref="Words.T"/> or <see cref="Words.F"/> and each needing its row in words.tsv. The
/// developers' own darts screen keeps its own words (its line of keys, its power meter's caption and
/// the words it gives a throw), untranslated, as the developers left them. None of these names
/// anything the player does not see.
/// </summary>
internal static class DartsWords
{
    /// <summary>
    /// The preview's line in the list and under its name (<see cref="IPreview.Blurb"/>): whose it is,
    /// and which parts are the preview's own stand-ins. It replaces the framework's first line for
    /// darts, which named only the board.
    /// </summary>
    internal const string Blurb = "The developers' unannounced darts, from the game's own code, with a board and darts drawn by FULLY LOADED.";

    /// <summary>At the top left: the points of the darts thrown so far this round of three.</summary>
    internal const string Round = "THIS ROUND: {0}";

    /// <summary>Under it: the best round of three on this PC, kept in the mod's own storage.</summary>
    internal const string Best = "BEST ROUND: {0}";

    /// <summary>
    /// The word that slams in beside the board when a dart hits the bull. The developers' own screen
    /// for it is not in the game, so the preview makes a stand-in for their code to animate, and this
    /// is its word.
    /// </summary>
    internal const string Bullseye = "BULLSEYE";

    /// <summary>
    /// Only when the stand-in for the developers' points could not be made: the last dart's points,
    /// with the lines at the top left.
    /// </summary>
    internal const string LastDart = "LAST DART: {0}";

    /// <summary>All of them, for words.tsv.</summary>
    internal static readonly string[] All = { Blurb, Round, Best, Bullseye, LastDart };
}
