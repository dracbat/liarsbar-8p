using System;

namespace LiarsBar8P.Maps;

/// <summary>
/// What a map's match music should do now: the order of its pieces, the quiet between them, and when to keep
/// still for the start music. Plain .NET, no Unity: the sounds themselves are <c>MapMusic</c>'s, and the offline
/// checks walk through this class without the game.
///
/// It never decides whether there should be music at all. That is the game's: it plays, pauses and stops one
/// source, and <c>MapMusic</c> tells this class what the game wants of it ("playing").
/// </summary>
internal sealed class MapScore
{
    /// <summary>What to do with the source at this look.</summary>
    internal enum Act
    {
        /// <summary>Leave it as it is.</summary>
        None,
        /// <summary>Put piece <see cref="Index"/> on, from its beginning.</summary>
        Piece,
        /// <summary>The piece is in its last second: let it end by itself instead of beginning again.</summary>
        LastLap,
        /// <summary>The piece is over: quiet until the next one.</summary>
        Quiet,
    }

    /// <summary>What to do about the start music now.</summary>
    internal enum StartCall { Wait, Map, Game }

    /// <summary>A piece ends by itself from here on. More than the longest time between two looks.</summary>
    internal const float LastLapAt = 1f;
    /// <summary>
    /// The start music waits for the room this long at most. The loading picture stays longer for a slow one: the
    /// game's own start music begins behind it then, rather than a long silence.
    /// </summary>
    internal const float HoldLimit = 6f;
    /// <summary>A looped piece that jumps back this close to its end came round by itself (a frame of a second or more).</summary>
    private const float CameRound = 3f;
    /// <summary>A source that has ended reads 0, or the clip's length, give or take a sound buffer.</summary>
    private const float Edge = 0.02f;
    /// <summary>
    /// One that stands still this close to the end has most likely ended, but the game may have paused it there. Only
    /// after longer than a shot's pause (10 s) is it taken for an end, so nothing begins during a shot.
    /// </summary>
    private const float Near = 0.1f, Unsure = 12f;

    private readonly int _count;
    private readonly float _gapMin, _gapMax;
    private readonly Func<double> _random;
    private bool _piece, _lastLap;
    private float _until, _seen, _still = -1f;

    /// <param name="random">0 to 1, 1 not included: which piece begins the match, and how long each quiet lasts.</param>
    internal MapScore(int count, float gapMin, float gapMax, Func<double> random)
    {
        _count = Math.Max(1, count);
        _gapMin = gapMin;
        _gapMax = Math.Max(gapMin, gapMax);
        _random = random;
        // Not always the same first minute: many matches end inside the first piece.
        Index = Math.Min(_count - 1, (int)(random() * _count));
    }

    /// <summary>The piece that is on, or comes next.</summary>
    internal int Index { get; private set; }
    /// <summary>One of our pieces is on the source, playing or paused by the game.</summary>
    internal bool On => _piece;
    /// <summary>The next piece fades in: the match's first, and one that follows a cut.</summary>
    internal bool Soft { get; private set; } = true;
    /// <summary>How long the quiet that just began lasts, in seconds.</summary>
    internal float Gap { get; private set; }
    /// <summary>One piece and no pause: it loops, and never ends.</summary>
    internal bool Endless => _count == 1 && _gapMax <= 0f;

    /// <summary>
    /// One look. <paramref name="startOn"/>: start music is on, or about to be. <paramref name="free"/>: the source
    /// can take a piece (nothing to be heard on it, the clip loaded). <paramref name="playing"/>: the game wants
    /// music now. <paramref name="at"/> and <paramref name="length"/>: where the piece is, in seconds.
    /// </summary>
    internal Act Look(float now, bool startOn, bool free, bool playing, float at, float length)
    {
        if (!_piece) return !startOn && free && playing && now >= _until ? Begin() : Act.None;

        if (startOn && playing) return End(now, 0f);
        if (playing)
        {
            // More than a tick back: a source let on again may report a moment earlier.
            bool jumped = at < _seen - 1f, end = length - _seen < CameRound;
            _seen = at;
            _still = -1f;
            if (jumped && !end)
            {
                // The game began its music again (a new hand in Liar's Texas). The next piece, rather than the same
                // first minute with every hand.
                Index = (Index + 1) % _count;
                Soft = true;
                return Begin();
            }
            if (jumped && !Endless) return Next(now);
            if (_lastLap || Endless || length - at > LastLapAt) return Act.None;
            _lastLap = true;
            return Act.LastLap;
        }
        if (!Over(at, length)) return Act.None;
        if (at > 0f && at < length - Edge)
        {
            if (_still < 0f) _still = now;
            if (now - _still < Unsure) return Act.None;
        }
        return Next(now);
    }

    /// <summary>
    /// A piece that does not play: over, or paused by the game? Before its last lap it loops, so only the game can
    /// have stopped it, and in the last lap a pause leaves it standing somewhere inside.
    /// </summary>
    internal bool Over(float at, float length) => _piece && _lastLap && (at <= 0f || at >= length - Near);

    private Act Next(float now)
    {
        Index = (Index + 1) % _count;
        float gap = _gapMin + (_gapMax - _gapMin) * (float)_random();
        return gap > 0f ? End(now, gap) : Begin();
    }

    private Act Begin()
    {
        _piece = true;
        _lastLap = false;
        _seen = 0f;
        _still = -1f;
        return Act.Piece;
    }

    private Act End(float now, float gap)
    {
        _piece = _lastLap = false;
        Gap = gap;
        _until = now + gap;
        return Act.Quiet;
    }

    /// <summary>To be called once a piece is on the source, after its fade was picked by <see cref="Soft"/>.</summary>
    internal void Begun() => Soft = false;

    /// <summary>
    /// The game has just begun its start music, or did <paramref name="held"/> seconds ago and it is held back.
    /// The map's own begins with the picture of the room: at once when the room is in view, and when the loading
    /// picture gives way if it is still up. If the bar comes into view instead (a late room, or none), the room
    /// takes longer than <see cref="HoldLimit"/>, or no picture hides the wait (the opening shot is off), the game's
    /// own plays: start music that begins in the middle of the first turn belongs to nothing on the screen.
    /// </summary>
    /// <param name="ready">The map is up and its start music is loaded.</param>
    /// <param name="coming">The map is up, or this copy still means to show it.</param>
    /// <param name="covered">The loading picture hides the table.</param>
    internal static StartCall Start(bool ready, bool coming, bool covered, float held)
    {
        if (covered && coming && held < HoldLimit) return StartCall.Wait;
        return ready ? StartCall.Map : StartCall.Game;
    }
}
