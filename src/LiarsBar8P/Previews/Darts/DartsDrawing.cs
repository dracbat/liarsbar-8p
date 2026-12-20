using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The board and the darts, drawn flat on the preview's window exactly where the developers' darts
/// camera would show them.
///
/// <b>Why flat.</b> Their darts are seen through a camera that looks straight at the board with no
/// perspective (orthographic, square to the board's face): the board is a flat disc facing it, and a
/// dart, which flies away from it into the board, shows only its flights and the end of its shaft,
/// tipped a little while it climbs and drops. So the preview works out where their camera would put
/// every point and draws the board and each dart there, on the window, over its dark backing: no 3D
/// stage is ever drawn, nothing of the menu has to move, and the picture looks the same on every
/// copy of the game, whatever its lighting. The camera that does the working out is the same one
/// the developers' screen places its crosshair, its power meter and its points with, so they all
/// line up by construction.
///
/// <b>What is drawn.</b> The board as one picture (<see cref="DartsBoard.Picture"/>, drawn away
/// from the game's thread as the preview first opens, and kept for the session), its numbers as words
/// round it, and each dart the developers' code has in play as a few lines and a dot, from where
/// their code holds it this frame. Like their camera, a dart is only drawn once it is within the
/// last 1.2 m before the board: closer to the camera than that, their camera cuts it away.
/// </summary>
internal sealed class DartsDrawing
{
    /// <summary>The board's picture: its pixels a side, and the metres either side of its middle it covers (the board and its shadow).</summary>
    internal const int PictureSize = 1024;
    internal const float PictureExtent = 0.40f;

    // The dart, metres along its length from its pivot (its tip points along local -z), and widths.
    private const float TipEnd = -0.105f, TipBack = -0.078f, BarrelBack = -0.03f, ShaftBack = 0.05f;
    private const float FlightFront = 0.04f, FlightBack = 0.095f, FlightReach = 0.029f;
    private const float TipWidth = 0.0025f, BarrelWidth = 0.011f, ShaftWidth = 0.0045f;
    private const float FinWidth = 0.0045f, FinEdge = 0.0075f, HubWidth = 0.0085f;
    private const float LeastPixels = 1.5f;
    private const int MostDarts = 8;

    private static readonly Color TipColour = new(0.72f, 0.73f, 0.76f, 1f);
    private static readonly Color BarrelColour = new(0.52f, 0.54f, 0.58f, 1f);
    private static readonly Color ShaftColour = new(0.12f, 0.12f, 0.13f, 1f);
    private static readonly Color FinEdgeColour = new(0.05f, 0.04f, 0.03f, 0.9f);
    private static readonly Color FinColour = new(0.98f, 0.82f, 0.33f, 1f);
    private static readonly Color HubColour = new(0.09f, 0.09f, 0.1f, 1f);
    private static readonly Color NumberColour = new(0.95f, 0.92f, 0.82f, 1f);

    // The picture, drawn once a session on a worker thread.
    private static byte[] _picture;
    private static System.Threading.Tasks.Task<byte[]> _drawing;
    private static string _pictureFailed;

    private readonly RectTransform _layer;
    private readonly RawImage _board;
    private readonly RectTransform _numbersBox;
    private readonly List<TextMeshProUGUI> _numbers = new();
    private readonly RectTransform _dartsBox;
    private readonly List<DartView> _views = new();
    private readonly Sprite _disc;
    private readonly List<UnityEngine.Object> _made;
    private bool _boardSaid;

    /// <summary>The board's picture is on the screen.</summary>
    internal bool BoardShown => _board != null && _board.texture != null && _board.gameObject.activeSelf;

    /// <summary>Darts drawn this frame.</summary>
    internal int DartsShown { get; private set; }

    /// <summary>Where the board's middle was drawn this frame, and its radius, in screen pixels.</summary>
    internal Vector2 Middle { get; private set; }
    internal float RadiusPixels { get; private set; }

    private DartsDrawing(RectTransform layer, RawImage board, RectTransform numbers, RectTransform darts, Sprite disc, List<UnityEngine.Object> made)
    {
        _layer = layer;
        _board = board;
        _numbersBox = numbers;
        _dartsBox = darts;
        _disc = disc;
        _made = made;
    }

    /// <summary>Starts the board's picture if no opening has yet, on a worker thread: plain arithmetic, nothing of the game's.</summary>
    internal static void StartPicture()
    {
        if (_picture != null || _drawing != null || _pictureFailed != null) return;
        _drawing = System.Threading.Tasks.Task.Run(() => DartsBoard.Picture(PictureSize, PictureExtent));
    }

    /// <summary>The drawing's parts under the window's content, behind everything else of the preview's. Nothing shows until <see cref="Draw"/>.</summary>
    internal static DartsDrawing Make(PreviewWindow window, TMP_FontAsset numberFace, List<UnityEngine.Object> made)
    {
        StartPicture();
        var layer = PreviewUi.Part("LB8P_DartsDrawing", window.Content);
        PreviewUi.Stretch(layer, 0f, 0f, 0f, 0f);
        layer.SetAsFirstSibling();   // under the preview's own lines in the content

        var boardBox = PreviewUi.Part("board", layer);
        var board = boardBox.gameObject.AddComponent<RawImage>();
        board.raycastTarget = false;
        boardBox.gameObject.SetActive(false);

        var numbers = PreviewUi.Part("numbers", layer);
        var darts = PreviewUi.Part("darts", layer);
        var disc = DartsArt.Disc(32, made);

        var drawing = new DartsDrawing(layer, board, numbers, darts, disc, made);
        for (int i = 0; i < DartsBoard.Numbers.Length; i++)
        {
            var label = PreviewUi.Text($"number {DartsBoard.Numbers[i]}", numbers, 40f, NumberColour);
            if (numberFace != null) label.font = numberFace;   // the game's own face: digits read the same in every language
            label.enableAutoSizing = false;
            label.text = DartsBoard.Numbers[i].ToString();
            drawing._numbers.Add(label);
        }
        numbers.gameObject.SetActive(false);
        return drawing;
    }

    /// <summary>
    /// This frame's board and darts. <paramref name="project"/> takes a point as the player sees the
    /// board (metres) to the screen; <paramref name="camera"/> and <paramref name="near"/> are the
    /// developers' darts view, for the darts; <paramref name="darts"/> where each dart in play is.
    /// </summary>
    internal void Draw(Func<double, double, Vector3> project, Camera camera, float near, List<(Vector3 Position, Quaternion Rotation)> darts)
    {
        if (_layer == null) return;
        float scale = PreviewUi.Scale;

        var middle = project(0.0, 0.0);
        var across = project(0.1, 0.0);
        var up = project(0.0, 0.1);
        float perMetreX = (across.x - middle.x) / 0.1f, perMetreY = (up.y - middle.y) / 0.1f;
        Middle = new Vector2(middle.x, middle.y);
        RadiusPixels = DartsBoard.Radius * perMetreY;

        Board(middle, perMetreX, perMetreY, scale);
        Numbers(project, perMetreY, scale);
        Darts(camera, near, perMetreY, scale, darts);
    }

    private void Board(Vector3 middle, float perMetreX, float perMetreY, float scale)
    {
        if (_board.texture == null)
        {
            var texture = PictureTexture();
            // No board, no game: closed rather than shown without one (the hub keeps it off for the session).
            if (_pictureFailed != null) throw new InvalidOperationException($"the board's picture could not be drawn ({_pictureFailed})");
            if (texture == null) return;
            _board.texture = texture;
            if (!_boardSaid)
            {
                _boardSaid = true;
                Plugin.Log.LogInfo($"[preview] darts: the board's picture is on the screen ({PictureSize}x{PictureSize})");
            }
        }
        var box = _board.rectTransform;
        box.position = new Vector3(middle.x, middle.y, 0f);
        box.sizeDelta = new Vector2(2f * PictureExtent * Mathf.Abs(perMetreX) / scale, 2f * PictureExtent * Mathf.Abs(perMetreY) / scale);
        if (!_board.gameObject.activeSelf) _board.gameObject.SetActive(true);
    }

    /// <summary>The board's texture, once its picture is drawn; null until then, and for good if it could not be.</summary>
    private Texture2D PictureTexture()
    {
        if (_picture == null && _drawing != null && _drawing.IsCompleted)
        {
            if (_drawing.IsCompletedSuccessfully) _picture = _drawing.Result;
            else
            {
                _pictureFailed = _drawing.Exception?.GetBaseException().Message ?? "it did not finish";
                Plugin.Log.LogWarning($"[preview] darts: the board's picture could not be drawn: {_pictureFailed}");
            }
            _drawing = null;
        }
        return _picture != null ? DartsArt.Texture(_picture, PictureSize, _made) : null;
    }

    private void Numbers(Func<double, double, Vector3> project, float perMetre, float scale)
    {
        if (!BoardShown) return;   // with the board
        if (!_numbersBox.gameObject.activeSelf) _numbersBox.gameObject.SetActive(true);
        float size = 0.05f * perMetre / scale;
        var box = new Vector2(0.1f * perMetre / scale, 0.07f * perMetre / scale);
        for (int i = 0; i < _numbers.Count; i++)
        {
            var label = _numbers[i];
            if (label == null) continue;
            double a = DartsBoard.Middle(i) * Math.PI / 180.0;
            var at = project(DartsBoard.NumberRing * Math.Cos(a), DartsBoard.NumberRing * Math.Sin(a));
            label.rectTransform.position = new Vector3(at.x, at.y, 0f);
            label.rectTransform.sizeDelta = box;
            if (Mathf.Abs(label.fontSize - size) > 0.01f) label.fontSize = size;
        }
    }

    private void Darts(Camera camera, float near, float perMetre, float scale, List<(Vector3 Position, Quaternion Rotation)> darts)
    {
        int shown = 0;
        var order = new List<(float Depth, int View)>();
        for (int i = 0; i < darts.Count && i < MostDarts; i++)
        {
            while (_views.Count <= i) _views.Add(DartView.Make(_dartsBox, _disc));
            var view = _views[i];
            var (position, rotation) = darts[i];
            if (view.Draw(camera, near, perMetre, scale, position, rotation, out float depth))
            {
                shown++;
                order.Add((depth, i));
            }
        }
        for (int i = darts.Count; i < _views.Count; i++) _views[i].Hide();

        // The furthest first, so a nearer dart's flights cover a further one's.
        order.Sort((a, b) => b.Depth.CompareTo(a.Depth));
        for (int i = 0; i < order.Count; i++) _views[order[i].View].Root.SetSiblingIndex(i);
        DartsShown = shown;
    }

    /// <summary>One dart's lines on the screen: its tip, barrel and shaft along it, its four flights across its end, and the end itself.</summary>
    private sealed class DartView
    {
        internal RectTransform Root { get; private set; }
        private Image _tip, _barrel, _shaft, _hub;
        private readonly Image[] _edges = new Image[4], _fins = new Image[4];

        internal static DartView Make(RectTransform parent, Sprite disc)
        {
            var view = new DartView { Root = PreviewUi.Part("dart", parent) };
            view._tip = Line(view.Root, "tip", TipColour, null);
            view._barrel = Line(view.Root, "barrel", BarrelColour, disc);   // round: end on (a stuck dart) a disc round the shaft, tipped a rounded barrel
            view._shaft = Line(view.Root, "shaft", ShaftColour, null);
            for (int k = 0; k < 4; k++) view._edges[k] = Line(view.Root, $"flight edge {k}", FinEdgeColour, null);
            for (int k = 0; k < 4; k++) view._fins[k] = Line(view.Root, $"flight {k}", FinColour, null);
            view._hub = Line(view.Root, "end", HubColour, disc);
            view.Root.gameObject.SetActive(false);
            return view;
        }

        private static Image Line(RectTransform parent, string name, Color colour, Sprite sprite)
        {
            var image = PreviewUi.Fill(PreviewUi.Part(name, parent), colour, clicks: false);
            if (sprite != null) image.sprite = sprite;
            var box = image.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            return image;
        }

        internal void Hide()
        {
            if (Root != null && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        }

        /// <summary>Drawn where the dart is; false (and hidden) when none of it is past the camera's near cut.</summary>
        internal bool Draw(Camera camera, float near, float perMetre, float scale, Vector3 position, Quaternion rotation, out float depth)
        {
            Vector3 At(float x, float y, float z) => camera.WorldToScreenPoint(position + rotation * new Vector3(x, y, z));

            var tip = At(0f, 0f, TipEnd);
            var tipBack = At(0f, 0f, TipBack);
            var barrelBack = At(0f, 0f, BarrelBack);
            var shaftBack = At(0f, 0f, ShaftBack);
            depth = tip.z;
            if (tip.z < near)
            {
                Hide();
                return false;   // even its tip is still in front of the cut: their camera shows none of it
            }
            if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);

            Segment(_tip, tip, tipBack, TipWidth, perMetre, scale, near);
            Segment(_barrel, tipBack, barrelBack, BarrelWidth, perMetre, scale, near);
            Segment(_shaft, barrelBack, shaftBack, ShaftWidth, perMetre, scale, near);

            float middle = 0.5f * (FlightFront + FlightBack);
            var root = At(0f, 0f, middle);
            for (int k = 0; k < 4; k++)
            {
                float a = (45f + 90f * k) * Mathf.Deg2Rad;
                var reach = At(FlightReach * Mathf.Cos(a), FlightReach * Mathf.Sin(a), middle);
                Segment(_edges[k], root, reach, FinEdge, perMetre, scale, near);
                Segment(_fins[k], root, reach, FinWidth, perMetre, scale, near);
            }
            Segment(_hub, shaftBack, shaftBack, HubWidth, perMetre, scale, near);
            return true;
        }

        /// <summary>A line from a to b (screen pixels) this many metres wide, or hidden when either end is in front of the camera's near cut.</summary>
        private static void Segment(Image image, Vector3 a, Vector3 b, float width, float perMetre, float scale, float near)
        {
            bool seen = a.z >= near && b.z >= near;
            if (image.gameObject.activeSelf != seen) image.gameObject.SetActive(seen);
            if (!seen) return;

            float thick = Mathf.Max(LeastPixels, width * perMetre);
            var d = new Vector2(b.x - a.x, b.y - a.y);
            float length = Mathf.Max(d.magnitude, thick);
            var box = image.rectTransform;
            box.position = new Vector3(0.5f * (a.x + b.x), 0.5f * (a.y + b.y), 0f);
            box.sizeDelta = new Vector2(length / scale, thick / scale);
            box.localEulerAngles = new Vector3(0f, 0f, d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg : 0f);
        }
    }

    /// <summary>For the test driver.</summary>
    internal string Describe() =>
        $"board picture {(BoardShown ? "shown" : _pictureFailed != null ? $"failed ({_pictureFailed})" : _drawing != null ? "still being drawn" : "not shown")}, " +
        $"middle at ({Middle.x:0},{Middle.y:0}) px, radius {RadiusPixels:0} px, {DartsShown} dart(s) drawn";
}
