using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P.Maps;

/// <summary>
/// A map's own start music and match music (its definition's "audio.start" and "audio.music"), for this player only.
///
/// Both are played by the game's own sources, with its mixer groups, so the player's sliders hold, and they come
/// and go when the game's music does:
///
/// <code>
/// start   the game's start music begins on every copy when the match does (Manager.EnterSfx; in Liar's Dice a
///         source of its own table, which is muted instead). Right after that, in the same frame, the map's clip
///         is put on EnterSfx and played instead, once. While the loading picture still hides the table it waits,
///         and begins as the picture gives way (MapScore.Start).
/// match   the game plays its bar music from 7.5 s after the start on (Manager.Music), pauses it for each shot and
///         switches it off for the winner music. That stays the clock of everything here: between the map's
///         pieces the source keeps the game's own clip, looped and silent, so whether it plays always says what
///         the game wants. A piece is put on only while it does, once the start music is over.
/// round   the short music the game has for a new round in Deck and Chaos stays, over a piece as over the bar's
///         own. The first comes 16 s or more after the start: a start music that still plays makes way for it.
/// </code>
///
/// Music is background here: people talk over voice chat while it plays. So the map's is heard flat, equally loud at every
/// seat (the Underground's own bar music comes from a point in the room, 5 dB louder at one seat than at another), and
/// its volume has a top (MapStartMusic, MapMatchMusic). Nothing scales the volumes: there is no MapAudio gain.
///
/// The game's clips, volumes, loop and space settings go back whenever the map does (<see cref="MapGone"/>), which is
/// before its bundles close: a source left with an unloaded clip would be silent from then on. A fault does the
/// same and leaves the game's music alone for the rest of the session; the map stays.
/// </summary>
internal static class MapMusic
{
    private const float LookEvery = 0.1f;
    /// <summary>Music that makes way for something else: quick, but no click.</summary>
    private const float FadeOut = 0.6f;
    private const float FadeIn = 2.5f;
    /// <summary>A slow frame counts as this much of a fade at most.</summary>
    private const float FadeStep = 0.1f;

    /// <summary>What a source had when the game last set it.</summary>
    private struct Own
    {
        internal AudioClip Clip;
        internal float Volume;
        internal bool Loop;
        /// <summary>0 is flat, 1 a point in the room. One number in every bar's sources, so it goes back exactly.</summary>
        internal float Blend;

        internal static Own Of(AudioSource s) => new() { Clip = s.clip, Volume = s.volume, Loop = s.loop, Blend = s.spatialBlend };

        /// <summary>All of it on the source again. The clip only if it is another: setting one stops the source.</summary>
        internal void Back(AudioSource s)
        {
            if (s.clip != Clip) s.clip = Clip;
            s.volume = Volume;
            s.loop = Loop;
            s.spatialBlend = Blend;
        }
    }

    private static bool _off;
    private static bool _patched;

    // The game's sources, while its bar is up. Unity's null once the scene has gone.
    private static AudioSource _music, _enter;
    private static Own _ownMusic, _ownEnter;
    /// <summary>Liar's Dice's start music: it begins by itself when that table's screen is switched on.</summary>
    private static AudioSource _intro;
    /// <summary>The game's music for a new round, one for each mode that has any; switched on by the card animation.</summary>
    private static readonly List<AudioSource> _rounds = new();
    private static readonly HashSet<string> _told = new(StringComparer.Ordinal);

    // The map's.
    private static string _id;
    private static MapStartMusic _startDef;
    private static MapMatchMusic _musicDef;
    private static AudioClip _start;
    private static AudioClip[] _pieces;
    private static bool _up;            // a map with music of its own is shown
    private static bool _in;            // ...and the player's switch let it in
    private static MapScore _score;     // the match music, or null: the bar's

    // The start music.
    private static bool _held;          // the game has begun it, and it waits for the room
    private static float _heldAt;
    private static AudioSource _theirs; // what the game plays its own on in this mode, or null
    private static bool _startOn;       // the map's clip is on the source
    private static bool _hush;          // it is on its way out
    private static bool _duck;          // the bar's music waits for the start music's end

    private static bool _turn;          // one clip is being changed for another on it, in the middle of music the game wants
    private static bool _wanted;        // the game had music playing at the last look
    private static float _next;

    /// <summary>The player's switch, and nothing has gone wrong this session.</summary>
    private static bool On => !_off && Plugin.MapMusic != null && Plugin.MapMusic.Value;

    internal static void Install(Func<Type, string, bool, bool> apply) =>
        _patched = apply(typeof(StartPatch), "custom maps: a map's own start music", false);

    // ---------------------------------------------------------------- from the loader

    /// <summary>
    /// The map's bundles are open: ask for its music now, so it is in memory when it is wanted (a clip may be
    /// imported without "preload"). Says what it found, or null when the map has none of its own.
    /// </summary>
    internal static string Prepare(MapDefinition def)
    {
        if (_off || def == null) return null;
        try
        {
            string said = null;
            Lowered(def);
            if (def.Start != null) said = Ask(def.Start.Clip);
            if (def.Music != null)
                foreach (string name in def.Music.Clips) said = (said != null ? said + ", " : "") + Ask(name);
            return said != null ? $"music: {said}" : null;
        }
        catch (Exception e) { Fault(e); return null; }
    }

    /// <summary>One line a session for a map whose definition asks for louder music than a map may have.</summary>
    private static void Lowered(MapDefinition def)
    {
        string Of(string what, float asked, float volume) => asked > volume ? FormattableString.Invariant($"{what} from {asked:0.###} to {volume:0.###}") : null;
        string start = def.Start != null ? Of("start music", def.Start.Asked, def.Start.Volume) : null;
        string match = def.Music != null ? Of("match music", def.Music.Asked, def.Music.Volume) : null;
        if ((start ?? match) == null || !_told.Add("lowered " + def.Id)) return;
        MapApi.Log($"music: {def.Id} asks for more than a map may have, so that voices stay clear; brought down: {start}{(start != null && match != null ? ", " : "")}{match}");
    }

    private static string Ask(string name)
    {
        var clip = MapAudio.Clip(name);
        if (clip == null) return $"{name} is not in the bundles";
        // The engine's clean-up between scenes drops what only this code holds.
        clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        return $"{name} ({clip.length:F1} s)";
    }

    /// <summary>The room is in view, or about to be.</summary>
    internal static void MapUp(MapDefinition def)
    {
        try
        {
            _id = def?.Id;
            _startDef = _testStart ?? def?.Start;
            _musicDef = _testMusic ?? def?.Music;
            _up = _startDef != null || _musicDef != null;
            _in = false;
            _next = 0f;
        }
        catch (Exception e) { Fault(e); }
    }

    /// <summary>
    /// The map goes, or is gone, and its bundles close next: nothing of it may be left on the game's sources. Even
    /// after a fault this looks again.
    /// </summary>
    internal static void MapGone()
    {
        try
        {
            Leave("the map is gone");
            _up = false;
            // The table's scene went first (the host left, the connection dropped): there is nothing to play on.
            if (_music == null || _enter == null) Forget();
            else
            {
                // It was waiting for a room that will not come.
                if (_held) Decide(Time.unscaledTime, false);
                if (!_duck) Forget();
            }
        }
        catch (Exception e) { Fault(e); }
        _up = false;
        _id = null;
        _startDef = null;
        _musicDef = null;
        _start = null;
        _pieces = null;
    }

    /// <summary>
    /// Every frame. <paramref name="coming"/>: this copy will show, or shows, a map. A field or two when there is
    /// nothing to do; ten looks a second while a map's music is on, and one a frame only through a fade, a piece's
    /// last second and the wait for the room.
    /// </summary>
    internal static void Frame(bool coming)
    {
        if (_off || !(_up || _held || _startOn || _duck)) return;
        float now = Time.unscaledTime;
        if (now < _next) return;
        _next = now + LookEvery;
        try { Look(now, coming); }
        catch (Exception e) { Fault(e); }
    }

    // ---------------------------------------------------------------- the looks

    private static void Look(float now, bool coming)
    {
        if (_up && On != _in)
        {
            if (_in) Leave("Map Music is off");
            else Enter();
        }
        if (_music is null || _enter is null) return;   // none taken yet
        // The scene has gone, and its sources with it. Should one of them be left, it is the game's again.
        if (_music == null || _enter == null) { Leave("the table is gone"); Forget(); return; }

        if (_held) Decide(now, coming);
        if (_startOn && !_enter.isPlaying) StartOver();

        // Switched off by the game for the winner music: from here on that is all there is.
        bool there = _music.isActiveAndEnabled;
        bool playing = there && _music.isPlaying;
        if (_startOn)
        {
            // The game stops its music for a shot or for the winner, or plays the first round's: the map's start music
            // makes way for that as well.
            string by = _hush ? null : !there ? "the winner music" : _wanted && !playing ? "a shot" : Round() ? "the round's music" : null;
            if (by != null) { _hush = true; MapApi.Log($"music: the start music makes way for {by}"); }
            if (_hush)
            {
                float left = Mathf.MoveTowards(_enter.volume, 0f, Step(_startDef?.Volume ?? 1f, FadeOut));
                _enter.volume = left;
                _next = 0f;
                if (left <= 0f) { _enter.Stop(); StartOver(); }
            }
        }
        _wanted = playing;
        if (!there) { if (!_startOn && !_held) _duck = false; return; }

        // Start music, the game's or the map's.
        bool wait = _held || _enter.isPlaying || (_intro != null && !_intro.mute && _intro.isPlaying);
        // A piece does not begin under the round's music. One that is on goes on, as the bar's does.
        if (_score != null) Match(now, wait || (!_score.On && Round()), playing);
        else Bar(wait, playing);
    }

    /// <summary>The game's music for a new round is to be heard.</summary>
    private static bool Round()
    {
        foreach (var s in _rounds)
            if (s != null && s.isPlaying) return true;
        return false;
    }

    /// <summary>The map's pieces, and between them the game's own clip, silent.</summary>
    private static void Match(float now, bool startOn, bool playing)
    {
        var next = _pieces[_score.Index];
        if (next.loadState == AudioDataLoadState.Failed) throw new InvalidOperationException($"{next.name} could not be loaded");
        bool free = !_score.On && _music.volume <= 0f && next.loadState == AudioDataLoadState.Loaded;
        bool was = _score.On;
        switch (_score.Look(now, startOn, free, playing, was ? _music.time : 0f, was ? _music.clip.length : 0f))
        {
            case MapScore.Act.Piece:
                next = _pieces[_score.Index];
                _turn = true;
                _music.clip = next;
                _music.loop = true;
                _music.volume = _score.Soft ? 0f : _musicDef.Volume;
                _music.spatialBlend = 0f;
                _music.Play();
                _turn = false;
                _score.Begun();
                Said("match music", next, _musicDef.Volume, _music, _ownMusic, "");
                break;
            case MapScore.Act.LastLap:
                _music.loop = false;
                break;
            case MapScore.Act.Quiet:
                _turn = true;
                Silent();
                _music.Play();
                _turn = false;
                MapApi.Log($"music: quiet{(_score.Gap > 0f ? $" for {_score.Gap:F0} s, then" : ", next")} {_pieces[_score.Index].name}");
                break;
        }

        float target = _score.On ? _musicDef.Volume : 0f;
        float volume = _music.volume;
        if (_score.On)
        {
            if (playing && volume != target) { _music.volume = Mathf.MoveTowards(volume, target, Step(target, FadeIn)); _next = 0f; }
            // Its end is looked for every frame: the next piece, or the quiet, follows at once.
            if (!_score.Endless && playing && _music.clip.length - _music.time < MapScore.LastLapAt + LookEvery) _next = 0f;
        }
        else if (volume > 0f)
        {
            // The bar's own music was to be heard when the room came in late.
            _music.volume = playing ? Mathf.MoveTowards(volume, 0f, Step(_ownMusic.Volume, FadeOut)) : 0f;
            _next = 0f;
        }
    }

    /// <summary>A map with start music only: the bar's music waits for the end of it, then comes in.</summary>
    private static void Bar(bool startOn, bool playing)
    {
        if (!_duck) return;
        float volume = _music.volume;
        if (startOn)
        {
            if (volume > 0f) _music.volume = 0f;
            return;
        }
        if (playing && volume < _ownMusic.Volume)
        {
            _music.volume = Mathf.MoveTowards(volume, _ownMusic.Volume, Step(_ownMusic.Volume, FadeIn));
            _next = 0f;
            return;
        }
        _music.volume = _ownMusic.Volume;
        _duck = false;
        if (!_up) Forget();
    }

    private static float Step(float full, float seconds) => full * Mathf.Min(Time.unscaledDeltaTime, FadeStep) / seconds;

    // ---------------------------------------------------------------- in and out

    /// <summary>The map is up and the switch is on: its clips, and the bar's music quiet from here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Enter()
    {
        var m = Manager.Instance;
        if (m == null) return;   // asked again at the next look
        Know(m);
        _in = true;
        _start = _startDef != null ? Find(_startDef.Clip) : null;
        if (_startDef != null && _start == null) MapApi.Log($"music: {_id} has no clip {_startDef.Clip}; the game's start music stays");
        _pieces = null;
        _score = null;
        if (_musicDef == null) return;
        var pieces = new List<AudioClip>();
        foreach (string name in _musicDef.Clips)
        {
            var clip = Find(name);
            if (clip != null) pieces.Add(clip);
            else MapApi.Log($"music: {_id} has no clip {name}; {(_musicDef.Clips.Length > 1 ? "it is left out" : "the bar's music stays")}");
        }
        if (pieces.Count == 0) return;
        _pieces = pieces.ToArray();
        var random = new System.Random();
        _score = new MapScore(_pieces.Length, _musicDef.GapMin, _musicDef.GapMax, random.NextDouble);
        // Usually the game has not begun its music yet, and never will be heard. When it plays, it fades out (Match).
        if (!(_music.isActiveAndEnabled && _music.isPlaying)) Silent();
        else _music.loop = true;
    }

    /// <summary>The game's own clip on its music source, looped and unheard: it plays, pauses and stops as the game says.</summary>
    private static void Silent()
    {
        _music.volume = 0f;
        if (_music.clip != _ownMusic.Clip) _music.clip = _ownMusic.Clip;
        _music.loop = true;
        _music.spatialBlend = _ownMusic.Blend;
    }

    /// <summary>
    /// Everything of the map's off the game's sources, and theirs back, now. What the game wants of its music goes
    /// on: playing plays, and paused stays paused at the beginning, so that the game's next step finds it as it left it.
    /// </summary>
    private static void Leave(string why)
    {
        bool had = _score != null || _startOn || _duck;
        if (_enter != null && _startOn) { _enter.Stop(); StartOver(); }
        if (_music != null && (_score != null || _duck))
        {
            // A fault between two clips: the change has stopped the source, and the game still wants music.
            bool piece = _turn || (_score != null && _score.On);
            bool playing = _music.isPlaying || _turn || (piece && _score != null && _score.Over(_music.time, _music.clip != null ? _music.clip.length : 0f));
            _ownMusic.Back(_music);
            if (piece && _music.isActiveAndEnabled)
            {
                _music.Play();
                if (!playing) _music.Pause();
            }
        }
        _score = null;
        _duck = _turn = false;
        _in = false;
        if (!had || _music == null) return;
        MapApi.Log($"music: {why}; the game's own is back ({Name(_music.clip)} at {_music.volume:F2}, {Name(_enter != null ? _enter.clip : null)} at {(_enter != null ? _enter.volume : 0f):F2})");
    }

    /// <summary>The bar's scene has gone, and its sources: only what was asked of the engine is taken back.</summary>
    private static void Forget()
    {
        Free(_ownMusic.Clip);
        Free(_ownEnter.Clip);
        if (_intro != null) _intro.mute = false;
        _music = _enter = _intro = _theirs = null;
        _rounds.Clear();
        _ownMusic = _ownEnter = default;
        _score = null;
        _held = _startOn = _hush = _duck = _turn = _wanted = _in = false;
        // Not asked again until the next room.
        _up = false;
    }

    /// <summary>The game's sources and what they hold, taken once for each bar.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Know(Manager m)
    {
        if (_music != null && _enter != null) return;
        bool up = _up;
        Forget();
        _up = up;
        _music = m.Music;
        _enter = m.EnterSfx;
        if (_music == null || _enter == null) throw new InvalidOperationException("the game's music sources are not there");
        _ownMusic = Own.Of(_music);
        _ownEnter = Own.Of(_enter);
        Keep(_ownMusic.Clip);
        Keep(_ownEnter.Clip);
        var dice = m.GetComponent<DiceGamePlayManager>();
        if (dice != null && dice.DiceGameUI != null)
            foreach (var s in dice.DiceGameUI.GetComponentsInChildren<AudioSource>(true))
                if (_intro == null && s.playOnAwake && s.outputAudioMixerGroup == _enter.outputAudioMixerGroup) _intro = s;
        var table = m.transform.parent;
        if (table != null)
            foreach (var s in table.GetComponentsInChildren<AudioSource>(true))
                if (s.name == "NewRoundStartsMusic") _rounds.Add(s);
        Tell("bar music", _music);
        Tell("start music", _enter);
        Tell("start music in Liar's Dice", _intro);
        if (_rounds.Count > 0) Tell("music for a new round", _rounds[0]);
        Tell("winner music", m.WinnerMusic);
    }

    // While ours is on the source nothing in the scene holds the game's clip, and the engine's clean-up would unload it.
    private static void Keep(AudioClip clip) { if (clip != null) clip.hideFlags |= HideFlags.DontUnloadUnusedAsset; }
    private static void Free(AudioClip clip) { if (clip != null) clip.hideFlags &= ~HideFlags.DontUnloadUnusedAsset; }

    // ---------------------------------------------------------------- the start music

    /// <summary>The game has just begun its start music on this copy, host or guest.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Began(Manager m)
    {
        if (!On) return;
        var def = MapLoader.Sounding(out bool coming);
        var start = _testStart ?? def?.Start;
        if (def == null || start == null || m.mode == CustomNetworkManager.GameMode.Arena) return;
        Know(m);
        if (_startOn)
        {
            // Again in the same scene (a test): the game may have put its own clip on already.
            if (_enter.clip == _start) _enter.clip = _ownEnter.Clip;
            _enter.volume = _ownEnter.Volume;
            _enter.loop = _ownEnter.Loop;
            _enter.spatialBlend = _ownEnter.Blend;
            _startOn = false;
        }
        // The game sets this clip by the mode, just before it plays it.
        if (_enter.clip != _ownEnter.Clip) { Free(_ownEnter.Clip); _ownEnter = Own.Of(_enter); Keep(_ownEnter.Clip); }
        bool dice = m.mode == CustomNetworkManager.GameMode.LiarsDice;
        _theirs = dice ? _intro : _enter;
        _enter.Stop();
        // Muted, not stopped: its screen may be switched on a frame before this or a frame after.
        if (dice && _intro != null) _intro.mute = true;
        _held = true;
        _heldAt = Time.unscaledTime;
        _next = 0f;
        if (_up && !_in) Enter();
        Decide(_heldAt, coming);
    }

    private static void Decide(float now, bool coming)
    {
        float held = now - _heldAt;
        bool ready = _up && _in && _start != null && _start.loadState == AudioDataLoadState.Loaded;
        switch (MapScore.Start(ready, coming && On, MapOpening.Covering, held))
        {
            case MapScore.StartCall.Wait:
                _next = 0f;
                return;
            case MapScore.StartCall.Map:
                // Said first: whatever goes wrong from here on, the source is put back, and the game's own is played.
                _startOn = _duck = true;
                _hush = false;
                _enter.clip = _start;
                _enter.loop = false;
                _enter.volume = _startDef.Volume;
                // The game's is flat in every bar and every mode. This makes sure of the map's.
                _enter.spatialBlend = 0f;
                _enter.Play();
                _held = false;
                Said("start music", _start, _startDef.Volume, _enter, _theirs == null ? default : _theirs == _enter ? _ownEnter : Own.Of(_theirs), Waited(held));
                break;
            default:
                _held = false;
                Theirs();
                // It began late, so the bar's music, which the game starts by its own clock, waits for it.
                _duck = _theirs != null && held > 0f;
                if (_theirs != null) MapApi.Log($"music: the game's own start music plays{Waited(held)}: {(!On ? "Map Music is off" : _up ? "the map's is not loaded" : "the map is not in view")}");
                break;
        }
        // Before the game's music can be heard.
        if (_duck && _score == null) _music.volume = 0f;
    }

    /// <summary>The game's own start music after all, from its beginning.</summary>
    private static void Theirs()
    {
        if (_theirs == null) return;
        if (_theirs == _intro)
        {
            _intro.mute = false;
            // Its screen is not on yet: it will begin by itself. On a screen that is on it does that only once, so it is
            // played from here, also when it was stopped for the map's (a fault as that began).
            if (!_intro.isActiveAndEnabled) return;
        }
        _theirs.Play();
    }

    private static string Waited(float held) =>
        held > 0f ? $", {held:F1} s after the start, {(MapOpening.Covering ? "behind the loading picture" : "as the loading picture goes")}" : "";

    /// <summary>The map's start music has ended, or was ended: the source is the game's again.</summary>
    private static void StartOver()
    {
        _startOn = _hush = false;
        _ownEnter.Back(_enter);
        // The game's may be longer than the map's: no last seconds of it.
        if (_intro != null && _intro.mute) { _intro.Stop(); _intro.mute = false; }
        MapApi.Log("music: the start music is over");
    }

    // ---------------------------------------------------------------- faults and words

    private static void Fault(Exception e)
    {
        _off = true;
        Plugin.Log.LogWarning($"{MapApi.Tag} music: the game's own plays for this session ({e.GetType().Name}: {e.Message})");
        try
        {
            Leave("after a fault");
            if (_held) Theirs();
        }
        catch (Exception inner) { Plugin.Log.LogWarning($"{MapApi.Tag} music: could not put it all back: {inner.Message}"); }
        _held = _startOn = _duck = _turn = false;
        _score = null;
    }

    private static void Said(string what, AudioClip clip, float volume, AudioSource source, Own own, string more) =>
        MapApi.Log($"music: {what} {Name(clip)} ({clip.length:F1} s) at volume {volume:0.###}, {Space(source)}, on the mixer group {Group(source)}, instead of " +
                   (own.Clip != null ? $"the game's {Name(own.Clip)} ({own.Clip.length:F1} s, {own.Volume:F2})" : "none in this mode") + more);

    /// <summary>One of the game's own, the first time it is seen this session.</summary>
    private static void Tell(string what, AudioSource source)
    {
        if (source == null || source.clip == null || !_told.Add(what + source.clip.name)) return;
        MapApi.Log($"music: the game's {what} is {Name(source.clip)}, {source.clip.length:F1} s, volume {source.volume:F2}, " +
                   $"{Space(source)}, mixer group {Group(source)}");
    }

    private static string Space(AudioSource s) => s.spatialBlend > 0f ? "from a point" : "flat";
    private static string Name(AudioClip clip) => clip != null ? $"'{clip.name}'" : "none";
    private static string Group(AudioSource s) => s.outputAudioMixerGroup != null ? s.outputAudioMixerGroup.name : "none";

    // ---------------------------------------------------------------- the driver's "map music"

    private static MapStartMusic _testStart;
    private static MapMatchMusic _testMusic;
    private static readonly Dictionary<string, AudioClip> _tones = new(StringComparer.Ordinal);

    private static AudioClip Find(string name) => _tones.TryGetValue(name, out var tone) ? tone : MapAudio.Clip(name);

    /// <summary>
    /// Test only: tones made here in place of every map's music, from now on, so the whole swap can be seen in the
    /// game before a map has any. The live map takes them at once.
    /// </summary>
    internal static string TestTones(float start, float piece, float gap)
    {
        DropTones();
        _testStart = new MapStartMusic { Clip = Tone("test_start", start, 440f, 660f) };
        _testMusic = new MapMatchMusic
        {
            Clips = new[] { Tone("test_piece_1", piece, 220f, 277f), Tone("test_piece_2", piece, 330f, 415f) },
            GapMin = gap, GapMax = gap,
        };
        Again();
        return $"tones instead of every map's music: start {start:F0} s, two pieces of {piece:F0} s, {gap:F0} s between them. {Describe()}";
    }

    /// <summary>Test only: the maps' own music again.</summary>
    internal static string TestOff()
    {
        Again(() => { _testStart = null; _testMusic = null; });
        DropTones();
        return Describe();
    }

    private static void Again(Action change = null)
    {
        bool shown = MapLoader.Showing;
        var def = MapLoader.Sounding(out _);
        if (shown) MapGone();
        change?.Invoke();
        if (shown) MapUp(def);
    }

    /// <summary>Test only: a fault here at the next look, as a changed game would give.</summary>
    internal static void TestFault() => Fault(new InvalidOperationException("a test asked for it"));

    /// <summary>Test only: the game's start music again, by the call every copy gets from the host.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static string TestStart()
    {
        var m = Manager.Instance;
        if (m == null) return "no table is up";
        m.UserCode_PLayStartsfx();
        return Describe();
    }

    /// <summary>Test only: the bar's music paused or let on, the way the game does it for a shot.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static string TestPause(bool pause)
    {
        var music = Manager.Instance != null ? Manager.Instance.MusicSfx : null;
        if (music == null) return "no table is up";
        if (pause) music.Pause(); else music.UnPause();
        return Describe();
    }

    /// <summary>Whose music is on one of the game's sources: the map's (a piece, or its start music), or the game's.</summary>
    internal static bool Ours(AudioSource s) => s != null && ((_startOn && s == _enter) || (_score != null && _score.On && s == _music));

    /// <summary>For the driver: what is on the game's two sources now.</summary>
    internal static string Describe()
    {
        try
        {
            string s = $"map music {(On ? "on" : _off ? "off after a fault" : "off")}, start patch {(_patched ? "on" : "off")}{(_testStart != null ? ", tones" : "")}";
            if (_music == null || _enter == null) return s + ", no table's sources held";
            return s + $"; start: {Source(_enter)}{(_held ? ", held" : "")}{(_startOn ? ", the map's" : "")}{(_hush ? ", going" : "")}" +
                   (_intro != null && (_intro.isPlaying || _intro.mute) ? $"; Liar's Dice's start: {Source(_intro)}{(_intro.mute ? ", muted" : "")}" : "") + (Round() ? "; the round's music plays" : "") +
                   $"; match: {Source(_music)}, {(_score == null ? _duck ? "waiting for the start music" : "the bar's" : _score.On ? "the map's" : "quiet between the map's")}";
        }
        catch (Exception e) { return $"map music: {e.GetType().Name}: {e.Message}"; }
    }

    private static string Source(AudioSource s) =>
        $"{Name(s.clip)} {(s.isPlaying ? "playing" : "still")} at {s.time:F1} of {(s.clip != null ? s.clip.length : 0f):F1} s, volume {s.volume:0.###}, {Space(s)}{(s.loop ? ", looped" : "")}, group {Group(s)}";

    /// <summary>A chord of two tones that swells and fades, so beginnings, ends and jumps are heard. As loud as a map's file (-20 LUFS). Its name.</summary>
    private static string Tone(string name, float seconds, float low, float high)
    {
        const int rate = 22050;
        int n = Math.Max(rate, (int)(seconds * rate));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate;
            double edge = Math.Min(1.0, Math.Min(t, (n - i) / (double)rate) / 0.05);
            data[i] = (float)(edge * 0.13 * (Math.Sin(2 * Math.PI * low * t) + Math.Sin(2 * Math.PI * high * t) * (0.5 + 0.5 * Math.Sin(2 * Math.PI * 0.5 * t))));
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        if (clip == null || !clip.SetData(data, 0)) throw new InvalidOperationException("this game cannot make a clip");
        clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        _tones[name] = clip;
        return name;
    }

    private static void DropTones()
    {
        if (_tones.Count == 0) return;
        if (_testStart != null) Again(() => { _testStart = null; _testMusic = null; });
        foreach (var clip in _tones.Values)
            if (clip != null) UnityEngine.Object.Destroy(clip);
        _tones.Clear();
    }

    /// <summary>The host tells every copy, itself included, when the start music begins; this runs right after the game's own answer to it.</summary>
    [HarmonyPatch]
    internal static class StartPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Manager), nameof(Manager.UserCode_PLayStartsfx))]
        private static void Played(Manager __instance)
        {
            if (_off) return;
            try { Began(__instance); }
            catch (Exception e) { Fault(e); }
        }
    }
}
