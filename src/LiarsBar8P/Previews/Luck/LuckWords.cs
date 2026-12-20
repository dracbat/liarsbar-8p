namespace LiarsBar8P;

/// <summary>
/// Every word a player sees from the slot machine preview, in English. Those in <see cref="All"/>
/// go through <see cref="Words"/>, so each needs its row in words.tsv (tr, ru and zh-Hans).
///
/// The sign's words (<c>Sign...</c>) are not translated and have no rows: the sign draws them in
/// the developers' own 5x7 lettering, which has only A to Z, the digits, a space and
/// <c>' ! ? . , : - + / ( ) *</c> and a small x, as their own sign's words are English. The line under
/// the machine says the same news in the player's language.
///
/// Nothing here names the developers' unreleased content by an internal name: the machine is the
/// slot machine, and the words say what the player sees.
/// </summary>
internal static class LuckWords
{
    /// <summary>The preview's line in the list and under the window's title.</summary>
    internal const string Blurb = "The developers' unannounced slot machine, from the game's own rules, sign and paytable, " +
                                  "with reels drawn by FULLY LOADED. Played for nothing: no bet, no winnings.";

    /// <summary>The window's own keys, before its way out (<see cref="PreviewWindow.SetHint"/>); the second without a paytable to show.</summary>
    internal const string Hint = "HOLD SPACE / A: PULL      HOLD TAB / LB: PAYTABLE";
    internal const string HintNoTable = "HOLD SPACE / A: PULL";

    // The two buttons on the machine's ledge: green keeps the line's multiple, red doubles it or loses it.
    internal const string Keep = "KEEP";
    internal const string Double = "DOUBLE?";

    // The line under the machine, by what it is doing. {0} is a line's name as the game's rules give
    // it (THREE KINGS), {1} its multiple.
    internal const string SayIdle = "Hold SPACE, S or A to pull the lever (or hold the mouse on the machine). Let go to stop the reels.";
    internal const string SayPulling = "Keep holding and the reels spin faster. Let go to stop them.";
    internal const string SayStopping = "The reels are stopping...";
    internal const string SayNoLine = "No line this time. Pull again!";
    internal const string SayWin = "{0}: x{1}. KEEP it, or DOUBLE OR NOTHING: three bullets in six chambers.";
    internal const string SayWinLast = "{0}: x{1}. No more doubling now: KEEP it.";
    internal const string SayGamble = "Double or nothing...";
    internal const string SayClick = "Click! An empty chamber: x{0}.";
    internal const string SayBang = "Bang! Back to nothing.";
    internal const string SayKept = "Kept at x{0}. Pull again for another go.";

    /// <summary>Always on the screen, under everything: whose is what, and that nothing is at stake.</summary>
    internal const string Credit = "The sign, the rules, the paytable, the countdown and the lever's sounds are the game's own. " +
                                   "The cabinet, the reels, the symbols and the cylinder are drawn by FULLY LOADED. Nothing is bet or won.";

    /// <summary>The paytable's line under its title, in place of the developers' own, which speaks of coins.</summary>
    internal const string PaytableSub = "Played for nothing. Pays on the middle line, as a multiple.";

    /// <summary>The sign's place, when the sign itself cannot be shown.</summary>
    internal const string NoSign = "THE SLOT MACHINE";

    /// <summary>Every word above that is shown through <see cref="Words"/>: one words.tsv row each.</summary>
    internal static readonly string[] All =
    {
        Blurb, Hint, HintNoTable, Keep, Double, SayIdle, SayPulling, SayStopping, SayNoLine, SayWin, SayWinLast,
        SayGamble, SayClick, SayBang, SayKept, Credit, PaytableSub, NoSign,
    };

    // ------------------------------------------------------------------ the sign's own words (English only, see above)

    internal const string SignIdle = "FREE PLAY";
    internal const string SignIdleTicker = "NO BETS * NO PAYOUTS * JUST THE REELS * A PREVIEW BY FULLY LOADED *";
    internal const string SignSpin = "SPINNING";
    internal const string SignSpinTicker = "HOLD ON FOR SPEED * LET GO TO STOP *";
    internal const string SignNoLine = "NO LINE";
    internal const string SignWin = "{0} x{1}";
    internal const string SignDecide = "x{0}";
    internal const string SignDecideTicker = "KEEP IT OR DOUBLE IT * THREE OF SIX ARE LOADED *";
    internal const string SignDecideLastTicker = "KEEP IT * NO MORE DOUBLES *";
    internal const string SignGamble = "DOUBLE OR NOTHING";
    internal const string SignGambleTicker = "THREE OF SIX ARE LOADED *";
    internal const string SignClick = "CLICK! x{0}";
    internal const string SignBang = "BANG!";
    internal const string SignBangTicker = "BACK TO NOTHING *";
    internal const string SignKept = "KEPT AT x{0}";
    internal const string SignKeptTicker = "PLAYED FOR NOTHING * PULL AGAIN *";

    // The keys under the ledge's buttons: the game's own keys for them, not words, so never translated.
    internal const string KeepKeys = "1 / Q / X";
    internal const string DoubleKeys = "2 / R / Y";
}
