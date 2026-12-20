using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using Mirror;
using TMPro;
using Town;
using Town.Piano;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The developers' piano, built on the main menu for <see cref="PianoPreview"/>, and everything it
/// needs that their game would have given it.
///
/// <b>What is built.</b> Their piano (TownPiano) and its screens (TownPianoUi) as components on one
/// root object of the preview's own, both switched off so Unity never runs them by itself: the
/// piano's own Update would ask the network whether it is the server or a client, which needs a
/// connection it never gets. The preview calls the piano's client frame and the screens' late
/// frame itself (<see cref="Frame"/>, <see cref="Late"/>). Their own start (OnStartClient) does the
/// rest: the synthesized piano, its voices on the game's mixer, and every screen, built in code by
/// the developers' own layout. No asset of theirs is shipped or loaded from anywhere but this copy
/// of the game: the fonts are the game's, the sprites the piano draws itself.
///
/// <b>The stand-in at the bench.</b> Their piano and screens only show and play for the player
/// sitting at the piano's seat (TownAvatar.Local, seated at seat 11, whose network id is the
/// pianist's). A town character of the preview's own stands in: a switched-off object that never
/// wakes (no Awake, no network, no camera, no body), with a network identity that was never spawned,
/// so its id is 0, the pianist's id here. It is the local player only for the length of the
/// piano's and the screens' own calls and nobody else's: TownAvatar.Local is null again before the
/// preview's frame ends, so nothing else in the game ever sees a town player.
///
/// <b>The server.</b> The five things a pianist asks the town server for (a song, a stop, a
/// continue, free play on and off) and the two reports it sends (judged notes, played keys) are
/// answered here instead (<see cref="PianoServer"/>, the server's own rules in
/// <c>PianoRig.Server.cs</c>), with no coins, no prize and nothing sent. With no connection Mirror
/// would refuse to send them anyway; these make sure nothing ever tries.
///
/// <b>On the window.</b> The screens' canvas is a canvas of its own over the window's backing
/// (<see cref="PreviewWindow.OwnCanvasOrder"/>), and its screens are drawn smaller, whole, inside
/// the window's content, so the window's name and way out never cover them (<see cref="Fit"/>).
/// The piano's sounds are flat (2D) on the game's own Piano, Music and Interface groups, so the
/// player's volumes apply; the menu's radio pauses while the piano is open.
/// </summary>
internal sealed partial class PianoRig
{
    private const string BoldFace = "Fonts & Materials/Oswald Bold SDF";
    private const string RegularFace = "Fonts & Materials/Oswald Regular SDF";

    /// <summary>The face the developers' screens name for their titles and big numbers, loaded on the main menu.</summary>
    private const string DisplayFace = "Agenda One Extra Bold SDF";

    /// <summary>The game's mixer groups, by name (<see cref="PreviewSound.Group"/>).</summary>
    private const string MusicGroup = "Music", InterfaceGroup = "Interface", PianoGroup = "Piano";

    /// <summary>The game's exposed music volume on its mixer, in decibels: at its lowest the piano is silent.</summary>
    private const string MusicVolume = "MusicVolume";

    private const float MusicHintSeconds = 10f;

    // ------------------------------------------------------------------ what the patches and the settings reader ask

    /// <summary>The rig of the piano that is open, or null.</summary>
    internal static PianoRig Current { get; private set; }

    /// <summary>
    /// The preview's own piano, kept after it closes: anything still asked of it (a click in the
    /// frame it closed) is answered with nothing. On this game build no other piano can exist.
    /// </summary>
    private static IntPtr _ownPiano;

    /// <summary>Where the piano's settings are kept while it is open (the mod's own storage), or null.</summary>
    internal static PreviewStore Settings { get; private set; }

    /// <summary>Settings the piano read from the mod's storage this time, for the log.</summary>
    internal static int SettingsRead;

    private static float _nextLook;
    private static string _missing, _code;

    // ------------------------------------------------------------------ this open

    private readonly PreviewWindow _window;
    private GameObject _root;
    private TownPiano _piano;
    private TownPianoUi _ui;
    private TownAvatar _pianist;
    private Canvas _canvas;
    private RectTransform _fit;
    private PianoDress _dress;
    private PianoBot _bot;
    private float _openedAt, _hintUntil = -1f;
    private int _flat;
    private bool _built, _readySaid, _midiWas, _freeWas;

    private int _fitW = -1, _fitH = -1;
    private float _fitFactor = -1f, _fitScale = 1f;
    private Rect _fitRoom;

    private PianoRig(PreviewWindow window) { _window = window; }

    /// <summary>A rig for this window, nothing built yet.</summary>
    internal static PianoRig Make(PreviewWindow window) => new(window);

    /// <summary>The piano's objects are all still there (a scene change takes them with the menu).</summary>
    private bool Up => _root != null && _piano != null && _ui != null;

    // ------------------------------------------------------------------ before opening

    /// <summary>
    /// Whether the piano can open on this copy now, and why not: cheap, as the hub asks it once a
    /// second. The piano's code must be in this game, and the fonts and the mixer groups it needs
    /// must be loaded. The code is looked for once, by its classes alone, so that nothing of it
    /// runs (its static set-up included) for a player who never opens it; the fonts and groups at
    /// most every few seconds, and once found the mod keeps them.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CanOpen(out string why)
    {
        _code ??= Code() ?? "";
        if (_code.Length > 0)
        {
            why = _code;
            return false;
        }

        float now = Time.unscaledTime;
        if (now >= _nextLook)
        {
            _nextLook = now + (_missing == null ? 5f : 15f);
            _missing = Missing();
        }
        why = _missing;
        return why == null;
    }

    /// <summary>
    /// Why the piano's code cannot be used in this game, or null: each class the preview builds or
    /// asks must be there in the game itself. Each is asked for by its name in the game's own tables,
    /// which runs none of their code.
    /// </summary>
    private static string Code()
    {
        if (!Named(TownSpace, "TownPiano") || !Named(PianoSpace, "TownPianoUi") || !Named(TownSpace, "TownAvatar") ||
            !Named(PianoSpace, "PianoAudio") || !Named(PianoSpace, "PianoRun") || !Named(PianoSpace, "PianoFreePlay") ||
            !Named(PianoSpace, "PianoSynth") || !Named(PianoSpace, "PianoSongBook") || !Named(PianoSpace, "PianoScoring") || !Named(PianoSpace, "PianoMidiInput"))
            return "the developers' piano code is not in this copy of the game";
        return null;
    }

    private const string TownSpace = "Town", PianoSpace = "Town.Piano";

    /// <summary>
    /// One of the piano's classes is in the game: asked by its name, which runs nothing of it. Never
    /// through the interop's own type for it (its class pointer store included): touching most of
    /// those types has the game set the class up at once, unchecked, static set-up and all (the
    /// screens' and free play's here), which is for the first opening, not for every player who sees
    /// the main menu; and a class a later build lacked would take the game down there instead of
    /// keeping the piano shut.
    /// </summary>
    private static bool Named(string space, string name) => IL2CPP.GetIl2CppClass("Assembly-CSharp.dll", space, name) != IntPtr.Zero;

    /// <summary>What the piano needs from the game and cannot be found, or null when all is there.</summary>
    private static string Missing()
    {
        if (ModCanvas.Load(BoldFace) == null && ModCanvas.GameFont() == null) return "the game's own font is not loaded";
        if (PreviewSound.Group(MusicGroup) == null) return "the game's music mixer group is not loaded, so the piano could not keep to the player's volume";
        if (PreviewSound.Group(InterfaceGroup) == null) return "the game's interface mixer group is not loaded, so the piano's clicks could not keep to the player's volume";
        return null;
    }

    // ------------------------------------------------------------------ opening

    /// <summary>
    /// The piano up in the window. Null when it is, or why it cannot run here, with nothing built.
    /// Throws if the developers' own code fails while it is built: the hub then closes the window
    /// (<see cref="Close"/> undoes whatever was built) and keeps the preview off for the session.
    /// </summary>
    internal string Build()
    {
        // What the piano plays through and is written in, the game's own, or it does not open.
        string missing = Missing();
        if (missing != null) return missing;
        var music = PreviewSound.Group(MusicGroup);
        var clicks = PreviewSound.Group(InterfaceGroup);
        var own = PreviewSound.Group(PianoGroup);   // the piano's own group under Music; Music where a game has none
        var bold = ModCanvas.Load(BoldFace) ?? ModCanvas.GameFont();
        var regular = ModCanvas.Load(RegularFace) ?? bold;
        var display = Display() ?? bold;

        // The day the developers' own piano is loaded, theirs is the piano: the preview stands aside.
        var loaded = TownPiano.Instance;
        if (loaded != null && loaded.Pointer != _ownPiano) return "a piano of the developers' own is loaded in this game, so the preview stands aside";

        // From here the piano's settings come from, and go to, the mod's own storage.
        Current = this;
        Settings = _window.Store;
        SettingsRead = 0;
        _openedAt = Time.unscaledTime;

        // One root for everything, asleep until it is all in place.
        _built = true;
        _root = new GameObject("LB8P_PianoPreview");
        _root.SetActive(false);
        _window.Own(_root);

        _piano = _root.AddComponent<TownPiano>();
        _ownPiano = _piano.Pointer;
        _piano.enabled = false;      // its Update asks the network who it is; the preview calls its client frame itself
        _piano.useSamples = false;   // the recorded grand piano is not in the game: the synthesized one plays
        _piano.samples = null;
        _piano.songLibrary = null;   // no recorded songs either: the three the game composes in its code
        _piano.guitar = null;        // no musician on a stage to fade out; the menu's radio pauses instead
        _piano.soundPoint = _root.transform;
        _piano.musicBus = music;
        _piano.pianoBus = own ?? music;
        _piano.interfaceBus = clicks;

        var screens = new GameObject("PianoUi");
        screens.transform.SetParent(_root.transform, false);
        _ui = screens.AddComponent<TownPianoUi>();
        _ui.enabled = false;         // its LateUpdate runs from Late, with the stand-in seated
        _ui.bodyFont = bold;
        _ui.titleFont = bold;
        _ui.lightFont = regular;
        _ui.displayFont = display;
        _ui.sortingOrder = PreviewWindow.OwnCanvasOrder;
        _ui.coinSprite = null;       // no coins here: their pictures are switched off (PianoDress)
        _ui.keyE = null;             // the games' E key picture is not loaded on the menu; the hint reads without it
        _piano.ui = _ui;

        // The stand-in at the bench: never woken, never spawned, id 0, seated at the piano's seat.
        var seat = new GameObject("Pianist");
        seat.SetActive(false);
        seat.transform.SetParent(_root.transform, false);
        var identity = seat.AddComponent<NetworkIdentity>();
        _pianist = seat.AddComponent<TownAvatar>();
        _pianist._netIdentity_k__BackingField = identity;
        var shown = _pianist._Shown_k__BackingField;
        shown.SeatSlot = (byte)(_piano.seat + 1);
        shown.SitPhase = TownSitPhase.Seated;
        _pianist._Shown_k__BackingField = shown;

        // Awake (the song book, the bench, which is not there), then the developers' own start:
        // the synthesized piano starts rendering its 88 keys on worker threads, the voices go on the
        // mixer, and the screens are built.
        _root.SetActive(true);
        _piano.OnStartClient();

        var root = _ui.root;
        _canvas = root != null ? root.GetComponent<Canvas>() : null;
        if (_canvas == null || !_ui.LayoutBuilt) throw new InvalidOperationException("the developers' piano built no screens");
        _canvas.sortingOrder = PreviewWindow.OwnCanvasOrder;

        _flat = Flatten();
        _fit = Wrap(root);
        int quiet = Unselectable(root);
        _dress = PianoDress.Find(_ui, root);

        _window.HushMenuMusic();
        _window.PadLeave = PreviewWindow.PadKey.Start;   // a pad's B is the piano's own way back
        bool silent = MusicIsOff(music);
        if (silent)
        {
            _window.SetHint(PianoWords.MusicOff);
            _hintUntil = Time.unscaledTime + MusicHintSeconds;
        }
        else _window.SetHint(PianoWords.Back);

        Plugin.Log.LogInfo($"[preview] piano: open - the developers' screens on the window, the synthesized piano, " +
                           $"{SongCount()} composed song(s); faces {Name(bold)} / {Name(regular)} / {Name(display)}; " +
                           $"groups {(own != null ? PianoGroup : MusicGroup)} and {InterfaceGroup}, {_flat} sound source(s) made flat; " +
                           $"{quiet} button(s) kept out of the menu's selection; {_dress.Found}" +
                           (silent ? "; the game's music volume is off, so the piano is silent until it is turned up" : ""));
        return null;
    }

    /// <summary>The developers' display face, if this menu has it loaded: their screens name it for titles and big numbers.</summary>
    private static TMP_FontAsset Display()
    {
        try
        {
            foreach (var any in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<TMP_FontAsset>()))
            {
                var face = any != null ? any.TryCast<TMP_FontAsset>() : null;
                if (face != null && face.name != null && face.name.StartsWith(DisplayFace, StringComparison.Ordinal)) return face;
            }
        }
        catch (Exception e) { Plugin.Log.LogInfo($"[preview] piano: the display face could not be looked for ({e.Message}); the game's own face stands in"); }
        return null;
    }

    private static string Name(TMP_FontAsset face) => face != null ? face.name : "none";

    private static int SongCount()
    {
        var songs = PianoSongBook.Songs;
        return songs != null ? songs.Length : 0;
    }

    /// <summary>
    /// Every one of the piano's voices flat (2D). They are made for a piano standing in a room, heard
    /// from where the listener stands; the menu has no such place, so they play at the player's
    /// volume wherever the menu's listener is. All are made at the piano's start, none later.
    /// </summary>
    private int Flatten()
    {
        int n = 0;
        foreach (var source in _root.GetComponentsInChildren<AudioSource>(true))
        {
            if (source == null) continue;
            source.spatialBlend = 0f;
            n++;
        }
        return n;
    }

    /// <summary>
    /// The screens moved, as they are, under one box of the mod's own that fills their canvas, so
    /// the whole of them can be drawn smaller inside the window's content (<see cref="Fit"/>). The
    /// developers' code finds its screens by its own fields, never by where they sit, and their
    /// buttons find the screens' owner above them, so nothing of theirs notices.
    /// </summary>
    private static RectTransform Wrap(RectTransform root)
    {
        var moving = new List<Transform>();
        for (int i = 0; i < root.childCount; i++) moving.Add(root.GetChild(i));

        var fit = PreviewUi.Part("LB8P_PianoFit", root);
        PreviewUi.Stretch(fit, 0f, 0f, 0f, 0f);
        foreach (var child in moving)
            if (child != null) child.SetParent(fit, false);
        return fit;
    }

    /// <summary>
    /// The developers' buttons out of the keyboard's and a pad's navigation, as the mod's own are:
    /// their screens read their keys themselves, and a click on one of their buttons would otherwise
    /// make it the menu's selected button, which the menu would go on holding after the piano is gone.
    /// </summary>
    private static int Unselectable(RectTransform root)
    {
        int n = 0;
        foreach (var part in root.GetComponentsInChildren<Selectable>(true))
        {
            if (part == null) continue;
            var nav = part.navigation;
            if (nav.mode == Navigation.Mode.None) continue;
            nav.mode = Navigation.Mode.None;
            part.navigation = nav;
            n++;
        }
        return n;
    }

    /// <summary>The game's music volume at its lowest: the piano's group is under Music, as the developers made it.</summary>
    private static bool MusicIsOff(AudioMixerGroup music)
    {
        try
        {
            var mixer = music != null ? music.audioMixer : null;
            return mixer != null && mixer.GetFloat(MusicVolume, out float db) && db <= -60f;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ every frame

    /// <summary>From the hub's frame: the ways to stand up, the test bot, the server's clock, then the piano's own client frame.</summary>
    internal void Frame()
    {
        if (!Up)
        {
            _window.Leave();
            return;
        }

        // STAND UP: the developers' button (TownLocalInput.PressUse), or E away from a song and from
        // free play, where E is a note, as at the real piano. Standing up leaves the window.
        var phase = _piano.phase;
        if (TownLocalInput.usePressed ||
            ((phase == TownPiano.Phase.Idle || phase == TownPiano.Phase.Results) && Input.GetKeyDown(KeyCode.E)))
        {
            TownLocalInput.usePressed = false;
            Plugin.Log.LogInfo("[preview] piano: the player stood up from the piano");
            _window.Leave();
            return;
        }

        _bot?.Step(_piano);
        Lanes();
        NoteUp();
        EndOfSong(phase);

        Seat(true);
        try { _piano.ClientUpdate(); }
        finally { Seat(false); }

        Watch();
    }

    /// <summary>From the hub's late frame: the screens' own late frame, then the words that are not true here, the fit and the hint.</summary>
    internal void Late()
    {
        if (!Up) return;

        Seat(true);
        try { _ui.LateUpdate(); }
        finally { Seat(false); }

        _dress?.Apply();
        Fit();

        if (_hintUntil > 0f && Time.unscaledTime >= _hintUntil)
        {
            _hintUntil = -1f;
            _window.SetHint(PianoWords.Back);
        }
    }

    /// <summary>The stand-in is the local player, seated at the piano, for the piano's and the screens' own calls only.</summary>
    private void Seat(bool on) => TownAvatar._Local_k__BackingField = on ? _pianist : null;

    /// <summary>
    /// The screens' box drawn smaller, whole, inside the window's content, whenever the screen, the
    /// canvas's scale or the content changes. Their canvas has the developers' own scaler (the
    /// height is 1080 units, as the mod's canvas is), so the box keeps its proportions.
    /// </summary>
    private void Fit()
    {
        if (_fit == null || _canvas == null) return;
        var room = _window.ContentPixels;
        float factor = _canvas.scaleFactor;
        int w = Screen.width, h = Screen.height;
        if (w == _fitW && h == _fitH && factor == _fitFactor && room == _fitRoom) return;
        _fitW = w;
        _fitH = h;
        _fitFactor = factor;
        _fitRoom = room;
        if (w <= 0 || h <= 0 || factor <= 0f || room.width <= 0f || room.height <= 0f) return;

        _fitScale = Mathf.Clamp(Mathf.Min(room.width / w, room.height / h), 0.2f, 1f);
        _fit.localScale = new Vector3(_fitScale, _fitScale, 1f);
        _fit.anchoredPosition = (room.center - new Vector2(w * 0.5f, h * 0.5f)) / factor;
    }

    /// <summary>A few things worth a line in the log, once each as they change: the piano's sound ready, free play, a MIDI keyboard.</summary>
    private void Watch()
    {
        if (!_readySaid && PianoSynth.Ready)
        {
            _readySaid = true;
            Plugin.Log.LogInfo($"[preview] piano: the synthesized piano is ready ({Clips()} key sound(s), {Time.unscaledTime - _openedAt:0.0} s after opening)");
        }

        bool free = _piano.freePlay != null;
        if (free != _freeWas)
        {
            _freeWas = free;
            Plugin.Log.LogInfo(free ? "[preview] piano: free play begins" : "[preview] piano: free play ends");
        }

        bool midi = PianoMidiInput.OpenName != null;
        if (midi != _midiWas)
        {
            _midiWas = midi;
            Plugin.Log.LogInfo(midi ? "[preview] piano: a MIDI keyboard the player picked is open" : "[preview] piano: the MIDI keyboard is closed");
        }
    }

    // ------------------------------------------------------------------ closing

    /// <summary>
    /// Everything undone: free play ended (a MIDI keyboard let go), nobody seated, the piano's own
    /// statics clear, the synthesized piano's sounds freed. The window destroys the piano's root
    /// right after this (<see cref="PreviewWindow.Own"/>), and with it the piano, its screens, its
    /// voices and the stand-in. Never throws; anything already gone (a scene change) is left alone.
    /// </summary>
    internal void Close()
    {
        if (!_built) return;   // it declined before building anything (Build said why)
        _built = false;
        float open = Time.unscaledTime - _openedAt;
        try
        {
            if (_piano != null && _piano.freePlay != null) _piano.EndFreePlay();
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] piano: free play did not end cleanly: {e.Message}"); }

        try { PianoMidiInput.Close(); }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] piano: the MIDI input did not close: {e.Message}"); }

        try
        {
            TownAvatar._Local_k__BackingField = null;
            TownPiano._LocalSeated_k__BackingField = false;
            TownLocalInput.KeysTaken = false;
            TownLocalInput.usePressed = false;
            var loaded = TownPiano.Instance;
            if (loaded != null && loaded.Pointer == _ownPiano) TownPiano._Instance_k__BackingField = null;
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[preview] piano: the piano's own state did not clear: {e.Message}"); }

        string freed;
        try { freed = FreeSounds(); }
        catch (Exception e) { freed = $"its sounds were not freed ({e.Message})"; }

        Plugin.Log.LogInfo($"[preview] piano: closed after {open:0} s; {SettingsRead} setting(s) read from the mod's own storage; {freed}");

        _bot = null;
        _dress = null;
        _root = null;
        _piano = null;
        _ui = null;
        _pianist = null;
        _canvas = null;
        _fit = null;
        if (Current == this) Current = null;
        Settings = null;
    }

    /// <summary>
    /// The synthesized piano's sounds, about 60 MB for its 88 keys, freed: the developers keep them
    /// for the whole session of a town the player stays in, and the menu has no use for them once
    /// the piano is shut. Its next opening renders them again. Left alone while it is still
    /// rendering, to be picked up by the next opening.
    /// </summary>
    private static string FreeSounds()
    {
        var rendering = PianoSynth.rendering;
        if (rendering != null && !rendering.IsCompleted) return "the synthesized piano was still rendering, so its sounds are kept for the next opening";

        int freed = 0;
        var clips = PianoSynth.clips;
        if (clips != null)
        {
            // The piano's 88 keys, A0 (21) to C8 (108).
            for (int key = 21; key <= 108; key++)
            {
                if (!clips.ContainsKey(key)) continue;
                var clip = clips[key];
                if (clip == null) continue;
                UnityEngine.Object.Destroy(clip);
                freed++;
            }
            clips.Clear();
        }
        PianoSynth.requested?.Clear();
        PianoSynth.rendering = null;

        // The four clicks go together: the next start makes all four again when the first is gone.
        freed += Free(PianoSynth._Tick_k__BackingField);
        freed += Free(PianoSynth._TickAccent_k__BackingField);
        freed += Free(PianoSynth._Thunk_k__BackingField);
        freed += Free(PianoSynth._Chime_k__BackingField);
        PianoSynth._Tick_k__BackingField = null;
        PianoSynth._TickAccent_k__BackingField = null;
        PianoSynth._Thunk_k__BackingField = null;
        PianoSynth._Chime_k__BackingField = null;
        return $"{freed} of the synthesized piano's sound(s) freed";
    }

    private static int Free(AudioClip clip)
    {
        if (clip == null) return 0;
        UnityEngine.Object.Destroy(clip);
        return 1;
    }

    private static int Clips()
    {
        var clips = PianoSynth.clips;
        return clips != null ? clips.Count : 0;
    }

    /// <summary>Whether this is the preview's own piano (open or just closed), which the patches answer for.</summary>
    internal static bool Owns(TownPiano piano) => piano != null && _ownPiano != IntPtr.Zero && piano.Pointer == _ownPiano;
}
