using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace LiarsBar8P.Maps;

// The custom maps' shared surface (design §1.16, §9 task 5). Every file outside Maps/ that needs the
// maps calls only what is declared here, so the shared files (Plugin, FeatureHealth, ModNet, ModTicker,
// the driver, Matchmaking, Loopback, the settings rows, words.tsv) are edited once and never again.
//
// Each class below is partial. Its other half lives in the file that owns it and fills the
// "...Part" methods: MapRegistry.cs (task maps:registry), MapLoader.cs (maps:loader), MapSync.cs
// (maps:sync), MapPicker.cs (maps:picker), MapTest.cs (maps:testkit). A Part method nobody has filled
// yet is compiled out by C#, so this file on its own is a complete build where every answer is "no maps":
// nothing is listed, nothing is picked, nothing loads, nothing holds the start and no row shows.
// The spike's dev-only loader (MapSpike.cs) is separate and stays as it is.

/// <summary>The cfg's <c>[Maps] Effects</c> and the MAP EFFECTS row: how much a map moves and lights.</summary>
internal enum MapEffects
{
    /// <summary>Follows the game's graphics quality (MapTiers).</summary>
    Auto = 0,
    /// <summary>Fewer particles, moving parts and lights: what the map keeps in its tier groups is off (MapTiers).</summary>
    Low = 1,
    /// <summary>Everything the map has.</summary>
    Full = 2,
}

/// <summary>Names, gates and the one install step every map part goes on through.</summary>
internal static class MapApi
{
    /// <summary>Every log line of the maps starts with this.</summary>
    internal const string Tag = "[maps]";

    /// <summary>The picks that are not maps (design §1.3: reserved IDs).</summary>
    internal const string StockId = "stock";
    internal const string RandomId = "random";

    internal const int MaxIdLength = 32;

    /// <summary>The maps folder under BepInEx/plugins, and the index in it.</summary>
    internal const string FolderName = "LiarsBar8P.Maps";
    internal const string IndexName = "maps.json";

    /// <summary>The Steam lobby key the host publishes the map under (design §2.3).</summary>
    internal const string LobbyKey = "lb8p_map";

    /// <summary>The loopback harness's map for this run: an ID, stock or random. LIARSBAR8P_MAP stays the game's bar.</summary>
    internal const string HarnessVariable = "LIARSBAR8P_CUSTOMMAP";

    /// <summary>
    /// A map ID: <c>[a-z0-9_]{1,32}</c>, never <c>stock</c> or <c>random</c>. One that starts with
    /// '_' is a developer map (<c>_spike</c>) and passes only with <paramref name="dev"/>.
    /// </summary>
    internal static bool IsMapId(string id, bool dev)
    {
        if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;
        if (id == StockId || id == RandomId) return false;
        if (id[0] == '_' && !dev) return false;
        foreach (char c in id)
            if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
        return true;
    }

    /// <summary>The player's CUSTOM MAPS setting. Off (or not bound): this copy always shows the game's own bar.</summary>
    internal static bool Enabled => Plugin.CustomMaps != null && Plugin.CustomMaps.Value;

    /// <summary>The player's MAP EFFECTS setting.</summary>
    internal static MapEffects Effects => Plugin.MapEffectsLevel != null ? Plugin.MapEffectsLevel.Value : MapEffects.Auto;

    /// <summary>
    /// The two rows on the FULLY LOADED tab show only once there is a map to pick: with none
    /// installed the tab is v3.3.1's. Called by the tab every refresh, so it must stay cheap.
    /// </summary>
    internal static bool RowsShown
    {
        get
        {
            try { return MapRegistry.Count > 0; }
            catch { return false; }
        }
    }

    /// <summary>
    /// From <c>Plugin.Load</c>, one step for the whole framework (<see cref="Feature.Maps"/>).
    /// <paramref name="apply"/> patches one class under <see cref="Feature.Maps"/>: (patch class,
    /// label, needed) and says whether it went on. A part that throws throws the step, and the
    /// feature is off for the session.
    /// </summary>
    internal static void Install(Func<Type, string, bool, bool> apply)
    {
        MapRegistry.Install(apply);
        MapLoader.Install(apply);
        MapSync.Install(apply);
        MapPicker.Install(apply);
        MapTest.Install(apply);
        Plugin.Log.LogInfo($"{Tag} framework ready: custom maps {(Enabled ? "on" : "off")}, effects {Effects}");
    }

    internal static void Log(string line) => Plugin.Log.LogInfo($"{Tag} {line}");
}

/// <summary>Every word a player sees from the maps. Each has a row in words.tsv; map names stay English.</summary>
internal static class MapWords
{
    // The lobby's MAP strip (design §3).
    internal const string Map = "MAP";
    internal const string Random = "RANDOM";
    internal const string RandomHelp = "A different map each match, shown when it starts.";
    internal const string EveryoneSees = "Everyone sees this map.";
    /// <summary>A count: <c>Words.N(OthersSeeBarOne, OthersSeeBarMany, n)</c>.</summary>
    internal const string OthersSeeBarOne = "{0} player will see the game's bar.";
    internal const string OthersSeeBarMany = "{0} players will see the game's bar.";
    /// <summary>For a guest: {0} is one of the reasons below, through <c>Words.T</c> first.</summary>
    internal const string YouSeeBar = "You will see the game's bar: {0}";

    // The reasons a copy shows the game's bar (design §2.4, §2.10, §1.4's refusals).
    internal const string NotInstalled = "not installed";
    internal const string OtherVersion = "a different version";
    internal const string MapsOff = "custom maps are off";
    internal const string CouldNotLoad = "it could not load";
    internal const string Damaged = "its files are damaged";
    internal const string NeedsNewer = "it needs a newer mod";
    internal const string NotChecked = "not checked on this game version";

    /// <summary>The host's Start is held a moment after a pick (Matchmaking's start hold).</summary>
    internal const string JustChanged = "The map just changed";

    // The FULLY LOADED tab's three rows (SettingsTabRows), in the tab's Title Case.
    internal const string CustomMapsLabel = "Custom Maps";
    internal const string CustomMapsHelp = "The maps a host can pick for a FULLY LOADED table. Off: you always see the game's own bars.";
    internal const string EffectsLabel = "Map Effects";
    internal const string EffectsHelp = "Auto follows the game's graphics quality. Low: fewer particles, moving parts and lights. Full: all.";
    internal const string MusicLabel = "Map Music";
    internal const string MusicHelp = "A custom map's own music, at the start and while you play. Off: the game's own music plays there.";
    internal const string Auto = "Auto";
    internal const string Low = "Low";
    internal const string Full = "Full";

    /// <summary>The feature's name in the main menu's health line (FeatureHealth).</summary>
    internal const string FeatureName = "custom maps";

    // The maps folder missing or not matching this version, at the first start (the DECISION at the
    // top of design.md: the maps ship in the main zip). The GitHub build offers the download; the
    // Nexus Mods build only says how to put them back. The updater's other words are its own.
    internal const string MissingTitle = "{0} - MAPS MISSING";
    internal const string MissingAsk = "The custom maps for v{0} are missing or out of date.\nDownload them now? About {1} MB.";
    internal const string MissingYes = "DOWNLOAD MAPS   (Y / A)";
    internal const string MissingProgress = "Downloading the maps... {0}%";
    internal const string MissingDone = "The maps are installed.";
    internal const string MissingFailed = "The maps could not be installed ({0})";
    internal const string MissingNexus = "The custom maps for v{0} are missing or out of date. Run install.bat from the Nexus Mods download again to put them back.";

    /// <summary>Every English key above, for a word-table check (each needs tr, ru and zh cells and the same blanks).</summary>
    internal static readonly string[] EveryWord =
    {
        Map, Random, RandomHelp, EveryoneSees, OthersSeeBarMany, YouSeeBar,
        NotInstalled, OtherVersion, MapsOff, CouldNotLoad, Damaged, NeedsNewer, NotChecked,
        JustChanged,
        CustomMapsLabel, CustomMapsHelp, EffectsLabel, EffectsHelp, MusicLabel, MusicHelp, Auto, Low, Full,
        FeatureName,
        MissingTitle, MissingAsk, MissingYes, MissingProgress, MissingDone, MissingFailed, MissingNexus,
    };
}

/// <summary>One map from the index. The registry's half (MapDefinition.cs) adds the rest of §1.3.</summary>
internal sealed partial class MapDefinition
{
    /// <summary>The map's ID, <c>[a-z0-9_]{1,32}</c>.</summary>
    internal string Id;
    /// <summary>Its name, English in every language.</summary>
    internal string Name;
    /// <summary>The def's version and every file's SHA-256, FNV-1a: what the sync sends.</summary>
    internal uint Hash;
    /// <summary>The base bar's scene name (<c>Game</c> for the Underground).</summary>
    internal string Base;
}

/// <summary>The installed maps (design §1.4). Filled by MapRegistry.cs.</summary>
internal static partial class MapRegistry
{
    /// <summary>How many maps this copy can show. Cheap: the settings tab reads it every refresh.</summary>
    internal static int Count
    {
        get
        {
            int count = 0;
            CountPart(ref count);
            return count;
        }
    }

    /// <summary>The map with this ID, or false and the reason a player is shown (one of <see cref="MapWords"/>'s reasons).</summary>
    internal static bool TryGet(string id, out MapDefinition def, out string why)
    {
        MapDefinition found = null;
        string said = MapWords.NotInstalled;
        if (!string.IsNullOrEmpty(id)) FindPart(id, ref found, ref said);
        def = found;
        why = found != null ? null : said;
        return found != null;
    }

    /// <summary>Every map this copy can show, in <c>maps.json</c> order: the picker's order after STOCK and RANDOM.</summary>
    internal static List<MapDefinition> All()
    {
        var list = new List<MapDefinition>();
        ListPart(list);
        return list;
    }

    /// <summary>Read the folder again (<c>map rescan</c>, and at the main menu).</summary>
    internal static void Rescan(string why) => RescanPart(why);

    /// <summary>The driver's <c>map list</c> line.</summary>
    internal static string Describe()
    {
        string said = null;
        DescribePart(ref said);
        return said ?? (Count == 0 ? "no maps installed" : $"{Count} map(s)");
    }

    internal static void Install(Func<Type, string, bool, bool> apply) => InstallPart(apply);

    /// <summary>Four times a second, from ModTicker: the scan at the main menu.</summary>
    internal static void Tick() => TickPart();

    static partial void CountPart(ref int count);
    static partial void FindPart(string id, ref MapDefinition def, ref string why);
    static partial void ListPart(List<MapDefinition> into);
    static partial void RescanPart(string why);
    static partial void DescribePart(ref string said);
    static partial void InstallPart(Func<Type, string, bool, bool> apply);
    static partial void TickPart();
}

/// <summary>The table's map, host to clients (design §2; template HouseRules). Filled by MapSync.cs.</summary>
internal static partial class MapSync
{
    /// <summary>How long Start is held after a pick (design §2.2).</summary>
    internal const float HoldSeconds = 5f;

    /// <summary>The host's choice: <c>stock</c>, <c>random</c> or a map's ID.</summary>
    internal static string Picked { get; private set; } = MapApi.StockId;

    /// <summary>What the table will play after the checks: <c>stock</c>, <c>random</c> before the lock, or an ID.</summary>
    internal static string Shown { get; private set; } = MapApi.StockId;

    /// <summary>This match's map, frozen at the lock; null when there is none.</summary>
    internal static string Live { get; private set; }

    /// <summary>Set by a pick: until then Start stays unlit.</summary>
    private static float _holdUntil;

    /// <summary>Start stays unlit for a moment after a pick. Read by the host's lobby upkeep, beside the house rules'.</summary>
    internal static bool Holding => _holdUntil > 0f && NetworkServer.active && Time.unscaledTime < _holdUntil;

    /// <summary>The gates of design §2.5, on host and client. Until MapSync.cs fills them: never, "not installed".</summary>
    internal static bool Allowed(out string why)
    {
        bool ok = false;
        string said = MapWords.NotInstalled;
        AllowedPart(ref ok, ref said);
        why = ok ? null : said;
        return ok;
    }

    /// <summary>The harness's pick (LIARSBAR8P_CUSTOMMAP, lower case): an ID, stock or random. Says what happened.</summary>
    internal static string HarnessPick(string id)
    {
        string said = "custom maps are not in this build yet: the game's bar stays";
        HarnessPickPart(id, ref said);
        return said;
    }

    internal static void Install(Func<Type, string, bool, bool> apply) => InstallPart(apply);

    /// <summary>Four times a second, from ModTicker: the session reset, the publish, the lock, the client's reads.</summary>
    internal static void Tick() => TickPart();

    static partial void AllowedPart(ref bool ok, ref string why);
    static partial void HarnessPickPart(string id, ref string said);
    static partial void InstallPart(Func<Type, string, bool, bool> apply);
    static partial void TickPart();
}

/// <summary>Loads the live map over its base bar and puts the bar back (design §1.5-§1.13). Filled by MapLoader.cs.</summary>
internal static partial class MapLoader
{
    /// <summary>The state machine's state, for logs and the driver: Idle until MapLoader.cs says otherwise.</summary>
    internal static string State
    {
        get
        {
            string state = "Idle";
            StatePart(ref state);
            return state;
        }
    }

    internal static void Install(Func<Type, string, bool, bool> apply) => InstallPart(apply);

    /// <summary>Every frame, from ModTicker (never in the Arena): the polled loads, the swap and the effects.</summary>
    internal static void Frame() => FramePart();

    /// <summary>Four times a second, from ModTicker: the pre-open in the lobby, the timeouts, the tier re-check.</summary>
    internal static void Tick() => TickPart();

    static partial void StatePart(ref string state);
    static partial void InstallPart(Func<Type, string, bool, bool> apply);
    static partial void FramePart();
    static partial void TickPart();
}

/// <summary>The lobby's MAP strip and the thumbnail over the game's bar video (design §3). Filled by MapPicker.cs.</summary>
internal static partial class MapPicker
{
    internal static void Install(Func<Type, string, bool, bool> apply) => InstallPart(apply);

    /// <summary>Four times a second, from ModTicker: the strip's words and arrows.</summary>
    internal static void Tick() => TickPart();

    static partial void InstallPart(Func<Type, string, bool, bool> apply);
    static partial void TickPart();
}

/// <summary>The driver's <c>map ...</c> lines (design §6.1). Filled by MapTest.cs; <c>list</c> and <c>state</c> work from here.</summary>
internal static partial class MapTest
{
    internal static void Install(Func<Type, string, bool, bool> apply) => InstallPart(apply);

    /// <summary>One "map ..." drive line (test harness only: the driver refuses it elsewhere).</summary>
    internal static void Run(string rest)
    {
        string line = (rest ?? "").Trim();
        bool handled = false;
        RunPart(line, ref handled);
        if (handled) return;

        int space = line.IndexOf(' ');
        string word = space < 0 ? line : line.Substring(0, space);
        switch (word)
        {
            case "list":
                MapApi.Log($"map list: {MapRegistry.Describe()}");
                break;
            case "state":
                MapApi.Log($"map state: picked {MapSync.Picked}, shown {MapSync.Shown}, live {MapSync.Live ?? "none"}, " +
                           $"loader {MapLoader.State}, holding {MapSync.Holding}, custom maps {(MapApi.Enabled ? "on" : "off")}, " +
                           $"effects {MapApi.Effects}, feature {(FeatureHealth.On(Feature.Maps) ? "on" : "off")}, maps {MapRegistry.Count}");
                break;
            default:
                MapApi.Log($"map: '{line}' is not a map command here; this build knows: list, state");
                break;
        }
    }

    static partial void InstallPart(Func<Type, string, bool, bool> apply);
    static partial void RunPart(string line, ref bool handled);
}
