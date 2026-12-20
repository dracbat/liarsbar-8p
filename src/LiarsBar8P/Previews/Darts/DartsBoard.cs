using System;
using System.Collections.Generic;

namespace LiarsBar8P;

/// <summary>
/// The board the preview's darts are thrown at: a regulation dartboard at the size of the
/// developers' own, which is 1.62 times a regulation one (their board is 0.365 m from the middle to
/// the edge where a regulation board is 225.5 mm, and their code's bullseye radius, 25 mm, is a
/// regulation outer bull's 15.9 mm times 1.62). Its layout, its scoring and its picture are worked
/// out here in plain numbers, with nothing of Unity's, so the picture can be drawn away from the
/// game's thread (<see cref="Picture"/>).
///
/// Every point here is the board as the player sees it: metres from its middle, x to the right, y
/// up. The developers' code knows its board by points of its own (<see cref="DartsStage"/> turns one
/// into the other).
/// </summary>
internal static class DartsBoard
{
    private const float Scale = 1.62f;

    /// <summary>The bull, the 50.</summary>
    internal const float InnerBull = 0.00635f * Scale;

    /// <summary>The ring round it, the 25.</summary>
    internal const float OuterBull = 0.0159f * Scale;

    internal const float TrebleIn = 0.099f * Scale;
    internal const float TrebleOut = 0.107f * Scale;
    internal const float DoubleIn = 0.162f * Scale;
    internal const float DoubleOut = 0.170f * Scale;

    /// <summary>The board's edge: the black ring the numbers stand on ends here.</summary>
    internal const float Radius = 0.2255f * Scale;

    /// <summary>Where the numbers stand, between the doubles and the edge.</summary>
    internal const float NumberRing = 0.5f * (DoubleOut + Radius);

    /// <summary>The numbers clockwise from the top, as on every board.</summary>
    internal static readonly int[] Numbers = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };

    /// <summary>
    /// The parts of a board a dart can land in. The values of the first five are the developers' own
    /// for their scoring areas (their ring order: the lowest of the areas a dart is in counts).
    /// </summary>
    internal enum Area
    {
        Miss = -1,
        OuterBull = 0,
        InnerSingle = 1,
        Treble = 2,
        OuterSingle = 3,
        Double = 4,
        Bull = 5,
    }

    /// <summary>The four rings of a number, from the middle out, with their edges.</summary>
    internal static readonly (Area Ring, float In, float Out)[] Rings =
    {
        (Area.InnerSingle, OuterBull, TrebleIn),
        (Area.Treble, TrebleIn, TrebleOut),
        (Area.OuterSingle, TrebleOut, DoubleIn),
        (Area.Double, DoubleIn, DoubleOut),
    };

    /// <summary>Degrees anticlockwise from the right to the middle of this number's sector (20 is straight up).</summary>
    internal static double Middle(int sector) => 90.0 - 18.0 * sector;

    /// <summary>The sector (0 for the 20, then clockwise) this point is in.</summary>
    internal static int Sector(double x, double y)
    {
        double degrees = Math.Atan2(y, x) * 180.0 / Math.PI;
        int sector = (int)Math.Round((90.0 - degrees) / 18.0);
        return ((sector % 20) + 20) % 20;
    }

    /// <summary>The sector this number is in, or -1.</summary>
    internal static int SectorOf(int number) => Array.IndexOf(Numbers, number);

    /// <summary>What a dart here scores, the regulation way: 50, 25, a number once, twice or three times, or nothing off the doubles.</summary>
    internal static int Score(double x, double y, out Area area, out int number)
    {
        double r = Math.Sqrt(x * x + y * y);
        number = 0;
        if (r <= InnerBull) { area = Area.Bull; return 50; }
        if (r <= OuterBull) { area = Area.OuterBull; return 25; }
        if (r > DoubleOut) { area = Area.Miss; return 0; }

        number = Numbers[Sector(x, y)];
        if (r <= TrebleIn) { area = Area.InnerSingle; return number; }
        if (r <= TrebleOut) { area = Area.Treble; return 3 * number; }
        if (r <= DoubleIn) { area = Area.OuterSingle; return number; }
        area = Area.Double;
        return 2 * number;
    }

    /// <summary>How far this point is from the nearest line between two scores (metres): a wire, or the edge of the doubles.</summary>
    internal static double FromEdge(double x, double y)
    {
        double r = Math.Sqrt(x * x + y * y);
        double best = double.MaxValue;
        foreach (float ring in new[] { InnerBull, OuterBull, TrebleIn, TrebleOut, DoubleIn, DoubleOut })
            best = Math.Min(best, Math.Abs(r - ring));
        if (r > OuterBull && r < DoubleOut + 0.01)
        {
            // A sector's sides are 9 degrees either side of its middle: 0 and 18 here.
            double degrees = Math.Atan2(y, x) * 180.0 / Math.PI;
            double off = ((90.0 - degrees + 9.0) % 18.0 + 18.0) % 18.0;
            best = Math.Min(best, r * Math.Sin(Math.Min(off, 18.0 - off) * Math.PI / 180.0));
        }
        return best;
    }

    /// <summary>The middle of an area of a number (or of either bull), as the player sees the board.</summary>
    internal static (double X, double Y) Centre(Area area, int number)
    {
        if (area == Area.Bull) return (0.0, 0.0);
        if (area == Area.OuterBull) return (0.0, 0.5 * (InnerBull + OuterBull));
        int sector = SectorOf(number);
        if (sector < 0) return (0.0, 0.0);

        double r = 0.0;
        foreach (var (ring, inner, outer) in Rings)
            if (ring == area) r = 0.5 * (inner + outer);
        if (r <= 0.0) r = 0.5 * (DoubleOut + Radius);   // off the doubles: the number ring

        double a = Middle(sector) * Math.PI / 180.0;
        return (r * Math.Cos(a), r * Math.Sin(a));
    }

    /// <summary>
    /// One ring of one number as a flat shape (points as the player sees the board, in order round
    /// it): its two straight sides, the straight line across the ends of its inner arc, and its outer
    /// arc in <paramref name="steps"/> straight pieces drawn just round the outside of the true
    /// circle, so the whole of the true area is inside. The straight inner line cuts a sliver off
    /// the ring within instead, which the developers' scoring gives to that ring (the lowest of the
    /// areas a dart is in counts), so every point scores as the board shows it.
    /// </summary>
    internal static List<(double X, double Y)> Outline(int sector, double inner, double outer, int steps)
    {
        double middle = Middle(sector);
        double from = (middle - 9.0) * Math.PI / 180.0, to = (middle + 9.0) * Math.PI / 180.0;
        double step = (to - from) / steps;
        double round = outer / Math.Cos(step / 2.0);

        var points = new List<(double, double)>(steps + 3)
        {
            (inner * Math.Cos(from), inner * Math.Sin(from)),
            (inner * Math.Cos(to), inner * Math.Sin(to)),
        };
        for (int k = 0; k <= steps; k++)
        {
            double a = to - k * step;
            points.Add((round * Math.Cos(a), round * Math.Sin(a)));
        }
        return points;
    }

    /// <summary>"treble 20", "the bull": where a dart landed, for the log.</summary>
    internal static string Say(Area area, int number) => area switch
    {
        Area.Bull => "the bull",
        Area.OuterBull => "the outer bull",
        Area.InnerSingle => $"single {number} (inner)",
        Area.Treble => $"treble {number}",
        Area.OuterSingle => $"single {number} (outer)",
        Area.Double => $"double {number}",
        _ => "off the scoring rings",
    };

    // ------------------------------------------------------------------ the picture

    private const float Wire = 0.0022f;
    private const float Rim = 0.006f;
    private const float Shadow = 0.03f;

    private static readonly (float R, float G, float B) Dark = (0.105f, 0.098f, 0.09f);
    private static readonly (float R, float G, float B) Light = (0.91f, 0.86f, 0.74f);
    private static readonly (float R, float G, float B) Red = (0.77f, 0.13f, 0.16f);
    private static readonly (float R, float G, float B) Green = (0.09f, 0.47f, 0.23f);
    private static readonly (float R, float G, float B) Wires = (0.76f, 0.76f, 0.74f);
    private static readonly (float R, float G, float B) Surround = (0.07f, 0.066f, 0.062f);
    private static readonly (float R, float G, float B) Edge = (0.23f, 0.22f, 0.2f);

    /// <summary>
    /// The board as a picture of <paramref name="size"/> x <paramref name="size"/> pixels, RGBA, the
    /// bottom row first (as a texture takes it), covering <paramref name="extent"/> metres either
    /// side of the middle: the sectors in their colours, the wires, the black ring for the numbers
    /// (the numbers themselves are words over it), and a soft shadow round the edge. Four samples a
    /// pixel, so the wires are smooth. Plain arithmetic only: safe away from the game's thread.
    /// </summary>
    internal static byte[] Picture(int size, float extent)
    {
        var pixels = new byte[size * size * 4];
        double step = 2.0 * extent / size;
        double[] offsets = { 0.25, 0.75 };

        for (int py = 0; py < size; py++)
        {
            for (int px = 0; px < size; px++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                float grain = Grain(px, py);
                foreach (double oy in offsets)
                    foreach (double ox in offsets)
                    {
                        var (cr, cg, cb, ca) = Sample(-extent + (px + ox) * step, -extent + (py + oy) * step, grain);
                        r += cr * ca;
                        g += cg * ca;
                        b += cb * ca;
                        a += ca;
                    }
                if (a > 0f)
                {
                    r /= a;
                    g /= a;
                    b /= a;
                }
                int i = (py * size + px) * 4;
                pixels[i] = Byte(r);
                pixels[i + 1] = Byte(g);
                pixels[i + 2] = Byte(b);
                pixels[i + 3] = Byte(a / 4f);
            }
        }
        return pixels;
    }

    private static byte Byte(float v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255f)));

    /// <summary>The sisal's grain: a small, fixed lightening or darkening of each pixel.</summary>
    private static float Grain(int x, int y)
    {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return 1f + ((h & 1023) / 1023f - 0.5f) * 0.09f;
    }

    /// <summary>The colour and cover of the board at one point.</summary>
    private static (float R, float G, float B, float A) Sample(double x, double y, float grain)
    {
        double r = Math.Sqrt(x * x + y * y);
        if (r > Radius)
        {
            double t = (r - Radius) / Shadow;
            if (t >= 1.0) return (0f, 0f, 0f, 0f);
            float fade = (float)((1.0 - t) * (1.0 - t));
            return (0f, 0f, 0f, 0.6f * fade);
        }
        if (r > Radius - Rim) return With(Edge, 1f);
        if (r > DoubleOut + Wire / 2f) return With(Surround, 1f);

        // The wires: round every ring, and along every sector's sides from the outer bull out.
        foreach (float ring in new[] { InnerBull, OuterBull, TrebleIn, TrebleOut, DoubleIn, DoubleOut })
            if (Math.Abs(r - ring) <= Wire / 2f) return With(Wires, 1f);

        if (r <= InnerBull) return With(Red, grain);
        if (r <= OuterBull) return With(Green, grain);

        // A sector's sides are 9 degrees either side of its middle: 0 and 18 here.
        double degrees = Math.Atan2(y, x) * 180.0 / Math.PI;
        double off = ((90.0 - degrees + 9.0) % 18.0 + 18.0) % 18.0;
        if (r * Math.Sin(Math.Min(off, 18.0 - off) * Math.PI / 180.0) <= Wire / 2f) return With(Wires, 1f);

        bool even = Sector(x, y) % 2 == 0;   // the 20's sector and every other: dark singles, red rings
        bool scoringRing = (r > TrebleIn && r <= TrebleOut) || r > DoubleIn;
        var colour = scoringRing ? (even ? Red : Green) : (even ? Dark : Light);
        return With(colour, grain);
    }

    private static (float, float, float, float) With((float R, float G, float B) c, float grain) =>
        (c.R * grain, c.G * grain, c.B * grain, 1f);
}
