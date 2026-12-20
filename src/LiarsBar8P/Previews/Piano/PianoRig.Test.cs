using System;
using System.Text;
using Town;
using Town.Piano;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The piano for the test driver (<c>preview state</c>, <c>preview do ...</c>): what it is doing, in
/// one line with no names, and what a player could do at it, by the developers' own buttons, a lane
/// or a key, or a bot that plays a song. Nothing here reaches past the piano.
/// </summary>
internal sealed partial class PianoRig
{
    private const string DriveHelp =
        "game | free | song N | play | stop | continue | again | songs | modes | board-back | timing | controls | keys N | midi | stand | " +
        "cmd NAME [N] | lane N | note N | autoplay on|off | dress | fit | leave";

    private int _noteUp = -1;
    private double _noteUpAt;

    /// <summary>One line for <c>preview state</c>.</summary>
    internal string State()
    {
        if (!Up) return "its objects are gone";
        var sb = new StringBuilder();
        var phase = _piano.phase;
        sb.Append($"phase {phase}, screens {Showing()}, song {_piano.song}, session {_piano.session}");

        var run = _piano.run;
        if (run != null)
            sb.Append($"; run: {run.JudgedCount}/{Targets(run)} judged, score {run.Score}, streak {run.Combo}, strays {run.Strays}, song time {_piano.SongTime:0.00} s");
        if (phase == TownPiano.Phase.Results)
        {
            var r = _piano.result;
            sb.Append($"; result: grade {r.Grade}, accuracy {r.Accuracy / 100f:0.00}%, score {r.Score}, prize {r.Prize}, stopped {r.Stopped}");
        }

        var free = _piano.freePlay;
        sb.Append(free != null
            ? $"; free play: octave {free.Octave}, bpm {free.Bpm}, MIDI {(PianoMidiInput.OpenName != null ? "open" : free.MidiOff ? "off" : "not open")}"
            : "; free play: off");

        sb.Append($"; sound: synthesized piano {(PianoSynth.Ready ? "ready" : "rendering")} ({Clips()} key sound(s)), {Playing()} of {_flat} voice(s) sounding");
        sb.Append($"; window fit {_fitScale:0.00}; seated now {TownAvatar._Local_k__BackingField != null}; settings read {SettingsRead}");
        if (_bot != null) sb.Append($"; test bot on ({_bot.Pressed} pressed)");
        return sb.ToString();
    }

    /// <summary>Which of the developers' screens are showing.</summary>
    private string Showing()
    {
        var shown = new StringBuilder();
        void Add(GameObject screen, string name)
        {
            if (screen == null || !screen.activeInHierarchy) return;
            if (shown.Length > 0) shown.Append('+');
            shown.Append(name);
        }
        Add(_ui.choice, "choice");
        Add(_ui.board, "board");
        Add(_ui.stage, "stage");
        Add(_ui.results, "results");
        Add(_ui.manual, "free-play");
        Add(_ui.timing, "timing");
        Add(_ui.controls, "controls");
        return shown.Length > 0 ? shown.ToString() : "none";
    }

    private static int Targets(PianoRun run)
    {
        var song = run.Song;
        var targets = song != null ? song.Targets : null;
        return targets != null ? targets.Length : 0;
    }

    private int Playing()
    {
        int n = 0;
        foreach (var source in _root.GetComponentsInChildren<AudioSource>(true))
            if (source != null && source.isPlaying) n++;
        return n;
    }

    /// <summary>
    /// <c>preview do ...</c>: the developers' own buttons by their commands (as a click on them
    /// does), a lane or a key, the test bot, or the state of the dressing and the fit. Null for a
    /// line it does not know.
    /// </summary>
    internal string Drive(string line)
    {
        if (!Up) return "its objects are gone";
        string[] words = (line ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return DriveHelp;
        int n = words.Length > 1 && int.TryParse(words[1], out int parsed) ? parsed : 0;

        switch (words[0])
        {
            case "help": return DriveHelp;
            case "game": return Press(PianoCommand.ChooseMode, 0);
            case "free": return Press(PianoCommand.ChooseMode, 1);
            case "song": return Press(PianoCommand.SelectSong, n);
            case "play": return Press(PianoCommand.PlaySong, 0);
            case "stop": return Press(PianoCommand.StopSong, 0);
            case "continue": return Press(PianoCommand.ContinueSong, 0);
            case "again": return Press(PianoCommand.PlayAgain, 0);
            case "songs": return Press(PianoCommand.Songs, 0);
            case "modes": return Press(PianoCommand.Modes, 0);
            case "board-back": return Press(PianoCommand.BackToModes, 0);
            case "timing": return Press(PianoCommand.TimingOpen, 0);
            case "controls": return Press(PianoCommand.ControlsOpen, 0);
            case "keys": return Press(PianoCommand.ControlsPick, n);
            case "midi": return Press(PianoCommand.MidiDevice, 0);
            case "stand": return Press(PianoCommand.StandUp, 0);
            case "cmd":
                if (words.Length < 2 || !Enum.TryParse(words[1], true, out PianoCommand command))
                    return $"cmd NAME [N], NAME one of {string.Join(", ", Enum.GetNames(typeof(PianoCommand)))}";
                return Press(command, words.Length > 2 && int.TryParse(words[2], out int arg) ? arg : 0);
            case "lane": return PressLane(n);
            case "note": return Note(n);
            case "autoplay":
                if (words.Length > 1 && words[1] == "off")
                {
                    _bot = null;
                    return "the test bot stopped";
                }
                _bot = new PianoBot();
                return "the test bot plays every song that starts from now on, every note on its beat";
            case "dress": return _dress != null ? _dress.Describe() : "not dressed";
            case "fit": return $"screens drawn at {_fitScale:0.00} in the window's content {_fitRoom.width:0}x{_fitRoom.height:0} px at ({_fitRoom.x:0},{_fitRoom.y:0}), canvas scale {_fitFactor:0.000}, screen {_fitW}x{_fitH}";
            case "leave":
                _window.Leave();
                return "asked to leave";
        }
        return null;
    }

    /// <summary>One of the developers' buttons, by its command, as a click on it runs it.</summary>
    private string Press(PianoCommand command, int argument)
    {
        Seat(true);
        try { _ui.Run(command, argument); }
        finally { Seat(false); }
        return $"pressed {command} {argument}: phase {_piano.phase}, screens {Showing()}";
    }

    /// <summary>A key of the 88 (MIDI 21 to 108) struck in free play and let go a moment later, through the developers' performance.</summary>
    private string Note(int key)
    {
        if (key < 21 || key > 108) return "note 21 to 108 (60 is middle C)";
        var performance = _piano.Performance;
        if (performance == null) return "the piano has no performance";
        if (_noteUp >= 0) performance.NoteOff(_noteUp, AudioSettings.dspTime);
        performance.NoteOn(key, 90, AudioSettings.dspTime);
        _noteUp = key;
        _noteUpAt = Time.unscaledTimeAsDouble + 0.6;
        return $"note {key} struck: synthesized sound {(PianoSynth.Get(key) != null ? "ready" : "not rendered yet")}, shown down {performance.ShownDown(key)}";
    }

    /// <summary>The test note let go, from the frame.</summary>
    private void NoteUp()
    {
        if (_noteUp < 0 || Time.unscaledTimeAsDouble < _noteUpAt) return;
        var performance = _piano.Performance;
        if (performance != null) performance.NoteOff(_noteUp, AudioSettings.dspTime);
        _noteUp = -1;
    }
}
