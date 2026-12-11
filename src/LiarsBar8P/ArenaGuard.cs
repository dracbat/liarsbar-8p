using System;
using HarmonyLib;
using Mirror;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The Arena, Liar's Roulette (the game's mode 7): where every gameplay part of the mod stands
/// aside, and whether the mod's own Liar's Roulette preview may run on this game at all.
///
/// <b>Standing aside.</b> The Arena is the game's own from end to end. Its seats, bets, rounds,
/// bots and end screen are the game's, so the mod's bots, house rules, seats, fair-play checks,
/// awards, Tab board, match stats and emotes, its patches on the match's start and on the network
/// manager's server calls, and its developer logging all leave the game's code to run there, each
/// by asking <see cref="InArena"/> first. <see cref="Table.Arena"/> is the same question, for the
/// parts that ask it that way. <see cref="ModTicker"/> runs only what belongs on every screen.
///
/// <see cref="InArena"/> answers yes whenever it cannot tell: a read that throws while it looks is
/// taken for the Arena. A part of the question this game does not have at all (a class or a field
/// renamed by an update) is left out of it instead, and said once in the log: a missing class can
/// hold no Arena, and taking it for one would switch the mod off at every table for good.
///
/// <b>Whether the preview may run</b> (<see cref="Available"/>): only on a game where everything it
/// uses is there and has been checked. The network manager's solo and lobby switches, its mode and
/// its own Arena scene settings; the lobby's mode change; the Arena's start against bots; the Arena
/// scene in the game's build; a Steam build on the list below; no Easy Anti-Cheat; and the official
/// Liar's Roulette still shut. The day the developers open it, the preview steps aside for theirs
/// (<see cref="RouletteSolo"/>). Each answer that changes is one line in the log.
/// </summary>
internal static class ArenaGuard
{
    /// <summary>What the mod itself has started in the Arena.</summary>
    internal enum Kind { None, Solo, Lobby }

    /// <summary>Whether the official Liar's Roulette button on the menu can be clicked.</summary>
    internal enum Official { Unknown, Shut, Open }

    /// <summary>The Steam builds of the game the preview has been checked on.</summary>
    private static readonly int[] Verified = { 26646979 };

    private const string ArenaPath = "Assets/Scenes/Gameplay/Arena.unity";

    /// <summary>The official button, on ENTER THE BAR's page, under the menu's canvas.</summary>
    private const string OfficialPath = "state_story/btn_arena";
    private const string OfficialName = "btn_arena";

    /// <summary>What the official button calls, to know it by if it is ever renamed.</summary>
    private const string OfficialCall = "LoadArenaMatchmakingScene";

    private static Kind _session;
    private static int _frame = -1;
    private static bool _in;
    private static string _inWhy = "not looked yet";

    private static bool _probed, _modesKnown, _managersKnown, _eacKnown;
    private static string _missing;
    private static int _sceneInBuild = -1;
    private static int _build;
    private static Button _official;
    private static IntPtr _officialOn;

    /// <summary>The mod's own session in the Arena. Set by <see cref="RouletteSolo"/>, one line in the log each time.</summary>
    internal static Kind Session
    {
        get => _session;
        set
        {
            if (_session == value) return;
            Plugin.Log.LogInfo($"[roulette] the mod's Arena session: {_session} -> {value}");
            _session = value;
            _frame = -1;   // asked afresh this frame
        }
    }

    /// <summary>Developer test switch: the official button reads as clickable, to see the preview step aside.</summary>
    internal static bool PretendOfficialOpen { get; set; }

    // ------------------------------------------------------------------ in the Arena

    /// <summary>
    /// True in the Arena: the mod's own session there, the Arena's scenes, the game's mode set to the
    /// Arena on the network manager or the lobby, or one of the Arena's managers up. Worked out once
    /// a frame. Yes when unsure.
    /// </summary>
    internal static bool InArena
    {
        get
        {
            int frame;
            try { frame = Time.frameCount; }
            catch { return true; }
            if (frame == _frame) return _in;
            _frame = frame;

            bool was = _in;
            _in = Look(out string why);
            if (_in != was || (_in && why != _inWhy && why.StartsWith("could not", StringComparison.Ordinal)))
                Plugin.Log.LogInfo($"[roulette] in the Arena: {(_in ? "yes" : "no")} - {why}");
            _inWhy = why;
            return _in;
        }
    }

    private static bool Look(out string why)
    {
        if (_session != Kind.None) { why = $"the mod's own {_session} session"; return true; }
        try
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == Table.ArenaScene || scene == RankedGuard.ArenaScene) { why = $"the scene is {scene}"; return true; }
        }
        catch (Exception e) { why = $"could not read the scene ({e.GetType().Name})"; return true; }

        Probe();
        try { if (_modesKnown && ModeIsArena()) { why = "the game's mode is the Arena"; return true; } }
        catch (Exception e) { why = $"could not read the game's mode ({e.GetType().Name})"; return true; }

        try { if (_managersKnown && ManagerUp()) { why = "an Arena manager is up"; return true; } }
        catch (Exception e) { why = $"could not look for the Arena's managers ({e.GetType().Name})"; return true; }

        why = "no Arena";
        return false;
    }

    private static bool ModeIsArena()
    {
        var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
        if (nm != null && nm.Mode == CustomNetworkManager.GameMode.Arena) return true;

        var lobby = LobbyController.Instance;
        return lobby != null && lobby.Mode == CustomNetworkManager.GameMode.Arena;
    }

    private static bool ManagerUp() => ArenaRoundManager.Instance != null || ArenaGamePlayManager.Instance != null;

    // ------------------------------------------------------------------ what this game has

    /// <summary>
    /// Once: what of the Arena this game has, by name. Each piece is looked up on its own, so a
    /// class an update renamed costs only the pieces that use it.
    /// </summary>
    private static void Probe()
    {
        if (_probed) return;
        _probed = true;

        _modesKnown = Has(() => AccessTools.Property(typeof(CustomNetworkManager), nameof(CustomNetworkManager.Mode)) != null &&
                                AccessTools.Property(typeof(LobbyController), nameof(LobbyController.Mode)) != null);
        _managersKnown = Has(() => AccessTools.PropertyGetter(typeof(ArenaRoundManager), nameof(ArenaRoundManager.Instance)) != null &&
                                   AccessTools.PropertyGetter(typeof(ArenaGamePlayManager), nameof(ArenaGamePlayManager.Instance)) != null);
        _eacKnown = Has(() => AccessTools.Property(typeof(EacNet), nameof(EacNet.ServerReceived)) != null &&
                              AccessTools.Property(typeof(EacNet), nameof(EacNet.ClientReceived)) != null);

        var missing = new System.Collections.Generic.List<string>();
        if (!_modesKnown) missing.Add("the game's mode");
        if (!Has(() => AccessTools.Property(typeof(CustomNetworkManager), nameof(CustomNetworkManager.SoloArena)) != null))
            missing.Add("the network manager's solo switch");
        if (!Has(() => AccessTools.Property(typeof(CustomNetworkManager), nameof(CustomNetworkManager.HiddenArenaLobby)) != null))
            missing.Add("the network manager's lobby switch");
        if (!Has(() => AccessTools.Method(typeof(CustomNetworkManager), nameof(CustomNetworkManager.ApplyArenaNetworkSceneSettings)) != null))
            missing.Add("the Arena's scene settings");
        if (!Has(() => AccessTools.Method(typeof(LobbyController), nameof(LobbyController.ChangeGameMode), new[] { typeof(int) }) != null))
            missing.Add("the lobby's mode change");
        if (!Has(() => AccessTools.Method(typeof(ArenaGamePlayManager), nameof(ArenaGamePlayManager.StartLocalMatchWithBots)) != null))
            missing.Add("the Arena's start against bots");
        if (!_managersKnown) missing.Add("the Arena's managers");
        _missing = missing.Count > 0 ? "this game has not got " + string.Join(", ", missing) : null;

        if (!_modesKnown || !_managersKnown)
            Plugin.Log.LogWarning("[roulette] the Arena check reads only the scene" +
                                  (!_modesKnown ? ", not the game's mode" : "") +
                                  (!_managersKnown ? ", not the Arena's managers" : "") + ": this game has not got them");
    }

    private static bool Has(Func<bool> look)
    {
        try { return look(); }
        catch { return false; }
    }

    // ------------------------------------------------------------------ may the preview run

    private static string _saidWhy;

    /// <summary>
    /// Whether the preview may run on this game now; if not, why, for the log. Asked at the main
    /// menu, where the official button is. Each change of answer is one line in the log.
    /// </summary>
    internal static bool Available(out string why)
    {
        bool ok = Decide(out why);
        if (why != _saidWhy)
        {
            _saidWhy = why;
            Plugin.Log.LogInfo(ok ? "[roulette] the preview may run on this game (build checked, no Easy Anti-Cheat, the official Liar's Roulette shut)"
                                  : $"[roulette] the preview stays off: {why}");
        }
        return ok;
    }

    private static bool Decide(out string why)
    {
        Probe();
        if (_missing != null) { why = _missing; return false; }
        if (!RouletteSolo.EndOn || !RouletteLife.Works || !RouletteCrowd.Ready || !RouletteBoard.On)
        {
            why = "a part of the preview did not go on in this version of the game";
            return false;
        }
        if (EacTripwire.Tripped || EacWired()) { why = "Easy Anti-Cheat is part of the game"; return false; }
        if (!SceneInBuild()) { why = "the Arena's scene is not in this game's build"; return false; }
        if (!BuildVerified(out why)) return false;

        switch (OfficialState())
        {
            case Official.Open: why = "the official Liar's Roulette is open"; return false;
            case Official.Unknown: why = "the official Liar's Roulette button was not found, so whether it is open cannot be told"; return false;
        }

        why = "";
        return true;
    }

    /// <summary>Easy Anti-Cheat's network relay wired up: the game listening for it on either end.</summary>
    private static bool EacWired()
    {
        if (!_eacKnown) return false;   // no relay in this game, so nothing to wire
        try { return EacNet.ServerReceived != null || EacNet.ClientReceived != null; }
        catch { return true; }
    }

    private static bool SceneInBuild()
    {
        if (_sceneInBuild < 0)
        {
            try { _sceneInBuild = SceneUtility.GetBuildIndexByScenePath(ArenaPath) >= 0 ? 1 : 0; }
            catch { return false; }   // asked again next time
        }
        return _sceneInBuild == 1;
    }

    private static bool BuildVerified(out string why)
    {
        if (_build == 0)
        {
            if (RankedGuard.Near || !Matchmaking.SteamUp) { why = "Steam is not running, so the game's build cannot be read"; return false; }
            try { _build = SteamApps.GetAppBuildId(); }
            catch (Exception e) { why = $"the game's build could not be read ({e.GetType().Name})"; return false; }
        }
        if (Array.IndexOf(Verified, _build) >= 0) { why = ""; return true; }

        why = $"the preview has not been checked on this game version (Steam build {_build})";
        return false;
    }

    /// <summary>
    /// The official Liar's Roulette button on the menu: open when its own object is switched on and
    /// it takes clicks, shut otherwise, unknown when it cannot be found. Found by its place first,
    /// then by what it calls. Only at the main menu, where it is.
    /// </summary>
    internal static Official OfficialState()
    {
        if (PretendOfficialOpen && Dev.Enabled) return Official.Open;
        try
        {
            var menu = FullyLoadedSwitch.Menu();
            var canvas = menu != null ? menu.parent : null;
            if (canvas == null) return Official.Unknown;

            if (_official == null || _officialOn != canvas.Pointer)
            {
                _official = FindOfficial(canvas);
                _officialOn = canvas.Pointer;
                Plugin.Log.LogInfo(_official != null
                    ? $"[roulette] the official Liar's Roulette button: {_official.name}, switched on {_official.gameObject.activeSelf}, takes clicks {_official.interactable}"
                    : "[roulette] the official Liar's Roulette button is not on the menu");
            }
            if (_official == null) return Official.Unknown;

            var group = _official.GetComponent<CanvasGroup>();
            bool open = _official.gameObject.activeSelf && _official.interactable && (group == null || group.interactable);
            return open ? Official.Open : Official.Shut;
        }
        catch { return Official.Unknown; }
    }

    private static Button FindOfficial(Transform canvas)
    {
        var at = canvas.Find(OfficialPath);
        var button = at != null ? at.GetComponent<Button>() : null;
        if (button != null) return button;

        foreach (var b in canvas.GetComponentsInChildren<Button>(true))
            if (b != null && (b.name == OfficialName || Calls(b, OfficialCall))) return b;
        return null;
    }

    /// <summary>Whether a button's saved click calls this method. Read from its fields: this build has the methods that report them stripped.</summary>
    private static bool Calls(Button button, string method)
    {
        var group = button.onClick != null ? button.onClick.m_PersistentCalls : null;
        var calls = group != null ? group.m_Calls : null;
        if (calls == null) return false;
        foreach (var call in calls)
            if (call != null && call.m_MethodName == method) return true;
        return false;
    }

    /// <summary>For the bug report and the test driver.</summary>
    internal static string Describe()
    {
        Decide(out string why);
        return $"in the Arena {InArena} ({_inWhy}), session {_session}, official {OfficialState()}, " +
               $"build {(_build != 0 ? _build.ToString() : "not read")}, preview {(why.Length == 0 ? "may run" : "off: " + why)}";
    }
}
