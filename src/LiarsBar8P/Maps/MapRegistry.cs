using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

// The installed maps (design §1.4, task maps:registry): the engine's half. MapDefinition.cs reads and
// checks maps.json, MapFileCheck.cs hashes the bundles and MapFingerprint.cs compares the game; this file
// finds the folder, reads the running game's facts, runs the lazy hash on a worker thread, decodes the
// thumbnails and answers MapApi's questions (Count, TryGet, All, Describe).
//
// When it runs:
// - the first 4 Hz tick of the session, and every time the main menu comes back (or `map rescan`): the
//   folder is read again, which costs one small JSON file and a stat per bundle;
// - the fingerprint as soon as there are maps, re-read every few seconds while a part is still unread
//   (the Lit keyword sets can only be counted in the base bar, before any map is live);
// - a map's SHA-256 only when it is first asked for (a pick, a guest learning the table's map), off the
//   main thread, and never again while its files keep their size and write time (maps-ok.txt).
//
// Failing safely: a broken folder is a refusal with a reason, never an exception (MapDefinition.cs). A
// fingerprint mismatch switches the whole feature off for the session (FeatureHealth.Withdraw), so every
// table shows the stock bar on this copy. A fault in this file's own code is caught per tick; three in a
// row withdraw the feature rather than log the same error four times a second.

internal static partial class MapRegistry
{
    private const string MenuScene = "SteamTest";

    /// <summary>The Underground's scene: the base bar of every v1 map, and where the Lit sets are counted.</summary>
    private const string BaseScene = "Game";

    /// <summary>How often a fingerprint with an unread part is read again.</summary>
    private const float PrintRetrySeconds = 5f;

    private static MapIndexResult _index;
    private static string _folder;
    private static string _lastScene;
    private static int _faults;

    private enum Print { Unread, Pending, Match, Mismatch }
    private static Print _print = Print.Unread;
    private static string _printWhy;
    private static float _printNext;
    private static MapFingerprint.Facts _facts;
    private static int _setsBest = -1, _setsShort;
    /// <summary>The fingerprint reads that already logged a failure: each logs once a session, not every retry.</summary>
    private static readonly HashSet<string> _guardSaid = new(StringComparer.Ordinal);
    /// <summary>The per-level read failed for good (a missing engine call does not come back): only the fallback is read.</summary>
    private static bool _levelsFailed;

    /// <summary>The base bars this DLL can load over. The loader's BaseBars table may add to it in its own Install.</summary>
    internal static readonly HashSet<string> Bases = new(StringComparer.Ordinal) { BaseScene };

    /// <summary>The framework features a map may list in <c>needs</c>. Each part that provides one adds its name in its Install.</summary>
    internal static readonly HashSet<string> Supports = new(StringComparer.Ordinal);

    // Finished hash checks, from the worker, logged on the main thread.
    private static readonly ConcurrentQueue<string> _checked = new();
    private static readonly Dictionary<string, Task> _checks = new(StringComparer.Ordinal);

    // ------------------------------------------------------------------ MapApi's parts

    static partial void InstallPart(Func<Type, string, bool, bool> apply)
    {
        // No Harmony patch: the registry only reads files and the engine's settings.
        _folder = FindFolder();
        MapFileCheck.CachePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "maps-ok.txt");
        MapApi.Log($"registry: maps folder {_folder}{(Directory.Exists(_folder) ? "" : " (not there: no maps installed)")}");
    }

    static partial void TickPart()
    {
        // The driver's jobs (perf, cycle, seats) step here first: they must run with no maps installed
        // too, which is when the stock bar's baseline is measured.
        try { MapTest.Step(); }
        catch (Exception e) { Plugin.Log.LogError($"{MapApi.Tag} driver job failed: {e.GetType().Name}: {e.Message}"); MapTest.Abandon(); }

        if (!FeatureHealth.On(Feature.Maps)) return;
        try
        {
            string scene = ActiveScene();
            bool menu = scene == MenuScene;
            if (_index == null) Scan("the first look this session");
            else if (menu && _lastScene != null && _lastScene != MenuScene) Scan("back at the main menu");
            _lastScene = scene;

            if (AnyListed() && (_print == Print.Unread || _print == Print.Pending) && Time.unscaledTime >= _printNext)
                Fingerprint(scene);

            while (_checked.TryDequeue(out string line)) MapApi.Log(line);
            _faults = 0;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"{MapApi.Tag} registry tick failed: {e.GetType().Name}: {e.Message}");
            if (++_faults >= 3)
            {
                _faults = 0;
                FeatureHealth.Withdraw(Feature.Maps, $"the map registry kept failing ({e.GetType().Name}: {e.Message}); every table shows the game's bar");
            }
        }
    }

    static partial void CountPart(ref int count)
    {
        if (_index == null || _print == Print.Mismatch || !FeatureHealth.On(Feature.Maps)) return;
        foreach (var e in _index.Entries)
            if (e.Ok && e.Def.FilesState != MapFilesState.Bad) count++;
    }

    static partial void FindPart(string id, ref MapDefinition def, ref string why)
    {
        if (_print == Print.Mismatch) { why = MapWords.NotChecked; return; }
        if (!FeatureHealth.On(Feature.Maps)) { why = MapWords.CouldNotLoad; return; }
        if (!MapApi.IsMapId(id, Dev.Enabled)) { why = MapWords.NotInstalled; return; }
        var entry = Entry(id);
        if (entry == null) { why = MapWords.NotInstalled; return; }
        if (!entry.Ok) { why = entry.Why; return; }
        if (entry.Def.FilesState == MapFilesState.Bad) { why = MapWords.Damaged; return; }
        // The first time a map is asked for, its files are hashed (off the main thread). Until that ends
        // the map is offered; the loader asks Ready(), which waits for the answer.
        StartCheck(entry.Def);
        def = entry.Def;
    }

    static partial void ListPart(List<MapDefinition> into)
    {
        if (_index == null || _print == Print.Mismatch || !FeatureHealth.On(Feature.Maps)) return;
        foreach (var e in _index.Entries)
            if (e.Ok && e.Def.FilesState != MapFilesState.Bad) into.Add(e.Def);
    }

    static partial void RescanPart(string why) => Scan(why);

    static partial void DescribePart(ref string said)
    {
        if (_index == null) { said = "not scanned yet"; return; }
        if (!_index.FolderFound) { said = "no maps installed"; return; }
        said = $"{Count} of {_index.Entries.Count} map(s) can be shown; fingerprint {PrintState}" +
               (_printWhy != null ? $" ({_printWhy})" : "") + (_index.Why != null ? $"; index refused: {_index.Detail}" : "");
    }

    // ------------------------------------------------------------------ for the loader, the picker and the driver

    /// <summary>The maps folder: <c>BepInEx/plugins/LiarsBar8P.Maps</c>, beside the DLL.</summary>
    internal static string Folder => _folder ??= FindFolder();

    /// <summary>The last scan, for the driver's list.</summary>
    internal static MapIndexResult Index => _index;

    /// <summary>The fingerprint's state for logs: unread, pending, match or mismatch.</summary>
    internal static string PrintState => _print.ToString().ToLowerInvariant();

    /// <summary>The fingerprint's failure, or null when it has not failed.</summary>
    internal static string PrintFailure => _print == Print.Mismatch ? _printWhy : null;

    /// <summary>The game's facts as last read, for the driver.</summary>
    internal static string FactsLine => _facts != null ? _facts.Describe() : "not read yet";

    /// <summary>The shared bundle, or null when the index has none.</summary>
    internal static MapFile Shared => _index?.Pack?.Shared;

    /// <summary>
    /// For the loader, just before it opens a map's bundles: the map, only once its files have passed the
    /// SHA-256 check. <paramref name="wait"/>: hash now if that has not happened yet (the loader's own step,
    /// never the lobby's frames); otherwise a map still being checked is not ready yet ("checking").
    /// </summary>
    internal static bool Ready(string id, bool wait, out MapDefinition def, out string why)
    {
        def = null;
        if (!TryGet(id, out var found, out why)) return false;
        if (found.FilesState == MapFilesState.Ok) { def = found; return true; }
        if (wait)
        {
            if (_checks.TryGetValue(found.Id, out var task)) task.Wait();
            else RunCheck(found);
        }
        while (_checked.TryDequeue(out string line)) MapApi.Log(line);
        switch (found.FilesState)
        {
            case MapFilesState.Ok: def = found; return true;
            case MapFilesState.Bad: why = MapWords.Damaged; return false;
            default: why = "checking"; return false;
        }
    }

    /// <summary>The description in the player's language (English when that one is missing).</summary>
    internal static string DescriptionOf(MapDefinition def)
    {
        if (def == null) return "";
        string lang = Words.Now switch { Tongue.Tr => "tr", Tongue.Ru => "ru", Tongue.Zh => "zh-Hans", _ => "en" };
        return def.DescriptionIn(lang);
    }

    /// <summary>Hash a map's files now, on this thread (the driver's <c>map check</c>). Returns the cause, or null when they match.</summary>
    internal static string CheckNow(MapDefinition def)
    {
        if (_checks.TryGetValue(def.Id, out var task)) task.Wait();
        else RunCheck(def);
        while (_checked.TryDequeue(out string line)) MapApi.Log(line);
        return def.FilesState == MapFilesState.Ok ? null : def.FilesDetail ?? "not checked";
    }

    /// <summary>Read the game's fingerprint again now (the driver's <c>map fingerprint</c>), unless it already failed.</summary>
    internal static void FingerprintNow()
    {
        if (_print == Print.Mismatch) return;
        _printNext = 0f;
        Fingerprint(ActiveScene());
    }

    /// <summary>
    /// The loader's native-material census, before it loads or re-points any map material. Live is
    /// already set at the lobby lock, so the ordinary tick cannot take this first custom match's
    /// sample. Feed the real count through the same comparison and short-count retry policy.
    /// </summary>
    internal static void ObserveBaseMaterials(Scene bar, int litSets)
    {
        if (_print == Print.Match || _print == Print.Mismatch || _index?.Pack == null || litSets < 0) return;
        if (!bar.IsValid() || !bar.isLoaded || bar.name != BaseScene) return;
        _facts ??= new MapFingerprint.Facts();
        if (_facts.LitSets >= 0) return;
        _facts.LitSets = litSets;
        Fingerprint(bar.name);
    }

    // ------------------------------------------------------------------ the scan

    private static void Scan(string why)
    {
        var options = new MapIndexOptions { Dev = Dev.Enabled, Bases = Bases, Supports = Supports };
        var result = MapIndex.Scan(Folder, options);

        // A map whose files were already checked this session keeps that answer if nothing about them changed.
        if (_index != null)
            foreach (var e in result.Entries)
            {
                if (!e.Ok) continue;
                var old = Entry(e.Id);
                if (old?.Def != null && old.Def.Hash == e.Def.Hash && old.Def.FilesState == MapFilesState.Ok) e.Def.FilesState = MapFilesState.Ok;
            }
        _index = result;
        _checks.Clear();

        int ok = 0;
        foreach (var e in result.Entries) if (e.Ok) ok++;
        if (!result.FolderFound) MapApi.Log($"registry ({why}): no maps installed");
        else
        {
            MapApi.Log($"registry ({why}): {result.Entries.Count} map(s) listed, {ok} pass the checks" +
                       (result.Pack != null ? $" (format {result.Pack.Format}, pack {result.Pack.Version ?? "?"})" : "") +
                       (result.Why != null ? $"; the index is refused: {result.Detail}" : ""));
            foreach (var e in result.Entries)
                if (!e.Ok && result.Why == null) Plugin.Log.LogWarning($"{MapApi.Tag} registry: {MapIndex.Line(e, null)}");
        }
    }

    private static bool AnyListed()
    {
        if (_index == null) return false;
        foreach (var e in _index.Entries) if (e.Ok) return true;
        return false;
    }

    private static MapEntry Entry(string id)
    {
        if (_index == null || id == null) return null;
        foreach (var e in _index.Entries)
            if (e.Def != null && string.Equals(e.Def.Id, id, StringComparison.Ordinal) && e.Ok) return e;
        foreach (var e in _index.Entries)
            if (string.Equals(e.Id, id, StringComparison.Ordinal)) return e;
        return null;
    }

    private static string FindFolder()
    {
        string plugins = null;
        try
        {
            // Beside the DLL, wherever the mod manager put it; BepInEx's plugin folder if that is unknown.
            string dll = typeof(Plugin).Assembly.Location;
            if (!string.IsNullOrEmpty(dll)) plugins = Path.GetDirectoryName(dll);
        }
        catch { }
        if (string.IsNullOrEmpty(plugins)) plugins = BepInEx.Paths.PluginPath;
        return Path.Combine(plugins, MapApi.FolderName);
    }

    // ------------------------------------------------------------------ the lazy hash

    private static void StartCheck(MapDefinition def)
    {
        if (def.FilesState != MapFilesState.Unchecked) return;
        def.FilesState = MapFilesState.Checking;
        var shared = Shared;
        _checks[def.Id] = Task.Run(() => Finish(def, MapFileCheck.CheckMap(def, shared)));
    }

    private static void RunCheck(MapDefinition def)
    {
        def.FilesState = MapFilesState.Checking;
        Finish(def, MapFileCheck.CheckMap(def, Shared));
    }

    /// <summary>Any thread: the check's answer goes on the map, its log line on the queue the tick empties.</summary>
    private static void Finish(MapDefinition def, string why)
    {
        def.FilesDetail = why;
        def.FilesState = why == null ? MapFilesState.Ok : MapFilesState.Bad;
        _checked.Enqueue(why == null
            ? $"registry: {def.Id}'s files match their SHA-256"
            : $"registry: {def.Id} refused: {MapWords.Damaged} ({why}); the table shows the game's bar on this copy");
    }

    // ------------------------------------------------------------------ the fingerprint

    private static void Fingerprint(string scene)
    {
        _printNext = Time.unscaledTime + PrintRetrySeconds;
        _facts = ReadFacts(scene, _facts);
        var want = _index.Pack?.Game;

        // The Lit sets are a census of whatever materials are loaded, so one count could come in a moment
        // early. Short counts are taken three times, 5 s apart, keeping the highest, before they count as
        // a difference. (The spike read 28 at 4 and at 8 seats, so the number does not follow the players.)
        if (want != null && want.LitSets > 0 && _facts.LitSets >= 0)
        {
            _setsBest = Math.Max(_setsBest, _facts.LitSets);
            _facts.LitSets = _setsBest;
            if (_setsBest < want.LitSets && ++_setsShort < 3)
            {
                MapApi.Log($"fingerprint: the base bar's Lit sets counted {_setsBest} of {want.LitSets}; counting again in {PrintRetrySeconds:0} s");
                _facts.LitSets = -1;
            }
        }

        var verdict = MapFingerprint.Compare(want, _facts, out string why);
        switch (verdict)
        {
            case MapFingerprint.Verdict.Match:
                _print = Print.Match;
                _printWhy = null;
                MapApi.Log($"fingerprint: the game matches the maps ({_facts.Describe()})");
                break;
            case MapFingerprint.Verdict.Pending:
                if (_print != Print.Pending || _printWhy != why) MapApi.Log($"fingerprint: nothing differs so far; {why}");
                _print = Print.Pending;
                _printWhy = why;
                break;
            default:
                _print = Print.Mismatch;
                _printWhy = why;
                Plugin.Log.LogWarning($"{MapApi.Tag} fingerprint: {why}. Every custom map is off this session ({_facts.Describe()})");
                FeatureHealth.Withdraw(Feature.Maps, $"the game does not match the maps: {why}");
                break;
        }
    }

    /// <summary>
    /// The running game's facts. Each read is its own guarded call: a stripped or changed engine method
    /// leaves that one fact unread (Pending), and never takes the rest down. Facts already read stay.
    /// </summary>
    private static MapFingerprint.Facts ReadFacts(string scene, MapFingerprint.Facts had)
    {
        var f = had ?? new MapFingerprint.Facts();
        f.Unity ??= Guard("unity version", () => Application.unityVersion, null);
        f.Graphics ??= Guard("graphics device", GraphicsName, null);
        if (f.QualityAssets == null && !_levelsFailed)
        {
            f.QualityAssets = Guard<string[]>("quality assets", QualityAssets, null);
            f.QualityProbes = f.QualityAssets != null ? Guard<string[]>("probe systems", QualityProbes, null) : null;
            if (f.QualityAssets == null || f.QualityProbes == null)
            {
                // Both or neither: a half-read leaves the probes to the fallback, which reads the running level.
                f.QualityAssets = null;
                f.QualityProbes = null;
                _levelsFailed = true;
            }
        }
        if (f.QualityAssets == null)
        {
            // The per-level call is unstripped but not proven: the running level is the fallback.
            f.Level = Guard("quality level", QualitySettings.GetQualityLevel, -1);
            f.LevelAsset = Guard("current asset", CurrentAssetName, null);
            f.LevelProbes = Guard("current probes", CurrentProbes, null);
        }
        if (f.LitKeywords < 0) f.LitKeywords = Guard("Lit keywords", () => KeywordCount("HDRP/Lit"), -1);
        if (f.UnlitKeywords < 0) f.UnlitKeywords = Guard("Unlit keywords", () => KeywordCount("HDRP/Unlit"), -1);
        // The sets are counted over the base bar's loaded materials, so only there, and only before a map
        // is live (a map's re-pointed materials only ever use the game's sets, but the count is the bar's).
        if (f.LitSets < 0 && scene == BaseScene && MapSync.Live == null) f.LitSets = Guard("Lit sets", LitSets, -1);
        return f;
    }

    private static T Guard<T>(string what, Func<T> read, T fallback)
    {
        try { return read(); }
        catch (Exception e)
        {
            // Once per fact and cause: a read retried every few seconds must not fill the log.
            if (_guardSaid.Add($"{what}|{e.GetType().Name}|{e.Message}"))
                MapApi.Log($"fingerprint: {what} could not be read ({e.GetType().Name}: {e.Message}); said once, read again quietly");
            return fallback;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string GraphicsName() => SystemInfo.graphicsDeviceType.ToString();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string[] QualityAssets()
    {
        int n = QualitySettings.names.Length;
        var names = new string[n];
        for (int i = 0; i < n; i++)
        {
            var rp = AssetAt(i);
            names[i] = rp != null ? rp.name : "none";
        }
        return names;
    }

    // QualitySettings.GetRenderPipelineAssetAt is unstripped managed code whose range check formats its
    // message with String.Format(string, Il2CppSystem.Object, Il2CppSystem.Object), a method the interop's
    // mscorlib lacks: it throws MissingMethodException on every call, in range or not. The engine call
    // behind it, the icall InternalGetRenderPipelineAssetAt, is read directly instead.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr AssetAtCall(int index);
    private static AssetAtCall _assetAt;

    /// <summary>Quality level <paramref name="index"/>'s pipeline asset (as a ScriptableObject), or null for none.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ScriptableObject AssetAt(int index)
    {
        _assetAt ??= IL2CPP.ResolveICall<AssetAtCall>("UnityEngine.QualitySettings::InternalGetRenderPipelineAssetAt");
        IntPtr ptr = _assetAt(index);
        return ptr == IntPtr.Zero ? null : new ScriptableObject(ptr);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string[] QualityProbes()
    {
        int n = QualitySettings.names.Length;
        var probes = new string[n];
        for (int i = 0; i < n; i++)
        {
            var hd = AssetAt(i)?.TryCast<HDRenderPipelineAsset>();
            probes[i] = hd != null ? hd.currentPlatformRenderPipelineSettings.lightProbeSystem.ToString() : "not HDRP";
        }
        return probes;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CurrentAssetName()
    {
        var rp = QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline;
        return rp != null ? rp.name : null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CurrentProbes()
    {
        var rp = QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline;
        var hd = rp != null ? rp.TryCast<HDRenderPipelineAsset>() : null;
        return hd != null ? hd.currentPlatformRenderPipelineSettings.lightProbeSystem.ToString() : null;
    }

    /// <summary>A shader's keyword count (the spike's way: keywordSpace). -1 while the shader is not loaded.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int KeywordCount(string shader)
    {
        var sh = Shader.Find(shader);
        return sh != null ? (int)sh.keywordSpace.keywordCount : -1;
    }

    // The spike's census seeds (MapSpike.KnownLit): the engine report's common sets. The spike's count of
    // 28 included them, so the count here must too, or the same game would read differently.
    private static readonly string[] KnownLit =
    {
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
    };

    /// <summary>
    /// The HDRP/Lit keyword sets the loaded materials use (the spike's census, MapSpike.Census): every
    /// material on the game's own Lit, each set sorted and joined. Once per session, in the base bar.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int LitSets()
    {
        var lit = Shader.Find("HDRP/Lit");
        if (lit == null) return -1;
        var sets = new HashSet<string>(KnownLit, StringComparer.Ordinal);
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
        {
            var sh = m != null ? m.shader : null;
            if (sh == null || sh.Pointer != lit.Pointer) continue;
            var keys = new List<string>();
            foreach (string k in m.shaderKeywords) if (!string.IsNullOrEmpty(k) && !keys.Contains(k)) keys.Add(k);
            keys.Sort(StringComparer.Ordinal);
            sets.Add(string.Join(",", keys));
        }
        return sets.Count;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ActiveScene()
    {
        try { return SceneManager.GetActiveScene().name; }
        catch { return null; }
    }

    // ------------------------------------------------------------------ thumbnails

    private static readonly Dictionary<string, (long Bytes, long Ticks, Texture2D Tex)> _thumbs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The map's thumbnail (thumbs/&lt;id&gt;.jpg, 512x288, 150 KB or less), decoded once and kept for the
    /// session. Null when there is none or it does not decode: the picker then shows a plain card with the
    /// name. Main thread only (Unity).
    /// </summary>
    internal static Texture2D Thumbnail(MapDefinition def)
    {
        if (def?.ThumbPath == null) return null;
        try { return DecodeThumb(def); }
        catch (Exception e)
        {
            MapApi.Log($"thumbnail of {def.Id} not shown: {e.GetType().Name}: {e.Message}");
            return null;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Texture2D DecodeThumb(MapDefinition def)
    {
        var info = new FileInfo(def.ThumbPath);
        if (!info.Exists) return null;
        long ticks = info.LastWriteTimeUtc.Ticks;
        if (_thumbs.TryGetValue(def.ThumbPath, out var had) && had.Bytes == info.Length && had.Ticks == ticks)
        {
            if (had.Tex != null && !had.Tex.WasCollected) return had.Tex;
        }
        if (info.Length > MapIndex.MaxThumbBytes)
        {
            MapApi.Log($"thumbnail of {def.Id}: {info.Length / 1024} KB is over the {MapIndex.MaxThumbBytes / 1024} KB cap; a plain card instead");
            _thumbs[def.ThumbPath] = (info.Length, ticks, null);
            return null;
        }
        byte[] bytes = File.ReadAllBytes(def.ThumbPath);
        var tex = new Texture2D(2, 2, TextureFormat.RGB24, false)
        {
            name = $"LB8P_MapThumb_{def.Id}",
            // Kept through scene changes and UnloadUnusedAssets: the lobby strip shows it again and again.
            hideFlags = HideFlags.DontUnloadUnusedAsset,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        if (!ImageConversion.LoadImage(tex, bytes))
        {
            Object.Destroy(tex);
            MapApi.Log($"thumbnail of {def.Id}: the image did not decode; a plain card instead");
            _thumbs[def.ThumbPath] = (info.Length, ticks, null);
            return null;
        }
        // The CPU copy is dropped: the picture is only ever drawn.
        tex.Apply(false, true);
        if (tex.width != 512 || tex.height != 288) MapApi.Log($"thumbnail of {def.Id} is {tex.width}x{tex.height}, not 512x288; shown scaled");
        _thumbs[def.ThumbPath] = (info.Length, ticks, tex);
        return tex;
    }
}

// ---------------------------------------------------------------------- the picker's part (filled at the merge)
//
// Here, not in MapDefinition.cs: that file is also compiled alone by the offline registry test
// (tools/isil_out/ov/maps/regtest), where the picker's declaration does not exist.

internal sealed partial class MapDefinition
{
    // The strip's description (in the player's language, English when that one is empty) and the
    // picture's file name from maps.json; MapThumb looks for it beside maps.json and under thumbs/.
    partial void PickerTextPart(string tongue, ref string description, ref string thumbFile)
    {
        description = DescriptionIn(tongue);
        thumbFile = Thumb;
    }
}
