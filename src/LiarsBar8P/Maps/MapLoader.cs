using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>
/// The loader (design §1.5): shows the match's map over its base bar, and puts the bar back.
///
/// <code>
/// Idle       the base bar's scene is up, MapSync.Live names a map, the gates pass, Custom Maps is on
/// Open       the shared and the map's bundles (pre-opened in the lobby when possible), 15 s each
/// Materials  route B: every material on the game's own Lit/Unlit before the scene loads (MapMaterials);
///            their textures' best steps asked for (MapSharp)
/// Scene      LoadSceneAsync additively, 45 s; NEVER made the active scene (the game reads its name)
/// Prepare    the root found and held off; its pose checked against the bar's table (never moved:
///            static batching and baked light are fixed in world space)
/// Swap       in one frame: bar hidden, tier set, root on, sound on the game's mixer, probes and
///            volume, camera markers, effects, the map's chairs at the seats (MapChairs), the shade
///            behind the name tags (MapTags), its music in place of the game's (MapMusic)
/// Live       effects every frame; the tier when the quality or the row changes; the hider again
///            after the game's settings apply; the chairs and the tags' shade of players who sit
///            down later; the music where the game has its own
/// </code>
///
/// Why it is shaped like this:
/// - Everything is polled from ModTicker on the main thread, as the bar walk does; one step at a time.
/// - The map's scene is unloaded by the game itself when the match ends (the Single load back to the
///   lobby takes every scene with it); the loader then closes its bundles. Nothing it made outlives
///   the match.
/// - A map that is missing, damaged, misaligned, late or slow shows the game's bar for this match with
///   one "[maps] showing the game's bar: ..." line. Gameplay never depends on the map, so that is never
///   a desync. Anything that throws (an engine call this game lacks, a bug) also puts the bar back and
///   then switches off only the custom maps for the session (FeatureHealth.Withdraw).
/// - The swap lands within 30 s of the bar loading, normally behind the game's own loading screen;
///   later than that the copy keeps the stock bar rather than pop the room in mid-play.
/// </summary>
internal static partial class MapLoader
{
    private enum Step { Idle, PreOpen, Open, Materials, Scene, Prepare, Live, Stock, Unloading }

    private const float OpenTimeout = 15f;
    private const float SceneTimeout = 45f;
    private const float UnloadTimeout = 30f;
    private const float PopIn = 30f;
    private const float CamerasAgainAfter = 3f;
    private const float RehideAfter = 1f;

    /// <summary>One map being loaded or shown over one instance of its base bar.</summary>
    private sealed class Load
    {
        internal string Id;
        internal MapPlan Plan;
        internal BaseBar Base;
        internal Scene Bar;
        internal float BarSince;
        internal bool Test;
        internal readonly List<AssetBundle> Bundles = new();
        internal AsyncOperation SceneOp;
        internal Scene Scene;
        internal GameObject Root;
        internal LightProbes Probes;
        internal float SwappedAt;
        internal bool CamerasAgain;
        /// <summary>The registry's checked chair entry, or null: the game's chairs stay.</summary>
        internal MapChairDef Chair;
        /// <summary>The registry's entry, for its start and match music (MapMusic).</summary>
        internal MapDefinition Def;
    }

    /// <summary>Bundles opened in the lobby for the picked map, so the bar's load only has to load.</summary>
    private sealed class Pre
    {
        internal string Id;
        internal readonly List<AssetBundle> Bundles = new();
        internal bool Done;
    }

    /// <summary>A map on its way out: its scene unloading (or still loading, then unloading), then its bundles.</summary>
    private sealed class Closing
    {
        internal string Id;
        internal AsyncOperation LoadOp;
        internal string ScenePath;
        internal AsyncOperation UnloadOp;
        internal List<AssetBundle> Bundles;
        internal float Since;
        internal bool Unused;
        internal bool SaidSlow;
    }

    private static Step _step = Step.Idle;
    private static IEnumerator _job;
    private static string _jobName;
    private static Load _load;
    private static Pre _pre;
    private static IEnumerator _preJob;
    private static string _preFailed;
    private static readonly List<Closing> _closing = new();
    // The bundle open each job is waiting on. A job given up mid-open (a timeout, the bar gone, or
    // dropped from outside) leaves its request here; FramePart moves it to _orphans, which closes
    // the bundle once the open lands. Left open, the same file could not be opened again this session.
    private static AssetBundleCreateRequest _jobReq;
    private static AssetBundleCreateRequest _preReq;
    private static readonly List<AssetBundleCreateRequest> _orphans = new();

    private static int _decided = -1;
    private static int _saidScene = -1;
    private static readonly Dictionary<int, float> _barSeen = new();
    private static float _nextTry;
    private static float _rehideAt = -1f;

    private static string _lastId, _lastWhy, _lastWord;
    private static UnityAction<Scene, LoadSceneMode> _hook;
    private static bool _settingsPatched;

    // ---------------------------------------------------------------- the stubs' parts

    static partial void StatePart(ref string state)
    {
        state = _load != null ? $"{_step} {_load.Id}" : _step.ToString();
        if (_preJob != null && _pre != null) state += $" (pre-opening {_pre.Id})";
    }

    static partial void InstallPart(Func<Type, string, bool, bool> apply)
    {
        _settingsPatched = apply(typeof(SettingsPatch), "custom maps: the bar stays hidden when the game's settings apply", false);
        MapMusic.Install(apply);
        // A map may say it cannot be shown without its own chairs ("needs": ["chairs"]): this build shows them (MapChairs).
        MapRegistry.Supports.Add(MapChairDef.Need);
        string hook = Hook();
        if (hook != null) MapApi.Log($"loader: {hook}; the map's root is held off by polling instead");
    }

    static partial void FramePart()
    {
        bool coming = Coming;
        MapOpening.Frame(coming, Untold);
        MapTest.OpeningFrame();
        try
        {
            CheckScenes();

            if (_job != null)
            {
                bool more;
                try { more = _job.MoveNext(); }
                catch (Exception e)
                {
                    more = false;
                    _job = null;
                    Broke(e, _jobName);
                }
                if (!more) { _job = null; _jobName = null; }
            }

            if (_preJob != null)
            {
                bool more;
                try { more = _preJob.MoveNext(); }
                catch (Exception e)
                {
                    more = false;
                    _preJob = null;
                    Broke(e, "the lobby's pre-open");
                }
                if (!more) _preJob = null;
            }

            if (_job == null) Orphan(ref _jobReq);
            if (_preJob == null) Orphan(ref _preReq);
            PollOrphans();

            if (_step == Step.Live && _load != null)
            {
                MapMaterials.Frame();
                MapFx.Frame();
            }

            // A pre-open still in flight finishes first: the same file cannot be open twice.
            if (_job == null && _preJob == null && _load == null && Time.unscaledTime >= _nextTry)
            {
                _nextTry = Time.unscaledTime + 0.25f;
                TryStart();
            }
        }
        catch (Exception e) { Broke(e, "frame"); }
        MapMusic.Frame(coming);   // after the swap and the opening shot, so it begins in the same frame; a fault costs only the music
    }

    static partial void TickPart()
    {
        try
        {
            PollClosing();
            CheckScenes();
            if (_load == null && _job == null && _step == Step.Stock && SceneManager.GetActiveScene().handle != _decided) _step = Step.Idle;

            if (_load != null && _step == Step.Live)
            {
                if (!MapApi.Enabled || !FeatureHealth.On(Feature.Maps))
                {
                    Stock(_load.Id, !MapApi.Enabled ? "custom maps were turned off mid-match" : "custom maps are switched off",
                          MapWords.MapsOff, restore: true);
                    return;
                }
                float now = Time.unscaledTime;
                MapChairs.Tick();   // its own failures cost only the chairs, never the map
                MapTags.Tick();     // likewise: only the shade behind the name tags
                if (MapTiers.Stale()) MapApi.Log(MapTiers.Apply(_load.Root, _load.Plan));
                if (!_load.CamerasAgain && now - _load.SwappedAt >= CamerasAgainAfter)
                {
                    _load.CamerasAgain = true;
                    MapCameras.Reapply();
                }
                if (_rehideAt > 0f && now >= _rehideAt)
                {
                    _rehideAt = -1f;
                    int back = BarHider.BackOn();
                    if (back > 0) MapApi.Log($"a second after the game's settings applied, {back} hidden part(s) were on again: {BarHider.Hide(_load.Bar, _load.Base, _load.Plan.HideGameTable)}");
                }
                return;
            }

            PreOpenTick();
        }
        catch (Exception e) { Broke(e, "tick"); }
    }

    // ---------------------------------------------------------------- for the driver and the other parts

    /// <summary>The loader's line for <c>map state</c>: step, map, tier, hidden parts, effects and the last fallback.</summary>
    internal static string Describe()
    {
        string s = $"loader {State}";
        if (_load != null && _step == Step.Live)
            s += $", tier {MapTiers.Current}{(MapTiers.Forced.HasValue ? " (forced)" : "")}, bar parts hidden {BarHider.Count}, effects {MapFx.Count}, chairs {MapChairs.Count}, name tags {MapTags.Count}";
        else if (BarHider.Count > 0) s += $", bar parts hidden {BarHider.Count}";
        if (_pre != null) s += $", pre-opened {_pre.Id} ({(_pre.Done ? $"{_pre.Bundles.Count} bundles" : "opening")})";
        if (_closing.Count > 0) s += $", closing {_closing.Count}";
        if (_lastWhy != null) s += $", last fallback {_lastId}: {_lastWhy}";
        if (!_settingsPatched) s += ", no re-hide after the game's settings (patch off)";
        return s;
    }

    /// <summary>Whether this copy fell back to the game's bar for this map, and the player's reason (a MapWords key).</summary>
    internal static bool FellBack(string id, out string word)
    {
        word = _lastId == id ? _lastWord : null;
        return word != null;
    }

    /// <summary>True while anything is loading, unloading or closing (the testkit's cycles wait for it).</summary>
    internal static bool Busy => _job != null || _preJob != null || _closing.Count > 0 || (_step != Step.Live && _step != Step.Idle && _step != Step.Stock);

    /// <summary>
    /// A number that changes whenever the room's load moves on: its step, the bundles open, and how far the engine is
    /// with the one it opens or with the scene. By it the opening shot tells a slow load from one that is stuck.
    /// </summary>
    internal static float Mark
    {
        get
        {
            // The last step takes a few frames. Only a test makes it longer, and that is a slow load unless it says otherwise.
            if (_step == Step.Prepare && !TestStuck) return Time.frameCount;
            var engine = _load?.SceneOp ?? _jobReq ?? _preReq;
            int open = (_load?.Bundles ?? _pre?.Bundles)?.Count ?? 0;
            return (int)_step * 100 + open * 2 + (engine?.progress ?? 0f);
        }
    }

    /// <summary>
    /// This copy will show a map, or does: nothing so far says the game's bar instead. A test's own load is
    /// not that. A guest can be at the table before the host's lock reaches it (messages wait while the
    /// scene loads), so until then the table's pick in the lobby counts.
    /// </summary>
    private static bool Coming
    {
        get
        {
            try
            {
                if (!MapApi.Enabled || !FeatureHealth.On(Feature.Maps)) return false;
                if (_load != null) return !_load.Test;
                string live = MapSync.Upcoming;
                return !string.IsNullOrEmpty(live) && live != _preFailed && _step != Step.Stock && MapRegistry.TryGet(live, out _, out _);
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// The map this copy shows, or is about to, for its music; null when it is the game's bar.
    /// <paramref name="coming"/> as <see cref="Coming"/>: not for a test's own load.
    /// </summary>
    internal static MapDefinition Sounding(out bool coming)
    {
        coming = Coming;
        if (_load != null) return _load.Def;
        return coming && MapRegistry.TryGet(MapSync.Upcoming, out var def, out _) ? def : null;
    }

    /// <summary>RANDOM, and the host's lock with the map's name has not reached this copy yet.</summary>
    private static bool Untold => MapSync.Untold && MapApi.Enabled && FeatureHealth.On(Feature.Maps) && _load == null;

    /// <summary>Test only (<c>map slow</c>, <c>map fail</c>): the room held back this long at the table, or refused there.</summary>
    internal static float TestSlow;
    internal static bool TestStuck, TestFail;

    /// <summary>True while a map is shown.</summary>
    internal static bool Showing => _step == Step.Live && _load != null;

    /// <summary>Test only (<c>map loadhere</c>): load a map into the running match now, without the pop-in limit.</summary>
    internal static string LoadHere(string id)
    {
        if (!Fair.TestsAllowed) return "loadhere works only in the test harness";
        if (_load != null || _job != null || _preJob != null) return $"busy: {State}";
        if (!MapRegistry.Ready(id, true, out var def, out string why)) return $"{id}: {why}";
        var bar = SceneManager.GetActiveScene();
        Decide(bar); // the match's own decision is taken: no second load after an unloadhere
        return Begin(id, def, bar, test: true) ?? $"loading {id}";
    }

    /// <summary>Test only (<c>map unloadhere</c>): the map off and the bar back now.</summary>
    internal static string UnloadHere()
    {
        if (_load == null) return "no map is loaded";
        string id = _load.Id;
        Release(_load, restore: true, "unloaded by a test");
        _step = Step.Idle;
        return $"{id} unloading; the game's bar is back";
    }

    /// <summary>Test only (<c>map hide</c> / <c>map show</c>): the bar's decoration off, or back exactly.</summary>
    internal static string HideBar()
    {
        var bar = SceneManager.GetActiveScene();
        var b = BaseBars.Find(bar.name);
        return b == null ? $"{bar.name} is not a base bar" : BarHider.Hide(bar, b, true);
    }

    internal static string ShowBar() => BarHider.Restore();

    /// <summary>Test only (<c>map hideall</c>): the bar hidden and the map's root off as well, or the map back on.</summary>
    internal static string HideAll(bool off)
    {
        string bar = off ? HideBar() : "bar left as it is";
        if (_load?.Root != null) _load.Root.SetActive(!off);
        return $"{bar}; map {(_load?.Root == null ? "none" : off ? "off" : "on")}";
    }

    // ---------------------------------------------------------------- starting

    /// <summary>The active scene is a base bar with a live map: decide once per bar instance whether to load.</summary>
    private static void TryStart()
    {
        if (OwnedByPreview()) return;
        var active = SceneManager.GetActiveScene();
        if (!active.IsValid() || active.handle == _decided) return;
        string id = MapSync.Live;
        if (string.IsNullOrEmpty(id)) return;

        // Ready, not TryGet: the bundles open only once their SHA-256 matched. The lazy hash normally ran in
        // the lobby; if it did not, this waits for it here (a few ms with the cache, about a second without).
        if (!MapRegistry.Ready(id, true, out var def, out string why))
        {
            if (BaseBars.Find(active.name) == null) return; // not in a bar yet
            Decide(active);
            Stock(id, why, why, restore: false);
            return;
        }
        string baseName = string.IsNullOrEmpty(def.Base) ? BaseBars.Underground.Scene : def.Base;
        if (active.name != baseName)
        {
            // Live is set from the lock until the lobby is back, so this is the lobby or the wrong bar.
            if (_saidScene != active.handle && BaseBars.Find(active.name) != null)
            {
                _saidScene = active.handle;
                MapApi.Log($"the table plays {active.name}, not {id}'s base {baseName}");
            }
            return;
        }

        float now = Time.unscaledTime;
        if (!_barSeen.TryGetValue(active.handle, out float since))
        {
            if (_barSeen.Count > 16) _barSeen.Clear();
            _barSeen[active.handle] = since = now;
        }
        Decide(active);

        if (now - since > PopIn) { Stock(id, $"the map's turn came {now - since:F0} s after the bar loaded (limit {PopIn:F0} s)", MapWords.CouldNotLoad, restore: false); return; }
        if (!FeatureHealth.On(Feature.Maps)) { Stock(id, "custom maps are switched off", MapWords.MapsOff, restore: false); return; }
        if (!MapApi.Enabled) { Stock(id, "custom maps are off in this copy's settings", MapWords.MapsOff, restore: false); return; }
        if (!MapApi.IsMapId(id, Fair.TestsAllowed)) { Stock(id, $"'{id}' is not a map ID here", MapWords.NotInstalled, restore: false); return; }
        if (!MapSync.Allowed(out why)) { Stock(id, why, why, restore: false); return; }

        string refused = Begin(id, def, active, test: false);
        if (refused != null) Stock(id, refused, MapWords.CouldNotLoad, restore: false);
    }

    private static void Decide(Scene active)
    {
        _decided = active.handle;
        MapAhead.Decided(MapSync.Live);
    }

    /// <summary>Starts the load job. Null, or why it could not start.</summary>
    private static string Begin(string id, MapDefinition def, Scene bar, bool test)
    {
        string baseName = string.IsNullOrEmpty(def.Base) ? BaseBars.Underground.Scene : def.Base;
        var b = BaseBars.Find(baseName);
        if (b == null) return $"its base bar '{baseName}' is not one this mod knows";
        if (bar.name != b.Scene) return $"the active scene is {bar.name}, not {b.Scene}";
        var plan = MapPlan.Read(id, b, out string why);
        if (plan == null) return why;

        _barSeen.TryGetValue(bar.handle, out float since);
        _load = new Load { Id = id, Plan = plan, Base = b, Bar = bar, BarSince = since > 0f ? since : Time.unscaledTime, Test = test, Chair = def?.Chair, Def = def };
        _lastId = null; _lastWhy = null; _lastWord = null;
        Orphan(ref _jobReq);
        _job = LoadJob(_load);
        _jobName = $"load {id}";
        MapApi.Log($"loading {id} over {b.Name} ({plan.Files.Count} bundle(s), scene {plan.Scene}){(test ? " for a test" : "")}");
        return null;
    }

    // ---------------------------------------------------------------- the load

    private static IEnumerator LoadJob(Load L)
    {
        var plan = L.Plan;
        var all = System.Diagnostics.Stopwatch.StartNew();

        // Open: adopt the lobby's pre-opened bundles when they are this map's, else open them now.
        _step = Step.Open;
        if (_pre != null && _pre.Id == L.Id && _pre.Done && _pre.Bundles.Count == plan.Files.Count && _pre.Bundles.All(ab => ab != null))
        {
            L.Bundles.AddRange(_pre.Bundles);
            _pre = null;
            MapApi.Log($"open: {L.Bundles.Count} bundle(s) pre-opened in the lobby");
        }
        else
        {
            ClosePre();
            foreach (var (file, bytes) in plan.Files)
            {
                string bad = Check(plan, file, bytes);
                if (bad != null) { Stock(L.Id, bad, MapWords.Damaged, restore: true); yield break; }
                var req = AssetBundle.LoadFromFileAsync(Path.Combine(plan.Folder, file));
                if (req == null) { Stock(L.Id, $"{file} could not be opened", MapWords.Damaged, restore: true); yield break; }
                _jobReq = req;
                float t0 = Time.realtimeSinceStartup;
                while (!req.isDone)
                {
                    if (Time.realtimeSinceStartup - t0 > OpenTimeout) { Stock(L.Id, $"{file} did not open in {OpenTimeout:F0} s", MapWords.CouldNotLoad, restore: true); yield break; }
                    if (BarGone(L)) { Gone(); yield break; }
                    yield return null;
                }
                _jobReq = null;
                var ab = req.assetBundle;
                if (ab == null) { Stock(L.Id, $"{file} is not a bundle this game can open (damaged, or open twice)", MapWords.Damaged, restore: true); yield break; }
                L.Bundles.Add(ab);
            }
            MapApi.Log($"open: {L.Bundles.Count} bundle(s) in {all.ElapsedMilliseconds} ms");
        }
        if (!L.Bundles.Any(ab => ab.isStreamedSceneAssetBundle)) { Stock(L.Id, "no scene bundle among its files", MapWords.Damaged, restore: true); yield break; }

        // Materials before the scene, so the scene's renderers pick up the already re-pointed instances.
        _step = Step.Materials;
        MapApi.Log($"materials: {MapMaterials.Census(L.Bar, out int litSets)}");
        MapRegistry.ObserveBaseMaterials(L.Bar, litSets);
        if (MapRegistry.PrintFailure is string fingerprintFailure)
        {
            Stock(L.Id, fingerprintFailure, MapWords.NotChecked, restore: true);
            yield break;
        }
        var materials = new List<Material>();
        foreach (var ab in L.Bundles.Where(ab => !ab.isStreamedSceneAssetBundle))
        {
            var found = ab.LoadAllAssets(Il2CppType.Of<Material>());
            if (found == null) continue;
            foreach (var o in found)
            {
                var m = o != null ? o.TryCast<Material>() : null;
                if (m != null) materials.Add(m);
            }
        }
        string refused = MapMaterials.Repoint(materials, plan, out int repointed, out int own);
        if (refused != null) { Stock(L.Id, refused, MapWords.CouldNotLoad, restore: true); yield break; }
        L.Probes = MapLighting.FindProbes(L.Bundles, plan.Probes);
        MapAudio.LoadClips(L.Bundles);
        MapApi.Log($"materials: {repointed} on the game's shaders, {own} on their own; probes {(L.Probes != null ? L.Probes.name : "none in the bundles")}");
        // Now, so that the textures' finest steps come in while the scene loads.
        MapApi.Log(MapSharp.Ask(materials));
        // The chair prefab's materials are among those just re-pointed; it is checked now and placed at the swap.
        MapApi.Log(MapChairs.Prepare(L.Bundles, L.Id, L.Chair));
        string music = MapMusic.Prepare(L.Def);
        if (music != null) MapApi.Log(music);
        yield return null;

        // The scene, additively. Never SetActiveScene: the game reads the active scene's name.
        _step = Step.Scene;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        L.SceneOp = SceneManager.LoadSceneAsync(plan.Scene, LoadSceneMode.Additive);
        if (L.SceneOp == null) { Stock(L.Id, $"the scene {plan.Scene} is not in its bundles", MapWords.Damaged, restore: true); yield break; }
        float ts = Time.realtimeSinceStartup;
        while (!L.SceneOp.isDone)
        {
            if (Time.realtimeSinceStartup - ts > SceneTimeout) { Stock(L.Id, $"the scene did not load in {SceneTimeout:F0} s", MapWords.CouldNotLoad, restore: true); yield break; }
            if (BarGone(L)) { Gone(); yield break; }
            yield return null;
        }
        L.SceneOp = null;
        var scene = SceneManager.GetSceneByPath(plan.Scene);
        if (!scene.IsValid()) scene = SceneManager.GetSceneByName(Path.GetFileNameWithoutExtension(plan.Scene));
        if (!scene.IsValid() || !scene.isLoaded) { Stock(L.Id, $"the scene {plan.Scene} is not among the loaded scenes", MapWords.CouldNotLoad, restore: true); yield break; }
        L.Scene = scene;

        // Prepare: the root held off until the swap (the scene-loaded hook usually got there first).
        _step = Step.Prepare;
        var root = MapScenes.Root(scene, plan.Root);
        if (root == null) { Stock(L.Id, $"its root {plan.Root} is not in the scene", MapWords.Damaged, restore: true); yield break; }
        if (root.activeSelf) root.SetActive(false);
        L.Root = root;
        string misaligned = Alignment(L);
        if (misaligned != null) { Stock(L.Id, misaligned, MapWords.CouldNotLoad, restore: true); yield break; }
        for (float until = Time.unscaledTime + TestSlow; Time.unscaledTime < until;)
        {
            if (BarGone(L)) { Gone(); yield break; }
            yield return null;
        }
        if (TestFail) { Stock(L.Id, "a test asked for it", MapWords.CouldNotLoad, restore: true); yield break; }
        // Never in plain sight: under the loading picture, or behind a short dip to black when that has gone.
        while (!L.Test && MapApi.Enabled && FeatureHealth.On(Feature.Maps) && MapOpening.Wait())
        {
            if (BarGone(L)) { Gone(); yield break; }
            yield return null;
        }
        float late = Time.unscaledTime - L.BarSince;
        if (!L.Test && late > PopIn) { Stock(L.Id, $"it was ready {late:F0} s after the bar loaded (limit {PopIn:F0} s)", MapWords.CouldNotLoad, restore: true); yield break; }
        if (!MapApi.Enabled || !FeatureHealth.On(Feature.Maps)) { Stock(L.Id, "custom maps were turned off while it loaded", MapWords.MapsOff, restore: true); yield break; }

        // The swap, in one frame.
        string hidden = BarHider.Hide(L.Bar, L.Base, plan.HideGameTable);
        string tier = MapTiers.Apply(root, plan);
        // Route and trim play-on-awake ambience before activating its sources.
        string audio = MapAudio.Hook(root, L.Bar, plan.MixerFrom);
        root.SetActive(true);
        string light = MapLighting.Apply(L.Probes, root, L.Bar, plan.VolumePriority);
        string cams = MapCameras.Apply(root, L.Bar, L.Base, plan);
        string opening = L.Test ? "opening: a test load" : MapOpening.Swapped(L.Bar, L.Base);
        string fx = MapFx.Start(root, plan);
        string chairs = MapChairs.Start(L.Bar);
        string tags = MapTags.Start(L.Bar);
        MapMaterials.Watch(root);
        MapMusic.MapUp(L.Def);
        L.SwappedAt = Time.unscaledTime;
        _step = Step.Live;

        MapApi.Log($"{L.Id} is up over {L.Base.Name} in {all.ElapsedMilliseconds} ms (scene {sw.ElapsedMilliseconds} ms, " +
                   $"{late:F1} s after the bar loaded); active scene still {SceneManager.GetActiveScene().name}");
        MapApi.Log($"swap: {MapSharp.Describe()}");
        MapApi.Log($"swap: {hidden}");
        MapApi.Log($"swap: {tier}; {audio}; {light}; {cams}; {opening}; {fx}");
        MapApi.Log($"swap: {chairs}");
        MapApi.Log($"swap: {tags}");
        MapApi.Log($"swap: key and event lights: {BarHider.KeyLights(L.Bar, L.Base)}");
    }

    /// <summary>A file the index lists: there, and the size it says. Null when fine. (The registry checks the hashes.)</summary>
    private static string Check(MapPlan plan, string file, long bytes)
    {
        string path = Path.Combine(plan.Folder, file);
        if (!File.Exists(path)) return $"{file} is missing";
        if (bytes >= 0)
        {
            long have = new FileInfo(path).Length;
            if (have != bytes) return $"{file} is {have} bytes, not {bytes}";
        }
        return null;
    }

    /// <summary>
    /// The map's root against the bar's table: within the map's tolerances (1 cm and half a degree by
    /// default), or the map refuses. Static-batched content and baked light cannot be moved, so the
    /// loader never moves it. Null when aligned.
    /// </summary>
    private static string Alignment(Load L)
    {
        var table = MapScenes.Table(L.Bar, L.Base);
        if (table == null) return $"the bar's table {L.Base.SettingsRoot}/{L.Base.TablePath} was not found";
        var rt = L.Root.transform;
        float dPos = Vector3.Distance(rt.position, table.position);
        float dYaw = Mathf.Abs(Mathf.DeltaAngle(rt.eulerAngles.y, table.eulerAngles.y));
        float dPlan = Vector3.Distance(L.Plan.Origin, table.position);
        float dPlanYaw = Mathf.Abs(Mathf.DeltaAngle(L.Plan.Yaw, table.eulerAngles.y));
        string line = $"table at {MapPlan.V(table.position)} yaw {MapPlan.F(table.eulerAngles.y)}; root off by {MapPlan.F(dPos * 100f)} cm and {MapPlan.F(dYaw)} deg; " +
                      $"maps.json origin off by {MapPlan.F(dPlan * 100f)} cm and {MapPlan.F(dPlanYaw)} deg";
        if (dPos > L.Plan.PosTol || dYaw > L.Plan.YawTol)
            return $"it is not aligned with the table ({line}; tolerance {MapPlan.F(L.Plan.PosTol * 100f)} cm, {MapPlan.F(L.Plan.YawTol)} deg)";
        MapApi.Log($"alignment: {line}");
        return null;
    }

    // ---------------------------------------------------------------- falling back and letting go

    /// <summary>
    /// This copy shows the game's bar for this map, for this match. With <paramref name="restore"/>,
    /// anything the loader already changed is put back first, in this frame.
    /// </summary>
    private static void Stock(string id, string why, string word, bool restore)
    {
        MapApi.Log($"showing the game's bar: {why}");
        _lastId = id;
        _lastWhy = why;
        _lastWord = word;
        if (_load != null) Release(_load, restore, why);
        _job = null;
        _jobName = null;
        _step = Step.Stock;
    }

    /// <summary>
    /// Something threw: the bar back, then only the custom maps off for the session. An engine call this
    /// game's interop lacks would fail the same way at every table, so trying again is pointless.
    /// </summary>
    private static void Broke(Exception e, string where)
    {
        string why = $"{where} failed: {e.GetType().Name}: {e.Message}";
        try
        {
            MapApi.Log($"showing the game's bar: {why}");
            _lastId = _load?.Id;
            _lastWhy = why;
            _lastWord = MapWords.CouldNotLoad;
            if (_load != null) Release(_load, restore: true, why);
            ClosePre();
        }
        catch (Exception inner) { Plugin.Log.LogError($"{MapApi.Tag} could not clean up after a failure: {inner.Message}"); }
        _job = null;
        _jobName = null;
        _step = Step.Stock;
        FeatureHealth.Withdraw(Feature.Maps, why);
    }

    /// <summary>
    /// Lets one map go. With <paramref name="restore"/> (the bar is still up) everything the swap changed
    /// is put back now, in order, and the map's root goes off; then its scene unloads and its bundles
    /// close over the next frames (<see cref="PollClosing"/>), in the order the engine needs: scene,
    /// then bundles, then the unused assets. Never throws.
    /// </summary>
    private static void Release(Load L, bool restore, string why)
    {
        if (_load == L) _load = null;
        // First, while its clips are still there: the bundles close below, and the game's own sources must be the game's by then.
        MapMusic.MapGone();
        MapOpening.MapGone();
        try
        {
            if (restore)
            {
                MapFx.Stop();
                MapCameras.Restore();
                MapLighting.Restore();
                string bar = BarHider.Restore();
                MapApi.Log($"the game's bar is back: {bar}");
            }
            else
            {
                MapFx.Forget();
                MapCameras.Forget();
                MapLighting.Forget();
                BarHider.Forget();
            }
        }
        catch (Exception e) { Plugin.Log.LogError($"{MapApi.Tag} putting the bar back went wrong: {e.Message}"); }
        // The chairs apart, so a fault above never leaves ours standing: they must be gone before the bundles close
        // (below, over the next frames), or they would draw with their mesh and materials unloaded.
        try
        {
            if (restore) MapApi.Log($"the game's chairs are back: {MapChairs.Restore()}");
            else MapChairs.Forget();
        }
        catch (Exception e) { Plugin.Log.LogError($"{MapApi.Tag} putting the game's chairs back went wrong: {e.Message}"); }
        int tags = MapTags.Stop();
        if (restore) MapApi.Log($"the game's name tags are back: {tags} had the shade");
        try { MapMaterials.Stop(); } catch { }
        try { MapAudio.Forget(); } catch { }
        try { MapTiers.Forget(); } catch { }
        try { MapSharp.Stop(); } catch { }
        try { if (L.Root != null) L.Root.SetActive(false); } catch { }
        _rehideAt = -1f;

        var c = new Closing { Id = L.Id, Bundles = new List<AssetBundle>(L.Bundles), Since = Time.unscaledTime, ScenePath = L.Plan?.Scene, LoadOp = L.SceneOp };
        try
        {
            if (L.SceneOp == null && L.Scene.IsValid() && L.Scene.isLoaded) c.UnloadOp = SceneManager.UnloadSceneAsync(L.Scene);
        }
        catch (Exception e) { MapApi.Log($"{L.Id}'s scene would not start unloading: {e.Message}"); }
        _closing.Add(c);
        L.Bundles.Clear();
        PollClosing();
    }

    // A destroyed map root need not mean the game's bar has gone too.
    private static void CheckScenes()
    {
        var L = _load;
        if (L == null) return;
        if (BarGone(L)) Gone();
        else if (_step == Step.Live && L.Root == null)
            Stock(L.Id, "the map root disappeared", MapWords.CouldNotLoad, restore: true);
    }

    /// <summary>The bar's scene went (the match ended or the copy left): our scene went with it.</summary>
    private static void Gone()
    {
        var L = _load;
        if (L == null) return;
        bool barUp;
        try { barUp = L.Bar.IsValid() && L.Bar.isLoaded; }
        catch { barUp = false; }
        MapApi.Log(barUp ? $"{L.Id}: the map's scene went without the bar; the bar is put back"
                         : $"{L.Id}: the bar's scene is gone, and the map's with it; closing its bundles");
        Release(L, restore: barUp, "a scene went");
        _job = null;
        _jobName = null;
        _step = Step.Idle;
    }

    private static bool BarGone(Load L)
    {
        try
        {
            if (!L.Bar.IsValid() || !L.Bar.isLoaded) return true;
            // Our scene went without the bar (another Single load raced it): treat it as gone too.
            return _step == Step.Live && (!L.Scene.IsValid() || !L.Scene.isLoaded);
        }
        catch { return true; }
    }

    /// <summary>Steps every map on its way out. Bundles close only once their scene is gone.</summary>
    private static void PollClosing()
    {
        for (int i = _closing.Count - 1; i >= 0; i--)
        {
            var c = _closing[i];
            bool timedOut = Time.unscaledTime - c.Since > UnloadTimeout;
            try
            {
                // A scene still loading must finish before it can unload.
                // However long it takes: dropped here, the scene would land after its bundles closed, with
                // nothing left to hold its root off or unload it, and the map would stay drawn over the bar.
                if (c.LoadOp != null)
                {
                    if (!c.LoadOp.isDone)
                    {
                        if (timedOut && !c.SaidSlow) { c.SaidSlow = true; MapApi.Log($"{c.Id}'s scene is still loading after {UnloadTimeout:F0} s; waiting for it before it unloads"); }
                        continue;
                    }
                    c.LoadOp = null;
                    // The unload gets its own time from here.
                    c.Since = Time.unscaledTime;
                    timedOut = false;
                    var s = SceneManager.GetSceneByPath(c.ScenePath ?? "");
                    if (s.IsValid() && s.isLoaded) c.UnloadOp = SceneManager.UnloadSceneAsync(s);
                }
                if (c.UnloadOp != null && !c.UnloadOp.isDone && !timedOut) continue;
                if (timedOut && c.UnloadOp != null && !c.UnloadOp.isDone) MapApi.Log($"{c.Id}'s scene did not unload in {UnloadTimeout:F0} s; closing its bundles anyway");
                c.UnloadOp = null;

                if (c.Bundles.Count > 0)
                {
                    int closed = 0;
                    foreach (var ab in c.Bundles)
                        try { if (ab != null) { ab.Unload(true); closed++; } } catch (Exception e) { MapApi.Log($"a bundle would not close: {e.Message}"); }
                    c.Bundles.Clear();
                    MapApi.Log($"{c.Id}: {closed} bundle(s) closed");
                }
                if (!c.Unused)
                {
                    c.Unused = true;
                    Resources.UnloadUnusedAssets();
                    // The bar's own probes again, now the map's scene is gone.
                    try { LightProbes.TetrahedralizeAsync(); } catch { }
                }
                _closing.RemoveAt(i);
            }
            catch (Exception e)
            {
                MapApi.Log($"closing {c.Id} went wrong: {e.Message}");
                _closing.RemoveAt(i);
            }
        }
    }

    // ---------------------------------------------------------------- the lobby's pre-open

    /// <summary>
    /// In the lobby, and from the lock until the table has decided, the map's bundles are opened ahead
    /// (<see cref="MapAhead"/> says which): they are LZMA, so opening unpacks them whole into memory. That way
    /// the bar's load is shorter and a damaged file shows up early. Closed when the pick changes, maps go off,
    /// the player leaves or the table shows the game's bar.
    ///
    /// What the load took over stays open for the whole match: sounds are read from their bundle when they
    /// first play, and the textures' finer mips when they are first needed, so a bundle closed early would
    /// leave a silent or a blurred room.
    /// </summary>
    private static void PreOpenTick()
    {
        if (_load != null) return;
        string want = null;
        string shown = MapAhead.Want(MapSync.Live, MapSync.Shown);
        if (shown != null && FeatureHealth.On(Feature.Maps) && MapApi.Enabled && !OwnedByPreview())
        {
            if (MapApi.IsMapId(shown, Fair.TestsAllowed) && shown != _preFailed && MapSync.Allowed(out _) && MapRegistry.TryGet(shown, out _, out _))
                want = shown;
        }
        if (want == _pre?.Id) return;
        ClosePre();
        // The same file cannot be open twice: one still closing, or given up in flight, goes first.
        if (want == null || _job != null || _preJob != null || _orphans.Count > 0 || _closing.Count > 0) return;
        // Pre-open only a map whose files already passed the SHA-256 check; one still being checked is
        // tried again next tick, and a damaged one is not tried again this session.
        if (!MapRegistry.Ready(want, false, out var def, out string notReady))
        {
            if (notReady == MapWords.Damaged) { _preFailed = want; MapApi.Log($"pre-open {want}: its files are damaged"); }
            return;
        }
        var b = BaseBars.Find(string.IsNullOrEmpty(def.Base) ? BaseBars.Underground.Scene : def.Base);
        if (b == null) return;
        var plan = MapPlan.Read(want, b, out string why);
        if (plan == null) { _preFailed = want; MapApi.Log($"pre-open {want}: {why}"); return; }
        _pre = new Pre { Id = want };
        _preJob = PreOpenJob(_pre, plan);
        _step = Step.PreOpen;
    }

    private static IEnumerator PreOpenJob(Pre pre, MapPlan plan)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (file, bytes) in plan.Files)
        {
            string bad = Check(plan, file, bytes);
            if (bad != null) { PreFailed(pre, bad, MapWords.Damaged); yield break; }
            var req = AssetBundle.LoadFromFileAsync(Path.Combine(plan.Folder, file));
            if (req == null) { PreFailed(pre, $"{file} could not be opened", MapWords.Damaged); yield break; }
            _preReq = req;
            float t0 = Time.realtimeSinceStartup;
            // Even when the pick changes meanwhile, the open is waited for, so it can be closed again.
            while (!req.isDone)
            {
                // The limit is the table's. In the lobby nobody waits for the file, and one asked for while the table's scene
                // loads (RANDOM, a late pick) opens after that, however long it takes: the engine does one load at a time.
                if (BaseBars.Find(SceneManager.GetActiveScene().name) == null) t0 = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - t0 > OpenTimeout) { PreFailed(pre, $"{file} did not open in {OpenTimeout:F0} s", MapWords.CouldNotLoad); yield break; }
                yield return null;
            }
            _preReq = null;
            var ab = req.assetBundle;
            // Dropped meanwhile (the pick changed): close what just opened.
            if (_pre != pre) { try { if (ab != null) ab.Unload(true); } catch { } yield break; }
            if (ab == null) { PreFailed(pre, $"{file} is not a bundle this game can open", MapWords.Damaged); yield break; }
            pre.Bundles.Add(ab);
        }
        pre.Done = true;
        if (_step == Step.PreOpen) _step = Step.Idle;
        MapApi.Log($"pre-opened {pre.Id}: {pre.Bundles.Count} bundle(s) in {sw.ElapsedMilliseconds} ms");
    }

    private static void PreFailed(Pre pre, string why, string word)
    {
        MapApi.Log($"pre-open {pre.Id}: {why}; this copy will show the game's bar for it");
        _preFailed = pre.Id;
        _lastId = pre.Id;
        _lastWhy = why;
        _lastWord = word;
        if (_pre == pre) ClosePre();
        if (_step == Step.PreOpen) _step = Step.Idle;
    }

    private static void ClosePre()
    {
        var pre = _pre;
        _pre = null;
        if (pre == null) return;
        foreach (var ab in pre.Bundles)
            try { if (ab != null) ab.Unload(true); } catch { }
        pre.Bundles.Clear();
        if (_step == Step.PreOpen) _step = Step.Idle;
        // A pre-open still running sees it was dropped and closes its last bundle itself.
    }

    /// <summary>A job let go of the open it was waiting on: keep the request, so its bundle is closed once it lands.</summary>
    private static void Orphan(ref AssetBundleCreateRequest req)
    {
        if (req == null) return;
        _orphans.Add(req);
        req = null;
        MapApi.Log("a bundle open was given up while still in flight; it is closed once it lands");
    }

    /// <summary>Closes each given-up open that has landed. One that never lands just stays listed.</summary>
    private static void PollOrphans()
    {
        for (int i = _orphans.Count - 1; i >= 0; i--)
        {
            var req = _orphans[i];
            try
            {
                if (req != null && !req.isDone) continue;
                var ab = req?.assetBundle;
                if (ab != null) { ab.Unload(true); MapApi.Log("a given-up bundle open landed and was closed"); }
            }
            catch (Exception e) { MapApi.Log($"a given-up bundle would not close: {e.Message}"); }
            _orphans.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- hooks

    /// <summary>
    /// The game's scene-loaded event: the bar's arrival time (for the pop-in limit), and the map's root
    /// held off the moment its scene is in, before that frame draws (roots are saved active so the build
    /// can static-batch them). Null when joined, else why not.
    /// </summary>
    private static string Hook()
    {
        if (_hook != null) return null;
        try
        {
            _hook = (Action<Scene, LoadSceneMode>)OnSceneLoaded;
            SceneManager.add_sceneLoaded(_hook);
            return null;
        }
        catch (Exception e)
        {
            _hook = null;
            return $"the game's scene-loaded event could not be joined ({e.GetType().Name})";
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        try
        {
            if (mode == LoadSceneMode.Single)
            {
                if (_barSeen.Count > 16) _barSeen.Clear();
                _barSeen[scene.handle] = Time.unscaledTime;
                return;
            }
            string path = scene.path;
            string root = null;
            if (_load?.Plan != null && string.Equals(_load.Plan.Scene, path, StringComparison.OrdinalIgnoreCase)) root = _load.Plan.Root;
            else if (_closing.Any(c => string.Equals(c.ScenePath, path, StringComparison.OrdinalIgnoreCase))) root = "*";
            if (root == null) return;
            foreach (var go in scene.GetRootGameObjects())
                if (go != null && (root == "*" || go.name == root) && go.activeSelf) go.SetActive(false);
        }
        catch { /* never in the game's way; Prepare holds the root off as well */ }
    }

    /// <summary>The game's settings apply (lights_High / lights_Baked swapped, APV touched): the bar stays hidden, the tier stays.</summary>
    internal static void SettingsApplied()
    {
        // Returning to the lobby can apply settings after Unity has torn down the
        // map but before the next frame notices. Leave cleanup to CheckScenes.
        if (_load == null || _step != Step.Live || BarGone(_load) || _load.Root == null) return;
        int back = BarHider.BackOn();
        string hidden = back > 0 ? BarHider.Hide(_load.Bar, _load.Base, _load.Plan.HideGameTable) : "nothing was back on";
        string tier = MapTiers.Apply(_load.Root, _load.Plan);
        _rehideAt = Time.unscaledTime + RehideAfter;
        MapApi.Log($"the game's settings applied: {back} hidden part(s) were on again; {hidden}; {tier}; key and event lights: {BarHider.KeyLights(_load.Bar, _load.Base)}");
    }

    [HarmonyPatch]
    internal static class SettingsPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(ChangeSettings), nameof(ChangeSettings.ApplySettings))]
        private static void Applied()
        {
            try { SettingsApplied(); }
            catch (Exception e) { Broke(e, "the re-hide after the game's settings"); }
        }
    }

    /// <summary>In a method of its own, so a changed preview hub fails only this call, inside its try.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PreviewScene() => PreviewHub.OwnsScene;

    private static bool OwnedByPreview()
    {
        try { return PreviewScene(); }
        catch { return true; } // unsure: stay out, as ModTicker does the other way round for the game's parts
    }
}

// ---------------------------------------------------------------------- the test kit's parts (filled at the merge)
//
// MapTest.cs (the driver's "map ..." lines) declares these so it builds without the loader; here they route
// to the loader's own test API above. Each one sets done, so the driver stops falling back to the spike.

internal static partial class MapLoader
{
    static partial void TestHidePart(string what, ref bool done, ref string said)
    {
        switch (what)
        {
            case "bar": said = HideBar(); break;
            case "all": said = HideAll(true); break;
            case "show":
                // Everything back: the bar exactly as it was, and the map's root on again if a map is loaded.
                said = ShowBar();
                if (_load?.Root != null) { _load.Root.SetActive(true); said += "; map on"; }
                break;
            default: return;
        }
        done = true;
    }

    static partial void TestLoadHerePart(string id, ref bool done, ref string said) { said = LoadHere(id); done = true; }

    static partial void TestUnloadHerePart(ref bool done, ref string said) { said = UnloadHere(); done = true; }

    static partial void TestTierPart(string tier, ref bool done, ref string said)
    {
        // The loader's 4 Hz look sees Forced change and applies the tier to a live map by itself.
        MapTiers.Forced = tier switch
        {
            "low" => MapTiers.Tier.Low,
            "med" => MapTiers.Tier.Medium,
            "high" => MapTiers.Tier.High,
            _ => null,
        };
        said = MapTiers.Forced.HasValue ? $"forced to {MapTiers.Forced.Value}" : "follows the settings again";
        done = true;
    }

    static partial void TestStatePart(ref string said) => said = Describe();

    static partial void TestLifePart(ref string said)
    {
        var root = _load?.Root;
        if (root == null) { said = "no map root loaded"; return; }
        var rows = new List<string> { Describe() };
        foreach (var animation in root.GetComponentsInChildren<Animation>(true))
        {
            if (animation == null) continue;
            try
            {
                var t = animation.transform;
                rows.Add($"animation {t.name}: active {t.gameObject.activeInHierarchy}, enabled {animation.enabled}, " +
                         $"playing {animation.isPlaying}, clip {(animation.clip != null ? animation.clip.name : "none")}, " +
                         $"local position {t.localPosition.ToString("F3")}, local angles {t.localEulerAngles.ToString("F3")}");
            }
            catch (Exception e) { rows.Add($"animation {animation.name}: state unavailable ({e.GetType().Name})"); }
        }
        foreach (var particles in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (particles == null) continue;
            try
            {
                rows.Add($"particles {particles.name}: active {particles.gameObject.activeInHierarchy}, " +
                         $"playing {particles.isPlaying}, count {particles.particleCount}, time {particles.time:F2}");
            }
            catch (Exception e) { rows.Add($"particles {particles.name}: state unavailable ({e.GetType().Name})"); }
        }
        said = string.Join("\n", rows);
    }

    static partial void TestBusyPart(ref bool busy, ref bool known) { busy = Busy; known = true; }
}
