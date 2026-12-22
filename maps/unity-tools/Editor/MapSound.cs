// A map's own music: "audio.start" (once, where the game plays its start music) and "audio.music" (through the match,
// in place of the bar's music). Both are optional: a map without them keeps the game's.
//   MapBuild      puts every clip the definition names into lb8p_map_<id>_assets (ClipPaths)
//   MapValidate   refuses what the mod could not play, or a player would hear as a fault (Validate, SelfTest)
// The fields are read as the mod reads them (src/LiarsBar8P/Maps/MapDefinition.cs, ReadStart and ReadMusic), so a
// definition the tools accept is one the mod takes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LB8P
{
    public static class MapSound
    {
        public const int MaxClips = 8;
        public const float MaxGap = 600f;
        public const float StartLeast = 6f, StartMost = 40f, PieceLeast = 45f, PieceMost = 420f;
        /// <summary>The game's music for the first round begins from 16 s after the start on (Liar's Chaos; Liar's Deck: 18 s), and the start music makes way for it.</summary>
        const float FirstRound = 16f;
        /// <summary>Everything a map lets be heard, the room's own sounds included.</summary>
        public const float SoundMB = 6f;
        /// <summary>A gap from here on is a pause: the ear no longer sets the end of one play against the beginning of the next.</summary>
        const float Pause = 1f;
        /// <summary>Long enough to hold a beat or two, so a loop that begins on a drum is not taken for a leap.</summary>
        const float Window = 0.5f;

        public sealed class Start { public string Clip; public float Volume = 0.6f; }
        public sealed class Music { public List<string> Clips = new List<string>(); public float Volume = 0.3f, GapMin, GapMax; }

        /// <summary>What the rules need to know about one clip.</summary>
        public sealed class Facts
        {
            public string Path;
            public float Length;
            public int Channels = 2, Rate = 44100;
            public AudioCompressionFormat Format = AudioCompressionFormat.Vorbis;
            public AudioClipLoadType LoadType = AudioClipLoadType.CompressedInMemory;
            public long Bytes;
            /// <summary>Its first and last half second as the game will hear them, channels interleaved. Null: could not be read.</summary>
            public float[] Head, Tail;
        }

        static readonly Regex Name = new Regex(@"^[A-Za-z0-9_.() -]{1,64}$");
        static bool Plain(string n) => !string.IsNullOrWhiteSpace(n) && Name.IsMatch(n) && n.Trim().Length == n.Length;

        // ------------------------------------------------------------------ the two fields

        public static Start ReadStart(object raw, out string why)
        {
            why = null;
            if (!(raw is JObj o)) { why = "audio.start is not a JSON object"; return null; }
            var s = new Start { Clip = o.Str("clip") };
            if (!Plain(s.Clip)) { why = $"audio.start's clip '{s.Clip}' is not a plain asset name"; return null; }
            why = Volume(o, "audio.start", ref s.Volume);
            return why == null ? s : null;
        }

        public static Music ReadMusic(object raw, out string why)
        {
            why = null;
            if (!(raw is JObj o)) { why = "audio.music is not a JSON object"; return null; }
            var clips = o.Arr("clips");
            if (clips == null || clips.Count == 0) { why = "audio.music names no clips"; return null; }
            if (clips.Count > MaxClips) { why = $"audio.music has {clips.Count} clips, at most {MaxClips}"; return null; }
            var m = new Music();
            foreach (var c in clips)
            {
                if (!Plain(c as string)) { why = $"audio.music's clip {m.Clips.Count + 1} ('{c}') is not a plain asset name"; return null; }
                m.Clips.Add((string)c);
            }
            why = Volume(o, "audio.music", ref m.Volume);
            if (why != null) return null;
            if (o.ContainsKey("gap"))
            {
                var g = o.Arr("gap");
                if (g == null || g.Count != 2 || !(g[0] is double a) || !(g[1] is double b) || !(a >= 0 && b >= a && b <= MaxGap))
                { why = $"audio.music's gap is not two numbers of seconds, the smaller first, 0 to {MaxGap}"; return null; }
                m.GapMin = (float)a;
                m.GapMax = (float)b;
            }
            return m;
        }

        static string Volume(JObj o, string where, ref float volume)
        {
            if (!o.ContainsKey("volume")) return null;
            if (!(o["volume"] is double v) || !(v >= 0 && v <= 1)) return $"{where}'s volume is not a number from 0 to 1";
            volume = (float)v;
            return null;
        }

        // ------------------------------------------------------------------ the clips

        /// <summary>The files of every clip the definition names: one-shots, start music and match music. For the assets bundle.</summary>
        public static IEnumerable<string> ClipPaths(MapDef def)
        {
            var audio = def.Raw.Obj("audio");
            var names = new HashSet<string>(OneShots(audio));
            if (audio?.Obj("start")?.Str("clip") is string start) names.Add(start);
            foreach (var c in audio?.Obj("music")?.Arr("clips") ?? new List<object>()) if (c is string n) names.Add(n);
            return names.Count == 0 ? new List<string>() : InMap(def).Where(p => names.Contains(Path.GetFileNameWithoutExtension(p)));
        }

        static IEnumerable<string> OneShots(JObj audio) =>
            (audio?.Arr("oneShots") ?? new List<object>()).SelectMany(o => (o as JObj)?.Arr("clips") ?? new List<object>()).OfType<string>();

        static List<string> InMap(MapDef def) =>
            AssetDatabase.FindAssets("t:AudioClip", new[] { MapPaths.MapDir(def.Id) }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();

        /// <summary>The size the import made of it, which is what goes into the bundle. The editor shows it and has no public call for it.</summary>
        static long StoredBytes(string path, float length)
        {
            try
            {
                var p = typeof(AudioImporter).GetProperty("compSize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                long n = p != null ? Convert.ToInt64(p.GetValue(AssetImporter.GetAtPath(path))) : 0;
                if (n > 0) return n;
            }
            catch (Exception e) { Debug.LogWarning($"[validate] the stored size of {path} is estimated: {e.Message}"); }
            return (long)(length * 16000);   // Vorbis q50, about 128 kbit/s
        }

        static Facts Look(string path, bool samples)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (!clip || !importer) return null;
            var s = importer.ContainsSampleSettingsOverride("Standalone") ? importer.GetOverrideSampleSettings("Standalone") : importer.defaultSampleSettings;
            var f = new Facts
            {
                Path = path, Length = clip.length, Channels = clip.channels, Rate = clip.frequency, Format = s.compressionFormat, LoadType = s.loadType,
                Bytes = StoredBytes(path, clip.length),
            };
            if (samples) Ends(path, importer, s, f);
            return f;
        }

        /// <summary>
        /// The clip's two ends as they will be decoded. A clip kept compressed cannot be read, so a copy with the same
        /// compression is imported to be decompressed at load, and deleted again.
        /// </summary>
        static void Ends(string path, AudioImporter importer, AudioImporterSampleSettings s, Facts f)
        {
            string copy = AssetDatabase.GenerateUniqueAssetPath("Assets/_lb8p_sound_check" + Path.GetExtension(path));
            try
            {
                if (!AssetDatabase.CopyAsset(path, copy)) return;
                var c = (AudioImporter)AssetImporter.GetAtPath(copy);
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                c.ClearSampleSettingOverride("Standalone");
                c.defaultSampleSettings = s;
                c.forceToMono = importer.forceToMono;
                c.loadInBackground = false;
                c.SaveAndReimport();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(copy);
                if (!clip || !clip.LoadAudioData()) return;
                int n = Math.Min(clip.samples, (int)(Window * clip.frequency));
                var head = new float[n * clip.channels];
                var tail = new float[n * clip.channels];
                if (n > 0 && clip.GetData(head, 0) && clip.GetData(tail, clip.samples - n)) { f.Head = head; f.Tail = tail; }
            }
            catch (Exception e) { Debug.LogWarning($"[validate] {path}: its samples could not be read: {e.Message}"); }
            finally { AssetDatabase.DeleteAsset(copy); }
        }

        // ------------------------------------------------------------------ the rules

        public static void Validate(MapDef def, GameObject root, MapValidate.Result r)
        {
            var audio = def.Raw.Obj("audio");
            Start start = null; Music music = null;
            string why;
            if (audio != null && audio.ContainsKey("start") && audio["start"] != null && (start = ReadStart(audio["start"], out why)) == null) r.Add(MapValidate.Sev.Error, "MUSIC_DEF", def.Id, why);
            if (audio != null && audio.ContainsKey("music") && audio["music"] != null && (music = ReadMusic(audio["music"], out why)) == null) r.Add(MapValidate.Sev.Error, "MUSIC_DEF", def.Id, why);

            var named = new List<string>();
            if (start != null) named.Add(start.Clip);
            if (music != null) named.AddRange(music.Clips);
            var paths = InMap(def);
            var facts = new Dictionary<string, Facts>(StringComparer.Ordinal);
            foreach (string n in named.Distinct())
            {
                var at = paths.Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), n, StringComparison.OrdinalIgnoreCase)).ToList();
                if (at.Count > 1) r.Add(MapValidate.Sev.Error, "MUSIC_CLIP", n, $"more than one clip has this name: {string.Join(", ", at)}");
                string path = at.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == n);
                if (path != null) facts[n] = Look(path, true);
            }

            // Everything to be heard on this map, each file once.
            var all = new HashSet<string>(ClipPaths(def));
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true))
                if (a.clip) all.Add(AssetDatabase.GetAssetPath(a.clip));
            long bytes = all.Where(p => p.Length > 0).Sum(p => (facts.Values.FirstOrDefault(f => f != null && f.Path == p) ?? Look(p, false))?.Bytes ?? 0);
            r.AudioBytes += facts.Values.Where(f => f != null).Sum(f => f.Bytes);   // into the zip estimate, beside the room's own
            Check(def.Id, start, music, n => facts.TryGetValue(n, out var f) ? f : null, bytes, r);
        }

        /// <summary>The rules by themselves: the self-test gives them clips that are not on disk.</summary>
        static void Check(string id, Start start, Music music, Func<string, Facts> find, long allBytes, MapValidate.Result r)
        {
            void Error(string code, string where, string what) => r.Add(MapValidate.Sev.Error, code, where, what);
            void Warn(string code, string where, string what) => r.Add(MapValidate.Sev.Warn, code, where, what);

            bool Common(string n, string what, float least, float most, out Facts f)
            {
                f = find(n);
                if (f == null) { Error("MUSIC_CLIP", n, $"the {what} is not an audio clip under this map's folder (the name is the file's, letter for letter)"); return false; }
                if (f.Length < least || f.Length > most) Error("MUSIC_LENGTH", n, $"the {what} is {f.Length:0.0} s, not {least:0} to {most:0} s");
                if (f.Channels != 1 && f.Channels != 2) Error("MUSIC_FORMAT", n, $"{f.Channels} channels, not one or two");
                if (f.Format != AudioCompressionFormat.Vorbis) Error("MUSIC_FORMAT", n, $"stored as {f.Format}, not Vorbis");
                // Streaming reads from the bundle's file for as long as it plays, and the mod closes that file when the map goes.
                if (f.LoadType == AudioClipLoadType.Streaming) Error("MUSIC_LOAD", n, "load type Streaming: use Compressed In Memory");
                return true;
            }

            if (start != null && Common(start.Clip, "start music", StartLeast, StartMost, out var s))
            {
                if (s.Length > FirstRound && s.Length <= StartMost) Warn("MUSIC_LENGTH", start.Clip, $"the start music is {s.Length:0.0} s: in Liar's Deck and Liar's Chaos the game's music for the first round begins {FirstRound:0} to 19 s after the start, and the rest of this is not heard");
                if (Level(s.Tail, s.Channels, s.Rate, true) > -30f) Warn("MUSIC_END", start.Clip, "it stops at full level: let it ring out or fade");
            }

            if (music != null)
            {
                var pieces = new List<(string Name, Facts Facts)>();
                foreach (string n in music.Clips)
                {
                    if (!Common(n, "match music", PieceLeast, PieceMost, out var f)) continue;
                    if (f.LoadType == AudioClipLoadType.DecompressOnLoad) Error("MUSIC_LOAD", n, $"load type Decompress On Load takes {f.Length * f.Rate * f.Channels * 2 / 1048576f:0} MB of memory: use Compressed In Memory");
                    pieces.Add((n, f));
                }
                foreach (var twice in music.Clips.GroupBy(n => n).Where(g => g.Count() > 1)) Warn("MUSIC_CLIP", twice.Key, "named more than once");
                bool pause = music.GapMin >= Pause;
                if (pieces.Count == music.Clips.Count)
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        var (name, f) = pieces[i];
                        if (pause)
                        {
                            if (Level(f.Tail, f.Channels, f.Rate, true) > -30f) Warn("MUSIC_END", name, "it stops at full level before the pause: let it ring out or fade");
                            continue;
                        }
                        var (after, g) = pieces[(i + 1) % pieces.Count];
                        string where = after == name ? name : $"{name} > {after}";
                        if (f.Tail == null || g.Head == null) { Warn("MUSIC_JOIN", where, "its ends could not be read: listen to the join"); continue; }
                        string jump = Jump(f, g);
                        if (jump != null) Error("MUSIC_JOIN", where, $"{jump} between its end and the beginning that follows: make it loop, or leave a pause (\"gap\" from {Pause:0} s)");
                    }
            }

            if (allBytes <= SoundMB * 1048576f) return;
            string size = $"{allBytes / 1048576f:0.0} MB of sound (max {SoundMB:0})";
            if (start != null || music != null) Error("SOUND_SIZE", id, size + ": shorten the music, or lower its Vorbis quality");
            else Warn("SOUND_SIZE", id, size);
        }

        /// <summary>What an ear would catch where one play ends and the next begins with no pause: a click or a leap in loudness. Null: nothing.</summary>
        static string Jump(Facts a, Facts b)
        {
            // The click: a step across the join far beyond any step the music itself takes around it.
            int ca = a.Channels, cb = b.Channels, last = a.Tail.Length / ca - 1;
            float step = 0f, usual = 0f;
            for (int c = 0; c < Math.Max(ca, cb); c++) step = Math.Max(step, Math.Abs(b.Head[Math.Min(c, cb - 1)] - a.Tail[last * ca + Math.Min(c, ca - 1)]));
            for (int i = Math.Max(1, last - a.Rate / 50); i <= last; i++)
                for (int c = 0; c < ca; c++) usual = Math.Max(usual, Math.Abs(a.Tail[i * ca + c] - a.Tail[(i - 1) * ca + c]));
            for (int i = 1; i < Math.Min(b.Head.Length / cb, b.Rate / 50); i++)
                for (int c = 0; c < cb; c++) usual = Math.Max(usual, Math.Abs(b.Head[i * cb + c] - b.Head[(i - 1) * cb + c]));
            if (step > 0.05f && step > usual * 2f) return $"a click (a step of {step:0.00}, {usual:0.00} at most around it)";

            float la = Level(a.Tail, ca, a.Rate, false), lb = Level(b.Head, cb, b.Rate, false);
            return Math.Abs(la - lb) > 12f && Math.Max(la, lb) > -45f ? $"a leap from {la:0} to {lb:0} dB" : null;
        }

        /// <summary>The loudness of a window, or of its last twentieth of a second, in dB below full scale.</summary>
        static float Level(float[] x, int channels, int rate, bool end)
        {
            if (x == null || x.Length == 0) return -90f;
            int from = end ? Math.Max(0, x.Length - rate / 20 * channels) : 0;
            double sum = 0;
            for (int i = from; i < x.Length; i++) sum += x[i] * x[i];
            return (float)Math.Max(-90, 10 * Math.Log10(sum / (x.Length - from) + 1e-12));
        }

        // ------------------------------------------------------------------ the self-test

        /// <summary>Stand-in clips that keep every rule must pass; each seeded fault must fail with its own code. In memory only.</summary>
        public static bool SelfTest()
        {
            // A steady 220 Hz tone (a whole number of turns in the window, so it loops), and the same faded out or cut mid-wave.
            float[] Tone(int channels, Func<int, int, double> level, double phase = 0)
            {
                int n = (int)(Window * 44100);
                var x = new float[n * channels];
                for (int i = 0; i < n; i++)
                    for (int c = 0; c < channels; c++) x[i * channels + c] = (float)(level(i, n) * Math.Sin(2 * Math.PI * (110.0 * i / n + phase)));
                return x;
            }
            Facts Clip(float seconds, float mb) => new Facts { Length = seconds, Bytes = (long)(mb * 1048576), Head = Tone(2, (i, n) => 0.3), Tail = Tone(2, (i, n) => 0.3) };

            const string Good = "{\"start\":{\"clip\":\"s\",\"volume\":0.6},\"music\":{\"clips\":[\"a\",\"b\"],\"volume\":0.3,\"gap\":[0,0]}}";
            string Json1(string from, string to) => Good.Replace(from, to);
            // The code of the error it must get. With a "?": a warning, and no error.
            var cases = new List<(string What, string Code, string Def, Action<Dictionary<string, Facts>> Seed)>
            {
                ("stand-ins", null, Good, d => { }),
                ("neither field", null, "{}", d => { }),
                ("one piece that loops", null, "{\"music\":{\"clips\":[\"a\"]}}", d => { }),
                ("mono", null, Good, d => { foreach (var f in d.Values) { f.Channels = 1; f.Head = Tone(1, (i, n) => 0.3); f.Tail = Tone(1, (i, n) => 0.3); } }),
                ("an end that fades, with a pause", null, Json1("[0,0]", "[20,60]"), d => d["a"].Tail = Tone(2, (i, n) => 0.3 * (n - i) / n)),
                ("a volume over 1", "MUSIC_DEF", Json1("0.6", "1.6"), d => { }),
                ("a gap back to front", "MUSIC_DEF", Json1("[0,0]", "[60,20]"), d => { }),
                ("a path for a name", "MUSIC_DEF", Json1("\"s\"", "\"Assets/s.ogg\""), d => { }),
                ("no such clip", "MUSIC_CLIP", Good, d => d.Remove("b")),
                ("a start too short", "MUSIC_LENGTH", Good, d => d["s"].Length = 4f),
                ("a start too long", "MUSIC_LENGTH", Good, d => d["s"].Length = 90f),
                ("a start longer than the first round allows", "MUSIC_LENGTH?", Good, d => d["s"].Length = 30f),
                ("a piece too short", "MUSIC_LENGTH", Good, d => d["a"].Length = 30f),
                ("a piece too long", "MUSIC_LENGTH", Good, d => d["b"].Length = 500f),
                ("PCM", "MUSIC_FORMAT", Good, d => d["a"].Format = AudioCompressionFormat.PCM),
                ("six channels", "MUSIC_FORMAT", Good, d => d["s"].Channels = 6),
                ("streaming", "MUSIC_LOAD", Good, d => d["b"].LoadType = AudioClipLoadType.Streaming),
                ("a piece decompressed", "MUSIC_LOAD", Good, d => d["a"].LoadType = AudioClipLoadType.DecompressOnLoad),
                ("a click at the join", "MUSIC_JOIN", Good, d => d["b"].Tail = Tone(2, (i, n) => 0.3, 0.25)),
                ("an end that fades, with no pause", "MUSIC_JOIN", Good, d => d["a"].Tail = Tone(2, (i, n) => 0.03 * (n - i) / n)),
                ("too much sound", "SOUND_SIZE", Good, d => d["a"].Bytes = 7L << 20),
            };
            bool ok = true;
            foreach (var (what, code, json, seed) in cases)
            {
                var clips = new Dictionary<string, Facts> { ["s"] = Clip(12, 0.3f), ["a"] = Clip(120, 1.8f), ["b"] = Clip(150, 2.2f) };
                clips["s"].Tail = Tone(2, (i, n) => 0.3 * (n - i) / n);
                seed(clips);
                var r = new MapValidate.Result();
                var audio = Json.ParseObj(json);
                Start start = null; Music music = null; string why;
                if (audio.ContainsKey("start") && (start = ReadStart(audio["start"], out why)) == null) r.Add(MapValidate.Sev.Error, "MUSIC_DEF", "selftest", why);
                if (audio.ContainsKey("music") && (music = ReadMusic(audio["music"], out why)) == null) r.Add(MapValidate.Sev.Error, "MUSIC_DEF", "selftest", why);
                Check("selftest", start, music, n => clips.TryGetValue(n, out var f) ? f : null, clips.Values.Sum(f => f.Bytes), r);
                var errors = r.Issues.Where(i => i.Sev == MapValidate.Sev.Error).ToList();
                bool warned = code != null && code.EndsWith("?");
                bool good = code == null ? errors.Count == 0 : warned ? errors.Count == 0 && r.Issues.Any(i => i.Code + "?" == code) : errors.Count > 0 && errors.All(i => i.Code == code);
                Debug.Log($"[selftest] music, {what}: {(good ? code == null ? "PASSES (good)" : warned ? $"WARNED (good), {code.TrimEnd('?')}" : $"REJECTED (good), {code}" : code == null ? "FAILED" : "NOT CAUGHT")}" +
                          (r.Issues.Count > 0 ? "; " + string.Join("; ", r.Issues.Select(i => $"{i.Code} {i.What}")) : ""));
                ok &= good;
            }
            return ok;
        }
    }
}
