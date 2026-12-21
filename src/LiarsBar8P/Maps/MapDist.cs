using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LiarsBar8P.Maps;

/// <summary>
/// How the custom maps reach a player's game folder, and how the mod knows they are the right ones
/// (design.md, the DECISION at its top, and §5).
///
/// <b>Where they are.</b> The maps ship inside the main release zip, in
/// <c>BepInEx/plugins/LiarsBar8P.Maps/</c>, with <c>release.txt</c> beside them: the mod version they
/// belong to and one line per file with its SHA-256 and size (package.ps1 writes it). Every installer
/// replaces the folder as a whole and checks it against that list; this class does the same for the
/// two ways the mod itself puts maps in:
///   - <b>the in-game updater</b> (<see cref="AutoUpdate"/>, GitHub build only) takes the maps from the
///     same zip as the plugin, checks every file as it unpacks it into <c>LiarsBar8P.Maps.partial</c>,
///     renames that to <c>.new</c> once all of it is in, and leaves the swap to the next start
///     (<see cref="FinishSwap"/>), when nothing can have a bundle open yet;
///   - <b>the first-start offer</b>: a copy updated by v3.3.x's updater, which only ever took the
///     plugin, has no maps folder, or one from another version. Once per version, the GitHub build
///     offers to fetch them from this version's own release (a window, <see cref="UpdatePrompt"/>);
///     the Nexus Mods build never downloads anything, and says to run install.bat again instead.
///
/// <b>Never a half folder.</b> The live folder is only ever replaced by two renames: the old one to
/// <c>.old</c>, the finished <c>.new</c> into its place. A start that finds the live folder gone and
/// <c>.old</c> still there (a swap cut off between the two) puts <c>.old</c> back. The registry reads
/// only the live folder, so it sees either the old maps or the new ones, never a mixture.
///
/// Whether the folder "matches" is checked cheaply at every start: release.txt is there, is for this
/// version, and every file it lists is there at its size. The SHA-256 of each bundle is the registry's
/// to check, lazily, when a map is first picked (design §1.4), and the updater and the fetch check every
/// hash as they write.
/// </summary>
internal static class MapDist
{
    internal const string ReleaseName = "release.txt";
    internal const string ZipPrefix = "BepInEx/plugins/" + MapApi.FolderName + "/";

    /// <summary>All the maps together, unpacked: far above the ~165 MB the zip's cap leaves them.</summary>
    private const long MostMapsBytes = 400L * 1024 * 1024;

    /// <summary>After a fetch whose folder could not be swapped in while the game runs.</summary>
    internal const string InstalledRestart = "The maps are installed - restart the game to use them.";

    /// <summary>This file's own words, for a word-table check (MapWords.EveryWord has the rest).</summary>
    internal static readonly string[] EveryWord = { InstalledRestart };

    private static readonly Regex SafePathPattern =
        new(@"^[A-Za-z0-9_][A-Za-z0-9._-]*(/[A-Za-z0-9_][A-Za-z0-9._-]*)*\z", RegexOptions.CultureInvariant);

    /// <summary>What the start found in the maps folder.</summary>
    internal enum Health { Unchecked, Ok, Missing, OutOfDate, Damaged }

    internal static Health State { get; private set; }

    /// <summary>Why <see cref="State"/> is what it is, in a few English words, for the log.</summary>
    internal static string Why { get; private set; }

    private static string _plugins;   // BepInEx/plugins, where the plugin is

    private static string Live => Path.Combine(_plugins, MapApi.FolderName);

    // ------------------------------------------------------------------ release.txt

    internal sealed class FileLine
    {
        internal string Path;
        internal long Bytes;
        internal string Sha;
    }

    internal sealed class Manifest
    {
        internal string Mod;
        internal readonly List<FileLine> Files = new();
    }

    internal static bool SafePath(string rel) =>
        !string.IsNullOrEmpty(rel) && rel.Length <= 200 && SafePathPattern.IsMatch(rel);

    /// <summary>release.txt, read the one way every reader of it reads it, or null with why not.</summary>
    internal static Manifest ReadManifest(string text, out string why)
    {
        var m = new Manifest();
        bool format = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] w = line.Split(' ');
            if (w[0] == "format" && w.Length == 2)
            {
                if (w[1] != "1") { why = $"release.txt is format {w[1]}, which this mod cannot read"; return null; }
                format = true;
            }
            else if (w[0] == "mod" && w.Length == 2) m.Mod = w[1];
            else if (w[0] == "file" && w.Length == 4)
            {
                if (w[1].Length != 64 || !long.TryParse(w[2], out long bytes) || bytes < 0 || !SafePath(w[3]))
                {
                    why = "release.txt has a file line it cannot read";
                    return null;
                }
                m.Files.Add(new FileLine { Sha = w[1].ToLowerInvariant(), Bytes = bytes, Path = w[3] });
            }
            else { why = "release.txt has a line it cannot read"; return null; }
        }
        if (!format || string.IsNullOrEmpty(m.Mod) || m.Files.Count == 0)
        {
            why = "release.txt is incomplete";
            return null;
        }
        why = null;
        return m;
    }

    private static Manifest ManifestIn(string folder, out string why)
    {
        string list = Path.Combine(folder, ReleaseName);
        if (!File.Exists(list)) { why = "it has no release.txt"; return null; }
        return ReadManifest(File.ReadAllText(list), out why);
    }

    /// <summary>The folder against release.txt: there, for <paramref name="version"/>, every file at its size.</summary>
    internal static Health Check(string folder, string version, out string why)
    {
        if (!Directory.Exists(folder)) { why = "there is no maps folder"; return Health.Missing; }
        var m = ManifestIn(folder, out why);
        if (m == null) return File.Exists(Path.Combine(folder, ReleaseName)) ? Health.Damaged : Health.OutOfDate;
        if (m.Mod != version) { why = $"the maps folder is v{m.Mod}'s"; return Health.OutOfDate; }
        foreach (var f in m.Files)
        {
            var info = new FileInfo(Path.Combine(folder, f.Path.Replace('/', Path.DirectorySeparatorChar)));
            if (!info.Exists) { why = $"{f.Path} is missing"; return Health.Damaged; }
            if (info.Length != f.Bytes) { why = $"{f.Path} is the wrong size"; return Health.Damaged; }
        }
        why = $"{m.Files.Count} file(s) as release.txt lists them";
        return Health.Ok;
    }

    // ------------------------------------------------------------------ the start

    /// <summary>
    /// From <see cref="AutoUpdate.Start"/>, in both builds, before anything reads the maps: finish a
    /// swap the updater left for this start, then check the folder and, if it is missing or not this
    /// version's, offer it once (GitHub build) or say how to put it back (Nexus Mods build). Never throws.
    /// </summary>
    internal static void Start(string pluginPath)
    {
        try
        {
            _plugins = Path.GetDirectoryName(pluginPath);
            if (string.IsNullOrEmpty(_plugins)) return;
            FinishSwap();

            State = Check(Live, Plugin.Version, out string why);
            Why = why;
            if (State == Health.Ok)
            {
                Plugin.Log.LogInfo($"{MapApi.Tag} the maps folder matches v{Plugin.Version}: {why}");
                return;
            }
            string said = State == Health.Missing ? "missing" : State == Health.OutOfDate ? "out of date" : "damaged";
            Plugin.Log.LogInfo($"{MapApi.Tag} the maps folder is {said}: {why}");
            // A complete .new of this version that could not be swapped in (a file held open) goes in
            // at the next start; a download now would delete it and fetch the same ~200 MB again.
            if (Check(Live + ".new", Plugin.Version, out _) == Health.Ok)
            {
                Plugin.Log.LogInfo($"{MapApi.Tag} the maps for v{Plugin.Version} are ready beside it and go in at the next start - not offered");
                return;
            }
            Missing();
        }
        catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} could not check the maps folder ({e.GetType().Name}: {e.Message})"); }
    }

    /// <summary>
    /// The swap the updater left for this start, and any a crash cut short. A <c>.new</c> for this
    /// version goes in; one for a newer version stays (its plugin may still be waiting to go in as the
    /// game closes, AutoUpdate.OnQuit); anything else is a leftover and goes.
    /// </summary>
    private static void FinishSwap()
    {
        string live = Live, fresh = live + ".new", old = live + ".old";
        DeleteDir(live + ".partial");

        if (Directory.Exists(fresh))
        {
            var m = ManifestIn(fresh, out string why);
            int order = m == null ? -1 : Compare(m.Mod, Plugin.Version);
            if (order == 0)
            {
                if (SwapIn(out why)) Plugin.Log.LogInfo($"{MapApi.Tag} the maps the update brought are in place (v{m.Mod})");
                else Plugin.Log.LogWarning($"{MapApi.Tag} the maps the update brought could not be put in place ({why}) - tried again next start");
            }
            else if (order > 0) Plugin.Log.LogInfo($"{MapApi.Tag} maps for v{m.Mod} are waiting for their plugin - left as they are");
            else
            {
                DeleteDir(fresh);
                Plugin.Log.LogInfo($"{MapApi.Tag} a leftover maps folder was removed ({(m == null ? why : "v" + m.Mod + "'s")})");
            }
        }

        // A swap cut off between its two renames: the old maps go back rather than none at all.
        if (!Directory.Exists(live) && Directory.Exists(old))
        {
            try { Directory.Move(old, live); Plugin.Log.LogInfo($"{MapApi.Tag} a cut-off swap: the previous maps folder was put back"); }
            catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} could not put the previous maps folder back ({e.Message})"); }
        }
        DeleteDir(old);
    }

    /// <summary>
    /// <c>.new</c> into the live folder's place by two renames, the old one kept until the second has
    /// worked. False, with why, if either could not be done; the live folder is then as it was.
    /// </summary>
    internal static bool SwapIn(out string why)
    {
        string live = Live, fresh = live + ".new", old = live + ".old";
        try
        {
            DeleteDir(old);
            if (Directory.Exists(old)) { why = "an earlier maps folder could not be removed"; return false; }
            bool had = Directory.Exists(live);
            if (had) Directory.Move(live, old);   // refused while a bundle in it is open
            try { Directory.Move(fresh, live); }
            catch
            {
                if (had && !Directory.Exists(live)) Directory.Move(old, live);
                throw;
            }
            DeleteDir(old);   // a file still open in it keeps it until the next start (FinishSwap)
            why = null;
            return true;
        }
        catch (Exception e)
        {
            why = $"{e.GetType().Name}: {e.Message}";
            return false;
        }
    }

    // ------------------------------------------------------------------ from a release zip

    /// <summary>
    /// The maps folder of a release zip, unpacked into <c>LiarsBar8P.Maps.partial</c> with every file
    /// checked against the zip's release.txt as it is written, then renamed to <c>.new</c>: so a
    /// <c>.new</c> is always complete. Null when that is done, or why not (nothing is then left behind).
    /// <paramref name="none"/> says the zip has no maps folder at all, which is not a failure.
    /// </summary>
    internal static string StageFromZip(ZipArchive zip, string version, out bool none)
    {
        none = false;
        if (string.IsNullOrEmpty(_plugins)) return "the plugins folder is not known";

        ZipArchiveEntry listEntry = null;
        bool any = false;
        foreach (var e in zip.Entries)
        {
            if (!e.FullName.StartsWith(ZipPrefix, StringComparison.Ordinal)) continue;
            any = true;
            if (e.FullName == ZipPrefix + ReleaseName) listEntry = e;
        }
        if (!any) { none = true; return null; }
        if (listEntry == null) return "its maps have no release.txt";
        if (listEntry.Length > 1_000_000) return "its release.txt is far too big";

        string text;
        using (var reader = new StreamReader(listEntry.Open())) text = reader.ReadToEnd();
        var m = ReadManifest(text, out string why);
        if (m == null) return why;
        if (m.Mod != version) return $"its maps are v{m.Mod}'s, not v{version}'s";

        var want = new Dictionary<string, FileLine>(StringComparer.Ordinal);
        long total = 0;
        foreach (var f in m.Files) { want[f.Path] = f; total += f.Bytes; }
        if (total > MostMapsBytes) return "its maps are far bigger than they should be";

        string partial = Live + ".partial", fresh = Live + ".new";
        DeleteDir(partial);
        DeleteDir(fresh);
        if (Directory.Exists(partial) || Directory.Exists(fresh)) return "an earlier maps download could not be cleared away";

        try
        {
            Directory.CreateDirectory(partial);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in zip.Entries)
            {
                if (!e.FullName.StartsWith(ZipPrefix, StringComparison.Ordinal)) continue;
                string rel = e.FullName.Substring(ZipPrefix.Length);
                if (rel.Length == 0 || rel.EndsWith("/", StringComparison.Ordinal)) continue;
                // Checked before anything is written: no '..', no rooted path, nothing outside the folder.
                if (!SafePath(rel)) return Drop("its maps hold a file with an unsafe name");
                string to = Path.Combine(partial, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (rel == ReleaseName)
                {
                    File.WriteAllText(to, text);
                    continue;
                }
                if (!want.TryGetValue(rel, out var line)) return Drop($"{rel} is not in its release.txt");
                if (e.Length != line.Bytes) return Drop($"{rel} is the wrong size");
                string sha;
                using (var from = e.Open())
                using (var into = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None))
                    sha = CopyHashing(from, into, line.Bytes);
                if (sha != line.Sha) return Drop($"{rel} is damaged");
                seen.Add(rel);
            }
            foreach (var f in m.Files)
                if (!seen.Contains(f.Path)) return Drop($"{f.Path} is missing from its maps");

            Directory.Move(partial, fresh);
            return null;
        }
        catch (Exception e)
        {
            return Drop($"{e.GetType().Name}: {e.Message}");
        }

        string Drop(string reason)
        {
            DeleteDir(partial);
            return reason;
        }
    }

    /// <summary>Copy, hashing as it goes; never more than <paramref name="most"/> bytes. The lower-case hex SHA-256.</summary>
    private static string CopyHashing(Stream from, Stream into, long most)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long done = 0;
        int read;
        while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
        {
            done += read;
            if (done > most) throw new InvalidDataException("a file is longer than its release.txt says");
            hash.AppendData(buffer, 0, read);
            into.Write(buffer, 0, read);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    // ------------------------------------------------------------------ missing or out of date

    private static string OfferedFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "maps-offered.txt");

    /// <summary>Whether this version's maps were already offered (or the Nexus line shown) once.</summary>
    private static bool AlreadyOffered()
    {
        try
        {
            string path = OfferedFile;
            if (!File.Exists(path)) return false;
            foreach (string line in File.ReadAllLines(path))
                if (line.Trim() == Plugin.Version) return true;
        }
        catch { }
        return false;
    }

    private static void RememberOffered()
    {
        try
        {
            string path = OfferedFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.AppendAllText(path, Plugin.Version + Environment.NewLine);
        }
        catch (Exception e) { Plugin.Log.LogInfo($"{MapApi.Tag} could not note that the maps were offered ({e.Message})"); }
    }

    private static void Missing()
    {
        // CUSTOM MAPS off means the game's own bars, always: neither a download nor a note about one.
        if (!MapApi.Enabled)
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} custom maps are switched off, so the maps are not offered");
            return;
        }
#if NEXUS
        // Nexus Mods does not allow a mod to download anything, so this build only says how to put
        // the maps back. Once a version, like the GitHub build's offer.
        if (AlreadyOffered())
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} run install.bat from the Nexus Mods download again to put the maps back (said once already for v{Plugin.Version})");
            return;
        }
        RememberOffered();
        AutoUpdate.Note = Words.F(MapWords.MissingNexus, Plugin.Version);
        Plugin.Log.LogInfo($"{MapApi.Tag} told the player to run install.bat again to put the maps back");
#else
        if (Dev.Enabled || Loopback.Active)
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} a test copy: the maps are not offered (deploy them with the build)");
            return;
        }
        if (Plugin.Updates == null || Plugin.Updates.Value == UpdateMode.Off)
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} Updates = Off, so GitHub is not asked for the maps - run the installer again to put them back");
            return;
        }
        if (AlreadyOffered())
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} the maps for v{Plugin.Version} were offered once already - run the installer again to put them back");
            return;
        }
        Task.Run(FindRelease);
#endif
    }

#if !NEXUS
    private const string ReleaseApi = "https://api.github.com/repos/dracbat/liarsbar-8p/releases/tags/v";

    /// <summary>Whether the window is to ask. Set from a worker thread, read by the window.</summary>
    internal static volatile bool Asking;

    /// <summary>The release zip's size in whole MB for the window, or 0 if GitHub did not say.</summary>
    internal static long OfferMegabytes { get; private set; }

    private static string _url;
    private static volatile bool _rescan;

    /// <summary>
    /// This version's own release, from GitHub: the same zip the updater would take, and only from
    /// this mod's releases (AutoUpdate.ZipOf). Asks only if it is there.
    /// </summary>
    private static async Task FindRelease()
    {
        try
        {
            using var http = AutoUpdate.Client(TimeSpan.FromSeconds(20));
            string json = await http.GetStringAsync(ReleaseApi + Plugin.Version).ConfigureAwait(false);
            var tag = AutoUpdate.TagOf(json);
            string url = AutoUpdate.ZipOf(json);
            if (tag == null || tag != Version.Parse(Plugin.Version) || url == null)
            {
                Plugin.Log.LogInfo($"{MapApi.Tag} v{Plugin.Version} has no release zip on GitHub - the maps are not offered");
                return;
            }
            _url = url;
            OfferMegabytes = (SizeOf(json, url) + (1 << 20) - 1) >> 20;
            Asking = true;   // last: the window reads the offer once it sees this
            Plugin.Log.LogInfo($"{MapApi.Tag} offering the maps from v{Plugin.Version}'s release ({OfferMegabytes} MB)");
        }
        catch (Exception e)
        {
            Plugin.Log.LogInfo($"{MapApi.Tag} could not ask GitHub for v{Plugin.Version}'s release ({e.GetType().Name}: {e.Message})");
        }
    }

    /// <summary>The "size" GitHub gives the asset whose download link is <paramref name="url"/>, or 0.</summary>
    private static long SizeOf(string json, string url)
    {
        int at = json.IndexOf("\"" + url + "\"", StringComparison.Ordinal);
        if (at < 0) return 0;
        // The asset's fields come before its download link, and only the asset itself has a "size".
        int start = json.LastIndexOf("\"browser_download_url\"", at - 1, StringComparison.Ordinal);
        var all = Regex.Matches(json.Substring(0, at), "\"size\"\\s*:\\s*(\\d+)");
        if (all.Count == 0) return 0;
        var last = all[all.Count - 1];
        if (last.Index < start) return 0;   // that "size" belongs to the asset before
        return long.TryParse(last.Groups[1].Value, out long n) ? n : 0;
    }

    /// <summary>"Download maps" in the window.</summary>
    internal static void Accept()
    {
        if (!Asking) return;
        Asking = false;
        RememberOffered();
        Plugin.Log.LogInfo($"{MapApi.Tag} the player said yes - downloading the maps");
        string url = _url;
        Task.Run(() => Fetch(url));
    }

    /// <summary>"Not now" in the window: not asked again for this version.</summary>
    internal static void Decline()
    {
        if (!Asking) return;
        Asking = false;
        RememberOffered();
        Plugin.Log.LogInfo($"{MapApi.Tag} the player said not now - the maps are not offered again for v{Plugin.Version}; the installer puts them back");
    }

    private static async Task Fetch(string url)
    {
        string zipPath = Path.Combine(Path.GetTempPath(), "LiarsBar8P-maps-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            AutoUpdate.Note = Words.F(MapWords.MissingProgress, 0);
            int shown = 0;
            await AutoUpdate.DownloadTo(url, zipPath, (got, total) =>
            {
                int now = total > 0 ? (int)(100 * got / total) : 0;
                if (now != shown) { shown = now; AutoUpdate.Note = Words.F(MapWords.MissingProgress, now); }
            }).ConfigureAwait(false);

            string why;
            bool none;
            using (var zip = ZipFile.OpenRead(zipPath)) why = StageFromZip(zip, Plugin.Version, out none);
            if (why == null && none) why = "that release has no maps";
            if (why != null) { Failed(why); return; }

            if (SwapIn(out why))
            {
                State = Health.Ok;
                Why = "downloaded";
                _rescan = true;   // the registry reads the folder again on the main thread (Frame)
                AutoUpdate.Note = Words.T(MapWords.MissingDone);
                Plugin.Log.LogInfo($"{MapApi.Tag} the maps for v{Plugin.Version} are downloaded and in place");
            }
            else
            {
                AutoUpdate.Note = Words.T(InstalledRestart);
                Plugin.Log.LogInfo($"{MapApi.Tag} the maps are downloaded; the folder could not be swapped now ({why}) - it goes in at the next start");
            }
        }
        catch (Exception e)
        {
            Failed($"{e.GetType().Name}: {e.Message}");
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
        }
    }

    private static void Failed(string why)
    {
        why = why.TrimEnd('.');
        Plugin.Log.LogWarning($"{MapApi.Tag} the maps could not be installed: {why}");
        AutoUpdate.Note = Words.F(MapWords.MissingFailed, why.Length > 90 ? why.Substring(0, 90) + "..." : why);
    }
#endif

    /// <summary>
    /// From the window's draw (UpdatePrompt.Draw), on the main thread, every GUI event: once a
    /// fetch has put the maps in place, the registry reads the folder again so the picker has them
    /// without a restart. Cheap when there is nothing to do.
    /// </summary>
    internal static void Frame()
    {
#if !NEXUS
        if (!_rescan) return;
        _rescan = false;
        try { Rescan(); }
        catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} could not read the downloaded maps yet ({e.Message}) - they are read at the next start"); }
#endif
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Rescan() => MapRegistry.Rescan("the maps were downloaded");

    // ------------------------------------------------------------------ helpers

    /// <summary>-1, 0 or 1 as version <paramref name="a"/> is older, the same or newer; -1 if it is not a version.</summary>
    private static int Compare(string a, string b) =>
        Version.TryParse(a, out var va) && Version.TryParse(b, out var vb) ? va.CompareTo(vb) : -1;

    private static void DeleteDir(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
    }
}
