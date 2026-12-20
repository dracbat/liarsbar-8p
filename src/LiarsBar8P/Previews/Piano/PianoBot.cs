using System;
using Town;
using Town.Piano;

namespace LiarsBar8P;

/// <summary>
/// A test bot for the rhythm game, from the test driver only (<c>preview do autoplay on</c>): it
/// presses every one of a song's notes in its lane on its beat, holds the held ones to their end,
/// and lets go. It plays through the developers' own judging (PianoRun.Press and Release, the calls
/// their key queue makes), so a whole song can be proven in a test copy that has no keyboard
/// focus, from the count-in to the grade. A continued song's notes already judged are left alone.
/// </summary>
internal sealed class PianoBot
{
    private const int Lanes = 4;

    /// <summary>A note that is not held is let go this long after it is struck.</summary>
    private const double Tap = 0.06;

    private int _session = -1;
    private PianoNote[] _notes = Array.Empty<PianoNote>();
    private int[] _index = Array.Empty<int>();
    private int _next;
    private readonly double[] _upAt = { -1, -1, -1, -1 };

    /// <summary>Notes pressed since it was switched on, for the log.</summary>
    internal int Pressed { get; private set; }

    /// <summary>Every frame from the piano's frame, before the piano's own client frame judges what was pressed.</summary>
    internal void Step(TownPiano piano)
    {
        if (piano.phase != TownPiano.Phase.Playing) return;
        var run = piano.run;
        if (run == null || run.Session != piano.session) return;
        if (_session != run.Session) Start(run, piano.SongTime);

        double now = piano.SongTime;
        for (int lane = 0; lane < Lanes; lane++)
        {
            if (_upAt[lane] < 0 || now < _upAt[lane]) continue;
            run.Release(lane, _upAt[lane]);
            _upAt[lane] = -1;
        }

        var judged = run.Judged;
        while (_next < _notes.Length && _notes[_next].Time <= now)
        {
            var note = _notes[_next];
            int index = _index[_next];
            _next++;
            int lane = note.Lane;
            if (lane < 0 || lane >= Lanes) continue;
            if (judged != null && index < judged.Length && judged[index] != PianoJudgement.None) continue;

            if (_upAt[lane] >= 0)
            {
                run.Release(lane, Math.Min(_upAt[lane], note.Time - 0.001));
                _upAt[lane] = -1;
            }
            run.Press(lane, note.Time);
            _upAt[lane] = note.Hold ? note.Time + Math.Max(note.Length, Tap) : note.Time + Tap;
            Pressed++;
        }
    }

    /// <summary>A song's notes in order of their time, from where the song is now (a continued song starts a little before its stop).</summary>
    private void Start(PianoRun run, double now)
    {
        _session = run.Session;
        for (int lane = 0; lane < Lanes; lane++) _upAt[lane] = -1;

        var targets = run.Song != null ? run.Song.Targets : null;
        int count = targets != null ? targets.Length : 0;
        _notes = new PianoNote[count];
        _index = new int[count];
        for (int i = 0; i < count; i++)
        {
            _notes[i] = targets[i];
            _index[i] = i;
        }
        Array.Sort(_notes, _index, Comparer.Instance);

        _next = 0;
        while (_next < _notes.Length && _notes[_next].Time < now - 0.1) _next++;
        Plugin.Log.LogInfo($"[preview] piano: the test bot plays session {_session}: {count - _next} note(s) ahead");
    }

    private sealed class Comparer : System.Collections.Generic.IComparer<PianoNote>
    {
        internal static readonly Comparer Instance = new();
        public int Compare(PianoNote a, PianoNote b) => a.Time.CompareTo(b.Time);
    }
}
