using System;

namespace LiarsBar8P;

/// <summary>
/// THE PIANO: the developers' unreleased piano, from the game's own code, on the main menu, offline.
/// Its two ways to play are both there: a play-along rhythm game over three songs the game composes
/// in its own code (four lanes, judged notes, a score and a grade), and free play on an 88-key
/// keyboard with the mouse, the PC keyboard or, if the player picks one, a MIDI keyboard, with
/// pedals, a metronome and a recorder. It is the developers' own screens, judging, scoring and
/// sound, not a copy of them: the game's synthesized piano (its recorded one is not in the game
/// yet), its own fonts and mixer.
///
/// <b>What is not the developers'.</b> In their game the piano stands in a bar the player walks
/// into, sits at, and plays for coins while the room listens, through their servers. None of that
/// runs here. A piano of the preview's own sits on the menu with nothing connected to it, a
/// stand-in for the player sits at it only while the piano's own code asks who is seated
/// (<see cref="PianoRig"/>), and the few things the developers' server would answer are answered on
/// this PC instead, with no coins and nothing sent (<see cref="PianoServer"/>). The screens' words
/// that are not true here (the coins, the prizes, a room that hears you) say so instead
/// (<see cref="PianoDress"/>). Its settings (the timing, the keys, the octave, a chosen MIDI
/// keyboard) never touch the game's PlayerPrefs: the hub keeps the piano's writes in the mod's own
/// storage (<see cref="PrefsPrefixes"/>) and the piano reads them back from there (<see cref="PianoSettings"/>).
///
/// This class names nothing of the game's, so a game update that renames the piano's code costs
/// only this preview: everything that does is in the classes beside it, reached from inside a try.
/// The recipe and its checks: tools/isil_out/ov/v330/town/assess_piano.json and check_piano.json.
/// </summary>
internal sealed class PianoPreview : IPreview
{
    /// <summary>
    /// The beginning of every PlayerPrefs key the developers' piano code saves its settings under.
    /// They are all kept in the mod's own storage instead, under the same keys.
    /// </summary>
    internal const string SettingsKeys = "TownPiano.";

    private static readonly string[] Prefixes = { SettingsKeys };

    private static readonly (Type Patch, string Label)[] Own =
    {
        (typeof(PianoServer.Requests), "its song, stop, continue and free play requests are answered on this PC"),
        (typeof(PianoServer.Reports), "its judged notes and played keys stay on this PC"),
        (typeof(PianoSettings), "its settings are read from the mod's own storage"),
    };

    private PianoRig _rig;

    /// <summary>Why it cannot run on this copy, found once and kept for the session, or null.</summary>
    private string _off;

    public string Id => "piano";
    public string Title => "THE PIANO";
    public string Blurb => "The developers' unreleased piano, from the game's own code: play along to songs, or play freely.";

    public (Type Patch, string Label)[] Patches => Own;
    public string[] PrefsPrefixes => Prefixes;

    public bool Available(out string why)
    {
        if (_off != null)
        {
            why = _off;
            return false;
        }
        try
        {
            if (PianoRig.CanOpen(out why)) return true;
            why ??= "it cannot open now";
            return false;
        }
        catch (Exception e)
        {
            // A piece of the piano's code missing from this game: it stays missing all session.
            _off = $"the game's piano code is not as this preview was checked on ({Short(e)})";
            why = _off;
            return false;
        }
    }

    public void Open(PreviewWindow window)
    {
        _rig = PianoRig.Make(window);
        string why = _rig.Build();
        if (why == null) return;

        // Something the piano needs is not in this game: nothing was built, and it says why.
        _off = why;
        Plugin.Log.LogWarning($"[preview] piano: cannot run on this copy: {why}");
        window.Leave();
    }

    public void Close()
    {
        var rig = _rig;
        _rig = null;
        if (rig == null) return;
        try { rig.Close(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] piano: closing failed: {Short(e)}"); }
    }

    public void Frame() => _rig?.Frame();

    public void Late() => _rig?.Late();

    public string State()
    {
        if (_rig != null) return _rig.State();
        return _off != null ? $"off: {_off}" : "not open";
    }

    public string Drive(string line) => _rig?.Drive(line);

    private static string Short(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
