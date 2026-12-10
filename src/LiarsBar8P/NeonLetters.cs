using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// FULLY LOADED in neon letters of the mod's own, for the line under the main menu's sign
/// (<see cref="LogoMark"/>), drawn once a session into a picture the mod makes.
///
/// The game's LIAR'S BAR is not a font but neon art, and its letters cannot spell the mod's name. So
/// the mod has its own F, U, L, Y, O, A, D and E, designed to the sign's measure: tall and narrow,
/// leaning back as the sign does, each letter a solid shape drawn only by its outline in glass tube,
/// so every stroke is two tubes side by side with the red glowing between them, square where strokes
/// meet and round where they bend. A letter is a few boxes with bent corners, less its counters, and
/// the tube is wherever a pixel lies close to that shape's edge: a white-pink core, the sign's red
/// round it, and the light falling away from the glass in two parts as the sign's does, a near glow
/// and a long soft halo. Unlit, for the sign's dark moments, the same letters are only faint pink
/// glass, as the sign's own are then.
///
/// The proportions are the sign's, measured from the installed game's frames, except the tube: it
/// is thicker for its size than the sign's, which at the sign's own proportion would be thinner than
/// a pixel at 1080p. Nothing of the game's art is read, copied or traced, here or anywhere.
/// </summary>
internal static class NeonLetters
{
    // ------------------------------------------------------------------ the letters, in cap heights

    // A stroke from one tube's centre to its partner's: the sign's stems are heavier than its
    // horizontals. The glass's own small bend where it turns a corner.
    private const float Stem = 0.085f, Bar = 0.072f, Bend = 0.015f;

    // Round and two-stemmed letters, the narrow ones with arms, and the L.
    private const float Wide = 0.30f, Narrow = 0.25f, Ell = 0.26f;

    // Where F's and E's middle arm, A's crossbar and the bottom of Y's cup are.
    private const float Mid = 0.55f, Cross = 0.39f, Cup = 0.36f;

    // From one letter's edge to the next, and between the words. Round sides and an L's foot sit
    // closer, as the sign tucks its L's foot under the I.
    private const float Gap = 0.115f, Space = 0.30f;
    private static readonly Dictionary<string, float> Pairs = new()
    {
        { "LL", 0.065f }, { "LY", -0.03f }, { "LO", 0.045f }, { "FU", 0.10f }, { "OA", 0.10f }, { "UL", 0.105f },
    };

    // The sign leans back: a letter's top sits this far left of its foot, per cap height.
    private const float Lean = 0.12f;

    // ------------------------------------------------------------------ the light, in cap heights

    // The white core's width at half its brightness, and the glass, solid to this far from its middle.
    private const float Core = 0.030f, Glass = 0.018f;
    // The near glow and the long halo, each its strength at the glass and how fast it falls away.
    private const float Near = 0.70f, NearFall = 0.03f, Halo = 0.38f, HaloFall = 0.16f;
    // How lit the space between a stroke's two tubes is.
    private const float Between = 0.66f;
    // Room round the letters for the light, and how gently it is brought to nothing at the picture's edge.
    private const float Room = 0.55f, Fade = 0.15f;
    // Unlit, the glass alone: this wide at half its strength, and this strong at its middle. The
    // sign's unlit glass is fainter (0.22), but its tubes are three times the size of these.
    private const float GlassWide = 0.04f, GlassStrength = 0.75f;

    // The sign's red, measured from its art, and the tube's core, whiter than the sign's own because
    // a thin tube shown small takes on the red round it. Unlit, the sign's glass is a pale pink.
    private static readonly Color32 Red = new(255, 42, 41, 255);
    private static readonly Color32 White = new(255, 190, 185, 255);
    private static readonly Color32 Pink = new(255, 136, 137, 255);

    /// <summary>The cap height the letters are drawn at, in pixels of the picture: twice their size on a 1440p screen.</summary>
    internal const int CapPixels = 128;

    private static readonly Texture2D[] _drawn = new Texture2D[2];   // lit, unlit
    private static string _drawnOf;
    private static Rect _ink;

    /// <summary>
    /// The words in neon, lit or unlit, each drawn the first time it is asked for and kept for the
    /// session. <paramref name="ink"/>: the box of the letters' caps in the picture, in its pixels,
    /// from the bottom left, the lean included; the same for both. Throws for a character the mod
    /// has no letter for.
    /// </summary>
    internal static Texture2D Draw(string words, bool lit, out Rect ink)
    {
        int which = lit ? 0 : 1;
        if (_drawnOf != words)
        {
            _drawn[0] = _drawn[1] = null;
            _drawnOf = words;
        }
        if (_drawn[which] != null)
        {
            ink = _ink;
            return _drawn[which];
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var placed = Lay(words, out float wide);

        // The letters' box, leaning: from the top of the first one's left edge to the foot of the
        // last one's right edge. The picture has the light's room round it, in whole blocks of four.
        float spanX = wide + Lean;
        int w = 4 * Mathf.CeilToInt((spanX + 2f * Room) * CapPixels / 4f);
        int h = 4 * Mathf.CeilToInt((1f + 2f * Room) * CapPixels / 4f);
        float left = (w / (float)CapPixels - spanX) / 2f + Lean;   // where a letter's x = 0 is, at the baseline
        float bottom = (h / (float)CapPixels - 1f) / 2f;

        // Plain arithmetic only in here: each of Unity's own helpers is a call into the game, and this
        // runs for every pixel.
        var px = new Color32[w * h];
        float sigma = Core / 2.3548f, glassSigma = GlassWide / 2.3548f, solid = Glass, edge = 1f / CapPixels;
        for (int j = 0; j < h; j++)
        {
            float y = (j + 0.5f) / CapPixels - bottom;
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) / CapPixels - left + Lean * y;   // straightened: the letters' own x

                float d = 9f;
                foreach (var (at, letter) in placed)
                    if (x > at - Room && x < at + letter.Width + Room)
                        d = Math.Min(d, letter.Distance(x - at, y));

                float t = Math.Abs(d);
                ref var p = ref px[j * w + i];
                if (!lit)
                {
                    p.r = Pink.r;
                    p.g = Pink.g;
                    p.b = Pink.b;
                    p.a = (byte)(GlassStrength * MathF.Exp(-0.5f * (t / glassSigma) * (t / glassSigma)) * 255f + 0.5f);
                    continue;
                }

                float white = MathF.Exp(-0.5f * (t / sigma) * (t / sigma));
                float glass = Math.Clamp((solid - t) / edge + 0.5f, 0f, 1f);
                float a = Math.Max(glass, Near * MathF.Exp(-t / NearFall) + Halo * MathF.Exp(-t / HaloFall));
                if (d < 0f) a = Math.Max(a, Between);

                // Nothing at all at the picture's edge, so it never shows as a box.
                float rim = Math.Min(Math.Min(i + 0.5f, w - i - 0.5f), Math.Min(j + 0.5f, h - j - 0.5f)) / CapPixels;
                if (rim < Fade) a *= Smooth(rim / Fade);

                p.r = Mix(Red.r, White.r, white);
                p.g = Mix(Red.g, White.g, white);
                p.b = Mix(Red.b, White.b, white);
                p.a = (byte)(Math.Clamp(a, 0f, 1f) * 255f + 0.5f);
            }
        }

        // Smaller copies for smaller screens, or the thin tubes would sparkle as the picture shrinks.
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = lit ? "LB8P_NeonLetters" : "LB8P_NeonLettersUnlit",
            hideFlags = HideFlags.DontUnloadUnusedAsset,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        // Sharp at every texture quality in the game's settings, which otherwise drops the finest copy.
        try { tex.ignoreMipmapLimit = true; }
        catch { /* only softer at the lowest texture qualities */ }
        tex.SetPixels32((Il2CppStructArray<Color32>)px);
        tex.Apply(true, true);

        _ink = new Rect((left - Lean) * CapPixels, bottom * CapPixels, spanX * CapPixels, CapPixels);
        _drawn[which] = tex;
        Plugin.Log.LogInfo($"[logo] neon letters drawn{(lit ? "" : " unlit")}: {w}x{h}, caps {CapPixels} px, in {watch.ElapsedMilliseconds} ms");
        ink = _ink;
        return tex;
    }

    private static byte Mix(byte from, byte to, float by) => (byte)(from + (to - from) * by + 0.5f);

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    /// <summary>Each letter where it goes along the line, and the line's width, in cap heights.</summary>
    private static List<(float, Glyph)> Lay(string words, out float wide)
    {
        var placed = new List<(float, Glyph)>();
        float x = 0f, end = 0f;
        for (int i = 0; i < words.Length; i++)
        {
            char c = words[i];
            if (c == ' ') { x += Space - Gap; continue; }

            var letter = Letter(c);
            placed.Add((x, letter));
            end = x + letter.Width;
            string pair = i + 1 < words.Length ? new string(new[] { c, words[i + 1] }) : null;
            x = end + (pair != null && Pairs.TryGetValue(pair, out float close) ? close : Gap);
        }
        wide = end;
        return placed;
    }

    // ------------------------------------------------------------------ the shapes

    /// <summary>A box from (x0, y0) to (x1, y1), its corners bent: top right, bottom right, top left, bottom left.</summary>
    private readonly struct Box
    {
        private readonly float _cx, _cy, _hx, _hy, _tr, _br, _tl, _bl;

        internal Box(float x0, float y0, float x1, float y1, float tr = Bend, float br = Bend, float tl = Bend, float bl = Bend)
        {
            _hx = (x1 - x0) / 2f;
            _hy = (y1 - y0) / 2f;
            _cx = x0 + _hx;
            _cy = y0 + _hy;
            _tr = tr; _br = br; _tl = tl; _bl = bl;
        }

        /// <summary>How far a point is outside the box, or inside it (negative).</summary>
        internal float Distance(float x, float y)
        {
            float px = x - _cx, py = y - _cy;
            float r = px > 0f ? (py > 0f ? _tr : _br) : (py > 0f ? _tl : _bl);
            float qx = Math.Abs(px) - _hx + r, qy = Math.Abs(py) - _hy + r;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            return Math.Min(Math.Max(qx, qy), 0f) + MathF.Sqrt(ox * ox + oy * oy) - r;
        }
    }

    /// <summary>A letter: its ink, the parts of it run together over <see cref="Join"/>, less its counters.</summary>
    private sealed class Glyph
    {
        internal float Width;
        internal Box[] Ink;
        internal Box[] Counters = Array.Empty<Box>();
        internal float Join;

        /// <summary>How far a point is from the letter's edge, where its tube runs: negative inside the ink.</summary>
        internal float Distance(float x, float y)
        {
            float d = 9f;
            foreach (var part in Ink)
            {
                float e = part.Distance(x, y);
                if (Join > 0f)
                {
                    // Run together, as glass bent round a joint: no sharp inside corner.
                    float k = Math.Max(Join - Math.Abs(d - e), 0f) / Join;
                    d = Math.Min(d, e) - k * k * Join / 4f;
                }
                else d = Math.Min(d, e);
            }
            foreach (var counter in Counters) d = Math.Max(d, -counter.Distance(x, y));
            return d;
        }
    }

    private static readonly Dictionary<char, Glyph> _letters = new();

    private static Glyph Letter(char c)
    {
        if (_letters.TryGetValue(c, out var made)) return made;

        const float W = Wide, N = Narrow, R = Wide / 2f, r = R - Stem, Hairline = 0.01f;
        var stem = new Box(0f, 0f, Stem, 1f);
        var top = new Box(0f, 1f - Bar, N, 1f);
        var mid = new Box(0f, Mid - Bar / 2f, N * 0.85f, Mid + Bar / 2f);
        Glyph g = c switch
        {
            'F' => new Glyph { Width = N, Ink = new[] { stem, top, mid } },
            'E' => new Glyph { Width = N, Ink = new[] { stem, top, mid, new Box(0f, 0f, N, Bar) } },
            'L' => new Glyph { Width = Ell, Ink = new[] { stem, new Box(0f, 0f, Ell, Bar) } },
            // Round at the foot: a semicircle the letter's width, thinning to the horizontals' weight.
            'U' => new Glyph
            {
                Width = W,
                Ink = new[] { new Box(0f, 0f, W, 1f, Bend, R, Bend, R) },
                Counters = new[] { new Box(Stem, Bar, W - Stem, 1.5f, 0f, r, 0f, r) },
            },
            'O' => new Glyph
            {
                Width = W,
                Ink = new[] { new Box(0f, 0f, W, 1f, R, R, R, R) },
                Counters = new[] { new Box(Stem, Bar, W - Stem, 1f - Bar, r, r, r, r) },
            },
            // Square at the stem, round where the bowl turns.
            'D' => new Glyph
            {
                Width = W,
                Ink = new[] { new Box(0f, 0f, W, 1f, R, R, Bend, Bend) },
                Counters = new[] { new Box(Stem, Bar, W - Stem, 1f - Bar, r, r, Hairline, Hairline) },
            },
            // A round crown over two straight legs, and the crossbar low, as the sign's A has them.
            'A' => new Glyph
            {
                Width = W,
                Ink = new[] { new Box(0f, 0f, W, 1f, R, Bend, R, Bend) },
                Counters = new[]
                {
                    new Box(Stem, Cross + Bar / 2f, W - Stem, 1f - Bar, r, Hairline, r, Hairline),
                    new Box(Stem, -0.5f, W - Stem, Cross - Bar / 2f, Hairline, 0f, Hairline, 0f),
                },
            },
            // A cup on a stem, the cup's foot running into the stem.
            'Y' => new Glyph
            {
                Width = W,
                Ink = new[] { new Box(0f, Cup, W, 1f, Bend, R, Bend, R), new Box(W / 2f - Stem / 2f, 0f, W / 2f + Stem / 2f, Cup + Bar) },
                Counters = new[] { new Box(Stem, Cup + Bar, W - Stem, 1.5f, 0f, r, 0f, r) },
                Join = 0.04f,
            },
            _ => throw new ArgumentException($"no neon letter for '{c}'"),
        };
        _letters[c] = g;
        return g;
    }
}
