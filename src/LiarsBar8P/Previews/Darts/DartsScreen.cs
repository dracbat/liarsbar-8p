using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using Town;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// A stand-in for the developers' darts screen. Their darts take a ready-made screen (their DartsUi,
/// made in their editor), and when it is there their code shows a dart's points as they land, slams
/// BULLSEYE beside the board with rings bursting from the dart, and writes its keys on four lines of
/// their own. That screen is not in the game yet, so without one their code falls back to a plainer
/// screen it builds itself: the crosshair, the focus meter, one line of keys, and no points at all.
///
/// So the preview makes the screen's parts in their place, under the darts as theirs would be, and
/// hands it to their code: their own points, BULLSEYE, crosshair, focus meter and key lines then do
/// all the moving, timing and fading, with their own settings. Only the parts themselves are the
/// preview's: plain shapes, the game's own face, the crosshair's ring and the meter's white made by
/// the developers' own code, and the one word BULLSEYE (<see cref="DartsWords.Bullseye"/>). Where
/// their plain screen puts something (the focus meter, the keys), the stand-in puts it there too.
///
/// Before the first dart, <see cref="Rehearse"/> plays the points and BULLSEYE once, unseen, so a
/// part their code cannot use shows at once: the preview then falls back to their plainer screen and
/// a points line of its own.
/// </summary>
internal sealed class DartsScreen
{
    internal const string RootName = "DartsUi";

    // Where the developers' own plain screen puts its parts (canvas units: 1080 is the screen's height).
    private const float KeysY = 70f, KeysHeight = 40f, KeysSize = 28f;
    private const float MeterY = 110f;
    private static readonly Vector2 MeterSize = new(260f, 10f);
    private static readonly Vector2 CrosshairSize = new(46f, 46f);
    private static readonly Color KeysColour = new(1f, 0.95f, 0.85f, 0.95f);
    private static readonly Color MeterBack = new(0f, 0f, 0f, 0.55f);

    /// <summary>The four key lines across the bottom: the darts left, the throw, the focus, the way out.</summary>
    private static readonly float[] KeysX = { -495f, -165f, 165f, 495f };
    private const float KeysWidth = 330f;

    // The stand-in's own look.
    private const float BullseyeSize = 92f, PointsSize = 104f;
    private static readonly Color BullseyeColour = new(1f, 0.86f, 0.36f, 1f);
    private static readonly Color GlowColour = new(1f, 0.72f, 0.2f, 0f);
    private static readonly Color RingColour = new(1f, 0.9f, 0.55f, 1f);
    private static readonly Color PointsColour = new(1f, 0.96f, 0.86f, 1f);
    private static readonly Color ShadowColour = new(0f, 0f, 0f, 0.55f);
    private static readonly Vector2 ShadowOffset = new(5f, -5f);
    private const int Rings = 3;

    internal GameObject Root { get; private set; }
    internal TownDartsUi Ui { get; private set; }
    internal Canvas Canvas { get; private set; }

    private TextMeshProUGUI _word, _wordShadow;
    private int _wordsIn = -1;

    private DartsScreen() { }

    /// <summary>
    /// The screen's parts under <paramref name="under"/> (the darts' own object, as their screen
    /// would be), asleep with it until it wakes. <paramref name="keys"/> is the face of their key
    /// lines and points, <paramref name="ring"/> and <paramref name="white"/> their code's own
    /// crosshair ring and white, <paramref name="glow"/> the preview's soft glow.
    /// </summary>
    internal static DartsScreen Build(Transform under, TMP_FontAsset keys, Sprite ring, Sprite white, Sprite glow, Color focusColour)
    {
        var screen = new DartsScreen();
        var root = new GameObject(RootName);
        screen.Root = root;
        try
        {
            root.layer = 5;
            var box = root.AddComponent<RectTransform>();
            box.SetParent(under, false);

            // Their plain screen's own canvas: over the screen, scaled as a 1920x1080 picture by its
            // height. Over the window's backing and under its name and way out; it takes no clicks.
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = PreviewWindow.OwnCanvasOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            screen.Canvas = canvas;

            var ui = root.AddComponent<TownDartsUi>();
            screen.Ui = ui;

            // The crosshair: their code moves it over the board and tints it.
            var cross = Part("Crosshair", box);
            cross.sizeDelta = CrosshairSize;
            var crossImage = Picture(cross, ring, Color.white);
            ui.crosshair = cross;
            ui.crosshairImage = crossImage;

            // The focus meter, where their plain screen has it: a dark back, and the bar their code fills.
            var meter = Part("FocusMeter", box);
            meter.anchorMin = meter.anchorMax = new Vector2(0.5f, 0f);
            meter.anchoredPosition = new Vector2(0f, MeterY);
            meter.sizeDelta = MeterSize;
            Picture(meter, white, MeterBack);
            var fill = Part("Fill", meter);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            var fillImage = Picture(fill, white, focusColour);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            ui.focusMeter = meter.gameObject;
            ui.focusFill = fillImage;

            // The keys, on four lines across the bottom where their plain screen writes its one line.
            ui.dartsText = Keys("Darts", box, keys, 0);
            ui.throwText = Keys("Throw", box, keys, 1);
            ui.focusText = Keys("Focus", box, keys, 2);
            ui.leaveText = Keys("Leave", box, keys, 3);

            ui.bullseye = screen.Bullseye(box, ring, glow);
            ui.score = Points(box, keys);
            ui.dartsLeft = null;   // the rack of darts left: its pictures are theirs alone; the key line counts them
            ui.gauge = null;       // the power meter: their code builds its own (TownDartsGauge.Create)
            return screen;
        }
        catch
        {
            UnityEngine.Object.Destroy(root);
            throw;
        }
    }

    private static RectTransform Part(string name, Transform parent)
    {
        var go = new GameObject(name) { layer = 5 };
        var part = go.AddComponent<RectTransform>();
        part.SetParent(parent, false);
        return part;
    }

    private static Image Picture(RectTransform box, Sprite sprite, Color colour)
    {
        var image = box.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset face, float size, Color colour)
    {
        var box = Part(name, parent);
        var text = box.gameObject.AddComponent<TextMeshProUGUI>();
        if (face != null) text.font = face;
        text.fontSize = size;
        text.color = colour;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.richText = false;
        text.raycastTarget = false;
        text.enableAutoSizing = true;
        text.fontSizeMax = size;
        text.fontSizeMin = size * 0.5f;
        return text;
    }

    private static TMP_Text Keys(string name, RectTransform box, TMP_FontAsset face, int column)
    {
        var text = Text(name, box, face, KeysSize, KeysColour);
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(KeysX[column], KeysY);
        rect.sizeDelta = new Vector2(KeysWidth, KeysHeight);
        return text;
    }

    /// <summary>BULLSEYE: the word and its shadow on a soft glow, and the rings that burst from the dart. Their code places, slams, shakes, flickers and fades it.</summary>
    private TownDartsBullseye Bullseye(RectTransform box, Sprite ring, Sprite glow)
    {
        var holder = Part("Bullseye", box);
        var bullseye = holder.gameObject.AddComponent<TownDartsBullseye>();

        var body = Part("Body", holder);
        body.sizeDelta = new Vector2(560f, 150f);
        var group = body.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        var plate = Part("Glow", body);
        plate.sizeDelta = new Vector2(660f, 240f);
        var plateImage = Picture(plate, glow, GlowColour);

        var face = ModCanvas.TextFace;
        _wordShadow = Text("Shadow", body, face, BullseyeSize, ShadowColour);
        _wordShadow.rectTransform.sizeDelta = body.sizeDelta;
        _wordShadow.rectTransform.anchoredPosition = ShadowOffset;
        _wordShadow.fontStyle = FontStyles.Italic;
        _word = Text("Word", body, face, BullseyeSize, BullseyeColour);
        _word.rectTransform.sizeDelta = body.sizeDelta;
        _word.fontStyle = FontStyles.Italic;
        SayWord();

        var burst = Part("Burst", holder);
        var rings = new Il2CppReferenceArray<Image>(Rings);
        for (int i = 0; i < Rings; i++)
        {
            var one = Part($"Ring {i + 1}", burst);
            one.sizeDelta = new Vector2(30f, 30f);
            rings[i] = Picture(one, ring, RingColour);
        }

        bullseye.body = body;
        bullseye.group = group;
        bullseye.text = _word;
        bullseye.glowPlate = plateImage;
        bullseye.burst = burst;
        bullseye.burstRings = rings;
        body.gameObject.SetActive(false);
        burst.gameObject.SetActive(false);
        return bullseye;
    }

    /// <summary>A dart's points: the number and its shadow. Their code writes it, pops it in beside the board and fades it.</summary>
    private static TownDartsScore Points(RectTransform box, TMP_FontAsset face)
    {
        var holder = Part("Score", box);
        var score = holder.gameObject.AddComponent<TownDartsScore>();

        var body = Part("Body", holder);
        body.sizeDelta = new Vector2(360f, 140f);
        var group = body.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        var shadow = Text("Shadow", body, face, PointsSize, ShadowColour);
        shadow.rectTransform.sizeDelta = body.sizeDelta;
        shadow.rectTransform.anchoredPosition = ShadowOffset;
        shadow.fontStyle = FontStyles.Italic;
        var number = Text("Number", body, face, PointsSize, PointsColour);
        number.rectTransform.sizeDelta = body.sizeDelta;
        number.fontStyle = FontStyles.Italic;

        var texts = new Il2CppReferenceArray<TMP_Text>(2);
        texts[0] = shadow;
        texts[1] = number;
        score.body = body;
        score.group = group;
        score.texts = texts;
        body.gameObject.SetActive(false);
        return score;
    }

    /// <summary>The stand-in's one word in the game's language, again whenever the language changes.</summary>
    internal void SayWord()
    {
        if (_wordsIn == Words.Generation) return;
        _wordsIn = Words.Generation;
        string word = Words.T(DartsWords.Bullseye);
        var face = ModCanvas.TextFace;
        foreach (var text in new[] { _wordShadow, _word })
        {
            if (text == null) continue;
            if (face != null && text.font != face) text.font = face;
            text.text = word;
        }
    }

    /// <summary>
    /// Their points and BULLSEYE played once and cleared at once, in this frame and before anything
    /// is drawn, so a part their code cannot use shows now rather than at the first dart. Null when
    /// both played, else what failed (and the preview falls back to their plainer screen).
    /// </summary>
    internal string Rehearse(Vector3 at, float scale)
    {
        var ui = Ui;
        if (ui == null) return "the stand-in screen is gone";
        try
        {
            var score = ui.score;
            score.Play(60);
            score.Tick(at, scale);
            score.Clear();
        }
        catch (Exception e) { return $"their points could not play on it ({e.GetType().Name}: {e.Message})"; }
        try
        {
            var bullseye = ui.bullseye;
            bullseye.Play(at);
            bullseye.Tick(at, scale);
            bullseye.Clear();
        }
        catch (Exception e) { return $"their BULLSEYE could not play on it ({e.GetType().Name}: {e.Message})"; }
        return null;
    }
}
