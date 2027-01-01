using System;
using System.Collections.Generic;
using System.Text;
using Mirror;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// COMING SOON (PREVIEWS): one entry on the main menu, under the FULLY LOADED switch, for every
/// preview of the developers' unannounced and coming-soon content that can run on this copy. It
/// opens a list of them on the mod's canvas, one line each saying what it is and that it is the
/// developers' unreleased content, and each opens in a window of its own (<see cref="PreviewWindow"/>).
/// The previews themselves are the folders beside this file, each an <see cref="IPreview"/>, all
/// listed once in <see cref="Makers"/>.
///
/// <b>Only ever the main menu, offline, on this PC.</b> The list and a preview open only on the
/// main menu's own page (scene SteamTest), with no connection running, nowhere near ranked or the
/// Arena, with neither Steam's connection panel nor the ranked matchmaker up, and on a game build
/// the previews were checked on (<see cref="Verified"/>); the whole of that is asked again every
/// frame they are open (<see cref="Why"/>), and the first thing that changes closes them: an
/// accepted invite, a scene change, the Arena. The one exception is a preview that loads a scene of
/// its own (<see cref="IPreview.Scenes"/>), which may be open there, still with no connection.
///
/// <b>The menu stays put underneath.</b> While the list or a preview is up the menu cannot hear
/// a key, a pad or a click (<see cref="PreviewInput"/>, and the window's backing), and the mod's
/// update window and changelog wait (<see cref="Holding"/>): a yes there restarts the game. The
/// menu has it all back the frame after they close, so the key that closed them reaches nothing.
///
/// <b>A failed piece switches only itself off.</b> Every preview is made, asked, opened, stepped
/// and closed inside a try of its own; one that throws is closed and off for the session, and its
/// line goes from the list. A preview's own patches go on through the mod's usual Apply the first
/// time it opens (<see cref="Install"/>), never on a build the previews were not checked on, and a
/// patch that fails keeps only that preview shut. With none able to open, there is no entry at all.
///
/// The test driver's <c>preview list|panel|open ID|close|shut|state|layout|do ...</c> works them
/// as a player's clicks and keys would (<see cref="ForTest"/>).
/// </summary>
internal static class PreviewHub
{
    // ------------------------------------------------------------------ every word a player sees

    private const string EntryWords = "COMING SOON (PREVIEWS)";
    private const string NotNowWords = "NOT RIGHT NOW";
    private const string ListTitle = "COMING SOON: PREVIEWS";
    private const string ListNote = "Previews of the developers' unannounced and coming-soon content, from the game's own files. " +
                                    "They will change or go when the game releases them.";
    private const string ListShownBy = "Shown by FULLY LOADED, offline, on this PC only. None of it is the developers' finished feature.";
    private const string BackWords = "ESC / B TO GO BACK";

    // ------------------------------------------------------------------ the previews

    /// <summary>
    /// Every preview, in the list's order. Each is made inside a try of its own (<see cref="Install"/>),
    /// so a preview whose class cannot even load is the only one missing.
    /// </summary>
    private static readonly Func<IPreview>[] Makers =
    {
        () => new MayhemPreview(),
        () => new BartenderPreview(),
        () => new PianoPreview(),
        () => new LuckPreview(),
        () => new DartsPreview(),
        () => new BarWalkPreview(),
        () => new RoulettePrototypePreview(),
        () => new TestPreview(),
    };

    /// <summary>
    /// The Steam builds of the game the previews were checked on. A game update turns every preview
    /// off until it has been checked again: the developers may have changed, or released, what they show.
    /// </summary>
    private static readonly int[] Verified = { 27511429, 27567326, 27652223, 27674055, 27737097 };

    // ------------------------------------------------------------------ the main menu

    private const string MenuScene = "SteamTest";

    /// <summary>The button the entry is a clean copy of, and the others it falls back to, as the switch's are (<see cref="FullyLoadedSwitch"/>).</summary>
    private static readonly string[] LikeNames = { "btn_sins", "btn_settings", "btn_table_stories", "btn_store" };
    private const string LastName = "btn_leave";

    /// <summary>The radio's back button, the nearest of the game's buttons to the entry's row on a narrow screen.</summary>
    private const string RadioBack = "Radio/prevsong";

    internal const string EntryName = "LB8P_Previews";

    /// <summary>Units beyond the entry's words that still take its click.</summary>
    private const float EntryPadding = 24f;
    private const float EntryMinWidth = 160f;

    /// <summary>The least room kept between the entry's clickable box and the radio's back button.</summary>
    private const float RadioMargin = 24f;

    /// <summary>
    /// The menu's buttons are 75 units tall and 70 apart, so neighbours' boxes overlap by 5 at the
    /// edge. The entry takes no click in the top of its box, so none meant for the switch lands on it.
    /// </summary>
    private const float EntryClickTrim = 6f;

    private const float NotNowSeconds = 3f;

    // ------------------------------------------------------------------ the list's shape, in canvas units

    private const float ListWidth = 1180f;
    private const float ListTop = 182f;
    private const float RowHeight = 96f;
    private const float RowGap = 8f;
    private const float ListBottom = 62f;
    private static readonly Color RowColour = new(0.075f, 0.062f, 0.05f, 0.95f);
    private static readonly Color RowLit = new(0.2f, 0.16f, 0.08f, 0.98f);

    // ------------------------------------------------------------------ state

    private enum Stage { Shut, List, Window }

    private static Func<Type, string, bool> _apply;
    private static List<IPreview> _all;
    private static readonly Dictionary<string, string> _off = new(StringComparer.Ordinal);
    private static readonly HashSet<string> _patched = new(StringComparer.Ordinal);
    private static readonly HashSet<IPreview> _lookAfterOff = new();
    private static bool _prefsOn, _prefsTried;
    private static string _saidOpenable;

    private static Stage _stage;
    private static PreviewWindow _window;
    private static IPreview _lastClosed;
    private static float _prefsUntil = -1f;

    // The last preview with scenes of its own to close, while one of its scenes may still be up
    // (OwnsScene): until the main menu is back after one was, or SceneBackSeconds at most.
    private static IPreview _sceneOwner;
    private static float _sceneBackUntil = -1f;
    private static bool _sceneLeftUp;
    private static int _quietFrame = -10, _closedFrame = -10, _releaseFrame = -1;

    private static GameObject _entry;
    private static TMP_Text _entryText;
    private static TMP_FontAsset _entryFace;
    private static Material _entryFaceMat;
    private static IntPtr _entryOn, _entryRefusedOn;
    private static bool _entryMissing, _entryUnplaced, _entryTrimmed, _saidEntryError;
    private static float _nextEntry, _nextLook, _notNowUntil = -1f;
    private static bool _anyOpenable;

    private static int _build;
    private static string _buildWhy;

    private static float _nextSlow;
    private static string _slowWhy;

    private static RectTransform _list;
    private static readonly List<(IPreview Preview, Image Back, GameObject Mark)> _rows = new();
    private static TextMeshProUGUI _listTitle, _listNote, _listBy, _listBack;
    private static readonly List<(IPreview Preview, TextMeshProUGUI Title, TextMeshProUGUI Line)> _rowWords = new();
    private static int _row, _listWordsIn;
    private static int _axisWas;
    private static bool _noAxis;

    // ------------------------------------------------------------------ for the rest of the mod

    /// <summary>
    /// The test driver's <c>preview test on</c>: the previews' own test (<see cref="TestPreview"/>)
    /// may open in this copy. Only in a copy the test kit started, never from a player's settings.
    /// </summary>
    internal static bool TestSwitch { get; private set; }

    /// <summary>
    /// The list or a preview is up, or went this frame or the last: the mod's update window and
    /// changelog wait, since a yes in the update window restarts the game.
    /// </summary>
    internal static bool Holding => _stage != Stage.Shut || Time.frameCount <= _closedFrame + 1;

    /// <summary>
    /// A preview has the game in a scene of its own (<see cref="IPreview.Scenes"/>, a bar), not the
    /// main menu, with no connection running: the mod's table, lobby and bot parts stand aside
    /// (<see cref="ModTicker"/>), and so does anything else that must never act in it (the settings
    /// tab's guard). True while that preview is open there; and after it has closed, while one of
    /// its scenes is still up: the game takes a frame or more to bring the main menu back, and a bar
    /// asked for just before it closed may still arrive. That ends when the main menu is back after
    /// one of its scenes was, or <see cref="SceneBackSeconds"/> after it closed. Never with a
    /// connection: a bar with one is a real table. Callers decide what an exception means.
    /// </summary>
    public static bool OwnsScene
    {
        get
        {
            if (NetworkClient.active || NetworkServer.active) return false;
            string scene = SceneManager.GetActiveScene().name;
            bool menu = scene == MenuScene;
            if (_sceneOwner != null && (Time.unscaledTime >= _sceneBackUntil || (menu && _sceneLeftUp))) _sceneOwner = null;
            if (menu) return false;
            if (_stage == Stage.Window && _window != null && OwnScene(_window.Preview, scene)) return true;
            if (_sceneOwner == null || !OwnScene(_sceneOwner, scene)) return false;
            _sceneLeftUp = true;
            return true;
        }
    }

    /// <summary>
    /// <see cref="OwnsScene"/> for a scene the caller names, read only. A screen that wakes while its
    /// scene is loading asks with its own scene (the settings tab's guard): the active scene can still be
    /// the main menu then, and <see cref="OwnsScene"/> says no on the main menu. Never with a connection.
    /// </summary>
    internal static bool OwnsSceneNamed(string scene)
    {
        if (NetworkClient.active || NetworkServer.active) return false;
        if (string.IsNullOrEmpty(scene) || scene == MenuScene) return false;
        if (_stage == Stage.Window && _window != null && OwnScene(_window.Preview, scene)) return true;
        return _sceneOwner != null && Time.unscaledTime < _sceneBackUntil && OwnScene(_sceneOwner, scene);
    }

    /// <summary>
    /// The previews were set up at this start (<see cref="Install"/>, from <c>Plugin.Load</c> with
    /// their setting on). Turned on later, their entry comes only from the next start: the settings
    /// tab's row says so.
    /// </summary>
    internal static bool Installed => _all != null;

    /// <summary>
    /// How long a scene-loading preview's scene still counts as its after it closes, at most. The
    /// main menu it asked for is back long before this; the bar walk's own hold on Steam joins
    /// lasts as long (<see cref="BarWalkSession"/>).
    /// </summary>
    private const float SceneBackSeconds = 60f;

    /// <summary>
    /// From <c>Plugin.Load</c>, with the previews' setting on: every preview made, and the way their
    /// patches go on later (<paramref name="apply"/> is the mod's own Apply, which logs each and tells
    /// the feature table). Patches nothing itself.
    /// </summary>
    internal static void Install(Func<Type, string, bool> apply)
    {
        _apply = apply;
        var all = new List<IPreview>();
        var ids = new List<string>();
        foreach (var make in Makers)
        {
            IPreview preview;
            string id;
            try
            {
                preview = make();
                id = preview.Id;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[preview] a preview could not be made, and is left out: {Inner(e)}");
                continue;
            }
            if (!IdFits(id) || ids.Contains(id))
            {
                Plugin.Log.LogWarning($"[preview] a preview's id '{id}' is missing, repeated or not lower-case letters and digits: it is left out");
                continue;
            }
            all.Add(preview);
            ids.Add(id);
        }
        _all = all;
        Plugin.Log.LogInfo($"[preview] {all.Count} preview(s) known ({string.Join(", ", ids)}); " +
                           $"the entry shows on the main menu while one of them can open, on Steam build(s) {string.Join(", ", Verified)}");
    }

    // ------------------------------------------------------------------ from the ticker

    /// <summary>From <see cref="ModTicker"/>'s Update, every frame, outside the Arena.</summary>
    internal static void Frame()
    {
        if (_all == null) return;
        int frame = Time.frameCount;

        if (_stage == Stage.Shut)
        {
            if (_releaseFrame >= 0 && frame >= _releaseFrame)
            {
                _releaseFrame = -1;
                ReleaseInput();
            }
        }
        else
        {
            string why = Why(_stage == Stage.Window && _window != null ? _window.Preview : null);
            if (why == null && _stage == Stage.Window && (_window == null || !_window.Whole)) why = "its window went";
            if (why == null && _stage == Stage.List && _list == null) why = "the list went";
            if (why == null) why = KeepInput();
            if (why != null) Shut(why);
            else if (_stage == Stage.List) ListFrame(frame);
            else WindowFrame(frame);
        }

        // What a preview still looks after once its window has gone (the bar walk: a bar of its own
        // left to a connection of the game's), open or not.
        foreach (var preview in _all) LookAfter(preview);

        // While the switch asks whether to turn the mod off for Liar's Roulette, its question stands
        // where the entry is: the entry goes at the first frame here with the question up (the click
        // that asks it may come later in that frame: then the next), not at the entry's next tick.
        try { if (FullyLoadedSwitch.Offering && _entry != null && _entry.activeSelf) _entry.SetActive(false); }
        catch (Exception e) { EntryFailed(e); }

        float now = Time.unscaledTime;
        if (now < _nextEntry) return;
        _nextEntry = now + 0.25f;
        try { EntryTick(now); }
        catch (Exception e) { EntryFailed(e); }
    }

    private static void EntryFailed(Exception e)
    {
        if (!_saidEntryError) Plugin.Log.LogWarning($"[preview] the entry on the main menu failed: {Inner(e)}");
        _saidEntryError = true;
    }

    /// <summary>From <see cref="ModTicker"/>'s LateUpdate, every frame, outside the Arena: the open preview's Late, then the window's.</summary>
    internal static void Late()
    {
        if (_stage != Stage.Window || _window == null) return;
        var window = _window;
        if (Time.frameCount == window.OpenedFrame) return;   // as Frame: from the frame after it opened

        try { window.Preview.Late(); }
        catch (Exception e)
        {
            Fail(window.Preview, $"its late frame threw {Inner(e)}");
            CloseWindow("an error in its late frame", back: true);
            return;
        }
        try { window.Late(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] the window's late frame failed: {Inner(e)}"); }
    }

    /// <summary>
    /// The list and any open preview closed, and the menu's input back the frame after. Nothing if
    /// nothing is open. From the ticker in the Arena, and wherever the guard fails.
    /// </summary>
    internal static void Shut(string why)
    {
        if (_stage == Stage.Shut) return;
        if (_stage == Stage.Window)
        {
            CloseWindow(why, back: false);
            return;
        }
        DropList();
        _stage = Stage.Shut;
        _closedFrame = Time.frameCount;
        _releaseFrame = _closedFrame + 1;
        Plugin.Log.LogInfo($"[preview] the list closed: {why}");
    }

    // ------------------------------------------------------------------ the guard

    /// <summary>
    /// Why the previews may not be up now, or null. <paramref name="open"/>: the preview that is open,
    /// whose own scenes count as well as the main menu.
    /// </summary>
    private static string Why(IPreview open)
    {
        if (Plugin.ShowPreviews == null || !Plugin.ShowPreviews.Value) return "the previews are switched off in the settings";
        if (Plugin.Off || Plugin.Bare) return "FULLY LOADED is off";
        try
        {
            string where = Where(open);
            if (where != null) return where;
        }
        catch (Exception e) { return $"could not tell where the game is ({Inner(e)})"; }
        try
        {
            if (!BuildChecked(out string build)) return build;
        }
        catch (Exception e) { return $"could not read the game's version ({Inner(e)})"; }
        if (!ModCanvas.Ready) return "the mod's canvas is not up";
        try { return Slow(); }
        catch (Exception e) { return $"could not look for the game's panels ({Inner(e)})"; }
    }

    /// <summary>No connection, no ranked, no Arena, and the main menu's own page (or the open preview's own scene).</summary>
    private static string Where(IPreview open)
    {
        if (NetworkClient.active || NetworkServer.active) return "a connection is running";
        if (RankedGuard.Near) return "ranked is near";
        if (ArenaGuard.InArena) return "the Arena is up";

        string scene = SceneManager.GetActiveScene().name;
        if (open != null && OwnScene(open, scene)) return null;
        if (scene != MenuScene) return $"not on the main menu (the scene is {scene})";
        if (FullyLoadedSwitch.Menu() == null) return "the main menu's own page is not up";
        var list = LobbyListManager.instance;
        if (list != null && list.ConnectingScreen != null && list.ConnectingScreen.activeInHierarchy) return "the game is joining a lobby";
        return null;
    }

    private static bool OwnScene(IPreview open, string scene)
    {
        string[] scenes;
        try { scenes = open.Scenes; }
        catch { return false; }
        return scenes != null && Array.IndexOf(scenes, scene) >= 0;
    }

    /// <summary>Once a second: the panels that open over the menu by themselves. Finding an object by type is not cheap.</summary>
    private static string Slow()
    {
        float now = Time.unscaledTime;
        if (now < _nextSlow) return _slowWhy;
        _nextSlow = now + 1f;
        _slowWhy = UnityEngine.Object.FindObjectOfType<SteamConnectionGate>() != null ? "the game's Steam connection panel is up"
                 : UnityEngine.Object.FindObjectOfType<MatchmakerTicketer>() != null ? "the ranked matchmaker is up"
                 : null;
        return _slowWhy;
    }

    /// <summary>The game's Steam build is one the previews were checked on. Read once, while Steam is up.</summary>
    private static bool BuildChecked(out string why)
    {
        if (_build == 0)
        {
            if (!Matchmaking.SteamUp) { why = "Steam is not running, so the game's version cannot be read"; return false; }
            int build;
            try { build = SteamApps.GetAppBuildId(); }
            catch (Exception e) { why = $"the game's version could not be read ({Inner(e)})"; return false; }
            if (build <= 0) { why = "Steam gave no version for the game"; return false; }

            _build = build;
            _buildWhy = Array.IndexOf(Verified, build) >= 0 ? null : $"the previews have not been checked on this game version (Steam build {build})";
            Plugin.Log.LogInfo(_buildWhy == null
                ? $"[preview] Steam build {build} is one the previews were checked on"
                : $"[preview] none can open: {_buildWhy}");
        }
        why = _buildWhy;
        return why == null;
    }

    /// <summary>Something of the mod's own is asking the player something on the main menu: no list or preview over it.</summary>
    private static string Busy()
    {
        if (UpdatePrompt.Showing) return "the update window is up";
        if (WhatsNew.Holding) return "the changelog is up";
        if (FullyLoadedSwitch.Offering) return "the FULLY LOADED switch is asking something";
#if NEXUS
        if (NexusNote.Showing) return "the Nexus Mods build's note is up";
#endif
        return null;
    }

    /// <summary>Whether this preview can open now: not switched off for the session, and its own word.</summary>
    private static bool Openable(IPreview preview, out string why)
    {
        if (_off.TryGetValue(preview.Id, out string off)) { why = $"off for this session: {off}"; return false; }
        try
        {
            if (preview.Available(out why)) { why = null; return true; }
            why ??= "it says it cannot open";
            return false;
        }
        catch (Exception e)
        {
            why = $"its check threw {Inner(e)}";
            Fail(preview, why);
            return false;
        }
    }

    private static List<IPreview> OpenableNow()
    {
        var can = new List<IPreview>();
        var cannot = new List<string>();
        foreach (var preview in _all)
        {
            if (Openable(preview, out string why)) can.Add(preview);
            else cannot.Add($"{preview.Id} ({why})");
        }

        // Once each time it changes, not every second.
        var ids = new List<string>();
        foreach (var preview in can) ids.Add(preview.Id);
        string said = $"can open: {(ids.Count > 0 ? string.Join(", ", ids) : "none")}; cannot: {(cannot.Count > 0 ? string.Join(", ", cannot) : "none")}";
        if (said != _saidOpenable)
        {
            _saidOpenable = said;
            Plugin.Log.LogInfo($"[preview] {said}");
        }
        return can;
    }

    /// <summary>
    /// A preview's <see cref="IPreview.LookAfter"/>, every frame, in a try of its own. Asked of a
    /// preview that is off for the session too: what it looks after (a scene of its own) may still be
    /// up. One that throws is off for the session and not asked again.
    /// </summary>
    private static void LookAfter(IPreview preview)
    {
        if (_lookAfterOff.Contains(preview)) return;
        try { preview.LookAfter(); }
        catch (Exception e)
        {
            _lookAfterOff.Add(preview);
            Fail(preview, $"its look-after threw {Inner(e)}");
        }
    }

    /// <summary>Off for the rest of this session, said once.</summary>
    private static void Fail(IPreview preview, string why)
    {
        if (preview == null || _off.ContainsKey(preview.Id)) return;
        _off[preview.Id] = why;
        Plugin.Log.LogWarning($"[preview] {preview.Id} is off for this session: {why}");
    }

    // ------------------------------------------------------------------ the menu's input

    private static string HoldInput()
    {
        try
        {
            PreviewInput.Hold();
            return null;
        }
        catch (Exception e) { return $"the main menu's input could not be held ({Inner(e)})"; }
    }

    private static string KeepInput()
    {
        try
        {
            PreviewInput.Keep();
            return null;
        }
        catch (Exception e) { return $"the main menu's input could not be kept held ({Inner(e)})"; }
    }

    private static void ReleaseInput()
    {
        try { PreviewInput.Release(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] the main menu's input could not be given back: {Inner(e)}"); }
    }

    // ------------------------------------------------------------------ the entry on the main menu

    private static void EntryTick(float now)
    {
        var menu = FullyLoadedSwitch.Menu();
        if (menu == null) return;   // the entry goes with the main page

        if (now >= _nextLook)
        {
            _nextLook = now + 1f;
            _anyOpenable = Plugin.ShowPreviews.Value && BuildChecked(out _) && OpenableNow().Count > 0;
        }

        // While the switch asks whether to turn the mod off for Liar's Roulette, its question stands
        // where the entry is, and the entry could not open then anyway (Busy): hidden from the hub's
        // first frame with the question up (Frame), and back at the tick after it has gone.
        if (!_anyOpenable || !ModCanvas.Ready || FullyLoadedSwitch.Offering)
        {
            if (_entry != null && _entry.activeSelf) _entry.SetActive(false);
            return;
        }

        if (_entry == null || _entryOn != menu.Pointer)
        {
            if (_entryRefusedOn == menu.Pointer) return;   // this menu's copy did not take: not again every tick
            BuildEntry(menu);
            if (_entry == null) return;
        }

        ShowEntry(now);
        PlaceEntry(menu);
    }

    private static Transform First(Transform menu, out string name)
    {
        foreach (string n in LikeNames)
        {
            var t = menu.Find(n);
            if (t != null) { name = n; return t; }
        }
        name = null;
        return null;
    }

    /// <summary>A clean copy of one of the menu's own buttons, as the FULLY LOADED switch is made.</summary>
    private static void BuildEntry(Transform menu)
    {
        _entry = null;
        _entryText = null;

        var like = First(menu, out string likeName);
        if (like == null)
        {
            if (!_entryMissing) Plugin.Log.LogWarning($"[preview] none of {string.Join(", ", LikeNames)} on the main menu to copy - the entry is not shown");
            _entryMissing = true;
            return;
        }

        // UISlide goes too: it moves a button about by itself, and this one sits where it is put.
        var copy = UiClone.Make(like.gameObject, menu, EntryName, EntryClick, "UISlide");
        if (copy == null) { _entryRefusedOn = menu.Pointer; return; }   // UiClone has said why, once

        var text = copy.GetComponent<TMP_Text>() ?? copy.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            UnityEngine.Object.Destroy(copy);
            _entryRefusedOn = menu.Pointer;
            Plugin.Log.LogWarning($"[preview] the copy of {likeName} has no text - the entry is not shown");
            return;
        }

        // The game's own font and size; only made smaller when a language's words would not fit.
        text.richText = false;
        text.enableWordWrapping = false;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.5f;
        text.enableAutoSizing = true;

        _entryTrimmed = false;
        try
        {
            // Its click starts below the top of its box, where the switch's box ends (EntryClickTrim).
            text.raycastPadding = new Vector4(0f, 0f, 0f, EntryClickTrim);
            _entryTrimmed = true;
        }
        catch (Exception e) { Plugin.Log.LogInfo($"[preview] the entry's click area keeps its whole box: {e.Message}"); }

        _entry = copy;
        _entryText = text;
        _entryFace = text.font;
        _entryFaceMat = text.fontSharedMaterial;
        _entryOn = menu.Pointer;
        Plugin.Log.LogInfo($"[preview] the entry is on the main menu (a copy of {likeName})");
    }

    /// <summary>
    /// One of the menu's own gaps under the FULLY LOADED switch (two under the game's last button
    /// where the switch is not up), its left edge on the game's buttons' left edge, and only as wide
    /// as its words: never reaching the radio's buttons, whatever the screen's shape. Each tick, so
    /// it follows them.
    /// </summary>
    private static void PlaceEntry(Transform menu)
    {
        var last = menu.Find(LastName)?.GetComponent<RectTransform>();
        var above = menu.Find(LikeNames[0])?.GetComponent<RectTransform>();
        var under = menu.Find(FullyLoadedSwitch.Name)?.GetComponent<RectTransform>();
        var mine = _entry.GetComponent<RectTransform>();
        if (last == null || mine == null)
        {
            // Nowhere to go: hidden, rather than left on top of the button it was copied from.
            if (_entry.activeSelf) _entry.SetActive(false);
            if (!_entryUnplaced) Plugin.Log.LogWarning($"[preview] no {LastName} on the main menu to go under - the entry is hidden");
            _entryUnplaced = true;
            return;
        }

        float gap = above != null ? above.anchoredPosition.y - last.anchoredPosition.y : 70f;
        if (gap < 20f || gap > 200f) gap = 70f;
        float from = under != null && under.gameObject.activeSelf ? under.anchoredPosition.y : last.anchoredPosition.y - gap;

        // The game's buttons all share one left edge; the entry keeps it at any width.
        float left = last.anchoredPosition.x - last.pivot.x * last.sizeDelta.x;
        float full = last.sizeDelta.x;
        float width = Mathf.Clamp(Wanted() + EntryPadding, EntryMinWidth, full);
        Put(mine, left, from - gap, width, last.sizeDelta.y);

        float room = RoomBeforeRadio(menu, mine);
        if (room < width)
        {
            width = Mathf.Max(EntryMinWidth, room);
            Put(mine, left, from - gap, width, last.sizeDelta.y);
        }
        if (!_entry.activeSelf) _entry.SetActive(true);
    }

    private static void Put(RectTransform box, float left, float y, float width, float height)
    {
        var size = new Vector2(width, height);
        if (box.sizeDelta != size) box.sizeDelta = size;
        var at = new Vector2(left + box.pivot.x * width, y);
        if (box.anchoredPosition != at) box.anchoredPosition = at;
    }

    /// <summary>The width the entry's words want at the button's own size.</summary>
    private static float Wanted()
    {
        if (_entryText == null) return 0f;
        string words = _entryText.text ?? "";
        return _entryText.GetPreferredValues(words, 4000f, 200f).x;
    }

    /// <summary>
    /// How wide the entry may be before its box reaches the radio's back button, in its own units:
    /// unlimited when the button is not in its row. The radio sits in the middle of the screen, so on
    /// a narrow one (4:3, 16:10) it comes within reach of the menu's left column.
    /// </summary>
    private static float RoomBeforeRadio(Transform menu, RectTransform mine)
    {
        var back = menu.Find(RadioBack)?.GetComponent<RectTransform>();
        if (back == null || !back.gameObject.activeInHierarchy) return float.MaxValue;

        var radio = PreviewUi.OnScreen(back);
        var entry = PreviewUi.OnScreen(mine);
        bool sameRow = entry.yMin < radio.yMax && radio.yMin < entry.yMax;
        float scale = mine.lossyScale.x;
        if (!sameRow || scale <= 0f) return float.MaxValue;
        return (radio.xMin - entry.xMin) / scale - RadioMargin;
    }

    private static void ShowEntry(float now)
    {
        if (_entryText == null) return;
        string words = Words.T(now < _notNowUntil ? NotNowWords : EntryWords);
        if (_entryText.text == words) return;
        FullyLoadedSwitch.FitFace(_entryText, _entryFace, _entryFaceMat, words);
        _entryText.text = words;
    }

    private static void EntryClick()
    {
        try
        {
            string why = OpenList("the main menu's entry");
            if (why == null) return;
            Plugin.Log.LogInfo($"[preview] the list did not open: {why}");
            _notNowUntil = Time.unscaledTime + NotNowSeconds;
            ShowEntry(Time.unscaledTime);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] the entry's click failed: {Inner(e)}"); }
    }

    // ------------------------------------------------------------------ the list

    /// <summary>The list of previews over the menu, as the entry's click opens it. Null once it is up, else why not.</summary>
    private static string OpenList(string from)
    {
        if (_all == null) return "the previews are not installed";
        if (_stage == Stage.List) return null;
        if (_stage == Stage.Window) return $"{_window?.Preview.Id} is open";

        string why = Why(null) ?? Busy();
        if (why != null) return why;
        var rows = OpenableNow();
        if (rows.Count == 0) return "no preview can open on this copy";

        why = HoldInput();
        if (why != null) return why;
        if (!BuildList(rows, out why))
        {
            ReleaseInput();
            return why;
        }

        _stage = Stage.List;
        _quietFrame = Time.frameCount;
        _releaseFrame = -1;
        Plugin.Log.LogInfo($"[preview] the list is open with {rows.Count} preview(s), from {from}");
        return null;
    }

    private static bool BuildList(List<IPreview> previews, out string why)
    {
        why = null;
        DropList();
        RectTransform layer = null;
        try
        {
            layer = PreviewUi.Layer("LB8P_PreviewList", PreviewWindow.BackOrder, clicks: true);
            if (layer == null) { why = "the mod's canvas is not up"; return false; }

            // Over the whole menu, taking every click nothing of the list takes.
            var shade = PreviewUi.Part("backing", layer);
            PreviewUi.Stretch(shade, 0f, 0f, 0f, 0f);
            PreviewUi.Fill(shade, new Color(0f, 0f, 0f, 0.8f), clicks: true);

            float width = Mathf.Min(ListWidth, PreviewUi.Width - 120f);
            float height = ListTop + previews.Count * (RowHeight + RowGap) - RowGap + ListBottom;
            var panel = PreviewUi.Part("panel", layer);
            PreviewUi.Hang(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            PreviewUi.Fill(panel, PreviewUi.Strip, clicks: true);
            PreviewUi.RuleOn(panel, top: true);
            PreviewUi.RuleOn(panel, top: false);

            float inner = width - 80f;
            _listTitle = PreviewUi.Text("title", panel, 44f, PreviewUi.Gold);
            PreviewUi.Hang(_listTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(inner, 56f));
            _listNote = PreviewUi.Text("note", panel, 20f, PreviewUi.Cream, TextAlignmentOptions.Top, wrap: true);
            PreviewUi.Hang(_listNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(inner, 58f));
            _listBy = PreviewUi.Text("shown by", panel, 18f, PreviewUi.Faint);
            PreviewUi.Hang(_listBy.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(inner, 28f));

            for (int i = 0; i < previews.Count; i++)
            {
                var preview = previews[i];
                string id = preview.Id;

                var row = PreviewUi.Part($"row {id}", panel);
                PreviewUi.Hang(row, new Vector2(0.5f, 1f), new Vector2(0f, -(ListTop + i * (RowHeight + RowGap))), new Vector2(width - 60f, RowHeight));
                var back = PreviewUi.Fill(row, RowColour, clicks: true);

                var mark = PreviewUi.Part("mark", row);
                mark.anchorMin = new Vector2(0f, 0f);
                mark.anchorMax = new Vector2(0f, 1f);
                mark.pivot = new Vector2(0f, 0.5f);
                mark.anchoredPosition = Vector2.zero;
                mark.sizeDelta = new Vector2(6f, 0f);
                PreviewUi.Fill(mark, PreviewUi.Gold, clicks: false);

                var title = PreviewUi.Text("title", row, 28f, PreviewUi.Gold, TextAlignmentOptions.Left);
                PreviewUi.Hang(title.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -8f), new Vector2(width - 120f, 36f));
                var line = PreviewUi.Text("line", row, 18f, PreviewUi.Cream, TextAlignmentOptions.TopLeft, wrap: true);
                PreviewUi.Hang(line.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -46f), new Vector2(width - 120f, 46f));

                PreviewUi.ButtonOn(back, () => OpenFromList(id));
                _rows.Add((preview, back, mark.gameObject));
                _rowWords.Add((preview, title, line));
            }

            _listBack = PreviewUi.Text("back", panel, 20f, PreviewUi.Cream);
            PreviewUi.Hang(_listBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(Mathf.Min(560f, inner), 32f));
            PreviewUi.ButtonOn(_listBack, () => Shut("closed from the list"));

            _list = layer;
            _row = Mathf.Clamp(_row, 0, _rows.Count - 1);
            Highlight();
            SayListWords();
            return true;
        }
        catch (Exception e)
        {
            if (layer != null) UnityEngine.Object.Destroy(layer.gameObject);
            _list = null;
            _rows.Clear();
            _rowWords.Clear();
            why = $"the list could not be drawn ({Inner(e)})";
            return false;
        }
    }

    /// <summary>The list's words in the game's language: when it opens, and when the language changes while it is up.</summary>
    private static void SayListWords()
    {
        _listWordsIn = Words.Generation;
        var face = ModCanvas.TextFace;
        void Say(TextMeshProUGUI text, string english)
        {
            if (text == null) return;
            if (face != null && text.font != face) text.font = face;
            text.text = Words.T(english);
        }

        Say(_listTitle, ListTitle);
        Say(_listNote, ListNote);
        Say(_listBy, ListShownBy);
        Say(_listBack, BackWords);
        foreach (var (preview, title, line) in _rowWords)
        {
            string titleWords = "", lineWords = "";
            try { titleWords = preview.Title; lineWords = preview.Blurb; }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] {preview.Id}'s words threw {Inner(e)}"); }
            Say(title, titleWords);
            Say(line, lineWords);
        }
    }

    private static void Highlight()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var (_, back, mark) = _rows[i];
            bool lit = i == _row;
            if (back != null) back.color = lit ? RowLit : RowColour;
            if (mark != null && mark.activeSelf != lit) mark.SetActive(lit);
        }
    }

    private static void DropList()
    {
        if (_list != null) UnityEngine.Object.Destroy(_list.gameObject);
        _list = null;
        _rows.Clear();
        _rowWords.Clear();
        _listTitle = _listNote = _listBy = _listBack = null;
    }

    /// <summary>Every frame the list is up: the keyboard and a pad, as the mouse uses its buttons.</summary>
    private static void ListFrame(int frame)
    {
        if (_listWordsIn != Words.Generation) SayListWords();

        // Read every frame, so the stick's edge is never stale; acted on only after the quiet frame.
        int move = Steer();
        if (frame <= _quietFrame) return;   // the key that opened the list, or closed a preview, belongs to that frame

        if (Input.GetKeyDown(KeyCode.Escape) || PreviewPad.Down(KeyCode.JoystickButton1))
        {
            Shut("closed by the player");
            return;
        }
        if (move != 0 && _rows.Count > 0)
        {
            _row = (_row + move + _rows.Count) % _rows.Count;
            Highlight();
        }
        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
             PreviewPad.Down(KeyCode.JoystickButton0)) && _row >= 0 && _row < _rows.Count)
            OpenFromList(_rows[_row].Preview.Id);
    }

    /// <summary>Up (-1) or down (1) this frame: the arrows, W and S, or a pad's stick (the game's Vertical axis) or its arrows, on their edge only.</summary>
    private static int Steer()
    {
        float axis = Axis();
        int dir = axis > 0.5f ? -1 : axis < -0.5f ? 1 : 0;
        if (dir == 0) dir = -PreviewPad.ArrowsY();   // the Vertical axis has the keys and the stick, not the pad's arrows
        bool edge = dir != _axisWas;
        _axisWas = dir;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return -1;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return 1;
        return edge ? dir : 0;
    }

    private static float Axis()
    {
        if (_noAxis) return 0f;
        try { return Input.GetAxisRaw("Vertical"); }
        catch
        {
            _noAxis = true;
            return 0f;
        }
    }

    private static void OpenFromList(string id)
    {
        try
        {
            string why = Open(id, "the list");
            if (why != null) Plugin.Log.LogInfo($"[preview] {id} did not open: {why}");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] opening {id} failed: {Inner(e)}"); }
    }

    // ------------------------------------------------------------------ a preview's window

    /// <summary>The preview with this id, opened in its window. Null once it is open, else why not.</summary>
    private static string Open(string id, string from)
    {
        if (_all == null) return "the previews are not installed";
        var preview = Find(id);
        if (preview == null) return $"there is no preview '{id}'";
        if (_stage == Stage.Window) return $"{_window?.Preview.Id} is open";

        string why = Why(null) ?? Busy();
        if (why != null) return why;
        if (!Openable(preview, out why)) return why;
        if (!Patched(preview, out why))
        {
            // It is off for the session now, so its row goes from the list, as a row does when its
            // window fails; left there, it would be a row that does nothing when it is picked.
            if (_stage == Stage.List) AfterClose(back: true);
            return why;
        }

        if (_stage == Stage.Shut)
        {
            why = HoldInput();
            if (why != null) return why;
        }
        DropList();
        _releaseFrame = -1;

        PreviewWindow window = null;
        try { window = PreviewWindow.Make(preview); }
        catch (Exception e) { why = $"its window could not be drawn ({Inner(e)})"; }
        if (window == null)
        {
            why ??= "the mod's canvas is not up";
            AfterClose(back: true);
            return why;
        }

        _window = window;
        _stage = Stage.Window;
        try { preview.Open(window); }
        catch (Exception e)
        {
            why = $"it failed to open: {Inner(e)}";
            Fail(preview, why);
            CloseWindow("it failed to open", back: true);
            return why;
        }
        Plugin.Log.LogInfo($"[preview] {preview.Id} is open, from {from}");
        return null;
    }

    /// <summary>The preview's own patches on, the first time it opens (<see cref="IPreview.Patches"/>, <see cref="IPreview.PrefsPrefixes"/>).</summary>
    private static bool Patched(IPreview preview, out string why)
    {
        why = null;
        if (_patched.Contains(preview.Id)) return true;

        (Type Patch, string Label)[] patches;
        string[] prefixes;
        try
        {
            patches = preview.Patches;
            prefixes = preview.PrefsPrefixes;
        }
        catch (Exception e)
        {
            why = $"its list of patches threw {Inner(e)}";
            Fail(preview, why);
            return false;
        }

        bool any = (patches != null && patches.Length > 0) || (prefixes != null && prefixes.Length > 0);
        if (any && _apply == null) { why = "nothing here can patch"; return false; }

        if (prefixes != null && prefixes.Length > 0 && !GuardPrefs(out why))
        {
            Fail(preview, why);
            return false;
        }
        if (patches != null)
            foreach (var (patch, label) in patches)
            {
                if (patch == null) continue;
                if (_apply(patch, $"previews: {preview.Id}: {label}")) continue;
                why = $"its patch '{label}' did not go on";
                Fail(preview, why);
                return false;
            }

        _patched.Add(preview.Id);
        return true;
    }

    private static bool GuardPrefs(out string why)
    {
        why = null;
        if (_prefsOn) return true;
        if (!_prefsTried)
        {
            _prefsTried = true;
            _prefsOn = _apply(typeof(PreviewPrefs), "previews: the game's own settings stay the game's while a preview is open");
        }
        if (!_prefsOn) why = "the guard on the game's own settings did not go on";
        return _prefsOn;
    }

    /// <summary>Every frame a preview is open: its way out first, then its own frame.</summary>
    private static void WindowFrame(int frame)
    {
        var window = _window;
        if (window == null)
        {
            AfterClose(back: true);
            return;
        }
        if (frame == window.OpenedFrame) return;   // the key that opened it reaches nothing

        bool asked = window.LeaveAsked;
        bool key = !asked && window.LeaveKey();
        if (asked || key)
        {
            CloseWindow(asked ? "it closed itself" : "left by the player", back: true);
            return;
        }

        try { window.Preview.Frame(); }
        catch (Exception e)
        {
            Fail(window.Preview, $"its frame threw {Inner(e)}");
            CloseWindow("an error in its frame", back: true);
        }
    }

    /// <summary>The open preview closed and its window down; then the list again if it may be, or everything shut.</summary>
    private static void CloseWindow(string why, bool back)
    {
        var window = _window;
        _window = null;
        if (window != null)
        {
            var preview = window.Preview;
            try { preview.Close(); }
            catch (Exception e) { Fail(preview, $"its close threw {Inner(e)}"); }

            // A preview with scenes of its own has asked for the main menu back, or may still have a
            // bar on its way: until the menu is back, a scene of its still counts as its (OwnsScene).
            try
            {
                if (preview.Scenes is { Length: > 0 })
                {
                    _sceneOwner = preview;
                    _sceneBackUntil = Time.unscaledTime + SceneBackSeconds;
                    _sceneLeftUp = SceneManager.GetActiveScene().name != MenuScene;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] {preview.Id}'s scenes could not be read as it closed: {Inner(e)}"); }

            try { window.Destroy(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] {preview.Id}'s window could not be put away: {Inner(e)}"); }
            try { PreviewStore.SaveAll(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] could not save the previews' storage: {Inner(e)}"); }

            // Its objects go at the end of this frame, and may still save the developers' settings on the way.
            _lastClosed = preview;
            _prefsUntil = Time.unscaledTime + 1f;
            Plugin.Log.LogInfo($"[preview] {preview.Id} closed: {why}");
        }
        AfterClose(back);
    }

    /// <summary>After a window: back to the list when asked for and still allowed, else everything shut and the menu's input back the next frame.</summary>
    private static void AfterClose(bool back)
    {
        int frame = Time.frameCount;
        _closedFrame = frame;
        if (back && Why(null) == null)
        {
            var rows = OpenableNow();
            if (rows.Count > 0 && BuildList(rows, out _))
            {
                _stage = Stage.List;
                _quietFrame = frame;
                return;
            }
        }
        DropList();
        _stage = Stage.Shut;
        _releaseFrame = frame + 1;
    }

    /// <summary>
    /// The preview whose own settings key this is (<see cref="IPreview.PrefsPrefixes"/>), while it is
    /// open or just closed, or null: from <see cref="PreviewPrefs"/>, on the game's own writes.
    /// </summary>
    internal static IPreview PrefsKeeper(string key)
    {
        if (key == null) return null;
        var preview = _stage == Stage.Window && _window != null ? _window.Preview
                    : _lastClosed != null && Time.unscaledTime < _prefsUntil && !MenuBackAfter(_lastClosed) ? _lastClosed
                    : null;
        if (preview == null) return null;

        string[] prefixes;
        try { prefixes = preview.PrefsPrefixes; }
        catch { return null; }
        if (prefixes == null) return null;
        foreach (string start in prefixes)
            if (start != null && key.StartsWith(start, StringComparison.Ordinal)) return preview;
        return null;
    }

    /// <summary>
    /// A closed preview with scenes of its own, and the main menu up: the second's hold after it closed
    /// is over. It is there for the preview's own objects as they go, and the main menu loaded again
    /// after a bar saves the game's settings as it starts (its settings script, the DLSS setting a
    /// moment later), which belong in the game's PlayerPrefs.
    /// </summary>
    private static bool MenuBackAfter(IPreview closed)
    {
        string[] scenes;
        try { scenes = closed.Scenes; }
        catch { return false; }
        return scenes is { Length: > 0 } && SceneManager.GetActiveScene().name == MenuScene;
    }

    // ------------------------------------------------------------------ small things

    private static IPreview Find(string id)
    {
        if (_all == null || string.IsNullOrEmpty(id)) return null;
        foreach (var preview in _all)
            if (preview.Id == id) return preview;
        return null;
    }

    private static bool IdFits(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 32) return false;
        foreach (char c in id)
            if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9')) return false;
        return true;
    }

    private static string Inner(Exception e)
    {
        var inner = e is TypeInitializationException && e.InnerException != null ? e.InnerException : e;
        return $"{inner.GetType().Name}: {inner.Message}";
    }

    // ------------------------------------------------------------------ the test driver

    /// <summary>
    /// "preview list|panel|open ID|close|shut|state|layout|test on|off|do ...": the entry, the list
    /// and a window, as a player's click or key would go (panel is the entry's own click, open the
    /// row's, close is ESC), the state, and where the entry sits beside the menu's own buttons.
    /// "test on" lets the previews' own test open in a kit copy (<see cref="TestPreview"/>), and "do"
    /// passes the rest of the line to the open preview (<see cref="IPreview.Drive"/>).
    /// </summary>
    internal static string ForTest(string line)
    {
        if (_all == null) return "the previews are not installed (the setting is off, or FULLY LOADED is)";
        line = (line ?? "").Trim();
        int space = line.IndexOf(' ');
        string word = space < 0 ? line : line.Substring(0, space);
        string rest = space < 0 ? "" : line.Substring(space + 1).Trim();

        switch (word)
        {
            case "list":
                return ListForTest();
            case "panel":
                return PressEntry();
            case "open":
            {
                if (_stage == Stage.Shut)
                {
                    string first = PressEntry();
                    if (_stage != Stage.List) return $"the list did not open: {first}";
                }
                return Open(rest, "the test driver") ?? $"{rest} is open: {_window?.Describe()}";
            }
            case "close":
                if (_stage == Stage.Window) { CloseWindow("closed by the test driver", back: true); return $"closed; now {_stage}"; }
                if (_stage == Stage.List) { Shut("closed by the test driver"); return "the list closed"; }
                return "nothing is open";
            case "shut":
                Shut("shut by the test driver");
                return "shut";
            case "test":
                if (!Dev.FromHarness) return "only in a copy the test kit started";
                TestSwitch = rest != "off";
                _nextLook = 0f;   // the entry follows at its next tick
                return $"the previews' own test {(TestSwitch ? "may open" : "may not open")} in this copy";
            case "state":
                return State();
            case "layout":
                return Layout();
            case "do":
            {
                if (_stage != Stage.Window || _window == null) return "no preview is open";
                var preview = _window.Preview;
                try { return preview.Drive(rest) ?? $"{preview.Id} does not know '{rest}'"; }
                catch (Exception e) { return $"{preview.Id}'s '{rest}' threw {Inner(e)}"; }
            }
        }
        return "preview list|panel|open ID|close|shut|state|layout|test on|off|do ...";
    }

    /// <summary>The entry's own button pressed, as a click on it would.</summary>
    private static string PressEntry()
    {
        if (_stage == Stage.List) return "the list is open already";
        var button = _entry != null && _entry.activeInHierarchy ? _entry.GetComponent<Button>() : null;
        if (button == null) return $"the entry is not on the screen: {Why(null) ?? Busy() ?? (_anyOpenable ? "it has not been placed yet" : "no preview can open")}";
        button.onClick.Invoke();
        return _stage == Stage.List ? $"the list is open: {_rows.Count} row(s)" : $"the list did not open (the entry reads '{_entryText?.text}')";
    }

    private static string ListForTest()
    {
        var sb = new StringBuilder();
        foreach (var preview in _all)
        {
            string title = "?";
            try { title = preview.Title; } catch { }
            bool can = Openable(preview, out string why);
            sb.Append($"{preview.Id} \"{title}\": {(can ? "can open" : why)}{(_patched.Contains(preview.Id) ? " (patched)" : "")}; ");
        }
        return sb.Length > 0 ? sb.ToString(0, sb.Length - 2) : "no previews";
    }

    private static string State()
    {
        var open = _stage == Stage.Window && _window != null ? _window.Preview : null;
        string own = "";
        if (open != null)
        {
            try { own = open.State(); }
            catch (Exception e) { own = $"its state threw {Inner(e)}"; }
        }
        string entry = _entry == null ? "not built" : !_entry.activeInHierarchy ? "hidden" : $"shown at {Px(_entry.GetComponent<RectTransform>())} reading '{_entryText?.text}'";
        return $"setting {(Plugin.ShowPreviews != null && Plugin.ShowPreviews.Value ? "on" : "off")}; " +
               $"build {(_build == 0 ? "not read" : _build.ToString())}{(_buildWhy != null ? $" ({_buildWhy})" : "")}; " +
               $"stage {_stage}; guard: {Why(open) ?? "clear"}; mod windows: {Busy() ?? "none"}; holding {Holding}; " +
               $"entry: {entry}; list: {(_list != null ? $"{_rows.Count} row(s), row {_row} lit" : "none")}; " +
               $"window: {(_window != null ? _window.Describe() : "none")}{(own != "" ? $"; it says: {own}" : "")}; " +
               $"input: {PreviewInput.Describe()}; sound: {PreviewSound.Describe()}; scene owned: {SceneSaid()}; " +
               $"off this session: {(_off.Count > 0 ? string.Join(", ", _off.Keys) : "none")}; patched: {(_patched.Count > 0 ? string.Join(", ", _patched) : "none")}";
    }

    /// <summary><see cref="OwnsScene"/> for the driver, with whose it is once that preview has closed.</summary>
    private static string SceneSaid()
    {
        try
        {
            if (!OwnsScene) return "no";
            return _stage == Stage.Window ? "yes, by the open preview" : $"yes, by {_sceneOwner?.Id}, closed, until the main menu is back";
        }
        catch (Exception e) { return $"could not tell ({Inner(e)})"; }
    }

    /// <summary>
    /// Where the entry is on the screen beside the menu's own buttons, the switch and the radio's,
    /// and whether its box or its click area overlaps any of them.
    /// </summary>
    private static string Layout()
    {
        var menu = FullyLoadedSwitch.Menu();
        if (menu == null) return "the main menu's page is not up";
        var mine = _entry != null && _entry.activeInHierarchy ? _entry.GetComponent<RectTransform>() : null;
        Rect? box = mine != null ? PreviewUi.OnScreen(mine) : null;
        Rect? click = null;
        if (box != null)
        {
            float trim = _entryTrimmed ? EntryClickTrim * mine.lossyScale.y : 0f;
            var b = box.Value;
            click = Rect.MinMaxRect(b.xMin, b.yMin, b.xMax, b.yMax - trim);
        }

        var sb = new StringBuilder($"screen {Screen.width}x{Screen.height}; entry {(box != null ? Px(box.Value) : "not shown")}");
        if (click != null) sb.Append($", click area {Px(click.Value)}");
        var overlaps = new List<string>();
        foreach (string path in new[] { "btn_story", "btn_settings", "btn_store", "btn_table_stories", "btn_sins", LastName,
                                        FullyLoadedSwitch.Name, "Radio/prevsong", "Radio/pause", "Radio/play", "Radio/nextsong" })
        {
            var part = menu.Find(path)?.GetComponent<RectTransform>();
            if (part == null || !part.gameObject.activeInHierarchy) continue;
            var at = PreviewUi.OnScreen(part);
            sb.Append($"; {path} {Px(at)}");
            if (box != null && Overlap(box.Value, at)) overlaps.Add($"{path} (box{(click != null && Overlap(click.Value, at) ? " and click area" : " only")})");
        }
        sb.Append($"; overlaps: {(overlaps.Count > 0 ? string.Join(", ", overlaps) : "none")}");
        return sb.ToString();
    }

    /// <summary>Two boxes on the screen share some area (touching edges do not count).</summary>
    private static bool Overlap(Rect a, Rect b) => a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;

    private static string Px(RectTransform box) => box != null ? Px(PreviewUi.OnScreen(box)) : "?";

    private static string Px(Rect r) => $"x {r.xMin:0}-{r.xMax:0} y {r.yMin:0}-{r.yMax:0}";
}
