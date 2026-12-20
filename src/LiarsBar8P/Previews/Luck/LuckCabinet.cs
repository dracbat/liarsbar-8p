using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The slot machine's cabinet, drawn by FULLY LOADED on the preview's window, because the developers'
/// machine itself does not ship: a lacquered body with a brass trim, the sign's bezel at the top (the
/// developers' own sign is shown in it), the reel window with its three reels and the middle line, the
/// lever on its right side, the ledge with the two buttons (green keeps, red doubles, as on their
/// machine), the line under it that says what is going on, and, for double or nothing, a revolver's
/// cylinder over the reels.
///
/// It only draws: <see cref="LuckMachine"/> moves its parts. Everything is under the window's
/// <see cref="PreviewWindow.Content"/> and goes with it. The layout is in the mod canvas's units, 1080
/// to the screen's height, from the middle of the window's room (910 units tall): the machine in the
/// middle, the developers' countdown under it on its own canvas, and the credit line at the bottom.
/// </summary>
internal sealed class LuckCabinet
{
    // ------------------------------------------------------------------ the layout (units from the middle of the room)

    // From the top: the body's top at 450, the sign's bezel (room for the developers' sign at four
    // screen pixels a lamp at 1080 lines), the reel window, the ledge, the body's bottom at -184; then
    // the line under the machine, the developers' countdown under that, and the credit line at the
    // bottom of the room (-455).
    internal const float SignY = 334f;
    private const float SignW = 424f, SignH = 204f;
    /// <summary>The most room the developers' sign may take inside its bezel.</summary>
    internal const float SignRoomW = 404f, SignRoomH = 196f;

    internal const float ReelsY = 66f;
    private const float ReelW = 140f, ReelH = 270f, ReelGap = 12f;
    private const float FrameW = 3f * ReelW + 2f * ReelGap + 38f, FrameH = ReelH + 22f;

    private const float BodyY = 133f, BodyW = 578f, BodyH = 634f;
    private const float LedgeY = -134f;
    private const float ButtonX = 128f, ButtonW = 232f, ButtonH = 60f;

    internal const float LeverX = 336f;
    internal const float LeverHubY = 40f;
    internal const float KnobRestY = 200f, KnobCaughtY = 60f;
    private const float KnobSize = 52f;

    internal const float StatusY = -214f;
    private const float CreditY = -430f;

    /// <summary>Where the developers' countdown's top goes, in units from the middle of the room: just under the line under the machine.</summary>
    internal const float CountdownTop = StatusY - 24f;

    private const float CylinderRadius = 64f;

    // ------------------------------------------------------------------ the colours

    private static readonly Color Lacquer = new(0.30f, 0.05f, 0.06f, 1f);
    private static readonly Color LedgeColour = new(0.19f, 0.03f, 0.04f, 1f);
    private static readonly Color Brass = new(0.86f, 0.66f, 0.30f, 1f);
    private static readonly Color DarkBrass = new(0.50f, 0.36f, 0.12f, 1f);
    private static readonly Color Bezel = new(0.035f, 0.03f, 0.03f, 1f);
    private static readonly Color Ivory = new(0.94f, 0.90f, 0.80f, 1f);
    private static readonly Color LineRed = new(0.86f, 0.14f, 0.12f, 1f);
    private static readonly Color Steel = new(0.66f, 0.69f, 0.73f, 1f);
    private static readonly Color DarkSteel = new(0.22f, 0.24f, 0.27f, 1f);
    private static readonly Color KnobRed = new(0.80f, 0.08f, 0.08f, 1f);
    private static readonly Color Copper = new(0.78f, 0.42f, 0.20f, 1f);

    internal static readonly Color KeepLit = new(0.24f, 0.80f, 0.38f, 1f);
    internal static readonly Color KeepDark = new(0.07f, 0.20f, 0.10f, 1f);
    internal static readonly Color DoubleLit = new(0.93f, 0.22f, 0.17f, 1f);
    internal static readonly Color DoubleDark = new(0.25f, 0.06f, 0.05f, 1f);
    internal static readonly Color LabelLit = new(0.06f, 0.05f, 0.04f, 1f);
    internal static readonly Color LabelDark = new(0.95f, 0.92f, 0.82f, 0.55f);

    // ------------------------------------------------------------------ the parts the machine moves

    internal RectTransform Root { get; private set; }

    internal RawImage Sign { get; private set; }
    internal RawImage SignDots { get; private set; }
    internal TextMeshProUGUI NoSign { get; private set; }

    internal RectTransform[] ReelBoxes { get; } = new RectTransform[3];
    internal RectTransform ReelWindow { get; private set; }
    private readonly Image[] _shades = new Image[3];

    internal Image Payline { get; private set; }
    internal CanvasGroup Tease { get; private set; }

    internal RectTransform Knob { get; private set; }
    internal RectTransform Shaft { get; private set; }
    internal RectTransform LeverGrab { get; private set; }

    internal Image KeepButton { get; private set; }
    internal Image DoubleButton { get; private set; }
    internal Button KeepPress { get; private set; }
    internal Button DoublePress { get; private set; }
    internal TextMeshProUGUI KeepLabel { get; private set; }
    internal TextMeshProUGUI DoubleLabel { get; private set; }
    internal TextMeshProUGUI KeepKeys { get; private set; }
    internal TextMeshProUGUI DoubleKeys { get; private set; }

    internal TextMeshProUGUI Status { get; private set; }
    internal TextMeshProUGUI Credit { get; private set; }

    internal CanvasGroup Gamble { get; private set; }
    internal RectTransform Cylinder { get; private set; }
    internal Image[] Bullets { get; } = new Image[6];
    internal Image Flash { get; private set; }

    private LuckArt _art;
    private PreviewWindow _window;

    private LuckCabinet() { }

    /// <summary>The whole cabinet, on the window. The buttons do <paramref name="keep"/> and <paramref name="dbl"/> when clicked.</summary>
    internal static LuckCabinet Build(PreviewWindow window, LuckArt art, Action keep, Action dbl)
    {
        var c = new LuckCabinet { _art = art, _window = window };

        var root = PreviewUi.Part("LuckMachine", window.Content);
        PreviewUi.Stretch(root, 0f, 0f, 0f, 0f);
        c.Root = root;

        // The body, its brass trim showing round it.
        c.Box("trim", root, new Vector2(0f, BodyY), new Vector2(BodyW + 8f, BodyH + 8f), Brass, art.Round, 0.5f);
        c.Box("body", root, new Vector2(0f, BodyY), new Vector2(BodyW, BodyH), Lacquer, art.Round, 0.5f);

        // The sign's bezel, and the sign in it (its texture is the developers' own, set by the machine).
        c.Box("sign rim", root, new Vector2(0f, SignY), new Vector2(SignW + 8f, SignH + 8f), DarkBrass, art.Round, 1f);
        c.Box("sign bezel", root, new Vector2(0f, SignY), new Vector2(SignW, SignH), Bezel, art.Round, 1f);
        c.Sign = c.Raw("sign", root, new Vector2(0f, SignY), new Vector2(384f, 192f));
        c.SignDots = c.Raw("sign dots", root, new Vector2(0f, SignY), new Vector2(384f, 192f));
        c.SignDots.uvRect = new Rect(0f, 0f, 96f, 48f);
        c.SignDots.enabled = false;
        c.NoSign = window.Label("no sign", 44f, PreviewUi.Gold, root);
        PreviewUi.Hang(c.NoSign.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, SignY), new Vector2(SignRoomW, 80f));
        c.NoSign.gameObject.SetActive(false);

        // The reel window: three reels in a dark frame (the middle line goes over them once they have their symbols).
        c.Box("reel rim", root, new Vector2(0f, ReelsY), new Vector2(FrameW + 8f, FrameH + 8f), DarkBrass, art.Round, 1f);
        var frame = c.Box("reel window", root, new Vector2(0f, ReelsY), new Vector2(FrameW, FrameH), Bezel, art.Round, 1f);
        c.ReelWindow = frame.rectTransform;
        for (int i = 0; i < 3; i++)
        {
            var reel = c.Box("reel" + i, root, new Vector2((i - 1) * (ReelW + ReelGap), ReelsY), new Vector2(ReelW, ReelH), Ivory, null, 1f);
            reel.gameObject.AddComponent<RectMask2D>();
            c.ReelBoxes[i] = reel.rectTransform;
        }

        // The lever on the cabinet's right side: its slot, the hub it turns on, the shaft and the knob.
        c.Box("lever mount", root, new Vector2(BodyW / 2f + 14f, LeverHubY), new Vector2(46f, 46f), DarkBrass, art.Round, 1f);
        c.Box("lever slot", root, new Vector2(LeverX, (KnobRestY + LeverHubY) / 2f + 8f), new Vector2(24f, KnobRestY - LeverHubY + 30f), Bezel, art.Round, 1f);
        c.Shaft = c.Box("lever shaft", root, new Vector2(LeverX, (KnobRestY + LeverHubY) / 2f), new Vector2(12f, KnobRestY - LeverHubY), Steel, null, 1f).rectTransform;
        c.Box("lever hub", root, new Vector2(LeverX, LeverHubY), new Vector2(60f, 60f), DarkSteel, art.Disc, 1f);
        c.Box("lever hub cap", root, new Vector2(LeverX, LeverHubY), new Vector2(26f, 26f), Steel, art.Disc, 1f);
        var knob = c.Box("lever knob", root, new Vector2(LeverX, KnobRestY), new Vector2(KnobSize, KnobSize), KnobRed, art.Disc, 1f);
        c.Knob = knob.rectTransform;
        c.Box("lever knob shine", c.Knob, new Vector2(-9f, 10f), new Vector2(16f, 16f), new Color(1f, 1f, 1f, 0.45f), art.Disc, 1f);
        c.LeverGrab = PreviewUi.Part("lever grab", root);
        PreviewUi.Hang(c.LeverGrab, new Vector2(0.5f, 0.5f), new Vector2(LeverX, (KnobRestY + LeverHubY) / 2f), new Vector2(110f, KnobRestY - LeverHubY + 110f));

        // The ledge and its two buttons.
        c.Box("ledge", root, new Vector2(0f, LedgeY), new Vector2(BodyW - 18f, ButtonH + 20f), LedgeColour, art.Round, 1f);
        c.KeepButton = c.Button("keep", root, new Vector2(-ButtonX, LedgeY), KeepDark, LuckWords.Keep, LuckWords.KeepKeys, keep,
                                out var keepPress, out var keepLabel, out var keepKeys);
        c.KeepPress = keepPress;
        c.KeepLabel = keepLabel;
        c.KeepKeys = keepKeys;
        c.DoubleButton = c.Button("double", root, new Vector2(ButtonX, LedgeY), DoubleDark, LuckWords.Double, LuckWords.DoubleKeys, dbl,
                                  out var doublePress, out var doubleLabel, out var doubleKeys);
        c.DoublePress = doublePress;
        c.DoubleLabel = doubleLabel;
        c.DoubleKeys = doubleKeys;

        // The line under the machine, and the credit line at the bottom of the room.
        c.Status = window.Label("status", 26f, PreviewUi.Cream, root);
        PreviewUi.Hang(c.Status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, StatusY), new Vector2(1400f, 40f));
        c.Credit = window.Label("credit", 17f, PreviewUi.Faint, root, TextAlignmentOptions.Center, wrap: true);
        PreviewUi.Hang(c.Credit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, CreditY), new Vector2(1500f, 48f));

        c.BuildGamble(root);
        c.Fit();
        return c;
    }

    /// <summary>The drum's shadow over each reel, on top of its symbols: once the reels have put theirs in.</summary>
    internal void ShadeReels()
    {
        for (int i = 0; i < 3; i++)
        {
            if (_shades[i] == null)
            {
                var shade = Box("shade", ReelBoxes[i], Vector2.zero, Vector2.zero, Color.white, _art.Shade, 1f);
                PreviewUi.Stretch(shade.rectTransform, 0f, 0f, 0f, 0f);
                _shades[i] = shade;
            }
            _shades[i].transform.SetAsLastSibling();
        }

        // The middle line and the tease's frame over the reels.
        if (Payline == null)
        {
            var root = Root;
            float half = (3f * ReelW + 2f * ReelGap) / 2f;
            Payline = Box("middle line", root, new Vector2(0f, ReelsY), new Vector2(2f * half + 8f, 4f), LineRed, null, 1f);
            Box("middle line left", root, new Vector2(-half - 9f, ReelsY), new Vector2(10f, 26f), LineRed, null, 1f);
            Box("middle line right", root, new Vector2(half + 9f, ReelsY), new Vector2(10f, 26f), LineRed, null, 1f);

            var tease = PreviewUi.Part("tease", root);
            PreviewUi.Hang(tease, new Vector2(0.5f, 0.5f), new Vector2(ReelW + ReelGap, ReelsY), new Vector2(ReelW + 8f, ReelH + 8f));
            float w = ReelW + 8f, h = ReelH + 8f;
            Box("top", tease, new Vector2(0f, h / 2f - 2f), new Vector2(w, 4f), PreviewUi.Gold, null, 1f);
            Box("bottom", tease, new Vector2(0f, -h / 2f + 2f), new Vector2(w, 4f), PreviewUi.Gold, null, 1f);
            Box("left", tease, new Vector2(-w / 2f + 2f, 0f), new Vector2(4f, h), PreviewUi.Gold, null, 1f);
            Box("right", tease, new Vector2(w / 2f - 2f, 0f), new Vector2(4f, h), PreviewUi.Gold, null, 1f);
            Tease = tease.gameObject.AddComponent<CanvasGroup>();
            Tease.alpha = 0f;
            Tease.blocksRaycasts = false;
            Tease.interactable = false;
        }

        // Double or nothing's cylinder over everything on the reels.
        if (Gamble != null) Gamble.transform.SetAsLastSibling();
    }

    /// <summary>The lines' widths for the room there is now (the window's room is as wide as the screen).</summary>
    internal void Fit()
    {
        float room = PreviewUi.Width - 120f;
        if (Status != null) Status.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(room, 600f, 1400f), 40f);
        if (Credit != null) Credit.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(room, 600f, 1500f), 48f);
    }

    /// <summary>
    /// The lever at <paramref name="lever"/>: 0 up at rest, 1 down in its catch, a little past it as it
    /// slams in. The knob slides down its slot and the shaft follows it from the hub.
    /// </summary>
    internal void PlaceLever(float lever)
    {
        if (Knob == null || Shaft == null) return;
        float y = Mathf.LerpUnclamped(KnobRestY, KnobCaughtY, lever);
        Knob.anchoredPosition = new Vector2(LeverX, y);
        float length = Mathf.Max(2f, y - LeverHubY);
        Shaft.anchoredPosition = new Vector2(LeverX, LeverHubY + length / 2f);
        Shaft.sizeDelta = new Vector2(12f, length);
    }

    /// <summary>Whether a screen point is on the machine's reels or its lever, where holding the mouse pulls.</summary>
    internal bool Grabs(Vector2 screenPoint)
    {
        try
        {
            return (ReelWindow != null && RectTransformUtility.RectangleContainsScreenPoint(ReelWindow, screenPoint, null)) ||
                   (LeverGrab != null && RectTransformUtility.RectangleContainsScreenPoint(LeverGrab, screenPoint, null));
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ double or nothing

    private void BuildGamble(RectTransform root)
    {
        var gamble = PreviewUi.Part("double or nothing", root);
        PreviewUi.Hang(gamble, new Vector2(0.5f, 0.5f), new Vector2(0f, ReelsY), new Vector2(FrameW, FrameH));
        Gamble = gamble.gameObject.AddComponent<CanvasGroup>();
        Gamble.alpha = 0f;
        Gamble.blocksRaycasts = false;
        Gamble.interactable = false;

        Box("backing", gamble, Vector2.zero, new Vector2(FrameW, FrameH), new Color(0f, 0f, 0f, 0.8f), _art.Round, 1f);

        var cylinder = PreviewUi.Part("cylinder", gamble);
        PreviewUi.Hang(cylinder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 230f));
        Cylinder = cylinder;
        Box("body", cylinder, Vector2.zero, new Vector2(220f, 220f), DarkSteel, _art.Disc, 1f);
        Box("rim", cylinder, Vector2.zero, new Vector2(204f, 204f), new Color(0.32f, 0.34f, 0.38f, 1f), _art.Disc, 1f);
        for (int j = 0; j < 6; j++)
        {
            float a = j * 60f * Mathf.Deg2Rad;
            var at = new Vector2(CylinderRadius * Mathf.Sin(a), CylinderRadius * Mathf.Cos(a));
            Box("chamber" + j, cylinder, at, new Vector2(58f, 58f), Bezel, _art.Disc, 1f);
            var bullet = Box("bullet" + j, cylinder, at, new Vector2(46f, 46f), Brass, _art.Disc, 1f);
            Box("primer", bullet.rectTransform, Vector2.zero, new Vector2(16f, 16f), Copper, _art.Disc, 1f);
            Bullets[j] = bullet;
        }
        Box("pin", cylinder, Vector2.zero, new Vector2(40f, 40f), Steel, _art.Disc, 1f);

        // The hammer's mark over the top chamber: the one that fires.
        Box("hammer", gamble, new Vector2(0f, 128f), new Vector2(18f, 30f), LineRed, null, 1f);

        Flash = Box("flash", gamble, Vector2.zero, new Vector2(FrameW, FrameH), new Color(0.9f, 0.1f, 0.08f, 0f), _art.Round, 1f);
    }

    // ------------------------------------------------------------------ small things

    private Image Box(string name, Transform parent, Vector2 at, Vector2 size, Color colour, Sprite sprite, float corners)
    {
        var part = PreviewUi.Part(name, parent);
        PreviewUi.Hang(part, new Vector2(0.5f, 0.5f), at, size);
        var image = part.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = colour;
        if (sprite != null)
        {
            image.sprite = sprite;
            if (sprite == _art.Round)
            {
                image.type = Image.Type.Sliced;
                // Larger corners on the large boxes: fewer of the sprite's pixels to a unit.
                image.pixelsPerUnitMultiplier = corners;
            }
        }
        return image;
    }

    private RawImage Raw(string name, Transform parent, Vector2 at, Vector2 size)
    {
        var part = PreviewUi.Part(name, parent);
        PreviewUi.Hang(part, new Vector2(0.5f, 0.5f), at, size);
        var image = part.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        return image;
    }

    private Image Button(string name, Transform parent, Vector2 at, Color colour, string words, string keys, Action click,
                         out Button press, out TextMeshProUGUI label, out TextMeshProUGUI keyLine)
    {
        var face = Box(name, parent, at, new Vector2(ButtonW, ButtonH), colour, _art.Round, 1f);
        press = PreviewUi.ButtonOn(face, click);
        // Dark is its own colour (LuckMachine lights it): not the button's half-faded look when it cannot be pressed.
        var tint = press.colors;
        tint.disabledColor = Color.white;
        press.colors = tint;
        press.interactable = false;

        label = _window.Label("label", 27f, LabelDark, face.transform);
        PreviewUi.Hang(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(ButtonW - 16f, 32f));
        label.text = Words.T(words);

        keyLine = _window.Label("keys", 15f, LabelDark, face.transform);
        PreviewUi.Hang(keyLine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -17f), new Vector2(ButtonW - 16f, 20f));
        keyLine.text = keys;
        return face;
    }
}
