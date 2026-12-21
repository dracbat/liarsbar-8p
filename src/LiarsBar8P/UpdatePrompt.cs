using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LiarsBar8P;

/// <summary>
/// The window that asks whether to install a newer version of the mod, when <c>Updates</c> is
/// <c>Ask</c> (see <see cref="AutoUpdate"/>), and that restarts the game once a yes is in.
///
/// It only ever goes up at the main menu - no table, not hosting, not connected to anybody -
/// so it can never get in the way of a lobby or a match: if the check finishes, or the download
/// does, while the player is somewhere else, it waits until they are back. After a yes it goes
/// away at once; the download runs in the background with its progress in the line at the top
/// of the screen, and the window comes back only to count down to the restart.
///
/// While it is up, the game's own menus are switched off underneath it, so a click on one of
/// its buttons cannot also press whatever button of the game's is behind it; the moment it goes
/// they are back. It can be answered with the mouse, the keyboard (Y or Enter for yes, N for
/// no) or a controller (A for yes, B for no) - the game's own menu navigation, its menus' own
/// keys and its pad buttons, which a controller would otherwise reach, are among the things
/// switched off (<see cref="Hold"/>).
///
/// If drawing it ever fails, it is put away for good and the menus switched back on: a window
/// nobody can close, over a menu nobody can click, would be far worse than no window.
///
/// The same window, with the same holds, also asks once whether to download this version's custom
/// maps when they are missing or out of date (<see cref="Maps.MapDist"/>, GitHub build only). That
/// question waits for any update check and never shows beside an update on offer or installed: a
/// newer version brings its own maps.
/// </summary>
internal static class UpdatePrompt
{
    private static bool _automatic, _off;   // the two tick boxes
    private static bool _broken;
    private static readonly List<EventSystem> _paused = new();

    // The menus' own input managers, switched off with the event system while the window is up
    // (Hold), how many of each kind for the log, when they are next looked for, and whether they
    // cannot be in this version of the game.
    private static readonly List<Behaviour> _quieted = new();
    private static int _inputsHeld, _padsHeld;
    private static float _nextLook;
    private static bool _quietFailed;
    private const float LookEvery = 1f;

    // After a yes, the countdown to the restart: long enough to read the window and pick a button.
    private const float RestartDelay = 10f;
    private static float _countFrom = -1f;
    private static int _stylesFor;

    // What the window says, in one place for the word table. Key letters stay as they are.
    private const string AvailableTitle = "{0} - UPDATE AVAILABLE";
    private const string AvailableBody = "v{0} is out. You have v{1}.\nEveryone at a table needs the same version.\n" +
                                         "Install it? The game restarts by itself to load it.";
    private const string YesWords = "YES, INSTALL   (Y / A)";

    // The same window, offered after a table on a newer version sent this copy away (Rejoin).
    private const string BackTitle = "{0} - UPDATE AND COME BACK";
    private const string BackBody = "That table runs v{0}. You have v{1}.\nEveryone at a table needs the same version.\n" +
                                    "Install it? The game restarts and takes you back to the table.";
    private const string BackYesWords = "YES, UPDATE   (Y / A)";
    private const string NoWords = "NOT NOW   (N / B)";
    private const string AutomaticWords = "Install updates automatically from now on";
    private const string OffWords = "Don't check for updates";
    private const string OffNote = "Updates in the mod's config file turns checks back on, and so does reinstalling the mod.";
    private const string InstalledTitle = "{0} - UPDATE INSTALLED";
    private const string InstalledBody = "v{0} is installed. Restarting the game to load it in {1}...";
    private const string RestartNowWords = "RESTART NOW   (Y / A)";
    private const string RestartLaterWords = "RESTART LATER   (N / B)";
    private const string FutureAutomatic = "Future updates will install by themselves.";
    private const string FutureOff = "The mod will not check for updates again unless it is reinstalled or Updates is changed in its config.";
#if !NEXUS
    // The same two lines naming the FULLY LOADED tab in the game's settings, used while it was built this session (SettingsTab.MenuReady).
    private const string OffNoteTab = "Turn checks back on in SETTINGS, on the FULLY LOADED tab.";
    private const string FutureOffTab = "The mod will not check for updates again until Mod Updates is changed in SETTINGS, on the FULLY LOADED tab, or the mod is reinstalled.";
#endif

    /// <summary>The words above that name the settings tab, for its word test (<c>flset words</c>).</summary>
    internal static readonly string[] TabWords =
    {
#if !NEXUS
        OffNoteTab, FutureOffTab,
#endif
    };

    private static string OffNoteNow() =>
#if !NEXUS
        SettingsTab.MenuReady ? OffNoteTab :
#endif
        OffNote;

    private static string FutureOffNow() =>
#if !NEXUS
        SettingsTab.MenuReady ? FutureOffTab :
#endif
        FutureOff;

    private static bool _restartTried;

    private static int _polled = -1, _answer;
    private static bool _sceneLogged;

    private static GUIStyle _title, _text, _small, _button, _tick;
    private static Texture2D _shade, _panel, _rule, _gold;

    /// <summary>Whether the window was up this frame, so the HUD can put it in front of everything.</summary>
    internal static bool Showing { get; private set; }

    /// <summary>From <see cref="VersionHud"/>'s OnGUI, for every GUI event. Never throws.</summary>
    internal static void Draw()
    {
        try
        {
            Maps.MapDist.Frame();   // the main thread's turn after a maps download: the registry reads them

            var stage = AutoUpdate.Current;
            bool countdown = stage == AutoUpdate.Stage.Installed && AutoUpdate.AcceptedByPlayer &&
                             AutoUpdate.InPlace && !_restartTried;
            bool maps = MapsAsking(stage);
            // It waits while a preview or their list is up: a preview's own keys (Enter, Y, A) would
            // answer it, and a yes restarts the game (PreviewHub.Holding).
            bool show = !_broken && (stage == AutoUpdate.Stage.Asking || countdown || maps) && AtMenu() && !WhatsNew.Holding &&
                        !PreviewHub.Holding;

            Hold(show);
            Showing = show;
            if (!show)
            {
                _countFrom = -1f;   // away from the menu: the countdown starts again on the way back
                return;
            }

            if (!_sceneLogged)
            {
                _sceneLogged = true;
                Plugin.Log.LogInfo($"[update] update window up (scene '{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}')");
            }
            if (maps) DrawMapsWindow();
            else DrawWindow(stage);
        }
        catch (Exception e)
        {
            _broken = true;
            Showing = false;
            try { Hold(false); } catch { }
            Plugin.Log.LogWarning($"[update] the update window failed and has been put away ({e.Message}) - " +
#if NEXUS
                                  "set Updates in the config to Automatic or Off instead");
#else
                                  "set Mod Updates on the FULLY LOADED tab in SETTINGS, or Updates in the config, to Automatic or Off instead");
#endif
        }
    }

    /// <summary>The main menu: no table, not hosting, not connected. The only place the window goes up.</summary>
    private static bool AtMenu()
    {
        try
        {
            if (NetworkServer.active || NetworkClient.active) return false;
            return Manager.Instance == null;
        }
        catch { return false; }
    }

    /// <summary>
    /// While the window is up, the game's menus are off; back on the moment it goes.
    ///
    /// The event system goes off, so no click, key or pad press reaches a menu of the game's under
    /// the window; the window needs none of it, as it draws itself and reads its keys and the pad
    /// straight from Unity's input. Before it, every UIInputManager (a menu canvas's own Submit,
    /// Navigate and Cancel) and every GamepadManager (the menu's pad buttons, read with no event
    /// system at all) goes off too. A UIInputManager copies the event system's selection every frame
    /// without a check, so with the event system off it threw about 150 times a second for as long
    /// as the window was up (the in-game proof, 20 Dec 2026), and its keys, like the pad manager's
    /// buttons, still reached the menu under the window. Switched off, each hears nothing; each comes
    /// back as it was, after the event system, so none runs a frame without one. They are looked for
    /// whenever a new event system turns up and once a second besides, and if they cannot be found in
    /// this version of the game the event system is held alone, as before.
    /// </summary>
    private static void Hold(bool on)
    {
        if (on)
        {
            int held = _paused.Count + _quieted.Count;

            // Checked every time: a new scene brings a new set of menus with it.
            var events = EventSystem.current;
            bool fresh = events != null && events.enabled;
            float now = Time.unscaledTime;
            if (fresh || now >= _nextLook)
            {
                _nextLook = now + LookEvery;
                QuietMenus();
            }
            if (fresh)
            {
                events.enabled = false;
                _paused.Add(events);
            }

            if (_paused.Count + _quieted.Count != held)
                Plugin.Log.LogInfo($"[update] the menus under the window are held: {_paused.Count} event system(s) off, " +
                                   $"{_inputsHeld} menu input manager(s) and {_padsHeld} pad manager(s) switched off");
            return;
        }

        _nextLook = 0f;
        if (_paused.Count == 0 && _quieted.Count == 0) return;

        int back = 0, parts = 0;
        foreach (var events in _paused)
            if (events != null) { events.enabled = true; back++; }
        _paused.Clear();

        // After the event system: a UIInputManager reads it in its first frame back.
        foreach (var part in _quieted)
            if (part != null) { part.enabled = true; parts++; }
        _quieted.Clear();
        _inputsHeld = _padsHeld = 0;
        Plugin.Log.LogInfo($"[update] the menus under the window are back ({back} event system(s), {parts} input and pad manager(s))");
    }

    /// <summary>The menus' input managers that are still on, switched off and kept to be switched back on. Never throws.</summary>
    private static void QuietMenus()
    {
        if (_quietFailed) return;
        try { QuietAll(); }
        catch (Exception e)
        {
            _quietFailed = true;
            Plugin.Log.LogWarning($"[update] the menus' own keys could not be held under the update window ({e.Message}) - its event system still is");
        }
    }

    /// <summary>Apart from <see cref="QuietMenus"/>, so that a game update that renames either class fails this call, inside its try.</summary>
    private static void QuietAll()
    {
        foreach (var manager in UnityEngine.Object.FindObjectsOfType<UIInputManager>())
            if (Quiet(manager)) _inputsHeld++;
        foreach (var pad in UnityEngine.Object.FindObjectsOfType<GamepadManager>())
            if (Quiet(pad)) _padsHeld++;
    }

    /// <summary>A part that is on, switched off and kept. Whether it was.</summary>
    private static bool Quiet(Behaviour part)
    {
        if (part == null || !part.enabled) return false;
        part.enabled = false;
        _quieted.Add(part);
        return true;
    }

    /// <summary>
    /// A yes (1) or a no (-1) from the keyboard or a controller this frame, or 0. Read once a
    /// frame: the GUI is drawn several times a frame, and each must see the same answer.
    /// </summary>
    private static int Answer()
    {
        if (_polled != Time.frameCount)
        {
            _polled = Time.frameCount;
            _answer = Input.GetKeyDown(KeyCode.Y) || Input.GetKeyDown(KeyCode.Return) ||
                      Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0) ? 1
                    : Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton1) ? -1
                    : 0;
        }
        return _answer;
    }

    private static void DrawWindow(AutoUpdate.Stage stage)
    {
        Styles();

        // Laid out for a 1080-line screen and scaled to the real one, so that it reads the same
        // on a Steam Deck as on a 4K monitor. The scaling applies to the clicks as well.
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 3f);
        var keep = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        try
        {
            float sw = Screen.width / scale, sh = Screen.height / scale;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _shade);

            bool asking = stage == AutoUpdate.Stage.Asking;
            const float w = 620f, pad = 26f;
            float h = asking ? 372f : 250f;
            float x = Mathf.Round((sw - w) / 2f), y = Mathf.Round((sh - h) / 2f);
            GUI.DrawTexture(new Rect(x, y, w, h), _panel);
            GUI.DrawTexture(new Rect(x, y, w, 2f), _rule);
            GUI.DrawTexture(new Rect(x, y + h - 2f, w, 2f), _rule);

            float cx = x + pad, cw = w - 2f * pad, cy = y + pad;
            var left = new Rect(cx, 0f, cw / 2f - 8f, 40f);
            var right = new Rect(cx + cw / 2f + 8f, 0f, cw / 2f - 8f, 40f);
            var offered = AutoUpdate.Offered;

            if (asking)
            {
                bool back = AutoUpdate.ComeBack != 0;
                GUI.Label(new Rect(cx, cy, cw, 34f), Words.F(back ? BackTitle : AvailableTitle, Plugin.TitleName), _title);
                cy += 46f;
                GUI.Label(new Rect(cx, cy, cw, 96f), Words.F(back ? BackBody : AvailableBody, offered, Plugin.Version), _text);
                cy += 100f;

                left.y = right.y = cy;
                int key = Answer();
                if (GUI.Button(left, Words.T(back ? BackYesWords : YesWords), _button) || key > 0) AutoUpdate.Accept(Choice());
                else if (GUI.Button(right, Words.T(NoWords), _button) || key < 0) AutoUpdate.Decline(Choice());
                cy += 52f;

                // Either, or neither: ticking one clears the other.
                bool automatic = Tick(new Rect(cx, cy, cw, 26f), _automatic, Words.T(AutomaticWords));
                if (automatic != _automatic) { _automatic = automatic; if (automatic) _off = false; }
                cy += 30f;
                bool off = Tick(new Rect(cx, cy, cw, 26f), _off, Words.T(OffWords));
                if (off != _off) { _off = off; if (off) _automatic = false; }
                // 26 high: in 22 the game's face, at 15, lost the bottom of its letters (pictured
                // 20 Dec 2026). The window has room below.
                if (_off)
                    GUI.Label(new Rect(cx + 24f, cy + 26f, cw - 24f, 26f), Words.T(OffNoteNow()), _small);
                return;
            }

            // The countdown after a yes: a few seconds to read what is happening, then the restart.
            GUI.Label(new Rect(cx, cy, cw, 34f), Words.F(InstalledTitle, Plugin.TitleName), _title);
            cy += 46f;
            if (_countFrom < 0f) _countFrom = Time.realtimeSinceStartup;
            float remaining = RestartDelay - (Time.realtimeSinceStartup - _countFrom);
            GUI.Label(new Rect(cx, cy, cw, 90f),
                Words.F(InstalledBody, offered, Mathf.Max(1, Mathf.CeilToInt(remaining))) + Future(),
                _text);

            left.y = right.y = y + h - pad - 40f;
            int answer = Answer();
            bool now = GUI.Button(left, Words.T(RestartNowWords), _button) || answer > 0 ||
                       (remaining <= 0f && Event.current.type == EventType.Repaint);
            bool later = !now && (GUI.Button(right, Words.T(RestartLaterWords), _button) || answer < 0);

            if (now)
            {
                _restartTried = true;
                if (!AutoUpdate.Restart()) AutoUpdate.RestartFailed();
            }
            else if (later)
            {
                _restartTried = true;
                AutoUpdate.RestartLater();
            }
        }
        finally { GUI.matrix = keep; }
    }

    /// <summary>Whether the maps question is the one to ask: nothing of the updater's is on offer, under way or in.</summary>
    private static bool MapsAsking(AutoUpdate.Stage stage)
    {
#if NEXUS
        return false;   // this build never downloads; MapDist says to run install.bat instead
#else
        return stage == AutoUpdate.Stage.None && Maps.MapDist.Asking && !AutoUpdate.Busy &&
               !AutoUpdate.InPlace && !AutoUpdate.Waiting;
#endif
    }

    /// <summary>
    /// "The custom maps for this version are missing or out of date - download them?" Yes starts the
    /// download, with its progress in the line at the top of the screen; no is final for this version.
    /// Drawn the way the update question is.
    /// </summary>
    private static void DrawMapsWindow()
    {
#if !NEXUS
        Styles();
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 3f);
        var keep = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        try
        {
            float sw = Screen.width / scale, sh = Screen.height / scale;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _shade);

            const float w = 620f, h = 250f, pad = 26f;
            float x = Mathf.Round((sw - w) / 2f), y = Mathf.Round((sh - h) / 2f);
            GUI.DrawTexture(new Rect(x, y, w, h), _panel);
            GUI.DrawTexture(new Rect(x, y, w, 2f), _rule);
            GUI.DrawTexture(new Rect(x, y + h - 2f, w, 2f), _rule);

            float cx = x + pad, cw = w - 2f * pad, cy = y + pad;
            GUI.Label(new Rect(cx, cy, cw, 34f), Words.F(Maps.MapWords.MissingTitle, Plugin.TitleName), _title);
            cy += 46f;
            long mb = Maps.MapDist.OfferMegabytes;
            GUI.Label(new Rect(cx, cy, cw, 96f),
                Words.F(Maps.MapWords.MissingAsk, Plugin.Version, mb > 0 ? mb.ToString() : "?"), _text);

            var left = new Rect(cx, y + h - pad - 40f, cw / 2f - 8f, 40f);
            var right = new Rect(cx + cw / 2f + 8f, left.y, cw / 2f - 8f, 40f);
            int key = Answer();
            if (GUI.Button(left, Words.T(Maps.MapWords.MissingYes), _button) || key > 0) Maps.MapDist.Accept();
            else if (GUI.Button(right, Words.T(NoWords), _button) || key < 0) Maps.MapDist.Decline();
        }
        finally { GUI.matrix = keep; }
#endif
    }

    /// <summary>A tick box drawn the way the rest of the window is. The whole line takes the click.</summary>
    private static bool Tick(Rect line, bool on, string words)
    {
        var box = new Rect(line.x, line.y + 5f, 16f, 16f);
        GUI.DrawTexture(box, _rule);
        GUI.DrawTexture(new Rect(box.x + 2f, box.y + 2f, 12f, 12f), on ? _gold : _panel);
        return GUI.Button(line, words, _tick) ? !on : on;
    }

    private static UpdateMode? Choice() => _automatic ? UpdateMode.Automatic : _off ? UpdateMode.Off : null;

    /// <summary>For the self test (<c>fakeoffer off</c>, <c>fakeclear</c>): "Don't check for updates" ticked or not, so its note can be pictured.</summary>
    internal static void TickOffForTest(bool on)
    {
        _off = on;
        if (on) _automatic = false;
    }

    private static UpdateMode Mode() => Plugin.Updates != null ? Plugin.Updates.Value : UpdateMode.Ask;

    /// <summary>A line for what the tick boxes changed, if they changed anything.</summary>
    private static string Future() => Mode() switch
    {
        UpdateMode.Automatic => "\n" + Words.T(FutureAutomatic),
        UpdateMode.Off => "\n" + Words.T(FutureOffNow()),
        _ => "",
    };

    private static void Styles()
    {
        // Made again in the new language's face when the game's language changes.
        if (_stylesFor != Words.Generation) { _title = null; _stylesFor = Words.Generation; }

        if (_title == null)
        {
            // A plain label to start from, so nothing brings the default grey box with it.
            var plain = new GUIStyle(GUI.skin.label) { font = GameFont() };
            _title = new GUIStyle(plain) { fontSize = 24, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = ModCanvas.Gold;
            _text = new GUIStyle(plain) { fontSize = 21, wordWrap = true };
            _text.normal.textColor = ModCanvas.Cream;
            _small = new GUIStyle(_text) { fontSize = 15, wordWrap = false };
            _small.normal.textColor = new Color(ModCanvas.Cream.r, ModCanvas.Cream.g, ModCanvas.Cream.b, 0.65f);

            _button = new GUIStyle(plain) { fontSize = 23, alignment = TextAnchor.MiddleCenter };
            _button.normal.textColor = ModCanvas.Cream;
            _button.hover.textColor = ModCanvas.Gold;
            _button.active.textColor = ModCanvas.Gold;

            _tick = new GUIStyle(plain) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
            _tick.padding.left = 24;
            _tick.normal.textColor = ModCanvas.Cream;
            _tick.hover.textColor = ModCanvas.Gold;
            _tick.active.textColor = ModCanvas.Gold;
        }

        // Made again if a scene change has thrown them away.
        if (_shade == null) _shade = Solid(new Color(0f, 0f, 0f, 0.72f));
        if (_panel == null) _panel = Solid(new Color(0.055f, 0.045f, 0.04f, 1f));
        if (_rule == null) _rule = Solid(ModCanvas.Cream);
        if (_gold == null) _gold = Solid(ModCanvas.Gold);
    }

    /// <summary>The game's own typeface, or nothing, which leaves Unity's default: the window matters more than its looks.</summary>
    private static Font GameFont()
    {
        try
        {
            var face = ModCanvas.FaceFor(Words.Now);
            if (face != null) return face.sourceFontFile;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[update] could not find the game's font: {e.Message}"); }
        return null;
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
