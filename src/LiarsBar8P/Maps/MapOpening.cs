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
/// then the camera flies to the seat, in the two seconds the game's own glide takes.
///
/// <code>
/// lobby    the start is locked on a map this copy will show: a copy of the loading picture is made, hidden
/// table    it is shown before the table's first frame draws; it goes once the room has drawn a few frames
/// sign     a virtual camera of ours stands exactly where the game's waiting camera stands and outranks it;
///          <see cref="HoldSign"/> after the picture has gone, or <see cref="LeaveBy"/> after the match
///          started if that comes first, it is switched off, and the camera brain blends to the seat as it
///          does from the game's own waiting camera
/// slow     the picture stays while the room is really loading, <see cref="Longest"/> at most. It gives way to the
///          game's bar at once when the load has failed, and early when the load stands still or it is the
///          player's own turn (<see cref="Overdue"/>)
/// late     a room that comes after that finds the game's bar up: it is swapped behind a short dip to black
/// </code>
///
/// The match does not wait for it: the game's first shake, deal or spin and the first turn's clock run from
/// the match's start, about three seconds in. So once the match is on every step here is cut short, and a
/// room that comes when the game's own glide is over goes straight to the seat. Two things do wait for the
/// camera: the game keeps voice chat shut until it is at the seat (15 s at most, its own rule), and the
/// player's look stays locked until then (<see cref="Look"/>), as the game locks it for its own glide.
///
/// So a slow room holds up nobody. Behind the picture the game's camera goes to the seat, and voice chat opens. At
/// the cards the first turn comes after the whole deal, some 24 seconds in. At the dice and the spin it comes after
/// three, and then only the player who has it needs the table.
///
/// The way to the seat goes over everybody's heads, turns one way round, and nobody's name tag is in the picture until
/// the camera has landed (<see cref="MapOpeningFlight"/>).
///
/// The camera's seat is inside the player's own character, which has no head on this screen, and from a map's sign the
/// glide may come to it from behind. Then that character is not drawn on the way (<see cref="MapOpeningBody"/>). When
/// the camera comes from beside the seat, or backs in from across the table, nothing of it is touched
/// (<see cref="FromBehind"/>).
///
/// Nothing here can stay: every wait has a limit, a change of scene or a map that falls back ends it, the
/// engine itself destroys both objects and brings the character back after a while even if this code never runs
/// again, and a fault takes them away and leaves the opening as the game has it for the rest of the session (the
/// maps stay on).
/// </summary>
internal static class MapOpening
{
    /// <summary>The picture stays for a room that is still loading, this long at most after the table's scene came up.</summary>
    private const float Longest = 20f;
    /// <summary>A load that has not moved for this long is stuck, or never began: the picture gives way to the game's bar...</summary>
    private const float GiveWay = 5f;
    /// <summary>...but not in the match's first moments, nor while it waits for players: there is only the bar's sign to see.</summary>
    private const float GiveWayStarted = 3f;
    private const float GiveWayAnyway = 12f;
    /// <summary>A slow frame counts as this much of a standstill at most: the longest ones are the load's own work.</summary>
    private const float StillStep = 0.25f;
    /// <summary>It is the player's own turn, and its clock runs (30 s, or 15): the room gets this much of it.</summary>
    private const float OwnTurn = 5f;
    /// <summary>
    /// How long the picture stays for a map this copy has not been told yet (RANDOM, and the host's lock is
    /// still on its way: messages wait while the scene loads).
    /// </summary>
    private const float TellBy = 2.5f;
    /// <summary>The engine takes the picture away after this long, whatever happens here. Its own seconds: longer when frames are very slow.</summary>
    private const float CoverLimit = 24f;
    /// <summary>The same for the dip: plain black must be gone sooner.</summary>
    private const float DipLimit = 8f;
    /// <summary>The engine takes our camera away after this long, counted the same way: the game's waiting camera stands in the same place.</summary>
    private const float CameraLimit = 30f;

    private const float FadeOut = 0.35f;
    private const float DipIn = 0.2f;
    /// <summary>A slow frame counts as this much of a fade at most, so a hitch never turns a fade into a cut.</summary>
    private const float FadeStep = 0.05f;
    /// <summary>The same for the dip, which hides a running match: quick matters more than smooth.</summary>
    private const float DipStep = 0.12f;
    /// <summary>The swap goes ahead uncovered if the screen is not covered by then.</summary>
    private const float WaitLimit = 2f;

    /// <summary>The room draws under the picture this long first: its textures, reflections and first slow frames.</summary>
    private const int SettleFrames = 10;
    private const float SettleFor = 0.4f;
    private const float SettleSmooth = 0.1f;
    private const float SettleLimit = 1.5f;
    /// <summary>With the match on, the picture is not kept longer than this for a slow PC's sake.</summary>
    private const float SettleStarted = 0.8f;
    private const int DipFrames = 3;
    /// <summary>The picture stays this many frames more after the mod's memory was cleared: the engine's side of that goes on beside them.</summary>
    private const int TidyFrames = 3;

    private const float HoldSign = 1.5f;
    /// <summary>With the match on, the sign is left this long after its start...</summary>
    private const float LeaveBy = 1f;
    /// <summary>
    /// ...but it is seen this long at least: two lines of lettering, read once. It was there behind the fading picture
    /// too, and the glide starts slowly. No longer: the match does not wait, and at the dice and the spin the player who
    /// begins is at the table half a second into his first turn.
    /// </summary>
    internal const float HoldLeast = 0.7f;
    /// <summary>The game's own glide, from the match's start to the seat: a room later than that is shown from the seat.</summary>
    private const float GlideFor = 2f;
    /// <summary>How long the sign waits for the seat's camera once the match has started (a guest's seat can come late).</summary>
    private const float SeatWait = 3f;
    /// <summary>
    /// This near to its seat, in metres, the camera is inside the player's own character and sees no more of it than
    /// the hands: from there on it is drawn, about a tenth of a second before the camera lands. Twice as far out a
    /// broad collar still shows at the lower edge, from the seat under the sign. A test can change it
    /// (<c>map cover near</c>).
    /// </summary>
    internal static float Near = 0.05f;
    /// <summary>
    /// How the camera comes to the seat, along the way that seat looks: 1 is from right behind it, 0 from beside it, -1
    /// from straight across the table. Below this only the character's hands come into the picture. Above it more and
    /// more of the rest does, first a broad one's shirt and sleeves. At a table of eight nobody sits near the border: the
    /// next ones are at 0.17 and at 0.55.
    /// </summary>
    private const float Behind = 0.3f;

    /// <summary>Over the game's canvases and the mod's own lines: whose turn it is has no place on a loading picture.</summary>
    private const int Order = 31000;
    internal const string CameraName = "LB8P_OpeningCamera";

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
    private static float _mark;         // how far the room's load was at the last look...
    private static float _still;        // ...and how long it has not moved since
    private static float _turnAt = -1f; // when the player was first seen with the turn, the room not in yet
    private static bool _said;          // the longer wait is in the log
    private static float _loadingAt = -1f;
    private static float _loadingSeen;
    private static bool _film;          // the copy was made before the map's own picture was over the film
    private static float _waitAt = -1f;
    private static CinemachineVirtualCamera _sign;
    private static float _swapAt = -1f;
    private static int _swapFrame;
    private static int _tidyFrame;      // when the mod's memory was cleared behind the picture; 0: not yet
    private static double _tidyTook;    // the milliseconds of that
    private static float _clearAt;
    private static float _startedAt = -1f;
    private static float _leftAt = -1f; // when the glide began, until it has landed
    private static int _frames;         // of the glide...
    private static float _slowest, _slowestAt; // ...its longest frame, and when that was over
    private static int _cleared;        // how often the mod's memory had been cleared by its beginning
    private static bool _outside;       // the camera is on its way, and not in the player's own character yet
    private static float _insideAt = -1f;
    private static int _parts;          // of the character, out of the picture until then
    private static bool _bodyOff;       // hiding it has failed: it is seen as it is for the rest of the session
    private static CharController _look; // whose look is held

    /// <summary>The player's switch, and nothing has gone wrong this session.</summary>
    private static bool On => !_off && Plugin.MapOpeningShot != null && Plugin.MapOpeningShot.Value;

    /// <summary>For the driver: how much of the screen the cover hides, 0 to 1.</summary>
    internal static float Shade => _cover != null && _cover.activeSelf ? _shown : 0f;

    /// <summary>
    /// The loading picture still hides the table, or is about to: false from the moment it starts to give way. The
    /// map's start music waits for that (MapMusic).
    /// </summary>
    internal static bool Covering => _cover != null && _target > 0f;

    /// <summary>Test only (<c>map cover off|on</c>): as after a fault, and back.</summary>
    internal static void ForTest(bool on) { Clear(); _off = !on; _bodyOff = TestStill = false; MapOpeningFlight.ForTest(); }

    /// <summary>Test only (<c>map cover throw step|swap|glide|body|tags|steer</c>): the next time that step runs, it fails.</summary>
    internal static string TestThrow;

    /// <summary>Test only (<c>map cover still</c>): with the player's own character out of the picture, nothing here runs any more.</summary>
    internal static bool TestStill;

    internal static void Trip(string step)
    {
        if (TestThrow != step) return;
        TestThrow = null;
        throw new InvalidOperationException($"a test asked for it ({step})");
    }

    // ---------------------------------------------------------------- from the loader

    /// <summary>
    /// Every frame. <paramref name="coming"/>: this copy will show, or shows, a map, and it has not fallen back.
    /// <paramref name="untold"/>: a map is on its way, and which one is not known here yet.
    /// </summary>
    internal static void Frame(bool coming, bool untold)
    {
        if (_off || (TestStill && MapOpeningBody.Away > 0)) return;
        try { Step(coming || (untold && (_table == 0 || Time.unscaledTime - _tableAt < TellBy))); }
        catch (Exception e) { Fault(e); }
    }

    /// <summary>The frames stop coming here (the Arena): nothing of ours stays up, and the look is the player's.</summary>
    internal static void Away()
    {
        if (_cover is null && _sign is null && _look is null && !_outside) return;
        try { Clear(); }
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
            float now = Time.unscaledTime;
            if (_waitAt < 0f) _waitAt = now;
            if (now - _waitAt > WaitLimit) return false;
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
        _waitAt = -1f;
        if (!On) return "opening: as the game has it";
        try
        {
            Trip("swap");
            // The match is on, and the bar was in view or the game's own glide is over behind the picture:
            // the player is at the seat, and stays there.
            bool under = _startedAt >= 0f && _swapAt - _startedAt > GlideFor;
            if (_cover == null || under || (_late && Started())) return "opening: no hold, the match is under way";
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
            _swapAt = _waitAt = -1f;
            Leave();
            Inside();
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
        if (_leftAt >= 0f) Count(now);
        if (_cover != null)
        {
            if (now - _tableAt > 0.5f) Trip("step");
            if (!coming || !On) _target = 0f;
            // The pause menu and the chat open under the picture: it gives way, and a room still to come dips.
            else if (!_dip && _target > 0f && Reading()) { _late = true; _target = 0f; }
            else if (_swapAt >= 0f) { if (_target > 0f && Settled(now) && Tidied()) _target = 0f; }
            else if (!_late) StayOrGo(now);
            Fade(now);
        }
        else if (_sign != null) Glide(now);
        bool landing = Landing(now);
        Look((_cover != null && !_late) || _sign != null || landing);
        if (_outside) Body(landing);
        if (MapOpeningFlight.On) MapOpeningFlight.Check(landing || Blending());
        if (_leftAt >= 0f && !landing) Landed(now);
    }

    /// <summary>The room is not in yet: the picture stays for it, or gives way.</summary>
    private static void StayOrGo(float now)
    {
        float mark = MapLoader.Mark;
        _still = mark == _mark ? _still + Mathf.Min(Time.unscaledDeltaTime, StillStep) : 0f;
        _mark = mark;
        if (_turnAt < 0f && MyTurn()) _turnAt = now;

        float waited = now - _tableAt;
        string why = Overdue(now);
        if (why != null)
        {
            _late = true;
            _target = 0f;
            MapApi.Log($"opening: the room is not in after {waited:F0} s; the game's bar shows until it is ({why})");
        }
        else if (!_said && _still <= 0f && waited > GiveWay)
        {
            _said = true;
            MapApi.Log($"opening: the room is still on its way after {waited:F0} s; the loading picture stays for it, {Longest:F0} s at most");
        }
    }

    /// <summary>Why the picture waits no longer for a room that is not in, or null.</summary>
    private static string Overdue(float now)
    {
        if (now - _tableAt > Longest) return "the picture stays no longer";
        if (_turnAt >= 0f && now - _turnAt > OwnTurn) return "it is this player's turn";
        bool still = _still > GiveWay && (now - _tableAt > GiveWayAnyway || (_startedAt >= 0f && now - _startedAt > GiveWayStarted));
        return still ? "its load stands still" : null;
    }

    /// <summary>The start is locked on a map and the loading picture is fully up: take a copy of it, unseen.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InLobby(bool coming, int scene)
    {
        if (!coming || !On) { if (_cover != null) Clear(); return; }
        float now = Time.unscaledTime;
        var room = LobbyController.Instance;
        var loading = room != null ? room.Loading : null;
        var group = loading != null && loading.activeInHierarchy ? loading.GetComponent<CanvasGroup>() : null;
        if (group == null || group.alpha < 0.99f)
        {
            _loadingAt = -1f;
            // The start was called off: the next one may be on another map.
            if (_cover != null && now - _loadingSeen > 1f) Clear();
            return;
        }
        _loadingSeen = now;
        if (_cover != null)
        {
            // RANDOM, told late: the map's own picture is up by now, and the copy still has the film.
            if (!_film || !MapThumb.Covering) return;
            UnityEngine.Object.Destroy(_cover);
        }
        // The map's own picture is laid over the game's film a moment later (MapThumb).
        if (_loadingAt < 0f) _loadingAt = now;
        _film = !MapThumb.Covering;
        if (_film && now - _loadingAt < 1f) return;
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
        UnityEngine.Object.Destroy(_cover, _dip ? DipLimit : CoverLimit);
        MapApi.Log(_dip ? "opening: a short dip to black for a late room" : "opening: the loading picture stays up until the room is in");
    }

    private static void Fade(float now)
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, _dip ? DipStep : FadeStep) / (_target > 0f ? DipIn : FadeOut);
        _shown = Mathf.MoveTowards(_shown, _target, step);
        // The loading picture is two layers deep, black and picture: an even alpha would hold it, then drop it.
        _fade.alpha = _dip ? _shown : 1f - Mathf.Sqrt(1f - _shown);
        if (_target > 0f || _shown > 0f) return;
        UnityEngine.Object.Destroy(_cover);
        _cover = null;
        _fade = null;
        _clearAt = now;
        string tidy = _tidyFrame == 0 ? "" : $", the mod's memory cleared behind the picture in {_tidyTook:F0} ms";
        if (_swapAt >= 0f) MapApi.Log($"opening: clear {now - _swapAt:F1} s after the swap{(_sign != null ? ", on the map's waiting view" : "")}{tidy}");
    }

    /// <summary>The room has drawn a few frames, the last of them at a steady pace, and the view is ours without a blend.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Settled(float now)
    {
        // The swap can land mid-glide (the match may start before the room is in): end that blend here, unseen.
        var brain = _sign != null ? Brain() : null;
        bool blending = brain != null && brain.IsBlending;
        if (blending) brain.ActiveBlend = null;

        // A dip hides a running match: only the frames that put the room together.
        if (_dip && _startedAt >= 0f) return Time.frameCount - _swapFrame >= DipFrames;
        if (now - _swapAt > (_startedAt >= 0f ? SettleStarted : SettleLimit)) return true;
        return !blending && now - _swapAt >= SettleFor && Time.frameCount - _swapFrame >= SettleFrames && Time.unscaledDeltaTime < SettleSmooth;
    }

    /// <summary>
    /// The last thing behind the picture, when a glide follows. Loading a room and seating a table leave a heap of small
    /// garbage in the mod's own memory, and clearing it holds the game up for as much as a tenth of a second, whenever
    /// it is due: often enough that was in the glide. Done here nobody sees it, and it is not due again so soon.
    /// </summary>
    private static bool Tidied()
    {
        if (_sign == null) return true;
        if (_tidyFrame == 0)
        {
            _tidyFrame = Time.frameCount;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            GC.Collect(1);
            _tidyTook = watch.Elapsed.TotalMilliseconds;
        }
        return Time.frameCount - _tidyFrame >= TidyFrames;
    }

    /// <summary>Our camera, a copy of the game's waiting camera where it now stands, above every other for the moment.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Stand(Scene bar, BaseBar b)
    {
        Leave();
        var waiting = MapScenes.Named(bar, b.WaitingCamera);
        if (waiting == null || waiting.GetComponent<CinemachineVirtualCamera>() == null) return "opening: no hold, no waiting camera";
        var go = UnityEngine.Object.Instantiate(waiting.gameObject);
        go.name = CameraName;
        go.transform.SetPositionAndRotation(waiting.position, waiting.rotation);
        _sign = go.GetComponent<CinemachineVirtualCamera>();
        _sign.Priority = 1000;
        go.SetActive(true);
        UnityEngine.Object.Destroy(go, CameraLimit);
        try { if (!_bodyOff) MapOpeningBody.Ready(); }
        catch (Exception e) { NoBody(e); }
        MapOpeningFlight.Ready();
        return "opening: holding the map's waiting view";
    }

    /// <summary>
    /// The sign has been seen and the match is on: our camera steps aside, and the brain blends from it to the seat, on
    /// the way that <see cref="MapOpeningFlight"/> gives it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Glide(float now)
    {
        float held = now - _clearAt;
        if (_startedAt < 0f || held < HoldLeast || (held < HoldSign && now - _startedAt < LeaveBy)) return;
        Trip("glide");
        // With no camera to go to the brain would stay, then cut. The game's waiting camera is off by now.
        if (CinemachineCore.Instance.VirtualCameraCount < 2 && now - Mathf.Max(_startedAt, _clearAt) < SeatWait) return;
        MapApi.Log($"opening: to the seat, {held:F1} s on the waiting view, {now - _startedAt:F1} s after the start");
        MapOpeningFlight.Begin(_sign.transform);
        Leave();
        _leftAt = now;
        _frames = _parts = 0;
        _slowest = 0f;
        _cleared = GC.CollectionCount(0);
        _insideAt = -1f;
        _outside = !_bodyOff;
    }

    /// <summary>The glide is on its way. The blend counts the game's seconds, so a slow one gets one more.</summary>
    private static bool Landing(float now)
    {
        if (_leftAt < 0f) return false;
        float gone = now - _leftAt;
        return gone < GlideFor || (gone < GlideFor + 1f && Blending());
    }

    private static void Count(float now)
    {
        _frames++;
        if (Time.unscaledDeltaTime <= _slowest) return;
        _slowest = Time.unscaledDeltaTime;
        _slowestAt = now - _leftAt;
    }

    private static void Landed(float now)
    {
        // Still outside: the game's own seconds were slower than the clock's, and the blend goes on a while.
        string body = _outside ? "" : _parts == 0 ? "; the player's own character was in the picture all the way" : $"; the player's own character ({_parts} parts) came into the picture after {_insideAt - _leftAt:F1} s";
        int cleared = GC.CollectionCount(0) - _cleared;
        string tidy = cleared == 0 ? "" : $"; the mod's memory was cleared {cleared} time(s) on the way";
        MapApi.Log($"opening: at the seat after {now - _leftAt:F1} s and {_frames} frames, the longest {_slowest * 1000f:F0} ms, at {_slowestAt:F1} s{body}{tidy}");
        _leftAt = -1f;
    }

    /// <summary>
    /// The player's own character stays out of the picture until the camera is in it. Whose it is may be known late,
    /// for a guest: it goes as soon as it is. A fault here costs only this, and the camera glides on.
    /// </summary>
    private static void Body(bool landing)
    {
        try
        {
            if (MapOpeningBody.Away > 0) Trip("body");
            var me = DiceTable.Local;
            bool on = landing || Blending();
            if (on && (me == null || (!AtSeat(me) && FromBehind(me) && MapOpeningBody.Hide(me)))) return;
            Inside();
        }
        catch (Exception e) { NoBody(e); }
    }

    /// <summary>The camera is as good as in the player's own character, or the player is out of the match or has won it, and is to be seen.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool AtSeat(CharController me)
    {
        var stats = me.playerStats;
        if (stats != null && (stats.Dead || stats.Winner)) return true;
        var cam = Camera.main;
        var eye = me.VRCamera;
        return cam != null && eye != null && Vector3.Distance(cam.transform.position, eye.transform.position) < Near;
    }

    /// <summary>
    /// The camera comes through the character's back. At about three seats of four it does not: it comes from beside
    /// them, or backs in from across the table, and only the hands come into the picture, from the lower edge, as they
    /// lie there at the seat. Taken out, they would pop up at the end. It is the seat's own direction that counts, not
    /// the head's, which hangs and turns, by as much as 40 degrees. Asked before anything is away: from then on the
    /// distance alone decides.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FromBehind(CharController me)
    {
        if (MapOpeningBody.Away > 0) return true;
        var cam = Camera.main;
        return cam == null || me.VRCamera == null || Along(cam.transform.position, me) > Behind;
    }

    /// <summary>How the way from a place to a character's seat lies to the way that seat looks (<see cref="Behind"/>).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static float Along(Vector3 from, CharController who) =>
        Vector3.Dot((who.VRCamera.transform.position - from).normalized, who.transform.forward);

    private static void Inside()
    {
        if (!_outside) return;
        _outside = false;
        _insideAt = Time.unscaledTime;
        _parts = MapOpeningBody.Away;
        MapOpeningBody.Show();
    }

    /// <summary>
    /// From the engine's clock (<see cref="MapOpeningTimer"/>): the glide should be long over, and nothing here may run
    /// any more. What it has changed on the player's own character goes back, the look as well.
    /// </summary>
    internal static void TimeIsUp()
    {
        MapOpeningBody.GiveBack();
        try { Look(false); } catch { }
    }

    private static void NoBody(Exception e)
    {
        _bodyOff = true;
        Plugin.Log.LogWarning($"{MapApi.Tag} opening: the player's own character stays in the picture for this session ({e.GetType().Name}: {e.Message})");
        try { Inside(); } catch { }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Blending()
    {
        var brain = Brain();
        return brain != null && brain.IsBlending;
    }

    /// <summary>
    /// The game keeps the player's look locked for two seconds from the match's start, which is its own
    /// glide. Ours lands later, and a head that turns meanwhile bends the glide. So the same lock, on this
    /// copy's own character only, until the camera is there. What the game had already opened is opened again;
    /// what it had not, it opens itself.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Look(bool hold)
    {
        if (hold)
        {
            var me = DiceTable.Local;
            if (me == null || !me.mouseunlocked) return;
            me.mouseunlocked = false;
            _look = me;
            return;
        }
        if (_look is null) return;
        var held = _look;
        _look = null;
        if (held != null) held.mouseunlocked = true;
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

    /// <summary>The player at this computer has the turn.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool MyTurn()
    {
        var me = DiceTable.Local;
        return me != null && me.playerStats != null && me.playerStats.HaveTurn;
    }

    /// <summary>The pause menu or the chat is open.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Reading() => Manager.Instance != null && (Manager.Instance.GamePaused || Manager.Instance.Chatting);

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
        _swapAt = _startedAt = _leftAt = _waitAt = _turnAt = -1f;
        _still = 0f;
        _tidyFrame = 0;
        _dip = _late = _film = _said = false;
        if (cover != null) UnityEngine.Object.Destroy(cover);
        Inside();
        Leave();
        Look(false);
    }

    private static void Fault(Exception e)
    {
        _off = true;
        Plugin.Log.LogWarning($"{MapApi.Tag} opening: left as the game has it for this session ({e.GetType().Name}: {e.Message})");
        try { Clear(); } catch { }
        try { Inside(); } catch { }
        try { Look(false); } catch { }
    }
}
