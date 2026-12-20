namespace LiarsBar8P;

/// <summary>
/// Every word the bar walk puts on the screen itself, in English, each through <see cref="Words.T"/>
/// and each needing its row in words.tsv. The bars' names are not among them: they are shown as the
/// game's own lobby shows them, in English in every language (<see cref="BarWalkBar.Name"/>). None
/// of these names anything the player does not see.
/// </summary>
internal static class BarWalkWords
{
    /// <summary>Over the four bars, before one is loaded.</summary>
    internal const string Pick = "PICK A BAR";

    /// <summary>Under it: what this is, and whose parts are whose.</summary>
    internal const string Note =
        "Walk around one of the game's bars, offline, on this PC only. The way you move and the name card on arrival " +
        "come from the developers' unreleased content. The holiday decorations are theirs too, switched off in the game.";

    /// <summary>Under the decorations' switches: the one bar where Christmas brings more than decorations.</summary>
    internal const string Snow = "In TOCKA, Christmas brings the snow as well.";

    /// <summary>The two switches, before a bar is picked and as a line while walking. {0} is <see cref="On"/> or <see cref="Off"/>.</summary>
    internal const string Christmas = "CHRISTMAS DECORATIONS: {0}";
    internal const string Halloween = "HALLOWEEN DECORATIONS: {0}";
    internal const string On = "ON";
    internal const string Off = "OFF";

    /// <summary>While the bar loads, in place of the four.</summary>
    internal const string Loading = "LOADING THE BAR...";

    /// <summary>Before the window's way out, on the picking screen.</summary>
    internal const string PickHint = "1-4 OR CLICK: PICK   C: CHRISTMAS   H: HALLOWEEN";

    /// <summary>Before the window's way out, while walking.</summary>
    internal const string WalkHint = "WASD: WALK   MOUSE: LOOK   C: CHRISTMAS   H: HALLOWEEN";

    /// <summary>On the picking screen, for a pad.</summary>
    internal const string Pad = "With a pad: the D-pad and A pick, the sticks walk and look, X and Y switch the decorations, B leaves.";

    /// <summary>All of them, for words.tsv.</summary>
    internal static readonly string[] All = { Pick, Note, Snow, Christmas, Halloween, On, Off, Loading, PickHint, WalkHint, Pad };
}
