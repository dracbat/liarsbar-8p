using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Cinemachine;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

// "map opening": the first seconds of a match as numbered pictures, for the test kit.
//
// Said in the lobby, before the start. The game's loading picture is taken twice a second, then, from
// the first frame of the table's scene, a picture every 100 ms (or every frame) until the camera has
// sat at the seat for a second. One log line a picture, with what the player's camera was doing, and one
// at the end that counts the frames in which the game's own bar could be seen, the fastest turn of the
// view in one frame, how near the camera came to somebody else's eyes, how far a scripted look (map turn) got before the
// seat, and when the mouse and voice chat opened.
// Another line has the glide's slow frames. With 30000 ms between the pictures there is none on the way, so these are
// the game's own.
//
// A picture a frame makes each frame some 150 ms long, so a glide is hardly more than a dozen of them. With a fourth
// number the game itself runs that many times slower from the sign to the seat, and the film shows what is between.
// Such a film begins when the sign stands clear. What comes before it goes as fast as in a match that nobody films, so
// everybody at the table is as far with his animation when the camera arrives. With the word "whole" it begins as always.
//
// "map body": everybody at the table as the end of the glide would see them if it went to their seat, from so many
// metres before it. One match shows eight characters, and the sign behind them, beside them and across the table.
//
// "map seat": which seat the host gets in the next matches. The match draws them by lot.
internal static partial class MapTest
{
    private sealed class Opening
    {
        internal string Label;
        internal float Every;
        internal float Longest;
        internal int Lobby;
        internal float T0 = -1f;
        internal float Next;
        internal int Shots;
        internal int Frame0;
        internal float Worst;
        internal int Bare;           // frames that showed the game's bar, uncovered
        internal float BareLast;
        internal float SeatSince = -1f;
        internal float StartedAt = -1f, SwapAt = -1f, MouseAt = -1f, VoiceAt = -1f;
        internal Quaternion Was;
        internal bool Seen;         // the frame before showed the room too, so the view can be compared
        internal float Turn, Turned, TurnedAt;
        internal float Head = -1f, Nearest = -1f, NearestAt;
        internal string HeadOf = "", NearestOf = "";
        internal int Tagless;       // frames of the way without the name tags
        internal float WayTurn, WayTurnAt;                          // the biggest turn in one frame of the way
        internal Vector3 EyeAt;                                     // the seat's camera in the frame before...
        internal Quaternion EyeLook;
        internal bool EyeKnown;
        internal float Jump, JumpAt, JumpTurn, JumpTurnAt;          // ...and how far the head it hangs on jumped in one, after the leave
        internal float Look0 = float.NaN, LookSeat;
        internal float Slower = 1f;
        internal bool Whole;
        internal bool Rolling => Slower <= 1f || Whole || ClearAt >= 0f;
        internal bool Sign, Slow;
        internal float ClearAt = -1f, LeftAt = -1f;
        internal int Glide;
        internal readonly List<string> Long = new();
    }

    private static Opening _opening;
    private static float _turn;

    /// <summary><c>map opening [label] [ms between pictures, 0 = every frame] [longest, seconds] [the glide so many times slower] [whole]</c>.</summary>
    private static void ArmOpening(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var o = new Opening { Label = words.Length > 0 ? words[0] : "opening", Every = 0.1f, Longest = 20f, Lobby = SceneManager.GetActiveScene().handle };
        if (words.Length > 1 && float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float ms)) o.Every = Mathf.Max(0f, ms / 1000f);
        if (words.Length > 2 && float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float longest)) o.Longest = Mathf.Clamp(longest, 1f, 120f);
        if (words.Length > 3 && float.TryParse(words[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float slower)) o.Slower = Mathf.Clamp(slower, 1f, 20f);
        o.Whole = words.Length > 4 && words[4] == "whole";
        _opening = o;
        MapApi.Log($"map opening {o.Label}: armed, a picture every {(o.Every > 0f ? $"{o.Every * 1000f:0} ms" : "frame")} from the scene change");
    }

    /// <summary>Every frame, before the loader's own: nothing unless a driver armed it.</summary>
    internal static void OpeningFrame()
    {
        var o = _opening;
        if (o == null) return;
        try
        {
            if (!Fair.TestsAllowed) { _opening = null; Slow(o, false); return; }
            Film(o);
        }
        catch (Exception e)
        {
            _opening = null;
            Slow(o, false);
            Plugin.Log.LogWarning($"{MapApi.Tag} map opening failed: {e.GetType().Name}: {e.Message}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Film(Opening o)
    {
        float now = Time.realtimeSinceStartup;
        var scene = SceneManager.GetActiveScene();
        if (o.T0 < 0f)
        {
            if (scene.handle == o.Lobby)
            {
                var room = LobbyController.Instance;
                if (room == null || !HouseRules.Locked(room) || now < o.Next) return;
                o.Next = now + 0.5f;
                if (o.Rolling) ScreenCapture.CaptureScreenshot(Shot($"{o.Label}-a{o.Shots++:000}"));
                return;
            }
            o.T0 = now;
            o.Frame0 = Time.frameCount;
            o.Next = now;
            o.Shots = 0;
        }

        float t = now - o.T0;
        if (Time.frameCount > o.Frame0) o.Worst = Mathf.Max(o.Worst, Time.unscaledDeltaTime);
        var m = Manager.Instance;
        bool started = m != null && m.GameStarted;
        if (started && o.StartedAt < 0f) o.StartedAt = t;
        if (MapLoader.Showing && o.SwapAt < 0f) o.SwapAt = t;
        if (!MapLoader.Showing && MapOpening.Shade < 1f) { o.Bare++; o.BareLast = t; }

        var cam = Camera.main;
        var brain = cam != null ? cam.GetComponent<CinemachineBrain>() : null;
        var on = brain != null ? brain.ActiveVirtualCamera : null;
        string who = on != null ? on.Name : "none";
        bool blending = brain != null && brain.IsBlending;
        bool seat = started && on != null && !blending && who != BaseBars.Underground.WaitingCamera && who != MapOpening.CameraName && MapOpening.Shade <= 0f;
        Turns(o, cam, t, seat);
        if (o.VoiceAt < 0f && VoiceChat.LocalVoiceOpen) o.VoiceAt = t;
        if (!seat) o.SeatSince = -1f;
        else if (o.SeatSince < 0f) o.SeatSince = t;
        bool last = t > o.Longest || (o.SeatSince >= 0f && t - o.SeatSince > 1f && !MapLoader.Busy);
        if (o.LeftAt >= 0f && (o.SeatSince < 0f || o.SeatSince == t))
        {
            o.Glide++;
            Heads(o, cam, t);
            if (!TagsIn(cam)) o.Tagless++;
            if (o.Turn > o.WayTurn) { o.WayTurn = o.Turn; o.WayTurnAt = t - o.LeftAt; }
            if (Time.unscaledDeltaTime > 0.025f) o.Long.Add(string.Format(CultureInfo.InvariantCulture, "{0:F2}:{1:F0}", t - o.LeftAt, Time.unscaledDeltaTime * 1000f));
        }
        if (who == MapOpening.CameraName)
        {
            o.Sign = true;
            if (started && MapOpening.Shade <= 0f && o.ClearAt < 0f) o.ClearAt = t;
            // Just before it leaves: the first frames of the way count too, and everybody at the table moves on as in a game that nobody films.
            if (o.ClearAt >= 0f && t - o.ClearAt > MapOpening.HoldLeast - 0.2f && !last) Slow(o, true);
        }
        else if (o.Sign)
        {
            if (o.LeftAt < 0f) o.LeftAt = t;
            Slow(o, !seat && !last);
        }

        if ((now >= o.Next && o.Rolling) || last)
        {
            o.Next = Mathf.Max(o.Next + o.Every, now + o.Every * 0.5f);
            string name = $"{o.Label}-{o.Shots++:000}";
            ScreenCapture.CaptureScreenshot(Shot(name));
            var at = cam != null ? MapSpace(cam.transform.position) : Vector3.zero;
            MapApi.Log(string.Format(CultureInfo.InvariantCulture,
                "map opening {0}: t={1:F3} frame={2} worst={3:F0}ms map={4} started={5} cover={13:F2} cam={6}{7} at=({8:F2}, {9:F2}, {10:F2}) yaw={11:F0} fov={12:F0} seat={14:F2} away={15} turn={16:F1} lean={20:F1} head={17:F2}{18} tags={19}",
                name, t, Time.frameCount - o.Frame0, o.Worst * 1000f, MapLoader.Showing, started, who, blending ? " (blending)" : "",
                at.x, at.y, at.z, cam != null ? cam.transform.eulerAngles.y : 0f, cam != null ? cam.fieldOfView : 0f, MapOpening.Shade, ToSeat(cam), MapOpeningBody.Away, o.Turn, o.Head, o.HeadOf, TagsIn(cam) ? "in" : "out", cam != null ? Mathf.DeltaAngle(0f, cam.transform.eulerAngles.z) : 0f));
            o.Worst = 0f;
        }
        if (!last) return;

        _opening = null;
        Slow(o, false);
        MapApi.Log(string.Format(CultureInfo.InvariantCulture,
            "map opening {0} result: pictures={1} frames={2} started={3:F2} swap={4:F2} seat={5:F2} bareFrames={6} bareLast={7:F2} fastestTurn={8:F1} at={9:F2} lookedBeforeSeat={10:F1} mouse={11:F2} voice={12:F2} nearestHead={13:F2}{14} at={15:F2}",
            o.Label, o.Shots, Time.frameCount - o.Frame0, o.StartedAt, o.SwapAt, o.SeatSince, o.Bare, o.BareLast, o.Turned, o.TurnedAt, o.LookSeat, o.MouseAt, o.VoiceAt, o.Nearest, o.NearestOf, o.NearestAt));
        if (o.LeftAt >= 0f)
            MapApi.Log(string.Format(CultureInfo.InvariantCulture, "map opening {0} way: left {1:F2} s after the start, {2:F2} s long, the biggest turn in a frame {3:F1} degrees after {4:F2} s; the own head jumped {5:F0} cm at {6:F2} s and {7:F1} degrees at {8:F2} s after the start",
                o.Label, o.LeftAt - o.StartedAt, o.SeatSince - o.LeftAt, o.WayTurn, o.WayTurnAt, o.Jump * 100f, o.JumpAt, o.JumpTurn, o.JumpTurnAt));
        if (o.LeftAt >= 0f) MapApi.Log($"map opening {o.Label} glide: frames={o.Glide}, without name tags {o.Tagless}, now they are {(TagsIn(cam) ? "in the picture" : "STILL OUT OF IT")}, over 25 ms (at s:ms): {(o.Long.Count == 0 ? "none" : string.Join(" ", o.Long))}");
        SayEyes(o.Label, cam);
    }

    private static void Slow(Opening o, bool on)
    {
        if (o.Slower <= 1f || o.Slow == on) return;
        o.Slow = on;
        Time.timeScale = on ? 1f / o.Slower : 1f;
        MapApi.Log($"map opening {o.Label}: the game runs {(on ? $"{o.Slower:0.#} times slower from here to the seat" : "at its own pace again")}");
    }

    /// <summary>How far the picture is taken from the player's own seat's camera, in metres; -1 while there is none.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float ToSeat(Camera cam)
    {
        var me = DiceTable.Local;
        var eye = me != null ? me.VRCamera : null;
        return cam != null && eye != null ? Vector3.Distance(cam.transform.position, eye.transform.position) : -1f;
    }

    private const int TagLayer = 1 << 5;
    /// <summary>The name tags are drawn: the picture's camera takes in the game's interface layer.</summary>
    private static bool TagsIn(Camera cam) => cam == null || (cam.cullingMask & TagLayer) != 0;

    /// <summary>How near the camera is to somebody else's eyes, and to the box round that head and its hat.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Heads(Opening o, Camera cam, float t)
    {
        var me = DiceTable.Local;
        if (cam == null || me == null) return;
        var at = cam.transform.position;
        CharController who = null;
        int slot = -1;
        o.Head = -1f;
        foreach (var p in Dev.TablePlayers())
        {
            var one = p != null ? p.GetComponent<CharController>() : null;
            if (one == null || one == me || one.VRCamera == null) continue;
            float far = Vector3.Distance(at, one.VRCamera.transform.position);
            if (o.Head >= 0f && far >= o.Head) continue;
            (o.Head, who, slot) = (far, one, p.Slot);
        }
        if (who == null) return;
        float hat = float.MaxValue;
        if (who.HeadMeshes != null)
            for (int i = 0; i < who.HeadMeshes.Count; i++)
                if (who.HeadMeshes[i] != null)
                    foreach (var r in who.HeadMeshes[i].GetComponentsInChildren<Renderer>())
                        hat = Mathf.Min(hat, Mathf.Sqrt(r.bounds.SqrDistance(at)));
        o.HeadOf = string.Format(CultureInfo.InvariantCulture, "/{0:F2}(seat{1})", hat < float.MaxValue ? hat : -1f, slot);
        if (o.Nearest >= 0f && o.Head >= o.Nearest) return;
        (o.Nearest, o.NearestOf, o.NearestAt) = (o.Head, o.HeadOf, t);
    }

    // ---------------------------------------------------------------- map seat

    private static int _sit = -1, _sitOf = 8;
    private static Harmony _lots;

    /// <summary>
    /// <c>map seat [number, 0 is the first] [of how many]</c>: from the next match on the host sits there, as the log counts the seats; <c>map seat off</c>: by lot again.
    /// The match goes from seat to seat and draws who gets it among those who have none yet, and until it is drawn the host is the first of them. So the engine's random
    /// numbers begin anew just before that, from a number with which they come to the host at this seat; nothing in the match itself is changed. Only in the loopback
    /// harness: at a real table there is not even the patch.
    /// </summary>
    private static void Sit(string rest)
    {
        if (!Fair.TestsAllowed) { MapApi.Log("map seat: only in the loopback harness"); return; }
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _sit = words.Length > 0 && int.TryParse(words[0], out int n) ? n : -1;
        _sitOf = words.Length > 1 && int.TryParse(words[1], out int of) ? Math.Max(1, of) : 8;
        if (_sit >= 0 && _lots == null)
        {
            _lots = new Harmony("lb8p.test.seat");
            _lots.Patch(AccessTools.Method(typeof(Manager), nameof(Manager.StartGame)), prefix: new HarmonyMethod(AccessTools.Method(typeof(MapTest), nameof(Draw))) { priority = Priority.Last });
        }
        MapApi.Log(_sit < 0 ? "map seat: drawn by lot again" : $"map seat: the host gets seat{_sit} of {_sitOf} in the next matches");
    }

    private static void Draw()
    {
        try
        {
            if (_sit < 0 || _sit >= _sitOf || !Fair.TestsAllowed) return;
            for (int from = 1; from < 5000; from++)
            {
                UnityEngine.Random.InitState(from);
                int seat = 0;
                while (seat < _sitOf && UnityEngine.Random.Range(0, _sitOf - seat) != 0) seat++;
                if (seat != _sit) continue;
                UnityEngine.Random.InitState(from);
                return;
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"{MapApi.Tag} map seat failed: {e.GetType().Name}: {e.Message}"); }
    }

    // ---------------------------------------------------------------- map body

    /// <summary>
    /// <c>map body [label] [behind | degrees and "deg"] [metres before the seat]...</c>: every seat's own character (its head not drawn, as its player has
    /// it) from the end of a glide to it. <c>behind</c>: as if the sign hung right behind each of them, where the glide comes through the character's back.
    /// <c>90deg</c>: as if it hung that far round the table from there, 180 is straight across it, and less than nothing the other way round.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IEnumerator Bodies(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string label = words.Length > 0 ? words[0] : "body";
        float round = Array.IndexOf(words, "behind") > 0 ? 0f : float.NaN;
        var before = new List<float>();
        for (int i = 1; i < words.Length; i++)
        {
            bool turn = words[i].EndsWith("deg", StringComparison.Ordinal);
            if (!float.TryParse(turn ? words[i].Substring(0, words[i].Length - 3) : words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float n)) continue;
            if (turn) round = n; else before.Add(n);
        }
        if (before.Count == 0) before.AddRange(new[] { 0.3f, 0.15f });

        var cam = Camera.main;
        var sign = SeatPoses().Find(p => p.Name == "waiting");
        if (cam == null || sign.Name == null) { MapApi.Log("map body: no Main Camera or no waiting view"); yield break; }
        float fovWas = cam.fieldOfView;
        var heads = new List<Renderer>();
        void Heads() { foreach (var r in heads) if (r != null) r.forceRenderingOff = false; heads.Clear(); }
        var camera = TakeCamera(cam);
        int layers = cam.cullingMask;
        cam.cullingMask &= ~TagLayer;       // as on the way
        _undo = () => { Heads(); camera(); if (cam != null) cam.cullingMask = layers; };

        int shots = 0;
        foreach (var p in Dev.TablePlayers())
        {
            var one = p != null ? p.GetComponent<CharController>() : null;
            var eye = one != null && one.VRCamera != null ? one.VRCamera.transform : null;
            if (eye == null || one.HeadMeshes == null) continue;
            for (int i = 0; i < one.HeadMeshes.Count; i++)
                if (one.HeadMeshes[i] != null)
                    foreach (var r in one.HeadMeshes[i].GetComponentsInChildren<Renderer>(true))
                        if (r != null && !r.forceRenderingOff) { r.forceRenderingOff = true; heads.Add(r); }
            var lens = eye.GetComponent<CinemachineVirtualCamera>();
            var from = sign.Pos;
            var look = sign.Rot;
            if (!float.IsNaN(round))
            {
                Vector3 s = MapSpace(from), e = MapSpace(eye.position);
                var turn = Quaternion.AngleAxis((Mathf.Atan2(e.x, e.z) - Mathf.Atan2(s.x, s.z)) * Mathf.Rad2Deg + round, Vector3.up);
                from += turn * s - s;
                look = turn * look;
            }
            MapApi.Log(string.Format(CultureInfo.InvariantCulture, "map body {0}: seat {1} {2}, along {3:0.00}", label, p.Slot, p.name, MapOpening.Along(from, one)));
            int settle = 2;      // a seat's first picture comes two ticks later: a new view needs a moment
            foreach (float m in before)
            {
                for (int i = 2 - settle; i < 3 && cam != null && eye != null; i++)      // the head moves, so every tick anew
                {
                    float done = Before(from, eye.position, m);
                    Vector3 a = look.eulerAngles, b = eye.eulerAngles;
                    cam.transform.SetPositionAndRotation(OnTheWay(from, eye.position, done), Quaternion.Euler(a + MapOpeningFlight.Turn(a, b) * done));
                    cam.fieldOfView = Mathf.Lerp(fovWas, lens != null ? lens.m_Lens.FieldOfView : fovWas, done);
                    if (i == 2) { ScreenCapture.CaptureScreenshot(Shot(string.Format(CultureInfo.InvariantCulture, "{0}-{1}-{2}-{3:0.00}", label, p.Slot, p.name.Replace("Char_", "").Replace("(Clone)", ""), m))); shots++; }
                    yield return null;
                }
                settle = 0;
            }
            Heads();
        }
        _undo();
        _undo = null;
        MapApi.Log($"map body {label}: {shots} shots, the camera is the brain's again");
    }

    private static Vector3 OnTheWay(Vector3 from, Vector3 seat, float done) => Vector3.Lerp(from, seat, done) + MapOpeningFlight.Over(seat - from, done);

    /// <summary>How much of the way is done when so many metres of it are left: it comes nearer all the time from the middle on.</summary>
    private static float Before(Vector3 from, Vector3 seat, float metres)
    {
        float a = 0.5f, b = 1f;
        for (int i = 0; i < 30; i++)
        {
            float half = (a + b) / 2f;
            if (Vector3.Distance(OnTheWay(from, seat, half), seat) > metres) a = half; else b = half;
        }
        return b;
    }

    /// <summary>
    /// The view's biggest turn between two frames in plain sight, and a scripted look: added where the game
    /// adds the mouse, and only while the game itself would take the mouse.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Turns(Opening o, Camera cam, float t, bool seat)
    {
        bool seen = cam != null && MapOpening.Shade <= 0f;
        o.Turn = seen && o.Seen ? Quaternion.Angle(o.Was, cam.transform.rotation) : 0f;
        if (o.Turn > o.Turned) { o.Turned = o.Turn; o.TurnedAt = t; }
        o.Seen = seen;
        if (seen) o.Was = cam.transform.rotation;

        var me = DiceTable.Local;
        if (me == null) return;
        if (float.IsNaN(o.Look0)) o.Look0 = me._cinemachineTargetYaw;
        if (seat && o.SeatSince < 0f) o.LookSeat = me._cinemachineTargetYaw - o.Look0;
        if (o.MouseAt < 0f && me.mouseunlocked) o.MouseAt = t;
        if (_turn != 0f && me.mouseunlocked) me._cinemachineTargetYaw += _turn * Time.unscaledDeltaTime;

        var eye = me.VRCamera;
        if (eye == null) return;
        var (at, look) = (eye.transform.position, eye.transform.rotation);
        if (o.EyeKnown && o.LeftAt >= 0f)
        {
            float far = Vector3.Distance(at, o.EyeAt), round = Quaternion.Angle(look, o.EyeLook);
            if (far > o.Jump) (o.Jump, o.JumpAt) = (far, t - o.StartedAt);
            if (round > o.JumpTurn) (o.JumpTurn, o.JumpTurnAt) = (round, t - o.StartedAt);
        }
        (o.EyeAt, o.EyeLook, o.EyeKnown) = (at, look, true);
    }

    /// <summary>Where the picture is taken from now, and every player's own camera, in the map's space (the table's centre, on the floor).</summary>
    private static void SayEyes(string label, Camera cam)
    {
        if (cam != null) SayEye(label, "view", cam.transform, cam.fieldOfView, "the picture");
        var sign = SeatPoses().Find(s => s.Name == "waiting");
        foreach (var p in Dev.TablePlayers())
        {
            var eye = p != null ? p.GetComponentInChildren<CinemachineVirtualCamera>(true) : null;
            var one = p != null ? p.GetComponent<CharController>() : null;
            string along = sign.Name != null && one != null && one.VRCamera != null ? string.Format(CultureInfo.InvariantCulture, " along={0:0.00}", MapOpening.Along(sign.Pos, one)) : "";
            if (eye != null) SayEye(label, $"seat{p.Slot}", eye.transform, eye.m_Lens.FieldOfView, $"{p.name}{(eye.isActiveAndEnabled ? " (live)" : "")}{along}");
        }
    }

    private static void SayEye(string label, string who, Transform t, float fov, string what)
    {
        var at = MapSpace(t.position);
        MapApi.Log(string.Format(CultureInfo.InvariantCulture,
            "map opening {0} eye: {1} x={2:F3} y={3:F3} z={4:F3} out={5:F3} bearing={6:F1} yaw={7:F1} pitch={8:F1} fov={9:F1} {10}",
            label, who, at.x, at.y, at.z, new Vector2(at.x, at.z).magnitude, Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg,
            t.eulerAngles.y, Mathf.DeltaAngle(0f, t.eulerAngles.x), fov, what));
    }

    private static Vector3 MapSpace(Vector3 world) => world - BaseBars.Underground.TablePos;
}
