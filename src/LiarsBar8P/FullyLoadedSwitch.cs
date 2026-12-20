using System;
using System.IO;
using System.Runtime.InteropServices;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// The one button the mod keeps when it is turned off: FULLY LOADED: ON or OFF, on the main menu,
/// under the game's own buttons and looking like them (a clean copy of one, <see cref="UiClone"/>).
///
/// It is the whole mod while FullyLoaded is off (<see cref="Plugin.Off"/>): no patch, no lobby key,
/// no update check, nothing at a table. The game then plays as the base game does, ranked included,
/// and a modded host turns the copy away like any copy without the mod.
///
/// Two clicks, as the block buttons do it: the first asks, the second within a few seconds writes
/// the setting and starts the game again, because a mod that is already loaded cannot take itself
/// back out. The restart is the updater's own way of doing it (<see cref="Restart"/>), and like it,
/// the old copy closes as soon as the new one has been started, so there is never a second copy.
///
/// One click when the menu has just asked the question itself: the Arena's button, Liar's
/// Roulette, which a copy with the mod never plays (<see cref="RouletteOffer"/>). For those few
/// seconds the switch reads TURN OFF AND RESTART and does it at once.
///
/// With Easy Anti-Cheat in the game (<see cref="EacTripwire"/>) the switch stays at OFF, and a
/// click changes nothing: the mod would only switch itself off again at the next start.
/// </summary>
internal static class FullyLoadedSwitch
{
    // Every word a player sees from this class. {0} is the mod's name in capitals, which stays.
    private const string OnWords = "{0}: ON";
    private const string OffWords = "{0}: OFF";
    private const string AskOff = "TURN OFF? CLICK AGAIN";
    private const string AskOn = "TURN ON? CLICK AGAIN";
    private const string Restarting = "RESTARTING...";
    private const string ByHand = "RESTART THE GAME TO FINISH";
    private const string OfferedOff = "TURN OFF AND RESTART";

    private const string Scene = "SteamTest";
    private const string MenuPath = "state_menu";
    // The button copied, and the one above the lowest for the gap: VELVET ROOM (btn_sins) first, a
    // plain button whose own click goes with the cleaning. It is the developers' "coming soon" teaser,
    // the button most likely to change when their Velvet Room ships, so the switch falls
    // back to the menu's other plain buttons rather than vanish with it.
    private static readonly string[] LikeNames = { "btn_sins", "btn_settings", "btn_table_stories", "btn_store" };
    private const string LastName = "btn_leave";    // the lowest of the game's buttons; this one goes under it
    internal const string Name = "LB8P_FullyLoaded";

    /// <summary>How long the first click waits for the second.</summary>
    private const float ArmSeconds = 4f;

    /// <summary>A second click sooner than this after the first is the same double-click, so it only asks.</summary>
    private const float AnswerAfterSeconds = 0.4f;

    private static GameObject _button;
    private static TMP_Text _text;
    private static TMP_FontAsset _face;     // the face the copy came with, and its look
    private static Material _faceMat;
    private static IntPtr _on, _refusedOn;
    private static float _armedAt = -1f, _armedUntil = -1f, _offerUntil = -1f;
    private static bool _restarting, _failed, _missing, _unplaced, _saidStays;

    /// <summary>The main menu is up, with no table and no connection: where the switch and the menu's own lines show.</summary>
    internal static bool AtMenu => Menu() != null;

    /// <summary>The switch's words on the main menu, while it shows, for a line that goes beside it.</summary>
    internal static TMP_Text Shown => _button != null && _button.activeInHierarchy && Menu() != null ? _text : null;

    /// <summary>The menu button the switch was last copied from, for the test driver: VELVET ROOM's (btn_sins) while the menu has it.</summary>
    internal static string Template { get; private set; }

    /// <summary>For the test driver: whether the game's selection (a controller's) is on the switch.</summary>
    internal static bool Selected
    {
        get
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            var at = events != null ? events.currentSelectedGameObject : null;
            return at != null && _button != null && at.Pointer == _button.Pointer;
        }
    }

    /// <summary>
    /// The menu asks whether to turn the mod off (<see cref="RouletteOffer"/>): for these seconds one
    /// click on the switch does it. False where the switch is not on the screen, or cannot do it.
    /// </summary>
    internal static bool Offer(float seconds)
    {
        if (Plugin.Off || _restarting || Plugin.FullyLoaded == null || Shown == null) return false;
        _offerUntil = Time.unscaledTime + seconds;
        _armedUntil = -1f;
        Show();

        // A controller's next press answers it: the game leaves its selection on ENTER THE BAR when
        // its main page comes back, so the switch takes the selection while it asks.
        try { UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(_button); }
        catch { /* a mouse click still answers it */ }
        return true;
    }

    /// <summary>The question stands, and the switch answers it with one click.</summary>
    internal static bool Offering => !Plugin.Off && !_restarting && Time.unscaledTime < _offerUntil;

    /// <summary>
    /// Brings the main menu's own page back, the game's way (the menu canvas's StateManager, as the
    /// lobby list is opened in <see cref="QuickMatch.OpenList"/>), with the switch on it. For the
    /// Arena's button, LIAR'S ROULETTE, which sits on ENTER THE BAR's page while the switch is on the
    /// main page (<see cref="RouletteOffer"/>). True once the switch shows.
    /// </summary>
    internal static bool ShowMenu()
    {
        if (Shown != null) return true;
        if (Plugin.Off || _restarting || NetworkClient.active || NetworkServer.active) return false;
        if (SceneManager.GetActiveScene().name != Scene) return false;

        var list = LobbyListManager.instance;
        var box = list != null ? list.ConnectingScreen : null;
        var panel = box != null ? box.transform.parent : null;
        var canvas = panel != null ? panel.parent : null;
        var page = canvas != null ? canvas.Find(MenuPath) : null;
        var states = canvas != null ? canvas.GetComponent<StateManager>() : null;
        var state = page != null ? page.GetComponent<StateController>() : null;
        if (page == null || states == null || state == null) return false;

        if (!page.gameObject.activeInHierarchy) states.GoToNextCanvas(state.canvasType);
        Tick();   // built and placed on that page now, not at the next tick
        return Shown != null;
    }

    /// <summary>From <see cref="ModTicker"/>, in both modes.</summary>
    internal static void Tick()
    {
        var menu = Menu();
        if (menu == null) return;

        if (_button == null || _on != menu.Pointer)
        {
            if (_refusedOn == menu.Pointer) return;   // this menu's copy did not take: not again every tick
            Build(menu);
            if (_button == null) return;
        }

        Place(menu);
        Show();
    }

    /// <summary>The main menu, while it shows, with no table and no connection. The logo's line and the version lines find it here too.</summary>
    internal static Transform Menu()
    {
        if (NetworkClient.active || NetworkServer.active) return null;
        if (SceneManager.GetActiveScene().name != Scene) return null;

        var list = LobbyListManager.instance;
        var box = list != null ? list.ConnectingScreen : null;
        var panel = box != null ? box.transform.parent : null;
        var canvas = panel != null ? panel.parent : null;
        var menu = canvas != null ? canvas.Find(MenuPath) : null;
        return menu != null && menu.gameObject.activeInHierarchy ? menu : null;
    }

    /// <summary>The first of <see cref="LikeNames"/> the menu has, and its name.</summary>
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

    private static void Build(Transform menu)
    {
        _button = null;
        _text = null;
        _face = null;
        _faceMat = null;

        var like = First(menu, out string likeName);
        if (like == null)
        {
            if (!_missing) Plugin.Log.LogWarning($"[switch] none of {string.Join(", ", LikeNames)} on the main menu to copy - the switch is not shown");
            _missing = true;
            return;
        }
        if (likeName != LikeNames[0]) Plugin.Log.LogInfo($"[switch] no {LikeNames[0]} on the main menu - the switch is a copy of {likeName}");
        Template = likeName;

        // UISlide goes too: it moves a button about by itself, and this one sits where it is put.
        var copy = UiClone.Make(like.gameObject, menu, Name, Click, "UISlide");
        if (copy == null)
        {
            _refusedOn = menu.Pointer;   // UiClone has said why, once
            return;
        }

        var text = copy.GetComponent<TMP_Text>() ?? copy.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            UnityEngine.Object.Destroy(copy);
            _refusedOn = menu.Pointer;
            Plugin.Log.LogWarning($"[switch] the copy of {likeName} has no text - the switch is not shown");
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
        Plugin.Log.LogInfo($"[switch] the {Plugin.TagName} switch is on the main menu ({(Plugin.Off ? "off" : "on")})");
    }

    /// <summary>Under the game's last button, one of its own gaps further down. Each tick, so it follows them.</summary>
    private static void Place(Transform menu)
    {
        var last = menu.Find(LastName)?.GetComponent<RectTransform>();
        var above = menu.Find(LikeNames[0])?.GetComponent<RectTransform>();   // the one just above btn_leave: the gap between them
        var mine = _button.GetComponent<RectTransform>();
        if (last == null || mine == null)
        {
            // Nowhere to go: hidden, rather than left on top of the button it was copied from.
            if (_button.activeSelf) _button.SetActive(false);
            if (!_unplaced) Plugin.Log.LogWarning($"[switch] no {LastName} on the main menu to go under - the switch is hidden");
            _unplaced = true;
            return;
        }

        float gap = above != null ? above.anchoredPosition.y - last.anchoredPosition.y : 70f;
        if (gap < 20f || gap > 200f) gap = 70f;
        var at = new Vector2(last.anchoredPosition.x, last.anchoredPosition.y - gap);
        if (mine.anchoredPosition != at) mine.anchoredPosition = at;
        if (!_button.activeSelf) _button.SetActive(true);
    }

    private static string Words()
    {
        if (_failed) return LiarsBar8P.Words.T(ByHand);
        if (_restarting) return LiarsBar8P.Words.T(Restarting);
        if (Offering) return LiarsBar8P.Words.T(OfferedOff);
        if (Time.unscaledTime < _armedUntil) return LiarsBar8P.Words.T(Plugin.Off ? AskOn : AskOff);
        return LiarsBar8P.Words.F(Plugin.Off ? OffWords : OnWords, Plugin.TagName);
    }

    /// <summary>The words on the button, in a face that has their letters.</summary>
    private static void Show()
    {
        if (_text == null) return;
        string words = Words();
        if (_text.text == words) return;
        FitFace(words);
        _text.text = words;
    }

    /// <summary>
    /// The copy keeps the face its button had when it was made. With the mod on, the mod's faces
    /// stand behind the game's (ModCanvas), so every language draws; with it off nothing does. So
    /// when the words have letters the copied face lacks (Cyrillic in Oswald Bold, say), the button
    /// takes the game's own face for the language instead, the one ModCanvas.FaceFor gives, and it
    /// goes back to the copied face and its look as soon as that can draw the words again.
    /// </summary>
    private static void FitFace(string words) => FitFace(_text, _face, _faceMat, words);

    /// <summary>The same for any copy of the game's words the mod writes into: the host screen's BOTS row is one too.</summary>
    internal static void FitFace(TMP_Text text, TMP_FontAsset face, Material faceMat, string words)
    {
        var want = face != null && Draws(face, words) ? face : ModCanvas.FaceFor(LiarsBar8P.Words.Now);
        if (want == null || want == text.font || !Draws(want, words)) return;
        text.font = want;
        if (want == face && faceMat != null) text.fontSharedMaterial = faceMat;
    }

    private static bool Draws(TMP_FontAsset font, string words)
    {
        foreach (char c in words)
            if (c > '~' && !font.HasCharacter(c, true, true)) return false;
        return true;
    }

    private static void Click()
    {
        try
        {
            if (_restarting || Plugin.FullyLoaded == null) return;

            // Easy Anti-Cheat in the game: the next start would only switch the mod off again.
            if (EacTripwire.Tripped)
            {
                if (!_saidStays) Plugin.Log.LogInfo("[switch] Easy Anti-Cheat is part of the game - the switch stays off");
                _saidStays = true;
                return;
            }

            // The menu asked already (RouletteOffer): this click is the answer.
            bool answer = Offering;
            float now = Time.unscaledTime;
            if (!answer && now >= _armedUntil)
            {
                _armedAt = now;
                _armedUntil = now + ArmSeconds;
                Show();   // the question at once, not at the next tick
                return;
            }
            if (!answer && now - _armedAt < AnswerAfterSeconds) return;   // a double-click only asks
            _armedUntil = -1f;
            _offerUntil = -1f;

            bool on = Plugin.Off;   // what it becomes: the other of what is running now
            Plugin.FullyLoaded.Value = on;
            Plugin.Log.LogInfo($"[switch] {Plugin.DisplayName} turned {(on ? "on" : "off")} from the main menu - restarting the game");

            _restarting = true;
            Show();
            if (!Restart())
            {
                _failed = true;
                Show();
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[switch] the click failed: {e.Message}");
            _failed = _restarting;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetCommandLineW();

    /// <summary>
    /// The same restart the updater does (AutoUpdate.Restart): the game's own exe with this copy's
    /// command line and environment, without the loader's marks, and then this copy closes. It
    /// does not say an update happened: the updater's mark is taken out, not put in, so the next
    /// start shows no changelog and checks for updates as on any other start.
    ///
    /// Also the FULLY LOADED tab's Restart Now (<see cref="SettingsTab"/>), with its own log tag. With
    /// <paramref name="dry"/> (the test harness), everything is worked out as for a real restart and
    /// logged, and nothing is started or closed.
    /// </summary>
    internal static bool Restart(bool dry = false, string tag = "[switch]")
    {
        // An update waiting for this copy to close goes in as it closes (AutoUpdate.OnQuit). A copy
        // started now would load the old plugin and hold it, so, as the updater does, no restart:
        // the player closes the game, and the next start has both the update and the new setting.
        if (AutoUpdate.Waiting)
        {
            Plugin.Log.LogInfo($"{tag} an update is waiting for the game to close - restart the game by hand");
            return false;
        }
        try
        {
            string exe = BepInEx.Paths.ExecutablePath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
            {
                Plugin.Log.LogWarning($"{tag} cannot restart the game: its exe was not found - restart it by hand");
                return false;
            }

            string args = Arguments(Marshal.PtrToStringUni(GetCommandLineW()) ?? "");
            var start = new System.Diagnostics.ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };

            // Left in, the loader's marks start the new copy without the mod at all (see AutoUpdate.Restart).
            var keys = new System.Collections.Generic.List<string>();
            foreach (string key in start.Environment.Keys)
                if (key.StartsWith("DOORSTOP_", StringComparison.OrdinalIgnoreCase)) keys.Add(key);
            foreach (string key in keys) start.Environment.Remove(key);
            start.Environment.Remove("LIARSBAR8P_RESTARTED");
            SteamInvite.Mark(start.Environment);

            int words = args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (dry)
            {
                // The exe's place is never logged.
                Plugin.Log.LogInfo($"{tag} restart, dry run under the test harness: would start the game's exe with {words} launch word(s), " +
                                   $"leaving out: {(keys.Count > 0 ? string.Join(", ", keys) : "nothing")}");
                return true;
            }

            System.Diagnostics.Process.Start(start);

            Plugin.Log.LogInfo($"{tag} restarting the game ({words} launch word(s) passed on; " +
                               $"left out of its environment: {(keys.Count > 0 ? string.Join(", ", keys) : "nothing")})");
            UnityEngine.Application.Quit();
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"{tag} could not restart the game ({e.Message}) - restart it by hand");
            return false;
        }
    }

    /// <summary>A command line without its first word - the program's own path, quoted or not.</summary>
    private static string Arguments(string line)
    {
        int i = 0;
        while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
        if (i < line.Length && line[i] == '"')
        {
            int close = line.IndexOf('"', i + 1);
            i = close < 0 ? line.Length : close + 1;
        }
        else
        {
            while (i < line.Length && !char.IsWhiteSpace(line[i])) i++;
        }
        return line.Substring(i).Trim();
    }
}
