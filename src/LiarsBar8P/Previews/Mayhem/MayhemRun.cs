using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MushroomMayhem;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// One open window of the arcade game (<see cref="MayhemPreview"/>): the game's own objects, and
/// the host's part, done as the developers' own hosts do it, step for step.
///
///   - <b>The machine</b> (the game, its title and demo, its menus and its records) is made with no
///     settings of its own, so the game's own defaults hold, and with the arcade's own in-memory
///     store for its records, filled first with what the mod kept. A player is at it from the
///     start, so its title asks to PRESS FIRE TO START.
///   - <b>Sixty steps a second</b>, on the clock the game's time scale does not slow, at most four in
///     one frame: a longer stall is dropped, not caught up. The stick and fire are read fresh every
///     frame; a press (confirm, back, pause) waits for the next step, so none falls between two.
///   - <b>A picture</b> each frame it stepped, painted by the game's own renderer into the game's own
///     400x240 pixels and shown in the window's picture; while paused, every frame.
///   - <b>Paused</b> while the game's window is not the one in front, dimmed with the arcade's own
///     PAUSED box.
///   - <b>Its list of sound events emptied every frame</b>: the machine only ever adds to it, for a
///     host's sound to play, and there is no sound here.
///   - <b>Its records kept</b> in the mod's own storage whenever one is beaten, and once more as it
///     closes, when a game still running counts as it does when a player walks away from the
///     developers' own hosts.
///
/// Nothing here ever makes the developers' own hosts or their PlayerPrefs store, and nothing the
/// arcade's code does reaches past these objects: no file, no network, no setting of the game's.
/// </summary>
internal sealed class MayhemRun
{
    /// <summary>The arcade's screen in its own pixels: its canvas's constants, which the game keeps no copy of to read.</summary>
    internal const int Wide = 400, High = 240;

    private const float Step = 1f / 60f;
    private const int MostSteps = 4;
    private const float LongestFrame = 0.1f;

    /// <summary>
    /// The arcade's name for its records in its store, which here is only ever its in-memory one:
    /// the best wave goes under this and ".BestWave", the machine's own rule.
    /// </summary>
    private const string RecordsKey = "LB8P.Mayhem";
    private const string WaveSuffix = ".BestWave";

    // In the mod's own storage, between runs (PreviewStore).
    private const string KeptScore = "best.score";
    private const string KeptWave = "best.wave";
    private const int MostKept = 999999999;

    /// <summary>The test driver's presses (<see cref="Drive"/>): each held for one step, with a step of nothing after it.</summary>
    private enum Press { Fire, Confirm, Back, Pause, Up, Down, Left, Right }

    private static readonly Dictionary<string, Press> Presses = new(StringComparer.Ordinal)
    {
        ["fire"] = Press.Fire, ["confirm"] = Press.Confirm, ["back"] = Press.Back, ["pause"] = Press.Pause,
        ["up"] = Press.Up, ["down"] = Press.Down, ["left"] = Press.Left, ["right"] = Press.Right,
    };

    private const int MostPresses = 16;

    private PreviewWindow _window;
    private PreviewPicture _picture;
    private PreviewStore _store;

    private MayhemMachine _machine;
    private MayhemRecords _records;
    private MayhemMemoryStore _memory;
    private MayhemCanvas _canvas;
    private MayhemRenderer _renderer;
    private MayhemKeyboardInput _keys;
    private MayhemBot _bot;
    private Il2CppStructArray<uint> _pixels;
    private Il2CppSystem.Action _onExit;

    private MayhemInput _pending;
    private float _clock;
    private bool _paused, _drawn, _fireReady, _exitAsked;
    private MayhemScreen _screen;

    // The machine's list of sound events, by address, and where in it its count and change count sit.
    private IntPtr _events;
    private int _eventsCount, _eventsVersion;
    private long _dropped;

    private int _keptScore, _keptWave;
    private int _frames, _steps, _draws, _gamesOver;

    // The test driver's hands.
    private readonly Queue<Press> _presses = new();
    private bool _gap, _holdFire;
    private float _steerX, _steerY;
    private string _steering = "none";

    private MayhemRun() { }

    // ------------------------------------------------------------------ is it all there

    /// <summary>
    /// Why this copy cannot run the arcade game, or null: every class of the game's named here is
    /// there, every method this calls (by name and argument count) and every field it reads (by
    /// name), all looked up in the game's own tables, and the arcade's in-memory store can stand for
    /// its store of records. Asked once, from <see cref="MayhemPreview.Available"/>.
    ///
    /// The classes are looked up by name before any of the interop's types for them is touched. Each
    /// of those types looks its class up as it first loads and has the game set the class up at
    /// once, with no check: a class the game no longer has would take the whole game down there,
    /// where a missing name here only keeps this preview shut.
    /// </summary>
    internal static string Check()
    {
        IntPtr machine = Named(Core, "MayhemMachine"), records = Named(Core, "MayhemRecords"), game = Named(Core, "MayhemGame"),
               canvas = Named(Core, "MayhemCanvas"), renderer = Named(Core, "MayhemRenderer"), memory = Named(Core, "MayhemMemoryStore"),
               store = Named(Core, "IMayhemStore"), bot = Named(Core, "MayhemBot"), input = Named(Core, "MayhemInput"),
               keys = Named(Runtime, "MayhemKeyboardInput");

        var classes = new (IntPtr Class, string Name)[]
        {
            (machine, "MayhemMachine"), (records, "MayhemRecords"), (game, "MayhemGame"), (canvas, "MayhemCanvas"),
            (renderer, "MayhemRenderer"), (memory, "MayhemMemoryStore"), (store, "IMayhemStore"), (bot, "MayhemBot"),
            (input, "MayhemInput"), (keys, "MayhemKeyboardInput"),
        };
        foreach (var (klass, name) in classes)
            if (klass == IntPtr.Zero) return $"the game has no {name}";

        var methods = new (IntPtr Class, string Owner, string Name, int Args)[]
        {
            (machine, "MayhemMachine", ".ctor", 4), (machine, "MayhemMachine", "Tick", 1), (machine, "MayhemMachine", "EndPlayer", 0),
            (machine, "MayhemMachine", "get_Screen", 0), (machine, "MayhemMachine", "get_Game", 0),
            (machine, "MayhemMachine", "set_HasPlayer", 1), (machine, "MayhemMachine", "set_HostPaused", 1),
            (machine, "MayhemMachine", "set_AutoPlayer", 1), (machine, "MayhemMachine", "add_ExitRequested", 1),
            (machine, "MayhemMachine", "remove_ExitRequested", 1), (machine, "MayhemMachine", "get_LastScore", 0),
            (machine, "MayhemMachine", "get_LastWave", 0), (machine, "MayhemMachine", "get_LastWasRecord", 0),
            (records, "MayhemRecords", "get_HighScore", 0), (records, "MayhemRecords", "get_BestWave", 0),
            (game, "MayhemGame", "get_Score", 0), (game, "MayhemGame", "get_Wave", 0), (game, "MayhemGame", "get_Lives", 0),
            (game, "MayhemGame", "get_State", 0),
            (canvas, "MayhemCanvas", ".ctor", 0), (renderer, "MayhemRenderer", ".ctor", 1), (renderer, "MayhemRenderer", "Draw", 1),
            (memory, "MayhemMemoryStore", ".ctor", 0), (memory, "MayhemMemoryStore", "SetInt", 2),
            (bot, "MayhemBot", ".ctor", 2), (keys, "MayhemKeyboardInput", ".ctor", 1), (keys, "MayhemKeyboardInput", "Read", 0),
        };
        foreach (var (klass, owner, name, args) in methods)
            if (IL2CPP.il2cpp_class_get_method_from_name(klass, name, args) == IntPtr.Zero)
                return $"the game's {owner} has no {name} taking {args}";

        var fields = new (IntPtr Class, string Owner, string Name)[]
        {
            (machine, "MayhemMachine", "Records"), (machine, "MayhemMachine", "Events"), (canvas, "MayhemCanvas", "Pixels"),
        };
        foreach (var (klass, owner, name) in fields)
            if (IL2CPP.il2cpp_class_get_field_from_name(klass, name) == IntPtr.Zero) return $"the game's {owner} has no {name}";

        if (!IL2CPP.il2cpp_class_is_assignable_from(store, memory))
            return "the arcade's in-memory store is not a store of its records any more";

        // Only now the interop's own types, which must stand for the very classes found by name.
        var wrappers = new (IntPtr Wrapped, IntPtr Named, string Name)[]
        {
            (ClassOf<MayhemMachine>(), machine, "MayhemMachine"), (ClassOf<MayhemRecords>(), records, "MayhemRecords"),
            (ClassOf<MayhemGame>(), game, "MayhemGame"), (ClassOf<MayhemCanvas>(), canvas, "MayhemCanvas"),
            (ClassOf<MayhemRenderer>(), renderer, "MayhemRenderer"), (ClassOf<MayhemMemoryStore>(), memory, "MayhemMemoryStore"),
            (ClassOf<IMayhemStore>(), store, "IMayhemStore"), (ClassOf<MayhemBot>(), bot, "MayhemBot"),
            (ClassOf<MayhemInput>(), input, "MayhemInput"), (ClassOf<MayhemKeyboardInput>(), keys, "MayhemKeyboardInput"),
        };
        foreach (var (wrapped, named, name) in wrappers)
            if (wrapped != named) return $"the interop's {name} is not the game's";
        return null;
    }

    private const string Core = "MushroomMayhem.Core.dll", Runtime = "MushroomMayhem.Runtime.dll", Space = "MushroomMayhem";

    /// <summary>One of the arcade's classes by its name in the game's own tables, or zero, touching no type of the interop's.</summary>
    private static IntPtr Named(string image, string name) => IL2CPP.GetIl2CppClass(image, Space, name);

    /// <summary>The game's own class behind one of the interop's types, or zero. Only for a class already found by name.</summary>
    private static IntPtr ClassOf<T>()
    {
        IntPtr klass = Il2CppClassPointerStore<T>.NativeClassPtr;
        if (klass != IntPtr.Zero) return klass;
        RuntimeHelpers.RunClassConstructor(typeof(T).TypeHandle);
        return Il2CppClassPointerStore<T>.NativeClassPtr;
    }

    // ------------------------------------------------------------------ open and close

    /// <summary>The arcade, up in <paramref name="window"/>, its first picture drawn. Throws when it cannot be made.</summary>
    internal static MayhemRun Start(PreviewWindow window)
    {
        var run = new MayhemRun { _window = window, _store = window.Store };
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
        // What the mod kept from last time, in the arcade's own in-memory store, where the machine
        // reads its records as it is made.
        int high = Kept(KeptScore), wave = Kept(KeptWave);
        _memory = new MayhemMemoryStore();
        _memory.SetInt(RecordsKey, high);
        _memory.SetInt(RecordsKey + WaveSuffix, wave);
        var store = _memory.TryCast<IMayhemStore>();
        if (store == null) throw new InvalidOperationException("the arcade's in-memory store would not stand for its store of records");

        // No settings of its own, so the game's own defaults; a seed from the clock.
        _machine = new MayhemMachine(null, store, Seed(), RecordsKey);
        _records = _machine.Records;
        if (_records == null) throw new InvalidOperationException("the arcade made no records");
        int readHigh = _records.HighScore, readWave = _records.BestWave;
        if (readHigh != high || readWave != wave)
            Plugin.Log.LogWarning($"[preview] mayhem: the arcade read high score {readHigh} and best wave {readWave}, not the kept {high} and {wave}: the kept ones stay");
        // Records only ever go up: one the arcade did not read is never written over.
        _keptScore = Math.Max(high, Math.Clamp(readHigh, 0, MostKept));
        _keptWave = Math.Max(wave, Math.Clamp(readWave, 0, MostKept));

        // A player is at it: fire or confirm starts a game from the title.
        _machine.HasPlayer = true;

        // Its EXIT (from its pause and after a game) asks the host to let the player go: out of the
        // window, here. Without the game's delegate it goes back to its title instead, which is fine.
        try
        {
            _onExit = new Action(ExitChosen);
            _machine.add_ExitRequested(_onExit);
        }
        catch (Exception e)
        {
            _onExit = null;
            Plugin.Log.LogWarning($"[preview] mayhem: the arcade's EXIT will go back to its title, not leave the window: {e.Message}");
        }

        _canvas = new MayhemCanvas();
        _renderer = new MayhemRenderer(_canvas);
        _pixels = _canvas.Pixels;
        if (_pixels == null || _pixels.Length != Wide * High)
            throw new InvalidOperationException($"the arcade's screen is {(_pixels == null ? 0 : _pixels.Length)} pixels, not {Wide}x{High}");

        // The developers' own keyboard and pad reader, as their hosts inside the game make it: ESC and
        // START are the host's (the window's way out), never the arcade's pause.
        _keys = new MayhemKeyboardInput(true);

        FindEvents();

        _picture = _window.Picture(Wide, High, topRowFirst: true);
        _screen = _machine.Screen;
        Draw();
        Plugin.Log.LogInfo($"[preview] mayhem: open: records high score {_keptScore}, best wave {_keptWave}; silent; " +
                           $"EXIT {(_onExit != null ? "leaves the window" : "goes back to its title")}; " +
                           $"its sound events {(_events != IntPtr.Zero ? "emptied every frame" : "not emptied")}");
    }

    /// <summary>A number the mod kept, never below nothing or beyond what the arcade can show.</summary>
    private int Kept(string key) => Math.Clamp(_store.GetInt(key), 0, MostKept);

    private static uint Seed()
    {
        uint seed = unchecked((uint)Environment.TickCount * 2654435761u);
        return seed != 0u ? seed : 1u;
    }

    private void ExitChosen() => _exitAsked = true;

    /// <summary>
    /// Where the machine's list of sound events keeps its count: the list through the machine's
    /// field of that name, and its count and change count through the list's own fields' names, all
    /// read from the game's own tables, so no wrapper of a generic list of the game's is needed.
    /// Emptied as the developers' hosts empty it: count to nothing, one more change. Not found, the
    /// list is left to grow (a few bytes a step) and the log says so.
    /// </summary>
    private void FindEvents()
    {
        _events = IntPtr.Zero;
        try
        {
            IntPtr machineClass = IL2CPP.il2cpp_object_get_class(_machine.Pointer);
            IntPtr field = machineClass != IntPtr.Zero ? IL2CPP.il2cpp_class_get_field_from_name(machineClass, "Events") : IntPtr.Zero;
            uint at = field != IntPtr.Zero ? IL2CPP.il2cpp_field_get_offset(field) : 0u;
            if (at < 2u * (uint)IntPtr.Size || at > 4096u) { SayEvents($"the machine's list is at {at}"); return; }

            IntPtr list = Marshal.ReadIntPtr(_machine.Pointer, (int)at);
            IntPtr listClass = list != IntPtr.Zero ? IL2CPP.il2cpp_object_get_class(list) : IntPtr.Zero;
            if (listClass == IntPtr.Zero) { SayEvents("the machine has no list"); return; }

            IntPtr count = IL2CPP.il2cpp_class_get_field_from_name(listClass, "_size");
            IntPtr version = IL2CPP.il2cpp_class_get_field_from_name(listClass, "_version");
            uint countAt = count != IntPtr.Zero ? IL2CPP.il2cpp_field_get_offset(count) : 0u;
            uint versionAt = version != IntPtr.Zero ? IL2CPP.il2cpp_field_get_offset(version) : 0u;
            if (countAt < 2u * (uint)IntPtr.Size || countAt > 256u || versionAt < 2u * (uint)IntPtr.Size || versionAt > 256u || countAt == versionAt)
            {
                SayEvents($"the list's count is at {countAt} and its change count at {versionAt}");
                return;
            }
            int now = Marshal.ReadInt32(list, (int)countAt);
            if (now < 0 || now > 1 << 20) { SayEvents($"the list says it holds {now}"); return; }

            _events = list;
            _eventsCount = (int)countAt;
            _eventsVersion = (int)versionAt;
        }
        catch (Exception e) { SayEvents(e.Message); }
    }

    private static void SayEvents(string why) =>
        Plugin.Log.LogWarning($"[preview] mayhem: its list of sound events is left to grow while it is open: {why}");

    private void EmptyEvents()
    {
        if (_events == IntPtr.Zero) return;
        int count = Marshal.ReadInt32(_events, _eventsCount);
        if (count == 0) return;
        _dropped += count;
        Marshal.WriteInt32(_events, _eventsCount, 0);
        Marshal.WriteInt32(_events, _eventsVersion, unchecked(Marshal.ReadInt32(_events, _eventsVersion) + 1));
    }

    /// <summary>Closed: a game still running counted, the records kept, every one of the game's objects let go. Never throws.</summary>
    internal void Stop()
    {
        if (_machine != null)
        {
            // As when a player walks away from the developers' own hosts: a game still running is
            // over and its score counts. It never asks to leave from here.
            try { _machine.EndPlayer(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] mayhem: the running game could not be counted: {e.Message}"); }
            try { KeepRecords(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[preview] mayhem: the records could not be kept: {e.Message}"); }
            if (_onExit != null)
            {
                try { _machine.remove_ExitRequested(_onExit); }
                catch { /* the machine goes with this run anyway */ }
            }
        }
        Plugin.Log.LogInfo($"[preview] mayhem: closed after {_frames} frame(s), {_steps} step(s), {_gamesOver} game(s) over; " +
                           $"records high score {_keptScore}, best wave {_keptWave}; {_dropped} sound event(s) dropped");
        Drop();
    }

    /// <summary>Every reference let go: the game's objects are its own garbage once nothing holds them.</summary>
    private void Drop()
    {
        _events = IntPtr.Zero;
        _machine = null;
        _records = null;
        _memory = null;
        _canvas = null;
        _renderer = null;
        _keys = null;
        _bot = null;
        _pixels = null;
        _onExit = null;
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

        // The developers' own hosts stop the game while their window is not the one in front.
        bool paused = !MayhemPreview.IgnoreFocus && !Application.isFocused;
        if (paused != _paused)
        {
            _paused = paused;
            _machine.HostPaused = paused;
        }

        // Once a frame: its presses are this frame's only. Fire still held from the key or button
        // that opened the window does not count until it has been let go.
        var read = _keys.Read();
        if (!read.Fire) _fireReady = true;
        else if (!_fireReady) read.Fire = false;

        _pending.X = read.X;
        _pending.Y = read.Y;
        _pending.Fire = read.Fire;
        _pending.Confirm |= read.Confirm;
        _pending.Back |= read.Back;
        _pending.Pause |= read.Pause;

        bool stepped = false;
        if (paused)
        {
            _pending.Confirm = _pending.Back = _pending.Pause = false;
            _clock = 0f;
        }
        else
        {
            _clock += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            int steps = 0;
            while (_clock >= Step && steps < MostSteps)
            {
                _clock -= Step;
                steps++;
                _machine.Tick(Driven(_pending));
                _pending.Confirm = _pending.Back = _pending.Pause = false;
                stepped = true;
            }
            if (steps == MostSteps) _clock = 0f;
            _steps += steps;
        }

        EmptyEvents();
        if (stepped || !_drawn || paused) Draw();
        Watch();
    }

    private void Draw()
    {
        _renderer.Draw(_machine);
        _picture.Upload(_pixels);
        _drawn = true;
        _draws++;
    }

    /// <summary>
    /// After the frame's steps: the arcade's screen changes for the log, its records, its EXIT. The
    /// records change only as the screen does (a game over, its EXIT back to the title), so they are
    /// read only then, and once more as it closes.
    /// </summary>
    private void Watch()
    {
        var screen = _machine.Screen;
        if (screen != _screen)
        {
            var was = _screen;
            _screen = screen;
            if (screen == MayhemScreen.GameOver)
            {
                _gamesOver++;
                Plugin.Log.LogInfo($"[preview] mayhem: game over: score {_machine.LastScore}, wave {_machine.LastWave}" +
                                   $"{(_machine.LastWasRecord ? ", a new high score" : "")}");
            }
            else Plugin.Log.LogInfo($"[preview] mayhem: {was} -> {screen}");
            KeepRecords();
        }

        if (_exitAsked)
        {
            _exitAsked = false;
            Plugin.Log.LogInfo("[preview] mayhem: the arcade's own EXIT was chosen: the window closes");
            _window?.Leave();
        }
    }

    /// <summary>A beaten record into the mod's own storage, at once: records only ever go up.</summary>
    private void KeepRecords()
    {
        if (_records == null || _store == null) return;
        int high = Math.Clamp(_records.HighScore, 0, MostKept), wave = Math.Clamp(_records.BestWave, 0, MostKept);
        if (high <= _keptScore && wave <= _keptWave) return;
        _keptScore = Math.Max(high, _keptScore);
        _keptWave = Math.Max(wave, _keptWave);
        _store.Set(KeptScore, _keptScore);
        _store.Set(KeptWave, _keptWave);
        _store.Save();
        Plugin.Log.LogInfo($"[preview] mayhem: a record kept in the mod's own storage: high score {_keptScore}, best wave {_keptWave}");
    }

    // ------------------------------------------------------------------ the test driver

    /// <summary>The input for one step, with the test driver's hands on it: its steering and fire, and one press a step with a step of nothing between.</summary>
    private MayhemInput Driven(MayhemInput input)
    {
        if (_steerX != 0f || _steerY != 0f)
        {
            input.X = _steerX;
            input.Y = _steerY;
        }
        if (_holdFire) input.Fire = true;
        if (_gap)
        {
            // Let go for a step, so the next press of the same key is a press again (menus move on an edge).
            _gap = false;
            return input;
        }
        if (_presses.Count == 0) return input;

        _gap = true;
        switch (_presses.Dequeue())
        {
            case Press.Fire: input.Fire = true; break;
            case Press.Confirm: input.Confirm = true; break;
            case Press.Back: input.Back = true; break;
            case Press.Pause: input.Pause = true; break;
            case Press.Up: input.Y = 1f; break;
            case Press.Down: input.Y = -1f; break;
            case Press.Left: input.X = -1f; break;
            case Press.Right: input.X = 1f; break;
        }
        return input;
    }

    internal string State()
    {
        if (_machine == null) return "not running";
        var game = _machine.Game;
        string play = game != null ? $"score {game.Score}, wave {game.Wave}, lives {game.Lives}, {game.State}" : "none";
        string hands = (_bot != null ? "the game's own bot" : "the keys") +
                       (_holdFire ? ", fire held" : "") + (_steering != "none" ? $", steering {_steering}" : "") +
                       (_presses.Count > 0 ? $", {_presses.Count} press(es) waiting" : "");
        return $"{_machine.Screen}; its game: {play}; records: high score {_records.HighScore}, best wave {_records.BestWave} " +
               $"(kept {_keptScore}, {_keptWave}); {_frames} frame(s), {_steps} step(s), {_draws} picture(s), {_gamesOver} game(s) over; " +
               $"{_dropped} sound event(s) dropped{(_events == IntPtr.Zero ? " (the list is not emptied)" : "")}; " +
               $"{(_paused ? "paused (the game's window is not in front)" : "running")}; played by {hands}; " +
               $"EXIT {(_onExit != null ? "leaves the window" : "goes back to its title")}; picture {(_picture != null ? _picture.Describe() : "none")}";
    }

    /// <summary>
    /// The test driver's <c>preview do ...</c>: only what the arcade's player could do (its keys,
    /// one press or held) and its own bot playing, or its records read. Null for a line it does not know.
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
                if (!Presses.TryGetValue(what, out var press)) return "press fire|confirm|back|pause|up|down|left|right";
                if (_presses.Count >= MostPresses) return $"{MostPresses} presses are waiting already";
                _presses.Enqueue(press);
                return $"{what}: pressed for one step, after {_presses.Count - 1} waiting";
            }
            case "hold":
                if (what != "fire" || words.Length < 3 || (words[2] != "on" && words[2] != "off")) return "hold fire on|off";
                _holdFire = words[2] == "on";
                return _holdFire ? "fire held" : "fire let go";
            case "steer":
                switch (what)
                {
                    case "left": _steerX = -1f; _steerY = 0f; break;
                    case "right": _steerX = 1f; _steerY = 0f; break;
                    case "up": _steerX = 0f; _steerY = 1f; break;
                    case "down": _steerX = 0f; _steerY = -1f; break;
                    case "none": _steerX = _steerY = 0f; break;
                    default: return "steer left|right|up|down|none";
                }
                _steering = what;
                return what == "none" ? "the keys steer" : $"steering {what}";
            case "bot":
            {
                if (what == "off")
                {
                    _machine.AutoPlayer = null;
                    _bot = null;
                    return "the keys play";
                }
                float skill = 1f;
                if (what != "on" || (words.Length > 2 && !float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out skill)))
                    return "bot on [skill, 0 to 1]|off";
                skill = Mathf.Clamp01(skill);
                _bot = new MayhemBot(skill, Seed());
                _machine.AutoPlayer = _bot;
                return $"the game's own bot plays the player's games (skill {skill.ToString("0.##", CultureInfo.InvariantCulture)}); a game starts with 'press confirm'";
            }
            case "records":
                return $"the arcade's: high score {_records.HighScore}, best wave {_records.BestWave}; " +
                       $"the mod's storage: high score {_store.GetInt(KeptScore)}, best wave {_store.GetInt(KeptWave)} ({_store.Describe()})";
        }
        return null;
    }
}
