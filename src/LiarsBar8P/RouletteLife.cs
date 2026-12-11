using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The people of the Liar's Roulette preview: in the mod's own solo (<see cref="RouletteSolo"/>),
/// and nowhere else, every character moves as the game's most finished one does.
///
/// <b>What the game ships.</b> In this version of the game only Scubby's Arena animations are
/// complete: standing for the opening and sitting down, the press of either hand, the lever pulled
/// and pushed, the tense wait, looking out at the wheel, winning and dying. Seven other characters'
/// Arena animations hold two of Scubby's (the hands on the desk, and winning) and nothing else;
/// three more have one or two of their own. Every state the game sends a character to exists in
/// each, so a character with nothing in that state falls into its bare default pose, its hips at
/// its feet, for as long as the state lasts. On a person's own press that is the camera, which
/// hangs from the head, dropping under the desk for about a second. And the bots press nothing:
/// the game plays a press only when a person presses, to everyone else.
///
/// <b>What changes, in a solo only.</b>
/// - A character whose own animations are all among Scubby's is given Scubby's whole set as it
///   sits down: the same states, the clips it already had and the ones it lacked. The game already
///   plays Scubby's clips on the other characters' bodies, so nothing new is made.
/// - A character with animations of its own, which Scubby's would replace, keeps them. When the game
///   sends it into a state it has nothing for, it stays in the state it was in instead of falling;
///   when it is shot, it is given Scubby's set to die with.
/// - When a bot bets, the game's own press is played on it, as a person's press is played to
///   everyone else: the button of the colour it put the most on, or its green lever. The game makes
///   no sound for it (that is only for whoever pressed), and nothing is sent anywhere: the solo has
///   nobody else in it.
///
/// Every piece asks for the solo first, so the official Liar's Roulette, the other modes and other
/// players' games never meet any of it. A patch that did not go on keeps the whole preview off
/// (<see cref="Works"/>, read by <see cref="ArenaGuard"/>).
/// </summary>
internal static class RouletteLife
{
    /// <summary>How far a bot's own bet buttons can be from where it sits (metres): its desk is the nearest.</summary>
    private const float Reach = 2.5f;

    /// <summary>Set from <c>Plugin.Load</c>, one for each patch below.</summary>
    internal static bool LendOn { get; set; }
    internal static bool BetsOn { get; set; }
    internal static bool LeverOn { get; set; }

    /// <summary>Every patch went on: without all of them the preview stays off on this game.</summary>
    internal static bool Works => LendOn && BetsOn && LeverOn;

    private static bool InSolo => ArenaGuard.Session == ArenaGuard.Kind.Solo;

    /// <summary>A character seated in this solo, the player as well.</summary>
    internal sealed class Seat
    {
        internal ArenaGameplay Play;
        internal ArenaPlayerState State;
        internal bool Full;
    }

    private static readonly List<Seat> _people = new();

    /// <summary>Everyone seated in this solo, for <see cref="RouletteCrowd"/>; empty outside one.</summary>
    internal static IReadOnlyList<Seat> People => _people;

    /// <summary>Not the player: in a solo the only person is the player, and a bot has no connection of its own.</summary>
    internal static bool IsBot(ArenaPlayerState state) => !state.isLocalPlayer && state.connectionToClient == null;

    /// <summary>Each animator's last state with an animation in it, to go back to.</summary>
    private static readonly Dictionary<IntPtr, (int State, float Time)> _last = new();

    /// <summary>Whether a character's own animations are all in the full set, by its controller.</summary>
    private static readonly Dictionary<int, bool> _fits = new();

    private static RuntimeAnimatorController _full;
    private static IntPtr _fullFrom;
    private static int _lent, _kept, _held, _dying, _presses;
    private static bool _warned, _said;

    private static void WarnOnce(string what)
    {
        if (_warned) return;
        _warned = true;
        Plugin.Log.LogWarning($"[roulette] the characters' moves: {what}");
    }

    // ------------------------------------------------------------------ seated

    /// <summary>A character in the solo, as it appears: counted, and given the full set when its own fits in it.</summary>
    [HarmonyPatch(typeof(ArenaPlayerState), nameof(ArenaPlayerState.OnStartClient))]
    internal static class Seated
    {
        [HarmonyPostfix]
        private static void After(ArenaPlayerState __instance)
        {
            try
            {
                if (!InSolo || __instance == null) return;
                var play = __instance.GetComponent<ArenaGameplay>();
                if (play == null) return;
                var seat = new Seat { Play = play, State = __instance };
                _people.Add(seat);
                var own = play.animator != null ? play.animator.runtimeAnimatorController : null;
                seat.Full = own != null && own == Full();
                if (seat.Full || (!LendToMine && play.isLocalPlayer)) return;
                if (!Fits(own)) { _kept++; return; }
                seat.Full = Give(play.animator);
                if (seat.Full) _lent++;
            }
            catch (Exception e) { WarnOnce($"a character could not be given the full set ({e.GetType().Name}) - it keeps its own"); }
        }
    }

    /// <summary>The full set in place of the character's own. Only a humanoid body can play another's animations.</summary>
    private static bool Give(Animator anim)
    {
        var full = Full();
        if (anim == null || full == null || !anim.isHuman) return false;
        anim.runtimeAnimatorController = full;
        return true;
    }

    /// <summary>The Arena's fullest set of animations: of every character the game can seat, the one with the most.</summary>
    private static RuntimeAnimatorController Full()
    {
        var m = ArenaGamePlayManager.Instance;
        if (m == null) return null;
        if (_full != null && _fullFrom == m.Pointer) return _full;

        _full = null;
        _fullFrom = m.Pointer;
        Consider(m.arenaCharacterPrefab);
        var all = m.arenaCharacterPrefabs;
        for (int i = 0; all != null && i < all.Count; i++) Consider(all[i]);
        if (_full != null && !_said)
        {
            _said = true;
            Plugin.Log.LogInfo($"[roulette] the characters' fullest set of animations: {_full.name}, {_full.animationClips.Length} of them");
        }
        return _full;
    }

    private static void Consider(GameObject prefab)
    {
        var anim = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
        var set = anim != null ? anim.runtimeAnimatorController : null;
        if (set != null && (_full == null || set.animationClips.Length > _full.animationClips.Length)) _full = set;
    }

    /// <summary>
    /// Every animation of the character's own is in the full set: giving it the full set takes nothing
    /// away. Known by name and length, as the game keeps a copy of each borrowed clip with each character.
    /// </summary>
    private static bool Fits(RuntimeAnimatorController own)
    {
        var full = Full();
        if (own == null || full == null) return false;
        int id = own.GetInstanceID();
        if (_fits.TryGetValue(id, out bool fits)) return fits;
        var have = new HashSet<string>();
        foreach (var clip in full.animationClips) if (clip != null) have.Add(Key(clip));
        fits = true;
        foreach (var clip in own.animationClips) if (clip != null && !have.Contains(Key(clip))) fits = false;
        _fits[id] = fits;
        return fits;
    }

    private static string Key(AnimationClip clip) => $"{clip.name}|{clip.length:0.00}";

    // ------------------------------------------------------------------ never into nothing

    /// <summary>
    /// From <see cref="ModTicker"/>'s LateUpdate, once the game's animations have run: a character on
    /// its way into a state with no animation in it stays in the one it was in, and one that has just
    /// died is given the full set to die with. Nothing outside a solo.
    /// </summary>
    internal static void Late()
    {
        if (!InSolo)
        {
            if (_people.Count > 0 || _last.Count > 0) Forget();
            return;
        }
        if (Dev.Enabled) ProbeHead();
        HoldAll();
    }

    /// <summary>
    /// Everyone seated, held out of empty states. A method of its own, as every part of the game it
    /// names is looked up as the method is first run: in a solo, never in a game an update changed.
    /// </summary>
    private static void HoldAll()
    {
        for (int i = _people.Count - 1; i >= 0; i--)
        {
            var seat = _people[i];
            if (seat.Play == null) { _people.RemoveAt(i); continue; }
            var anim = seat.Play.animator;
            if (anim != null && anim.isActiveAndEnabled) Hold(seat, anim);
        }
    }

    private static void Hold(Seat seat, Animator anim)
    {
        IntPtr key = anim.Pointer;
        var now = anim.GetCurrentAnimatorStateInfo(0);
        bool blending = anim.IsInTransition(0);
        if (anim.GetCurrentAnimatorClipInfoCount(0) > 0)
        {
            if (!blending || anim.GetNextAnimatorClipInfoCount(0) > 0)
            {
                _last[key] = (now.fullPathHash, now.normalizedTime);
                return;
            }
            var next = anim.GetNextAnimatorStateInfo(0);
            if (Dies(seat, anim, next.shortNameHash, next.normalizedTime)) return;
            Back(anim, now.fullPathHash, now.normalizedTime, next.shortNameHash);
            return;
        }
        // Already there (a jump, not a blend): back to the last state that had something in it.
        if (Dies(seat, anim, now.shortNameHash, now.normalizedTime)) return;
        if (_last.TryGetValue(key, out var was)) Back(anim, was.State, was.Time, now.shortNameHash);
    }

    /// <summary>
    /// A character that keeps its own animations has none to die with: as it dies, the full set, and
    /// the same state at the same moment. Never back: it stays dead.
    /// </summary>
    private static bool Dies(Seat seat, Animator anim, int state, float time)
    {
        if (seat.Full || seat.State == null || !seat.State.IsDead) return false;
        var own = anim.runtimeAnimatorController;
        if (!Give(anim)) return false;
        if (!anim.HasState(0, state))
        {
            anim.runtimeAnimatorController = own;
            return false;
        }
        seat.Full = true;
        anim.Play(state, 0, time);
        anim.Update(0f);
        _dying++;
        return true;
    }

    private static void Back(Animator anim, int state, float time, int empty)
    {
        anim.Play(state, 0, time);
        anim.Update(0f);
        _held++;
        if (Dev.Enabled) Count($"{anim.runtimeAnimatorController?.name} {empty}");
    }

    private static void Forget()
    {
        if (_lent + _kept + _held + _presses > 0)
            Plugin.Log.LogInfo($"[roulette] the solo's characters: {_lent} given the full set, {_kept} kept their own " +
                               $"({_dying} given it to die with), {_held} times kept out of an empty animation, {_presses} bot presses");
        _people.Clear();
        _last.Clear();
        _fits.Clear();
        _full = null;
        _fullFrom = IntPtr.Zero;
        _lent = _kept = _held = _dying = _presses = 0;
        ForgetTests();
    }

    // ------------------------------------------------------------------ the bots press

    /// <summary>A bot's bet, as the host takes it: the game's own press on the button of the colour it put the most on.</summary>
    [HarmonyPatch(typeof(ArenaPlayerState), nameof(ArenaPlayerState.ServerSetBet))]
    internal static class Bets
    {
        [HarmonyPrefix]
        private static void Before(ArenaPlayerState __instance, out (int Red, int Black) __state)
        {
            __state = (-1, -1);
            try { if (InSolo && __instance != null && IsBot(__instance)) __state = (__instance.RedStake, __instance.BlackStake); }
            catch { }
        }

        [HarmonyPostfix]
        private static void After(ArenaPlayerState __instance, (int Red, int Black) __state)
        {
            if (__state.Red < 0) return;
            try
            {
                int red = __instance.RedStake - __state.Red, black = __instance.BlackStake - __state.Black;
                if (red <= 0 && black <= 0) return;
                var side = red >= black ? ArenaSide.Red : ArenaSide.Black;
                var play = Moving(__instance);
                if (play == null || !RightOf(__instance, side, out bool right)) return;
                play.PlayBetPressLocal(right);
                _presses++;
                if (Dev.Enabled) Pressed(play, side == ArenaSide.Red ? "red" : "black", right ? "right hand" : "left hand");
            }
            catch (Exception e) { WarnOnce($"a bot's press could not be played ({e.GetType().Name})"); }
        }
    }

    /// <summary>A bot's green lever, as the host takes it: the game's own pull, down to put a stake on green and up to take it off.</summary>
    [HarmonyPatch(typeof(ArenaPlayerState), nameof(ArenaPlayerState.ServerSetGreen))]
    internal static class Lever
    {
        [HarmonyPrefix]
        private static void Before(ArenaPlayerState __instance, out int __state)
        {
            __state = -1;
            try { if (InSolo && __instance != null && IsBot(__instance)) __state = __instance.BetOnGreen ? 1 : 0; }
            catch { }
        }

        [HarmonyPostfix]
        private static void After(ArenaPlayerState __instance, int __state)
        {
            if (__state < 0) return;
            try
            {
                bool green = __instance.BetOnGreen;
                if ((green ? 1 : 0) == __state) return;
                var play = Moving(__instance);
                if (play == null) return;
                play.PlayResetPressLocal(!green);
                _presses++;
                if (Dev.Enabled) Pressed(play, "lever", green ? "pulled down, green on" : "pushed up, green off");
            }
            catch (Exception e) { WarnOnce($"a bot's lever could not be played ({e.GetType().Name})"); }
        }
    }

    /// <summary>The bot's character, when its animation is running.</summary>
    private static ArenaGameplay Moving(ArenaPlayerState bot)
    {
        var play = bot.GetComponent<ArenaGameplay>();
        if (play == null || play.animator == null || !play.animator.isActiveAndEnabled) return null;
        return play;
    }

    /// <summary>Whether the bot's own button of this colour is on its right, as the game asks it of a person's: the nearest one to where it sits.</summary>
    private static bool RightOf(ArenaPlayerState bot, ArenaSide side, out bool right)
    {
        right = false;
        var all = ArenaBetButton.Buttons;
        if (all == null) return false;

        Vector3 at = bot.transform.position;
        ArenaBetButton best = null;
        float nearest = Reach * Reach;
        for (int i = 0; i < all.Count; i++)
        {
            var button = all[i];
            if (button == null || button.IsGreen || button.IsMultiplier || button.Side != side) continue;
            float d = (button.transform.position - at).sqrMagnitude;
            if (d < nearest) { nearest = d; best = button; }
        }
        if (best == null) return false;
        right = best.IsOnRightOf(bot.transform);
        return true;
    }

    // ------------------------------------------------------------------ tests

    /// <summary>Developer test switch: the player's own character keeps its own animations, to see what the hold does.</summary>
    private static bool LendToMine => !_keepMine || !Dev.Enabled;

    private static bool _keepMine;

    /// <summary>From <see cref="ModTicker"/>, every frame: the test driver's timed steps, in a solo of a developer copy only.</summary>
    internal static void Frame()
    {
        if (!InSolo || !Dev.Enabled) return;
        float now = Time.unscaledTime;
        Phases(now);
        Track(now);
        WaitForChoice(now);
        WaitForExecution(now);
        WatchCondemned();
        RoundShots(now);
        LoseAll(now);
        HoldTab();
        Aim();
        RunPlan(now);
    }

    // ------------------------------------------------------------------ tests: a whole round, memory, the board

    // Phases are kept as numbers, never as the game's own type: a field of that type would tie the
    // loading of this class, and of the mod with it, to the type (RouletteCrowd says the same).
    private static int _seenPhase = (int)ArenaPhase.Lobby;
    private static int _seenRound = -1;

    /// <summary>Each change of the round's phase, one line, so a picture's moment is known.</summary>
    private static void Phases(float now)
    {
        var rm = ArenaRoundManager.Instance;
        if (rm == null || ((int)rm.Phase == _seenPhase && rm.RoundIndex == _seenRound)) return;
        _seenPhase = (int)rm.Phase;
        _seenRound = rm.RoundIndex;
        var me = Mine();
        var state = me != null ? me.GetComponent<ArenaPlayerState>() : null;
        Say($"phase {rm.Phase} round {rm.RoundIndex} at {now:0.0} s; alive {rm.AliveCount}/{rm.TotalCount}; " +
            (state != null ? $"the player: {state.Lives} lives{(state.Condemned ? ", condemned" : "")}{(state.IsDead ? ", dead" : "")}" : "no player"));
    }

    // "roundshots NAME EVERY [MAX]": from the next countdown or choice, a shot every EVERY seconds until
    // the round after begins, each named with its round and phase.
    private static string _roundName;
    private static float _roundEvery, _roundNext;
    private static int _roundMax, _roundShot, _roundOf = -1;

    private static void RoundShots(float now)
    {
        if (_roundName == null) return;
        var rm = ArenaRoundManager.Instance;
        if (rm == null) return;
        if (_roundOf < 0)
        {
            if (rm.Phase != ArenaPhase.Countdown && rm.Phase != ArenaPhase.ChoiceOpen) return;
            _roundOf = rm.RoundIndex;
            _roundShot = 0;
            _roundNext = now;
            Say($"round shots start in round {_roundOf} ({rm.Phase})");
        }
        if (rm.RoundIndex != _roundOf || _roundShot >= _roundMax)
        {
            Say($"round shots over: {_roundShot} taken");
            _roundName = null;
            _roundOf = -1;
            return;
        }
        if (now < _roundNext) return;
        _roundNext = now + _roundEvery;
        _roundShot++;
        Plan(now, "shot", $"{_roundName}-{_roundShot:000}-r{_roundOf}-{rm.Phase}");
    }

    // "loseall red|black|off": each round, as soon as the choice is open, everything the player has on
    // one colour and one press more (the game's 'Not enough lives'), until the player is out.
    private static string _loseAll;
    private static int _loseRound = -1;

    private static void LoseAll(float now)
    {
        if (_loseAll == null) return;
        var rm = ArenaRoundManager.Instance;
        var me = Mine();
        var state = me != null ? me.GetComponent<ArenaPlayerState>() : null;
        if (rm == null || state == null) return;
        if (state.IsDead || state.Condemned)
        {
            Say($"loseall: the player is {(state.IsDead ? "dead" : "condemned")} in round {rm.RoundIndex}");
            _loseAll = null;
            return;
        }
        if (rm.Phase != ArenaPhase.ChoiceOpen || rm.RoundIndex == _loseRound) return;
        var ui = UnityEngine.Object.FindObjectOfType<ArenaRoundUI>();
        if (ui == null || !ui.CanPressNow(rm, state)) return;
        _loseRound = rm.RoundIndex;
        int n = Math.Max(1, state.Lives);
        for (int i = 0; i <= n; i++) Plan(now + 0.5f + i * 0.6f, "press", _loseAll);
        Plan(now + 0.5f + n * 0.6f + 0.3f, "shot", $"loseall-r{rm.RoundIndex}-notenough");
        Say($"loseall: round {rm.RoundIndex}, {state.Lives} lives, {n + 1} presses of {_loseAll}");
    }

    // "tab on|off": the Arena's own board held open, as Tab holds it, in a copy with no keyboard.
    private static bool _tab;

    private static void HoldTab()
    {
        if (_tab) ArenaTabFold.Open = 1f;
    }

    /// <summary>"mem": this copy's memory, and how many of the things a scene loads are still loaded.</summary>
    internal static string Memory()
    {
        var sb = new StringBuilder();
        try
        {
            var p = System.Diagnostics.Process.GetCurrentProcess();
            p.Refresh();
            sb.Append($"private {p.PrivateMemorySize64 >> 20} MB, working set {p.WorkingSet64 >> 20} MB");
        }
        catch (Exception e) { sb.Append($"process: {e.GetType().Name}"); }
        try
        {
            sb.Append($"; Unity allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, " +
                      $"reserved {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20} MB, " +
                      $"game heap {UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20} MB ({UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20} used)");
        }
        catch (Exception e) { sb.Append($"; Unity's counts: {e.GetType().Name}"); }
        sb.Append($"; mod heap {GC.GetTotalMemory(false) >> 20} MB");
        var kinds = new[]
        {
            Il2CppInterop.Runtime.Il2CppType.Of<Texture2D>(), Il2CppInterop.Runtime.Il2CppType.Of<RenderTexture>(),
            Il2CppInterop.Runtime.Il2CppType.Of<Mesh>(), Il2CppInterop.Runtime.Il2CppType.Of<AnimationClip>(),
            Il2CppInterop.Runtime.Il2CppType.Of<Material>(), Il2CppInterop.Runtime.Il2CppType.Of<GameObject>(),
            Il2CppInterop.Runtime.Il2CppType.Of<ArenaGameplay>(), Il2CppInterop.Runtime.Il2CppType.Of<AudioClip>(),
        };
        foreach (var kind in kinds)
        {
            try { sb.Append($"; {kind.Name} {Resources.FindObjectsOfTypeAll(kind).Length}"); }
            catch (Exception e) { sb.Append($"; {kind.Name} ({e.GetType().Name})"); }
        }
        return sb.ToString();
    }

    // "probe": the full set's animations, the parameters and the game's named states a bot's set has,
    // its parts switched on or off, and whether its head's pivot moves with its animations.
    private static int _headProbe = -1;
    private static Transform _headProbed;

    private static string ProbeSets()
    {
        var full = Full();
        if (full == null) return "no full set";
        var clips = new StringBuilder();
        foreach (var clip in full.animationClips)
            if (clip != null) clips.Append($"; {clip.name} {clip.length:0.00} s{(clip.isLooping ? " loops" : "")}");
        Say($"probe: the full set {full.name}, {full.animationClips.Length} clips{clips}");

        Seat lent = null, kept = null;
        int bots = 0, animOn = 0, headOn = 0, playOn = 0;
        var culling = new Dictionary<string, int>();
        foreach (var seat in _people)
        {
            if (seat.Play == null || seat.State == null || !IsBot(seat.State)) continue;
            bots++;
            if (seat.Full && lent == null) lent = seat;
            if (!seat.Full && kept == null) kept = seat;
            var anim = seat.Play.animator;
            if (anim != null && anim.enabled) animOn++;
            if (seat.Play.enabled) playOn++;
            var sync = seat.Play.GetComponent<HeadRotationSync>();
            if (sync != null && sync.enabled) headOn++;
            string cull = anim != null ? anim.cullingMode.ToString() : "none";
            culling[cull] = culling.TryGetValue(cull, out int c) ? c + 1 : 1;
        }
        var cullings = new StringBuilder();
        foreach (var kv in culling) cullings.Append($" {kv.Key} x{kv.Value}");
        Say($"probe: {bots} bots: animator on {animOn}, ArenaGameplay on {playOn}, head sync on {headOn}; culling{cullings}");

        var stateType = typeof(AnimHash).GetNestedType("State", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        foreach (var seat in new[] { lent, kept })
        {
            var anim = seat?.Play?.animator;
            if (anim == null) continue;
            var ps = new StringBuilder();
            foreach (var p in anim.parameters) ps.Append($" {p.name}:{p.type}");
            var named = new StringBuilder();
            if (stateType != null)
                foreach (var prop in stateType.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                    if (prop.PropertyType == typeof(int) && anim.HasState(0, (int)prop.GetValue(null))) named.Append($" {prop.Name}");
            var now = anim.GetCurrentAnimatorStateInfo(0);
            var s = seat.State;
            Say($"probe: {anim.gameObject.name.Trim()} ({anim.runtimeAnimatorController?.name}): layers {anim.layerCount}, parameters{ps}");
            Say($"probe: its named states:{named}; now {now.shortNameHash} at {now.normalizedTime:0.00}, loops {now.loop}, {now.length:0.00} s; " +
                $"bot switches: animator off {s.botDisableAnimator}, gameplay off {s.botDisableArenaGameplay}, head sync off {s.botDisableHeadRotationSync}, applied {s._botOptimsApplied}");
            var pivot = seat.Play.HeadPivot;
            var bone = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Say($"probe: its head pivot {(pivot != null ? $"'{pivot.name}' under '{pivot.parent?.name}', local {pivot.localEulerAngles}" : "none")}; " +
                $"head bone {(bone != null ? $"'{bone.name}' under '{bone.parent?.name}', inside the pivot {(pivot != null && bone.IsChildOf(pivot))}, pivot inside it {(pivot != null && pivot.IsChildOf(bone))}" : "none")}");
            if (seat == lent && pivot != null) { _headProbed = pivot; _headProbe = 0; }
        }
        return $"{bots} bots probed";
    }

    /// <summary>The probed head's pivot, six frames running, before the crowd turns it: whether the animations move it.</summary>
    private static void ProbeHead()
    {
        if (_headProbe < 0) return;
        if (_headProbed == null || _headProbe >= 6) { _headProbe = -1; return; }
        Say($"probe: head pivot frame {_headProbe++}: local {_headProbed.localEulerAngles} before the crowd's turn; {RouletteCrowd.HeadOf(_headProbed)}");
    }

    // "param NAME on|off N": a bool of the Nth nearest bot's animations, to see where the game's own states lead.
    private static string Param(string name, bool on, ArenaGameplay bot)
    {
        var anim = bot != null ? bot.animator : null;
        if (anim == null) return "no such bot";
        foreach (var p in anim.parameters)
        {
            if (p.name != name) continue;
            if (p.type == AnimatorControllerParameterType.Trigger) { if (on) anim.SetTrigger(name); }
            else anim.SetBool(name, on);
            _trackBot = bot;
            return $"{name} {(on ? "on" : "off")} on {anim.gameObject.name.Trim()}";
        }
        return $"{anim.gameObject.name.Trim()} has no parameter {name}";
    }

    private static ArenaGameplay _trackBot;

    private struct Step
    {
        internal float At;
        internal string Kind, Arg;
    }

    private static readonly List<Step> _plan = new();
    private static float _trackUntil = -1f, _trackFrom;
    private static int _trackFrame;
    private static ArenaGameplay _mine;
    private static string _pressWhen, _pressName;
    private static int _pressShots;
    private static float _pressEvery;
    private static string _execName;
    private static int _execShots;
    private static float _execEvery;

    private static void ForgetTests()
    {
        _plan.Clear();
        _probes.Clear();
        _counts.Clear();
        _trackUntil = -1f;
        _pressWhen = null;
        _execName = null;
        _mine = null;
        Closeup(null);
        _condemned = false;
        _onPress.Clear();
        _onCrowd.Clear();
        _shooting = null;
        _shootUntil = 0f;
        _watcher = false;
        _seenPhase = (int)ArenaPhase.Lobby;
        _seenRound = -1;
        _roundName = null;
        _roundOf = -1;
        _loseAll = null;
        _loseRound = -1;
        _tab = false;
        _headProbe = -1;
        _headProbed = null;
        _trackBot = null;
        _group = false;
    }

    private static readonly Dictionary<string, int> _counts = new();

    private static void Count(string what) => _counts[what] = _counts.TryGetValue(what, out int n) ? n + 1 : 1;

    private static string Counts()
    {
        var all = new List<KeyValuePair<string, int>>(_counts);
        all.Sort((a, b) => b.Value.CompareTo(a.Value));
        var sb = new StringBuilder();
        for (int i = 0; i < all.Count && i < 6; i++) sb.Append($"; {all[i].Key} x{all[i].Value}");
        return sb.ToString();
    }

    // "closeup N|condemned|off": the main camera, its Cinemachine brain paused, in front of a bot's
    // face, for pictures of what it does. "onpress NAME COUNT EVERY [KIND] [near]": shots from the
    // moment that bot presses for a bet of its own, KIND red, black, bet (either colour), lever or all
    // (the default); with "near", the first of the bots nearest the player to press that way, the
    // camera moving to it. Several can wait at once and one set of shots is taken at a time; every
    // press is logged with what it was, a second one during the shots as well.
    private static ArenaGameplay _closeup;
    private static Behaviour _brain;
    private static bool _condemned, _condemnedOwn;

    private sealed class OnPress
    {
        internal string Name, Kind;
        internal int Shots;
        internal float Every;
        internal bool Near;
    }

    private static readonly List<OnPress> _onPress = new();
    private static ArenaGameplay _shooting;
    private static float _shootFrom, _shootUntil;

    /// <summary>How many of the bots nearest the player "near" takes.</summary>
    private const int NearCount = 12;

    private static string Closeup(ArenaGameplay target)
    {
        _closeup = target;
        var cam = Camera.main;
        if (target == null)
        {
            if (_brain != null) _brain.enabled = true;
            _brain = null;
            _watcher = false;
            return "the camera is the player's again";
        }
        if (cam == null) return "no camera";
        _brain ??= cam.GetComponent("CinemachineBrain")?.TryCast<Behaviour>();
        if (_brain != null) _brain.enabled = false;
        Aim();
        var state = target.GetComponent<ArenaPlayerState>();
        return $"the camera is on seat {(state != null ? state.SeatIndex : -1)} ({target.animator?.gameObject.name.Trim()}, {target.animator?.runtimeAnimatorController?.name})";
    }

    private static void Aim()
    {
        var cam = Camera.main;
        if (_closeup == null || cam == null || _closeup.HeadPivot == null) return;
        Vector3 head = _closeup.HeadPivot.position;
        Vector3 ahead = _closeup.transform.forward;
        var me = _watcher ? Mine() : null;
        if (me != null && me.HeadPivot != null)
        {
            // On the line from the player's head to the bot's, near the bot: it looks into the camera
            // when it looks at the player. Its head below the middle, clear of the game's EXECUTION title.
            Vector3 toMe = me.HeadPivot.position - head;
            cam.transform.position = head + toMe.normalized * Mathf.Min(2.2f, toMe.magnitude * 0.6f) + Vector3.up * 0.15f;
            cam.transform.LookAt(head + Vector3.up * 0.3f);
            return;
        }
        if (_group)
        {
            // Further out and higher, over the row in front: the bot and its neighbours each side.
            cam.transform.position = head + ahead * _groupFar + Vector3.up * 1.1f;
            cam.transform.LookAt(head - Vector3.up * 0.3f);
            return;
        }
        cam.transform.position = head + ahead * 1.5f + Vector3.up * 0.2f;
        cam.transform.LookAt(head - Vector3.up * 0.35f);
    }

    private static bool _group;
    private static float _groupFar = 4f;

    private static ArenaGameplay NearestBot(int nth, bool alive = false)
    {
        var me = Mine();
        if (me == null) return null;
        var bots = new List<ArenaGameplay>();
        foreach (var seat in _people)
            if (seat.Play != null && !seat.Play.isLocalPlayer && seat.Play.HeadPivot != null &&
                (!alive || (seat.State != null && !seat.State.IsDead && !seat.State.Condemned))) bots.Add(seat.Play);
        Vector3 at = me.transform.position;
        bots.Sort((a, b) => (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude));
        return nth >= 0 && nth < bots.Count ? bots[nth] : null;
    }

    private static void WatchCondemned()
    {
        if (!_condemned) return;
        var rm = ArenaRoundManager.Instance;
        if (rm == null || (rm.Phase != ArenaPhase.Resolving && rm.Phase != ArenaPhase.RoundEnd && rm.Phase != ArenaPhase.Execution)) return;
        foreach (var seat in _people)
        {
            var play = seat.Play;
            var state = play != null && !play.isLocalPlayer ? seat.State : null;
            if (state == null || !state.Condemned || state.IsDead || (_condemnedOwn && seat.Full)) continue;
            _condemned = false;
            Say($"a condemned bot: {Closeup(play)}");
            return;
        }
    }

    /// <summary>A bot's press for a bet of its own, by kind (red, black or lever): the shots of the first close-up waiting for one like it.</summary>
    private static void Pressed(ArenaGameplay play, string kind, string how)
    {
        float now = Time.unscaledTime;
        if (now < _shootUntil)
        {
            if (play == _shooting) Say($"the bot being shot pressed again at +{now - _shootFrom:0.00} s: {kind}, {how}");
            return;
        }
        for (int i = 0; i < _onPress.Count; i++)
        {
            var w = _onPress[i];
            if (w.Kind != "all" && w.Kind != kind && (w.Kind != "bet" || kind == "lever")) continue;
            if (play != _closeup)
            {
                if (!w.Near || !Near(play)) continue;
                Say($"the close-up moves to the bot that pressed: {Closeup(play)}");
            }
            _onPress.RemoveAt(i);
            _shooting = play;
            _shootFrom = now;
            _shootUntil = now + w.Shots * w.Every;
            for (int s = 0; s < w.Shots; s++) Plan(now + s * w.Every, "shot", $"{w.Name}-{s + 1:00}");
            Say($"the bot in the close-up pressed: {kind}, {how}; {w.Shots} shots ({w.Name})");
            return;
        }
    }

    // "oncrowd NAME COUNT EVERY KIND": shots of the first of the bots nearest the player that the crowd
    // (RouletteCrowd) moves that way, KIND lean, tense or win, the close-up moving to it. KIND watch:
    // the first bot anywhere that turns to the player when the player is condemned, seen from the
    // player's side (_watcher).
    private static readonly List<OnPress> _onCrowd = new();
    private static bool _watcher;

    /// <summary>From <see cref="RouletteCrowd"/>, in a developer copy: a bot it has just moved, by kind.</summary>
    internal static void CrowdMoved(ArenaGameplay play, string kind)
    {
        if (!Dev.Enabled || play == null) return;
        float now = Time.unscaledTime;
        if (now < _shootUntil) return;
        for (int i = 0; i < _onCrowd.Count; i++)
        {
            var w = _onCrowd[i];
            if (w.Kind != kind || (kind != "watch" && !Near(play))) continue;
            _group = false;
            _watcher = kind == "watch";
            Say($"the close-up moves to a bot the crowd moved ({kind}): {Closeup(play)}");
            _onCrowd.RemoveAt(i);
            _shooting = play;
            _shootFrom = now;
            _shootUntil = now + w.Shots * w.Every;
            for (int s = 0; s < w.Shots; s++) Plan(now + s * w.Every, "shot", $"{w.Name}-{s + 1:00}");
            return;
        }
    }

    /// <summary>"unload": what Unity lets go of when asked to unload what nothing uses, as the menu loading does.</summary>
    private static string Unload()
    {
        string before = Memory();
        Resources.UnloadUnusedAssets();
        System.GC.Collect();
        return $"asked Unity to unload what nothing uses; before: {before}";
    }

    /// <summary>"memlist KIND LABEL": the names of every loaded thing of a kind, to a file, to compare two moments.</summary>
    private static string MemList(string kind, string label)
    {
        Il2CppSystem.Type type = kind switch
        {
            "Texture2D" => Il2CppInterop.Runtime.Il2CppType.Of<Texture2D>(),
            "Material" => Il2CppInterop.Runtime.Il2CppType.Of<Material>(),
            "AnimationClip" => Il2CppInterop.Runtime.Il2CppType.Of<AnimationClip>(),
            "Mesh" => Il2CppInterop.Runtime.Il2CppType.Of<Mesh>(),
            _ => null,
        };
        if (type == null) return $"no kind '{kind}'";
        var all = Resources.FindObjectsOfTypeAll(type);
        var names = new List<string>();
        foreach (var o in all) if (o != null) names.Add(o.name);
        names.Sort(StringComparer.Ordinal);
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "mem");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, $"{Role}-{label}-{kind}.txt");
        File.WriteAllLines(file, names);
        return $"{names.Count} {kind} names written to the mem folder, {Path.GetFileName(file)}";
    }

    /// <summary>One of the bots nearest the player, whose pictures are the clearest.</summary>
    private static bool Near(ArenaGameplay play)
    {
        var me = Mine();
        if (me == null || play.HeadPivot == null) return false;
        Vector3 at = me.transform.position;
        float mine = (play.transform.position - at).sqrMagnitude;
        int nearer = 0;
        foreach (var seat in _people)
            if (seat.Play != null && !seat.Play.isLocalPlayer && (seat.Play.transform.position - at).sqrMagnitude < mine) nearer++;
        return nearer < NearCount;
    }

    private static string Role => Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE") ?? "game";

    private static void Shot(string name)
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "mmshots");
        Directory.CreateDirectory(root);
        ScreenCapture.CaptureScreenshot(Path.Combine(root, $"{Role}-{name}.png"));
    }

    private static void Plan(float at, string kind, string arg) => _plan.Add(new Step { At = at, Kind = kind, Arg = arg });

    private static void RunPlan(float now)
    {
        bool shot = false;   // Unity keeps only the last picture asked for in a frame
        for (int i = 0; i < _plan.Count; i++)
        {
            var step = _plan[i];
            if (now < step.At || (shot && step.Kind == "shot")) continue;
            _plan.RemoveAt(i);
            i--;
            switch (step.Kind)
            {
                case "shot":
                    Shot(step.Arg);
                    shot = true;
                    Say($"shot {step.Arg} at {Since(now)}");
                    break;
                case "press":
                    Say($"press {step.Arg} at {Since(now)}: {PressMine(step.Arg)}");
                    break;
                case "check":
                    PressCheck(step.Arg);
                    break;
            }
        }
    }

    private static string Since(float now) => _trackFrom > 0f ? $"+{now - _trackFrom:0.000} s" : $"{now:0.000}";

    private static void Say(string line) => Plugin.Log.LogInfo($"[roulettelife] {line}");

    /// <summary>"presstest red 12 0.12 name": once the choice is open, two shots, the player's own press, then a shot every so often, with every frame's camera in the log.</summary>
    private static void WaitForChoice(float now)
    {
        if (_pressWhen == null) return;
        var rm = ArenaRoundManager.Instance;
        var me = Mine();
        var ui = UnityEngine.Object.FindObjectOfType<ArenaRoundUI>();
        var state = me != null ? me.GetComponent<ArenaPlayerState>() : null;
        if (rm == null || state == null || ui == null || rm.Phase != ArenaPhase.ChoiceOpen || !ui.CanPressNow(rm, state)) return;

        string colour = _pressWhen, name = _pressName;
        _pressWhen = null;
        _trackFrom = now;
        _trackFrame = 0;
        _trackUntil = now + 0.3f + _pressShots * _pressEvery + 1f;
        Plan(now, "shot", $"{name}-a0");
        Plan(now + 0.1f, "shot", $"{name}-a1");
        Plan(now + 0.25f, "press", colour);
        for (int i = 0; i < _pressShots; i++) Plan(now + 0.3f + i * _pressEvery, "shot", $"{name}-{i + 1:00}");
        Say($"the choice is open in round {rm.RoundIndex}: the press test starts");
    }

    /// <summary>"execshots name 12 0.4": from the moment the gun starts, a shot every so often; "phaseshots" for any phase.</summary>
    private static void WaitForExecution(float now)
    {
        var rm = ArenaRoundManager.Instance;
        if (_execName == null || rm == null || (int)rm.Phase != _execPhase) return;
        string name = _execName;
        _execName = null;
        for (int i = 0; i < _execShots; i++) Plan(now + i * _execEvery, "shot", $"{name}-{i + 1:00}");
        Say($"{rm.Phase} starts in round {rm.RoundIndex}: {_execShots} shots");
    }

    private static int _execPhase = (int)ArenaPhase.Execution;

    /// <summary>"buttons": the player's own desk, button by button, as the game knows them.</summary>
    private static string Buttons()
    {
        var me = Mine();
        var all = ArenaBetButton.Buttons;
        if (me == null || all == null) return "no character or buttons";
        Vector3 at = me.transform.position;
        var sb = new StringBuilder();
        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i];
            if (b == null) continue;
            float d = (b.transform.position - at).magnitude;
            if (d > Reach) continue;
            sb.Append($"; {b.name} {(b.IsGreen ? "green" : b.IsMultiplier ? $"x{b.Multiplier} {b.Side}" : b.Side.ToString())} {d:0.00} m");
        }
        return sb.Length > 0 ? sb.ToString().Substring(2) : "none within reach";
    }

    /// <summary>"pressmult N [red|black]": the player's own multiplier button of that value, through the game's own button code.</summary>
    private static string PressMultiplier(int value, string side)
    {
        var rm = ArenaRoundManager.Instance;
        var me = Mine();
        var ui = UnityEngine.Object.FindObjectOfType<ArenaRoundUI>();
        var state = me != null ? me.GetComponent<ArenaPlayerState>() : null;
        var all = ArenaBetButton.Buttons;
        if (rm == null || state == null || ui == null || all == null) return "no round, character or round screen";
        ArenaBetButton best = null;
        float nearest = Reach * Reach;
        Vector3 at = me.transform.position;
        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i];
            if (b == null || !b.IsMultiplier || b.Multiplier != value) continue;
            if (side != null && b.Side.ToString().ToLowerInvariant() != side) continue;
            float d = (b.transform.position - at).sqrMagnitude;
            if (d < nearest) { nearest = d; best = b; }
        }
        if (best == null) return $"no x{value} button";
        ui.PressBetButton(rm, state, best);
        return $"pressed {best.name} (x{value} {best.Side}); stakes now red {state.RedStake}, black {state.BlackStake}, lives {state.Lives}";
    }

    /// <summary>Every frame while tracking: the camera, the player's head and its animation, one line.</summary>
    private static void Track(float now)
    {
        if (_trackUntil < 0f) return;
        if (now > _trackUntil) { _trackUntil = -1f; Say("track over"); return; }
        var me = _trackBot != null ? _trackBot : Mine();
        var cam = Camera.main;
        if (me == null || cam == null || me.animator == null) return;

        var anim = me.animator;
        var info = anim.GetCurrentAnimatorStateInfo(0);
        int clips = anim.GetCurrentAnimatorClipInfoCount(0);
        var p = cam.transform.position;
        Say(string.Format(CultureInfo.InvariantCulture, "f{0} {1} cam {2:0.000},{3:0.000},{4:0.000} pitch {5:0.0} head {6:0.000} state {7}@{8:0.00}{9} clips {10}{11}",
            _trackFrame++, Since(now), p.x, p.y, p.z, cam.transform.eulerAngles.x, me.HeadPivot != null ? me.HeadPivot.position.y : 0f,
            info.shortNameHash, info.normalizedTime, anim.IsInTransition(0) ? " (blending)" : "", clips,
            clips > 0 ? " " + anim.GetCurrentAnimatorClipInfo(0)[0].clip?.name : ""));
    }

    /// <summary>The player's own character in the solo.</summary>
    private static ArenaGameplay Mine()
    {
        if (_mine != null) return _mine;
        foreach (var seat in _people)
            if (seat.Play != null && seat.Play.isLocalPlayer) { _mine = seat.Play; break; }
        return _mine;
    }

    /// <summary>The player's own press, through the game's own button code, as a click on that button.</summary>
    private static string PressMine(string colour)
    {
        var rm = ArenaRoundManager.Instance;
        var me = Mine();
        var ui = UnityEngine.Object.FindObjectOfType<ArenaRoundUI>();
        var state = me != null ? me.GetComponent<ArenaPlayerState>() : null;
        if (rm == null || state == null || ui == null) return "no round, character or round screen";

        bool green = colour == "green";
        var side = colour == "black" ? ArenaSide.Black : ArenaSide.Red;
        var all = ArenaBetButton.Buttons;
        ArenaBetButton best = null;
        float nearest = float.MaxValue;
        Vector3 at = me.transform.position;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            var b = all[i];
            if (b == null || b.IsMultiplier || b.IsGreen != green || (!green && b.Side != side)) continue;
            float d = (b.transform.position - at).sqrMagnitude;
            if (d < nearest) { nearest = d; best = b; }
        }
        if (best == null) return "no button";
        bool can = ui.CanPressNow(rm, state);
        ui.PressBetButton(rm, state, best);
        return $"pressed (could press now {can}, button {Mathf.Sqrt(nearest):0.00} m away)";
    }

    // "presscheck": one character of every kind, the game's own press played on it, and where its
    // head is before and during the press.
    private struct Probe
    {
        internal ArenaGameplay Play;
        internal float Head;
        internal string Kind;
    }

    private static readonly List<Probe> _probes = new();

    private static string StartPressCheck(float now)
    {
        _probes.Clear();
        var kinds = new HashSet<string>();
        foreach (var seat in _people)
        {
            var play = seat.Play;
            var anim = play != null ? play.animator : null;
            if (anim == null || play.HeadPivot == null || !kinds.Add(anim.gameObject.name.Trim())) continue;
            _probes.Add(new Probe { Play = play, Kind = $"{anim.gameObject.name.Trim()} ({anim.runtimeAnimatorController?.name})" });
        }
        Plan(now + 0.1f, "check", "before");
        Plan(now + 0.15f, "check", "press");
        Plan(now + 0.6f, "check", "during");
        return $"{_probes.Count} kinds of character";
    }

    private static void PressCheck(string what)
    {
        for (int i = 0; i < _probes.Count; i++)
        {
            var p = _probes[i];
            if (p.Play == null || p.Play.animator == null) continue;
            var anim = p.Play.animator;
            switch (what)
            {
                case "before":
                    p.Head = p.Play.HeadPivot.position.y;
                    _probes[i] = p;
                    break;
                case "press":
                    p.Play.PlayBetPressLocal(true);
                    break;
                case "during":
                    var info = anim.GetCurrentAnimatorStateInfo(0);
                    int clips = anim.GetCurrentAnimatorClipInfoCount(0);
                    Say($"press check {p.Kind}: head {p.Head:0.00} -> {p.Play.HeadPivot.position.y:0.00}, state {info.shortNameHash}, " +
                        $"clips {clips}{(clips > 0 ? " (" + anim.GetCurrentAnimatorClipInfo(0)[0].clip?.name + ")" : "")}");
                    break;
            }
        }
        if (what == "during") _probes.Clear();
    }

    /// <summary>
    /// The test driver's "roulettesolo life": state, keepmine on|off (before the solo), mem, unload, memlist KIND LABEL, crowd, probe,
    /// presscheck, track SECONDS, trackbot N SECONDS, press red|black|green, presstest COLOUR COUNT EVERY NAME,
    /// shots NAME COUNT EVERY, execshots NAME COUNT EVERY, roundshots NAME EVERY [MAX], loseall red|black|off,
    /// phaseshots NAME PHASE COUNT EVERY, buttons, pressmult N [red|black], tab on|off, param NAME on|off N,
    /// closeup N|me|condemned|condemnedown|off, group N [METRES],
    /// onpress NAME COUNT EVERY [KIND] [near], oncrowd NAME COUNT EVERY lean|tense|win|watch, look YAW PITCH. Developer copies only.
    /// </summary>
    internal static string ForTest(string rest)
    {
        if (!Dev.Enabled) return "developer copies only";
        string[] w = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string what = w.Length > 0 ? w[0] : "state";
        float F(int i, float fallback) => w.Length > i && float.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
        int N(int i, int fallback) => w.Length > i && int.TryParse(w[i], out int v) ? v : fallback;
        string S(int i, string fallback) => w.Length > i ? w[i] : fallback;

        if (what == "keepmine") _keepMine = S(1, "on") == "on";
        string state = $"patches: seated {LendOn}, bets {BetsOn}, lever {LeverOn}; {_people.Count} seated, {_lent} given the full set, " +
                       $"{_kept} kept their own ({_dying} given it to die with), {_held} holds, {_presses} bot presses; the player keeps their own {_keepMine}{Counts()}";
        if (what == "state" || what == "keepmine") return state;
        if (what == "mem") return Memory();
        if (what == "unload") return Unload();
        if (what == "memlist") return MemList(S(1, "Texture2D"), S(2, "now"));
        if (what == "crowd") return RouletteCrowd.Describe();
        if (!InSolo) return "no solo running";

        float now = Time.unscaledTime;
        switch (what)
        {
            case "presscheck": return StartPressCheck(now);
            case "track":
                _trackFrom = now;
                _trackFrame = 0;
                _trackUntil = now + F(1, 2f);
                return "tracking";
            case "press":
                return PressMine(S(1, "red"));
            case "presstest":
                _pressWhen = S(1, "red");
                _pressShots = N(2, 12);
                _pressEvery = F(3, 0.12f);
                _pressName = S(4, "press");
                return "waiting for the choice";
            case "shots":
                for (int i = 0, n = N(2, 10); i < n; i++) Plan(now + i * F(3, 0.5f), "shot", $"{S(1, "shots")}-{i + 1:00}");
                return "planned";
            case "execshots":
                _execName = S(1, "exec");
                _execShots = N(2, 12);
                _execEvery = F(3, 0.4f);
                _execPhase = (int)ArenaPhase.Execution;
                return "waiting for the execution";
            case "phaseshots":
                if (!Enum.TryParse(S(2, "MatchEnd"), out ArenaPhase phase)) return $"no phase '{S(2, "")}'";
                _execName = S(1, "phase");
                _execPhase = (int)phase;
                _execShots = N(3, 12);
                _execEvery = F(4, 1f);
                return $"waiting for {phase}";
            case "buttons":
                return Buttons();
            case "pressmult":
                return PressMultiplier(N(1, 1), w.Length > 2 ? w[2] : null);
            case "probe": return ProbeSets();
            case "group":
                _group = true;
                _watcher = false;
                _groupFar = F(2, 4f);
                return Closeup(NearestBot(N(1, 0)));
            case "roundshots":
                _roundName = S(1, "round");
                _roundEvery = F(2, 2f);
                _roundMax = N(3, 200);
                _roundOf = -1;
                return "waiting for the next countdown or choice";
            case "loseall":
                _loseAll = S(1, "red") == "off" ? null : S(1, "red");
                _loseRound = -1;
                return _loseAll == null ? "off" : $"everything on {_loseAll} each round, until the player is out";
            case "tab":
                _tab = S(1, "on") == "on";
                return $"the board held {(_tab ? "open" : "by its key again")}";
            case "param":
                return Param(S(1, ""), S(2, "on") == "on", NearestBot(N(3, 0), alive: true));
            case "trackbot":
                _trackBot = NearestBot(N(1, 0), alive: true);
                _trackFrom = now;
                _trackFrame = 0;
                _trackUntil = now + F(2, 3f);
                return _trackBot != null ? $"tracking {_trackBot.animator?.gameObject.name.Trim()}" : "no such bot";
            case "closeup":
                _group = false;
                _watcher = false;
                string whom = S(1, "0");
                if (whom == "off") return Closeup(null);
                if (whom == "me") return Closeup(Mine());
                if (whom == "condemned" || whom == "condemnedown") { _condemned = true; _condemnedOwn = whom == "condemnedown"; return "waiting for a condemned bot"; }
                return Closeup(NearestBot(N(1, 0)));
            case "oncrowd":
                string crowdKind = S(4, "lean");
                if (crowdKind != "lean" && crowdKind != "tense" && crowdKind != "win" && crowdKind != "watch") return $"unknown kind '{crowdKind}'";
                _onCrowd.Add(new OnPress { Name = S(1, "oncrowd"), Shots = N(2, 10), Every = F(3, 0.3f), Kind = crowdKind, Near = true });
                return $"waiting for one of the nearest bots to {crowdKind}; {_onCrowd.Count} waiting";
            case "onpress":
                string kind = S(4, "all");
                if (kind != "all" && kind != "bet" && kind != "red" && kind != "black" && kind != "lever") return $"unknown kind '{kind}'";
                bool near = S(5, "") == "near";
                _onPress.Add(new OnPress { Name = S(1, "onpress"), Shots = N(2, 10), Every = F(3, 0.15f), Kind = kind, Near = near });
                return $"waiting for {(near ? "one of the nearest bots" : "the bot in the close-up")} to press ({kind}); {_onPress.Count} waiting";
            case "look":
                var me = Mine();
                if (me == null) return "no character";
                me.GetHeadAngles(out float yaw, out float pitch);
                me.SetHeadAngles(F(1, yaw), F(2, pitch));
                return $"head was {yaw:0.0},{pitch:0.0}; now {F(1, yaw):0.0},{F(2, pitch):0.0}";
        }
        return $"unknown '{what}'";
    }
}
