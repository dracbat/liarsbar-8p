using System;
using HarmonyLib;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// A PROTOTYPE, off unless <c>[Liars Roulette] Preview</c> is on: Liar's Roulette played alone
/// against the game's own bots, from a LIAR'S ROULETTE (PREVIEW) button on the main menu.
///
/// Nothing of Liar's Roulette is rebuilt. The game has a solo of its own, the Arena's start against
/// bots, which its own Roulette screen reaches through the developers' servers. This reaches it
/// from the main menu instead, on the menu's own network manager, which talks to nobody but Steam:
/// the game's mode set to the Arena, its solo switch on, its own Arena scene settings (one
/// connection, the Arena scene, the menu again after), and a host started on this PC with nobody
/// else in it. The Arena then fills its seats with its own bots and plays its own rounds. None of
/// the mod's features play in the match (<see cref="ArenaGuard"/>); in a solo it only moves the
/// characters with the game's own animations (<see cref="RouletteLife"/>, <see cref="RouletteCrowd"/>)
/// and puts the board's count right (<see cref="RouletteBoard"/>).
///
/// <b>Never the developers' Roulette.</b> Their Roulette screen, its queue, Unity's online
/// services and the developers' door are never touched or loaded. While a solo runs, a watchdog
/// looks once a second for any of them, and for ranked switched on: one seen, the host stops and
/// the menu comes back.
///
/// <b>Everything goes back.</b> The network manager's mode, scenes and connection limit are kept as
/// they were and put back once the menu is back, however the solo ended: the match over, the
/// player leaving, the watchdog, or a start that failed. The game's own solo goes back to the menu
/// when its match is over, and so does this one, instead of the game's way to a lobby.
///
/// It runs only where <see cref="ArenaGuard.Available"/> holds: a game version it has been checked
/// on, no Easy Anti-Cheat, and the official Liar's Roulette still shut. The day the developers open
/// theirs, the button points there instead: it reads PLAY LIAR'S ROULETTE, and a click offers to
/// turn FULLY LOADED off to play it, as the official button does (<see cref="RouletteOffer"/>).
/// </summary>
internal static class RouletteSolo
{
    // Every word a player sees from this class. Liar's Roulette keeps its English name.
    private const string Label = "LIAR'S ROULETTE (PREVIEW)";
    private const string Loading = "LOADING...";
    private const string NotNow = "NOT RIGHT NOW";
    private const string PlayOfficial = "PLAY LIAR'S ROULETTE";

    private const string MenuScene = "SteamTest";
    private const string LobbyScene = "SteamLobby";
    private const string LikeName = "btn_sins";     // a plain button, as the switch is copied from
    private const string LastName = "btn_leave";
    internal const string Name = "LB8P_RoulettePreview";

    /// <summary>How often the menu asks whether the preview may run, and the watchdog looks.</summary>
    private const float Every = 1f;

    private const float NotNowSeconds = 3f;

    /// <summary>For the menu to come back once the host has stopped, before the mod loads it itself.</summary>
    private const float MenuWait = 20f;

    /// <summary>For the Arena to load and seat its bots: a large scene, and a slow disk.</summary>
    private const float ArenaWait = 180f;

    private static GameObject _button;
    private static TMP_Text _text;
    private static TMP_FontAsset _face;
    private static Material _faceMat;
    private static IntPtr _on, _refusedOn;
    private static bool _missing, _unplaced;

    private static float _nextLook, _notNowUntil = -1f;
    private static bool _available;
    private static ArenaGuard.Official _official = ArenaGuard.Official.Unknown;

    // The session: what the network manager had, and how the solo is going.
    private static bool _saved, _seenUp;
    // The mode as a number: a field of the game's own type would tie the loading of this class, and
    // of the mod's ticker that calls it, to that type.
    private static int _mode;
    private static string _online, _offline;
    private static int _max;
    private static float _nextWatch, _downSince = -1f, _startedAt;

    /// <summary>Developer test switch: the preview on in this copy alone, without the setting.</summary>
    internal static bool PreviewForTest { get; set; }

    /// <summary>Set from <c>Plugin.Load</c>: the solo's end goes back to the menu (<see cref="MatchEnd"/>). Without it the preview stays off.</summary>
    internal static bool EndOn { get; set; }

    /// <summary>The setting, or the test switch in a developer copy.</summary>
    internal static bool On =>
        (Plugin.RoulettePreview != null && Plugin.RoulettePreview.Value) || (PreviewForTest && Dev.Enabled);

    /// <summary>From <see cref="ModTicker"/>, in the Arena as well as everywhere else.</summary>
    internal static void Tick()
    {
        if (ArenaGuard.Session == ArenaGuard.Kind.Solo) Keep();
        MenuTick();
    }

    // ------------------------------------------------------------------ the button

    private static void MenuTick()
    {
        var menu = FullyLoadedSwitch.Menu();
        if (menu == null) return;   // the button goes with the menu

        float now = Time.unscaledTime;
        if (now >= _nextLook)
        {
            _nextLook = now + Every;
            _available = On && ArenaGuard.Available(out _);
            _official = On ? ArenaGuard.OfficialState() : ArenaGuard.Official.Unknown;
        }

        // The offer to turn the mod off stands where this goes (RouletteOffer): it has the place then.
        bool want = On && (_available || _official == ArenaGuard.Official.Open) && !FullyLoadedSwitch.Offering;
        if (!want)
        {
            if (_button != null && _button.activeSelf) _button.SetActive(false);
            return;
        }

        if (_button == null || _on != menu.Pointer)
        {
            if (_refusedOn == menu.Pointer) return;   // this menu's copy did not take: not again every tick
            Build(menu);
            if (_button == null) return;
        }

        Place(menu);
        Show();
    }

    /// <summary>A clean copy of one of the menu's own buttons, as the FULLY LOADED switch is made.</summary>
    private static void Build(Transform menu)
    {
        _button = null;
        _text = null;

        var like = menu.Find(LikeName);
        if (like == null)
        {
            if (!_missing) Plugin.Log.LogWarning($"[roulette] no {LikeName} on the main menu to copy - the preview's button is not shown");
            _missing = true;
            return;
        }

        var copy = UiClone.Make(like.gameObject, menu, Name, Click, "UISlide");
        if (copy == null) { _refusedOn = menu.Pointer; return; }

        var text = copy.GetComponent<TMP_Text>() ?? copy.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            UnityEngine.Object.Destroy(copy);
            _refusedOn = menu.Pointer;
            Plugin.Log.LogWarning($"[roulette] the copy of {LikeName} has no text - the preview's button is not shown");
            return;
        }

        // The game's own font and size; only made smaller when a language's words would not fit.
        text.richText = false;
        text.enableWordWrapping = false;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.5f;
        text.enableAutoSizing = true;

        _button = copy;
        _text = text;
        _face = text.font;
        _faceMat = text.fontSharedMaterial;
        _on = menu.Pointer;
        Plugin.Log.LogInfo("[roulette] the preview's button is on the main menu");
    }

    /// <summary>
    /// One of the menu's own gaps under the FULLY LOADED switch, or two under the game's last button
    /// where the switch is not up. Each tick, so it follows them.
    /// </summary>
    private static void Place(Transform menu)
    {
        var last = menu.Find(LastName)?.GetComponent<RectTransform>();
        var above = menu.Find(LikeName)?.GetComponent<RectTransform>();
        var under = menu.Find(FullyLoadedSwitch.Name)?.GetComponent<RectTransform>();
        var mine = _button.GetComponent<RectTransform>();
        if (last == null || mine == null)
        {
            // Nowhere to go: hidden, rather than left on top of the button it was copied from.
            if (_button.activeSelf) _button.SetActive(false);
            if (!_unplaced) Plugin.Log.LogWarning($"[roulette] no {LastName} on the main menu to go under - the preview's button is hidden");
            _unplaced = true;
            return;
        }

        float gap = above != null ? above.anchoredPosition.y - last.anchoredPosition.y : 70f;
        if (gap < 20f || gap > 200f) gap = 70f;
        var from = under != null && under.gameObject.activeSelf
            ? under.anchoredPosition
            : new Vector2(last.anchoredPosition.x, last.anchoredPosition.y - gap);
        var at = new Vector2(from.x, from.y - gap);
        if (mine.anchoredPosition != at) mine.anchoredPosition = at;
        if (!_button.activeSelf) _button.SetActive(true);
    }

    private static string Words()
    {
        if (ArenaGuard.Session != ArenaGuard.Kind.None) return LiarsBar8P.Words.T(Loading);
        if (Time.unscaledTime < _notNowUntil) return LiarsBar8P.Words.T(NotNow);
        if (_official == ArenaGuard.Official.Open) return LiarsBar8P.Words.T(PlayOfficial);
        return LiarsBar8P.Words.T(Label);
    }

    private static void Show()
    {
        if (_text == null) return;
        string words = Words();
        if (_text.text == words) return;
        FullyLoadedSwitch.FitFace(_text, _face, _faceMat, words);
        _text.text = words;
    }

    private static void Click()
    {
        try
        {
            if (ArenaGuard.Session != ArenaGuard.Kind.None) return;

            // The developers' Liar's Roulette is open: the way there is the switch's, turning the mod off.
            if (_official == ArenaGuard.Official.Open)
            {
                Plugin.Log.LogInfo("[roulette] the button points to the official Liar's Roulette: the switch offers to turn the mod off");
                if (!RouletteOffer.Offer()) Plugin.Log.LogInfo("[roulette] the switch could not offer it - the official button is on ENTER THE BAR's page");
                return;
            }

            string no = Refuse(out var nm);
            if (no != null)
            {
                Plugin.Log.LogInfo($"[roulette] the preview did not start: {no}");
                _notNowUntil = Time.unscaledTime + NotNowSeconds;
                Show();
                return;
            }
            Begin(nm);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[roulette] the click failed: {e.Message}"); }
    }

    // ------------------------------------------------------------------ the solo

    /// <summary>Why the solo may not start now, or null. Each part is one the brief names, in its order.</summary>
    private static string Refuse(out CustomNetworkManager nm)
    {
        nm = null;
        if (!On) return "the preview is off";
        if (!ArenaGuard.Available(out string why)) return why;
        if (SceneManager.GetActiveScene().name != MenuScene) return "not on the main menu";
        if (Loopback.Requested) return "the loopback test harness has its own network";

        nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
        if (nm == null) return "the network manager is not the game's own";
        if (nm.Matchmaking) return "the network manager is set for ranked";

        string transport = nm.transport != null ? nm.transport.GetIl2CppType().Name : null;
        if (transport == null) return "the network manager has no transport";
        if (transport.IndexOf("Telepathy", StringComparison.OrdinalIgnoreCase) >= 0) return $"the network manager's transport is {transport}, which opens a port";

        if (NetworkClient.active || NetworkServer.active) return "a connection is already running";
        if (!Matchmaking.SteamUp) return "Steam is not running";
        if (RankedGuard.Near) return "ranked is near";
        if (UnityEngine.Object.FindObjectOfType<MatchmakerTicketer>() != null) return "the ranked queue is on the screen";
        return null;
    }

    private static void Begin(CustomNetworkManager nm)
    {
        _mode = (int)nm.Mode;
        _online = nm.onlineScene;
        _offline = nm.offlineScene;
        _max = nm.maxConnections;
        _saved = true;
        _seenUp = false;
        _downSince = -1f;
        _nextWatch = 0f;
        _startedAt = Time.unscaledTime;
        Plugin.Log.LogInfo($"[roulette] solo against the game's bots: kept Mode {nm.Mode}, online '{_online}', offline '{_offline}', " +
                           $"maxConnections {_max}; transport {nm.transport.GetIl2CppType().Name}");
        try
        {
            // First, so every part of the mod stands aside from here on (ArenaGuard).
            ArenaGuard.Session = ArenaGuard.Kind.Solo;
            nm.Mode = CustomNetworkManager.GameMode.Arena;
            nm.SoloArena = true;
            nm.HiddenArenaLobby = false;
            nm.ApplyArenaNetworkSceneSettings();
            Plugin.Log.LogInfo($"[roulette] the game's own Arena settings: online '{nm.onlineScene}', offline '{nm.offlineScene}', " +
                               $"maxConnections {nm.maxConnections} - starting the host on this PC alone");
            nm.StartHost();
            Show();
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[roulette] the solo could not start: {e.GetType().Name}: {e.Message}");
            Stop();
            Restore("it could not start");
        }
    }

    /// <summary>While a solo runs: the watchdog, and once the host has stopped, everything put back.</summary>
    private static void Keep()
    {
        float now = Time.unscaledTime;
        if (NetworkServer.active || NetworkClient.active)
        {
            _seenUp = true;
            _downSince = -1f;
            if (now < _nextWatch) return;
            _nextWatch = now + Every;

            string danger = Danger();
            if (danger == null && now - _startedAt > ArenaWait && !ArenaUp()) danger = $"the Arena did not start in {ArenaWait:0} s";
            if (danger == null) return;
            Plugin.Log.LogWarning($"[roulette] watchdog: {danger} - the solo stops and the menu comes back");
            Stop();
            return;
        }

        // The host has stopped, or never started. Its way out is the menu (the Arena's own settings).
        if (SceneManager.GetActiveScene().name == MenuScene)
        {
            Restore(_seenUp ? "the menu is back" : "the host did not start");
            return;
        }

        if (_downSince < 0f) _downSince = now;
        if (now - _downSince < MenuWait) return;

        Plugin.Log.LogWarning($"[roulette] the menu did not come back by itself in {MenuWait:0} s - loading it");
        Restore("the menu did not come back by itself");
        SceneManager.LoadScene(MenuScene);
    }

    /// <summary>
    /// Anything of the developers' own Roulette, or of ranked, while a solo runs: their door on the
    /// network manager or anywhere in the scene, their queue, a ranked screen, ranked switched on,
    /// or the lobby scene that only the game's way to a lobby leads to. Null when there is none.
    /// </summary>
    private static string Danger()
    {
        try
        {
            var nm = NetworkManager.singleton;
            if (nm == null) return "the network manager is gone";
            if (nm.Matchmaking) return "ranked matchmaking was switched on";
            if (nm.authenticator != null && nm.authenticator.TryCast<GameAuthenticator>() != null) return "the developers' door is on the network manager";
            if (UnityEngine.Object.FindObjectOfType<GameAuthenticator>() != null) return "the developers' door appeared";
            if (UnityEngine.Object.FindObjectOfType<MatchmakerTicketer>() != null) return "the developers' Roulette queue appeared";

            string scene = SceneManager.GetActiveScene().name;
            if (RankedGuard.IsRankedScene(scene)) return $"a ranked screen ({scene}) loaded";
            if (scene == LobbyScene) return "the lobby scene loaded";
            return null;
        }
        catch (Exception e) { return $"the watchdog could not look ({e.GetType().Name})"; }
    }

    /// <summary>The Arena's own start against bots has run: its manager is up and its round manager too.</summary>
    private static bool ArenaUp()
    {
        try { return ArenaGamePlayManager.Instance != null && ArenaRoundManager.Instance != null; }
        catch { return false; }
    }

    /// <summary>The host stopped, the way the game's own solo leaves: the Arena's settings take it to the menu.</summary>
    private static void Stop()
    {
        try
        {
            var nm = NetworkManager.singleton;
            if (nm != null && (NetworkServer.active || NetworkClient.active)) nm.StopHost();
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[roulette] could not stop the host: {e.Message}"); }
    }

    /// <summary>The network manager as it was before the solo, and the session over.</summary>
    private static void Restore(string why)
    {
        try
        {
            var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
            if (nm == null)
            {
                Plugin.Log.LogWarning($"[roulette] solo over ({why}), but there is no network manager to put back");
                return;
            }

            nm.SoloArena = false;
            nm.HiddenArenaLobby = false;
            if (_saved)
            {
                nm.onlineScene = _online;
                nm.offlineScene = _offline;
                nm.maxConnections = _max;
            }
            nm.Mode = ModeBack();
            Plugin.Log.LogInfo($"[roulette] solo over ({why}): Mode {nm.Mode}, SoloArena {nm.SoloArena}, online '{nm.onlineScene}', " +
                               $"offline '{nm.offlineScene}', maxConnections {nm.maxConnections}");
        }
        catch (Exception e) { Plugin.Log.LogError($"[roulette] could not put the network manager back: {e.Message}"); }
        finally
        {
            _saved = false;
            ArenaGuard.Session = ArenaGuard.Kind.None;
        }
    }

    /// <summary>The mode the manager had; if that was the Arena, the lobby's remembered one, which is never the Arena.</summary>
    private static CustomNetworkManager.GameMode ModeBack()
    {
        if (_saved && _mode != (int)CustomNetworkManager.GameMode.Arena) return (CustomNetworkManager.GameMode)_mode;
        int last = PlayerPrefs.GetInt("LastMode", 0);
        return last == (int)CustomNetworkManager.GameMode.Arena ? (CustomNetworkManager.GameMode)0 : (CustomNetworkManager.GameMode)last;
    }

    /// <summary>
    /// The end of a solo match. The game's own solo goes back to the menu from here; on the menu's
    /// network manager its next step would be the lobby scene, where no lobby is. So, as the game's
    /// own solo does, the host stops and the Arena's settings bring the menu back.
    /// </summary>
    [HarmonyPatch(typeof(CustomNetworkManager), nameof(CustomNetworkManager.StartGame))]
    internal static class MatchEnd
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool ToTheMenu()
        {
            if (ArenaGuard.Session != ArenaGuard.Kind.Solo) return true;
            Plugin.Log.LogInfo("[roulette] the solo match is over - back to the main menu, as the game's own solo goes");
            Stop();
            return false;
        }
    }

    // ------------------------------------------------------------------ tests

    /// <summary>
    /// The test driver's "roulettesolo": preview on|off, official on|off (as if the developers' were
    /// open), press (the button, through its own click, as a player's), stop (as the watchdog does),
    /// state, and life ... for the characters in a solo (<see cref="RouletteLife.ForTest"/>).
    /// </summary>
    internal static string ForTest(string rest)
    {
        string[] words = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string what = words.Length > 0 ? words[0] : "state";
        bool yes = words.Length > 1 && words[1] == "on";
        switch (what)
        {
            case "preview":
                PreviewForTest = yes;
                _nextLook = 0f;
                return $"preview {(On ? "on" : "off")} in this copy";
            case "official":
                ArenaGuard.PretendOfficialOpen = yes;
                _nextLook = 0f;
                return $"the official button reads as {(yes ? "open" : "it is")}";
            case "press":
                var button = _button != null ? _button.GetComponent<UnityEngine.UI.Button>() : null;
                if (button == null || !_button.activeInHierarchy) return "the button is not on the screen";
                button.onClick.Invoke();
                return $"pressed; session {ArenaGuard.Session}";
            case "stop":
                if (ArenaGuard.Session == ArenaGuard.Kind.None) return "no solo running";
                Stop();
                return "the host stops, as the watchdog stops it";
            case "life":
                return RouletteLife.ForTest(rest.Substring(rest.IndexOf("life", StringComparison.Ordinal) + 4));
        }
        return $"button {(_button != null && _button.activeInHierarchy ? $"shown, '{_text?.text}'" : "not shown")}; " +
               $"{ArenaGuard.Describe()}";
    }
}
