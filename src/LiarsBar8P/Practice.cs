using System;
using HarmonyLib;
using Mirror;
using Steamworks;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// Hosting with bots: the game's own HOST GAME with BOTS above 0 on its screen
/// (<see cref="PracticeRow"/>) opens the lobby exactly as the game does, of the type the screen's
/// own dropdown says, and then seats that many bots at the table the lobby opens on.
///
/// <b>Only its own lobby.</b> The screen's HOST arms it, with the count the row shows and nothing
/// else. Steam's answer to that HOST says which lobby is this copy's own: an answer saying no ends
/// it at once (the game has its own words for that and puts HOST back), and any other lobby hosted
/// while that one is on its way, Quick Join's say, ends it too (<see cref="OwnLobby"/>). A lobby
/// opened some other way never gets these bots.
///
/// <b>The bots.</b> Once the lobby scene has settled and the table counts as modded, they sit
/// through ADD BOT's own path, so every refusal it has still holds, and from then on each person
/// who comes takes the newest bot's seat (<see cref="BotLobby.KeepSeatsWarm"/>). They follow the
/// host's table as ADD BOT's bots do. At a table bots do not play yet the host is told so in ADD
/// BOT's own words, and the bots sit once the host picks a table they do play; bots that leave
/// because the table changed to one they do not play come back the same way.
///
/// Nothing starts by itself: the host picks the table and the house rules and presses START.
/// </summary>
internal static class Practice
{
    private enum Step { Idle, Hosting, Seating, Watching }

    /// <summary>Long enough for Steam to make the lobby and the lobby scene to load.</summary>
    private const float HostWait = 30f;

    /// <summary>The lobby scene's first moments, when it puts back the table it remembers.</summary>
    private const float Settle = 1.5f;

    /// <summary>For the table to count as modded, which bots need, after the lobby is up.</summary>
    private const float ModdedWait = 20f;

    private static Step _step;
    private static float _at, _until;

    /// <summary>The bots HOST asked for.</summary>
    private static int _want;

    /// <summary>Bots still to sit: all of them until the first seating, then any that left for the table.</summary>
    private static int _owed;

    /// <summary>BotManager's count of bots sent away from a table, and how many sat here a tick ago.</summary>
    private static int _sentAway, _seen;

    /// <summary>People in HOST's lobby as it opened (the host): each who came since has a seat HOST asked a bot for.</summary>
    private static int _people;

    private static bool _saidNotHere;

    /// <summary>HOST's own lobby, once Steam has made it: the only one the bots sit in.</summary>
    private static ulong _lobby;

    /// <summary>The frame the screen's HOST was pressed in: its own call to HostLobby comes in that frame.</summary>
    private static int _pressed = -1;

    /// <summary>A lobby with bots to come is on its way.</summary>
    internal static bool Busy => _step == Step.Hosting;

    // ------------------------------------------------------------------ HOST

    /// <summary>The screen's HOST was pressed with this many bots to seat: the lobby the game now opens gets them.</summary>
    private static void Begin(int bots)
    {
        _want = bots;
        _owed = bots;
        _lobby = 0;
        _saidNotHere = false;
        _step = Step.Hosting;
        _until = Time.unscaledTime + HostWait;
        Plugin.Log.LogInfo($"[practice] HOST with {bots} bot(s): they sit once the lobby is up");
    }

    /// <summary>
    /// The host screen's HOST, and Steam's answer to it, so that only its own lobby ever gets the
    /// bots. Any other lobby hosted while that one is on its way stops it.
    /// </summary>
    [HarmonyPatch]
    internal static class OwnLobby
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(CreateLobby), nameof(CreateLobby.StartHost))]
        private static void Pressed()
        {
            try
            {
                _pressed = Time.frameCount;
                int bots = PracticeRow.Chosen;
                if (bots > 0)
                {
                    Begin(bots);
                    return;
                }
                if (_step != Step.Idle) End();
                Dev.Log("practice", "HOST with no bots: the game's own lobby, nothing added");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[practice] could not read BOTS at HOST: {e.Message}"); }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(SteamLobby), nameof(SteamLobby.HostLobby))]
        private static void Another()
        {
            if (_step == Step.Idle || Time.frameCount == _pressed) return;
            Plugin.Log.LogInfo("[practice] another lobby is being hosted - no bots are seated");
            End();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(SteamLobby), nameof(SteamLobby.OnLobbyCreated))]
        private static void Answer(LobbyCreated_t callback)
        {
            try
            {
                if (_step != Step.Hosting || _lobby != 0) return;
                if (callback.m_eResult != EResult.k_EResultOK)
                {
                    // The game says why itself, and puts its HOST back.
                    Plugin.Log.LogWarning($"[practice] Steam would not make the lobby: {callback.m_eResult} - no bots");
                    End();
                    return;
                }
                _lobby = callback.m_ulSteamIDLobby;
                Dev.Log("practice", "Steam made HOST's lobby: only that one gets the bots");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[practice] could not read Steam's answer: {e.Message}"); }
        }

        /// <summary>The type the lobby is made with, after every other patch has had its say: the developer log only.</summary>
        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyPatch(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobby))]
        private static void Made(ELobbyType eLobbyType)
        {
            if (!Dev.Enabled) return;
            Dev.Log("practice", $"the lobby is made {eLobbyType}" +
                                (_step == Step.Hosting ? $", {_want} bot(s) to sit once it is up" : ", no bots to seat"));
        }
    }

    private static void End()
    {
        _step = Step.Idle;
        _lobby = 0;
        _owed = 0;
    }

    /// <summary>This copy hosts HOST's own lobby.</summary>
    private static bool InOwnLobby()
    {
        var sl = SteamLobby.Instance;
        return NetworkServer.active && _lobby != 0 && sl != null && sl.CurrentLobbyID == _lobby;
    }

    // ------------------------------------------------------------------ every tick

    /// <summary>From <see cref="ModTicker"/>, four times a second. Nothing while no lobby of HOST's is open or on its way.</summary>
    internal static void Tick()
    {
        if (_step == Step.Idle) return;
        try { Advance(Time.unscaledTime); }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[practice] stopped seating the bots: {e.Message}");
            End();
        }
    }

    private static void Advance(float now)
    {
        if (_step == Step.Hosting)
        {
            // HOST's own lobby only, once Steam has said which it is: never one opened some other way.
            var room = LobbyController.Instance;
            if (room != null && room.setted && InOwnLobby())
            {
                _people = Math.Max(1, BotManager.People());
                _step = Step.Seating;
                _at = now + Settle;
                _until = now + ModdedWait;
                return;
            }
            if (now >= _until)
            {
                Plugin.Log.LogInfo("[practice] the lobby never opened - no bots");
                End();
            }
            return;
        }

        if (!InOwnLobby())
        {
            Plugin.Log.LogInfo("[practice] the host left the lobby - its bots are done");
            End();
            return;
        }

        // A match under way, or the lobby not back yet: the bots wait with the host.
        var lobby = LobbyController.Instance;
        if (lobby == null || Manager.Instance != null)
        {
            if (_step == Step.Seating && Manager.Instance != null)
            {
                Plugin.Log.LogInfo("[practice] the match started before the bots sat - none are added");
                End();
            }
            return;
        }
        if (now < _at) return;

        if (_step == Step.Seating)
        {
            if (!BotManager.Offered)
            {
                if (now < _until) return;
                Plugin.Log.LogWarning("[practice] bots cannot sit in this lobby - it stays open without them");
                End();
                return;
            }
            _sentAway = BotManager.SentAway;
            _seen = BotManager.Count;
            _step = Step.Watching;
        }

        // Bots sent away from a table they do not play are owed back, as many as sat a tick ago.
        if (BotManager.SentAway != _sentAway)
        {
            _sentAway = BotManager.SentAway;
            _owed = Math.Min(Math.Max(_owed, _seen), _want);
            _saidNotHere = true;   // ADD BOT's own line said so as they left
        }
        // Never more than the seats HOST asked bots for that nobody has come to take meanwhile,
        // while they were away or before they first sat: those people keep their seats.
        if (_owed > 0) _owed = Math.Min(_owed, Math.Max(0, _want - (BotManager.People() - _people)));
        if (_owed > 0 && BotManager.Offered) Seat(lobby);
        _seen = BotManager.Count;
    }

    /// <summary>The bots owed, through the lobby's ADD BOT path: every refusal it has still holds, and says so as ADD BOT does.</summary>
    private static void Seat(LobbyController lobby)
    {
        string why = BotManager.Unwelcome(lobby);
        if (why != null)
        {
            if (_saidNotHere) return;
            _saidNotHere = true;
            Plugin.Log.LogInfo($"[practice] {why}: the bots sit once the table is one they play");
            BotButtons.Tell(BotManager.Refusal.Table);
            return;
        }

        int added = 0, owed = _owed;
        var refusal = BotManager.Refusal.None;
        for (int i = 0; i < owed; i++)
        {
            refusal = BotManager.AddFromLobby();
            if (refusal != BotManager.Refusal.None) break;
            added++;
        }
        _owed = 0;
        _saidNotHere = false;
        if (refusal != BotManager.Refusal.None) BotButtons.Tell(refusal);
        Plugin.Log.LogInfo($"[practice] {added} bot(s) sat down ({BotManager.Count} at the table)");
        if (BotManager.Count > 0) BotLobby.KeepSeatsWarm();
    }

    // ------------------------------------------------------------------ for the test driver

    /// <summary>"seat N": the seating HOST's bots get, in the lobby this copy hosts now, until N sit. "start": the lobby's own START, as the host's click once it lights.</summary>
    internal static string ForTest(string what, string rest)
    {
        if (what == "seat")
        {
            var lobby = LobbyController.Instance;
            if (!NetworkServer.active || lobby == null) return "not the host of a lobby";
            if (!int.TryParse(rest, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) || n < 1 || n > PracticeRow.Most)
                return $"seat needs 1 to {PracticeRow.Most}";
            _want = n;
            _owed = Math.Max(0, n - BotManager.Count);
            _saidNotHere = false;
            if (_owed > 0) Seat(lobby);
            return $"seated through HOST's path: {BotManager.Count} bot(s) at the table";
        }
        if (what == "start")
        {
            var lobby = LobbyController.Instance;
            if (!NetworkServer.active || lobby == null) return "not the host of a lobby";
            if (lobby.StartButtonActive == null || !lobby.StartButtonActive.activeSelf) return "START is not lit";
            lobby.StartGameOrReady();
            return $"START pressed with {BotManager.Count} bot(s)";
        }
        return $"step {_step}, {_want} bot(s) asked for, {_owed} still to sit, in its own lobby: {InOwnLobby()}";
    }
}
