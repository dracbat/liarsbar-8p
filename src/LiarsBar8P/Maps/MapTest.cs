using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Cinemachine;
using TMPro;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

// The driver's "map ..." lines (design §6.1, task maps:testkit). The driver only passes them on inside
// the loopback harness with developer mode on (MatchmakingSelfTest: Fair.TestsAllowed), and every job
// here stops by itself if that ever stops being true.
//
// What the spike proved about measuring (spike-results.md P14): every ProfilerRecorder counter throws
// (its constructor is stripped), FrameTimingManager is off (no GPU time) and the graphics-driver memory
// reads 0. So `map perf` measures what does work: the frame rate from the frame count over real time,
// Profiler's allocated and reserved memory, and the process's private bytes and working set. Draw calls
// and batches are not readable in the game; in their place it counts the renderers the cameras drew last
// frame and their triangles, which do not depend on the PC.
//
// The commands that change the scene (hide, show, hideall, loadhere, unloadhere, tier) belong to the
// loader, which knows what it hid and loaded. They reach it through the Test... parts declared at the end
// of this file; MapLoader.cs fills them. Until it does, hide, show and tier fall back to the spike's
// proven code (MapSpike), and loadhere, unloadhere and cycle say the loader is missing.

internal static partial class MapTest
{
    private const string Help = "map commands: list, state, rescan, check <id|all>, fingerprint, sharp [off | on | list [n] | look <label> <x> <y> <z> [lens]], thumb <id>, pick <id|stock|random>, " +
                                "perf <frames> [label], hide, show, hideall, loadhere <id>, unloadhere, cycle <n> [id], tier auto|low|med|high, seats [label], pano [label], " +
                                "chairs [off|on], tags [off|on|shots [label] [seats]|cost [label]], music [tones [start s] [piece s] [gap s] | off | start | pause | unpause | fault | level [label]], life, " +
                                "opening [label] [ms] [longest s] [times slower], body [label] [behind|<degrees>deg] [m] [m]..., slow <s>, fail [off], cover on|off|near <m>|still|throw <step|swap|glide|body|tags|steer>, seat <0-7|off> [of how many], turn <deg/s>, drop";

    private static IEnumerator _job;
    private static string _jobName;
    private static Action _undo;
    /// <summary>Jobs asked for while another runs, started in order as each one ends (so "seats" then "perf" both run).</summary>
    private static readonly Queue<(string Name, IEnumerator Job)> _queued = new();
    private const int MaxQueued = 8;

    static partial void InstallPart(Func<Type, string, bool, bool> apply)
    {
        // No patch: the driver's lines come in through MatchmakingSelfTest.
    }

    static partial void RunPart(string line, ref bool handled)
    {
        handled = true;
        int space = line.IndexOf(' ');
        string word = space < 0 ? line : line.Substring(0, space);
        string rest = space < 0 ? "" : line.Substring(space + 1).Trim();
        try
        {
            switch (word)
            {
                case "": case "help": MapApi.Log(Help); break;
                case "list": List(); break;
                case "state": State(); break;
                case "rescan": MapRegistry.Rescan("map rescan"); List(); break;
                case "check": Check(rest); break;
                case "fingerprint": MapRegistry.FingerprintNow(); MapApi.Log($"map fingerprint: {MapRegistry.PrintState}; {MapRegistry.FactsLine}"); break;
                case "thumb": Thumb(rest); break;
                case "pick": Pick(rest); break;
                case "perf": Perf(rest); break;
                case "hide": Scene("bar"); break;
                case "show": Scene("show"); break;
                case "hideall": Scene("all"); break;
                case "loadhere": LoadHere(rest); break;
                case "unloadhere": UnloadHere(); break;
                case "cycle": Cycle(rest); break;
                case "tier": Tier(rest); break;
                case "seats": Begin("seats", Seats(rest.Length > 0 ? rest : "seats")); break;
                case "pano": Begin("pano", Pano(rest)); break;
                case "opening": ArmOpening(rest); break;
                case "body": Begin("body", Bodies(rest)); break;
                case "seat": Sit(rest); break;
                case "cover" when rest.StartsWith("near "):
                    float.TryParse(rest.Substring(5), NumberStyles.Float, CultureInfo.InvariantCulture, out MapOpening.Near);
                    MapApi.Log(string.Format(CultureInfo.InvariantCulture, "map cover: the player's own character is drawn from {0:0.00} m before the seat on", MapOpening.Near));
                    break;
                case "cover" when rest == "still":
                    MapOpening.TestStill = true;
                    MapApi.Log("map cover: in the next glide the opening's steps stop once the player's own character is out of the picture");
                    break;
                case "cover" when rest.StartsWith("throw "):
                    MapOpening.TestThrow = rest.Substring(6).Trim();
                    MapApi.Log($"map cover: the next opening fails at its {MapOpening.TestThrow}");
                    break;
                case "turn":
                    float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out _turn);
                    MapApi.Log($"map turn: the look turns by {_turn:0} degrees a second in every opening filmed from now on, whenever the game takes the mouse");
                    break;
                case "drop":
                    MapApi.Log("map drop: this copy's connection is cut");
                    Mirror.NetworkClient.Disconnect();
                    break;
                case "cover":
                    MapOpening.ForTest(rest != "off");
                    MapApi.Log($"map cover: {(rest == "off" ? "off, a match opens as the game has it" : "on")}");
                    break;
                case "sharp": Sharp(rest); break;
                case "slow":
                    MapLoader.TestStuck = rest.EndsWith(" stuck");
                    float.TryParse(rest.Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out MapLoader.TestSlow);
                    MapApi.Log($"map slow: every room from now on comes {MapLoader.TestSlow:0.0} s late, its load {(MapLoader.TestStuck ? "standing still" : "moving (map slow <s> stuck: standing still)")}");
                    break;
                case "fail":
                    MapLoader.TestFail = rest != "off";
                    MapApi.Log($"map fail: a room is {(MapLoader.TestFail ? "refused at the table" : "let in")} from now on");
                    break;
                case "life":
                    foreach (string row in MapLoader.TestLife().Split('\n')) MapApi.Log("map life: " + row);
                    break;
                case "chairs": Chairs(rest); break;
                case "tags": Tags(rest); break;
                case "music": Music(rest); break;
                default: MapApi.Log($"map: '{line}' is not a map command. {Help}"); break;
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"{MapApi.Tag} map {word} failed: {e.GetType().Name}: {e.Message}");
        }
    }

    // ------------------------------------------------------------------ the registry's lines

    private static void List()
    {
        MapRegistry.Rescan("map list");
        var lines = MapIndex.Lines(MapRegistry.Index, MapRegistry.PrintState, MapRegistry.PrintFailure);
        foreach (string l in lines) MapApi.Log($"map list: {l}");
        MapApi.Log($"map list: {MapRegistry.Describe()}");
    }

    private static void State()
    {
        string loader = MapLoader.TestState();
        MapApi.Log($"map state: picked {MapSync.Picked}, shown {MapSync.Shown}, live {MapSync.Live ?? "none"}, loader {MapLoader.State}" +
                   (loader != null ? $" ({loader})" : "") +
                   $", holding {MapSync.Holding}, custom maps {(MapApi.Enabled ? "on" : "off")}, effects {MapApi.Effects}, " +
                   $"feature {(FeatureHealth.On(Feature.Maps) ? "on" : "off")}, maps {MapRegistry.Count}, fingerprint {MapRegistry.PrintState}" +
                   $", quality {QualitySettings.GetQualityLevel()}, job {(_jobName ?? "none")}{(_queued.Count > 0 ? $" (+{_queued.Count} queued)" : "")}");
        // Added at the merge: the sync's and the strip's own lines, so one "map state" shows the whole table.
        MapApi.Log($"map state: sync {MapSync.Describe()}");
        MapApi.Log($"map state: strip {MapPicker.Describe()}");
        MapApi.Log($"map state: {MapMusic.Describe()}");
    }

    private static void Check(string what)
    {
        var defs = new List<MapDefinition>();
        if (what == "all" || what.Length == 0) defs.AddRange(MapRegistry.All());
        else if (MapRegistry.TryGet(what, out var def, out string why)) defs.Add(def);
        else { MapApi.Log($"map check {what}: refused: {why}"); return; }
        if (defs.Count == 0) { MapApi.Log("map check: no maps to check"); return; }
        foreach (var d in defs)
        {
            var clock = Stopwatch.StartNew();
            string bad = MapRegistry.CheckNow(d);
            MapApi.Log($"map check {d.Id}: {(bad == null ? "files match" : $"refused: {bad}")} ({clock.ElapsedMilliseconds} ms)");
        }
    }

    private static void Thumb(string id)
    {
        if (!MapRegistry.TryGet(id, out var def, out string why)) { MapApi.Log($"map thumb {id}: refused: {why}"); return; }
        var tex = MapRegistry.Thumbnail(def);
        MapApi.Log(tex != null
            ? $"map thumb {id}: decoded {tex.width}x{tex.height} from {def.ThumbPath}"
            : $"map thumb {id}: none ({(def.ThumbPath == null ? "no thumbnail file" : "it did not decode")}): a plain card with the name");
    }

    private static void Pick(string id)
    {
        if (id.Length == 0) { MapApi.Log("map pick: say an ID, stock or random"); return; }
        // Through the lobby strip's own arrows when the strip is up (as "rules" presses RuleRow), so the
        // test walks the same path as a host's click; otherwise through the sync's API.
        if (MapPicker.TestPress(id, out string said)) { MapApi.Log($"map pick {id}: {said}"); return; }
        MapApi.Log($"map pick {id}: {(said != null ? said + "; " : "")}through the API: {MapSync.HarnessPick(id)}");
    }

    // ------------------------------------------------------------------ the loader's lines

    private static void Scene(string what)
    {
        if (MapLoader.TestHide(what, out string said)) { MapApi.Log($"map {Word(what)}: {said}"); return; }
        // The loader has no part for it yet: the spike's hider (proven on the Underground) does the bar.
        // With no custom map live, "hideall" is the same as "hide": characters and UI are all that stay.
        string spike = what == "show" ? "show" : "hide";
        MapApi.Log($"map {Word(what)}: the loader has no test part yet; the spike's '{spike}' instead" +
                   (what == "all" ? " (no custom map can be live without the loader, so this hides everything but the characters and UI)" : ""));
        MapSpike.Run(spike);
    }

    private static string Word(string what) => what == "bar" ? "hide" : what == "all" ? "hideall" : "show";

    private static void LoadHere(string id)
    {
        if (id.Length == 0) { MapApi.Log("map loadhere: say a map's ID"); return; }
        if (!MapRegistry.TryGet(id, out _, out string why)) { MapApi.Log($"map loadhere {id}: refused: {why}"); return; }
        MapApi.Log(MapLoader.TestLoadHere(id, out string said) ? $"map loadhere {id}: {said}" : $"map loadhere {id}: {said ?? "the loader is not in this build"}");
    }

    private static void UnloadHere()
    {
        MapApi.Log(MapLoader.TestUnloadHere(out string said) ? $"map unloadhere: {said}" : $"map unloadhere: {said ?? "the loader is not in this build"}");
    }

    /// <summary>
    /// <c>map chairs</c>: what the chair swap did, seat by seat (the game chair, whether its renderers are off, the
    /// map's chair and where it stands). <c>map chairs off</c> puts the game's chairs back for this map (A/B shots, the
    /// restore check); <c>map chairs on</c> brings the map's back.
    /// </summary>
    private static void Chairs(string rest)
    {
        if (rest == "off" || rest == "on") MapApi.Log($"map chairs {rest}: {MapChairs.Pause(rest == "off")}");
        else if (rest.Length > 0) { MapApi.Log("map chairs: say nothing, off or on"); return; }
        foreach (string l in MapChairs.Lines()) MapApi.Log($"map chairs: {l}");
    }

    /// <summary>
    /// <c>map tags</c>: every character's name tag as it is now, and what of ours is on it (none on a bar without a map).
    /// <c>map tags off</c> shows the game's bare tags on this map (A/B shots, the restore check); <c>map tags on</c>
    /// brings the shade back. <c>map tags shots</c> photographs what every seat sees (or only the first few), both ways,
    /// and <c>map tags cost</c> times the frames, both ways, and what is done four times a second.
    /// </summary>
    private static void Tags(string rest)
    {
        if (rest == "shots" || rest.StartsWith("shots "))
        {
            var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Begin("tags", TagShots(words.Length > 1 ? words[1] : "tags", words.Length > 2 && int.TryParse(words[2], out int seats) ? seats : int.MaxValue));
            return;
        }
        if (rest == "cost" || rest.StartsWith("cost ")) { Begin("tags", TagCost(rest.Length > 5 ? rest.Substring(5).Trim() : "tags")); return; }
        if (rest == "off" || rest == "on") MapApi.Log($"map tags {rest}: {MapTags.Pause(rest == "off")}");
        else if (rest.Length > 0) { MapApi.Log("map tags: say nothing, off, on, shots or cost"); return; }
        foreach (string l in MapTags.Lines()) MapApi.Log($"map tags: {l}");
    }

    /// <summary>
    /// <c>map music</c>: what is on the game's start and bar music sources. <c>tones</c> plays made tones in place of
    /// every map's music (start 8 s, pieces 20 s, 5 s of quiet, unless told), <c>off</c> ends that; <c>start</c> begins
    /// the start music as the host's message does; <c>pause</c> and <c>unpause</c> do to the bar's music what a shot
    /// does; <c>fault</c> fails it, and the game's music stays for the session. <c>level</c> listens for 3 seconds and says
    /// how loud what plays is, and what its sliders add up to (MapLevels): on a stock bar as well as on a map.
    /// </summary>
    private static void Music(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        float Seconds(int at, float otherwise, float least, float most) =>
            words.Length > at && float.TryParse(words[at], NumberStyles.Float, CultureInfo.InvariantCulture, out float s) ? Math.Clamp(s, least, most) : otherwise;
        if (words.Length > 0 && words[0] == "level")
        {
            Begin("music level", MapLevels.Measure(words.Length > 1 ? words[1] : "", undo => _undo = undo));
            return;
        }
        string said;
        switch (words.Length > 0 ? words[0] : "")
        {
            case "": said = MapMusic.Describe(); break;
            case "tones": said = MapMusic.TestTones(Seconds(1, 8f, 1f, 60f), Seconds(2, 20f, 3f, 120f), Seconds(3, 5f, 0f, 120f)); break;
            case "off": said = MapMusic.TestOff(); break;
            case "start": said = MapMusic.TestStart(); break;
            case "pause": case "unpause": said = MapMusic.TestPause(words[0] == "pause"); break;
            case "fault": MapMusic.TestFault(); said = MapMusic.Describe(); break;
            default: said = "say nothing, tones [start s] [piece s] [gap s], off, start, pause, unpause, fault or level [label]"; break;
        }
        MapApi.Log($"map music{(rest.Length > 0 ? " " + rest : "")}: {said}");
    }

    /// <summary>
    /// <c>map sharp</c>: how many of the map's textures are at their best step. <c>off</c> leaves them to the engine, as before
    /// v4.1.0, for the map that is up and every later one; <c>on</c> asks for them again. <c>list</c>: the engine's texture memory and
    /// the map's 40 largest textures (or n). <c>look</c>: a picture from the nearest seat, turned to a place in the map root's own space.
    /// </summary>
    private static void Sharp(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (words.Length > 0 ? words[0] : "")
        {
            case "": MapApi.Log($"map sharp: {MapSharp.Describe()}"); break;
            case "off": case "on": MapApi.Log($"map sharp {words[0]}: {MapSharp.Test(words[0] == "off")}"); break;
            case "list":
                int most = words.Length > 1 && int.TryParse(words[1], out int n) ? n : 40, said = 0;
                foreach (string l in MapSharp.Lines(most)) { MapApi.Log($"map sharp list: {l}"); said++; }
                MapApi.Log($"map sharp list: {said - 1} textures listed");
                break;
            case "look":
                var at = new float[4];
                bool ok = words.Length >= 5;
                for (int i = 0; ok && i < words.Length - 2 && i < 4; i++) ok = float.TryParse(words[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out at[i]);
                if (ok) Begin("sharp look", Look(words[1], new Vector3(at[0], at[1], at[2]), at[3]));
                else MapApi.Log("map sharp look: say a label and a place: <label> <x> <y> <z> [lens in degrees]");
                break;
            default: MapApi.Log("map sharp: say nothing, off, on, list [n] or look <label> <x> <y> <z> [lens]"); break;
        }
    }

    /// <summary>The eye of the seat nearest to that place, turned to it. The lens stays the seat's own unless told: a narrow one makes the engine load finer steps.</summary>
    private static IEnumerator Look(string label, Vector3 place, float lens)
    {
        var cam = Camera.main;
        var root = MapLoader.TestRoot;
        if (cam == null || root == null) { MapApi.Log($"map sharp look {label}: {(cam == null ? "no Main Camera" : "no map is live")}"); yield break; }
        Vector3 to = root.TransformPoint(place);
        var eyes = SeatPoses().FindAll(p => p.Name.EndsWith("-eye", StringComparison.Ordinal));
        if (eyes.Count == 0) { MapApi.Log($"map sharp look {label}: no seat"); yield break; }
        eyes.Sort((a, b) => (a.Pos - to).sqrMagnitude.CompareTo((b.Pos - to).sqrMagnitude));
        var (name, pos, _, fov, near) = eyes[0];
        float fovWas = cam.fieldOfView, nearWas = cam.nearClipPlane;
        _undo = TakeCamera(cam);
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(to - pos));
        cam.fieldOfView = lens > 1f ? lens : fov > 1f ? fov : fovWas;
        cam.nearClipPlane = near > 0f ? near : nearWas;
        // Six ticks (1.5 s): the exposure, the temporal effects, and any step the engine still loads.
        for (int i = 0; i < 6; i++) yield return null;
        string file = Shot(label);
        ScreenCapture.CaptureScreenshot(file);
        yield return null; yield return null;
        MapApi.Log($"map sharp look {label}: from {name}, {(to - pos).magnitude.ToString("F1", CultureInfo.InvariantCulture)} m away, lens {cam.fieldOfView.ToString("F0", CultureInfo.InvariantCulture)} -> {file}");
        _undo();
        _undo = null;
    }

    private static void Tier(string t)
    {
        if (t == "medium") t = "med";
        if (t != "auto" && t != "low" && t != "med" && t != "high") { MapApi.Log("map tier: say auto, low, med or high"); return; }
        if (MapLoader.TestTier(t, out string said)) { MapApi.Log($"map tier {t}: {said}"); return; }
        MapApi.Log($"map tier {t}: the loader has no test part yet; the spike's tier instead");
        MapSpike.Run($"tier {t}");
    }

    private static void Cycle(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 1 || !int.TryParse(words[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 1 || n > 50)
        {
            MapApi.Log("map cycle: say how many times (1-50), and optionally a map's ID");
            return;
        }
        string id = words.Length > 1 ? words[1] : MapSync.Live ?? (MapSync.Picked != MapApi.StockId && MapSync.Picked != MapApi.RandomId ? MapSync.Picked : null);
        if (id == null) { MapApi.Log("map cycle: no map is live or picked; say which"); return; }
        if (!MapRegistry.TryGet(id, out _, out string why)) { MapApi.Log($"map cycle {id}: refused: {why}"); return; }
        if (!MapLoader.TestCan) { MapApi.Log("map cycle: the loader is not in this build"); return; }
        Begin("cycle", Cycles(n, id));
    }

    // ------------------------------------------------------------------ jobs: one at a time, stepped at 4 Hz

    /// <summary>Start a job, or queue it behind the one running: a driver's "seats" then "perf" both run, in that order.</summary>
    private static void Begin(string name, IEnumerator job)
    {
        if (_job == null) { _job = job; _jobName = name; return; }
        if (_queued.Count >= MaxQueued) { MapApi.Log($"map {name}: refused: {_queued.Count} job(s) already wait behind '{_jobName}'"); return; }
        _queued.Enqueue((name, job));
        MapApi.Log($"map {name}: queued, it starts when '{_jobName}' ends ({_queued.Count} waiting)");
    }

    /// <summary>Four times a second, from MapRegistry's tick (so it runs with no maps installed too).</summary>
    internal static void Step()
    {
        if (_job == null) return;
        if (!Fair.TestsAllowed) { MapApi.Log($"map {_jobName}: stopped, no longer in the test harness"); Abandon(); return; }
        bool more;
        try { more = _job.MoveNext(); }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"{MapApi.Tag} map {_jobName} failed: {e.GetType().Name}: {e.Message}");
            Stop();
            Next();
            return;
        }
        if (!more) { _job = null; _jobName = null; _undo = null; Next(); }
    }

    /// <summary>The next queued job, if any, starts at the next step.</summary>
    private static void Next()
    {
        if (_job != null || _queued.Count == 0) return;
        (_jobName, _job) = _queued.Dequeue();
        MapApi.Log($"map {_jobName}: starting (it was queued)");
    }

    /// <summary>Stop the running job and every queued one, and put back whatever the running one changed (vsync, the camera).</summary>
    internal static void Abandon()
    {
        if (_queued.Count > 0) MapApi.Log($"map: {_queued.Count} queued job(s) dropped");
        _queued.Clear();
        Stop();
    }

    /// <summary>Stop the running job only and put back what it changed.</summary>
    private static void Stop()
    {
        var undo = _undo;
        _job = null;
        _jobName = null;
        _undo = null;
        try { undo?.Invoke(); }
        catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} could not put back after a job: {e.Message}"); }
    }

    // ------------------------------------------------------------------ perf (design §6.1, without ProfilerRecorder)

    private static void Perf(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 1 || !int.TryParse(words[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames) || frames < 30 || frames > 20000)
        {
            MapApi.Log("map perf: say how many frames (30-20000), and optionally a label");
            return;
        }
        Begin("perf", Measure(frames, words.Length > 1 ? words[1] : "now"));
    }

    private static IEnumerator Measure(int frames, string label)
    {
        // Test copies only (the driver's gate): no vsync and no frame cap, so the number is what the PC
        // can draw, not the monitor's rate. Put back at the end, or when the job is abandoned.
        int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
        _undo = () => { QualitySettings.vSyncCount = vsync; Application.targetFrameRate = target; };
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return null; // a quarter second for the change to take

        var before = Memory();
        int f0 = Time.frameCount;
        float t0 = Time.realtimeSinceStartup;
        float worst = 0f;
        int samples = 0;
        while (Time.frameCount - f0 < frames && Time.realtimeSinceStartup - t0 < 120f)
        {
            // One frame's time per tick: a sampled worst, not every frame's, but spikes that last show.
            worst = Math.Max(worst, Time.unscaledDeltaTime);
            samples++;
            yield return null;
        }
        int counted = Time.frameCount - f0;
        float secs = Time.realtimeSinceStartup - t0;
        var after = Memory();
        var (visible, total, tris) = Drawn();
        _undo();
        _undo = null;

        float fps = secs > 0f ? counted / secs : 0f;
        float ms = counted > 0 ? secs * 1000f / counted : 0f;
        // One line of key=value for maps-perf.ps1, then nothing else: the kit reads this line only.
        MapApi.Log(string.Format(CultureInfo.InvariantCulture,
            "map perf result label={0} frames={1} secs={2:F2} fps={3:F1} ms={4:F2} worst={5:F1} samples={6} " +
            "used={7:F1} usedDelta={8:F1} reserved={9:F1} private={10:F1} ws={11:F1} gc={12:F1} " +
            "visible={13} renderers={14} tris={15} q={16} live={17} vsyncWas={18} targetWas={19}",
            label, counted, secs, fps, ms, worst * 1000f, samples,
            after.Used, after.Used - before.Used, after.Reserved, after.Private, after.WorkingSet, after.Gc,
            visible, total, tris, QualitySettings.GetQualityLevel(), MapSync.Live ?? MapApi.StockId, vsync, target));
    }

    private struct Mem { internal double Used, Reserved, Private, WorkingSet, Gc; }

    /// <summary>Memory in MB. Profiler's two totals work in a release player (spike P14); a failed read is -1.</summary>
    private static Mem Memory()
    {
        const double MB = 1048576.0;
        var m = new Mem { Used = -1, Reserved = -1, Private = -1, WorkingSet = -1 };
        try { m.Used = ProfilerUsed() / MB; m.Reserved = ProfilerReserved() / MB; } catch { }
        try
        {
            using var p = Process.GetCurrentProcess();
            m.Private = p.PrivateMemorySize64 / MB;
            m.WorkingSet = p.WorkingSet64 / MB;
        }
        catch { }
        m.Gc = GC.GetTotalMemory(false) / MB;
        return m;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long ProfilerUsed() => Profiler.GetTotalAllocatedMemoryLong();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long ProfilerReserved() => Profiler.GetTotalReservedMemoryLong();

    /// <summary>
    /// The renderers some camera drew last frame, of all active ones, and their triangles: the stand-in
    /// for draw calls, which no counter in the game can read. Static-batched renderers count only their
    /// own sub-meshes of the combined mesh. -1 for a part the engine refused.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (int Visible, int Total, long Tris) Drawn()
    {
        int visible = 0, total = 0;
        long tris = 0;
        try
        {
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                total++;
                if (!r.isVisible) continue;
                visible++;
                if (tris >= 0) tris = AddTris(r, tris);
            }
        }
        catch { return (visible, total, -1); }
        return (visible, total, tris);
    }

    private static long AddTris(Renderer r, long tris)
    {
        try
        {
            Mesh mesh = null;
            int first = 0, count;
            var mr = r.TryCast<MeshRenderer>();
            if (mr != null)
            {
                var mf = r.GetComponent<MeshFilter>();
                mesh = mf != null ? mf.sharedMesh : null;
                if (mr.isPartOfStaticBatch) first = mr.subMeshStartIndex;
            }
            else
            {
                var smr = r.TryCast<SkinnedMeshRenderer>();
                mesh = smr != null ? smr.sharedMesh : null;
            }
            if (mesh == null) return tris;
            count = Math.Min(r.sharedMaterials.Length, mesh.subMeshCount - first);
            for (int i = 0; i < count; i++) tris += mesh.GetIndexCount(first + i) / 3;
            return tris;
        }
        catch { return -1; }
    }

    // ------------------------------------------------------------------ cycle (design §6.1, §6.3 "memory does not keep growing")

    private static IEnumerator Cycles(int n, string id)
    {
        var start = Memory();
        MapApi.Log(string.Format(CultureInfo.InvariantCulture, "map cycle {0} x{1}: start used {2:F1} MB, private {3:F1} MB", id, n, start.Used, start.Private));
        for (int i = 1; i <= n; i++)
        {
            if (!MapLoader.TestLoadHere(id, out string said)) { MapApi.Log($"map cycle {i}/{n}: load refused: {said}"); yield break; }
            foreach (var w in Settle(60f)) yield return w;
            var loaded = Memory();
            if (!MapLoader.TestUnloadHere(out said)) { MapApi.Log($"map cycle {i}/{n}: unload refused: {said}"); yield break; }
            foreach (var w in Settle(60f)) yield return w;
            var after = Memory();
            MapApi.Log(string.Format(CultureInfo.InvariantCulture,
                "map cycle result i={0} n={1} id={2} loadedUsed={3:F1} used={4:F1} usedDelta={5:F1} private={6:F1} privateDelta={7:F1}",
                i, n, id, loaded.Used, after.Used, after.Used - start.Used, after.Private, after.Private - start.Private));
        }
        MapApi.Log($"map cycle {id}: done");
    }

    /// <summary>Wait for the loader to finish (at most <paramref name="timeout"/> s), then 3 s more for the frame to calm.</summary>
    private static IEnumerable<object> Settle(float timeout)
    {
        float until = Time.realtimeSinceStartup + timeout;
        while (MapLoader.TestBusy && Time.realtimeSinceStartup < until) yield return null;
        if (MapLoader.TestBusy) MapApi.Log($"map cycle: the loader was still busy after {timeout:0} s ({MapLoader.State})");
        float calm = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < calm) yield return null;
    }

    // ------------------------------------------------------------------ seats (design §6.1: every seat's view and the waiting camera)

    private static readonly Vector3 WaitingAt = new(9.19f, 2.27f, -9.33f); // the Underground's WaitingCamera (spike-results.md), yaw 90

    private static IEnumerator Seats(string label)
    {
        var cam = Camera.main;
        if (cam == null) { MapApi.Log("map seats: no Main Camera"); yield break; }
        var poses = SeatPoses();
        if (poses.Count == 0) { MapApi.Log("map seats: no seat cameras found (not at a table?)"); yield break; }

        float fovWas = cam.fieldOfView, nearWas = cam.nearClipPlane;
        _undo = TakeCamera(cam);

        foreach (var (name, pos, rot, fov, near) in poses)
        {
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov > 1f ? fov : fovWas;
            cam.nearClipPlane = near > 0f ? near : nearWas;
            // Three ticks (0.75 s) for the automatic exposure and the temporal effects to settle.
            yield return null; yield return null; yield return null;
            string file = Shot($"{label}-{name}");
            ScreenCapture.CaptureScreenshot(file);
            yield return null;
            MapApi.Log($"map seats: {name} at ({pos.x:F2}, {pos.y:F2}, {pos.z:F2}) yaw {rot.eulerAngles.y:F0}" +
                       $"{(near > 0f ? $", near clip {near:F2} m" : "")} -> {file}");
        }
        _undo();
        _undo = null;
        MapApi.Log($"map seats: {poses.Count} shots, the camera is the brain's again");
    }

    /// <summary>How far the tag shots look up from a player's eye, in degrees: the tags across the table are whole then.</summary>
    private const float TagShotsUp = 12f;

    /// <summary>
    /// From every player's eye, or the first few, two shots half a second apart: the name tags with the map's shade, and
    /// the game's bare ones. On a bar without a map the two are the same.
    /// </summary>
    private static IEnumerator TagShots(string label, int seats)
    {
        var cam = Camera.main;
        var poses = cam == null ? null : SeatPoses().FindAll(p => p.Name.EndsWith("-eye", StringComparison.Ordinal));
        if (poses == null || poses.Count == 0) { MapApi.Log($"map tags shots {label}: no seat to look from (not at a table?)"); yield break; }
        if (poses.Count > seats) poses.RemoveRange(seats, poses.Count - seats);

        float fovWas = cam.fieldOfView;
        var camera = TakeCamera(cam);
        _undo = () => { MapTags.Pause(false); camera(); };
        foreach (var (name, pos, rot, fov, near) in poses)
        {
            cam.transform.SetPositionAndRotation(pos, rot * Quaternion.Euler(-TagShotsUp, 0f, 0f));
            cam.fieldOfView = fov > 1f ? fov : fovWas;
            cam.nearClipPlane = near;
            yield return null; yield return null; yield return null;
            foreach (string how in new[] { "shade", "bare" })
            {
                MapTags.Pause(how == "bare");
                yield return null;
                MapApi.Log($"map tags shots {label} {name} {how}: {TagPlaces(cam)}");
                ScreenCapture.CaptureScreenshot(Shot($"{label}-{name}-{how}"));
                yield return null;
            }
            MapTags.Pause(false);
        }
        _undo();
        _undo = null;
        MapApi.Log($"map tags shots {label}: {poses.Count} pairs, the shade is on and the camera is the brain's again");
    }

    /// <summary>
    /// Where the lines and signs of every showing tag are in the picture, in pixels from its left and top: left, top,
    /// right, bottom. A tag that something else hides is among them too.
    /// </summary>
    private static string TagPlaces(Camera cam)
    {
        var places = new List<string>();
        foreach (var p in MapChairs.Characters(SceneManager.GetActiveScene()))
        {
            var top = p.NameText != null ? p.NameText.transform.parent : null;
            if (top == null || !top.gameObject.activeInHierarchy) continue;
            foreach (var part in top.GetComponentsInChildren<Renderer>(false))
            {
                var text = part.GetComponent<TMP_Text>();
                var sign = text == null ? part.TryCast<SpriteRenderer>() : null;
                if (!part.enabled || (text == null && (sign == null || sign.sprite == null))) continue;
                var b = text != null ? text.textBounds : sign.sprite.bounds;
                if (b.max.x <= b.min.x) continue;   // empty
                float left = float.MaxValue, bottom = float.MaxValue, right = float.MinValue, high = float.MinValue;
                bool ahead = true;
                for (int i = 0; i < 4 && ahead; i++)
                {
                    var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                    var drawn = cam.WorldToScreenPoint(part.transform.TransformPoint(corner));
                    ahead = drawn.z > 0f;
                    var at = InPicture(cam, new Vector2(drawn.x, drawn.y));
                    left = MathF.Min(left, at.x);
                    right = MathF.Max(right, at.x);
                    bottom = MathF.Min(bottom, at.y);
                    high = MathF.Max(high, at.y);
                }
                // Only what touches the picture: far outside of it the bent places mean nothing.
                if (ahead && right > 0f && left < Screen.width && high > 0f && bottom < Screen.height)
                    places.Add($"{p.transform.name}/{part.name} {left:0} {Screen.height - high:0} {right:0} {Screen.height - bottom:0}");
            }
        }
        return places.Count > 0 ? string.Join("; ", places) : "none";
    }

    /// <summary>
    /// Where a point the camera draws ends up in the finished picture. The game's graphics option "Panini projection"
    /// bends the picture at the end, and the game itself only knows the way back, from a finished point to the drawn one:
    /// a few steps along that lead there.
    /// </summary>
    private static Vector2 InPicture(Camera cam, Vector2 drawn)
    {
        var at = drawn;
        for (int i = 0; i < 12 && PaniniProjectionMath.TrySourcePixel(cam, at, out var source); i++) at += drawn - source;
        return at;
    }

    /// <summary>
    /// What the shade costs. It goes off and on every quarter of a second, the frames in between are timed, and each time
    /// is compared with its neighbour's, so whatever else the PC is doing slows both alike.
    /// </summary>
    private static IEnumerator TagCost(string label)
    {
        const int pairs = 60;
        var ours = new List<Renderer>();
        foreach (var p in MapChairs.Characters(SceneManager.GetActiveScene()))
        {
            var top = p.NameText != null ? p.NameText.transform.parent : null;
            if (top == null) continue;
            foreach (var r in top.GetComponentsInChildren<Renderer>(true)) if (r.name == MapTags.ShadeName) ours.Add(r);
        }
        if (ours.Count == 0) { MapApi.Log($"map tags cost {label}: no shade to time"); yield break; }

        void Show(bool on) { foreach (var r in ours) if (r != null) r.enabled = on; }
        int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
        _undo = () => { Show(true); QualitySettings.vSyncCount = vsync; Application.targetFrameRate = target; };
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        yield return null; yield return null;

        List<float> with = new(), without = new(), more = new();
        for (int pair = 0; pair < pairs; pair++)
        {
            for (int half = 0; half < 2; half++)
            {
                bool on = (pair + half) % 2 == 0;   // on off, off on, and so on: a slow change hits both alike too
                Show(on);
                int frame = Time.frameCount;
                float since = Time.realtimeSinceStartup;
                yield return null;
                (on ? with : without).Add((Time.realtimeSinceStartup - since) * 1000f / Math.Max(1, Time.frameCount - frame));
            }
            more.Add(with[pair] - without[pair]);
        }
        _undo();
        _undo = null;
        foreach (var times in new[] { with, without, more }) times.Sort();
        var (pass, search) = MapTags.Timed();
        MapApi.Log(string.Format(CultureInfo.InvariantCulture,
            "map tags cost {0}: a frame takes {1:0.000} ms with the shade and {2:0.000} without, {3:0.000} more in the middle of {4} pairs, half of them between {5:0.000} and {6:0.000}; " +
            "a pass over the tags takes {7:0.000} ms, four a second; a search for players of its own would take {8:0.000}",
            label, with[pairs / 2], without[pairs / 2], more[pairs / 2], pairs, more[pairs / 4], more[pairs * 3 / 4], pass, search));
    }

    /// <summary>
    /// How far in front of a seated player's eye the eye shots start drawing. The head camera sits inside
    /// the head, and only the local player's own head is hidden from it, so at the default near clip
    /// every other seat's shot was skin or hair. 0.3 m clears a head and a hat brim; the table is further.
    /// </summary>
    private const float EyeNearClip = 0.3f;

    /// <summary>
    /// Per seat, by the seat number the game carries: its fixed camera (the slot's own, the one the game
    /// cuts to when that seat wins: the player and the map behind them), then the player's eye (the head
    /// camera with the near clip pushed past the head: what that player sees of the map). Then the
    /// waiting camera (its own if the scene has it, else the Underground's pose).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<(string Name, Vector3 Pos, Quaternion Rot, float Fov, float Near)> SeatPoses()
    {
        var poses = new List<(string, Vector3, Quaternion, float, float)>();
        var m = Manager.Instance;
        int at = 0;
        foreach (var p in Dev.TablePlayers())
        {
            at++;
            if (p == null) continue;
            int number = p.Slot;
            string name = $"seat{(number >= 0 ? number + 1 : at)}";

            var slot = number >= 0 ? BaseTable.SeatOf(m, number)?.GetComponent<Slot>() : null;
            var fixedCam = slot != null ? slot.Cameraa : null;
            if (fixedCam != null)
            {
                var fv = fixedCam.GetComponentInChildren<CinemachineVirtualCamera>(true);
                var ft = fv != null ? fv.transform : fixedCam.transform;
                poses.Add(($"{name}-fixed", ft.position, ft.rotation, fv != null ? fv.m_Lens.FieldOfView : 0f, 0f));
            }

            var eye = p.GetComponentInChildren<CinemachineVirtualCamera>(true);
            if (eye != null)
                poses.Add(($"{name}-eye", eye.transform.position, eye.transform.rotation, eye.m_Lens.FieldOfView, EyeNearClip));
        }
        CinemachineVirtualCamera waiting = null;
        foreach (var v in Object.FindObjectsOfType<CinemachineVirtualCamera>(true))
            if (v != null && v.name == "WaitingCamera") { waiting = v; break; }
        poses.Add(waiting != null
            ? ("waiting", waiting.transform.position, waiting.transform.rotation, waiting.m_Lens.FieldOfView, 0f)
            : ("waiting", WaitingAt, Quaternion.Euler(0f, 90f, 0f), 0f, 0f));
        return poses;
    }

    /// <summary>The main camera off its Cinemachine brain; what is returned puts it back as it was.</summary>
    private static Action TakeCamera(Camera cam)
    {
        var brain = cam.GetComponent<CinemachineBrain>();
        bool on = brain != null && brain.enabled;
        Vector3 pos = cam.transform.position;
        Quaternion rot = cam.transform.rotation;
        float fov = cam.fieldOfView, near = cam.nearClipPlane;
        if (brain != null) brain.enabled = false;
        return () =>
        {
            if (cam == null) return;
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
            cam.nearClipPlane = near;
            if (brain != null) brain.enabled = on;
        };
    }

    // ------------------------------------------------------------------ pano (the whole room, every way a player can look)

    /// <summary>In the map root's own space: over the table's centre, and low beside it as a dead player's camera lies.</summary>
    private static readonly (string Name, Vector3 At)[] PanoFrom = { ("centre", new(0f, 1.35f, 0f)), ("low", new(1.9f, 0.45f, -1.4f)) };

    /// <summary>Forward is the root's +Z, right its +X. At a 90 degree vertical field of view the middle squares join into a cube.</summary>
    private static readonly (string Name, Vector3 Turn)[] PanoFaces =
    {
        ("forward", new(0f, 0f, 0f)), ("right", new(0f, 90f, 0f)), ("back", new(0f, 180f, 0f)),
        ("left", new(0f, 270f, 0f)), ("up", new(-90f, 0f, 0f)), ("down", new(90f, 0f, 0f)),
    };

    /// <summary>Eight ticks (2 s) a face: an up or down view can be far brighter than the one before it.</summary>
    private const int PanoSettle = 8;

    private static IEnumerator Pano(string label)
    {
        var cam = Camera.main;
        var root = MapLoader.TestRoot;
        if (cam == null || root == null) { MapApi.Log($"map pano: {(cam == null ? "no Main Camera" : "no map is live")}"); yield break; }
        if (label.Length == 0) label = MapLoader.TestRootId;

        var drawn = new List<Renderer>();
        var canvases = new List<Canvas>();
        var camera = TakeCamera(cam);
        _undo = () =>
        {
            foreach (var r in drawn) if (r != null) r.forceRenderingOff = false;
            foreach (var c in canvases) if (c != null) c.enabled = true;
            camera();
        };

        int shots = 0;
        foreach (var (from, at) in PanoFrom)
            foreach (var (face, turn) in PanoFaces)
            {
                for (int i = 0; i < PanoSettle; i++)
                {
                    if (cam == null || root == null) { _undo(); MapApi.Log($"map pano {label}: stopped after {shots} shots, the map or the camera is gone"); yield break; }
                    // Every tick: the game deals new parts and opens new panels while this runs.
                    HideTheRest(root, drawn, canvases);
                    cam.transform.SetPositionAndRotation(root.TransformPoint(at), root.rotation * Quaternion.Euler(turn));
                    cam.fieldOfView = 90f;
                    yield return null;
                }
                string file = Shot($"{label}-{from}-{face}");
                ScreenCapture.CaptureScreenshot(file);
                yield return null;
                shots++;
                MapApi.Log($"map pano: {label} {from} {face} -> {file}");
            }
        _undo();
        _undo = null;
        MapApi.Log($"map pano {label}: {shots} shots, {drawn.Count} renderer(s) and {canvases.Count} canvas(es) were hidden and are back, the camera is the brain's again");
    }

    /// <summary>
    /// Everything the map did not bring out of the picture: the seated characters (with the chairs they carry),
    /// their name plates, the game's signs and cards, and every canvas. Each is noted once so it can be put back.
    /// Renderers go through forceRenderingOff, which the game never sets: whatever it switches on or off
    /// meanwhile keeps its own value.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HideTheRest(Transform root, List<Renderer> drawn, List<Canvas> canvases)
    {
        void Off(IEnumerable<Renderer> parts)
        {
            foreach (var r in parts)
                if (r != null && !r.forceRenderingOff && !r.transform.IsChildOf(root)) { r.forceRenderingOff = true; drawn.Add(r); }
        }
        Off(Object.FindObjectsOfType<Renderer>());
        // The search leaves the bots' badges beside their names on screen, so the plates and the players are walked too.
        foreach (var p in Dev.TablePlayers()) Off(p.GetComponentsInChildren<Renderer>(true));
        var plates = Manager.Instance != null ? Manager.Instance.NameTexts : null;
        for (int i = 0; plates != null && i < plates.Count; i++)
            if (plates[i] != null) Off(plates[i].GetComponentsInChildren<Renderer>(true));
        foreach (var c in Object.FindObjectsOfType<Canvas>())
            if (c != null && c.enabled) { c.enabled = false; canvases.Add(c); }
    }

    private static string Shot(string name)
    {
        string role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE") ?? "game";
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "mmshots");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{role}-map-{name}.png");
    }
}

// ---------------------------------------------------------------------- the loader's and picker's test parts
//
// Declared here so the driver builds on its own; filled by MapLoader.cs and MapPicker.cs. A part nobody
// fills is compiled out, and its wrapper answers "not in this build". Each Part sets done = true when it
// handled the line, and said = what to log.

internal static partial class MapLoader
{
    /// <summary>what: "bar" (hide the base bar only), "all" (the bar and the map: characters and UI only), "show" (put everything back).</summary>
    static partial void TestHidePart(string what, ref bool done, ref string said);
    /// <summary>Load a map into the running match now, over the base bar (A/B at the same moment of play).</summary>
    static partial void TestLoadHerePart(string id, ref bool done, ref string said);
    /// <summary>Unload whatever map is loaded and put the bar back.</summary>
    static partial void TestUnloadHerePart(ref bool done, ref string said);
    /// <summary>Force a tier: auto, low, med or high.</summary>
    static partial void TestTierPart(string tier, ref bool done, ref string said);
    /// <summary>The loader's step, tier and hidden counts for <c>map state</c>.</summary>
    static partial void TestStatePart(ref string said);
    /// <summary>True while a load or unload is under way (cycle waits on it).</summary>
    static partial void TestBusyPart(ref bool busy, ref bool known);
    /// <summary>Read native animation/particle state without changing playback.</summary>
    static partial void TestLifePart(ref string said);

    internal static bool TestHide(string what, out string said) { bool done = false; string s = null; TestHidePart(what, ref done, ref s); said = s; return done; }
    internal static bool TestLoadHere(string id, out string said) { bool done = false; string s = null; TestLoadHerePart(id, ref done, ref s); said = s; return done; }
    internal static bool TestUnloadHere(out string said) { bool done = false; string s = null; TestUnloadHerePart(ref done, ref s); said = s; return done; }
    internal static bool TestTier(string tier, out string said) { bool done = false; string s = null; TestTierPart(tier, ref done, ref s); said = s; return done; }
    internal static string TestState() { string s = null; TestStatePart(ref s); return s; }
    internal static string TestLife() { string s = null; TestLifePart(ref s); return s ?? "not in this build"; }

    internal static bool TestBusy { get { bool busy = false, known = false; TestBusyPart(ref busy, ref known); return busy; } }

    /// <summary>The live map's root and ID (<c>map pano</c>), or null.</summary>
    internal static Transform TestRoot => Showing && _load.Root != null ? _load.Root.transform : null;
    internal static string TestRootId => _load?.Id;

    /// <summary>The loader filled its test parts (cycle needs load, unload and busy).</summary>
    internal static bool TestCan { get { bool busy = false, known = false; TestBusyPart(ref busy, ref known); return known; } }
}

internal static partial class MapPicker
{
    /// <summary>Press the lobby strip's arrows until it shows <paramref name="id"/>; done = false when the strip is not up.</summary>
    static partial void TestPressPart(string id, ref bool done, ref string said);

    internal static bool TestPress(string id, out string said) { bool done = false; string s = null; TestPressPart(id, ref done, ref s); said = s; return done; }
}
