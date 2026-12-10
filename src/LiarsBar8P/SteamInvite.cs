using System;
using System.Globalization;
using Mirror;
using Steamworks;
using UnityEngine.SceneManagement;

namespace LiarsBar8P;

/// <summary>
/// A Steam invite accepted while the game was closed.
///
/// Steam then starts the game with <c>+connect_lobby</c> and the lobby's id on its command line,
/// and the game never looks there: the friend lands at the main menu and has to ask for the ID.
/// Here the id is read once at start, and once the main menu has settled (<see cref="Calm"/>) the
/// lobby is joined through the game's own JOIN, so its connecting screen, its time limit and its
/// Failed To Connect all apply as they would to a row of the list. A table on another version
/// sends the copy back out the way an invite always has (<see cref="Matchmaking"/>).
///
/// It fires once. Both restarts the mod makes (an update, the on/off switch) pass the same command
/// line on, so a join that has fired is marked in the new copy's environment (<see cref="Mark"/>)
/// and the new copy leaves the id alone; one that has not fired yet still fires there.
///
/// It is dropped unjoined once the copy is at a table some other way (it hosts, with bots or
/// without, Quick Joins, joins by ID): the invite is not kept for the next time the menu settles.
/// And it goes stale <see cref="GoodFor"/> after the game started, in this copy and in any copy
/// the mod restarts it into: a copy with the mod switched off never reads the invite, and its switch
/// could otherwise carry it on to a join hours later.
///
/// Not near ranked, not in the loopback harness, and nothing at all with the mod switched off: the
/// ticker that drives this does not run then. The id is never written to the log.
/// </summary>
internal static class SteamInvite
{
    private const string Flag = "+connect_lobby";

    /// <summary>Set in the environment of a copy the mod restarts, once the join here has fired.</summary>
    private const string Done = "LIARSBAR8P_INVITE_DONE";

    /// <summary>How long the menu must sit still before the join: the game's own start-up is over by then.</summary>
    internal const float SettleSeconds = 3f;

    /// <summary>How long to wait for Steam to send the lobby's data before joining without it.</summary>
    private const float DataWait = 6f;

    /// <summary>How long after the game started an invite not yet joined is still joined.</summary>
    private static readonly TimeSpan GoodFor = TimeSpan.FromMinutes(10);

    private static ulong _lobby;
    private static float _calmSince = -1f, _askedAt = -1f;
    private static DateTime _started;

    /// <summary>Whether the join has gone out in this copy (or in the one that restarted into it).</summary>
    internal static bool Fired { get; private set; }

    /// <summary>Whether the invite was dropped here without a join: never joined later, here or after a restart.</summary>
    private static bool _dropped;

    /// <summary>From <see cref="Plugin"/>'s load: the command line, read once.</summary>
    internal static void Read()
    {
        string[] words = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < words.Length; i++)
        {
            if (!string.Equals(words[i], Flag, StringComparison.OrdinalIgnoreCase)) continue;

            if (!ulong.TryParse(words[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) ||
                !LobbyId.IsLobby(id))
            {
                Plugin.Log.LogInfo("[invite] the game was started with " + Flag + ", but not with a lobby's id - nothing to join");
                return;
            }

            if (Environment.GetEnvironmentVariable(Done) == "1")
            {
                Fired = true;
                Plugin.Log.LogInfo("[invite] the Steam invite this game was started with was joined before the restart - not joining it again");
                return;
            }

            _lobby = id;
            Plugin.Log.LogInfo("[invite] the game was started by a Steam invite - it joins the lobby once the main menu has settled");
            return;
        }
    }

    /// <summary>From both restarts, on the new copy's start: a join that has fired, been dropped or gone stale here does not fire there.</summary>
    internal static void Mark(System.Collections.Generic.IDictionary<string, string> environment)
    {
        if (Fired || _dropped || Stale()) environment[Done] = "1";
    }

    /// <summary>Whether this copy of the game started more than <see cref="GoodFor"/> ago. Not knowing counts as stale.</summary>
    private static bool Stale()
    {
        try
        {
            if (_started == default)
                using (var me = System.Diagnostics.Process.GetCurrentProcess()) _started = me.StartTime;
            return DateTime.Now - _started > GoodFor;
        }
        catch { return true; }
    }

    /// <summary>From <see cref="ModTicker"/>.</summary>
    internal static void Tick()
    {
        if (_lobby == 0) return;

        // At a table some other way, or kept from the menu too long: dropped, never joined later.
        bool elsewhere = NetworkClient.active || NetworkServer.active;
        if (elsewhere || Stale())
        {
            _lobby = 0;
            _dropped = true;
            Plugin.Log.LogInfo(elsewhere
                ? "[invite] this copy is at a table already - the Steam invite it was started with is dropped"
                : "[invite] the Steam invite this game was started with has gone stale - not joining it");
            return;
        }

        float now = UnityEngine.Time.unscaledTime;
        if (!Calm(ref _calmSince, now)) { _askedAt = -1f; return; }

        var lobby = new CSteamID(_lobby);

        // The game's JOIN reads the lobby's data to pick the room it loads, and a lobby this copy
        // has never listed has none yet, so it is asked for first.
        if (_askedAt < 0f)
        {
            _askedAt = now;
            SteamMatchmaking.RequestLobbyData(lobby);
            return;
        }
        if (SteamMatchmaking.GetLobbyDataCount(lobby) <= 0 && now - _askedAt < DataWait) return;

        _lobby = 0;
        Fired = true;
        Plugin.Log.LogInfo("[invite] joining the lobby from the Steam invite the game was started with");
        Join(lobby);
    }

    /// <summary>
    /// The game's own JOIN, for a lobby a player chose outside the list: let past the mod's check
    /// of a row's version, which a lobby never listed here cannot answer, the same way an invite
    /// is. The check on entry still sends the copy back out of a table on another version.
    /// </summary>
    internal static void Join(CSteamID lobby)
    {
        Matchmaking.Pass(lobby.m_SteamID);
        SteamLobby.Instance.JoinLobby(lobby);
    }

    /// <summary>
    /// The main menu, settled: Steam up, nowhere near ranked, no lobby, no join under way, and
    /// nothing of the mod's or the game's laid over it, for <see cref="SettleSeconds"/> in a row.
    /// </summary>
    internal static bool Calm(ref float since, float now)
    {
        bool calm = Matchmaking.SteamUp && !RankedGuard.Near &&
                    SceneManager.GetActiveScene().name == Matchmaking.Menu &&
                    LobbyListManager.instance != null && Manager.Instance == null &&
                    SteamLobby.Instance != null && !SteamLobby.Instance.JoinLocked &&
                    !NetworkClient.active && !NetworkServer.active &&
                    !WhatsNew.Holding && !UpdatePrompt.Showing &&
                    AutoUpdate.Current != AutoUpdate.Stage.Asking && AutoUpdate.Current != AutoUpdate.Stage.Installed &&
                    !QuickMatch.Busy && !Practice.Busy;

        if (!calm) { since = -1f; return false; }
        if (since < 0f) since = now;
        return now - since >= SettleSeconds;
    }
}
