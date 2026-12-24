using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The FULLY LOADED tab in the game's own SETTINGS screen, at the main menu, in the lobby's ESC menu
/// and in a match's pause menu, so a player never has to edit the settings file.
///
/// <b>How it is added.</b> Since the game's 14 Nov 2026 update its settings are one screen,
/// <c>SettingsMenu</c>, holding a list of tabs: a toggle in the tab bar, a page, the row the pad
/// starts on, and whether APPLY shows. A prefix on its <c>Awake</c> builds our toggle, page and rows
/// from clean copies of the game's own (<see cref="UiClone"/>'s settings mode), all of them under a
/// switched-off holder of the mod's, and only when every part exists appends one tab, last, with
/// APPLY off. That append is the only write to the game's object. The game's own Awake then wires it
/// exactly as its own tabs: the toggle's listener, the pad's stops, and so LB/RB, Q/E, up and down,
/// left and right, A/Enter and B/Esc are all the game's own code. Each row writes its setting the
/// moment it changes (<see cref="SettingsTabRows"/>); there is no APPLY on this tab.
///
/// <b>The lobby.</b> Since the game's 19 Dec 2026 update (build 27511429) the lobby has the same
/// screen in its own ESC menu, and while that menu is open the game keeps its own lobby keys and
/// clicks from the lobby underneath (<see cref="LobbyPause"/>). The tab is there too, with a match's
/// rows: Max Players and Restart Now stay on the main menu's page, so neither the lobby nor a match
/// ever offers a restart. Mod Updates (GitHub build) is on those pages too, under its After a Restart
/// header: it is read when the game starts, as its help says, and offers no restart of its own. The
/// Nexus Mods build's Mod Updates, which only says that download doesn't update itself and opens the
/// GitHub releases page on its second press (<c>NexusNote</c>), is on every page as well. Only
/// the screen is found from the game's objects, never its settings object
/// (<c>ChangeSettings</c>, which in the lobby sits apart from the screen and gained a field in that
/// update): the tab neither reads nor calls it.
///
/// <b>RESTORE DEFAULTS.</b> The game's own button resets the game's settings, never ours, so it is
/// hidden while this tab is open and shown again at every other moment. A screen where it cannot be
/// told apart gets no tab at all.
///
/// <b>The page's height.</b> The rows are the game's own height for as long as they all fit between the
/// tabs and the footer's line, and lower when they do not (<see cref="SettingsTabRoom"/>, looked at again
/// as the tab opens and while it is open): so a new row, a new screen size or the wide screens'
/// scaling never pushes the help or the frame over that line.
///
/// <b>Where it is never added.</b> The Arena (Liar's Roulette), the ranked screens, near ranked, and
/// with the mod switched off: decided by the menu's own scene when it wakes, and asked again each time
/// the lobby's or a match's screen opens.
///
/// <b>When a game update breaks it.</b> The game's classes are checked at load (<see cref="ShapeOk"/>);
/// the build is all or nothing; a postfix checks the game wired it, a finalizer sees any exception
/// from the game's Awake, and three failures in a row of the upkeep take it out. Every failure turns
/// only this feature off (<see cref="FeatureHealth.Withdraw"/>); the settings file keeps working.
///
/// <b>Type-load safety.</b> This class's fields hold only Unity's own types; the game's are named in
/// methods only, each inside its caller's try, so a renamed game class costs only the method naming it.
/// </summary>
internal static class SettingsTab
{
    // ------------------------------------------------------------------ every word a player sees from this class

    private const string NoteSaved = "Saved as soon as you change them. Installing the mod again puts them back to their defaults.";
    private const string NoteSwitch = "The FULLY LOADED switch on the main menu turns the whole mod off.";
    // The lobby's page and a match's: neither has Max Players.
    private const string NotePaused = "Max Players is on this tab in the main menu's settings.";
    private const string PendingWords = "FULLY LOADED: Max Players becomes {0} when the game restarts";

    /// <summary>Every English key above, for the test driver's check of the word table (<c>flset words</c>).</summary>
    private static readonly string[] EveryWord = { NoteSaved, NoteSwitch, NotePaused, PendingWords };

    // ------------------------------------------------------------------ names and timings

    /// <summary>The load piece's label in the health table.</summary>
    internal const string TabLabel = "settings tab: FULLY LOADED in the game's settings";

    private const string ToggleName = "LB8P_FLTab";
    private const string PageName = "LB8P_FLPage";
    private const string HoldName = "LB8P_TabHold";
    private const string HelpName = "LB8P_FLHelp";
    private const string PressName = "LB8P_Press";
    private const string From = "FULLY LOADED tab";

    /// <summary>The lobby's scene, whose ESC menu has had the game's settings since its 19 Dec 2026 update.</summary>
    private const string LobbyScene = "SteamLobby";

    private const float Every = 0.25f;
    private const float ArmSeconds = 4f, ArmFloor = 0.4f, DoneSeconds = 3f, DryRestartSeconds = 2f, FailedSeconds = 4f;
    private const float HoverSeconds = 2f;
    /// <summary>How long after our tab opens the selection is put on the screen if nothing holds it there (<see cref="Refocus"/>).</summary>
    private const float FocusWait = 1.5f;
    private const int MostFailures = 3;

    private static readonly Func<string, bool> KeepRow = t => t == "SettingsRow" || t == "UIFeel";
    private static readonly Func<string, bool> KeepToggle = t => t == "UIFeel";
    private static readonly Func<string, bool> KeepPage = t => t == "UIScrollToSelection";
    private static readonly Func<string, bool> KeepNone = _ => false;

    /// <summary>Which settings screen: the main menu's, the lobby's ESC menu's, or a match's pause menu's.</summary>
    private enum Place { None, Menu, Lobby, Match }

    /// <summary>One settings screen with the tab on it.</summary>
    private sealed class Built
    {
        internal MonoBehaviour Menu;
        internal Place Where = Place.Menu;
        /// <summary>Under a pause menu (the lobby's or a match's): no Max Players, and the guards asked at each opening.</summary>
        internal bool Paused => Where != Place.Menu;
        /// <summary>Whose settings, for the log.</summary>
        internal string Whose => Of(Where);
        internal string Scene = "?";
        internal int Index = -1, Count;
        internal GameObject Toggle, Page, Footer;
        internal string FooterHow;
        internal Il2CppSystem.Object Tab;
        internal UnityAction<int> Listener;
        internal TMP_Text TabText, Help;
        internal readonly List<View> Views = new();
        internal readonly List<GameObject> Headers = new();
        internal readonly List<(TMP_Text Copy, TMP_Text Source, bool Title)> Texts = new();
        internal string Sources = "";
        internal bool FooterHidden, WasActive, WasOpen;
        internal int Heard, Generation = -1;
        internal float Next;
        /// <summary>Until when <see cref="Refocus"/> may still put the selection on the screen; below 0, not now.</summary>
        internal float FocusUntil = -1f;
        internal string HelpKey = "";
        /// <summary>The help area's English keys now, for the test driver.</summary>
        internal string HelpKeys = "";
        /// <summary>The row under the pointer, and when the pointer last moved.</summary>
        internal View Hovered;
        internal Vector2 Pointer = new(-1f, -1f);
        internal float MovedAt = -100f;
        internal string Fit = "";
        /// <summary>The rows' frame, if it is laid out the way <see cref="MakeRoom"/> can set it; the tabs' row and the footer's line it stands between.</summary>
        internal RectTransform Panel, TabsRow, FootLine;
        /// <summary>Every line, and every part of one, that is as high as a row: they are made lower together.</summary>
        internal readonly List<RectTransform> RowHigh = new();
        /// <summary>The game's own row, the help area's height, and a row as it is set now.</summary>
        internal float GameRow = SettingsTabRoom.GameRow, HelpHeight, Row;
        internal bool RoomSaid, RoomOff;
    }

    /// <summary>One row on the page.</summary>
    private sealed class View
    {
        internal SettingsTabRows.Row Spec;
        internal GameObject Go;
        internal Selectable Row;
        internal Toggle Toggle;
        internal Button Left, Right, Press;
        internal TMP_Text Label, Value, OnText, OffText;
        internal bool ToggleFromSelector;
        internal string Shown = "";
        internal float ArmedAt, ArmedUntil, DoneUntil, FailedUntil;
        /// <summary>Restart Now could not restart: it says so until nothing waits for a restart.</summary>
        internal bool Refused;
    }

    private sealed class Missing : Exception
    {
        internal Missing(string why) : base(why) { }
    }

    private static readonly List<Built> _live = new();
    /// <summary>What the prefix made of each settings screen it saw, by the screen's instance id.</summary>
    private static readonly Dictionary<int, string> _seen = new();
    private static string _guard;
    private static int _failures;
    private static bool _menuBuilt, _lobbyBuilt, _matchBuilt, _breakNext;
    private static string _offWhy;
    private static string _container;
    private static int _insertAt;
    private static Dictionary<string, string> _prefs;
    /// <summary>The test driver's later steps: second presses, half a second after the first, and the wait for a screen to come up.</summary>
    private static readonly List<(float At, Action Do)> _later = new();

    /// <summary>The main menu's tab was built this session and the feature is still on: the pointers may name it.</summary>
    internal static bool MenuReady => _menuBuilt && FeatureHealth.On(Feature.Settings);

    /// <summary>The main menu's line while a Max Players change waits for the next start, else null.</summary>
    internal static string PendingLine => Limits.Pending ? Words.F(PendingWords, Limits.Chosen) : null;

    /// <summary>For the bug report: on or off and why, and where it was built this session. No names, no words from the screen.</summary>
    internal static string Describe()
    {
        bool on = FeatureHealth.On(Feature.Settings);
        string state = on ? "on" : $"off ({_offWhy ?? "at load: the game's settings classes are not the shape the tab was written for, or it was failed on purpose"})";
        return $"{state}, built at the main menu: {(_menuBuilt ? "yes" : "no")}, built in the lobby: {(_lobbyBuilt ? "yes" : "no")}, " +
               $"built in a match: {(_matchBuilt ? "yes" : "no")}";
    }

    /// <summary>Whose settings a screen is, for the log: the main menu's, the lobby's or a match's.</summary>
    private static string Of(Place where) =>
        where == Place.Menu ? "the main menu's" : where == Place.Lobby ? "the lobby's" : "a match's";

    /// <summary>The feature off for the session: every pointer goes back to the file's words.</summary>
    private static void Withdraw(string why, string shortWhy)
    {
        _offWhy ??= shortWhy;
        FeatureHealth.Withdraw(Feature.Settings, why);
    }

    // ------------------------------------------------------------------ the load-time check

    private static readonly string[] TabFields =
        { "name:String", "toggle:Toggle", "page:GameObject", "firstSelected:Selectable", "showApply:Boolean", "onApply:UnityEvent" };

    private static readonly string[] MenuFields =
    {
        "tabs:List", "startTab:Int32", "resetTabOnEnable:Boolean", "applyButton:GameObject", "applyPrompt:GameObject",
        "handleInput:Boolean", "handleBack:Boolean", "onBack:UnityEvent", "onTabChanged:TabEvent", "footerStop:Selectable",
        "_current:Int32", "_syncing:Boolean", "_stops:List[]", "_live:List", "_navSignature:Int32",
    };

    private static readonly string[] RowFields =
    {
        "kind:Kind", "left:Button", "right:Button", "toggle:Toggle", "onView:GameObject", "offView:GameObject",
        "slider:Slider", "sliderSteps:Int32", "button:Button",
    };

    private static readonly string[] MenuMethods = { "Awake", "OpenTab", "NextTab", "PreviousTab", "Back", "RebuildNavigation", "FocusPage" };
    private static readonly string[] RowMethods = { "Step", "OnMove", "OnSubmit", "RefreshToggleView" };

    private const Il2CppSystem.Reflection.BindingFlags Declared =
        Il2CppSystem.Reflection.BindingFlags.Instance | Il2CppSystem.Reflection.BindingFlags.Public |
        Il2CppSystem.Reflection.BindingFlags.NonPublic | Il2CppSystem.Reflection.BindingFlags.DeclaredOnly;

    /// <summary>
    /// Whether this game build's settings classes are the shape the tab was written for: the tab's
    /// fields exactly, the menu's and row's fields and methods at least (added fields are allowed and
    /// logged), and the row kinds' numbers exactly. Never throws: false with the reason.
    /// </summary>
    internal static bool ShapeOk(out string why)
    {
        try { return Shape(out why); }
        catch (Exception e) { why = $"{e.GetType().Name}: {e.Message}"; return false; }
    }

    private static bool Shape(out string why)
    {
        var problems = new List<string>();
        var added = new List<string>();
        Fields(Il2CppType.Of<SettingsMenu.Tab>(), "SettingsMenu.Tab", TabFields, true, problems, added);
        Fields(Il2CppType.Of<SettingsMenu>(), "SettingsMenu", MenuFields, false, problems, added);
        Fields(Il2CppType.Of<SettingsRow>(), "SettingsRow", RowFields, false, problems, added);
        Methods(Il2CppType.Of<SettingsMenu>(), "SettingsMenu", MenuMethods, problems);
        Methods(Il2CppType.Of<SettingsRow>(), "SettingsRow", RowMethods, problems);

        var kinds = new List<string>();
        foreach (var value in Enum.GetValues(typeof(SettingsRow.Kind)))
            kinds.Add($"{value}={Convert.ToInt32(value, CultureInfo.InvariantCulture)}");
        string want = "Selector=0,Toggle=1,Slider=2,Button=3";
        if (string.Join(",", kinds) != want) problems.Add($"SettingsRow.Kind is {string.Join(",", kinds)}, not {want}");

        if (added.Count > 0) Plugin.Log.LogInfo($"[settings] shape: fields the game added since the check was written: {string.Join(", ", added)}");
        why = problems.Count == 0 ? null : string.Join("; ", problems);
        return problems.Count == 0;
    }

    private static void Fields(Il2CppSystem.Type type, string owner, string[] want, bool exactly, List<string> problems, List<string> added)
    {
        var have = new Dictionary<string, string>();
        foreach (var field in type.GetFields(Declared))
            if (field != null) have[field.Name] = TypeName(field.FieldType);

        var named = new HashSet<string>();
        foreach (string pair in want)
        {
            string name = pair.Substring(0, pair.IndexOf(':')), kind = pair.Substring(pair.IndexOf(':') + 1);
            named.Add(name);
            if (!have.TryGetValue(name, out var found)) problems.Add($"{owner}.{name} is gone");
            else if (found != kind) problems.Add($"{owner}.{name} is a {found}, not a {kind}");
        }
        foreach (var pair in have)
        {
            if (named.Contains(pair.Key)) continue;
            if (exactly) problems.Add($"{owner} has a new field {pair.Key}");
            else added.Add($"{owner}.{pair.Key}");
        }
    }

    /// <summary>A field's type by its short name, a generic one without its arguments: List, List[].</summary>
    private static string TypeName(Il2CppSystem.Type type)
    {
        string name = type != null ? type.Name ?? "?" : "?";
        int tick = name.IndexOf('`');
        return tick < 0 ? name : name.Substring(0, tick) + (name.EndsWith("[]", StringComparison.Ordinal) ? "[]" : "");
    }

    private static void Methods(Il2CppSystem.Type type, string owner, string[] want, List<string> problems)
    {
        var have = new HashSet<string>();
        foreach (var method in type.GetMethods(Declared))
            if (method != null) have.Add(method.Name);
        foreach (string name in want)
            if (!have.Contains(name)) problems.Add($"{owner}.{name}() is gone");
    }

    // ------------------------------------------------------------------ where it belongs

    /// <summary>
    /// Main menu: the screen's own scene is the main menu's, with no pause menu above it. Lobby or
    /// match: a pause menu above it (the lobby's ESC menu, or a match's pause menu), in neither the
    /// Arena's nor a ranked scene, and neither the Arena nor ranked near nor a preview's own scene
    /// (<see cref="GuardSays"/>, yes when unsure: an Arena lobby is still the lobby's scene, and the bar
    /// walk's bar is a match's scene with no connection). The menu's own scene is asked, never the
    /// active one, which can still be the last scene during a load. A pause menu in a scene other than
    /// the lobby's is a match's, so an unknown scene gets the rows that need no restart.
    /// </summary>
    private static Place Where(SettingsMenu menu, out string why)
    {
        why = null;
        if (!FeatureHealth.On(Feature.Settings)) { why = "the settings tab is off on this copy"; return Place.None; }
        if (_guard != null) { why = $"treated as {_guard} by the test driver"; return Place.None; }

        var tabs = menu.tabs;
        if (tabs == null || tabs.Count == 0) { why = "the screen has no tabs"; return Place.None; }
        for (int i = 0; i < tabs.Count; i++)
        {
            var tab = tabs[i];
            if (tab != null && tab.toggle != null && tab.toggle.name == ToggleName) { why = "our tab is already in the list"; return Place.None; }
        }

        string scene = menu.gameObject.scene.name ?? "";
        if (!PauseAbove(menu.transform))
        {
            if (scene == Matchmaking.Menu) return Place.Menu;
            why = $"a settings screen with no pause menu above it, in scene {scene}, not the main menu's";
            return Place.None;
        }
        if (scene == Table.ArenaScene || RankedGuard.IsRankedScene(scene)) { why = $"the scene is {scene}"; return Place.None; }
        string guard = GuardSays(scene);
        if (guard != null) { why = guard; return Place.None; }
        return scene == LobbyScene ? Place.Lobby : Place.Match;
    }

    private static bool PauseAbove(Transform t)
    {
        for (var at = t; at != null; at = at.parent)
            if (HasType(at.gameObject, "PauseMenu")) return true;
        return false;
    }

    private static bool HasType(GameObject go, string type)
    {
        if (go == null) return false;
        foreach (var part in go.GetComponents<MonoBehaviour>())
            if (part != null && part.GetIl2CppType().Name == type) return true;
        return false;
    }

    // ------------------------------------------------------------------ the game's Awake

    [HarmonyPatch(typeof(SettingsMenu), "Awake")]
    internal static class Hooks
    {
        // Each inside its own try: nothing of ours, not even a method that fails to compile after a
        // game update, may stop the game's own Awake from running.
        [HarmonyPrefix]
        private static void Prefix(SettingsMenu __instance)
        {
            try { Build(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] the build could not run: {e.GetType().Name}: {e.Message}"); }
        }

        [HarmonyPostfix]
        private static void Postfix(SettingsMenu __instance)
        {
            try { Verify(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] the check after Awake could not run: {e.GetType().Name}: {e.Message}"); }
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception, SettingsMenu __instance)
        {
            try { if (__exception != null) Failed(__instance, $"the game's Awake threw {__exception.GetType().Name}"); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] after the game's Awake threw: {e.GetType().Name}: {e.Message}"); }
            return __exception;
        }
    }

    /// <summary>The tab, built all or nothing; anything missing or any exception leaves the screen as shipped.</summary>
    private static void Build(SettingsMenu menu)
    {
        if (menu == null) return;
        int id = 0;
        string scene = "?";
        bool paused = false;
        GameObject hold = null;
        Built made = null;
        try
        {
            id = menu.GetInstanceID();
            scene = menu.gameObject.scene.name ?? "";
            paused = PauseAbove(menu.transform);
            Plugin.Log.LogInfo($"[settings] Awake: a settings screen in scene {scene}, pause menu above: {(paused ? "yes" : "no")}, " +
                               $"frame {Time.frameCount}, {Time.realtimeSinceStartup:0.0} s");

            var place = Where(menu, out string why);
            if (place == Place.None)
            {
                _seen[id] = "left out: " + why;
                Plugin.Log.LogInfo($"[settings] no tab on this screen: {why}");
                return;
            }

            made = new Built { Menu = menu, Where = place, Scene = scene };
            hold = new GameObject(HoldName);
            hold.SetActive(false);
            Make(menu, made, hold);

            _live.Add(made);
            _seen[id] = $"built, index {made.Index}";
            if (place == Place.Menu) _menuBuilt = true;
            else if (place == Place.Lobby) _lobbyBuilt = true;
            else _matchBuilt = true;
            Plugin.Log.LogInfo($"[settings] tab added to {made.Whose} settings: index {made.Index} of {made.Count}, " +
                               $"{made.Views.Count} row(s), from {made.Sources}{made.Fit}");
        }
        catch (Exception e)
        {
            string why = e is Missing ? e.Message : $"{e.GetType().Name}: {e.Message}";
            try { RollBack(menu, made); }
            catch (Exception r) { Plugin.Log.LogWarning($"[settings] roll-back: {r.GetType().Name}: {r.Message}"); }
            if (id != 0) _seen[id] = "rolled back: " + why;
            string whose = made != null ? made.Whose : !paused ? Of(Place.Menu) : Of(scene == LobbyScene ? Place.Lobby : Place.Match);
            Plugin.Log.LogWarning($"[settings] no tab on {whose} settings ({scene}): {why} - rolled back, the screen is as shipped");
            Withdraw($"a settings screen could not take the tab ({why})",
                     $"a settings screen could not take the tab: {(e is Missing ? e.Message : e.GetType().Name)}");
            TakeOutAll("the settings tab was switched off");
        }
        finally
        {
            if (hold != null) UnityEngine.Object.Destroy(hold);
        }
    }

    private static void Make(SettingsMenu menu, Built made, GameObject hold)
    {
        var tabs = menu.tabs;
        int n = tabs.Count;
        var last = tabs[n - 1];
        if (last == null || last.toggle == null) throw new Missing("no tab toggle on the last tab");
        if (last.page == null) throw new Missing("no page on the last tab");

        // RESTORE DEFAULTS first: never a tab beside a reset of the game's settings we cannot hide.
        made.Footer = FindRestore(menu, out string how);
        made.FooterHow = how;
        if (made.Footer == null) throw new Missing("the game's RESTORE DEFAULTS cannot be identified: " + how);

        // 1. The tab toggle: the last one's copy, keeping its toggle group, off.
        var tabCopy = UiClone.Make(last.toggle.gameObject, hold.transform, ToggleName, null, KeepToggle, null, true);
        if (tabCopy == null) throw new Missing("the tab toggle did not copy cleanly");
        made.Toggle = tabCopy;
        var toggle = tabCopy.GetComponent<Toggle>();
        if (toggle == null) throw new Missing("the tab toggle's copy has no Toggle");
        toggle.SetIsOnWithoutNotify(false);
        made.TabText = tabCopy.GetComponentInChildren<TMP_Text>(true);
        if (made.TabText == null) throw new Missing("the tab toggle has no label");
        float size = made.TabText.fontSize;
        made.TabText.enableWordWrapping = true;
        made.TabText.enableAutoSizing = true;
        made.TabText.fontSizeMax = size;
        made.TabText.fontSizeMin = size * 0.6f;
        made.Texts.Add((made.TabText, last.toggle.GetComponentInChildren<TMP_Text>(true), false));

        // 2. The page: the game's page with the most rows, pruned to its frame.
        int pageTab = -1, most = -1;
        for (int i = 0; i < n; i++)
        {
            var page = tabs[i] != null ? tabs[i].page : null;
            if (page == null) continue;
            int rows = page.GetComponentsInChildren<SettingsRow>(true).Length;
            if (rows > most) { most = rows; pageTab = i; }
        }
        if (pageTab < 0 || most <= 0) throw new Missing("no page with rows");
        _container = null;
        var pageCopy = UiClone.Make(tabs[pageTab].page, hold.transform, PageName, null, KeepPage, PrunePage, true);
        if (pageCopy == null) throw new Missing($"tab {pageTab}'s page did not copy cleanly");
        made.Page = pageCopy;
        var container = _container == null ? null : _container.Length == 0 ? pageCopy.transform : pageCopy.transform.Find(_container);
        if (container == null) throw new Missing("the page's copy has no row container");

        // 3. The rows' sources: the first Toggle and Selector rows that copy cleanly, across every tab.
        var toggles = new List<SettingsRow>();
        var selectors = new List<SettingsRow>();
        for (int i = 0; i < n; i++)
        {
            var page = tabs[i] != null ? tabs[i].page : null;
            if (page == null) continue;
            foreach (var row in page.GetComponentsInChildren<SettingsRow>(true))
            {
                // Never one of the pause list's player cells (their rows are the game's too): only
                // the stretch between the row and its page is asked, because in a match and in the
                // lobby the whole settings page sits under the pause menu's own link to the game.
                if (row == null || Within(row.transform, page.transform, "PauseMenuGameLink")) continue;
                if (row.kind == SettingsRow.Kind.Toggle) toggles.Add(row);
                else if (row.kind == SettingsRow.Kind.Selector) selectors.Add(row);
            }
        }

        // 5. Headers' and the help area's source: a section header on a page, else a row's label.
        var headerSource = HeaderSource(tabs);
        int toggleAt = 0, selectorAt = 0, slot = Math.Max(0, _insertAt);
        var group = SettingsTabRows.Group.None;
        foreach (var spec in SettingsTabRows.All)
        {
            if (made.Paused ? !spec.InPause : !spec.InMenu) continue;
            if (spec.Entry != null && spec.Entry() == null) continue;

            if (spec.Group != SettingsTabRows.Group.None && spec.Group != group)
            {
                group = spec.Group;
                var header = MakeHeader(headerSource, hold, $"LB8P_FLHeader{(int)group}", made, toggles.Count > 0 ? toggles[0] : selectors.Count > 0 ? selectors[0] : null);
                if (header == null) throw new Missing("no header copied cleanly");
                Insert(header, container, ref slot);
                made.Headers.Add(header);
            }

            bool asToggle = spec.Kind == SettingsTabRows.Kind.Toggle || spec.Kind == SettingsTabRows.Kind.NamedToggle;
            View view = null;
            if (asToggle && toggleAt >= 0) view = MakeRow(spec, toggles, ref toggleAt, hold, made);
            if (view == null) view = MakeRow(spec, selectors, ref selectorAt, hold, made);
            if (view == null) throw new Missing($"no clean {(asToggle ? "Toggle or Selector" : "Selector")} row for {spec.Key}");
            Insert(view.Go, container, ref slot);
            made.Views.Add(view);
        }
        if (made.Views.Count == 0) throw new Missing("no rows");

        // The help area: two lines inside the rows' frame, under the last row.
        var helpSlot = MakeHelp(headerSource, hold, made, toggles.Count > 0 ? toggles[0] : selectors.Count > 0 ? selectors[0] : null, out float helpHeight);
        if (helpSlot == null) throw new Missing("no help area copied cleanly");
        Insert(helpSlot, container, ref slot);
        FitDivider(made, container, helpHeight);
        if (container.GetComponent<LayoutGroup>() == null) Stack(container, tabs[pageTab].page);
        made.HelpHeight = helpHeight;
        FindRoom(made, menu, container, last.toggle.transform.parent);

        // A row that shows only sometimes (Restart Now) starts as it should be.
        foreach (var view in made.Views)
            if (view.Spec.Visible != null) view.Go.SetActive(Visible(view));

        // 6. Fonts: each copy carries the screen's authored font for its kind before the screen files it.
        var fonts = FindFontOverride(menu);
        AuthoredFonts(fonts, made);

        Label(made);

        // 7. The append, now that every part exists: the toggle, the page, the tab, the listener.
        var bar = last.toggle.transform.parent;
        tabCopy.transform.SetParent(bar, false);
        tabCopy.transform.SetSiblingIndex(last.toggle.transform.GetSiblingIndex() + 1);
        if (bar.GetComponent<LayoutGroup>() == null && n >= 2 && tabs[n - 2] != null && tabs[n - 2].toggle != null)
        {
            // Placed by hand: one more step along the bar.
            var a = tabs[n - 2].toggle.GetComponent<RectTransform>();
            var b = last.toggle.GetComponent<RectTransform>();
            tabCopy.GetComponent<RectTransform>().anchoredPosition = b.anchoredPosition + (b.anchoredPosition - a.anchoredPosition);
        }
        pageCopy.SetActive(false);
        pageCopy.transform.SetParent(last.page.transform.parent, false);
        pageCopy.transform.SetSiblingIndex(last.page.transform.GetSiblingIndex() + 1);

        var tab = NewTab();
        tab.name = Plugin.TagName;
        tab.toggle = toggle;
        tab.page = pageCopy;
        tab.firstSelected = made.Views[0].Row;
        tab.showApply = false;
        tab.onApply = new UnityEvent();
        tabs.Add(tab);
        made.Tab = tab;
        made.Index = tabs.Count - 1;
        made.Count = tabs.Count;

        made.Listener = new Action<int>(index => TabChanged(made, index));
        menu.onTabChanged.AddListener(made.Listener);

        // The test kit's roll-back proof: the last step done, then a failure (flset breaknext).
        if (_breakNext)
        {
            _breakNext = false;
            throw new Missing("the test driver broke this build at its last step (flset breaknext)");
        }

        if (fonts != null)
        {
            try { fonts.Apply(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] the screen's fonts were not applied to the tab: {e.GetType().Name}"); }
        }
        FitFaces(made);
        MakeRoom(made);

        made.Sources = $"page of tab {pageTab}, header {(headerSource != null ? headerSource.GetIl2CppType().Name : "none")}, " +
                       $"rows {(toggles.Count > 0 && toggleAt >= 0 ? "Toggle" : "-")}/{(selectorAt >= 0 && selectors.Count > 0 ? "Selector" : "-")}, " +
                       $"footer {how}";
    }

    /// <summary>The game's Tab, made the plain way, else by the runtime's own constructor call.</summary>
    private static SettingsMenu.Tab NewTab()
    {
        try { return new SettingsMenu.Tab(); }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[settings] a Tab could not be made directly ({e.GetType().Name}) - trying the runtime's constructor");
            return Il2CppSystem.Activator.CreateInstance(Il2CppType.Of<SettingsMenu.Tab>()).Cast<SettingsMenu.Tab>();
        }
    }

    /// <summary>Whether a part is in one of the game's rows: the row itself or anything under it.</summary>
    private static bool InRow(Transform t) => Under(t, "SettingsRow");

    /// <summary>Whether a part of that type is on <paramref name="t"/> or above it, below <paramref name="top"/>.</summary>
    private static bool Within(Transform t, Transform top, string type)
    {
        for (var at = t; at != null && at.Pointer != top.Pointer; at = at.parent)
            if (HasType(at.gameObject, type)) return true;
        return false;
    }

    private static bool Under(Transform t, string type)
    {
        for (var at = t; at != null; at = at.parent)
            if (HasType(at.gameObject, type)) return true;
        return false;
    }

    /// <summary>
    /// The page's copy pruned to its frame: the row container (the rows' common parent) emptied, and
    /// every other object with a row, a text or the game's row placeholders taken out.
    /// </summary>
    private static void PrunePage(GameObject copy)
    {
        var rows = new List<Transform>();
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (part != null && part.GetIl2CppType().Name == "SettingsRow") rows.Add(part.transform);
        if (rows.Count == 0) return;

        var container = rows[0].parent;
        foreach (var row in rows)
            while (container != null && !row.IsChildOf(container)) container = container.parent;
        if (container == null) container = copy.transform;
        _container = RelPath(container, copy.transform);

        // Emptied of everything with a row, a text or a control in it; the panel's own decorations
        // (its rules and dividers) stay, and ours go where the game's first row was.
        var children = new List<Transform>();
        for (int i = 0; i < container.childCount; i++) children.Add(container.GetChild(i));
        int kept = 0;
        _insertAt = -1;
        foreach (var child in children)
        {
            if (!HoldsContent(child)) { kept++; continue; }
            if (_insertAt < 0) _insertAt = kept;
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
        if (_insertAt < 0) _insertAt = kept;

        foreach (var t in copy.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || container.IsChildOf(t)) continue;
            bool drop = t.GetComponent<TMP_Text>() != null || HasType(t.gameObject, "SettingsRow") || HasType(t.gameObject, "SettingsRowPlaceholders");
            if (drop) UnityEngine.Object.DestroyImmediate(t.gameObject);
        }
    }

    /// <summary>Whether a part of a page holds a row, a text or a control: what a page's copy is emptied of.</summary>
    private static bool HoldsContent(Transform t)
    {
        if (t.GetComponentInChildren<TMP_Text>(true) != null || t.GetComponentInChildren<Selectable>(true) != null) return true;
        foreach (var part in t.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (part == null) continue;
            string type = part.GetIl2CppType().Name;
            if (type == "SettingsRow" || type == "SettingsRowPlaceholders") return true;
        }
        return false;
    }

    private static string RelPath(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (var at = t; at != null && at.Pointer != root.Pointer; at = at.parent) parts.Add(at.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    /// <summary>A section header's text on any page (a text in a row container that is not in a row), else the first row label.</summary>
    private static TMP_Text HeaderSource(Il2CppSystem.Collections.Generic.List<SettingsMenu.Tab> tabs)
    {
        TMP_Text label = null;
        for (int i = 0; i < tabs.Count; i++)
        {
            var page = tabs[i] != null ? tabs[i].page : null;
            if (page == null) continue;
            var rows = page.GetComponentsInChildren<SettingsRow>(true);
            if (rows.Length == 0) continue;
            var container = rows[0].transform.parent;
            foreach (var row in rows)
                while (container != null && !row.transform.IsChildOf(container)) container = container.parent;
            if (container == null) continue;

            foreach (var text in container.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text == null) continue;
                if (InRow(text.transform))
                {
                    label ??= text;
                    continue;
                }
                return text;
            }
        }
        return label;
    }

    /// <summary>A clean copy of a game text with no control on it, to write our own words in.</summary>
    private static TMP_Text MakeText(TMP_Text source, GameObject hold, string name, Built made, bool title)
    {
        if (source == null) return null;
        var copy = UiClone.Make(source.gameObject, hold.transform, name, null, KeepNone, null, true);
        if (copy == null) return null;
        foreach (var s in copy.GetComponentsInChildren<Selectable>(true)) UnityEngine.Object.DestroyImmediate(s);
        foreach (var g in copy.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        var text = copy.GetComponent<TMP_Text>() ?? copy.GetComponentInChildren<TMP_Text>(true);
        if (text != null) made.Texts.Add((text, source, title));
        return text;
    }

    /// <summary>
    /// A group's header: a copied game text in a slot the size of one of the game's rows, so the page's
    /// layout gives it a row's place, with its words from the row's left edge. No control on it.
    /// </summary>
    private static GameObject MakeHeader(TMP_Text source, GameObject hold, string name, Built made, SettingsRow like)
    {
        var text = MakeText(source, hold, name + "_Text", made, false);
        if (text == null) return null;
        var slot = new GameObject(name) { layer = text.gameObject.layer };
        var box = slot.AddComponent<RectTransform>();
        box.SetParent(hold.transform, false);
        var rowBox = like != null ? like.GetComponent<RectTransform>() : null;
        if (rowBox != null)
        {
            box.anchorMin = rowBox.anchorMin;
            box.anchorMax = rowBox.anchorMax;
            box.pivot = rowBox.pivot;
            box.sizeDelta = rowBox.sizeDelta;
        }
        var layout = slot.AddComponent<LayoutElement>();
        var rowLayout = like != null ? like.GetComponent<LayoutElement>() : null;
        float height = rowBox != null ? rowBox.rect.height : 44f;
        layout.preferredHeight = rowLayout != null && rowLayout.preferredHeight > 0f ? rowLayout.preferredHeight : height;
        layout.minHeight = rowLayout != null && rowLayout.minHeight > 0f ? rowLayout.minHeight : height;
        if (rowLayout != null && rowLayout.preferredWidth > 0f) layout.preferredWidth = rowLayout.preferredWidth;

        var words = text.GetComponent<RectTransform>();
        words.SetParent(box, false);
        words.anchorMin = Vector2.zero;
        words.anchorMax = Vector2.one;
        words.pivot = new Vector2(0.5f, 0.5f);
        words.offsetMin = Vector2.zero;
        words.offsetMax = Vector2.zero;
        var element = text.GetComponent<LayoutElement>();
        if (element != null) element.ignoreLayout = true;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.margin = new Vector4(24f, 0f, 0f, 0f);
        // As high in its line as the rows' own labels are in theirs, whatever face the language has:
        // those stand in the line's middle, a little lowered by their margin. Set by the middle of its
        // letters instead, a header in Russian or Chinese stood nearer the group above it than its own.
        var label = like != null ? like.GetComponentInChildren<TMP_Text>(true) : null;
        if (label != null)
        {
            text.verticalAlignment = label.verticalAlignment;
            text.margin = new Vector4(24f, label.margin.y, 0f, label.margin.w);
        }
        text.enableWordWrapping = false;
        return slot;
    }

    /// <summary>One of ours into the page's row container, in order, where the game's first row was.</summary>
    private static void Insert(GameObject item, Transform container, ref int slot)
    {
        item.transform.SetParent(container, false);
        item.transform.SetSiblingIndex(Math.Min(slot, container.childCount - 1));
        slot++;
    }

    /// <summary>One row: a clean copy of the first source row of its kind that copies cleanly, set up for the spec.</summary>
    private static View MakeRow(SettingsTabRows.Row spec, List<SettingsRow> sources, ref int at, GameObject hold, Built made)
    {
        if (at < 0) return null;
        for (int i = at; i < sources.Count; i++)
        {
            var source = sources[i];
            var copy = UiClone.Make(source.gameObject, hold.transform, $"LB8P_FLRow_{spec.Key}", null, KeepRow, null, true);
            if (copy == null) continue;
            var view = SetUp(spec, source, copy, made);
            if (view == null)
            {
                UnityEngine.Object.DestroyImmediate(copy);
                continue;
            }
            at = i;
            return view;
        }
        at = -1;
        return null;
    }

    private static View SetUp(SettingsTabRows.Row spec, SettingsRow source, GameObject copy, Built made)
    {
        var row = copy.GetComponent<SettingsRow>();
        if (row == null) return null;
        var view = new View { Spec = spec, Go = copy, Row = row, Left = row.left, Right = row.right };

        bool toggleKind = spec.Kind == SettingsTabRows.Kind.Toggle || spec.Kind == SettingsTabRows.Kind.NamedToggle;
        if (row.kind == SettingsRow.Kind.Toggle)
        {
            if (!toggleKind || row.toggle == null) return null;
            view.Toggle = row.toggle;
            view.OnText = TextIn(row.onView);
            view.OffText = TextIn(row.offView);
            if (view.OnText == null || view.OffText == null) return null;   // views that are not words: built from a selector instead
            var onSource = TextIn(source.onView);
            var offSource = TextIn(source.offView);
            made.Texts.Add((view.OnText, onSource, false));
            made.Texts.Add((view.OffText, offSource, false));
            view.Label = LabelIn(copy, row.onView, row.offView, null, null);
            if (view.Label == null) return null;
            view.Toggle.onValueChanged.AddListener(new Action<bool>(on => Toggled(view, on)));
        }
        else if (row.kind == SettingsRow.Kind.Selector)
        {
            if (view.Left == null || view.Right == null) return null;
            view.Value = ValueIn(source, copy, view.Left, view.Right);
            if (view.Value == null) return null;
            made.Texts.Add((view.Value, Same(view.Value, copy, source), false));
            view.Label = LabelIn(copy, view.Left.gameObject, view.Right.gameObject, view.Value.gameObject, null);
            if (view.Label == null) return null;
            foreach (var other in copy.GetComponentsInChildren<TMP_Text>(true))
                if (other != null && other.Pointer != view.Value.Pointer && other.name.StartsWith("txt_", StringComparison.OrdinalIgnoreCase))
                    other.gameObject.SetActive(false);

            if (spec.Kind == SettingsTabRows.Kind.Action)
            {
                row.kind = SettingsRow.Kind.Button;
                view.Left.gameObject.SetActive(false);
                view.Right.gameObject.SetActive(false);
                // Kept only for a word of the row's own there (the Nexus Mods build's Mod Updates), with no arrows.
                view.Value.gameObject.SetActive(spec.ValueWord != null);
                view.Press = PressArea(copy);
                row.button = view.Press;
                view.Press.onClick.AddListener(new Action(() => Pressed(made, view)));
            }
            else
            {
                view.ToggleFromSelector = toggleKind;
                view.Left.onClick.AddListener(new Action(() => Stepped(view, -1)));
                view.Right.onClick.AddListener(new Action(() => Stepped(view, +1)));
            }
        }
        else return null;

        made.Texts.Add((view.Label, Same(view.Label, copy, source), false));
        return view;
    }

    /// <summary>The text a view shows: the view itself, or the first text under it.</summary>
    private static TMP_Text TextIn(GameObject go) =>
        go == null ? null : go.GetComponent<TMP_Text>() ?? go.GetComponentInChildren<TMP_Text>(true);

    /// <summary>The same object in the source row as <paramref name="inCopy"/> is in the copy, by its path.</summary>
    private static TMP_Text Same(TMP_Text inCopy, GameObject copy, SettingsRow source)
    {
        if (inCopy == null) return null;
        string path = RelPath(inCopy.transform, copy.transform);
        var t = path.Length == 0 ? source.transform : source.transform.Find(path);
        return t != null ? t.GetComponent<TMP_Text>() : null;
    }

    /// <summary>
    /// A selector's value: the text its HorizontalSelector writes in the source row, found at the same
    /// place in the copy; else a child named txt_text; else the text between the two arrows.
    /// </summary>
    private static TMP_Text ValueIn(SettingsRow source, GameObject copy, Button left, Button right)
    {
        try
        {
            var selector = source.GetComponentInChildren<HorizontalSelector>(true);
            var said = selector != null ? selector.text : null;
            if (said != null && said.transform.IsChildOf(source.transform))
            {
                string path = RelPath(said.transform, source.transform);
                var t = path.Length == 0 ? copy.transform : copy.transform.Find(path);
                var text = t != null ? t.GetComponent<TMP_Text>() : null;
                if (text != null) return text;
            }
        }
        catch { /* the selector's own field: a fallback below */ }

        foreach (var t in copy.GetComponentsInChildren<TMP_Text>(true))
            if (t != null && t.name == "txt_text") return t;

        float a = left.transform.position.x, b = right.transform.position.x;
        foreach (var t in copy.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null || t.transform.IsChildOf(left.transform) || t.transform.IsChildOf(right.transform)) continue;
            float x = t.transform.position.x;
            if (x > Math.Min(a, b) && x < Math.Max(a, b)) return t;
        }
        return null;
    }

    /// <summary>
    /// The row's label: its text named Label, else its first text outside the views, the arrows and
    /// the value that is not one of a selector's value texts (txt_text, txt_text_low).
    /// </summary>
    private static TMP_Text LabelIn(GameObject copy, GameObject a, GameObject b, GameObject c, GameObject d)
    {
        TMP_Text first = null;
        foreach (var t in copy.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null) continue;
            if (Inside(t, a) || Inside(t, b) || Inside(t, c) || Inside(t, d)) continue;
            if (string.Equals(t.name, "Label", StringComparison.OrdinalIgnoreCase)) return t;
            if (first == null && !t.name.StartsWith("txt_", StringComparison.OrdinalIgnoreCase)) first = t;
        }
        return first;
    }

    private static bool Inside(TMP_Text t, GameObject go) => go != null && t.transform.IsChildOf(go.transform);

    /// <summary>
    /// An action row's click area: a clear button over the whole row, last so it is on top, with no
    /// pad stop of its own (the row is the stop) and no look of its own.
    /// </summary>
    private static Button PressArea(GameObject row)
    {
        var go = new GameObject(PressName) { layer = row.layer };
        var box = go.AddComponent<RectTransform>();
        box.SetParent(row.transform, false);
        box.anchorMin = Vector2.zero;
        box.anchorMax = Vector2.one;
        box.offsetMin = Vector2.zero;
        box.offsetMax = Vector2.zero;
        box.SetAsLastSibling();
        var layout = go.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        var clear = go.AddComponent<Image>();
        clear.color = new Color(0f, 0f, 0f, 0f);
        clear.raycastTarget = true;
        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        var nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        return button;
    }

    /// <summary>How far the help's words stand below the upper edge of their slot, beside the text's own small margin.</summary>
    private const float HelpDrop = 6f;

    /// <summary>
    /// The help area: the rows' frame's last laid-out child, under the last row, as wide as a row, two
    /// lines high, in the size of the game's row labels one step smaller. Never on the page's root,
    /// where it would sit under the footer's rule, and in a match by the HUD's key hints; inside the
    /// frame it stays above that rule because the frame does (<see cref="MakeRoom"/>).
    /// </summary>
    private static GameObject MakeHelp(TMP_Text source, GameObject hold, Built made, SettingsRow like, out float height)
    {
        height = 0f;
        var text = MakeText(source, hold, HelpName + "_Text", made, false);
        if (text == null) return null;
        made.Help = text;

        float label = text.enableAutoSizing ? text.fontSizeMax : text.fontSize;
        float size = Math.Max(12f, label * 0.9f);
        text.fontSize = size;
        // Two lines at this size fit in English. The face the game swaps in for Russian sets its
        // lines further apart, so there a second line wanted 65 of the area's 64 units and was cut
        // to the ellipsis (seen on build 27511429: Max Players' "This game keeps 8 until it
        // restarts." never showed in Russian), and a failed save's third line is cut in any
        // language. So the words shrink until they fit, to seven tenths of the size at most.
        text.fontSizeMax = size;
        text.fontSizeMin = Math.Max(10f, size * 0.7f);
        text.enableAutoSizing = true;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.margin = new Vector4(24f, 6f, 24f, 0f);
        height = (float)Math.Ceiling(size * 2f * 1.3f + 12f);

        var slot = new GameObject(HelpName) { layer = text.gameObject.layer };
        var box = slot.AddComponent<RectTransform>();
        box.SetParent(hold.transform, false);
        var rowBox = like != null ? like.GetComponent<RectTransform>() : null;
        if (rowBox != null)
        {
            box.anchorMin = rowBox.anchorMin;
            box.anchorMax = rowBox.anchorMax;
            box.pivot = rowBox.pivot;
            box.sizeDelta = new Vector2(rowBox.sizeDelta.x, height);
        }
        else box.sizeDelta = new Vector2(box.sizeDelta.x, height);
        var layout = slot.AddComponent<LayoutElement>();
        layout.preferredHeight = height;
        layout.minHeight = height;
        var rowLayout = like != null ? like.GetComponent<LayoutElement>() : null;
        if (rowLayout != null && rowLayout.preferredWidth > 0f) layout.preferredWidth = rowLayout.preferredWidth;

        var words = text.GetComponent<RectTransform>();
        words.SetParent(box, false);
        words.anchorMin = Vector2.zero;
        words.anchorMax = Vector2.one;
        words.pivot = new Vector2(0.5f, 0.5f);
        // Lower than the slot by this much, into the frame's own margin: the first line is then as far
        // from the last row as the rows are from each other, and clear of the divider's end.
        words.offsetMin = new Vector2(0f, -HelpDrop);
        words.offsetMax = new Vector2(0f, -HelpDrop);
        var element = text.GetComponent<LayoutElement>();
        if (element != null) element.ignoreLayout = true;
        made.Fit = $", help area {size:0.#} pt in a {height:0}-unit slot";
        return slot;
    }

    /// <summary>
    /// The frame's column divider ends at the last row, so it does not run through the help area: a
    /// divider stretched over the frame's height is raised from the bottom by the help's height.
    /// </summary>
    private static void FitDivider(Built made, Transform container, float height)
    {
        var divider = container.Find("Divider");
        var box = divider != null ? divider.GetComponent<RectTransform>() : null;
        if (box == null || box.anchorMax.y - box.anchorMin.y < 0.5f)
        {
            made.Fit += box == null ? ", no divider" : ", divider not stretched (left as is)";
            return;
        }
        box.offsetMin = new Vector2(box.offsetMin.x, box.offsetMin.y + height);
        made.Fit += ", divider ends above the help";
    }

    /// <summary>
    /// What the page's height is reckoned from, found once at the build: the frame, if it lays its lines
    /// out itself and grows with them, as every page of the game's does (else the page stays as it is);
    /// every part as high as a row; the tabs' row, which has a fixed place on the screen (the bar in it has
    /// none until the game lays it out); and the footer's line, else the row of its buttons just under it.
    /// </summary>
    private static void FindRoom(Built made, SettingsMenu menu, Transform container, Transform bar)
    {
        var layout = container.GetComponent<LayoutGroup>();
        if (layout == null || layout.TryCast<VerticalLayoutGroup>() == null || container.GetComponent<ContentSizeFitter>() == null ||
            made.Page.GetComponentInChildren<ScrollRect>(true) != null)
        {
            made.Fit += ", rows as high as the game's (a page laid out another way)";
            return;
        }
        made.Panel = container.GetComponent<RectTransform>();

        var lines = new List<GameObject>(made.Headers);
        foreach (var view in made.Views) lines.Add(view.Go);
        float own = made.Views[0].Go.GetComponent<RectTransform>().sizeDelta.y;
        if (own > 1f) made.GameRow = own;
        foreach (var line in lines)
            foreach (var part in line.GetComponentsInChildren<RectTransform>(true))
                if (Math.Abs(part.anchorMax.y - part.anchorMin.y) < 0.001f && Math.Abs(part.sizeDelta.y - made.GameRow) < 0.5f)
                    made.RowHigh.Add(part);
        made.Row = made.GameRow;

        made.TabsRow = bar != null && bar.parent != null ? bar.parent.GetComponent<RectTransform>() : null;
        var buttons = menu.footerStop != null ? menu.footerStop.transform.parent : null;
        var rule = buttons != null && buttons.parent != null ? buttons.parent.Find("Line") : null;
        var foot = rule != null ? rule : buttons;
        made.FootLine = foot != null ? foot.GetComponent<RectTransform>() : null;
    }

    /// <summary>
    /// The rows as high, and the frame in the place, that <see cref="SettingsTabRoom"/> reckons for the
    /// room there is now: at the build, as the tab opens, and four times a second while it is open, so a
    /// new screen size, the wide screens' scaling (<see cref="UltrawideArt"/>) or rows that came are
    /// followed. Writes nothing while nothing changed. A failure leaves the page as it is.
    /// </summary>
    private static void MakeRoom(Built made)
    {
        if (made.Panel == null || made.RoomOff) return;
        try
        {
            var box = made.Panel;
            float half = box.parent.GetComponent<RectTransform>().rect.height / 2f;   // the page is as large as the screen
            if (!(half > 300f)) return;   // the screen has no size yet: the next look
            Edges(made, half, out float tabs, out float line);

            int lines = 0, comes = 0;
            foreach (var header in made.Headers) if (header != null && header.activeSelf) lines++;
            foreach (var view in made.Views)
            {
                if (view.Go == null || (!view.Spec.KeepsRoom && !view.Go.activeSelf)) continue;
                lines++;
                if (view.Spec.KeepsRoom) comes++;
            }
            var layout = box.GetComponent<VerticalLayoutGroup>();
            float around = layout.padding.top + layout.padding.bottom + layout.spacing * lines + made.HelpHeight;
            var page = SettingsTabRoom.Reckon(tabs, line, lines, comes, around, made.GameRow);

            if (made.RoomSaid && Math.Abs(page.Row - made.Row) < 0.01f && Math.Abs(page.Top - box.anchoredPosition.y) < 0.01f &&
                Math.Abs(page.Scale - box.localScale.y) < 0.001f) return;

            // The frame hangs from its upper edge, counted from the page's middle, as the game's own do.
            box.anchorMin = new Vector2(box.anchorMin.x, 0.5f);
            box.anchorMax = new Vector2(box.anchorMax.x, 0.5f);
            box.pivot = new Vector2(box.pivot.x, 1f);
            box.anchoredPosition = new Vector2(box.anchoredPosition.x, page.Top);
            box.localScale = new Vector3(page.Scale, page.Scale, 1f);
            foreach (var part in made.RowHigh)
                if (part != null) part.sizeDelta = new Vector2(part.sizeDelta.x, page.Row);
            made.Row = page.Row;
            LayoutRebuilder.MarkLayoutForRebuild(box);

            made.RoomSaid = true;
            Plugin.Log.LogInfo($"[settings] page height on {made.Whose} settings: {lines} line(s){(comes > 0 ? $", {comes} of them only sometimes" : "")}, " +
                               $"{page.Row:0.#} units each (the game's own {made.GameRow:0.#}){(page.Scale < 1f ? $", drawn at {page.Scale:0.00}" : "")}, " +
                               $"the frame from {page.Top:0} above the middle, {page.Height:0} high at most, between the tabs' row at {tabs:0} and the footer's line at {line:0}");
        }
        catch (Exception e)
        {
            made.RoomOff = true;
            Plugin.Log.LogWarning($"[settings] the page's height is left as it is on {made.Whose} settings: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>The lower edge of the tabs' row and the upper edge of the footer's line, up from the page's middle; the game's known places for one that cannot be read.</summary>
    private static void Edges(Built made, float half, out float tabs, out float line)
    {
        tabs = made.TabsRow != null ? EdgeOf(made, made.TabsRow, false) : float.NaN;
        if (!(tabs > 0f && tabs < half)) tabs = SettingsTabRoom.TabsAboveMiddle;
        line = made.FootLine != null ? EdgeOf(made, made.FootLine, true) : float.NaN;
        if (!(line < 0f && line > -half)) line = SettingsTabRoom.LineAboveEdge - half;
    }

    /// <summary>
    /// A part's upper or lower edge, up from our page's middle. Added up from the parts' places in the
    /// screen, never from where they are drawn, so a screen that is still growing in gives the same.
    /// </summary>
    private static float EdgeOf(Built made, RectTransform part, bool upper)
    {
        var root = made.Menu.transform;
        float y = HeightIn(part, upper ? part.rect.yMax : part.rect.yMin, root);
        float middle = HeightIn(made.Panel.parent, 0f, root), one = HeightIn(made.Panel.parent, 1f, root);
        return (y - middle) / (one - middle);
    }

    /// <summary>A height in a part's own space, as its ancestor <paramref name="root"/> counts it.</summary>
    private static float HeightIn(Transform at, float y, Transform root)
    {
        for (; at != null && at.Pointer != root.Pointer; at = at.parent) y = at.localPosition.y + y * at.localScale.y;
        return y;
    }

    /// <summary>Whether a row that shows only sometimes shows now.</summary>
    private static bool Visible(View view)
    {
        try { return view.Spec.Visible == null || view.Spec.Visible(); }
        catch { return false; }
    }

    /// <summary>A container the game laid out by hand: ours stacked at the source rows' own step.</summary>
    private static void Stack(Transform container, GameObject sourcePage)
    {
        var rows = sourcePage.GetComponentsInChildren<SettingsRow>(true);
        float step = 70f;
        if (rows.Length >= 2)
        {
            float d = Math.Abs(rows[0].GetComponent<RectTransform>().anchoredPosition.y - rows[1].GetComponent<RectTransform>().anchoredPosition.y);
            if (d > 1f) step = d;
        }
        float y = rows.Length > 0 ? rows[0].GetComponent<RectTransform>().anchoredPosition.y : 0f;
        for (int i = 0; i < container.childCount; i++)
        {
            var rt = container.GetChild(i).GetComponent<RectTransform>();
            if (rt == null) continue;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y - i * step);
        }
    }

    private static SettingsFontOverride FindFontOverride(SettingsMenu menu)
    {
        for (var at = menu.transform; at != null; at = at.parent)
        {
            var found = at.GetComponent<SettingsFontOverride>();
            if (found != null) return found;
        }
        var inside = menu.GetComponentsInChildren<SettingsFontOverride>(true);
        if (inside.Length > 0) return inside[0];
        var all = menu.transform.root.GetComponentsInChildren<SettingsFontOverride>(true);
        return all.Length > 0 ? all[0] : null;
    }

    /// <summary>
    /// Each copied text first takes the screen's authored font for its kind: the title font if its
    /// source is filed as a title, else the body font. A match's screen wakes as it is opened and has
    /// filed nothing yet: there the source still has the font it was made with, and that says which it
    /// is (until v4.1.0 the tab's label had the title's letters in a match, beside the body's of the
    /// other tabs). The screen's own <c>Apply</c> then files each copy on first sight and gives it the
    /// language's face, as it does for the game's texts.
    /// </summary>
    private static void AuthoredFonts(SettingsFontOverride fonts, Built made)
    {
        if (fonts == null) return;
        var filed = fonts._isTitle;
        foreach (var (copy, source, guess) in made.Texts)
        {
            if (copy == null) continue;
            bool title = guess;
            try
            {
                if (filed != null && source != null && filed.ContainsKey(source)) title = filed[source];
                else if (source != null && source.font != null && source.font == fonts.bodyFont) title = false;
                else if (source != null && source.font != null && source.font == fonts.titleFont) title = true;
            }
            catch { /* keep the guess */ }
            var font = title ? fonts.titleFont : fonts.bodyFont;
            if (font != null && copy.font != font) copy.font = font;
        }
    }

    /// <summary>A text that cannot draw its words in the face it has takes the game's face for the language.</summary>
    private static void FitFaces(Built made)
    {
        foreach (var (copy, _, _) in made.Texts)
        {
            if (copy == null) continue;
            try { FullyLoadedSwitch.FitFace(copy, copy.font, copy.fontSharedMaterial, copy.text ?? ""); }
            catch { /* the face it has */ }
        }
    }

    // ------------------------------------------------------------------ RESTORE DEFAULTS

    /// <summary>
    /// The game's RESTORE DEFAULTS: the footer control carrying <c>SettingsRestoreDefaults</c>, or a
    /// saved call to its <c>Restore</c>. Expected to be the footer stop.
    /// </summary>
    private static GameObject FindRestore(SettingsMenu menu, out string how)
    {
        var stop = menu.footerStop;
        if (stop != null)
        {
            if (HasType(stop.gameObject, "SettingsRestoreDefaults")) { how = "footerStop carries SettingsRestoreDefaults"; return stop.gameObject; }
            if (CallsRestore(stop.gameObject)) { how = "footerStop's saved call to SettingsRestoreDefaults.Restore"; return stop.gameObject; }
            foreach (var part in stop.GetComponentsInChildren<MonoBehaviour>(true))
                if (part != null && part.GetIl2CppType().Name == "SettingsRestoreDefaults") { how = "SettingsRestoreDefaults under footerStop"; return stop.gameObject; }
        }

        var footer = stop != null ? stop.transform.parent : menu.transform.Find("Footer");
        if (footer != null)
        {
            for (int i = 0; i < footer.childCount; i++)
            {
                var child = footer.GetChild(i).gameObject;
                bool carries = false;
                foreach (var part in child.GetComponentsInChildren<MonoBehaviour>(true))
                    if (part != null && part.GetIl2CppType().Name == "SettingsRestoreDefaults") carries = true;
                if (carries || CallsRestore(child)) { how = $"footer control {child.name}, not footerStop"; return child; }
            }
        }
        how = stop == null ? "no footerStop, and no footer control carries SettingsRestoreDefaults or calls it"
                           : "not on or under footerStop, nor anywhere in its footer, and no saved Restore call";
        return null;
    }

    private static bool CallsRestore(GameObject go)
    {
        foreach (var part in go.GetComponentsInChildren<MonoBehaviour>(true))
            foreach (var (target, method) in SavedCalls(part))
                if (method == "Restore" && target == "SettingsRestoreDefaults") return true;
        return false;
    }

    /// <summary>The saved calls in every event a component holds: the target's type and the method, nothing else.</summary>
    private static List<(string Target, string Method)> SavedCalls(MonoBehaviour part)
    {
        var said = new List<(string, string)>();
        if (part == null) return said;
        try
        {
            var events = Il2CppType.Of<UnityEventBase>();
            for (var type = part.GetIl2CppType(); type != null; type = type.BaseType)
            {
                if (type.Name == "MonoBehaviour" || type.Name == "UIBehaviour") break;
                foreach (var field in type.GetFields(Declared))
                {
                    if (field == null || !events.IsAssignableFrom(field.FieldType)) continue;
                    var value = field.GetValue(part);
                    said.AddRange(CallsIn(value != null ? value.TryCast<UnityEventBase>() : null));
                }
            }
        }
        catch { /* nothing to say */ }
        return said;
    }

    private static List<(string Target, string Method)> CallsIn(UnityEventBase saved)
    {
        var said = new List<(string, string)>();
        var group = saved != null ? saved.m_PersistentCalls : null;
        var calls = group != null ? group.m_Calls : null;
        if (calls == null) return said;
        foreach (var call in calls)
        {
            if (call == null) continue;
            var target = call.m_Target;
            said.Add((target != null ? target.GetIl2CppType().Name : "none", call.m_MethodName ?? "?"));
        }
        return said;
    }

    private static void HideFooter(Built made)
    {
        if (made.Footer == null || !made.Footer.activeSelf) return;
        made.Footer.SetActive(false);
        made.FooterHidden = true;
    }

    private static void ShowFooter(Built made)
    {
        if (!made.FooterHidden) return;
        made.FooterHidden = false;
        if (made.Footer != null) made.Footer.SetActive(true);
    }

    /// <summary>The game says a tab opened: RESTORE DEFAULTS goes on ours and comes back on any other.</summary>
    private static void TabChanged(Built made, int index)
    {
        try
        {
            made.Heard++;
            if (index == made.Index) { HideFooter(made); MakeRoom(made); }
            else { ShowFooter(made); Disarm(made); }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] tab change: {e.GetType().Name}: {e.Message}"); }
    }

    // ------------------------------------------------------------------ after the game's Awake

    /// <summary>The game wired our tab: one stop list per tab, and ours not empty.</summary>
    private static void Verify(SettingsMenu menu)
    {
        try
        {
            var made = Find(menu);
            if (made == null) return;
            var stops = menu._stops;
            int count = menu.tabs.Count;
            int length = stops != null ? stops.Length : -1;
            int ours = stops != null && made.Index >= 0 && made.Index < length && stops[made.Index] != null ? stops[made.Index].Count : 0;
            bool ok = length == count && ours > 0;
            Plugin.Log.LogInfo($"[settings] verify: _stops {length} for {count} tabs, ours (index {made.Index}) has {ours} stop(s): {(ok ? "wired" : "NOT wired")}");
            if (!ok) Failed(menu, $"the game did not wire the tab (_stops {length} for {count} tabs, ours {ours})");
        }
        catch (Exception e) { Failed(menu, $"the check after Awake threw {e.GetType().Name}"); }
    }

    /// <summary>A failure after the build: that screen's tab out, and the feature off for the session.</summary>
    private static void Failed(SettingsMenu menu, string why)
    {
        try
        {
            var made = Find(menu);
            if (made != null) TakeOut(made, why);
            Withdraw(why, why);
            TakeOutAll("the settings tab was switched off");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] after a failure: {e.GetType().Name}: {e.Message}"); }
    }

    private static Built Find(SettingsMenu menu)
    {
        if (menu == null) return null;
        foreach (var made in _live)
            if (made.Menu != null && made.Menu.Pointer == menu.Pointer) return made;
        return null;
    }

    // ------------------------------------------------------------------ taking it out

    /// <summary>
    /// The tab out of one screen: RESTORE DEFAULTS shown first, whatever else happens; the game's
    /// first tab opened if ours was; our listener off; our Tab out of the list; the copies gone.
    /// </summary>
    private static void TakeOut(Built made, string why)
    {
        _live.Remove(made);
        try { ShowFooter(made); }
        finally
        {
            try { Remove(made); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] taking the tab out: {e.GetType().Name}: {e.Message}"); }
            Plugin.Log.LogWarning($"[settings] tab taken out of {made.Whose} settings: {why}");
        }
    }

    private static void Remove(Built made)
    {
        var menu = made.Menu != null ? made.Menu.TryCast<SettingsMenu>() : null;
        if (menu != null)
        {
            if (made.Index >= 0 && menu.CurrentTab == made.Index) menu.OpenTab(0);
            if (made.Listener != null) menu.onTabChanged.RemoveListener(made.Listener);
            var tabs = menu.tabs;
            if (tabs != null && made.Tab != null)
                for (int i = tabs.Count - 1; i >= 0; i--)
                    if (tabs[i] != null && tabs[i].Pointer == made.Tab.Pointer) tabs.RemoveAt(i);
        }
        Gone(made.Toggle);
        Gone(made.Page);
        made.Listener = null;
        made.Tab = null;
    }

    private static void Gone(GameObject go)
    {
        if (go == null) return;
        go.SetActive(false);
        UnityEngine.Object.Destroy(go);
    }

    /// <summary>A build that failed part way: nothing of ours left on the screen.</summary>
    private static void RollBack(SettingsMenu menu, Built made)
    {
        if (made == null) return;
        made.Menu = menu;
        try { ShowFooter(made); }
        finally { Remove(made); }
    }

    private static void TakeOutAll(string why)
    {
        foreach (var made in _live.ToArray()) TakeOut(made, why);
    }

    // ------------------------------------------------------------------ every frame

    /// <summary>
    /// From <see cref="ModTicker"/>. Nothing while no screen has the tab. Screens gone with their scene
    /// are dropped; RESTORE DEFAULTS follows the open tab; the lobby's or a match's screen asks the
    /// guards again each time it opens; four times a second the rows show the file's values and the
    /// help follows the selection, and the page keeps to its room (<see cref="MakeRoom"/>). Three failures
    /// in a row take every tab out.
    /// </summary>
    internal static void Frame()
    {
        if (_live.Count == 0) return;
        try
        {
            float now = Time.unscaledTime;
            Later(now);
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                if (i >= _live.Count) continue;
                var made = _live[i];
                if (made.Menu == null) { _live.RemoveAt(i); continue; }
                Upkeep(made, now);
            }
            _failures = 0;
        }
        catch (Exception e)
        {
            if (++_failures >= MostFailures)
            {
                _failures = 0;
                string why = $"the tab's upkeep failed {MostFailures} times in a row ({e.GetType().Name})";
                Withdraw(why, why);
                TakeOutAll("its upkeep kept failing");
            }
            throw;
        }
    }

    private static void Upkeep(Built made, float now)
    {
        var menu = made.Menu.TryCast<SettingsMenu>();
        if (menu == null) return;

        bool active = menu.isActiveAndEnabled;
        if (active && !made.WasActive && made.Paused)
        {
            string why = GuardSays();
            if (why != null)
            {
                made.WasActive = true;
                TakeOut(made, why);
                return;
            }
        }
        made.WasActive = active;

        bool open = active && menu.CurrentTab == made.Index;
        if (open)
        {
            HideFooter(made);
            if (!made.WasOpen) { made.FocusUntil = now + FocusWait; MakeRoom(made); }
            if (made.FocusUntil >= 0f) Refocus(made, menu, now);
        }
        else
        {
            ShowFooter(made);
            Disarm(made);
            made.FocusUntil = -1f;
        }
        made.WasOpen = open;

        if (now < made.Next) return;
        made.Next = now + Every;
        if (made.Page == null || !made.Page.activeInHierarchy) return;
        if (made.Generation != Words.Generation) Label(made);
        Refresh(made, now);
        MakeRoom(made);
    }

    /// <summary>
    /// A pad's selection as our tab opens. The game's FocusPage runs as a tab opens, but when SETTINGS
    /// came back with ours as the last tab used, the selection stayed on the main menu's hidden button
    /// (seen on build 27511429, where a game tab used last lands on its first row): nothing on the
    /// screen was selected, so the pad moved nothing until LB or RB. For a moment after our tab opens,
    /// while nothing on the screen holds the selection, the game's own FocusPage is asked again; it
    /// picks our first row the way it picks a game tab's. Never once the selection is on the screen,
    /// so a click or the pad there is never overruled.
    /// </summary>
    private static void Refocus(Built made, SettingsMenu menu, float now)
    {
        var events = EventSystem.current;
        if (events == null) return;   // the update window holds the game's input; it is let go when the window goes
        var selected = events.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(menu.transform))
        {
            made.FocusUntil = -1f;
            return;
        }
        if (now > made.FocusUntil)
        {
            made.FocusUntil = -1f;
            Plugin.Log.LogInfo($"[settings] focus: nothing on {made.Whose} settings took the selection within {FocusWait:0.#} s of our tab opening");
            return;
        }
        menu.FocusPage();
        var given = events.currentSelectedGameObject;
        if (given == null || !given.transform.IsChildOf(menu.transform)) return;   // tried again next frame
        made.FocusUntil = -1f;
        Plugin.Log.LogInfo($"[settings] focus: the selection was off the screen as our tab opened on {made.Whose} settings; " +
                           $"the game's FocusPage gave it {Rel(made, given)}");
    }

    /// <summary>
    /// The lobby's or a match's screen waking or opening where the tab must not be: the Arena (an Arena
    /// lobby included), ranked near, or a scene a preview has loaded (the bar walk's bar: a match's
    /// scene with no table and no connection, <see cref="PreviewHub.OwnsScene"/>). A screen waking as
    /// its scene loads names that scene (<paramref name="scene"/>), since the active scene can still be
    /// the main menu then. Yes when unsure.
    /// </summary>
    private static string GuardSays(string scene = null)
    {
        if (_guard != null) return $"treated as {_guard} by the test driver";
        bool arena, near, preview;
        try { arena = ArenaGuard.InArena; } catch { arena = true; }
        if (arena) return "the Arena";
        try { near = RankedGuard.Near; } catch { near = true; }
        if (near) return "ranked is near";
        try { preview = PreviewHub.OwnsScene || (scene != null && PreviewHub.OwnsSceneNamed(scene)); }
        catch { preview = true; }
        return preview ? "a preview's own scene" : null;
    }

    /// <summary>Every word on the tab, again: at the build and after a language change.</summary>
    private static void Label(Built made)
    {
        made.Generation = Words.Generation;
        if (made.TabText != null) made.TabText.text = Plugin.TagName;
        for (int i = 0; i < made.Headers.Count; i++)
        {
            var text = made.Headers[i] != null ? made.Headers[i].GetComponentInChildren<TMP_Text>(true) : null;
            var group = Groups(made)[i];
            if (text != null) text.text = Words.T(SettingsTabRows.GroupWords[group]);
        }
        foreach (var view in made.Views)
        {
            if (view.Label != null) view.Label.text = Words.T(LabelWord(view));
            // An action row's own word where a value would be: it never changes, so only here.
            if (view.Spec.ValueWord != null && view.Value != null) view.Value.text = Words.T(view.Spec.ValueWord);
            view.Shown = "";
            Show(view);
        }
        made.HelpKey = "";
        Help(made, Time.unscaledTime);
        FitFaces(made);
    }

    /// <summary>A row's label now: an action row says when it is armed, done, or could not run.</summary>
    private static string LabelWord(View view)
    {
        if (view.Spec.Kind != SettingsTabRows.Kind.Action) return view.Spec.Label;
        if (Armed(view)) return view.Spec.ArmedWord;
        if (view.DoneUntil > Time.unscaledTime) return view.Spec.DoneWord;
        if (view.Refused) return SettingsTabRows.RestartRefused;
        return view.Spec.Label;
    }

    private static List<int> Groups(Built made)
    {
        var list = new List<int>();
        var group = SettingsTabRows.Group.None;
        foreach (var view in made.Views)
            if (view.Spec.Group != SettingsTabRows.Group.None && view.Spec.Group != group) { group = view.Spec.Group; list.Add((int)group); }
        while (list.Count < made.Headers.Count) list.Add(0);
        return list;
    }

    private static void Refresh(Built made, float now)
    {
        foreach (var view in made.Views)
        {
            if (view.Spec.Visible != null) Reveal(made, view, Visible(view));
            if (view.Spec.Kind == SettingsTabRows.Kind.Action)
            {
                if (view.ArmedUntil > 0f && now >= view.ArmedUntil) { view.ArmedUntil = 0f; SetLabel(view, LabelWord(view)); }
                if (view.DoneUntil > 0f && now >= view.DoneUntil) { view.DoneUntil = 0f; SetLabel(view, LabelWord(view)); }
                continue;
            }
            Show(view);
        }
        Hover(made, now);
        Help(made, now);
    }

    /// <summary>
    /// A row that shows only sometimes, shown or hidden. A hidden row leaves the pad's chain when the
    /// game rebuilds it; one holding the selection hands it to the row above first, so the pad is
    /// never parked on a hidden row. Hidden, Restart Now forgets it was armed or refused.
    /// </summary>
    private static void Reveal(Built made, View view, bool show)
    {
        if (view.Go == null || view.Go.activeSelf == show) return;
        if (!show)
        {
            var selected = Selection();
            if (selected != null && selected.transform.IsChildOf(view.Go.transform))
            {
                int at = made.Views.IndexOf(view);
                for (int i = at - 1; i >= 0; i--)
                {
                    if (made.Views[i].Go == null || !made.Views[i].Go.activeInHierarchy) continue;
                    var events = EventSystem.current;
                    if (events != null) events.SetSelectedGameObject(made.Views[i].Go);
                    break;
                }
            }
            view.ArmedUntil = 0f;
            view.DoneUntil = 0f;
            view.Refused = false;
            SetLabel(view, LabelWord(view));
        }
        view.Go.SetActive(show);
    }

    /// <summary>A row shows its setting's value: the toggle without a sound or a write, the words only when they change, the end arrows greyed.</summary>
    private static void Show(View view)
    {
        var entry = view.Spec.Entry != null ? view.Spec.Entry() : null;
        if (entry == null) return;
        object value = entry.BoxedValue;
        string words = SettingsTabRows.ValueWords(view.Spec, value);

        if (view.Toggle != null)
        {
            // The game's own views: a chevron image beside a Value text. Only the texts are ours.
            bool on = value is bool b && b;
            if (view.Toggle.isOn != on)
            {
                view.Toggle.SetIsOnWithoutNotify(on);
                var row = view.Row.TryCast<SettingsRow>();
                if (row != null) row.RefreshToggleView();
            }
            if (words != view.Shown)
            {
                view.Shown = words;
                if (view.OnText != null) view.OnText.text = Words.T(view.Spec.OnWord);
                if (view.OffText != null) view.OffText.text = Words.T(view.Spec.OffWord);
            }
            return;
        }

        if (view.Value == null) return;
        if (words != view.Shown)
        {
            view.Shown = words;
            view.Value.text = words;
        }
        if (view.Spec.Kind == SettingsTabRows.Kind.Numbers && SettingsTabRows.Number(value, out float f))
        {
            if (view.Left != null) view.Left.interactable = !SettingsTabRows.AtEnd(view.Spec, f, -1);
            if (view.Right != null) view.Right.interactable = !SettingsTabRows.AtEnd(view.Spec, f, +1);
        }
        else if (view.ToggleFromSelector && value is bool on)
        {
            if (view.Left != null) view.Left.interactable = on;
            if (view.Right != null) view.Right.interactable = !on;
        }
    }

    /// <summary>
    /// The help area: the hovered row's help while the pointer moved in the last two seconds, else
    /// the selected row's, else the page's note. A row's help is its own line and then one more, two
    /// lines at most: a save that failed in the last four seconds, else its first extra line (Max
    /// Players' waiting number, an update waiting, the previews' next start).
    /// </summary>
    private static void Help(Built made, float now)
    {
        if (made.Help == null) return;
        var view = now - made.MovedAt < HoverSeconds && made.Hovered != null ? made.Hovered : Selected(made);
        var lines = new List<SettingsTabRows.Line>();
        if (view != null)
        {
            var entry = view.Spec.Entry != null ? view.Spec.Entry() : null;
            lines = SettingsTabRows.HelpLines(view.Spec, entry != null ? entry.BoxedValue : null, view.FailedUntil > now);
        }
        else
        {
            lines.Add(new SettingsTabRows.Line(NoteSaved));
            lines.Add(new SettingsTabRows.Line(made.Paused ? NotePaused : NoteSwitch));
        }
        if (lines.Count > 2) lines.RemoveRange(2, lines.Count - 2);

        var keys = new List<string>();
        var said = new List<string>();
        foreach (var line in lines)
        {
            keys.Add(line.Arg == null ? line.Key : $"{line.Key} [{line.Arg}]");
            said.Add(line.Text);
        }
        string id = string.Join("|", keys);
        if (id == made.HelpKey) return;
        made.HelpKey = id;
        made.HelpKeys = (view != null ? $"the {view.Spec.Key} row's" :
                         made.Where == Place.Lobby ? "the lobby page's note" : made.Paused ? "the match page's note" : "the main menu page's note") +
                        ": '" + string.Join("' + '", keys) + "'";
        made.Help.text = string.Join("\n", said);
        try { FullyLoadedSwitch.FitFace(made.Help, made.Help.font, made.Help.fontSharedMaterial, made.Help.text); }
        catch { }
    }

    /// <summary>
    /// The row under the pointer, read four times a second through the mouse's own raycast, and when
    /// the pointer last moved. A pointer that never moves (a pad, or the test kit) leaves the selection in charge.
    /// </summary>
    private static void Hover(Built made, float now)
    {
        Vector2 at;
        try { at = Input.mousePosition; }
        catch { return; }
        if ((at - made.Pointer).sqrMagnitude < 0.25f) return;
        bool first = made.Pointer.x < 0f;
        made.Pointer = at;
        if (first) return;
        made.MovedAt = now;
        made.Hovered = RowAt(made, at);
    }

    /// <summary>Our row at a point on the screen, through the EventSystem's raycast, or null.</summary>
    private static View RowAt(Built made, Vector2 at)
    {
        var events = EventSystem.current;
        if (events == null) return null;
        var pointer = new PointerEventData(events) { position = at };
        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        events.RaycastAll(pointer, hits);
        var first = hits.Count > 0 ? hits[0].gameObject : null;
        if (first == null) return null;
        foreach (var view in made.Views)
            if (view.Go != null && view.Go.activeInHierarchy && first.transform.IsChildOf(view.Go.transform)) return view;
        return null;
    }

    private static View Selected(Built made)
    {
        var events = EventSystem.current;
        var go = events != null ? events.currentSelectedGameObject : null;
        if (go == null) return null;
        foreach (var view in made.Views)
            if (view.Go != null && go.transform.IsChildOf(view.Go.transform)) return view;
        return null;
    }

    // ------------------------------------------------------------------ the rows' own events

    private static void Toggled(View view, bool on)
    {
        try
        {
            Wrote(view, SettingsTabRows.Write(view.Spec, on, From));
            view.Shown = "";
            Show(view);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] {view.Spec.Key}: {e.GetType().Name}: {e.Message}"); }
    }

    private static void Stepped(View view, int direction)
    {
        try
        {
            var entry = view.Spec.Entry != null ? view.Spec.Entry() : null;
            if (entry == null) return;
            object now = entry.BoxedValue;
            object next = now;
            if (view.ToggleFromSelector) next = direction > 0;
            else if (view.Spec.Kind == SettingsTabRows.Kind.Numbers && SettingsTabRows.Number(now, out float f))
                next = SettingsTabRows.Typed(entry, SettingsTabRows.Step(view.Spec, f, direction));
            else if (view.Spec.Kind == SettingsTabRows.Kind.List) next = SettingsTabRows.NextChoice(view.Spec, now, direction);
            if (!Equals(next, now)) Wrote(view, SettingsTabRows.Write(view.Spec, next, From));
            Show(view);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] {view.Spec.Key}: {e.GetType().Name}: {e.Message}"); }
    }

    /// <summary>A save that failed is said in the help area for four seconds.</summary>
    private static void Wrote(View view, bool saved)
    {
        view.FailedUntil = saved ? 0f : Time.unscaledTime + FailedSeconds;
        foreach (var made in _live) made.HelpKey = "";
    }

    private static bool Armed(View view) => view.ArmedUntil > Time.unscaledTime;

    /// <summary>
    /// An action row pressed: the first press arms it for four seconds, a second press after that
    /// does it. A second press sooner than 0.4 s only arms, as the FULLY LOADED switch does. The
    /// deed is Restart Now's restart, the row's own (<see cref="SettingsTabRows.Row.Act"/>: the Nexus
    /// Mods build's Mod Updates opens the GitHub releases page), or else Reset's reset.
    /// </summary>
    private static void Pressed(Built made, View view)
    {
        try
        {
            float now = Time.unscaledTime;
            var events = EventSystem.current;
            if (events != null) events.SetSelectedGameObject(view.Go);

            if (Armed(view) && now - view.ArmedAt >= ArmFloor)
            {
                view.ArmedUntil = 0f;
                Plugin.Log.LogInfo($"[settings] {view.Spec.Key}: pressed again - done");
                if (view.Spec.Key == "Restart") Restart(view, now);
                else if (view.Spec.Act != null)
                {
                    view.Spec.Act();
                    view.DoneUntil = now + DoneSeconds;
                }
                else
                {
                    Wrote(view, SettingsTabRows.Reset(made.Paused, out _));
                    view.DoneUntil = now + DoneSeconds;
                    foreach (var other in made.Views) other.Shown = "";
                }
                SetLabel(view, LabelWord(view));
                return;
            }
            if (Armed(view)) return;
            view.ArmedAt = now;
            view.ArmedUntil = now + ArmSeconds;
            view.DoneUntil = 0f;
            SetLabel(view, LabelWord(view));
            Plugin.Log.LogInfo($"[settings] {view.Spec.Key}: armed for {ArmSeconds:0} s");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] {view.Spec.Key}: {e.GetType().Name}: {e.Message}"); }
    }

    /// <summary>
    /// Restart Now, pressed twice: the FULLY LOADED switch's own restart, so the next start pins the
    /// new Max Players. Under the test harness a dry run that only logs; refused while an update waits
    /// for the game to close, or when the game cannot be started again, and then it says so.
    /// </summary>
    private static void Restart(View view, float now)
    {
        bool dry = Dev.FromHarness;
        bool ok = FullyLoadedSwitch.Restart(dry: dry, tag: "[settings]");
        view.Refused = !ok;
        view.DoneUntil = !ok ? 0f : dry ? now + DryRestartSeconds : float.MaxValue;
        Plugin.Log.LogInfo($"[settings] Restart: {(ok ? dry ? "dry run done - the row says Restart Now again in 2 s" : "the game restarts" : "refused - Restart the Game to Finish")}");
    }

    private static void Disarm(Built made)
    {
        foreach (var view in made.Views)
        {
            if (view.ArmedUntil <= 0f) continue;
            view.ArmedUntil = 0f;
            SetLabel(view, LabelWord(view));
        }
    }

    private static void SetLabel(View view, string english)
    {
        if (view.Label == null) return;
        view.Label.text = Words.T(english);
        try { FullyLoadedSwitch.FitFace(view.Label, view.Label.font, view.Label.fontSharedMaterial, view.Label.text); }
        catch { }
    }

    // ------------------------------------------------------------------ the test driver

    /// <summary>
    /// "flset ...", for the test driver: the tab through its own controls, as a pad, a keyboard or a
    /// mouse would. Output is keys, values, counts, paths and type names only, never words from the
    /// screen and never a name.
    /// </summary>
    internal static string ForTest(string line, Action openSettings)
    {
        try { return Test(line ?? "", openSettings); }
        catch (Exception e) { return $"failed: {e.GetType().Name}: {e.Message}"; }
    }

    private static string Test(string line, Action openSettings)
    {
        string what = line.Trim(), rest = "";
        int space = what.IndexOf(' ');
        if (space > 0) { rest = what.Substring(space + 1).Trim(); what = what.Substring(0, space); }

        switch (what)
        {
            case "dump": return Dump();
            case "open": return Open(openSettings, rest == "look");
            case "back": return Back();
            case "prefs": return Prefs(rest);
            case "guard": return Guard(rest);
            case "words": return WordsCheck();
            case "seatwords": return SeatWords(rest);
            case "breaknext": return BreakNext();
        }

        var made = Current();
        if (made == null) return $"no settings screen with the tab is open ({Seen()})";
        switch (what)
        {
            case "tab": return TabStep(made, rest);
            case "state": return State(made);
            case "read": return Read(made, rest);
            case "step": return StepRow(made, rest);
            case "submit": return Submit(made, rest);
            case "click": return Click(made, rest);
            case "nav": return Nav(made, rest);
            case "set": return SetRow(made, rest);
            case "help": return HelpTest(made, rest);
            case "fit": return Fit(made);
            case "room": return RoomTest(made);
            case "restart": return PressTwice(made, "Restart");
            case "reset": return PressTwice(made, "Reset");
        }
        return $"no '{what}': dump, open [look], tab next|prev, state, read KEY, step KEY -1|+1, submit KEY, click KEY [left|right], set KEY VALUE, " +
               "help KEY, fit, room, restart, reset, nav up|down, back, prefs mark|check, words, seatwords N, guard arena|ranked|off, breaknext";
    }

    /// <summary>The test driver's later steps, run from the upkeep once their time comes.</summary>
    private static void Later(float now)
    {
        for (int i = _later.Count - 1; i >= 0; i--)
        {
            if (i >= _later.Count || now < _later[i].At) continue;
            var job = _later[i].Do;
            _later.RemoveAt(i);
            try { job(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[settings] test: a later press failed: {e.GetType().Name}"); }
        }
    }

    /// <summary>"set KEY VALUE": the row stepped through its own control (the row's OnMove, as a pad or the arrow keys) toward VALUE.</summary>
    private static string SetRow(Built made, string rest)
    {
        var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var view = parts.Length > 0 ? ViewFor(made, parts[0]) : null;
        if (view == null || parts.Length < 2) return "set KEY VALUE";
        var entry = view.Spec.Entry != null ? view.Spec.Entry() : null;
        if (entry == null) return $"set {view.Spec.Key}: no setting behind this row";
        object want = SettingsTabRows.Parse(view.Spec, entry, parts[1]);
        if (want == null) return $"set {view.Spec.Key}: '{parts[1]}' is not one of this row's values";

        int most = view.Spec.Numbers != null ? view.Spec.Numbers.Length + 1 : view.Spec.Choices != null ? view.Spec.Choices.Length : 1;
        int steps = 0;
        while (steps < most && !Equals(entry.BoxedValue, want))
        {
            int direction = +1;
            if (want is bool on) direction = on ? +1 : -1;
            else if (SettingsTabRows.Number(want, out float n) && SettingsTabRows.Number(entry.BoxedValue, out float now)) direction = n < now ? -1 : +1;
            Move(view, direction);
            steps++;
        }
        bool reached = Equals(entry.BoxedValue, want);
        return $"set {view.Spec.Key} {parts[1]}: {steps} step(s), {(reached ? "reached" : "NOT reached")}; {Describe(made, view)}; on disk '{DiskLine(entry)}'";
    }

    /// <summary>One left or right press on a row, through the row's own OnMove.</summary>
    private static void Move(View view, int direction)
    {
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(view.Go);
        var axis = new AxisEventData(events)
        {
            moveDir = direction < 0 ? MoveDirection.Left : MoveDirection.Right,
            moveVector = new Vector2(direction, 0f),
        };
        view.Row.TryCast<SettingsRow>().OnMove(axis);
    }

    /// <summary>"help KEY": the help area's keys with the row selected, then with the pointer moved onto the row's centre.</summary>
    private static string HelpTest(Built made, string key)
    {
        var view = ViewFor(made, key);
        if (view == null || !view.Go.activeInHierarchy) return $"help {key}: no such row on the screen";
        float now = Time.unscaledTime;
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(view.Go);
        made.MovedAt = -100f;
        made.HelpKey = "";
        Help(made, now);
        string selected = made.HelpKeys;

        var box = view.Go.GetComponent<RectTransform>();
        var canvas = view.Go.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 at = RectTransformUtility.WorldToScreenPoint(cam, box.TransformPoint(box.rect.center));
        if (events != null) events.SetSelectedGameObject(null);
        made.Hovered = RowAt(made, at);
        made.MovedAt = now;
        made.HelpKey = "";
        Help(made, now);
        string hovered = made.HelpKeys;
        if (events != null) events.SetSelectedGameObject(view.Go);
        return $"help {view.Spec.Key}: selected -> {selected}; hovered at {at.x:0},{at.y:0} (row under it: {(made.Hovered != null ? made.Hovered.Spec.Key : "none")}) -> {hovered}";
    }

    /// <summary>
    /// "fit" (test kit only): in the language the game is set to, every help this page can show is
    /// put in the help area the way <see cref="Help"/> puts it, laid out on the spot, and checked
    /// against the area's two lines: each row's own line alone, with a failed save, and with each
    /// extra line it can show (blanks at the widest number), then the page's note. One line per text
    /// cut short, by its English keys; the help area is put back afterwards. Our tab must be open, so
    /// the area has its real size.
    /// </summary>
    private static string Fit(Built made)
    {
        if (!Dev.FromHarness) return "refused: the test kit only";
        var help = made.Help;
        if (help == null) return "fit: this screen has no help area";
        if (!help.gameObject.activeInHierarchy) return "fit: open our tab first (flset open), so the help area has its real size";

        var texts = new List<List<SettingsTabRows.Line>>();
        foreach (var view in made.Views) texts.AddRange(SettingsTabRows.EveryHelp(view.Spec));
        texts.Add(new() { new(NoteSaved), new(made.Paused ? NotePaused : NoteSwitch) });

        string was = help.text;
        var box = help.rectTransform.rect;
        int cut = 0;
        try
        {
            foreach (var lines in texts)
            {
                var keys = new List<string>();
                var said = new List<string>();
                foreach (var line in lines)
                {
                    keys.Add(line.Arg == null ? line.Key : $"{line.Key} [{line.Arg}]");
                    said.Add(line.Text);
                }
                help.text = string.Join("\n", said);
                try { FullyLoadedSwitch.FitFace(help, help.font, help.fontSharedMaterial, help.text); }
                catch { /* the face it has */ }
                help.ForceMeshUpdate(true, true);
                if (!help.isTextTruncated) continue;
                cut++;
                Plugin.Log.LogInfo($"[settings] test: fit: CUT in {Words.Now}: '{string.Join("' + '", keys).Replace("\n", "\\n")}' " +
                                   $"({help.textInfo.lineCount} line(s) laid out, wants {help.preferredHeight:0} of {box.height:0} high)");
            }
        }
        finally
        {
            help.text = was;
            try { FullyLoadedSwitch.FitFace(help, help.font, help.fontSharedMaterial, help.text); }
            catch { /* the face it has */ }
            made.HelpKey = "";   // the next upkeep writes the help again as it should be
        }
        return cut == 0
            ? $"fit: all {texts.Count} help text(s) on {made.Whose} page fit the help area's two lines in {Words.Now} ({box.width:0}x{box.height:0})"
            : $"fit: {cut} of {texts.Count} help text(s) on {made.Whose} page CUT SHORT in {Words.Now} - see the '[settings] test: fit' lines";
    }

    /// <summary>
    /// "room": the page measured as the game has laid it out. The frame lies between the tabs' row and the
    /// footer's line with the air it should have, no line reaches into the next, the help's words end
    /// inside the frame, and the mouse finds every row: a point just inside a row's upper and its lower
    /// edge, at its label, its value and both arrows, hits that row and no other. Ends in OK, or says what is wrong.
    /// </summary>
    private static string RoomTest(Built made)
    {
        if (made.Panel == null) return "room: this page is not one whose height is set";
        if (!made.Page.activeInHierarchy) return "room: open our tab first (flset open)";
        MakeRoom(made);
        Canvas.ForceUpdateCanvases();
        if (made.Help != null) made.Help.ForceMeshUpdate(true, true);

        var wrong = new List<string>();
        float half = made.Panel.parent.GetComponent<RectTransform>().rect.height / 2f;
        Edges(made, half, out float tabs, out float line);
        float top = EdgeOf(made, made.Panel, true), end = EdgeOf(made, made.Panel, false);
        if (tabs - top < SettingsTabRoom.Air - 1f) wrong.Add("the frame is too near the tabs");
        if (end - line < SettingsTabRoom.Air - 1f) wrong.Add("the frame is too near the footer's line");

        float above = top;
        int shown = 0, points = 0, missed = 0;
        for (int i = 0; i < made.Panel.childCount; i++)
        {
            var box = made.Panel.GetChild(i).GetComponent<RectTransform>();
            var element = box != null ? box.GetComponent<LayoutElement>() : null;
            if (box == null || !box.gameObject.activeSelf || (element != null && element.ignoreLayout)) continue;
            float a = EdgeOf(made, box, true), b = EdgeOf(made, box, false);
            if (a > above + 0.6f) wrong.Add($"{box.name} reaches {a - above:0.#} into the one above");
            above = b;
            shown++;
        }
        if (above < end) wrong.Add("the last line ends under the frame");

        var canvas = made.Panel.GetComponentInParent<Canvas>().rootCanvas;
        Camera cam = canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        foreach (var view in made.Views)
        {
            if (!view.Go.activeInHierarchy) continue;
            var box = view.Go.GetComponent<RectTransform>().rect;
            foreach (float x in new[] { 300f, 458f, 620f, 782f })
                foreach (float y in new[] { box.yMax - 1.5f, box.yMin + 1.5f })
                {
                    points++;
                    var hit = RowAt(made, RectTransformUtility.WorldToScreenPoint(cam, view.Go.transform.TransformPoint(new Vector3(box.xMin + x, y, 0f))));
                    if (hit == view) continue;
                    if (missed++ == 0) wrong.Add($"the mouse just inside {view.Spec.Key} at {x:0} finds {(hit != null ? hit.Spec.Key : "no row")}");
                }
        }

        float words = float.NaN;
        if (made.Help != null && made.Help.textInfo.characterCount > 0)
        {
            words = HeightIn(made.Help.transform, made.Help.textBounds.min.y, made.Panel.parent);
            if (words < end + 4f) wrong.Add("the help's words reach the frame's lower line");
            if (made.Help.isTextTruncated) wrong.Add("the help is cut short");
        }

        // The tab's label beside the game's own.
        var menu = made.Menu.TryCast<SettingsMenu>();
        var beside = made.Index > 0 ? menu.tabs[made.Index - 1].toggle.GetComponentInChildren<TMP_Text>(true) : null;
        if (beside != null && made.TabText != null && beside.font != made.TabText.font)
            wrong.Add($"the tab's label is set in {made.TabText.font.name}, the one beside it in {beside.font.name}");
        return $"room: {Screen.width}x{Screen.height}, {canvas.GetComponent<RectTransform>().rect.width:0}x{half * 2f:0} units, {Words.Now}: {shown} line(s), rows {made.Row:0.#} high, " +
               $"drawn at {made.Panel.localScale.y:0.##}; frame {top:0.#} to {end:0.#}, {tabs - top:0.#} under the tabs' row, {end - line:0.#} above the footer's line; " +
               $"help {(made.Help != null ? $"{made.Help.textInfo.lineCount} line(s) of {made.Help.fontSize:0.#}, words end at {words:0.#}" : "none")}; " +
               $"mouse {points - missed} of {points} right: {(wrong.Count == 0 ? "OK" : "WRONG: " + string.Join("; ", wrong))}";
    }

    /// <summary>"restart" and "reset": the action row pressed twice through Submit (A or Enter), half a second apart.</summary>
    private static string PressTwice(Built made, string key)
    {
        var view = ViewFor(made, key);
        if (view == null) return $"{key}: no such row on this screen";
        if (!view.Go.activeInHierarchy) return $"{key}: the row is hidden now ({Describe(made, view)})";
        string first = Submit(made, key);
        _later.Add((Time.unscaledTime + 0.5f, () =>
        {
            string second = Submit(made, key);
            Plugin.Log.LogInfo($"[settings] test: {key}: second press: {second}");
        }));
        return $"{key}: first press: {first}; the second follows in 0.5 s";
    }

    /// <summary>
    /// "words": every English key the tab, its pointers and its pending line use, each checked in the
    /// word table for a tr, ru and zh cell, the same blanks, and no angle brackets. One line per gap.
    /// </summary>
    private static string WordsCheck()
    {
        var keys = new List<string>();
        keys.AddRange(SettingsTabRows.EveryWord);
        keys.AddRange(EveryWord);
        keys.AddRange(Matchmaking.TabWords);
        keys.AddRange(UpdatePrompt.TabWords);
        // The custom maps: the strip, the two settings rows, the refusals and the maps-missing window
        // (MapWords), and the line after a maps download that needs a restart (MapDist), in both builds.
        keys.AddRange(Maps.MapWords.EveryWord);
        keys.AddRange(Maps.MapDist.EveryWord);
#if NEXUS
        keys.AddRange(NexusNote.EveryWord);   // the note at the main menu, beside its Mod Updates row
#endif
        keys.Add(FeatureHealth.SettingsName);
        int gaps = 0;
        var seen = new HashSet<string>();
        foreach (string key in keys)
        {
            if (!seen.Add(key)) continue;
            var cells = Words.Cells(key);
            string problem = null;
            if (cells == null) problem = "no row";
            else
            {
                var want = Blanks(key);
                string[] names = { "tr", "ru", "zh" };
                for (int i = 0; i < 3 && problem == null; i++)
                {
                    if (string.IsNullOrEmpty(cells[i])) problem = $"no {names[i]} cell";
                    else if (cells[i].IndexOf('<') >= 0 || cells[i].IndexOf('>') >= 0) problem = $"{names[i]} has < or >";
                    else if (Blanks(cells[i]) != want) problem = $"{names[i]} blanks {Blanks(cells[i])}, English {want}";
                }
            }
            if (problem == null) continue;
            gaps++;
            Plugin.Log.LogWarning($"[settings] words: gap: '{key.Replace("\n", "\\n")}': {problem}");
        }
        return gaps == 0 ? $"words: all {seen.Count} key(s) have tr, ru and zh, the same blanks, no < or >" : $"words: {gaps} GAP(S) in {seen.Count} key(s)";
    }

    private static string Blanks(string text)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        for (int i = text.IndexOf('{'); i >= 0; i = text.IndexOf('{', i + 1))
        {
            int end = text.IndexOf('}', i);
            if (end > i) found.Add(text.Substring(i, end - i + 1));
        }
        return string.Join("", found);
    }

    /// <summary>"seatwords N": the lobby list's seat refusal for a lobby of N seats, in the game's box over the list. Nothing joins.</summary>
    private static string SeatWords(string rest)
    {
        if (!int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seats) || seats < 1) return "seatwords N";
        string which = Matchmaking.SeatWordsName(seats);
        Matchmaking.Say(Matchmaking.SeatWords(seats, shown: true), 8f);
        return $"seatwords {seats}: shown in the game's box ({which})";
    }

    /// <summary>"breaknext": the next build fails at its last step (test kit only), to prove the roll-back.</summary>
    private static string BreakNext()
    {
        if (!Dev.FromHarness) return "refused: the test kit only";
        _breakNext = true;
        return "breaknext: the next settings screen's build fails at its last step";
    }

    /// <summary>The screen with the tab that is open now, else any with the tab.</summary>
    private static Built Current()
    {
        Built any = null;
        foreach (var made in _live)
        {
            if (made.Menu == null) continue;
            if (made.Menu.isActiveAndEnabled) return made;
            any ??= made;
        }
        return any;
    }

    private static string Seen()
    {
        if (_seen.Count == 0) return "the prefix has seen no settings screen yet";
        var said = new List<string>();
        foreach (var pair in _seen) said.Add(pair.Value);
        return $"the prefix saw {_seen.Count}: {string.Join("; ", said)}";
    }

    private static View ViewFor(Built made, string key)
    {
        foreach (var view in made.Views)
            if (string.Equals(view.Spec.Key, key, StringComparison.OrdinalIgnoreCase)) return view;
        return null;
    }

    /// <summary>How long "open" waits for a screen that comes up through the game's own transition, and how long it lets it settle.</summary>
    private const float OpenWait = 4f, OpenSettle = 1f, OpenPoll = 0.1f;

    /// <summary>
    /// "open": SETTINGS opened if it is not up, then our tab, through its own toggle as a click on it
    /// would. "open look" only opens SETTINGS and reads what the game did there, for the pad's focus
    /// on reopening: the tab it opened, whether our listener heard it, and where the selection is.
    ///
    /// A screen that is up, or comes up at once (a pause menu's SETTINGS, set active on the spot), is
    /// answered at once. The main menu's SETTINGS comes up through the game's own transition (its
    /// switcher starts a canvas animation), so right after the click nothing on it can be read yet:
    /// the answer then follows in the log, read once as the screen comes up and again a second later,
    /// and only then is our tab opened.
    /// </summary>
    private static string Open(Action openSettings, bool look)
    {
        if (!FeatureHealth.On(Feature.Settings)) return "refused: the settings tab is off on this copy";
        var made = Current();
        if (made != null && made.Menu.isActiveAndEnabled)
            return look ? $"open look: already up: {Focus(made, made.Heard)}" : OpenOurs(made, "already up");

        var before = made;
        int heard = made != null ? made.Heard : 0;
        openSettings?.Invoke();
        made = Current();
        if (made == null) return $"refused: no settings screen has the tab ({Seen()})";
        if (made != before) heard = 0;   // built just now, by this opening
        if (made.Menu.isActiveAndEnabled)
            return look ? $"open look: up at once: {Focus(made, heard)}" : $"{Focus(made, heard)}; {OpenOurs(made, "up at once")}";

        AwaitScreen(made, heard, look, Time.unscaledTime + OpenWait, -1f);
        return $"open{(look ? " look" : "")}: the screen comes up through the game's own transition; the answer follows in the log as " +
               $"'[settings] test: open: ...', once as it comes up and again {OpenSettle:0} s later (waits at most {OpenWait:0} s)";
    }

    /// <summary>The main menu's SETTINGS, waited for from the upkeep: read as it comes up, and again once it has settled.</summary>
    private static void AwaitScreen(Built made, int heard, bool look, float until, float upSince)
    {
        _later.Add((Time.unscaledTime + OpenPoll, () =>
        {
            float now = Time.unscaledTime;
            bool up = _live.Contains(made) && made.Menu != null && made.Menu.isActiveAndEnabled;
            if (!up)
            {
                if (now < until) AwaitScreen(made, heard, look, until, -1f);
                else Plugin.Log.LogInfo($"[settings] test: open: the screen was not up within {OpenWait:0} s ({Seen()})");
                return;
            }
            if (upSince < 0f)
            {
                Plugin.Log.LogInfo($"[settings] test: open: as it comes up: {Focus(made, heard)}");
                AwaitScreen(made, heard, look, until, now);
                return;
            }
            if (now - upSince < OpenSettle)
            {
                AwaitScreen(made, heard, look, until, upSince);
                return;
            }
            Plugin.Log.LogInfo($"[settings] test: open: {OpenSettle:0} s later: {Focus(made, heard)}");
            if (!look) Plugin.Log.LogInfo($"[settings] test: open: {OpenOurs(made, "after the transition")}");
        }));
    }

    /// <summary>What the game did on opening: the tab it opened, our listener's count since the command, and the selection.</summary>
    private static string Focus(Built made, int heard)
    {
        var menu = made.Menu.TryCast<SettingsMenu>();
        if (menu == null) return "the screen is gone";
        return $"the game's tab {menu.CurrentTab} (ours {made.Index}), our listener heard {made.Heard - heard} since the command, " +
               $"selected {Rel(made, Selection())}";
    }

    /// <summary>Our tab opened through its own toggle, as a click on it would.</summary>
    private static string OpenOurs(Built made, string how)
    {
        var menu = made.Menu.TryCast<SettingsMenu>();
        var toggle = made.Toggle != null ? made.Toggle.GetComponent<Toggle>() : null;
        if (menu == null || toggle == null) return "refused: the tab's parts are gone";
        int heard = made.Heard;
        toggle.isOn = true;
        return $"open ({how}): CurrentTab {menu.CurrentTab}, ours {made.Index} of {menu.tabs.Count}, our page on screen {made.Page.activeInHierarchy}, " +
               $"RESTORE DEFAULTS {(made.Footer != null && made.Footer.activeSelf ? "shown" : "hidden")}, our listener heard {made.Heard - heard}, " +
               $"selected {Rel(made, Selection())}";
    }

    private static string TabStep(Built made, string rest)
    {
        var menu = made.Menu.TryCast<SettingsMenu>();
        int was = menu.CurrentTab;
        if (rest == "prev") menu.PreviousTab();
        else menu.NextTab();
        return $"tab {(rest == "prev" ? "prev" : "next")}: {was} -> {menu.CurrentTab} (ours {made.Index} of {menu.tabs.Count}), " +
               $"RESTORE DEFAULTS {(made.Footer != null && made.Footer.activeSelf ? "shown" : "hidden")}, selected {Rel(made, Selection())}";
    }

    private static string State(Built made)
    {
        var menu = made.Menu.TryCast<SettingsMenu>();
        bool open = menu.isActiveAndEnabled && menu.CurrentTab == made.Index;
        Plugin.Log.LogInfo($"[settings] state: {made.Whose} settings ({made.Scene}), index {made.Index} of {menu.tabs.Count}, " +
                           $"screen active {menu.isActiveAndEnabled}, CurrentTab {menu.CurrentTab}, ours open {open}, " +
                           $"RESTORE DEFAULTS {(made.Footer != null && made.Footer.activeSelf ? "shown" : "hidden")}, MenuReady {MenuReady}, " +
                           $"Limits.Max {Limits.Max}, Chosen {Limits.Chosen}, Pending {Limits.Pending}, pending line {(PendingLine != null ? "shown" : "none")}, " +
                           $"selected {Rel(made, Selection())}");
        Plugin.Log.LogInfo($"[settings] state: help {HelpKeyOf(made)}");
        foreach (var view in made.Views)
            Plugin.Log.LogInfo($"[settings] state: row {Describe(made, view)}");
        return $"readers: BotManager.Allowed {BotManager.Allowed}, Matchmaking.Active {Matchmaking.Active}, " +
               $"emote wait {SettingsTabRows.Show(Plugin.EmoteCooldownSeconds != null ? Plugin.EmoteCooldownSeconds.Value : 0f)} s, " +
               $"KickCheaters {(Fair.KickCheaters != null ? Fair.KickCheaters.Value.ToString() : "not bound")}";
    }

    private static string HelpKeyOf(Built made)
    {
        made.HelpKey = "";
        Help(made, Time.unscaledTime);
        return made.HelpKeys;
    }

    private static string Describe(Built made, View view)
    {
        var entry = view.Spec.Entry != null ? view.Spec.Entry() : null;
        bool selected = Selected(made) == view;
        string shown = view.Spec.Kind == SettingsTabRows.Kind.Action
            ? (Armed(view) ? "armed" : view.DoneUntil > Time.unscaledTime ? "done" : view.Refused ? "refused" : "idle")
            : view.Shown;
        return $"{view.Spec.Key}: shows '{shown}', entry {(entry != null ? SettingsTabRows.Show(entry.BoxedValue) : "none")}, " +
               $"active {view.Go.activeInHierarchy}, interactable {view.Row.interactable}, selected {selected}, armed {Armed(view)}, " +
               $"face '{(view.Label != null && view.Label.font != null ? view.Label.font.name : "none")}'" +
               (view.Left != null && view.Spec.Kind == SettingsTabRows.Kind.Numbers ? $", arrows {(view.Left.interactable ? "<" : "-")}{(view.Right.interactable ? ">" : "-")}" : "") +
               (view.Spec.ValueWord != null ? $", its own value '{view.Spec.ValueWord}' {(view.Value != null && view.Value.gameObject.activeSelf ? "shown" : "HIDDEN")}" : "");
    }

    private static string Read(Built made, string key)
    {
        var view = ViewFor(made, key);
        var spec = view != null ? view.Spec : SettingsTabRows.Find(key);
        if (spec == null || spec.Entry == null) return $"no setting '{key}' on the tab";
        var entry = spec.Entry();
        if (entry == null) return $"{spec.Key}: not bound";
        return $"read {spec.Key}: shows '{(view != null ? view.Shown : "(no row)")}', in memory {SettingsTabRows.Show(entry.BoxedValue)}, on disk '{DiskLine(entry)}'";
    }

    /// <summary>The setting's own line in the settings file, read from the disk. The file's place is never logged.</summary>
    private static string DiskLine(BepInEx.Configuration.ConfigEntryBase entry)
    {
        try
        {
            string section = "[" + entry.Definition.Section + "]", key = entry.Definition.Key;
            bool inside = false;
            foreach (string raw in File.ReadAllLines(entry.ConfigFile.ConfigFilePath))
            {
                string line = raw.Trim();
                if (line.StartsWith("[", StringComparison.Ordinal)) { inside = line == section; continue; }
                if (inside && line.StartsWith(key + " =", StringComparison.Ordinal)) return line;
            }
            return "(no line)";
        }
        catch (Exception e) { return $"(unreadable: {e.GetType().Name})"; }
    }

    private static string StepRow(Built made, string rest)
    {
        var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var view = parts.Length > 0 ? ViewFor(made, parts[0]) : null;
        if (view == null || parts.Length < 2) return "step KEY -1|+1";
        int direction = parts[1].StartsWith("-", StringComparison.Ordinal) ? -1 : 1;
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(view.Go);
        var axis = new AxisEventData(events)
        {
            moveDir = direction < 0 ? MoveDirection.Left : MoveDirection.Right,
            moveVector = new Vector2(direction, 0f),
        };
        view.Row.TryCast<SettingsRow>().OnMove(axis);
        return $"step {view.Spec.Key} {(direction < 0 ? "-1" : "+1")} (the row's OnMove): {Describe(made, view)}";
    }

    private static string Submit(Built made, string key)
    {
        var view = ViewFor(made, key);
        if (view == null) return $"no row '{key}'";
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(view.Go);
        var data = new BaseEventData(events);
        string how;
        try
        {
            ExecuteEvents.Execute(view.Go, data, ExecuteEvents.submitHandler);
            how = "ExecuteEvents submit";
        }
        catch (Exception e)
        {
            view.Row.TryCast<SettingsRow>().OnSubmit(data);
            how = $"the row's OnSubmit ({e.GetType().Name} from ExecuteEvents)";
        }
        return $"submit {view.Spec.Key} ({how}): {Describe(made, view)}";
    }

    /// <summary>
    /// "click KEY [left|right]": where a real click at the centre of the row's own control would land,
    /// through the mouse's own raycast, then the click itself sent to that control.
    /// </summary>
    private static string Click(Built made, string rest)
    {
        var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var view = parts.Length > 0 ? ViewFor(made, parts[0]) : null;
        if (view == null) return "click KEY [left|right]";
        string side = parts.Length > 1 ? parts[1] : "";
        Selectable target = view.Press != null ? view.Press
            : side == "left" ? view.Left
            : side == "right" ? view.Right
            : view.Toggle != null ? view.Toggle : (Selectable)view.Right;
        if (target == null || !target.gameObject.activeInHierarchy) return $"click {view.Spec.Key} {side}: no such control on the screen";

        var events = EventSystem.current;
        var box = target.GetComponent<RectTransform>();
        var canvas = target.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 at = RectTransformUtility.WorldToScreenPoint(cam, box.TransformPoint(box.rect.center));
        var pointer = new PointerEventData(events) { position = at, button = PointerEventData.InputButton.Left };
        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        events.RaycastAll(pointer, hits);
        var first = hits.Count > 0 ? hits[0].gameObject : null;
        bool ours = first != null && first.transform.IsChildOf(target.transform);
        string landed = ours ? "hit" : $"MISSED, first is {(first != null ? first.name : "nothing")}";

        var toggle = target.TryCast<Toggle>();
        var button = target.TryCast<Button>();
        if (toggle != null) toggle.OnPointerClick(pointer);
        else if (button != null) button.OnPointerClick(pointer);
        return $"click {view.Spec.Key}{(side.Length > 0 ? " " + side : "")} at {at.x:0},{at.y:0} of {Screen.width}x{Screen.height}: {landed}; {Describe(made, view)}";
    }

    private static string Nav(Built made, string rest)
    {
        var events = EventSystem.current;
        var from = events != null ? events.currentSelectedGameObject : null;
        var stop = from != null ? from.GetComponent<Selectable>() : null;
        if (stop == null) return $"nav {rest}: nothing selected";
        var next = rest == "up" ? stop.FindSelectableOnUp() : stop.FindSelectableOnDown();
        if (next == null) return $"nav {rest} from {Rel(made, from)}: nowhere (the chain ends here)";
        events.SetSelectedGameObject(next.gameObject);
        bool footer = made.Footer != null && next.gameObject.Pointer == made.Footer.Pointer;
        return $"nav {rest} from {Rel(made, from)} to {Rel(made, next.gameObject)}{(footer ? " (RESTORE DEFAULTS)" : "")}";
    }

    private static GameObject Selection()
    {
        var events = EventSystem.current;
        return events != null ? events.currentSelectedGameObject : null;
    }

    /// <summary>
    /// What B or Esc does. At the main menu Last UI's own Cancel (its UIInputManager), which goes back
    /// when the screen allows it; under a pause menu (the lobby's or a match's) the screen's own Back,
    /// which B and Esc invoke there.
    /// </summary>
    private static string Back()
    {
        var made = Current();
        SettingsMenu menu = made != null && made.Menu != null ? made.Menu.TryCast<SettingsMenu>() : null;
        if (menu == null || !menu.isActiveAndEnabled)
        {
            menu = null;
            foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingsMenu>()))
            {
                var m = found.TryCast<SettingsMenu>();
                if (m != null && m.isActiveAndEnabled) { menu = m; break; }
            }
        }
        if (menu == null) return "back: no settings screen open";
        if (PauseAbove(menu.transform))
        {
            menu.Back();
            return $"back: {Of(menu.gameObject.scene.name == LobbyScene ? Place.Lobby : Place.Match)} settings, SettingsMenu.Back() (what B or Esc invokes there)";
        }
        var input = UnityEngine.Object.FindObjectOfType<UIInputManager>();
        if (input == null) return "back: the main menu has no UIInputManager";
        input.ifCancelPressed();
        return "back: the main menu's settings, Last UI's Cancel (what Esc or B does there)";
    }

    /// <summary>The game's own saved settings, every key the dump names, read as an int, a float and a string.</summary>
    private static readonly string[] PrefKeys =
    {
        "MainVolume", "MusicVolume", "DialogeVolume", "MouseSensivity", "resolutionIndex", "qualityIndex", "qualityPresetIndex",
        "antiAliasingIndex", "antiAliasingQualityIndex", "textureIndex", "fogIndex", "filmGrainIndex", "paniniProjectionIndex",
        "vignetteIndex", "bloomIndex", "refreshRateIndex", "fullScreenIndex", "brightnessIndex", "shadowQualityIndex", "fpsIndex",
        "launguage", "Dlss", "InputMode", "SfxVolume", "VoiceChatVolume", "HearingEffectsScale", "HearingRinging",
        "VoiceChat", "PushToTalk", "Emotes", "VoiceMicrophone",
    };

    /// <summary>"prefs mark" remembers a hash of each key; "prefs check" says changed or unchanged per key. Never a value.</summary>
    private static string Prefs(string rest)
    {
        var now = new Dictionary<string, string>();
        using (var sha = SHA256.Create())
        {
            foreach (string key in PrefKeys)
            {
                string raw = $"{PlayerPrefs.HasKey(key)}|{PlayerPrefs.GetInt(key, int.MinValue)}|" +
                             $"{PlayerPrefs.GetFloat(key, float.MinValue).ToString("R", CultureInfo.InvariantCulture)}|{PlayerPrefs.GetString(key, "\u0001")}";
                now[key] = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(raw)));
            }
        }
        if (rest == "mark")
        {
            _prefs = now;
            return $"prefs: {now.Count} key(s) marked";
        }
        if (_prefs == null) return "prefs: nothing marked yet ('flset prefs mark' first)";
        var changed = new List<string>();
        var each = new List<string>();
        foreach (var pair in now)
        {
            bool same = _prefs.TryGetValue(pair.Key, out var was) && was == pair.Value;
            if (!same) changed.Add(pair.Key);
            each.Add($"{pair.Key} {(same ? "unchanged" : "changed")}");
        }
        Plugin.Log.LogInfo($"[settings] prefs: {string.Join(", ", each.GetRange(0, each.Count / 2))}");
        Plugin.Log.LogInfo($"[settings] prefs: {string.Join(", ", each.GetRange(each.Count / 2, each.Count - each.Count / 2))}");
        return changed.Count == 0 ? $"prefs check: all {now.Count} unchanged" : $"prefs check: {changed.Count} of {now.Count} CHANGED: {string.Join(", ", changed)}";
    }

    private static string Guard(string rest)
    {
        if (!Dev.FromHarness) return "refused: the test kit only";
        _guard = rest == "arena" ? "the Arena" : rest == "ranked" ? "ranked" : null;
        return _guard == null ? "guard off" : $"guard: the next screens and activations are treated as {_guard}";
    }

    private static string Rel(Built made, GameObject go)
    {
        if (go == null) return "nothing";
        var root = made != null && made.Menu != null ? made.Menu.transform : null;
        return PathOf(go.transform, root);
    }

    private static string PathOf(Transform t, Transform root)
    {
        if (t == null) return "none";
        var parts = new List<string>();
        for (var at = t; at != null; at = at.parent)
        {
            if (root != null && at.Pointer == root.Pointer) { parts.Add("~"); break; }
            parts.Add(at.name);
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    // ------------------------------------------------------------------ the dump

    /// <summary>Every settings screen in the scene, as it is: what the probe settles from. One short line per part.</summary>
    private static string Dump()
    {
        int k = 0;
        foreach (var found in Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingsMenu>()))
        {
            var menu = found.TryCast<SettingsMenu>();
            if (menu == null || !menu.gameObject.scene.IsValid()) continue;
            try { DumpMenu(menu, k); }
            catch (Exception e) { D($"menu {k}: the dump failed: {e.GetType().Name}: {e.Message}"); }
            k++;
        }
        return $"dump: {k} settings screen(s) in the scene - see the [settings] dump lines; {Seen()}";
    }

    private static void D(string line) => Plugin.Log.LogInfo("[settings] dump: " + line);

    private static void DumpMenu(SettingsMenu menu, int k)
    {
        var root = menu.transform;
        string R(Component c) => c == null ? "none" : PathOf(c.transform, root);
        string G(GameObject g) => g == null ? "none" : PathOf(g.transform, root);

        _seen.TryGetValue(menu.GetInstanceID(), out var seen);
        D($"menu {k}: scene {menu.gameObject.scene.name}, {PathOf(root, null)}, active {menu.gameObject.activeInHierarchy}, " +
          $"pause menu above {PauseAbove(root)}, seen by the prefix: {(seen != null ? "yes, " + seen : "no")}");

        var tabs = menu.tabs;
        var stops = menu._stops;
        int n = tabs != null ? tabs.Count : 0;
        D($"menu {k}: tabs {n}, startTab {menu.startTab}, resetTabOnEnable {menu.resetTabOnEnable}, handleInput {menu.handleInput}, " +
          $"handleBack {menu.handleBack}, CurrentTab {menu.CurrentTab}, _stops {(stops != null ? stops.Length : -1)}");

        for (int i = 0; i < n; i++)
        {
            var tab = tabs[i];
            if (tab == null) { D($"tab {i}: null"); continue; }
            D($"tab {i} '{tab.name}': toggle {R(tab.toggle)}, group {R(tab.toggle != null ? tab.toggle.group : null)}, showApply {tab.showApply}, " +
              $"stops {(stops != null && i < stops.Length && stops[i] != null ? stops[i].Count : -1)}");
            D($"tab {i} page {G(tab.page)}, first {R(tab.firstSelected)}");
        }

        // The tab bar.
        if (n > 0 && tabs[0] != null && tabs[0].toggle != null)
        {
            var bar = tabs[0].toggle.transform.parent.GetComponent<RectTransform>();
            var layout = bar.GetComponent<LayoutGroup>();
            var line = layout != null ? layout.TryCast<HorizontalOrVerticalLayoutGroup>() : null;
            float sum = 0f;
            D($"bar {R(bar)}: {bar.rect.width:0}x{bar.rect.height:0}, layout {(layout != null ? layout.GetIl2CppType().Name : "none")}" +
              (line != null ? $", spacing {line.spacing:0.#}, control width {line.childControlWidth}, expand width {line.childForceExpandWidth}" : "") +
              $", fitter {bar.GetComponent<ContentSizeFitter>() != null}, children {bar.childCount}, bar comps [{Comps(bar.gameObject)}]");
            for (int i = 0; i < bar.childCount; i++)
            {
                var child = bar.GetChild(i).GetComponent<RectTransform>();
                if (child == null) continue;
                var label = child.GetComponentInChildren<TMP_Text>(true);
                var element = child.GetComponent<LayoutElement>();
                if (child.gameObject.activeSelf) sum += child.rect.width;
                D($"bar child {i} {child.name}: {child.rect.width:0}x{child.rect.height:0} active {child.gameObject.activeSelf}" +
                  (label != null ? $", label preferred {label.preferredWidth:0}, font {label.fontSize:0} auto {label.enableAutoSizing} wrap {label.enableWordWrapping}" : "") +
                  (element != null ? $", element pref {element.preferredWidth:0} min {element.minWidth:0} flex {element.flexibleWidth:0}" : "") +
                  $" [{Comps(child.gameObject)}]");
            }
            D($"bar: active children's widths sum {sum:0}{(line != null ? $" + spacing {line.spacing * Math.Max(0, bar.childCount - 1):0}" : "")} of {bar.rect.width:0}");
        }

        // The pages, their rows and what a clean copy of each row keeps.
        bool[] detailed = new bool[4];
        for (int i = 0; i < n; i++)
        {
            var page = tabs[i] != null ? tabs[i].page : null;
            if (page == null) continue;
            var rows = page.GetComponentsInChildren<SettingsRow>(true);
            var scroll = page.GetComponentInChildren<ScrollRect>(true);
            Transform container = rows.Length > 0 ? rows[0].transform.parent : null;
            foreach (var row in rows)
                while (container != null && !row.transform.IsChildOf(container)) container = container.parent;
            var layout = container != null ? container.GetComponent<LayoutGroup>() : null;
            int outside = 0;
            var outsideNames = new List<string>();
            foreach (var text in page.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text == null || InRow(text.transform)) continue;
                outside++;
                if (outsideNames.Count < 6) outsideNames.Add(PathOf(text.transform, page.transform));
            }
            D($"page {i}: rows {rows.Length}, page comps [{Comps(page)}], scroll {R(scroll)}, viewport {R(scroll != null ? scroll.viewport : null)}, " +
              $"content {R(scroll != null ? scroll.content : null)}");
            D($"page {i}: container {R(container)}, layout {(layout != null ? layout.GetIl2CppType().Name : "none")}, " +
              $"UIScrollToSelection {HasType(scroll != null ? scroll.gameObject : page, "UIScrollToSelection")}, " +
              $"texts outside rows {outside} [{string.Join(", ", outsideNames)}], page trial {UiClone.Trial(page, KeepPage)}");

            if (container != null)
            {
                var kids = new List<string>();
                for (int c = 0; c < container.childCount; c++)
                {
                    var kid = container.GetChild(c);
                    string what = HasType(kid.gameObject, "SettingsRow") ? "row" : HoldsContent(kid) ? "content" : "deco";
                    var element = kid.GetComponent<LayoutElement>();
                    kids.Add($"{kid.name}({what}{(element != null && element.ignoreLayout ? ",free" : "")}{(kid.gameObject.activeSelf ? "" : ",off")})");
                }
                var vertical = layout != null ? layout.TryCast<VerticalLayoutGroup>() : null;
                D($"page {i} container: {(vertical != null ? $"align {vertical.childAlignment}, spacing {vertical.spacing:0.#}, pad {vertical.padding.top}/{vertical.padding.bottom}, control h {vertical.childControlHeight}, " : "")}" +
                  $"children {string.Join(" ", kids)}");
            }

            for (int j = 0; j < rows.Length; j++)
            {
                var row = rows[j];
                if (row == null) continue;
                int kind = (int)row.kind;
                D($"row {i}.{j} {row.kind} {row.name}: nav {row.navigation.mode}, active {row.gameObject.activeSelf}, interactable {row.interactable}, " +
                  $"after a clean {UiClone.Trial(row.gameObject, KeepRow)}, children {row.transform.childCount}");
                if (row.kind == SettingsRow.Kind.Toggle)
                    D($"row {i}.{j} views: onView {(row.onView != null ? "text " + (TextIn(row.onView) != null) : "none")}, " +
                      $"offView {(row.offView != null ? "text " + (TextIn(row.offView) != null) : "none")}, toggle nav {(row.toggle != null ? row.toggle.navigation.mode.ToString() : "none")}");
                if (row.kind == SettingsRow.Kind.Selector)
                    D($"row {i}.{j} arrows: left {(row.left != null ? row.left.navigation.mode.ToString() : "none")}, " +
                      $"right {(row.right != null ? row.right.navigation.mode.ToString() : "none")}, HorizontalSelector {HasSelector(row)}");
                if (kind >= 0 && kind < detailed.Length && !detailed[kind])
                {
                    detailed[kind] = true;
                    foreach (var part in row.GetComponentsInChildren<Transform>(true))
                        D($"row {i}.{j} part {PathOf(part, row.transform)}: [{Comps(part.gameObject)}]");
                }
            }
        }

        // The footer.
        var stop = menu.footerStop;
        var restore = FindRestore(menu, out string how);
        D($"footer: footerStop {R(stop)} [{(stop != null ? Comps(stop.gameObject) : "")}], RESTORE DEFAULTS {(restore != null ? G(restore) : "NOT identified")}: {how}");
        if (stop != null && stop.transform.parent != null)
        {
            var footer = stop.transform.parent;
            for (int i = 0; i < footer.childCount; i++)
            {
                var child = footer.GetChild(i);
                D($"footer child {i} {child.name}: active {child.gameObject.activeSelf}, nav {(child.GetComponent<Selectable>() != null ? child.GetComponent<Selectable>().navigation.mode.ToString() : "-")} [{Comps(child.gameObject)}]");
            }
        }
        var apply = menu.applyButton;
        D($"apply: {G(apply)} active {(apply != null && apply.activeSelf)}, prompt {G(menu.applyPrompt)}");

        // The listeners the game saved on its tab event, and the screen's fonts.
        var calls = CallsIn(menu.onTabChanged);
        var named = new List<string>();
        foreach (var (target, method) in calls) named.Add($"{target}.{method}");
        D($"onTabChanged: {calls.Count} saved call(s){(named.Count > 0 ? ": " + string.Join(", ", named) : "")}");
        var onBack = CallsIn(menu.onBack);
        var back = new List<string>();
        foreach (var (target, method) in onBack) back.Add($"{target}.{method}");
        D($"onBack: {onBack.Count} saved call(s){(back.Count > 0 ? ": " + string.Join(", ", back) : "")}");

        var fonts = FindFontOverride(menu);
        if (fonts == null) D("font override: none");
        else
            D($"font override {PathOf(fonts.transform, root)}: body '{(fonts.bodyFont != null ? fonts.bodyFont.name : "none")}', " +
              $"title '{(fonts.titleFont != null ? fonts.titleFont.name : "none")}', languages {(fonts.overrides != null ? fonts.overrides.Count : 0)}, " +
              $"texts filed {(fonts._isTitle != null ? fonts._isTitle.Count : 0)}");

        // Ours.
        var made = Find(menu);
        if (made != null)
            D($"our tab: in at index {made.Index} of {n}, {made.Views.Count} row(s), {made.Headers.Count} header(s), from {made.Sources}; " +
              $"footer {made.FooterHow}, hidden by us {made.FooterHidden}, listener heard {made.Heard}");
        else D($"our tab: not on this screen: {seen ?? "the prefix never saw it"}");
    }

    private static bool HasSelector(SettingsRow row)
    {
        foreach (var part in row.GetComponentsInChildren<MonoBehaviour>(true))
            if (part != null && part.GetIl2CppType().Name == "HorizontalSelector") return true;
        return false;
    }

    /// <summary>A part's components by their type names.</summary>
    private static string Comps(GameObject go)
    {
        if (go == null) return "";
        var names = new List<string>();
        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null) continue;
            string name = c.GetIl2CppType().Name;
            if (name == "RectTransform" || name == "CanvasRenderer") continue;
            names.Add(name);
        }
        return string.Join(",", names);
    }
}
