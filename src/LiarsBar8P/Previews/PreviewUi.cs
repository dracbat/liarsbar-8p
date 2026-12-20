using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The previews' few building blocks, in the look of the mod's own lines (<see cref="ModCanvas"/>):
/// the game's type, cream and gold, on dark backing with a fine gold rule.
///
/// Everything is drawn on the mod's canvas, which outlives scenes and scales with the screen as a
/// 1920x1080 picture would (so 1080 units are always the screen's height), in layers of its own
/// sorted above it, so nothing the game or the mod's lines draw can come between a preview and the
/// player.
/// </summary>
internal static class PreviewUi
{
    internal static readonly Color Cream = ModCanvas.Cream;
    internal static readonly Color Gold = ModCanvas.Gold;
    internal static readonly Color Faint = new(0.95f, 0.92f, 0.82f, 0.62f);
    internal static readonly Color Strip = new(0.03f, 0.025f, 0.02f, 0.9f);
    internal static readonly Color Rule = new(0.98f, 0.82f, 0.33f, 0.85f);

    // The window's backing is solid. The game blends in linear colour, so the 4% a 0.96 left let
    // the menu's white words read through at about a fifth of their brightness, across a preview's
    // own lines: the radio's song under the slot machine's countdown, the menu's buttons through
    // the game's own see-through paytable.
    internal static readonly Color Shade = new(0.012f, 0.01f, 0.008f, 1f);

    /// <summary>
    /// A full-screen layer on the mod's canvas, sorted at <paramref name="order"/>, taking clicks
    /// when <paramref name="clicks"/> is set. Null while the mod's canvas is not up.
    /// </summary>
    internal static RectTransform Layer(string name, int order, bool clicks)
    {
        var root = ModCanvas.Root;
        if (root == null) return null;

        var layer = Part(name, root);
        Stretch(layer, 0f, 0f, 0f, 0f);
        var canvas = layer.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = order;
        if (clicks) layer.gameObject.AddComponent<GraphicRaycaster>();
        return layer;
    }

    /// <summary>The canvas units of one screen pixel's worth (the canvas's scale), 1 if it cannot be told.</summary>
    internal static float Scale
    {
        get
        {
            var root = ModCanvas.Root;
            var canvas = root != null ? root.GetComponent<Canvas>() : null;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            return scale > 0f ? scale : 1f;
        }
    }

    /// <summary>The width of the screen in canvas units (its height is always 1080).</summary>
    internal static float Width
    {
        get
        {
            var root = ModCanvas.Root;
            var box = root != null ? root.GetComponent<RectTransform>() : null;
            return box != null && box.rect.width > 0f ? box.rect.width : 1920f;
        }
    }

    internal static RectTransform Part(string name, Transform parent)
    {
        var go = new GameObject(name) { layer = 5 };
        var part = go.AddComponent<RectTransform>();
        part.SetParent(parent, false);
        return part;
    }

    /// <summary>Stretched over its parent, these many units in from each side.</summary>
    internal static void Stretch(RectTransform box, float left, float top, float right, float bottom)
    {
        box.anchorMin = Vector2.zero;
        box.anchorMax = Vector2.one;
        box.pivot = new Vector2(0.5f, 0.5f);
        box.offsetMin = new Vector2(left, bottom);
        box.offsetMax = new Vector2(-right, -top);
    }

    /// <summary>Hung from a point of its parent (0.5, 1 is the middle of the top edge), at this size.</summary>
    internal static void Hang(RectTransform box, Vector2 anchor, Vector2 at, Vector2 size)
    {
        box.anchorMin = box.anchorMax = box.pivot = anchor;
        box.anchoredPosition = at;
        box.sizeDelta = size;
    }

    /// <summary>A plain colour over the whole of <paramref name="box"/>.</summary>
    internal static Image Fill(RectTransform box, Color colour, bool clicks)
    {
        var image = box.gameObject.AddComponent<Image>();
        image.color = colour;
        image.raycastTarget = clicks;
        return image;
    }

    /// <summary>The fine gold line along the bottom (or the top) of a box.</summary>
    internal static void RuleOn(RectTransform box, bool top)
    {
        var line = Part("rule", box);
        line.anchorMin = new Vector2(0f, top ? 1f : 0f);
        line.anchorMax = new Vector2(1f, top ? 1f : 0f);
        line.pivot = new Vector2(0.5f, top ? 1f : 0f);
        line.anchoredPosition = Vector2.zero;
        line.sizeDelta = new Vector2(0f, 2f);
        Fill(line, Rule, false);
    }

    /// <summary>
    /// Words in the game's face for its language (<see cref="ModCanvas.TextFace"/>), taking no clicks.
    /// Rich text is off: these are the mod's own words or a preview's, never anybody's typing.
    /// </summary>
    internal static TextMeshProUGUI Text(string name, Transform parent, float size, Color colour,
                                         TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false)
    {
        var box = Part(name, parent);
        var text = box.gameObject.AddComponent<TextMeshProUGUI>();
        var face = ModCanvas.TextFace;
        if (face != null) text.font = face;
        text.fontSize = size;
        text.color = colour;
        text.alignment = align;
        text.enableWordWrapping = wrap;
        text.richText = false;
        text.raycastTarget = false;
        if (!wrap)
        {
            // Never wider than its box: a long language makes it smaller instead.
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = size * 0.55f;
        }
        return text;
    }

    /// <summary>
    /// A button on <paramref name="target"/> that does <paramref name="click"/>. It takes no part in the
    /// keyboard's or a pad's navigation, so a click on it never takes the menu's selection.
    /// </summary>
    internal static Button ButtonOn(Graphic target, Action click)
    {
        target.raycastTarget = true;
        var button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        var nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        var tint = button.colors;
        tint.normalColor = Color.white;
        tint.highlightedColor = new Color(1f, 0.93f, 0.72f, 1f);
        tint.pressedColor = new Color(0.85f, 0.76f, 0.55f, 1f);
        tint.selectedColor = Color.white;
        tint.fadeDuration = 0.06f;
        button.colors = tint;
        button.onClick.AddListener(click);
        return button;
    }

    /// <summary>The corners of a box on the screen, in pixels: bottom left and top right.</summary>
    internal static Rect OnScreen(RectTransform box)
    {
        var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        box.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}
