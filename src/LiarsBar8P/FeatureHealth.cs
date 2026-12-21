using System;
using System.Collections.Generic;
using System.Text;
using Mirror;

namespace LiarsBar8P;

/// <summary>
/// The features a player can name, one line each in the health table (<see cref="FeatureHealth"/>).
/// The numbers travel in the channel's hello, one bit each (<see cref="ModNet"/>): add new ones
/// at the end, below 32, and never renumber.
/// </summary>
internal enum Feature
{
    /// <summary>Diagnostics, developer tools and the test harness: kept in the table, never named to a player.</summary>
    None = 0,

    /// <summary>The core: everything a table above four needs. Without all of it, tables stay at four.</summary>
    Seats = 1,
    Ranked = 2,
    Updates = 3,
    Tag = 4,
    Versions = 5,
    Matchmaking = 6,
    QuickJoin = 7,
    LobbyId = 8,
    Bots = 9,
    Rules = 10,
    Awards = 11,
    Board = 12,
    SeatCams = 13,
    Aim = 14,
    Emotes = 15,
    BlockList = 16,
    AutoReady = 17,
    HiddenHands = 18,
    FairPlay = 19,
    BigTables = 20,
    Deck2 = 21,
    Wide = 22,
    BugReport = 23,
    Practice = 24,
    Settings = 25,
    /// <summary>The custom maps (Maps/): cosmetic, never core, so a failure never holds tables to four.</summary>
    Maps = 26,
}

/// <summary>
/// What went on at load and what did not, feature by feature, so a game update that renames
/// something costs that feature, says so, and never leaves half of it on offer.
///
/// Every patch and load step in <c>Plugin.Load</c> reports here with the feature it belongs to,
/// and whether the feature can run without it. A feature is <b>off</b> when a piece it needs fails,
/// or when every piece it has fails; it is <b>in part</b> when only pieces it can do without fail,
/// which the feature's own code already steps round (one house rule, the bots of one table). An off
/// feature does not offer itself: each asks <see cref="On"/> before it does (ADD BOT, the rule
/// arrows, Quick Join, the seat cameras and the rest).
///
/// <b>The core.</b> The pieces a table above four needs (<see cref="Feature.Seats"/>): the caps,
/// joining, seating, the podiums, the seat ring, the roster, the deal and the deck, turn order.
/// If any of them fails, this copy holds every table to four for the session (<see cref="Clamped"/>,
/// read by <see cref="Limits.Max"/>): it neither hosts nor joins a bigger one, and says so on the
/// main menu and on the tag. A failure anywhere else never does this. The rewrites of compiled code
/// (turn order, the deal arrays, the deck size) throw nothing when an update has recompiled what
/// they look for, so each also names every routine it left as shipped, and each of those counts as
/// a failed piece of the core on its own (<c>TurnOrderFix.Missed</c> and the others).
///
/// <b>A table agrees.</b> Each copy at a table runs the same build, but not always on the same
/// game: on the day of a game update some players have it and some do not. So each client's hello
/// on the channel carries the features that are off on it, and the host runs a feature that
/// changes the table or sends on the channel only where no copy has it off (<see cref="AtTable"/>):
/// bots, house rules, awards, the Tab board. A hello can only ever take one of those away. Hidden
/// cards and bullets are not among them: the host does all the hiding, so its own copy alone
/// decides, and nothing a hello says turns hiding off (<c>Fair.HideHands</c>). A copy whose
/// channel itself failed cannot say, and counts as healthy; a copy held to four leaves a lobby
/// above four the moment Steam lets it in (<c>Matchmaking.LeaveOtherBuilds</c>).
///
/// The main menu shows one line when anything is off (<see cref="MenuLine"/>), the bug report
/// lists the whole table (<see cref="Write"/>), and the log says it once at the end of the load.
///
/// <b>Developer test switch.</b> <c>LIARSBAR8P_FAIL</c>, and <c>LIARSBAR8P_FAIL_ROLE</c> for one
/// copy of the loopback harness (<c>LIARSBAR8P_FAIL_C2</c>), list features by name (<c>Bots</c>,
/// <c>Seats</c>) or pieces by their label, split by ';'. Each one named fails at load exactly as a
/// renamed method would: its patch is not applied. One routine of a rewrite is named by its label
/// in the table (<c>turn order: GiveTurn</c>) and is then left as shipped, as a recompiled one
/// would be. Honoured only beside <c>LIARSBAR8P_DEV</c>,
/// which only the test kit sets, never from the config file, so a player's copy never has it.
/// </summary>
internal static class FeatureHealth
{
    // ------------------------------------------------------------------ every word a player sees

    private const string OneOff = "FULLY LOADED: {0} feature is off on this game version: {1}";
    private const string ManyOff = "FULLY LOADED: {0} features are off on this game version: {1}";
    private const string InPart = "{0} (in part)";
    private const string AndMore = "and {0} more";
    private const string Joiner = ", ";

    /// <summary>What a player calls each feature, in the order the line names them.</summary>
    private static readonly Dictionary<Feature, string> Names = new()
    {
        { Feature.Seats,       "tables above four" },
        { Feature.Ranked,      "the ranked block" },
        { Feature.Updates,     "the update check" },
        { Feature.Tag,         "the version tag" },
        { Feature.Versions,    "the version check" },
        { Feature.Matchmaking, "the lobby list" },
        { Feature.QuickJoin,   "Quick Join" },
        { Feature.LobbyId,     "the lobby ID box" },
        { Feature.Bots,        "bots" },
        { Feature.Rules,       "house rules" },
        { Feature.Awards,      "awards" },
        { Feature.Board,       "the Tab board" },
        { Feature.SeatCams,    "seat cameras" },
        { Feature.Aim,         "aiming help" },
        { Feature.Emotes,      "emotes" },
        { Feature.BlockList,   "the block list" },
        { Feature.AutoReady,   "auto-ready" },
        { Feature.HiddenHands, "hidden cards and bullets" },
        { Feature.FairPlay,    "fair play checks" },
        { Feature.BigTables,   "big-table fixes" },
        { Feature.Deck2,       "Liar's Deck 2" },
        { Feature.Wide,        "ultrawide screens" },
        { Feature.BugReport,   "Save Bug Report" },
        { Feature.Practice,    "hosting with bots" },
        { Feature.Settings,    SettingsName },
        { Feature.Maps,        LiarsBar8P.Maps.MapWords.FeatureName },
    };

    /// <summary>The settings tab's name in the menu line, also checked by the tab's word test.</summary>
    internal const string SettingsName = "the settings tab";

    /// <summary>A feature that cannot run while another is off: Quick Join goes through the lobby list's pool.</summary>
    private static readonly Dictionary<Feature, Feature> Needs = new()
    {
        { Feature.QuickJoin, Feature.Matchmaking },
        { Feature.Practice, Feature.Bots },
    };

    /// <summary>How many features the menu line names before it counts the rest.</summary>
    private const int MostNamed = 4;

    private const string FailVariable = "LIARSBAR8P_FAIL";

    private sealed class Piece
    {
        internal Feature Feature;
        internal string Label;
        internal bool Needed, Ok, OnPurpose;
    }

    private static readonly List<Piece> _pieces = new();
    private static HashSet<string> _failWanted;
    private static uint _off, _partly, _onPurpose;
    private static string _line;
    private static int _lineFor = -1;

    // ------------------------------------------------------------------ from Plugin.Load

    /// <summary>
    /// Developer test switch: should this piece fail on purpose? True when the switch names its
    /// feature or its label. Only beside the harness's own developer switch.
    /// </summary>
    internal static bool FailsOnPurpose(Feature feature, string label)
    {
        var wanted = Wanted();
        if (wanted.Count == 0) return false;
        return (feature != Feature.None && wanted.Contains(feature.ToString())) || wanted.Contains(label ?? "");
    }

    /// <summary>One piece of the load, as it went. <paramref name="needed"/>: the feature cannot run without it.</summary>
    internal static void Report(Feature feature, string label, bool ok, bool needed = true, bool onPurpose = false)
    {
        try
        {
            _pieces.Add(new Piece { Feature = feature, Label = label, Needed = needed, Ok = ok, OnPurpose = onPurpose });
            Settle();
        }
        catch { /* never in the way of the load */ }
    }

    /// <summary>
    /// A feature that went on at load and failed later, at run time: every piece of it is marked
    /// failed, so it reads off, never "in part" (<see cref="Report"/> only ever adds a piece). Used by
    /// the settings tab when a screen's build or upkeep fails: the menu line then names it, and every
    /// pointer to it goes back to today's words.
    /// </summary>
    internal static void Withdraw(Feature feature, string why)
    {
        try
        {
            bool any = false;
            foreach (var p in _pieces)
                if (p.Feature == feature) { p.Ok = false; any = true; }
            if (!any) _pieces.Add(new Piece { Feature = feature, Label = $"{Name(feature)} (run time)", Needed = true, Ok = false });
            Plugin.Log.LogWarning($"[health] {Name(feature)} switched off at run time: {why}");
            Settle();
        }
        catch { /* never in the way of the game */ }
    }

    /// <summary>The end of the load: the state of every feature, once, in the log.</summary>
    internal static void Summarise()
    {
        try
        {
            Settle();
            var off = new List<string>();
            var part = new List<string>();
            foreach (var pair in Names)
            {
                if (!On(pair.Key)) off.Add(pair.Value);
                else if (!Whole(pair.Key)) part.Add(pair.Value);
            }

            int healthy = Names.Count - off.Count - part.Count;
            if (off.Count == 0 && part.Count == 0)
                Plugin.Log.LogInfo($"[health] all {Names.Count} features are on");
            else
                Plugin.Log.LogWarning($"[health] {healthy} of {Names.Count} features on" +
                                      (off.Count > 0 ? $"; off: {string.Join(", ", off)}" : "") +
                                      (part.Count > 0 ? $"; in part: {string.Join(", ", part)}" : ""));

            foreach (var p in _pieces)
                if (!p.Ok) Plugin.Log.LogWarning($"[health]   failed: {p.Label} ({Name(p.Feature)}{(p.Needed ? "" : ", can do without")}{(p.OnPurpose ? ", on purpose for a test" : "")})");

            if (Clamped)
                Plugin.Log.LogWarning($"[health] a piece of the core failed: tables are held to {Limits.VanillaPlayers} players this session " +
                                      $"(MaxPlayers {Configured} in the config is not used)");
            if (_onPurpose != 0)
                Plugin.Log.LogWarning($"[health] developer test: switched off on purpose: {NamesOf(_onPurpose)}");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[health] could not sum up the load: {e.Message}"); }
    }

    // ------------------------------------------------------------------ the answers

    /// <summary>The feature may offer itself on this copy. Diagnostics (<see cref="Feature.None"/>) always may.</summary>
    internal static bool On(Feature feature)
    {
        if (feature == Feature.None) return true;
        if ((_off & Bit(feature)) != 0) return false;
        return !Needs.TryGetValue(feature, out var needs) || On(needs);
    }

    /// <summary>Every piece of the feature went on.</summary>
    internal static bool Whole(Feature feature) => On(feature) && (_partly & Bit(feature)) == 0;

    /// <summary>
    /// The host may run the feature at the table it is serving: it is on here, and no copy that has
    /// said hello on the channel has it off. Anywhere but a host, the same as <see cref="On"/>.
    /// Hidden cards and bullets are always the same as <see cref="On"/>: the host's own.
    /// </summary>
    internal static bool AtTable(Feature feature)
    {
        if (!On(feature)) return false;
        if (feature == Feature.HiddenHands) return true;   // a hello never turns hiding off
        try
        {
            if (!NetworkServer.active) return true;
            return (ModNet.PeersOff & Bit(feature)) == 0;
        }
        catch { return false; }
    }

    /// <summary>A piece of the core failed: every table is held to four players this session.</summary>
    internal static bool Clamped => (_off & Bit(Feature.Seats)) != 0;

    /// <summary>The features off on this copy, one bit each, for the channel's hello.</summary>
    internal static uint OffMask => _off;

    /// <summary>The names of the features in a hello's mask, in English, for the log.</summary>
    internal static string NamesOf(uint mask)
    {
        var said = new List<string>();
        foreach (var pair in Names)
            if ((mask & Bit(pair.Key)) != 0) said.Add(pair.Value);
        return said.Count > 0 ? string.Join(", ", said) : "nothing";
    }

    /// <summary>
    /// The one line on the main menu when anything is off, in the game's language, or null. Plain
    /// words only: it holds nothing anybody else wrote.
    /// </summary>
    internal static string MenuLine
    {
        get
        {
            if (_lineFor == Words.Generation) return _line;
            _lineFor = Words.Generation;
            _line = Compose();
            return _line;
        }
    }

    private static string Compose()
    {
        var named = new List<string>();
        int count = 0;
        foreach (var pair in Names)
        {
            if (Whole(pair.Key)) continue;
            count++;
            if (named.Count >= MostNamed) continue;
            string name = Words.T(pair.Value);
            named.Add(On(pair.Key) ? Words.F(InPart, name) : name);
        }
        if (count == 0) return null;

        string list = string.Join(Words.T(Joiner), named);
        if (count > named.Count) list += " " + Words.F(AndMore, count - named.Count);
        return Words.N(OneOff, ManyOff, count, list);
    }

    /// <summary>The whole table, for the bug report's header: every feature, then every piece that failed.</summary>
    internal static void Write(StringBuilder sb)
    {
        int off = CountOff(), part = CountInPart();
        sb.AppendLine($"features: {Names.Count - off - part} on, {off} off, {part} in part" +
                      $"    tables held to {Limits.VanillaPlayers}: {(Clamped ? "yes" : "no")}" +
                      (_onPurpose != 0 ? "    (developer test: some switched off on purpose)" : ""));
        foreach (var pair in Names)
        {
            string state = !On(pair.Key) ? "OFF" : !Whole(pair.Key) ? "in part" : "on";
            sb.AppendLine($"  {state,-8} {pair.Value}{(pair.Key == Feature.Seats ? " (the core)" : "")}");
        }
        foreach (var p in _pieces)
            if (!p.Ok) sb.AppendLine($"  failed:  {p.Label}{(p.OnPurpose ? " (on purpose, developer test)" : "")}");

        try
        {
            if (NetworkServer.active && ModNet.PeersOff != 0)
                sb.AppendLine($"  off on another copy at this table: {NamesOf(ModNet.PeersOff)}");
        }
        catch { }
    }

    /// <summary>For the test driver: the state in one line.</summary>
    internal static string Describe() =>
        $"off={NamesOf(_off)} in part={NamesOf(_partly & ~_off)} clamped={Clamped} max={Limits.Max} " +
        $"on purpose={NamesOf(_onPurpose)} failed pieces={_pieces.FindAll(p => !p.Ok).Count} of {_pieces.Count}";

    // ------------------------------------------------------------------ working it out

    private static int CountOff()
    {
        int n = 0;
        foreach (var pair in Names) if (!On(pair.Key)) n++;
        return n;
    }

    private static int CountInPart()
    {
        int n = 0;
        foreach (var pair in Names) if (On(pair.Key) && !Whole(pair.Key)) n++;
        return n;
    }

    private static uint Bit(Feature feature) => feature > Feature.None && (int)feature < 32 ? 1u << (int)feature : 0u;

    private static string Name(Feature feature) => Names.TryGetValue(feature, out var name) ? name : "diagnostics";

    private static int Configured => Plugin.MaxPlayers != null ? Plugin.MaxPlayers.Value : 8;

    /// <summary>Each feature's state from its pieces and the test switch, again after every report.</summary>
    private static void Settle()
    {
        Wanted();
        uint off = _onPurpose, partly = 0;
        var any = new Dictionary<Feature, (int Pieces, int Failed)>();
        foreach (var p in _pieces)
        {
            if (p.Feature == Feature.None) continue;
            any.TryGetValue(p.Feature, out var seen);
            any[p.Feature] = (seen.Pieces + 1, seen.Failed + (p.Ok ? 0 : 1));
            if (p.Ok) continue;
            if (p.Needed) off |= Bit(p.Feature);
            else partly |= Bit(p.Feature);
        }
        foreach (var pair in any)
            if (pair.Value.Pieces > 0 && pair.Value.Failed == pair.Value.Pieces) off |= Bit(pair.Key);

        _off = off;
        _partly = partly;
        _lineFor = -1;
    }

    /// <summary>The test switch's list, read once. Empty unless the harness's developer switch is on.</summary>
    private static HashSet<string> Wanted()
    {
        if (_failWanted != null) return _failWanted;
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Dev.FromHarness)
            {
                Add(wanted, Environment.GetEnvironmentVariable(FailVariable));
                string role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE");
                if (!string.IsNullOrEmpty(role)) Add(wanted, Environment.GetEnvironmentVariable(FailVariable + "_" + role.ToUpperInvariant()));
            }
        }
        catch { }

        foreach (var pair in Names)
            if (wanted.Contains(pair.Key.ToString())) _onPurpose |= Bit(pair.Key);
        if (wanted.Count > 0)
            Plugin.Log.LogWarning($"[health] developer test switch {FailVariable}: failing on purpose: {string.Join("; ", wanted)}");

        _failWanted = wanted;
        return wanted;
    }

    private static void Add(HashSet<string> into, string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        foreach (string part in raw.Split(';'))
            if (!string.IsNullOrWhiteSpace(part)) into.Add(part.Trim());
    }
}
