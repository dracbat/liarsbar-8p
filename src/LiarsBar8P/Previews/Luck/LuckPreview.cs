using System;

namespace LiarsBar8P;

/// <summary>
/// THE SLOT MACHINE (PREVIEW): the developers' unannounced slot machine, played for nothing on the
/// main menu.
///
/// <b>The game's own:</b> the rules (each reel's symbols and weighted stops, the line, what it pays,
/// the tease, double or nothing on three bullets in six chambers), the lit sign drawn by their code,
/// the paytable and the countdown built by their code, and the lever's ratchet tick and return clunk,
/// which their code makes up itself. <b>Drawn by FULLY LOADED</b>, because their machine itself does
/// not ship: the cabinet, the three reels and their eight symbols, the lever and the revolver's
/// cylinder (<see cref="LuckCabinet"/>, <see cref="LuckArt"/>). The screen says which is which.
///
/// <b>No money of any kind</b> (the owner's decision): nothing is bet, won or kept; a line shows the
/// multiple the game's rules give it, and that is all. The developers' machine takes coins through
/// their servers; it, its screen and anything of theirs that knows coins, accounts or the network are
/// never made or called (<see cref="LuckMachine"/>).
///
/// This class names none of the game's types, so a game update that renames them costs this preview
/// alone, and the log says which name went (<see cref="LuckProbe"/>).
/// </summary>
internal sealed class LuckPreview : IPreview
{
    private LuckMachine _machine;

    public string Id => "luck";
    public string Title => "THE SLOT MACHINE";
    public string Blurb => LuckWords.Blurb;

    public bool Available(out string why) => LuckProbe.Ready(out why);

    public void Open(PreviewWindow window)
    {
        _machine = null;
        _machine = LuckMachine.Open(window);
    }

    public void Close()
    {
        var machine = _machine;
        _machine = null;
        try { machine?.Close(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] luck: its close failed: {e.Message}"); }
    }

    public void Frame() => _machine?.Frame();

    public void Late() => _machine?.Late();

    public string State() => _machine != null ? _machine.State() : "not open";

    public string Drive(string line) => _machine?.Drive(line);

    /// <summary>
    /// In a copy the test kit started only: a count of the game's own settings writes while it is open
    /// (<see cref="LuckPrefsWatch"/>). It changes nothing the game does, and no player's copy has it.
    /// </summary>
    public (Type Patch, string Label)[] Patches =>
        Dev.FromHarness ? new[] { (typeof(LuckPrefsWatch), "a test copy counts the game's own settings writes while it is open") } : null;
}
