using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using InputPad = UnityEngine.InputSystem.Gamepad;

namespace LiarsBar8P;

/// <summary>The window's part: the picking screen, the loading line, and the walk's own few words.</summary>
internal sealed partial class BarWalkRun
{
    private static readonly Color Plate = new(0.075f, 0.062f, 0.05f, 0.95f);
    private static readonly Color PlateLit = new(0.2f, 0.16f, 0.08f, 0.98f);

    private const float StatusSeconds = 3f, StatusFade = 0.6f;

    private RectTransform _picking;
    private TextMeshProUGUI _pickTitle, _pickNote, _snowNote, _padNote, _christmasWords, _halloweenWords, _loading, _status;
    private GameObject _statusBox;
    private Image _statusBack;
    private readonly List<(Image Back, TextMeshProUGUI Name, GameObject Mark)> _bars = new();
    private int _pick, _wordsIn = -1;
    private int _stickWas;
    private float _statusAt = -100f;

    // ------------------------------------------------------------------ building

    private void BuildPicking()
    {
        var content = _window.Content;
        float width = Mathf.Min(1440f, PreviewUi.Width - 140f);

        _picking = PreviewUi.Part("barwalk picking", content);
        PreviewUi.Stretch(_picking, 0f, 0f, 0f, 0f);

        _pickTitle = _window.Label("pick", 44f, PreviewUi.Gold, _picking);
        PreviewUi.Hang(_pickTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(width, 56f));
        _pickNote = _window.Label("note", 22f, PreviewUi.Cream, _picking, TextAlignmentOptions.Top, wrap: true);
        PreviewUi.Hang(_pickNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(width, 100f));

        const float gap = 30f;
        float each = (width - 3f * gap) / 4f;
        var row = PreviewUi.Part("bars", _picking);
        PreviewUi.Hang(row, new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(width, 150f));
        for (int i = 0; i < BarWalkBar.All.Length; i++)
        {
            int index = i;
            var plate = PreviewUi.Part($"bar {BarWalkBar.All[i].Id}", row);
            PreviewUi.Hang(plate, new Vector2(0f, 0.5f), new Vector2(i * (each + gap), 0f), new Vector2(each, 150f));
            var back = PreviewUi.Fill(plate, Plate, clicks: true);

            var name = _window.Label("name", 36f, PreviewUi.Cream, plate);
            PreviewUi.Hang(name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(each - 24f, 56f));
            name.text = BarWalkBar.All[i].Name;   // the lobby's own name, as it shows it in every language

            var key = _window.Label("key", 18f, PreviewUi.Faint, plate);
            PreviewUi.Hang(key.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(each - 24f, 26f));
            key.text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);

            var mark = PreviewUi.Part("mark", plate);
            mark.anchorMin = new Vector2(0f, 0f);
            mark.anchorMax = new Vector2(1f, 0f);
            mark.pivot = new Vector2(0.5f, 0f);
            mark.anchoredPosition = Vector2.zero;
            mark.sizeDelta = new Vector2(0f, 6f);
            PreviewUi.Fill(mark, PreviewUi.Gold, clicks: false);

            PreviewUi.ButtonOn(back, () => Pick(index, "a click"));
            _bars.Add((back, name, mark.gameObject));
        }

        var switches = PreviewUi.Part("switches", _picking);
        PreviewUi.Hang(switches, new Vector2(0.5f, 1f), new Vector2(0f, -410f), new Vector2(width, 64f));
        float half = (width - gap) / 2f;
        _christmasWords = Switch(switches, "christmas", 0f, half, () => Toggle(christmas: true, "a click"));
        _halloweenWords = Switch(switches, "halloween", half + gap, half, () => Toggle(christmas: false, "a click"));

        _snowNote = _window.Label("snow", 19f, PreviewUi.Faint, _picking);
        PreviewUi.Hang(_snowNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -490f), new Vector2(width, 30f));
        _padNote = _window.Label("pad", 19f, PreviewUi.Faint, _picking);
        PreviewUi.Hang(_padNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -526f), new Vector2(width, 30f));

        _loading = _window.Label("loading", 40f, PreviewUi.Gold, content);
        PreviewUi.Hang(_loading.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 60f));
        _loading.gameObject.SetActive(false);

        var box = PreviewUi.Part("status", content);
        PreviewUi.Hang(box, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(Mathf.Min(1100f, width), 46f));
        _statusBack = PreviewUi.Fill(box, PreviewUi.Strip, clicks: false);
        _status = _window.Label("status line", 24f, PreviewUi.Cream, box);
        PreviewUi.Stretch(_status.rectTransform, 16f, 4f, 16f, 4f);
        _statusBox = box.gameObject;
        _statusBox.SetActive(false);

        Highlight();
        SayWords();
    }

    private TextMeshProUGUI Switch(RectTransform row, string name, float x, float width, Action click)
    {
        var plate = PreviewUi.Part(name, row);
        PreviewUi.Hang(plate, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 64f));
        var back = PreviewUi.Fill(plate, Plate, clicks: true);
        PreviewUi.RuleOn(plate, top: false);
        var words = _window.Label("words", 24f, PreviewUi.Cream, plate);
        PreviewUi.Stretch(words.rectTransform, 14f, 6f, 14f, 6f);
        PreviewUi.ButtonOn(back, click);
        return words;
    }

    /// <summary>The picking screen's words, and the switches' state, in the game's language.</summary>
    private void SayWords()
    {
        _wordsIn = Words.Generation;
        Say(_pickTitle, Words.T(BarWalkWords.Pick));
        Say(_pickNote, Words.T(BarWalkWords.Note));
        Say(_snowNote, Words.T(BarWalkWords.Snow));
        Say(_padNote, Words.T(BarWalkWords.Pad));
        Say(_christmasWords, Switched(true));
        Say(_halloweenWords, Switched(false));
        Say(_loading, Words.T(BarWalkWords.Loading));
        Say(_status, StatusWords());
        _window.SetHint(_phase == Phase.Walking ? BarWalkWords.WalkHint : _phase == Phase.Picking ? BarWalkWords.PickHint : null);
    }

    private static void Say(TextMeshProUGUI text, string words)
    {
        if (text != null && text.text != words) text.text = words;
    }

    private string Switched(bool christmas) =>
        Words.F(christmas ? BarWalkWords.Christmas : BarWalkWords.Halloween,
                Words.T((christmas ? _christmas : _halloween) ? BarWalkWords.On : BarWalkWords.Off));

    private string StatusWords() => Switched(true) + "     " + Switched(false);

    private void Highlight()
    {
        for (int i = 0; i < _bars.Count; i++)
        {
            var (back, name, mark) = _bars[i];
            bool lit = i == _pick;
            if (back != null) back.color = lit ? PlateLit : Plate;
            if (name != null) name.color = lit ? PreviewUi.Gold : PreviewUi.Cream;
            if (mark != null && mark.activeSelf != lit) mark.SetActive(lit);
        }
    }

    private void ShowLoading()
    {
        if (_picking != null) _picking.gameObject.SetActive(false);
        if (_loading != null) _loading.gameObject.SetActive(true);
        _window.SetHint(null);
    }

    /// <summary>The picking screen and the loading line away; the hint and the pointer for walking.</summary>
    private void ShowWalking()
    {
        if (_picking != null) _picking.gameObject.SetActive(false);
        if (_loading != null) _loading.gameObject.SetActive(false);
        _window.SetHint(BarWalkWords.WalkHint);
        _window.LockCursor = true;
        Status();
    }

    private void DropPicking()
    {
        _bars.Clear();
        _picking = null;
        _pickTitle = _pickNote = _snowNote = _padNote = _christmasWords = _halloweenWords = _loading = _status = null;
        _statusBox = null;   // all under the window's content: the window destroys them
        _statusBack = null;
    }

    // ------------------------------------------------------------------ picking

    /// <summary>Every frame on the picking screen: the keyboard and a pad, as the mouse uses the plates.</summary>
    private void PickFrame()
    {
        for (int i = 0; i < BarWalkBar.All.Length; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                Pick(i, "its key");
                return;
            }

        var pad = InputPad.current;
        int move = 0;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) move = -1;
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) move = 1;
        if (pad != null)
        {
            if (pad.dpad.left.wasPressedThisFrame) move = -1;
            else if (pad.dpad.right.wasPressedThisFrame) move = 1;

            // The stick on its edge only, so one push is one step.
            float x = pad.leftStick.ReadValue().x;
            int dir = x < -0.5f ? -1 : x > 0.5f ? 1 : 0;
            if (dir != _stickWas && dir != 0) move = dir;
            _stickWas = dir;
        }
        if (move != 0)
        {
            _pick = (_pick + move + BarWalkBar.All.Length) % BarWalkBar.All.Length;
            Highlight();
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
            (pad != null && pad.buttonSouth.wasPressedThisFrame))
        {
            Pick(_pick, "the keyboard or a pad");
            return;
        }

        SwitchKeys(pad);
    }

    /// <summary>A bar picked. Also from a plate's click, which the game's own event system calls: never throws.</summary>
    private void Pick(int index, string how)
    {
        try
        {
            if (_phase != Phase.Picking) return;
            Plugin.Log.LogInfo($"[preview] barwalk: {BarWalkBar.All[index].Id} picked by {how}");
            Load(index);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[preview] barwalk: picking a bar failed: {Short(e)}");
            BarWalkSession.AskLeave("picking a bar failed");
        }
    }

    /// <summary>C and H, or a pad's X and Y: the two switches, on the picking screen and while walking.</summary>
    private void SwitchKeys(InputPad pad)
    {
        if (Input.GetKeyDown(KeyCode.C) || (pad != null && pad.buttonWest.wasPressedThisFrame)) Toggle(christmas: true, "its key");
        if (Input.GetKeyDown(KeyCode.H) || (pad != null && pad.buttonNorth.wasPressedThisFrame)) Toggle(christmas: false, "its key");
    }

    /// <summary>One of the switches flipped: kept for next time, said on the screen, and in the bar at once while walking. Never throws (a click calls it).</summary>
    private void Toggle(bool christmas, string how)
    {
        try { Flip(christmas, how); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] barwalk: a switch failed: {Short(e)}"); }
    }

    private void Flip(bool christmas, string how)
    {
        if (christmas) _christmas = !_christmas;
        else _halloween = !_halloween;
        var store = _window.Store;
        store.Set("christmas", _christmas);
        store.Set("halloween", _halloween);
        Say(_christmasWords, Switched(true));
        Say(_halloweenWords, Switched(false));
        if (_phase == Phase.Walking) Dress();
        Status();
        Plugin.Log.LogInfo($"[preview] barwalk: {(christmas ? "christmas" : "halloween")} {OnOff(christmas ? _christmas : _halloween)} by {how}" +
                           (_phase == Phase.Walking ? $" ({(christmas ? _christmasParts : _halloweenParts).Count} part(s) in the bar)" : ""));
    }

    // ------------------------------------------------------------------ walking

    /// <summary>The switches while walking.</summary>
    private void Keys() => SwitchKeys(InputPad.current);

    /// <summary>The switches' line for a few seconds after arriving or flipping one.</summary>
    private void Status()
    {
        if (_phase != Phase.Walking || _status == null) return;
        Say(_status, StatusWords());
        _statusAt = Time.unscaledTime;
        if (_statusBox != null && !_statusBox.activeSelf) _statusBox.SetActive(true);
        StatusFrame();
    }

    private void StatusFrame()
    {
        if (_statusBox == null || !_statusBox.activeSelf) return;
        float age = Time.unscaledTime - _statusAt;
        if (age >= StatusSeconds + StatusFade)
        {
            _statusBox.SetActive(false);
            return;
        }
        float alpha = age <= StatusSeconds ? 1f : 1f - (age - StatusSeconds) / StatusFade;
        if (_status != null) _status.alpha = alpha;
        if (_statusBack != null)
        {
            var colour = PreviewUi.Strip;
            colour.a *= alpha;
            _statusBack.color = colour;
        }
    }
}
