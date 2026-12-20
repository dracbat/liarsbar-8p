using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The window one preview runs in: the whole screen, dark, with the preview's name and its line at
/// the top, the way out at the bottom, and between them <see cref="Content"/>, where the preview
/// draws. The hub makes it (<see cref="PreviewHub"/>), hands it to <see cref="IPreview.Open"/>, and
/// takes it down again, with everything listed under <see cref="IPreview.Close"/>.
///
/// <b>Three layers</b> on the mod's canvas, so they read the same at any screen size and nothing
/// can come between them: the backing and <see cref="Content"/> at <see cref="BackOrder"/>, a
/// preview's own canvas, if it makes one, at <see cref="OwnCanvasOrder"/>, and the name and the way
/// out at <see cref="ChromeOrder"/>, over everything, so the label that says whose content this is
/// is always on the screen. The backing takes every click, so nothing of the menu underneath can be
/// clicked through it.
///
/// <b>The way out</b> is ESC, a pad's B (or its START, for a preview that uses B itself:
/// <see cref="PadLeave"/>), a click on the line that says so, or <see cref="Leave"/> from the
/// preview itself, such as its own EXIT. The hub reads them each frame before the preview's
/// <see cref="IPreview.Frame"/>.
/// </summary>
internal sealed class PreviewWindow
{
    // Every word a player sees from the window. A preview's title and line are its own.
    private const string TitleWords = "{0} (PREVIEW)";
    private const string LeaveB = "ESC / B TO LEAVE";
    private const string LeaveStart = "ESC / START TO LEAVE";

    /// <summary>The backing and <see cref="Content"/>: over the mod's own lines (30000) and the game's menu.</summary>
    internal const int BackOrder = 30100;

    /// <summary>
    /// For a preview that makes a canvas of its own (Screen Space Overlay): its sortingOrder, over
    /// the backing and under the window's name and way out. Keep what matters inside <see cref="ContentPixels"/>.
    /// </summary>
    internal const int OwnCanvasOrder = 30110;

    /// <summary>The name, the line and the way out, over everything.</summary>
    internal const int ChromeOrder = 30120;

    private const float HeaderHeight = 104f;
    private const float FooterHeight = 46f;
    private const float HintWidth = 900f;
    private const float Gap = 10f;
    private const float Side = 40f;

    /// <summary>Which of a pad's buttons leaves, beside ESC.</summary>
    internal enum PadKey { B, Start }

    private readonly RectTransform _back, _chrome;
    private readonly Image _shade;
    private readonly TextMeshProUGUI _title, _blurb, _hint;
    private readonly List<PreviewPicture> _pictures = new();
    private readonly List<GameObject> _owned = new();
    private PadKey _padLeave = PadKey.B;
    private string _extraHint;
    private int _wordsIn;
    private bool _cursorTaken, _hushed, _gone;
    private int _screenW, _screenH;

    /// <summary>The preview this window is for.</summary>
    internal IPreview Preview { get; }

    /// <summary>
    /// Where the preview draws: the screen between the window's name and its way out, in the mod's
    /// canvas units (1080 is the screen's height). Put anything under it; it all goes with the window.
    /// </summary>
    internal RectTransform Content { get; }

    /// <summary>The frame the window opened in: the key that opened it belongs to that frame.</summary>
    internal int OpenedFrame { get; }

    /// <summary>The preview's own storage (<see cref="PreviewStore"/>), saved as the window closes.</summary>
    internal PreviewStore Store => PreviewStore.For(Preview.Id);

    /// <summary>The preview asked to close (<see cref="Leave"/>). The hub closes it before its next frame.</summary>
    internal bool LeaveAsked { get; private set; }

    /// <summary>Close the window at the next frame: for the preview's own way out, such as its EXIT.</summary>
    internal void Leave() => LeaveAsked = true;

    /// <summary>Which pad button leaves beside ESC: B (the default), or START for a preview that uses B itself.</summary>
    internal PadKey PadLeave
    {
        get => _padLeave;
        set { _padLeave = value; SayHint(); }
    }

    /// <summary>
    /// While set, the mouse pointer is hidden and held in the middle of the window, for a preview
    /// aimed with the mouse. Set again every frame after the game's own Update (the main menu shows
    /// the pointer every frame), and given back as the window closes.
    /// </summary>
    internal bool LockCursor { get; set; }

    /// <summary>
    /// The dark backing over the menu. On by default; only a preview that has loaded its own scene
    /// (<see cref="IPreview.Scenes"/>) turns it off, once that scene is up, to show it.
    /// </summary>
    internal bool Backing
    {
        get => _shade != null && _shade.gameObject.activeSelf;
        set { if (_shade != null && _shade.gameObject.activeSelf != value) _shade.gameObject.SetActive(value); }
    }

    /// <summary>
    /// <see cref="Content"/> on the screen, in pixels from the bottom left: for a preview with a canvas
    /// or a camera of its own.
    /// </summary>
    internal Rect ContentPixels => Content != null ? PreviewUi.OnScreen(Content) : new Rect(0f, 0f, Screen.width, Screen.height);

    /// <summary>
    /// A few words of the preview's own before the way out at the bottom ("P / SELECT: PAUSE"), in
    /// English through <see cref="Words.T"/>, or null for none.
    /// </summary>
    internal void SetHint(string english)
    {
        _extraHint = english;
        SayHint();
    }

    /// <summary>
    /// Pause the main menu's radio while this window is open, for a preview with sound of its own.
    /// It plays on from where it was as the window closes. Nothing if the radio is not playing.
    /// </summary>
    internal void HushMenuMusic()
    {
        if (_hushed) return;
        _hushed = PreviewSound.Hush();
    }

    /// <summary>
    /// A picture of <paramref name="width"/> x <paramref name="height"/> pixels in the middle of
    /// <see cref="Content"/>, at the largest whole number of screen pixels a pixel that fits, kept so
    /// as the screen changes size. <paramref name="topRowFirst"/>: its pixel data starts with the top
    /// row (the developers' arcade canvases do), so the picture is turned the right way up.
    /// </summary>
    internal PreviewPicture Picture(int width, int height, bool topRowFirst = true)
    {
        var picture = PreviewPicture.Make(Content, width, height, topRowFirst);
        _pictures.Add(picture);
        picture.Fit(ContentPixels, PreviewUi.Scale);
        return picture;
    }

    /// <summary>Words in the game's face under <paramref name="parent"/> (<see cref="Content"/> when null). They go with the window.</summary>
    internal TextMeshProUGUI Label(string name, float size, Color colour, Transform parent = null,
                                   TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false) =>
        PreviewUi.Text(name, parent != null ? parent : Content, size, colour, align, wrap);

    /// <summary>
    /// A root object the preview made outside the window (its own canvas, a stand-in in the scene):
    /// destroyed with the window, after <see cref="IPreview.Close"/>, if it is still there.
    /// </summary>
    internal void Own(GameObject made)
    {
        if (made != null) _owned.Add(made);
    }

    // ------------------------------------------------------------------ the hub's side

    private PreviewWindow(IPreview preview, RectTransform back, RectTransform content, Image shade,
                          RectTransform chrome, TextMeshProUGUI title, TextMeshProUGUI blurb, TextMeshProUGUI hint)
    {
        Preview = preview;
        _back = back;
        Content = content;
        _shade = shade;
        _chrome = chrome;
        _title = title;
        _blurb = blurb;
        _hint = hint;
        OpenedFrame = Time.frameCount;
        _screenW = _screenH = -1;   // the pictures are fitted again at the first Late, once everything is laid out
    }

    /// <summary>The window for <paramref name="preview"/>, up, or null when the mod's canvas is not.</summary>
    internal static PreviewWindow Make(IPreview preview)
    {
        var back = PreviewUi.Layer("LB8P_PreviewWindow", BackOrder, clicks: true);
        if (back == null) return null;
        RectTransform chrome = null;
        try
        {
            // The backing first, so everything after it draws over it and it takes every click nothing else takes.
            var shadeBox = PreviewUi.Part("backing", back);
            PreviewUi.Stretch(shadeBox, 0f, 0f, 0f, 0f);
            var shade = PreviewUi.Fill(shadeBox, PreviewUi.Shade, clicks: true);

            var content = PreviewUi.Part("content", back);
            PreviewUi.Stretch(content, Side, HeaderHeight + Gap, Side, FooterHeight + Gap);

            chrome = PreviewUi.Layer("LB8P_PreviewChrome", ChromeOrder, clicks: true);
            if (chrome == null) throw new InvalidOperationException("the mod's canvas went");

            var header = PreviewUi.Part("header", chrome);
            PreviewUi.Hang(header, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, HeaderHeight));
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            PreviewUi.Fill(header, PreviewUi.Strip, clicks: false);
            PreviewUi.RuleOn(header, top: false);

            var title = PreviewUi.Text("title", header, 38f, PreviewUi.Gold);
            PreviewUi.Hang(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(0f, 50f));
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.sizeDelta = new Vector2(-2f * Side, 50f);

            var blurb = PreviewUi.Text("line", header, 21f, PreviewUi.Cream);
            PreviewUi.Hang(blurb.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(0f, 32f));
            blurb.rectTransform.anchorMin = new Vector2(0f, 1f);
            blurb.rectTransform.anchorMax = new Vector2(1f, 1f);
            blurb.rectTransform.sizeDelta = new Vector2(-2f * Side, 32f);

            var footer = PreviewUi.Part("footer", chrome);
            PreviewUi.Hang(footer, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, FooterHeight));
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            PreviewUi.Fill(footer, PreviewUi.Strip, clicks: false);
            PreviewUi.RuleOn(footer, top: true);

            // Only its own words take the click, not the whole strip.
            var hint = PreviewUi.Text("leave", footer, 22f, PreviewUi.Cream);
            PreviewUi.Hang(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f),
                           new Vector2(Mathf.Min(HintWidth, PreviewUi.Width - 2f * Side), FooterHeight - 8f));

            var window = new PreviewWindow(preview, back, content, shade, chrome, title, blurb, hint);
            PreviewUi.ButtonOn(hint, window.Leave);
            window.SayWords();
            return window;
        }
        catch
        {
            if (chrome != null) UnityEngine.Object.Destroy(chrome.gameObject);
            UnityEngine.Object.Destroy(back.gameObject);
            throw;
        }
    }

    /// <summary>Its words again, in the game's language: when it opens and when the language changes.</summary>
    private void SayWords()
    {
        _wordsIn = Words.Generation;
        var face = ModCanvas.TextFace;
        foreach (var text in new[] { _title, _blurb, _hint })
            if (text != null && face != null && text.font != face) text.font = face;
        if (_title != null) _title.text = Words.F(TitleWords, Words.T(Preview.Title));
        if (_blurb != null) _blurb.text = Words.T(Preview.Blurb);
        SayHint();
    }

    private void SayHint()
    {
        if (_hint == null) return;
        string leave = Words.T(_padLeave == PadKey.Start ? LeaveStart : LeaveB);
        _hint.text = string.IsNullOrEmpty(_extraHint) ? leave : Words.T(_extraHint) + "      " + leave;
    }

    /// <summary>The window's parts are all still there: a scene change or the mod's canvas failing takes them.</summary>
    internal bool Whole => !_gone && _back != null && _chrome != null && Content != null;

    /// <summary>ESC, or the pad's leave button (by its place on the pad: <see cref="PreviewPad"/>), this frame.</summary>
    internal bool LeaveKey() =>
        Input.GetKeyDown(KeyCode.Escape) ||
        PreviewPad.Down(_padLeave == PadKey.Start ? KeyCode.JoystickButton7 : KeyCode.JoystickButton1);

    /// <summary>From the hub every frame, after the preview's own Late: the pointer, the words, the pictures' fit.</summary>
    internal void Late()
    {
        if (_gone) return;
        if (_wordsIn != Words.Generation) SayWords();

        if (LockCursor && Application.isFocused)
        {
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible) Cursor.visible = false;
            _cursorTaken = true;
        }
        else if (_cursorTaken && !LockCursor) GiveCursorBack();

        if (Screen.width != _screenW || Screen.height != _screenH)
        {
            _screenW = Screen.width;
            _screenH = Screen.height;
            var room = ContentPixels;
            float scale = PreviewUi.Scale;
            foreach (var picture in _pictures) picture.Fit(room, scale);
        }
    }

    private void GiveCursorBack()
    {
        _cursorTaken = false;
        try
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        catch { /* the menu shows it again itself on its next frame */ }
    }

    /// <summary>Down, with everything it holds: after the preview's own Close. Never throws.</summary>
    internal void Destroy()
    {
        if (_gone) return;
        _gone = true;
        if (_cursorTaken) GiveCursorBack();
        if (_hushed) { _hushed = false; PreviewSound.Unhush(); }

        foreach (var picture in _pictures)
        {
            try { picture.Destroy(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] a picture could not be put away: {e.Message}"); }
        }
        _pictures.Clear();

        foreach (var made in _owned)
        {
            try { if (made != null) UnityEngine.Object.Destroy(made); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] something a preview made could not be put away: {e.Message}"); }
        }
        _owned.Clear();

        try { if (_chrome != null) UnityEngine.Object.Destroy(_chrome.gameObject); } catch { }
        try { if (_back != null) UnityEngine.Object.Destroy(_back.gameObject); } catch { }
    }

    /// <summary>For the test driver: where it is and what it holds.</summary>
    internal string Describe()
    {
        var room = ContentPixels;
        var scales = new List<string>();
        foreach (var picture in _pictures) scales.Add($"{picture.Width}x{picture.Height} at {picture.Describe()}");
        return $"{Preview.Id} open since frame {OpenedFrame}; content {room.width:0}x{room.height:0} px at ({room.x:0},{room.y:0}); " +
               $"pictures: {(scales.Count > 0 ? string.Join(", ", scales) : "none")}; leave: ESC or pad {_padLeave}; " +
               $"pointer held {LockCursor}; radio paused by it {_hushed}; backing {Backing}";
    }
}

/// <summary>
/// A preview's picture: a texture of the preview's own pixels on the window, crisp, the right way
/// up, at a whole number of screen pixels a pixel. For the developers' arcade games, which draw
/// each frame into an array of 32-bit pixels (0xAABBGGRR, which is RGBA32 byte for byte).
/// </summary>
internal sealed class PreviewPicture
{
    internal int Width { get; }
    internal int Height { get; }

    /// <summary>The texture shown (RGBA32, point filtered, clamped). The window destroys it.</summary>
    internal Texture2D Texture { get; private set; }

    /// <summary>What shows it, under the window's <see cref="PreviewWindow.Content"/>.</summary>
    internal RawImage Image { get; private set; }

    /// <summary>Screen pixels a picture pixel, or 0 when the room is smaller than the picture and it is shrunk to fit.</summary>
    internal int PixelSize { get; private set; }

    private PreviewPicture(int width, int height)
    {
        Width = width;
        Height = height;
    }

    internal static PreviewPicture Make(RectTransform parent, int width, int height, bool topRowFirst)
    {
        if (width <= 0 || height <= 0 || width > 4096 || height > 4096) throw new ArgumentException($"no picture is {width}x{height}");

        var picture = new PreviewPicture(width, height);
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        try
        {
            var box = PreviewUi.Part("picture", parent);
            PreviewUi.Hang(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            var image = box.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            // Texture data starts with the bottom row; a canvas that starts with the top one is shown flipped back.
            image.uvRect = topRowFirst ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            picture.Texture = texture;
            picture.Image = image;
            return picture;
        }
        catch
        {
            UnityEngine.Object.Destroy(texture);
            throw;
        }
    }

    /// <summary>A whole frame of pixels from native memory: <see cref="Width"/> x <see cref="Height"/> x 4 bytes, RGBA32.</summary>
    internal void Upload(IntPtr data, int bytes)
    {
        if (Texture == null) return;
        if (data == IntPtr.Zero || bytes != Width * Height * 4)
            throw new ArgumentException($"a {Width}x{Height} picture takes {Width * Height * 4} bytes, not {bytes}");
        Texture.LoadRawTextureData(data, bytes);
        Texture.Apply(false, false);
    }

    /// <summary>
    /// A whole frame from one of the game's own pixel arrays (one uint a pixel, 0xAABBGGRR), read in
    /// place: the array's elements start four pointers into it (its header, bounds and length).
    /// </summary>
    internal void Upload(Il2CppStructArray<uint> pixels)
    {
        if (pixels == null || pixels.Length != Width * Height)
            throw new ArgumentException($"a {Width}x{Height} picture takes {Width * Height} pixels, not {(pixels == null ? 0 : pixels.Length)}");
        Upload(IntPtr.Add(pixels.Pointer, 4 * IntPtr.Size), Width * Height * 4);
    }

    /// <summary>Sized for <paramref name="room"/> (screen pixels) on a canvas of <paramref name="scale"/> pixels a unit.</summary>
    internal void Fit(Rect room, float scale)
    {
        if (Image == null || scale <= 0f) return;
        float across = room.width / Width, down = room.height / Height;
        int whole = Mathf.FloorToInt(Mathf.Min(across, down));
        float pixel = whole >= 1 ? whole : Mathf.Min(across, down);
        PixelSize = whole >= 1 ? whole : 0;
        Image.rectTransform.sizeDelta = new Vector2(Width * pixel / scale, Height * pixel / scale);
    }

    internal string Describe() => PixelSize > 0 ? $"{PixelSize}x" : "shrunk to fit";

    internal void Destroy()
    {
        if (Texture != null) UnityEngine.Object.Destroy(Texture);
        Texture = null;
        Image = null;
    }
}
