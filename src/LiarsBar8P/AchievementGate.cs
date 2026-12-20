using System;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Steam achievements count for nobody while a bot sits at the table. At a table of only people
/// nothing here changes anything: the game sends, records and unlocks exactly as it ships.
///
/// The game keeps its achievements in two places, and both are held:
///
/// <b>Sent.</b> What happens at the table is settled on the host, and the host tells each player
/// about their own achievement events in a message to that player's connection
/// (<c>AchievementNet.Send</c>, three overloads that all end in the one taking a connection). With
/// a bot at the table the host sends none of them, to anybody, its own player included.
///
/// <b>Recorded.</b> Each copy turns an event into progress on its own Steam account
/// (<c>AchievementCatalog.Record</c>, and <c>RecordRevive</c> for the one counted by character):
/// the events the host sends, and the few hidden ones a copy notices by itself, in the bar or at
/// the table. With a bot at the table no copy records one. That covers every client as well,
/// because each seat runs this same build, and a client knows a seat is a bot the way every
/// machine does: its connection number is below zero (<see cref="BotManager.IsBot(PlayerObjectController)"/>).
///
/// Nothing is ever recorded, unlocked or sent by this class: an event is let through or held,
/// never made. The ranked season's awards (<c>RecordSeason</c>) are left to the game: they come
/// from its own records of ranked play, which a copy with the mod never plays.
///
/// The Arena, Liar's Roulette, counts as a table with bots, should a copy with the mod on ever be in
/// it: a copy never goes there (RankedGuard), and this is only a second safeguard. The game records
/// no achievement there in any case.
///
/// Both halves are pieces bots cannot run without (<see cref="FeatureHealth"/>): a game update
/// that renames either leaves no bot seated anywhere, rather than a bot at a table where
/// achievements count. A copy at a table that has either piece off says so in its hello, and
/// the host then seats no bot there (<see cref="FeatureHealth.AtTable"/>).
///
/// A test copy (the kit's <c>LIARSBAR8P_DEV</c>) holds every event, after logging which way it
/// would have gone: tests are played by the test tools, and nothing they do should reach the
/// account the tests run on.
/// </summary>
internal static class AchievementGate
{
    /// <summary>Events held back this session because a bot sat at the table, for the bug report.</summary>
    internal static int Held { get; private set; }

    /// <summary>Events a test copy held at a table of only people, which a player's copy lets through.</summary>
    internal static int HeldForTest { get; private set; }

    /// <summary>
    /// A bot is at the table: in the room's list on any machine, seated on the host, or the table
    /// is the Arena. Anything that cannot be read answers yes: achievements off is the safe side.
    /// </summary>
    internal static bool BotAtTable(out string why)
    {
        why = null;
        try
        {
            if (ArenaGuard.InArena) { why = "the Arena counts as a table with bots"; return true; }

            if (NetworkServer.active && (BotSeats.Any || BotManager.Count > 0)) { why = "a bot is seated"; return true; }

            var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
            if (nm == null || nm.GamePlayers == null) return false;
            foreach (var p in nm.GamePlayers)
                if (p != null && BotManager.IsBot(p)) { why = "a bot is at the table"; return true; }
            return false;
        }
        catch (Exception e)
        {
            why = $"the table could not be read ({e.Message})";
            return true;
        }
    }

    /// <summary>True to let the event through. Says why not, for a developer, once per event.</summary>
    private static bool Let(AchievementEvent what, string where)
    {
        bool bot = BotAtTable(out string why);
        if (bot) Held++;

        bool test = !bot && Dev.FromHarness;
        if (test) HeldForTest++;

        if (Dev.FromHarness)
            Dev.Log("achievements", bot ? $"{what} {where}: held back - {why}"
                                        : $"{what} {where}: passes, a table of only people - held anyway: a test copy never reaches the account");
        return !bot && !test;
    }

    // ------------------------------------------------------------------ sent, on the host

    /// <summary>The host's message to one player's connection. None goes while a bot sits at the table.</summary>
    [HarmonyPatch]
    internal static class Sent
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(AchievementNet), nameof(AchievementNet.Send), new[] { typeof(NetworkConnectionToClient), typeof(AchievementEvent) })]
        private static bool ToConnection(NetworkConnectionToClient conn, AchievementEvent achievementEvent)
        {
            try
            {
                // A bot's seat has no connection: the game sends nothing there, and nothing is held.
                return conn == null || Let(achievementEvent, "sent by the host");
            }
            catch { return false; }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(AchievementNet), nameof(AchievementNet.Send), new[] { typeof(NetworkBehaviour), typeof(AchievementEvent) })]
        private static bool ToPlayer(NetworkBehaviour player, AchievementEvent achievementEvent)
        {
            try
            {
                var conn = player != null ? player.connectionToClient : null;
                return conn == null || Let(achievementEvent, "sent by the host");
            }
            catch { return false; }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(AchievementNet), nameof(AchievementNet.Send), new[] { typeof(GameObject), typeof(AchievementEvent) })]
        private static bool ToObject(GameObject player, AchievementEvent achievementEvent)
        {
            try
            {
                var identity = player != null ? player.GetComponent<NetworkIdentity>() : null;
                var conn = identity != null ? identity.connectionToClient : null;
                return conn == null || Let(achievementEvent, "sent by the host");
            }
            catch { return false; }
        }
    }

    // ------------------------------------------------------------------ recorded, on every copy

    /// <summary>This copy turning an event into progress on its own account. None while a bot sits at the table.</summary>
    [HarmonyPatch]
    internal static class Recorded
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(AchievementCatalog), nameof(AchievementCatalog.Record))]
        private static bool Event(AchievementEvent achievementEvent)
        {
            try
            {
                if (Let(achievementEvent, "recorded here")) return true;
                Rearm(achievementEvent);   // a failure in it lands in the catch below, which holds too
                return false;
            }
            catch { return false; }
        }

        /// <summary>
        /// Two hidden events the game notices by itself in the bar mark themselves done for the
        /// session just before they are recorded, so one held here could not happen again until
        /// the game restarts, even at a later table of only people. Held, each is made possible
        /// again, from the start: another full second of looking.
        /// </summary>
        private static void Rearm(AchievementEvent what)
        {
            if (what == AchievementEvent.SecretCupcakeLook)
            {
                HiddenAchievements.cupcakeDone = false;
                HiddenAchievements.lookDownTime = 0f;
            }
            else if (what == AchievementEvent.SecretBearEyeContact)
            {
                HiddenAchievements.bearDone = false;
                HiddenAchievements.eyeContactTime = 0f;
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(AchievementCatalog), nameof(AchievementCatalog.RecordRevive))]
        private static bool Revive()
        {
            try { return Let(AchievementEvent.SecretRevive, "recorded here"); }
            catch { return false; }
        }
    }
}
