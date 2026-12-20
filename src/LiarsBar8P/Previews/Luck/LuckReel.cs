using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// One of the slot machine's three reels, drawn by FULLY LOADED as a drum seen from the front: its
/// eight symbols where the game's rules put them on the strip, rising and shrinking over the drum's
/// curve, with the developers' timings for its spin, its brake and its settle (<see cref="LuckMachine"/>
/// reads those from the machine's tuning as their code sets it).
///
/// The strip is in degrees round the drum, as the developers' reel is: a stop's angle comes from
/// their rules (a symbol's stop is its middle, a blank stop is the narrow gap after it), and the reel
/// at angle A shows on the middle line whatever lies at A. Turning forward brings the strip down past
/// the line, as a real reel does. Nothing here knows the game: the machine hands it the symbols and
/// their angles, and the stop to end on.
/// </summary>
internal sealed class LuckReel
{
    /// <summary>The drum's radius, in the mod canvas's units: a symbol's height on the middle line follows from it.</summary>
    internal const float Radius = 150f;

    /// <summary>A symbol's size on the middle line.</summary>
    internal const float Icon = 84f;

    /// <summary>Beyond this far round the drum a symbol is out of the window.</summary>
    private const float Visible = 76f;

    // The developers' tuning for the machine's reels (their machine's defaults, as its code sets them).
    internal const float WindBack = 9f;            // degrees a reel turns back before it launches
    internal const float WindBackSeconds = 0.14f;
    internal const float LaunchStagger = 0.04f;    // seconds between the reels' launches, left to right
    internal const float BrakeSeconds = 0.8f;      // a reel's brake, from spinning to its stop
    internal const float SettleKick = 5f;          // degrees past the stop it kicks ...
    internal const float SettleSeconds = 0.2f;     // ... and the time it takes to settle back
    internal const float SpeedStep = 0.04f;        // each reel to the right spins this much faster

    /// <summary>How fast a reel takes up its speed once launched (degrees a second, each second).</summary>
    private const float Pickup = 6000f;

    private enum Mode { Rest, Wait, Wind, Spin, Brake, Settle }

    private readonly int _index;
    private readonly Image[] _icons;
    private readonly float[] _centres;
    private readonly Color[] _tints;

    private Mode _mode = Mode.Rest;
    private float _angle, _speed;
    private float _modeAt, _from, _v0, _end, _to;
    private float _launchAt, _brakeAt, _stopAngle;
    private bool _brakeSet;

    /// <summary>
    /// <paramref name="centres"/>: each symbol's place on the strip, in degrees (the angle of its own
    /// stop); <paramref name="sprites"/>: the picture of each, in the same order.
    /// </summary>
    internal LuckReel(int index, RectTransform window, Sprite[] sprites, float[] centres, float restAngle)
    {
        _index = index;
        _centres = centres;
        _icons = new Image[centres.Length];
        _tints = new Color[centres.Length];
        for (int k = 0; k < centres.Length; k++)
        {
            var part = PreviewUi.Part("symbol" + k, window);
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0.5f, 0.5f);
            var image = part.gameObject.AddComponent<Image>();
            image.sprite = sprites[k];
            image.raycastTarget = false;
            image.preserveAspect = false;
            _icons[k] = image;
        }
        _angle = restAngle;
        Draw();
    }

    /// <summary>The reel's angle now, in degrees (any number of turns).</summary>
    internal float Angle => _angle;

    /// <summary>At rest on its stop, its settle over.</summary>
    internal bool Resting => _mode == Mode.Rest;

    /// <summary>Spinning, or waiting or winding back to spin: not yet braking.</summary>
    internal bool Spinning => _mode is Mode.Wait or Mode.Wind or Mode.Spin;

    internal string Describe() => _mode switch
    {
        Mode.Rest => "rest",
        Mode.Wait or Mode.Wind => "launching",
        Mode.Spin => $"spin {_speed:0}",
        Mode.Brake => "brake",
        _ => "settle",
    };

    /// <summary>From rest: wait until <paramref name="at"/>, turn back a little, then spin.</summary>
    internal void Launch(float at)
    {
        _launchAt = at;
        _brakeSet = false;
        _mode = Mode.Wait;
    }

    /// <summary>Brake at <paramref name="at"/>, to end on the stop whose angle is <paramref name="stopAngle"/>.</summary>
    internal void BrakeAt(float at, float stopAngle)
    {
        _brakeAt = at;
        _stopAngle = stopAngle;
        _brakeSet = true;
    }

    /// <summary>
    /// A frame of motion at <paramref name="now"/>, with the machine's spin speed at the moment.
    /// True on the frame the reel comes to its stop (the end of its brake), for its sound.
    /// </summary>
    internal bool Step(float now, float dt, float spinSpeed)
    {
        bool landed = false;
        switch (_mode)
        {
            case Mode.Wait:
                if (now >= _launchAt) Begin(Mode.Wind, now);
                break;

            case Mode.Wind:
            {
                float t = Mathf.Clamp01((now - _modeAt) / WindBackSeconds);
                _angle = _from - WindBack * Smooth(t);
                if (t >= 1f) { Begin(Mode.Spin, now); _speed = 0f; }
                break;
            }

            case Mode.Spin:
                _speed = Mathf.MoveTowards(_speed, spinSpeed * (1f + SpeedStep * _index), Pickup * dt);
                _angle += _speed * dt;
                if (_brakeSet && now >= _brakeAt) StartBrake(now);
                break;

            case Mode.Brake:
            {
                // A cubic from the angle and speed the brake began at to the stop plus the kick, arriving
                // still: it never turns back on the way, as the distance is always at least a third of
                // what the reel would cover at its speed in the time (see StartBrake).
                float s = Mathf.Clamp01((now - _modeAt) / BrakeSeconds);
                float vt = _v0 * BrakeSeconds, d = _end - _from;
                _angle = _from + vt * s + (3f * d - 2f * vt) * s * s + (vt - 2f * d) * s * s * s;
                if (s >= 1f)
                {
                    _angle = _end;
                    Begin(Mode.Settle, now);
                    landed = true;
                }
                break;
            }

            case Mode.Settle:
            {
                float s = Mathf.Clamp01((now - _modeAt) / SettleSeconds);
                _angle = _end - SettleKick * Smooth(s);
                if (s >= 1f)
                {
                    _angle = Mathf.Repeat(_to, 360f);
                    _speed = 0f;
                    _mode = Mode.Rest;
                }
                break;
            }
        }
        return landed;
    }

    private void Begin(Mode mode, float now)
    {
        _mode = mode;
        _modeAt = now;
        _from = _angle;
    }

    private void StartBrake(float now)
    {
        _v0 = Mathf.Max(_speed, 1f);
        float least = _v0 * BrakeSeconds * 0.42f;
        // The first turn of the stop's angle that leaves the reel room to slow down naturally.
        float turns = Mathf.Ceil((_angle + least - SettleKick - _stopAngle) / 360f);
        _to = _stopAngle + 360f * turns;
        _end = _to + SettleKick;
        Begin(Mode.Brake, now);
    }

    /// <summary>The symbols where the drum's angle puts them: up and down the window, smaller and darker towards its edges.</summary>
    internal void Draw()
    {
        for (int k = 0; k < _icons.Length; k++)
        {
            var image = _icons[k];
            if (image == null) continue;
            float delta = Mathf.DeltaAngle(_angle, _centres[k]);
            bool show = Mathf.Abs(delta) < Visible;
            if (image.enabled != show) image.enabled = show;
            if (!show) continue;

            float rad = delta * Mathf.Deg2Rad, cos = Mathf.Cos(rad);
            var box = image.rectTransform;
            box.anchoredPosition = new Vector2(0f, Radius * Mathf.Sin(rad));
            box.sizeDelta = new Vector2(Icon, Mathf.Max(1f, Icon * cos));
            float light = 0.38f + 0.62f * cos;
            var tint = new Color(light, light, light, 1f);
            if (tint != _tints[k]) { image.color = tint; _tints[k] = tint; }
        }
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
