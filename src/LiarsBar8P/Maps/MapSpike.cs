using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cinemachine;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

/// <summary>
/// The first custom-map spike (design §7.2): a developer-only driver that loads a tiny test map from
/// AssetBundles into a running Underground table and logs everything the map framework needs to know
/// before any real map is built. Nothing here reaches players: every command is refused unless the copy
/// is inside the loopback test harness (<see cref="Fair.TestsAllowed"/>), and nothing runs until a
/// "mapspike" drive line arrives.
///
/// Why it is shaped like this:
/// - The bundles are read from %LOCALAPPDATA%\LiarsBar8P\mapspike\&lt;a|b&gt;\ (with spike.json), so the
///   test needs no change to the game's own files.
/// - The map scene is loaded ADDITIVELY and never made the active scene: the game's code reads the active
///   scene's name ("Game") for the cards' look and more, and SetActiveScene is a stripped icall anyway.
/// - Several calls used here exist in the interop only as "unstripped" wrappers whose native half is
///   resolved on first use (engine report §4). Each of those goes through <see cref="Icall{T}"/>, which
///   reports the first success and the first failure with its own line, so one missing icall is a logged
///   finding rather than a dead spike.
/// - Work that spans frames (bundle opening, scene loading, perf sampling) runs as a plain C# iterator
///   stepped from <see cref="Frame"/>; drive lines that arrive meanwhile wait in a queue, in order.
/// </summary>
internal static class MapSpike
{
    private const string Tag = "[mapspike]";
    private const string BarScene = "Game"; // the Underground, the only base bar the spike knows

    // The Underground's decoration (maps-bars §3, design §1.2). Components are switched off, never roots.
    private static readonly string[] HideRoots =
    {
        "Sahne2", "Point Light (1)", "Point Light (2)", "Point Light (3)", "Point Light (4)", "Point Light (5)",
        "Point Light (6)", "Point Light (7)", "Point Light (8)", "Point Light (9)", "Plane", "Fan", "tavuk_yeni",
        "maymun_unity", "Audio Reverb Zone", "Christmass ", "Hallowen",
    };
    // Mirror scene objects that every peer must keep: all their renderers go (bone-parented props too: the bear's
    // pipe, the horse's knives), and their sound; never the objects. Same as BaseBars.ActorRoots.
    private static readonly string[] ActorRoots = { "bear_yurume", "at" };
    // The key light (also the god-save light) and the devil light: the game switches these itself.
    private static readonly string[] KeepLights = { "Main Spot Light", "Main Spot Light (1)" };

    private static readonly List<string> _queue = new();
    private static IEnumerator _job;
    private static string _jobName;
    private static Loaded _map;
    private static readonly List<AssetBundle> _opening = new();
    private static bool _imageTested;

    private sealed class Loaded
    {
        public string Variant;
        public List<AssetBundle> Bundles = new();
        public Scene Scene;
        public string ScenePath;
        public GameObject Root;
        public Mem Before;
        public LightProbes Ours;
        public LightProbes Merged;
        public bool ProbesReplaced;
    }

    // ---------------------------------------------------------------- entry points

    /// <summary>One "mapspike ..." drive line. Queued, so a line that arrives mid-load waits its turn.</summary>
    internal static void Run(string rest)
    {
        if (!Fair.TestsAllowed)
        {
            Plugin.Log.LogWarning($"{Tag} refused: the map spike works only in the loopback test harness");
            return;
        }
        HookUnityLog();
        string line = (rest ?? "").Trim();
        if (line.Length == 0) { Log("commands: env, load a|b, probes map|merged, apv off|on, volume on|off, audio, particles, quality 0-3, applysettings, perf N [label], tier auto|low|med|high, hide, show, occlusion off|on, lookat <renderer>|off, unload, cycle N"); return; }
        if (_job != null || _queue.Count > 0) Log($"queued '{line}' behind {(_jobName ?? "the queue")}");
        _queue.Add(line);
    }

    /// <summary>Every frame, from ModTicker. Returns at once unless the spike has work.</summary>
    internal static void Frame()
    {
        if (_map != null && _job == null) Watch();
        if (_job == null && _queue.Count == 0) return;
        if (!Fair.TestsAllowed)
        {
            _queue.Clear();
            if (_job != null) { Warn($"{_jobName} stopped: no longer in the test harness"); Abandon(); }
            return;
        }

        if (_job != null)
        {
            bool more;
            try { more = _job.MoveNext(); }
            catch (Exception e)
            {
                Warn($"{_jobName} failed: {e.GetType().Name}: {e.Message}");
                more = false;
                Abandon();
            }
            if (!more) { _job = null; _jobName = null; }
            return;
        }

        string next = _queue[0];
        _queue.RemoveAt(0);
        try { Execute(next); }
        catch (Exception e) { Warn($"'{next}' failed: {e.GetType().Name}: {e.Message}"); }
    }

    private static void Execute(string line)
    {
        int space = line.IndexOf(' ');
        string word = (space < 0 ? line : line.Substring(0, space)).ToLowerInvariant();
        string rest = space < 0 ? "" : line.Substring(space + 1).Trim().ToLowerInvariant();

        switch (word)
        {
            case "env": Env(); break;
            case "load":
                if (rest != "a" && rest != "b") { Warn("load: say 'load a' or 'load b'"); break; }
                Start($"load {rest}", Load(rest));
                break;
            case "probes": Probes(rest); break;
            case "apv": Apv(rest); break;
            case "volume": VolumeSwitch(rest); break;
            case "audio": Audio(); break;
            case "particles": Start("particles", Particles()); break;
            case "quality": Quality(rest); break;
            case "applysettings": Start("applysettings", ApplySettings()); break;
            case "perf":
            {
                string[] parts = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int frames = parts.Length > 0 && int.TryParse(parts[0], out int f) && f > 0 ? f : 300;
                string label = parts.Length > 1 ? parts[1] : (_map != null ? $"map-{_map.Variant}" : "stock");
                Start($"perf {frames}", Perf(frames, label));
                break;
            }
            case "tier": Tier(rest); break;
            case "hide": Hide(); break;
            case "show": Show(); break;
            case "occlusion": Occlusion(rest); break;
            case "lookat": LookAt(rest); break;
            case "unload": Start("unload", Unload(rest)); break;
            case "cycle":
            {
                int n = int.TryParse(rest, out int c) && c > 0 ? Math.Min(c, 20) : 3;
                var steps = new List<string>();
                for (int i = 1; i <= n; i++) { steps.Add("load b"); steps.Add($"unload cycle-{i}/{n}"); }
                steps.Add("_cycleend");
                _cycleDeltas.Clear();
                _queue.InsertRange(0, steps);
                Log($"cycle: {n} loads and unloads of b queued");
                break;
            }
            case "_cycleend":
                Log($"cycle done: Total Used after each unload vs its pre-load (MB): {string.Join(", ", _cycleDeltas.Select(d => d.ToString("F1", CultureInfo.InvariantCulture)))}");
                break;
            default: Warn($"unknown sub-command '{word}'"); break;
        }
    }

    private static void Start(string name, IEnumerator job)
    {
        _job = job;
        _jobName = name;
    }

    // ---------------------------------------------------------------- logging and icalls

    private static void Log(string s) => Plugin.Log.LogInfo($"{Tag} {s}");
    private static void Warn(string s) => Plugin.Log.LogWarning($"{Tag} {s}");

    private static readonly HashSet<string> _icallOk = new();
    private static readonly HashSet<string> _icallFailed = new();

    /// <summary>
    /// One unstripped interop call. Its first success and its first failure each get a line of their own
    /// ("icall X: ok" / "icall X FAILED: ..."), which is the evidence the spike exists to collect; after
    /// that the call stays quiet. A failure returns the fallback, so the caller carries on.
    /// </summary>
    private static T Icall<T>(string what, Func<T> call, T fallback)
    {
        try
        {
            T v = call();
            if (_icallOk.Add(what)) Log($"icall {what}: ok");
            return v;
        }
        catch (Exception e)
        {
            if (_icallFailed.Add(what)) Warn($"icall {what} FAILED: {e.GetType().Name}: {e.Message}");
            return fallback;
        }
    }

    private static void Icall(string what, Action call) => Icall<bool>(what, () => { call(); return true; }, false);

    private static Application.LogCallback _unityLog;
    private static int _unityLines, _unityDropped;
    [ThreadStatic] private static bool _inUnityLog;

    /// <summary>
    /// Unity's own log lines about shader variants and errors go to the spike log as they happen, so a
    /// missing variant is tied to the command that caused it. Player.log is read afterwards as well.
    /// </summary>
    private static void HookUnityLog()
    {
        if (_unityLog != null) return;
        try
        {
            _unityLog = (Action<string, string, LogType>)OnUnityLog;
            Application.add_logMessageReceived(_unityLog);
            Log("Unity log capture on (variant, Shader, not found, error)");
        }
        catch (Exception e) { Warn($"Unity log capture could not start: {e.Message}"); }
    }

    private static void OnUnityLog(string message, string stack, LogType type)
    {
        if (_inUnityLog || message == null || message.Contains(Tag)) return;
        bool wanted = message.IndexOf("variant", StringComparison.OrdinalIgnoreCase) >= 0
                      || message.IndexOf("shader", StringComparison.OrdinalIgnoreCase) >= 0
                      || message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0
                      || message.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!wanted) return;
        _inUnityLog = true;
        try
        {
            if (_unityLines >= 400) { if (_unityDropped++ % 100 == 0) Warn($"unity: {_unityDropped} more lines not copied"); return; }
            _unityLines++;
            string one = message.Replace('\n', ' ').Replace('\r', ' ');
            if (one.Length > 400) one = one.Substring(0, 400) + "...";
            Plugin.Log.LogWarning($"{Tag} unity {type}: {one}");
        }
        catch { }
        finally { _inUnityLog = false; }
    }

    // ---------------------------------------------------------------- paths, spike.json

    private static string Folder(string sub)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "mapspike");
        return sub == null ? root : Path.Combine(root, sub);
    }

    private sealed class Spec
    {
        public string Scene;
        public string Root = "MAP_spike";
        public string ProbesAsset = "LP_spike";
        public Vector3 Origin = new(0.36f, 0.31f, -8.46f);
        public float Yaw = 180f;
        public readonly List<(string File, long Bytes, string Sha)> Files = new();
        public readonly Dictionary<string, (string Shader, string[] Keywords, int Queue)> Materials = new(StringComparer.OrdinalIgnoreCase);
        public string Lightmaps = "?", Probes = "?";
    }

    /// <summary>
    /// spike.json, read leniently: the Unity side's builder is written in parallel, so a field it names a
    /// little differently is looked for under its likely names, and anything missing falls back to the
    /// design's values (root MAP_spike at the Underground's table pose) or to the folder's files.
    /// </summary>
    private static Spec ReadSpec(string dir)
    {
        var spec = new Spec();
        string path = Path.Combine(dir, "spike.json");
        if (File.Exists(path))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var r = doc.RootElement;
                spec.Scene = Str(r, "scene", "scenePath") ?? spec.Scene;
                spec.Root = Str(r, "root", "rootName") ?? spec.Root;
                spec.ProbesAsset = Str(r, "lightProbes", "probesAsset", "lp") ?? spec.ProbesAsset;
                if (Prop(r, out var o, "origin"))
                {
                    if (o.ValueKind == JsonValueKind.Array) spec.Origin = Vec(o, spec.Origin);
                    else if (o.ValueKind == JsonValueKind.Object)
                    {
                        if (Prop(o, out var p, "position", "pos")) spec.Origin = Vec(p, spec.Origin);
                        else spec.Origin = Vec(o, spec.Origin); // the Unity side writes {x, y, z, yaw} flat
                        if (Prop(o, out var y, "yaw", "rotY") && y.TryGetDouble(out double yaw)) spec.Yaw = (float)yaw;
                    }
                }
                if (Prop(r, out var files, "files", "bundles") && files.ValueKind == JsonValueKind.Array)
                    foreach (var f in files.EnumerateArray())
                    {
                        if (f.ValueKind == JsonValueKind.String) { spec.Files.Add((f.GetString(), -1, null)); continue; }
                        string name = Str(f, "name", "file", "path");
                        if (name == null) continue;
                        long bytes = Prop(f, out var b, "bytes", "size") && b.TryGetInt64(out long bb) ? bb : -1;
                        spec.Files.Add((name, bytes, Str(f, "sha256", "sha")));
                    }
                if (Prop(r, out var mats, "materials") && mats.ValueKind == JsonValueKind.Array)
                    foreach (var m in mats.EnumerateArray())
                    {
                        string name = Str(m, "name", "material");
                        if (name == null) continue;
                        string[] kw = Prop(m, out var k, "keywords") && k.ValueKind == JsonValueKind.Array
                            ? k.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()).ToArray()
                            : null;
                        int queue = Prop(m, out var q, "queue", "renderQueue") && q.TryGetInt32(out int qq) ? qq : int.MinValue;
                        spec.Materials[name] = (Str(m, "shader"), kw, queue);
                    }
                if (Prop(r, out var lm, "lightmaps", "lightmapCount")) spec.Lightmaps = lm.ToString();
                if (Prop(r, out var lp, "probes", "probeCount", "lightProbeCount")) spec.Probes = lp.ToString();
                Log($"spike.json: scene '{spec.Scene ?? "?"}', root {spec.Root}, origin {V(spec.Origin)} yaw {spec.Yaw:F1}, {spec.Files.Count} files, {spec.Materials.Count} materials, lightmaps {spec.Lightmaps}, probes {spec.Probes}");
            }
            catch (Exception e) { Warn($"spike.json could not be read ({e.Message}); using the folder's files and the design's values"); }
        }
        else Warn($"no spike.json in {dir}; using the folder's files and the design's values");

        // The Unity side lists every file it wrote, manifests and its own manifest bundle included; only
        // the real bundles are ours to open (the same rule as the folder scan below).
        string folderName = Path.GetFileName(dir);
        spec.Files.RemoveAll(f => !IsOurBundle(f.Item1, folderName));
        if (spec.Files.Count == 0)
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileName(f);
                if (!IsOurBundle(n, folderName)) continue;
                spec.Files.Add((n, -1, null));
            }
        }
        return spec;
    }

    // The never-shipped HDRP shader bundle, Unity's own manifest bundle (named after the build folder),
    // and the text files are not ours to open.
    private static bool IsOurBundle(string n, string folderName)
    {
        string ext = Path.GetExtension(n ?? "").ToLowerInvariant();
        return !string.IsNullOrEmpty(n) && ext != ".json" && ext != ".manifest" && ext != ".txt"
            && !n.Contains("hdrp_excluded") && n != folderName && n != "spike";
    }

    private static bool Prop(JsonElement e, out JsonElement value, params string[] names)
    {
        value = default;
        if (e.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in e.EnumerateObject())
            foreach (string n in names)
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)) { value = p.Value; return true; }
        return false;
    }

    private static string Str(JsonElement e, params string[] names) =>
        Prop(e, out var v, names) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static Vector3 Vec(JsonElement e, Vector3 fallback)
    {
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 3)
            return new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble());
        if (e.ValueKind == JsonValueKind.Object && Prop(e, out var x, "x") && Prop(e, out var y, "y") && Prop(e, out var z, "z"))
            return new Vector3((float)x.GetDouble(), (float)y.GetDouble(), (float)z.GetDouble());
        return fallback;
    }

    private static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "({0:F3}, {1:F3}, {2:F3})", v.x, v.y, v.z);
    private static string F(float f, string fmt = "F2") => f.ToString(fmt, CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- scene helpers

    private static Scene Bar => SceneManager.GetSceneByName(BarScene);

    private static GameObject BarRoot(string name)
    {
        var bar = Bar;
        if (!bar.IsValid() || !bar.isLoaded) return null;
        foreach (var go in bar.GetRootGameObjects())
            if (go != null && go.name == name) return go;
        return null;
    }

    private static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (var c = t; c != null; c = c.parent) parts.Add(c.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    private static IEnumerable<GameObject> AllRoots()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (var go in s.GetRootGameObjects())
                if (go != null) yield return go;
        }
    }

    private static Transform Table()
    {
        var settings = BarRoot("GameSettings (1)");
        return settings != null ? settings.transform.Find("RoundTable (1)") : null;
    }

    private static string Keys(Material m)
    {
        try
        {
            var k = m.shaderKeywords;
            return k == null ? "" : string.Join(",", k.Select(s => s).OrderBy(s => s, StringComparer.Ordinal));
        }
        catch { return "?"; }
    }

    // ---------------------------------------------------------------- memory

    private struct Mem
    {
        public long Used, Reserved, Gfx, Private, Working;
        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "Total Used {0:F1} MB, reserved {1:F1} MB, gfx driver {2:F1} MB, process private {3:F1} MB, working set {4:F1} MB",
            Used / 1048576.0, Reserved / 1048576.0, Gfx / 1048576.0, Private / 1048576.0, Working / 1048576.0);
    }

    private static Mem Snap()
    {
        var m = new Mem
        {
            Used = Icall("Profiler.GetTotalAllocatedMemoryLong", () => Profiler.GetTotalAllocatedMemoryLong(), -1L),
            Reserved = Icall("Profiler.GetTotalReservedMemoryLong", () => Profiler.GetTotalReservedMemoryLong(), -1L),
            Gfx = Icall("Profiler.GetAllocatedMemoryForGraphicsDriver", () => Profiler.GetAllocatedMemoryForGraphicsDriver(), -1L),
        };
        try
        {
            using var p = System.Diagnostics.Process.GetCurrentProcess();
            m.Private = p.PrivateMemorySize64;
            m.Working = p.WorkingSet64;
        }
        catch { }
        return m;
    }

    private static string Delta(Mem a, Mem b) => string.Format(CultureInfo.InvariantCulture,
        "Total Used {0:+0.0;-0.0} MB, process private {1:+0.0;-0.0} MB", (b.Used - a.Used) / 1048576.0, (b.Private - a.Private) / 1048576.0);

    private static int LightmapCount() => Icall("LightmapSettings.lightmaps get", () => LightmapSettings.lightmaps?.Length ?? 0, -1);

    private static string ProbeCounts()
    {
        var lp = Icall("LightmapSettings.lightProbes get", () => LightmapSettings.lightProbes, null);
        if (lp == null) return "no light probes";
        int count = Icall("LightProbes.count", () => lp.count, -1);
        int cells = Icall("LightProbes.cellCount", () => lp.cellCount, -1);
        return $"light probes '{lp.name}' count {count}, cells {cells}";
    }

    // ---------------------------------------------------------------- env

    private static void Env()
    {
        Section("versions", () =>
        {
            Log($"env: Unity {Application.unityVersion}, active scene {SceneManager.GetActiveScene().name}, players {SafeCount(() => GameObject.FindGameObjectsWithTag("Player").Length)}");
            Log($"env: quality {QualitySettings.GetQualityLevel()} of [{string.Join(", ", QualitySettings.names)}]");
            SettingsLine();
            Log($"env: SRP batcher {(GraphicsSettings.useScriptableRenderPipelineBatching ? "on" : "off")}, FrameTimingManager {(FrameTimingManager.IsFeatureEnabled() ? "on" : "off")}");
        });

        Section("shaders", () =>
        {
            Census();
            foreach (var (label, sh) in new[] { ("Lit", _gameLit), ("Unlit", _gameUnlit) })
            {
                if (sh == null) { Log($"env: the game's {label}: not found on any bar material"); continue; }
                int kw = SafeCount(() => (int)sh.keywordSpace.keywordCount);
                var found = Shader.Find(sh.name);
                Log($"env: the game's {label}: '{sh.name}', supported {sh.isSupported}, keywords {kw}, Shader.Find gives the same {(found != null && found.Pointer == sh.Pointer)}, material keyword sets {(_keySets.TryGetValue(sh.name, out var sets) ? sets.Count : 0)}");
            }
            WriteKeySets();
        });

        Section("camera", () =>
        {
            var cam = Camera.main;
            if (cam == null) { Log("env: no Main Camera"); return; }
            var hd = cam.GetComponent<HDAdditionalCameraData>();
            string mask = hd != null ? hd.volumeLayerMask.value.ToString(CultureInfo.InvariantCulture) : "no HD camera data";
            Log($"env: Main Camera '{cam.name}' near {F(cam.nearClipPlane, "F3")}, far {F(cam.farClipPlane, "F1")}, cullingMask {cam.cullingMask}, useOcclusionCulling {cam.useOcclusionCulling}, volume layer mask {mask}");
        });

        Section("volumes", LogVolumes);

        Section("layers", () =>
        {
            var masks = new SortedSet<uint>();
            foreach (var p in GameObject.FindGameObjectsWithTag("Player"))
                foreach (var r in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r != null) masks.Add(r.renderingLayerMask);
            Log($"env: the characters' renderingLayerMask values: {string.Join(", ", masks)}");
            foreach (var light in KeptLights())
            {
                var hd = light.GetComponent<HDAdditionalLightData>();
                Log($"env: kept light {PathOf(light.transform)}: active {light.gameObject.activeInHierarchy}, enabled {light.enabled}, lightlayersMask {(hd != null ? hd.lightlayersMask.ToString() : "no HD data")}");
            }
        });

        Section("audio", () =>
        {
            int n = 0;
            foreach (var root in BarRoots())
                foreach (var a in root.GetComponentsInChildren<AudioSource>(true))
                {
                    if (a == null || n++ >= 80) continue;
                    var g = a.outputAudioMixerGroup;
                    Log($"env: audio {PathOf(a.transform)}: mixer group {(g != null ? g.name : "none")}, playing {a.isPlaying}");
                }
            if (n > 80) Log($"env: audio: {n - 80} more sources not listed");
        });

        Section("lighting", () =>
        {
            Log($"env: lightmaps {LightmapCount()}, mode {Icall("LightmapSettings.lightmapsMode get", () => LightmapSettings.lightmapsMode.ToString(), "?")}, {ProbeCounts()}");
            foreach (var b in ApvParts())
                Log($"env: APV {b.GetIl2CppType().Name} at {PathOf(b.transform)}: enabled {b.enabled}, active {b.gameObject.activeInHierarchy}");
            Log($"env: RenderSettings fog {Icall("RenderSettings.fog get", () => RenderSettings.fog, false)}, ambient {RenderSettings.ambientMode}, skybox {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "none")}");
        });

        Section("cameras", () =>
        {
            foreach (var root in BarRoots())
                foreach (var v in root.GetComponentsInChildren<CinemachineVirtualCamera>(true))
                {
                    if (v == null) continue;
                    string body = StageName(v, CinemachineCore.Stage.Body), aim = StageName(v, CinemachineCore.Stage.Aim);
                    var t = v.transform;
                    Log($"env: vcam {PathOf(t)}: pos {V(t.position)}, yaw {F(t.eulerAngles.y, "F1")}, pitch {F(t.eulerAngles.x, "F1")}, active {v.gameObject.activeInHierarchy}, priority {v.Priority}, Body {body}, Aim {aim}, follow {(v.Follow != null ? v.Follow.name : "-")}, lookAt {(v.LookAt != null ? v.LookAt.name : "-")}, fov {F(v.m_Lens.FieldOfView, "F1")}");
                }
        });

        Section("counters", () =>
        {
            var list = new Il2CppSystem.Collections.Generic.List<ProfilerRecorderHandle>();
            bool ok = Icall("ProfilerRecorderHandle.GetAvailable", () => { ProfilerRecorderHandle.GetAvailable(list); return true; }, false);
            if (!ok) return;
            var lines = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                var d = ProfilerRecorderHandle.GetDescription(list[i]);
                lines.Add($"{d.Category.Name}\t{d.Name}\t{d.UnitType}");
            }
            lines.Sort(StringComparer.Ordinal);
            string file = Path.Combine(Directory.CreateDirectory(Folder(null)).FullName, "mapspike-counters.txt");
            File.WriteAllLines(file, lines);
            Log($"env: {lines.Count} profiler counters written to {file}");
        });
    }

    private static void Section(string what, Action body)
    {
        try { body(); }
        catch (Exception e) { Warn($"env {what} failed: {e.GetType().Name}: {e.Message}"); }
    }

    private static int SafeCount(Func<int> f)
    {
        try { return f(); } catch { return -1; }
    }

    private static string StageName(CinemachineVirtualCamera v, CinemachineCore.Stage stage)
    {
        try
        {
            var c = v.GetCinemachineComponent(stage);
            return c != null ? c.GetIl2CppType().Name : "none";
        }
        catch { return "?"; }
    }

    private static void SettingsLine()
    {
        try
        {
            var rp = QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline;
            var hd = rp != null ? rp.TryCast<HDRenderPipelineAsset>() : null;
            if (hd == null) { Log($"env: pipeline asset {(rp != null ? rp.name : "none")} (not HDRP)"); return; }
            var s = hd.currentPlatformRenderPipelineSettings;
            Log($"env: settings q={QualitySettings.GetQualityLevel()} asset={rp.name} lit={s.supportedLitShaderMode} msaa={s.msaaSampleCount} ssr={s.supportSSR} ssao={s.supportSSAO} vol={s.supportVolumetrics} decals={s.supportDecals} shadowmask={s.supportShadowMask} probes={s.lightProbeSystem} filter={s.hdShadowInitParams.shadowFilteringQuality} color={s.colorBufferFormat} dlss={s.dynamicResolutionSettings.enableDLSS}");
        }
        catch (Exception e) { Warn($"env: settings line failed: {e.Message}"); }
    }

    private static IEnumerable<GameObject> BarRoots()
    {
        var bar = Bar;
        if (!bar.IsValid() || !bar.isLoaded) yield break;
        foreach (var go in bar.GetRootGameObjects())
            if (go != null) yield return go;
    }

    private static IEnumerable<Light> KeptLights()
    {
        foreach (var root in BarRoots())
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (l == null) continue;
                if (KeepLights.Contains(l.name) || PathOf(l.transform).StartsWith("GameSettings (1)/", StringComparison.Ordinal))
                    yield return l;
            }
    }

    private static IEnumerable<MonoBehaviour> ApvParts()
    {
        foreach (var root in BarRoots())
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null) continue;
                string n = b.GetIl2CppType().Name;
                if (n == "ProbeVolume" || n == "ProbeVolumePerSceneData") yield return b;
            }
    }

    private static void LogVolumes()
    {
        foreach (var root in AllRoots())
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
            {
                if (v == null) continue;
                var p = v.sharedProfile;
                var parts = new List<string>();
                if (p != null)
                    for (int i = 0; i < p.components.Count; i++)
                    {
                        var c = p.components[i];
                        if (c == null) continue;
                        parts.Add(Describe(c));
                    }
                Log($"volume {v.gameObject.scene.name}:{PathOf(v.transform)}: priority {F(v.priority, "F0")}, global {v.isGlobal}, on {v.enabled && v.gameObject.activeInHierarchy}, weight {F(v.weight)}, profile {(p != null ? p.name : "none")}: {string.Join("; ", parts)}");
            }

        // The stack Unity keeps for the default camera; HDRP may keep its own per camera, so the per-volume
        // lines above are the evidence and this line is a cross-check.
        try
        {
            var stack = VolumeManager.instance.stack;
            string Of<T>() where T : VolumeComponent
            {
                var c = stack.GetComponent(Il2CppType.Of<T>());
                return c != null ? Describe(c) : "-";
            }
            Log($"volume stack (default): {Of<Exposure>()}; {Of<Fog>()}; {Of<VisualEnvironment>()}");
        }
        catch (Exception e) { Warn($"volume stack could not be read: {e.Message}"); }
    }

    private static string Describe(VolumeComponent c)
    {
        string n = c.GetIl2CppType().Name;
        try
        {
            var e = c.TryCast<Exposure>();
            if (e != null)
                return $"Exposure(active {c.active}, mode {e.mode.value}{(e.mode.overrideState ? "*" : "")}, fixed {F(e.fixedExposure.value)}{(e.fixedExposure.overrideState ? "*" : "")}, compensation {F(e.compensation.value)})";
            var f = c.TryCast<Fog>();
            if (f != null) return $"Fog(active {c.active}, enabled {f.enabled.value}{(f.enabled.overrideState ? "*" : "")})";
            var ve = c.TryCast<VisualEnvironment>();
            if (ve != null) return $"VisualEnvironment(active {c.active}, sky {ve.skyType.value}{(ve.skyType.overrideState ? "*" : "")})";
        }
        catch (Exception ex) { return $"{n}(? {ex.Message})"; }
        return $"{n}({(c.active ? "on" : "off")})";
    }

    // ---------------------------------------------------------------- the game's shaders and keyword sets

    private static Shader _gameLit, _gameUnlit;
    private static readonly Dictionary<string, HashSet<string>> _keySets = new();

    // The common sets the engine report found in the game's own materials (engine §5). The census adds
    // every set actually loaded, so these only matter if the Underground happens to lack one.
    private static readonly string[] KnownLit =
    {
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP_TANGENT_SPACE",
        "_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE",
    };
    private static readonly string[] KnownUnlit =
    {
        "", "_EMISSIVE_COLOR_MAP", "_SURFACE_TYPE_TRANSPARENT",
        "_ADD_PRECOMPUTED_VELOCITY,_ENABLE_FOG_ON_TRANSPARENT,_SURFACE_TYPE_TRANSPARENT",
    };

    private static string Canon(IEnumerable<string> keys) =>
        string.Join(",", keys.Where(k => !string.IsNullOrEmpty(k)).Distinct().OrderBy(k => k, StringComparer.Ordinal));

    /// <summary>
    /// The game's own HDRP/Lit and HDRP/Unlit, taken from a bar material rather than Shader.Find (a
    /// variant-A bundle carries a second shader of the same name), and every keyword set the game's loaded
    /// materials use with them: route B may only ask for variants the game compiled.
    /// Run before any of our bundles is open, so every material it sees is the game's.
    /// </summary>
    private static void Census()
    {
        if (_map != null && _gameLit != null) return; // our materials are loaded now; keep the clean census
        _gameLit = null; _gameUnlit = null;
        foreach (var root in BarRoots())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    var sh = m != null ? m.shader : null;
                    if (sh == null) continue;
                    if (_gameLit == null && sh.name == "HDRP/Lit") _gameLit = sh;
                    if (_gameUnlit == null && sh.name == "HDRP/Unlit") _gameUnlit = sh;
                }
                if (_gameLit != null && _gameUnlit != null) break;
            }
        _keySets.Clear();
        _keySets["HDRP/Lit"] = new HashSet<string>(KnownLit);
        _keySets["HDRP/Unlit"] = new HashSet<string>(KnownUnlit);
        foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
        {
            var sh = m != null ? m.shader : null;
            if (sh == null) continue;
            bool lit = _gameLit != null && sh.Pointer == _gameLit.Pointer;
            bool unlit = _gameUnlit != null && sh.Pointer == _gameUnlit.Pointer;
            if (!lit && !unlit) continue;
            _keySets[lit ? "HDRP/Lit" : "HDRP/Unlit"].Add(Canon(m.shaderKeywords));
        }
    }

    private static void WriteKeySets()
    {
        try
        {
            var lines = _keySets.SelectMany(kv => kv.Value.OrderBy(s => s, StringComparer.Ordinal).Select(s => $"{kv.Key}\t{s}")).ToList();
            string file = Path.Combine(Directory.CreateDirectory(Folder(null)).FullName, "mapspike-keysets.txt");
            File.WriteAllLines(file, lines);
            Log($"env: {lines.Count} game material keyword sets written to {file}");
        }
        catch (Exception e) { Warn($"keyword sets not written: {e.Message}"); }
    }

    /// <summary>
    /// The keyword set to give a re-pointed material: its own if the game has it; otherwise the largest set
    /// of the game's that it contains (a feature dropped, never a variant invented); otherwise the game's set
    /// that shares the most with it.
    /// </summary>
    private static (string Set, string Note) PickSet(string shader, string[] wanted)
    {
        string want = Canon(wanted ?? Array.Empty<string>());
        if (!_keySets.TryGetValue(shader, out var sets) || sets.Count == 0) return (want, "no census, kept as is");
        if (sets.Contains(want)) return (want, "the game has it");
        var mine = new HashSet<string>(want.Split(',', StringSplitOptions.RemoveEmptyEntries));
        string best = null; int bestScore = -1; bool subset = false;
        foreach (string s in sets)
        {
            var theirs = s.Split(',', StringSplitOptions.RemoveEmptyEntries);
            bool isSubset = theirs.All(mine.Contains);
            int shared = theirs.Count(mine.Contains);
            int score = (isSubset ? 1000 : 0) + shared * 10 - (theirs.Length - shared);
            if (score > bestScore || (score == bestScore && best != null && s.Length < best.Length)) { best = s; bestScore = score; subset = isSubset; }
        }
        var dropped = mine.Where(k => !best.Split(',').Contains(k));
        return (best, subset ? $"trimmed, dropped [{string.Join(",", dropped)}]" : $"replaced by the nearest game set, dropped [{string.Join(",", dropped)}]");
    }

    // ---------------------------------------------------------------- load

    private static IEnumerator Load(string variant)
    {
        if (_map != null) { Warn($"load {variant}: map {_map.Variant} is still loaded; unload first"); yield break; }
        var bar = Bar;
        if (!bar.IsValid() || !bar.isLoaded) { Warn($"load {variant}: refused: the Underground (scene {BarScene}) is not loaded"); yield break; }
        string dir = Folder(variant);
        if (!Directory.Exists(dir)) { Warn($"load {variant}: no folder {dir}"); yield break; }

        var all = System.Diagnostics.Stopwatch.StartNew();
        var spec = ReadSpec(dir);
        ImageTest();

        var before = Snap();
        int lightmapsBefore = LightmapCount();
        string probesBefore = ProbeCounts();
        Log($"load {variant}: before: {before}; lightmaps {lightmapsBefore}; {probesBefore}");
        Census();

        // Open: each bundle on its own, timed, with what opening it cost in memory (the pre-open cost).
        _opening.Clear();
        foreach (var (file, bytes, sha) in spec.Files)
        {
            string path = Path.Combine(dir, file);
            if (!File.Exists(path)) { Warn($"load {variant}: {file} is missing"); Abandon(); yield break; }
            var info = new FileInfo(path);
            string shaNote = sha == null ? "no sha in spike.json" : (Sha256(path).Equals(sha, StringComparison.OrdinalIgnoreCase) ? "sha256 matches" : "SHA256 MISMATCH");
            if (bytes >= 0 && bytes != info.Length) shaNote += $", size {info.Length} != {bytes}";
            var m0 = Snap();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var req = AssetBundle.LoadFromFileAsync(path);
            if (req == null) { Warn($"load {variant}: LoadFromFileAsync gave nothing for {file}"); Abandon(); yield break; }
            float t0 = Time.realtimeSinceStartup;
            while (!req.isDone)
            {
                if (Time.realtimeSinceStartup - t0 > 15f) { Warn($"load {variant}: {file} did not open in 15 s"); Abandon(); yield break; }
                yield return null;
            }
            var ab = req.assetBundle;
            if (ab == null) { Warn($"load {variant}: {file} did not open (null bundle)"); Abandon(); yield break; }
            _opening.Add(ab);
            var m1 = Snap();
            Log($"open {file}: {sw.ElapsedMilliseconds} ms, {info.Length} bytes, {shaNote}, scene bundle {ab.isStreamedSceneAssetBundle}, cost {Delta(m0, m1)}");
        }

        // What each bundle holds.
        string scenePath = spec.Scene;
        foreach (var ab in _opening)
        {
            var scenes = Icall("AssetBundle.GetAllScenePaths", () => ab.GetAllScenePaths(), null);
            var names = Icall("AssetBundle.GetAllAssetNames", () => ab.GetAllAssetNames(), null);
            string[] s = scenes != null ? scenes.Select(x => x).ToArray() : Array.Empty<string>();
            string[] n = names != null ? names.Select(x => x).ToArray() : Array.Empty<string>();
            Log($"bundle {ab.name}: scenes [{string.Join(", ", s)}], {n.Length} assets: {string.Join(", ", n.Take(30))}{(n.Length > 30 ? ", ..." : "")}");
            if (scenePath == null && s.Length > 0) scenePath = s[0];
        }
        if (scenePath == null) { Warn($"load {variant}: no scene path in spike.json or any bundle"); Abandon(); yield break; }

        // Materials before the scene, so the scene's renderers pick up the already-fixed instances.
        foreach (var ab in _opening.Where(b => !b.isStreamedSceneAssetBundle))
        {
            var mats = Icall("AssetBundle.LoadAllAssets(Material)", () => ab.LoadAllAssets(Il2CppType.Of<Material>()), null);
            if (mats == null) continue;
            foreach (var o in mats)
            {
                var m = o != null ? o.TryCast<Material>() : null;
                if (m == null) continue;
                if (variant == "b")
                {
                    try { Repoint(m, spec); }
                    catch (Exception e) { Warn($"material {m.name}: re-pointing failed: {e.Message}"); }
                }
                else Log($"material {m.name}: shader {(m.shader != null ? m.shader.name : "none")}, supported {(m.shader != null && m.shader.isSupported)}, keywords [{Keys(m)}], queue {m.renderQueue} (variant A keeps the bundle's shaders)");
            }
        }

        // Our baked probe set, for "probes map".
        LightProbes ours = null;
        foreach (var ab in _opening.Where(b => !b.isStreamedSceneAssetBundle))
        {
            var lps = Icall("AssetBundle.LoadAllAssets(LightProbes)", () => ab.LoadAllAssets(Il2CppType.Of<LightProbes>()), null);
            if (lps == null) continue;
            foreach (var o in lps)
            {
                var lp = o != null ? o.TryCast<LightProbes>() : null;
                if (lp != null && (ours == null || lp.name == spec.ProbesAsset)) ours = lp;
            }
        }
        Log(ours != null ? $"probe asset {ours.name}: count {Icall("LightProbes.count", () => ours.count, -1)}" : $"probe asset {spec.ProbesAsset}: not found in the bundles");

        // The scene, additively. Never SetActiveScene: the game reads the active scene's name.
        var swScene = System.Diagnostics.Stopwatch.StartNew();
        var op = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
        if (op == null) { Warn($"load {variant}: LoadSceneAsync refused '{scenePath}'"); Abandon(); yield break; }
        float ts = Time.realtimeSinceStartup;
        while (!op.isDone)
        {
            if (Time.realtimeSinceStartup - ts > 45f) { Warn($"load {variant}: the scene did not load in 45 s"); Abandon(); yield break; }
            yield return null;
        }
        var scene = SceneManager.GetSceneByPath(scenePath);
        if (!scene.IsValid()) scene = SceneManager.GetSceneByName(Path.GetFileNameWithoutExtension(scenePath));
        if (!scene.IsValid() || !scene.isLoaded) { Warn($"load {variant}: the scene '{scenePath}' is not among the loaded scenes"); Abandon(); yield break; }
        _pendingScene = scene;
        Log($"scene {scene.name} loaded additively in {swScene.ElapsedMilliseconds} ms: {scene.rootCount} roots; active scene still {SceneManager.GetActiveScene().name}");

        GameObject root = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go != null && go.name == spec.Root) root = go;
        if (root == null)
        {
            Warn($"load {variant}: root {spec.Root} not found; roots are [{string.Join(", ", scene.GetRootGameObjects().Select(g => g.name))}]");
            Abandon();
            yield break;
        }
        Log($"root {root.name}: saved {(root.activeSelf ? "ACTIVE (should be inactive)" : "inactive")}, pos {V(root.transform.position)}, yaw {F(root.transform.eulerAngles.y, "F2")}");
        Alignment(root, spec);

        // The swap, in one frame: the bar's decoration off, the tier set, the map on, probes rebuilt.
        Hide();
        root.SetActive(true);
        _map = new Loaded { Variant = variant, Bundles = new List<AssetBundle>(_opening), Scene = scene, ScenePath = scenePath, Root = root, Before = before, Ours = ours };
        _opening.Clear();
        _pendingScene = default;
        ApplyTier();
        try { LightProbes.TetrahedralizeAsync(); Log("TetrahedralizeAsync called"); }
        catch (Exception e) { Warn($"TetrahedralizeAsync failed: {e.Message}"); }

        // Half a second for the probes to rebuild and the renderers to settle.
        float tw = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - tw < 0.5f) yield return null;
        _map.Merged = Icall("LightmapSettings.lightProbes get", () => LightmapSettings.lightProbes, null);
        Log($"after: lightmaps {lightmapsBefore} -> {LightmapCount()} (spike.json says {spec.Lightmaps}); {ProbeCounts()} (before: {probesBefore}; spike.json says {spec.Probes})");
        LogRenderers(root);
        LogTypes(root);
        Log($"active scene: {SceneManager.GetActiveScene().name} ({(SceneManager.GetActiveScene().name == BarScene ? "still the bar, good" : "CHANGED")})");

        // Visibility a second later: the 12 m cube shows whether the bar's occlusion data hides our objects.
        while (Time.realtimeSinceStartup - tw < 1.5f) yield return null;
        LogVisibility(root);
        Log($"load {variant} done in {all.ElapsedMilliseconds} ms; memory {Delta(before, Snap())}");
    }

    private static Scene _pendingScene;

    /// <summary>After a failed or stopped load: whatever was opened goes, and the bar comes back exactly.</summary>
    private static void Abandon()
    {
        try
        {
            if (_map == null)
            {
                if (_pendingScene.IsValid() && _pendingScene.isLoaded) SceneManager.UnloadSceneAsync(_pendingScene);
                foreach (var ab in _opening) if (ab != null) ab.Unload(true);
                if (_opening.Count > 0) Log($"abandoned: {_opening.Count} bundles closed");
                _opening.Clear();
                _pendingScene = default;
                Show();
            }
        }
        catch (Exception e) { Warn($"clean-up after a failure went wrong: {e.Message}"); }
    }

    /// <summary>The map scene goes with the bar when the match ends (a Single load): close our bundles too.</summary>
    private static void Watch()
    {
        bool gone;
        try { gone = !_map.Scene.IsValid() || !_map.Scene.isLoaded; }
        catch { gone = true; }
        if (!gone) return;
        foreach (var ab in _map.Bundles) try { if (ab != null) ab.Unload(true); } catch { }
        Log($"map {_map.Variant}'s scene went with the bar; its bundles are closed");
        _map = null;
        _hidden.Clear();
        _apvWas.Clear();
        _lightWas.Clear();
        _cameraOcclusion = null;
    }

    private static string Sha256(string path)
    {
        using var s = File.OpenRead(path);
        using var h = SHA256.Create();
        return Convert.ToHexString(h.ComputeHash(s));
    }

    /// <summary>P1's image check: one JPG round trip through the two unstripped image icalls.</summary>
    private static void ImageTest()
    {
        if (_imageTested) return;
        _imageTested = true;
        Texture2D src = null, dst = null;
        try
        {
            src = new Texture2D(8, 8);
            for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) src.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : Color.red);
            src.Apply();
            var bytes = Icall("ImageConversion.EncodeToJPG", () => ImageConversion.EncodeToJPG(src), null);
            string test = Path.Combine(Folder(null), "test.jpg");
            if (File.Exists(test)) bytes = File.ReadAllBytes(test);
            if (bytes == null) return;
            dst = new Texture2D(2, 2);
            bool ok = Icall("ImageConversion.LoadImage", () => ImageConversion.LoadImage(dst, bytes), false);
            Log($"image: LoadImage decoded a {(File.Exists(test) ? "test.jpg" : "generated")} JPG of {bytes.Length} bytes: {ok}, {dst.width}x{dst.height}");
        }
        catch (Exception e) { Warn($"image test failed: {e.Message}"); }
        finally
        {
            if (src != null) Object.Destroy(src);
            if (dst != null) Object.Destroy(dst);
        }
    }

    /// <summary>
    /// Route B (design §1.9): the material came without a shader (HDRP's were left in an unshipped
    /// bundle), so it gets the game's own Lit or Unlit, its render queue back, and only a keyword set the
    /// game has. A material whose shader is our own (the vertex-colour particle) keeps it.
    /// </summary>
    private static void Repoint(Material m, Spec spec)
    {
        string was = m.shader != null ? m.shader.name : "none";
        spec.Materials.TryGetValue(m.name, out var entry);
        string target = entry.Shader ?? (was == "HDRP/Lit" || was == "HDRP/Unlit" ? was : null);
        // No table entry and no usable shader (route B left HDRP's shaders out): Lit is the likely intent.
        bool guessed = false;
        if (target == null && (m.shader == null || !m.shader.isSupported || was.StartsWith("Hidden/", StringComparison.Ordinal))) { target = "HDRP/Lit"; guessed = true; }
        if (target != "HDRP/Lit" && target != "HDRP/Unlit")
        {
            Log($"material {m.name}: keeps its own shader {was} (supported {(m.shader != null && m.shader.isSupported)}), keywords [{Keys(m)}]");
            return;
        }
        var shader = target == "HDRP/Lit" ? _gameLit : _gameUnlit;
        if (shader == null) { Warn($"material {m.name}: the game's {target} was not found; left as {was}"); return; }
        string[] wanted = entry.Keywords ?? m.shaderKeywords.Select(k => k).ToArray();
        int queue = entry.Queue != int.MinValue && entry.Shader != null ? entry.Queue : m.renderQueue;
        m.shader = shader;
        var (set, note) = PickSet(target, wanted);
        m.shaderKeywords = new Il2CppStringArray(set.Split(',', StringSplitOptions.RemoveEmptyEntries));
        m.renderQueue = queue;
        Log($"material {m.name}: {was} -> the game's {target} (supported {shader.isSupported}), keywords [{Keys(m)}] ({note}), queue {m.renderQueue}{(guessed ? ", shader GUESSED (not in spike.json)" : "")}");
    }

    private static void Alignment(GameObject root, Spec spec)
    {
        var table = Table();
        var rt = root.transform;
        if (table == null) { Warn("alignment: GameSettings (1)/RoundTable (1) not found"); return; }
        float dPos = Vector3.Distance(rt.position, table.position) * 100f;
        float dYaw = Mathf.Abs(Mathf.DeltaAngle(rt.eulerAngles.y, table.eulerAngles.y));
        float dSpec = Vector3.Distance(spec.Origin, table.position) * 100f;
        float dSpecYaw = Mathf.Abs(Mathf.DeltaAngle(spec.Yaw, table.eulerAngles.y));
        bool ok = dPos <= 1f && dYaw <= 0.5f;
        Log($"alignment: table at {V(table.position)} yaw {F(table.eulerAngles.y)}; root off by {F(dPos)} cm and {F(dYaw)} deg ({(ok ? "within 1 cm and 0.5 deg" : "OUT OF TOLERANCE")}); spike.json origin off by {F(dSpec)} cm and {F(dSpecYaw)} deg");
    }

    private static void LogRenderers(GameObject root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var shaders = new List<string>();
            var keys = new List<string>();
            foreach (var m in r.sharedMaterials)
            {
                shaders.Add(m == null ? "none" : $"{(m.shader != null ? m.shader.name : "none")}{(m.shader != null && m.shader.isSupported ? "" : " UNSUPPORTED")}");
                keys.Add(m == null ? "" : Keys(m));
            }
            int lm = Icall("Renderer.lightmapIndex", () => r.lightmapIndex, -9);
            var st = Icall("Renderer.lightmapScaleOffset", () => r.lightmapScaleOffset, new Vector4(-9, -9, -9, -9));
            bool batched = Icall("Renderer.isPartOfStaticBatch", () => r.isPartOfStaticBatch, false);
            string probes = Icall("Renderer.lightProbeUsage", () => r.lightProbeUsage.ToString(), "?");
            Log($"renderer {PathOf(r.transform)} ({r.GetIl2CppType().Name}): shader {string.Join("|", shaders)}, keywords [{string.Join("|", keys)}], lightmapIndex {lm}, scaleOffset ({F(st.x, "F3")}, {F(st.y, "F3")}, {F(st.z, "F3")}, {F(st.w, "F3")}), static batch {batched}{MeshNote(r)}, probes {probes}, enabled {r.enabled}, active {r.gameObject.activeInHierarchy}");
        }
    }

    private static void LogTypes(GameObject root)
    {
        var editorOnly = root.GetComponentsInChildren<Transform>(true)
            .Where(t => t != null && (t.name.IndexOf("EditorOnly", StringComparison.OrdinalIgnoreCase) >= 0 || t.CompareTag("EditorOnly")))
            .Select(t => PathOf(t)).ToList();
        Log(editorOnly.Count == 0 ? "EditorOnly cube: absent (stripped by the build, as it should be)" : $"EditorOnly cube: PRESENT at {string.Join(", ", editorOnly)}");
        foreach (var l in root.GetComponentsInChildren<LineRenderer>(true))
            Log($"LineRenderer {PathOf(l.transform)}: non-null, enabled {l.enabled}, points {l.positionCount}");
        foreach (var t in root.GetComponentsInChildren<TrailRenderer>(true))
            Log($"TrailRenderer {PathOf(t.transform)}: non-null, enabled {t.enabled}, time {F(t.time)}");
        foreach (var g in root.GetComponentsInChildren<LODGroup>(true))
            Log($"LODGroup {PathOf(g.transform)}: enabled {g.enabled}, lods {g.lodCount}, fade {g.fadeMode}");
        foreach (var a in root.GetComponentsInChildren<Animator>(true))
            Log($"Animator {PathOf(a.transform)}: enabled {a.enabled}, controller {(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "none")}, speed {F(a.speed)}");
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            string bake = Icall("Light.bakingOutput", () => l.bakingOutput.lightmapBakeType.ToString(), "?");
            Log($"light {PathOf(l.transform)}: {l.type}, bake {bake}, enabled {l.enabled}, shadows {l.shadows}, intensity {F(l.intensity)}");
        }
        foreach (var p in root.GetComponentsInChildren<HDAdditionalReflectionData>(true))
            Log($"reflection probe {PathOf(p.transform)}: enabled {p.enabled}, mode {p.mode}, baked texture {(p.bakedTexture != null ? p.bakedTexture.name : "none")}");
    }

    private static void LogVisibility(GameObject root)
    {
        var parts = new List<string>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(r.bounds.center, root.transform.position);
            parts.Add($"{r.name}@{F(d, "F1")}m={(r.isVisible ? "seen" : "NOT SEEN")}{InView(r)}");
        }
        var cam = Camera.main;
        Log($"visibility (Main Camera occlusion culling {(cam != null ? cam.useOcclusionCulling.ToString() : "?")}): {string.Join(", ", parts)}");
    }

    // ---------------------------------------------------------------- probes, APV, volume, audio, particles

    private static void Probes(string how)
    {
        if (_map == null) { Warn("probes: no map is loaded"); return; }
        string before = ProbeCounts();
        if (how == "map")
        {
            if (_map.Ours == null) { Warn("probes map: the bundles hold no LightProbes asset"); return; }
            Icall("LightmapSettings.lightProbes set", () => LightmapSettings.lightProbes = _map.Ours);
            _map.ProbesReplaced = true;
        }
        else if (how == "merged")
        {
            if (_map.Merged == null) { Warn("probes merged: no merged set was recorded"); return; }
            Icall("LightmapSettings.lightProbes set", () => LightmapSettings.lightProbes = _map.Merged);
            _map.ProbesReplaced = false;
        }
        else { Warn("probes: say 'probes map' or 'probes merged'"); return; }
        Log($"probes {how}: before {before}; now {ProbeCounts()}");
    }

    private static readonly Dictionary<IntPtr, (MonoBehaviour Part, bool Was)> _apvWas = new();

    private static void Apv(string how)
    {
        if (how != "off" && how != "on") { Warn("apv: say 'apv off' or 'apv on'"); return; }
        int n = 0;
        foreach (var b in ApvParts())
        {
            if (!_apvWas.ContainsKey(b.Pointer)) _apvWas[b.Pointer] = (b, b.enabled);
            b.enabled = how == "on";
            n++;
            Log($"apv {how}: {b.GetIl2CppType().Name} at {PathOf(b.transform)} enabled {b.enabled}");
        }
        if (n == 0) Log("apv: the bar has no ProbeVolume or ProbeVolumePerSceneData");
    }

    private static void VolumeSwitch(string how)
    {
        if (_map == null) { Warn("volume: no map is loaded"); return; }
        if (how != "off" && how != "on") { Warn("volume: say 'volume on' or 'volume off'"); return; }
        int n = 0;
        foreach (var v in _map.Root.GetComponentsInChildren<Volume>(true)) { v.enabled = how == "on"; n++; }
        Log($"volume {how}: {n} of our volumes switched");
        LogVolumes();
    }

    private static void Audio()
    {
        if (_map == null) { Warn("audio: no map is loaded"); return; }
        AudioSource env = null;
        var sfx = BarRoot("SFX");
        var t = sfx != null ? sfx.transform.Find("EnvSFX (1)") : null;
        if (t != null) env = t.GetComponent<AudioSource>();
        var group = env != null ? env.outputAudioMixerGroup : null;
        Log($"audio: the bar's SFX/EnvSFX (1) mixer group: {(group != null ? group.name : env == null ? "source not found" : "none")}");
        foreach (var a in _map.Root.GetComponentsInChildren<AudioSource>(true))
        {
            if (group != null) a.outputAudioMixerGroup = group;
            Log($"audio {PathOf(a.transform)}: playing {a.isPlaying}, clip {(a.clip != null ? a.clip.name : "none")}, loop {a.loop}, 3D blend {F(a.spatialBlend)}, mixer group now {(a.outputAudioMixerGroup != null ? a.outputAudioMixerGroup.name : "none")}");
        }
        foreach (var z in _map.Root.GetComponentsInChildren<AudioReverbZone>(true))
            Log($"reverb zone {PathOf(z.transform)}: enabled {z.enabled}, preset {Icall("AudioReverbZone.reverbPreset", () => z.reverbPreset.ToString(), "?")}");
    }

    private static IEnumerator Particles()
    {
        if (_map == null) { Warn("particles: no map is loaded"); yield break; }
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 2f) yield return null;
        if (_map == null) yield break;
        foreach (var p in _map.Root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var r = p.GetComponent<ParticleSystemRenderer>();
            var m = r != null ? r.sharedMaterial : null;
            Log($"particles {PathOf(p.transform)}: active {p.gameObject.activeInHierarchy}, playing {p.isPlaying}, count {p.particleCount} after 2 s, shader {(m != null && m.shader != null ? m.shader.name : "none")} supported {(m != null && m.shader != null && m.shader.isSupported)}");
        }
    }

    // ---------------------------------------------------------------- quality, settings, tier

    private static void Quality(string arg)
    {
        if (!int.TryParse(arg, out int q) || q < 0 || q >= QualitySettings.names.Length) { Warn($"quality: say a level 0-{QualitySettings.names.Length - 1}"); return; }
        int was = QualitySettings.GetQualityLevel();
        QualitySettings.SetQualityLevel(q, true);
        Log($"quality {was} -> {QualitySettings.GetQualityLevel()} ({QualitySettings.names[QualitySettings.GetQualityLevel()]})");
        SettingsLine();
        if (_map != null && _tier == "auto") ApplyTier();
    }

    private static IEnumerator ApplySettings()
    {
        ChangeSettings settings = null;
        foreach (var s in Object.FindObjectsOfType<ChangeSettings>())
            if (s != null && s.gameObject.scene.name == BarScene) { settings = s; break; }
        if (settings == null) { Log("applysettings: the bar's ChangeSettings is not reachable (not found)"); yield break; }
        try { settings.ApplySettings(); Log($"applysettings: ChangeSettings.ApplySettings ran on {PathOf(settings.transform)}"); }
        catch (Exception e) { Warn($"applysettings: ApplySettings failed: {e.Message}"); yield break; }
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 1.5f) yield return null;

        int lights = 0, lightsBack = 0, renderers = 0, renderersBack = 0;
        var back = new List<string>();
        foreach (var h in _hidden)
        {
            if (h.Part == null) continue;
            if (h.Kind == Kind.Light)
            {
                lights++;
                var l = h.Part.TryCast<Light>();
                if (l != null && l.enabled && l.gameObject.activeInHierarchy) { lightsBack++; if (back.Count < 10) back.Add(PathOf(l.transform)); }
            }
            else if (h.Kind == Kind.Renderer)
            {
                renderers++;
                var r = h.Part.TryCast<Renderer>();
                if (r != null && r.enabled) renderersBack++;
            }
        }
        var sahne = BarRoot("Sahne2");
        string roots = sahne == null ? "Sahne2 not found" : string.Join(", ", sahne.GetComponentsInChildren<Transform>(true)
            .Where(x => x != null && (x.name == "Lights_High" || x.name == "LightsBaked2")).Select(x => $"{x.name} active {x.gameObject.activeSelf}"));
        Log($"applysettings: {lightsBack} of {lights} hidden bar lights are back on, {renderersBack} of {renderers} hidden renderers; {roots}{(back.Count > 0 ? "; back: " + string.Join(", ", back) : "")}");
        KeyLightsLine();
    }

    private static string _tier = "auto";
    private static readonly Dictionary<IntPtr, LightShadows> _lightWas = new();

    private static void Tier(string t)
    {
        if (t == "medium") t = "med";
        if (t != "auto" && t != "low" && t != "med" && t != "high") { Warn("tier: say auto, low, med or high"); return; }
        _tier = t;
        if (_map == null) { Log($"tier {t}: set; no map is loaded, it applies at the next load"); return; }
        ApplyTier();
    }

    /// <summary>
    /// The map tiers of design §1.11 on the spike's map: LOW drops Tier_MediumUp and Tier_HighOnly, the map's
    /// realtime lights and forces the lowest LOD; MEDIUM brings back Tier_MediumUp and the realtime lights
    /// without shadows; HIGH has everything. AUTO follows the game's quality level.
    /// </summary>
    private static void ApplyTier()
    {
        if (_map == null) return;
        int q = QualitySettings.GetQualityLevel();
        string level = _tier != "auto" ? _tier : q <= 0 ? "low" : q == 1 ? "med" : "high";
        int rank = level == "low" ? 0 : level == "med" ? 1 : 2;
        int groups = 0, lights = 0, lods = 0;
        foreach (var t in _map.Root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            if (t.name == "Tier_MediumUp") { t.gameObject.SetActive(rank >= 1); groups++; }
            else if (t.name == "Tier_HighOnly") { t.gameObject.SetActive(rank >= 2); groups++; }
        }
        foreach (var l in _map.Root.GetComponentsInChildren<Light>(true))
        {
            string bake = Icall("Light.bakingOutput", () => l.bakingOutput.lightmapBakeType.ToString(), "?");
            if (bake == "Baked") continue;
            if (!_lightWas.ContainsKey(l.Pointer)) _lightWas[l.Pointer] = l.shadows;
            l.enabled = rank >= 1;
            l.shadows = rank >= 2 ? _lightWas[l.Pointer] : LightShadows.None;
            lights++;
        }
        foreach (var g in _map.Root.GetComponentsInChildren<LODGroup>(true))
        {
            g.ForceLOD(rank == 0 ? Math.Max(0, g.lodCount - 1) : -1);
            lods++;
        }
        Log($"tier {_tier} -> {level} at quality {q}: {groups} tier groups, {lights} realtime lights ({(rank >= 1 ? rank >= 2 ? "on, own shadows" : "on, no shadows" : "off")}), {lods} LOD groups ({(rank == 0 ? "lowest forced" : "free")})");
    }

    // ---------------------------------------------------------------- hiding the bar (design §1.7)

    private enum Kind { Renderer, Light, Fog, Probe, ProbeData, Reverb, Mute }
    private static readonly List<(Component Part, Kind Kind, bool Was)> _hidden = new();

    /// <summary>
    /// The bar's decoration off, component by component, each change recorded so <see cref="Show"/> puts back
    /// exactly what was there. Roots are never deactivated: the game's settings switch light roots on and
    /// off, holds references into them, and two of them are Mirror scene objects.
    /// </summary>
    private static void Hide()
    {
        // Hiding twice puts the bar back first and hides it again, so one "hide" after the load's own
        // shows the hidden and restored counts side by side (P11).
        if (_hidden.Count > 0) { Log($"hide: already hidden ({_hidden.Count} changes); restoring, then hiding again"); Show(); }
        if (!Bar.IsValid() || !Bar.isLoaded) { Warn("hide: the Underground is not loaded"); return; }
        var counts = new int[Enum.GetValues(typeof(Kind)).Length];

        void Off(Component c, Kind k, bool was, Action off)
        {
            if (c == null || !was) return;
            _hidden.Add((c, k, was));
            off();
            counts[(int)k]++;
        }

        foreach (string name in HideRoots)
        {
            var root = BarRoot(name);
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Off(r, Kind.Renderer, r.enabled, () => r.enabled = false);
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (KeepLights.Contains(l.name)) continue;
                Off(l, Kind.Light, l.enabled, () => l.enabled = false);
            }
            foreach (var f in root.GetComponentsInChildren<LocalVolumetricFog>(true)) Off(f, Kind.Fog, f.enabled, () => f.enabled = false);
            foreach (var p in root.GetComponentsInChildren<ReflectionProbe>(true)) Off(p, Kind.Probe, p.enabled, () => p.enabled = false);
            foreach (var p in root.GetComponentsInChildren<HDAdditionalReflectionData>(true)) Off(p, Kind.ProbeData, p.enabled, () => p.enabled = false);
            foreach (var z in root.GetComponentsInChildren<AudioReverbZone>(true)) Off(z, Kind.Reverb, z.enabled, () => z.enabled = false);
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) Off(a, Kind.Mute, !a.mute, () => a.mute = true);
        }
        foreach (string name in ActorRoots)
        {
            var root = BarRoot(name);
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Off(r, Kind.Renderer, r.enabled, () => r.enabled = false);
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) Off(a, Kind.Mute, !a.mute, () => a.mute = true);
        }
        var sfx = BarRoot("SFX");
        if (sfx != null)
            foreach (var a in sfx.GetComponentsInChildren<AudioSource>(true))
                if (a.name.StartsWith("EnvSFX", StringComparison.Ordinal)) Off(a, Kind.Mute, !a.mute, () => a.mute = true);

        // The visible table: RoundTable (1)'s own renderer only, never its children (the turn arrows).
        var table = Table();
        var tr = table != null ? table.GetComponent<MeshRenderer>() : null;
        if (tr != null) Off(tr, Kind.Renderer, tr.enabled, () => tr.enabled = false);

        Log($"hide: hidden {_hidden.Count}: renderers {counts[(int)Kind.Renderer]}, lights {counts[(int)Kind.Light]}, fog {counts[(int)Kind.Fog]}, reflection probes {counts[(int)Kind.Probe]}+{counts[(int)Kind.ProbeData]}, reverb {counts[(int)Kind.Reverb]}, muted {counts[(int)Kind.Mute]}; table renderer {(tr == null ? "not found" : tr.enabled ? "STILL ON" : "off")}");
        KeyLightsLine();
    }

    private static void Show()
    {
        if (_hidden.Count == 0) { Log("show: nothing is hidden"); return; }
        int restored = 0, gone = 0;
        foreach (var (part, kind, was) in _hidden)
        {
            if (part == null) { gone++; continue; }
            try
            {
                switch (kind)
                {
                    case Kind.Renderer: part.TryCast<Renderer>().enabled = was; break;
                    case Kind.Light: part.TryCast<Light>().enabled = was; break;
                    case Kind.Fog: part.TryCast<LocalVolumetricFog>().enabled = was; break;
                    case Kind.Probe: part.TryCast<ReflectionProbe>().enabled = was; break;
                    case Kind.ProbeData: part.TryCast<HDAdditionalReflectionData>().enabled = was; break;
                    case Kind.Reverb: part.TryCast<AudioReverbZone>().enabled = was; break;
                    case Kind.Mute: part.TryCast<AudioSource>().mute = !was; break;
                }
                restored++;
            }
            catch { gone++; }
        }
        Log($"show: restored {restored} of {_hidden.Count} hidden{(gone > 0 ? $", {gone} no longer there" : "")}");
        _hidden.Clear();
        KeyLightsLine();
    }

    private static void KeyLightsLine()
    {
        var parts = new List<string>();
        foreach (var root in BarRoots())
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l != null && KeepLights.Contains(l.name))
                    parts.Add($"{PathOf(l.transform)} activeSelf {l.gameObject.activeSelf} enabled {l.enabled}");
        Log($"key and event lights: {(parts.Count == 0 ? "none found" : string.Join("; ", parts))}");
    }

    // ---------------------------------------------------------------- occlusion (P10's remedy)

    private static bool? _cameraOcclusion;

    private static void Occlusion(string how)
    {
        var cam = Camera.main;
        if (cam == null || (how != "off" && how != "on")) { Warn("occlusion: say 'occlusion off' or 'occlusion on' (needs the Main Camera)"); return; }
        _cameraOcclusion ??= cam.useOcclusionCulling;
        cam.useOcclusionCulling = how == "on";
        Log($"occlusion {how}: Main Camera useOcclusionCulling {cam.useOcclusionCulling}");
        if (_map != null) Start("visibility", Visibility());
    }

    // Whether the Main Camera's view holds the renderer's centre at all: "NOT SEEN" on a renderer the
    // camera is not even facing says nothing about occlusion, so the two are told apart.
    private static string InView(Renderer r)
    {
        try
        {
            var cam = Camera.main;
            if (cam == null) return "";
            Vector3 v = cam.WorldToViewportPoint(r.bounds.center);
            bool inside = v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
            return inside ? " (in view)" : " (out of view)";
        }
        catch (Exception e) { return $" (view check failed: {e.GetType().Name})"; }
    }

    // Static batching swaps a renderer's mesh for a shared "Combined Mesh (root: ...)", so the mesh name
    // is a second witness beside isPartOfStaticBatch.
    private static string MeshNote(Renderer r)
    {
        try
        {
            var mf = r.GetComponent<MeshFilter>();
            return mf == null ? "" : $", mesh '{(mf.sharedMesh != null ? mf.sharedMesh.name : "none")}'";
        }
        catch (Exception e) { return $", mesh check failed: {e.GetType().Name}"; }
    }

    // "lookat <renderer name>" turns the Main Camera to face one of our renderers (P10: the 12 m cube),
    // with the Cinemachine brain held off so it doesn't turn it straight back; "lookat off" gives the
    // camera back to the brain where it was.
    private static CinemachineBrain _heldBrain;
    private static Quaternion _heldRotation;
    private static void LookAt(string what)
    {
        var cam = Camera.main;
        if (cam == null) { Warn("lookat: no Main Camera"); return; }
        if (what == "off")
        {
            if (_heldBrain != null) { cam.transform.rotation = _heldRotation; _heldBrain.enabled = true; _heldBrain = null; }
            Log("lookat off: the camera is the brain's again");
            return;
        }
        if (_map == null) { Warn("lookat: no map is loaded"); return; }
        var target = _map.Root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r != null && string.Equals(r.name, what, StringComparison.OrdinalIgnoreCase)); // drive lines arrive lower-cased
        if (target == null) { Warn($"lookat: no renderer named '{what}' in the map"); return; }
        if (_heldBrain == null)
        {
            _heldBrain = cam.GetComponent<CinemachineBrain>();
            _heldRotation = cam.transform.rotation;
            if (_heldBrain != null) _heldBrain.enabled = false;
        }
        cam.transform.LookAt(target.bounds.center);
        Log($"lookat {what}: camera at {V(cam.transform.position)} turned to {V(target.bounds.center)}, {F(Vector3.Distance(cam.transform.position, target.bounds.center), "F1")} m away (brain held: {_heldBrain != null})");
        Start("visibility", Visibility());
    }

    private static IEnumerator Visibility()
    {
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 0.5f) yield return null;
        if (_map != null) LogVisibility(_map.Root);
    }

    // ---------------------------------------------------------------- perf (design §6.1)

    private static readonly (string Category, string Name, double Scale, string Unit)[] Counters =
    {
        ("Internal", "Main Thread", 1e-6, "ms"),
        ("Render", "Draw Calls Count", 1, ""),
        ("Render", "Batches Count", 1, ""),
        ("Render", "SetPass Calls Count", 1, ""),
        ("Render", "Triangles Count", 1, ""),
        ("Render", "Vertices Count", 1, ""),
        ("Memory", "Total Used Memory", 1.0 / 1048576, "MB"),
        ("Memory", "Gfx Used Memory", 1.0 / 1048576, "MB"),
        ("Memory", "System Used Memory", 1.0 / 1048576, "MB"),
    };

    private static ProfilerCategory CategoryOf(string name) => name switch
    {
        "Internal" => ProfilerCategory.Internal,
        "Render" => ProfilerCategory.Render,
        _ => ProfilerCategory.Memory,
    };

    private static IEnumerator Perf(int frames, string label)
    {
        int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var recorders = new ProfilerRecorder[Counters.Length];
        var ok = new bool[Counters.Length];
        for (int i = 0; i < Counters.Length; i++)
        {
            var c = Counters[i];
            recorders[i] = Icall($"ProfilerRecorder.StartNew({c.Name})", () => ProfilerRecorder.StartNew(CategoryOf(c.Category), c.Name, 1, ProfilerRecorderOptions.Default), default);
            ok[i] = SafeValid(recorders[i]);
        }
        bool timing = FrameTimingManager.IsFeatureEnabled();
        var timings = new Il2CppStructArray<FrameTiming>(1);
        var sums = new double[Counters.Length];
        var seen = new int[Counters.Length];
        double gpu = 0, cpuMain = 0; int gpuN = 0;
        float t0 = Time.realtimeSinceStartup;

        yield return null; // the first sample would include the command's own frame
        for (int f = 0; f < frames; f++)
        {
            yield return null;
            for (int i = 0; i < Counters.Length; i++)
            {
                if (!ok[i]) continue;
                try { sums[i] += recorders[i].LastValue; seen[i]++; } catch { ok[i] = false; }
            }
            if (timing)
            {
                try
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timings) > 0) { gpu += timings[0].gpuFrameTime; cpuMain += timings[0].cpuMainThreadFrameTime; gpuN++; }
                }
                catch { timing = false; }
            }
        }
        float seconds = Time.realtimeSinceStartup - t0;
        for (int i = 0; i < recorders.Length; i++) try { if (ok[i]) recorders[i].Dispose(); } catch { }
        QualitySettings.vSyncCount = vsync;
        Application.targetFrameRate = target;

        var parts = new List<string> { $"fps {F((float)(frames / Math.Max(seconds, 0.001f)), "F1")}" };
        for (int i = 0; i < Counters.Length; i++)
            parts.Add(seen[i] > 0
                ? $"{Counters[i].Name} {(sums[i] / seen[i] * Counters[i].Scale).ToString(Counters[i].Unit.Length > 0 ? "F2" : "F0", CultureInfo.InvariantCulture)}{(Counters[i].Unit.Length > 0 ? " " + Counters[i].Unit : "")}"
                : $"{Counters[i].Name} n/a");
        parts.Add(gpuN > 0 ? $"GPU {(gpu / gpuN).ToString("F2", CultureInfo.InvariantCulture)} ms, CPU main {(cpuMain / gpuN).ToString("F2", CultureInfo.InvariantCulture)} ms (FrameTimingManager)" : "GPU n/a (FrameTimingManager off)");
        Log($"perf {label} q{QualitySettings.GetQualityLevel()} over {frames} frames: {string.Join(", ", parts)}");
    }

    private static bool SafeValid(ProfilerRecorder r)
    {
        try { return r.Valid; } catch { return false; }
    }

    // ---------------------------------------------------------------- unload (P12)

    private static readonly List<double> _cycleDeltas = new();

    private static IEnumerator Unload(string label)
    {
        if (_map == null) { Warn("unload: no map is loaded"); yield break; }
        var map = _map;
        var pre = Snap();

        // Everything the spike changed goes back first, while the objects still exist.
        if (map.ProbesReplaced && map.Merged != null) Icall("LightmapSettings.lightProbes set", () => LightmapSettings.lightProbes = map.Merged);
        foreach (var kv in _apvWas.Values) try { if (kv.Part != null) kv.Part.enabled = kv.Was; } catch { }
        _apvWas.Clear();
        if (_cameraOcclusion.HasValue && Camera.main != null) Camera.main.useOcclusionCulling = _cameraOcclusion.Value;
        _cameraOcclusion = null;
        _lightWas.Clear();
        Show();

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var op = SceneManager.UnloadSceneAsync(map.Scene);
        float t0 = Time.realtimeSinceStartup;
        while (op != null && !op.isDone)
        {
            if (Time.realtimeSinceStartup - t0 > 30f) { Warn("unload: the scene did not unload in 30 s"); break; }
            yield return null;
        }
        long sceneMs = sw.ElapsedMilliseconds;
        sw.Restart();
        foreach (var ab in map.Bundles) try { if (ab != null) ab.Unload(true); } catch (Exception e) { Warn($"unload: a bundle would not close: {e.Message}"); }
        long bundleMs = sw.ElapsedMilliseconds;
        _map = null;
        sw.Restart();
        var unused = Resources.UnloadUnusedAssets();
        t0 = Time.realtimeSinceStartup;
        while (unused != null && !unused.isDone)
        {
            if (Time.realtimeSinceStartup - t0 > 30f) break;
            yield return null;
        }
        long unusedMs = sw.ElapsedMilliseconds;
        try { LightProbes.TetrahedralizeAsync(); } catch (Exception e) { Warn($"TetrahedralizeAsync failed: {e.Message}"); }
        for (int i = 0; i < 10; i++) yield return null;

        var post = Snap();
        double used = (post.Used - map.Before.Used) / 1048576.0;
        if (label != null && label.StartsWith("cycle", StringComparison.Ordinal)) _cycleDeltas.Add(used);
        Log($"unload{(string.IsNullOrEmpty(label) ? "" : " " + label)}: scene {sceneMs} ms, bundles {bundleMs} ms, unused assets {unusedMs} ms; vs pre-load {Delta(map.Before, post)}; vs before unload {Delta(pre, post)}; now {post}");
        Log($"after unload: lightmaps {LightmapCount()}, {ProbeCounts()}, active scene {SceneManager.GetActiveScene().name}");
    }
}
