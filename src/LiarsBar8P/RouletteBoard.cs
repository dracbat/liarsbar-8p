using System;
using HarmonyLib;

namespace LiarsBar8P;

/// <summary>
/// The Liar's Roulette preview's leaderboard: in the mod's own solo (<see cref="RouletteSolo"/>), and
/// nowhere else, its count of who is alive is right from the first round.
///
/// The game's board reads "100 ALIVE" until its first execution is done, the size of the official
/// Arena, and only then the real count. The solo's Arena seats 90 (the player and 89 bots), so the
/// whole first round said 100 with 90 at the table. In a solo the board shows the real count from
/// the start instead, in the game's own words. Nothing else on the board changes.
/// </summary>
internal static class RouletteBoard
{
    private const string Alive = " ALIVE";   // the game's own word on its board, English as it ships

    /// <summary>Set from <c>Plugin.Load</c>: the patch went on. Without it the preview stays off, as for its other pieces.</summary>
    internal static bool On { get; set; }

    [HarmonyPatch(typeof(ArenaLeaderboardUi), nameof(ArenaLeaderboardUi.Rebuild))]
    internal static class Count
    {
        private static bool _warned;

        [HarmonyPostfix]
        private static void After(ArenaLeaderboardUi __instance, ArenaRoundManager rm)
        {
            try
            {
                if (ArenaGuard.Session != ArenaGuard.Kind.Solo || __instance == null || rm == null || rm.FirstExecutionDone) return;
                var text = __instance.aliveText;
                if (text == null || rm.AliveCount <= 0) return;
                string count = rm.AliveCount + Alive;
                if (text.text != count) text.text = count;
            }
            catch (Exception e)
            {
                if (_warned) return;
                _warned = true;
                Plugin.Log.LogWarning($"[roulette] the board's count could not be put right ({e.GetType().Name}) - it reads as the game has it");
            }
        }
    }
}
