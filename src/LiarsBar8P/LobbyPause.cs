using System;
using System.Runtime.CompilerServices;

namespace LiarsBar8P;

/// <summary>
/// The lobby's own ESC menu: since the game's 19 Dec 2026 update (build 27511429) the lobby has the
/// game's pause menu (CONTINUE, SETTINGS, LEAVE and the players), and while it is open the game keeps
/// its own lobby keys and clicks from the lobby underneath (<c>LobbyPauseMenu.BlocksLobbyInput</c>).
/// The mod's own lobby input asks the same question here: clicking your character in a lobby of five
/// or more (<see cref="LobbySkinClick"/>), and the Y/N answer to Quick Join's offer of bots
/// (<see cref="QuickJoinBots"/>).
///
/// A game without that menu (build 26646979 and older) cannot name it: the one method that does is
/// compiled on its first call and throws there, so it is called only from inside a try, and the
/// answer is then no for the rest of the session.
/// </summary>
internal static class LobbyPause
{
    private static bool _missing;

    /// <summary>True while the lobby's pause menu holds the lobby's input. False in a game without one.</summary>
    internal static bool Open
    {
        get
        {
            if (_missing) return false;
            try { return Blocks(); }
            catch (Exception e)
            {
                _missing = true;
                Plugin.Log.LogInfo($"[skinclick] this game's lobby has no pause menu of its own ({e.GetType().Name}) - nothing to stand aside for");
                return false;
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Blocks() => LobbyPauseMenu.BlocksLobbyInput;
}
