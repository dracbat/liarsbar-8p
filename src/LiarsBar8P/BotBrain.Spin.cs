using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

internal static partial class BotBrain
{
    /// <summary>
    /// Liar's Slots: spin its own machine, then claim how many of its four reels show the round's
    /// suit, or call the last claim a lie.
    ///
    /// What the bot knows is what its chair knows: its own four reels once they stop, the round's
    /// suit, and the claim on the table. Nobody else's reels, which the host rolls for every machine
    /// and shows to each player only their own until a liar call turns one over. Each reel shows the
    /// round's suit one time in four, so of a machine nobody has seen, a claim of one or more is true
    /// about two times in three, two or more about one time in four, three or more one time in
    /// twenty, and all four hardly ever.
    ///
    /// On its turn it spins, the way the game spins for a player who lets the clock run, unless the
    /// game lets it claim on the reels it has already spun this round, as it does after a liar call.
    /// Once its reels have stopped and the game lets it move, it calls the last claim a lie or makes its own:
    /// the number its reels show, or now and then, by its bluffing habit, one more, as long as a claim
    /// that high is true of one machine in twenty, and never past the game's own ceiling. It calls a
    /// claim of three or four a lie, a claim of two only now and then, by its own suspicion, and a
    /// claim of one never. A claim of none cannot be called.
    ///
    /// It takes the all-red penalty when its turn starts while one is due, and answers a claim of
    /// four, as a person's own copy does by itself. It never executes anybody: when a player may is
    /// not read yet. Two steps of a liar call that only a seat's own copy takes have a watchdog each:
    /// the reveal of a bot's reels twenty seconds after the call, and the button of a bot's dead spin
    /// (pressed in a clean run by <see cref="BotSeats.DeadSpin"/>, at its animation's own moment).
    /// Neither fires in a clean run, and the log says so when one does. Nothing of its reels, or of
    /// whether its claim is true, is ever logged.
    /// </summary>
    private static class Spin
    {
        /// <summary>The chance that at least n of a machine's four reels show the round's suit, n from 0 to 4.</summary>
        private static readonly double[] AtLeast = { 1.0, 0.684, 0.262, 0.051, 0.004 };

        /// <summary>A claim less likely than this on a machine nobody has seen is called a lie.</summary>
        private const double CallBelow = 0.1;

        /// <summary>A bluff never claims more than one machine in this many could show.</summary>
        private const double BluffFloor = 0.05;

        /// <summary>The game's ceiling, for a table where it cannot be read: four reels to a machine.</summary>
        private const int Reels = 4;

        /// <summary>
        /// How long after its machine stops the bot may claim: the game lets a person claim a moment
        /// after their reels stop, and a claim sooner, while the spin still plays, cuts it short.
        /// </summary>
        private const float SpinSettles = 1.5f;

        /// <summary>The all-red penalty and the jackpot answer follow the start of a turn by this much.</summary>
        private const float AnswerAfter = 0.8f;

        /// <summary>The reveal of a bot's reels, waited for this long after a liar call before the host makes it.</summary>
        private const float RevealWatch = 20f;

        /// <summary>A bot's dead spin, waited for this long after its moment before the host presses its button.</summary>
        private const float DeadSpinWatch = 8f;

        /// <summary>The spin's own reveal, which lets the bot move, waited for this long before the host plays it.</summary>
        private const float SpinRevealWatch = 8f;

        /// <summary>One bot's turn: when it started, what it has answered, and when it spun.</summary>
        private sealed class Turn
        {
            internal bool Started, Penalty, Jackpot, RevealPlayed, NoSpin;
            internal float StartedAt, SpunAt = -1f;
            internal int No;
        }

        private static readonly Dictionary<uint, Turn> _turns = new();
        private static int _turnNo, _round;
        private static bool _wasSettling;

        // The watchdogs: the liar call being watched, and each bot's dead-spin moment.
        private static float _calledAt = -1f;
        private static bool _revealMade;
        private static readonly Dictionary<uint, float> _deadSpinSince = new();
        private static readonly HashSet<uint> _deadSpinPressed = new();

        internal static void MatchStarting()
        {
            _turns.Clear();
            _turnNo = 0;
            _round = 0;
            _wasSettling = false;
            _calledAt = -1f;
            _revealMade = false;
            _deadSpinSince.Clear();
            _deadSpinPressed.Clear();
        }

        private static Turn TurnOf(BotSeats.Seat seat)
        {
            uint key = seat.Identity.netId;
            if (!_turns.TryGetValue(key, out var turn)) _turns[key] = turn = new Turn();
            return turn;
        }

        internal static void Tick(Manager m)
        {
            var s = m.SpinGame;
            if (s == null) return;
            float now = Time.time;

            // A liar call, the reveal and the dead spin that settle it: nobody moves then.
            bool settling;
            try { settling = BotTurnGuard.Settling(s); }
            catch (Exception e) { CannotTell("Liar's Slots", e); return; }
            if (_wasSettling && !settling) _round++;
            _wasSettling = settling;

            Watch(m, s, settling, now);

            foreach (var seat in BotSeats.Seated())
            {
                var gp = seat.Spin;
                if (gp == null) continue;
                var p = seat.Player;
                var mind = MindOf(seat);
                var turn = TurnOf(seat);
                if (p.Dead || !p.HaveTurn || settling)
                {
                    Idle(mind);
                    if (turn.Started) _turns[seat.Identity.netId] = new Turn();
                    if (!p.HaveTurn) TurnOver(gp);
                    continue;
                }

                try
                {
                    if (TestFault == Fault.Move && Fair.TestsAllowed) throw new InvalidOperationException("test: the move fails");
                    Play(m, s, seat, mind, turn, now);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"[bot] seat {p.Slot} could not move in Liar's Slots: {e.Message}");
                    BotTurnGuard.Trip($"a bot's move in Liar's Slots failed ({e.Message})");
                }
            }
        }

        /// <summary>One bot's turn, a step at a time: what its turn's start asks of it, the spin, then the claim or the call.</summary>
        private static void Play(Manager m, LiarsSpinGameplayManager s, BotSeats.Seat seat, Mind mind, Turn turn, float now)
        {
            var gp = seat.Spin;
            var p = seat.Player;
            if (!turn.Started)
            {
                turn.Started = true;
                turn.StartedAt = now;
                turn.No = ++_turnNo;
                // The light that shows whose turn it is, which a person's own copy turns on as its turn starts.
                Voice(seat, "turn light", () => gp.UserCode_Cmd_PlayTurnVfx());
            }

            var last = s.LastBetPlayer;
            bool lastIsMe = last != null && last.GetInstanceID() == p.gameObject.GetInstanceID();

            // What a person's own copy does by itself as its turn starts.
            if (now - turn.StartedAt >= AnswerAfter)
            {
                if (!turn.Penalty && s.GiveAllRedPenalty && last != null && !lastIsMe)
                {
                    turn.Penalty = true;
                    Dev.Log("bot", $"seat {p.Slot} takes the all-red penalty");
                    gp.UserCode_Cmd_ApplyAllRedPenalty();
                }
                if (!turn.Jackpot && s.LastShowsCount == Reels && last != null && !lastIsMe && s.LastShowsName != p.PlayerName && Alive(last))
                {
                    turn.Jackpot = true;
                    Voice(seat, "jackpot", () => gp.UserCode_CmdAnswerJackpot());
                }
            }

            // After a liar call the game may let the player whose turn it is claim on the reels it has
            // already spun this round: a person's own copy then offers no spin at all, only the claim.
            if (turn.SpunAt < 0f && !turn.NoSpin)
            {
                try { turn.NoSpin = gp.CanBidWithoutSpin; } catch { }
                if (turn.NoSpin) Dev.Log("bot", $"seat {p.Slot} claims on the reels it already has, as the game lets it");
            }

            // The spin first: the server rolls its reels, and every screen sees its machine spin.
            if (turn.SpunAt < 0f && !turn.NoSpin)
            {
                if (!Ready(mind, p, m, $"{_round}:{turn.No}:spin")) return;
                Dev.Log("bot", $"seat {p.Slot} spins");
                gp.UserCode_CmdRequestPlayAutoSlotAnim();
                gp.UserCode_Cmd_RequestSecretSpin();
                gp.UserCode_ResetTime();
                turn.SpunAt = now;
                return;
            }

            // Then the move, once its own reels have stopped and the game lets it, as it does a person.
            // The stop is the end of its machine's animation, which the host hears as the seat's own
            // copy would send it; the game may already let it move before then, as after a liar call.
            float stopped = turn.NoSpin ? turn.StartedAt : seat.SpinStoppedAt >= turn.SpunAt ? seat.SpinStoppedAt : -1f;
            if (stopped < 0f && turn.RevealPlayed) stopped = turn.SpunAt + SpinRevealWatch;
            if (stopped < 0f && now - turn.SpunAt >= SpinRevealWatch)
            {
                // The animation's end comes from the machine's own animation on the host. Never in a clean run.
                turn.RevealPlayed = true;
                stopped = now;
                Plugin.Log.LogWarning($"[bot] seat {p.Slot}'s spin had not ended {now - turn.SpunAt:0} s after it began - the host ends it");
                gp.UserCode_RevealAnimation();
            }
            bool may = false;
            try { may = s.CanGiveBid; } catch { }
            bool hold = !may || stopped < 0f || now - stopped < SpinSettles;
            if (!Ready(mind, p, m, $"{_round}:{turn.No}:claim", hold)) return;

            int claim = s.LastShowsCount;
            bool callable = s.isBetGivenBefore && last != null && !lastIsMe && claim >= 1 && claim <= Reels;
            if (callable && ShouldCall(claim, mind))
            {
                Liar(seat, claim);
                return;
            }
            Claim(seat, mind, Own(gp));
        }

        /// <summary>
        /// The end of a bot's turn, as its own copy would see it: the offer to claim without a spin
        /// goes with the turn. A person's own copy drops it as their turn ends; on the host it stayed,
        /// and a seat that kept it never had its machine made ready for a spin again, so every later
        /// spin of that seat stalled.
        /// </summary>
        private static void TurnOver(SpinGamePlay gp)
        {
            try { if (gp.CanBidWithoutSpin) gp.CanBidWithoutSpin = false; }
            catch { }
        }

        /// <summary>A claim of three or four, nearly always; of two, by its own suspicion; of one, never.</summary>
        private static bool ShouldCall(int claim, Mind mind)
        {
            double likely = AtLeast[Math.Min(claim, Reels)];
            if (likely < CallBelow + Math.Max(0, mind.Suspicion) * 0.5) return true;
            return claim == 2 && mind.Rng.NextDouble() < Math.Max(0, mind.Suspicion);
        }

        /// <summary>Its own reels, as the host counts them against the round's suit at a liar call.</summary>
        private static int Own(SpinGamePlay gp)
        {
            int n = gp.CorrectSlotCount();
            return Math.Max(0, Math.Min(Reels, n));
        }

        private static void Claim(BotSeats.Seat seat, Mind mind, int own)
        {
            var gp = seat.Spin;
            int ceiling = SpinBidCap.Ceiling();
            if (ceiling <= 0) ceiling = Reels;

            int count = Math.Min(own, ceiling);
            if (count + 1 <= ceiling && AtLeast[Math.Min(count + 1, Reels)] >= BluffFloor && mind.Rng.NextDouble() < mind.Bluff)
                count++;

            Dev.Log("bot", $"seat {seat.Player.Slot} claims {count}");
            gp.UserCode_RiseCmd__Int32(count);
            Voice(seat, "claim", () => gp.UserCode_Cmd_PlayRiseVfx());
            gp.UserCode_ResetTurn();
            gp.UserCode_CmdGiveTurnSpin();
        }

        private static void Liar(BotSeats.Seat seat, int claim)
        {
            var gp = seat.Spin;
            Dev.Log("bot", $"seat {seat.Player.Slot} calls LIAR on a claim of {claim}");
            Voice(seat, "liar", () => gp.UserCode_PlayLiarCMD());
            gp.UserCode_CallLiar();
            Voice(seat, "liar light", () => gp.UserCode_Cmd_PlayLiarVfx());
        }

        private static bool Alive(GameObject player)
        {
            try
            {
                var stats = player.GetComponent<PlayerStats>();
                return stats != null && !stats.Dead;
            }
            catch { return false; }
        }

        // ---------------------------------------------------------------- the watchdogs

        /// <summary>
        /// The two steps of a liar call a bot's seat has no copy to take, watched on the host: the
        /// reveal of a bot's reels, which the end of its machine's reveal animation sends, and a bot's
        /// dead spin, whose button <see cref="BotSeats.DeadSpin"/> presses. Either one taken here is
        /// a step that went missing, and it is said.
        /// </summary>
        private static void Watch(Manager m, LiarsSpinGameplayManager s, bool settling, float now)
        {
            // The reveal is waited for between the call and the dead spin, which the reveal starts.
            bool calling = false, deadSpin = false;
            try { calling = s.isCallingLiar; deadSpin = s.isDeadSpin; } catch { }
            if (!calling) { _calledAt = -1f; _revealMade = false; }
            else if (_calledAt < 0f) _calledAt = now;

            if (calling && !deadSpin && !_revealMade && now - _calledAt >= RevealWatch)
            {
                _revealMade = true;
                bool ended = true;
                try { ended = s.isRevealAnimEnd; } catch { }
                var last = s.LastBetPlayer;
                var lastGp = last != null ? last.GetComponent<SpinGamePlay>() : null;
                if (!ended && lastGp != null && BotSeats.Is(lastGp))
                {
                    Plugin.Log.LogWarning($"[bot] the reveal of a bot's reels had not come {now - _calledAt:0} s after the liar call - the host makes it");
                    lastGp.UserCode_RevealAll();
                }
            }

            foreach (var seat in BotSeats.Seated())
            {
                var gp = seat.Spin;
                if (gp == null) continue;
                uint key = seat.Identity.netId;
                bool moment = false;
                try { moment = !seat.Player.Dead && gp.isDeadSpinMoment; } catch { }
                if (!moment) { _deadSpinSince.Remove(key); _deadSpinPressed.Remove(key); continue; }
                if (!_deadSpinSince.TryGetValue(key, out float since)) { _deadSpinSince[key] = now; continue; }
                if (_deadSpinPressed.Contains(key) || now - since < DeadSpinWatch) continue;

                bool pressed = true;
                try { pressed = s.isButtonClicked || !s.isDeadSpin; } catch { }
                _deadSpinPressed.Add(key);
                if (pressed) continue;
                Plugin.Log.LogWarning($"[bot] seat {seat.Player.Slot}'s dead spin had not been pressed {now - since:0} s into its moment - the host presses it");
                gp.UserCode_ButtonClicked();
            }
        }
    }
}
