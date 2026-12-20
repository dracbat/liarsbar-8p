using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LostMarbles;
using Town.Arcade;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// One open window of the bartender arcade game (<see cref="BartenderPreview"/>): the game's own
/// objects, and the host's part, done as the developers' own host for it does it, step for step.
///
///   - <b>The pictures</b> are the mod's stand-ins (<see cref="BartenderArt"/>), handed to the
///     arcade as its own art, with the game's own 5x7 lettering for its words.
///   - <b>The machine</b> (the game, its title and demo, its high scores, its screens) is made with
///     the game's own default numbers. A player is at it from the start, so its title asks to PRESS
///     START, and the moves, pour and start are the cabinet's own keys and pad buttons.
///   - <b>Sixty steps a second</b>, on the clock the game's time scale does not slow, at most eight
///     in one frame, no frame counted as longer than a quarter of a second: the developers' own
///     host's numbers. A key pressed in a frame with no step is held over to the next step, as
///     theirs does, so a quick tap is never lost.
///   - <b>A picture</b> after every frame that stepped, painted by the game's own screens into the
///     game's own 320x192 pixels and shown in the window's picture.
///   - <b>Paused</b> while the game's window is not the one in front, with the arcade's own PAUSED.
///   - <b>Its events</b> (a slid mug, a smashed glass, the revolver) go to its own screens, which
///     shake the picture for them. It is silent: the game has none of its sounds, and none are made up.
///   - <b>Its records</b> (the high-score table and the player's best) live in the mod's own storage
///     (<see cref="PreviewStore"/>), read back into the arcade's own table as it opens and kept
///     whenever the arcade says they changed and once more as it closes. Initials still being
///     entered as it closes are entered, as the developers' host does when a player walks away.
///
/// Never the developers' own host: it keeps the records in the game's PlayerPrefs and needs parts
/// of the game that are not out yet. The machine, its screens and its canvas touch nothing outside
/// themselves: no file, no setting of the game's, no network.
/// </summary>
internal sealed class BartenderRun
{
    private const float Step = 1f / 60f, LongestFrame = 0.25f, MostElapsed = 0.5f;
    private const int MostSteps = 8;

    // In the mod's own storage, between runs.
    private const string KeptTable = "scores", KeptBest = "best", KeptInitials = "initials";

    /// <summary>The arcade's letters for initials, its own rule.</summary>
    private const string InitialLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.";

    private const string GameImage = "Assembly-CSharp.dll", GameSpace = "Town.Arcade";
    private const string FontImage = "LostMarbles.Core.dll", FontSpace = "LostMarbles";

    /// <summary>The test driver's presses (<see cref="Drive"/>): each held for one step, with a step of nothing after it.</summary>
    private enum Press { Start, Pour, Up, Down, Left, Right }

    private static readonly Dictionary<string, Press> Presses = new(StringComparer.Ordinal)
    {
        ["start"] = Press.Start, ["pour"] = Press.Pour, ["up"] = Press.Up, ["down"] = Press.Down, ["left"] = Press.Left, ["right"] = Press.Right,
    };

    private const int MostPresses = 16;

    /// <summary>The stand-ins, painted once a session: they never change, and painting them takes a moment.</summary>
    private static BartenderArt.Sheets _painted;

    private PreviewWindow _window;
    private PreviewPicture _picture;
    private PreviewStore _store;

    // The game's objects. Each wrapper keeps its object alive while it is held here.
    private readonly List<Il2CppObjectBase> _held = new();
    private ArcadeArt _art;
    private ArcadeTuning _tuning;
    private ArcadeMachine _machine;
    private ArcadeCanvas _canvas;
    private ArcadeScreens _screens;
    private ArcadeHighScores _scores;
    private Il2CppStructArray<uint> _pixels;
    private ArcadeBot _bot;

    // The keys, as the cabinet's own host keeps them: held this frame, and held over from a frame with no step.
    private bool _up, _down, _left, _right, _pour, _start;
    private bool _keepUp, _keepDown, _keepLeft, _keepRight, _keepPour, _keepStart;
    private ArcadeInput _previous;
    private bool _pourReady, _steppedAway;

    private float _clock, _sinceDraw;
    private bool _drawn, _paused;
    private ArcadeMachine.Screen _screen;

    private string _keptTable;
    private long _keptBest;

    private int _frames, _steps, _draws, _games, _gamesOver, _bangs, _clicks;

    // The test driver's hands.
    private readonly Queue<Press> _presses = new();
    private bool _gap, _holdPour;

    private BartenderRun() { }

    // ------------------------------------------------------------------ is it all there

    /// <summary>
    /// Why this copy cannot run the arcade game, or null: every class of the game's named here is
    /// there, every method this calls (by name and argument count) and every field it reads (by
    /// name), all looked up in the game's own tables, the two small structs it passes by reference
    /// are the size the interop's are, and the game's lettering reads as 5x7. Asked once, from
    /// <see cref="BartenderPreview.Available"/>.
    ///
    /// The classes are looked up by name before any of the interop's types for them is touched. Each
    /// of those types looks its class up as it first loads and has the game set the class up at
    /// once, with no check: a class the game no longer has would take the whole game down there,
    /// where a missing name here only keeps this preview shut.
    /// </summary>
    internal static string Check()
    {
        IntPtr art = Named(GameImage, GameSpace, "ArcadeArt"), image = Named(GameImage, GameSpace, "ArcadeImage"),
               canvas = Named(GameImage, GameSpace, "ArcadeCanvas"), machine = Named(GameImage, GameSpace, "ArcadeMachine"),
               screens = Named(GameImage, GameSpace, "ArcadeScreens"), tuning = Named(GameImage, GameSpace, "ArcadeTuning"),
               input = Named(GameImage, GameSpace, "ArcadeInput"), events = Named(GameImage, GameSpace, "ArcadeEvent"),
               scores = Named(GameImage, GameSpace, "ArcadeHighScores"), game = Named(GameImage, GameSpace, "ArcadeGame"),
               bot = Named(GameImage, GameSpace, "ArcadeBot"), font = Named(FontImage, FontSpace, "MarbleFont");

        var classes = new (IntPtr Class, string Name)[]
        {
            (art, "ArcadeArt"), (image, "ArcadeImage"), (canvas, "ArcadeCanvas"), (machine, "ArcadeMachine"),
            (screens, "ArcadeScreens"), (tuning, "ArcadeTuning"), (input, "ArcadeInput"), (events, "ArcadeEvent"),
            (scores, "ArcadeHighScores"), (game, "ArcadeGame"), (bot, "ArcadeBot"), (font, "MarbleFont (the game's 5x7 lettering)"),
        };
        foreach (var (klass, name) in classes)
            if (klass == IntPtr.Zero) return $"the game has no {name}";

        var methods = new (IntPtr Class, string Owner, string Name, int Args)[]
        {
            (art, "ArcadeArt", ".ctor", 0), (art, "ArcadeArt", "get_IsComplete", 0),
            (image, "ArcadeImage", ".ctor", 3),
            (canvas, "ArcadeCanvas", ".ctor", 0), (canvas, "ArcadeCanvas", "SetFont", 1),
            (tuning, "ArcadeTuning", ".ctor", 0),
            (machine, "ArcadeMachine", ".ctor", 1), (machine, "ArcadeMachine", "Seed", 1), (machine, "ArcadeMachine", "Tick", 1),
            (machine, "ArcadeMachine", "GetEvent", 1), (machine, "ArcadeMachine", "get_EventCount", 0),
            (machine, "ArcadeMachine", "get_Current", 0), (machine, "ArcadeMachine", "Leave", 0),
            (machine, "ArcadeMachine", "get_FinalScore", 0), (machine, "ArcadeMachine", "get_FinalRound", 0),
            (screens, "ArcadeScreens", ".ctor", 1), (screens, "ArcadeScreens", "Draw", 3), (screens, "ArcadeScreens", "OnEvent", 1),
            (scores, "ArcadeHighScores", "Serialize", 0), (scores, "ArcadeHighScores", "Parse", 1), (scores, "ArcadeHighScores", "get_Top", 0),
            (game, "ArcadeGame", "get_Score", 0), (game, "ArcadeGame", "get_Round", 0), (game, "ArcadeGame", "get_Phase", 0),
            (game, "ArcadeGame", "get_ChambersLeft", 0),
            (bot, "ArcadeBot", ".ctor", 0), (bot, "ArcadeBot", "Reset", 2), (bot, "ArcadeBot", "Think", 1),
            (font, "MarbleFont", "Glyph", 1),
        };
        foreach (var (klass, owner, name, args) in methods)
            if (IL2CPP.il2cpp_class_get_method_from_name(klass, name, args) == IntPtr.Zero)
                return $"the game's {owner} has no {name} taking {args}";

        var fields = new (IntPtr Class, string Owner, string Name)[]
        {
            (art, "ArcadeArt", "Patrons"), (art, "ArcadeArt", "Bartenders"), (art, "ArcadeArt", "Props"), (art, "ArcadeArt", "Revolver"),
            (art, "ArcadeArt", "Logo"), (art, "ArcadeArt", "Font"), (art, "ArcadeArt", "Backs"), (art, "ArcadeArt", "Fronts"),
            (canvas, "ArcadeCanvas", "Pixels"),
            (machine, "ArcadeMachine", "PlayerPresent"), (machine, "ArcadeMachine", "Paused"), (machine, "ArcadeMachine", "Scores"),
            (machine, "ArcadeMachine", "PersonalBest"), (machine, "ArcadeMachine", "RecordsDirty"),
            (machine, "ArcadeMachine", "DefaultInitials"), (machine, "ArcadeMachine", "Initials"), (machine, "ArcadeMachine", "Game"),
            // Looked up before their sizes are asked: the game sets a struct's size up with its fields.
            (input, "ArcadeInput", "Up"), (input, "ArcadeInput", "StartPressed"), (events, "ArcadeEvent", "Kind"), (events, "ArcadeEvent", "Value"),
        };
        foreach (var (klass, owner, name) in fields)
            if (IL2CPP.il2cpp_class_get_field_from_name(klass, name) == IntPtr.Zero) return $"the game's {owner} has no {name}";

        // The two structs the machine and its screens take by reference must be the very size the
        // interop's are, or a step would read past them. (Nought is a size the game has not worked
        // out yet, not a wrong one: the checked build pins the layout anyway.)
        uint align = 0;
        int inputSize = IL2CPP.il2cpp_class_value_size(input, ref align), eventSize = IL2CPP.il2cpp_class_value_size(events, ref align);
        if (inputSize != 0 && inputSize != 12) return $"the game's arcade input is {inputSize} bytes, not 12";
        if (eventSize != 0 && eventSize != 16) return $"the game's arcade event is {eventSize} bytes, not 16";

        return CheckWrappers(art, image, canvas, machine, screens, tuning, input, events, scores, game, bot);
    }

    /// <summary>
    /// Only now the interop's own types, which must stand for the very classes found by name; and
    /// the game's lettering (a static class, so it is tried rather than compared), which must be
    /// 5x7. In a method of its own: it names the game's types.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CheckWrappers(IntPtr art, IntPtr image, IntPtr canvas, IntPtr machine, IntPtr screens, IntPtr tuning,
                                        IntPtr input, IntPtr events, IntPtr scores, IntPtr game, IntPtr bot)
    {
        var wrappers = new (IntPtr Wrapped, IntPtr Named, string Name)[]
        {
            (ClassOf<ArcadeArt>(), art, "ArcadeArt"), (ClassOf<ArcadeImage>(), image, "ArcadeImage"),
            (ClassOf<ArcadeCanvas>(), canvas, "ArcadeCanvas"), (ClassOf<ArcadeMachine>(), machine, "ArcadeMachine"),
            (ClassOf<ArcadeScreens>(), screens, "ArcadeScreens"), (ClassOf<ArcadeTuning>(), tuning, "ArcadeTuning"),
            (ClassOf<ArcadeInput>(), input, "ArcadeInput"), (ClassOf<ArcadeEvent>(), events, "ArcadeEvent"),
            (ClassOf<ArcadeHighScores>(), scores, "ArcadeHighScores"), (ClassOf<ArcadeGame>(), game, "ArcadeGame"),
            (ClassOf<ArcadeBot>(), bot, "ArcadeBot"),
        };
        foreach (var (wrapped, named, name) in wrappers)
            if (wrapped != named) return $"the interop's {name} is not the game's";

        if (Unsafe.SizeOf<ArcadeInput>() != 12 || Unsafe.SizeOf<ArcadeEvent>() != 16)
            return "the interop's arcade input or event is not the game's size";

        foreach (char c in "A0?")
            if (Lettering(c) == null) return $"the game's lettering has no 5x7 '{c}'";
        return null;
    }

    /// <summary>One of the arcade's classes by its name in the game's own tables, or zero, touching no type of the interop's.</summary>
    private static IntPtr Named(string image, string space, string name) => IL2CPP.GetIl2CppClass(image, space, name);

    /// <summary>The game's own class behind one of the interop's types, or zero. Only for a class already found by name.</summary>
    private static IntPtr ClassOf<T>()
    {
        IntPtr klass = Il2CppClassPointerStore<T>.NativeClassPtr;
        if (klass != IntPtr.Zero) return klass;
        RuntimeHelpers.RunClassConstructor(typeof(T).TypeHandle);
        return Il2CppClassPointerStore<T>.NativeClassPtr;
    }

    /// <summary>The game's own 5x7 rows for a character, as 35 noughts and ones, or null.</summary>
    private static string Lettering(char c)
    {
        string rows;
        try { rows = MarbleFont.Glyph(c); }
        catch { return null; }
        if (rows == null) return null;
        int bits = 0;
        foreach (char ch in rows)
        {
            if (ch == '0' || ch == '1') bits++;
            else if (ch != ' ') return null;
        }
        return bits == 35 ? rows : null;
    }

    // ------------------------------------------------------------------ open and close

    /// <summary>The arcade, up in <paramref name="window"/>, its first picture drawn. Throws when it cannot be made.</summary>
    internal static BartenderRun Start(PreviewWindow window)
    {
        var run = new BartenderRun { _window = window, _store = window.Store };
        try
        {
            run.Build();
            return run;
        }
        catch
        {
            run.Drop();
            throw;
        }
    }

    private void Build()
    {
        // The stand-ins, painted the first time, with the game's own lettering.
        if (_painted == null)
        {
            var painted = BartenderArt.Paint(Lettering);
            if (painted.Count != 14) throw new InvalidOperationException($"only {painted.Count} of the 14 pictures were painted");
            _painted = painted;
            Plugin.Log.LogInfo($"[preview] bartender: the stand-in pictures are painted ({painted.PixelCount} pixels in 14 sheets)");
        }

        // Handed to the arcade as its own art. The bars' arrays come made, four of each.
        _art = Hold(new ArcadeArt());
        _art.Patrons = Image(_painted.Patrons);
        _art.Bartenders = Image(_painted.Bartenders);
        _art.Props = Image(_painted.PropSheet);
        _art.Revolver = Image(_painted.Revolver);
        _art.Logo = Image(_painted.Logo);
        var font = Image(_painted.Font);
        _art.Font = font;
        var backs = Hold(_art.Backs);
        var fronts = Hold(_art.Fronts);
        if (backs == null || fronts == null || backs.Length < BartenderArt.Bars || fronts.Length < BartenderArt.Bars)
            throw new InvalidOperationException("the arcade's art has no room for four bars");
        for (int bar = 0; bar < BartenderArt.Bars; bar++)
        {
            backs[bar] = Image(_painted.Backs[bar]);
            fronts[bar] = Image(_painted.Fronts[bar]);
        }
        if (!_art.IsComplete) throw new InvalidOperationException("the arcade does not count its art as complete");

        // The game's own numbers, a seed from the clock, and its canvas with its lettering. The
        // screens measure the regulars' heads as they are made, so the art comes first.
        _tuning = Hold(new ArcadeTuning());
        _machine = Hold(new ArcadeMachine(_tuning));
        _machine.Seed(Seed());
        _canvas = Hold(new ArcadeCanvas());
        _canvas.SetFont(font);
        _screens = Hold(new ArcadeScreens(_art));
        _pixels = Hold(_canvas.Pixels);
        if (_pixels == null || _pixels.Length != BartenderArt.ScreenW * BartenderArt.ScreenH)
            throw new InvalidOperationException($"the arcade's screen is {(_pixels == null ? 0 : _pixels.Length)} pixels, not {BartenderArt.ScreenW}x{BartenderArt.ScreenH}");
        _scores = Hold(_machine.Scores);
        if (_scores == null) throw new InvalidOperationException("the arcade made no high-score table");

        ReadRecords();

        // A player is at the cabinet from the start: its title asks to PRESS START.
        _machine.PlayerPresent = true;
        _machine.Paused = false;
        _screen = _machine.Current;

        // Pour held from the key or button that opened the window waits to be let go.
        _pourReady = false;

        _picture = _window.Picture(BartenderArt.ScreenW, BartenderArt.ScreenH, topRowFirst: true);
        Draw(Step);
        Plugin.Log.LogInfo($"[preview] bartender: open: the arcade's own code with the mod's stand-in pictures; silent; " +
                           $"records: table top {_scores.Top}, best {_machine.PersonalBest}; pad {(BartenderPad.Ready ? "read" : "not read")}");
    }

    /// <summary>One sheet, as the arcade's own picture, its pixels in the game's own array.</summary>
    private ArcadeImage Image(BartenderArt.Picture picture)
    {
        var pixels = Hold(new Il2CppStructArray<uint>(picture.Pixels));
        if (pixels.Length != picture.Width * picture.Height) throw new InvalidOperationException("a picture's pixels did not all go across");
        return Hold(new ArcadeImage(picture.Width, picture.Height, pixels));
    }

    private T Hold<T>(T made) where T : Il2CppObjectBase
    {
        if (made != null) _held.Add(made);
        return made;
    }

    private static uint Seed()
    {
        uint seed = unchecked((uint)Environment.TickCount * 2654435761u);
        return seed != 0u ? seed : 1u;
    }

    /// <summary>
    /// The table and the best the mod kept, into the arcade's own table. Kept as the arcade writes
    /// them (its own one-line form), so only it reads them; one it cannot read leaves its defaults.
    /// </summary>
    private void ReadRecords()
    {
        _keptTable = _store.GetString(KeptTable);
        if (!string.IsNullOrEmpty(_keptTable))
        {
            try { _scores.Parse(_keptTable); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] bartender: the kept high-score table could not be read back, so the arcade's own stands: {e.Message}"); }
        }
        _keptBest = Math.Max(0L, _store.GetLong(KeptBest));
        if (_keptBest > 0) _machine.PersonalBest = _keptBest;

        // The initials last entered come up first next time, as the developers' host starts them at the player's.
        string initials = _store.GetString(KeptInitials);
        if (InitialsFit(initials)) _machine.DefaultInitials = initials;
    }

    private static bool InitialsFit(string initials)
    {
        if (initials == null || initials.Length != 3) return false;
        foreach (char c in initials) if (InitialLetters.IndexOf(c) < 0) return false;
        return true;
    }

    /// <summary>
    /// The arcade's records into the mod's own storage when they differ from what is kept: on the
    /// arcade's word that they changed, on every change of screen, and as it closes.
    /// </summary>
    private void KeepRecords()
    {
        if (_machine == null || _scores == null || _store == null) return;
        string table = _scores.Serialize();
        long best = Math.Max(0L, _machine.PersonalBest);
        _machine.RecordsDirty = false;
        if (table == _keptTable && best == _keptBest) return;

        _keptTable = table;
        _keptBest = best;
        _store.Set(KeptTable, table);
        _store.Set(KeptBest, best);
        _store.Save();
        Plugin.Log.LogInfo($"[preview] bartender: records kept in the mod's own storage: table top {_scores.Top}, best {best}");
    }

    /// <summary>The initials just entered, kept (never logged) for the next time.</summary>
    private void KeepInitials()
    {
        var letters = _machine.Initials;
        if (letters == null || letters.Length != 3) return;
        string initials = new string(new[] { letters[0], letters[1], letters[2] });
        if (!InitialsFit(initials)) return;
        _store.Set(KeptInitials, initials);
        _machine.DefaultInitials = initials;
    }

    /// <summary>
    /// Closed: initials still being entered are entered, the records kept, every one of the game's
    /// objects let go. Never throws.
    /// </summary>
    internal void Stop()
    {
        if (_machine != null)
        {
            if (!_steppedAway)
            {
                bool entering = false;
                try { entering = _machine.Current == ArcadeMachine.Screen.Initials; } catch { }
                try { _machine.Leave(); }
                catch (Exception e) { Plugin.Log.LogWarning($"[preview] bartender: could not step away from the arcade cleanly: {e.Message}"); }
                if (entering)
                {
                    try { KeepInitials(); } catch { }
                }
            }
            try { KeepRecords(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] bartender: the records could not be kept: {e.Message}"); }
        }
        Plugin.Log.LogInfo($"[preview] bartender: closed after {_frames} frame(s), {_steps} step(s), {_draws} picture(s); " +
                           $"{_games} game(s) started, {_gamesOver} over; the revolver clicked {_clicks} and fired {_bangs} time(s)");
        Drop();
    }

    /// <summary>Every reference let go: the game's objects are its own garbage once nothing holds them.</summary>
    private void Drop()
    {
        _held.Clear();
        _art = null;
        _tuning = null;
        _machine = null;
        _canvas = null;
        _screens = null;
        _scores = null;
        _pixels = null;
        _bot = null;
        _picture = null;
        _window = null;
        _store = null;
        _presses.Clear();
    }

    // ------------------------------------------------------------------ every frame

    internal void Frame()
    {
        if (_machine == null) return;
        _frames++;

        // The developers' own host stops the game while its window is not the one in front.
        bool paused = !BartenderPreview.IgnoreFocus && !Application.isFocused;
        if (paused != _paused) Plugin.Log.LogInfo($"[preview] bartender: {(paused ? "paused: the game's window is not in front" : "playing on")}");
        _paused = paused;
        _machine.PlayerPresent = true;
        _machine.Paused = paused;

        bool stepAway = false;
        if (!paused) stepAway = ReadKeys();
        else ClearKeys();

        _clock += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
        int steps = 0;
        while (_clock >= Step && steps < MostSteps)
        {
            _clock -= Step;
            steps++;
            Tick(!paused);
        }
        if (steps == MostSteps) _clock = 0f;
        _steps += steps;

        // A key seen in a frame with no step is held over to the next step; once a step has run, it is spent.
        if (steps > 0) _keepUp = _keepDown = _keepLeft = _keepRight = _keepPour = _keepStart = false;
        else
        {
            _keepUp = _up; _keepDown = _down; _keepLeft = _left; _keepRight = _right; _keepPour = _pour; _keepStart = _start;
        }

        _sinceDraw += steps * Step;
        if (steps > 0 || !_drawn)
        {
            Draw(Mathf.Min(_sinceDraw, MostElapsed));
            _sinceDraw = 0f;
        }

        Watch();

        // The cabinet's own way off it (STEP AWAY: E OR (X)) leaves the window.
        if (stepAway) StepAway("the cabinet's own step-away key");
    }

    /// <summary>
    /// The cabinet's own keys and pad, as its own host reads them: W or Up, S or Down, A or Left,
    /// D or Right; pour on Space, J or Enter (or A or RB on a pad), held; start on Enter, pressed.
    /// True when the player stepped away (E, or X on a pad).
    /// </summary>
    private bool ReadKeys()
    {
        bool up = Key(KeyCode.W) || Key(KeyCode.UpArrow);
        bool down = Key(KeyCode.S) || Key(KeyCode.DownArrow);
        bool left = Key(KeyCode.A) || Key(KeyCode.LeftArrow);
        bool right = Key(KeyCode.D) || Key(KeyCode.RightArrow);
        bool pour = Key(KeyCode.Space) || Key(KeyCode.J) || Key(KeyCode.Return) || Key(KeyCode.KeypadEnter);
        bool start = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        bool away = Input.GetKeyDown(KeyCode.E);

        if (BartenderPad.Read(out var pad))
        {
            up |= pad.Up;
            down |= pad.Down;
            left |= pad.Left;
            right |= pad.Right;
            pour |= pad.Pour;
            away |= pad.StepAway;
        }

        // Pour still held from the key that opened the window is not a pour until it has been let go.
        if (!pour) _pourReady = true;
        else if (!_pourReady) pour = start = false;

        _up = up || _keepUp;
        _down = down || _keepDown;
        _left = left || _keepLeft;
        _right = right || _keepRight;
        _pour = pour || _keepPour;
        _start = start || _keepStart;
        return away;
    }

    private static bool Key(KeyCode key) => Input.GetKey(key) || Input.GetKeyDown(key);

    private void ClearKeys()
    {
        _up = _down = _left = _right = _pour = _start = false;
        _keepUp = _keepDown = _keepLeft = _keepRight = _keepPour = _keepStart = false;
    }

    /// <summary>One step of the arcade: its input with the edges against the last step's, its tick, its events to its screens.</summary>
    private void Tick(bool live)
    {
        ArcadeInput input = default;
        var game = live && _bot != null && _machine.Current == ArcadeMachine.Screen.Playing ? _machine.Game : null;
        if (game != null)
        {
            // The test driver's bot: the arcade's own, playing the player's game, its edges its own.
            input = _bot.Think(game);
        }
        else
        {
            if (live)
            {
                input.Up = _up;
                input.Down = _down;
                input.Left = _left;
                input.Right = _right;
                input.Pour = _pour || _holdPour;
                input.StartPressed = _start;
                DriverPress(ref input);
            }
            input.UpPressed = input.Up && !_previous.Up;
            input.DownPressed = input.Down && !_previous.Down;
            input.LeftPressed = input.Left && !_previous.Left;
            input.RightPressed = input.Right && !_previous.Right;
            input.PourPressed = input.Pour && !_previous.Pour;
            input.PourReleased = !input.Pour && _previous.Pour;
        }
        _previous = input;

        _machine.Tick(ref input);

        int count = _machine.EventCount;
        for (int i = 0; i < count; i++)
        {
            var e = _machine.GetEvent(i);
            _screens.OnEvent(ref e);
            switch (e.Kind)
            {
                case ArcadeEventKind.StartGame: _games++; break;
                case ArcadeEventKind.GameOver: _gamesOver++; break;
                case ArcadeEventKind.Click: _clicks++; break;
                case ArcadeEventKind.Bang: _bangs++; break;
            }
        }

        if (_machine.RecordsDirty) KeepRecords();
    }

    private void Draw(float elapsed)
    {
        _screens.Draw(_canvas, _machine, elapsed);
        _picture.Upload(_pixels);
        _drawn = true;
        _draws++;
    }

    /// <summary>After the frame's steps: the arcade's screen changes, for the log and the records.</summary>
    private void Watch()
    {
        var screen = _machine.Current;
        if (screen == _screen) return;
        var was = _screen;
        _screen = screen;

        if (was == ArcadeMachine.Screen.Initials) KeepInitials();
        if (screen == ArcadeMachine.Screen.GameOver)
            Plugin.Log.LogInfo($"[preview] bartender: game over: score {_machine.FinalScore}, round {_machine.FinalRound}");
        else if (screen == ArcadeMachine.Screen.Playing || was == ArcadeMachine.Screen.Playing ||
                 screen == ArcadeMachine.Screen.Initials || was == ArcadeMachine.Screen.Initials)
            Plugin.Log.LogInfo($"[preview] bartender: {was} -> {screen}");
        KeepRecords();
    }

    /// <summary>Off the cabinet, as its own host lets a player go (initials entered, records kept), and out of the window.</summary>
    private void StepAway(string why)
    {
        if (_steppedAway || _machine == null) return;
        bool entering = _machine.Current == ArcadeMachine.Screen.Initials;
        _machine.Leave();
        _steppedAway = true;
        if (entering) KeepInitials();
        KeepRecords();
        Plugin.Log.LogInfo($"[preview] bartender: stepped away ({why}): the window closes");
        _window?.Leave();
    }

    // ------------------------------------------------------------------ the test driver

    /// <summary>
    /// The test driver's one press for this step, on top of the keys, with a step of nothing after
    /// it so the next press of the same key is a press again.
    /// </summary>
    private void DriverPress(ref ArcadeInput input)
    {
        if (_gap)
        {
            _gap = false;
            return;
        }
        if (_presses.Count == 0) return;

        _gap = true;
        switch (_presses.Dequeue())
        {
            case Press.Start: input.StartPressed = true; break;
            case Press.Pour: input.Pour = true; break;
            case Press.Up: input.Up = true; break;
            case Press.Down: input.Down = true; break;
            case Press.Left: input.Left = true; break;
            case Press.Right: input.Right = true; break;
        }
    }

    internal string State()
    {
        if (_machine == null) return "not running";
        var game = _machine.Game;
        string play = game != null ? $"round {game.Round}, score {game.Score}, {game.Phase}, {game.ChambersLeft} chamber(s) left" : "none";
        string hands = (_bot != null ? "the arcade's own bot (in its games)" : "the keys") + (_holdPour ? ", pour held" : "") +
                       (_presses.Count > 0 ? $", {_presses.Count} press(es) waiting" : "");
        return $"{_machine.Current}; its game: {play}; records: table top {_scores.Top}, best {_machine.PersonalBest} (kept {_keptBest}); " +
               $"{_frames} frame(s), {_steps} step(s), {_draws} picture(s); {_games} game(s) started, {_gamesOver} over, " +
               $"{_clicks} click(s), {_bangs} bang(s); {(_paused ? "paused (the game's window is not in front)" : "running")}; " +
               $"played by {hands}; pad {(BartenderPad.Ready ? "read" : "not read")}; picture {(_picture != null ? _picture.Describe() : "none")}";
    }

    /// <summary>
    /// The test driver's <c>preview do ...</c>: only what the cabinet's player could do (its keys,
    /// one press or held, stepping away) and the arcade's own bot playing, or its records and art
    /// read. Null for a line it does not know.
    /// </summary>
    internal string Drive(string line)
    {
        if (_machine == null) return null;
        string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return null;
        string what = words.Length > 1 ? words[1] : "";

        switch (words[0])
        {
            case "press":
            {
                if (!Presses.TryGetValue(what, out var press)) return "press start|pour|up|down|left|right";
                if (_presses.Count >= MostPresses) return $"{MostPresses} presses are waiting already";
                _presses.Enqueue(press);
                return $"{what}: pressed for one step, after {_presses.Count - 1} waiting";
            }
            case "hold":
                if (what != "pour" || words.Length < 3 || (words[2] != "on" && words[2] != "off")) return "hold pour on|off";
                _holdPour = words[2] == "on";
                return _holdPour ? "pour held" : "pour let go";
            case "bot":
            {
                if (what == "off")
                {
                    _bot = null;
                    return "the keys play";
                }
                float skill = 1f;
                if (what != "on" || (words.Length > 2 && !float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out skill)))
                    return "bot on [skill, 0 to 1]|off";
                skill = Mathf.Clamp01(skill);
                var bot = new ArcadeBot();
                bot.Reset(Seed(), skill);
                _bot = Hold(bot);
                return $"the arcade's own bot plays the player's games (skill {skill.ToString("0.##", CultureInfo.InvariantCulture)}); a game starts with 'press start'";
            }
            case "step":
                if (what != "away") return null;
                StepAway("the test driver");
                return "stepped away";
            case "records":
                return $"the arcade's: table top {_scores.Top}, best {_machine.PersonalBest}; the mod's storage: best {_store.GetLong(KeptBest)}, " +
                       $"a table {(string.IsNullOrEmpty(_store.GetString(KeptTable)) ? "not kept yet" : "kept")} ({_store.Describe()})";
            case "art":
                return $"{_painted.Count} stand-in sheets, {_painted.PixelCount} pixels; the arcade counts its art complete: {_art.IsComplete}; " +
                       $"regulars {_painted.Patrons.Width}x{_painted.Patrons.Height}, bartender {_painted.Bartenders.Width}x{_painted.Bartenders.Height}, " +
                       $"small things {_painted.PropSheet.Width}x{_painted.PropSheet.Height}, revolver {_painted.Revolver.Width}x{_painted.Revolver.Height}, " +
                       $"sign {_painted.Logo.Width}x{_painted.Logo.Height}, lettering {_painted.Font.Width}x{_painted.Font.Height}, four bars {BartenderArt.ScreenW}x{BartenderArt.ScreenH}";
        }
        return null;
    }
}
