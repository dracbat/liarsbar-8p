using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The old revolver table's window: the picture of one of its three characters on the left, and on
/// the right their names and the list of what a player at that table did. A line of the list plays
/// that move on the character, through the developers' own animator values and waits
/// (<see cref="RevolverActs"/>), and the game's own revolver sounds go with the shots, the click and
/// the reload, at the player's own sound volume.
///
/// Keys: 1 to 0 the moves (Backspace starts again), W and S or the arrows up and down and Enter or
/// Space to pick from the list, Q and E the character, A and D or the arrows left and right (or a
/// drag on the picture) turn it, the mouse wheel over the picture brings it nearer. A pad: the stick
/// or the pad's arrows and A for the list, the shoulders for the character. ESC or B leaves (the
/// window's own).
///
/// Built by <see cref="Build"/>, which says why not when the game's files are not as this preview was
/// checked on; then each frame from the hub, and taken down by <see cref="Close"/>.
/// </summary>
internal sealed class RevolverTable
{
    // ------------------------------------------------------------------ shape, in the mod's canvas units

    private const float PanelWidth = 470f;
    private const float PanelGap = 24f;
    private const float NameHeight = 52f;
    private const float NameGap = 8f;
    private const float RowHeight = 44f;
    private const float RowGap = 6f;
    private const float ListTop = NameHeight + 16f;

    private static readonly Color RowColour = new(0.075f, 0.062f, 0.05f, 0.95f);
    private static readonly Color RowLit = new(0.2f, 0.16f, 0.08f, 0.98f);
    private static readonly Color ViewColour = new(0.008f, 0.006f, 0.005f, 1f);

    /// <summary>Degrees a second the keys turn the character, and degrees a screen pixel of a drag.</summary>
    private const float TurnSpeed = 120f;
    private const float DragTurn = 0.3f;

    /// <summary>
    /// Seconds the picture stays dark: at the first opening from when the camera first draws (the
    /// game's exposure adapts from nothing, as it does for any new camera, so the camera looks at
    /// where the character will be from its first frame), and after that from when a character is
    /// framed. Then it fades in over <see cref="Fade"/>.
    /// </summary>
    private const float FirstDark = 1.5f;
    private const float NextDark = 0.12f;
    private const float Fade = 0.3f;

    /// <summary>Frames a character's animator plays before its pose is measured for the camera.</summary>
    private const int SettleFrames = 3;

    /// <summary>Frames to wait for a character's animator to come up before it counts as broken.</summary>
    private const int CheckFrames = 30;

    // The game's own revolver sounds, by their names in its files (the code only: never shown).
    private const string CockClip = "revolvercock1-6924", ShotClip = "SFX_GunShot", EmptyClip = "weapon_gun_1911_A_19", ReloadClip = "reloaddd";

    // ------------------------------------------------------------------ found once a session

    private static bool _probed;
    private static string _probeWhy;
    private static IntPtr _lookedOn;
    private static string _lookWhy;

    // ------------------------------------------------------------------ this opening

    private readonly PreviewWindow _window;
    private GameObject _stage;
    private RevolverStudio _studio;
    private readonly List<RevolverActor> _actors = new();
    private int _current = -1;

    private RectTransform _view, _pictureBox;
    private RawImage _picture;
    private TextMeshProUGUI _nameLine, _actLine, _note;
    private readonly List<(Image Back, TextMeshProUGUI Words)> _names = new();
    private readonly List<(Image Back, GameObject Mark, TextMeshProUGUI Number, TextMeshProUGUI Words)> _rows = new();
    private int _wordsIn = -1;

    private AudioSource _sound;
    private AudioClip _cock, _shot, _empty, _reload;

    private readonly List<(float At, int Actor, Action Step)> _steps = new();
    private int _row;
    private int _axisWas;
    private bool _noVertical, _noHorizontal;
    private float _yaw, _zoom = 1f;
    private bool _dragging;
    private float _dragX;
    private int _settle, _checkWait;
    private Rect _room;
    private int _screenW = -1, _screenH = -1;
    private float _revealAt = -1f, _drawingSince = -1f;
    private bool _everShown;
    private int _frames, _moves;
    private string _lastMove = "";

    private RevolverTable(PreviewWindow window) => _window = window;

    internal static RevolverTable Make(PreviewWindow window) => new(window);

    private RevolverActor Current => _current >= 0 && _current < _actors.Count ? _actors[_current] : null;

    // ------------------------------------------------------------------ may it open

    /// <summary>
    /// Whether the preview can open now: HDRP's camera and lights are the game's, and the menu's
    /// network manager lists at least one of the three characters (looked for once per manager).
    /// Cheap after the first time.
    /// </summary>
    internal static bool CanOpen(out string why)
    {
        if (!_probed)
        {
            _probed = true;
            _probeWhy = RevolverStudio.Probe();
        }
        if (_probeWhy != null) { why = _probeWhy; return false; }

        var manager = Mirror.NetworkManager.singleton;
        if (manager == null) { why = "the game's network manager is not up"; return false; }
        if (_lookedOn != manager.Pointer)
        {
            _lookedOn = manager.Pointer;
            RevolverCast.Find(out _lookWhy);
        }
        why = _lookWhy;
        return why == null;
    }

    // ------------------------------------------------------------------ open

    /// <summary>Everything made, or why it cannot be on this copy (then nothing is left made).</summary>
    internal string Build()
    {
        var originals = RevolverCast.Find(out string why);
        if (originals == null) return why;

        // The stage, switched off while it is put together, so nothing on it wakes before it is ready.
        _stage = new GameObject("LB8P_RevolverStage");
        _stage.SetActive(false);
        _window.Own(_stage);
        _stage.transform.position = RevolverStudio.Place;
        var cast = new GameObject("cast").transform;
        cast.SetParent(_stage.transform, false);

        _studio = RevolverStudio.Make(_stage.transform, out why);
        if (_studio == null) return Undo(why);

        var missing = new List<string>();
        for (int i = 0; i < originals.Length; i++)
        {
            string label = RevolverCast.Wanted[i].Label;
            if (originals[i] == null) { missing.Add($"{label}: not in the game's files"); continue; }
            var actor = RevolverCast.Copy(originals[i], i, cast, out string notMade);
            if (actor == null) { missing.Add($"{label}: {notMade}"); continue; }
            _actors.Add(actor);
        }
        if (_actors.Count == 0) return Undo($"no character could be copied ({string.Join("; ", missing)})");
        if (missing.Count > 0) Plugin.Log.LogWarning($"[preview] rouletteproto: left out: {string.Join("; ", missing)}");

        BuildWindow();
        FindSounds();

        _stage.SetActive(true);   // the copies stay off; only the one shown is switched on
        Show(0);

        _window.SetHint(RevolverWords.Hint);
        if (_sound != null) _window.HushMenuMusic();
        Plugin.Log.LogInfo($"[preview] rouletteproto: open with {_actors.Count} character(s) " +
                           $"({string.Join(", ", _actors.ConvertAll(a => a.Label))}); sound {(_sound != null ? $"on, {Clips()} of 4 clips" : "off")}");
        return null;
    }

    /// <summary>A failed build taken down again, and the reason passed on.</summary>
    private string Undo(string why)
    {
        try { _studio?.Dispose(); } catch { }
        _studio = null;
        if (_stage != null) UnityEngine.Object.Destroy(_stage);
        _stage = null;
        RevolverCast.DropGunMetal();
        _actors.Clear();
        return why;
    }

    private void BuildWindow()
    {
        var content = _window.Content;

        // The picture, on the left, between two fine gold lines.
        _view = PreviewUi.Part("revolver view", content);
        PreviewUi.Stretch(_view, 0f, 0f, PanelWidth + PanelGap, 0f);
        PreviewUi.Fill(_view, ViewColour, clicks: false);
        PreviewUi.RuleOn(_view, top: true);
        PreviewUi.RuleOn(_view, top: false);

        _pictureBox = PreviewUi.Part("picture", _view);
        PreviewUi.Stretch(_pictureBox, 0f, 2f, 0f, 2f);
        _picture = _pictureBox.gameObject.AddComponent<RawImage>();
        _picture.raycastTarget = false;
        _picture.color = new Color(1f, 1f, 1f, 0f);   // dark until there is a picture worth showing

        _nameLine = PreviewUi.Text("name", _view, 34f, PreviewUi.Gold, TextAlignmentOptions.TopLeft);
        PreviewUi.Hang(_nameLine.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(640f, 44f));
        _actLine = PreviewUi.Text("move", _view, 22f, PreviewUi.Cream, TextAlignmentOptions.TopLeft);
        PreviewUi.Hang(_actLine.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -62f), new Vector2(640f, 30f));

        // The list, on the right.
        var panel = PreviewUi.Part("revolver list", content);
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(PanelWidth, 0f);

        float nameWidth = (PanelWidth - NameGap * (_actors.Count - 1)) / Mathf.Max(1, _actors.Count);
        for (int i = 0; i < _actors.Count; i++)
        {
            var box = PreviewUi.Part($"name {i}", panel);
            PreviewUi.Hang(box, new Vector2(0f, 1f), new Vector2(i * (nameWidth + NameGap), 0f), new Vector2(nameWidth, NameHeight));
            var back = PreviewUi.Fill(box, RowColour, clicks: true);
            var words = PreviewUi.Text("words", box, 22f, PreviewUi.Cream);
            PreviewUi.Stretch(words.rectTransform, 6f, 0f, 6f, 0f);
            int which = i;
            PreviewUi.ButtonOn(back, () => Clicked(() => Pick(which, "a click")));
            _names.Add((back, words));
        }

        for (int i = 0; i < RevolverActs.All.Length; i++)
        {
            var row = PreviewUi.Part($"move {RevolverActs.All[i].Key}", panel);
            PreviewUi.Hang(row, new Vector2(0f, 1f), new Vector2(0f, -(ListTop + i * (RowHeight + RowGap))), new Vector2(PanelWidth, RowHeight));
            var back = PreviewUi.Fill(row, RowColour, clicks: true);

            var mark = PreviewUi.Part("mark", row);
            mark.anchorMin = new Vector2(0f, 0f);
            mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0f, 0.5f);
            mark.anchoredPosition = Vector2.zero;
            mark.sizeDelta = new Vector2(6f, 0f);
            PreviewUi.Fill(mark, PreviewUi.Gold, clicks: false);

            var number = PreviewUi.Text("number", row, 20f, PreviewUi.Faint, TextAlignmentOptions.Left);
            PreviewUi.Hang(number.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(34f, RowHeight));
            var words = PreviewUi.Text("words", row, 22f, PreviewUi.Cream, TextAlignmentOptions.Left);
            PreviewUi.Hang(words.rectTransform, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(PanelWidth - 76f, RowHeight));

            int which = i;
            PreviewUi.ButtonOn(back, () => Clicked(() => Play(which, "a click")));
            _rows.Add((back, mark.gameObject, number, words));
        }

        _note = PreviewUi.Text("note", panel, 17f, PreviewUi.Faint, TextAlignmentOptions.TopLeft, wrap: true);
        float noteTop = ListTop + RevolverActs.All.Length * (RowHeight + RowGap) + 12f;
        PreviewUi.Hang(_note.rectTransform, new Vector2(0f, 1f), new Vector2(4f, -noteTop), new Vector2(PanelWidth - 8f, 110f));

        SayWords();
    }

    /// <summary>
    /// A click's work, from the event system rather than the hub's frame: anything it throws is said
    /// here, since the hub never sees it. The preview carries on.
    /// </summary>
    private static void Clicked(Action work)
    {
        try { work(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] rouletteproto: a click failed: {e.GetType().Name}: {e.Message}"); }
    }

    /// <summary>The game's own revolver sounds, found by name among what is loaded, and a flat source on its Sound group.</summary>
    private void FindSounds()
    {
        try
        {
            foreach (var any in Resources.FindObjectsOfTypeAll(Il2CppType.Of<AudioClip>()))
            {
                var clip = any != null ? any.TryCast<AudioClip>() : null;
                if (clip == null) continue;
                switch (clip.name)
                {
                    case CockClip: _cock ??= clip; break;
                    case ShotClip: _shot ??= clip; break;
                    case EmptyClip: _empty ??= clip; break;
                    case ReloadClip: _reload ??= clip; break;
                }
            }
            if (Clips() > 0) _sound = PreviewSound.Source(_stage, "SFX");
        }
        catch (Exception e)
        {
            _sound = null;
            Plugin.Log.LogWarning($"[preview] rouletteproto: silent, its sounds could not be found: {e.GetType().Name}: {e.Message}");
        }
    }

    private int Clips() => (_cock != null ? 1 : 0) + (_shot != null ? 1 : 0) + (_empty != null ? 1 : 0) + (_reload != null ? 1 : 0);

    // ------------------------------------------------------------------ the characters

    /// <summary>The character in <paramref name="index"/>'s place shown, every other one switched off, and started afresh.</summary>
    private void Pick(int index, string from)
    {
        if (_actors.Count == 0) return;
        index = ((index % _actors.Count) + _actors.Count) % _actors.Count;
        if (index == _current) return;
        Show(index);
        Plugin.Log.LogInfo($"[preview] rouletteproto: {Current?.Label} shown, from {from}");
    }

    private void Show(int index)
    {
        _steps.Clear();
        _lastMove = "";
        for (int i = 0; i < _actors.Count; i++)
        {
            var other = _actors[i];
            if (i != index && other.Alive && other.Root.activeSelf) other.Root.SetActive(false);
        }
        _current = index;
        var actor = _actors[index];
        if (actor.Alive && !actor.Root.activeSelf) actor.Root.SetActive(true);
        _checkWait = 0;
        _revealAt = -1f;
        if (actor.Checked && actor.Broken == null) Ready(actor);
        SayCharacter();
    }

    /// <summary>A character whose animator answered: afresh, and framed once its first poses are up.</summary>
    private void Ready(RevolverActor actor)
    {
        actor.Again();
        if (actor.Framed) _revealAt = Time.unscaledTime + NextDark;
        else _settle = SettleFrames;
    }

    /// <summary>The character's animator asked for what the moves use, once it is up; a broken one is dropped.</summary>
    private bool Checked(RevolverActor actor)
    {
        if (!actor.Checked)
        {
            if (!actor.Rig.isInitialized && ++_checkWait < CheckFrames) return false;
            if (actor.Check() == null)
            {
                Plugin.Log.LogInfo($"[preview] rouletteproto: {actor.Label}'s animator has every value, state and layer the moves use");
                Ready(actor);
                return true;
            }
        }
        if (actor.Broken == null) return true;
        Drop(actor);
        return false;
    }

    /// <summary>A character whose animator is not as this preview was checked on: out of the preview, and the next one shown.</summary>
    private void Drop(RevolverActor actor)
    {
        Plugin.Log.LogWarning($"[preview] rouletteproto: {actor.Label} is left out: {actor.Broken}");
        _steps.Clear();
        int at = _actors.IndexOf(actor);
        try { if (actor.Root != null) UnityEngine.Object.Destroy(actor.Root); } catch { }
        if (at >= 0) _actors.RemoveAt(at);
        _current = -1;
        if (_actors.Count == 0)
        {
            Broken = $"no character's animations are as this preview was checked on ({actor.Broken})";
            SayCharacter();
            _window.Leave();
            return;
        }
        RebuildNames();
        Show(Math.Max(0, Math.Min(at, _actors.Count - 1)));
    }

    /// <summary>Why the preview could not go on, once it has had to leave: kept off for the session.</summary>
    internal string Broken { get; private set; }

    /// <summary>After a character is dropped: a name button for each one left.</summary>
    private void RebuildNames()
    {
        for (int i = 0; i < _names.Count; i++)
        {
            var (back, _) = _names[i];
            if (back != null) back.gameObject.SetActive(i < _actors.Count);
        }
        SayCharacter();
    }

    /// <summary>The camera's subject: the box round everything the character draws, as it first stands.</summary>
    private void Measure(RevolverActor actor)
    {
        bool any = false;
        var box = new Bounds();
        foreach (var part in actor.Root.GetComponentsInChildren<Renderer>(false))
        {
            if (part == null || !part.enabled) continue;
            var bounds = part.bounds;
            if (!any) { box = bounds; any = true; }
            else box.Encapsulate(bounds);
        }
        var size = box.size;
        if (!any || size.y < 0.2f || size.magnitude > 12f)
        {
            // Nothing sensible to measure: a person-sized box where the character stands.
            actor.Centre = actor.Root.transform.position + new Vector3(0f, 0.9f, 0f);
            actor.Extents = new Vector3(0.6f, 0.9f, 0.6f);
            Plugin.Log.LogWarning($"[preview] rouletteproto: {actor.Label} could not be measured ({(any ? $"{size.x:0.00} x {size.y:0.00} x {size.z:0.00} m" : "nothing drawn")}): framed as a person");
        }
        else
        {
            actor.Centre = box.center;
            actor.Extents = box.extents;
            var local = actor.Centre - actor.Root.transform.position;
            Plugin.Log.LogInfo($"[preview] rouletteproto: {actor.Label} framed: {size.x:0.00} x {size.y:0.00} x {size.z:0.00} m, " +
                               $"middle {local.y:0.00} m up");
        }
        actor.Framed = true;
        _revealAt = Time.unscaledTime + NextDark;
    }

    // ------------------------------------------------------------------ every frame

    internal void Frame()
    {
        _frames++;
        if (_wordsIn != Words.Generation) SayWords();

        var actor = Current;
        if (actor == null) return;
        if (!actor.Alive)
        {
            // Taken by something else (a scene going): out, and built afresh at the next opening.
            Plugin.Log.LogWarning("[preview] rouletteproto: its character's copy went: the window closes");
            _window.Leave();
            return;
        }
        if (!Checked(actor)) return;
        if (!actor.Framed && --_settle <= 0) Measure(actor);

        RunSteps(Time.unscaledTime);
        Keys();
    }

    internal void Late()
    {
        if (_studio == null || _pictureBox == null) return;

        // The picture is made at the size it is shown, once the window is laid out, and again when the screen changes.
        if (_studio.Texture == null || Screen.width != _screenW || Screen.height != _screenH)
        {
            _room = PreviewUi.OnScreen(_pictureBox);
            if (_studio.Fit(Mathf.RoundToInt(_room.width), Mathf.RoundToInt(_room.height)))
            {
                _screenW = Screen.width;
                _screenH = Screen.height;
                if (_picture.texture != _studio.Texture) _picture.texture = _studio.Texture;
                if (_drawingSince < 0f)
                {
                    _drawingSince = Time.unscaledTime;
                    Plugin.Log.LogInfo($"[preview] rouletteproto: the camera draws: {_studio.Describe()}");
                }
            }
        }

        // Until the character's first pose is measured, the camera looks where a person would stand there.
        var actor = Current;
        if (actor != null && actor.Alive)
        {
            if (actor.Framed) _studio.Aim(actor.Centre, actor.Extents, _yaw, _zoom);
            else _studio.Aim(actor.Root.transform.position + new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.9f, 0.6f), _yaw, _zoom);
        }

        float alpha = 0f;
        if (actor != null && actor.Framed && _revealAt >= 0f && _drawingSince >= 0f)
        {
            float from = _everShown ? _revealAt : Mathf.Max(_revealAt, _drawingSince + FirstDark);
            alpha = Mathf.Clamp01((Time.unscaledTime - from) / Fade);
            if (alpha > 0f) _everShown = true;
        }
        if (Mathf.Abs(_picture.color.a - alpha) > 0.001f) _picture.color = new Color(1f, 1f, 1f, alpha);
    }

    private void RunSteps(float now)
    {
        if (_steps.Count == 0) return;
        var due = new List<(float At, int Actor, Action Step)>();
        for (int i = _steps.Count - 1; i >= 0; i--)
        {
            if (_steps[i].At > now) continue;
            due.Add(_steps[i]);
            _steps.RemoveAt(i);
        }
        due.Sort((a, b) => a.At.CompareTo(b.At));
        foreach (var (_, actor, step) in due)
            if (actor == _current) step();
    }

    private void After(float seconds, Action step) => _steps.Add((Time.unscaledTime + seconds, _current, step));

    /// <summary>The character can take a move: its copy is there and its animator answered.</summary>
    private static bool Up(RevolverActor actor) => actor != null && actor.Alive && actor.Checked && actor.Broken == null;

    private void Keys()
    {
        // The moves by number.
        for (int i = 0; i < RevolverActs.All.Length; i++)
        {
            var number = RevolverActs.All[i].Number;
            if (number == KeyCode.None) continue;
            bool pad = number >= KeyCode.Alpha0 && number <= KeyCode.Alpha9 &&
                       Input.GetKeyDown(KeyCode.Keypad0 + (number - KeyCode.Alpha0));
            if (Input.GetKeyDown(number) || pad)
            {
                Play(i, "its key");
                return;
            }
        }

        // The list, as the previews' own list is worked.
        int move = Steer();
        if (move != 0)
        {
            _row = (_row + move + _rows.Count) % _rows.Count;
            Highlight();
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
            PreviewPad.Down(KeyCode.JoystickButton0))
        {
            Play(_row, "the list");
            return;
        }

        // The character.
        if (Input.GetKeyDown(KeyCode.Q) || PreviewPad.Down(KeyCode.JoystickButton4)) Pick(_current - 1, "its key");
        else if (Input.GetKeyDown(KeyCode.E) || PreviewPad.Down(KeyCode.JoystickButton5)) Pick(_current + 1, "its key");

        // Turning it, and bringing it nearer.
        float turn = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) turn += 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) turn -= 1f;
        if (turn == 0f) turn = -Stick();
        if (turn != 0f) _yaw = Wrap(_yaw + turn * TurnSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f));

        var mouse = Input.mousePosition;
        bool over = Over(mouse);
        if (Input.GetMouseButtonDown(0) && over)
        {
            _dragging = true;
            _dragX = mouse.x;
        }
        if (_dragging)
        {
            if (!Input.GetMouseButton(0)) _dragging = false;
            else
            {
                _yaw = Wrap(_yaw - (mouse.x - _dragX) * DragTurn);
                _dragX = mouse.x;
            }
        }
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0f && over) _zoom = Mathf.Clamp(_zoom * (1f - 0.1f * Mathf.Clamp(wheel, -3f, 3f)), 0.55f, 1.8f);
    }

    /// <summary>The pointer is over the picture (as last measured, in screen pixels).</summary>
    private bool Over(Vector3 mouse) =>
        _room.width > 0f && mouse.x >= _room.xMin && mouse.x <= _room.xMax && mouse.y >= _room.yMin && mouse.y <= _room.yMax;

    private static float Wrap(float degrees)
    {
        degrees %= 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }

    /// <summary>Up (-1) or down (1) this frame: the arrows, W and S, or a pad's stick (the game's Vertical axis) or its arrows, on their edge only.</summary>
    private int Steer()
    {
        float axis = 0f;
        if (!_noVertical)
        {
            try { axis = Input.GetAxisRaw("Vertical"); }
            catch { _noVertical = true; }
        }
        int dir = axis > 0.5f ? -1 : axis < -0.5f ? 1 : 0;
        if (dir == 0) dir = -PreviewPad.ArrowsY();   // the Vertical axis has the keys and the stick, not the pad's arrows
        bool edge = dir != _axisWas;
        _axisWas = dir;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return -1;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return 1;
        return edge ? dir : 0;
    }

    /// <summary>The stick sideways, through the game's Horizontal axis (the keys are read on their own), with a dead zone.</summary>
    private float Stick()
    {
        if (_noHorizontal) return 0f;
        float axis;
        try { axis = Input.GetAxisRaw("Horizontal"); }
        catch
        {
            _noHorizontal = true;
            return 0f;
        }
        return Mathf.Abs(axis) < 0.3f ? 0f : axis;
    }

    // ------------------------------------------------------------------ the moves

    private void Play(int index, string from)
    {
        if (index < 0 || index >= RevolverActs.All.Length) return;
        _row = index;
        Highlight();

        var actor = Current;
        if (!Up(actor)) return;
        var act = RevolverActs.All[index];

        // A move cuts the last one short: its waits go, and what it held for a while is let go.
        _steps.Clear();
        actor.Settle();
        _moves++;
        _lastMove = act.Label;
        SayMove();

        // After an arm or a death, every other move starts from a whole, living character again.
        if ((actor.ArmCut || actor.OneHanded || actor.Dead) && act.Move != RevolverMove.Die && act.Move != RevolverMove.Again)
            actor.Again();

        switch (act.Move)
        {
            case RevolverMove.Aim:
                actor.Aim(act.Seat);
                break;
            case RevolverMove.Fire:
            case RevolverMove.Click:
            {
                bool live = act.Move == RevolverMove.Fire;
                if (actor.HaveGun) Trigger(actor, live);
                else
                {
                    actor.Aim(actor.Direction);   // the gun out first: at the player's own head, as their table began
                    After(RevolverActs.AimFirst, () => Trigger(actor, live));
                }
                break;
            }
            case RevolverMove.Reload:
                if (actor.HaveGun) Reload(actor);
                else
                {
                    actor.Aim(actor.Direction);
                    After(RevolverActs.AimFirst, () => Reload(actor));
                }
                break;
            case RevolverMove.PutDown:
                if (actor.HaveGun)
                {
                    actor.PutDown(true);
                    After(RevolverActs.PutDownTime, () =>
                    {
                        actor.GunAway();
                        actor.PutDown(false);
                    });
                }
                break;
            case RevolverMove.Cover:
                actor.Cover(!actor.Covering);
                break;
            case RevolverMove.Arm:
                if (actor.Covering) Cut(actor);
                else
                {
                    actor.Cover(true);
                    After(RevolverActs.CoverFirst, () => Cut(actor));
                }
                break;
            case RevolverMove.Die:
                actor.Die();
                break;
            case RevolverMove.Again:
                actor.Again();
                break;
        }
        Plugin.Log.LogInfo($"[preview] rouletteproto: {actor.Label}: {act.Label}, from {from}");
    }

    /// <summary>The developers' trigger: cocked half a second after it is pressed, then a shot or an empty click.</summary>
    private void Trigger(RevolverActor actor, bool live)
    {
        actor.Cock(true);
        Sound(_cock);
        After(RevolverActs.CockTime, () =>
        {
            actor.Cock(false);
            if (!live)
            {
                Sound(_empty);
                return;
            }
            actor.Shoot(true);
            Sound(_shot);
            After(RevolverActs.FireTime, () => actor.Shoot(false));
        });
    }

    private void Reload(RevolverActor actor)
    {
        actor.Reloading(true);
        Sound(_reload);
        After(RevolverActs.ReloadTime, () => actor.Reloading(false));
    }

    private void Cut(RevolverActor actor)
    {
        actor.CutArm();
        After(RevolverActs.OneHandTime, actor.OneHand);
    }

    private void Sound(AudioClip clip)
    {
        if (_sound == null || clip == null) return;
        try { _sound.PlayOneShot(clip, 0.9f); }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[preview] rouletteproto: silent from now on, a sound would not play: {e.Message}");
            _sound = null;
        }
    }

    // ------------------------------------------------------------------ words

    private void SayWords()
    {
        _wordsIn = Words.Generation;
        var face = ModCanvas.TextFace;
        void Say(TextMeshProUGUI text, string words)
        {
            if (text == null) return;
            if (face != null && text.font != face) text.font = face;
            if (text.text != words) text.text = words;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var act = RevolverActs.All[i];
            Say(_rows[i].Number, act.NumberWords);
            Say(_rows[i].Words, Words.T(act.Label));
        }
        Say(_note, Words.T(RevolverWords.Note));
        if (face != null)
            foreach (var text in new[] { _nameLine, _actLine })
                if (text != null && text.font != face) text.font = face;
        SayCharacter();
        Highlight();
    }

    private void SayCharacter()
    {
        for (int i = 0; i < _names.Count; i++)
        {
            var (back, words) = _names[i];
            if (words == null) continue;
            string said = i < _actors.Count ? Words.T(_actors[i].Label) : "";
            if (words.text != said) words.text = said;
            bool lit = i == _current;
            if (back != null) back.color = lit ? RowLit : RowColour;
            words.color = lit ? PreviewUi.Gold : PreviewUi.Cream;
        }
        var actor = Current;
        if (_nameLine != null) _nameLine.text = actor != null ? Words.T(actor.Label) : "";
        SayMove();
    }

    private void SayMove()
    {
        if (_actLine != null) _actLine.text = string.IsNullOrEmpty(_lastMove) ? "" : Words.T(_lastMove);
    }

    private void Highlight()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var (back, mark, _, _) = _rows[i];
            bool lit = i == _row;
            if (back != null) back.color = lit ? RowLit : RowColour;
            if (mark != null && mark.activeSelf != lit) mark.SetActive(lit);
        }
    }

    // ------------------------------------------------------------------ close

    /// <summary>Its picture released and its timers dropped. The window takes the stage and the window's parts down after this.</summary>
    internal void Close()
    {
        _steps.Clear();
        try { _studio?.Dispose(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] rouletteproto: its picture could not be released: {e.Message}"); }
        _studio = null;
        try { if (_picture != null) _picture.texture = null; } catch { }
        if (_stage != null)
        {
            try { _stage.SetActive(false); } catch { }
        }
        RevolverCast.DropGunMetal();
        Plugin.Log.LogInfo($"[preview] rouletteproto: closed after {_frames} frame(s) and {_moves} move(s)");
        _actors.Clear();
        _current = -1;
    }

    // ------------------------------------------------------------------ the test driver

    internal string State()
    {
        var actor = Current;
        string who = actor == null ? "no character"
                   : $"{actor.Label} ({_current + 1} of {_actors.Count}), {(actor.Checked ? actor.Broken ?? "checked" : "not checked yet")}, " +
                     $"{(actor.Framed ? $"framed at {actor.Extents.y * 2f:0.00} m tall" : "not framed yet")}; says {actor.Says()}; pose {actor.Pose()}";
        return $"{who}; last move '{_lastMove}', {_moves} move(s), {_steps.Count} step(s) waiting; list row {_row + 1}; " +
               $"turned {_yaw:0} deg, zoom {_zoom:0.00}; {_studio?.Describe() ?? "no camera"}; picture shown {(_picture != null ? _picture.color.a : 0f):0.00}; " +
               $"sound {(_sound != null ? $"on ({Clips()} of 4 clips)" : "off")}";
    }

    /// <summary>
    /// The driver's <c>preview do</c>: only what a player can do here (a move, a character, turning,
    /// nearer, the list's keys) and two of the preview's own test helpers (the lights' strength, a
    /// check of every character's animator).
    /// </summary>
    internal string Drive(string line)
    {
        line = (line ?? "").Trim();
        int space = line.IndexOf(' ');
        string word = space < 0 ? line : line.Substring(0, space);
        string rest = space < 0 ? "" : line.Substring(space + 1).Trim();

        switch (word)
        {
            case "act":
            case "move":
            {
                int index = RevolverActs.Find(rest);
                if (index < 0) return $"no move '{rest}': 1-{RevolverActs.All.Length} or {string.Join(", ", Array.ConvertAll(RevolverActs.All, a => a.Key))}";
                if (!Up(Current)) return "the character is not ready yet";
                Play(index, "the test driver");
                return $"{Current?.Label}: {RevolverActs.All[index].Label}";
            }
            case "char":
            {
                if (_actors.Count == 0) return "no character";
                int index;
                if (rest == "next") index = _current + 1;
                else if (rest == "prev") index = _current - 1;
                else if (int.TryParse(rest, out int n) && n >= 1 && n <= _actors.Count) index = n - 1;
                else return $"char 1-{_actors.Count}, next or prev";
                Pick(index, "the test driver");
                return $"{Current?.Label} shown";
            }
            case "turn":
                if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw)) return "turn <degrees>";
                _yaw = Wrap(yaw);
                return $"turned {_yaw:0} deg";
            case "zoom":
                if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float zoom)) return "zoom <0.55-1.8>";
                _zoom = Mathf.Clamp(zoom, 0.55f, 1.8f);
                return $"zoom {_zoom:0.00}";
            case "light":
            {
                if (_studio == null) return "no camera";
                if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale)) return "light <times>";
                var actor = Current;
                _studio.Brightness(scale, actor != null && actor.Framed ? actor.Centre : RevolverStudio.Place);
                return $"lights x{_studio.LightScale:0.00}";
            }
            case "row":
            {
                if (!int.TryParse(rest, out int n) || n < 1 || n > _rows.Count) return $"row 1-{_rows.Count}";
                _row = n - 1;
                Highlight();
                return $"row {n}: {RevolverActs.All[_row].Label}";
            }
            case "press":
                if (!Up(Current)) return "the character is not ready yet";
                Play(_row, "the test driver's Enter");
                return $"pressed row {_row + 1}: {RevolverActs.All[_row].Label}";
            case "pose":
                return Current?.Pose() ?? "no character";
            case "check":
                return CheckAll();
        }
        return null;
    }

    /// <summary>Every character's animator asked for every value, state and layer the moves use (each shown for a moment).</summary>
    private string CheckAll()
    {
        var said = new List<string>();
        int was = _current;
        foreach (var actor in _actors.ToArray())
        {
            if (!actor.Alive) { said.Add($"{actor.Label}: gone"); continue; }
            bool on = actor.Root.activeSelf;
            if (!on) actor.Root.SetActive(true);
            string broken = actor.Checked ? actor.Broken : actor.Rig.isInitialized ? actor.Check() : "its animator is not up yet";
            said.Add($"{actor.Label}: {broken ?? "all there"}");
            if (!on && _actors.IndexOf(actor) != was) actor.Root.SetActive(false);
        }
        return string.Join("; ", said);
    }
}
