// MapLightmaps: finds and mends the squares of a baked lightmap that the packing turns black.
//
// Why: the game stores a lightmap in squares of 4 x 4 texels (BC6H), and now and then the packer gives a whole square up
// and stores it black. It happens only where a square holds bright texels beside ones that are nought (a gap between two
// charts, a texel the baker never reached) or no number at all. On a wall that is a small black square with hard edges.
// The baked file looks sound there: only the packed picture shows it, so that is what this compares with the baked one.
//
// Use: MapLightmaps.Mend() after a recipe's bake and before its last MapLook.ApvFill or save, with the scene open. It
// changes only the lightmap files, and in them only two kinds of texels:
//   - texels that are no number (or below nought), wherever they are: they take the mean of the nearest sound ones;
//   - in the squares that came out black, the darkest texels, which take the mean of their nearest brighter neighbours in
//     that square. The first round lifts texels up to 0.2 % of the square's brightest, as good as nought. A square that is
//     still black gets a second round up to 2 %, and a third up to 20 %: there a true dark edge can become brighter.
// A second call finds nothing left. A lightmap that is imported smaller than its file is refused, for mending it would
// write the smaller picture over the baked one. Batchmode: -executeMethod LB8P.MapLightmaps.CheckBatch -maps <id,id|all> says what is there and changes
// nothing; MendBatch mends. None of them needs the graphics card.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LB8P
{
    public static class MapLightmaps
    {
        const string Temp = "Assets/_LB8P_LightmapCheck.exr";

        /// <summary>What one lightmap had: squares that come out black, texels that are no number, and what was done.</summary>
        public struct Found { public string Path; public int Black, NoNumber, Mended, Left; }

        /// <summary>Mends every colour lightmap of the open scene. Says what it did in the log; the caller saves nothing.</summary>
        public static List<Found> Mend() => Lightmaps().Select(p => Mend(p)).ToList();

        /// <summary>The same look without a change.</summary>
        public static List<Found> Check() => Lightmaps().Select(p => Mend(p, dry: true)).ToList();

        static IEnumerable<string> Lightmaps() =>
            LightmapSettings.lightmaps.Where(l => l.lightmapColor).Select(l => AssetDatabase.GetAssetPath(l.lightmapColor)).Where(p => p.EndsWith(".exr", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();

        /// <summary>One lightmap file. All the reading and trying is done on a copy with the same import settings; the file itself
        /// is written once, at the end, and only when there was something to mend.</summary>
        public static Found Mend(string path, bool dry = false)
        {
            var f = new Found { Path = path };
            AssetDatabase.DeleteAsset(Temp);
            if (!AssetDatabase.CopyAsset(path, Temp)) throw new Exception($"{path} could not be copied to {Temp}");
            try
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(Temp);
                var asShipped = ti.GetDefaultPlatformTextureSettings();
                var raw = Read(ti, Exact(asShipped), out int w, out int h);
                var packed = Read(ti, asShipped, out int pw, out int ph);
                if (pw != w || ph != h) throw new Exception($"{path} is {w} x {h} and is imported at {pw} x {ph}: raise Max Size in its import settings");
                f.NoNumber = raw.Count(c => !Number(c));
                var black = BlackSquares(raw, packed, w, h);
                f.Black = f.Left = black.Count;
                if (dry || (f.Black == 0 && f.NoNumber == 0)) { Say(f, dry); return f; }

                var fixedUp = (Color[])raw.Clone();
                f.Mended = MendNoNumber(fixedUp, w, h);
                byte[] exr = null;
                // The first round lifts only texels that are as good as nought; a square that stays black gets a second and
                // a third with a higher bar.
                foreach (float share in new[] { 0.002f, 0.02f, 0.2f })
                {
                    foreach (int b in black) f.Mended += MendSquare(fixedUp, w, b, share);
                    exr = Encode(fixedUp, w, h);
                    File.WriteAllBytes(Temp, exr);
                    AssetDatabase.ImportAsset(Temp, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    black = BlackSquares(fixedUp, Read(ti, asShipped, out _, out _), w, h);
                    f.Left = black.Count;
                    if (f.Left == 0) break;
                }
                File.WriteAllBytes(path, exr);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                Say(f, false);
                return f;
            }
            finally { AssetDatabase.DeleteAsset(Temp); }
        }

        static void Say(Found f, bool dry)
        {
            string s = $"[lightmap] {f.Path}: {f.Black} black squares, {f.NoNumber} texels that are no number" +
                       (dry ? "" : f.Mended == 0 ? ", nothing to mend" : $"; {f.Mended} texels mended, {f.Left} black squares left");
            if (dry ? f.Black + f.NoNumber > 0 : f.Left > 0) Debug.LogWarning(s); else Debug.Log(s);
        }

        // ------------------------------------------------------------------ the reckoning (no Unity assets)
        static float Sum(Color c) => c.r + c.g + c.b;
        static bool Number(Color c) { float s = Sum(c); return !float.IsNaN(s) && !float.IsInfinity(s) && c.r >= 0f && c.g >= 0f && c.b >= 0f; }

        /// <summary>The squares (index of their first texel) in which at least four lit texels came out at under a quarter of
        /// their light. Lit: over a five hundredth of the picture's median, so the dark of a dark room is no fault.</summary>
        public static List<int> BlackSquares(Color[] raw, Color[] packed, int w, int h)
        {
            var sums = raw.Where(Number).Select(Sum).OrderBy(s => s).ToArray();
            float lit = Mathf.Max(1e-4f, sums.Length == 0 ? 0f : sums[sums.Length / 2] * 0.002f);
            var bad = new List<int>();
            for (int y = 0; y + 3 < h; y += 4)
                for (int x = 0; x + 3 < w; x += 4)
                {
                    int lost = 0;
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++)
                        {
                            int at = (y + j) * w + x + i;
                            if (Number(raw[at]) && Sum(raw[at]) > lit && !(Sum(packed[at]) >= Sum(raw[at]) * 0.25f)) lost++;
                        }
                    if (lost >= 4) bad.Add(y * w + x);
                }
            return bad;
        }

        /// <summary>In one square, the texels under this share of its brightest take the mean of the nearest ones above it.</summary>
        public static int MendSquare(Color[] p, int w, int first, float share)
        {
            var at = new int[16];
            for (int k = 0; k < 16; k++) at[k] = first + k / 4 * w + k % 4;
            var was = at.Select(a => p[a]).ToArray();
            float bar = was.Max(Sum) * share;
            int n = 0;
            for (int k = 0; k < 16; k++)
            {
                if (Sum(was[k]) > bar) continue;
                for (int ring = 1; ring < 4; ring++)
                {
                    var near = Enumerable.Range(0, 16).Where(o => Mathf.Max(Mathf.Abs(o % 4 - k % 4), Mathf.Abs(o / 4 - k / 4)) == ring && Sum(was[o]) > bar).ToList();
                    if (near.Count == 0) continue;
                    p[at[k]] = Mean(near.Select(o => was[o]), was[k].a);
                    n++;
                    break;
                }
            }
            return n;
        }

        /// <summary>A texel that is no number (or below nought) takes the mean of the nearest that are, up to 8 texels away; else nought.</summary>
        public static int MendNoNumber(Color[] p, int w, int h)
        {
            var bad = Enumerable.Range(0, p.Length).Where(i => !Number(p[i])).ToList();
            var fill = new Color[bad.Count];
            for (int b = 0; b < bad.Count; b++)
            {
                int x = bad[b] % w, y = bad[b] / w;
                float a = float.IsNaN(p[bad[b]].a) || float.IsInfinity(p[bad[b]].a) ? 1f : p[bad[b]].a;
                fill[b] = new Color(0f, 0f, 0f, a);
                for (int ring = 1; ring <= 8; ring++)
                {
                    var near = new List<Color>();
                    for (int j = -ring; j <= ring; j++)
                        for (int i = -ring; i <= ring; i++)
                        {
                            if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != ring || x + i < 0 || y + j < 0 || x + i >= w || y + j >= h) continue;
                            var c = p[(y + j) * w + x + i];
                            if (Number(c)) near.Add(c);
                        }
                    if (near.Count == 0) continue;
                    fill[b] = Mean(near, a);
                    break;
                }
            }
            for (int b = 0; b < bad.Count; b++) p[bad[b]] = fill[b];
            return bad.Count;
        }

        static Color Mean(IEnumerable<Color> of, float alpha)
        {
            var sum = Color.clear; int n = 0;
            foreach (var c in of) { sum += c; n++; }
            sum /= n; sum.a = alpha;
            return sum;
        }

        // ------------------------------------------------------------------ files
        /// <summary>The file as it is: every texel, at its full size whatever size limit the import has.</summary>
        static TextureImporterPlatformSettings Exact(TextureImporterPlatformSettings like)
        {
            var s = new TextureImporterPlatformSettings();
            like.CopyTo(s);
            s.format = TextureImporterFormat.RGBAFloat; s.textureCompression = TextureImporterCompression.Uncompressed; s.maxTextureSize = 8192;
            return s;
        }

        static Color[] Read(TextureImporter ti, TextureImporterPlatformSettings how, out int w, out int h)
        {
            ti.isReadable = true;
            ti.SetPlatformTextureSettings(how);
            ti.SaveAndReimport();
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(ti.assetPath);
            w = t.width; h = t.height;
            return t.GetPixels(0);
        }

        static byte[] Encode(Color[] p, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            try { t.SetPixels(p); return t.EncodeToEXR(Texture2D.EXRFlags.CompressZIP); }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }

        // ------------------------------------------------------------------ batch, self-test
        public static void CheckBatch() => Cli.Run("lightmap", () => Batch(true));
        public static void MendBatch() => Cli.Run("lightmap", () => Batch(false));

        static bool Batch(bool dry)
        {
            bool ok = true;
            foreach (var id in MapValidate.Ids(Cli.Arg("maps")))
            {
                EditorSceneManager.OpenScene(MapDef.Load(id).Scene, OpenSceneMode.Single);
                var all = dry ? Check() : Mend();
                if (all.Count == 0) { Debug.LogError($"[lightmap] {id}: no baked lightmaps"); ok = false; continue; }
                Debug.Log($"[lightmap] {id}: {all.Count} lightmaps, {all.Sum(f => f.Black)} black squares, {all.Sum(f => f.NoNumber)} texels that are no number" + (dry ? "" : $"; left {all.Sum(f => f.Left)}"));
                ok &= dry || all.All(f => f.Left == 0);
            }
            return ok;
        }

        /// <summary>A made-up lightmap with squares taken from real ones that came out black: the look finds them, the mending
        /// leaves none, no other texel changes, and a second mending has nothing to do.</summary>
        public static bool SelfTest()
        {
            const string path = "Assets/_LB8P_LightmapTest.exr";
            const int size = 64;
            var p = new Color[size * size];
            for (int i = 0; i < p.Length; i++) { float v = 900f + 5f * (i % size) + 3f * (i / size); p[i] = new Color(v, v * 0.8f, v * 0.6f, 1f); }
            void Put(int bx, int by, params float[] sums) { for (int k = 0; k < 16; k++) { float v = sums[k] / 3f; p[(by * 4 + k / 4) * size + bx * 4 + k % 4] = new Color(v, v, v, 1f); } }
            Put(3, 3, 0, 8278, 8338, 9186, 0, 8541, 8610, 9235, 0, 8924, 8673, 9339, 0, 9084, 9499, 9221);
            Put(7, 5, 212, 247, 270, 264, 979, 918, 829, 769, 106, 0, 0, 0, 6080, 6870, 7884, 9216);
            Put(9, 9, 217, 228, 237, 244, 1791, 1984, 2163, 2291, 6907, 7661, 8348, 8830, 0, 0, 0, 0);
            Put(12, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);    // all dark: no fault
            var wrong = 30 * size + 30;
            p[wrong] = new Color(float.PositiveInfinity, 1f, 1f, 1f);
            try
            {
                File.WriteAllBytes(path, Encode(p, size, size));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Lightmap; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
                var before = File.ReadAllBytes(path);
                var look = Mend(path, dry: true);
                bool untouched = before.SequenceEqual(File.ReadAllBytes(path));
                var did = Mend(path);
                var after = ReadFile(path);
                int other = Enumerable.Range(0, p.Length).Count(i =>
                {
                    int b = i / size / 4 * 100 + i % size / 4;
                    return i != wrong && b != 303 && b != 507 && b != 909 && Mathf.Abs(Sum(after[i]) - Sum(p[i])) > Sum(p[i]) * 0.002f;
                });
                var again = Mend(path);
                // imported at half its size: refused, and the baked file stays as it is
                ti.maxTextureSize = size / 2; ti.SaveAndReimport();
                File.WriteAllBytes(path, before);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                bool refused = false;
                try { Mend(path); } catch (Exception e) { refused = e.Message.Contains("is imported at"); }
                refused &= before.SequenceEqual(File.ReadAllBytes(path));
                bool ok = refused && look.Black >= 3 && look.NoNumber == 1 && untouched && did.Mended >= 5 && did.Left == 0 && other == 0 && again.Black == 0 && again.NoNumber == 0 && again.Mended == 0;
                Debug.Log($"[selftest] lightmap: {look.Black} black squares and {look.NoNumber} non-number found, file {(untouched ? "untouched" : "CHANGED")} by the look, {did.Mended} texels mended, {did.Left} left, " +
                          $"{other} others changed, a second time {again.Black}/{again.NoNumber}, imported too small {(refused ? "refused" : "NOT REFUSED")}: {(ok ? "good" : "WRONG")}");
                return ok;
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }

        static Color[] ReadFile(string path)
        {
            AssetDatabase.DeleteAsset(Temp);
            AssetDatabase.CopyAsset(path, Temp);
            try { var ti = (TextureImporter)AssetImporter.GetAtPath(Temp); return Read(ti, Exact(ti.GetDefaultPlatformTextureSettings()), out _, out _); }
            finally { AssetDatabase.DeleteAsset(Temp); }
        }
    }
}
