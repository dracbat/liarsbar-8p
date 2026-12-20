using System;
using System.Globalization;
using Town;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The darts for the test driver (<c>preview state</c>, <c>preview do ...</c>). A copy the test kit
/// runs never has the focus, and the developers' darts read no input without it, so the driver
/// throws for the player: each throw goes through the same place their own does (their throw, with
/// the preview's patch on it), at a point, or at the crosshair with a release power their own power
/// rules turn into a miss and a word on their meter. Nothing here does more than a player could at
/// the line: throw, or read the board.
///
///   throw              a dart at the crosshair, released at the right power
///   throw X Y          a dart at (X, Y) metres from the bull as the player sees the board (x right, y up)
///   aim N AREA         a dart at the middle of an area: N a number 1-20, AREA single|inner|outer|treble|double;
///                      or "aim bull" / "aim 25" / "aim off"
///   release P          a dart at the crosshair released at power P (0-1): their miss and their meter's word
///   auto on|off        a bot that throws round after round by itself
///   check              their scoring asked across the whole board against the board as drawn
///   round              a new round now, as at the end of one
/// </summary>
internal sealed partial class DartsStage
{
    private Bot _bot;

    /// <summary>One line for the driver's <c>preview state</c>: no names, nothing typed.</summary>
    internal string State()
    {
        if (!Up) return "not open";
        var aim = ToView(_darts.shownAim);
        return $"round {_round}: {_darts.localThrown} of {_darts.dartsPerGame} dart(s) thrown, {InFlight()} in the air, " +
               $"{_roundPoints} point(s); best {_best}; {_thrownAll} dart(s), {_bulls} bull(s) this time; " +
               $"crosshair at ({aim.X:0.000}, {aim.Y:0.000}) m, power {_darts.power:0.00}{(_darts.charging ? " charging" : "")}; " +
               $"view settled {TownCamera.DartsViewSettled}; screen: {_screenKind}; scoring check: {_check}; " +
               $"drawing: {_drawing.Describe()}; pointer held {_window.LockCursor}; focus {Application.isFocused}; bot {(_bot != null ? "on" : "off")}";
    }

    /// <summary>The driver's <c>preview do ...</c> while the darts are open, or null for a line they do not know.</summary>
    internal string Drive(string line)
    {
        if (!Up) return "the darts are not open";
        string[] words = (line ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return null;

        switch (words[0])
        {
            case "throw":
                if (words.Length >= 3 && Number(words[1], out float x) && Number(words[2], out float y))
                    return Throw(ToBoard(x, y), null, $"({x:0.000}, {y:0.000}) m");
                return Throw(_darts.shownAim, null, "the crosshair");

            case "release":
                if (words.Length < 2 || !Number(words[1], out float power)) return "release P: a power from 0 to 1";
                return Throw(_darts.shownAim, Mathf.Clamp01(power), "the crosshair");

            case "aim":
                return Aim(words);

            case "auto":
                bool on = words.Length < 2 || words[1] != "off";
                _bot = on ? new Bot(this) : null;
                return on ? "the bot throws round after round" : "the bot stopped";

            case "check":
                _check = Check(full: true).Said;
                Plugin.Log.LogInfo($"[preview] darts: scoring check across the board: {_check}");
                return _check;

            case "round":
                NewRound("asked by the test driver");
                return $"round {_round} begins";
        }
        return null;
    }

    private string Aim(string[] words)
    {
        if (words.Length < 2) return "aim N single|inner|outer|treble|double, or aim bull|25|off";
        DartsBoard.Area area;
        int number = 20;
        switch (words[1])
        {
            case "bull": case "50": area = DartsBoard.Area.Bull; break;
            case "25": case "outerbull": area = DartsBoard.Area.OuterBull; break;
            case "off": area = DartsBoard.Area.Miss; break;
            default:
                if (!int.TryParse(words[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out number) || DartsBoard.SectorOf(number) < 0)
                    return "aim N: N is a number on the board, 1-20";
                string ring = words.Length >= 3 ? words[2] : "single";
                area = ring switch
                {
                    "single" or "inner" => DartsBoard.Area.InnerSingle,
                    "outer" => DartsBoard.Area.OuterSingle,
                    "treble" or "triple" => DartsBoard.Area.Treble,
                    "double" => DartsBoard.Area.Double,
                    _ => DartsBoard.Area.Miss,
                };
                if (area == DartsBoard.Area.Miss) return "aim N AREA: AREA is single, inner, outer, treble or double";
                break;
        }
        var (x, y) = DartsBoard.Centre(area, number);
        int expected = DartsBoard.Score(x, y, out _, out _);
        return Throw(ToBoard(x, y), null, $"{DartsBoard.Say(area, number)}, which should score {expected}");
    }

    /// <summary>
    /// A dart thrown as the player would throw it: through their throw (and the preview's patch on
    /// it), when their code would let one go. With a power, their own rules give the miss for it, and
    /// their meter the word, as their release does.
    /// </summary>
    private string Throw(Vector2 aim, float? power, string what)
    {
        if (_darts.localThrown >= _darts.dartsPerGame) return "no darts left this round: the next round begins after the last one lands";
        if (InFlight() > 0) return "a dart is still in the air";

        var point = aim;
        string meter = "";
        if (power is float p)
        {
            var miss = _darts.PowerMiss(p, out float off);
            if (_darts.EnsureGauge())
            {
                _darts.RightGap(out float low, out float high);
                var gauge = _darts.gauge;
                if (gauge != null)
                {
                    gauge.SetRightGap(low, high);
                    gauge.Layout();
                }
            }
            _darts.power = p;
            _darts.offGap = off;
            _darts.charging = false;
            _darts.releasedAt = Time.unscaledTime;
            point = _darts.Clamp(aim + miss);
            meter = $", released at power {p:0.00} ({off:0.000} off the right power; missed by ({miss.x:0.000}, {miss.y:0.000}) m)";
        }

        Seat(true);
        try { _darts.Throw(_thrower, point); }
        finally { Seat(false); }
        var (x, y) = ToView(point);
        return $"thrown at {what}{meter}: it lands at ({x:0.000}, {y:0.000}) m";
    }

    private static bool Number(string word, out float value) =>
        float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    /// <summary>The test bot: a dart about every second while a round has darts left, mostly at the treble 20 and the bull, released near the right power.</summary>
    private sealed class Bot
    {
        private const float Every = 1.1f;
        private readonly DartsStage _stage;
        private readonly System.Random _dice = new();
        private float _next;

        internal Bot(DartsStage stage)
        {
            _stage = stage;
            _next = Time.unscaledTime + 0.3f;
        }

        internal void Step()
        {
            var darts = _stage._darts;
            if (darts == null || Time.unscaledTime < _next) return;
            if (darts.localThrown >= darts.dartsPerGame || _stage.InFlight() > 0) return;
            _next = Time.unscaledTime + Every;

            double roll = _dice.NextDouble();
            var (x, y) = roll < 0.6 ? DartsBoard.Centre(DartsBoard.Area.Treble, 20)
                       : roll < 0.8 ? (0.0, 0.0)
                       : (0.25 * (_dice.NextDouble() * 2.0 - 1.0), 0.25 * (_dice.NextDouble() * 2.0 - 1.0));
            float power = Mathf.Clamp01((float)(0.7 + 0.08 * (_dice.NextDouble() + _dice.NextDouble() - 1.0)));
            string said = _stage.Throw(_stage.ToBoard(x, y), power, "the bot's mark");
            Plugin.Log.LogInfo($"[preview] darts: the test bot: {said}");
        }
    }
}
