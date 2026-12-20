using System;
using System.Runtime.CompilerServices;

namespace LiarsBar8P;

/// <summary>
/// The preview of the developers' unreleased arcade minigame of sliding drinks down the bar to its
/// regulars, run from the game's own code in a window on the main menu (<see cref="PreviewHub"/>,
/// <see cref="IPreview"/>).
///
/// The game, its rules, its screens, its words and its high-score table are the developers' own
/// work, as their own code runs and draws it. None of its pictures or sounds ship with the game, so
/// the pictures are the mod's stand-ins (<see cref="BartenderArt"/>), said so in the window's own
/// line, and it is silent: no sound is made up for it, and the menu's radio plays on behind it. The
/// mod is only the host, and does what the developers' own host for it does, the same way
/// (<see cref="BartenderRun"/>), never with that host itself: theirs keeps the records in the game's
/// own PlayerPrefs and needs parts of the game that are not out yet. The records live in the mod's
/// own storage.
///
/// <b>Keys</b> are the cabinet's own: WASD or the arrows move, Space, J or Enter pours (held, let go
/// to slide), Enter starts; on a pad, the arrows or the stick, A or RB, and X steps away, as does E
/// (the cabinet's STEP AWAY). ESC, or B on a pad, leaves the window, as in every preview. The mod's
/// update window and changelog, which answer Enter and A, wait while it is open (<see cref="PreviewHub.Holding"/>).
///
/// This class holds nothing of the game's types, so it always loads. The game's objects live in a
/// <see cref="BartenderRun"/>, which only <see cref="Open"/> makes, and only after <see cref="Available"/>
/// has found every class, method and field of the game's it names, by name, in the game's own tables.
/// </summary>
internal sealed class BartenderPreview : IPreview
{
    // Every word a player sees from this preview, all in words.tsv. The arcade's own screen is the
    // developers', in their own lettering, and is never translated.
    private const string TitleWords = "THE BARTENDER GAME";
    private const string BlurbWords = "The developers' unreleased arcade minigame about serving drinks, from the game's own code. " +
                                      "The pictures are stand-ins by FULLY LOADED.";

    /// <summary>Every English line above, for words.tsv: each needs its tr, ru and zh-Hans row.</summary>
    internal static readonly string[] English = { TitleWords, BlurbWords };

    private static bool _checked;
    private static string _cannot;

    /// <summary>
    /// The test driver's <c>preview do focus ignore</c>: the arcade runs while the game's window is
    /// not the one in front, as a hidden test copy's never is. Off: it pauses then, as the
    /// developers' own host does. Never set by anything a player can reach.
    /// </summary>
    internal static bool IgnoreFocus { get; private set; }

    private BartenderRun _run;

    public string Id => "bartender";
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
                ? "[preview] bartender: the arcade game's code is all there"
                : $"[preview] bartender: cannot open on this copy: {_cannot}");
        }
        why = _cannot;
        return _cannot == null;
    }

    /// <summary>
    /// The look itself, in a method of its own: it names the game's types, so a game whose types
    /// cannot load fails here, at its call inside <see cref="Available"/>'s try, and nowhere else.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CheckGame() => BartenderRun.Check();

    public void Open(PreviewWindow window)
    {
        // B and START are the window's (B leaves); the cabinet's own buttons are A, RB and X.
        window.PadLeave = PreviewWindow.PadKey.B;
        _run = BartenderRun.Start(window);
    }

    public void Frame() => _run?.Frame();

    public void Late() { }

    public void Close()
    {
        var run = _run;
        _run = null;
        if (run == null) return;
        try { run.Stop(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] bartender: could not be put away cleanly: {Said(e)}"); }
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
                : "the arcade pauses while the game's window is not in front, as the developers' host does";
        }
        return _run?.Drive(line);
    }

    private static string Said(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
