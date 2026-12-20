namespace LiarsBar8P;

/// <summary>
/// Every word the piano preview puts on the screen itself, in English, each through
/// <see cref="Words.T"/> and each needing its row in words.tsv. The developers' own screens keep
/// their own words, untranslated as the developers left them, except where those words are not
/// true offline: the coins a song costs, the prizes it pays, and a room that hears you play. Those
/// are covered by these (<see cref="PianoDress"/>). None of them names anything the player does
/// not see.
/// </summary>
internal static class PianoWords
{
    /// <summary>On the rhythm game's card, where the entry fee was.</summary>
    internal const string NoCoins = "NO COINS";

    /// <summary>On the same card, where the biggest prize was.</summary>
    internal const string NoPrizes = "NO PRIZES";

    /// <summary>Over the song board's prize table, and on the results where the prize was.</summary>
    internal const string NoPrizesHere = "NO PRIZES IN THIS PREVIEW";

    /// <summary>Free play's own line said the whole room hears you. Offline nobody does.</summary>
    internal const string OnlyYou = "FREE PLAY: ONLY YOU HEAR IT";

    /// <summary>
    /// Before the window's way out: the piano's own way back between its screens. ESC leaves the
    /// window (the previews' rule), so the piano's BACKSPACE and a pad's B are the way back.
    /// </summary>
    internal const string Back = "BACKSPACE / B: BACK";

    /// <summary>For the first seconds, when the game's music volume is off: the piano plays at the music volume.</summary>
    internal const string MusicOff = "TURN UP THE MUSIC VOLUME TO HEAR THE PIANO";

    /// <summary>All of them, for words.tsv.</summary>
    internal static readonly string[] All = { NoCoins, NoPrizes, NoPrizesHere, OnlyYou, Back, MusicOff };
}
