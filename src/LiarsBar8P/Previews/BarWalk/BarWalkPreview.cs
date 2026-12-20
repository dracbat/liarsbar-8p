using System;

namespace LiarsBar8P;

/// <summary>
/// WALK THE BARS: one of the game's four bars, loaded offline with no table and no connection, walked
/// in first person with the movement code of the developers' unreleased content, at its own tick rate
/// and default tuning; their arrival card names the bar as it comes up; and the bars' own Christmas and
/// Halloween decorations (and in TOCKA the snow), switched off in the game's files, can be switched
/// on in the walk, and only there (the owner's decision). A FULLY LOADED extra built from their parts,
/// never presented as their feature: the window says so, and its picking screen says whose part is whose.
///
/// <b>Where it may be.</b> It opens on the main menu like every preview, and is the one preview that
/// loads scenes of its own (<see cref="Scenes"/>): the bar in place of the menu, and the menu again as
/// it closes, the game's own way. While it is in a bar, the mod's table, lobby and bot parts stand aside
/// (<see cref="PreviewHub.OwnsScene"/>), the bar's own scripts that could leave, quit, save the game's
/// settings or open the microphone are switched off before they start, a Steam join request is turned
/// down (<see cref="BarWalkSession"/>), and any write the game makes to its own settings keys is kept in
/// the mod's storage instead (<see cref="PrefsPrefixes"/>).
///
/// This class names nothing of the game's: everything that does is in <see cref="BarWalkRun"/>, reached
/// from inside a try, so a game update that renames the movement code costs only this preview. The
/// recipe and its checks: tools/isil_out/ov/v330/town/assess_town-other.json and check_town-other.json.
/// </summary>
internal sealed class BarWalkPreview : IPreview
{
    /// <summary>
    /// The game's own settings keys (its settings menu's and its settings keeper's). A bar's settings
    /// script writes them as it starts on a first run, and its settings keeper on quitting. The walk
    /// switches the first off before it starts; this keeps any write that still comes, while the walk
    /// is open and for a second after, out of the game's PlayerPrefs. The walk itself writes none.
    /// </summary>
    private static readonly string[] SettingsKeys =
    {
        "ResoulotionGettedNew4", "resolutionIndex", "qualityIndex", "qualityPresetIndex", "antiAliasingIndex",
        "antiAliasingQualityIndex", "textureIndex", "fogIndex", "filmGrainIndex", "paniniProjectionIndex",
        "vignetteIndex", "bloomIndex", "refreshRateIndex", "fpsIndex", "fullScreenIndex", "brightnessIndex",
        "shadowQualityIndex", "MouseSensivity", "launguage", "Dlss", "MainVolume", "MusicVolume", "DialogeVolume",
        "InputMode",
    };

    private static readonly (Type Patch, string Label)[] Own =
    {
        (typeof(BarWalkSession.JoinGuard), "a Steam join request during the walk is turned down, and the walk ends"),
    };

    private static readonly string[] OwnScenes = BarWalkBar.Scenes();

    private BarWalkRun _run;

    /// <summary>Why it cannot run on this copy, found once and kept for the session, or null.</summary>
    private string _off;

    public string Id => "barwalk";
    public string Title => "WALK THE BARS";
    public string Blurb => "Walk around the game's bars, moving the way the developers' unreleased content moves. A FULLY LOADED extra, not their feature.";

    public (Type Patch, string Label)[] Patches => Own;
    public string[] PrefsPrefixes => SettingsKeys;
    public string[] Scenes => OwnScenes;

    public bool Available(out string why)
    {
        if (_off != null)
        {
            why = _off;
            return false;
        }
        try
        {
            why = BarWalkRun.CannotOpen();
            return why == null;
        }
        catch (Exception e)
        {
            // A piece of the movement code missing from this game: it stays missing all session.
            _off = $"the developers' movement code is not as this preview was checked on ({Short(e)})";
            why = _off;
            return false;
        }
    }

    public void Open(PreviewWindow window)
    {
        _run = BarWalkRun.Make(window);
        string why = _run.Build();
        if (why == null) return;

        // Something the walk needs is not in this game: nothing was built, and it says why.
        _run = null;
        _off = why;
        Plugin.Log.LogWarning($"[preview] barwalk: cannot run on this copy: {why}");
        window.Leave();
    }

    public void Close()
    {
        var run = _run;
        _run = null;
        if (run == null) return;
        try { run.Close(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] barwalk: closing failed: {Short(e)}"); }
    }

    public void Frame() => _run?.Frame();

    public void Late() => _run?.Late();

    public string State()
    {
        if (_run != null) return _run.State();
        return _off != null ? $"off: {_off}" : "not open";
    }

    public string Drive(string line) => _run?.Drive(line);

    /// <summary>
    /// A bar the walk left to a connection of the game's, in case that connection ends with the bar
    /// still up (<see cref="BarWalkSession.BarLeftToGame"/>). The flag first: until a walk has left a
    /// bar that way, nothing of the walk's code is reached from here.
    /// </summary>
    public void LookAfter()
    {
        if (BarWalkSession.BarLeftToGame) BarWalkRun.LookAfterLeftBar();
    }

    private static string Short(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
