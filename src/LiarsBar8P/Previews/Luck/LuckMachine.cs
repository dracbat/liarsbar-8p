using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using Town.Slots;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The slot machine preview at work: a pull of the lever, the reels, the line, and double or nothing,
/// played by the developers' own rules and shown on their own sign, paytable and countdown, with no
/// money of any kind (<see cref="LuckPreview"/>).
///
/// <b>The developers' rules, run by their code.</b> A pull is their roll: each reel's stop drawn from
/// its weighted stops, decided as the lever reaches its catch, as their machine decides it as the pull
/// is made. The line under the middle line, what it pays and whether the last reel teases are theirs
/// to say. Double or nothing is their trigger pull: three of six chambers loaded, at most four doubles,
/// ten seconds to choose (after which the win is kept). Their timings shape the lever (its pull, its
/// ratchet, the spring that throws it back), the reels (their spin, faster while the lever is held, the
/// brakes left to right, the tease, the settle) and the revolver's turn, from their machine's own
/// tuning. The time is the frame clock: their machine's network clock stands still offline.
///
/// <b>Nothing at stake.</b> A line's multiple is all a pull ever shows: no balance, no bet, no payout,
/// and nothing is kept between pulls but the count of them. Nothing of their machine that knows coins,
/// accounts, servers or the network is made or called: not the machine itself, not its screen, not
/// its sign's own words.
///
/// <b>Each part fails alone.</b> The rules are the preview, and a failure there closes it. The sign,
/// the paytable, the countdown and the sounds are each made in a try of their own, and one that fails
/// or stops working is left out, said once in the log, while the rest plays on.
/// </summary>
internal sealed class LuckMachine
{
    // ------------------------------------------------------------------ the developers' tuning (their machine's defaults)

    private const float SpinSpeed = 620f;          // degrees a second at the pull ...
    private const float SpinSpeedHeld = 1150f;     // ... and once the lever has been held this long:
    private const float SpinUpSeconds = 2.5f;
    private const float MaxHoldSeconds = 5f;       // the longest the lever holds the reels spinning
    private const float DecideSeconds = 10f;       // to choose KEEP or DOUBLE?, afresh after each double
    private const float FirstBrake = 0.45f;        // from letting go to the first reel braking ...
    private const float BrakeStagger = 0.55f;      // ... and between the reels
    private const float TeaseSeconds = 1.4f;       // the last reel's longer spin when the first two promise much
    private const float PullSeconds = 0.55f;       // the pull, from rest to the catch, about
    private const float PullStartSpeed = 0.55f;    // the lever's speed at the top, while the spring still resists
    private const float CatchOvershoot = 3.5f / 52f;   // past the catch it slams, as a share of its travel
    private const float CatchSettleSeconds = 0.14f;
    private const float SpringStiffness = 260f;    // the spring that throws it back up
    private const float SpringDamping = 13f;
    private const int RatchetTicks = 6;            // notches heard on the way down (the last is the catch)
    private const float GambleSeconds = 3.2f;      // the revolver's turn, from the choice to the result
    private const float GambleReveal = 1f;         // the hammer falls this long before the turn is over
    private const int MostDoubles = 4;
    private const float LandPause = 0.05f;

    /// <summary>The stops their machine rests on as it is built: the first line a player sees on it.</summary>
    private static readonly int[] RestStops = { 4, 14, 6 };

    // ------------------------------------------------------------------ the preview's own pacing

    /// <summary>A result stays on the sign and the line under the machine this long, the reels free to pull again.</summary>
    private const float ResultSeconds = 2.6f;

    /// <summary>How fast the reels take up the faster speed of a held lever (degrees a second, each second).</summary>
    private const float SpinAccel = 900f;

    private const float CylinderTurns = 4f;
    private const float FadeSeconds = 0.3f;

    /// <summary>The game's symbols by number, for the log and the test driver (their blank is the last).</summary>
    private static readonly string[] SymbolNames = { "joker", "devil", "gun", "dice", "king", "queen", "ace", "bullet", "blank" };

    private enum Phase { Idle, Spinning, Deciding, Gambling }
    private enum After { None, NoLine, Kept, Bang }

    // ------------------------------------------------------------------ parts

    private readonly PreviewWindow _window;
    private LuckArt _art;
    private LuckCabinet _cabinet;
    private LuckSign _sign;
    private LuckTable _table;
    private LuckSound _sound;
    private readonly LuckReel[] _reels = new LuckReel[3];

    /// <summary>Each reel's stops: the angle of each of its 16 stops on the drum, from the rules.</summary>
    private readonly float[][] _stopAngles = new float[3][];
    private readonly List<(int Symbol, float Angle)>[] _strips = new List<(int Symbol, float Angle)>[3];
    private int _best;

    private string _signWhy, _tableWhy, _countWhy, _soundWhy;
    private readonly System.Random _random = new();

    // ------------------------------------------------------------------ the play

    private Phase _phase = Phase.Idle;
    private After _after;
    private float _afterUntil;
    private int _afterWin;

    private int _packed;
    private readonly int[] _stops = new int[3];
    private bool _tease;
    private float _releasedAt = -1f, _doneAt, _spinSpeed = SpinSpeed;
    private int _landed;
    private Il2CppStructArray<SlotSymbol> _line;
    private string _lineName;
    private int _lineMultiple, _row = -1;
    private int _win, _doubles;
    private float _decideBy;

    private float _gambleAt, _cylinderTo, _fadeFrom = -1f;
    private bool _bang, _revealed;
    private int _chamberTicks;
    private readonly bool[] _loaded = new bool[6];

    // The lever: 0 up at rest, 1 down in its catch.
    private float _lever, _leverVelocity, _catchAt, _letGoFrom;
    private bool _pulling, _caught, _armed;
    private int _notch;

    // Input this frame.
    private bool _held, _keep, _double, _tableHeld, _mouseGrab, _noTrigger;
    private bool _clickKeep, _clickDouble;

    // The test driver: only what the player could do (IPreview.Drive).
    private bool _driveHold, _driveTable, _driveKeep, _driveDouble, _drivePull;
    private float _drivePullSeconds;
    private bool _auto, _autoHolding;
    private float _autoNext, _autoHoldFor, _autoDecideAt = -1f;

    private int _pulls, _jackpots, _kept, _bangs;
    private int _wordsIn = -1, _screenW = -1, _screenH = -1;
    private string _said;

    private LuckMachine(PreviewWindow window) { _window = window; }

    // ------------------------------------------------------------------ open and close

    /// <summary>The machine, built in the window. Throws if the rules or the cabinet cannot be had (the hub then closes it).</summary>
    internal static LuckMachine Open(PreviewWindow window)
    {
        var machine = new LuckMachine(window);
        try
        {
            machine.Build();
            return machine;
        }
        catch
        {
            machine.Close();
            throw;
        }
    }

    private void Build()
    {
        ReadRules();

        _art = LuckArt.Make();
        _cabinet = LuckCabinet.Build(_window, _art, () => _clickKeep = true, () => _clickDouble = true);

        // Each reel's symbols where the rules put them round the drum, at rest on the stops their machine is built on.
        for (int i = 0; i < 3; i++)
        {
            var strip = _strips[i];
            var sprites = new Sprite[strip.Count];
            var centres = new float[strip.Count];
            for (int k = 0; k < strip.Count; k++)
            {
                sprites[k] = _art.Icons[strip[k].Symbol];
                centres[k] = strip[k].Angle;
            }
            _stops[i] = RestStops[i] % SlotsStops;
            _reels[i] = new LuckReel(i, _cabinet.ReelBoxes[i], sprites, centres, _stopAngles[i][_stops[i]]);
        }
        _cabinet.ShadeReels();

        // The developers' sign, paytable, countdown and lever sounds: each alone.
        try { _sign = LuckSign.Make(_window, out _signWhy); }
        catch (Exception e) { _sign = null; _signWhy = $"{e.GetType().Name}: {e.Message}"; }
        if (_sign != null) _cabinet.Sign.texture = _sign.Picture;
        else
        {
            _cabinet.Sign.enabled = false;
            _cabinet.NoSign.gameObject.SetActive(true);
        }

        try
        {
            var room = _window.ContentPixels;
            float scale = PreviewUi.Scale;
            float middle = room.height > 1f ? room.center.y / scale : 511f;
            _table = LuckTable.Make(_window, _art, ModCanvas.TextFace, FindFont(TableFontName),
                                    middle + LuckCabinet.CountdownTop, out _tableWhy, out _countWhy);
        }
        catch (Exception e)
        {
            _table = null;
            _tableWhy = _countWhy = $"{e.GetType().Name}: {e.Message}";
        }

        try
        {
            var host = PreviewUi.Part("sound", _cabinet.Root).gameObject;
            _sound = LuckSound.Make(host, out _soundWhy);
        }
        catch (Exception e) { _sound = null; _soundWhy = $"{e.GetType().Name}: {e.Message}"; }
        if (_sound != null) _window.HushMenuMusic();

        _window.SetHint(_table != null && _table.HasTable ? LuckWords.Hint : LuckWords.HintNoTable);
        LuckPrefsWatch.Start();
        SayWords();
        Draw(Time.unscaledTime);

        Plugin.Log.LogInfo($"[preview] luck: open: the sign {Part(_sign != null, _signWhy)}, the paytable {Part(_table?.HasTable == true, _tableWhy)}, " +
                           $"the countdown {Part(_table?.HasCount == true, _countWhy)}, the lever's sounds {Part(_sound != null, _soundWhy)}; " +
                           $"reels of {_strips[0].Count}/{_strips[1].Count}/{_strips[2].Count} symbols, the best line pays x{_best}");
    }

    private static string Part(bool on, string why) => on ? "on" : $"off ({why ?? "not made"})";

    /// <summary>The number of stops on a reel, symbols and blanks: the rules' reels are read stop by stop up to here.</summary>
    private const int SlotsStops = 16;

    /// <summary>
    /// The game's rules as the reels need them: each reel's stops and their angles on the drum, and
    /// the best a line can pay (for the sign's jackpot). All from their code, which knows nothing of
    /// coins or the network; a rule that cannot be read is a preview that cannot open.
    /// </summary>
    private void ReadRules()
    {
        for (int i = 0; i < 3; i++)
        {
            var angles = new float[SlotsStops];
            var strip = new List<(int Symbol, float Angle)>();
            for (int stop = 0; stop < SlotsStops; stop++)
            {
                angles[stop] = SlotsRules.StopAngle(stop);
                // A blank stop is the gap after a symbol: nothing to draw there.
                int symbol = (int)SlotsRules.SymbolAt(i, stop);
                if (symbol >= 0 && symbol < LuckArt.SymbolCount) strip.Add((symbol, angles[stop]));
            }
            if (strip.Count == 0) throw new InvalidOperationException($"the rules put no symbol on reel {i + 1}");
            _stopAngles[i] = angles;
            _strips[i] = strip;
        }

        // The best line of all: every line of three (the blank too), as the rules pay it.
        var line = new Il2CppStructArray<SlotSymbol>(3);
        int n = LuckArt.SymbolCount + 1;
        for (int a = 0; a < n; a++)
            for (int b = 0; b < n; b++)
                for (int c = 0; c < n; c++)
                {
                    line[0] = (SlotSymbol)a;
                    line[1] = (SlotSymbol)b;
                    line[2] = (SlotSymbol)c;
                    _best = Math.Max(_best, SlotsRules.Pays(line, out _));
                }
        if (_best <= 0) throw new InvalidOperationException("the rules pay nothing for any line");
    }

    private const string TableFontName = "Agenda One Extra Bold SDF 1";

    /// <summary>The paytable's own face (the poker table's), if the game has it loaded now; else the mod's face stands in.</summary>
    private static TMP_FontAsset FindFont(string name)
    {
        try
        {
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<TMP_FontAsset>()))
            {
                var font = found != null ? found.TryCast<TMP_FontAsset>() : null;
                if (font != null && font.name == name) return font;
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] luck: could not look for the paytable's face: {e.Message}"); }
        return null;
    }

    /// <summary>Undone what the window does not undo itself (<see cref="IPreview.Close"/>). Never throws.</summary>
    internal void Close()
    {
        int writes = 0;
        try { writes = LuckPrefsWatch.Stop(); } catch { }
        try
        {
            Plugin.Log.LogInfo($"[preview] luck: closed after {_pulls} pull(s): {_jackpots} jackpot(s), {_kept} kept, {_bangs} bang(s)" +
                               (LuckPrefsWatch.On ? $"; the game's own settings written {writes} time(s) while open" : ""));
        }
        catch { }
        try { _art?.Destroy(); } catch { }
        _art = null;
        _sign = null;
        _table = null;
        _sound = null;
        _cabinet = null;
        _line = null;
    }

    // ------------------------------------------------------------------ every frame

    internal void Frame()
    {
        if (_cabinet == null || _cabinet.Root == null)
        {
            _window.Leave();   // its window went with a scene change: nothing left to play
            return;
        }

        float now = Time.unscaledTime;
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);

        ReadInput(now);
        StepLever(now, dt);
        StepPlay(now, dt);
        for (int i = 0; i < 3; i++)
        {
            if (_reels[i].Step(now, dt, _spinSpeed))
            {
                _landed++;
                _sound?.ReelStop(i);
            }
            _reels[i].Draw();
        }
        StepGamble(now);
        Draw(now);

        _clickKeep = _clickDouble = false;
        _driveKeep = _driveDouble = false;
    }

    internal void Late()
    {
        if (_cabinet == null) return;
        if (Screen.width == _screenW && Screen.height == _screenH && _wordsIn == Words.Generation) return;
        if (_wordsIn != Words.Generation) SayWords();
        _screenW = Screen.width;
        _screenH = Screen.height;
        _cabinet.Fit();
        FitSign();
    }

    // ------------------------------------------------------------------ input

    private void ReadInput(float now)
    {
        // The words name A (pull), X (keep) and Y (double), meaning a pad's, but in every language they
        // read as keys too (the Turkish line says "the A key"): the keyboard's A, X and Y do the same.
        bool keys = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.A) ||
                    PreviewPad.Held(KeyCode.JoystickButton0) || PadTrigger();

        // The mouse pulls only from a press on the reels or the lever, never from one on a button.
        if (Input.GetMouseButtonDown(0) && _cabinet.Grabs(Input.mousePosition)) _mouseGrab = true;
        if (!Input.GetMouseButton(0)) _mouseGrab = false;

        AutoPlay(now);
        bool held = keys || _mouseGrab || _driveHold || DrivePulling(now) || _autoHolding;
        // A pull takes a fresh press: the key that opened the window, held on, pulls nothing, nor does
        // a hold that outlasted the reels.
        if (!held) _armed = true;
        _held = held;

        _keep = _clickKeep || _driveKeep || Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1) ||
                Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.X) || PreviewPad.Down(KeyCode.JoystickButton2);
        _double = _clickDouble || _driveDouble || Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2) ||
                  Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Y) || PreviewPad.Down(KeyCode.JoystickButton3);
        _tableHeld = _driveTable || Input.GetKey(KeyCode.Tab) || PreviewPad.Held(KeyCode.JoystickButton4);
    }

    /// <summary>A pad's right trigger, which pulls the lever on the developers' machine. Read through the Input System; off for good if that fails.</summary>
    private bool PadTrigger()
    {
        if (_noTrigger) return false;
        try
        {
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return pad != null && pad.rightTrigger != null && pad.rightTrigger.isPressed;
        }
        catch
        {
            _noTrigger = true;
            return false;
        }
    }

    // ------------------------------------------------------------------ the lever

    private void StepLever(float now, float dt)
    {
        // A fresh hold pulls, and only with the machine idle and the lever back up.
        if (!_pulling && _held && _armed && _phase == Phase.Idle && _lever <= 0f && Mathf.Abs(_leverVelocity) < 0.01f)
        {
            _pulling = true;
            _armed = false;
            _caught = false;
            _notch = 0;
        }

        if (_pulling && _held)
        {
            if (!_caught)
            {
                // The spring resists at the top, then the lever gives way into the catch.
                float rate = (PullStartSpeed + (2.2f - PullStartSpeed) * _lever * _lever) / PullSeconds;
                _lever = Mathf.Min(1f, _lever + rate * dt);
                _leverVelocity = 0f;
                int notch = Mathf.FloorToInt(_lever * RatchetTicks);
                if (notch > _notch && notch < RatchetTicks) _sound?.Ratchet(notch, RatchetTicks);
                if (notch > _notch) _notch = notch;
                if (_lever >= 1f) Catch(now);
            }
            return;
        }

        if (_pulling)
        {
            // Let go: the spring throws it back up.
            _pulling = false;
            _letGoFrom = _lever;
        }

        if (_lever > 0f || _leverVelocity != 0f)
        {
            float pull = -SpringStiffness * _lever - SpringDamping * _leverVelocity;
            _leverVelocity += pull * dt;
            _lever += _leverVelocity * dt;
            if (_lever <= 0f)
            {
                if (_leverVelocity < -0.5f) _sound?.Return(_letGoFrom);
                _lever = 0f;
                _leverVelocity = 0f;
                _caught = false;
            }
        }
    }

    /// <summary>The lever in its catch: the pull is made, and the rules decide it now, as their machine does.</summary>
    private void Catch(float now)
    {
        _caught = true;
        _catchAt = now;

        _packed = SlotsRules.Roll();
        for (int i = 0; i < 3; i++) _stops[i] = SlotsRules.Unpack(_packed, i) % SlotsStops;
        _tease = SlotsRules.Teases(_packed);

        _releasedAt = -1f;
        _spinSpeed = SpinSpeed;
        _landed = 0;
        _line = null;
        _lineName = null;
        _lineMultiple = 0;
        _row = -1;
        _after = After.None;
        for (int i = 0; i < 3; i++) _reels[i].Launch(now + i * LuckReel.LaunchStagger);
        _phase = Phase.Spinning;
        _pulls++;
    }

    /// <summary>The lever as drawn: its slam past the catch settles back onto it.</summary>
    private float LeverShown(float now)
    {
        if (!_caught || !_pulling) return _lever;
        float t = (now - _catchAt) / CatchSettleSeconds;
        return 1f + (t < 1f ? CatchOvershoot * (1f - t) : 0f);
    }

    // ------------------------------------------------------------------ the play

    private void StepPlay(float now, float dt)
    {
        switch (_phase)
        {
            case Phase.Spinning:
                if (_releasedAt < 0f)
                {
                    bool longHeld = _pulling && now - _catchAt >= SpinUpSeconds;
                    _spinSpeed = Mathf.MoveTowards(_spinSpeed, longHeld ? SpinSpeedHeld : SpinSpeed, SpinAccel * dt);
                    if (!_pulling || now - _catchAt >= MaxHoldSeconds) Release(now);
                }
                else if (now >= _doneAt && AllResting()) Land(now);
                break;

            case Phase.Deciding:
                if (_keep) Keep(now, false);
                else if (now >= _decideBy) Keep(now, true);
                else if (_double && _doubles < MostDoubles) StartGamble(now);
                break;

            case Phase.Gambling:
                if (now - _gambleAt >= GambleSeconds) EndGamble(now);
                break;
        }
    }

    /// <summary>Let go (or held too long): the reels brake left to right, the last one late when it teases.</summary>
    private void Release(float now)
    {
        _releasedAt = now;
        for (int i = 0; i < 3; i++)
        {
            float at = now + FirstBrake + i * BrakeStagger + (i == 2 && _tease ? TeaseSeconds : 0f);
            _reels[i].BrakeAt(at, _stopAngles[i][_stops[i]]);
        }
        _doneAt = now + FirstBrake + 2f * BrakeStagger + (_tease ? TeaseSeconds : 0f) + LuckReel.BrakeSeconds + LuckReel.SettleSeconds + LandPause;
    }

    private bool AllResting()
    {
        foreach (var reel in _reels)
            if (!reel.Resting) return false;
        return true;
    }

    /// <summary>The reels at rest: the line on the middle line and what the rules pay for it.</summary>
    private void Land(float now)
    {
        _line = SlotsRules.Line(_packed);
        _lineMultiple = SlotsRules.Pays(_line, out _lineName);
        _row = _table != null ? _table.RowOf(_line) : -1;

        string stops = $"{_stops[0]}/{_stops[1]}/{_stops[2]} ({Name(_line[0])} {Name(_line[1])} {Name(_line[2])})";
        if (_lineMultiple > 0)
        {
            _win = _lineMultiple;
            _doubles = 0;
            _decideBy = now + DecideSeconds;
            _phase = Phase.Deciding;
            if (_lineMultiple >= _best) _jackpots++;
            Plugin.Log.LogInfo($"[preview] luck: pull {_pulls} stops at {stops}: {_lineName} x{_lineMultiple}{(_tease ? ", after a tease" : "")}");
        }
        else
        {
            _phase = Phase.Idle;
            Show(After.NoLine, 0, now);
            Plugin.Log.LogInfo($"[preview] luck: pull {_pulls} stops at {stops}: no line{(_tease ? ", after a tease" : "")}");
        }
    }

    private void Keep(float now, bool ranOut)
    {
        _kept++;
        Plugin.Log.LogInfo($"[preview] luck: x{_win} kept{(ranOut ? " (the countdown ran out)" : "")} after {_doubles} double(s)");
        Show(After.Kept, _win, now);
        _phase = Phase.Idle;
    }

    private void Show(After after, int win, float now)
    {
        _after = after;
        _afterWin = win;
        _afterUntil = now + ResultSeconds;
    }

    // ------------------------------------------------------------------ double or nothing

    /// <summary>
    /// DOUBLE?: the rules pull the trigger now (three of six chambers loaded). The cylinder drawn for
    /// it turns and stops with a loaded chamber under the hammer for a bang, an empty one for a click.
    /// </summary>
    private void StartGamble(float now)
    {
        _phase = Phase.Gambling;
        _gambleAt = now;
        _bang = SlotsRules.RollGamble();
        _revealed = false;
        _chamberTicks = 0;
        _fadeFrom = -1f;

        // Three chambers of six loaded, at random; the one that stops under the hammer agrees with the rules.
        for (int j = 0; j < 6; j++) _loaded[j] = false;
        for (int put = 0; put < 3;)
        {
            int j = _random.Next(6);
            if (!_loaded[j]) { _loaded[j] = true; put++; }
        }
        int final;
        do final = _random.Next(6); while (_loaded[final] != _bang);
        _cylinderTo = CylinderTurns * 360f + final * 60f;

        for (int j = 0; j < 6; j++)
            if (_cabinet.Bullets[j] != null) _cabinet.Bullets[j].enabled = _loaded[j];
        if (_cabinet.Cylinder != null) _cabinet.Cylinder.localRotation = Quaternion.identity;
        if (_cabinet.Flash != null) _cabinet.Flash.color = new Color(0.9f, 0.1f, 0.08f, 0f);
    }

    private void StepGamble(float now)
    {
        var group = _cabinet.Gamble;
        if (group == null) return;

        if (_phase != Phase.Gambling)
        {
            float alpha = _fadeFrom < 0f ? 0f : Mathf.Clamp01(1f - (now - _fadeFrom) / FadeSeconds);
            if (group.alpha != alpha) group.alpha = alpha;
            FadeFlash(now);
            return;
        }

        if (group.alpha != 1f) group.alpha = 1f;
        float turn = GambleSeconds - GambleReveal;
        float t = now - _gambleAt;
        float angle;
        if (t < turn)
        {
            float s = Mathf.Clamp01(t / turn);
            angle = _cylinderTo * (1f - (1f - s) * (1f - s) * (1f - s));
            int passed = Mathf.FloorToInt(angle / 60f);
            if (passed > _chamberTicks)
            {
                _chamberTicks = passed;
                _sound?.Chamber();
            }
        }
        else
        {
            angle = _cylinderTo;
            if (!_revealed)
            {
                _revealed = true;
                if (_bang)
                {
                    _sound?.Bang();
                    if (_cabinet.Flash != null) _cabinet.Flash.color = new Color(0.9f, 0.1f, 0.08f, 0.8f);
                }
                else _sound?.Click();
            }
            FadeFlash(now);
        }
        if (_cabinet.Cylinder != null) _cabinet.Cylinder.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void FadeFlash(float now)
    {
        var flash = _cabinet.Flash;
        if (flash == null || flash.color.a <= 0f) return;
        var c = flash.color;
        c.a = Mathf.Max(0f, c.a - Time.unscaledDeltaTime * 1.4f);
        flash.color = c;
    }

    private void EndGamble(float now)
    {
        _fadeFrom = now;
        if (_bang)
        {
            _bangs++;
            Plugin.Log.LogInfo($"[preview] luck: double {_doubles + 1}: bang, x{_win} gone");
            Show(After.Bang, 0, now);
            _win = 0;
            _phase = Phase.Idle;
        }
        else
        {
            _win *= 2;
            _doubles++;
            Plugin.Log.LogInfo($"[preview] luck: double {_doubles}: click, now x{_win}");
            _decideBy = now + DecideSeconds;
            _phase = Phase.Deciding;
        }
    }

    // ------------------------------------------------------------------ what the player sees

    private void Draw(float now)
    {
        _cabinet.PlaceLever(LeverShown(now));
        DrawButtons(now);
        DrawLine(now);
        DrawSign(now);

        // The developers' paytable (held open, its row lit while a win waits, is doubled or was just kept)
        // and their countdown (while a win waits).
        if (_table != null)
        {
            bool winShowing = _phase is Phase.Deciding or Phase.Gambling || (_after == After.Kept && now < _afterUntil);
            if (!_table.Tick(_tableHeld, winShowing ? _row : -1, _phase == Phase.Deciding, _decideBy - now, out string failed))
            {
                Plugin.Log.LogWarning($"[preview] luck: {failed} stopped working and is left out");
                if (!_table.HasTable) _window.SetHint(LuckWords.HintNoTable);
            }
        }

        // A dead sign (a scene change, an error of its own) is put away for the rest of the visit.
        if (_sign != null && !_sign.Alive) DropSign("it went");
    }

    /// <summary>The sign put away and its place given to the plain title: the rest plays on.</summary>
    private void DropSign(string why)
    {
        _sign = null;
        _signWhy = why;
        Plugin.Log.LogWarning($"[preview] luck: the sign stopped working and is left out: {why}");
        if (_cabinet == null) return;
        if (_cabinet.Sign != null) _cabinet.Sign.enabled = false;
        if (_cabinet.SignDots != null) _cabinet.SignDots.enabled = false;
        if (_cabinet.NoSign != null) _cabinet.NoSign.gameObject.SetActive(true);
    }

    private void DrawButtons(float now)
    {
        bool deciding = _phase == Phase.Deciding;
        bool canDouble = deciding && _doubles < MostDoubles;
        float breathe = 0.78f + 0.22f * Mathf.Sin(now * 4f);
        Light(_cabinet.KeepButton, _cabinet.KeepPress, _cabinet.KeepLabel, _cabinet.KeepKeys, deciding,
              LuckCabinet.KeepDark, LuckCabinet.KeepLit, breathe);
        Light(_cabinet.DoubleButton, _cabinet.DoublePress, _cabinet.DoubleLabel, _cabinet.DoubleKeys, canDouble,
              LuckCabinet.DoubleDark, LuckCabinet.DoubleLit, breathe);

        // The middle line glows gold while a win is on it; the last reel's frame while it teases.
        if (_cabinet.Payline != null)
        {
            bool gold = deciding || _phase == Phase.Gambling || (_after == After.Kept && now < _afterUntil);
            var colour = gold ? Color.Lerp(new Color(0.86f, 0.14f, 0.12f, 1f), PreviewUi.Gold, 0.55f + 0.45f * Mathf.Sin(now * 6f))
                              : new Color(0.86f, 0.14f, 0.12f, 1f);
            if (_cabinet.Payline.color != colour) _cabinet.Payline.color = colour;
        }
        if (_cabinet.Tease != null)
        {
            bool teasing = _phase == Phase.Spinning && _tease && _landed >= 2 && !_reels[2].Resting;
            float alpha = teasing ? 0.55f + 0.45f * Mathf.Sin(now * 14f) : 0f;
            if (_cabinet.Tease.alpha != alpha) _cabinet.Tease.alpha = alpha;
        }
    }

    private static void Light(UnityEngine.UI.Image face, UnityEngine.UI.Button press, TextMeshProUGUI label, TextMeshProUGUI keys,
                              bool lit, Color dark, Color bright, float breathe)
    {
        if (face == null) return;
        var colour = lit ? Color.Lerp(dark, bright, breathe) : dark;
        if (face.color != colour) face.color = colour;
        if (press != null && press.interactable != lit) press.interactable = lit;
        var ink = lit ? LuckCabinet.LabelLit : LuckCabinet.LabelDark;
        if (label != null && label.color != ink) label.color = ink;
        if (keys != null && keys.color != ink) keys.color = ink;
    }

    /// <summary>The line under the machine: what is going on, in the player's language.</summary>
    private void DrawLine(float now)
    {
        string said;
        switch (_phase)
        {
            case Phase.Spinning:
                said = Words.T(_releasedAt < 0f ? LuckWords.SayPulling : LuckWords.SayStopping);
                break;
            case Phase.Deciding:
                said = Words.F(_doubles < MostDoubles ? LuckWords.SayWin : LuckWords.SayWinLast, _lineName ?? "", _win);
                break;
            case Phase.Gambling:
                said = !_revealed ? Words.T(LuckWords.SayGamble)
                     : _bang ? Words.T(LuckWords.SayBang)
                     : Words.F(LuckWords.SayClick, _win * 2);
                break;
            default:
                said = now >= _afterUntil ? Words.T(LuckWords.SayIdle) : _after switch
                {
                    After.NoLine => Words.T(LuckWords.SayNoLine),
                    After.Kept => Words.F(LuckWords.SayKept, _afterWin),
                    After.Bang => Words.T(LuckWords.SayBang),
                    _ => Words.T(LuckWords.SayIdle),
                };
                break;
        }
        if (said != _said && _cabinet.Status != null)
        {
            _said = said;
            _cabinet.Status.text = said;
        }
    }

    /// <summary>The developers' sign, in the mod's own words: what the machine is doing, never a coin.</summary>
    private void DrawSign(float now)
    {
        if (_sign == null) return;
        try { SignFor(now); }
        catch (Exception e) { DropSign($"{e.GetType().Name}: {e.Message}"); }
    }

    private void SignFor(float now)
    {
        switch (_phase)
        {
            case Phase.Spinning:
            {
                int dots = (int)(now * 3f) % 4;
                _sign.Show(LuckWords.SignSpin + new string('.', dots), LuckSign.Tint.Amber, false, LuckWords.SignSpinTicker, LuckSign.Mood.Spinning);
                break;
            }
            case Phase.Deciding:
            {
                bool jackpot = _doubles == 0 && _lineMultiple >= _best;
                string status = _doubles == 0
                    ? string.Format(CultureInfo.InvariantCulture, LuckWords.SignWin, LuckSign.Letters(_lineName), _win)
                    : string.Format(CultureInfo.InvariantCulture, LuckWords.SignClick, _win);
                _sign.Show(status, LuckSign.Tint.Gold, true, _doubles < MostDoubles ? LuckWords.SignDecideTicker : LuckWords.SignDecideLastTicker,
                           jackpot ? LuckSign.Mood.Jackpot : LuckSign.Mood.Win);
                break;
            }
            case Phase.Gambling:
                if (!_revealed)
                    _sign.Show(LuckWords.SignGamble, LuckSign.Tint.Amber, false, LuckWords.SignGambleTicker, LuckSign.Mood.Spinning);
                else if (_bang)
                    _sign.Show(LuckWords.SignBang, LuckSign.Tint.Red, false, LuckWords.SignBangTicker, LuckSign.Mood.Bang);
                else
                    _sign.Show(string.Format(CultureInfo.InvariantCulture, LuckWords.SignClick, _win * 2), LuckSign.Tint.Pale, false,
                               LuckWords.SignGambleTicker, LuckSign.Mood.Click);
                break;
            default:
                if (now < _afterUntil && _after == After.NoLine)
                    _sign.Show(LuckWords.SignNoLine, LuckSign.Tint.Amber, false, LuckWords.SignIdleTicker, LuckSign.Mood.Calm);
                else if (now < _afterUntil && _after == After.Kept)
                    _sign.Show(string.Format(CultureInfo.InvariantCulture, LuckWords.SignKept, _afterWin), LuckSign.Tint.Gold, false,
                               LuckWords.SignKeptTicker, LuckSign.Mood.Win);
                else if (now < _afterUntil && _after == After.Bang)
                    _sign.Show(LuckWords.SignBang, LuckSign.Tint.Red, false, LuckWords.SignBangTicker, LuckSign.Mood.Bang);
                else
                    _sign.Show(LuckWords.SignIdle, LuckSign.Tint.Amber, true, LuckWords.SignIdleTicker, LuckSign.Mood.Calm);
                break;
        }
    }

    /// <summary>
    /// The sign at the largest whole number of screen pixels a lamp that fits its bezel, so every lamp
    /// is the same size, with the dots over it when there is room for them.
    /// </summary>
    private void FitSign()
    {
        if (_cabinet?.Sign == null) return;
        float scale = PreviewUi.Scale;
        float across = LuckCabinet.SignRoomW * scale / 96f, down = LuckCabinet.SignRoomH * scale / 48f;
        int whole = Mathf.FloorToInt(Mathf.Min(across, down));
        float lamp = whole >= 1 ? whole : Mathf.Min(across, down);
        var size = new Vector2(96f * lamp / scale, 48f * lamp / scale);
        _cabinet.Sign.rectTransform.sizeDelta = size;
        _cabinet.SignDots.rectTransform.sizeDelta = size;

        Texture2D dots = null;
        try { dots = _sign != null ? _art?.Dots(whole) : null; }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] luck: the sign's dots could not be drawn: {e.Message}"); }
        _cabinet.SignDots.texture = dots;
        _cabinet.SignDots.enabled = dots != null;
    }

    /// <summary>The words in the game's language and its face, at the start and whenever the language changes.</summary>
    private void SayWords()
    {
        _wordsIn = Words.Generation;
        _said = null;
        var face = ModCanvas.TextFace;
        foreach (var text in new[] { _cabinet.Status, _cabinet.Credit, _cabinet.NoSign, _cabinet.KeepLabel, _cabinet.DoubleLabel,
                                     _cabinet.KeepKeys, _cabinet.DoubleKeys })
            if (text != null && face != null && text.font != face) text.font = face;
        if (_cabinet.Credit != null) _cabinet.Credit.text = Words.T(LuckWords.Credit);
        if (_cabinet.NoSign != null) _cabinet.NoSign.text = Words.T(LuckWords.NoSign);
        if (_cabinet.KeepLabel != null) _cabinet.KeepLabel.text = Words.T(LuckWords.Keep);
        if (_cabinet.DoubleLabel != null) _cabinet.DoubleLabel.text = Words.T(LuckWords.Double);
    }

    private static string Name(SlotSymbol symbol)
    {
        int n = (int)symbol;
        return n >= 0 && n < SymbolNames.Length ? SymbolNames[n] : "?";
    }

    // ------------------------------------------------------------------ the test driver

    private bool DrivePulling(float now)
    {
        if (!_drivePull) return false;
        if (_phase == Phase.Idle && !_pulling && !_caught && _lever <= 0f) return true;    // pressing
        if (_pulling && !_caught) return true;                                             // on the way down
        if (_caught && _pulling && now - _catchAt < _drivePullSeconds) return true;        // held in the catch
        _drivePull = false;
        return false;
    }

    /// <summary>A bot at the machine, for a long run in a test copy: it pulls, holds a while, and keeps or doubles at random.</summary>
    private void AutoPlay(float now)
    {
        if (!_auto) { _autoHolding = false; return; }
        if (!_autoHolding && _phase == Phase.Idle && !_pulling && _lever <= 0f && now >= _autoNext)
        {
            _autoHolding = true;
            _autoHoldFor = 0.3f + (float)_random.NextDouble() * 3f;
        }
        if (_autoHolding && _caught && now - _catchAt >= _autoHoldFor)
        {
            _autoHolding = false;
            _autoNext = now + 1f + (float)_random.NextDouble() * 2f;
        }
        if (_phase == Phase.Deciding)
        {
            if (_autoDecideAt < 0f) _autoDecideAt = now + 0.6f + (float)_random.NextDouble() * 2f;
            else if (now >= _autoDecideAt)
            {
                _autoDecideAt = -1f;
                double roll = _random.NextDouble();
                if (roll < 0.1) _autoDecideAt = _decideBy + 1f;            // now and then, let the countdown keep it
                else if (roll < 0.55 && _doubles < MostDoubles) _driveDouble = true;
                else _driveKeep = true;
            }
        }
        else _autoDecideAt = -1f;
    }

    internal string State()
    {
        var reels = string.Join("/", Array.ConvertAll(_reels, r => r != null ? r.Describe() : "-"));
        string line = _line != null ? $"{Name(_line[0])} {Name(_line[1])} {Name(_line[2])} = {(_lineMultiple > 0 ? $"{_lineName} x{_lineMultiple}" : "no line")}" : "none yet";
        string waiting = _phase == Phase.Deciding ? $", {Mathf.Max(0f, _decideBy - Time.unscaledTime):0.0} s to choose" : "";
        return $"{_phase}{(_after != After.None && Time.unscaledTime < _afterUntil ? $" (showing {_after})" : "")}; pulls {_pulls}; " +
               $"stops {_stops[0]}/{_stops[1]}/{_stops[2]}; line {line}; win x{_win}, doubles {_doubles}/{MostDoubles}{waiting}; " +
               $"lever {_lever:0.00}{(_pulling ? " pulling" : "")}{(_caught ? " caught" : "")}; reels {reels}; " +
               $"sign {(_sign != null ? _sign.Describe() : $"off ({_signWhy})")}; {(_table != null ? _table.Describe() : $"tables off ({_tableWhy})")}; " +
               $"sound {(_sound != null ? _sound.Describe() : $"off ({_soundWhy})")}; settings writes {LuckPrefsWatch.Count}; auto {(_auto ? "on" : "off")}";
    }

    /// <summary>
    /// "pull [seconds]", "hold", "let go", "keep", "double", "table on|off", "auto on|off" (the player's
    /// own lever, buttons and TAB), and "rules", "report", "rolls N" (the game's rules, read only).
    /// </summary>
    internal string Drive(string line)
    {
        line = (line ?? "").Trim();
        int space = line.IndexOf(' ');
        string word = space < 0 ? line : line.Substring(0, space);
        string rest = space < 0 ? "" : line.Substring(space + 1).Trim();

        switch (word)
        {
            case "pull":
            {
                if (_phase != Phase.Idle || _pulling || _lever > 0f) return $"not now: the machine is {_phase}, the lever at {_lever:0.00}";
                float seconds = 1f;
                if (rest.Length > 0 && !float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) return "pull [seconds held in the catch]";
                _drivePullSeconds = Mathf.Clamp(seconds, 0f, 10f);
                _drivePull = true;
                return $"pulling, held {_drivePullSeconds:0.0} s in the catch";
            }
            case "hold":
                _driveHold = true;
                return "holding the lever";
            case "let":
            case "release":
                _driveHold = false;
                _drivePull = false;
                return "let go";
            case "keep":
                if (_phase != Phase.Deciding) return $"KEEP is dark: the machine is {_phase}";
                _driveKeep = true;
                return "KEEP pressed";
            case "double":
                if (_phase != Phase.Deciding || _doubles >= MostDoubles) return $"DOUBLE? is dark: the machine is {_phase}, {_doubles} double(s)";
                _driveDouble = true;
                return "DOUBLE? pressed";
            case "table":
                _driveTable = rest != "off";
                return $"TAB {(_driveTable ? "held" : "let go")}";
            case "auto":
                _auto = rest != "off";
                _autoNext = Time.unscaledTime + 0.5f;
                if (!_auto) _autoHolding = false;
                return $"the bot {(_auto ? "plays" : "has stopped")}";
            case "rules":
                return Rules();
            case "report":
            {
                string report = SlotsRules.Report() ?? "";
                foreach (string row in report.Split('\n'))
                    if (row.Trim().Length > 0) Plugin.Log.LogInfo($"[preview] luck: the rules' own odds: {row.TrimEnd()}");
                return "the rules' own odds are in the log";
            }
            case "rolls":
            {
                int n = 10000;
                if (rest.Length > 0 && !int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return "rolls N";
                return Rolls(Mathf.Clamp(n, 1, 100000));
            }
        }
        return null;
    }

    /// <summary>The reels as the rules lay them out, stop by stop, and what each paytable row pays: for checking the drawn reels against the rules.</summary>
    private string Rules()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            sb.Append($"reel {i + 1}:");
            for (int stop = 0; stop < SlotsStops; stop++)
            {
                int symbol = (int)SlotsRules.SymbolAt(i, stop);
                if (symbol >= 0 && symbol < LuckArt.SymbolCount)
                    sb.Append($" {stop}={SymbolNames[symbol]}@{_stopAngles[i][stop]:0.##}");
            }
            sb.Append("; ");
        }
        sb.Append($"best line x{_best}; on the screen now: stops {_stops[0]}/{_stops[1]}/{_stops[2]} at ");
        sb.Append(string.Join("/", Array.ConvertAll(_reels, r => r != null ? Mathf.Repeat(r.Angle, 360f).ToString("0.##", CultureInfo.InvariantCulture) : "-")));
        return sb.ToString();
    }

    /// <summary>Many pulls by the rules alone (nothing on the screen moves): how often a line comes, and the multiples.</summary>
    private string Rolls(int n)
    {
        var counts = new SortedDictionary<int, int>();
        long total = 0;
        int lines = 0, teases = 0;
        for (int k = 0; k < n; k++)
        {
            int packed = SlotsRules.Roll();
            int m = SlotsRules.Pays(packed);
            if (SlotsRules.Teases(packed)) teases++;
            if (m <= 0) continue;
            lines++;
            total += m;
            counts[m] = counts.TryGetValue(m, out int c) ? c + 1 : 1;
        }
        var each = new List<string>();
        foreach (var pair in counts) each.Add($"x{pair.Key}: {pair.Value}");
        return $"{n} pulls: a line in {100.0 * lines / n:0.00}% ({string.Join(", ", each)}), " +
               $"{(double)total / n:0.000} times a pull on average, a tease in {100.0 * teases / n:0.00}%";
    }
}
