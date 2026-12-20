using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The previews' own test, never a player's: a moving picture and a line of words in a window, so
/// the entry, the list, the window, the way out, the menu's held input, the paused radio, the
/// storage and a preview that throws can all be tried in a test copy before any real preview is
/// built. It opens only in a copy the test kit started (its own LIARSBAR8P_DEV, never the config
/// file's developer setting), with <c>LIARSBAR8P_PREVIEWTEST=1</c> as well or after the driver's
/// <c>preview test on</c>, so no player can reach it.
///
/// The picture is built as the developers' arcade games build theirs: one uint a pixel,
/// 0xAABBGGRR, top row first, in one of the game's own arrays, so the same upload is proven. Its top
/// eight rows are red, so a picture the wrong way up shows at once.
/// </summary>
internal sealed class TestPreview : IPreview
{
    private const string Variable = "LIARSBAR8P_PREVIEWTEST";
    private const int Wide = 320, High = 180;

    private const uint Red = 0xFF2020E0u, Dark = 0xFF101418u, Light = 0xFF54D1FAu;

    private static bool? _wanted;

    private PreviewWindow _window;
    private PreviewPicture _picture;
    private Il2CppStructArray<uint> _pixels;
    private TextMeshProUGUI _words;
    private int _frames, _keys, _opens;
    private bool _throwNext;

    public string Id => "test";
    public string Title => "PREVIEW FRAMEWORK TEST";
    public string Blurb => "A developer test of the previews' window. Never shown to a player.";

    private static bool Wanted
    {
        get
        {
            if (_wanted == null)
            {
                string raw = null;
                try { raw = Environment.GetEnvironmentVariable(Variable); }
                catch { }
                _wanted = raw == "1" && Dev.FromHarness;
            }
            return _wanted.Value;
        }
    }

    public bool Available(out string why)
    {
        bool on = Wanted || (PreviewHub.TestSwitch && Dev.FromHarness);
        why = on ? null : $"a developer test only ({Variable}=1, or the driver's 'preview test on', in a copy the test kit started)";
        return on;
    }

    public void Open(PreviewWindow window)
    {
        _window = window;
        _frames = _keys = 0;

        var store = window.Store;
        _opens = store.GetInt("opens") + 1;
        store.Set("opens", _opens);

        window.HushMenuMusic();
        _pixels = new Il2CppStructArray<uint>(Wide * High);
        _picture = window.Picture(Wide, High, topRowFirst: true);
        _words = window.Label("test words", 24f, PreviewUi.Cream);
        PreviewUi.Hang(_words.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(1400f, 34f));
        Paint();
        Plugin.Log.LogInfo($"[preview] test: open (opened {_opens} time(s) on this copy)");
    }

    public void Frame()
    {
        if (_throwNext)
        {
            _throwNext = false;
            throw new InvalidOperationException("thrown on purpose by the test driver");
        }
        _frames++;
        if (Input.anyKeyDown) _keys++;
        Paint();
        if (_words != null)
            _words.text = $"frame {_frames}  -  keys {_keys}  -  opened {_opens} time(s)  -  {(_picture != null ? _picture.Describe() : "no picture")}";
    }

    public void Late() { }

    public void Close()
    {
        Plugin.Log.LogInfo($"[preview] test: closed after {_frames} frame(s), {_keys} key(s)");
        _window = null;
        _picture = null;
        _pixels = null;
        _words = null;
    }

    public string State() =>
        $"frames {_frames}, keys {_keys}, opened {_opens} time(s), picture {(_picture != null ? _picture.Describe() : "none")}, " +
        $"store {(_window != null ? _window.Store.Describe() : "-")}";

    public string Drive(string line)
    {
        switch (line)
        {
            case "leave": _window?.Leave(); return "asked to leave";
            case "pad start": if (_window != null) _window.PadLeave = PreviewWindow.PadKey.Start; return "START leaves";
            case "pad b": if (_window != null) _window.PadLeave = PreviewWindow.PadKey.B; return "B leaves";
            case "cursor on": if (_window != null) _window.LockCursor = true; return "the pointer is held";
            case "cursor off": if (_window != null) _window.LockCursor = false; return "the pointer is free";
            case "backing off": if (_window != null) _window.Backing = false; return "no backing";
            case "backing on": if (_window != null) _window.Backing = true; return "backing";
            case "throw": _throwNext = true; return "the next frame throws";
        }
        return null;
    }

    /// <summary>A checkerboard sliding sideways, top rows red: through the game's own pixel array, as the arcade games upload.</summary>
    private void Paint()
    {
        if (_picture == null || _pixels == null) return;
        int shift = _frames / 2;
        for (int y = 0; y < High; y++)
        {
            int row = y * Wide;
            for (int x = 0; x < Wide; x++)
                _pixels[row + x] = y < 8 ? Red : (((x + shift) / 20 + y / 20) & 1) == 0 ? Light : Dark;
        }
        _picture.Upload(_pixels);
    }
}
