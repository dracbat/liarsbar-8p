using System;
using Mirror;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LiarsBar8P;

/// <summary>
/// Bots while you wait: what Quick Join offers when it has opened a lobby and nobody came.
///
/// Quick Join's own lobby keeps looking for other lone hosts for its first 45 seconds
/// (<see cref="QuickMatch"/>). When that ends with nobody, the host is asked, in a line of the
/// mod's in the game's type: play with bots while you wait? Y or a pad's A says yes, N or B says
/// no, and the question goes by itself after a while, when somebody arrives, or when the lobby
/// changes. Yes fills the table to four with bots through the lobby's own ADD BOT path. The lobby
/// stays public and listed, and a person who joins takes a bot's seat (<see cref="BotLobby"/>).
/// Nothing starts by itself.
///
/// A lobby with bots says how many on Steam (<see cref="Key"/>), whoever added them, so its row
/// in the lobby list can show them beside the people (<see cref="LobbyRows"/>): bots are not
/// Steam members, so the row's own count never includes them.
///
/// Only where bots could sit: the host, at a modded table, bots on and the table one they play.
/// </summary>
internal static class QuickJoinBots
{
    // Every word a player sees from this class. Key letters stay as they are.
    private const string Question = "Nobody's here yet. Play with bots while you wait?   YES (Y / A)   NO (N / B)";
    private const string PillOne = "+{0} BOT";
    private const string PillWords = "+{0} BOTS";

    /// <summary>The Steam lobby key: how many bots sit in the lobby. Missing means none, as from a build before this.</summary>
    internal const string Key = "lb8p_bots";

    /// <summary>Yes fills the table to this many, the host included.</summary>
    private const int FillTo = 4;

    private const float AskSeconds = 30f;
    private const float LineHeight = 40f;
    private const float LineSize = 22f;

    private static float _askUntil;
    private static int _answer;
    private static ModCanvas.Line _line;
    private static int _published = -1;
    private static ulong _publishedOn;

    /// <summary>The question is up.</summary>
    internal static bool Asking => _askUntil > 0f;

    /// <summary>From <see cref="QuickMatch"/>: its lobby's look for other lone hosts ended with nobody.</summary>
    internal static void NobodyCame()
    {
        try
        {
            var room = LobbyController.Instance;
            if (room == null || !BotManager.Offered || BotManager.Count > 0) return;

            string why = BotManager.Unwelcome(room);
            if (why != null)
            {
                Plugin.Log.LogInfo($"[quickjoin] no bots offered while waiting: {why}");
                return;
            }

            _askUntil = Time.unscaledTime + AskSeconds;
            _answer = 0;
            Plugin.Log.LogInfo("[quickjoin] nobody found - asking whether to play with bots while waiting");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[quickjoin] could not ask about bots: {e.Message}"); }
    }

    /// <summary>From <see cref="ModTicker"/>, every frame: a key pressed between two ticks still counts.</summary>
    internal static void Frame()
    {
        // A key pressed in the lobby's ESC menu (its A and B too) is the menu's, not an answer (LobbyPause).
        if (_askUntil <= 0f || _answer != 0 || Typing() || LobbyPause.Open) return;
        if (Input.GetKeyDown(KeyCode.Y) || Input.GetKeyDown(KeyCode.JoystickButton0)) _answer = 1;
        else if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton1)) _answer = -1;
    }

    /// <summary>A Y or an N typed into the lobby's chat is a letter, not an answer.</summary>
    private static bool Typing()
    {
        var events = EventSystem.current;
        var at = events != null ? events.currentSelectedGameObject : null;
        var box = at != null ? at.GetComponent<TMP_InputField>() : null;
        return box != null && box.isFocused;
    }

    /// <summary>From <see cref="ModTicker"/>: the lobby's count of bots on Steam, and the question while it stands.</summary>
    internal static void Tick()
    {
        Publish();
        if (_askUntil <= 0f) { _line?.Set(null); return; }

        string gone = Gone();
        if (gone != null)
        {
            Plugin.Log.LogInfo($"[quickjoin] the question about bots is gone: {gone}");
            Drop();
            return;
        }

        if (_answer != 0)
        {
            bool yes = _answer > 0;
            Drop();
            if (!yes)
            {
                Plugin.Log.LogInfo("[quickjoin] the host said no to bots - the lobby stays open for people");
                return;
            }
            Plugin.Log.LogInfo($"[quickjoin] the host said yes - bots fill the table to {FillTo}; the lobby stays listed");
            Fill();
            return;
        }

        Draw();
    }

    /// <summary>Yes: bots to four, each keeping a seat warm for the next person to come.</summary>
    private static void Fill()
    {
        BotManager.FillTo(FillTo);
        if (BotManager.Count > 0) BotLobby.KeepSeatsWarm();
    }

    /// <summary>Why the question no longer stands, or null while it does.</summary>
    private static string Gone()
    {
        if (Time.unscaledTime > _askUntil) return "no answer";
        if (!NetworkServer.active || LobbyController.Instance == null || Manager.Instance != null) return "the lobby has gone";
        if (!BotManager.Offered || BotManager.Count > 0) return "bots are no longer the question";
        if (Table.Hosted(out var lobby) && SteamMatchmaking.GetNumLobbyMembers(lobby) > 1) return "somebody arrived";
        return null;
    }

    private static void Drop()
    {
        _askUntil = 0f;
        _answer = 0;
        _line?.Set(null);
    }

    /// <summary>A line of the mod's, across the middle of the lobby, above the players.</summary>
    private static void Draw()
    {
        if (_line == null)
        {
            if (!ModCanvas.Build()) return;
            _line = ModCanvas.NewLine("quickjoin bots", new Vector2(0.5f, 0.78f), LineHeight, LineSize, ModCanvas.Cream, rule: true);
        }
        _line.Set(Words.T(Question));
    }

    // ------------------------------------------------------------------ the count on Steam

    /// <summary>The host writes the count when it changes, at a modded table only.</summary>
    private static void Publish()
    {
        if (!NetworkServer.active || !Table.Modded || !Table.Hosted(out var lobby)) { _published = -1; return; }

        int bots = Seated();
        if (bots == _published && lobby.m_SteamID == _publishedOn) return;
        if (!SteamMatchmaking.SetLobbyData(lobby, Key, bots.ToString(System.Globalization.CultureInfo.InvariantCulture))) return;

        _published = bots;
        _publishedOn = lobby.m_SteamID;
        Plugin.Log.LogInfo($"[quickjoin] the lobby says {bots} bot(s) on Steam");
    }

    /// <summary>Bots on the room's list: each once, where a count that includes the ones still arriving can see one twice.</summary>
    private static int Seated()
    {
        int bots = 0;
        var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
        if (nm != null && nm.GamePlayers != null)
            foreach (var p in nm.GamePlayers)
                if (p != null && BotManager.IsBot(p)) bots++;
        return bots;
    }

    /// <summary>The words for a lobby row's bot pill, or null for a lobby with none.</summary>
    internal static string Pill(CSteamID lobby)
    {
        string raw = SteamMatchmaking.GetLobbyData(lobby, Key);
        if (!int.TryParse(raw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int bots)) return null;
        if (bots <= 0) return null;
        return Words.N(PillOne, PillWords, Math.Min(bots, 7));
    }

    // ------------------------------------------------------------------ for the test driver

    /// <summary>"quickbots yes|no|fill|state": answers as the keys would; fill does what yes does, with no question up (the loopback harness has no Quick Join).</summary>
    internal static string ForTest(string what)
    {
        if (what == "fill")
        {
            Fill();
            return $"filled: {BotManager.Count} bot(s)";
        }
        if (what == "yes" || what == "no")
        {
            if (_askUntil <= 0f) return "no question is up";
            _answer = what == "yes" ? 1 : -1;
            return $"answered {what}";
        }
        return $"asking: {Asking}, bots: {BotManager.Count}, published: {_published}";
    }
}
