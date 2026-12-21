using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Mirror;
using Town;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// The walk itself, and everything of it that names the game's types: reached only from
/// <see cref="BarWalkPreview.Open"/>, so a game update that renames one costs only this preview.
///
/// <b>Three steps.</b> On the main menu the window shows the four bars and the two holiday switches
/// (<see cref="BarWalkRun"/>'s picking part). A pick loads that bar in place of the menu, the game's
/// own way (by its place in the build list, checked by name once it is up), with no connection and no
/// table: its gameplay objects all carry a network identity, and with no server or client they stay
/// asleep as the scene ships them. As the bar comes up, before any of its scripts' Start, everything
/// in it that could leave, quit, save the game's settings, open the microphone or answer a pad is
/// switched off (<see cref="Quiet"/>). Then the player walks it (the walking part) until ESC, B or the
/// hub's guard ends it, and the game's own way back loads the main menu again.
///
/// <b>Whose is what.</b> The movement is the developers' unreleased code, run as their own client
/// runs it: their input sampling, their locomotion step at their tick rate and default tuning, their
/// grounding and step-down rules around a character controller, and their interpolation between
/// ticks for the view. The arrival card is theirs too. The bar, its lights and its sounds are the
/// game's, and the decorations are the bars' own, switched off in the files. The rest is this mod's:
/// the walker's capsule and eye height (their character and its head are not in the game), the mouse
/// look (their camera needs their character; its numbers are used), the floor and the walls.
/// </summary>
internal sealed partial class BarWalkRun
{
    private const string MenuScene = "SteamTest";

    /// <summary>The bars' root that holds their camera, spawn points, table and the table's scripts.</summary>
    private const string SettingsRoot = "GameSettings (1)";

    // ------------------------------------------------------------------ the walker (the mod's stand-ins, at the developers' scale)

    /// <summary>Capsule at body scale 1, multiplied by the developers' AvatarScale as their avatar's is (radius, height, centre; not the step).</summary>
    private const float Radius = 0.28f, Height = 1.75f;

    /// <summary>The developers' step up for their avatar's controller (their settings' tooltip names it).</summary>
    private const float StepUp = 0.4f;

    /// <summary>Eyes over the feet at body scale 1: a stand-in for their character's head bone, which is not in the game.</summary>
    private const float EyeHeight = 1.6f;

    /// <summary>Their camera's default: eyes this far in front of the head, at body scale 1.</summary>
    private const float EyesForward = 0.09f;

    /// <summary>Their camera's defaults: degrees of view per mouse count, per second of a full stick, the stick's dead zone, and the pitch limits.</summary>
    private const float MouseDegrees = 0.12f, StickDegrees = 200f, StickDeadZone = 0.15f, MinPitch = -85f, MaxPitch = 85f;

    /// <summary>At most this many ticks in one frame, as their client does after a stall.</summary>
    private const int MaxTicksPerFrame = 8;

    /// <summary>Close enough that a wall never cuts into the view at arm's length.</summary>
    private const float NearClip = 0.08f;

    /// <summary>A walker this far under the lowest floor fell through something: it starts again.</summary>
    private const float FallLimit = 3f;

    private const float LoadLimit = 90f;

    /// <summary>
    /// A bar left to a connection of the game's (<see cref="BackToMenu"/>) is watched at most this
    /// long: by then that connection has brought its own scene or ended, or the scene is the game's.
    /// </summary>
    private const float LeftBarSeconds = 60f;

    /// <summary>
    /// The connection gone and nothing on its way for this long before the walk takes the player back
    /// from such a bar: any way back of the game's own goes first.
    /// </summary>
    private const float LeftBarSettle = 1f;

    // ------------------------------------------------------------------ static: the scene hook outlives a window

    private static BarWalkRun _current;
    private static UnityAction<Scene, LoadSceneMode> _hook;
    private static bool _hooked;
    private static string _codeMissing;

    /// <summary>A bar that came up other than this preview was checked on: the walk stays shut for the session, and says why.</summary>
    private static string _broken;

    // A bar of the walk's left to a connection of the game's (BarWalkSession.BarLeftToGame): its
    // scene, until when it is watched, and since when the connection has been gone (-1: not).
    private static int _leftBar;
    private static float _leftBarUntil = -1f, _leftBarClear = -1f;

    // ------------------------------------------------------------------ this walk

    private enum Phase { Picking, Loading, Walking }

    private readonly PreviewWindow _window;
    private Phase _phase;
    private BarWalkBar _bar;
    private bool _christmas, _halloween;
    private float _loadingSince;
    private int _arrivedFrame = -1;

    // The bar as it came up.
    private int _sceneHandle;
    private Camera _camera;
    private Transform _cameraT;
    private float _nearWas;
    private readonly List<GameObject> _christmasParts = new(), _halloweenParts = new();
    private string _held = "nothing yet";

    // The walker.
    private GameObject _body, _floors;
    private Transform _bodyT;
    private CharacterController _controller;
    private TownLocomotionSettings _settings;
    private string _settingsFrom = "not made";
    private TownAvatarState _state, _previous;
    private float _accumulated;
    private uint _tick;
    private float _viewYaw, _pitch;
    private int _clamped, _restarts, _cards;
    private bool _saidCard, _saidStep;
    private float _stepWas = -1f;

    private BarWalkRun(PreviewWindow window)
    {
        _window = window;
    }

    // ------------------------------------------------------------------ can it run here

    /// <summary>
    /// Why the walk cannot open now, or null. Cheap: the developers' classes are asked for by name
    /// once (which runs none of their code), and the rest is a flag.
    /// </summary>
    internal static string CannotOpen()
    {
        _codeMissing ??= Code() ?? "";
        if (_codeMissing.Length > 0) return _codeMissing;
        if (_broken != null) return _broken;
        if (BarWalkSession.Active || BarWalkSession.Abandoned) return $"the last walk still holds the game ({BarWalkSession.Describe()})";
        return Elsewhere();
    }

    /// <summary>
    /// Something of the mod's own is on its way to a table, and would wait, frozen, under a bar: Quick
    /// Join looking for one, a table with bots being hosted, or a loopback test copy's own network.
    /// Null when none is.
    /// </summary>
    private static string Elsewhere()
    {
        if (Loopback.Requested) return "a loopback test copy has a network of its own";
        if (QuickMatch.Busy) return "Quick Join is looking for a table";
        if (Practice.Busy) return "a table with bots is being hosted";
        return null;
    }

    private static string Code()
    {
        if (!Named("TownLocomotionSettings") || !Named("TownAvatarState") || !Named("TownInputFrame") ||
            !Named("TownScreenFade") || !Named("TownLocomotion") || !Named("TownLocalInput"))
            return "the developers' movement code is not in this copy of the game";
        return null;
    }

    /// <summary>
    /// One of their classes is in the game: asked by name, which runs nothing of it. Never through
    /// the interop's own type for it (its class pointer store included) before that: the first touch
    /// of that type has the game set its class up at once, unchecked, so a class a later build lacked
    /// would take the game down there instead of keeping the walk shut. The types are touched as the
    /// walk opens.
    /// </summary>
    private static bool Named(string name) => IL2CPP.GetIl2CppClass("Assembly-CSharp.dll", "Town", name) != IntPtr.Zero;

    // ------------------------------------------------------------------ opening and closing

    internal static BarWalkRun Make(PreviewWindow window) => new(window);

    /// <summary>The picking screen up, and the scene hook on. Null when it is, else why not (nothing built).</summary>
    internal string Build()
    {
        string why = CannotOpen();
        if (why != null) return why;
        why = Hook();
        if (why != null) return why;

        _current = this;
        var store = _window.Store;
        _christmas = store.GetBool("christmas");
        _halloween = store.GetBool("halloween");
        _pick = Math.Max(0, Array.IndexOf(BarWalkBar.All, BarWalkBar.ById(store.GetString("bar", "")) ?? BarWalkBar.All[0]));
        _phase = Phase.Picking;
        BuildPicking();
        Plugin.Log.LogInfo($"[preview] barwalk: picking a bar (last {BarWalkBar.All[_pick].Id}; christmas {OnOff(_christmas)}, halloween {OnOff(_halloween)})");
        return null;
    }

    /// <summary>
    /// The game's own scene-loaded event, once a session: the bar is quieted in it, after its
    /// objects' Awake and before any Start (the order Unity keeps for a loaded scene), and the main
    /// menu's arrival ends the walk's hold on the game.
    /// </summary>
    private static string Hook()
    {
        if (_hooked) return null;
        try
        {
            _hook = (Action<Scene, LoadSceneMode>)OnSceneLoaded;
            SceneManager.add_sceneLoaded(_hook);
            _hooked = true;
            return null;
        }
        catch (Exception e)
        {
            _hook = null;
            return $"the game's scene-loaded event could not be joined ({Short(e)})";
        }
    }

    /// <summary>Everything this walk made and holds, given back; the game back to the main menu if it is in a bar. Never throws.</summary>
    internal void Close()
    {
        if (_current == this) _current = null;
        var phase = _phase;
        Plugin.Log.LogInfo($"[preview] barwalk: closing ({PhaseWords()})" +
                           (phase == Phase.Walking ? $" after {_tick} tick(s), {_cards} name card(s), pushed back inside {_clamped} time(s)" : ""));

        try { if (_camera != null) _camera.nearClipPlane = _nearWas; } catch { /* goes with the bar */ }
        _camera = null;
        _cameraT = null;
        _controller = null;
        _bodyT = null;
        _body = null;
        _floors = null;   // the window destroys them (Own), and the bar takes them anyway
        DropSettings();
        DropPicking();

        switch (phase)
        {
            case Phase.Picking:
                BarWalkSession.Over();
                break;
            case Phase.Loading:
                // Its bar is on its way and cannot be stopped: it is sent back the moment it arrives.
                BarWalkSession.Left($"left while {_bar?.Name ?? "a bar"} was loading");
                break;
            default:
                BackToMenu("the walk ended", _sceneHandle);
                break;
        }
    }

    // ------------------------------------------------------------------ every frame

    internal void Frame()
    {
        if (_wordsIn != Words.Generation) SayWords();

        string leave = BarWalkSession.TakeLeave();
        if (leave != null)
        {
            Plugin.Log.LogInfo($"[preview] barwalk: leaving: {leave}");
            _window.Leave();
            return;
        }

        switch (_phase)
        {
            case Phase.Picking:
                PickFrame();
                break;
            case Phase.Loading:
                if (Time.unscaledTime - _loadingSince > LoadLimit)
                {
                    Plugin.Log.LogWarning($"[preview] barwalk: {_bar.Name} did not come up in {LoadLimit:0} s - leaving");
                    _window.Leave();
                }
                break;
            case Phase.Walking:
                WalkFrame();
                break;
        }
    }

    internal void Late()
    {
        if (_phase == Phase.Walking) WalkLate();
    }

    // ------------------------------------------------------------------ loading a bar

    /// <summary>The bar the player picked, loaded in place of the main menu.</summary>
    private void Load(int index)
    {
        if (_phase != Phase.Picking || index < 0 || index >= BarWalkBar.All.Length) return;
        string busy = NetworkClient.active || NetworkServer.active ? "a connection is running" : Elsewhere();
        if (busy != null)
        {
            Plugin.Log.LogInfo($"[preview] barwalk: not loading a bar: {busy}");
            return;
        }

        _bar = BarWalkBar.All[index];
        _pick = index;
        var store = _window.Store;
        store.Set("bar", _bar.Id);
        store.Set("christmas", _christmas);
        store.Set("halloween", _halloween);

        // First, so a join request in the meantime is turned down and the hold never misses the arrival.
        BarWalkSession.Loading(_bar.Name);
        _phase = Phase.Loading;
        _loadingSince = Time.unscaledTime;
        ShowLoading();
        try
        {
            // No operation back means nothing is loading: as a failure, never a bar left on its way
            // (one is taken as the walk's whenever it arrives, connection or not: OnSceneLoaded).
            if (SceneManager.LoadSceneAsync(_bar.BuildIndex, LoadSceneMode.Single) == null)
                throw new InvalidOperationException("the game started no load");
            Plugin.Log.LogInfo($"[preview] barwalk: loading {_bar.Name} (build index {_bar.BuildIndex}, scene {_bar.Scene}); " +
                               $"christmas {OnOff(_christmas)}, halloween {OnOff(_halloween)}");
        }
        catch (Exception e)
        {
            // Nothing is loading: still on the main menu, and the walk off for the session.
            BarWalkSession.Over();
            _phase = Phase.Picking;
            Break($"the bar could not be loaded ({Short(e)})");
        }
    }

    /// <summary>The game's scene-loaded event. Never throws into the game.</summary>
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        try
        {
            if (mode != LoadSceneMode.Single) return;
            string name = scene.name;

            // Any scene up in place of a bar left to a connection: the connection's own came, or the
            // main menu is back. That bar is gone, and nothing of the walk's watches it any more.
            if (BarWalkSession.BarLeftToGame)
            {
                Plugin.Log.LogInfo($"[preview] barwalk: the scene {name} came up - the bar left to the connection is no longer watched");
                ForgetLeftBar();
            }

            if (name == MenuScene)
            {
                if (BarWalkSession.Active || BarWalkSession.Abandoned) Plugin.Log.LogInfo("[preview] barwalk: the main menu is back");
                BarWalkSession.Over();
                return;
            }

            var run = _current;
            if (run != null && run._phase == Phase.Loading)
            {
                run.Arrive(scene, name);
                return;
            }

            // A bar the walk asked for, arriving after the walk was left: quieted, and the menu asked
            // for at once. Scenes come up in the order they were asked for, so the first one after a
            // walk was left while its bar loaded is that bar, even when the game has since started a
            // connection of its own (JOIN, Quick Join, HOST, or an invite already on its way): it is
            // quieted all the same, and BackToMenu then leaves the connection's own scene, which comes
            // next, to the game, and watches the bar in case that connection ends first. Otherwise
            // the game never loads a bar without a connection, so a bar with none is the walk's while
            // the hold is on.
            bool left = BarWalkSession.Abandoned;
            if (Bar(name) != null && (left || (BarWalkSession.Active && !NetworkClient.active && !NetworkServer.active)))
            {
                try { Quiet(scene, out _); }
                catch (Exception e) { Plugin.Log.LogWarning($"[preview] barwalk: a left bar could not be quieted: {Short(e)}"); }
                BackToMenu("the walk was left while its bar was loading", scene.handle, barJustUp: true);
                return;
            }

            // Any other scene first: the left bar is not coming (see above), and no bar after this
            // one may be taken for the walk's.
            if (left)
            {
                Plugin.Log.LogInfo($"[preview] barwalk: the scene {name} came up before the left bar did - the walk's hold is over");
                BarWalkSession.Over();
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[preview] barwalk: the scene-loaded step failed: {Short(e)}");
        }
    }

    private static BarWalkBar Bar(string scene)
    {
        foreach (var bar in BarWalkBar.All)
            if (bar.Scene == scene) return bar;
        return null;
    }

    /// <summary>
    /// The picked bar is up: quieted, dressed, given a floor, a walker and the camera, all before any
    /// of its scripts' Start. From here the way out is back to the main menu, whatever happens next.
    /// </summary>
    private void Arrive(Scene scene, string name)
    {
        _sceneHandle = scene.handle;
        _phase = Phase.Walking;
        BarWalkSession.Walking(_bar.Name);
        try
        {
            string why = SetUp(scene, name);
            if (why != null) Break(why);
        }
        catch (Exception e)
        {
            Break($"the bar could not be set up for the walk ({Short(e)})");
        }
    }

    private string SetUp(Scene scene, string name)
    {
        if (name != _bar.Scene)
        {
            Quiet(scene, out _held);
            return $"build index {_bar.BuildIndex} is the scene '{name}' in this game, not {_bar.Scene}";
        }

        string why = Quiet(scene, out _held);
        if (why != null) return why;

        var roots = scene.GetRootGameObjects();
        var settingsRoot = Root(roots, SettingsRoot);
        var cameraT = settingsRoot.transform.Find("Main Camera");
        var camera = cameraT != null ? cameraT.GetComponent<Camera>() : null;
        if (camera == null) return "the bar's camera is not where this preview was checked";
        _camera = camera;
        _cameraT = cameraT;
        _nearWas = camera.nearClipPlane;
        camera.nearClipPlane = NearClip;

        Find(roots, _bar.Christmas, _christmasParts);
        Find(roots, _bar.Halloween, _halloweenParts);
        Dress();

        MakeSettings();
        MakeFloors(scene);
        MakeWalker(scene);

        _arrivedFrame = Time.frameCount;

        // The bar, not the menu's backing, from the first frame it is drawn, behind the developers'
        // arrival card from that same frame.
        _window.Backing = false;
        ShowWalking();
        PlaceCamera(1f);
        ShowCard();

        var table = settingsRoot.transform.Find("RoundTable (1)");
        Plugin.Log.LogInfo($"[preview] barwalk: in {_bar.Name} (scene {name}): {_held}; " +
                           $"christmas {OnOff(_christmas)} ({_christmasParts.Count} of {_bar.Christmas.Length} part(s) found), " +
                           $"halloween {OnOff(_halloween)} ({_halloweenParts.Count} of {_bar.Halloween.Length}); " +
                           $"start {Xz(_bar.StartX, _bar.StartZ)} facing {_bar.StartYaw:0}; " +
                           $"table at {(table != null ? Xz(table.position.x, table.position.z) : "not found")}; " +
                           $"movement settings: {_settingsFrom}");
        return null;
    }

    /// <summary>The bar is not as this preview was checked on: back to the menu, and the walk off for the session.</summary>
    private void Break(string why)
    {
        _broken = $"the bars are not as this preview was checked on: {why}";
        Plugin.Log.LogWarning($"[preview] barwalk: {why} - back to the main menu, and the walk is off for this session");
        BarWalkSession.AskLeave(why);
    }

    /// <summary>
    /// The bar's scripts that could act on their own, switched off before their Start: the in-game
    /// and pause canvases (their settings menu saves the game's settings, its LEAVE quits the game,
    /// its loader loads scenes), voice chat (it opens the microphone), the host-migration watcher (it
    /// stops hosts and loads scenes), the pad manager (it leaves to the menu and stops clients), the
    /// voice catcher, the voice triggers, and the camera's brain and collider (the walk drives the
    /// camera; the collider would push the walker). Then a sweep of the whole scene by type name, in
    /// case any of them sits anywhere else. Null when the bar is quiet, else why the walk must not go on.
    /// </summary>
    private static string Quiet(Scene scene, out string held)
    {
        var said = new List<string>();
        held = "";
        var roots = scene.GetRootGameObjects();
        var settings = Root(roots, SettingsRoot);
        if (settings == null)
        {
            held = "no table root";
            return $"the bar has no '{SettingsRoot}' root, so it cannot be quieted";
        }

        var st = settings.transform;
        foreach (string path in new[] { "Canvas", "Canvas (2)", "DissonanceSetup", "SfxIngame/HostMigration", "voiceCatch" })
        {
            var part = st.Find(path);
            if (part == null) continue;
            if (part.gameObject.activeSelf) part.gameObject.SetActive(false);
            said.Add(path);
        }

        var demo = Root(roots, "DemoWorld");
        if (demo != null)
        {
            if (demo.activeSelf) demo.SetActive(false);
            said.Add("DemoWorld");
        }

        var cameraT = st.Find("Main Camera");
        if (cameraT != null)
        {
            foreach (var collider in cameraT.GetComponents<Collider>())
                if (collider != null && collider.enabled)
                {
                    collider.enabled = false;
                    said.Add("the camera's collider");
                }
        }

        // The sweep: these, wherever they are in this bar, off. Components of inactive objects are not
        // found, and need not be: an inactive object's scripts do not run.
        int swept = 0;
        int handle = scene.handle;
        foreach (var behaviour in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
        {
            if (behaviour == null || !behaviour.enabled) continue;
            string type;
            try { type = behaviour.GetIl2CppType().Name; }
            catch { continue; }
            if (!Silenced.Contains(type)) continue;
            if (behaviour.gameObject.scene.handle != handle) continue;
            behaviour.enabled = false;
            swept++;
            said.Add(type);
        }

        held = $"held {said.Count} part(s) ({string.Join(", ", said)}; {swept} by type)";
        return null;
    }

    /// <summary>
    /// The scripts no bar may run while the walk is in it: what each does on its own is in
    /// <see cref="Quiet"/>. Names, so voice chat's and the camera brain's assemblies are not needed.
    /// </summary>
    private static readonly HashSet<string> Silenced = new(StringComparer.Ordinal)
    {
        "ChangeSettings", "StateManager", "PauseMenu", "PauseMenuGameLink", "PauseMenuPlayerActions", "PauseWipe",
        "UIInputManager", "UIAlwaysSelect", "LoadNewScene", "ChatArayuz", "VoiceChatManager", "GamepadManager",
        "GamepadPrompts", "HostMigration", "PlayingAudioLogger", "DissonanceComms", "MirrorIgnoranceCommsNetwork",
        "VoiceBroadcastTrigger", "VoiceReceiptTrigger", "CinemachineBrain",
    };

    private static GameObject Root(Il2CppReferenceArray<GameObject> roots, string name)
    {
        foreach (var root in roots)
            if (root != null && root.name == name) return root;
        return null;
    }

    /// <summary>The decorations' roots, by "root" or "root/child path", as the bar's own files name them.</summary>
    private static void Find(Il2CppReferenceArray<GameObject> roots, string[] paths, List<GameObject> found)
    {
        found.Clear();
        foreach (string path in paths)
        {
            int cut = path.IndexOf('/');
            var root = Root(roots, cut < 0 ? path : path.Substring(0, cut));
            if (root == null) continue;
            if (cut < 0) { found.Add(root); continue; }
            var child = root.transform.Find(path.Substring(cut + 1));
            if (child != null) found.Add(child.gameObject);
        }
    }

    /// <summary>The decorations up or down as the switches say. Never at a real table: only in this walk's own bar.</summary>
    private void Dress()
    {
        foreach (var part in _christmasParts)
            if (part != null && part.activeSelf != _christmas) part.SetActive(_christmas);
        foreach (var part in _halloweenParts)
            if (part != null && part.activeSelf != _halloween) part.SetActive(_halloween);
    }

    // ------------------------------------------------------------------ the way back

    /// <summary>
    /// The main menu, the game's own way (as its own code leaves a bar: the menu scene by name). Not
    /// while a connection runs: then the game has a scene change of its own under way, and the walk
    /// stays out of it, but the walk's bar it leaves the player in (<paramref name="bar"/>, its scene's
    /// handle, 0 for none) is watched in case that connection ends first (<see cref="LookAfterLeftBar"/>).
    /// Nothing if the menu is up already, unless <paramref name="barJustUp"/>: a bar the walk loaded
    /// has just come up, so the menu is gone whatever the active scene still reads.
    /// </summary>
    private static void BackToMenu(string why, int bar, bool barJustUp = false)
    {
        try
        {
            if (NetworkClient.active || NetworkServer.active)
            {
                Plugin.Log.LogInfo($"[preview] barwalk: not loading the main menu ({why}): a connection is running, and its scene is the game's to change" +
                                   (bar != 0 ? $"; the bar is watched for {LeftBarSeconds:0} s in case the connection ends first" : ""));
                BarWalkSession.Over();
                if (bar != 0) LeaveToGame(bar);
                return;
            }
            if (!barJustUp && SceneManager.GetActiveScene().name == MenuScene)
            {
                BarWalkSession.Over();
                return;
            }
            string manager = LetNetworkManagerGo(bar);
            BarWalkSession.Leaving(why);
            SceneManager.LoadScene(MenuScene);
            Plugin.Log.LogInfo($"[preview] barwalk: back to the main menu ({why})");
            Plugin.Log.LogInfo($"[preview] barwalk: {manager}");
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[preview] barwalk: could not load the main menu ({why}): {Short(e)}");
        }
    }

    /// <summary>
    /// The game's network manager goes with the bar (<paramref name="bar"/>, its scene's handle) as the
    /// main menu loads, so the menu makes a fresh one of its own, as at the game's start. Mirror does the
    /// same whenever the game goes back to the menu from a table: it moves the manager, kept across scenes
    /// since the menu made it, into the scene being left. Without this the old one is kept and the menu's
    /// new one is thrown away as a second copy; the lobby code on the old one still points at the buttons
    /// of the menu it came with, and HOST GAME then fails in the game's own code until the game restarts.
    /// Only from BackToMenu's load, so never while a connection runs. Says what it did; never throws.
    /// </summary>
    private static string LetNetworkManagerGo(int bar)
    {
        try
        {
            var manager = NetworkManager.singleton;
            if (manager == null) return "no network manager to let go";
            var kept = manager.gameObject;
            if (kept.scene.name != "DontDestroyOnLoad") return "the network manager is not one kept across scenes, so it is left as it is";
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.handle != bar || !scene.isLoaded) continue;
                SceneManager.MoveGameObjectToScene(kept, scene);
                return "the game's network manager goes with the bar, so the main menu makes a fresh one";
            }
            return "the bar's scene was not found, so the game's network manager is kept";
        }
        catch (Exception e)
        {
            return $"the game's network manager could not go with the bar ({Short(e)})";
        }
    }

    // ------------------------------------------------------------------ a bar left to a connection of the game's

    /// <summary>The walk's bar the game is in, left to a connection of the game's: watched from now (<see cref="LookAfterLeftBar"/>).</summary>
    private static void LeaveToGame(int bar)
    {
        _leftBar = bar;
        _leftBarUntil = Time.unscaledTime + LeftBarSeconds;
        _leftBarClear = -1f;
        BarWalkSession.BarLeftToGame = true;
    }

    private static void ForgetLeftBar()
    {
        _leftBar = 0;
        _leftBarUntil = -1f;
        _leftBarClear = -1f;
        BarWalkSession.BarLeftToGame = false;
    }

    /// <summary>
    /// From the hub's frame, every frame while a bar of the walk's is left to a connection of the
    /// game's (<see cref="BarWalkSession.BarLeftToGame"/>). That connection brings its own scene next,
    /// and the scene-loaded step stops the watch as any scene comes up. But a connection that ends
    /// first (a join refused, a host gone) leaves the player in that bar, quieted, with no pause menu,
    /// and nothing of the game's takes them out. So once that bar is still the scene, no connection
    /// runs and no scene is on its way, and that has held for <see cref="LeftBarSettle"/>: the main
    /// menu, the walk's own way back, once. Never in any other scene (a table's or a lobby's is
    /// another), never while a connection runs, and no longer than <see cref="LeftBarSeconds"/>,
    /// which it says once. The mod's own Quick Join and BOTS are not waited for: their ticks stand
    /// aside in a bar the hub still counts as the walk's, so their flags may not move there, and the
    /// main menu is where they run. Never throws.
    /// </summary>
    internal static void LookAfterLeftBar()
    {
        try
        {
            if (!BarWalkSession.BarLeftToGame) return;
            float now = Time.unscaledTime;
            var active = SceneManager.GetActiveScene();
            string busy = _leftBar == 0 || active.handle != _leftBar ? $"the scene is {active.name}, not the bar"
                        : NetworkClient.active || NetworkServer.active ? "a connection is still running"
                        : SceneOnItsWay() ? "a scene is still on its way"
                        : null;

            // Clear only counts from before the deadline, so the watch ends by then and a second.
            if (busy != null) _leftBarClear = -1f;
            else if (_leftBarClear < 0f && now < _leftBarUntil) _leftBarClear = now;

            if (busy == null && _leftBarClear >= 0f)
            {
                if (now - _leftBarClear < LeftBarSettle) return;
                int bar = _leftBar;
                ForgetLeftBar();
                BackToMenu("the connection the bar was left to ended with the bar still up", bar);
                return;
            }

            if (now < _leftBarUntil) return;
            Plugin.Log.LogInfo($"[preview] barwalk: the bar left to a connection is no longer watched after {LeftBarSeconds:0} s " +
                               $"({busy ?? "it was not looked at in time"})");
            ForgetLeftBar();
        }
        catch (Exception e)
        {
            ForgetLeftBar();
            Plugin.Log.LogWarning($"[preview] barwalk: watching the bar left to a connection failed, so it is no longer watched: {Short(e)}");
        }
    }

    /// <summary>
    /// A scene in the game's list that is not loaded: on its way in, or on its way out. Either way a
    /// scene change is under way, the game's own (the network manager's offline scene, if it has one).
    /// </summary>
    private static bool SceneOnItsWay()
    {
        int count = SceneManager.sceneCount;
        for (int i = 0; i < count; i++)
            if (!SceneManager.GetSceneAt(i).isLoaded) return true;
        return false;
    }

    // ------------------------------------------------------------------ small things

    private string PhaseWords() => _phase switch
    {
        Phase.Picking => "picking a bar",
        Phase.Loading => $"loading {_bar?.Name}",
        _ => $"walking in {_bar?.Name}",
    };

    private static string OnOff(bool on) => on ? "on" : "off";

    private static string Xz(float x, float z) => $"({x:0.00}, {z:0.00})";

    private static string Short(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }
}
