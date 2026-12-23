using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

/// <summary>
/// The map's optional camera markers (design §1.13). By default a map keeps the base bar's camera
/// corridors open and nothing moves. A small map can name:
/// - <c>cameras.waiting</c>: a marker the waiting view's camera moves to (the Underground's stands 9 m
///   out, at (9.19, 2.27, -9.33), looking at the table);
/// - <c>cameras.spectators</c>: markers for the spectators' far cameras (<see cref="MapSpectator"/>). Each marker
///   takes the far camera it names; one without a name takes the far camera nearest to it, so an author
///   puts it where the bar's camera was, just inside their walls.
///   Only cameras farther than about 4 m from the table move: the nearer ones are the mod's own seat
///   spectator cameras (DiceTable.SpectatorCams) and are never touched.
/// Markers change only the transform, position and rotation. A spectator vcam keeps its own look target, so it still
/// aims at the table. The WaitingCamera has neither a follow nor a look-at target (its Transposer and
/// Composer have nothing to work on), so the marker's rotation IS the view: the stock one faces the bar's
/// sign wall, +X, away from the table, and a map names a marker to show its room instead (the tools' template
/// makes Anchors/Cam_Waiting). Applied at the swap and once more a few seconds later, after the game's Manager.Start and the
/// mod's own camera moves. The poses are recorded and put back on a mid-match unload; at the end of a
/// match the scene goes, cameras and all. The main camera's HDRP clear mode is also saved and set to Sky:
/// the enclosed base bar uses None, which leaves prior camera frames in a custom map's open sky pixels.
/// </summary>
internal static class MapCameras
{
    private static readonly List<(Transform Camera, Vector3 Pos, Quaternion Rot)> _was = new();
    private static readonly List<(Transform Camera, Transform Marker)> _moves = new();
    private static HDAdditionalCameraData _skyCamera;
    private static HDAdditionalCameraData.ClearColorMode _clearBefore;

    /// <summary>Finds the markers and the cameras they move, and moves them. Says what it did.</summary>
    internal static string Apply(GameObject root, Scene bar, BaseBar b, MapPlan plan)
    {
        Restore();
        _moves.Clear();
        var notes = new List<string>();
        notes.Add(ApplySky(bar));

        if (!string.IsNullOrEmpty(plan.CamWaiting))
        {
            var marker = root.transform.Find(plan.CamWaiting);
            var cam = MapScenes.Named(bar, b.WaitingCamera);
            if (marker == null) notes.Add($"waiting marker {plan.CamWaiting} missing");
            else if (cam == null) notes.Add($"the bar's {b.WaitingCamera} not found");
            else _moves.Add((cam, marker));
        }

        if (plan.CamSpectators.Count > 0)
        {
            var table = MapScenes.Table(bar, b);
            var far = FarCameras(bar, b, table);
            // Those that name their camera first, so that a nearest one never takes it from them.
            foreach (var one in plan.CamSpectators.OrderBy(s => s.Camera == null))
            {
                var marker = root.transform.Find(one.Anchor);
                if (marker == null) { notes.Add($"spectator marker {one.Anchor} missing"); continue; }
                var free = new List<(string, float)>();
                foreach (var c in far) free.Add((MapScenes.PathOf(c), Vector3.Distance(c.position, marker.position)));
                int at = one.Pick(free, out bool lost);
                if (at < 0) { notes.Add($"no far spectator camera left for {one.Anchor}"); continue; }
                if (lost) notes.Add($"the bar has no far spectator camera {one.Camera}: {one.Anchor} takes the nearest, {free[at].Item1}");
                _moves.Add((far[at], marker));
                far.RemoveAt(at);
            }
        }

        foreach (var (cam, _) in _moves) _was.Add((cam, cam.position, cam.rotation));
        int moved = Reapply();
        if (_moves.Count == 0 && notes.Count == 0) return "cameras: the bar's own (no markers)";
        return $"cameras: {moved} moved{(notes.Count > 0 ? "; " + string.Join("; ", notes) : "")}";
    }

    /// <summary>The moves again (idempotent): after the game's and the mod's own camera set-up.</summary>
    internal static int Reapply()
    {
        if (_skyCamera != null && _skyCamera.clearColorMode != HDAdditionalCameraData.ClearColorMode.Sky)
        {
            var before = _skyCamera.clearColorMode;
            _skyCamera.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            MapApi.Log($"cameras: main HDRP clear {before} -> {_skyCamera.clearColorMode} (reapplied)");
        }
        int n = 0;
        foreach (var (cam, marker) in _moves)
        {
            if (cam == null || marker == null) continue;
            cam.SetPositionAndRotation(marker.position, marker.rotation);
            n++;
        }
        return n;
    }

    /// <summary>The cameras back where they were (a mid-match unload; the bar is still there). Never throws.</summary>
    internal static void Restore()
    {
        RestoreSky();
        foreach (var (cam, pos, rot) in _was)
            try { if (cam != null) cam.SetPositionAndRotation(pos, rot); } catch { }
        _was.Clear();
        _moves.Clear();
    }

    /// <summary>The bar's scene is gone.</summary>
    internal static void Forget()
    {
        _skyCamera = null;
        _was.Clear();
        _moves.Clear();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ApplySky(Scene bar)
    {
        var camera = Camera.main;
        if (camera == null || camera.gameObject.scene.handle != bar.handle)
            return "main HDRP clear unchanged (no main camera in the base bar)";
        var hd = camera.GetComponent<HDAdditionalCameraData>();
        if (hd == null) return "main HDRP clear unchanged (no additional camera data)";

        _clearBefore = hd.clearColorMode;
        _skyCamera = hd; // Save before changing it, so a failed apply is reversible too.
        hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
        return $"main HDRP clear {_clearBefore} -> {hd.clearColorMode}";
    }

    private static void RestoreSky()
    {
        try
        {
            if (_skyCamera == null) return;
            var before = _skyCamera.clearColorMode;
            _skyCamera.clearColorMode = _clearBefore;
            MapApi.Log($"cameras: main HDRP clear {before} -> {_skyCamera.clearColorMode} (restored)");
        }
        catch (Exception e) { MapApi.Log($"cameras: main HDRP clear could not be restored ({e.Message})"); }
        finally { _skyCamera = null; }
    }

    private static List<Transform> FarCameras(Scene bar, BaseBar b, Transform table)
    {
        var list = new List<Transform>();
        var root = MapScenes.Named(bar, b.SpecCamsRoot);
        if (root == null || table == null) return list;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !IsVirtualCamera(t)) continue;
            var flat = t.position - table.position;
            flat.y = 0f;
            if (flat.magnitude > b.FarCamera) list.Add(t);
        }
        return list;
    }

    /// <summary>In a method of its own: a Cinemachine that changed fails here, inside the caller's try.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsVirtualCamera(Transform t) => t.GetComponent<CinemachineVirtualCamera>() != null;
}
