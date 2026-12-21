using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Makes the test harness actually choose somebody, with the keys a player would press.
///
/// A chaos card stops the round and hands whoever threw it a revolver and a choice. Early runs
/// let that choice time out: the harness knew how to throw cards and call liar and nothing
/// else, so the aiming phase opened, sat there, and closed itself. The logs said "chaos aim
/// resolved", which is true and says nothing - it resolved the way it resolves when nobody is
/// playing.
///
/// The next version drove it, and drove it the wrong way. It moved the aim by calling
/// <c>LeftAim</c> and <c>RightAim</c>, believing those were the methods the keys call, and
/// fired with <c>TryFire</c>. In the Chaos deck neither is true: the game's build compiled the
/// key handling straight into <c>UpdateCall</c>, nothing calls those two methods, and nothing
/// calls <c>TryFire</c> either - the shot goes off when the countdown runs out. So the harness
/// exercised a path no player can reach, reported that every seat could aim at every other at
/// eight players, and a player at seven found they could reach only three people. An
/// instrument that goes round the input path cannot see a bug in the input path.
///
/// So in the Chaos deck this now presses keys. A press is handed to <see cref="AimKeys"/>,
/// which picks it up in the seat's next <c>UpdateCall</c> at exactly the point where a real
/// key is read, and from there it goes through every line a keypress goes through - the same
/// step, the same skipping of the dead, the same message to the server. One press at a time,
/// looking at where the aim landed before pressing again, until the aim is on the person
/// chosen. Then nothing: the countdown fires the shot, as it does for a player.
///
/// Each machine presses the keys of the seat it would press them for in a real game - its own
/// player. Bots' seats are left to <see cref="BotBrain"/>. A loopback client therefore
/// walks its own aim and sends it to the host the way a player's game does, and the host sees
/// only the result. When the shot is resolved the server writes down what it is about to fire
/// at, next to what the keys chose wherever it knows, and whether the chamber was live - an
/// empty chamber kills nobody however well aimed, and that is the game, not a miss.
///
/// The target rotates by seat and by round so that a match works its way round the whole
/// table rather than shooting the same neighbour every time.
///
/// Liar's Poker is still driven through <c>LeftAim</c> / <c>RightAim</c>, because there those
/// really are what the keys call. This is a test instrument, and it does nothing at all
/// outside developer mode.
/// </summary>
internal static class AimDrive
{
    /// <summary>Long enough for the aiming phase to have finished opening.</summary>
    private const float ThinkSeconds = 1.6f;

    /// <summary>How long a press may wait to be picked up before the key path is called broken.</summary>
    private const float PressTimeoutSeconds = 1.5f;

    /// <summary>Which aiming phase each seat has already acted in (Liar's Poker and the Chaos mode).</summary>
    private static readonly Dictionary<int, int> _acted = new();
    private static readonly Dictionary<int, float> _actAt = new();

    private static int _phase;
    private static bool _wasAiming;

    /// <summary>A Chaos deck seat's walk to its target, one key press per tick.</summary>
    private sealed class Walk
    {
        internal int Phase;
        internal float Due;
        internal int Want = -1;
        internal int Presses;
        internal float PressedAt;
        internal bool Done;
    }

    private static readonly Dictionary<int, Walk> _walks = new();

    /// <summary>The seat each seat's keys settled on, for checking against the shot.</summary>
    private static readonly Dictionary<int, int> _chose = new();

    private static bool _clientSeatsReported;

    internal static void RoundStarting()
    {
        _acted.Clear();
        _actAt.Clear();
        _walks.Clear();
        _chose.Clear();
        AimKeys.ClearInjected();
    }

    internal static void Tick()
    {
        if (!Dev.Enabled) return;

        CheckKeysPatched();

        var m = Dev.Mgr;
        if (m == null || !m.GameStarted)
        {
            _wasAiming = false;
            _probed = null;
            _walks.Clear();
            _own = null;
            AimKeys.ClearInjected();
            return;
        }

        int n = AimRing.Seats(m);
        if (n < 2) return;

        // The measurement runs on every machine, not only the server.
        //
        // Which seat an aim points at is worked out separately by every peer - the shooter
        // computes it to send the shot, the server computes it again to resolve it - so the
        // question is not only "can a seat reach everybody" but "does every machine agree
        // about who it reached". That distinction has already cost this project once: the
        // turn order's neighbour table read a roster that is empty on a client, so the host
        // aimed at seat 4 while every client watched the same player aim at seat 0, and
        // nothing on the host could have shown it. Asking only the host would be making the
        // same mistake in a different place.
        Probe(m, n);

        // The host drives while the harness stands in for everybody; a loopback client drives
        // its own seat, because its own keys are the ones that seat answers to.
        bool host = Dev.IsServer && (DevAutoTest.Driving || Loopback.Mine == Loopback.Role.Host);
        bool client = !Dev.IsServer && Loopback.Mine == Loopback.Role.Client;
        if (!host && !client) return;

        var seats = host ? Roster(m) : OwnSeat();
        if (seats.Count == 0) return;

        // A new phase begins when somebody starts aiming and nobody was. Counting phases is
        // what lets the choice move round the table between chaos cards instead of every
        // player shooting the same neighbour all match.
        bool anyAiming = false;
        foreach (var (p, cc) in seats)
            if (AimRing.Choosing(cc)) { anyAiming = true; break; }

        bool ended = !anyAiming && _wasAiming;
        if (anyAiming && !_wasAiming) { _phase++; _actAt.Clear(); }
        _wasAiming = anyAiming;
        if (!anyAiming)
        {
            // Nobody is choosing any more, so a press still waiting would only be picked up
            // at the start of the next choice - by then it is nobody's press.
            if (ended) AimKeys.ClearInjected();
            return;
        }

        foreach (var (p, cc) in seats)
        {
            var deck = cc.TryCast<ChaosDeckGameplay>();
            if (deck != null)
            {
                try { DriveDeck(m, p, deck, n, host); }
                catch (Exception e) { Dev.Warn("aim", $"{Name(p, p.Slot)} could not aim: {e.Message}"); }
                continue;
            }

            // Liar's Poker and the Chaos mode, the way they were driven before: from the host,
            // for every seat at once.
            if (host) DriveByMethod(m, p, cc, n);
        }
    }

    /// <summary>Every seated player and their aiming component - the server's roster.</summary>
    private static List<(PlayerStats, CharController)> Roster(Manager m)
    {
        var found = new List<(PlayerStats, CharController)>();
        if (m.Players == null) return found;
        foreach (var p in m.Players)
        {
            // A bot's seat aims by its own brain, never from here.
            if (p == null || p.Dead || BotManager.IsBot(p)) continue;
            // Outside the loopback test harness the automatic test aims for the host's own seat
            // and nobody else's: anyone else at the table aims for themselves.
            if (!Fair.TestsAllowed && !p.isLocalPlayer) continue;
            var cc = Play(p);
            if (cc != null) found.Add((p, cc));
        }
        return found;
    }

    /// <summary>How long a client waits before looking in the scene again for a seat it did not find.</summary>
    private const float OwnLookupSeconds = 2f;

    private static ChaosDeckGameplay _own;
    private static float _ownAt = -999f;

    /// <summary>
    /// The seat this copy of the game plays, found in the scene - a client's copy of the
    /// roster is empty, so it cannot be looked up there.
    ///
    /// Kept from one tick to the next rather than searched for on every one: this is asked
    /// four times a second for the whole of a match, and the scene search is the expensive
    /// part. Searched for again once the object found has gone - between rounds the player
    /// object is replaced, and a destroyed one is still a non-null reference while being null
    /// to Unity - and, while there is none, no more than every couple of seconds.
    /// </summary>
    private static List<(PlayerStats, CharController)> OwnSeat()
    {
        var found = new List<(PlayerStats, CharController)>();
        try
        {
            if (ReferenceEquals(_own, null) || _own == null)
            {
                _own = null;
                if (Time.time - _ownAt < OwnLookupSeconds) return found;
                _ownAt = Time.time;

                var all = UnityEngine.Object.FindObjectsOfType<ChaosDeckGameplay>();
                if (all == null) return found;
                for (int i = 0; i < all.Count; i++)
                {
                    var d = all[i];
                    if (d == null || !d.isOwned) continue;
                    _own = d;
                    break;
                }
                if (_own == null) return found;
            }

            var p = _own.playerStats;
            if (p == null || p.Dead) return found;
            found.Add((p, _own));
        }
        catch { _own = null; }
        return found;
    }

    // ------------------------------------------------------------- the Chaos deck, by key

    /// <summary>
    /// One step of a seat's walk to its target: wait for the phase to open, choose somebody,
    /// press once, look where the aim landed, and press again next time round - until it is
    /// on them, or it is clear the keys cannot get it there.
    /// </summary>
    private static void DriveDeck(Manager m, PlayerStats p, ChaosDeckGameplay deck, int n, bool host)
    {
        int me = p.Slot;

        // A press the seat never got to pick up is taken back wherever the walk stops, or it
        // would be made on the first frame of the seat's next choice.
        if (!deck.TakingAim) { _walks.Remove(me); AimKeys.Cancel(deck); return; }

        // Only the seat this machine would press keys for in a real game: its own.
        if (!deck.isOwned)
        {
            if (!_clientSeatsReported)
            {
                _clientSeatsReported = true;
                Plugin.Log.LogWarning("[aim] seats played by a loopback client are aimed by that client's " +
                                      "own copy of the game, through its own keys - not from here");
            }
            return;
        }

        if (!_walks.TryGetValue(me, out var w) || w.Phase != _phase)
        {
            _walks[me] = new Walk { Phase = _phase, Due = Time.time + ThinkSeconds };
            return;
        }
        if (w.Done || Time.time < w.Due) return;

        if (deck.AimLocked)
        {
            w.Done = true;
            AimKeys.Cancel(deck);
            if (w.Want < 0)
                Plugin.Log.LogWarning($"[aim] {Name(p, me)} has a forced shot - nothing to choose");
            else
                Plugin.Log.LogError($"[aim] {Name(p, me)}'s aim locked before the keys reached seat {w.Want} " +
                                    $"(aim {deck.Aim}, {w.Presses} press(es))");
            return;
        }

        if (AimKeys.Pending(deck))
        {
            if (Time.time - w.PressedAt < PressTimeoutSeconds) return;
            w.Done = true;
            AimKeys.Cancel(deck);
            Plugin.Log.LogError($"[aim] a key press for {Name(p, me)} was never picked up - the aim keys " +
                                "are not running (is AimKeys patched?)");
            return;
        }

        if (w.Want < 0 || !AimRing.Shootable(m.GetTargetPlayer(w.Want, false), true))
        {
            w.Want = n <= Limits.VanillaPlayers ? PickShipped(deck, me) : PickTarget(m, me, n, true);
            if (w.Want < 0)
            {
                // Nobody the shot can land on. Said, so the aim left where the game opened it is
                // not mistaken for one the keys chose: this walk ended here without a word until
                // v3.3.0, and every aim the old emptied-hands rule froze looked like that.
                w.Done = true;
                int opened = deck.Aim;
                Plugin.Log.LogWarning($"[aim] {Name(p, me)} has nobody to aim at - no other seat the shot can land on; " +
                                      $"the aim stays on aim {opened} ({Seat(AskGetAim(deck, opened, false))}), " +
                                      $"no key pressed ({n} seats)");
                return;
            }
        }

        int aim = deck.Aim;
        var at = Selected(deck);

        if (at != null && at.Slot == w.Want)
        {
            w.Done = true;
            _chose[me] = w.Want;
            Plugin.Log.LogWarning(
                $"[aim] {Name(p, me)} aims at {Seat(at)} with {w.Presses} key press(es) - aim {aim} " +
                $"of a {n} seat ring; the countdown takes the shot");
            return;
        }

        // Every live seat is in the range and the step carries on round past either end, so
        // twice round the table is more than any target needs. At four or fewer the game's own
        // keys need two presses at most, from one end of their three aims to the other.
        if (w.Presses >= (n <= Limits.VanillaPlayers ? 4 : n * 2))
        {
            w.Done = true;
            Plugin.Log.LogError(
                $"[aim] {Name(p, me)} could not bring the aim round to seat {w.Want} with the keys - " +
                $"{w.Presses} presses, stuck at aim {aim} ({Seat(at)})");
            return;
        }

        int press = n <= Limits.VanillaPlayers ? ShippedDirection(deck, aim, w.Want) : Direction(me, n, at, aim, w.Want);
        if (press != 0 && AimKeys.Inject(deck, press))
        {
            w.Presses++;
            w.PressedAt = Time.time;
        }
    }

    /// <summary>
    /// Which key to press. Aim values run the opposite way round the ring from seat offsets,
    /// so a target further round than the current one is the left key - unless going the
    /// other way, round past the end, is shorter, which also gets that path exercised.
    /// </summary>
    private static int Direction(int me, int n, PlayerStats at, int aim, int want)
    {
        int atOffset = at != null ? (at.Slot - me + n) % n : AimRing.Offset(n, aim);
        int wantOffset = (want - me + n) % n;

        int plain = wantOffset > atOffset ? -1 : 1;
        int plainPresses = Math.Abs(wantOffset - atOffset);
        int roundPresses = (n - 1) - plainPresses;
        return roundPresses < plainPresses ? -plain : plain;
    }

    /// <summary>
    /// Who to shoot at a table of four or fewer: somebody alive the game's own aim can name from
    /// this seat, asked of the game aim by aim, turning with the phase so that a match works its
    /// way round the table. At the game's own table the numbers in use have gaps (two players are
    /// 0 and 2), so counting round from this seat would land on empty chairs.
    ///
    /// A player who has emptied their hand counts: the game's keys reach them and its shot lands
    /// on them. Asked the game's other way - leaving them out - the harness found nobody once
    /// everybody else had emptied their hand and left the aim on the game's opening, which at four
    /// can be a dead chair (20 Dec 2026: a live round refused while the living player sat one
    /// press away).
    /// </summary>
    private static int PickShipped(ChaosDeckGameplay deck, int me)
    {
        var named = new List<int>();
        for (int a = -1; a <= 1; a++)
        {
            var t = AskGetAim(deck, a, false);
            if (t != null && !t.Dead && t.Slot != me && !named.Contains(t.Slot)) named.Add(t.Slot);
        }
        if (named.Count == 0) return -1;
        named.Sort();
        return named[Math.Abs(_phase + me) % named.Count];
    }

    /// <summary>
    /// Which key to press at four or fewer: towards whichever of the game's own three aims names
    /// the target, asked of the game rather than worked out here. Zero when none does.
    /// </summary>
    private static int ShippedDirection(ChaosDeckGameplay deck, int aim, int want)
    {
        for (int a = -1; a <= 1; a++)
        {
            var t = AskGetAim(deck, a, false);
            if (t != null && t.Slot == want) return a > aim ? 1 : a < aim ? -1 : 0;
        }
        return 0;
    }

    /// <summary>
    /// Who to shoot this phase. Seat and phase both feed in so that no two seats pick the
    /// same person in the same phase and no seat picks the same person twice running; when
    /// that chair is empty or out, anybody else the shot can land on will do. In the Chaos deck
    /// (<paramref name="deck"/>) that includes a player who has emptied their hand, as the game's
    /// shot does (<see cref="AimRing.Shootable"/>).
    /// </summary>
    private static int PickTarget(Manager m, int me, int n, bool deck)
    {
        int offset = 1 + (Math.Abs(_phase + me) % Math.Max(1, n - 1));
        int want = (me + offset) % n;
        if (CanShoot(m, want, deck)) return want;

        for (int d = 1; d < n; d++)
        {
            int s = (me + d) % n;
            if (CanShoot(m, s, deck)) return s;
        }
        return -1;
    }

    /// <summary>Whether the player in a seat is one the mode's shot can land on.</summary>
    private static bool CanShoot(Manager m, int slot, bool deck)
    {
        try { return AimRing.Shootable(m.GetTargetPlayer(slot, !deck), deck); }
        catch { return false; }
    }

    /// <summary>
    /// A seat as the harness's lines name it, with what the shot would do there: "seat 3",
    /// "seat 3 (hand emptied)" for a player who has emptied their hand, "seat 3 (already dead)"
    /// for a chair the server will refuse to shoot, or "nobody".
    /// </summary>
    internal static string Seat(PlayerStats t)
    {
        if (t == null) return "nobody";
        try { return $"seat {t.Slot}" + (t.Dead ? " (already dead)" : t.Finished ? " (hand emptied)" : ""); }
        catch { return "nobody"; }
    }

    /// <summary>
    /// The player the server will fire a Chaos deck seat's shot at, worked out the way its
    /// <c>ServerResolveFire</c> works it out: a forced shot at the forced seat (the last bidder,
    /// never a dead one), else whoever is in the chair the aim names, else whoever is still in
    /// there. That can be a dead player: the shot goes there and <c>ServerApplyShotToTarget</c>
    /// refuses it. Null when the shot goes to nobody at all. On a client it is worked out from
    /// that copy's own view of the table, which the server keeps in step.
    /// </summary>
    internal static PlayerStats ServerShot(ChaosDeckGameplay deck, int aim)
    {
        try
        {
            int forced = deck.forcedAimTargetSlot;
            if (forced >= 0)
            {
                var m = Manager.Instance;
                var f = m != null ? m.GetTargetPlayer(forced, false) : null;
                return f != null && !f.Dead ? f : null;
            }
        }
        catch { return null; }
        return AskGetAim(deck, aim, false) ?? AskGetAim(deck, aim, true);
    }

    /// <summary>
    /// On the server, just before a Chaos deck shot is resolved: what it is about to fire at,
    /// whether the chamber is live, and - for a seat whose keys this machine pressed - whether
    /// that is who the keys chose. Called from <see cref="AimKeys"/>.
    /// </summary>
    internal static void Resolving(ChaosDeckGameplay deck, int aim)
    {
        var ps = deck.playerStats;
        if (ps == null) return;
        int me = ps.Slot;

        int n = AimRing.Seats(Dev.Mgr);
        bool live = deck.currentrevoler == deck.revolverbulllet;
        int forced = deck.forcedAimTargetSlot;

        // The order the server asks in: whoever is in the chair, then whoever is still in.
        var target = AskGetAim(deck, aim, false) ?? AskGetAim(deck, aim, true);
        string got = Seat(target);
        string chamber = live ? "live chamber" : "empty chamber - nobody dies whoever it is";

        // At four or fewer the game's own pose says who is being aimed at, and the shot has to land
        // there: who the pose looks at, from where the bodies really are (AimMap). The bug this
        // catches - the pose on one player and the shot on another - is the one a table of three
        // had. Above four the readout names the target instead (AimHud).
        bool small = n <= Limits.VanillaPlayers;
        int look = small && forced < 0 ? AimMap.LookAt(Dev.Mgr, ps, aim, AimMap.Seated()) : -1;
        string looks = small && forced < 0 ? $"; its pose looks at {(look >= 0 ? $"seat {look}" : "an empty chair")}" : "";
        if (small && forced < 0 && (target != null ? target.Slot : -1) != look)
        {
            _chose.Remove(me);
            Plugin.Log.LogError($"[aim] {Name(ps, me)} meant to shoot {(look >= 0 ? $"seat {look}" : "an empty chair")}, " +
                                $"where its pose looks, but the server fires at {got} ({chamber}, aim {aim}, {n} seats)");
            return;
        }

        if (!_chose.TryGetValue(me, out int want))
        {
            Plugin.Log.LogInfo(forced >= 0
                ? $"[aim] the server fires {Name(ps, me)}'s forced shot at seat {forced} ({chamber})"
                : $"[aim] the server fires {Name(ps, me)}'s aim {aim} at {got} ({chamber}, {n} seats){looks}");
            return;
        }
        _chose.Remove(me);

        // Worded so tools/matrix-test.ps1 counts them as it counted the shots the harness used to
        // fire itself: "aims at ... and fires" for a shot that went where it was aimed, "meant
        // to shoot" for one that did not. Reworded, both columns would read zero - which looks
        // exactly like a clean run.
        if (forced >= 0)
            Plugin.Log.LogWarning($"[aim] {Name(ps, me)}'s shot is forced at seat {forced}; the keys' choice " +
                                  $"of seat {want} does not apply ({chamber})");
        else if (target != null && target.Slot == want)
            Plugin.Log.LogWarning($"[aim] {Name(ps, me)} aims at {got} with the keys and fires - the server " +
                                  $"fires at the seat the keys chose ({chamber}, aim {aim}, {n} seats){looks}");
        else
            Plugin.Log.LogError($"[aim] {Name(ps, me)} meant to shoot seat {want} with the keys but the server " +
                                $"fires at {got} ({chamber}, aim {aim}, {n} seats)");
    }

    // -------------------------------------------------------------- is the key path there

    private static bool _patchChecked;

    /// <summary>
    /// Say, once, whether the Chaos deck's key handling is actually patched. Without it the
    /// harness's presses are never picked up and a player at five or more can reach only three
    /// people - which is the 1.1.1 bug - so it is worth one line in every developer log.
    /// </summary>
    private static void CheckKeysPatched()
    {
        if (_patchChecked) return;
        _patchChecked = true;

        try
        {
            var original = AccessTools.DeclaredMethod(typeof(ChaosDeckGameplay), nameof(ChaosDeckGameplay.UpdateCall));
            var info = original != null ? Harmony.GetPatchInfo(original) : null;

            bool ours = false;
            if (info != null)
                foreach (var patch in info.Prefixes)
                    if (patch.owner == Plugin.Guid && patch.PatchMethod.DeclaringType == typeof(AimKeys)) ours = true;

            if (ours)
                Plugin.Log.LogInfo("[aim] the Chaos deck aim keys are patched (ChaosDeckGameplay.UpdateCall)");
            else
                Plugin.Log.LogError("[aim] the Chaos deck aim keys are NOT patched - at five or more players only " +
                                    "three seats can be chosen, and every harness key press will go unanswered");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[aim] could not check the aim key patch: {e.Message}"); }
    }

    // -------------------------------------------------------------- measuring the whole ring

    /// <summary>Let the round settle before asking it anything.</summary>
    private const float ProbeAfterSeconds = 14f;

    private static Manager _probed;
    private static float _probeAt;

    /// <summary>
    /// Ask, once a match, whether every seat can point at every other seat - and whether the
    /// keys can get it there.
    ///
    /// This exists because the end-to-end test cannot be relied on to happen. Reaching the
    /// aiming phase needs a chaos card to be dealt into somebody's hand and then thrown before
    /// the round ends, and a hundred and fifty second run at five players produced exactly
    /// none - so the run reported nothing about aiming and looked no different from a run
    /// where aiming worked perfectly. A mechanic that is only tested when the deck feels like
    /// it is not tested.
    ///
    /// So this asks two questions directly rather than waiting to be given the opportunity.
    /// First, for every seat it sweeps a wider range of aim values than the game allows and
    /// writes down which players the game says each one points at - using the game's own
    /// <c>GetAim</c>, not the replacement arithmetic, so that what is measured is the answer a
    /// shot would actually resolve to rather than a restatement of the fix. Second, it starts
    /// from the opening aim and steps left and right the way the keys do, asking the game who
    /// each stop points at: the first question passing while the second fails is exactly what
    /// 1.1.1 shipped, where every aim value meant somebody and the keys could only produce
    /// three of them. For the Chaos deck it also says how many the game's own keys would have
    /// reached on their own, so the size of the gap is in the log.
    ///
    /// A seat that cannot reach somebody is the whole bug, in one line, in every run.
    /// </summary>
    private static void Probe(Manager m, int n)
    {
        if (ReferenceEquals(_probed, m)) return;

        if (_probeAt <= 0f || !ReferenceEquals(_probeFor, m))
        {
            _probeFor = m;
            _probeAt = Time.time + ProbeAfterSeconds;
            return;
        }
        if (Time.time < _probeAt) return;

        // Found in the scene rather than in Manager.Players, because Players is the server's
        // own roster and is empty on a client until something happens to refresh it - and a
        // probe that quietly measured nothing on every machine but the host would report
        // agreement it had never checked.
        var seated = new List<PlayerStats>();
        try
        {
            var all = UnityEngine.Object.FindObjectsOfType<PlayerStats>();
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null) seated.Add(all[i]);
        }
        catch { return; }

        // The seats a shot can land on, by the mode's own rule: in the Chaos deck anybody alive,
        // a player who has emptied their hand included, since its server fires at whoever is in
        // the chair; in the standalone Chaos mode only those still holding cards, as its own
        // GetAim asks (AimRing.Shootable).
        bool deck = false;
        foreach (var p in seated)
        {
            var aimer = p != null ? Play(p) : null;
            if (aimer != null && aimer.TryCast<ChaosDeckGameplay>() != null) { deck = true; break; }
        }

        var live = new List<int>();
        foreach (var p in seated)
            if (AimRing.Shootable(p, deck)) live.Add(p.Slot);

        if (live.Count < 2) return;

        bool asked = false;
        int bad = 0;
        string where = Dev.IsServer ? "host" : "this client";

        foreach (var p in seated)
        {
            if (!AimRing.Shootable(p, deck)) continue;

            var cc = Play(p);
            if (cc == null) continue;

            var reached = new List<int>();
            var seen = new HashSet<int>();

            // Deliberately wider than the range the aim is allowed to take. Sweeping only the
            // permitted range would report a pass whenever the range and the table agreed with
            // each other, including when both were four.
            for (int a = -n - 1; a <= n + 1; a++)
            {
                var t = AskGetAim(cc, a, !deck);
                if (!AimRing.Shootable(t, deck)) continue;
                if (seen.Add(t.Slot)) reached.Add(t.Slot);
            }

            asked = true;
            reached.Sort();

            var missed = new List<int>();
            foreach (int s in live)
                if (s != p.Slot && !seen.Contains(s)) missed.Add(s);

            string who = Name(p, p.Slot);

            bool seatBad = missed.Count != 0;
            if (!seatBad)
                Plugin.Log.LogWarning(
                    $"[aimring] on {where}, {who} can aim at all {live.Count - 1} of the " +
                    $"others - seats {string.Join(", ", reached)}");
            else
                Plugin.Log.LogError(
                    $"[aimring] on {where}, {who} can aim at only {reached.Count} of " +
                    $"{live.Count - 1} - never {string.Join(", ", missed)} - reaches {string.Join(", ", reached)}");

            // A seat fails if either question fails for it. Counted once per seat, because the
            // summary below says how many seats - and tools/matrix-test.ps1 reads its "seat(s)"
            // wording to fill the aim ring column, which went blank when it said "check(s)".
            if (!ProbeKeys(cc, p, who, where, live)) seatBad = true;
            if (seatBad) bad++;
        }

        if (!asked) return;

        _probed = m;
        if (bad == 0)
            Plugin.Log.LogWarning($"[aimring] on {where}, every seat at this table of {n} can point at every other");
        else
            Plugin.Log.LogError($"[aimring] on {where}, {bad} seat(s) at this table of {n} cannot reach the whole table");

        // And the whole map, once a match: each aim's shot beside where its pose looks, and where
        // everybody sits (the driver's "aimmap" asks for the same at any moment).
        AimMap.Log("once a match");
    }

    private static Manager _probeFor;

    /// <summary>
    /// The second question: from the opening aim, which players do the keys' steps reach?
    /// Only above four - at four the shipped keys are the ones in charge. False when somebody
    /// still in cannot be reached.
    /// </summary>
    private static bool ProbeKeys(CharController cc, PlayerStats p, string who, string where, List<int> live)
    {
        // The Chaos mode's keys are compiled into its UpdateCall and nothing of the mod's is
        // on them, so stepping its aim here would claim a reach no player has.
        if (cc.TryCast<ChaosGamePlay>() != null) return true;
        if (!AimRing.Who(cc, out var m, out int me, out int n)) return true;

        var seen = new HashSet<int>();
        int start = AimRing.First(m, me, n, true);
        Note(cc, start, seen);

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int a = start;
            for (int i = 0; i < n && AimRing.Step(m, me, n, a, dir, false, true, out int next); i++)
            {
                a = next;
                Note(cc, a, seen);
            }
        }

        var missed = new List<int>();
        foreach (int s in live)
            if (s != me && !seen.Contains(s)) missed.Add(s);

        // The game's own Chaos deck keys, for comparison: 0 -> 1 and -1 -> 0 one way,
        // 1 -> 0 and 0 -> -1 the other, nothing from anywhere else.
        string shipped = "";
        if (cc.TryCast<ChaosDeckGameplay>() != null)
        {
            var own = new HashSet<int>();
            Note(cc, start, own);
            if (start >= -1 && start <= 1)
                for (int a = -1; a <= 1; a++) Note(cc, a, own);
            shipped = $" (the game's own keys would reach {own.Count})";
        }

        if (missed.Count == 0)
        {
            Plugin.Log.LogWarning(
                $"[aimring] on {where}, {who} can reach all {live.Count - 1} with the keys{shipped}");
            return true;
        }

        Plugin.Log.LogError(
            $"[aimring] on {where}, {who} can reach only {seen.Count} of {live.Count - 1} with the " +
            $"keys - never {string.Join(", ", missed)}{shipped}");
        return false;
    }

    /// <summary>The Chaos deck's rule: the seat an aim names, if the shot can land there.</summary>
    private static void Note(CharController cc, int aim, HashSet<int> seen)
    {
        var t = AskGetAim(cc, aim, false);
        if (AimRing.Shootable(t, true)) seen.Add(t.Slot);
    }

    private static readonly Dictionary<string, MethodInfo> _getAim = new();

    /// <summary>
    /// What the game says an aim points at.
    ///
    /// <c>GetAim</c> is private in all three modes, so it is called by reflection. Asking the
    /// game rather than computing the answer here is the point: a probe that used the mod's
    /// own arithmetic would agree with the mod whether or not the mod was right.
    /// </summary>
    internal static PlayerStats AskGetAim(CharController cc, int aim, bool excludeFinished)
    {
        try
        {
            Type owner = null;
            Type[] args = null;

            if (cc.TryCast<ChaosDeckGameplay>() != null)
            {
                owner = typeof(ChaosDeckGameplay);
                args = new[] { typeof(int), typeof(bool) };
            }
            else if (cc.TryCast<ChaosGamePlay>() != null) owner = typeof(ChaosGamePlay);
            else return null;

            if (args == null) args = new[] { typeof(int) };

            string id = owner.Name + "/" + args.Length;
            if (!_getAim.TryGetValue(id, out var mi))
            {
                mi = AccessTools.Method(owner, "GetAim", args);
                _getAim[id] = mi;
            }
            if (mi == null) return null;

            object[] call = args.Length == 2 ? new object[] { aim, excludeFinished } : new object[] { aim };
            return mi.Invoke(cc, call) as PlayerStats;
        }
        catch { return null; }
    }

    /// <summary>The aiming component this player is using, if the mode they are in has one.</summary>
    private static CharController Play(PlayerStats p)
    {
        try
        {
            var deck = p.GetComponent<ChaosDeckGameplay>();
            if (deck != null) return deck;

            var chaos = p.GetComponent<ChaosGamePlay>();
            if (chaos != null) return chaos;
        }
        catch { }
        return null;
    }

    // ------------------------------------------------- Liar's Poker and the Chaos mode, by method

    /// <summary>
    /// Liar's Poker and the standalone Chaos mode: pick somebody, walk the aim to them through
    /// <c>LeftAim</c> / <c>RightAim</c>, and fire - from the host, for each seat once a phase.
    ///
    /// In Liar's Poker those two methods are what the A and D keys call, so this is the key
    /// path there. The Chaos mode is not reachable by players, and its keys are compiled into
    /// its <c>UpdateCall</c> like the Chaos deck's, so for it this proves less than it looks
    /// like; it is kept as it was until that mode can be played.
    /// </summary>
    private static void DriveByMethod(Manager m, PlayerStats p, CharController cc, int n)
    {
        if (!AimRing.Choosing(cc)) { _actAt.Remove(p.Slot); return; }
        if (_acted.TryGetValue(p.Slot, out int at) && at == _phase) return;

        if (!_actAt.TryGetValue(p.Slot, out float due))
        {
            _actAt[p.Slot] = Time.time + ThinkSeconds;
            return;
        }
        if (Time.time < due) return;

        _actAt.Remove(p.Slot);
        _acted[p.Slot] = _phase;

        try { Choose(m, p, cc, n); }
        catch (Exception e) { Dev.Warn("aim", $"{Name(p, p.Slot)} could not take the shot: {e.Message}"); }
    }

    /// <summary>
    /// Pick somebody, walk the aim to them a step at a time, and fire.
    ///
    /// The walk is capped at the number of seats: a step that lands nowhere new means the aim
    /// is already at the end of its range, and without the cap a target that cannot be reached
    /// would spin here forever.
    /// </summary>
    private static void Choose(Manager m, PlayerStats p, CharController cc, int n)
    {
        int me = p.Slot;

        int want = PickTarget(m, me, n, false);
        if (want < 0) return;
        var wanted = m.GetTargetPlayer(want, true);
        if (wanted == null) return;

        int landed = WalkByMethod(cc, me, want, n);

        var hit = Selected(cc);
        string meant = Name(wanted, want);
        string got = hit != null ? Name(hit, hit.Slot) : "nobody";

        if (hit != null && hit.Slot == want)
            Plugin.Log.LogWarning(
                $"[aim] {Name(p, me)} aims at {meant} - aim {landed} of a {n} seat ring - and fires");
        else if (m.GetTargetPlayer(want, true) == null)
            // The chosen player died while the aim was being walked to them. That is the game
            // working, not the ring failing - a round can kill somebody between one tick and
            // the next - and reporting it as a wrong answer put mismatches in cells whose own
            // ring probe had just said every seat could reach every other.
            Plugin.Log.LogWarning(
                $"[aim] {Name(p, me)} was aiming at {meant}, who went out before the shot - " +
                $"not fired (aim {landed}, {n} seats)");
        else
            Plugin.Log.LogError(
                $"[aim] {Name(p, me)} meant to shoot {meant} but the aim resolved to {got} " +
                $"(aim {landed}, {n} seats)");

        Fire(cc);
    }

    /// <summary>
    /// Move the aim onto a seat through <c>LeftAim</c> / <c>RightAim</c>.
    ///
    /// Which way to walk is decided by trying: the aim value that means a given seat depends
    /// on the ring size, and asking the game which direction to press rather than working it
    /// out here keeps this from being a second copy of the arithmetic under test.
    /// </summary>
    private static int WalkByMethod(CharController cc, int me, int want, int n)
    {
        int last = AimRing.CurrentAim(cc);
        bool turned = false;

        for (int i = 0; i < n * 2 + 2; i++)
        {
            var at = Selected(cc);
            if (at != null && at.Slot == want) break;

            // Aim values run the opposite way round the ring from seat offsets, so a target
            // further round than the current one is reached by aiming further left.
            int here = AimRing.CurrentAim(cc);
            int atOffset = at != null ? (at.Slot - me + n) % n : n / 2;
            int wantOffset = (want - me + n) % n;
            bool left = wantOffset > atOffset;

            Press(cc, left != turned ? "LeftAim" : "RightAim");

            int now = AimRing.CurrentAim(cc);
            if (now == here)
            {
                // The range ran out that way. Not every table numbers its aim the same way round
                // the ring, so the other way once, before giving up.
                if (turned) break;
                turned = true;
                continue;
            }
            last = now;
        }

        return last;
    }

    /// <summary>
    /// The player the aim currently resolves to, asked of the game rather than computed.
    ///
    /// Asked through the game's own <c>GetAim</c>, not through <see cref="AimRing"/>. The mod
    /// stands aside at four players and below - the shipped table is right for that size - so
    /// asking it there returns nothing, and this reported every single shot at four players as
    /// having resolved to nobody. Five wrong answers in a cell about a mode that was behaving
    /// perfectly, from an instrument measuring itself.
    /// </summary>
    private static PlayerStats Selected(CharController cc)
    {
        try
        {
            // By the mode's own rule (AimRing.Shootable): in the Chaos deck the shot lands on a
            // player who has emptied their hand, so the aim is on them when it names them.
            bool deck = cc.TryCast<ChaosDeckGameplay>() != null;
            var t = AskGetAim(cc, AimRing.CurrentAim(cc), !deck);
            return AimRing.Shootable(t, deck) ? t : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// A player as the log names them: by seat, counted the way every other diagnostic in the mod
    /// counts them.
    ///
    /// This printed seats from one while the ring probe and the seat check printed them from
    /// zero, so a single chaos card produced three lines about one player calling them seat 3,
    /// seat 4 and seat 4 again. Nothing was wrong with the game and the log said otherwise -
    /// which is worse than saying nothing. Player-facing text still counts from one, because
    /// people do; logs count from zero, because the code does.
    ///
    /// It once printed the player's name in front of the seat. Not any more: a log is what people
    /// paste into a public issue, and a name is whatever its owner typed.
    /// </summary>
    private static string Name(PlayerStats p, int slot) => $"seat {slot}";

    private static readonly Dictionary<string, MethodInfo> _keys = new();

    /// <summary>
    /// Call <c>LeftAim</c> or <c>RightAim</c> on a seat. Private in the game, so reached by
    /// reflection - and only used for the modes where that is what a key does.
    /// </summary>
    private static void Press(CharController cc, string key)
    {
        try
        {
            var type = cc.GetIl2CppType();
            string want = type != null ? type.FullName : null;

            MethodInfo mi = null;
            if (cc.TryCast<ChaosGamePlay>() != null) mi = Key(typeof(ChaosGamePlay), key);

            if (mi == null)
            {
                Dev.Warn("aim", $"no {key} on {want ?? "this mode"} - the aim cannot be moved");
                return;
            }

            mi.Invoke(cc, null);
        }
        catch (Exception e) { Dev.Warn("aim", $"{key} failed: {e.Message}"); }
    }

    private static MethodInfo Key(Type owner, string name)
    {
        string id = owner.Name + "." + name;
        if (_keys.TryGetValue(id, out var cached)) return cached;

        var mi = AccessTools.Method(owner, name, Type.EmptyTypes);
        _keys[id] = mi;
        return mi;
    }

    /// <summary>
    /// Pull the trigger, for the Chaos mode, which has a way to. Two-Card Poker has no key that
    /// fires: its shot is left to the game's own countdown.
    /// </summary>
    private static void Fire(CharController cc)
    {
        try
        {
            var chaos = cc.TryCast<ChaosGamePlay>();
            if (chaos != null) chaos.TryFire();
        }
        catch (Exception e) { Dev.Warn("aim", $"could not fire: {e.Message}"); }
    }
}
