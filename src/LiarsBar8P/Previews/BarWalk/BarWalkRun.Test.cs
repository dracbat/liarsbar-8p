using System;
using System.Globalization;
using Town;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The test driver's side (<c>preview do ...</c>, <c>preview state</c>). Only what a player could do in
/// the walk (pick, flip a switch, hold a direction, move the view, leave) or reading it. A kit's copy
/// is never focused, so the game's own keyboard reading never moves it: <c>walk</c> holds a direction
/// in its place, as a held key would.
/// </summary>
internal sealed partial class BarWalkRun
{
    private const float LongestWalk = 10f;

    internal string State()
    {
        string where = _phase == Phase.Walking && _bodyT != null
            ? $"; at {Xz(_state.Position.x, _state.Position.z)} y {_state.Position.y:0.00}, {(_state.Grounded ? "grounded" : "in the air")}, " +
              $"speed {_state.Speed:0.00} m/s, {(_state.Mode == TownMoveMode.Walk ? "walking" : "turning on the spot")}, facing {_state.FacingYaw:0}, " +
              $"view {_viewYaw:0}/{_pitch:0}, area {Area()}; {_tick} tick(s), pushed back inside {_clamped} time(s), {_restarts} restart(s), " +
              $"{_cards} name card(s), {Time.frameCount - _arrivedFrame} frame(s) since arriving; " +
              $"step {(_stepWas > 0f ? _stepWas.ToString("0.0", CultureInfo.InvariantCulture) : "Unity's")}; {_held}"
            : "";
        return $"{PhaseWords()}; christmas {OnOff(_christmas)} ({_christmasParts.Count} part(s)), halloween {OnOff(_halloween)} " +
               $"({_halloweenParts.Count}); hold: {BarWalkSession.Describe()}; settings: {_settingsFrom}{where}" +
               (Time.unscaledTime < _drivenUntil ? $"; driven {_drivenMove.x:0},{_drivenMove.y:0} for {_drivenUntil - Time.unscaledTime:0.0} s more" : "");
    }

    private string Area()
    {
        if (_bar == null) return "-";
        for (int i = 0; i < _bar.Areas.Length; i++)
            if (_bar.Areas[i].Holds(_state.Position.x, _state.Position.z)) return (i + 1).ToString(CultureInfo.InvariantCulture);
        return "none";
    }

    /// <summary>
    /// "bar 1-4|NAME", "christmas|halloween [on|off]", "walk forward|back|left|right SECONDS", "walk stop",
    /// "turn DEGREES", "look YAW [PITCH]", "where", "card", "leave".
    /// </summary>
    internal string Drive(string line)
    {
        string[] words = (line ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return null;
        string rest = words.Length > 1 ? words[1] : "";

        switch (words[0])
        {
            case "bar":
            {
                if (_phase != Phase.Picking) return $"not on the picking screen ({PhaseWords()})";
                int index = -1;
                if (int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) index = n - 1;
                else
                    for (int i = 0; i < BarWalkBar.All.Length; i++)
                        if (BarWalkBar.All[i].Id == rest) index = i;
                if (index < 0 || index >= BarWalkBar.All.Length) return "bar 1-4, or underground, arcade, fengdu, tocka";
                Pick(index, "the test driver");
                return $"{PhaseWords()}";
            }
            case "christmas":
            case "halloween":
            {
                bool christmas = words[0] == "christmas";
                bool now = christmas ? _christmas : _halloween;
                bool want = rest == "on" ? true : rest == "off" ? false : !now;
                if (want != now) Toggle(christmas, "the test driver");
                return $"{words[0]} {OnOff(want)}" + (_phase == Phase.Walking ? $" ({(christmas ? _christmasParts : _halloweenParts).Count} part(s) in the bar)" : "");
            }
            case "walk":
            {
                if (_phase != Phase.Walking) return $"not walking ({PhaseWords()})";
                if (rest == "stop") { _drivenUntil = -1f; return "stopped"; }
                Vector2 move = rest switch
                {
                    "forward" => new Vector2(0f, 1f),
                    "back" => new Vector2(0f, -1f),
                    "left" => new Vector2(-1f, 0f),
                    "right" => new Vector2(1f, 0f),
                    _ => Vector2.zero,
                };
                if (move == Vector2.zero) return "walk forward|back|left|right SECONDS, or walk stop";
                float seconds = 1f;
                if (words.Length > 2) float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
                seconds = Mathf.Clamp(seconds, 0.1f, LongestWalk);
                _drivenMove = move;
                _drivenUntil = Time.unscaledTime + seconds;
                return $"walking {rest} for {seconds:0.0} s from {Xz(_state.Position.x, _state.Position.z)}, view {_viewYaw:0}";
            }
            case "turn":
            {
                if (_phase != Phase.Walking) return $"not walking ({PhaseWords()})";
                if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float degrees)) return "turn DEGREES";
                _viewYaw = Mathf.Repeat(_viewYaw + degrees, 360f);
                return $"view {_viewYaw:0}/{_pitch:0}";
            }
            case "look":
            {
                if (_phase != Phase.Walking) return $"not walking ({PhaseWords()})";
                if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw)) return "look YAW [PITCH]";
                float pitch = _pitch;
                if (words.Length > 2) float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out pitch);
                _viewYaw = Mathf.Repeat(yaw, 360f);
                _pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
                return $"view {_viewYaw:0}/{_pitch:0}";
            }
            case "where":
                return State();
            case "card":
                if (_phase != Phase.Walking) return $"not walking ({PhaseWords()})";
                ShowCard();
                return $"name card {_cards}";
            case "leave":
                _window.Leave();
                return "asked to leave";
        }
        return null;
    }
}
