using System;

namespace LiarsBar8P;

/// <summary>
/// DARTS: the developers' unannounced darts, played on the main menu, offline, with their own code:
/// their crosshair with its sway, tremble and one focus a round, their power meter and the word it
/// gives each throw, their darts' flight, how they stick, and how they score, three darts a round.
///
/// <b>What is not the developers'.</b> In their game the darts are a board in a bar of their town,
/// with a throw line players walk up to, their server keeping the score, and art and sounds that
/// are not in the game yet. None of that runs here. The board, the darts and the screen their code
/// shows the points on are the preview's own stand-ins, drawn by FULLY LOADED, a stand-in for the
/// player stands on the line only while their code asks who is there, and the two things their
/// server would do (take a throw, reset the board after a round) are done on this PC, with nothing
/// sent (<see cref="DartsStage"/>, <see cref="DartsThrow"/>). It is silent: their sounds for it are
/// not in the game.
///
/// This class names nothing of the game's, so a game update that renames the darts' code costs
/// only this preview: everything that does is in the classes beside it, reached from inside a try.
/// The recipe and its checks: tools/isil_out/ov/v330/town/assess_darts-slots.json and
/// check_darts-slots.json.
/// </summary>
internal sealed class DartsPreview : IPreview
{
    private static readonly (Type Patch, string Label)[] Own =
    {
        (typeof(DartsThrow), "its throws are launched on this PC and never sent"),
    };

    private DartsStage _stage;

    /// <summary>Why it cannot run on this copy, found once and kept for the session, or null.</summary>
    private string _off;

    public string Id => "darts";
    public string Title => "DARTS";
    public string Blurb => DartsWords.Blurb;

    public (Type Patch, string Label)[] Patches => Own;

    public bool Available(out string why)
    {
        if (_off != null)
        {
            why = _off;
            return false;
        }
        try
        {
            if (DartsStage.CanOpen(out why)) return true;
            why ??= "it cannot open now";
            return false;
        }
        catch (Exception e)
        {
            // A piece of the darts' code missing from this game: it stays missing all session.
            _off = $"the game's darts code is not as this preview was checked on ({Short(e)})";
            why = _off;
            return false;
        }
    }

    public void Open(PreviewWindow window)
    {
        _stage = DartsStage.Make(window);
        string why = _stage.Build();
        if (why == null) return;

        // Something the darts need is not in this game: nothing was built, and it says why.
        _off = why;
        Plugin.Log.LogWarning($"[preview] darts: cannot run on this copy: {why}");
        window.Leave();
    }

    public void Close()
    {
        var stage = _stage;
        _stage = null;
        if (stage == null) return;
        try { stage.Close(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] darts: closing failed: {Short(e)}"); }
    }

    public void Frame() => _stage?.Frame();

    public void Late() => _stage?.Late();

    public string State()
    {
        if (_stage != null) return _stage.State();
        return _off != null ? $"off: {_off}" : "not open";
    }

    public string Drive(string line) => _stage?.Drive(line);

    private static string Short(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
