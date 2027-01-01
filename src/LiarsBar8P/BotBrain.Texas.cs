using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiarsBar8P;

internal static partial class BotBrain
{
    /// <summary>
    /// Liar's Poker: put a bullet in and stay, fold, or go all in, and now and then swap a card first.
    ///
    /// What the bot knows is what its chair knows: its own two cards, the table cards that have been
    /// turned over, the cards its own swap menu shows it when it opens one, who is still in the hand,
    /// and the bullets in front of it. From its own cards and the open table cards it plays the rest
    /// of the hand out a few hundred times in its head, dealing the cards it has not seen at random to
    /// the table and to the players still in, and counts how often its hand comes out best. It never
    /// looks at the table cards still face down or at anybody else's cards, which the host holds for
    /// everybody: the game turns those over in its own time.
    ///
    /// Then it weighs two chances of a bullet. A fold fires the revolver on the bullets it has put in;
    /// staying to the showdown fires it on more, if anybody beats it. It stays when staying is the
    /// safer of the two, by its own boldness, and now and then on a weak hand by its bluffing habit.
    /// In the first betting round, where a fold costs nothing, it takes the Coward's Fold the game
    /// allows once a match, and only with a poor hand. With a hand far ahead of the table after the
    /// first round it may go all in. When somebody else goes all in it answers within a few seconds:
    /// in when its hand is likelier to win than the bullets it has put in are to kill it on a fold.
    ///
    /// Early in a hand, holding a poor pair of cards, it may swap the one it rates lower for the best of
    /// what the game offers, if any of it is better. It holds the card up for a few seconds first, as a
    /// person does while the menu is open.
    ///
    /// Its rise, fold and all-in are the game's own, with their animations and their shots, and the
    /// commands they send run on the host (<see cref="BotSeats"/>). A move that does not land is made
    /// again through the server's own bodies, and the log says so: that never happens in a clean run.
    /// Nothing of its cards or its reckoning is ever logged.
    /// </summary>
    private static class Texas
    {
        /// <summary>The game's last betting round, counted from 0; the showdown follows it.</summary>
        private const int LastRound = 3;

        /// <summary>
        /// Under this many seconds on the clock a bot moves at once. Earlier than at the other tables:
        /// a rise lands a second or two after it is made, once the bullet is down, and a person's own
        /// copy rises for them at nought.
        /// </summary>
        private const float Late = 4f;

        /// <summary>How many times the rest of a hand is played out for one decision.</summary>
        private const int Trials = 300;

        /// <summary>The same for each card a swap menu offers.</summary>
        private const int SwapTrials = 120;

        /// <summary>Chambers in the revolver: a stake of this many is certain death.</summary>
        private const double Chambers = 8.0;

        /// <summary>
        /// In the first round, a hand worth less than this share of an even chance takes the Coward's
        /// Fold: about the worst third of hands at a full table.
        /// </summary>
        private const double CowardBelow = 0.7;

        /// <summary>A hand worth less than this share of an even chance may be swapped from.</summary>
        private const double SwapBelow = 0.9;

        /// <summary>How often a poor hand that may swap does.</summary>
        private const double SwapRate = 0.7;

        /// <summary>A card from the menu is taken only if it raises the chance of winning by this much.</summary>
        private const double SwapGain = 0.02;

        /// <summary>A swap is only started with this many seconds on the clock: the look, the game's animation and the bet.</summary>
        private const float SwapRoom = 14f;

        /// <summary>How long the bot holds the card up before it goes.</summary>
        private const float SwapLookMin = 2f, SwapLookMax = 3.5f;

        /// <summary>
        /// After its choice the bot bets once the swap has been seen: three to four seconds, when its cards are held still again.
        /// Looked for from the first of these on, and never waited for beyond the second.
        /// </summary>
        private const float SwapSeen = 1f, SwapEnds = 6f;

        private static readonly int CardsHeld = Animator.StringToHash("CardsOpenIdle");

        /// <summary>All in, from the second round, with at least this chance of the best hand.</summary>
        private const double AllInFrom = 0.72;

        /// <summary>How often a hand that may go all in does.</summary>
        private const double AllInRate = 0.5;

        /// <summary>Answering somebody else's all in: the bot thinks for this long.</summary>
        private const float VoteMin = 1f, VoteMax = 3f;

        /// <summary>And always answers with this long still on the all-in clock.</summary>
        private const float VoteLast = 2f;

        /// <summary>How much an all-in's starter is taken to be ahead of a random hand.</summary>
        private const double StarterEdge = 0.8;

        /// <summary>How long a rise or an all-in may take to land through the game's own animation.</summary>
        private const float RiseLands = 8f;

        /// <summary>How long a fold may take to land, the revolver's own scene included.</summary>
        private const float FoldLands = 20f;

        /// <summary>One bot's moves in flight, kept apart from its mind so a new hand starts clean.</summary>
        private sealed class Play
        {
            // A swap in progress: which of its two cards goes back and which of those offered comes,
            // since when the card is held up, and when it went (0 while it has not).
            internal bool Swapping;
            internal int SwapIdx, SwapPick;
            internal float OpenedAt, LookFor, ChosenAt;
            internal int SwappedHand = -1;

            // A move made and not yet seen to land.
            internal string Move;
            internal bool MoveAllIn;
            internal float MovedAt;
            internal int MoveHand;

            // Somebody else's all in, being answered.
            internal float VoteAt = -1f;
        }

        private static readonly Dictionary<uint, Play> _plays = new();
        private static readonly HashSet<string> _said = new(StringComparer.Ordinal);

        internal static void MatchStarting()
        {
            _plays.Clear();
            _said.Clear();
        }

        private static Play PlayOf(BotSeats.Seat seat)
        {
            uint key = seat.Identity.netId;
            if (!_plays.TryGetValue(key, out var play)) _plays[key] = play = new Play();
            return play;
        }

        internal static void Tick(Manager m)
        {
            var t = m.TexasGame;
            if (t == null) return;
            float now = Time.time;

            // The all-in vote and the showdown: nobody takes a turn then. Asked inside a try of its own.
            bool allIn, showdown;
            int round;
            try
            {
                BotTurnGuard.Settling(t);
                allIn = t.AllInMode;
                showdown = t.ShowdownActive;
                round = t.TexasRound;
            }
            catch (Exception e) { CannotTell("Liar's Poker", e); return; }
            int hand = TexasSwap.HandsDealt;

            foreach (var seat in BotSeats.Seated())
            {
                var gp = seat.Texas;
                if (gp == null) continue;
                var p = seat.Player;
                var mind = MindOf(seat);
                var play = PlayOf(seat);
                try
                {
                    Land(m, seat, play, hand, allIn, showdown, now);

                    if (p.Dead) { Idle(mind); Forget(seat, play); continue; }
                    if (allIn)
                    {
                        Idle(mind);
                        CloseSwap(seat, play, "the table went all in");
                        Vote(m, t, seat, mind, play, now);
                        continue;
                    }
                    play.VoteAt = -1f;

                    if (play.Swapping) { Swap(m, t, seat, mind, play, hand, round, now); continue; }
                    if (!p.HaveTurn || showdown || gp.Folded || gp.Rised || play.Move != null) { Idle(mind); continue; }

                    string moment = $"{hand}:{round}";
                    if (!Ready(mind, p, m, moment, lastMoment: Late)) continue;

                    if (TestFault == Fault.Move && Fair.TestsAllowed) throw new InvalidOperationException("test: the move fails");
                    Choose(m, t, seat, mind, play, hand, round, now);
                }
                catch (Exception e)
                {
                    Forget(seat, play);
                    Plugin.Log.LogWarning($"[bot] seat {p.Slot} could not move in Liar's Poker: {e.Message}");
                    BotTurnGuard.Trip($"a bot's move in Liar's Poker failed ({e.Message})");
                }
            }
        }

        private static void Forget(BotSeats.Seat seat, Play play)
        {
            CloseSwap(seat, play, "it moves no more");
            play.ChosenAt = 0f;
            play.VoteAt = -1f;
        }

        // ---------------------------------------------------------------- what the chair sees

        /// <summary>Its own two cards, the open table cards, and how many others are still in the hand.</summary>
        private sealed class View
        {
            internal int A, B;
            internal readonly List<int> Open = new(5);
            internal int Others;
        }

        /// <summary>A card as the game numbers them, 1 to 52: four suits to each value, twos first.</summary>
        private static bool IsCard(int c) => c >= 1 && c <= 52;

        private static View Look(Manager m, TexasGamePlayManager t, BotSeats.Seat seat)
        {
            var own = seat.Texas.CardTypes;
            if (own == null || own.Count < 2) return null;
            int a = own[0], b = own[1];
            if (!IsCard(a) || !IsCard(b) || a == b) return null;

            var view = new View { A = a, B = b };
            var open = t.OpenTableCards;
            if (open != null)
                for (int i = 0; i < open.Count && view.Open.Count < 5; i++)
                {
                    int c = open[i];
                    if (IsCard(c) && c != a && c != b && !view.Open.Contains(c)) view.Open.Add(c);
                }

            // Who has folded is said to the whole table as it happens.
            foreach (var q in m.Players)
            {
                if (q == null || q.Dead || q.Pointer == seat.Player.Pointer) continue;
                var other = q.GetComponent<TexasGamePlay>();
                if (other != null && !other.Folded) view.Others++;
            }
            return view;
        }

        // ---------------------------------------------------------------- the turn

        /// <summary>Whether the test driver's "botmove" has every bot that may make this move make it.</summary>
        private static bool Told(string move) => TestPokerMove == move && Fair.TestsAllowed;

        private static void Choose(Manager m, TexasGamePlayManager t, BotSeats.Seat seat, Mind mind, Play play,
                                   int hand, int round, float now)
        {
            var view = Look(m, t, seat);
            if (view == null)
            {
                // Its cards cannot be read, as before they are dealt: stay in, as a person's clock does.
                Say("cards", $"[bot] seat {seat.Player.Slot}'s cards could not be read - it stays in");
                Rise(seat, play, hand, now, allIn: false);
                return;
            }

            double win = Chance(view.A, view.B, view.Open, view.Others, mind.Rng, Trials);
            if (!Told("rise") && !Told("allin") && MaySwap(m, seat.Texas, round, play, hand) && (Told("swap") || PoorHand(view, win, mind)))
            {
                // Chosen before the card is held up: from there the game knows no way back, for a person either.
                play.SwappedHand = hand;
                int idx = Weaker(view), pick = BestOption(seat.Texas, view, idx, round, mind);
                if (pick < 0 && Told("swap")) pick = 0;
                if (pick >= 0)
                {
                    OpenSwap(seat, play, idx, pick, mind, now);
                    return;
                }
                Dev.Log("bot", $"seat {seat.Player.Slot} finds no better card to swap for");
            }
            if (Told("allin") && round > 0) { Rise(seat, play, hand, now, allIn: true); return; }
            Bet(seat, mind, play, view, win, hand, round, now, swapped: play.SwappedHand == hand);
        }

        /// <summary>Stay, fold or go all in, by the two chances of a bullet.</summary>
        private static void Bet(BotSeats.Seat seat, Mind mind, Play play, View view, double win,
                                int hand, int round, float now, bool swapped)
        {
            // The test driver's word holds after a swap too.
            if (Told("rise") || Told("allin") || Told("swap")) { Rise(seat, play, hand, now, allIn: false); return; }

            var gp = seat.Texas;
            int stake = Math.Max(0, gp.Bullets);
            double even = 1.0 / (view.Others + 1);
            double boldness = (mind.Bluff - 0.15) * 2 + mind.Suspicion;   // about -0.35 to +0.35

            // Nobody left to beat: stay, and the hand is its.
            if (view.Others == 0) { Rise(seat, play, hand, now, allIn: false); return; }

            if (round == 0)
            {
                bool coward = false;
                try { coward = gp.CowardFoldCount > 0; } catch { }
                if (coward && win < even * (CowardBelow - boldness * 0.3) && mind.Rng.NextDouble() >= mind.Bluff)
                {
                    Fold(seat, play, hand, now, coward: true);
                    return;
                }
                Rise(seat, play, hand, now, allIn: false);
                return;
            }

            // Far ahead of the table: sometimes all in, never in the turn it swapped, as the game's own keys allow.
            if (!swapped && win >= AllInFrom - boldness * 0.1 && mind.Rng.NextDouble() < AllInRate)
            {
                Rise(seat, play, hand, now, allIn: true);
                return;
            }

            // Folding now fires the bullets in front of it; staying fires one more for each round
            // left, this one included, if it loses.
            int left = Math.Max(1, LastRound - round + 1);
            double foldRisk = stake / Chambers;
            double stayRisk = (1.0 - win) * Math.Min(Chambers, stake + left) / Chambers;
            bool stay = stayRisk <= foldRisk * (1.0 + boldness) || mind.Rng.NextDouble() < mind.Bluff * 0.5;

            if (stay) Rise(seat, play, hand, now, allIn: false);
            else Fold(seat, play, hand, now, coward: false);
        }

        private static void Rise(BotSeats.Seat seat, Play play, int hand, float now, bool allIn)
        {
            var gp = seat.Texas;
            play.Move = allIn ? "all in" : "rise";
            play.MoveAllIn = allIn;
            play.MovedAt = now;
            play.MoveHand = hand;
            Dev.Log("bot", $"seat {seat.Player.Slot} {(allIn ? "goes ALL IN" : "stays in with a bullet")}");
            if (allIn) gp.AllInF();
            else gp.Rise();
        }

        private static void Fold(BotSeats.Seat seat, Play play, int hand, float now, bool coward)
        {
            var gp = seat.Texas;
            play.Move = "fold";
            play.MoveAllIn = false;
            play.MovedAt = now;
            play.MoveHand = hand;
            Dev.Log("bot", $"seat {seat.Player.Slot} folds{(coward ? " - the Coward's Fold" : "")}");
            gp.Fold(coward);
        }

        /// <summary>
        /// A move made is seen to land: the rise taken, the fold's turn handed on, the hand over or the
        /// seat out. One that has not after a while is made again through the server's own bodies, as
        /// the harness's players make theirs, and the log says so once a match.
        /// </summary>
        private static void Land(Manager m, BotSeats.Seat seat, Play play, int hand, bool allIn, bool showdown, float now)
        {
            if (play.Move == null) return;
            var gp = seat.Texas;
            var p = seat.Player;

            bool landed;
            if (p.Dead || hand != play.MoveHand || showdown) landed = true;
            else if (play.Move == "fold") landed = gp.Folded || AnotherHolds(m, p);
            else landed = gp.Rised || gp.Folded || !p.HaveTurn || (play.MoveAllIn && allIn);
            if (landed) { play.Move = null; return; }

            float waited = now - play.MovedAt;
            if (waited < (play.Move == "fold" ? FoldLands : RiseLands)) return;

            string move = play.Move;
            play.Move = null;
            Plugin.Log.LogWarning($"[bot] seat {p.Slot}'s {move} had not landed {waited:0} s after it was made - made again the server's way");
            if (move == "fold")
            {
                gp.UserCode_CmdRequestRevolverOutcome();
                gp.UserCode_CmdFolded();
            }
            else
            {
                gp.UserCode_AddBullet__Boolean(play.MoveAllIn);
                gp.UserCode_CmdRised__Boolean(play.MoveAllIn);
            }
        }

        private static bool AnotherHolds(Manager m, PlayerStats me)
        {
            foreach (var q in m.Players)
                if (q != null && !q.Dead && q.HaveTurn && q.Pointer != me.Pointer) return true;
            return false;
        }

        // ---------------------------------------------------------------- somebody else's all in

        /// <summary>
        /// Answer the all-in vote: in, for the showdown with every chamber loaded, or out, a fold on
        /// the bullets already in. Within a few seconds, and never in its last two.
        /// </summary>
        private static void Vote(Manager m, TexasGamePlayManager t, BotSeats.Seat seat, Mind mind, Play play, float now)
        {
            var gp = seat.Texas;
            if (gp.Folded || gp.AllInStarter || gp.AllInChoiceYes != 0) { play.VoteAt = -1f; return; }

            float left = float.MaxValue;
            try { left = t.CountDownAllIn; } catch { }
            if (play.VoteAt < 0f)
            {
                float think = VoteMin + (float)mind.Rng.NextDouble() * (VoteMax - VoteMin);
                if (left < float.MaxValue) think = Math.Min(think, Math.Max(0.3f, left - VoteLast - 0.5f));
                play.VoteAt = now + think;
                return;
            }
            if (now < play.VoteAt && left > VoteLast) return;
            play.VoteAt = -1f;

            var view = Look(m, t, seat);
            bool joins = false;
            if (view != null)
            {
                // Against the player who went all in, who is likely to hold something.
                double win = Chance(view.A, view.B, view.Open, 1, mind.Rng, Trials) * StarterEdge;
                double foldRisk = Math.Max(0, gp.Bullets) / Chambers;
                joins = 1.0 - win < foldRisk + mind.Suspicion * 0.2;
            }

            if (TestPokerVote != null && Fair.TestsAllowed) joins = TestPokerVote == "in";

            Dev.Log("bot", $"seat {seat.Player.Slot} answers the all in: {(joins ? "IN" : "OUT")}");
            if (joins) gp.UserCode_CharInCmd();
            else gp.UserCode_CharOutCmd();
        }

        // ---------------------------------------------------------------- the swap

        /// <summary>How many cards the swap menu offers in a betting round: four, three, then two.</summary>
        private static int Offered(int round) => round == 0 ? 4 : round == 1 ? 3 : 2;

        private static bool MaySwap(Manager m, TexasGamePlay gp, int round, Play play, int hand)
        {
            if (round > 2 || play.SwappedHand == hand) return false;
            if (!gp.HaveCards || gp.Switched || gp.isSwitching) return false;
            var options = gp.SwitchCards;
            if (options == null || options.Count == 0) return false;
            float clock = 0f;
            try { clock = m.CountDown; } catch { }
            return clock >= SwapRoom;
        }

        /// <summary>A hand below its share of an even chance, and no pair in its own two cards.</summary>
        private static bool PoorHand(View view, double win, Mind mind)
        {
            if ((view.A - 1) / 4 == (view.B - 1) / 4) return false;
            double even = 1.0 / (view.Others + 1);
            return win < even * SwapBelow && mind.Rng.NextDouble() < SwapRate;
        }

        /// <summary>Which of its two cards it would send back: the lower, unless only that one pairs the table or suits it.</summary>
        private static int Weaker(View view)
        {
            return Worth(view.A, view.Open) <= Worth(view.B, view.Open) ? 0 : 1;
        }

        private static int Worth(int card, List<int> open)
        {
            int rank = (card - 1) / 4, suit = (card - 1) % 4;
            int worth = rank, suited = 0;
            foreach (int c in open)
            {
                if ((c - 1) / 4 == rank) worth += 20;
                if ((c - 1) % 4 == suit) suited++;
            }
            if (suited >= 2) worth += 6;
            return worth;
        }

        /// <summary>
        /// The card goes up, as the game's own key has it do.
        /// </summary>
        /// <remarks>
        /// The game also marks a swapping seat for everybody and tells them the card that goes back; at a table of up to four
        /// every other copy then paints that card's face on it, and puts no question marks on the seat's cards meanwhile. A bot's
        /// seat is never marked so: nothing but that drawing reads it, and a bot's cards are nobody's business.
        /// </remarks>
        private static void OpenSwap(BotSeats.Seat seat, Play play, int idx, int pick, Mind mind, float now)
        {
            play.Swapping = true;
            play.SwapIdx = idx;
            play.SwapPick = pick;
            play.OpenedAt = now;
            play.ChosenAt = 0f;
            play.LookFor = SwapLookMin + (float)mind.Rng.NextDouble() * (SwapLookMax - SwapLookMin);

            var anim = seat.Texas.animator;
            if (TexasSwap.TestBareBots && Fair.TestsAllowed)
                seat.Texas.UserCode_SetSwitch__Int32__Int32(idx, seat.Texas.CardTypes[idx]);
            anim.ResetTrigger(Goes(idx));
            anim.SetBool(HeldUp(idx), true);
            Voice(seat, "swap", () => seat.Texas.UserCode_SwitchStartSfxCmd());
            Dev.Log("bot", $"seat {seat.Player.Slot} holds a card up to swap it");
        }

        private static int HeldUp(int idx) => idx == 0 ? TexasGamePlay.SwitchStateKart1 : TexasGamePlay.SwitchStateKart2;
        private static int Goes(int idx) => idx == 0 ? TexasGamePlay.SwitchKart1 : TexasGamePlay.SwitchKart2;

        /// <summary>A swap in progress: the card held up for a while, then swapped, then the bet once that has been seen.</summary>
        private static void Swap(Manager m, TexasGamePlayManager t, BotSeats.Seat seat, Mind mind, Play play,
                                 int hand, int round, float now)
        {
            var gp = seat.Texas;
            var p = seat.Player;
            if (!p.HaveTurn || gp.Folded || gp.Rised)
            {
                CloseSwap(seat, play, "its turn ended");
                return;
            }

            float clock = 0f;
            try { clock = m.CountDown; } catch { }
            bool late = clock > 0f && clock < Late + 0.5f;

            if (play.ChosenAt == 0f)
            {
                if (now - play.OpenedAt < play.LookFor && !late) return;
                play.ChosenAt = now;
                gp.UserCode_SwitchCmd__Int32__Int32(play.SwapIdx, play.SwapPick);
                Dev.Log("bot", $"seat {p.Slot} swaps a card{(gp.Switched ? "" : " - NOT accepted")}");
                LetGo(seat, play);
                if (!late) return;
            }

            float since = now - play.ChosenAt;
            bool seen = since >= SwapSeen && seat.Texas.animator.GetCurrentAnimatorStateInfo(0).shortNameHash == CardsHeld;
            if (!seen && since < SwapEnds && !late) return;

            play.Swapping = false;
            var after = Look(m, t, seat);
            if (after == null || Told("swap")) { Rise(seat, play, hand, now, allIn: false); return; }
            double win = Chance(after.A, after.B, after.Open, after.Others, mind.Rng, Trials);
            Bet(seat, mind, play, after, win, hand, round, now, swapped: true);
        }

        /// <summary>
        /// The card held up goes. A swap the game has taken is told to every copy, and that is what ends the pose there; one it
        /// has not, or that never came to it, would leave the bot holding the card up for good, so the pose is ended here.
        /// </summary>
        private static void LetGo(BotSeats.Seat seat, Play play)
        {
            var anim = seat.Texas.animator;
            anim.SetBool(HeldUp(play.SwapIdx), false);
            if (!seat.Texas.Switched) anim.SetTrigger(Goes(play.SwapIdx));
        }

        /// <summary>
        /// The best card of those the seat's own menu shows it, or -1 when none would better its hand.
        /// Only the cards the menu shows: four in the first betting round, three in the second, two in
        /// the third.
        /// </summary>
        private static int BestOption(TexasGamePlay gp, View view, int idx, int round, Mind mind)
        {
            var options = gp.SwitchCards;
            int shown = Math.Min(Offered(round), options != null ? options.Count : 0);
            if (shown <= 0) return -1;

            int keep = idx == 0 ? view.B : view.A;
            double now = Chance(view.A, view.B, view.Open, view.Others, mind.Rng, SwapTrials);
            int best = -1;
            double bestWin = now + SwapGain;
            for (int i = 0; i < shown; i++)
            {
                int c = options[i];
                if (!IsCard(c) || c == keep || view.Open.Contains(c)) continue;
                double w = Chance(keep, c, view.Open, view.Others, mind.Rng, SwapTrials);
                if (w > bestWin) { bestWin = w; best = i; }
            }
            return best;
        }

        private static void CloseSwap(BotSeats.Seat seat, Play play, string why)
        {
            if (!play.Swapping) return;
            play.Swapping = false;
            try { if (play.ChosenAt == 0f) LetGo(seat, play); }
            catch (Exception e) { Plugin.Log.LogWarning($"[bot] seat {seat.Player.Slot}'s swap could not be closed: {e.Message}"); }
            Dev.Log("bot", $"seat {seat.Player.Slot}'s swap was cut short - {why}");
        }

        private static void Say(string key, string line)
        {
            if (_said.Add(key)) Plugin.Log.LogWarning(line);
        }

        // ---------------------------------------------------------------- the reckoning

        /// <summary>
        /// How often two cards make the best hand at the showdown against <paramref name="others"/>
        /// players still in, over <paramref name="trials"/> deals of the cards the seat has not seen:
        /// the table cards still to come and the other players' two each. A draw counts as a win,
        /// since nobody in a draw is shot.
        /// </summary>
        private static double Chance(int a, int b, List<int> open, int others, System.Random rng, int trials)
        {
            if (others <= 0) return 1.0;

            _unseen.Clear();
            for (int c = 1; c <= 52; c++)
                if (c != a && c != b && !open.Contains(c)) _unseen.Add(c);

            int toCome = 5 - open.Count;
            others = Math.Min(others, (_unseen.Count - toCome) / 2);
            if (others <= 0) return 1.0;
            int need = toCome + 2 * others;

            int wins = 0;
            for (int t = 0; t < trials; t++)
            {
                for (int i = 0; i < need; i++)
                {
                    int j = i + rng.Next(_unseen.Count - i);
                    (_unseen[i], _unseen[j]) = (_unseen[j], _unseen[i]);
                }

                int k = 0;
                for (int i = 0; i < 5; i++) _board[i] = i < open.Count ? open[i] : _unseen[k++];

                int mine = Score(a, b, _board);
                bool best = true;
                for (int o = 0; o < others; o++)
                {
                    int c1 = _unseen[k++], c2 = _unseen[k++];
                    if (Score(c1, c2, _board) > mine) { best = false; break; }
                }
                if (best) wins++;
            }
            return (double)wins / trials;
        }

        private static readonly List<int> _unseen = new(52);
        private static readonly int[] _board = new int[5];
        private static readonly int[] _count = new int[15], _suitCount = new int[4], _suitMask = new int[4];

        /// <summary>
        /// A number for the best five of two cards and the five on the table, higher for the better
        /// hand: the hand's kind first, then the values that settle a tie, four bits apiece.
        /// </summary>
        private static int Score(int c1, int c2, int[] board)
        {
            Array.Clear(_count, 0, _count.Length);
            Array.Clear(_suitCount, 0, _suitCount.Length);
            Array.Clear(_suitMask, 0, _suitMask.Length);
            int all = 0;
            Put(c1, ref all);
            Put(c2, ref all);
            for (int i = 0; i < 5; i++) Put(board[i], ref all);

            // A flush cannot be made alongside four of a kind or a full house from seven cards.
            for (int s = 0; s < 4; s++)
            {
                if (_suitCount[s] < 5) continue;
                int high = Straight(_suitMask[s]);
                return high > 0 ? (8 << 20) | (high << 16) : (5 << 20) | Top(_suitMask[s], 5, 16);
            }

            int quad = 0, trip = 0, trip2 = 0, pair = 0, pair2 = 0;
            for (int r = 14; r >= 2; r--)
            {
                switch (_count[r])
                {
                    case 4: quad = r; break;
                    case 3: if (trip == 0) trip = r; else if (trip2 == 0) trip2 = r; break;
                    case 2: if (pair == 0) pair = r; else if (pair2 == 0) pair2 = r; break;
                }
            }

            if (quad > 0) return (7 << 20) | (quad << 16) | Top(all & ~(1 << quad), 1, 12);
            if (trip > 0 && (trip2 > 0 || pair > 0)) return (6 << 20) | (trip << 16) | (Math.Max(trip2, pair) << 12);
            int straight = Straight(all);
            if (straight > 0) return (4 << 20) | (straight << 16);
            if (trip > 0) return (3 << 20) | (trip << 16) | Top(all & ~(1 << trip), 2, 12);
            if (pair2 > 0) return (2 << 20) | (pair << 16) | (pair2 << 12) | Top(all & ~(1 << pair) & ~(1 << pair2), 1, 8);
            if (pair > 0) return (1 << 20) | (pair << 16) | Top(all & ~(1 << pair), 3, 12);
            return Top(all, 5, 16);
        }

        /// <summary>A card's value, 2 to 14, and its suit, from the game's numbering.</summary>
        private static void Put(int card, ref int all)
        {
            int rank = (card - 1) / 4 + 2, suit = (card - 1) % 4;
            _count[rank]++;
            _suitCount[suit]++;
            _suitMask[suit] |= 1 << rank;
            all |= 1 << rank;
        }

        /// <summary>The highest card of a straight among these values, the ace low as well as high; 0 for none.</summary>
        private static int Straight(int mask)
        {
            if ((mask & (1 << 14)) != 0) mask |= 1 << 1;
            for (int high = 14; high >= 5; high--)
                if (((mask >> (high - 4)) & 0x1F) == 0x1F) return high;
            return 0;
        }

        /// <summary>The highest <paramref name="n"/> values in a mask, four bits apiece from bit <paramref name="at"/> down.</summary>
        private static int Top(int mask, int n, int at)
        {
            int v = 0;
            for (int r = 14; r >= 2 && n > 0; r--)
            {
                if ((mask & (1 << r)) == 0) continue;
                v |= r << at;
                at -= 4;
                n--;
            }
            return v;
        }
    }
}
