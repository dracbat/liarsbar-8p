using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The crowd of the Liar's Roulette preview: in the mod's own solo (<see cref="RouletteSolo"/>), and
/// nowhere else, the bots keep moving all match, as people at the table would.
///
/// <b>What the game does for a bot.</b> With <see cref="RouletteLife"/> a bot presses when it bets,
/// pleads once it is condemned, and dies; the game works all of that out from the round as everyone
/// sees it. Between those, a bot holds one seated pose. The game moves the rest of a character from
/// what its person does, looking round with the mouse and leaning in with Space to watch the ball,
/// and a bot does neither. So 89 bots sat still for a whole match, all in step.
///
/// <b>What changes, in a solo only,</b> all of it the game's own animations on the bots' own
/// characters (the most finished set, Scubby's, which <see cref="RouletteLife"/> lends them):
/// - Each bot's seated pose runs at its own moment, not in step with every other.
/// - While the ball runs, about half of them lean in to watch it through the game's own look, as a
///   person does with Space; the game sits them back when the ball has dropped. Of the others, some
///   of those with something on the table sit through it in the game's tense wait.
/// - Once the ball has dropped, the tense ones that were not condemned relax, and those whose lives
///   went up have the game's moment of winning.
/// - Their heads turn as a person's does when that person looks round, which the official game shows
///   by turning the same part of the head: to the desk, a neighbour or the wheel while they choose,
///   the wheel while it spins, the condemned while the gun works, bots and the player alike. A head
///   only ever turns and nods, within what a neck does, so a bot turns only to one it can see from
///   where it sits; it is left to the animation whenever the animation has it.
///
/// Never one that is dead, condemned, pressing or pulling. Nothing is sent anywhere, and nothing here
/// reads anything hidden: who wins is not asked before the ball has dropped and the lives have
/// changed for everyone to see.
/// </summary>
internal static class RouletteCrowd
{
    /// <summary>The share of the bots that lean in to watch the ball in a round, and of the others with a stake, that wait tense.</summary>
    private const float LeanShare = 0.5f, TenseShare = 0.45f;

    /// <summary>How far a head turns from how it sits (degrees): to either side, up, and further down.</summary>
    private const float MaxYaw = 45f, MaxUp = 12f, MaxDown = 18f;

    /// <summary>Set from <c>Plugin.Load</c>: this game has everything the crowd uses.</summary>
    internal static bool Ready { get; set; }

    private static bool InSolo => ArenaGuard.Session == ArenaGuard.Kind.Solo;

    /// <summary>One bot of the solo, and what it is doing.</summary>
    private sealed class Bot
    {
        internal RouletteLife.Seat Seat;
        internal Animator Anim;
        internal Transform Head;
        internal Quaternion Rest, Now, Want;
        internal float Speed, NextGaze;
        internal float LeanAt = -1f, BackAt = -1f, TenseAt = -1f, WinAt = -1f, WinUntil = -1f;
        internal int Lives = -1;
        internal bool Turning, Spread, Leaning, Tense, Winning;
    }

    private static readonly Dictionary<IntPtr, Bot> _bots = new();
    private static readonly List<Bot> _list = new();
    private static readonly System.Random _rng = new();
    // The round's phase, kept as a number: a field of the game's own type would tie the loading of
    // this class to that type, and an update that renamed it would stop the mod loading, not only this.
    private static int _phase = (int)ArenaPhase.Lobby;
    private static int _round = -1;
    private static float _nextFind;
    private static Transform _wheel;
    private static bool _broken;
    private static int _seen, _spread, _leaned, _tensed, _won, _turns, _watched, _watchedYou;

    private static ArenaPhase Phase => (ArenaPhase)_phase;
    // The animator's own names for the two, hashed as the game hashes them.
    private static readonly int _plead = Animator.StringToHash("Pleading"), _winner = Animator.StringToHash("Winner");

    /// <summary>The load's line for the crowd's check, which the developer test switch can name.</summary>
    internal const string Label = "Liar's Roulette preview: the bots move between their bets";

    /// <summary>
    /// Whether this game has everything the crowd uses, by name: asked once at load. The look is a
    /// method by itself, compiled only as it runs inside the try, so a class or member an update took
    /// away fails this check and not the load that asks it.
    /// </summary>
    internal static bool Has()
    {
        if (FeatureHealth.FailsOnPurpose(Feature.None, Label)) return false;
        try { return Lookup(); }
        catch { return false; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Lookup() =>
        AccessTools.Property(typeof(ArenaGameplay), nameof(ArenaGameplay._lookSynced)) != null &&
        AccessTools.Property(typeof(ArenaGameplay), nameof(ArenaGameplay._pleading)) != null &&
        AccessTools.Property(typeof(ArenaGameplay), nameof(ArenaGameplay._winner)) != null &&
        AccessTools.Method(typeof(ArenaGameplay), nameof(ArenaGameplay.LookPoseActive)) != null &&
        AccessTools.Property(typeof(ArenaGameplay), nameof(ArenaGameplay.LeverBusy)) != null &&
        AccessTools.Property(typeof(ArenaGameplay), nameof(ArenaGameplay.StakePressWaiting)) != null &&
        AccessTools.Property(typeof(ArenaRouletteWheel), nameof(ArenaRouletteWheel.Instance)) != null;

    private static float Range(float from, float to) => from + (float)_rng.NextDouble() * (to - from);

    private static bool Chance(float share) => _rng.NextDouble() < share;

    // ------------------------------------------------------------------ every frame

    /// <summary>From <see cref="ModTicker"/>, every frame: what each bot does next. Nothing outside a solo.</summary>
    internal static void Frame()
    {
        if (!InSolo || !Ready)
        {
            if (_seen > 0 || _round >= 0 || _broken) Forget();
            return;
        }
        if (_broken) return;   // until the solo is over
        try { Step(); }
        catch (Exception e) { Break("frame", e); }
    }

    private static void Step()
    {
        var rm = ArenaRoundManager.Instance;
        if (rm == null) return;
        float now = Time.time;
        if (now >= _nextFind)
        {
            _nextFind = now + 1f;
            Find();
        }

        if ((int)rm.Phase != _phase || rm.RoundIndex != _round)
        {
            _phase = (int)rm.Phase;
            _round = rm.RoundIndex;
            Begin(now);
        }

        for (int i = 0; i < _list.Count; i++)
        {
            var bot = _list[i];
            if (bot.Seat.Play == null || bot.Anim == null || !bot.Anim.isActiveAndEnabled) continue;
            Spread(bot);
            Lean(bot, now);
            Tense(bot, now);
            Win(bot, now);
            Gaze(bot, now);
        }
    }

    /// <summary>The bots seated so far: they come in as the Arena fills its seats.</summary>
    private static void Find()
    {
        for (int i = _list.Count - 1; i >= 0; i--)
            if (_list[i].Seat.Play == null) _list.RemoveAt(i);

        var people = RouletteLife.People;
        for (int i = 0; i < people.Count; i++)
        {
            var seat = people[i];
            var play = seat.Play;
            if (play == null || seat.State == null || !RouletteLife.IsBot(seat.State) || _bots.ContainsKey(play.Pointer)) continue;
            var bot = new Bot { Seat = seat, Anim = play.animator, Head = play.HeadPivot, Speed = Range(2.5f, 4.5f) };
            if (bot.Head != null) bot.Rest = bot.Now = bot.Want = bot.Head.localRotation;
            _bots[play.Pointer] = bot;
            _list.Add(bot);
            _seen++;
        }
    }

    /// <summary>
    /// A new phase of the round. New glances soon; in the spin, who leans in to watch and who waits
    /// tense, and when; once the gun starts, the ball has dropped for everyone: the tense who were
    /// spared relax and those whose lives went up have their moment.
    /// </summary>
    private static void Begin(float now)
    {
        _wheel = null;
        for (int i = 0; i < _list.Count; i++)
        {
            var bot = _list[i];
            bot.LeanAt = bot.BackAt = bot.TenseAt = -1f;
            bot.NextGaze = now + Range(0.1f, 1.2f);
            if (!bot.Seat.Full || bot.Seat.State == null) continue;
            switch (Phase)
            {
                case ArenaPhase.Resolving:
                    bot.Lives = bot.Seat.State.Lives;
                    if (Out(bot)) break;
                    if (Chance(LeanShare))
                    {
                        bot.LeanAt = now + Range(0.3f, 3f);
                        bot.BackAt = bot.LeanAt + Range(5f, 14f);
                    }
                    else if (Staked(bot.Seat.State) && Chance(TenseShare)) bot.TenseAt = now + Range(0.5f, 6f);
                    break;
                case ArenaPhase.Execution:
                case ArenaPhase.RoundEnd:   // straight on from the spin when nobody was condemned
                    Relax(bot);
                    if (bot.Lives >= 0 && !Out(bot) && bot.Seat.State.Lives > bot.Lives) bot.WinAt = now + Range(0.8f, 2f);
                    bot.Lives = -1;
                    break;
                default:
                    Relax(bot);
                    break;
            }
        }
    }

    private static bool Out(Bot bot) => bot.Seat.State == null || bot.Seat.State.IsDead || bot.Seat.State.Condemned;

    private static bool Staked(ArenaPlayerState state) => state.RedStake > 0 || state.BlackStake > 0 || state.BetOnGreen;

    /// <summary>Its seated pose, and its hands its own: no press or pull of the game's under way, and not leaning in.</summary>
    private static bool Settled(Bot bot) =>
        !bot.Leaning && !bot.Seat.Play.LeverBusy && !bot.Seat.Play.StakePressWaiting && !bot.Anim.IsInTransition(0) &&
        bot.Anim.GetCurrentAnimatorStateInfo(0).loop && !bot.Seat.Play.LookPoseActive();

    /// <summary>The game's tense wait, as the game set it on the bot this frame, for being condemned or by the crowd.</summary>
    private static bool Pleading(Bot bot) => bot.Seat.Full && bot.Anim.GetBool(_plead);

    /// <summary>Once, as it sits waiting: its seated pose moved on to a moment of its own, blended so it does not jump.</summary>
    private static void Spread(Bot bot)
    {
        if (bot.Spread || (Phase != ArenaPhase.Countdown && Phase != ArenaPhase.ChoiceOpen)) return;
        var anim = bot.Anim;
        if (anim.IsInTransition(0) || anim.GetCurrentAnimatorClipInfoCount(0) == 0) return;
        var info = anim.GetCurrentAnimatorStateInfo(0);
        if (!info.loop) return;
        bot.Spread = true;
        if (info.length < 1f) return;
        anim.CrossFadeInFixedTime(info.fullPathHash, 0.6f, 0, Range(0f, info.length));
        _spread++;
    }

    /// <summary>Leaning in to watch the ball, as a person does with Space; the game sits it back when the ball has dropped.</summary>
    private static void Lean(Bot bot, float now)
    {
        var play = bot.Seat.Play;
        if (bot.Leaning)
        {
            if (!play._lookSynced) bot.Leaning = false;   // sat back by the game
            else if (now >= bot.BackAt || Out(bot))
            {
                play._lookSynced = false;
                bot.Leaning = false;
            }
            return;
        }
        if (bot.LeanAt < 0f || now < bot.LeanAt) return;
        bot.LeanAt = -1f;
        if (Phase != ArenaPhase.Resolving || Out(bot) || play.LeverBusy || play.StakePressWaiting || Pleading(bot)) return;
        play._lookSynced = true;
        bot.Leaning = true;
        _leaned++;
        RouletteLife.CrowdMoved(play, "lean");
    }

    /// <summary>The game's tense wait while the ball runs, for a bot with something on the table.</summary>
    private static void Tense(Bot bot, float now)
    {
        if (bot.TenseAt < 0f || now < bot.TenseAt) return;
        bot.TenseAt = -1f;
        if (Phase != ArenaPhase.Resolving || Out(bot) || Pleading(bot) || !Settled(bot)) return;
        bot.Anim.SetBool(_plead, true);
        bot.Tense = true;
        _tensed++;
        RouletteLife.CrowdMoved(bot.Seat.Play, "tense");
    }

    /// <summary>The crowd's tense wait over. One the game has condemned keeps the game's own.</summary>
    private static void Relax(Bot bot)
    {
        if (!bot.Tense) return;
        bot.Tense = false;
        if (!bot.Seat.Play._pleading && !Out(bot)) bot.Anim.SetBool(_plead, false);
    }

    /// <summary>The game's moment of winning, for a bot whose lives went up this round: on, and off again as it ends.</summary>
    private static void Win(Bot bot, float now)
    {
        if (bot.Winning)
        {
            if (now < bot.WinUntil && !Out(bot)) return;
            bot.Winning = false;
            if (!bot.Seat.Play._winner) bot.Anim.SetBool(_winner, false);
            return;
        }
        if (bot.WinAt < 0f || now < bot.WinAt) return;
        bot.WinAt = -1f;
        if (Out(bot) || Phase == ArenaPhase.MatchEnd || bot.Seat.Play._winner || !Settled(bot)) return;
        bot.Anim.SetBool(_winner, true);
        bot.Winning = true;
        bot.WinUntil = now + Range(2.2f, 2.5f);   // the game's moment is 2.1 s; it holds its end a little
        _won++;
        RouletteLife.CrowdMoved(bot.Seat.Play, "win");
    }

    // ------------------------------------------------------------------ heads

    /// <summary>Where the bot looks next, when its own animation does not have its head.</summary>
    private static void Gaze(Bot bot, float now)
    {
        if (bot.Head == null) return;
        if (Out(bot) || bot.Tense || bot.Winning || Pleading(bot) || !Settled(bot))
        {
            bot.Want = bot.Rest;
            bot.NextGaze = Math.Max(bot.NextGaze, now + 0.4f);
            return;
        }
        if (now < bot.NextGaze) return;
        bot.NextGaze = now + Hold();
        bot.Want = Pick(bot);
        bot.Turning = true;
        _turns++;
    }

    private static float Hold() => Phase switch
    {
        ArenaPhase.Resolving => Range(2.5f, 6f),
        ArenaPhase.RoundEnd => Range(1f, 3f),
        ArenaPhase.Execution => Range(0.8f, 2.5f),
        _ => Range(1.5f, 5f),
    };

    private static Quaternion Pick(Bot bot)
    {
        double r = _rng.NextDouble();
        switch (Phase)
        {
            case ArenaPhase.Countdown:
            case ArenaPhase.ChoiceOpen:
                return r < 0.35 ? Desk(bot) : r < 0.6 ? Toward(bot, Wheel()) : r < 0.85 ? Side(bot) : Ahead(bot);
            case ArenaPhase.Resolving:
                return r < 0.85 ? Toward(bot, Wheel()) : Side(bot);
            case ArenaPhase.RoundEnd:
                return r < 0.4 ? Toward(bot, Wheel()) : r < 0.7 ? Desk(bot) : Side(bot);
            case ArenaPhase.Execution:
                var who = r < 0.75 ? Condemned(bot) : null;
                if (who == null) return r < 0.9 ? Toward(bot, Wheel()) : Desk(bot);
                _watched++;
                if (who.Play.isLocalPlayer)
                {
                    _watchedYou++;
                    RouletteLife.CrowdMoved(bot.Seat.Play, "watch");
                }
                return Toward(bot, who.Play.HeadPivot.position);
            default:
                return bot.Rest;
        }
    }

    private static Quaternion Desk(Bot bot) => Look(bot, Range(-8f, 8f), Range(8f, 15f));

    private static Quaternion Side(Bot bot) => Look(bot, (Chance(0.5f) ? -1f : 1f) * Range(20f, 38f), Range(-5f, 5f));

    private static Quaternion Ahead(Bot bot) => Look(bot, Range(-15f, 15f), Range(-6f, 6f));

    /// <summary>Its head turned toward a place, as far as a neck goes.</summary>
    private static Quaternion Toward(Bot bot, Vector3? at)
    {
        if (at == null) return Ahead(bot);
        Vector3 face = Sitting(bot) * Vector3.forward, to = at.Value - bot.Head.position;
        Vector3 flatFace = new(face.x, 0f, face.z), flatTo = new(to.x, 0f, to.z);
        if (flatFace.sqrMagnitude < 1e-4f || flatTo.sqrMagnitude < 1e-4f) return bot.Rest;
        float yaw = Vector3.SignedAngle(flatFace, flatTo, Vector3.up);
        float down = Up(face) - Up(to);
        return Look(bot, yaw + Range(-4f, 4f), down + Range(-3f, 3f));
    }

    private static float Up(Vector3 v) => Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;

    /// <summary>Its head as it sits, in the world: its neck as it is now, the head straight on it.</summary>
    private static Quaternion Sitting(Bot bot)
    {
        var parent = bot.Head.parent;
        return (parent != null ? parent.rotation : Quaternion.identity) * bot.Rest;
    }

    /// <summary>
    /// Its head from how it sits: turned to one side about the upright, then nodded up or down about
    /// the line through its ears. Never rolled, and never further than a neck goes.
    /// </summary>
    private static Quaternion Look(Bot bot, float yaw, float down)
    {
        var parent = bot.Head.parent;
        var neck = parent != null ? parent.rotation : Quaternion.identity;
        var sitting = neck * bot.Rest;
        Vector3 face = sitting * Vector3.forward;
        Vector3 flat = new(face.x, 0f, face.z);
        if (flat.sqrMagnitude < 1e-4f) return bot.Rest;
        Vector3 ears = Vector3.Cross(Vector3.up, flat.normalized);
        var turn = Quaternion.AngleAxis(Mathf.Clamp(yaw, -MaxYaw, MaxYaw), Vector3.up) *
                   Quaternion.AngleAxis(Mathf.Clamp(down, -MaxUp, MaxDown), ears);
        return Quaternion.Inverse(neck) * (turn * sitting);
    }

    private static Vector3? Wheel()
    {
        if (_wheel == null)
        {
            var wheel = ArenaRouletteWheel.Instance;
            _wheel = wheel != null ? wheel.transform : null;
        }
        return _wheel != null ? _wheel.position : null;
    }

    /// <summary>
    /// The nearest condemned one still alive that this bot can turn to, while the gun works: another
    /// bot, or the player, whom the bots watch as they watch each other.
    /// </summary>
    private static RouletteLife.Seat Condemned(Bot bot)
    {
        Vector3 at = bot.Head.position, ahead = bot.Seat.Play.transform.forward;
        float best = float.MaxValue;
        RouletteLife.Seat found = null;
        var people = RouletteLife.People;
        for (int i = 0; i < people.Count; i++)
        {
            var seat = people[i];
            var state = seat.State;
            if (seat == bot.Seat || seat.Play == null || state == null || !state.Condemned || state.IsDead) continue;
            var head = seat.Play.HeadPivot;
            if (head == null) continue;
            Vector3 d = head.position - at;
            if (Vector3.Angle(new Vector3(ahead.x, 0f, ahead.z), new Vector3(d.x, 0f, d.z)) > MaxYaw) continue;
            float far = d.sqrMagnitude;
            if (far < best) { best = far; found = seat; }
        }
        return found;
    }

    /// <summary>
    /// From <see cref="ModTicker"/>'s LateUpdate, once the game's animations have run: each head eased
    /// toward where it looks, and let go again, straight, once its own animation needs it.
    /// </summary>
    internal static void Late()
    {
        if (!InSolo || !Ready || _broken || _list.Count == 0) return;
        try { Turn(); }
        catch (Exception e) { Break("late frame", e); }
    }

    /// <summary>The heads, a method of their own as <see cref="Step"/> is: what of the game it names is looked up only in a solo.</summary>
    private static void Turn()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < _list.Count; i++)
        {
            var bot = _list[i];
            if (!bot.Turning || bot.Head == null || bot.Seat.Play == null) continue;
            bot.Now = Quaternion.Slerp(bot.Now, bot.Want, 1f - Mathf.Exp(-dt * bot.Speed));
            bot.Head.localRotation = bot.Now;
            if (bot.Want == bot.Rest && Quaternion.Angle(bot.Now, bot.Rest) < 0.5f)
            {
                bot.Head.localRotation = bot.Now = bot.Rest;
                bot.Turning = false;
            }
        }
    }

    // ------------------------------------------------------------------ the end

    private static void Break(string where, Exception e)
    {
        _broken = true;
        Plugin.Log.LogWarning($"[roulette] the crowd stops for this solo: its {where} failed ({e.GetType().Name}: {e.Message})");
    }

    private static void Forget()
    {
        if (_seen > 0)
            Plugin.Log.LogInfo($"[roulette] the solo's crowd: {_seen} bots, {_spread} set apart, {_leaned} times one leaned in to watch the ball, " +
                               $"{_tensed} tense waits, {_won} wins, {_turns} head turns ({_watched} to the condemned, {_watchedYou} of them to the player)");
        _bots.Clear();
        _list.Clear();
        _phase = (int)ArenaPhase.Lobby;
        _round = -1;
        _wheel = null;
        _broken = false;
        _seen = _spread = _leaned = _tensed = _won = _turns = _watched = _watchedYou = 0;
    }

    // ------------------------------------------------------------------ tests

    /// <summary>For the test driver's probe: how the crowd holds this head, and how it sits.</summary>
    internal static string HeadOf(Transform head)
    {
        foreach (var bot in _list)
        {
            if (bot.Head != head) continue;
            Vector3 face = Sitting(bot) * Vector3.forward, body = bot.Seat.Play.transform.forward;
            return $"sitting {bot.Rest.eulerAngles}, its face {Up(face):0} up and {Vector3.SignedAngle(new Vector3(body.x, 0f, body.z), new Vector3(face.x, 0f, face.z), Vector3.up):0} " +
                   $"round from its body; {(bot.Turning ? $"the crowd turns it to {bot.Now.eulerAngles}" : "the crowd leaves it")}";
        }
        return "not one of the crowd's";
    }

    /// <summary>For the test driver: what the crowd is doing now.</summary>
    internal static string Describe()
    {
        int leaning = 0, tense = 0, winning = 0, turning = 0, spread = 0;
        foreach (var bot in _list)
        {
            if (bot.Leaning) leaning++;
            if (bot.Tense) tense++;
            if (bot.Winning) winning++;
            if (bot.Turning) turning++;
            if (bot.Spread) spread++;
        }
        return $"crowd: ready {Ready}, broken {_broken}, {_list.Count} bots, phase {Phase} round {_round}; {spread} set apart; now " +
               $"{leaning} leaning in, {tense} tense, {winning} winning, {turning} heads turned; so far {_leaned} leaned in, {_tensed} tense, {_won} won, " +
               $"{_turns} turns ({_watched} to the condemned, {_watchedYou} to the player)";
    }
}
