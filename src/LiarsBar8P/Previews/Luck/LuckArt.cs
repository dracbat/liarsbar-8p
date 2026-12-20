using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The slot machine preview's own pictures, drawn here in code, because the developers' machine and
/// its symbols do not ship: the eight symbols on the reels (and in the paytable's rows), a rounded box
/// for the cabinet and its buttons, a round disc for the lever's knob and the revolver's cylinder,
/// the drum's shadow at the top and bottom of a reel, and the dots the sign is seen through.
///
/// The symbols are small pixel pictures, the look of the sign's own lettering, in the order of the
/// game's symbols (joker, devil, gun, dice, king, queen, ace, bullet): plain stand-ins by FULLY
/// LOADED, not the developers' art, and said so on the screen. Everything made here is destroyed
/// with <see cref="Destroy"/> as the preview closes.
/// </summary>
internal sealed class LuckArt
{
    /// <summary>How many symbols the game's reels have (its blank is not one of them).</summary>
    internal const int SymbolCount = 8;

    private const int Pixels = 16;

    private static readonly (char Key, uint Rgb)[] Palette =
    {
        ('k', 0x1E1612), ('w', 0xF6EFDC), ('W', 0xC9C0AA), ('r', 0xC8282A), ('R', 0x7C1418),
        ('g', 0xF2C445), ('G', 0xA87A1E), ('p', 0x7A42AE), ('P', 0x45226A), ('e', 0x3E9A4C),
        ('s', 0xB4BAC2), ('S', 0x5A6068), ('b', 0x7A4422), ('B', 0x4A2812), ('y', 0xDDAA4A),
        ('Y', 0x9A6E26), ('h', 0xFFE7A6), ('c', 0xC76A32), ('C', 0x8A4220), ('f', 0xF2CFA8),
        ('n', 0x141414), ('q', 0x3A5FB0),
    };

    /// <summary>The eight symbols, 16 x 16, top row first, in the game's order of them.</summary>
    private static readonly string[][] Symbols =
    {
        // ICON Joker
        new[]
        {
            "................",
            ".gg..........gg.",
            "gygk........kgyg",
            ".gkpk......krkg.",
            "...kpk....krk...",
            "...kppk..krrk...",
            "....kppkkrrk....",
            "...kpppkkrrrk...",
            "..kkkkkkkkkkkk..",
            "..kgygygygygyk..",
            "..kkkkkkkkkkkk..",
            "...kffffffffk...",
            "...kfnfrrfnfk...",
            "...kfRffffRfk...",
            "....kfRRRRfk....",
            ".....kkkkkk.....",
        },
        // ICON Devil
        new[]
        {
            "................",
            ".k............k.",
            ".kwk........kwk.",
            "..kwk......kwk..",
            "..kwkkkkkkkkwk..",
            "...krrrrrrrrk...",
            "..krrrrrrrrrrk..",
            "..krkkrrrrkkrk..",
            "..krrgnrrngrrk..",
            "..krrrrrrrrrrk..",
            "..krrkrrrrkrrk..",
            "...krrkkkkrrk...",
            "...krrrrrrrrk...",
            "....krrrrrrk....",
            ".....kkRRkk.....",
            ".......kk.......",
        },
        // ICON Gun
        new[]
        {
            "................",
            "................",
            "...kk...........",
            "..kSkkkkkkkkkkkk",
            "..kssssssssssssk",
            ".kssSsSsskkkkkkk",
            ".kssSsSssk......",
            ".kssSsSssk......",
            ".kkssssskk......",
            ".kbbkk.k.k......",
            "kbbbk..kkk......",
            "kbbbk...........",
            "kbbbk...........",
            "kbbbbk..........",
            ".kkkkk..........",
            "................",
        },
        // ICON Dice
        new[]
        {
            "................",
            "................",
            "..kkkkkkkkkkkk..",
            ".kwwwwwwwwwwwwk.",
            ".kwrrwwwwwwrrwk.",
            ".kwrrwwwwwwrrwk.",
            ".kwwwwwwwwwwwwk.",
            ".kwwwwwrrwwwwwk.",
            ".kwwwwwrrwwwwwk.",
            ".kwwwwwwwwwwwwk.",
            ".kwrrwwwwwwrrwk.",
            ".kwrrwwwwwwrrwk.",
            ".kWwwwwwwwwwwWk.",
            "..kkkkkkkkkkkk..",
            "................",
            "................",
        },
        // ICON King
        new[]
        {
            "................",
            "..kkkkkkkkkkkk..",
            "..kwwwwwwwwwwk..",
            "..kwwwwwwwwwwk..",
            "..kwrrwwwrrwwk..",
            "..kwrrwwrrwwwk..",
            "..kwrrwrrwwwwk..",
            "..kwrrrrwwwwwk..",
            "..kwrrrwwwwwwk..",
            "..kwrrrrwwwwwk..",
            "..kwrrwrrwwwwk..",
            "..kwrrwwrrwwwk..",
            "..kwrrwwwrrwwk..",
            "..kwwwwwwwwwwk..",
            "..kkkkkkkkkkkk..",
            "................",
        },
        // ICON Queen
        new[]
        {
            "................",
            "..kkkkkkkkkkkk..",
            "..kwwwwwwwwwwk..",
            "..kwwwwwwwwwwk..",
            "..kwwppppppwwk..",
            "..kwppwwwwppwk..",
            "..kwppwwwwppwk..",
            "..kwppwwwwppwk..",
            "..kwppwwwwppwk..",
            "..kwppwppwppwk..",
            "..kwppwwppppwk..",
            "..kwwpppppppwk..",
            "..kwwwwwwwwppk..",
            "..kwwwwwwwwwwk..",
            "..kkkkkkkkkkkk..",
            "................",
        },
        // ICON Ace
        new[]
        {
            "................",
            "..kkkkkkkkkkkk..",
            "..kwwwwwwwwwwk..",
            "..kwwwwnnwwwwk..",
            "..kwwwnnnnwwwk..",
            "..kwwnnwwnnwwk..",
            "..kwwnnwwnnwwk..",
            "..kwnnwwwwnnwk..",
            "..kwnnnnnnnnwk..",
            "..kwnnwwwwnnwk..",
            "..kwnnwwwwnnwk..",
            "..kwnnwwwwnnwk..",
            "..kwwwwwwwwwwk..",
            "..kwwwwwwwwwwk..",
            "..kkkkkkkkkkkk..",
            "................",
        },
        // ICON Bullet
        new[]
        {
            "................",
            ".......kk.......",
            "......kcck......",
            "......kcck......",
            ".....kchcck.....",
            ".....kchcck.....",
            ".....kkkkkk.....",
            ".....kyhyyk.....",
            ".....kyhyyk.....",
            ".....kyhyyk.....",
            ".....kyhyyk.....",
            ".....kyhyyk.....",
            ".....kyhyyk.....",
            "....kkkkkkkk....",
            "....kYyyyyYk....",
            "....kkkkkkkk....",
        },
    };

    private readonly List<UnityEngine.Object> _made = new();

    /// <summary>The eight symbols, in the game's order of them.</summary>
    internal Sprite[] Icons { get; private set; }

    /// <summary>A white box with rounded corners, sliced, so the colour of the image it is on shows.</summary>
    internal Sprite Round { get; private set; }

    /// <summary>A white disc.</summary>
    internal Sprite Disc { get; private set; }

    /// <summary>Black at its top and bottom edges and clear in its middle: the curve of a reel's drum.</summary>
    internal Sprite Shade { get; private set; }

    private Texture2D _dots;
    private int _dotsSize;

    private LuckArt() { }

    /// <summary>All of it, drawn now. Anything made before a failure is destroyed again.</summary>
    internal static LuckArt Make()
    {
        var art = new LuckArt();
        try
        {
            var icons = new Sprite[SymbolCount];
            for (int i = 0; i < SymbolCount; i++) icons[i] = art.Icon(i);
            art.Icons = icons;
            art.Round = art.MakeRound(32, 11);
            art.Disc = art.MakeDisc(64);
            art.Shade = art.MakeShade(64);
            return art;
        }
        catch
        {
            art.Destroy();
            throw;
        }
    }

    /// <summary>
    /// The dots the sign is seen through, for a sign drawn at <paramref name="size"/> screen pixels a
    /// lamp: one tile a lamp, dark round its edges, so each lamp reads as a round light. Null below
    /// three pixels a lamp, where there is no room for a dot. Made again only when the size changes.
    /// </summary>
    internal Texture2D Dots(int size)
    {
        if (size < 3) return null;
        if (_dots != null && _dotsSize == size) return _dots;
        if (_dots != null) { Forget(_dots); _dots = null; }

        var tex = NewTexture("LB8P_LuckDots", size, size, FilterMode.Point);
        tex.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[size * size];
        float middle = (size - 1) / 2f, lit = size * 0.3f, edge = size * 0.62f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - middle) * (x - middle) + (y - middle) * (y - middle));
                float a = Mathf.Clamp01((d - lit) / (edge - lit));
                px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 200f));
            }
        Fill(tex, px);
        _dots = tex;
        _dotsSize = size;
        return tex;
    }

    /// <summary>Everything made here, gone. Never throws.</summary>
    internal void Destroy()
    {
        foreach (var made in _made)
        {
            try { if (made != null) UnityEngine.Object.Destroy(made); }
            catch { /* gone with the scene already */ }
        }
        _made.Clear();
        Icons = null;
        Round = Disc = Shade = null;
        _dots = null;
    }

    // ------------------------------------------------------------------ drawing

    private Sprite Icon(int which)
    {
        var rows = Symbols[which];
        var px = new Color32[Pixels * Pixels];
        for (int y = 0; y < Pixels; y++)
        {
            string row = rows[y];
            for (int x = 0; x < Pixels; x++)
                // A texture's first row is its bottom one; the pictures above are written top row first.
                px[(Pixels - 1 - y) * Pixels + x] = Colour(row[x]);
        }
        var tex = NewTexture("LB8P_LuckSymbol" + which, Pixels, Pixels, FilterMode.Point);
        Fill(tex, px);
        return NewSprite(tex, Vector4.zero);
    }

    private Sprite MakeRound(int size, int radius)
    {
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Distance outside the rounded square's inner box, smoothed over a pixel for a soft edge.
                float cx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (size - radius)));
                float cy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (size - radius)));
                float d = Mathf.Sqrt(cx * cx + cy * cy);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        var tex = NewTexture("LB8P_LuckRound", size, size, FilterMode.Bilinear);
        Fill(tex, px);
        float b = radius + 1;
        return NewSprite(tex, new Vector4(b, b, b, b));
    }

    private Sprite MakeDisc(int size)
    {
        var px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        var tex = NewTexture("LB8P_LuckDisc", size, size, FilterMode.Bilinear);
        Fill(tex, px);
        return NewSprite(tex, Vector4.zero);
    }

    private Sprite MakeShade(int height)
    {
        const int width = 4;
        var px = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float t = Mathf.Abs((y + 0.5f) / height * 2f - 1f);    // 0 in the middle, 1 at the edges
            byte a = (byte)(Mathf.Pow(t, 2.4f) * 235f);
            for (int x = 0; x < width; x++) px[y * width + x] = new Color32(0, 0, 0, a);
        }
        var tex = NewTexture("LB8P_LuckShade", width, height, FilterMode.Bilinear);
        Fill(tex, px);
        return NewSprite(tex, Vector4.zero);
    }

    private static Color32 Colour(char key)
    {
        if (key == '.') return new Color32(0, 0, 0, 0);
        foreach (var (k, rgb) in Palette)
            if (k == key) return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        return new Color32(255, 0, 255, 255);   // a key with no colour shows as itself, never as nothing
    }

    private Texture2D NewTexture(string name, int width, int height, FilterMode filter)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
        {
            name = name,
            filterMode = filter,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        _made.Add(tex);
        return tex;
    }

    private static void Fill(Texture2D tex, Color32[] px)
    {
        tex.SetPixels32((Il2CppStructArray<Color32>)px);
        tex.Apply(false, false);
    }

    private Sprite NewSprite(Texture2D tex, Vector4 border)
    {
        var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                   SpriteMeshType.FullRect, border);
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        _made.Add(sprite);
        return sprite;
    }

    private void Forget(UnityEngine.Object made)
    {
        _made.Remove(made);
        try { UnityEngine.Object.Destroy(made); }
        catch { }
    }
}
