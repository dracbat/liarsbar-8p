using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsBar8P;

/// <summary>
/// The developers' darts, set up on the main menu for <see cref="DartsPreview"/>, with everything
/// their town would have given them.
///
/// <b>Their code plays the game.</b> Their darts (TownDarts) aim, sway and tremble the crosshair,
/// hold the one focus a round, charge and judge the power meter, launch each dart, fly it in its
/// arc, stick it, and score it, with their own settings and their own screen's code. They are a
/// component on an object of the preview's own, switched off so Unity never runs them by itself
/// (their Update would ask the network whether it is the server); the preview calls their client
/// frame and their late frame itself (<see cref="Frame"/>, <see cref="Late"/>).
///
/// <b>What their town would have given them</b>, the preview's own stand-ins:
///   - a board for them to measure and score: a slab the size of theirs that is never drawn
///     (forceRenderingOff), the bull's trigger, and a scoring area for the outer bull and for each
///     ring of each number, as their own scoring takes them (the lowest of the areas a dart is in
///     counts); all far under the menu's bar, where nothing of the menu can meet them;
///   - the throw line on the floor 2.6 m in front of it;
///   - a thrower: a town character of the preview's own, switched off before anything was added and
///     never woken (no Awake, no network, no body), standing on the line, seated at the darts' seat.
///     It is the local player, and on the town's list of players, only for the length of the
///     developers' own calls, so nothing else in the game ever sees a town player;
///   - the town's camera for the darts view: a camera that never draws, posed each frame where their
///     code says the darts view is (their ViewPose: straight at the board, no perspective), and
///     their camera's own component on it, asleep, as the town's current camera. Their screen
///     places its crosshair, power meter and points with it; the preview draws the board and the
///     darts flat on its window with it (<see cref="DartsDrawing"/>), so everything lines up;
///   - their town server's two jobs: a throw is launched on this PC and never sent
///     (<see cref="DartsThrow"/>), and when their code asks to leave the line after a round's
///     last dart, a new round is begun, as their server's reset does;
///   - a stand-in for their darts screen, which is not in the game, for their code to animate
///     (<see cref="DartsScreen"/>).
///
/// Nothing else of theirs runs: no sound (their throw and hit sounds are not in the game), no
/// figures round the board, no spot light, no seat, no server. Their darts have nothing to do with
/// coins, the game's settings, Steam or quitting (checked in their code: none of those is named in
/// it).
/// </summary>
internal sealed partial class DartsStage
{
    private const string BoldFace = "Fonts & Materials/Oswald Bold SDF";

    /// <summary>The floor under the board: far under the menu's bar, where no camera, light or ray of the menu's reaches.</summary>
    private static readonly Vector3 Floor = new(0f, -1000f, 0f);

    /// <summary>The bull's height over the floor, a regulation board's.</summary>
    private const float BoardHeight = 1.73f;

    /// <summary>The throw line's distance from the board, the developers' own (their camera's settings assume it).</summary>
    private const float LineDistance = 2.6f;

    /// <summary>The slab's thickness: their board's is about this (its bounds were 0.069 m deep).</summary>
    private const float BoardDepth = 0.069f;

    /// <summary>The scoring areas' depth, either side of the board's face: their scoring's ray crosses 0.3 m either side.</summary>
    private const float AreaDepth = 0.04f;

    /// <summary>Straight pieces in a scoring area's outer arc.</summary>
    private const int ArcSteps = 6;

    /// <summary>How far the stand-in dart's pivot stands out of the board when it sticks: its tip is then 1.5 cm in.</summary>
    private const float PivotOut = 0.09f;

    /// <summary>The layer Unity's own ray tests leave out, for every object here.</summary>
    private const int IgnoreRaycast = 2;

    /// <summary>A round's last dart: after their own end pause and this much more with no word from their code, a new round anyway.</summary>
    private const float RoundBackstop = 2.5f;

    /// <summary>Points within this distance of a wire or an edge are not held against the scoring check: either side is fair there.</summary>
    private const double CheckMargin = 0.002;

    /// <summary>Seconds after opening before a scoring check that found nothing is asked again.</summary>
    private const float RecheckAfter = 0.5f;

    // ------------------------------------------------------------------ what the patch and the probe ask

    /// <summary>The stage that is open, or null.</summary>
    internal static DartsStage Current { get; private set; }

    /// <summary>The preview's own darts while it is open: the throw patch answers for them and for nothing else.</summary>
    private static IntPtr _own;

    private static string _code;
    private static string _missing;
    private static float _nextLook;

    // ------------------------------------------------------------------ this open

    private readonly PreviewWindow _window;
    private readonly List<UnityEngine.Object> _made = new();
    private GameObject _root;
    private Transform _board;
    private TownDarts _darts;
    private TownAvatar _thrower;
    private Camera _camera;
    private TownCamera _townCamera;
    private DartsScreen _screen;
    private DartsDrawing _drawing;
    private TextMeshProUGUI _roundLine, _bestLine;
    private string _screenKind = "none";
    private string _check = "not run";
    private float _side = 1f, _near;
    private float _openedAt, _recheckAt = -1f;
    private bool _built;

    // The rounds, as the player sees them.
    private int _round = 1, _roundPoints, _roundDarts, _lastPoints = -1;
    private int _rounds, _thrownAll, _bulls, _best;
    private readonly HashSet<int> _counted = new();
    private int _lastSession;

    private DartsStage(PreviewWindow window) { _window = window; }

    /// <summary>A stage for this window, nothing built yet.</summary>
    internal static DartsStage Make(PreviewWindow window) => new(window);

    /// <summary>The preview's own darts, while it is open: the only ones its throw patch answers for.</summary>
    internal static bool Owns(TownDarts darts) => darts != null && _own != IntPtr.Zero && darts.Pointer == _own;

    /// <summary>Everything the darts need is still there (a scene change takes it all with the menu).</summary>
    private bool Up => _root != null && _darts != null && _thrower != null && _camera != null && _drawing != null;

    // ------------------------------------------------------------------ before opening

    /// <summary>
    /// Whether the darts can open on this copy now, and why not: cheap, as the hub asks it once a
    /// second. The developers' darts code must be in this game, by name, which runs none of it (their
    /// classes' own set-up included) for a player who never opens it; and the game's face must be
    /// loaded, looked for at most every few seconds.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CanOpen(out string why)
    {
        _code ??= Code() ?? "";
        if (_code.Length > 0)
        {
            why = _code;
            return false;
        }

        float now = Time.unscaledTime;
        if (now >= _nextLook)
        {
            _nextLook = now + (_missing == null ? 5f : 15f);
            _missing = Missing();
        }
        why = _missing;
        return why == null;
    }

    /// <summary>The methods of theirs the preview calls or patches, by name and number of arguments.</summary>
    private static readonly (string Type, string Method, int Args)[] Calls =
    {
        ("TownDarts", "ClientUpdate", 0), ("TownDarts", "LateUpdate", 0), ("TownDarts", "Throw", 2),
        ("TownDarts", "Launch", 3), ("TownDarts", "ViewPose", 4), ("TownDarts", "OnBoard", 1),
        ("TownDarts", "ScoreAt", 1), ("TownDarts", "IsBullseye", 1), ("TownDarts", "MeasureBoard", 0),
        ("TownDarts", "PowerMiss", 2), ("TownDarts", "Clamp", 1), ("TownDarts", "RightGap", 2),
        ("TownDarts", "EnsureGauge", 0), ("TownDarts", "MakeRing", 0), ("TownDarts", "MakeWhite", 0),
        ("TownDartsScore", "Play", 1), ("TownDartsScore", "Tick", 2), ("TownDartsScore", "Clear", 0),
        ("TownDartsBullseye", "Play", 1), ("TownDartsBullseye", "Tick", 2), ("TownDartsBullseye", "Clear", 0),
        ("TownDartsGauge", "SetRightGap", 2), ("TownDartsGauge", "Layout", 0),
    };

    /// <summary>
    /// Why the darts code cannot be used in this game, or null. Only class records and method names
    /// are asked, which runs none of their code. The names go to the log only.
    /// </summary>
    private static string Code()
    {
        try
        {
            foreach (string type in new[] { "TownDarts", "TownAvatar", "TownCamera", "TownLocalInput", "TownDartsUi",
                                            "TownDartsScore", "TownDartsBullseye", "TownDartsGauge", "TownDartsHitArea" })
                if (Class(type) == IntPtr.Zero) return $"the developers' darts code is not in this copy of the game (no {type})";
            foreach (var (type, method, args) in Calls)
                if (IL2CPP.il2cpp_class_get_method_from_name(Class(type), method, args) == IntPtr.Zero)
                    return $"the developers' darts code is not as this preview was checked on (no {type}.{method})";
            return null;
        }
        catch (Exception e) { return $"the developers' darts code could not be looked up ({e.GetType().Name}: {e.Message})"; }
    }

    private static IntPtr Class(string name) => IL2CPP.GetIl2CppClass("Assembly-CSharp.dll", "Town", name);

    /// <summary>What the darts need from the game and cannot be found, or null when it is all there.</summary>
    private static string Missing() => Face() == null ? "the game's own face is not loaded" : null;

    private static TMP_FontAsset Face() => ModCanvas.Load(BoldFace) ?? ModCanvas.GameFont();

    // ------------------------------------------------------------------ opening

    /// <summary>
    /// Everything up. Null when it is, or why the darts cannot run here, with nothing built. Throws if
    /// the developers' own code fails while it is set up: the hub then closes the window
    /// (<see cref="Close"/> undoes whatever was built) and keeps the preview off for the session.
    /// </summary>
    internal string Build()
    {
        var face = Face();
        if (face == null) return "the game's own face is not loaded";

        // The day the developers' own darts are loaded, theirs are the darts: the preview stands aside.
        var loaded = TownDarts.Instance;
        if (loaded != null) return "a dartboard of the developers' own is loaded in this game, so the preview stands aside";

        Current = this;
        _built = true;
        _openedAt = Time.unscaledTime;
        DartsDrawing.StartPicture();   // the board's picture, on a worker thread while the rest is set up

        var store = _window.Store;
        _best = store.GetInt("best");
        _rounds = store.GetInt("rounds");

        // One root for everything, asleep until it is all in place, and placed before anything is put
        // under it: the scoring areas must be made where they stay (a collider moved later is not
        // where Unity's ray tests look until it is told).
        _root = new GameObject("LB8P_DartsPreview") { layer = IgnoreRaycast };
        _root.SetActive(false);
        _root.transform.position = Floor;
        _window.Own(_root);

        // The board: a slab the size of theirs, facing the line (+z), its face at its own origin.
        var boardGo = Child("LB8P_DartsBoard", _root.transform, new Vector3(0f, BoardHeight, 0f));
        _board = boardGo.transform;
        var slab = Slab(DartsBoard.Radius, BoardDepth);
        boardGo.AddComponent<MeshFilter>().sharedMesh = slab;
        var renderer = boardGo.AddComponent<MeshRenderer>();
        renderer.forceRenderingOff = true;   // never drawn: the preview draws the board itself
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var bull = Capsule(_board, "Bullseye", DartsBoard.InnerBull);

        var line = Child("LB8P_DartsLine", _root.transform, new Vector3(0f, 0f, LineDistance));

        // Their darts, asleep: Unity never runs them; the preview calls their frames.
        var dartsGo = Child("LB8P_Darts", _root.transform, Vector3.zero);
        _darts = dartsGo.AddComponent<TownDarts>();
        _own = _darts.Pointer;
        _darts.enabled = false;
        _darts.board = renderer;
        _darts.throwLine = line.transform;
        _darts.bullseye = bull;
        _darts.dartMesh = null;                         // their darts are drawn by the preview (DartsDrawing)
        _darts.dartMaterials = new Il2CppReferenceArray<Material>(0);
        _darts.dartScale = Vector3.one;
        _darts.dartStuckRotation = Quaternion.identity; // the stand-in dart's tip points along its own -z
        _darts.dartPivotOut = PivotOut;
        _darts.font = face;
        _darts.throwClip = null;                        // their sounds are not in the game: silent, as the arcade shooter is
        _darts.hitClip = null;
        _darts.spotLight = null;

        // The stand-in for their screen, under their darts as theirs would be.
        var ring = DartsArt.Keep(TownDarts.MakeRing(), _made);
        var white = DartsArt.Keep(TownDarts.MakeWhite(), _made);
        var glow = DartsArt.Glow(64, _made);
        try
        {
            _screen = DartsScreen.Build(dartsGo.transform, face, ring, white, glow, _darts.focusColor);
            _darts.uiPrefabInstance = _screen.Ui;
            _screenKind = "the developers' points and BULLSEYE on a stand-in screen";
        }
        catch (Exception e)
        {
            _screen = null;
            _screenKind = "the developers' own plain screen (no points)";
            Plugin.Log.LogWarning($"[preview] darts: the stand-in for their screen could not be made ({e.GetType().Name}: {e.Message}); their own plain screen instead");
        }

        // The thrower: never woken, standing on the line, facing the board, seated at the darts' seat.
        var seat = new GameObject("Thrower") { layer = IgnoreRaycast };
        seat.SetActive(false);
        seat.transform.SetParent(_root.transform, false);
        seat.transform.position = line.transform.position;
        _thrower = seat.AddComponent<TownAvatar>();
        var standing = new TownAvatarState
        {
            Position = line.transform.position,
            Grounded = true,
            FacingYaw = 180f,
            SeatSlot = (byte)(_darts.seat + 1),
            SitPhase = TownSitPhase.Seated,
        };
        _thrower.state = standing;
        _thrower.Shown = standing;

        // The town's camera for the darts view: posed by their code each frame, never drawing.
        var view = Child("DartsView", _root.transform, Vector3.zero);
        _camera = view.AddComponent<Camera>();
        _camera.enabled = false;
        _camera.orthographic = true;
        _townCamera = view.AddComponent<TownCamera>();
        _townCamera.enabled = false;

        // Wake: their darts measure the board (and are the darts), their camera is the town's camera.
        _root.SetActive(true);

        // Measured again now everything is awake, so the board's bounds are its own, whatever order Unity woke them in.
        _darts.MeasureBoard();
        if (!_darts.ready) throw new InvalidOperationException("the developers' darts could not measure the board");
        var normal = _darts.normal;
        if (Vector3.Dot(normal, Vector3.forward) < 0.99f || Mathf.Abs(_darts.radius - DartsBoard.Radius) > 0.01f)
            throw new InvalidOperationException($"the developers' darts measured the board wrongly (facing {normal}, radius {_darts.radius:0.000} m)");
        if (TownCamera.Current == null || TownCamera.Current.Pointer != _townCamera.Pointer) TownCamera.Current = _townCamera;

        // Their view, and the player's right on the board against their code's own.
        PlaceCamera();
        var camRight = _camera.transform.right;
        float side = Vector3.Dot(camRight, _darts.right);
        if (Mathf.Abs(side) < 0.99f || Vector3.Dot(_camera.transform.up, Vector3.up) < 0.99f)
            throw new InvalidOperationException("the developers' darts view is not square to the board");
        _side = side > 0f ? 1f : -1f;

        // The scoring areas, made where they stay, for their scoring to find.
        _darts.hitAreas = Areas(camRight);
        try { Physics.SyncTransforms(); }
        catch (Exception e) { Plugin.Log.LogInfo($"[preview] darts: the physics could not be brought up to date at once ({e.Message}); the scoring check tries again shortly"); }

        // Their code's view is settled at once (as the town's camera settles it), and their thrower is on the line.
        TownCamera.DartsViewSettled = true;
        TownLocalInput.usePressed = false;

        // Their points and BULLSEYE, once, unseen: a part their code cannot use shows now.
        if (_screen != null)
        {
            string fail = _screen.Rehearse(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f), _screen.Canvas.scaleFactor);
            if (fail != null)
            {
                Plugin.Log.LogWarning($"[preview] darts: {fail}; their own plain screen instead");
                _darts.uiPrefabInstance = null;
                UnityEngine.Object.Destroy(_screen.Root);
                _screen = null;
                _screenKind = "the developers' own plain screen (their points could not play)";
            }
        }

        // The board and darts on the window, and the round's lines at its top left.
        _drawing = DartsDrawing.Make(_window, face, _made);
        _roundLine = _window.Label("round", 30f, PreviewUi.Cream, align: TextAlignmentOptions.Left);
        PreviewUi.Hang(_roundLine.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -6f), new Vector2(520f, 40f));
        _bestLine = _window.Label("best", 24f, PreviewUi.Gold, align: TextAlignmentOptions.Left);
        PreviewUi.Hang(_bestLine.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -48f), new Vector2(520f, 34f));
        Lines();

        // The mouse aims: the pointer is the crosshair's while the game has the focus.
        _window.LockCursor = true;

        _lastSession = _darts.session;
        var (agree, _, said) = Check(full: false);
        _check = said;
        if (agree <= 1) _recheckAt = Time.unscaledTime + RecheckAfter;   // nothing found yet: once the physics has caught up

        Plugin.Log.LogInfo($"[preview] darts: open - the developers' darts on a board of the preview's own (radius {_darts.radius:0.000} m, " +
                           $"{_darts.dartsPerGame} darts a round, {AreaList().Count} scoring areas); scoring check: {_check}; screen: {_screenKind}; " +
                           $"best round so far {_best}, {_rounds} round(s) played on this PC");
        return null;
    }

    private GameObject Child(string name, Transform parent, Vector3 at)
    {
        var go = new GameObject(name) { layer = IgnoreRaycast };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        return go;
    }

    /// <summary>A box of the board's size, its front face at z 0 and its back at -depth: what their code measures the board by.</summary>
    private Mesh Slab(float radius, float depth)
    {
        var mesh = new Mesh { name = "LB8P_DartsSlab", hideFlags = HideFlags.HideAndDontSave };
        _made.Add(mesh);
        var corners = new Il2CppStructArray<Vector3>(8);
        for (int i = 0; i < 8; i++)
            corners[i] = new Vector3((i & 1) == 0 ? -radius : radius, (i & 2) == 0 ? -radius : radius, (i & 4) == 0 ? -depth : 0f);
        int[] faces =
        {
            0, 2, 1, 1, 2, 3,   4, 5, 6, 5, 7, 6,   0, 1, 4, 1, 5, 4,
            2, 6, 3, 3, 6, 7,   0, 4, 2, 2, 4, 6,   1, 3, 5, 3, 7, 5,
        };
        mesh.vertices = corners;
        mesh.triangles = new Il2CppStructArray<int>(faces);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>A round trigger through the board's face along its facing: the bull, or the outer bull's area.</summary>
    private Collider Capsule(Transform parent, string name, float radius)
    {
        var go = Child(name, parent, Vector3.zero);
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.direction = 2;   // along z, the board's facing: seen along it, a capsule is a perfect circle
        capsule.radius = radius;
        capsule.height = 0.06f;
        capsule.center = Vector3.zero;
        capsule.isTrigger = true;
        return capsule;
    }

    /// <summary>
    /// The scoring areas as their scoring finds them (a "HitAreas" object under the board, each area
    /// a trigger with their scoring area's component): the outer bull, then each ring of each number
    /// (<see cref="DartsBoard.Outline"/>), as the player sees the board. Made asleep and woken
    /// together, where they stay.
    /// </summary>
    private Transform Areas(Vector3 camRight)
    {
        var holder = Child("HitAreas", _board, Vector3.zero);
        holder.SetActive(false);

        var outer = Capsule(holder.transform, "OuterBull", DartsBoard.OuterBull);
        MarkArea(outer.gameObject, DartRing.OuterBull, 25);

        var face = _darts.face;
        var normal = _darts.normal;
        for (int sector = 0; sector < DartsBoard.Numbers.Length; sector++)
        {
            int number = DartsBoard.Numbers[sector];
            foreach (var (ring, inner, outerEdge) in DartsBoard.Rings)
            {
                var go = Child($"{number} {ring}", holder.transform, Vector3.zero);
                var mesh = Prism(DartsBoard.Outline(sector, inner, outerEdge, ArcSteps), face, normal, camRight);
                var area = go.AddComponent<MeshCollider>();
                area.convex = true;      // before the trigger: Unity takes no trigger that is not convex
                area.isTrigger = true;
                area.sharedMesh = mesh;
                MarkArea(go, (DartRing)(int)ring, number);
            }
        }

        holder.SetActive(true);
        return holder.transform;
    }

    private static void MarkArea(GameObject go, DartRing ring, int number)
    {
        var area = go.AddComponent<TownDartsHitArea>();   // after its collider, which it requires
        area.ring = ring;
        area.number = number;
    }

    /// <summary>A flat outline (as the player sees the board) made a thin slab through the board's face, in the board's own space.</summary>
    private Mesh Prism(List<(double X, double Y)> outline, Vector3 face, Vector3 normal, Vector3 camRight)
    {
        var mesh = new Mesh { name = "LB8P_DartsArea", hideFlags = HideFlags.HideAndDontSave };
        _made.Add(mesh);
        int n = outline.Count;
        var points = new Il2CppStructArray<Vector3>(2 * n);
        for (int i = 0; i < n; i++)
        {
            var (x, y) = outline[i];
            var onFace = face + camRight * (float)x + Vector3.up * (float)y;
            points[i] = _board.InverseTransformPoint(onFace + normal * (AreaDepth * 0.5f));
            points[n + i] = _board.InverseTransformPoint(onFace - normal * (AreaDepth * 0.5f));
        }

        var faces = new List<int>();
        for (int i = 1; i < n - 1; i++)
        {
            faces.Add(0); faces.Add(i); faces.Add(i + 1);               // the front, a fan (the outline is convex)
            faces.Add(n); faces.Add(n + i + 1); faces.Add(n + i);       // the back
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            faces.Add(i); faces.Add(n + i); faces.Add(j);               // the sides
            faces.Add(j); faces.Add(n + i); faces.Add(n + j);
        }
        mesh.vertices = points;
        mesh.triangles = new Il2CppStructArray<int>(faces.ToArray());
        mesh.RecalculateBounds();
        return mesh;
    }

    private List<TownDartsHitArea> AreaList()
    {
        var found = new List<TownDartsHitArea>();
        var holder = _darts != null ? _darts.hitAreas : null;
        if (holder == null) return found;
        foreach (var area in holder.GetComponentsInChildren<TownDartsHitArea>(true))
            if (area != null) found.Add(area);
        return found;
    }

    // ------------------------------------------------------------------ the two kinds of board point

    /// <summary>A point as the player sees the board (metres, x right, y up) as the developers' code knows it.</summary>
    private Vector2 ToBoard(double x, double y) => new((float)(x * _side), (float)y);

    /// <summary>A point of the developers' board as the player sees it.</summary>
    private (double X, double Y) ToView(Vector2 point) => (point.x * _side, point.y);

    /// <summary>Where their darts view puts a point the player sees on the board, in screen pixels (z: its distance from the camera).</summary>
    private Vector3 Project(double x, double y) => _camera.WorldToScreenPoint(_darts.OnBoard(ToBoard(x, y)));

    // ------------------------------------------------------------------ every frame

    /// <summary>
    /// The town's camera posed where their darts view is: straight at the board, no perspective, the
    /// whole screen (the developers' mouse aim takes its size from the screen's height).
    /// </summary>
    private void PlaceCamera()
    {
        _darts.ViewPose(out var position, out var rotation, out float size, out float near);
        _camera.transform.SetPositionAndRotation(position, rotation);
        if (!_camera.orthographic) _camera.orthographic = true;
        _camera.orthographicSize = size;
        _camera.nearClipPlane = near;
        _camera.farClipPlane = near + 40f;
        _camera.rect = new Rect(0f, 0f, 1f, 1f);
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        if (Mathf.Abs(_camera.aspect - aspect) > 1e-4f) _camera.aspect = aspect;
        _near = near;
    }

    /// <summary>
    /// The thrower is the town's local player, and on its list of players, for the developers' own
    /// calls only. Taken off again as soon as each call ends, whatever happens in it.
    /// </summary>
    private void Seat(bool on)
    {
        var players = TownAvatar.all;
        if (on)
        {
            TownAvatar.Local = _thrower;
            if (players != null && !players.Contains(_thrower)) players.Add(_thrower);
            return;
        }
        var local = TownAvatar.Local;
        if (local == null || _thrower == null || local.Pointer == _thrower.Pointer) TownAvatar.Local = null;
        if (players != null && _thrower != null) players.Remove(_thrower);
    }

    /// <summary>From the hub's frame: the ways out their keys name, the camera, the test bot, their client frame, then the points and the rounds.</summary>
    internal void Frame()
    {
        if (!Up)
        {
            _window.Leave();
            return;
        }

        // Their key line names E (a pad's X) to leave the line: here that leaves the window, as ESC does.
        if (Input.GetKeyDown(KeyCode.E) || PreviewPad.Down(KeyCode.JoystickButton2))
        {
            Plugin.Log.LogInfo("[preview] darts: the player left the line (their own leave key)");
            _window.Leave();
            return;
        }

        PlaceCamera();
        _bot?.Step();

        Seat(true);
        try { _darts.ClientUpdate(); }
        finally { Seat(false); }

        Landed();
        RoundEnd();

        if (_recheckAt > 0f && Time.unscaledTime >= _recheckAt)
        {
            _recheckAt = -1f;
            Recheck();
        }
    }

    /// <summary>
    /// Their scoring found none of the board's scoring areas as it opened: asked again once the
    /// physics has caught up, then, if still none, with the areas made solid (their scoring's own
    /// ray test may pass by triggers in this game). If it still finds none, every dart would score
    /// nothing: the preview closes rather than show that, and is off for the session.
    /// </summary>
    private void Recheck()
    {
        var (agree, asked, said) = Check(full: false);
        _check = said;
        Plugin.Log.LogInfo($"[preview] darts: scoring check again: {said}");
        if (agree > 1) return;

        int made = 0;
        foreach (var collider in _board.GetComponentsInChildren<Collider>(true))
        {
            if (collider == null || !collider.isTrigger) continue;
            collider.isTrigger = false;
            made++;
        }
        try { Physics.SyncTransforms(); }
        catch { /* asked as it is */ }
        (agree, asked, said) = Check(full: false);
        _check = $"{said} (with the areas solid)";
        Plugin.Log.LogWarning($"[preview] darts: their scoring found no area among triggers; {made} area(s) made solid: {said}");
        if (agree <= 1)
            throw new InvalidOperationException($"the developers' scoring finds none of the board's scoring areas ({agree} of {asked}), so every dart would score nothing");
    }

    /// <summary>From the hub's late frame: their late frame (the dart in hand, their screen), then the board and darts on the window, and the round's lines.</summary>
    internal void Late()
    {
        if (!Up) return;
        PlaceCamera();

        Seat(true);
        try { _darts.LateUpdate(); }
        finally { Seat(false); }

        PlainScreenOver();
        _screen?.SayWord();
        _drawing.Draw(Project, _camera, _near, InPlay());
        Lines();
    }

    /// <summary>Their own plain screen, when it is the one: built by their code with a low order, put over the window's backing.</summary>
    private void PlainScreenOver()
    {
        if (_screen != null) return;
        var root = _darts.uiRoot;
        var canvas = root != null ? root.GetComponent<Canvas>() : null;
        if (canvas != null && canvas.sortingOrder != PreviewWindow.OwnCanvasOrder) canvas.sortingOrder = PreviewWindow.OwnCanvasOrder;
    }

    /// <summary>Where each dart their code has in play is this frame: those thrown this round, and the one in hand.</summary>
    private List<(Vector3, Quaternion)> InPlay()
    {
        var darts = new List<(Vector3, Quaternion)>();
        var flights = _darts.flights;
        if (flights != null)
            for (int i = 0; i < flights.Count; i++) Add(flights[i]);
        Add(_darts.held);
        return darts;

        void Add(TownDarts.Dart dart)
        {
            var go = dart?.Go;
            if (go == null || !go.activeInHierarchy) return;
            var t = go.transform;
            darts.Add((t.position, t.rotation));
        }
    }

    /// <summary>Darts still in the air (or about to leave the hand).</summary>
    private int InFlight()
    {
        int n = 0;
        var flights = _darts.flights;
        if (flights == null) return 0;
        for (int i = 0; i < flights.Count; i++)
        {
            var dart = flights[i];
            if (dart != null && dart.Flying) n++;
        }
        return n;
    }

    /// <summary>Each dart that has landed since the last frame: its points, by their scoring, for the round's line and the log.</summary>
    private void Landed()
    {
        if (_darts.session != _lastSession)
        {
            // A new round of their code's (the preview's reset): its darts are counted afresh.
            _lastSession = _darts.session;
            _counted.Clear();
        }

        var flights = _darts.flights;
        if (flights == null) return;
        for (int i = 0; i < flights.Count; i++)
        {
            var dart = flights[i];
            if (dart == null || dart.Flying || dart.LandedAt < 0f || !_counted.Add(dart.Index)) continue;

            var at = dart.To;
            int points = _darts.ScoreAt(at);
            var (x, y) = ToView(at);
            int shown = DartsBoard.Score(x, y, out var area, out int number);
            _roundPoints += Math.Max(0, points);
            _roundDarts++;
            _thrownAll++;
            _lastPoints = points;
            if (area == DartsBoard.Area.Bull && points == _darts.bullseyePoints) _bulls++;

            string differs = points != shown && DartsBoard.FromEdge(x, y) > CheckMargin ? $" (the board shows {shown})" : "";
            Plugin.Log.LogInfo($"[preview] darts: dart {dart.Index + 1} of round {_round} landed in {DartsBoard.Say(area, number)} " +
                               $"at ({x:0.000}, {y:0.000}) m: {points} point(s){differs}; round {_roundPoints}");
        }
    }

    /// <summary>
    /// The end of a round. After its last dart their code asks to leave the line (it presses the
    /// town's use key for the player), which their server answers by resetting the board; the
    /// preview answers it so, with a new round. If their code never asks, a new round begins anyway
    /// a little after their own end pause.
    /// </summary>
    private void RoundEnd()
    {
        if (TownLocalInput.usePressed)
        {
            TownLocalInput.usePressed = false;
            NewRound("their code asked to leave the line after the round's last dart");
            return;
        }
        float landed = _darts.lastLandedAt;
        if (_darts.localThrown >= _darts.dartsPerGame && InFlight() == 0 && landed >= 0f &&
            Time.unscaledTime >= landed + _darts.endPause + RoundBackstop)
            NewRound("the round's last dart landed a while ago");
    }

    /// <summary>The round kept (a whole one), and the board cleared for the next, as their server's reset does.</summary>
    private void NewRound(string why)
    {
        if (_roundDarts > 0)
        {
            _rounds++;
            bool whole = _roundDarts >= _darts.dartsPerGame;
            bool record = whole && _roundPoints > _best;
            if (record) _best = _roundPoints;
            var store = _window.Store;
            store.Set("rounds", _rounds);
            store.Set("darts", store.GetInt("darts") + _roundDarts);
            if (record) store.Set("best", _best);
            store.Save();   // now, as the other previews keep a record: a game quit with the darts open never saves them
            Plugin.Log.LogInfo($"[preview] darts: round {_round}: {_roundPoints} point(s) with {_roundDarts} dart(s)" +
                               $"{(record ? " - the best round on this PC" : $"; best {_best}")} ({why})");
        }

        _darts.session = _darts.session + 1;   // their server's reset, written as their server would (no network write)
        _round++;
        _roundPoints = 0;
        _roundDarts = 0;
        _lastPoints = -1;
        _counted.Clear();
    }

    /// <summary>The round's lines at the window's top left, in the game's language.</summary>
    private void Lines()
    {
        if (_roundLine != null)
        {
            string round = Words.F(DartsWords.Round, _roundPoints);
            if (_screen == null && _lastPoints >= 0) round += "      " + Words.F(DartsWords.LastDart, _lastPoints);
            if (_roundLine.text != round) _roundLine.text = round;
        }
        if (_bestLine != null)
        {
            string best = Words.F(DartsWords.Best, _best);
            if (_bestLine.text != best) _bestLine.text = best;
        }
    }

    // ------------------------------------------------------------------ the scoring check

    /// <summary>
    /// Their scoring asked about the middle of every area of the board (and, <paramref name="full"/>,
    /// a sweep across it), against the board as it is drawn: their scoring areas are the preview's
    /// own, so this proves them in the game itself. Points close to a wire are not held against it.
    /// </summary>
    private (int Agree, int Asked, string Said) Check(bool full)
    {
        int asked = 0, agree = 0;
        var wrong = new List<string>();

        void Ask(double x, double y)
        {
            int expected = DartsBoard.Score(x, y, out var area, out int number);
            int got = _darts.ScoreAt(ToBoard(x, y));
            asked++;
            if (got == expected) agree++;
            else if (wrong.Count < 4) wrong.Add($"{DartsBoard.Say(area, number)} gave {got}, not {expected}");
        }

        Ask(0.0, 0.0);
        var (ox, oy) = DartsBoard.Centre(DartsBoard.Area.OuterBull, 25);
        Ask(ox, oy);
        foreach (int number in DartsBoard.Numbers)
            foreach (var (ring, _, _) in DartsBoard.Rings)
            {
                var (x, y) = DartsBoard.Centre(ring, number);
                Ask(x, y);
            }
        // Off the doubles, on the numbers' ring: nothing.
        var (mx, my) = DartsBoard.Centre(DartsBoard.Area.Miss, 20);
        Ask(mx, my);

        if (full)
        {
            const int across = 41;
            const double reach = 0.30;
            for (int j = 0; j < across; j++)
                for (int i = 0; i < across; i++)
                {
                    double x = -reach + 2.0 * reach * i / (across - 1), y = -reach + 2.0 * reach * j / (across - 1);
                    if (DartsBoard.FromEdge(x, y) <= CheckMargin) continue;
                    Ask(x, y);
                }
        }

        string said = $"{agree} of {asked} agree";
        return (agree, asked, wrong.Count == 0 ? said : $"{said} - {string.Join("; ", wrong)}");
    }

    // ------------------------------------------------------------------ closing

    /// <summary>
    /// Their own plain screen, when it was the one, made its pictures in code (a ring for the
    /// crosshair, a white for the meter), and their darts' OnDestroy takes the screen's objects but
    /// not those, so each open would have left them behind: they are listed to go with the preview's
    /// own. Only pictures their code made then: a sprite with no name that is not the preview's.
    /// Never throws.
    /// </summary>
    private void KeepPlainScreen()
    {
        try
        {
            var root = _darts != null ? _darts.uiRoot : null;
            if (root == null) return;
            var known = new HashSet<IntPtr>();
            foreach (var thing in _made)
                if (thing != null) known.Add(thing.Pointer);
            foreach (var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                var sprite = image != null ? image.sprite : null;
                if (sprite == null || !string.IsNullOrEmpty(sprite.name) || !known.Add(sprite.Pointer)) continue;
                var texture = sprite.texture;
                if (texture != null && !known.Add(texture.Pointer)) { _made.Add(sprite); continue; }
                DartsArt.Keep(sprite, _made);
            }
        }
        catch (Exception e) { Plugin.Log.LogInfo($"[preview] darts: their plain screen's pictures could not all be listed to go: {e.Message}"); }
    }

    /// <summary>
    /// Everything undone: nobody seated, the town's camera and darts statics clear, the preview's own
    /// pictures and shapes freed. The window destroys the root right after this
    /// (<see cref="PreviewWindow.Own"/>), and with it their darts (their own clean-up runs: the
    /// darts' Instance, their screen), the camera, the thrower and the scoring areas. Never throws;
    /// anything a scene change took already is left alone.
    /// </summary>
    internal void Close()
    {
        if (!_built) return;   // it declined before building anything (Build said why)
        _built = false;
        float open = Time.unscaledTime - _openedAt;

        _bot = null;
        try { Seat(false); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] darts: the thrower did not stand down cleanly: {e.Message}"); }

        try
        {
            TownCamera.DartsViewSettled = false;
            var camera = TownCamera.Current;
            if (camera == null || (_townCamera != null && camera.Pointer == _townCamera.Pointer)) TownCamera.Current = null;
            var darts = TownDarts.Instance;
            if (darts != null && darts.Pointer == _own) TownDarts.Instance = null;
            TownLocalInput.usePressed = false;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] darts: the town's darts state did not clear: {e.Message}"); }

        if (_screen == null) KeepPlainScreen();
        int freed = DartsArt.Destroy(_made);
        Plugin.Log.LogInfo($"[preview] darts: closed after {open:0} s; {_thrownAll} dart(s) thrown, {_bulls} in the bull; best round {_best}; " +
                           $"{freed} picture(s) and shape(s) of the preview's freed");

        _own = IntPtr.Zero;
        _screen = null;
        _drawing = null;
        _root = null;
        _board = null;
        _darts = null;
        _thrower = null;
        _camera = null;
        _townCamera = null;
        _roundLine = _bestLine = null;
        if (Current == this) Current = null;
    }
}
