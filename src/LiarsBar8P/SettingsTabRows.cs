using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;

namespace LiarsBar8P;

/// <summary>
/// The rows of the FULLY LOADED tab in the game's own settings (<see cref="SettingsTab"/>): what each
/// row is called, which setting it writes, the values it steps through, its help, and where it appears.
///
/// The settings file stays the one place these settings live. Every row writes its
/// <c>ConfigEntry</c> the moment it changes, and BepInEx saves the whole file at once, so the file
/// and the tab never disagree and nothing new is kept anywhere else. The installers still write the
/// file afresh on every install, as they always have: a reinstall puts these back to their defaults.
///
/// The rows are grouped by who they are for and when they take effect (Just for You, When You
/// Host, After a Restart); a group's header is built only on a page that has one of its rows.
///
/// Max Players is read once per start (<see cref="Limits.Pin"/>): a change here is saved at once and
/// used from the next start, and Restart Now offers that start. Both are on the main menu's page only,
/// so the lobby's ESC menu and a match's pause menu never offer a restart; they get every other row
/// but the previews'. Mod Updates, in the GitHub build, is on every page and is read when the
/// game starts, as its help says, so it waits for the next start wherever it is changed. The Nexus
/// Mods build has no updater, so its Mod Updates is no setting: a row on every page that says so,
/// and whose second press opens the GitHub releases page, where the download that updates itself is
/// (<c>NexusNote</c>).
///
/// The previews' own setting (<c>[Previews] Show</c>, <see cref="Plugin.ShowPreviews"/>) has a row
/// too, on the main menu's page only, as the previews are on the main menu only.
/// </summary>
internal static class SettingsTabRows
{
    // ------------------------------------------------------------------ every word a player sees from this class

    internal const string JustForYou = "Just for You";
    internal const string WhenYouHost = "When You Host";
    internal const string AfterRestart = "After a Restart";

    private const string PreviewsLabel = "Coming Soon (Previews)";
    private const string LobbySearchLabel = "Lobby Search";
    private const string EmoteLabel = "Emote Cooldown";
    private const string AllowBotsLabel = "Allow Bots";
    private const string AutoReadyLabel = "Auto-Ready";
    private const string KickLabel = "Kick Cheaters";
    private const string MaxPlayersLabel = "Max Players";
    private const string RestartLabel = "Restart Now";
    private const string ResetLabel = "Reset These Settings";

    internal const string On = "On";
    internal const string Off = "Off";
    private const string ModdedLobbies = "Fully Loaded Lobbies";
    private const string PlainLobbies = "Lobbies Without the Mod";
    private const string Seconds = "{0} s";
    private const string Experimental = "{0} (Experimental)";

    private const string RestartAgain = "Restart? Click Again";
    private const string Restarting = "Restarting...";
    internal const string RestartRefused = "Restart the Game to Finish";
    private const string ResetAgain = "Reset? Click Again";
    private const string ResetDone = "Done";

    private const string PreviewsHelp = "COMING SOON on the main menu. Off hides it, and no preview runs.";
    private const string PreviewsLater = "COMING SOON comes back when the game restarts.";
    private const string LobbySearchHelp = "What the lobby list and Quick Join look for. Lobbies you host stay Fully Loaded either way.";
    private const string EmoteHelp = "Seconds between your emotes, at tables where everyone has the mod. The game's own wait is 12.";
    private const string AllowBotsHelp = "When you host: ADD BOT in the lobby, the BOTS row and bots in Quick Join. Bots already seated stay.";
    private const string AutoReadyHelp = "When you host: each player is marked ready as they join. They can still un-ready.";
    private const string KickHelp = "When you host: removes a player whose game sends an impossible move, and keeps them out. Off, the move is still refused.";
    private const string MaxPlayersHelp = "Seats in lobbies you host and join. Everyone at a table needs the same number.";
    private const string MaxExperimental = "9 to 16 are experimental: no table that big has been played yet.";
    private const string MaxKeeps = "This game keeps {0} until it restarts.";
    private const string MaxBelowFour = "Below 4, lobbies still seat four.";
    private const string MaxHeld = "On this game version FULLY LOADED holds tables to four.";
    private const string RestartHelp = "Closes the game and starts it again, so Max Players becomes {0}.";
    private const string ResetHelp = "Puts every setting on this tab back to its default.";
    private const string SaveFailed = "Couldn't save to the settings file: this is used until the game closes.";
    private const string MaxSaveFailed = "Couldn't save to the settings file: Max Players stays {0}.";
#if !NEXUS
    private const string UpdatesLabel = "Mod Updates";
    private const string Ask = "Ask";
    private const string Automatic = "Automatic";
    private const string UpdatesHelp = "Checked when the game starts. Ask shows a window first, Automatic installs by itself, Off never checks.";
    private const string UpdateWaiting = "An update is waiting for the game to close: close it and start it again.";
#endif
#if NEXUS
    // The Nexus Mods build's Mod Updates: no setting, only where the download that updates itself is.
    // The address stays as it is in every language, as in the note at the main menu (NexusNote).
    private const string UpdatesLabel = "Mod Updates";
    private const string NotHere = "Not in This Download";
    private const string LinkHelp = "This Nexus Mods download doesn't update itself. For automatic updates, get the GitHub version: " +
                                    "github.com/dracbat/liarsbar-8p/releases. Press to open it.";
    private const string LinkAgain = "Open GitHub? Click Again";
    private const string LinkDone = "Opening GitHub...";
#endif

    /// <summary>Every English key above, for the test driver's check of the word table (<c>flset words</c>).</summary>
    internal static readonly string[] EveryWord =
    {
        JustForYou, WhenYouHost, AfterRestart,
        PreviewsLabel, LobbySearchLabel, EmoteLabel, AllowBotsLabel, AutoReadyLabel, KickLabel, MaxPlayersLabel, RestartLabel, ResetLabel,
        On, Off, ModdedLobbies, PlainLobbies, Seconds, Experimental,
        RestartAgain, Restarting, RestartRefused, ResetAgain, ResetDone,
        PreviewsHelp, PreviewsLater, LobbySearchHelp, EmoteHelp, AllowBotsHelp, AutoReadyHelp, KickHelp,
        MaxPlayersHelp, MaxExperimental, MaxKeeps, MaxBelowFour, MaxHeld, RestartHelp, ResetHelp, SaveFailed, MaxSaveFailed,
        Maps.MapWords.CustomMapsLabel, Maps.MapWords.CustomMapsHelp, Maps.MapWords.EffectsLabel, Maps.MapWords.EffectsHelp,
        Maps.MapWords.Auto, Maps.MapWords.Low, Maps.MapWords.Full,
#if !NEXUS
        UpdatesLabel, Ask, Automatic, UpdatesHelp, UpdateWaiting,
#endif
#if NEXUS
        UpdatesLabel, NotHere, LinkHelp, LinkAgain, LinkDone,
#endif
    };

    // ------------------------------------------------------------------ the row table

    /// <summary>How a row shows and changes its setting.</summary>
    internal enum Kind
    {
        /// <summary>Off and On, the game's own toggle view.</summary>
        Toggle,
        /// <summary>A toggle whose two views are named (Lobby Search).</summary>
        NamedToggle,
        /// <summary>Numbers that stop at both ends.</summary>
        Numbers,
        /// <summary>A list of named values that wraps.</summary>
        List,
        /// <summary>A row that does something when pressed: two presses, the first only arms it.</summary>
        Action,
    }

    /// <summary>Who a row is for and when it takes effect: the page's headers, in this order.</summary>
    internal enum Group { None = -1, JustForYou = 0, WhenYouHost = 1, AfterRestart = 2 }

    internal static readonly string[] GroupWords = { JustForYou, WhenYouHost, AfterRestart };

    /// <summary>One help line: its English key, and the number that goes in its blank, if any.</summary>
    internal readonly struct Line
    {
        internal readonly string Key;
        internal readonly object Arg;
        internal Line(string key, object arg = null) { Key = key; Arg = arg; }
        internal string Text => Arg == null ? Words.T(Key) : Words.F(Key, Arg);
    }

    internal sealed class Row
    {
        /// <summary>The setting's key in the file, or the action's name: what the test driver names it by.</summary>
        internal string Key;
        internal string Label;
        internal string Help;
        /// <summary>The number in the help's blank, if it has one.</summary>
        internal Func<object> HelpArg;
        internal Kind Kind;
        internal Group Group;
        internal Func<ConfigEntryBase> Entry;
        /// <summary>A toggle's two words: the value when on, and when off.</summary>
        internal string OnWord = On, OffWord = Off;
        /// <summary>A number row's values, in order, and how one is written; from this number up, marked experimental.</summary>
        internal float[] Numbers;
        internal string Format;
        internal float ExperimentalFrom;
        /// <summary>A list row's values, in order, and their words.</summary>
        internal object[] Choices;
        internal string[] ChoiceWords;
        /// <summary>Where the row is built: the main menu's page, and a pause menu's page (the lobby's ESC menu and a match's).</summary>
        internal bool InMenu = true, InPause = true;
        /// <summary>An action row's words while armed and once done.</summary>
        internal string ArmedWord, DoneWord;
        /// <summary>
        /// An action row's word where a value would be, the same whatever happens (the Nexus Mods build's
        /// Mod Updates), or null: the row then shows its label alone, as Restart Now and Reset do.
        /// </summary>
        internal string ValueWord;
        /// <summary>
        /// What an action row's second press does, or null for Restart Now's restart and Reset's reset
        /// (<see cref="SettingsTab"/>). A row with one writes nothing to the settings file.
        /// </summary>
        internal Action Act;
        /// <summary>Extra help lines for the value shown, in order, after the row's own.</summary>
        internal Func<object, List<Line>> Extras;
        /// <summary>Every line <see cref="Extras"/> can give, its blank filled with the widest number: for the test driver's fit check.</summary>
        internal Line[] CanShow;
        /// <summary>A save that fails puts the value back in memory too (Max Players: never half chosen).</summary>
        internal bool RevertOnFail;
        /// <summary>What else a change does, once it is written.</summary>
        internal Action<object> After;
        /// <summary>Whether the row shows now; built rows that do not are hidden and out of the pad's chain.</summary>
        internal Func<bool> Visible;
        /// <summary>
        /// The row comes and goes while the player is on the tab, so its room is kept from the start
        /// (<see cref="SettingsTabRoom"/>) and no other row changes its height when it comes.
        /// </summary>
        internal bool KeepsRoom;
    }

    /// <summary>The widest number a help line's blank holds (Max Players' top), for the fit check.</summary>
    internal const int Widest = 16;

    /// <summary>The rows, top to bottom.</summary>
    internal static readonly Row[] All =
    {
        new Row
        {
            // The previews' own setting: their entry on the main menu, and every preview with it. Off
            // hides the entry at once; on again, it is back at once if the previews were set up at this
            // start, else from the next start. Main menu only, as the previews are. Its key here is
            // ShowPreviews, the previews' own name for it: the file's key, Show, would say too little in
            // a log line.
            Key = "ShowPreviews", Label = PreviewsLabel, Help = PreviewsHelp,
            Kind = Kind.Toggle, Group = Group.JustForYou, Entry = () => Plugin.ShowPreviews,
            InPause = false, Extras = PreviewsExtras, CanShow = new[] { new Line(PreviewsLater) },
        },
        new Row
        {
            Key = "ShowUnmoddedLobbies", Label = LobbySearchLabel, Help = LobbySearchHelp,
            Kind = Kind.NamedToggle, Group = Group.JustForYou, Entry = () => Plugin.ShowUnmoddedLobbies,
            OnWord = PlainLobbies, OffWord = ModdedLobbies,
        },
        new Row
        {
            Key = "EmoteCooldownSeconds", Label = EmoteLabel, Help = EmoteHelp,
            Kind = Kind.Numbers, Group = Group.JustForYou, Entry = () => Plugin.EmoteCooldownSeconds,
            Numbers = new[] { 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f, 12f, 15f, 20f, 30f, 45f, 60f }, Format = Seconds,
        },
        new Row
        {
            // The custom maps, this player's own: hidden until a map is installed (Maps.MapApi.RowsShown),
            // so with none the tab is as it was. The file's keys are [Maps] Enabled, Effects and Music.
            Key = "CustomMaps", Label = Maps.MapWords.CustomMapsLabel, Help = Maps.MapWords.CustomMapsHelp,
            Kind = Kind.Toggle, Group = Group.JustForYou, Entry = () => Plugin.CustomMaps,
            Visible = () => Maps.MapApi.RowsShown,
        },
        new Row
        {
            Key = "MapEffects", Label = Maps.MapWords.EffectsLabel, Help = Maps.MapWords.EffectsHelp,
            Kind = Kind.List, Group = Group.JustForYou, Entry = () => Plugin.MapEffectsLevel,
            Choices = new object[] { Maps.MapEffects.Auto, Maps.MapEffects.Low, Maps.MapEffects.Full },
            ChoiceWords = new[] { Maps.MapWords.Auto, Maps.MapWords.Low, Maps.MapWords.Full },
            Visible = () => Maps.MapApi.RowsShown,
        },
        new Row
        {
            Key = "MapMusic", Label = Maps.MapWords.MusicLabel, Help = Maps.MapWords.MusicHelp,
            Kind = Kind.Toggle, Group = Group.JustForYou, Entry = () => Plugin.MapMusic,
            Visible = () => Maps.MapApi.RowsShown,
        },
#if NEXUS
        new Row
        {
            // The Nexus Mods build has no updater: this row only says so and, pressed twice, opens the
            // GitHub releases page in the player's browser (a test copy only logs it, NexusNote.Open).
            // On every page, as the GitHub build's Mod Updates is, and with this player's own rows:
            // it is about this copy of the mod, and takes effect at no restart.
            Key = "UpdatesLink", Label = UpdatesLabel, Help = LinkHelp, ValueWord = NotHere,
            Kind = Kind.Action, Group = Group.JustForYou, ArmedWord = LinkAgain, DoneWord = LinkDone,
            Act = () => NexusNote.Open("Mod Updates on the FULLY LOADED tab"),
        },
#endif
        new Row
        {
            Key = "AllowBots", Label = AllowBotsLabel, Help = AllowBotsHelp,
            Kind = Kind.Toggle, Group = Group.WhenYouHost, Entry = () => Plugin.AllowBots,
        },
        new Row
        {
            Key = "AutoReadyJoiners", Label = AutoReadyLabel, Help = AutoReadyHelp,
            Kind = Kind.Toggle, Group = Group.WhenYouHost, Entry = () => Plugin.AutoReadyJoiners,
        },
        new Row
        {
            // Not built when the fair-play checks did not bind their setting.
            Key = "KickCheaters", Label = KickLabel, Help = KickHelp,
            Kind = Kind.Toggle, Group = Group.WhenYouHost, Entry = () => Fair.KickCheaters,
        },
        new Row
        {
            Key = "MaxPlayers", Label = MaxPlayersLabel, Help = MaxPlayersHelp,
            Kind = Kind.Numbers, Group = Group.AfterRestart, Entry = () => Plugin.MaxPlayers,
            Numbers = new[] { 4f, 5f, 6f, 7f, 8f, 9f, 10f, 11f, 12f, 13f, 14f, 15f, 16f }, ExperimentalFrom = 9f,
            InPause = false, RevertOnFail = true, Extras = MaxPlayersExtras,
            CanShow = new[] { new Line(MaxKeeps, Widest), new Line(MaxExperimental), new Line(MaxBelowFour), new Line(MaxHeld) },
        },
        new Row
        {
            Key = "Restart", Label = RestartLabel, Help = RestartHelp, HelpArg = () => Limits.Chosen,
            Kind = Kind.Action, Group = Group.AfterRestart, InPause = false,
            ArmedWord = RestartAgain, DoneWord = Restarting, Visible = () => Limits.Pending, KeepsRoom = true,
#if !NEXUS
            Extras = _ => Lines(AutoUpdate.Waiting ? new Line(UpdateWaiting) : default),
            CanShow = new[] { new Line(UpdateWaiting) },
#endif
        },
#if !NEXUS
        new Row
        {
            Key = "Updates", Label = UpdatesLabel, Help = UpdatesHelp,
            Kind = Kind.List, Group = Group.AfterRestart, Entry = () => Plugin.Updates,
            Choices = new object[] { UpdateMode.Ask, UpdateMode.Automatic, UpdateMode.Off },
            ChoiceWords = new[] { Ask, Automatic, Off },
            After = UpdatesChanged,
        },
#endif
        new Row
        {
            Key = "Reset", Label = ResetLabel, Help = ResetHelp,
            Kind = Kind.Action, Group = Group.None, ArmedWord = ResetAgain, DoneWord = ResetDone,
        },
    };

    private static List<Line> Lines(params Line[] lines)
    {
        var list = new List<Line>();
        foreach (var line in lines) if (line.Key != null) list.Add(line);
        return list;
    }

    /// <summary>
    /// On, when the previews were not set up at this start (<see cref="PreviewHub.Installed"/>): they set
    /// themselves up at load only when their setting is on, so their entry comes back only at the next
    /// start. Off needs no line: it goes at once.
    /// </summary>
    private static List<Line> PreviewsExtras(object value) =>
        Lines(value is bool on && on && !PreviewHub.Installed ? new Line(PreviewsLater) : default);

    private static List<Line> MaxPlayersExtras(object value)
    {
        var list = new List<Line>();
        if (Limits.Pending) list.Add(new Line(MaxKeeps, Limits.Running));
        if (Number(value, out float n))
        {
            if (n >= 9f) list.Add(new Line(MaxExperimental));
            else if (n < Limits.VanillaPlayers) list.Add(new Line(MaxBelowFour));
        }
        if (FeatureHealth.Clamped) list.Add(new Line(MaxHeld));
        return list;
    }

#if !NEXUS
    /// <summary>Off chosen while the update window offers an update: the window's own "Not now" with "Don't check" ticked.</summary>
    private static void UpdatesChanged(object value)
    {
        if (value is UpdateMode mode && mode == UpdateMode.Off && AutoUpdate.Current == AutoUpdate.Stage.Asking)
            AutoUpdate.Decline(UpdateMode.Off);
    }
#endif

    /// <summary>The row a test names, by key, any case.</summary>
    internal static Row Find(string key)
    {
        foreach (var row in All)
            if (string.Equals(row.Key, key, StringComparison.OrdinalIgnoreCase)) return row;
        return null;
    }

    // ------------------------------------------------------------------ values

    /// <summary>A setting's value as the log writes it: True/False, numbers in the invariant culture.</summary>
    internal static string Show(object value) => value switch
    {
        null => "none",
        bool b => b ? "True" : "False",
        float f => f.ToString("0.###", CultureInfo.InvariantCulture),
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    /// <summary>A number setting's value, whatever its type.</summary>
    internal static bool Number(object value, out float n)
    {
        switch (value)
        {
            case float f: n = f; return true;
            case int i: n = i; return true;
            case double d: n = (float)d; return true;
            default: n = 0f; return false;
        }
    }

    /// <summary>A number in the setting's own type: Max Players is whole.</summary>
    internal static object Typed(ConfigEntryBase entry, float n) =>
        entry != null && entry.SettingType == typeof(int) ? (object)(int)Math.Round(n) : n;

    /// <summary>The words a row's value shows. No arrows: the game's own views draw those.</summary>
    internal static string ValueWords(Row row, object value)
    {
        switch (row.Kind)
        {
            case Kind.Toggle:
            case Kind.NamedToggle:
                return Words.T(value is bool on && on ? row.OnWord : row.OffWord);
            case Kind.Numbers:
                if (!Number(value, out float n)) return Show(value);
                string number = n.ToString("0.###", CultureInfo.InvariantCulture);
                if (row.ExperimentalFrom > 0f && n >= row.ExperimentalFrom) return Words.F(Experimental, number);
                return row.Format != null ? Words.F(row.Format, number) : number;
            case Kind.List:
                int at = ChoiceIndex(row, value);
                return at >= 0 ? Words.T(row.ChoiceWords[at]) : Show(value);
            default:
                return Show(value);
        }
    }

    internal static int ChoiceIndex(Row row, object value)
    {
        if (row.Choices == null) return -1;
        for (int i = 0; i < row.Choices.Length; i++)
            if (Equals(row.Choices[i], value)) return i;
        return -1;
    }

    /// <summary>A list's next value one step along, wrapping at both ends.</summary>
    internal static object NextChoice(Row row, object value, int direction)
    {
        int n = row.Choices.Length, at = ChoiceIndex(row, value);
        if (at < 0) return row.Choices[0];
        return row.Choices[((at + Math.Sign(direction)) % n + n) % n];
    }

    /// <summary>
    /// The next number one step along: the list's neighbour, held at both ends. A value the file holds
    /// that is not on the list steps to the list's nearest value in that direction.
    /// </summary>
    internal static float Step(Row row, float now, int direction)
    {
        var list = row.Numbers;
        int at = IndexOf(list, now);
        if (at >= 0) return list[Math.Max(0, Math.Min(list.Length - 1, at + Math.Sign(direction)))];
        if (direction > 0) { foreach (float v in list) if (v > now) return v; }
        else { for (int i = list.Length - 1; i >= 0; i--) if (list[i] < now) return list[i]; }
        return now;
    }

    /// <summary>Whether a number row cannot step further that way: its arrow there does nothing.</summary>
    internal static bool AtEnd(Row row, float now, int direction) => Math.Abs(Step(row, now, direction) - now) < 0.0001f;

    private static int IndexOf(float[] list, float value)
    {
        for (int i = 0; i < list.Length; i++)
            if (Math.Abs(list[i] - value) < 0.0001f) return i;
        return -1;
    }

    /// <summary>A value the test driver names (on, off, modded, without, a number, ask, automatic), in the setting's own type; null if not one of the row's.</summary>
    internal static object Parse(Row row, ConfigEntryBase entry, string said)
    {
        said = (said ?? "").Trim().ToLowerInvariant();
        switch (row.Kind)
        {
            case Kind.Toggle:
                return said == "on" ? true : said == "off" ? false : null;
            case Kind.NamedToggle:
                return said == "without" || said == "on" ? true : said == "modded" || said == "off" ? false : null;
            case Kind.Numbers:
                return float.TryParse(said, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? Typed(entry, n) : null;
            case Kind.List:
                foreach (var choice in row.Choices)
                    if (string.Equals(choice.ToString(), said, StringComparison.OrdinalIgnoreCase)) return choice;
                return null;
            default:
                return null;
        }
    }

    // ------------------------------------------------------------------ help

    /// <summary>
    /// The row's help and its extra lines, in order: the help area shows the first two. A save that
    /// just failed comes straight after the row's own line, ahead of every extra line, because it is
    /// the one that says why the press seemed to do nothing. Max Players names the number it stays
    /// at: the value the row shows again (<paramref name="value"/>, already put back), which is not
    /// always the number this game runs with.
    /// </summary>
    internal static List<Line> HelpLines(Row row, object value, bool saveFailed)
    {
        var lines = new List<Line> { new Line(row.Help, row.HelpArg != null ? row.HelpArg() : null) };
        if (saveFailed) lines.Add(FailedLine(row, value ?? Limits.Chosen));
        if (row.Extras != null)
        {
            try { lines.AddRange(row.Extras(value)); }
            catch { /* the row's own line */ }
        }
        return lines;
    }

    private static Line FailedLine(Row row, object stays) =>
        row.RevertOnFail ? new Line(MaxSaveFailed, stays) : new Line(SaveFailed);

    /// <summary>A row that writes the settings file, so a failed save can show under it: every row but Restart Now and an action of a row's own.</summary>
    private static bool Saves(Row row) => row.Key != "Restart" && row.Act == null;

    /// <summary>
    /// For the test driver's fit check: every help the row can show, as the help area puts it. Its own
    /// line alone, after a failed save, and with each line in <see cref="Row.CanShow"/>; a blank holds
    /// the widest number.
    /// </summary>
    internal static List<List<Line>> EveryHelp(Row row)
    {
        var own = new Line(row.Help, row.HelpArg != null ? (object)Widest : null);
        var all = new List<List<Line>> { new() { own } };
        if (Saves(row)) all.Add(new() { own, FailedLine(row, Widest) });
        if (row.CanShow != null)
            foreach (var line in row.CanShow) all.Add(new() { own, line });
        return all;
    }

    // ------------------------------------------------------------------ writing

    /// <summary>
    /// One row's change, written to its setting at once (BepInEx saves the whole file), with one
    /// value-only line in the log. A save that throws keeps the value in memory, so the running game
    /// stays consistent, and says so: a later save that works writes it too. Max Players instead goes
    /// back to what it was, so a restart is never offered for a number the file does not hold.
    /// </summary>
    internal static bool Write(Row row, object value, string from)
    {
        var entry = row.Entry != null ? row.Entry() : null;
        if (entry == null)
        {
            Plugin.Log.LogWarning($"[settings] {row.Key}: no setting behind this row - nothing written");
            return false;
        }

        object before = entry.BoxedValue;
        string was = Show(before);
        try
        {
            entry.BoxedValue = value;
            Plugin.Log.LogInfo($"[settings] {row.Key}: {was} -> {Show(entry.BoxedValue)} ({from})");
        }
        catch (Exception e)
        {
            if (!row.RevertOnFail)
            {
                Plugin.Log.LogWarning($"[settings] {row.Key}: {was} -> {Show(value)} could not be saved to the settings file " +
                                      $"({e.GetType().Name}) - used until the game closes");
                return false;
            }
            var file = entry.ConfigFile;
            bool saving = file.SaveOnConfigSet;
            try
            {
                file.SaveOnConfigSet = false;
                entry.BoxedValue = before;
            }
            catch { /* what memory holds */ }
            finally { file.SaveOnConfigSet = saving; }
            Plugin.Log.LogWarning($"[settings] {row.Key}: {Show(value)} could not be saved to the settings file ({e.GetType().Name}) - " +
                                  $"it stays {Show(entry.BoxedValue)}");
            return false;
        }

        try { row.After?.Invoke(entry.BoxedValue); }
        catch (Exception e) { Plugin.Log.LogWarning($"[settings] {row.Key}: after the change: {e.GetType().Name}"); }
        return true;
    }

    /// <summary>
    /// Reset These Settings, pressed twice: every row on this page back to its default, in one save of
    /// the file. Max Players only at the main menu (<paramref name="paused"/> is the lobby's or a
    /// match's page), Mod Updates only in the GitHub build. False if the save failed, which changes
    /// nothing on the disk.
    /// </summary>
    internal static bool Reset(bool paused, out int count)
    {
        count = 0;
        ConfigFile file = null;
        bool saving = true;
        try
        {
            foreach (var row in All)
            {
                if (row.Kind == Kind.Action || !(paused ? row.InPause : row.InMenu)) continue;
                var entry = row.Entry != null ? row.Entry() : null;
                if (entry == null) continue;
                if (file == null)
                {
                    file = entry.ConfigFile;
                    saving = file.SaveOnConfigSet;
                    file.SaveOnConfigSet = false;
                }
                object before = entry.BoxedValue;
                entry.BoxedValue = entry.DefaultValue;
                count++;
                if (!Equals(before, entry.BoxedValue))
                    Plugin.Log.LogInfo($"[settings] {row.Key}: {Show(before)} -> {Show(entry.BoxedValue)} (Reset These Settings)");
            }
            file?.Save();
            Plugin.Log.LogInfo($"[settings] reset: {count} row(s) on this page back to their defaults, in one save");
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"[settings] reset: the settings file could not be saved ({e.GetType().Name}) - used until the game closes");
            return false;
        }
        finally
        {
            if (file != null) file.SaveOnConfigSet = saving;
        }
    }
}
