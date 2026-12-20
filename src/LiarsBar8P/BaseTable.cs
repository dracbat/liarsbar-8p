using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The game's own table, for a table of four or fewer: its four seats where the game puts them,
/// numbered the way the game numbers them.
///
/// At four or fewer the game's own aiming is in charge (<see cref="AimRing"/> steps aside), and it
/// aims by seat number as if the game's four chairs were there: aim 1 is the next number round,
/// aim 0 the number across, aim -1 the number before, all mod four, with one of three canned poses
/// (right, ahead, left) made to look at those chairs. The seat ring used to spread a table of three
/// evenly into a triangle and a table of two straight across, so the pose and the shot came apart:
/// at three, two of the three players looked at one person and shot the other, or an empty chair.
/// A player reported exactly that - "when people aim it doesn't hit the people I'm aiming at".
///
/// Moving the chairs back is only half of it, because the game does not number its seats in list
/// order. In this build its four seats are numbered 0, 2, 3, 1 down <c>Manager.Slots</c>, and a match
/// seats players down that list, each taking the number on the seat (<c>Slot.SlotID</c>): two players
/// get 0 and 2, across the table, where the game's "ahead" points, and three get 0, 2 and 3. The mod
/// renumbers every seat to its list place as the table loads (<see cref="SeatExpansion"/>), because
/// its own ring for five or more is laid out by number. So for four or fewer this puts back both: the
/// game's four seats where the game placed them with the numbers the game gave them, and the seats
/// the mod added into the gaps between them, where they were first made. Everything the game does
/// by seat number - the aim and its poses, the finger, the winner's camera, the dice panel - then
/// points where it always has.
///
/// Recorded once a match as the table loads, before the mod moves anything. Put in place as the
/// table loads when the lobby already holds four or fewer, on the host just before the match seats
/// anybody (<see cref="BeforeSeating"/>), so that nobody has to be moved, and by the seat ring on
/// every machine (<see cref="SeatRing"/>). Above four it is the mod's table, exactly as before; a
/// machine that guessed small too early is put back to the mod's own first.
/// </summary>
internal static class BaseTable
{
    /// <summary>A seat as recorded: which one, where, facing which way, and its number.</summary>
    private sealed class Seat
    {
        public Transform T;
        public Vector3 Pos;
        public Quaternion Rot;
        public int Id;
    }

    /// <summary>The match the record belongs to: a new match is a new Manager and a new scene.</summary>
    private static int _match;

    /// <summary>The game's own seats, in list order, as the table loaded.</summary>
    private static readonly List<Seat> _game = new();

    /// <summary>The seats the mod added, where they were first made: in the gaps between the game's.</summary>
    private static readonly List<Seat> _gaps = new();

    /// <summary>Every seat as the mod first laid the table out, numbered by list place.</summary>
    private static readonly List<Seat> _mod = new();

    /// <summary>Whether each of the game's own name plates was showing as the table loaded.</summary>
    private static readonly List<bool> _plates = new();

    /// <summary>Whether this machine has the game's own table in place for this match.</summary>
    private static bool _isGame;

    private static string _said;

    // ------------------------------------------------------------------ the record

    /// <summary>
    /// Write down the game's own four seats. From <see cref="SeatExpansion"/>, before it adds,
    /// moves or renumbers anything.
    /// </summary>
    internal static void Note(Manager m)
    {
        _game.Clear();
        _gaps.Clear();
        _mod.Clear();
        _plates.Clear();
        _isGame = false;
        _said = null;
        _match = 0;

        try
        {
            if (m == null || m.Slots == null) return;
            _match = m.GetInstanceID();

            int have = Math.Min(Limits.VanillaPlayers, m.Slots.Count);
            for (int i = 0; i < have; i++)
            {
                var t = m.Slots[i];
                if (t == null) { _game.Clear(); break; }
                var slot = t.GetComponent<Slot>();
                _game.Add(new Seat { T = t, Pos = t.position, Rot = t.rotation, Id = slot != null ? slot.SlotID : i });
            }

            var texts = m.NameTexts;
            for (int i = 0; texts != null && i < Math.Min(Limits.VanillaPlayers, texts.Count); i++)
            {
                var plate = texts[i];
                _plates.Add(plate != null && plate.gameObject != null && plate.gameObject.activeSelf);
            }

            if (_game.Count == Limits.VanillaPlayers)
                Plugin.Log.LogInfo($"[seats] the game's own table, as it loaded: {Describe()}");
            else
                Plugin.Log.LogWarning($"[seats] the game's own table has {_game.Count} seat(s), not " +
                                      $"{Limits.VanillaPlayers} - tables of four or fewer keep the mod's ring");
        }
        catch (Exception e)
        {
            _game.Clear();
            Plugin.Log.LogWarning($"[seats] could not record the game's own table: {e.Message}");
        }
    }

    /// <summary>An added seat, where it was made: in a gap between the game's own.</summary>
    internal static void NoteGap(Transform seat, Vector3 pos, float yaw, int number)
    {
        if (seat == null) return;
        _gaps.Add(new Seat { T = seat, Pos = pos, Rot = Quaternion.Euler(0f, yaw, 0f), Id = number });
    }

    /// <summary>Every seat as the mod has just laid the table out, once the expansion is done.</summary>
    internal static void NoteMod(Manager m)
    {
        _mod.Clear();
        try
        {
            if (m == null || m.Slots == null || m.GetInstanceID() != _match) return;
            for (int i = 0; i < m.Slots.Count; i++)
            {
                var t = m.Slots[i];
                if (t == null) continue;
                var slot = t.GetComponent<Slot>();
                _mod.Add(new Seat { T = t, Pos = t.position, Rot = t.rotation, Id = slot != null ? slot.SlotID : i });
            }
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[seats] could not record the mod's table: {e.Message}"); }
    }

    /// <summary>The game's own table was recorded for this match, all four seats of it.</summary>
    internal static bool Have(Manager m)
    {
        try { return m != null && _match != 0 && m.GetInstanceID() == _match && _game.Count == Limits.VanillaPlayers; }
        catch { return false; }
    }

    /// <summary>A table this size is the game's own: two to four.</summary>
    internal static bool Small(int players) => players >= 2 && players <= Limits.VanillaPlayers;

    /// <summary>This machine has the game's own table in place for this match.</summary>
    internal static bool IsGame(Manager m) => _isGame && Have(m);

    /// <summary>The game's own numbers, down the seat list: 0, 2, 3, 1 in this build.</summary>
    internal static List<int> GameNumbers()
    {
        var found = new List<int>();
        foreach (var s in _game) found.Add(s.Id);
        return found;
    }

    /// <summary>Where the game's own chair for a seat number is, and which way it faces.</summary>
    internal static bool GameChair(int number, out Vector3 pos, out Quaternion rot)
    {
        foreach (var s in _game)
            if (s.Id == number) { pos = s.Pos; rot = s.Rot; return true; }
        pos = default;
        rot = Quaternion.identity;
        return false;
    }

    /// <summary>Whether the game showed its own name plate number <paramref name="i"/> as the table loaded.</summary>
    internal static bool PlateOn(int i) => i >= 0 && i < _plates.Count && _plates[i];

    // ------------------------------------------------------------------ putting it in place

    /// <summary>
    /// Put the game's own table in place: its four seats where the game placed them, numbered as
    /// it numbered them, and the added seats in the gaps. Idempotent, cheap when nothing has moved.
    /// False when there is no record of it, and the caller keeps the mod's ring.
    /// </summary>
    internal static bool ApplyGame(Manager m, string why)
    {
        if (!Have(m)) return false;

        int moved = 0, renumbered = 0;
        try
        {
            foreach (var s in _game) Put(s, ref moved, ref renumbered);
            foreach (var s in _gaps) Put(s, ref moved, ref renumbered);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[seatring] could not put the game's own table back: {e.Message}");
            return false;
        }

        _isGame = true;
        Say("game", $"[seatring] the game's own table ({why}): its four seats where the game puts them and " +
                    $"numbered as it numbers them ({moved} moved, {renumbered} renumbered); its own aim, " +
                    "made for those chairs, points at whoever sits in them");
        return true;
    }

    /// <summary>
    /// The mod's table back, where this machine had put the game's own in place and the table has
    /// turned out bigger: every seat numbered by its list place again and back where the mod first
    /// laid it out, exactly as a table above four has always started. Does nothing otherwise.
    /// </summary>
    internal static void ApplyMod(Manager m, string why)
    {
        if (!_isGame || !Have(m)) return;

        int moved = 0, renumbered = 0;
        try
        {
            foreach (var s in _mod) Put(s, ref moved, ref renumbered);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[seatring] could not put the mod's table back: {e.Message}");
            return;
        }

        _isGame = false;
        Say("mod", $"[seatring] the mod's table again ({why}): {moved} seat(s) moved, {renumbered} renumbered by list place");
    }

    private static void Put(Seat s, ref int moved, ref int renumbered)
    {
        var t = s.T;
        if (t == null) return;

        if ((t.position - s.Pos).sqrMagnitude > 0.0001f || Quaternion.Angle(t.rotation, s.Rot) > 0.5f)
        {
            t.SetPositionAndRotation(s.Pos, s.Rot);
            moved++;
        }

        var slot = t.GetComponent<Slot>();
        if (slot != null && slot.SlotID != s.Id)
        {
            slot.SlotID = s.Id;
            renumbered++;
        }
    }

    /// <summary>A line when the table changes over, not on every idempotent pass.</summary>
    private static void Say(string state, string line)
    {
        if (_said == state) return;
        _said = state;
        Plugin.Log.LogInfo(line);
    }

    // ------------------------------------------------------------------ asking about it

    /// <summary>
    /// The seat that carries a number. By the number on the seat, never as the n-th seat in the
    /// list: at the game's own table the two differ. Falls back to the list place when no seat
    /// carries it.
    /// </summary>
    internal static Transform SeatOf(Manager m, int number)
    {
        try
        {
            var slots = m != null ? m.Slots : null;
            if (slots == null || number < 0) return null;

            for (int i = 0; i < slots.Count; i++)
            {
                var t = slots[i];
                if (t == null) continue;
                var slot = t.GetComponent<Slot>();
                if (slot != null && slot.SlotID == number) return t;
            }
            return number < slots.Count ? slots[number] : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// The game's own table for the log: each seat's name, number and bearing round the table, in
    /// list order. Names are the scene's seat markers, never a player's.
    /// </summary>
    internal static string Describe()
    {
        if (_game.Count < 3) return "not recorded";
        var pts = new Vector2[_game.Count];
        for (int i = 0; i < _game.Count; i++) pts[i] = new Vector2(_game[i].Pos.x, _game[i].Pos.z);
        Geometry.FitCircle(pts, out Vector2 c, out float r);

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < _game.Count; i++)
        {
            var s = _game[i];
            float deg = Mathf.Atan2(s.Pos.z - c.y, s.Pos.x - c.x) * Mathf.Rad2Deg;
            if (i > 0) sb.Append(", ");
            sb.Append($"'{(s.T != null ? s.T.name : "?")}' numbered {s.Id} at {deg:F1}deg");
        }
        sb.Append($" (r={r:F2}); a match seats players down this list");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ before anybody sits down

    /// <summary>
    /// The table for the number about to be seated, just before the match seats them.
    ///
    /// The match puts each player's body where their seat is at that moment, and the copy every
    /// client spawns comes from there too, so a table laid out now needs nobody moved, on any
    /// machine. The count is the lobby roster the match is about to walk. Host only: the match is
    /// started by the server. Its own piece, so if it fails the seat ring still puts the game's
    /// chairs back a moment later, with the mod's numbers - two players then sit side by side -
    /// and the aim still points at whoever sits where it looks.
    /// </summary>
    [HarmonyPatch]
    internal static class BeforeSeating
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Manager), nameof(Manager.StartGame))]
        private static void Prefix(Manager __instance)
        {
            try
            {
                if (__instance == null || Table.Arena || !NetworkServer.active) return;

                int players = TableFill.ExpectedPlayers(__instance);
                if (Small(players)) ApplyGame(__instance, $"{players} about to be seated");
                else if (players > Limits.VanillaPlayers) ApplyMod(__instance, $"{players} about to be seated");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[seatring] could not ready the table before seating: {e.Message}"); }
        }
    }

    /// <summary>
    /// As the table loads, before the match has a count to share: a lobby already known to hold four
    /// or fewer gets the game's own table at once, on every machine. The seat ring checks it again
    /// against the shared count, and puts the mod's back if this guessed small.
    /// </summary>
    internal static void Early(Manager m)
    {
        try
        {
            if (!Have(m)) return;
            var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
            int lobby = nm != null && nm.GamePlayers != null ? nm.GamePlayers.Count : 0;
            if (Small(lobby)) ApplyGame(m, $"the lobby holds {lobby}");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[seatring] could not size the table as it loaded: {e.Message}"); }
    }
}
