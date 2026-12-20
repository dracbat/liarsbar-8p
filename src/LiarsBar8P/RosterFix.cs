using System;
using HarmonyLib;

namespace LiarsBar8P;

/// <summary>
/// Brings the roster, the seat indices and the seat list into agreement before a round is
/// set up. Three faults, all stemming from the same mismatch.
///
/// 1. StartPlayerCount lags. Manager.StartGame throws, so the count stays at four while
///    five players are seated. Anything looping over it deals to four people and leaves
///    the fifth with nothing.
///
/// 2. Seat indices can exceed the roster. Seats are expanded to the configured maximum so
///    that a fifth player has somewhere to sit when they spawn, which means a player can
///    hold a seat index beyond the number of players present. Anything indexing the
///    player list by seat then runs off the end.
///
/// 3. The seat list stays at the maximum. This is the important one: the seats must exist
///    when players spawn, but leaving eight seats for five players means turn logic
///    walking the seat list lands on empty seats. The indicator points at an empty chair
///    while a real player acts - the reported "arrow points at nobody" - and dealing that
///    walks seats misses people.
///
/// So the list is trimmed back to exactly the players present once everyone has spawned.
/// The seats we added are only deactivated, never destroyed, so a later round with more
/// players can grow again.
/// </summary>
internal static class RosterFix
{
    private const string AddedSuffix = "_8P";
    private static int _lastLogged = -1;

    /// <summary>
    /// Seats and nameplates removed from the live lists, newest last. Trimming alone would
    /// be a one way door: if someone joins and the table grows again there would be no
    /// seat for them, so what was taken out is kept and restored on demand.
    /// </summary>
    private static readonly System.Collections.Generic.List<UnityEngine.Transform> _parkedSeats = new();
    private static readonly System.Collections.Generic.List<TMPro.Examples.WarpTextExample> _parkedPlates = new();

    /// <summary>
    /// The same start-of-round housekeeping, for the Chaos deck's round.
    ///
    /// Everything that resets between rounds hung off <c>DeckGamePlayManager.ResetRound</c>,
    /// which the Chaos deck never calls - it has a manager and a round of its own. So in that
    /// variant nothing was ever reset: who threw last carried over from the previous round,
    /// so a seat could be called a liar for a claim made before the cards were re-dealt, and
    /// the count of what was in play went stale after the first deal.
    ///
    /// Only the parts that are about the round rather than about the deck. Growing the deck's
    /// own per-player lists belongs to the manager that owns them, and the Chaos deck's are
    /// not the same lists.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(ChaosDeckGamePlayManager), nameof(ChaosDeckGamePlayManager.ResetRound))]
    private static void ChaosRoundStarting()
    {
        try
        {
            var m = Manager.Instance;
            if (m == null || m.Players == null) return;

            TurnKickstart.RoundStarting();
            BotBehaviour.RoundStarting();
            ModePlay.RoundStarting();
            AimDrive.RoundStarting();
            DealFallback.RoundStarting();
            DevShots.Take("chaos_round_start");
            TableFill.EnsureEveryoneSeated(m);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[roster] chaos round start: {e.Message}"); }
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]   // must run before the deck and seat logic read these
    [HarmonyPatch(typeof(DeckGamePlayManager), nameof(DeckGamePlayManager.ResetRound))]
    private static void Fix(bool first)
    {
        try
        {
            var m = Manager.Instance;
            if (m == null || m.Players == null) return;

            TurnKickstart.RoundStarting();
            BotBehaviour.RoundStarting();
            ModePlay.RoundStarting();
            AimDrive.RoundStarting();
            DealFallback.RoundStarting();
            DevShots.Take("round_start");
            TurnPointer.ReportLeftovers(m);
            TableFill.EnsureEveryoneSeated(m);

            // Sized from who is actually at the table, never from who is in the lobby.
            // Sizing from the lobby was tried: it makes the deck and the card objects
            // disagree - a forty card deck dealt out of twenty-five card objects - because
            // the two are grown from different counts. Whoever did make it to the table
            // gets a round that is internally consistent, which is the difference between
            // a short table and a broken one.
            int count = m.Players.Count;
            if (count < 2) return;

            DeckSizePatch.ApplyFor(count);
            TurnOrderFix.Install();
            DealArrayPatch.Install();
            RestoreSeats(m, count);
            CorrectPlayerCount(m, count);
            CompactSeatIndices(m, count);
            TrimSeatList(m, count);
            TrimNameplates(m, count);

            if (count != _lastLogged)
            {
                _lastLogged = count;
                Plugin.Log.LogInfo(
                    $"[roster] {count} players | StartPlayerCount={m.StartPlayerCount} " +
                    $"Slots={m.Slots?.Count} NameTexts={m.NameTexts?.Count}");
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"[roster] fix failed: {e.Message}");
        }
    }

    /// <summary>Put previously trimmed seats and nameplates back when the table grows.</summary>
    private static void RestoreSeats(Manager m, int count)
    {
        try
        {
            int restored = 0;
            while (m.Slots != null && m.Slots.Count < count && _parkedSeats.Count > 0)
            {
                var t = _parkedSeats[_parkedSeats.Count - 1];
                _parkedSeats.RemoveAt(_parkedSeats.Count - 1);
                if (t == null) continue;
                t.gameObject.SetActive(true);
                m.Slots.Add(t);
                restored++;
            }

            while (m.NameTexts != null && m.NameTexts.Count < count && _parkedPlates.Count > 0)
            {
                var p = _parkedPlates[_parkedPlates.Count - 1];
                _parkedPlates.RemoveAt(_parkedPlates.Count - 1);
                if (p == null) continue;
                p.gameObject.SetActive(true);
                m.NameTexts.Add(p);
            }

            if (restored > 0)
                Plugin.Log.LogInfo($"[roster] restored {restored} seat(s); the table grew to {count} players");
        }
        catch (Exception e) { Plugin.Log.LogError($"[roster] restore failed: {e.Message}"); }
    }

    /// <summary>
    /// Correct the player count - through the SyncVar property, so the correction actually
    /// leaves this machine.
    ///
    /// <c>StartPlayerCount</c> is the SyncVar's backing store. Writing it changed the number
    /// on the host and told nobody, exactly as CompactSeatIndices below warns about, and
    /// clients kept the stale four that Manager.StartGame managed to sync before it threw.
    /// That number is what a client sizes its seat ring from, so a wrong one there does not
    /// stay a cosmetic detail: it re-spaces the table for four and parks the seats real
    /// players are sitting in four metres under the floor.
    /// </summary>
    private static void CorrectPlayerCount(Manager m, int count)
    {
        if (m.StartPlayerCount == count) return;
        Plugin.Log.LogWarning(
            $"[roster] StartPlayerCount {m.StartPlayerCount} -> {count} " +
            "(it lags because Manager.StartGame throws; dealing loops over it)");
        m.NetworkStartPlayerCount = count;
        Plugin.Log.LogInfo($"[roster] StartPlayerCount now reads {m.StartPlayerCount} and is synced");
    }

    /// <summary>
    /// Renumber seats to 0..n-1, keeping the players' order around the table.
    ///
    /// Not at a table of four or fewer whose numbers are all the game's own (0 to 3). There every
    /// player sits in one of the game's four chairs under the number the game gave it
    /// (<see cref="BaseTable"/>) - two players are 0 and 2 from the start - and a gap left by
    /// somebody leaving is the game's own too: its turn order and its aim step over an empty chair
    /// as they always have. Renumbering would point the game's aim, which goes by number, at
    /// chairs other than the ones the players sit in. A table that started above four and shrank
    /// still holds a number past three, and is compacted as before.
    /// </summary>
    private static void CompactSeatIndices(Manager m, int count)
    {
        var order = new System.Collections.Generic.List<PlayerStats>();
        for (int i = 0; i < count; i++)
            if (m.Players[i] != null) order.Add(m.Players[i]);

        int highest = -1;
        foreach (var p in order) if (p.Slot > highest) highest = p.Slot;
        if (count <= Limits.VanillaPlayers && highest < Limits.VanillaPlayers) return;

        order.Sort((a, b) => a.Slot.CompareTo(b.Slot));

        var before = new System.Text.StringBuilder();
        bool changed = false;

        for (int i = 0; i < order.Count; i++)
        {
            before.Append($" {order[i].Slot}");

            // NetworkSlot, not Slot. The plain field is the SyncVar's backing store: writing
            // it changes the number on the host and tells nobody. Every other peer would
            // carry on believing the old seat numbers, so the seat a player is drawn at, the
            // seat that gets dealt to and the seat the turn goes to would disagree between
            // machines. Only the Network property marks it dirty and sends it.
            if (order[i].Slot != i) { order[i].NetworkSlot = i; changed = true; }
        }

        if (changed)
            Plugin.Log.LogWarning($"[roster] seat indices{before} -> 0..{order.Count - 1}");
    }

    /// <summary>
    /// Trim the seat list to the players present, so nothing walking it can land on an
    /// empty seat. Only seats this mod added are removed, and they are deactivated rather
    /// than destroyed so a bigger round can grow again.
    /// </summary>
    private static void TrimSeatList(Manager m, int count)
    {
        var slots = m.Slots;
        if (slots == null || count < Limits.VanillaPlayers || slots.Count <= count) return;

        int removed = 0;
        while (slots.Count > count)
        {
            int last = slots.Count - 1;
            var t = slots[last];

            // never remove a seat the game shipped with
            if (t != null && !t.gameObject.name.EndsWith(AddedSuffix)) break;

            slots.RemoveAt(last);
            if (t != null) { t.gameObject.SetActive(false); _parkedSeats.Add(t); }
            removed++;
        }

        if (removed > 0)
            Plugin.Log.LogWarning(
                $"[roster] trimmed {removed} unused seat(s); Slots now {slots.Count} for {count} players " +
                "(spare seats make turn order land on empty chairs)");
    }

    private static void TrimNameplates(Manager m, int count)
    {
        var texts = m.NameTexts;
        if (texts == null || count < Limits.VanillaPlayers || texts.Count <= count) return;

        int removed = 0;
        while (texts.Count > count)
        {
            int last = texts.Count - 1;
            var t = texts[last];
            if (t != null && !t.gameObject.name.EndsWith(AddedSuffix)) break;

            texts.RemoveAt(last);
            if (t != null) { t.gameObject.SetActive(false); _parkedPlates.Add(t); }
            removed++;
        }

        if (removed > 0)
            Plugin.Log.LogInfo($"[roster] hid {removed} unused nameplate(s); NameTexts now {texts.Count}");
    }
}
