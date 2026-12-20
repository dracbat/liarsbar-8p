using HarmonyLib;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The walk's hold on the game, from the moment a bar starts to load until the main menu is back:
/// longer than the window, which closes as soon as the player leaves while the game still has a
/// scene change to make. While it is <see cref="Active"/>, a Steam join request is turned down
/// (<see cref="JoinGuard"/>), because joining would start a connection and a scene change of the
/// game's own in the middle of the walk's; except once the walk has been left while its bar loads,
/// when that bar is quieted whatever the connection and the join goes ahead.
///
/// It never stays on by mistake: each step sets a deadline (a bar that never arrives, a menu that
/// never comes back), and past it the hold is gone and the game is the game's again. Nothing here
/// names a type of the game's except the patch class, which only Harmony reads.
/// </summary>
internal static class BarWalkSession
{
    /// <summary>A bar that has not arrived by then never will.</summary>
    private const float LoadSeconds = 300f;

    /// <summary>The main menu, asked for as the walk ends, is back long before this.</summary>
    private const float BackSeconds = 60f;

    private static bool _walking;
    private static float _until = -1f;
    private static string _phase = "idle";
    private static string _leave;

    /// <summary>A bar is loading, the walk is in it, or the game is on its way back to the main menu.</summary>
    internal static bool Active => _walking || Time.unscaledTime < _until;

    /// <summary>
    /// The walk was left while its bar was still loading. A load cannot be stopped, so the bar is sent
    /// back the moment it arrives, quieted even if the game has started a connection since. Kept past
    /// every deadline until the next scene has arrived: scenes come up in the order they were asked
    /// for, so that one is the bar, or the bar is not coming.
    /// </summary>
    internal static bool Abandoned { get; private set; }

    /// <summary>
    /// A bar of the walk's is up, quieted, and left to a connection of the game's, which brings its
    /// own scene next (<see cref="BarWalkRun"/>'s BackToMenu). Not a hold: joins and the mod's other
    /// parts go on as they would. While it is set, <see cref="BarWalkRun"/> watches whether that
    /// connection ends with the bar still up, from the hub's frame (<see cref="BarWalkPreview.LookAfter"/>):
    /// a quieted bar has no pause menu to leave by. Set and cleared by <see cref="BarWalkRun"/> only.
    /// </summary>
    internal static bool BarLeftToGame { get; set; }

    /// <summary>For the test driver and the log: what the hold is doing.</summary>
    internal static string Describe() => Active ? _phase : Abandoned ? "a left bar may still arrive"
                                       : BarLeftToGame ? "a bar left to a connection is watched" : "idle";

    /// <summary>A bar has been asked for.</summary>
    internal static void Loading(string bar)
    {
        _walking = false;
        _until = Time.unscaledTime + LoadSeconds;
        _phase = $"loading {bar}";
        Abandoned = false;
    }

    /// <summary>The bar is up and the walk is in it.</summary>
    internal static void Walking(string bar)
    {
        _walking = true;
        _phase = $"walking in {bar}";
        Abandoned = false;
    }

    /// <summary>
    /// The walk closed while its bar was still loading. The bar is still sent back whenever it arrives
    /// (<see cref="Abandoned"/>), and a Steam join in the meantime goes ahead (<see cref="JoinGuard"/>);
    /// the hold itself lasts at most <see cref="BackSeconds"/> more.
    /// </summary>
    internal static void Left(string why)
    {
        _walking = false;
        _until = Mathf.Min(_until, Time.unscaledTime + BackSeconds);
        _phase = why;
        Abandoned = true;
    }

    /// <summary>The main menu has been asked for.</summary>
    internal static void Leaving(string why)
    {
        _walking = false;
        _until = Time.unscaledTime + BackSeconds;
        _phase = $"back to the main menu ({why})";
        Abandoned = false;
    }

    /// <summary>The main menu is back, or no scene change is coming: the hold is over.</summary>
    internal static void Over()
    {
        _walking = false;
        _until = -1f;
        _phase = "idle";
        _leave = null;
        Abandoned = false;
    }

    /// <summary>Something outside the walk's frame wants it to end (a join request, a failed set-up). Taken by its next frame.</summary>
    internal static void AskLeave(string why) => _leave ??= why;

    /// <summary>Why the walk should end now, once, or null.</summary>
    internal static string TakeLeave()
    {
        string why = _leave;
        _leave = null;
        return why;
    }

    /// <summary>
    /// A Steam join request (an invite accepted, or JOIN GAME on a friend) while the walk holds the
    /// game: not joined, and the walk ends, so the player can accept it again from the main menu.
    /// Joining from inside the walk would start a connection and the lobby's scene change on top of
    /// the walk's own way back. Once the walk has been left while its bar loads (<see cref="Abandoned"/>)
    /// the join goes ahead: the main menu is usable then, and that bar is quieted as it comes up
    /// whatever the connection, as for the menu's own JOIN. Any other time the game's own code runs
    /// as it ships. The mod's other patches on it are postfixes that only note and log the request,
    /// and are left as they are.
    /// </summary>
    [HarmonyPatch(typeof(SteamLobby), nameof(SteamLobby.OnJoinRequest))]
    internal static class JoinGuard
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static bool Refuse()
        {
            bool active, left;
            try
            {
                active = Active;
                left = Abandoned;
            }
            catch { return true; }
            if (!active) return true;

            // The walk itself is over already, and its bar, still on its way, is quieted as it comes up
            // whatever the connection (BarWalkRun): a join now takes the path the main menu's own JOIN
            // takes meanwhile, so it goes ahead.
            if (left)
            {
                Plugin.Log.LogInfo("[preview] barwalk: a Steam join request came in while the bar of a walk that was left is still loading - " +
                                   "let through: that bar is quieted as it comes up, whatever the connection");
                return true;
            }

            Plugin.Log.LogInfo("[preview] barwalk: a Steam join request came in during the walk - not joined; the walk ends, " +
                               "so it can be accepted again from the main menu");
            AskLeave("a Steam join request came in");
            return false;
        }
    }
}
