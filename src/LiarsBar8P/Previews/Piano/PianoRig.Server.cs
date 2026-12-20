using System;
using Mirror;
using Town;
using Town.Piano;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The town server's part of the piano, answered on this PC: what the developers' server does when
/// the pianist asks for a song, a stop, a continue or free play, and when a song is over, with the
/// coins left out. Their server holds the piano's session in network-synced fields (the phase, the
/// pianist, the song, the session's number, its start time, the result); the client's own code
/// reads them and does the rest by itself (the count-in, the accompaniment, the judging, the
/// screens). So these write those fields directly, as the server's own messages would arrive, and
/// never through their network setters, which would mark them for sending.
///
/// The rules are the server's own (CmdPlay and ChargeThenStart, CmdStop and Finish, CmdContinue and
/// ContinueSong, CmdManual with BeginFreePlay and EndFreePlaySession, ServerUpdate's end of a song),
/// less the fee, the prize and the checks of who is sitting where: here only the player sits there.
/// </summary>
internal sealed partial class PianoRig
{
    /// <summary>A song that has not ended this long after it should have ends anyway, if the piano's audio clock ever stalls.</summary>
    private const double StallSeconds = 10.0;

    private double _deadline = double.MaxValue;
    private readonly double[] _laneUpAt = { -1, -1, -1, -1 };

    /// <summary>PLAY on the song board, or PLAY AGAIN: the song starts after the lead-in and its count-in, as the server starts it once the fee is paid.</summary>
    internal void Play(int index)
    {
        var songs = PianoSongBook.Songs;
        if (songs == null || index < 0 || index >= songs.Length) return;
        var phase = _piano.phase;
        if (phase == TownPiano.Phase.Paying || phase == TownPiano.Phase.Playing) return;   // the server refuses these too
        var song = PianoSongBook.Get(index);
        if (song == null) return;

        _piano.song = (byte)index;
        _piano.pianist = 0;          // the stand-in's id: its identity was never spawned
        _piano.result = default;
        _piano.session = _piano.session + 1;
        _piano.continuedAt = -1f;
        _piano.startTime = NetworkTime.time + _piano.leadIn + song.CountInBeforeZero;
        _piano.phase = TownPiano.Phase.Playing;
        _deadline = Time.unscaledTimeAsDouble + _piano.leadIn + song.CountInBeforeZero + song.Length + _piano.endGrace + StallSeconds;
        Plugin.Log.LogInfo($"[preview] piano: song {index} starts (session {_piano.session})");
    }

    /// <summary>STOP during a song: the notes judged so far are scored, and CONTINUE is offered.</summary>
    internal void Stop()
    {
        var run = _piano.run;
        if (run == null || _piano.phase != TownPiano.Phase.Playing) return;
        int session = run.Session;
        if (_piano.stopSentFor == session) return;
        Judged();
        _piano.stopSentFor = session;
        Finish(stopped: true, "stopped by the player");
    }

    /// <summary>CONTINUE after a stop: the same song again from a few seconds before the point it stopped at.</summary>
    internal void Continue()
    {
        if (_piano.phase != TownPiano.Phase.Results || !_piano.result.Stopped) return;
        if (_piano.lastRun == null) return;   // the server will not continue a song it holds no notes of
        var song = PianoSongBook.Get(_piano.song);
        if (song == null) return;

        double at = _piano.stoppedAt;
        _piano.session = _piano.session + 1;
        _piano.result = default;
        _piano.continuedAt = (float)at;
        _piano.startTime = NetworkTime.time + _piano.continueLead - at;
        _piano.phase = TownPiano.Phase.Playing;
        _deadline = Time.unscaledTimeAsDouble + _piano.continueLead + Math.Max(0.0, song.Length - at) + _piano.endGrace + StallSeconds;
        Plugin.Log.LogInfo($"[preview] piano: song {_piano.song} continues from {at:0.0} s (session {_piano.session})");
    }

    /// <summary>The MANUAL card (free play on), and MODES or BACKSPACE in free play (off).</summary>
    internal void Manual(bool on)
    {
        var phase = _piano.phase;
        if (on)
        {
            if (phase == TownPiano.Phase.Paying || phase == TownPiano.Phase.Playing || phase == TownPiano.Phase.Free) return;
            _piano.result = default;
            _piano.pianist = 0;
            _piano.session = _piano.session + 1;
            _piano.phase = TownPiano.Phase.Free;
        }
        else
        {
            if (phase != TownPiano.Phase.Free) return;
            _piano.phase = TownPiano.Phase.Idle;
            _piano.pianist = 0;
        }
    }

    /// <summary>The judged notes the client would report to the server: taken, and kept nowhere. The client's own run keeps the score.</summary>
    internal void Judged()
    {
        var run = _piano.run;
        var outgoing = _piano.outgoing;
        if (run == null || outgoing == null) return;
        run.TakeOutgoing(outgoing, out _);
        outgoing.Clear();
    }

    /// <summary>The keys played in free play, which the server would pass on to the room: there is no room, so they are dropped.</summary>
    internal void Keys()
    {
        _piano.outgoingKeys?.Clear();
        _piano.outgoingStamps?.Clear();
    }

    /// <summary>
    /// A song over, scored by the developers' own scoring from the notes the client judged, with no
    /// prize. A stopped song keeps where it stopped, for CONTINUE.
    /// </summary>
    private void Finish(bool stopped, string why)
    {
        var song = PianoSongBook.Get(_piano.song);
        var run = _piano.run ?? _piano.lastRun;
        var result = default(PianoResult);
        // Only a run of this song is scored (one that never started leaves the last song's run behind).
        if (song != null && run != null && run.Song != null && run.Song.Pointer == song.Pointer)
            result = PianoScoring.Compute(song, run.Judged, run.Broken, run.Strays);
        result.Prize = 0;   // nothing is won here
        if (stopped)
        {
            result.Stopped = true;
            _piano.stoppedAt = Math.Max(0.0, _piano.SongTime);
        }
        _piano.result = result;
        _piano.phase = TownPiano.Phase.Results;
        _deadline = double.MaxValue;

        string grade = "?";
        try { grade = PianoScoring.GradeName((PianoGrade)result.Grade); }
        catch { }
        Plugin.Log.LogInfo($"[preview] piano: song {_piano.song} ends ({why}): grade {grade}, accuracy {result.Accuracy / 100f:0.00}%, " +
                           $"score {result.Score}, best streak {result.MaxCombo}, {result.Perfect} perfect, {result.Great} great, " +
                           $"{result.Good} good, {result.Miss} missed{(stopped ? $", stopped at {_piano.stoppedAt:0.0} s" : "")}" +
                           (_bot != null ? $" (the test bot pressed {_bot.Pressed} note(s))" : ""));
    }

    /// <summary>
    /// The server's clock: a song ends once its last note is past, with the server's grace for the
    /// last reports, on the piano's own audio clock (the song's time, as the client hears it). If
    /// that clock ever stalls, the song still ends a little later, by the wall clock.
    /// </summary>
    private void EndOfSong(TownPiano.Phase phase)
    {
        if (phase != TownPiano.Phase.Playing) return;
        var run = _piano.run;
        if (run != null && run.Session == _piano.session)
        {
            var song = PianoSongBook.Get(_piano.song);
            if (song != null && _piano.SongTime > song.Length + _piano.endGrace)
            {
                Finish(stopped: false, "the song is over");
                return;
            }
        }
        if (Time.unscaledTimeAsDouble > _deadline) Finish(stopped: false, "the song ran past its length on the wall clock");
    }

    /// <summary>
    /// The test driver's lane presses (<c>preview do lane N</c>), let go a moment later, judged at the
    /// song's time now. Straight into the developers' judging, as their key queue would put them: a
    /// test copy runs without keyboard focus, and the piano ignores keys without it.
    /// </summary>
    private void Lanes()
    {
        var run = _piano.run;
        double now = Time.unscaledTimeAsDouble;
        for (int lane = 0; lane < _laneUpAt.Length; lane++)
        {
            if (_laneUpAt[lane] < 0 || now < _laneUpAt[lane]) continue;
            _laneUpAt[lane] = -1;
            if (run != null && _piano.phase == TownPiano.Phase.Playing) run.Release(lane, _piano.SongTime);
        }
    }

    private string PressLane(int lane)
    {
        if (lane < 0 || lane > 3) return "lane 0 to 3";
        var run = _piano.run;
        if (run == null || _piano.phase != TownPiano.Phase.Playing) return "no song is playing";
        run.Press(lane, _piano.SongTime);
        _laneUpAt[lane] = Time.unscaledTimeAsDouble + 0.12;
        return $"lane {lane} pressed at {_piano.SongTime:0.000} s: score {run.Score}, streak {run.Combo}";
    }
}
