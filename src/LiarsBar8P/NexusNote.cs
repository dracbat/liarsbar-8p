#if NEXUS
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LiarsBar8P;

/// <summary>
/// The Nexus Mods download's note: this copy of the mod doesn't update itself, and the GitHub one
/// does. Only in the Nexus Mods build (built with -p:NexusBuild=true, which defines NEXUS); the GitHub
/// build has its updater instead (<see cref="AutoUpdate"/>) and none of this.
///
/// <b>Why.</b> Nexus Mods does not allow a mod to update itself, so that build leaves the updater out
/// and its players get each new version from its Nexus Mods page by hand. Everyone at a table needs
/// the same version, so they are told once, in the game, that this download stays as it is and that
/// the GitHub download updates itself, with its address and a button that opens it. The note only
/// tells: nothing here checks, downloads or installs anything, and nothing goes online unless the
/// player presses OPEN GITHUB, which hands the address to their own browser.
///
/// <b>When.</b> Once per installed version, on the main menu's own page only: no table, not hosting,
/// not connected or joining, nowhere near ranked or the Arena, and never over the settings screen,
/// Steam's connection panel, the ranked matchmaker, the changelog (which goes first), a preview or
/// their list, or the FULLY LOADED switch's question; then a few seconds for the menu to settle. Put
/// away with OK or OPEN GITHUB, it is remembered for this version in the mod's own storage
/// (nexus-note.txt under local app data, beside the block list, which no installer touches; never the
/// game's PlayerPrefs), and the next version says it once more. Anything that takes the player
/// off the main menu first puts it away unanswered, and it comes back once the menu has settled again.
/// Never in a copy of the loopback test harness, and never with FULLY LOADED switched off: the version
/// HUD that draws it is not there then.
///
/// <b>How it looks and listens.</b> Drawn with Unity's immediate GUI from the version HUD's OnGUI, as
/// the GitHub download's update window is (<see cref="UpdatePrompt"/>), in the game's own face for the
/// language, laid out for a 1080-line screen and scaled to the real one. Its height follows its words,
/// so a longer language takes more lines rather than losing any, and a button's words shrink to fit
/// it. While it is up the menu underneath hears nothing, held the update window's way
/// (<see cref="Hold"/>). Mouse: its two buttons, and the address itself. Keyboard: Enter is OPEN
/// GITHUB, Esc is OK. Pad: A is OPEN GITHUB and B is OK, read by their place on the pad
/// (<see cref="PreviewPad"/>). Nothing answers it in its first moment, so a press meant for the menu
/// as it came up opens no browser.
///
/// <b>A test copy never opens a browser.</b> With developer mode on (the test kit's copies always have
/// it) or in the loopback harness, OPEN GITHUB and the Mod Updates row on the FULLY LOADED tab log the
/// address they would open instead (<see cref="Open"/>). A developer copy with a role keeps a file of
/// its own, so a test never uses up the player's note; the test driver's <c>nexusnote</c> brings it
/// back and presses its buttons (<see cref="ForTest"/>).
///
/// If drawing it ever fails, it is put away for the session and the menu given back, with one line in
/// the log: a window nobody can close, over a menu nobody can use, would be far worse than none.
/// </summary>
internal static class NexusNote
{
    // ------------------------------------------------------------------ every word a player sees from this class

    private const string TitleWords = "THIS DOWNLOAD DOESN'T UPDATE ITSELF";
    private const string BodyWords = "You got FULLY LOADED from Nexus Mods, which doesn't allow mods to update themselves. " +
                                     "New versions are on the mod's Nexus Mods page.\nFor automatic updates, use the GitHub version instead:";
    private const string OpenWords = "OPEN GITHUB   (ENTER / A)";
    private const string OkWords = "OK   (ESC / B)";

    /// <summary>Every English key above, for the word check (<c>flset words</c>).</summary>
    internal static readonly string[] EveryWord = { TitleWords, BodyWords, OpenWords, OkWords };

    /// <summary>The address as the note and the tab's help write it: the same in every language.</summary>
    internal const string ShownLink = "github.com/dracbat/liarsbar-8p/releases";

    /// <summary>The page OPEN GITHUB opens: the newest release, where the download that updates itself is.</summary>
    internal const string Url = "https://github.com/dracbat/liarsbar-8p/releases/latest";

    // ------------------------------------------------------------------ timings and the window's shape, in 1080-line units

    /// <summary>On the main menu this long, all clear, before it comes up: the menu's own fade is over by then.</summary>
    private const float Settle = 3f;

    /// <summary>Nothing answers it for this long after it comes up.</summary>
    private const float Grace = 0.75f;

    /// <summary>How often the panels that are costly to look for are looked for, and the menus' input managers.</summary>
    private const float SlowEvery = 1f, LookEvery = 1f;

    // A little wider than the update window, for its buttons' longer words.
    private const float Width = 660f, Pad = 26f, TitleGap = 12f, LinkGap = 6f, LinkHeight = 30f, ButtonGap = 18f, ButtonHeight = 40f;
    private const int ButtonSize = 23, SmallestButton = 15;

    // ------------------------------------------------------------------ state

    private static bool _broken, _saidBroken, _answered, _saidUp, _saidSlowFailed, _quietFailed;
    private static float _readyAt = -1f, _shownAt, _nextSlow, _nextLook;
    private static string _slowWhy, _waiting;
    private static int _closedFrame = -10, _decidedFrame = -1, _polled = -1, _key;
    private static bool _decided;
    private static KeyCode _testKey = KeyCode.None;

    // The menu held under it (Hold): event systems switched off, and the menus' input managers.
    private static readonly List<EventSystem> _paused = new();
    private static readonly List<Behaviour> _quieted = new();
    private static int _inputsHeld, _padsHeld;

    // The look, made again in the new language's face when the language changes, and the layout from it.
    private static GUIStyle _title, _text, _link, _open, _ok;
    private static Texture2D _shade, _panel, _rule;
    private static int _stylesFor = -1, _laidFor = -1;
    private static float _titleH, _titleLineH, _bodyH, _height;
    private static bool _openFits, _okFits, _linkFits;

    /// <summary>Whether the note was up this frame, so the HUD puts it in front of everything and offers it the clicks first.</summary>
    internal static bool Showing { get; private set; }

    /// <summary>A copy that never opens a browser: developer mode (every test kit copy) or the loopback harness.</summary>
    private static bool TestCopy => Dev.Enabled || Loopback.Requested;

    // ------------------------------------------------------------------ drawing

    /// <summary>From <see cref="VersionHud"/>'s OnGUI, for every GUI event, after the update window. Never throws.</summary>
    internal static void Draw()
    {
        try
        {
            bool show = ShowNow();
            // Held a frame longer than it is up: the key that put it away reaches nothing underneath.
            Hold(show || Time.frameCount <= _closedFrame + 1);
            if (show && !Showing) Up();
            else if (!show && Showing) Plugin.Log.LogInfo($"[nexusnote] put away unanswered: {_waiting ?? "the main menu is gone"} - it comes back when the main menu settles");
            Showing = show;
            if (!show) return;
            DrawWindow(Time.unscaledTime);
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Up()
    {
        _shownAt = Time.unscaledTime;
        if (_saidUp) { Plugin.Log.LogInfo("[nexusnote] the note is up again at the main menu"); return; }
        _saidUp = true;
        Plugin.Log.LogInfo($"[nexusnote] the note is up at the main menu (v{Plugin.Version}, language {Words.Now}, file {Name})");
    }

    /// <summary>Whether it is up this frame: asked once a frame, as the GUI is drawn several times a frame.</summary>
    private static bool ShowNow()
    {
        int frame = Time.frameCount;
        if (frame == _decidedFrame) return _decided;
        _decidedFrame = frame;

        float now = Time.unscaledTime;
        string why = Why(now);
        _waiting = why;
        if (why != null)
        {
            _readyAt = -1f;
            return _decided = false;
        }
        if (Showing) return _decided = true;

        if (_readyAt < 0f) _readyAt = now + Settle;
        if (now < _readyAt) return _decided = false;

        // The panels once more, fresh, at the moment it would come up.
        _nextSlow = 0f;
        why = Slow(now);
        _waiting = why;
        if (why != null)
        {
            _readyAt = -1f;
            return _decided = false;
        }
        return _decided = true;
    }

    /// <summary>Why it is not up now, or null when it may be. In order: whether it is due at all, then where the player is.</summary>
    private static string Why(float now)
    {
        if (_broken) return "it failed earlier this session";
        if (_answered) return "it was put away this session";
        if (Seen() == Plugin.Version) return $"it was put away for v{Plugin.Version} already";
        if (Loopback.Requested) return "a copy of the loopback test harness";
        if (NetworkServer.active || NetworkClient.active) return "a connection is running";
        if (FullyLoadedSwitch.Menu() == null) return "not on the main menu's own page";

        string guard;
        try { guard = Guards(); }
        catch (Exception e) { guard = $"unsure where the player is ({e.GetType().Name})"; }
        if (guard != null) return guard;

        if (UpdatePrompt.Showing) return "the update window is up";
        if (WhatsNew.Pending || WhatsNew.Holding) return "the changelog is up or still to come";
        if (PreviewHub.Holding) return "the previews are up";
        if (FullyLoadedSwitch.Offering) return "the FULLY LOADED switch is asking something";
        return Showing ? null : Slow(now);
    }

    /// <summary>A table, a join under way, ranked or the Arena. Apart, as it names the game's classes: a renamed one fails here, inside the caller's try.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Guards()
    {
        if (Manager.Instance != null) return "a table is up";
        var list = LobbyListManager.instance;
        if (list != null && list.ConnectingScreen != null && list.ConnectingScreen.activeInHierarchy) return "the game is joining a lobby";
        bool near, arena;
        try { near = RankedGuard.Near; } catch { near = true; }
        if (near) return "ranked is near";
        try { arena = ArenaGuard.InArena; } catch { arena = true; }
        return arena ? "the Arena is up" : null;
    }

    /// <summary>
    /// Once a second: the screens that come up over the main menu's own page, which are costly to look
    /// for. If they cannot be looked for on this version of the game, the note may come up over one,
    /// which is better than never; said once.
    /// </summary>
    private static string Slow(float now)
    {
        if (now < _nextSlow) return _slowWhy;
        _nextSlow = now + SlowEvery;
        try { _slowWhy = Panels(); }
        catch (Exception e)
        {
            _slowWhy = null;
            if (!_saidSlowFailed)
            {
                _saidSlowFailed = true;
                Plugin.Log.LogWarning($"[nexusnote] the settings screen and Steam's panels cannot be looked for on this game version ({e.GetType().Name}) - the note may come up over one");
            }
        }
        return _slowWhy;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Panels()
    {
        if (UnityEngine.Object.FindObjectOfType<SettingsMenu>() != null) return "the settings screen is open";
        if (UnityEngine.Object.FindObjectOfType<SteamConnectionGate>() != null) return "the game's Steam connection panel is up";
        if (UnityEngine.Object.FindObjectOfType<MatchmakerTicketer>() != null) return "the ranked matchmaker is up";
        return null;
    }

    private static void DrawWindow(float now)
    {
        Styles();
        Lay();

        // Laid out for a 1080-line screen and scaled to the real one, as the update window is, so it
        // reads the same on a Steam Deck as on a 4K monitor. The scaling applies to the clicks as well.
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 3f);
        var keep = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        try
        {
            float sw = Screen.width / scale, sh = Screen.height / scale;
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), _shade);

            float h = _height;
            float x = Mathf.Round((sw - Width) / 2f), y = Mathf.Round(Mathf.Max(0f, (sh - h) / 2f));
            GUI.DrawTexture(new Rect(x, y, Width, h), _panel);
            GUI.DrawTexture(new Rect(x, y, Width, 2f), _rule);
            GUI.DrawTexture(new Rect(x, y + h - 2f, Width, 2f), _rule);

            float cx = x + Pad, cw = Width - 2f * Pad, cy = y + Pad;
            GUI.Label(new Rect(cx, cy, cw, _titleH), Words.T(TitleWords), _title);
            cy += _titleH + TitleGap;
            GUI.Label(new Rect(cx, cy, cw, _bodyH), Words.T(BodyWords), _text);
            cy += _bodyH + LinkGap;
            bool link = GUI.Button(new Rect(cx, cy, cw, LinkHeight), ShownLink, _link);
            cy += LinkHeight + ButtonGap;

            bool open = GUI.Button(new Rect(cx, cy, cw / 2f - 8f, ButtonHeight), Words.T(OpenWords), _open);
            bool ok = GUI.Button(new Rect(cx + cw / 2f + 8f, cy, cw / 2f - 8f, ButtonHeight), Words.T(OkWords), _ok);

            if (now - _shownAt < Grace) return;
            int key = Key();
            if (open || link || key > 0) Answer(true, open ? "OPEN GITHUB" : link ? "the address" : KeyName());
            else if (ok || key < 0) Answer(false, ok ? "OK" : KeyName());
        }
        finally { GUI.matrix = keep; }
    }

    /// <summary>
    /// OPEN GITHUB (1) or OK (-1) from the keyboard or a pad this frame, or 0: Enter or A, Esc or B.
    /// Read once a frame, as the GUI is drawn several times a frame and each must see the same answer.
    /// A key the test driver put in counts as pressed this frame (<see cref="ForTest"/>).
    /// </summary>
    private static int Key()
    {
        if (_polled == Time.frameCount) return _key;
        _polled = Time.frameCount;
        string by = _testKey != KeyCode.None ? "the test driver's " : "";
        if (Down(KeyCode.Return) || Down(KeyCode.KeypadEnter)) { _key = 1; _keyName = by + "Enter"; }
        else if (PadDown(KeyCode.JoystickButton0)) { _key = 1; _keyName = by + "pad A"; }
        else if (Down(KeyCode.Escape)) { _key = -1; _keyName = by + "Esc"; }
        else if (PadDown(KeyCode.JoystickButton1)) { _key = -1; _keyName = by + "pad B"; }
        else { _key = 0; _keyName = null; }
        _testKey = KeyCode.None;
        return _key;
    }

    /// <summary>Which key or pad button answered the note this frame, for the log.</summary>
    private static string _keyName;
    private static string KeyName() => _keyName ?? "a key";

    private static bool Down(KeyCode key) => _testKey == key || Input.GetKeyDown(key);

    /// <summary>A pad's button by its Xbox number, read at its place on whatever pad the game knows (A the bottom one, B the right).</summary>
    private static bool PadDown(KeyCode xbox) => _testKey == xbox || PreviewPad.Down(xbox);

    private static string Said(KeyCode key) => key switch
    {
        KeyCode.Return => "Enter",
        KeyCode.Escape => "Esc",
        KeyCode.JoystickButton0 => "pad A",
        KeyCode.JoystickButton1 => "pad B",
        _ => key.ToString(),
    };

    /// <summary>The note answered: the GitHub releases page opened first if asked for, then put away and remembered for this version.</summary>
    private static void Answer(bool openPage, string how)
    {
        if (_answered) return;
        _answered = true;
        _closedFrame = Time.frameCount;
        _decidedFrame = -1;   // asked again, so this frame's later passes draw nothing
        Showing = false;

        if (openPage) Open($"the note, {how}");
        bool kept = Remember(Plugin.Version);
        Plugin.Log.LogInfo($"[nexusnote] put away with {how}{(openPage ? ", after the GitHub releases page" : "")} - " +
                           (kept ? $"not shown again for v{Plugin.Version}" : "it could not be remembered, so it comes again at the next start"));
    }

    /// <summary>
    /// The GitHub releases page in the player's own browser: the note's OPEN GITHUB, its address, and the
    /// Mod Updates row on the FULLY LOADED tab. A test copy only says so (<see cref="TestCopy"/>), so a
    /// test never opens a browser on the screen of the PC it runs on.
    /// </summary>
    internal static void Open(string from)
    {
        if (TestCopy)
        {
            Plugin.Log.LogInfo($"[nexusnote] would open {Url} ({from}) - a test copy never opens a browser");
            return;
        }
        try
        {
            Application.OpenURL(Url);
            Plugin.Log.LogInfo($"[nexusnote] opened {Url} in the browser ({from})");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[nexusnote] could not open the GitHub releases page ({from}: {e.GetType().Name}) - its address is {ShownLink}"); }
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        Showing = false;
        _closedFrame = -10;
        try { Hold(false); } catch { }
        if (_saidBroken) return;
        _saidBroken = true;
        Plugin.Log.LogWarning($"[nexusnote] the note failed and has been put away for this session ({e.GetType().Name}: {e.Message})");
    }

    // ------------------------------------------------------------------ the menu underneath

    /// <summary>
    /// While the note is up, the menu underneath hears nothing; it is all back the moment it goes,
    /// the GitHub download's update window's way. The event system goes off, so no click reaches a
    /// button of the menu's under the note, which draws itself and reads its keys and the pad straight
    /// from Unity's input. Before it, every UIInputManager (a menu canvas's own Submit, Navigate and
    /// Cancel) and every GamepadManager (the menu's pad buttons, read with no event system at all) goes
    /// off too: a UIInputManager copies the event system's selection every frame unchecked, so with
    /// the event system off and it on, the game threw every frame, and the keys of both reached the
    /// menu under the window. Each comes back as it was, after the event system, so none runs a frame
    /// without one. They are looked for whenever a new event system turns up and once a second
    /// besides; if they cannot be on this version of the game, the event system is held alone. The
    /// update window's own hold (UpdatePrompt.Hold), kept apart so that window is left as it is.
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
                Plugin.Log.LogInfo($"[nexusnote] the menu under the note is held: {_paused.Count} event system(s) off, " +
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
        Plugin.Log.LogInfo($"[nexusnote] the menu under the note is back ({back} event system(s), {parts} input and pad manager(s))");
    }

    /// <summary>The menus' input managers that are still on, switched off and kept to be switched back on. Never throws.</summary>
    private static void QuietMenus()
    {
        if (_quietFailed) return;
        try { QuietAll(); }
        catch (Exception e)
        {
            _quietFailed = true;
            Plugin.Log.LogWarning($"[nexusnote] the menus' own keys could not be held under the note ({e.GetType().Name}) - its event system still is");
        }
    }

    /// <summary>Apart from <see cref="QuietMenus"/>, so that a game update that renames either class fails this call, inside its try.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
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

    // ------------------------------------------------------------------ the look

    private static void Styles()
    {
        // Made again in the new language's face when the game's language changes.
        if (_stylesFor != Words.Generation) { _title = null; _stylesFor = Words.Generation; }

        if (_title == null)
        {
            // A plain label to start from, so nothing brings the default grey box with it.
            var plain = new GUIStyle(GUI.skin.label) { font = GameFont() };
            _title = new GUIStyle(plain) { fontSize = 24, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = ModCanvas.Gold;
            _text = new GUIStyle(plain) { fontSize = 21, wordWrap = true };
            _text.normal.textColor = ModCanvas.Cream;

            // The address: gold, and cream under the pointer, as the buttons light.
            _link = new GUIStyle(plain) { fontSize = 21, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            _link.normal.textColor = ModCanvas.Gold;
            _link.hover.textColor = ModCanvas.Cream;
            _link.active.textColor = ModCanvas.Cream;

            _open = ButtonStyle(plain);
            _ok = ButtonStyle(plain);
            _laidFor = -1;
        }

        // Made again if a scene change has thrown them away.
        if (_shade == null) _shade = Solid(new Color(0f, 0f, 0f, 0.72f));
        if (_panel == null) _panel = Solid(new Color(0.055f, 0.045f, 0.04f, 1f));
        if (_rule == null) _rule = Solid(ModCanvas.Cream);
    }

    private static GUIStyle ButtonStyle(GUIStyle plain)
    {
        var style = new GUIStyle(plain) { fontSize = ButtonSize, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        style.normal.textColor = ModCanvas.Cream;
        style.hover.textColor = ModCanvas.Gold;
        style.active.textColor = ModCanvas.Gold;
        return style;
    }

    /// <summary>
    /// The heights of the title and the words for this language, and the buttons' words shrunk until
    /// both fit, once per language: the window grows with its words rather than cut any, and its two
    /// buttons keep one size.
    /// </summary>
    private static void Lay()
    {
        if (_laidFor == _stylesFor) return;
        _laidFor = _stylesFor;

        float cw = Width - 2f * Pad;
        _titleH = Mathf.Max(34f, Mathf.Ceil(_title.CalcHeight(new GUIContent(Words.T(TitleWords)), cw)));
        // One line of the title, measured on its own first letter so the language's own font sets it:
        // the game's fonts make a line about 42 units high, more than the 34 kept for it, so only this
        // tells the fit report whether the title wrapped.
        string title = Words.T(TitleWords);
        string letter = title.Length > 0 && !char.IsSurrogate(title[0]) ? title.Substring(0, 1) : "A";
        _titleLineH = Mathf.Max(34f, Mathf.Ceil(_title.CalcHeight(new GUIContent(letter), cw)));
        _bodyH = Mathf.Ceil(_text.CalcHeight(new GUIContent(Words.T(BodyWords)), cw)) + 4f;
        float room = cw / 2f - 8f - 12f;
        int size = Math.Min(Largest(_open, Words.T(OpenWords), room), Largest(_ok, Words.T(OkWords), room));
        _open.fontSize = _ok.fontSize = size;
        _openFits = _open.CalcSize(new GUIContent(Words.T(OpenWords))).x <= room;
        _okFits = _ok.CalcSize(new GUIContent(Words.T(OkWords))).x <= room;
        _linkFits = _link.CalcSize(new GUIContent(ShownLink)).x <= cw;
        _height = Pad + _titleH + TitleGap + _bodyH + LinkGap + LinkHeight + ButtonGap + ButtonHeight + Pad;
    }

    /// <summary>The largest size, a point at a time from <see cref="ButtonSize"/> down to <see cref="SmallestButton"/>, at which a button's words fit.</summary>
    private static int Largest(GUIStyle style, string words, float room)
    {
        var content = new GUIContent(words);
        int size = ButtonSize;
        style.fontSize = size;
        while (size > SmallestButton && style.CalcSize(content).x > room) style.fontSize = --size;
        return size;
    }

    /// <summary>The game's own typeface, or nothing, which leaves Unity's default: the note matters more than its looks.</summary>
    private static Font GameFont()
    {
        try
        {
            var face = ModCanvas.FaceFor(Words.Now);
            if (face != null) return face.sourceFontFile;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[nexusnote] could not find the game's font: {e.GetType().Name}"); }
        return null;
    }

    private static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    // ------------------------------------------------------------------ the mod's own storage

    private const string Folder = "LiarsBar8P";
    private const string FileName = "nexus-note.txt";
    private const string ShownKey = "shown";

    private static bool _loaded, _ownFile;
    private static string _seen, _path;

    /// <summary>The file's name alone, for the log: its folder holds the user's name.</summary>
    private static string Name => Path.GetFileName(PathOf());

    /// <summary>The version whose note was put away, read once from the file, or null.</summary>
    private static string Seen()
    {
        if (_loaded) return _seen;
        _loaded = true;
        try
        {
            string path = PathOf();
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path))
                {
                    int at = line.IndexOf('=');
                    if (at > 0 && line.Substring(0, at).Trim() == ShownKey) _seen = line.Substring(at + 1).Trim();
                }
            Plugin.Log.LogInfo($"[nexusnote] {Name}: put away for {(string.IsNullOrEmpty(_seen) ? "no version yet" : "v" + _seen)}, " +
                               $"running v{Plugin.Version} - {(_seen == Plugin.Version ? "nothing to show" : "the note is due at the main menu")}");
        }
        catch (Exception e)
        {
            _seen = null;
            Plugin.Log.LogWarning($"[nexusnote] could not read {Name} ({e.GetType().Name}) - the note comes up at the main menu");
        }
        return _seen;
    }

    /// <summary>This version's note put away, in the file, through a temporary file and a replace as the block list is saved. Whether it was written.</summary>
    private static bool Remember(string version)
    {
        Seen();
        _seen = version;   // this session at least, whatever the disk says
        try
        {
            string path = PathOf();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllLines(temp, new[] { $"{ShownKey}={version}" });
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[nexusnote] could not save {Name} ({e.GetType().Name})");
            return false;
        }
    }

    /// <summary>The player's file, or with developer mode and a role a file of the copy's own, as the block list and the display choice do it.</summary>
    private static string PathOf()
    {
        if (_path != null) return _path;

        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder);
        string role = null;
        try { role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE"); }
        catch { }

        _ownFile = Dev.Enabled && !string.IsNullOrEmpty(role) && role.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        _path = Path.Combine(root, _ownFile ? $"nexus-note-{role}.txt" : FileName);
        return _path;
    }

    // ------------------------------------------------------------------ the test driver

    /// <summary>
    /// "nexusnote ...", for the test driver (developer copies only, through the kit's driver): state,
    /// reset (this copy's own file only: the note is due again), open, ok and link (the note's OPEN
    /// GITHUB, OK and address, as their clicks), key enter|esc|a|b (that key or pad button, as pressed),
    /// fit. Output is keys, sizes, counts and the file's name only, never the words on the screen.
    /// </summary>
    internal static string ForTest(string line)
    {
        try { return Test((line ?? "").Trim()); }
        catch (Exception e) { return $"failed: {e.GetType().Name}: {e.Message}"; }
    }

    private static string Test(string line)
    {
        string what = line, rest = "";
        int space = line.IndexOf(' ');
        if (space > 0) { what = line.Substring(0, space); rest = line.Substring(space + 1).Trim(); }

        switch (what)
        {
            case "state": return State();
            case "reset": return Reset();
            case "open": return Press(true, "the test driver's OPEN GITHUB click");
            case "link": return Press(true, "the test driver's click on the address");
            case "ok": return Press(false, "the test driver's OK click");
            case "key": return PutKey(rest);
            case "fit": return Fit();
        }
        return "nexusnote state | reset | open | ok | link | key enter|esc|a|b | fit";
    }

    private static string State()
    {
        Seen();
        string held = _paused.Count + _quieted.Count == 0 ? "nothing held"
            : $"{_paused.Count} event system(s) off, {_inputsHeld} menu input manager(s) and {_padsHeld} pad manager(s) off";
        return $"state: Nexus Mods build v{Plugin.Version}; file {Name} ({(_ownFile ? "this copy's own" : "the player's")}), " +
               $"put away for {(string.IsNullOrEmpty(_seen) ? "none" : "v" + _seen)}; answered this session {_answered}, failed {_broken}; " +
               $"showing {Showing}{(Showing ? $" for {Time.unscaledTime - _shownAt:0.0} s" : "")}; " +
               $"waiting: {(Showing ? "no" : _waiting ?? (_readyAt >= 0f ? $"settling, {Mathf.Max(0f, _readyAt - Time.unscaledTime):0.0} s left" : "not asked yet"))}; " +
               $"menu {held}; language {Words.Now}; a browser opens: {(TestCopy ? "no, a test copy" : "yes")}";
    }

    /// <summary>This copy's own file forgotten, so the note is due again at the main menu. Never the player's file.</summary>
    private static string Reset()
    {
        PathOf();
        if (!_ownFile) return "reset refused: this copy keeps the player's own file, which a test never touches (a developer copy with a role keeps its own)";
        try { if (File.Exists(_path)) File.Delete(_path); }
        catch (Exception e) { return $"reset: {Name} could not be deleted ({e.GetType().Name})"; }
        _loaded = true;
        _seen = null;
        _answered = false;
        _broken = false;
        _saidBroken = false;
        _readyAt = -1f;
        _decidedFrame = -1;
        return $"reset: {Name} forgotten - the note is due at the main menu, {Settle:0} s after it is clear";
    }

    /// <summary>One of the note's buttons, as its click would press it.</summary>
    private static string Press(bool openPage, string how)
    {
        if (!Showing) return $"not up ({_waiting ?? "not asked yet"})";
        if (Time.unscaledTime - _shownAt < Grace) return $"refused: up for under {Grace:0.##} s, when nothing answers it";
        Answer(openPage, how);
        return $"pressed: {how}; {State()}";
    }

    /// <summary>"key enter|esc|a|b": that key or pad button counts as pressed in the note's next frame, through its own reading.</summary>
    private static string PutKey(string rest)
    {
        var key = rest.ToLowerInvariant() switch
        {
            "enter" => KeyCode.Return,
            "esc" => KeyCode.Escape,
            "a" => KeyCode.JoystickButton0,
            "b" => KeyCode.JoystickButton1,
            _ => KeyCode.None,
        };
        if (key == KeyCode.None) return "key enter|esc|a|b";
        if (!Showing) return $"key {rest}: not up ({_waiting ?? "not asked yet"})";
        if (Time.unscaledTime - _shownAt < Grace) return $"key {rest} refused: up for under {Grace:0.##} s, when nothing answers it";
        _testKey = key;
        _polled = -1;
        return $"key {rest}: {Said(key)} counts as pressed in the note's next frame";
    }

    /// <summary>"fit": the note's layout in the language now, as the last frame it was up laid it out. It must be up.</summary>
    private static string Fit()
    {
        if (!Showing || _laidFor != Words.Generation || _title == null) return $"fit: bring the note up first ({_waiting ?? "not asked yet"}), in the language to check";
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 3f);
        float room = Screen.height / scale;
        bool fits = _openFits && _okFits && _linkFits && _height <= room;
        return $"fit in {Words.Now}: title {_titleH:0} units high ({(_titleH > _titleLineH * 1.5f ? "more than one line" : "one line")}), words {_bodyH:0} high, " +
               $"OPEN GITHUB at {_open.fontSize} of {ButtonSize} pt {(_openFits ? "fits" : "DOES NOT FIT")}, OK at {_ok.fontSize} pt {(_okFits ? "fits" : "DOES NOT FIT")}, " +
               $"the address {(_linkFits ? "fits" : "DOES NOT FIT")}, window {Width:0}x{_height:0} of {Screen.width / scale:0}x{room:0}: " +
               (fits ? "everything fits" : "SOMETHING DOES NOT FIT");
    }
}
#endif
