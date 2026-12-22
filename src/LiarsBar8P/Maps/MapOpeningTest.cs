using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LiarsBar8P.Maps;

// "map opening": the first seconds of a match as numbered pictures, for the test kit.
//
// Said in the lobby, before the start. The game's loading picture is taken twice a second, then, from
// the first frame of the table's scene, a picture every 100 ms (or every frame) until the camera has
// sat at the seat for a second. One log line a picture, with what the player's camera was doing, and one
// at the end that counts the frames in which the game's own bar could be seen.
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
        internal float StartedAt = -1f, SwapAt = -1f, SeatAt = -1f;
    }

    private static Opening _opening;

    /// <summary><c>map opening [label] [ms between pictures, 0 = every frame] [longest, seconds]</c>.</summary>
    private static void ArmOpening(string rest)
    {
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var o = new Opening { Label = words.Length > 0 ? words[0] : "opening", Every = 0.1f, Longest = 20f, Lobby = SceneManager.GetActiveScene().handle };
        if (words.Length > 1 && float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float ms)) o.Every = Mathf.Max(0f, ms / 1000f);
        if (words.Length > 2 && float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float longest)) o.Longest = Mathf.Clamp(longest, 1f, 120f);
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
            if (!Fair.TestsAllowed) { _opening = null; return; }
            Film(o);
        }
        catch (Exception e)
        {
            _opening = null;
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
                ScreenCapture.CaptureScreenshot(Shot($"{o.Label}-a{o.Shots++:000}"));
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
        bool seat = started && on != null && !blending && who != BaseBars.Underground.WaitingCamera && !MapOpening.Holding && MapOpening.Shade <= 0f;
        if (!seat) o.SeatSince = -1f;
        else if (o.SeatSince < 0f) { o.SeatSince = t; if (o.SeatAt < 0f) o.SeatAt = t; }
        bool last = t > o.Longest || (o.SeatSince >= 0f && t - o.SeatSince > 1f && !MapLoader.Busy);

        if (now >= o.Next || last)
        {
            o.Next = Mathf.Max(o.Next + o.Every, now + o.Every * 0.5f);
            string name = $"{o.Label}-{o.Shots++:000}";
            ScreenCapture.CaptureScreenshot(Shot(name));
            var at = cam != null ? MapSpace(cam.transform.position) : Vector3.zero;
            MapApi.Log(string.Format(CultureInfo.InvariantCulture,
                "map opening {0}: t={1:F3} frame={2} worst={3:F0}ms map={4} started={5} cover={13:F2} cam={6}{7} at=({8:F2}, {9:F2}, {10:F2}) yaw={11:F0} fov={12:F0}",
                name, t, Time.frameCount - o.Frame0, o.Worst * 1000f, MapLoader.Showing, started, who, blending ? " (blending)" : "",
                at.x, at.y, at.z, cam != null ? cam.transform.eulerAngles.y : 0f, cam != null ? cam.fieldOfView : 0f, MapOpening.Shade));
            o.Worst = 0f;
        }
        if (!last) return;

        _opening = null;
        MapApi.Log(string.Format(CultureInfo.InvariantCulture,
            "map opening {0} result: pictures={1} frames={2} started={3:F2} swap={4:F2} seat={5:F2} bareFrames={6} bareLast={7:F2}",
            o.Label, o.Shots, Time.frameCount - o.Frame0, o.StartedAt, o.SwapAt, o.SeatAt, o.Bare, o.BareLast));
        SayEyes(o.Label, cam);
    }

    /// <summary>Where the picture is taken from now, and every player's own camera, in the map's space (the table's centre, on the floor).</summary>
    private static void SayEyes(string label, Camera cam)
    {
        if (cam != null) SayEye(label, "view", cam.transform, cam.fieldOfView, "the picture");
        foreach (var p in Dev.TablePlayers())
        {
            var eye = p != null ? p.GetComponentInChildren<CinemachineVirtualCamera>(true) : null;
            if (eye != null) SayEye(label, $"seat{p.Slot}", eye.transform, eye.m_Lens.FieldOfView, $"{p.name}{(eye.isActiveAndEnabled ? " (live)" : "")}");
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
