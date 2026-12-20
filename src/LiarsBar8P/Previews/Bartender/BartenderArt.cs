using System;
using System.Collections.Generic;
using System.Text;

namespace LiarsBar8P;

/// <summary>
/// The pictures for the bartender arcade preview (<see cref="BartenderPreview"/>), painted by the mod
/// as it opens, pixel by pixel. The game ships the arcade's code but none of its pictures, and its
/// drawing code reads fourteen sheets at fixed sizes and fixed places; these are stand-ins for every
/// one of them, made to those measures so the developers' own drawing code finds what it expects
/// where it expects it. Nothing of the game's art is read, copied or traced: there is none to read.
/// The only thing of the game's they use is its own 5x7 lettering, read from the player's install
/// while the game runs (<see cref="Paint"/>'s glyph reader), for the arcade's text and the initials.
///
/// Pure C# on purpose, with no type of the game's or of Unity's: what is drawn here can be looked at
/// outside the game, and nothing here can fail because the game changed. One uint a pixel,
/// 0xAABBGGRR (the arcade's own packing), top row first; a pixel is drawn where its alpha is 128 or
/// more, and nowhere else.
///
/// What the arcade's drawing code needs, and so what each sheet holds:
///   - The regulars: 11 rows of 11 frames, 24x30 each, facing right (the way they walk in). Only
///     the top 26 rows show over the counter; the legs below are hidden by it.
///   - The bartender: 8 frames of 24x34, facing left (towards the bar), standing at the taps.
///   - 28 small things in 16x16 cells: the mugs (full, empty, a third, two thirds), coins, the
///     joker, the shots of the bonus round, sweat and puffs, the pointer, the revolver's chambers,
///     the taps, speed lines, a skull, a star and a mug in the air.
///   - The revolver: 4 frames of 112x56, pointing left (at rest, turning, cocked, fired).
///   - The sign on the title screen, any size up to 240x86: here a picture only, with no words,
///     so it never claims a title for the developers' game.
///   - The lettering: ASCII 32 to 127 in 6x8 cells, 16 to a row.
///   - Four bars, each a back (the whole screen, opaque) and a front: the counters and the door
///     posts drawn over the regulars, see-through everywhere else.
/// </summary>
internal static class BartenderArt
{
    // ------------------------------------------------------------------ the sizes the arcade reads

    internal const int ScreenW = 320, ScreenH = 192;
    internal const int PatronW = 24, PatronH = 30, PatronFrames = 11, Kinds = 11;
    internal const int BartenderW = 24, BartenderH = 34, BartenderFrames = 8;
    internal const int Cell = 16, PropColumns = 8, Props = 28;
    internal const int RevolverW = 112, RevolverH = 56, RevolverFrames = 4;
    internal const int LogoW = 240, LogoH = 80;
    internal const int GlyphW = 6, GlyphH = 8, FontColumns = 16, FirstChar = 32, Chars = 96;
    internal const int Bars = 4, Lanes = 4;

    // The arcade's lanes: the wall behind the regulars from LaneTop, the counter strip the fronts
    // hold 24 rows below it, 16 rows tall, from the counter's left end to its right.
    private const int TopBar = 14, LaneHeight = 40, StripFromTop = 24, StripRows = 16;
    private const int CounterLeft = 22, CounterRight = 292, DoorPost = 6;

    /// <summary>One sheet: its size and its pixels, top row first.</summary>
    internal sealed class Picture
    {
        internal readonly int Width, Height;
        internal readonly uint[] Pixels;

        // Where (0, 0) is, and the box drawing is kept inside: the whole sheet, or one cell of it.
        private int _ox, _oy, _x0, _y0, _x1, _y1;

        internal Picture(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new uint[width * height];
            Whole();
        }

        internal void Whole() => Cell(0, 0, Width, Height);

        /// <summary>Draw inside this box only, with (0, 0) at its top left: one frame of a sheet.</summary>
        internal void Cell(int x, int y, int w, int h)
        {
            _ox = x;
            _oy = y;
            _x0 = Math.Max(0, x);
            _y0 = Math.Max(0, y);
            _x1 = Math.Min(Width, x + w);
            _y1 = Math.Min(Height, y + h);
        }

        internal void Dot(int x, int y, uint c)
        {
            x += _ox;
            y += _oy;
            if (x < _x0 || x >= _x1 || y < _y0 || y >= _y1) return;
            Pixels[y * Width + x] = c;
        }

        internal uint At(int x, int y)
        {
            x += _ox;
            y += _oy;
            return x < _x0 || x >= _x1 || y < _y0 || y >= _y1 ? 0u : Pixels[y * Width + x];
        }

        internal void Fill(int x, int y, int w, int h, uint c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++) Dot(i, j, c);
        }

        internal void Frame(int x, int y, int w, int h, uint c)
        {
            Fill(x, y, w, 1, c);
            Fill(x, y + h - 1, w, 1, c);
            Fill(x, y, 1, h, c);
            Fill(x + w - 1, y, 1, h, c);
        }

        /// <summary>A filled ellipse round a point that may fall between pixels.</summary>
        internal void Oval(float cx, float cy, float rx, float ry, uint c)
        {
            int xa = (int)Math.Floor(cx - rx - 1), xb = (int)Math.Ceiling(cx + rx + 1);
            int ya = (int)Math.Floor(cy - ry - 1), yb = (int)Math.Ceiling(cy + ry + 1);
            for (int y = ya; y <= yb; y++)
                for (int x = xa; x <= xb; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) Dot(x, y, c);
                }
        }

        /// <summary>A ring: the pixels between two circles round one point.</summary>
        internal void Ring(float cx, float cy, float outer, float inner, uint c)
        {
            int a = (int)Math.Floor(cx - outer - 1), b = (int)Math.Ceiling(cx + outer + 1);
            int ya = (int)Math.Floor(cy - outer - 1), yb = (int)Math.Ceiling(cy + outer + 1);
            for (int y = ya; y <= yb; y++)
                for (int x = a; x <= b; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = dx * dx + dy * dy;
                    if (d <= outer * outer && d > inner * inner) Dot(x, y, c);
                }
        }

        /// <summary>A one-pixel line from one point to another, both ends drawn.</summary>
        internal void Line(int x0, int y0, int x1, int y1, uint c)
        {
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                Dot(x0, y0, c);
                if (x0 == x1 && y0 == y1) return;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        /// <summary>A two-pixel-thick line: an arm or a leg.</summary>
        internal void Limb(int x0, int y0, int x1, int y1, uint c)
        {
            Line(x0, y0, x1, y1, c);
            Line(x0 + 1, y0, x1 + 1, y1, c);
            Line(x0, y0 + 1, x1, y1 + 1, c);
        }

        /// <summary>A filled triangle (any winding).</summary>
        internal void Tri(float ax, float ay, float bx, float by, float cx, float cy, uint c)
        {
            int x0 = (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx))), x1 = (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx)));
            int y0 = (int)Math.Floor(Math.Min(ay, Math.Min(by, cy))), y1 = (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
                    float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
                    float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
                    bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                    if (!(neg && pos)) Dot(x, y, c);
                }
        }

        /// <summary>
        /// A dark edge round everything drawn in the current box: each clear pixel touching a drawn
        /// one, side by side, takes <paramref name="c"/>. What makes a small figure read on any wall.
        /// </summary>
        internal void Ink(uint c)
        {
            var edge = new List<int>();
            for (int y = _y0; y < _y1; y++)
                for (int x = _x0; x < _x1; x++)
                {
                    if (Solid(x, y)) continue;
                    if (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1)) edge.Add(y * Width + x);
                }
            foreach (int i in edge) Pixels[i] = c;
        }

        private bool Solid(int x, int y) => x >= _x0 && x < _x1 && y >= _y0 && y < _y1 && Pixels[y * Width + x] >> 24 >= 128;

        /// <summary>One 5x7 letter of the game's lettering (35 noughts and ones, row after row), its top left here.</summary>
        internal void Letter(string rows, int x, int y, uint c, int scale = 1)
        {
            if (rows == null) return;
            for (int r = 0; r < 7; r++)
                for (int k = 0; k < 5; k++)
                    if (rows[r * 5 + k] == '1') Fill(x + k * scale, y + r * scale, scale, scale, c);
        }

        /// <summary>
        /// A box of another sheet copied here, turned by <paramref name="turns"/> radians about its
        /// middle, nearest pixel: for a mug in the air.
        /// </summary>
        internal void Turned(Picture from, int sx, int sy, int w, int h, float turns)
        {
            float cos = (float)Math.Cos(turns), sin = (float)Math.Sin(turns);
            float mx = w / 2f, my = h / 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - mx, dy = y + 0.5f - my;
                    int fx = (int)Math.Floor(cos * dx + sin * dy + mx), fy = (int)Math.Floor(-sin * dx + cos * dy + my);
                    if (fx < 0 || fy < 0 || fx >= w || fy >= h) continue;
                    uint c = from.Pixels[(sy + fy) * from.Width + sx + fx];
                    if (c >> 24 >= 128) Dot(x, y, c);
                }
        }

        /// <summary>A box of another sheet copied here at a whole-number scale, its clear pixels left clear.</summary>
        internal void Scaled(Picture from, int sx, int sy, int w, int h, int dx, int dy, int scale)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    uint c = from.Pixels[(sy + y) * from.Width + sx + x];
                    if (c >> 24 >= 128) Fill(dx + x * scale, dy + y * scale, scale, scale, c);
                }
        }
    }

    /// <summary>All fourteen, as the arcade's art holds them.</summary>
    internal sealed class Sheets
    {
        internal Picture Patrons, Bartenders, PropSheet, Revolver, Logo, Font;
        internal readonly Picture[] Backs = new Picture[Bars], Fronts = new Picture[Bars];

        /// <summary>How many of the 14 are there, the arcade's own test of its art.</summary>
        internal int Count
        {
            get
            {
                int n = 0;
                foreach (var p in new[] { Patrons, Bartenders, PropSheet, Revolver, Logo, Font }) if (p != null) n++;
                foreach (var p in Backs) if (p != null) n++;
                foreach (var p in Fronts) if (p != null) n++;
                return n;
            }
        }

        internal long PixelCount
        {
            get
            {
                long n = 0;
                foreach (var p in new[] { Patrons, Bartenders, PropSheet, Revolver, Logo, Font }) if (p != null) n += p.Pixels.Length;
                foreach (var p in Backs) if (p != null) n += p.Pixels.Length;
                foreach (var p in Fronts) if (p != null) n += p.Pixels.Length;
                return n;
            }
        }
    }

    // ------------------------------------------------------------------ colours

    /// <summary>0xRRGGBB as the arcade packs it: 0xAABBGGRR, solid.</summary>
    private static uint Hex(int rgb) => 0xFF000000u | (uint)(rgb & 0xFF) << 16 | (uint)(rgb >> 8 & 0xFF) << 8 | (uint)(rgb >> 16 & 0xFF);

    /// <summary>The same colour, darker (below 1) or lighter (above 1).</summary>
    private static uint Tone(uint c, float f)
    {
        int r = (int)(c & 0xFF), g = (int)(c >> 8 & 0xFF), b = (int)(c >> 16 & 0xFF);
        if (f <= 1f) { r = (int)(r * f); g = (int)(g * f); b = (int)(b * f); }
        else
        {
            float t = Math.Min(1f, f - 1f);
            r += (int)((255 - r) * t); g += (int)((255 - g) * t); b += (int)((255 - b) * t);
        }
        return 0xFF000000u | (uint)b << 16 | (uint)g << 8 | (uint)r;
    }

    private static readonly uint Ink = Hex(0x0A0608), Black = Hex(0x0E0A0C), White = Hex(0xFFFAF0), Cream = Hex(0xF6ECD6),
                                 Gold = Hex(0xFFC850), GoldDark = Hex(0xB07A20), Amber = Hex(0xF0A430), AmberDark = Hex(0xC07818),
                                 Foam = Hex(0xFAF4E6), Glass = Hex(0xBCD8E6), GlassDark = Hex(0x7898A8), Steel = Hex(0x7C8690),
                                 SteelDark = Hex(0x3A4048), SteelLight = Hex(0xC4CCD4), Brass = Hex(0xD8A040), Red = Hex(0xE03A34),
                                 Green = Hex(0x5CD050), GreenDark = Hex(0x2E8A30), Sweat = Hex(0x8CD0F8), Smoke = Hex(0xB8B4B8);

    // ------------------------------------------------------------------ all of it

    /// <summary>
    /// Every sheet, painted. <paramref name="glyph"/> gives the game's own 5x7 lettering for a
    /// character: 35 noughts and ones, row after row (spaces allowed), or null. A character it has
    /// no answer for stays blank.
    /// </summary>
    internal static Sheets Paint(Func<char, string> glyph)
    {
        var sheets = new Sheets();
        var letters = new Dictionary<char, string>();
        string Glyph(char c)
        {
            if (letters.TryGetValue(c, out string kept)) return kept;
            return letters[c] = Rows(glyph, c);
        }

        sheets.Font = PaintFont(Glyph);
        sheets.PropSheet = PaintProps();
        sheets.Patrons = PaintPatrons(Glyph);
        sheets.Bartenders = PaintBartender();
        sheets.Revolver = PaintRevolver();
        sheets.Logo = PaintLogo(sheets.PropSheet);
        for (int bar = 0; bar < Bars; bar++)
        {
            sheets.Backs[bar] = PaintBack(Themes[bar]);
            sheets.Fronts[bar] = PaintFront(Themes[bar]);
        }
        return sheets;
    }

    /// <summary>The game's rows for a character, as 35 noughts and ones, or null when they are not that.</summary>
    private static string Rows(Func<char, string> glyph, char c)
    {
        string raw;
        try { raw = glyph?.Invoke(c); }
        catch { raw = null; }
        if (raw == null) return null;
        var sb = new StringBuilder(35);
        foreach (char ch in raw)
        {
            if (ch == '0' || ch == '1') sb.Append(ch);
            else if (ch != ' ') return null;
        }
        return sb.Length == 35 ? sb.ToString() : null;
    }

    // ------------------------------------------------------------------ the lettering

    /// <summary>
    /// ASCII 32 to 127, each 5x7 at the top left of its 6x8 cell, white (the arcade colours it as
    /// it writes). The arcade writes its multiplier as a small 'x', which the game's lettering has as '*'.
    /// </summary>
    private static Picture PaintFont(Func<char, string> glyph)
    {
        var font = new Picture(FontColumns * GlyphW, Chars / FontColumns * GlyphH);
        for (int code = FirstChar; code < FirstChar + Chars; code++)
        {
            string rows = glyph(code == 'x' ? '*' : (char)code);
            int i = code - FirstChar;
            font.Letter(rows, i % FontColumns * GlyphW, i / FontColumns * GlyphH, White);
        }
        return font;
    }

    // ------------------------------------------------------------------ the regulars

    private enum Ears : byte { Round, Small, Pointy, Long, None }

    [Flags]
    private enum Extra { None = 0, Belly = 1, Bowler = 2, Visor = 4, Horns = 8, Tusks = 16, Wide = 32, Shades = 64, TopHat = 128 }

    /// <summary>One regular's colours and shape: no likeness of the game's characters is attempted.</summary>
    private readonly struct Look
    {
        internal readonly char Initial;
        internal readonly uint Fur, Muzzle, Shirt, Trim;
        internal readonly Ears Ears;
        internal readonly Extra Extra;

        internal Look(char initial, int fur, int muzzle, int shirt, int trim, Ears ears, Extra extra)
        {
            Initial = initial;
            Fur = Hex(fur);
            Muzzle = Hex(muzzle);
            Shirt = Hex(shirt);
            Trim = Hex(trim);
            Ears = ears;
            Extra = extra;
        }
    }

    /// <summary>
    /// The eleven regulars in the arcade's order: each a colour of its own, the first letter of the
    /// name the arcade prints for it on the shirt, and for some a touch of what it does in the game
    /// (a hat, a visor, horns, more width), so they can be told apart at a glance.
    /// </summary>
    private static readonly Look[] Cast =
    {
        new('S', 0x8A5A3C, 0xD8B088, 0x2F7F86, 0xF6ECD6, Ears.Round, Extra.None),
        new('B', 0xE49AA0, 0xF6C6C8, 0xC8932C, 0x4A2A10, Ears.Small, Extra.Belly),
        new('K', 0x9C9A96, 0xDAD8D2, 0x3F8A46, 0xFFC850, Ears.Round, Extra.Bowler),
        new('E', 0x5E9E5A, 0xC8E08A, 0x6A3F8E, 0xFFC850, Ears.None, Extra.Visor),
        new('T', 0x6A4430, 0xC8A47C, 0xA83A34, 0xF6ECD6, Ears.Small, Extra.Horns),
        new('C', 0xF0E8DA, 0xF4B8C8, 0xD0608A, 0xFFF4E0, Ears.Long, Extra.None),
        new('T', 0x7A8794, 0xB8C2CC, 0xD07A30, 0x2A1A0A, Ears.Small, Extra.Tusks),
        new('F', 0xE07A2E, 0xF6ECD6, 0x2C3E7A, 0xFFC850, Ears.Pointy, Extra.None),
        new('G', 0x7A8A3A, 0xC8C890, 0x6A4A2A, 0xF0E0B8, Ears.Round, Extra.Wide),
        new('D', 0xC8A464, 0xEAD8B0, 0xE4E4DC, 0xB07A20, Ears.Pointy, Extra.Shades),
        new('R', 0x4A4A52, 0x8A8A94, 0x3A3456, 0xFFC850, Ears.Round, Extra.TopHat),
    };

    private enum Face : byte { Plain, Closed, Shout, Look, Glance, Grin }

    private enum Holds : byte { Nothing, Mug, MugTipped, Open }

    /// <summary>One frame's pose: how high, how far the head leans, where each hand is, the face, what is held.</summary>
    private readonly struct Pose
    {
        internal readonly int Bob, Lean, FrontX, FrontY, BackX, BackY, Step;
        internal readonly Face Face;
        internal readonly Holds Holds;
        internal readonly bool Sweats;

        internal Pose(int bob, int lean, int fx, int fy, int bx, int by, int step, Face face, Holds holds, bool sweats = false)
        {
            Bob = bob; Lean = lean; FrontX = fx; FrontY = fy; BackX = bx; BackY = by; Step = step;
            Face = face; Holds = holds; Sweats = sweats;
        }
    }

    /// <summary>
    /// The arcade's eleven frames, in its order: standing, two steps, catching a slid mug, two of
    /// drinking, throwing the empty back, grabbing for the taps, the tell, cheering on the way out,
    /// and the tell's second look.
    /// </summary>
    private static readonly Pose[] PatronPoses =
    {
        new(0, 0, 17, 23, 7, 23, 0, Face.Plain, Holds.Nothing),
        new(0, 0, 19, 22, 6, 21, 1, Face.Plain, Holds.Nothing),
        new(1, 0, 15, 23, 9, 23, -1, Face.Plain, Holds.Nothing),
        new(0, 0, 21, 19, 8, 22, 0, Face.Plain, Holds.Open),
        new(0, 0, 19, 17, 7, 23, 0, Face.Plain, Holds.Mug),
        new(0, -1, 18, 13, 7, 23, 0, Face.Closed, Holds.MugTipped),
        new(0, 1, 22, 14, 6, 20, 0, Face.Shout, Holds.Open),
        new(0, 1, 21, 17, 20, 21, 0, Face.Plain, Holds.Open),
        new(0, 0, 16, 15, 7, 23, 0, Face.Look, Holds.Nothing, true),
        new(-1, 0, 21, 3, 4, 4, 0, Face.Grin, Holds.Open),
        new(0, 0, 16, 15, 7, 23, 0, Face.Glance, Holds.Nothing, true),
    };

    private static Picture PaintPatrons(Func<char, string> glyph)
    {
        var sheet = new Picture(PatronW * PatronFrames, PatronH * Kinds);
        for (int kind = 0; kind < Kinds; kind++)
            for (int frame = 0; frame < PatronFrames; frame++)
            {
                sheet.Cell(frame * PatronW, kind * PatronH, PatronW, PatronH);
                PaintPatron(sheet, Cast[kind], PatronPoses[frame], glyph(Cast[kind].Initial));
                sheet.Ink(Ink);
            }
        sheet.Whole();
        return sheet;
    }

    /// <summary>One regular in one pose, facing right, in the current cell.</summary>
    private static void PaintPatron(Picture p, in Look look, in Pose pose, string initial)
    {
        bool wide = (look.Extra & Extra.Wide) != 0;
        int b = pose.Bob, spread = wide ? 2 : 0;
        uint pants = Tone(look.Shirt, 0.45f), sleeveBack = Tone(look.Shirt, 0.72f), furBack = Tone(look.Fur, 0.78f);

        // Legs: below the counter's top, so mostly hidden, but a step shows at the hips.
        p.Fill(9 - pose.Step - spread / 2, 25 + b, 3, 5, pants);
        p.Fill(13 + pose.Step + spread / 2, 25 + b, 3, 5, pants);

        // The far arm, behind the body.
        int bsx = 8 - spread, bsy = 16 + b;
        int bhx = pose.BackX - spread, bhy = pose.BackY + (pose.BackY > 12 ? b : 0);
        p.Limb(bsx, bsy, bhx, bhy, sleeveBack);
        p.Fill(bhx, bhy, 2, 2, furBack);

        // The body: a rounded block, a little wider for the heavy, a belly for the guzzler.
        int left = 7 - spread, width = 11 + 2 * spread;
        p.Fill(left + 1, 15 + b, width - 2, 1, look.Shirt);
        p.Fill(left, 16 + b, width, 10, look.Shirt);
        if ((look.Extra & Extra.Belly) != 0) p.Oval(17.5f, 21.5f + b, 2.6f, 3.6f, look.Shirt);
        // The collar, and the initial on the chest.
        p.Dot(11, 15 + b, look.Trim);
        p.Dot(13, 15 + b, look.Trim);
        p.Dot(12, 16 + b, look.Trim);
        p.Letter(initial, 10, 18 + b, look.Trim);
        p.Fill(left, 25 + b, width, 1, Tone(look.Shirt, 0.6f));

        // The near arm: in front of the body, or behind the head when it is raised over it (a cheer),
        // so the face stays in sight.
        int fsx = 16 + spread, fsy = 16 + b;
        int fhx = pose.FrontX + spread, fhy = pose.FrontY + (pose.FrontY > 12 ? b : 0);
        bool raised = fhy < 9 && pose.Holds != Holds.Mug && pose.Holds != Holds.MugTipped;
        if (raised) NearArm(p, look, pose, fsx, fsy, fhx, fhy);
        PaintHead(p, look, pose);
        if (!raised) NearArm(p, look, pose, fsx, fsy, fhx, fhy);

        if (pose.Holds == Holds.Mug) SmallMug(p, fhx - 1, fhy - 6, false);
        else if (pose.Holds == Holds.MugTipped) SmallMug(p, fhx - 1, fhy - 6, true);

        if (pose.Sweats)
        {
            int sx = pose.Face == Face.Look ? 7 : 6, sy = pose.Face == Face.Look ? 6 : 8;
            p.Dot(sx, sy + b, Sweat);
            p.Fill(sx - 1, sy + 1 + b, 2, 2, Sweat);
        }
    }

    private static void NearArm(Picture p, in Look look, in Pose pose, int fsx, int fsy, int fhx, int fhy)
    {
        p.Limb(fsx, fsy, fhx, fhy, look.Shirt);
        if (pose.Holds == Holds.Open) p.Fill(fhx, fhy - 1, 2, 3, look.Fur);
        else p.Fill(fhx, fhy, 2, 2, look.Fur);
    }

    /// <summary>The head, its ears and whatever it wears, its face to the right.</summary>
    private static void PaintHead(Picture p, in Look look, in Pose pose)
    {
        bool wide = (look.Extra & Extra.Wide) != 0;
        int hx = 12 + pose.Lean, hy = 9 + pose.Bob;
        float cx = hx + 0.5f, cy = hy + 0.5f;

        switch (look.Ears)
        {
            case Ears.Round:
                p.Oval(cx - 3.6f, cy - 4.4f, 1.9f, 1.9f, look.Fur);
                p.Oval(cx + 0.4f, cy - 5.1f, 1.9f, 1.9f, look.Fur);
                p.Dot(hx - 4, hy - 5, look.Muzzle);
                p.Dot(hx, hy - 5, look.Muzzle);
                break;
            case Ears.Small:
                p.Tri(cx - 4.6f, cy - 2.6f, cx - 3.6f, cy - 6.6f, cx - 1.2f, cy - 4f, look.Fur);
                p.Tri(cx - 0.6f, cy - 4.4f, cx + 1.2f, cy - 7.2f, cx + 3f, cy - 4.2f, look.Fur);
                break;
            case Ears.Pointy:
                p.Tri(cx - 5f, cy - 2.4f, cx - 3.6f, cy - 9f, cx - 0.8f, cy - 4f, look.Fur);
                p.Tri(cx - 1f, cy - 4.4f, cx + 1.2f, cy - 9.4f, cx + 3.4f, cy - 3.6f, look.Fur);
                p.Line(hx - 3, hy - 4, hx - 3, hy - 7, look.Muzzle);
                p.Line(hx + 1, hy - 5, hx + 1, hy - 7, look.Muzzle);
                break;
            case Ears.Long:
                p.Oval(cx - 2.6f, cy - 6.6f, 1.4f, 3.8f, look.Fur);
                p.Oval(cx + 0.8f, cy - 7.2f, 1.4f, 3.9f, look.Fur);
                p.Line(hx - 3, hy - 9, hx - 3, hy - 5, look.Muzzle);
                p.Line(hx, hy - 9, hx, hy - 6, look.Muzzle);
                break;
        }

        p.Oval(cx, cy, wide ? 5.7f : 5.2f, 5.0f, look.Fur);
        // The muzzle and nose, at the front.
        p.Oval(cx + 3.8f, cy + 1.7f, 2.6f, 2.0f, look.Muzzle);
        p.Dot(hx + 6, hy, Black);

        // The eye.
        switch (pose.Face)
        {
            case Face.Closed:
                p.Fill(hx + 2, hy - 1, 2, 1, Black);
                break;
            case Face.Grin:
                p.Dot(hx + 2, hy - 1, Black);
                p.Dot(hx + 3, hy - 2, Black);
                p.Dot(hx + 4, hy - 1, Black);
                break;
            default:
                p.Fill(hx + 2, hy - 2, 2, 2, White);
                int px = pose.Face == Face.Glance ? hx + 2 : hx + 3, py = pose.Face == Face.Look ? hy - 2 : hy - 1;
                p.Dot(px, py, Black);
                if (pose.Face == Face.Look) p.Fill(hx + 1, hy - 3, 3, 1, Tone(look.Fur, 0.5f));
                break;
        }

        // The mouth.
        switch (pose.Face)
        {
            case Face.Shout:
                p.Fill(hx + 4, hy + 3, 2, 2, Black);
                break;
            case Face.Grin:
                p.Fill(hx + 3, hy + 3, 3, 1, Black);
                p.Dot(hx + 6, hy + 2, Black);
                p.Dot(hx + 4, hy + 4, Red);
                break;
            default:
                p.Fill(hx + 4, hy + 3, 2, 1, Black);
                break;
        }

        // What it wears.
        var e = look.Extra;
        if ((e & Extra.Horns) != 0)
        {
            uint horn = Hex(0xF0E6C8);
            p.Fill(hx - 5, hy - 4, 2, 1, horn);
            p.Fill(hx - 6, hy - 6, 2, 2, horn);
            p.Fill(hx + 2, hy - 5, 2, 1, horn);
            p.Fill(hx + 3, hy - 7, 2, 2, horn);
        }
        if ((e & Extra.Tusks) != 0)
        {
            p.Fill(hx + 3, hy + 2, 1, 2, White);
            p.Fill(hx + 6, hy + 2, 1, 2, White);
        }
        if ((e & Extra.Shades) != 0)
        {
            p.Fill(hx + 1, hy - 2, 5, 2, Black);
            p.Dot(hx + 4, hy - 2, White);
        }
        if ((e & Extra.Visor) != 0)
        {
            uint visor = Hex(0x40B050);
            p.Fill(hx - 5, hy - 4, 10, 2, visor);
            p.Fill(hx + 4, hy - 3, 4, 1, Tone(visor, 0.7f));
        }
        if ((e & Extra.Bowler) != 0)
        {
            uint hat = Hex(0x2A2622);
            p.Oval(cx - 0.5f, cy - 5f, 4.3f, 2.8f, hat);
            p.Fill(hx - 6, hy - 4, 12, 1, hat);
            p.Fill(hx - 4, hy - 5, 8, 1, Tone(look.Trim, 0.9f));
        }
        if ((e & Extra.TopHat) != 0)
        {
            uint hat = Hex(0x18161C);
            p.Fill(hx - 4, hy - 9, 8, 5, hat);
            p.Fill(hx - 4, hy - 5, 8, 1, Gold);
            p.Fill(hx - 6, hy - 4, 12, 1, hat);
        }
    }

    /// <summary>A mug in a regular's hand, 5x6, upright or tipped to the mouth.</summary>
    private static void SmallMug(Picture p, int x, int y, bool tipped)
    {
        if (!tipped)
        {
            p.Fill(x, y + 1, 4, 5, Glass);
            p.Fill(x, y + 2, 4, 4, Amber);
            p.Fill(x, y, 4, 2, Foam);
            p.Fill(x + 4, y + 2, 1, 3, Glass);
            return;
        }
        // Tipped back towards the face: the foam end up at the mouth.
        p.Line(x - 2, y + 1, x + 2, y + 5, Glass);
        p.Line(x - 1, y + 1, x + 3, y + 5, Amber);
        p.Line(x, y + 1, x + 4, y + 5, Amber);
        p.Line(x + 1, y + 1, x + 4, y + 4, Glass);
        p.Fill(x - 2, y, 2, 2, Foam);
    }

    // ------------------------------------------------------------------ the bartender

    private enum Mood : byte { Calm, Busy, Scared }

    private readonly struct Stance
    {
        internal readonly int Bob, Lean, FrontX, FrontY, BackX, BackY, Step;
        internal readonly Mood Mood;
        internal readonly bool Open;

        internal Stance(int bob, int lean, int fx, int fy, int bx, int by, int step, Mood mood, bool open = false)
        {
            Bob = bob; Lean = lean; FrontX = fx; FrontY = fy; BackX = bx; BackY = by; Step = step; Mood = mood; Open = open;
        }
    }

    /// <summary>The arcade's eight: standing, pouring at the tap, two steps, catching, sliding a mug, sweating, and down.</summary>
    private static readonly Stance[] BartenderStances =
    {
        new(0, 0, 6, 24, 17, 24, 0, Mood.Calm),
        new(0, 0, 1, 13, 17, 24, 0, Mood.Busy),
        new(0, 0, 4, 22, 18, 22, 1, Mood.Calm),
        new(1, 0, 8, 24, 15, 24, -1, Mood.Calm),
        new(0, 0, 1, 21, 16, 22, 0, Mood.Busy, true),
        new(0, -1, 0, 18, 15, 21, 0, Mood.Busy, true),
        new(0, 0, 4, 12, 18, 12, 0, Mood.Scared, true),
        default,
    };

    private static readonly uint Skin = Hex(0xE8B48C), Hair = Hex(0x3A2414), Shirt = Hex(0xF2F0E8), Vest = Hex(0x2C2228),
                                 Tie = Hex(0xC83A34), Apron = Hex(0xE6E2D6), Trousers = Hex(0x2A2A34), Shoes = Hex(0x141418);

    private static Picture PaintBartender()
    {
        var sheet = new Picture(BartenderW * BartenderFrames, BartenderH);
        for (int frame = 0; frame < BartenderFrames; frame++)
        {
            sheet.Cell(frame * BartenderW, 0, BartenderW, BartenderH);
            if (frame == BartenderFrames - 1) PaintBartenderDown(sheet);
            else PaintBartender(sheet, BartenderStances[frame]);
            sheet.Ink(Ink);
        }
        sheet.Whole();
        return sheet;
    }

    /// <summary>The bartender standing, facing left: white shirt, dark waistcoat, bow tie, apron.</summary>
    private static void PaintBartender(Picture p, in Stance s)
    {
        int b = s.Bob;

        // Legs and shoes, the toes to the left.
        p.Fill(8 - s.Step, 25 + b, 3, 7 - b, Trousers);
        p.Fill(12 + s.Step, 25 + b, 3, 7 - b, Trousers);
        p.Fill(6 - s.Step, 32, 5, 2, Shoes);
        p.Fill(11 + s.Step, 32, 4, 2, Shoes);

        // The far arm.
        int bhx = s.BackX, bhy = s.BackY + (s.BackY > 14 ? b : 0);
        p.Limb(15, 15 + b, bhx, bhy, Tone(Shirt, 0.8f));
        p.Fill(bhx, bhy, 2, 2, Tone(Skin, 0.85f));

        // Shirt, waistcoat, bow tie and the apron over the legs.
        p.Fill(8, 13 + b, 8, 1, Shirt);
        p.Fill(7, 14 + b, 10, 11, Vest);
        p.Fill(10, 14 + b, 4, 3, Shirt);
        p.Dot(11, 17 + b, Shirt);
        p.Dot(12, 17 + b, Shirt);
        p.Fill(10, 13 + b, 4, 2, Tie);
        p.Fill(11, 13 + b, 2, 2, Tone(Tie, 0.7f));
        p.Fill(7, 22 + b, 10, 8, Apron);
        p.Fill(7, 22 + b, 10, 1, Tone(Apron, 0.8f));

        // The head: slicked hair, the eye and moustache at the front (left).
        int hx = 11 + s.Lean, hy = 7 + b;
        float cx = hx + 0.5f, cy = hy + 0.5f;
        p.Oval(cx, cy, 5f, 5.2f, Skin);
        for (int y = hy - 6; y <= hy - 2; y++)
            for (int x = hx - 6; x <= hx + 6; x++)
                if (p.At(x, y) == Skin) p.Dot(x, y, Hair);
        p.Fill(hx + 3, hy - 2, 2, 4, Hair);
        p.Dot(hx + 4, hy, Tone(Skin, 0.8f));
        p.Dot(hx - 6, hy + 1, Skin);
        p.Dot(hx - 5, hy + 1, Tone(Skin, 0.85f));

        if (s.Mood == Mood.Scared)
        {
            p.Fill(hx - 4, hy - 1, 2, 2, White);
            p.Dot(hx - 4, hy, Black);
            p.Fill(hx - 4, hy + 4, 2, 2, Black);
        }
        else
        {
            p.Fill(hx - 4, hy - 1, 2, 2, White);
            p.Dot(hx - 4, hy, Black);
            p.Fill(hx - 5, hy - 2, 3, 1, Hair);
            p.Fill(hx - 6, hy + 3, 4, 1, Hair);
            p.Dot(hx - 6, hy + 4, Hair);
            if (s.Mood == Mood.Busy) p.Dot(hx - 4, hy + 4, Black);
        }

        // The near arm.
        int fhx = s.FrontX, fhy = s.FrontY + (s.FrontY > 14 ? b : 0);
        p.Limb(8, 15 + b, fhx, fhy, Shirt);
        if (s.Open) p.Fill(fhx - 1, fhy - 1, 2, 3, Skin);
        else p.Fill(fhx, fhy, 2, 2, Skin);

        if (s.Mood == Mood.Scared)
        {
            p.Dot(hx + 6, hy - 5, Sweat);
            p.Fill(hx + 6, hy - 4, 2, 2, Sweat);
            p.Dot(hx - 7, hy - 3, Sweat);
            p.Fill(hx - 8, hy - 2, 2, 2, Sweat);
        }
    }

    /// <summary>The bartender down on the floor, face up, crossed eyes: after a live chamber.</summary>
    private static void PaintBartenderDown(Picture p)
    {
        // Legs to the right, the head to the left, flat on the floor.
        p.Fill(16, 29, 6, 3, Trousers);
        p.Fill(21, 27, 2, 4, Shoes);
        p.Fill(6, 27, 11, 6, Vest);
        p.Fill(6, 27, 3, 6, Shirt);
        p.Fill(9, 27, 7, 2, Apron);
        p.Fill(5, 29, 2, 3, Tie);
        p.Oval(3.5f, 29.5f, 3.6f, 3.6f, Skin);
        p.Fill(0, 26, 3, 3, Hair);
        p.Dot(2, 28, Black);
        p.Dot(4, 30, Black);
        p.Dot(4, 28, Black);
        p.Dot(2, 30, Black);
        p.Limb(10, 26, 13, 23, Shirt);
        p.Fill(13, 22, 2, 2, Skin);
    }

    // ------------------------------------------------------------------ the small things

    private static Picture PaintProps()
    {
        var sheet = new Picture(PropColumns * Cell, (Props + PropColumns - 1) / PropColumns * Cell);
        for (int i = 0; i < Props; i++)
        {
            sheet.Cell(i % PropColumns * Cell, i / PropColumns * Cell, Cell, Cell);
            PaintProp(sheet, i);
            // Speed lines stay bare; the mug in the air is a copy of the empty one, outline and all.
            if (i != 24 && i != 27) sheet.Ink(Ink);
        }
        sheet.Whole();
        return sheet;
    }

    private static void PaintProp(Picture p, int i)
    {
        switch (i)
        {
            case 0: Mug(p, 6); break;                      // full
            case 1: Mug(p, 99); break;                     // empty
            case 2: Mug(p, 10); break;                     // a third
            case 3: Mug(p, 8); break;                      // two thirds
            case 4: case 5: Coin(p, 8, 12, 3f, Gold, i == 5); break;
            case 6: case 7: CoinStack(p, i == 7); break;
            case 8: case 9: BossCoin(p, i == 9); break;
            case 10: Card(p, true); break;
            case 11: Card(p, false); break;
            case 12: Shot(p, Amber); break;
            case 13: Shot(p, Green); break;
            case 14: Drop(p, 7, 5, Green); break;
            case 15: Drop(p, 7, 6, Sweat); break;
            case 16:
                p.Oval(6.5f, 9.5f, 2.6f, 2.2f, Smoke);
                p.Oval(9.5f, 8.5f, 2.4f, 2.2f, Smoke);
                break;
            case 17:
                p.Oval(5.5f, 9.5f, 3.2f, 2.8f, Smoke);
                p.Oval(10f, 8f, 3.4f, 3f, Smoke);
                p.Oval(8f, 11.5f, 3f, 2.4f, Tone(Smoke, 1.2f));
                break;
            case 18: Pointer(p); break;
            case 19: Chamber(p, Brass); break;
            case 20: Chamber(p, Black); break;
            case 21: Chamber(p, Red); break;
            case 22: Tap(p, false); break;
            case 23: Tap(p, true); break;
            case 24:
                p.Fill(3, 4, 9, 1, White);
                p.Fill(1, 8, 12, 1, White);
                p.Fill(4, 12, 8, 1, White);
                break;
            case 25: Skull(p); break;
            case 26: Star(p); break;
            case 27: p.Turned(p, Cell, 0, Cell, Cell, 0.75f); break;   // the empty mug (cell 1), in the air
        }
    }

    /// <summary>A beer mug, its handle on the right; beer from row <paramref name="beerFrom"/> down (99: none).</summary>
    private static void Mug(Picture p, int beerFrom)
    {
        // The glass, with the beer in it and a head of foam on top of the beer.
        p.Fill(3, 4, 8, 11, Glass);
        p.Fill(3, 14, 8, 1, GlassDark);
        if (beerFrom < 14)
        {
            p.Fill(4, beerFrom, 6, 14 - beerFrom, Amber);
            p.Fill(8, beerFrom, 1, 14 - beerFrom, AmberDark);
            int foam = beerFrom <= 6 ? 2 : beerFrom - 2;
            p.Fill(beerFrom <= 6 ? 2 : 4, foam, beerFrom <= 6 ? 10 : 6, beerFrom <= 6 ? 4 : 2, Foam);
            if (beerFrom <= 6) { p.Dot(2, 6, Foam); p.Dot(11, 5, Foam); }
        }
        else
        {
            // Empty: the glass's far side and a little foam left at the rim.
            p.Fill(4, 5, 6, 9, Tone(Glass, 0.78f));
            p.Dot(4, 5, Foam);
            p.Dot(6, 5, Foam);
            p.Dot(9, 6, Foam);
        }
        p.Fill(4, 4, 1, 10, White);
        // The handle.
        p.Fill(11, 6, 3, 1, Glass);
        p.Fill(13, 6, 1, 6, Glass);
        p.Fill(11, 11, 3, 1, Glass);
    }

    private static void Coin(Picture p, int x, int y, float r, uint c, bool shine)
    {
        p.Oval(x + 0.5f, y + 0.5f, r, r, Tone(c, 0.72f));
        p.Oval(x, y, r - 0.8f, r - 0.8f, c);
        p.Dot(x - 1, y - 1, Tone(c, 1.5f));
        if (shine) Sparkle(p, x + 3, y - 4);
    }

    private static void CoinStack(Picture p, bool shine)
    {
        for (int k = 0; k < 3; k++)
        {
            int y = 13 - k * 2;
            p.Oval(8f, y + 0.5f, 4.2f, 1.8f, Tone(Gold, 0.7f));
            p.Oval(8f, y - 0.2f, 4.2f, 1.6f, Gold);
        }
        p.Dot(6, 8, Tone(Gold, 1.5f));
        if (shine) Sparkle(p, 12, 4);
    }

    private static void BossCoin(Picture p, bool shine)
    {
        p.Oval(8f, 10f, 5.4f, 5.4f, GoldDark);
        p.Oval(8f, 10f, 4.4f, 4.4f, Gold);
        p.Tri(8f, 6.2f, 11.4f, 10f, 4.6f, 10f, Hex(0xC8204A));
        p.Tri(8f, 13.8f, 11.4f, 10f, 4.6f, 10f, Hex(0x901838));
        p.Dot(7, 8, Hex(0xFF8098));
        if (shine) Sparkle(p, 13, 3);
    }

    private static void Sparkle(Picture p, int x, int y)
    {
        p.Dot(x, y, White);
        p.Dot(x - 1, y, Cream);
        p.Dot(x + 1, y, Cream);
        p.Dot(x, y - 1, Cream);
        p.Dot(x, y + 1, Cream);
    }

    /// <summary>A playing card standing up: face up with a jester's cap, or its back.</summary>
    private static void Card(Picture p, bool face)
    {
        p.Fill(4, 2, 8, 12, face ? White : Hex(0x8A1E2A));
        p.Frame(4, 2, 8, 12, face ? Red : Gold);
        if (face)
        {
            p.Tri(5.5f, 10.5f, 6.5f, 4.5f, 8f, 10.5f, Red);
            p.Tri(7.5f, 10.5f, 9.5f, 4.5f, 10.5f, 10.5f, Hex(0x6A3F8E));
            p.Dot(6, 4, Gold);
            p.Dot(9, 4, Gold);
            p.Fill(6, 11, 4, 1, Black);
        }
        else
        {
            for (int y = 4; y < 12; y++)
                for (int x = 6; x < 10; x++)
                    if (((x + y) & 1) == 0) p.Dot(x, y, Hex(0xC83A4A));
        }
    }

    private static void Shot(Picture p, uint drink)
    {
        p.Fill(5, 6, 6, 9, Glass);
        p.Fill(6, 9, 4, 5, drink);
        p.Fill(5, 14, 6, 1, GlassDark);
        p.Fill(5, 6, 1, 8, White);
        if (drink == Green) p.Dot(8, 10, Tone(Green, 1.5f));
    }

    private static void Drop(Picture p, int x, int y, uint c)
    {
        p.Dot(x, y, c);
        p.Fill(x - 1, y + 1, 3, 2, c);
        p.Oval(x + 0.5f, y + 4.5f, 2.4f, 2.4f, c);
        p.Dot(x - 1, y + 3, Tone(c, 1.5f));
    }

    private static void Pointer(Picture p)
    {
        p.Fill(6, 1, 4, 7, Gold);
        p.Tri(1.5f, 7.5f, 14.5f, 7.5f, 8f, 14.5f, Gold);
        p.Fill(7, 2, 1, 6, Tone(Gold, 1.4f));
    }

    private static void Chamber(Picture p, uint inside)
    {
        p.Oval(8f, 8f, 6.2f, 6.2f, SteelDark);
        p.Oval(8f, 8f, 5f, 5f, Steel);
        p.Oval(8f, 8f, 3.3f, 3.3f, inside);
        if (inside == Brass) p.Oval(8f, 8f, 1.2f, 1.2f, Tone(Brass, 0.6f));
        if (inside == Red) p.Dot(7, 7, Hex(0xFFB0A0));
        p.Dot(5, 5, SteelLight);
    }

    /// <summary>A beer tap: the handle up and the spout pointing down, or the handle pulled and beer running.</summary>
    private static void Tap(Picture p, bool pulled)
    {
        uint wood = Hex(0x7A4424);
        if (pulled) p.Limb(9, 9, 4, 2, wood);
        else p.Fill(7, 1, 3, 8, wood);
        p.Fill(pulled ? 4 : 7, pulled ? 1 : 1, 3, 2, Gold);
        p.Fill(5, 9, 7, 3, SteelLight);
        p.Fill(5, 11, 7, 1, Steel);
        p.Fill(7, 12, 2, 2, Steel);
        if (pulled) p.Fill(7, 14, 2, 2, Amber);
    }

    private static void Skull(Picture p)
    {
        p.Oval(8f, 7f, 5.2f, 4.8f, Cream);
        p.Fill(5, 10, 6, 4, Cream);
        p.Fill(5, 6, 2, 3, Black);
        p.Fill(9, 6, 2, 3, Black);
        p.Dot(7, 10, Black);
        p.Dot(8, 10, Black);
        for (int x = 5; x <= 10; x += 2) p.Dot(x, 13, Black);
    }

    private static void Star(Picture p)
    {
        const float cx = 8f, cy = 8.4f;
        for (int k = 0; k < 5; k++)
        {
            double a = -Math.PI / 2 + k * 2 * Math.PI / 5;
            double l = a - Math.PI / 5, r = a + Math.PI / 5;
            p.Tri((float)(cx + 7.2 * Math.Cos(a)), (float)(cy + 7.2 * Math.Sin(a)),
                  (float)(cx + 2.9 * Math.Cos(l)), (float)(cy + 2.9 * Math.Sin(l)),
                  (float)(cx + 2.9 * Math.Cos(r)), (float)(cy + 2.9 * Math.Sin(r)), Gold);
        }
        p.Oval(cx, cy, 3.1f, 3.1f, Gold);
        p.Dot(7, 6, Tone(Gold, 1.6f));
    }

    // ------------------------------------------------------------------ the revolver

    private static Picture PaintRevolver()
    {
        var sheet = new Picture(RevolverW * RevolverFrames, RevolverH);
        for (int frame = 0; frame < RevolverFrames; frame++)
        {
            sheet.Cell(frame * RevolverW, 0, RevolverW, RevolverH);
            PaintGun(sheet, frame);
            sheet.Ink(Ink);
            if (frame == 3) Flash(sheet);
        }
        sheet.Whole();
        return sheet;
    }

    /// <summary>A revolver pointing left: at rest (0), the cylinder turned (1), cocked (2), firing (3).</summary>
    private static void PaintGun(Picture p, int frame)
    {
        uint wood = Hex(0x6A3E22), woodLight = Hex(0x9A643A), woodDark = Hex(0x40240F), cylinder = Hex(0xA8B2BC);

        // The grip, slanting back and down.
        p.Tri(80f, 30f, 93f, 30f, 105f, 53f, wood);
        p.Tri(80f, 30f, 105f, 53f, 91f, 55f, wood);
        p.Line(84, 32, 95, 52, woodLight);
        p.Line(90, 31, 101, 51, woodDark);
        p.Oval(93f, 42f, 1.6f, 1.6f, Brass);

        // The barrel, with the rib and sight on top, its muzzle and the rod under it. It starts 13
        // pixels in from the frame's left edge, which leaves the flash room in front of it.
        p.Fill(16, 18, 42, 8, Steel);
        p.Fill(16, 17, 42, 1, SteelLight);
        p.Fill(16, 25, 42, 1, SteelDark);
        p.Fill(24, 26, 32, 3, SteelDark);
        p.Fill(24, 26, 32, 1, Steel);
        p.Fill(18, 14, 3, 3, Steel);
        p.Fill(13, 17, 4, 10, SteelDark);
        p.Fill(12, 20, 2, 4, Black);

        // The frame: the strap over the cylinder, the back behind it and the floor under it.
        p.Fill(56, 12, 32, 3, Steel);
        p.Fill(56, 12, 32, 1, SteelLight);
        p.Fill(82, 14, 8, 20, Steel);
        p.Fill(56, 33, 32, 4, Steel);
        p.Fill(56, 36, 32, 1, SteelDark);

        // The cylinder, its flutes moved along when it turns.
        p.Fill(59, 15, 22, 18, cylinder);
        p.Fill(58, 16, 24, 16, cylinder);
        p.Fill(59, 15, 22, 1, SteelLight);
        p.Fill(59, 32, 22, 1, SteelDark);
        int turn = frame == 1 ? 3 : 0;
        for (int k = -1; k < 5; k++)
        {
            int x = 60 + k * 6 + turn;
            if (x < 59 || x > 78) continue;
            p.Fill(x, 18, 2, 12, SteelDark);
            p.Fill(x + 2, 18, 1, 12, SteelLight);
        }

        // The hammer: down, or back and up when cocked.
        if (frame == 2)
        {
            p.Limb(86, 13, 92, 4, SteelDark);
            p.Fill(91, 2, 4, 3, SteelDark);
        }
        else
        {
            p.Fill(86, 9, 5, 6, SteelDark);
            p.Fill(89, 7, 4, 3, SteelDark);
        }

        // The guard, round under the frame, and the trigger, back when it is pulled.
        for (int y = 37; y <= 46; y++)
            for (int x = 64; x <= 84; x++)
            {
                float dx = x + 0.5f - 74f, dy = y + 0.5f - 37f, d = dx * dx + dy * dy;
                if (d <= 81f && d > 49f) p.Dot(x, y, Steel);
            }
        p.Fill(frame >= 2 ? 75 : 73, 37, 2, 5, SteelDark);
    }

    /// <summary>The flash at the muzzle, over the outline, as bright as it gets.</summary>
    private static void Flash(Picture p)
    {
        uint orange = Hex(0xFF8A20), yellow = Hex(0xFFE070);
        const float x = 11f, y = 22f;
        p.Tri(x, y, x - 11f, y - 12f, x - 5f, y - 2f, orange);
        p.Tri(x, y, x - 11f, y + 12f, x - 5f, y + 2f, orange);
        p.Tri(x, y, x - 13f, y, x - 3f, y - 6f, orange);
        p.Tri(x, y, x - 3f, y + 6f, x - 13f, y, orange);
        p.Tri(x, y, x - 1f, y - 13f, x - 3f, y - 4f, orange);
        p.Tri(x, y, x - 1f, y + 13f, x - 3f, y + 4f, orange);
        p.Oval(x - 3f, y, 5f, 6f, yellow);
        p.Oval(x - 3f, y, 2.4f, 3f, White);
    }

    // ------------------------------------------------------------------ the sign

    /// <summary>
    /// The sign on the title screen: a board with a foaming mug between two revolver cylinders.
    /// No words, so it never stands for a title the developers have not shown.
    /// </summary>
    private static Picture PaintLogo(Picture props)
    {
        var p = new Picture(LogoW, LogoH);
        uint board = Hex(0x3A2414), plank = Hex(0x2A180C), grain = Hex(0x4A2E1A);

        // The chains it hangs from.
        for (int y = 0; y < 6; y += 2)
        {
            p.Fill(44, y, 2, 1, Steel);
            p.Fill(194, y, 2, 1, Steel);
        }

        p.Fill(4, 6, 232, 70, board);
        for (int y = 16; y < 76; y += 12) p.Fill(6, y, 228, 1, plank);
        for (int k = 0; k < 18; k++) p.Fill(10 + (k * 37) % 210, 9 + (k * 23) % 62, 7 + k % 5, 1, grain);
        p.Frame(4, 6, 232, 70, Gold);
        p.Frame(6, 8, 228, 66, GoldDark);
        foreach (var (x, y) in new[] { (8, 10), (230, 10), (8, 70), (230, 70) }) p.Oval(x + 0.5f, y + 0.5f, 1.5f, 1.5f, Brass);

        // The mug, four times the bar's own.
        p.Scaled(props, 0, 0, Cell, Cell, 88, 8, 4);

        Cylinder(p, 46f, 41f);
        Cylinder(p, 194f, 41f);

        Sparkle(p, 80, 18);
        Sparkle(p, 160, 22);
        Sparkle(p, 78, 60);
        Sparkle(p, 158, 62);
        return p;
    }

    /// <summary>A revolver's cylinder from the front: six chambers, every one loaded.</summary>
    private static void Cylinder(Picture p, float cx, float cy)
    {
        p.Oval(cx, cy, 21f, 21f, SteelDark);
        p.Oval(cx, cy, 19.5f, 19.5f, Steel);
        p.Ring(cx, cy, 19.5f, 18f, SteelLight);
        for (int k = 0; k < 6; k++)
        {
            double a = k * Math.PI / 3 - Math.PI / 2;
            float x = cx + (float)(11.5 * Math.Cos(a)), y = cy + (float)(11.5 * Math.Sin(a));
            p.Oval(x, y, 5.4f, 5.4f, SteelDark);
            p.Oval(x, y, 4.2f, 4.2f, Brass);
            p.Oval(x, y, 1.6f, 1.6f, Tone(Brass, 0.6f));
            p.Dot((int)x - 2, (int)y - 2, Tone(Brass, 1.5f));
        }
        p.Oval(cx, cy, 3.2f, 3.2f, SteelDark);
    }

    // ------------------------------------------------------------------ the bars

    private enum Wall : byte { Brick, Neon, Lantern, Velvet }

    /// <summary>One bar's colours: its walls, its floor and its counter.</summary>
    private readonly struct Theme
    {
        internal readonly Wall Wall;
        internal readonly uint Base, Dark, Light, Accent, Floor, Top, Face, Rail;

        internal Theme(Wall wall, int @base, int dark, int light, int accent, int floor, int top, int face, int rail)
        {
            Wall = wall;
            Base = Hex(@base); Dark = Hex(dark); Light = Hex(light); Accent = Hex(accent);
            Floor = Hex(floor); Top = Hex(top); Face = Hex(face); Rail = Hex(rail);
        }
    }

    /// <summary>
    /// The arcade's four bars in its order, each a look of its own: bare brick, neon, red lacquer
    /// with lanterns, and velvet. The arcade prints each bar's name itself.
    /// </summary>
    private static readonly Theme[] Themes =
    {
        new(Wall.Brick, 0x5A2A22, 0x2E1410, 0x74382C, 0xF0C060, 0x2A1A12, 0xB87A44, 0x6E4222, 0xD0A040),
        new(Wall.Neon, 0x241A40, 0x140E26, 0x34285A, 0x40D8D0, 0x121018, 0x343448, 0x1E1E2C, 0xB8C4CC),
        new(Wall.Lantern, 0x7A1A16, 0x4A0C0A, 0x9A2A20, 0xE8B84A, 0x2A1210, 0xC83A2A, 0x7A1A12, 0xE8B84A),
        new(Wall.Velvet, 0x5A0E2A, 0x34061A, 0x7A1E3E, 0xE0B050, 0x1E0A10, 0x7A3420, 0x4A1A10, 0xE0B050),
    };

    private static readonly uint[] BottleColours = { Hex(0x3E8A4A), Hex(0xB8742A), Hex(0xC8D8E0), Hex(0x9A2A2A), Hex(0x4A5AA0) };

    /// <summary>A bar's back: its walls with a shelf of bottles behind each lane, the door at the left, the bartender's corner at the right.</summary>
    private static Picture PaintBack(in Theme t)
    {
        var p = new Picture(ScreenW, ScreenH);
        p.Fill(0, 0, ScreenW, ScreenH, t.Base);

        // The ceiling under the score line.
        p.Fill(0, 0, ScreenW, 12, Hex(0x140E12));
        p.Fill(0, 12, ScreenW, 2, t.Dark);

        for (int lane = 0; lane < Lanes; lane++)
        {
            int top = TopBar + lane * LaneHeight;
            WallFor(p, t, top, lane);

            // The shelf behind the bar and its bottles.
            p.Fill(30, top + 9, 250, 2, Tone(t.Face, 0.8f));
            p.Fill(30, top + 9, 250, 1, Tone(t.Top, 0.9f));
            for (int k = 0; k < 17; k++)
            {
                int x = 34 + k * 14 + (k * 7 + lane * 3) % 5;
                int h = 5 + (k + lane) % 3;
                uint c = BottleColours[(k * 3 + lane) % BottleColours.Length];
                p.Fill(x, top + 9 - h, 3, h, c);
                p.Fill(x + 1, top + 7 - h, 1, 2, c);
                p.Dot(x + 1, top + 6 - h, Gold);
                p.Dot(x, top + 9 - h + 2, Cream);
                p.Dot(x + 2, top + 9 - h, Tone(c, 1.4f));
            }

            // The door the regulars come in by.
            p.Fill(0, top, CounterLeft, StripFromTop, Hex(0x0C080A));
            p.Fill(CounterLeft - 3, top, 3, StripFromTop, Tone(t.Face, 1.1f));
            p.Fill(0, top, CounterLeft, 2, Tone(t.Face, 1.1f));
            p.Fill(8, top + 6, 6, 1, Tone(t.Accent, 0.5f));

            // The bartender's corner, darker.
            for (int y = top; y < top + StripFromTop; y++)
                for (int x = CounterRight; x < ScreenW; x++)
                    if (((x + y) & 3) == 0) p.Dot(x, y, t.Dark);

            // Under the counter strip: the floor at the door and in the bartender's corner, the
            // counter between (the front draws it again over everything).
            int strip = top + StripFromTop;
            Floor(p, t, 0, strip, CounterLeft, StripRows);
            Floor(p, t, CounterRight, strip, ScreenW - CounterRight, StripRows);
            p.Fill(CounterLeft, strip, CounterRight - CounterLeft, StripRows, t.Face);
        }

        Floor(p, t, 0, TopBar + Lanes * LaneHeight, ScreenW, ScreenH - (TopBar + Lanes * LaneHeight));
        return p;
    }

    private static void Floor(Picture p, in Theme t, int x, int y, int w, int h)
    {
        p.Fill(x, y, w, h, t.Floor);
        for (int j = y + 3; j < y + h; j += 4) p.Fill(x, j, w, 1, Tone(t.Floor, 0.7f));
        for (int j = y; j < y + h; j += 4)
            for (int i = x + (j / 4 % 2) * 9; i < x + w; i += 18) p.Dot(i, j + 1, Tone(t.Floor, 0.7f));
    }

    /// <summary>The wall behind one lane, in the bar's own way, over its 24 rows.</summary>
    private static void WallFor(Picture p, in Theme t, int top, int lane)
    {
        int bottom = top + StripFromTop;
        switch (t.Wall)
        {
            case Wall.Brick:
                for (int y = top; y < bottom; y++)
                {
                    int course = (y - top) / 4, inCourse = (y - top) % 4;
                    for (int x = 0; x < ScreenW; x++)
                    {
                        if (inCourse == 3) { p.Dot(x, y, t.Dark); continue; }
                        int shifted = x + (course % 2) * 5;
                        if (shifted % 10 == 9) { p.Dot(x, y, t.Dark); continue; }
                        int brick = shifted / 10 + course * 7 + lane * 13;
                        p.Dot(x, y, brick % 5 == 0 ? t.Light : brick % 7 == 0 ? Tone(t.Base, 0.85f) : t.Base);
                    }
                }
                // A copper pipe, and bare bulbs hanging from it on short cords.
                p.Fill(0, top + 1, ScreenW, 2, Hex(0x9A5A2A));
                p.Fill(0, top + 1, ScreenW, 1, Hex(0xC88A4A));
                foreach (int x in new[] { 100, 210 })
                {
                    p.Fill(x, top + 3, 1, 2, SteelDark);
                    p.Fill(x - 1, top + 5, 3, 1, SteelDark);
                    p.Oval(x + 0.5f, top + 7f, 1.6f, 1.6f, t.Accent);
                    p.Dot(x, top + 6, White);
                }
                break;

            case Wall.Neon:
                for (int y = top; y < bottom; y++)
                    for (int x = 0; x < ScreenW; x++)
                        if (x % 16 == 0 || (y - top) % 8 == 0) p.Dot(x, y, t.Light);
                // A blue tube along the top, a pink one in waves below the shelf.
                p.Fill(0, top + 2, ScreenW, 1, t.Accent);
                p.Fill(0, top + 1, ScreenW, 1, Tone(t.Accent, 0.45f));
                p.Fill(0, top + 3, ScreenW, 1, Tone(t.Accent, 0.45f));
                uint pink = Hex(0xF050B0);
                for (int x = 0; x < ScreenW; x++)
                {
                    int y = top + 15 + (int)Math.Round(2 * Math.Sin(x * 0.12 + lane));
                    p.Dot(x, y, pink);
                    p.Dot(x, y + 1, Tone(pink, 0.45f));
                }
                // Checks under the rail.
                for (int y = top + 19; y < bottom; y++)
                    for (int x = 0; x < ScreenW; x++)
                        if (((x / 4) + (y - top) / 4) % 2 == 0) p.Dot(x, y, t.Dark);
                break;

            case Wall.Lantern:
                // Gold posts, a gold key pattern under the shelf, and paper lanterns.
                for (int x = 28; x < ScreenW; x += 48) p.Fill(x, top, 3, StripFromTop, t.Accent);
                for (int x = 0; x < ScreenW; x++)
                {
                    int m = x % 8;
                    p.Dot(x, top + 13, t.Accent);
                    if (m == 0 || m == 4) p.Dot(x, top + 14, t.Accent);
                    if (m <= 4) p.Dot(x, top + 15, t.Accent);
                }
                p.Fill(0, top + 17, ScreenW, 7, t.Dark);
                foreach (int x in new[] { 52, 148, 244 })
                {
                    p.Fill(x, top, 1, 2, t.Accent);
                    p.Oval(x + 0.5f, top + 5.5f, 5.5f, 4f, Hex(0xE84A2A));
                    p.Oval(x - 1.5f, top + 4.5f, 1.4f, 1.4f, Hex(0xFFA060));
                    p.Fill(x - 3, top + 3, 1, 5, Hex(0xB02A1A));
                    p.Fill(x + 3, top + 3, 1, 5, Hex(0xB02A1A));
                    p.Fill(x - 2, top + 2, 5, 1, t.Accent);
                    p.Fill(x - 2, top + 9, 5, 1, t.Accent);
                    p.Fill(x, top + 10, 1, 3, t.Accent);
                }
                break;

            case Wall.Velvet:
                // Curtains in folds, a gold trim under the shelf, little lights over them.
                for (int y = top; y < bottom; y++)
                    for (int x = 0; x < ScreenW; x++)
                    {
                        int f = x % 12;
                        p.Dot(x, y, f < 2 ? t.Dark : f < 4 ? t.Base : f < 6 ? t.Light : f < 9 ? t.Base : Tone(t.Base, 0.8f));
                    }
                p.Fill(0, top + 13, ScreenW, 2, t.Accent);
                p.Fill(0, top + 15, ScreenW, 1, Tone(t.Accent, 0.6f));
                for (int x = 6; x < ScreenW; x += 12) p.Fill(x, top + 16, 1, 3, t.Accent);
                for (int x = 20; x < ScreenW; x += 40) Sparkle(p, x, top + 2);
                break;
        }
    }

    /// <summary>
    /// A bar's front: each lane's counter (its top, its front with panels and a foot rail) and the
    /// post of each door, drawn over the regulars; see-through everywhere else.
    /// </summary>
    private static Picture PaintFront(in Theme t)
    {
        var p = new Picture(ScreenW, ScreenH);
        for (int lane = 0; lane < Lanes; lane++)
        {
            int laneY = TopBar - 1 + lane * LaneHeight, s = laneY + StripFromTop + 1;
            int w = CounterRight - CounterLeft;

            p.Fill(CounterLeft, s, w, 1, Tone(t.Top, 1.3f));
            p.Fill(CounterLeft, s + 1, w, 3, t.Top);
            p.Fill(CounterLeft, s + 4, w, 1, Tone(t.Face, 0.55f));
            p.Fill(CounterLeft, s + 5, w, StripRows - 5, t.Face);
            for (int x = CounterLeft + 12; x < CounterRight - 6; x += 30)
            {
                p.Fill(x, s + 6, 1, 9, Tone(t.Face, 0.6f));
                p.Fill(x + 1, s + 6, 1, 9, Tone(t.Face, 1.15f));
            }
            p.Fill(CounterLeft, s + 11, w, 2, t.Rail);
            p.Fill(CounterLeft, s + 11, w, 1, Tone(t.Rail, 1.3f));
            p.Fill(CounterLeft, s + 15, w, 1, Tone(t.Face, 0.5f));
            p.Fill(CounterLeft, s, 2, StripRows, Tone(t.Face, 0.6f));
            p.Fill(CounterRight - 2, s, 2, StripRows, Tone(t.Face, 0.6f));
            if (t.Wall == Wall.Neon) p.Fill(CounterLeft, s, w, 1, t.Accent);

            // The door's post, in front of a regular coming in.
            p.Fill(0, laneY, DoorPost, StripFromTop + 1, Tone(t.Face, 1.1f));
            p.Fill(1, laneY, 1, StripFromTop + 1, Tone(t.Top, 1.2f));
            p.Fill(DoorPost - 1, laneY, 1, StripFromTop + 1, Tone(t.Face, 0.5f));
        }
        return p;
    }
}
