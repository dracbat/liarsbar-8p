using System;
using System.Globalization;
using System.IO;
using Mirror;
using Steamworks;
using UnityEngine;
using Version = System.Version;

namespace LiarsBar8P;

/// <summary>
/// "Update and come back": a friend on an older version, sent away from a table on the newest
/// release, is offered that release with a way back to the table.
///
/// <see cref="Offer"/> asks the updater for a fresh check (<see cref="AutoUpdate.CheckFor"/>),
/// which offers the update in its usual window only when the newest release is exactly the
/// table's version. A yes installs it as any update is installed, and just before the restart
/// the table is noted in a small file under local app data (<see cref="Write"/>), good for ten
/// minutes. The new copy reads it at start, and once its main menu has settled it joins that
/// table through the game's own JOIN, deleting the note as it does: a failed join is tried
/// again a couple of times in the next minute, and then the player is on their own.
///
/// The Nexus Mods build never updates itself, so it never offers this. The lobby's id is never
/// written to the log.
/// </summary>
internal static class Rejoin
{
    private const string FileName = "rejoin.txt";
    private const int KeepMinutes = 10;
    private const float RetryWindow = 60f;
    private const float RetryGap = 10f;
    private const int MostTries = 3;

    private static ulong _lobby;
    private static float _until = -1f, _calmSince = -1f, _firstTry = -1f, _lastTry = -1f;
    private static int _tries;

    private static string Note() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", FileName);

    /// <summary>
    /// From <see cref="Matchmaking"/>, when this copy has just been kept from, or sent out of, a
    /// table whose host shows <paramref name="theirs"/>: offered only for a newer version.
    /// </summary>
    internal static void Offer(CSteamID lobby, string theirs)
    {
#if !NEXUS
        var newer = Matchmaking.StrictVersion(theirs);
        if (newer == null || newer <= Version.Parse(Plugin.Version) || !LobbyId.IsLobby(lobby.m_SteamID)) return;
        AutoUpdate.CheckFor(newer, lobby.m_SteamID);
#endif
    }

    /// <summary>From <see cref="AutoUpdate.Restart"/>, just before the new copy starts.</summary>
    internal static void Write(ulong lobby)
    {
        if (!LobbyId.IsLobby(lobby)) return;
        try
        {
            string path = Note();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            long until = DateTimeOffset.UtcNow.AddMinutes(KeepMinutes).ToUnixTimeSeconds();
            File.WriteAllText(path, lobby.ToString(CultureInfo.InvariantCulture) + "\n" +
                                    until.ToString(CultureInfo.InvariantCulture) + "\n");
            Plugin.Log.LogInfo($"[rejoin] the table is noted for the new copy, for {KeepMinutes} minutes");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[rejoin] could not note the table for the restart: {e.Message}"); }
    }

    /// <summary>The note goes: the restart did not happen, or the join has been made.</summary>
    internal static void Forget()
    {
        try
        {
            string path = Note();
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[rejoin] could not delete the note: {e.Message}"); }
    }

    /// <summary>From <see cref="Plugin"/>'s load: a note left by the copy before, read once.</summary>
    internal static void Read()
    {
        string path = Note();
        if (!File.Exists(path)) return;

        string[] lines = File.ReadAllLines(path);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ulong id = 0;
        long until = 0;
        bool ok = lines.Length >= 2 &&
                  ulong.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id) && LobbyId.IsLobby(id) &&
                  long.TryParse(lines[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out until) &&
                  until > now && until <= now + KeepMinutes * 60 + 60;
        if (!ok)
        {
            Forget();
            Plugin.Log.LogInfo("[rejoin] a note to go back to a table was out of date or unreadable - deleted, nothing to join");
            return;
        }

        _lobby = id;
        _until = Time.unscaledTime + (until - now);
        Plugin.Log.LogInfo("[rejoin] this start follows an update and come back - the table is joined once the main menu has settled");
    }

    /// <summary>From <see cref="ModTicker"/>.</summary>
    internal static void Tick()
    {
        if (_lobby == 0) return;
        float now = Time.unscaledTime;

        if (_tries > 0)
        {
            var sl = SteamLobby.Instance;
            if (NetworkClient.active || (sl != null && sl.CurrentLobbyID == _lobby))
            {
                Stop("[rejoin] back at the table");
                return;
            }
            if (_tries >= MostTries || now - _firstTry > RetryWindow)
            {
                Stop("[rejoin] could not get back to the table - it can still be joined from the list or with its ID");
                return;
            }
        }
        else if (now > _until)
        {
            Forget();
            Stop("[rejoin] the main menu did not settle in time - the note has run out");
            return;
        }

        if (!SteamInvite.Calm(ref _calmSince, now)) return;
        if (_tries > 0 && now - _lastTry < RetryGap) return;

        if (_tries == 0)
        {
            Forget();
            _firstTry = now;
        }
        _tries++;
        _lastTry = now;
        Plugin.Log.LogInfo($"[rejoin] joining the table again (try {_tries} of {MostTries})");
        SteamInvite.Join(new CSteamID(_lobby));
    }

    private static void Stop(string why)
    {
        _lobby = 0;
        Plugin.Log.LogInfo(why);
    }
}
