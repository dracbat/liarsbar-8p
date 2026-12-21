using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Developer only: where every seat sits, and for every seat and every aim the keys can reach, who
/// the shot would go to next to who the pose looks at. The test driver's <c>aimmap</c>, and once
/// a match by itself in a developer copy (<see cref="AimDrive"/>); the check to run again on the
/// day of a game update.
///
/// It exists because of a bug no earlier test could see. At a table of three the game's own aim
/// was choosing by seat number while the seat ring had moved the players: the pose looked at one
/// person and the shot went to another. Every check the mod had asked "does each aim name
/// somebody" - and each did - never "is that somebody where the pose looks".
///
/// <b>Who the shot goes to</b> is asked of the game, in the order its server asks when it fires:
/// whoever is in the chair, then whoever is still in (<c>GetAim</c>). At four or fewer that is the
/// game's own answer; above four, the mod's (<see cref="AimRing"/>).
///
/// <b>Who the pose looks at</b> is worked out from the game's own chairs. The game has three poses
/// - right, ahead, left - made for its four chairs: from the chair of number s, aim a looks at the
/// chair the game's own aim names, number s + 2 - a (mod four). That gives each pose a direction,
/// in degrees to the right of facing the middle of the table, and the pose looks at whichever body
/// actually sits that way from the shooter's body. At four or fewer the two must be the same seat
/// for every aim - or both an empty chair, which the game allows. Above four a pose can only say
/// which side the target is on, and the readout names it (<see cref="AimHud"/>), so there the check
/// is that the target is on the side the pose looks.
///
/// <b>Where everyone sits</b> is checked against the game's own table at four or fewer: each body on
/// the game's chair for its number, and the numbers in use the ones the game seats a table that
/// size on (<see cref="BaseTable"/>). In a bare copy, which has none of the mod, the seats are the
/// game's own and are read as they are - so a bare pair of copies gives the base game's answer to
/// compare with.
///
/// <c>aimmap watch</c> also measures what each copy's own screen shows: whenever this copy's own
/// seat holds an aim long enough for the view to settle (see <see cref="Tick"/>), the camera's
/// direction is turned into the seat it is looking at and set beside the seat the shot would go
/// to, and a picture of the screen is taken (the kit's mmshots folder). Above four, where the pose
/// cannot say who, it is the readout under the gun that is set beside the shot instead (it must
/// name the seat the shot lands on, or nobody when it lands on nobody). <c>aimmap off</c> stops it.
///
/// Logs name seats by number only (seat 0 is the first), never a player.
/// </summary>
internal static class AimMap
{
    private const string Tag = "[aimmap]";

    /// <summary>How far from the game's chair a body may sit and still be on it.</summary>
    private const float OnChair = 0.25f;

    // ------------------------------------------------------------------ the table

    /// <summary>
    /// The middle of the table and its radius: from the game's own chairs when they were recorded,
    /// else from the first four seats as they are. Every seat stays on that circle either way.
    /// </summary>
    private static bool Centre(Manager m, out Vector2 c, out float r)
    {
        c = default;
        r = 0f;
        try
        {
            var pts = new List<Vector2>();
            for (int number = 0; number < Limits.VanillaPlayers; number++)
                if (BaseTable.Have(m) && BaseTable.GameChair(number, out var pos, out _))
                    pts.Add(new Vector2(pos.x, pos.z));

            if (pts.Count < 3 && m != null && m.Slots != null)
            {
                pts.Clear();
                for (int i = 0; i < Math.Min(Limits.VanillaPlayers, m.Slots.Count); i++)
                    if (m.Slots[i] != null) pts.Add(new Vector2(m.Slots[i].position.x, m.Slots[i].position.z));
            }
            if (pts.Count < 3) return false;

            Geometry.FitCircle(pts.ToArray(), out c, out r);
            return !float.IsNaN(r) && r > 0.1f && r < 10f;
        }
        catch { return false; }
    }

    /// <summary>
    /// The game's own chair for a seat number: as recorded when the table loaded, or - in a bare
    /// copy, or when nothing was recorded - the seat that carries the number now.
    /// </summary>
    private static bool ChairOf(Manager m, int number, out Vector3 pos)
    {
        if (BaseTable.Have(m) && BaseTable.GameChair(number, out pos, out _)) return true;
        var seat = BaseTable.SeatOf(m, number);
        pos = seat != null ? seat.position : default;
        return seat != null;
    }

    /// <summary>Degrees to the right of facing the middle of the table, from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static float Bearing(Vector2 c, Vector3 from, Vector3 to)
    {
        var ahead = new Vector3(c.x - from.x, 0f, c.y - from.z);
        var there = new Vector3(to.x - from.x, 0f, to.z - from.z);
        if (ahead.sqrMagnitude < 1e-6f || there.sqrMagnitude < 1e-6f) return 0f;
        return Vector3.SignedAngle(ahead, there, Vector3.up);
    }

    /// <summary>Where a seat number is round the table, in degrees, as the seat ring counts them.</summary>
    private static float Round(Vector2 c, Vector3 at) =>
        Mathf.Atan2(at.z - c.y, at.x - c.x) * Mathf.Rad2Deg;

    // ------------------------------------------------------------------ the poses

    /// <summary>The pose an aim plays: the aim itself at four or fewer, one of the three above.</summary>
    internal static int PoseOf(int n, int aim) => n <= Limits.VanillaPlayers ? aim : AimRing.Pose(n, aim);

    private static string PoseName(int pose) => pose > 0 ? "right" : pose < 0 ? "left" : "ahead";

    /// <summary>
    /// Which way a pose looks, in degrees to the right of facing the middle: towards the game's own
    /// chair the game's aim names for it, seen from the shooter's own game chair (or seat 0's, for a
    /// number past three - the three poses are the same from every chair of the square).
    /// </summary>
    internal static bool PoseLook(Manager m, int shooter, int pose, out float yaw)
    {
        yaw = 0f;
        if (!Centre(m, out var c, out _)) return false;

        int from = shooter >= 0 && shooter < Limits.VanillaPlayers ? shooter : 0;
        int to = (((from + 2 - pose) % Limits.VanillaPlayers) + Limits.VanillaPlayers) % Limits.VanillaPlayers;
        if (!ChairOf(m, from, out var a) || !ChairOf(m, to, out var b)) return false;

        yaw = Bearing(c, a, b);
        return true;
    }

    /// <summary>
    /// The seat whose body is where a direction points from the shooter's body, or -1 for an empty
    /// chair or a gap: the nearest body within <paramref name="tolerance"/> degrees of it.
    /// </summary>
    private static int Nearest(Vector2 c, PlayerStats shooter, float yaw, List<PlayerStats> seated, float tolerance, out float off)
    {
        off = 999f;
        var from = Body(shooter);
        if (from == null) return -1;

        int best = -1;
        foreach (var p in seated)
        {
            if (p == null || p.Pointer == shooter.Pointer) continue;
            var at = Body(p);
            if (at == null) continue;
            float d = Mathf.Abs(Mathf.DeltaAngle(Bearing(c, from.position, at.position), yaw));
            if (d < off) { off = d; best = p.Slot; }
        }
        return off <= tolerance ? best : -1;
    }

    /// <summary>Who a seat's pose for an aim looks at, from where the bodies really are; -1 for nobody.</summary>
    internal static int LookAt(Manager m, PlayerStats shooter, int aim, List<PlayerStats> seated)
    {
        try
        {
            int n = AimRing.Seats(m);
            if (shooter == null || !Centre(m, out var c, out _)) return -1;
            if (!PoseLook(m, shooter.Slot, PoseOf(n, aim), out float yaw)) return -1;
            return Nearest(c, shooter, yaw, seated, Tolerance(n), out _);
        }
        catch { return -1; }
    }

    /// <summary>
    /// How far off a body may be and still be the one looked at: at four or fewer a third of the
    /// 45 degrees between neighbouring chairs as the shooter sees them, above four half of what the
    /// ring leaves between two neighbours from across the table.
    /// </summary>
    private static float Tolerance(int n) => n <= Limits.VanillaPlayers ? 15f : 90f / Math.Max(n, 1);

    private static Transform Body(PlayerStats p)
    {
        try { return p != null && p.transform != null ? p.transform.root : null; }
        catch { return null; }
    }

    // ------------------------------------------------------------------ the map

    /// <summary>Every player at the table, as this machine sees them, by seat number.</summary>
    internal static List<PlayerStats> Seated()
    {
        var found = new List<PlayerStats>();
        try
        {
            var all = UnityEngine.Object.FindObjectsOfType<PlayerStats>();
            for (int i = 0; all != null && i < all.Count; i++)
                if (all[i] != null) found.Add(all[i]);
        }
        catch { }
        found.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        return found;
    }

    private static string Who(int seat) => seat >= 0 ? $"seat {seat}" : "nobody";

    /// <summary>
    /// The whole map, on this machine: the layout line, one line per seat that can aim, and a
    /// verdict ending PASS or FAIL. <paramref name="why"/> says what asked for it.
    /// </summary>
    internal static void Log(string why)
    {
        try { Write(why); }
        catch (Exception e) { Plugin.Log.LogWarning($"{Tag} could not map the table: {e.Message}"); }
    }

    private static void Write(string why)
    {
        var m = Manager.Instance;
        string where = NetworkServer.active ? "host" : "this client";
        if (m == null || !m.GameStarted) { Plugin.Log.LogInfo($"{Tag} on {where}: no match to map ({why})"); return; }

        int n = AimRing.Seats(m);
        var seated = Seated();
        bool small = n <= Limits.VanillaPlayers;
        if (n < 2 || seated.Count == 0) { Plugin.Log.LogInfo($"{Tag} on {where}: no table yet ({why})"); return; }
        if (!Centre(m, out var c, out float r)) { Plugin.Log.LogWarning($"{Tag} on {where}: the table could not be measured ({why})"); return; }

        bool layoutOk = Layout(m, where, n, small, seated, c, r, why);

        int checkedAims = 0, wrong = 0, seats = 0;
        var cannot = new List<string>();
        foreach (var p in seated)
        {
            var cc = Aimer(p);
            if (cc == null) continue;
            seats++;
            Seat(m, where, n, small, p, cc, seated, c, ref checkedAims, ref wrong, cannot);
        }

        string aims = seats == 0
            ? "no seat here aims in this mode"
            : $"{checkedAims} aim(s) from {seats} seat(s): {checkedAims - wrong} ok, {wrong} WRONG; " +
              (cannot.Count == 0 ? "every seat can aim at every other" : $"cannot reach: {string.Join(", ", cannot)}");
        bool pass = layoutOk && wrong == 0 && cannot.Count == 0;

        Plugin.Log.LogInfo($"{Tag} on {where}, a table of {n} " +
                           (small ? "(the game's own table and aim)" : "(the mod's ring and aim)") +
                           $": {aims}; layout {(layoutOk ? "right" : "WRONG")} -> {(pass ? "PASS" : "FAIL")}");
    }

    /// <summary>
    /// Where everybody sits. At four or fewer: each body on the game's own chair for its number,
    /// and the numbers in use the ones the game seats a table of that size on. Above four: each
    /// body on its ring seat, and the gaps between neighbours.
    /// </summary>
    private static bool Layout(Manager m, string where, int n, bool small, List<PlayerStats> seated,
                               Vector2 c, float r, string why)
    {
        var sb = new System.Text.StringBuilder();
        bool ok = true;
        var numbers = new List<int>();
        var bearings = new List<float>();

        foreach (var p in seated)
        {
            var body = Body(p);
            if (body == null) continue;
            numbers.Add(p.Slot);
            float deg = Round(c, body.position);
            bearings.Add(Mathf.Repeat(deg, 360f));

            Vector3 want;
            bool have;
            if (small) have = ChairOf(m, p.Slot, out want);
            else
            {
                var seat = m.Slots != null && p.Slot >= 0 && p.Slot < m.Slots.Count ? m.Slots[p.Slot] : null;
                have = seat != null;
                want = have ? seat.position : default;
            }

            float off = have ? Vector3.Distance(new Vector3(body.position.x, 0f, body.position.z), new Vector3(want.x, 0f, want.z)) : -1f;
            if (!have || off > OnChair) ok = false;
            sb.Append($"{(sb.Length > 0 ? ", " : "")}seat {p.Slot} at {deg:F1}deg {(have ? $"{off:F2}m off its {(small ? "game chair" : "ring seat")}" : "with no seat")}");
        }

        string rule = "";
        if (small)
        {
            // The game seats players down its seat list, each on the number the seat carries.
            var game = BaseTable.Have(m) ? BaseTable.GameNumbers() : ListNumbers(m);
            if (game.Count >= n)
            {
                var gameSet = game.GetRange(0, n);
                gameSet.Sort();
                var inUse = new List<int>(numbers);
                inUse.Sort();
                bool same = string.Join(",", gameSet) == string.Join(",", inUse);
                bool shrunk = !same && inUse.TrueForAll(gameSet.Contains);
                if (!same && !shrunk) ok = false;
                rule = $"; numbers in use {string.Join(" ", inUse)}, the game seats {n} on {string.Join(" ", gameSet)}" +
                       (same ? "" : shrunk ? " (somebody has left)" : " (DIFFERENT)");
            }
            else rule = "; the game's own numbering could not be read";

            // A modded copy writes the game's own table down as it loads; without that record the
            // seats read here are whatever the mod left, and agreeing with them proves nothing.
            if (!BaseTable.Have(m) && !Plugin.Bare)
            {
                ok = false;
                rule += "; the game's own table was NOT recorded on this copy";
            }
        }
        else
        {
            bearings.Sort();
            float lo = 360f, hi = 0f;
            for (int i = 0; i < bearings.Count; i++)
            {
                float gap = bearings.Count == 1 ? 360f : Mathf.Repeat(bearings[(i + 1) % bearings.Count] - bearings[i], 360f);
                lo = Math.Min(lo, gap);
                hi = Math.Max(hi, gap);
            }
            rule = $"; gaps {lo:F1}..{hi:F1}deg, the ring's {360f / n:F1}";
        }

        Plugin.Log.LogInfo($"{Tag} on {where}, a table of {n} ({why}) " +
                           (small ? "at the game's own table" : "at the mod's ring") +
                           $", r={r:F2}: {sb}{rule} -> {(ok ? (small ? "SAME AS THE GAME" : "ON THE RING") : "WRONG")}");
        return ok;
    }

    /// <summary>The numbers the seats carry now, down the seat list: the game's own in a bare copy.</summary>
    private static List<int> ListNumbers(Manager m)
    {
        var found = new List<int>();
        try
        {
            for (int i = 0; m.Slots != null && i < Math.Min(Limits.VanillaPlayers, m.Slots.Count); i++)
            {
                var slot = m.Slots[i] != null ? m.Slots[i].GetComponent<Slot>() : null;
                found.Add(slot != null ? slot.SlotID : i);
            }
        }
        catch { }
        return found;
    }

    /// <summary>One seat's line: every aim its keys reach, the shot and the look for each.</summary>
    private static void Seat(Manager m, string where, int n, bool small, PlayerStats p, CharController cc,
                             List<PlayerStats> seated, Vector2 c, ref int checkedAims, ref int wrong, List<string> cannot)
    {
        int lo = small ? -1 : AimRing.Lowest(n), hi = small ? 1 : AimRing.Highest(n);
        var reached = new HashSet<int>();
        var sb = new System.Text.StringBuilder();
        var me = Body(p);

        for (int a = lo; a <= hi; a++)
        {
            // The server's own order when it fires: whoever is in the chair, then whoever is still in.
            var shot = AimDrive.AskGetAim(cc, a, false) ?? AimDrive.AskGetAim(cc, a, true);
            int shotSeat = shot != null ? shot.Slot : -1;
            if (shot != null && !shot.Dead) reached.Add(shotSeat);

            int pose = PoseOf(n, a);
            int look = -1;
            float yaw = 0f;
            bool posed = PoseLook(m, p.Slot, pose, out yaw);
            if (posed) look = Nearest(c, p, yaw, seated, Tolerance(n), out _);

            bool ok;
            string why;
            if (small)
            {
                ok = posed && look == shotSeat;
                // Both an empty chair: the line already says "looks at an empty chair".
                why = shotSeat < 0 && look < 0 ? "too, as in the game" : ok ? "ok" : "WRONG";
            }
            else
            {
                // Above four the pose only says which side: the target must sit on that side.
                float b = shot != null && me != null && Body(shot) != null ? Bearing(c, me.position, Body(shot).position) : 0f;
                // "Ahead" is the seat furthest round; at an odd count that one sits a little to
                // one side, up to half the ring's step.
                float across = 180f / n;
                ok = shot == null || (pose == 0 ? Mathf.Abs(b) <= across : posed && Mathf.Sign(b) == Mathf.Sign(yaw) && Mathf.Abs(b) > 0.5f);
                why = ok ? $"ok, {b:+0;-0;0}deg" : $"WRONG side, {b:+0;-0;0}deg";
            }

            checkedAims++;
            if (!ok) wrong++;
            sb.Append($"{(a > lo ? " | " : "")}{a} {PoseName(pose)} -> {Who(shotSeat)}, looks at " +
                      $"{(look >= 0 ? Who(look) : small ? "an empty chair" : "a gap")} {why}");
        }

        // Everybody the shot can land on must be reachable by some aim the keys reach: in the
        // Chaos deck a player who has emptied their hand too (AimRing.Shootable).
        bool deck = cc.TryCast<ChaosDeckGameplay>() != null;
        foreach (var q in seated)
            if (q != null && q.Pointer != p.Pointer && AimRing.Shootable(q, deck) && !reached.Contains(q.Slot))
                cannot.Add($"seat {p.Slot} -> seat {q.Slot}");

        Plugin.Log.LogInfo($"{Tag} on {where}, seat {p.Slot}{(p.Dead ? " (out)" : "")}: {sb}");
    }

    /// <summary>The aiming component a seat plays with, in the two modes that have one.</summary>
    private static CharController Aimer(PlayerStats p)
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

    // ------------------------------------------------------------------ what the screen shows

    private static bool _watch;
    private static float _nextLook;
    private static int _shots;
    private static IntPtr _seat;
    private static int _aim = int.MinValue;
    private static float _since;
    private static bool _measured;

    // Where the camera pointed at the last look, and since when it has stayed there. The pose an
    // aim plays only turns the view once the revolver is drawn: when the game opens an aim phase
    // on an aim to one side, the view still looks straight ahead a second later and has turned by
    // about three seconds in (seen 20 Dec 2026, a table of three: the seat whose own number
    // across is an empty chair). Measured at one second, every such opening read WRONG while
    // the pictures a few seconds on showed the view on the very seat the shot went to.
    private static float _lastYaw = float.NaN;
    private static float _steadySince;

    /// <summary>How long an aim must be held, and how long the view must stay put, before it is measured.</summary>
    private const float HeldAtLeast = 2f, SteadyFor = 0.5f, HeldAtMost = 4f, StillWithin = 1.5f;

    /// <summary>This copy's role in the test kit, for the picture's name.</summary>
    private static string Role() => Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE") ?? "game";

    /// <summary>Where the driver's pictures go: the kit's mmshots folder.</summary>
    private static string ShotFolder()
    {
        string dir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "mmshots");
        System.IO.Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>"watch" or "off" for the screen measurement; anything else maps the table now.</summary>
    internal static void Command(string rest)
    {
        if (rest == "watch")
        {
            _watch = true;
            _seat = IntPtr.Zero;
            Plugin.Log.LogInfo($"{Tag} watching this screen: each aim this copy's own seat holds until the view settles is measured");
            return;
        }
        if (rest == "off")
        {
            _watch = false;
            Plugin.Log.LogInfo($"{Tag} stopped watching this screen");
            return;
        }
        Log(string.IsNullOrEmpty(rest) ? "asked" : rest);
    }

    /// <summary>
    /// From the driver's watch, every frame while watching: once this copy's own seat has held an
    /// aim long enough for the view to settle, where its camera points, as a seat, beside the seat
    /// the shot would go to. Settled is two seconds held and the view still for half a second, or
    /// four seconds held whatever the view is doing; an aim let go sooner is not measured.
    /// </summary>
    internal static void Tick()
    {
        if (!_watch || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.25f;
        try
        {
            var m = Manager.Instance;
            if (m == null || !m.GameStarted) return;

            ChaosDeckGameplay own = null;
            var all = UnityEngine.Object.FindObjectsOfType<ChaosDeckGameplay>();
            for (int i = 0; all != null && i < all.Count; i++)
                if (all[i] != null && all[i].isOwned) { own = all[i]; break; }
            if (own == null || !own.TakingAim) { _aim = int.MinValue; return; }

            int aim = own.Aim;
            if (own.Pointer != _seat || aim != _aim)
            {
                _seat = own.Pointer;
                _aim = aim;
                _since = Time.time;
                _steadySince = Time.time;
                _lastYaw = float.NaN;
                _measured = false;
                return;
            }
            if (_measured) return;

            var me = own.playerStats;
            var cam = Camera.main;
            if (me == null || cam == null || !Centre(m, out var c, out _))
            {
                _measured = true;
                Plugin.Log.LogInfo($"{Tag} this screen: nothing to measure (no seat, camera or table)");
                return;
            }

            var body = Body(me);
            float yaw = Bearing(c, body.position, body.position + cam.transform.forward);

            // Still turning: start the steady clock again.
            if (float.IsNaN(_lastYaw) || Mathf.Abs(Mathf.DeltaAngle(yaw, _lastYaw)) > StillWithin) _steadySince = Time.time;
            _lastYaw = yaw;

            float held = Time.time - _since;
            if (held < HeldAtMost && (held < HeldAtLeast || Time.time - _steadySince < SteadyFor)) return;
            _measured = true;

            var seated = Seated();
            int n = AimRing.Seats(m);
            int sees = Nearest(c, me, yaw, seated, Tolerance(n), out float off);
            var shot = AimDrive.ServerShot(own, aim);
            int shotSeat = shot != null ? shot.Slot : -1;
            bool small = n <= Limits.VanillaPlayers;
            bool ok = small && sees == shotSeat;

            // Above four the readout says who: it must name the seat the shot lands on - a dead
            // chair's shot is refused, so there it must say nobody.
            string verdict = ok ? "ok" : "WRONG";
            if (!small)
            {
                int named = AimHud.NamedSeat;
                int lands = AimRing.Shootable(shot, true) ? shotSeat : -1;
                verdict = named == AimHud.NoLine
                    ? "no readout up -> WRONG"
                    : $"the readout names {Who(named)} -> {(named == lands ? "ok" : "WRONG")}";
            }

            // A picture of it too, for the eye: what this player sees while holding that aim.
            string picture = $"{Role()}-aim-n{n}-seat{me.Slot}-aim{aim}-{++_shots}.png";
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(ShotFolder(), picture));

            Plugin.Log.LogInfo($"{Tag} on {(NetworkServer.active ? "host" : "this client")}, seat {me.Slot} aim {aim} " +
                               $"({PoseName(PoseOf(n, aim))}) at a table of {n}, held {held:F1}s: this screen looks {yaw:+0;-0;0}deg, at " +
                               $"{(sees >= 0 ? $"seat {sees} ({off:F0}deg off)" : "nobody")}; the shot would go to {AimDrive.Seat(shot)}" +
                               (small ? $" -> {verdict}" : $"; {verdict}") +
                               $" (picture {picture})");
        }
        catch (Exception e)
        {
            _watch = false;
            Plugin.Log.LogWarning($"{Tag} stopped watching this screen: {e.Message}");
        }
    }
}
