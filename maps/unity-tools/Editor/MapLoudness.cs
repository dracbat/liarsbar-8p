// How loud a map's sound is, and how loud it may be. Plain .NET, no Unity. One file for both sides, so they cannot
// disagree: the validator (MapSound.cs) measures the clips with it, and the mod is built with it too (LiarsBar8P.csproj
// links it) for its test command "map music level" (src/LiarsBar8P/Maps/MapLevels.cs).
using System;
using System.Collections.Generic;

namespace LB8P
{
    /// <summary>
    /// The rule: people play with voice chat, so a map's sound stays well under a voice, and nobody has to turn it down
    /// to hear a friend. All figures are dB at a seated player's ear with every slider of the game at full; a voice is
    /// taken as about -20 (an assumption: the game levels voices itself, somewhere from -18 to -26).
    /// </summary>
    internal static class SoundLevels
    {
        internal const double Voice = -20;
        /// <summary>What to aim for: 12 dB under a voice for the start music, 23 for the match music, 27 for the room.</summary>
        internal const double StartAim = -32, MatchAim = -43, RoomAim = -47, ShotAim = -38;
        /// <summary>Never above: the start music on average, the match music in any 3 seconds, the room's steady sounds together, a single sound's loudest 0.4 s.</summary>
        internal const double StartMost = -29, MatchMost = -40, RoomMost = -44, ShotMost = -33;
        /// <summary>Under this nobody hears it.</summary>
        internal const double StartLeast = -37, MatchLeast = -48;

        /// <summary>The game's mixer groups with its sliders at full, dB (build 27567326). Stingers hangs under Music.</summary>
        internal const double MusicGroup = -4.0, StingersGroup = 0.2, AmbienceGroup = 12.0;
        /// <summary>What the mod does to every sound of the room, and to one-shots (MapAudio.MapGain). Not to music.</summary>
        internal const double RoomGain = 0.7;
        /// <summary>A quarter of a dB is nothing to an ear, and more than the compression moves a level.</summary>
        internal const double Play = 0.25;

        internal static double Db(double amplitude) => amplitude <= 1e-6 ? Loudness.Nothing : 20 * Math.Log10(amplitude);

        /// <summary>Several sounds at once, or the mean over several places when divided by their number.</summary>
        internal static double Sum(IEnumerable<double> db, int over = 1)
        {
            double sum = 0;
            foreach (double x in db) sum += Math.Pow(10, x / 10);
            return sum <= 1e-12 ? Loudness.Nothing : 10 * Math.Log10(sum / over);
        }

        /// <summary>What distance leaves of a source, 0 to 1, by the engine's rules; <paramref name="blend"/> 0 is flat, 1 a point in the room.</summary>
        internal static double Fall(bool linear, double distance, double min, double max, double blend)
        {
            min = Math.Max(min, 1e-3);
            double d = Math.Min(Math.Max(distance, min), Math.Max(min, max));
            double left = !linear ? min / d : max > min ? 1 - (d - min) / (max - min) : distance <= min ? 1 : 0;
            return 1 + (left - 1) * Math.Min(Math.Max(blend, 0), 1);
        }
    }

    /// <summary>
    /// Loudness as ITU-R BS.1770-4 has it: weighted as an ear hears ("K"), the channels added, and for the average the
    /// quiet parts left out (gated at -70, then at 10 under what is left). In LUFS, which reads like dB below full scale.
    /// A mono clip counts as one channel, as the standard says. Feed it any length, block after block.
    /// </summary>
    internal sealed class Loudness
    {
        internal const double Nothing = -120;
        /// <summary>The standard's 0.4 s windows step by a tenth of a second: everything is kept in tenths.</summary>
        private const double Step = 0.1;

        private readonly int _channels, _step;
        private readonly Weight[] _weights;
        private readonly List<double> _tenths = new List<double>();
        private double _sum;
        private int _have;

        internal Loudness(int channels, int rate)
        {
            _channels = channels;
            _step = Math.Max(1, (int)Math.Round(rate * Step));
            _weights = new Weight[channels];
            for (int c = 0; c < channels; c++) _weights[c] = new Weight(rate);
        }

        /// <summary>The next samples, channels interleaved, whole frames only.</summary>
        internal void Add(float[] samples, int count)
        {
            for (int i = 0; i + _channels <= count; i += _channels)
            {
                for (int c = 0; c < _channels; c++)
                {
                    double y = _weights[c].Next(samples[i + c]);
                    _sum += y * y;
                }
                if (++_have < _step) continue;
                _tenths.Add(_sum / _step);
                _sum = 0;
                _have = 0;
            }
        }

        /// <summary>The average over the whole clip, gated.</summary>
        internal double Average()
        {
            var windows = new List<double>(Windows(4));
            double Mean(double over)
            {
                double sum = 0;
                int n = 0;
                foreach (double e in windows) if (Lufs(e) > over) { sum += e; n++; }
                return n > 0 ? sum / n : 0;
            }
            return Lufs(Mean(Math.Max(-70, Lufs(Mean(-70)) - 10)));
        }

        /// <summary>The loudest stretch of so many seconds (3, or 0.4). A shorter clip: all of it.</summary>
        internal double Loudest(double seconds)
        {
            double most = 0;
            foreach (double e in Windows((int)Math.Round(seconds / Step))) most = Math.Max(most, e);
            return Lufs(most);
        }

        private IEnumerable<double> Windows(int tenths)
        {
            var all = _tenths;
            // A clip of less than a tenth of a second is still a sound.
            if (all.Count == 0 && _have > 0) all = new List<double> { _sum / _step };
            tenths = Math.Min(tenths, all.Count);
            if (tenths == 0) yield break;
            for (int from = 0; from + tenths <= all.Count; from++)
            {
                double sum = 0;
                for (int i = 0; i < tenths; i++) sum += all[from + i];
                yield return sum / tenths;
            }
        }

        /// <summary>The weighted power of one channel's window by itself. Its first 40 ms only settle the filter.</summary>
        internal static double Power(float[] samples, int rate)
        {
            var w = new Weight(rate);
            int settle = Math.Min(samples.Length / 2, rate / 25);
            double sum = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double y = w.Next(samples[i]);
                if (i >= settle) sum += y * y;
            }
            return samples.Length > settle ? sum / (samples.Length - settle) : 0;
        }

        internal static double Lufs(double power) => power <= 1e-12 ? Nothing : -0.691 + 10 * Math.Log10(power);

        /// <summary>The K-weighting for one channel at any sample rate: a shelf for the head, then a low cut.</summary>
        private sealed class Weight
        {
            private readonly double _b0, _b1, _b2, _a1, _a2, _c1, _c2;
            private double _x1, _x2, _y1, _y2, _z1, _z2;

            internal Weight(int rate)
            {
                double k = Math.Tan(Math.PI * 1681.974450955533 / rate), q = 0.7071752369554196;
                double high = Math.Pow(10, 3.999843853973347 / 20), band = Math.Pow(high, 0.4996667741545416), a0 = 1 + k / q + k * k;
                _b0 = (high + band * k / q + k * k) / a0;
                _b1 = 2 * (k * k - high) / a0;
                _b2 = (high - band * k / q + k * k) / a0;
                _a1 = 2 * (k * k - 1) / a0;
                _a2 = (1 - k / q + k * k) / a0;
                k = Math.Tan(Math.PI * 38.13547087602444 / rate);
                q = 0.5003270373238773;
                a0 = 1 + k / q + k * k;
                _c1 = 2 * (k * k - 1) / a0;
                _c2 = (1 - k / q + k * k) / a0;
            }

            internal double Next(double x)
            {
                double y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                double z = y - 2 * _y1 + _y2 - _c1 * _z1 - _c2 * _z2;
                // After a sound ends the filter rings on in numbers so small that they cost the processor dearly.
                if (y < 1e-30 && y > -1e-30) y = 0;
                if (z < 1e-30 && z > -1e-30) z = 0;
                _x2 = _x1; _x1 = x;
                _y2 = _y1; _y1 = y;
                _z2 = _z1; _z1 = z;
                return z;
            }
        }
    }
}
