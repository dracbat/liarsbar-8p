using System;
using System.Runtime.CompilerServices;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LiarsBar8P.Maps;

/// <summary>
/// The first seconds of a match on a custom map, without a cut.
///
/// The game's table opens on its own neon sign, and about a second later the loader swaps the room: the
/// player saw the bar's sign, then was somewhere else. Here the game's loading picture lasts until the
/// room is in, fades onto the map's waiting view (its own sign), the view rests there for a moment, and
/// then the game's camera makes its own two-second glide to the seat.
///
/// <code>
/// lobby    the start is locked on a map this copy will show: a copy of the loading picture is made, hidden
/// table    it is shown before the table's first frame draws; it goes once the room has drawn a few frames
/// sign     a virtual camera of ours stands exactly where the game's waiting camera stands and outranks it;
///          <see cref="HoldSign"/> after the picture has gone, with the match started, it is switched off,
///          and the camera brain blends to the seat as it does from the game's own waiting camera
/// late     a room that comes after <see cref="Overdue"/> finds the picture gone and the game's bar up: it
///          is swapped behind a short dip to black instead
/// </code>
///
/// It only draws: nothing of the match, the network, the timers or the keys is read by it beyond "has the
/// match started", and none of it is held up. Nothing here can stay: every wait has a limit, a change of
/// scene or a map that falls back ends it, the engine itself destroys both objects after a while even if
/// this code never runs again, and a fault takes them away and leaves the opening as the game has it for
/// the rest of the session (the maps stay on).
/// </summary>
internal static class MapOpening
{
    /// <summary>A room not in this long after the table's scene came up is late: the picture gives way to the game's bar...</summary>
    private const float GiveWay = 5f;
    /// <summary>...but not in the match's first moments, nor while it waits for players: there is only the bar's sign to see.</summary>
    private const float GiveWayStarted = 3f;
    private const float GiveWayAnyway = 12f;
    /// <summary>The engine takes the picture away after this long, whatever happens here.</summary>
    private const float CoverLimit = 16f;
    /// <summary>The engine takes our camera away after this long: the game's waiting camera stands in the same place.</summary>
    private const float CameraLimit = 30f;

    private const float FadeOut = 0.35f;
    private const float DipIn = 0.2f;
    /// <summary>A slow frame counts as this much of a fade at most, so a hitch never turns a fade into a cut.</summary>
    private const float FadeStep = 0.05f;

    /// <summary>The room draws under the picture this long first: its textures, reflections and first slow frames.</summary>
    private const int SettleFrames = 10;
    private const float SettleFor = 0.4f;
    private const float SettleSmooth = 0.1f;
    private const float SettleLimit = 1.5f;

    private const float HoldSign = 1.5f;
    /// <summary>How long the sign waits for the seat's camera once the match has started (a guest's seat can come late).</summary>
    private const float SeatWait = 3f;

    /// <summary>Over the game's canvases and the mod's own lines: whose turn it is has no place on a loading picture.</summary>
    private const int Order = 31000;

    private static bool _off;
    private static GameObject _cover;
    private static CanvasGroup _fade;
    private static float _target;       // the alpha the cover is on its way to
    private static float _shown;        // how much of the screen it hides now, 0 to 1
    private static bool _dip;           // plain black, for a late swap
    private static bool _late;          // the game's bar has been in view at this table
    private static int _lobby;          // the scene the cover was made in; 0 once the table is up
    private static int _table;          // the table's scene
    private static float _tableAt;
    private static float _loadingAt = -1f;
    private static CinemachineVirtualCamera _sign;
    private static float _swapAt = -1f;
    private static int _swapFrame;
    private static float _clearAt;
    private static float _startedAt = -1f;

    /// <summary>The player's switch, and nothing has gone wrong this session.</summary>
    private static bool On => !_off && Plugin.MapOpeningShot != null && Plugin.MapOpeningShot.Value;

    /// <summary>For the driver: how much of the screen the cover hides, 0 to 1.</summary>
    internal static float Shade => _cover != null && _cover.activeSelf ? _shown : 0f;
    internal static bool Holding => _sign != null;

    /// <summary>Test only (<c>map cover off|on</c>): as after a fault, and back.</summary>
    internal static void ForTest(bool on) { Clear(); _off = !on; }

    // ---------------------------------------------------------------- from the loader

    /// <summary>Every frame. <paramref name="coming"/>: this copy will show, or shows, a map, and it has not fallen back.</summary>
    internal static void Frame(bool coming)
    {
        if (_off) return;
        try { Step(coming); }
        catch (Exception e) { Fault(e); }
    }

    /// <summary>
    /// Asked every frame just before the swap: true while the screen is still being covered. At once false
    /// when the loading picture is up; with the bar in view, the swap waits for the dip to black.
    /// </summary>
    internal static bool Wait()
    {
        if (!On) return false;
        try
        {
            if (_cover == null) { Make(null); Show(); }
            _target = 1f;
            // Full for a frame that has drawn, not only one that is about to.
            if (_shown < 1f) { _swapFrame = Time.frameCount; return true; }
            return Time.frameCount <= _swapFrame + 1;
        }
        catch (Exception e) { Fault(e); return false; }
    }

    /// <summary>The room is in and the waiting camera is at the map's marker: hold the view there.</summary>
    internal static string Swapped(Scene bar, BaseBar b)
    {
        _swapAt = Time.unscaledTime;
        _swapFrame = Time.frameCount;
        if (!On) return "opening: as the game has it";
        try
        {
            // The bar was in view and the match is on: the player is at the seat, and stays there.
            if (_cover == null || (_late && Started())) return "opening: no hold, the match is under way";
            return Stand(bar, b);
        }
        catch (Exception e) { Fault(e); return "opening: as the game has it"; }
    }

    /// <summary>The map is gone or never came: the game's bar and cameras are in charge.</summary>
    internal static void MapGone()
    {
        try
        {
            _target = 0f;
            _swapAt = -1f;
            Leave();
        }
        catch (Exception e) { Fault(e); }
    }

    // ---------------------------------------------------------------- the steps

    private static void Step(bool coming)
    {
        int scene = SceneManager.GetActiveScene().handle;
        if (_table != 0 && scene != _table) { Clear(); return; }

        if (_table == 0)
        {
            if (_lobby == 0 || scene == _lobby) { InLobby(coming, scene); return; }
            // The table's first frame, before it draws.
            bool shown = coming && On && BaseBars.Find(SceneManager.GetActiveScene().name) != null;
            if (!shown) { Clear(); return; }
            _lobby = 0;
            _table = scene;
            _tableAt = Time.unscaledTime;
            Show();
            return;
        }

        float now = Time.unscaledTime;
        if (_startedAt < 0f && Started()) _startedAt = now;
        if (_cover != null)
        {
            if (!coming || !On) _target = 0f;
            else if (_swapAt >= 0f) { if (_target > 0f && Settled(now)) _target = 0f; }
            else if (!_late && Overdue(now))
            {
                _late = true;
                MapApi.Log($"opening: the room is not in after {now - _tableAt:F0} s; the game's bar shows until it is");
                _target = 0f;
            }
            Fade(now);
        }
        else if (_sign != null) Glide(now);
    }

    private static bool Overdue(float now) =>
        now - _tableAt > GiveWayAnyway || (now - _tableAt > GiveWay && _startedAt >= 0f && now - _startedAt > GiveWayStarted);

    /// <summary>The start is locked on a map and the loading picture is fully up: take a copy of it, unseen.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InLobby(bool coming, int scene)
    {
        if (!coming || !On) { if (_cover != null) Clear(); return; }
        if (_cover != null) return;
        var room = LobbyController.Instance;
        var loading = room != null ? room.Loading : null;
        if (loading == null || !loading.activeInHierarchy) return;
        var group = loading.GetComponent<CanvasGroup>();
        if (group == null || group.alpha < 0.99f) { _loadingAt = -1f; return; }
        // The map's own picture is laid over the game's film a moment later (MapThumb).
        if (_loadingAt < 0f) _loadingAt = Time.unscaledTime;
        if (!MapThumb.Covering && Time.unscaledTime - _loadingAt < 1f) return;
        Make(loading);
        _lobby = scene;
    }

    /// <summary>
    /// The cover: a canvas that outlives the scene, with a copy of the loading picture on it, or plain black
    /// for a late swap. Made switched off, so nothing in the copy wakes before it is stripped: only what
    /// draws stays, and the "Loading..." animation. The film's player would fight the lobby's own over the
    /// same picture.
    /// </summary>
    private static void Make(GameObject loading)
    {
        _cover = new GameObject("LB8P_Opening") { layer = 5 };
        _cover.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(_cover);
        var canvas = _cover.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Order;
        _fade = _cover.AddComponent<CanvasGroup>();
        _fade.blocksRaycasts = false;
        _fade.interactable = false;
        _dip = loading == null;
        _target = 1f;
        _shown = 1f;
        if (loading != null) { Copy(loading); return; }

        _late = true;
        _shown = 0f;
        _fade.alpha = 0f;
        var black = new GameObject("black") { layer = 5 };
        var all = black.AddComponent<RectTransform>();
        all.SetParent(_cover.transform, false);
        all.anchorMin = Vector2.zero;
        all.anchorMax = Vector2.one;
        all.offsetMin = all.offsetMax = Vector2.zero;
        var ink = black.AddComponent<Image>();
        ink.color = Color.black;
        ink.raycastTarget = false;
    }

    private static void Copy(GameObject loading)
    {
        var own = loading.GetComponentInParent<Canvas>();
        var from = own != null ? own.rootCanvas.GetComponent<CanvasScaler>() : null;
        if (from != null)
        {
            var scaler = _cover.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = from.uiScaleMode;
            scaler.referenceResolution = from.referenceResolution;
            scaler.screenMatchMode = from.screenMatchMode;
            scaler.matchWidthOrHeight = from.matchWidthOrHeight;
        }

        var copy = UnityEngine.Object.Instantiate(loading, _cover.transform, false);
        foreach (var part in copy.GetComponentsInChildren<Behaviour>(true))
            if (part != null && part.TryCast<Graphic>() == null && part.TryCast<CanvasGroup>() == null && part.TryCast<UISpriteAnimation>() == null)
                UnityEngine.Object.Destroy(part);
        // The film under the map's picture is hidden by it, and would only show through as both fade.
        foreach (var picture in copy.GetComponentsInChildren<RawImage>(true))
        {
            var film = picture.gameObject.activeSelf ? picture.transform.parent.GetComponent<RawImage>() : null;
            if (film != null) film.enabled = false;
        }
    }

    private static void Show()
    {
        if (_table == 0) { _table = SceneManager.GetActiveScene().handle; _tableAt = Time.unscaledTime; }
        _cover.SetActive(true);
        UnityEngine.Object.Destroy(_cover, CoverLimit);
        MapApi.Log(_dip ? "opening: a short dip to black for a late room" : "opening: the loading picture stays up until the room is in");
    }

    private static void Fade(float now)
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, FadeStep) / (_target > 0f ? DipIn : FadeOut);
        _shown = Mathf.MoveTowards(_shown, _target, step);
        // The loading picture is two layers deep, black and picture: an even alpha would hold it, then drop it.
        _fade.alpha = _dip ? _shown : 1f - Mathf.Sqrt(1f - _shown);
        if (_target > 0f || _shown > 0f) return;
        UnityEngine.Object.Destroy(_cover);
        _cover = null;
        _fade = null;
        _clearAt = now;
        if (_swapAt >= 0f) MapApi.Log($"opening: clear {now - _swapAt:F1} s after the swap{(_sign != null ? ", on the map's waiting view" : "")}");
    }

    /// <summary>The room has drawn a few frames, the last of them at a steady pace, and the view is ours without a blend.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Settled(float now)
    {
        // The swap can land mid-glide (the match may start before the room is in): end that blend here, unseen.
        var brain = _sign != null ? Brain() : null;
        bool blending = brain != null && brain.IsBlending;
        if (blending) brain.ActiveBlend = null;

        if (now - _swapAt > SettleLimit) return true;
        return !blending && now - _swapAt >= SettleFor && Time.frameCount - _swapFrame >= SettleFrames && Time.unscaledDeltaTime < SettleSmooth;
    }

    /// <summary>Our camera, a copy of the game's waiting camera where it now stands, above every other for the moment.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Stand(Scene bar, BaseBar b)
    {
        Leave();
        var waiting = MapScenes.Named(bar, b.WaitingCamera);
        if (waiting == null || waiting.GetComponent<CinemachineVirtualCamera>() == null) return "opening: no hold, no waiting camera";
        var go = UnityEngine.Object.Instantiate(waiting.gameObject);
        go.name = "LB8P_OpeningCamera";
        go.transform.SetPositionAndRotation(waiting.position, waiting.rotation);
        _sign = go.GetComponent<CinemachineVirtualCamera>();
        _sign.Priority = 1000;
        go.SetActive(true);
        UnityEngine.Object.Destroy(go, CameraLimit);
        return "opening: holding the map's waiting view";
    }

    /// <summary>The sign has been seen and the match is on: our camera steps aside, and the brain blends from it to the seat.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Glide(float now)
    {
        if (_startedAt < 0f || now - _clearAt < HoldSign) return;
        // With no camera to go to the brain would stay, then cut. The game's waiting camera is off by now.
        if (CinemachineCore.Instance.VirtualCameraCount < 2 && now - Mathf.Max(_startedAt, _clearAt) < SeatWait) return;
        MapApi.Log($"opening: to the seat, {now - _clearAt:F1} s on the waiting view");
        Leave();
    }

    /// <summary>Switched off, not destroyed: the blend still reads where it stood. It goes with the scene, or at its limit.</summary>
    private static void Leave()
    {
        var was = _sign;
        _sign = null;
        if (was != null) was.gameObject.SetActive(false);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Started() => Manager.Instance != null && Manager.Instance.GameStarted;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CinemachineBrain Brain()
    {
        var cam = Camera.main;
        return cam != null ? cam.GetComponent<CinemachineBrain>() : null;
    }

    private static void Clear()
    {
        var cover = _cover;
        _cover = null;
        _fade = null;
        _lobby = _table = 0;
        _swapAt = _startedAt = -1f;
        _dip = _late = false;
        if (cover != null) UnityEngine.Object.Destroy(cover);
        Leave();
    }

    private static void Fault(Exception e)
    {
        _off = true;
        Plugin.Log.LogWarning($"{MapApi.Tag} opening: left as the game has it for this session ({e.GetType().Name}: {e.Message})");
        try { Clear(); } catch { }
    }
}
