using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Fair play for the liar and spot-on calls of Liar's Deck, the Chaos deck and Liar's Dice.
///
/// At a table this copy hosts, a call from a player's copy is played only when the calling seat
/// is in play and holds the turn, as the rules say. A call just after the turn moved on, or from a
/// seat that is out or on its way out, is refused quietly: the call is dropped and the round goes
/// on, and nobody is removed for it. The game's own calls (bots, the host's own seat, the
/// game's own automatic call) are never checked, and an accepted call runs the game's own handler.
///
/// A call leaves the caller's copy as two commands, one straight after the other: the announcement
/// everybody hears ("LIAR!" or "SPOT ON!"), then the call. Only the Devil's Deal of Liar's Deck
/// comes alone. The announcement's own handler ends the caller's turn on the host, at the two card
/// tables a moment later, so the call that follows can arrive from a seat that no longer holds it.
/// The host notes a seat that announces a call on its turn (<see cref="Announced"/>), and that seat's
/// call a moment later counts as made on that turn.
///
/// An announcement is judged like the call it belongs to, and refused with it: the round goes on as
/// if neither had come. At Liar's Slots it is judged by the call's whole rule
/// (<see cref="FairSpin.CallRefused"/>).
///
/// An announced call is the last thing a seat does on its turn: a throw (<see cref="FairThrows"/>)
/// or a second call behind it is refused, and nobody is removed for it, since an honest copy can send
/// either. The call is settled once, on the cards it was about.
///
/// The Devil's Deal is the last thing as well. It has no announcement, so it counts from the moment
/// the game has taken it.
/// </summary>
[FairPatch("liar and spot-on calls only from a seat in play, on its turn")]
[HarmonyPatch]
internal static class FairCalls
{
    /// <summary>The mark a call leaves on a seat for the rest of its turn.</summary>
    private const string Called = "call made";

    /// <summary>
    /// Whether this seat has made a call on the turn it holds, which is then as good as over. Never
    /// before a turn of it was counted: if a game update broke the count, one call would mark the seat
    /// for the rest of the match.
    /// </summary>
    internal static bool HasCalled(PlayerStats p) => FairTurnCount.Of(p) > 0 && FairTurnCount.Already(p, Called);

    internal static FairThrows.Verdict Judge(bool dead, bool longDead, bool turn, bool again, out string why)
    {
        if (longDead) { why = "a call from a seat out of the game since before this deal"; return FairThrows.Verdict.Refuse; }
        if (dead) { why = "a call from a seat that is out"; return FairThrows.Verdict.Refuse; }
        if (again) { why = "a second call in one turn"; return FairThrows.Verdict.Refuse; }
        if (!turn) { why = "a call out of turn"; return FairThrows.Verdict.Refuse; }
        why = "a call on the caller's turn";
        return FairThrows.Verdict.Accept;
    }

    private static bool Check(NetworkBehaviour obj, NetworkConnectionToClient sender, string what, Announced.Kind kind,
                              bool announcement = false, Func<PlayerStats, string> alsoRefused = null)
    {
        try
        {
            if (!Fair.Hosting || !Fair.IsRemote(sender) || obj == null) return true;
            var owner = obj.connectionToClient;
            if (owner == null || owner.connectionId != sender.connectionId) return true;
            var p = obj.GetComponent<PlayerStats>();
            if (p == null) return true;

            bool dead = p.Dead || HostRevolver.Falling(obj);
            bool announced = !announcement && Announced.Take(p, kind);
            var v = Judge(dead, FairHands.LongDead(p), p.HaveTurn || announced, !announced && HasCalled(p), out string why);
            if (v == FairThrows.Verdict.Accept && alsoRefused?.Invoke(p) is string no) { v = FairThrows.Verdict.Refuse; why = no; }
            if (announcement) what += " announced";
            switch (v)
            {
                case FairThrows.Verdict.Caught:
                    Fair.Caught(sender, $"{what} (seat {p.Slot}): {why}");
                    return false;
                case FairThrows.Verdict.Refuse:
                    Fair.Refused($"connection {sender.connectionId} {what} (seat {p.Slot}): {why}");
                    return false;
                default:
                    if (announcement)
                    {
                        Announced.Note(p, kind);
                        FairTurnCount.Acted(p, Called);
                    }
                    return true;
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"{Fair.Tag} {what} not checked: {e.Message}");
            return true;
        }
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DeckGameplay), nameof(DeckGameplay.InvokeUserCode_CmdCallLiar))]
    private static bool DeckLiar(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Deck liar call", Announced.Kind.Liar);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DeckGameplay), nameof(DeckGameplay.InvokeUserCode_CmdCallSpotOn))]
    private static bool DeckSpotOn(NetworkBehaviour obj, NetworkConnectionToClient senderConnection, out bool __state)
    {
        // In a try of its own: a flag that a game update renames fails the call that names it, and the
        // game would then never get the deal. "Under way already" leaves no mark.
        try { __state = DealUnderWay; }
        catch { __state = true; }
        return Check(obj, senderConnection, "Liar's Deck spot-on call", Announced.Kind.SpotOn);
    }

    /// <summary>
    /// The game has taken a seat's Devil's Deal. Only now, not as it arrives: with fewer than four cards
    /// on the table the game just shows a warning, and the seat plays on.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(DeckGameplay), nameof(DeckGameplay.InvokeUserCode_CmdCallSpotOn))]
    private static void DealTaken(NetworkBehaviour obj, NetworkConnectionToClient senderConnection, bool __state)
    {
        try
        {
            if (__state || !Fair.Hosting || !Fair.IsRemote(senderConnection) || obj == null || !DealUnderWay) return;
            FairTurnCount.Acted(obj.GetComponent<PlayerStats>(), Called);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"{Fair.Tag} Devil's Deal not noted: {e.Message}"); }
    }

    private static bool DealUnderWay
    {
        get
        {
            var deck = Manager.Instance != null ? Manager.Instance.DeckGamePlayManager : null;
            return deck != null && deck.spotOnResolveActive;
        }
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(ChaosDeckGameplay), nameof(ChaosDeckGameplay.InvokeUserCode_CmdCallLiar))]
    private static bool ChaosLiar(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Chaos deck liar call", Announced.Kind.Liar);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.InvokeUserCode_CallLier))]
    private static bool DiceLiar(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Dice liar call", Announced.Kind.Liar);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.InvokeUserCode_CallSpotOn))]
    private static bool DiceSpotOn(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Dice spot-on call", Announced.Kind.SpotOn);

    // ------------------------------------------------------------------ the announcements

    // The handlers below have the game's announcement compiled into them, so they are what is
    // patched. A prefix runs before the game ends the caller's turn.

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DeckGameplay), nameof(DeckGameplay.InvokeUserCode_CmdPlayLiarCommand))]
    private static bool DeckLiarAnnounced(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Deck liar call", Announced.Kind.Liar, announcement: true);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(ChaosDeckGameplay), nameof(ChaosDeckGameplay.InvokeUserCode_CmdPlayLiarCommand))]
    private static bool ChaosLiarAnnounced(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Chaos deck liar call", Announced.Kind.Liar, announcement: true);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.InvokeUserCode_PlayLiarCMD))]
    private static bool DiceLiarAnnounced(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Dice liar call", Announced.Kind.Liar, announcement: true);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(DiceGamePlay), nameof(DiceGamePlay.InvokeUserCode_PlaySpotOnCMD))]
    private static bool DiceSpotOnAnnounced(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Dice spot-on call", Announced.Kind.SpotOn, announcement: true);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(SpinGamePlay), nameof(SpinGamePlay.InvokeUserCode_PlayLiarCMD))]
    private static bool SpinLiarAnnounced(NetworkBehaviour obj, NetworkConnectionToClient senderConnection) =>
        Check(obj, senderConnection, "Liar's Spin liar call", Announced.Kind.Liar, announcement: true, alsoRefused: FairSpin.CallRefused);

    /// <summary>
    /// The seats that announced a call on their turn, on the host: which turn they held
    /// (<see cref="FairTurnCount"/>) and when. The call that follows counts as made on that turn when
    /// it is the same kind of call, from the same seat, on the same turn, within
    /// <see cref="Window"/> seconds, and only once. The announcement and the call leave the caller's
    /// copy together; the window only allows for a slow connection.
    /// </summary>
    internal static class Announced
    {
        internal enum Kind { Liar, SpotOn }

        internal const float Window = 5f;

        private static readonly Dictionary<uint, (int Turn, float At, Kind What)> _seen = new();
        private static int _match = -1;

        /// <summary>The test driver's "old": every announcement forgotten, as before 3.0.2.</summary>
        internal static bool OffForTest { get; set; }

        /// <summary>A remote player's announcement on its turn, before the game's handler ends that turn.</summary>
        internal static void Note(PlayerStats p, Kind what)
        {
            Fresh();
            _seen[p.netId] = (FairTurnCount.Of(p), Time.unscaledTime, what);
        }

        /// <summary>Whether this seat announced this call on the turn it held, a moment ago. Used once.</summary>
        internal static bool Take(PlayerStats p, Kind what)
        {
            if (p == null) return false;
            Fresh();
            if (!_seen.TryGetValue(p.netId, out var seen)) return false;
            _seen.Remove(p.netId);
            if (OffForTest) return false;
            return seen.What == what && seen.Turn == FairTurnCount.Of(p) && Time.unscaledTime - seen.At <= Window;
        }

        private static void Fresh()
        {
            if (_match == Fair.Match) return;
            _match = Fair.Match;
            _seen.Clear();
        }
    }

    // ------------------------------------------------------------------ developer test

    private static void Register()
    {
        Fair.OnDrive("callorder", CallOrder.Arm);
        Fair.OnTick("call order test", CallOrder.Tick);
    }

    /// <summary>
    /// The test driver's "fair callorder &lt;deck|chaos|dice|spoton|spin|deal&gt; [old|late|twice|double|claim|again|kill|nokill|early] [connection]",
    /// inside the loopback harness only. At the next moment a remote player's seat may call, the host
    /// runs that seat's two commands through the game's own handlers, as that player's connection and
    /// in the order its copy sends them: the announcement, then the call. It reports whether the call
    /// was played. With "old" the announcement is forgotten, as before 3.0.2: the call is then refused
    /// and nobody holds the turn, so the test gives the seat its turn back and the table plays on.
    /// With "late" the two come while another seat holds the turn, as from a connection that hung:
    /// both must be refused, and the round goes on. With "twice", at the card tables, a second call and
    /// a throw come right behind the first: the one call is played, the rest refused, and the cards it
    /// is about stay the ones on the table. With "double", at Liar's Slots, the seat spins twice and
    /// calls: the call is played.
    ///
    /// More of Liar's Slots. "claim": a claim comes right behind the call, and nobody is given the turn
    /// while the call is settled. "again": a claim that comes twice in one burst, after which one seat
    /// has the turn. "kill": the seat spins twice and executes, which is played. "nokill": an execution
    /// the host refuses, after which the seat still has its turn.
    ///
    /// "deal" is the Devil's Deal of Liar's Deck with a throw and a liar call right behind it: the deal
    /// is taken, the rest refused, and the cards it is about stay the last four. With "early" there are
    /// fewer than four cards: the game takes no deal, and the seat plays on.
    /// </summary>
    private static class CallOrder
    {
        private static string _what;   // deck, chaos, dice, spoton, spin or deal; null when not armed
        private static bool _old, _late, _twice, _double;
        private static string _more = "";   // claim, again, kill, nokill or early
        private static string _conn = "";
        private static float _until;

        // The second half of a test, a few seconds on.
        private static float _thenAt;
        private static string _thenTest;
        private static Action _then;

        internal static void Arm(string rest)
        {
            var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string what = parts.Length > 0 ? parts[0] : "";
            if (what is not ("deck" or "chaos" or "dice" or "spoton" or "spin" or "deal"))
            {
                Plugin.Log.LogWarning($"{Fair.Tag} test: fair callorder <deck|chaos|dice|spoton|spin|deal> [old|late|twice|double|claim|again|kill|nokill|early] [connection]");
                return;
            }
            _old = _late = _twice = _double = false;
            _more = _conn = "";
            if (_then != null) Fair.Result(_thenTest, false, "another test was armed before its second look");
            _then = null;
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i] == "old") _old = true;
                else if (parts[i] == "late") _late = true;
                else if (parts[i] == "twice") _twice = what is "deck" or "chaos";
                else if (parts[i] == "double") _double = what == "spin";
                else if (parts[i] is "claim" or "again" or "kill" or "nokill" && what == "spin" || parts[i] == "early" && what == "deal") _more = parts[i];
                else _conn = parts[i];
            }
            _what = what;
            _until = Time.unscaledTime + 360f;
            Plugin.Log.LogInfo($"{Fair.Tag} test: {Name()} armed, waiting for a remote seat that {(_late ? "is not on its turn" : "may call")}");
        }

        private static string Name() => $"callorder {_what}{(_old ? " old" : _late ? " late" : _twice ? " twice" : _double ? " double" : _more != "" ? " " + _more : "")}";

        private static void After(string test, float seconds, Action then) { _thenTest = test; _thenAt = Time.unscaledTime + seconds; _then = then; }

        /// <summary>Who holds the turn, for a test's answer; "nobody" when it is no seat's.</summary>
        private static string Turn()
        {
            string who = "";
            var m = Manager.Instance;
            if (m != null && m.Players != null)
                foreach (var p in m.Players)
                    if (p != null && p.HaveTurn) who += (who == "" ? "seat " : " and seat ") + p.Slot;
            return who == "" ? "nobody" : who;
        }

        internal static void Tick()
        {
            if (_then != null && Time.unscaledTime >= _thenAt)
            {
                var then = _then;
                _then = null;
                try { then(); }
                catch (Exception e) { Fair.Result(_thenTest, false, $"its second look failed: {e.Message}"); }
            }

            if (_what == null) return;
            if (!Fair.TestsAllowed) { _what = null; return; }
            if (Time.unscaledTime > _until)
            {
                Fair.Result(Name(), false, "no moment to call came within 6 minutes");
                _what = null;
                return;
            }
            if (!Fair.Hosting) return;

            var conn = Fair.TestConnection(_conn);
            var m = Manager.Instance;
            if (conn == null || m == null || m.Players == null) return;
            PlayerStats seat = null;
            foreach (var p in m.Players)
                if (p != null && p.connectionToClient != null && p.connectionToClient.connectionId == conn.connectionId) { seat = p; break; }
            if (seat == null || seat.Dead || seat.HaveTurn == _late) return;

            try
            {
                if (_late) Late(m, conn, seat);
                else if (_what is "deck" or "chaos") Cards(m, conn, seat);
                else if (_what == "deal") Deal(m, conn, seat);
                else if (_what == "spin") Spin(conn, seat);
                else Dice(conn, seat, _what == "spoton");
            }
            catch (Exception e)
            {
                Fair.Result(Name(), false, $"the test failed: {e.Message}");
                _what = null;
            }
        }

        /// <summary>The announcement and the call of the armed kind, as that seat's copy sends them, or null at another table.</summary>
        private static Action<NetworkReader> Commands(NetworkConnectionToClient conn, PlayerStats seat)
        {
            switch (_what)
            {
                case "deck":
                    var deck = seat.GetComponent<DeckGameplay>();
                    if (deck == null) return null;
                    return r =>
                    {
                        DeckGameplay.InvokeUserCode_CmdPlayLiarCommand(deck, r, conn);
                        DeckGameplay.InvokeUserCode_CmdCallLiar(deck, r, conn);
                    };
                case "chaos":
                    var chaos = seat.GetComponent<ChaosDeckGameplay>();
                    if (chaos == null) return null;
                    return r =>
                    {
                        ChaosDeckGameplay.InvokeUserCode_CmdPlayLiarCommand(chaos, r, conn);
                        ChaosDeckGameplay.InvokeUserCode_CmdCallLiar(chaos, r, conn);
                    };
                case "spin":
                    var spin = seat.GetComponent<SpinGamePlay>();
                    if (spin == null) return null;
                    return r =>
                    {
                        SpinGamePlay.InvokeUserCode_PlayLiarCMD(spin, r, conn);
                        SpinGamePlay.InvokeUserCode_CallLiar(spin, r, conn);
                    };
                default:
                    var dice = seat.GetComponent<DiceGamePlay>();
                    if (dice == null) return null;
                    if (_what == "spoton")
                        return r =>
                        {
                            DiceGamePlay.InvokeUserCode_PlaySpotOnCMD(dice, r, conn);
                            DiceGamePlay.InvokeUserCode_CallSpotOn(dice, r, conn);
                        };
                    return r =>
                    {
                        DiceGamePlay.InvokeUserCode_PlayLiarCMD(dice, r, conn);
                        DiceGamePlay.InvokeUserCode_CallLier(dice, r, conn);
                    };
            }
        }

        private static void Late(Manager m, NetworkConnectionToClient conn, PlayerStats seat)
        {
            PlayerStats holder = null;
            foreach (var p in m.Players)
                if (p != null && !p.Dead && p.HaveTurn) { holder = p; break; }
            if (holder == null || BotTurnGuard.Settling(m, TableHand.Playing())) return;
            var commands = Commands(conn, seat);
            if (commands == null) return;

            string test = Name();
            _what = null;
            int refusedBefore = Fair.RefusedCount;
            Run(conn, commands);
            int refused = Fair.RefusedCount - refusedBefore;
            bool waits = BotTurnGuard.Settling(m, TableHand.Playing());
            Fair.Result(test, refused == 2 && !waits && holder.HaveTurn && !seat.HaveTurn,
                $"seat {seat.Slot}'s announcement, then its call, while seat {holder.Slot} holds the turn: {refused} refused (wanted 2), " +
                $"{(waits ? "the table WAITS for the call" : "nothing waits for the call")}, seat {holder.Slot} {(holder.HaveTurn ? "still" : "NO LONGER")} holds the turn");
        }

        private static void Cards(Manager m, NetworkConnectionToClient conn, PlayerStats seat)
        {
            bool deck = _what == "deck";
            GameObject LastBettor() => deck ? (m.DeckGamePlayManager != null ? m.DeckGamePlayManager.LastBetPlayer : null)
                                            : (m.ChaosDeckGame != null ? m.ChaosDeckGame.LastBetPlayer : null);
            var last = LastBettor();
            if (last == null || last.GetInstanceID() == seat.gameObject.GetInstanceID()) return;
            if (BotTurnGuard.Settling(m, TableHand.Playing())) return;
            var commands = Commands(conn, seat);
            if (commands == null) return;

            string test = Name();
            _what = null;
            int refusedBefore = Fair.RefusedCount, cards = TableHand.CardsOnTable();
            Run(conn, commands);
            if (!_twice) { Report(test, seat, TableHand.LiarCallInFlight(), Fair.RefusedCount - refusedBefore); return; }

            bool played = TableHand.LiarCallInFlight() && Fair.RefusedCount == refusedBefore, turn = seat.HaveTurn;
            Run(conn, commands);
            bool thrown = FairThrows.ThrowForTest(conn, seat);
            int refused = Fair.RefusedCount - refusedBefore;
            var after = LastBettor();
            bool same = after != null && after.GetInstanceID() == last.GetInstanceID() && TableHand.CardsOnTable() == cards;
            Fair.Result(test, played && turn && refused == 3 && !thrown && same,
                $"seat {seat.Slot}'s call {(played ? "was played" : "was NOT played")} and it {(turn ? "still held" : "NO LONGER held")} the turn; the second call and " +
                $"a throw right behind it: {refused} refused (wanted 3), the throw {(thrown ? "WAS PLAYED" : "was not played")}, " +
                $"the cards the call is about are {(same ? "the same" : "NO LONGER THE SAME")}");
        }

        private static void Deal(Manager m, NetworkConnectionToClient conn, PlayerStats seat)
        {
            var d = m.DeckGamePlayManager;
            var gp = seat.GetComponent<DeckGameplay>();
            if (d == null || gp == null || d.LastRoundSpotOn == null || BotTurnGuard.Settling(m, TableHand.Playing())) return;
            bool early = _more == "early";
            int cards = d.LastRoundSpotOn.Count, refusedBefore = Fair.RefusedCount;
            if (early ? cards >= 4 : cards < 4) return;

            string test = Name();
            _what = null;
            Run(conn, r => DeckGameplay.InvokeUserCode_CmdCallSpotOn(gp, r, conn));
            bool taken = d.spotOnResolveActive, turn = seat.HaveTurn;
            if (early)
            {
                Fair.Result(test, !taken && turn && !HasCalled(seat) && Fair.RefusedCount == refusedBefore,
                    $"seat {seat.Slot}'s deal with {cards} card(s) on the table: {(taken ? "it WAS TAKEN" : "the game did not take it")}, " +
                    $"{(HasCalled(seat) ? "the seat IS MARKED" : "the seat may go on")}, {Fair.RefusedCount - refusedBefore} refused");
                return;
            }

            bool played = taken && Fair.RefusedCount == refusedBefore;
            bool thrown = FairThrows.ThrowForTest(conn, seat);
            Run(conn, r =>
            {
                DeckGameplay.InvokeUserCode_CmdPlayLiarCommand(gp, r, conn);
                DeckGameplay.InvokeUserCode_CmdCallLiar(gp, r, conn);
            });
            int refused = Fair.RefusedCount - refusedBefore;
            bool same = d.LastRoundSpotOn.Count == cards, settling = d.spotOnResolveActive;
            Fair.Result(test, played && turn && refused == 3 && !thrown && same && settling,
                $"seat {seat.Slot}'s deal {(played ? "was taken" : "was NOT taken")} and it {(turn ? "still held" : "NO LONGER held")} the turn; a throw and a liar call " +
                $"right behind it: {refused} refused (wanted 3), the throw {(thrown ? "WAS PLAYED" : "was not played")}, " +
                $"the deal is {(settling ? "still" : "NO LONGER")} being settled, the cards it is about are {(same ? "the same" : "NO LONGER THE SAME")}");
        }

        private static void Dice(NetworkConnectionToClient conn, PlayerStats seat, bool spotOn)
        {
            var d = Manager.Instance.DiceGame;
            var gp = seat.GetComponent<DiceGamePlay>();
            if (d == null || gp == null) return;
            if (!d.BetPlaced || d.CalledLiar || d.CalledSpotOn || d.DrinkPhaseActive) return;
            if (d.LastBidPlayer == null || d.LastBidPlayer.netId == seat.netId) return;
            if (spotOn && !d.CanSpotOn) return;

            string test = Name();
            var commands = Commands(conn, seat);
            _what = null;
            int refusedBefore = Fair.RefusedCount;
            Run(conn, commands);
            Report(test, seat, spotOn ? d.CalledSpotOn : d.CalledLiar, Fair.RefusedCount - refusedBefore);
        }

        private static void Spin(NetworkConnectionToClient conn, PlayerStats seat)
        {
            var s = Manager.Instance.SpinGame;
            var gp = seat.GetComponent<SpinGamePlay>();
            if (s == null || gp == null) return;
            if (!s.CanGiveBid || s.isCallingLiar || s.CalledLiar) return;
            bool execution = _more is "kill" or "nokill", ownClaim = _more == "claim";
            var last = s.LastBetPlayer;
            if (!execution && _more != "again")   // a call needs somebody else's claim before it
            {
                if (!s.isBetGivenBefore || s.LastShowsCount <= 0 || s.LastShowsCount >= 5) return;
                if (last == null || last.GetInstanceID() == gp.gameObject.GetInstanceID()) return;
            }
            if ((_double || _more == "kill") && gp.DoubleSpinUsed) return;

            string test = Name();
            var commands = Commands(conn, seat);
            bool spinFirst = _double || _more == "kill", allowed = _more != "nokill";
            _what = null;
            int refusedBefore = Fair.RefusedCount;
            if (spinFirst)
            {
                Run(conn, r => SpinGamePlay.InvokeUserCode_Cmd_RequestDoubleSpin(gp, r, conn));
                if (s.CanGiveBid || !seat.HaveTurn)
                {
                    Fair.Result(test, false, $"the double spin did not run as wanted: may move {s.CanGiveBid}, its turn {seat.HaveTurn}");
                    return;
                }
            }
            if (execution) { Execution(test, conn, seat, gp, s, allowed, refusedBefore); return; }
            if (_more == "again") { ClaimTwice(test, conn, seat, gp, refusedBefore); return; }
            Run(conn, commands);
            if (!ownClaim) { Report(test, seat, s.isCallingLiar || s.CalledLiar, Fair.RefusedCount - refusedBefore); return; }

            bool called = (s.isCallingLiar || s.CalledLiar) && Fair.RefusedCount == refusedBefore;
            ClaimAndHandOn(conn, gp);
            int refused = Fair.RefusedCount - refusedBefore;
            After(test, 4f, () =>
            {
                string turn = Turn();
                var claimed = s.LastBetPlayer;
                bool same = claimed != null && claimed.GetInstanceID() == last.GetInstanceID(), settling = s.isCallingLiar || s.CalledLiar;
                Fair.Result(test, called && refused == 2 && same && settling && turn == "nobody",
                    $"seat {seat.Slot}'s call {(called ? "was played" : "was NOT played")}; the claim and the hand-on right behind it: {refused} refused (wanted 2); " +
                    $"4 s on the call is {(settling ? "being settled" : "NO LONGER settled")}, the turn is {turn}'s (wanted nobody), the claim it is about is {(same ? "the same" : "ANOTHER ONE")}");
            });
        }

        /// <summary>A claim of one, and what every copy sends right behind a claim.</summary>
        private static void ClaimAndHandOn(NetworkConnectionToClient conn, SpinGamePlay gp) => Run(conn, r =>
        {
            SpinGamePlay.InvokeUserCode_RiseCmd__Int32(gp, r, conn);
            SpinGamePlay.InvokeUserCode_ResetTurn(gp, r, conn);
            SpinGamePlay.InvokeUserCode_CmdGiveTurnSpin(gp, r, conn);
        }, number: 1);

        private static void ClaimTwice(string test, NetworkConnectionToClient conn, PlayerStats seat, SpinGamePlay gp, int refusedBefore)
        {
            ClaimAndHandOn(conn, gp);
            ClaimAndHandOn(conn, gp);
            int refused = Fair.RefusedCount - refusedBefore;
            After(test, 3f, () =>
            {
                string turn = Turn();
                Fair.Result(test, refused == 2 && turn != "nobody" && !turn.Contains(" and ") && !seat.HaveTurn,
                    $"seat {seat.Slot}'s claim and hand-on, both twice in one burst: {refused} refused (wanted 2); 3 s on the turn is {turn}'s (wanted one other seat)");
            });
        }

        /// <summary>An execution and the message its copy sends behind it, from a seat that is given the points for it.</summary>
        private static void Execution(string test, NetworkConnectionToClient conn, PlayerStats seat, SpinGamePlay gp, LiarsSpinGameplayManager s, bool allowed, int refusedBefore)
        {
            var points = seat.spinPoint;
            if (points < 5) seat.NetworkspinPoint = 5;
            FairSpinHandOn.RefuseNextForTest = !allowed;
            try
            {
                Run(conn, r =>
                {
                    SpinGamePlay.InvokeUserCode_KillCmd(gp, r, conn);
                    SpinGamePlay.InvokeUserCode_CmdGiveTurnSpinAfterKill(gp, r, conn);
                });
            }
            finally { FairSpinHandOn.RefuseNextForTest = false; }
            int refused = Fair.RefusedCount - refusedBefore;
            bool played = s.LastShowsCount == 5 && s.LastBetPlayer != null && s.LastBetPlayer.GetInstanceID() == gp.gameObject.GetInstanceID();
            if (allowed)
            {
                Fair.Result(test, played && refused == 0, $"seat {seat.Slot}'s double spin, then its execution, as its own connection: the execution was {(played ? "played" : "NOT played")}, {refused} refused");
                return;
            }
            After(test, 1.5f, () =>
            {
                if (!played) seat.NetworkspinPoint = points;
                Fair.Result(test, !played && refused == 2 && seat.HaveTurn,
                    $"seat {seat.Slot}'s execution, refused by the host, and the message behind it: {refused} refused (wanted 2), the execution was {(played ? "PLAYED" : "not played")}; " +
                    $"1.5 s on the turn is {Turn()}'s (wanted seat {seat.Slot})");
            });
        }

        /// <summary>The commands, as the player's own connection. Only a claim carries something to read: its number.</summary>
        private static void Run(NetworkConnectionToClient conn, Action<NetworkReader> body, int? number = null)
        {
            bool wasOff = Announced.OffForTest;
            Announced.OffForTest = _old;
            var writer = NetworkWriterPool.Get();
            if (number is int n) NetworkWriterExtensions.WriteInt(writer, n);
            var reader = NetworkReaderPool.Get(writer.ToArray());
            try { Fair.AsSentBy(conn, () => body(reader)); }
            finally
            {
                NetworkReaderPool.Return(reader);
                NetworkWriterPool.Return(writer);
                Announced.OffForTest = wasOff;
            }
        }

        private static void Report(string test, PlayerStats seat, bool played, int refused)
        {
            if (!_old)
            {
                Fair.Result(test, played && refused == 0,
                    $"seat {seat.Slot}'s announcement, then its call, as its own connection: " +
                    $"{(played ? "the call was played" : "the call was NOT played")}, {refused} refused");
                return;
            }

            bool asBefore = !played && refused > 0 && !seat.HaveTurn;
            if (!played)
            {
                try { seat.NetworkHaveTurn = true; }
                catch (Exception e) { Plugin.Log.LogWarning($"{Fair.Tag} test: the turn could not be given back: {e.Message}"); }
            }
            Fair.Result(test, asBefore,
                $"announcement forgotten, as before 3.0.2: {(played ? "the call was played" : "the call was refused")}, " +
                $"{refused} refused{(played ? "" : $"; seat {seat.Slot}'s turn given back so the table plays on")}");
        }
    }
}
