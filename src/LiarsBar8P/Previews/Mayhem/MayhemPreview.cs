using System;
using System.Runtime.CompilerServices;

namespace LiarsBar8P;

/// <summary>
/// The preview of the developers' unreleased arcade minigame: a shooter in a field of mushrooms,
/// drawn in its own pixels, run from the game's own code in a window on the main menu
/// (<see cref="PreviewHub"/>, <see cref="IPreview"/>).
///
/// Everything the player sees and plays in it is the developers' own work, as their own code draws
/// and runs it: the game, its title and demo, its menus, its records, its keys. The mod is only the
/// host, and does what the developers' own hosts for it do, the same way (<see cref="MayhemRun"/>):
/// it makes the game's engine-free machine, steps it sixty times a second, has the game's own
/// renderer paint each frame into the game's own pixels, and shows them in the window's picture.
/// It is silent: the game has none of its sounds yet, and none are made up for it.
///
/// <b>Never the developers' own hosts.</b> Theirs keep the records in the game's own PlayerPrefs,
/// written on every new record, and the one that fills a window quits the game when its EXIT is
/// chosen. Neither is ever made here. The records live in the arcade's own in-memory store while it
/// runs, and in the mod's own storage between runs (<see cref="PreviewStore"/>); the arcade's EXIT
/// closes this window. Nothing in the arcade's code goes online, touches a file, or knows about the
/// rest of the game.
///
/// <b>Keys</b> are the developers' own reader's, as their hosts set it up for a game inside the
/// game: WASD, the arrows, the stick or the pad's arrows move; SPACE or A fires and confirms; P or
/// SELECT pauses; BACKSPACE or B goes back. ESC and START are left to the host, so here they leave
/// the window (<see cref="PreviewWindow.PadLeave"/>), and B stays the arcade's own.
///
/// This class holds nothing of the game's types, so it always loads. The game's objects live in a
/// <see cref="MayhemRun"/>, which only <see cref="Open"/> makes, and only after <see cref="Available"/>
/// has found every class, method and field of the game's it names, by name, in the game's own tables.
/// </summary>
internal sealed class MayhemPreview : IPreview
{
    // Every word a player sees from this preview. The arcade's own screen is the developers', in
    // their own lettering, and is never translated.
    private const string TitleWords = "THE ARCADE SHOOTER";
    private const string BlurbWords = "The developers' unreleased arcade minigame, run from the game's own code.";
    private const string PauseWords = "P / SELECT: PAUSE";

    /// <summary>Every English line above, for words.tsv: each needs its tr, ru and zh-Hans row.</summary>
    internal static readonly string[] English = { TitleWords, BlurbWords, PauseWords };

    private static bool _checked;
    private static string _cannot;

    /// <summary>
    /// The test driver's <c>preview do focus ignore</c>: the arcade runs while the game's window is
    /// not the one in front, as a hidden test copy's never is. Off: it pauses then, as the
    /// developers' own hosts do. Never set by anything a player can reach.
    /// </summary>
    internal static bool IgnoreFocus { get; private set; }

    private MayhemRun _run;

    public string Id => "mayhem";
    public string Title => TitleWords;
    public string Blurb => BlurbWords;

    public bool Available(out string why)
    {
        if (!_checked)
        {
            _checked = true;
            try { _cannot = CheckGame(); }
            catch (Exception e) { _cannot = $"its code could not be looked at ({Said(e)})"; }
            Plugin.Log.LogInfo(_cannot == null
                ? "[preview] mayhem: the arcade game's code is all there"
                : $"[preview] mayhem: cannot open on this copy: {_cannot}");
        }
        why = _cannot;
        return _cannot == null;
    }

    /// <summary>
    /// The look itself, in a method of its own: it names the game's types, so a game whose types
    /// cannot load fails here, at its call inside <see cref="Available"/>'s try, and nowhere else.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CheckGame() => MayhemRun.Check();

    public void Open(PreviewWindow window)
    {
        // B is the arcade's own (back, and out of its pause), so START leaves, with ESC.
        window.PadLeave = PreviewWindow.PadKey.Start;
        window.SetHint(PauseWords);
        // The menu's radio plays on: the arcade makes no sound of its own to hear over it.
        _run = MayhemRun.Start(window);
    }

    public void Frame() => _run?.Frame();

    public void Late() { }

    public void Close()
    {
        var run = _run;
        _run = null;
        if (run == null) return;
        try { run.Stop(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] mayhem: could not be put away cleanly: {Said(e)}"); }
    }

    public string State()
    {
        string focus = IgnoreFocus ? "; focus ignored (test)" : "";
        if (_run != null) return _run.State() + focus;
        return (_cannot != null ? $"cannot open: {_cannot}" : _checked ? "not open" : "not looked at yet") + focus;
    }

    public string Drive(string line)
    {
        line = (line ?? "").Trim();
        if (line == "focus ignore" || line == "focus follow")
        {
            IgnoreFocus = line == "focus ignore";
            return IgnoreFocus
                ? "the arcade runs while the game's window is not in front (a hidden test copy's never is)"
                : "the arcade pauses while the game's window is not in front, as the developers' hosts do";
        }
        return _run?.Drive(line);
    }

    private static string Said(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
