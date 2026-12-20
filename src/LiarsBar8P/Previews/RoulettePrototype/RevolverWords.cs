namespace LiarsBar8P;

/// <summary>
/// Every word THE OLD REVOLVER TABLE shows of its own, in English, as the keys of words.tsv. The
/// title and the line under it are the preview's (<see cref="RoulettePrototypePreview"/>), and the
/// window's way out is the window's. The three characters' names are the game's own and stay as they
/// are in every language: their rows have blank cells. Nothing here names the developers' files or
/// code; the actions are named by what the player sees the character do.
/// </summary>
internal static class RevolverWords
{
    internal const string Hint = "Q / E: CHARACTER    A / D OR DRAG: TURN";
    internal const string Note = "Only its characters and their animations are left in the game: the table they played at is gone. Its blood effects are not shown.";

    internal const string Bristle = "BRISTLE";
    internal const string Foxy = "FOXY";
    internal const string Toar = "TOAR";

    internal const string AimSelf = "AIM AT SELF";
    internal const string AimLeft = "AIM LEFT";
    internal const string AimAcross = "AIM ACROSS";
    internal const string AimRight = "AIM RIGHT";
    internal const string Fire = "FIRE";
    internal const string Click = "EMPTY CLICK";
    internal const string Reload = "RELOAD";
    internal const string PutDown = "PUT THE GUN DOWN";
    internal const string Cover = "TAKE COVER";
    internal const string Arm = "HIT IN THE ARM";
    internal const string Die = "DIE";
    internal const string Again = "START AGAIN";

    /// <summary>All of them, for the integrator's words.tsv rows.</summary>
    internal static readonly string[] All =
    {
        Hint, Note, Bristle, Foxy, Toar,
        AimSelf, AimLeft, AimAcross, AimRight, Fire, Click, Reload, PutDown, Cover, Arm, Die, Again,
    };
}
