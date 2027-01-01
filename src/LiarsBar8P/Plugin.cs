using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace LiarsBar8P;

[BepInPlugin(Guid, "Liar's Bar 8 Players", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "liarsbar.eightplayers";
    public const string Version = "4.1.1";

    /// <summary>
    /// The mod's name as players see it, and the one place it is written. Only words on screen
    /// use it. The plugin id, the file names, the lobby keys and the name in the attribute above
    /// keep the old ones on purpose: installs, settings, the updater and the lobby pool all find
    /// the mod by those, and nobody sees them.
    /// </summary>
    public const string DisplayName = "Fully Loaded";

    /// <summary>With the game's name in front, for headings that have to stand alone.</summary>
    public const string FullName = "Liar's Bar: " + DisplayName;

    /// <summary>The name in capitals, the way the tag and the lobby rows show it.</summary>
    internal static readonly string TagName = DisplayName.ToUpperInvariant();

    /// <summary>The full name in capitals, for the headings of the mod's windows.</summary>
    internal static readonly string TitleName = FullName.ToUpperInvariant();

    /// <summary>
    /// Where a friend gets the mod, as players are told it: the invite a player copies and the
    /// line a turned-away friend reads. The Nexus Mods build names its own page there.
    /// </summary>
#if NEXUS
    internal const string Page = "nexusmods.com/liarsbar/mods/31";
#else
    internal const string Page = "github.com/dracbat/liarsbar-8p";
#endif

    public new static ManualLogSource Log;
    public static ConfigEntry<int> MaxPlayers;
    public static ConfigEntry<bool> AutoReadyJoiners;
    public static ConfigEntry<UpdateMode> Updates;
    public static ConfigEntry<float> EmoteCooldownSeconds;
    public static ConfigEntry<bool> ShowUnmoddedLobbies;
    public static ConfigEntry<bool> AllowBots;
    public static ConfigEntry<bool> ShowPreviews;
    public static ConfigEntry<bool> CustomMaps;
    internal static ConfigEntry<Maps.MapEffects> MapEffectsLevel;
    internal static ConfigEntry<bool> MapOpeningShot;
    internal static ConfigEntry<bool> MapMusic;
    public static ConfigEntry<bool> FullyLoaded;
    public static ConfigEntry<string> ChangelogShownFor;
    public static ConfigEntry<bool> Verbose;
    public static ConfigEntry<bool> DiagAutoHost;
    public static ConfigEntry<bool> DiagSoloStart;
    public static ConfigEntry<bool> DiagDeckPatchTest;
    public static ConfigEntry<bool> DeveloperMode;
    public static ConfigEntry<bool> DevAutoTest;
    public static ConfigEntry<int> DevTestPlayers;
    public static ConfigEntry<float> DevShotSeconds;

    /// <summary>
    /// A bare test copy: only the window hold, the test kit's driver and the loopback harness go
    /// on (and the ranked block, see <see cref="LoadBare"/>), so the kit can measure what the game
    /// holds without the mod in it. Read from the
    /// harness's own environment, and only with the harness's developer switch beside it, never
    /// the config file's, so nothing a player can reach turns it on.
    /// </summary>
    internal static bool Bare
    {
        get
        {
            if (_bare == null)
            {
                string raw = null;
                try { raw = System.Environment.GetEnvironmentVariable("LIARSBAR8P_BARE"); }
                catch { }
                _bare = raw == "1" && Dev.FromHarness;
            }
            return _bare.Value;
        }
    }

    private static bool? _bare;

    /// <summary>
    /// FullyLoaded is off: the mod is the switch on the main menu and nothing else
    /// (<see cref="FullyLoadedSwitch"/>). Never in a bare test copy, which has its own short load.
    /// </summary>
    internal static bool Off { get; private set; }

    public override void Load()
    {
        Log = base.Log;

        // First, because off, the mod is the switch on the main menu and nothing else.
        FullyLoaded = Config.Bind("General", "FullyLoaded", true,
            "On: everything this mod adds. Off: the game plays exactly like the base game, ranked " +
            "included, and the only thing left of the mod is the FULLY LOADED switch on the main menu, " +
            "which turns it back on. The switch restarts the game for you; a change made here loads the " +
            "next time the game starts. The installer writes this file afresh, so this is on again after reinstalling.");
        Off = !FullyLoaded.Value && !Bare;

        // Before anything is patched or listened to: a game that ships Easy Anti-Cheat gets the
        // switch and a line that says why, and nothing else, whatever the setting says (EacTripwire).
        if (!Bare && EacTripwire.Found()) Off = true;

        // The bug report's memory of this session, first, so it keeps the start of it too.
        if (!Bare)
        {
            if (!Off) BugReport.Listen();
            Words.Load();    // the mod's words in the game's language, before anything shows any
        }

        // Its own log file per process, before anything else can want to write to one.
        InstanceLog.Start(System.Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE") ?? "game");
        Loopback.Configure();

        MaxPlayers = Config.Bind("General", "MaxPlayers", 8,
            new ConfigDescription("Maximum players per lobby. Every player must run the same value. 9 to 16 " +
                "are experimental: they are accepted, but no table above 8 has ever been played." +
                " Also in the game: SETTINGS, then the FULLY LOADED tab. A change there is used from the next start.",
                new AcceptableValueRange<int>(2, 16)));
        // This process keeps the number it starts with: a change on the tab waits for the next start (Limits.Pin).
        Limits.Pin();
        AutoReadyJoiners = Config.Bind("General", "AutoReadyJoiners", true,
            "When you host: mark each player ready once as they arrive in your lobby - when they join, and " +
            "again when everyone comes back to the lobby after a match - so you only have to press Start. " +
            "They can still un-ready with the game's own button, and being ready locks nothing in the lobby. " +
            "Never applies to you, the host. Only the host's setting matters. Also in the game: SETTINGS, then the FULLY LOADED tab.");
        Updates = Config.Bind("General", "Updates", UpdateMode.Ask,
#if NEXUS
            "Not used by the Nexus Mods build, which never checks for updates: new versions are on the mod's " +
            "Nexus Mods page. Everyone at a table must run the same version.");
#else
            "What to do when a newer version of this mod is out, checked each time the game starts. Ask: a " +
            "window in the game asks whether to install it. Automatic: install it without asking. Off: never " +
            "check. Either way it loads the next time the game starts. Everyone at a table must run the same version." +
            " Also in the game: SETTINGS, then the FULLY LOADED tab.");
#endif
        EmoteCooldownSeconds = Config.Bind("General", "EmoteCooldownSeconds", 10f,
            new ConfigDescription("Seconds between your emotes - the game's own wait is 12. It is counted on " +
                "your own machine, as the game counts it, and applies at every table size, but only at a " +
                "table where everyone has the mod. Anywhere else your emotes keep the game's own wait. Also in the game: SETTINGS, then the FULLY LOADED tab.",
                new AcceptableValueRange<float>(1f, 60f)));
        ShowUnmoddedLobbies = Config.Bind("General", "ShowUnmoddedLobbies", false,
            "The lobby list and Quick Join only look at lobbies hosted with this mod, which is where " +
            "eight-player tables are. Turn this on to put the game's normal list and Quick Join back: " +
            "you then see lobbies without the mod, and not the ones with it. Lobbies you host stay " +
            "modded either way, and friend invites and the lobby ID box work the same either way. Also in the game: SETTINGS, then the FULLY LOADED tab.");
        AllowBots = Config.Bind("General", "AllowBots", true,
            "When you host: bots, with ADD BOT and REMOVE BOT in the lobby, the BOTS row on the HOST GAME " +
            "screen and Quick Join's offer of bots while you wait. A bot takes " +
            "an empty seat and gives it up to anyone who joins a full table. Turn this off to host without " +
            "them. Only the host's setting matters. The installer writes this file afresh, so this is on " +
            "again after reinstalling. Also in the game: SETTINGS, then the FULLY LOADED tab.");
        ShowPreviews = Config.Bind("Previews", "Show", true,
            "COMING SOON (PREVIEWS) on the main menu: previews of the developers' unannounced and coming-soon " +
            "content, run from the game's own files, from the main menu only, offline and on this PC only. They " +
            "are not the developers' finished features, and they will change or go when the game releases them. " +
            "Off: no entry on the main menu, and nothing of the previews runs. The installer writes this file " +
            "afresh, so this is on again after reinstalling. Also in the game: SETTINGS, then the FULLY LOADED " +
            "tab, at the main menu.");
        // The custom maps (Maps/): the player's own three, also the CUSTOM MAPS, MAP EFFECTS and MAP MUSIC rows
        // on the FULLY LOADED tab, which show once a map is installed (Maps.MapApi.RowsShown).
        CustomMaps = Config.Bind("Maps", "Enabled", true,
            "The custom maps a host can pick for a FULLY LOADED table. Off: you always see the game's own " +
            "bars, whatever the host picks; the game plays the same either way. The installer writes this file " +
            "afresh, so this is on again after reinstalling. Also in the game: SETTINGS, then the FULLY LOADED tab.");
        MapEffectsLevel = Config.Bind("Maps", "Effects", Maps.MapEffects.Auto,
            "How much a custom map moves and lights. Auto follows the game's graphics quality; Low shows " +
            "fewer particles, moving parts and lights; Full shows them all. Also in the game: SETTINGS, then " +
            "the FULLY LOADED tab.");
        MapMusic = Config.Bind("Maps", "Music", true,
            "A custom map's own start music and match music, where it has them, at your own music volume. Off: you " +
            "hear the game's music there. Only on this PC: every player chooses for themselves. Also in the game: " +
            "SETTINGS, then the FULLY LOADED tab.");
        MapOpeningShot = Config.Bind("Maps", "OpeningShot", true,
            "A match on a custom map opens on the map's own waiting view: the loading picture stays up until the " +
            "room is in, then the camera glides to your seat. Off: the game's bar shows for a moment first.");
        // A wide display size is not a setting here: the installers start this file afresh on every
        // install, so the player's choice is kept where they cannot reach it (Ultrawide.Memory).

        // The Liar's Roulette preview's setting, [Liars Roulette] Preview, went with the preview once the
        // game released Liar's Roulette itself (its 17 Dec 2026 update). BepInEx keeps a setting nobody
        // binds in the file for ever, so it is taken out of the file instead.
        RetireSetting("Liars Roulette", "Preview");

        ChangelogShownFor = Config.Bind("Debug", "ChangelogShownFor", "",
            "The version whose changes were last shown after an update. The mod keeps this itself.");

        Verbose = Config.Bind("Debug", "VerboseDiagnostics", true,
            "Dump runtime seat/prefab/slot counts to the log. Needed while the mod is still being built out.");

        DeveloperMode = Config.Bind("Developer", "DeveloperMode", false,
            "Developer testing tools: bots that fill empty seats, an on-screen panel (F8) and a " +
            "running account of registration, seating, dealing, turns and eliminations. An eight " +
            "player round cannot be tested with eight people to hand; this is how it gets tested. " +
            "Leave it off for normal play.");

        // The self-test switches exist only with developer mode on, so a player's settings file
        // never holds them.
        if (Dev.Enabled)
        {
            DiagAutoHost = Config.Bind("Debug", "SelfTestAutoHostLobby", false,
                "Development self test: auto-host a PRIVATE lobby on startup to capture lobby diagnostics.");

            DiagSoloStart = Config.Bind("Debug", "SelfTestForceSoloStart", false,
                "Development self test: force a solo match start to capture in-game seat diagnostics.");

            DiagDeckPatchTest = Config.Bind("Debug", "SelfTestDeckSizePatch", false,
                "Development self test: at startup, rewrite the deal's hardcoded deck size for a pretend five player table and report whether the write succeeded. Verifies the memory patch without needing other players.");
        }

        // Like the self tests, only with developer mode on, so a player's settings file never holds them.
        if (Dev.Enabled)
        {
            DevAutoTest = Config.Bind("Developer", "AutoTestFullTable", false,
                "With developer mode on: once a lobby is hosted, fill it with bots and start the " +
                "match automatically, printing the state at each step. One launch, one whole round, " +
                "no keyboard.");

            DevTestPlayers = Config.Bind("Developer", "AutoTestPlayers", 0,
                "With AutoTestFullTable on: how many players to sit at the table, counting the " +
                "host. Zero means fill every seat. Set it to 5 or 6 to test a partly full table, " +
                "where the seats have to be re-spaced - that is a different case from a full ring " +
                "and has to be tested without changing MaxPlayers, which would change what is " +
                "being tested.");
        }

        DevShotSeconds = Config.Bind("Developer", "ScreenshotEverySeconds", 0f,
            "With developer mode on: take a screenshot this often, into " +
            "%LOCALAPPDATA%\\LiarsBar8P\\shots. Zero turns it off, which is what you want while " +
            "actually playing - it writes a few megabytes a shot and pauses briefly each time. " +
            "Set it to 5 when you want a picture record of a test run.");

        Log.LogInfo($"=== Liar's Bar 8P loading (target={MaxPlayers.Value}) ===");

        // Said plainly and early, because a test run with this off drives nobody and reports
        // zeroes that look exactly like a mode with nothing wrong with it.
        if (Dev.Enabled)
        {
            Log.LogWarning("  DEVELOPER MODE IS ON" +
                           (Dev.FromHarness ? " (LIARSBAR8P_DEV is set - this is a test run)"
                                            : " (DeveloperMode in the config file)"));
            AskForStackTraces();
        }
        else
            Log.LogInfo("  developer mode off - normal play");

        if (Bare) { LoadBare(); return; }
        if (Off) { LoadOff(); return; }

        var harmony = new Harmony(Guid);

        // First, on every copy, loopback included: ranked is off while the mod is installed. The
        // button and the search are applied apart, so a game update that renames one still leaves
        // the other, and the watchdog in ModTicker needs no patch at all.
        Apply(harmony, typeof(RankedGuard.ButtonLine), "ranked: the button says ranked is off", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.SearchLine), "ranked: no search from a modded copy", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenSearchLine), "ranked: no search the ranked screen starts itself", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ArenaLine), "ranked: the Arena's ranked screen stays shut", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenStartLine), "ranked: a ranked screen that opens anyway: its matchmaker does not start or run", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenDatabaseLine), "ranked: a ranked screen that opens anyway: its database does not start", Feature.Ranked, needed: false);

        // Then the update check and the ticker, before anything a game update can break: whatever
        // fails further down, this copy can still be offered the release that fixes it. In 3.0.2 a
        // class the game had moved threw out of a step near the end of this load, and nothing after
        // it ran, the update check included. The check runs in the background, and the ticker's
        // first tick comes after this load has finished, so starting them here changes nothing else.
        Step("the update check", () => LiarsBar8P.AutoUpdate.Start(), Feature.Updates);
        Step("the version tag and the ticker", SpawnHud, Feature.Tag);

        // Patch each area independently so one broken hook cannot disable the rest.
        Apply(harmony, typeof(CapPatches),     "player caps", Feature.Seats);
        Apply(harmony, typeof(LobbyCap),       "the lobby's table size, kept in step as each lobby opens", Feature.Seats);
        Apply(harmony, typeof(JoinFix),        "join limits", Feature.Seats);
        Apply(harmony, typeof(CommandGuard),   "command guards", Feature.Seats);
        Apply(harmony, typeof(SeatAssign),     "seat assignment", Feature.Seats);
        Apply(harmony, typeof(TransportCap),   "steam transport cap", Feature.Seats);
        Apply(harmony, typeof(LobbyPodiums),   "lobby podiums beyond four", Feature.Seats);
        Apply(harmony, typeof(LobbySkinClick), "clicking your character in a lobby of five or more", Feature.BigTables, needed: false);
        Apply(harmony, typeof(AutoReady),      "readying players as they arrive in the lobby", Feature.AutoReady);
        Apply(harmony, typeof(SpinBoard),      "every player on the Liar's Spin leaderboard", Feature.BigTables, needed: false);
        Apply(harmony, typeof(TurnOrderFix),   "turn order", Feature.Seats);
        Apply(harmony, typeof(SeatExpansion),  "table seat expansion", Feature.Seats);
        Apply(harmony, typeof(SeatRing),       "seat spacing", Feature.Seats);
        // Its own piece: without it the seat ring still puts the game's chairs back a moment later.
        Apply(harmony, typeof(BaseTable.BeforeSeating), "tables of four or fewer seated at the game's own table", Feature.Aim, needed: false);
        Apply(harmony, typeof(RosterFix),      "roster + seat indices", Feature.Seats);
        Apply(harmony, typeof(CardTypeFix),    "card type wrapping", Feature.Seats);
        Apply(harmony, typeof(DeckFix),        "deck top-up", Feature.Seats);
        Apply(harmony, typeof(JoinDiag),       "client join + roster", Feature.Seats);
        Apply(harmony, typeof(VersionCheck),   "version handshake", Feature.Versions);
        Apply(harmony, typeof(DeckDiag),       "deck diagnostics", Feature.None);
        Apply(harmony, typeof(DiagPatches),    "diagnostics", Feature.None);
        Apply(harmony, typeof(DiagAutoHost),   "self test: auto host", Feature.None);
        // Only when that self test is switched on. Its target is a one-instruction "return false" the
        // compiler shares with 25 other methods on build 27511429 (16 on 26646979), spectating and
        // Liar's Roulette ones among them, so the patch would hook all of them for every player.
        if (DiagSoloStart != null && DiagSoloStart.Value && Loopback.Requested)
            Apply(harmony, typeof(DiagSoloStart), "self test: solo start", Feature.None);
        Apply(harmony, typeof(TableFill),      "seat everyone StartGame missed", Feature.Seats);
        Apply(harmony, typeof(DealTrace),      "deal trace", Feature.None);
        Apply(harmony, typeof(DevLogging),     "developer logging", Feature.None);
        Apply(harmony, typeof(RpcTrace),       "naming a remote call that throws", Feature.None);
        Apply(harmony, typeof(BetVoiceGuard),  "dice bids beyond the recorded voice lines", Feature.BigTables, needed: false);
        Apply(harmony, typeof(ResetAnimFix),   "reset animation beyond four seats", Feature.BigTables, needed: false);
        Apply(harmony, typeof(AimRing),        "aiming at every seat, not three", Feature.Aim);
        Apply(harmony, typeof(AimKeys),        "aim keys reaching every seat in the Chaos deck", Feature.Aim);
        Apply(harmony, typeof(EmoteTargets),   "middle finger at every seat, not three directions", Feature.Emotes);
        bool texasSwap =
            Apply(harmony, typeof(TexasSwap),  "Liar's Texas card swaps and the deck at eight", Feature.Seats);
        Apply(harmony, typeof(ShowdownRows),   "a showdown row for every hand at Liar's Poker", Feature.BigTables, needed: false);
        Apply(harmony, typeof(SwapAnimGuard),  "Liar's Poker: another player's card swap, on a copy never told the card", Feature.HiddenHands);
        Apply(harmony, typeof(DiceRevealRows), "Liar's Dice reveals of more than twenty dice", Feature.BigTables, needed: false);
        Apply(harmony, typeof(DiceRowOrder),   "Liar's Dice reveal rows lit in reading order", Feature.BigTables, needed: false);
        Apply(harmony, typeof(MechanicsTrace),  "devil and chaos mechanics trace", Feature.None);
        Apply(harmony, typeof(MechanicsTrace.SpinClaims), "slots claims trace", Feature.None, needed: false);
        Apply(harmony, typeof(HiddenTables),   "Liar's Deck 2 on the deck arrows", Feature.Deck2);
        // Two-Card Poker is gone: the game's 14 Nov 2026 update removed its table (TwoCardPoker).
        Apply(harmony, typeof(PokerPlate),     "the Poker tab's plate reads LIAR'S POKER", Feature.None);
        Apply(harmony, typeof(LobbyId.Copy),   "lobby ID: the copy icon copies and says so", Feature.LobbyId, needed: false);
        Apply(harmony, typeof(BugReport.SettingsButton), "bug report: a button in the settings", Feature.BugReport, needed: false);

        // The FULLY LOADED tab in the game's own settings. The game's settings classes are new, so
        // their shape is checked first, inside a try: a renamed one fails here, as the check is
        // compiled, and costs only the tab. The settings file works whatever happens to the tab.
        bool shapeOk;
        string shapeWhy;
        try { shapeOk = SettingsTab.ShapeOk(out shapeWhy); }
        catch (System.Exception e) { shapeOk = false; shapeWhy = e.GetType().Name; }
        if (shapeOk) Apply(harmony, typeof(SettingsTab.Hooks), SettingsTab.TabLabel, Feature.Settings, needed: false);
        else Check(false, $"{SettingsTab.TabLabel} ({shapeWhy})", Feature.Settings, needed: false);

        // Wide screens, each part on its own. The save guard first: a test copy is only allowed
        // its window with the guard on, so it can never write the game's display settings. The
        // wide sizes go on the list only with both of the others: without the guard a wide place
        // would reach the game's own save, and without the choice a kept size could never be cleared.
        Ultrawide.SavesGuarded =
            Apply(harmony, typeof(Ultrawide.Saved),  "wide screens: a wide size is saved as one of the game's own", Feature.Wide);
        bool wideRemembered =
            Apply(harmony, typeof(Ultrawide.Choice), "wide screens: a wide choice is remembered", Feature.Wide);
        if (Ultrawide.SavesGuarded && wideRemembered)
            Apply(harmony, typeof(Ultrawide.Sizes),  "wide screens: the monitor's shape in the display settings", Feature.Wide);
        else
        {
            Log.LogWarning("  skipped: wide screens: the display list stays the game's own, a part it needs did not go on");
            FeatureHealth.Report(Feature.Wide, "wide screens: the monitor's shape in the display settings (skipped)", false);
        }
        if (Ultrawide.Held)
        {
            Ultrawide.WindowGuarded =
                Apply(harmony, typeof(Ultrawide.HeldWindow), "test copies: a window, never full screen", Feature.None);
            // Now, not on the first frame: the game shows its window, centred on its screen, as
            // soon as the plugins have loaded, and a wide one centred there covers the main screen.
            try { Ultrawide.Frame(); }
            catch (System.Exception e) { Log.LogWarning($"[wide] test: the window is held from the first frame on: {e.Message}"); }
            // And a foreground the game takes anyway goes straight back to the window that had it.
            try { HeldFocus.Start(); }
            catch (System.Exception e) { Log.LogWarning($"[wide] test: the foreground is not watched: {e.Message}"); }
        }
        if (Ultrawide.TestSize != null)
            Ultrawide.TestReady =
                Apply(harmony, typeof(Ultrawide.TestWindow), "wide screens: the test size, in a window", Feature.None);
        // The lobby's skin picker is the game's own since its 14 Nov 2026 update (the SKINS tab), so
        // the mod's own picker went, with its arrows and its test commands.
        Apply(harmony, typeof(MatchStats.CoreHooks),   "awards: the start and end of a match", Feature.Awards);
        Apply(harmony, typeof(MatchStats.DeckHooks),   "awards: Liar's Deck", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchStats.ChaosHooks),  "awards: the Chaos deck", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchStats.DiceHooks),   "awards: Liar's Dice", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchStats.PokerHooks),  "awards: Liar's Poker", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchStats.SlotsHooks),  "awards: Liar's Slots", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchStats.SlotsClaimHook), "awards: a claim at Liar's Slots", Feature.Awards, needed: false);
        Apply(harmony, typeof(MatchBoard.HandHooks),   "the Tab board: the cards left in each hand", Feature.Board, needed: false);

        // House rules: the choice and its row, then each rule on its own, so a game update that
        // renames one method costs that one rule, which is then never switched on or named.
        Apply(harmony, typeof(HouseRules.Freeze), "house rules: settled as a match starts", Feature.Rules);
        Apply(harmony, typeof(RuleRow.Build),     "house rules: the row in the lobby", Feature.Rules);
        HouseRules.Works(HouseRules.Rule.FastClock,
            Apply(harmony, typeof(RuleEffects.FastClock),     "house rules: Fast Clock", Feature.Rules, needed: false));
        HouseRules.Works(HouseRules.Rule.Cylinder4 | HouseRules.Rule.Cylinder3,
            Apply(harmony, typeof(RuleEffects.ShortCylinder), "house rules: Short Cylinder", Feature.Rules, needed: false));
        HouseRules.Works(HouseRules.Rule.ShortHand,
            Apply(harmony, typeof(RuleEffects.ShortHand),     "house rules: Short Hand", Feature.Rules, needed: false));
        HouseRules.Works(HouseRules.Rule.ChaosStorm,
            Apply(harmony, typeof(RuleEffects.ChaosStorm),    "house rules: Chaos Storm", Feature.Rules, needed: false));
        bool diceRolls =
            Apply(harmony, typeof(RuleEffects.DiceRolls),     "house rules: Three Dice and One Sip", Feature.Rules, needed: false);
        HouseRules.Works(HouseRules.Rule.OneSip, diceRolls);
        // Three Dice also needs each cup kept to the dice dealt, or both dice tables throw every frame.
        HouseRules.Works(HouseRules.Rule.ThreeDice, diceRolls &&
            Apply(harmony, typeof(RuleEffects.ThreeDiceCups), "house rules: Three Dice, each cup keeps the dice dealt", Feature.Rules, needed: false));
        Apply(harmony, typeof(RuleEffects.OneSipLook),        "house rules: One Sip's last drink", Feature.Rules, needed: false);
        HouseRules.Works(HouseRules.Rule.HotTable,
            Apply(harmony, typeof(RuleEffects.HotTable),      "house rules: Hot Table", Feature.Rules, needed: false));
        HouseRules.Works(HouseRules.Rule.NoCowardFold,
            Apply(harmony, typeof(RuleEffects.NoCowardFold),  "house rules: No Coward's Fold", Feature.Rules, needed: false));
        HouseRules.Works(HouseRules.Rule.HeadStart,
            Apply(harmony, typeof(RuleEffects.HeadStart),     "house rules: Head Start", Feature.Rules, needed: false));
        // Two classes, and the rule works only with both: the spin, found by name, and its draw.
        HouseRules.Works(HouseRules.Rule.DeadMansSpin,
            Apply(harmony, typeof(RuleEffects.DeadMansSpin),  "house rules: Dead Man's Spin", Feature.Rules, needed: false) &&
            Apply(harmony, typeof(RuleEffects.DeadMansSpinDraw), "house rules: Dead Man's Spin's draw", Feature.Rules, needed: false));

        // Blocking: the refusal at the door applies under loopback too, so the harness can test it.
        Apply(harmony, typeof(BlockList.Refuse),     "block list: blocked players refused at the door", Feature.BlockList);
        Apply(harmony, typeof(BlockButtons.Follow),  "block list: the buttons on the name plates", Feature.BlockList, needed: false);
        Apply(harmony, typeof(SteamIdFix),           "each joiner's Steam id from their connection", Feature.BlockList);

        // Fair play: the host's checks on the people at its table (the AntiCheat folder).
        Fair.Install(harmony, Config);

        // Steam achievements count for nobody while a bot sits at the table: nothing sent from the
        // host, nothing recorded on any copy. Bots cannot run without both: a table with a bot and
        // achievements counting is the one thing this must never allow.
        Apply(harmony, typeof(AchievementGate.Sent),     "achievements: the host sends none while a bot sits at the table", Feature.Bots);
        Apply(harmony, typeof(AchievementGate.Recorded), "achievements: none recorded while a bot sits at the table", Feature.Bots);

        // Bots: a seat on the network that nobody owns, then the host answering for it. Without
        // both, no bot is added at all, and nothing else changes.
        BotSeats.SpawnOn =
            Apply(harmony, typeof(BotSeats.Spawn), "bots: a bot's seat on the network, owned by nobody", Feature.Bots) &&
            Check(BotSeats.SpawnPatched(), "bots: the seat's patch is in place on the game's spawn", Feature.Bots);
        BotSeats.CallsOn =
            Apply(harmony, typeof(BotSeats.Calls), "bots: the host answers for a bot's seat", Feature.Bots);
        if (!BotSeats.Works) Log.LogWarning("  bots are off: a part they need did not go on");
        BotSeats.ThrowsOn =
            Apply(harmony, typeof(BotSeats.Events), "bots: a bot's thrown cards leave its hand and reach the table", Feature.Bots, needed: false);
        BotSeats.TriggerOn =
            Apply(harmony, typeof(BotSeats.Trigger), "bots: a bot pulls its own trigger in Liar's Deck", Feature.Bots, needed: false);
        BotSeats.GunDownOn =
            Apply(harmony, typeof(BotSeats.GunDown), "bots: a bot puts the Chaos deck's gun down after its shot", Feature.Bots, needed: false);
        BotSeats.DeadSpinOn =
            Apply(harmony, typeof(BotSeats.DeadSpin), "bots: a bot's dead spin in Liar's Slots is pressed at its own moment", Feature.Bots, needed: false);
        // The host paints a bot's cards at Liar's Poker as its own copy would, and only the card swap
        // class covers them again: without it, all of it, no bot sits at that table.
        TexasSwap.CoverOn = Check(texasSwap && TexasSwap.Compiles(), TexasSwap.CoverLabel, Feature.Bots, needed: false);

        // Bots and people in the lobby, each apart, so one that fails costs only itself.
        Apply(harmony, typeof(BotButtons.Build), "bots: ADD BOT and REMOVE BOT in the lobby", Feature.Bots);
        Apply(harmony, typeof(BotLobby.Kick),    "bots: the game's own Kick takes a bot away", Feature.Bots, needed: false);
        BotLobby.ArrivalOn =
            Apply(harmony, typeof(BotLobby.Arrival), "bots: a person joining a full table takes the newest bot's seat", Feature.Bots, needed: false);
        Apply(harmony, typeof(BotLobby.NextHost), "bots: never chosen to take over as host", Feature.Bots);
        HiddenDice.On =
            Apply(harmony, typeof(HiddenDice.Roll), "Liar's Dice: nobody's dice but yours drawn from each roll until the reveal", Feature.HiddenHands, needed: false);
        Apply(harmony, typeof(HiddenDice.Shake), "Liar's Dice: nobody's dice but yours drawn from each shake of the cups", Feature.HiddenHands, needed: false);
        Apply(harmony, typeof(HiddenDiceLog), "Liar's Dice: every seat's dice kept out of the log", Feature.HiddenHands, needed: false);

        // Steam is stubbed in the loopback harness, and there is no lobby there to find.
        if (!Loopback.Requested)
        {
            Apply(harmony, typeof(Matchmaking), "matchmaking: the modded lobby pool", Feature.Matchmaking);
            Apply(harmony, typeof(LobbyRows),   "matchmaking: rows in the lobby list", Feature.Matchmaking, needed: false);
            Apply(harmony, typeof(QuickMatch),  "matchmaking: Quick Join", Feature.QuickJoin);
            Apply(harmony, typeof(LobbyCount),  "matchmaking: open lobbies on the main menu", Feature.Matchmaking, needed: false);
            Apply(harmony, typeof(LobbyId.Check), "lobby ID: the JOIN WITH ID box says what is wrong", Feature.LobbyId, needed: false);
            Step("Steam invites: one accepted while the game was closed", SteamInvite.Read, Feature.Matchmaking, needed: false);
            Step("updates: back to the table after an update", Rejoin.Read, Feature.Updates, needed: false);
        }

        // Hosting with bots: BOTS on the game's own host screen, and its HOST with Steam's answer to
        // it, so that only that lobby ever gets the bots. Nothing at any other time.
        Apply(harmony, typeof(PracticeRow.HostScreen), "hosting with bots: BOTS on the host screen", Feature.Practice);
        Apply(harmony, typeof(Practice.OwnLobby), "hosting with bots: only HOST's own lobby gets them", Feature.Practice);

        // Only does anything when the loopback harness is running.
        if (Loopback.Requested) Apply(harmony, typeof(LoopbackSteamStub), "loopback steam stub", Feature.None);
        if (Loopback.Requested) Apply(harmony, typeof(LoopbackNoSteamLobbies), "loopback: a test copy never opens or joins a Steam lobby", Feature.None);
        if (Loopback.Requested) Apply(harmony, typeof(TestKeys), "loopback: keys pressed by the test driver", Feature.None, needed: false);
        if (Loopback.Requested) Apply(harmony, typeof(TestHold), "loopback: a guest's copy whose messages wait", Feature.None, needed: false);

        if (DiagDeckPatchTest != null && DiagDeckPatchTest.Value && Dev.Enabled)
            Step("the deck size self test", () =>
            {
                Log.LogInfo("  [selftest] exercising the deck size patch for 5 players...");
                DeckSizePatch.ApplyFor(5);
            }, Feature.None);

        // The turn-order constants live in compiled code, so they are rewritten rather than
        // patched. Done here so the log says plainly whether it worked, and retried at the
        // start of a round if the game was not ready yet. Each step below is on its own, like
        // the patches above. A rewrite whose code no longer has the shape it looks for throws
        // nothing, so each names the routines it left as shipped, and every one of them is a
        // failed piece of the core. Turn order is told first, so that a table held to four by
        // it has its deal sized for four as well.
        Step("turn order", TurnOrderFix.Install, Feature.Seats);
        LeftAsShipped(TurnOrderFix.Missed);
        Step("the deal arrays", DealArrayPatch.Install, Feature.Seats);
        LeftAsShipped(DealArrayPatch.Missed);
        Step("the deck size", DeckSizePatch.Find, Feature.Seats);   // only found here: each round writes it
        LeftAsShipped(DeckSizePatch.Missed);
        // Last of the core, so that the table size it writes into the lobby's code is already four
        // if anything above has held tables to four (LobbyCap also re-checks as each lobby opens).
        Step("the lobby's table size", LobbyCap.Install, Feature.Seats);
        LeftAsShipped(LobbyCap.Missed);

        // Watches the log for the fault that kills a Liar's Dice reveal above four players.
        // Not a developer tool: the bug reaches players, so the recovery has to as well.
        Step("the Liar's Dice reveal guard", DiceRevealGuard.Listen, Feature.BigTables, needed: false);

        // The data channel between copies that both run the mod. Registered this early on
        // purpose: see ModNet.Install. Not a patch, so not in the list above.
        Step("the mod's own channel", ModNet.Install, Feature.None);
        Step("the channel proof", ModNetProof.Install, Feature.None);   // nothing unless developer mode, the loopback harness and LIARSBAR8P_NETPROOF
        Step("awards", AwardPanel.Install, Feature.Awards);             // what to do with the host's awards when they arrive
        Step("the Tab board", MatchBoard.Install, Feature.Board);       // and with its count of the cards in each hand
        // SeatCams patches nothing: the game's own spectator keys walk the cameras it adds, from ModTicker.
        Step("house rules", HouseRules.Install, Feature.Rules);         // and with the house rules the host has picked

        // The previews of the developers' unannounced and coming-soon content (Previews/): one entry on
        // the main menu, its list and each preview's window, on the main menu only and offline. Nothing
        // is patched here: each preview's own patches go on through Apply the first time it opens, on a
        // game build the previews were checked on, so a copy that never opens one has none of them.
        if (ShowPreviews.Value)
            Step("previews: the entry on the main menu, its list and their windows",
                 () => PreviewHub.Install((patch, label) => Apply(harmony, patch, label, Feature.None, needed: false)),
                 Feature.None, needed: false);

        // The custom maps (Maps/): one step for the framework, and each of its patches through Apply
        // under the same feature. With no map installed it lists none, picks none and loads none.
        Step("custom maps: the framework",
             () => Maps.MapApi.Install((patch, label, needed) => Apply(harmony, patch, label, Feature.Maps, needed)),
             Feature.Maps);

        // What went on and what did not, feature by feature: a piece of the core that failed holds
        // every table to four from here on (FeatureHealth, Limits.Max).
        FeatureHealth.Summarise();

        Log.LogInfo("=== Liar's Bar 8P loaded ===");
    }

    /// <summary>
    /// The whole load with FullyLoaded off (<see cref="Off"/>): the switch on the main menu, which
    /// needs no patch, only the ticker. No other patch, no lobby key, no update check. A copy the
    /// test harness started keeps its window held as well, which no player's copy has.
    /// </summary>
    private static void LoadOff()
    {
        Log.LogInfo($"  {DisplayName} is off: only the switch on the main menu " +
                    (EacTripwire.Tripped ? "(Easy Anti-Cheat is part of the game)" : "(FullyLoaded = false in the config)"));
        if (Ultrawide.Held) HoldTestWindow(new Harmony(Guid));
        SpawnHud();
        Log.LogInfo("=== Liar's Bar 8P loaded (Fully Loaded off) ===");
    }

    /// <summary>A test copy's window, held where the harness put it (<see cref="Ultrawide.Held"/>).</summary>
    private static void HoldTestWindow(Harmony harmony)
    {
        Ultrawide.SavesGuarded =
            Apply(harmony, typeof(Ultrawide.Saved), "wide screens: a wide size is saved as one of the game's own", Feature.Wide);
        Ultrawide.WindowGuarded =
            Apply(harmony, typeof(Ultrawide.HeldWindow), "test copies: a window, never full screen", Feature.None);
        try { Ultrawide.Frame(); }
        catch (System.Exception e) { Log.LogWarning($"[wide] test: the window is held from the first frame on: {e.Message}"); }
        try { HeldFocus.Start(); }
        catch (System.Exception e) { Log.LogWarning($"[wide] test: the foreground is not watched: {e.Message}"); }
    }

    /// <summary>
    /// A bare test copy's whole load (<see cref="Bare"/>). The ranked block stays on too: a copy
    /// with the mod in it never reaches ranked, bare or not, and it holds next to nothing.
    /// </summary>
    private static void LoadBare()
    {
        Log.LogWarning("  BARE TEST COPY (LIARSBAR8P_BARE): only the window hold, the ranked block, the private test lobby, the test driver and the loopback harness are on");
        var harmony = new Harmony(Guid);

        Apply(harmony, typeof(RankedGuard.ButtonLine), "ranked: the button says ranked is off", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.SearchLine), "ranked: no search from a modded copy", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenSearchLine), "ranked: no search the ranked screen starts itself", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ArenaLine), "ranked: the Arena's ranked screen stays shut", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenStartLine), "ranked: a ranked screen that opens anyway: its matchmaker does not start or run", Feature.Ranked, needed: false);
        Apply(harmony, typeof(RankedGuard.ScreenDatabaseLine), "ranked: a ranked screen that opens anyway: its database does not start", Feature.Ranked, needed: false);
        // The driver's 'hostprivate' lobby is forced private here, the one Steam lobby a bare copy
        // may open (MatchmakingSelfTest.BareRefuses says why it opens and joins no other).
        Apply(harmony, typeof(DiagAutoHost), "self test: auto host", Feature.None);

        Ultrawide.SavesGuarded =
            Apply(harmony, typeof(Ultrawide.Saved), "wide screens: a wide size is saved as one of the game's own", Feature.Wide);
        if (Ultrawide.Held)
        {
            Ultrawide.WindowGuarded =
                Apply(harmony, typeof(Ultrawide.HeldWindow), "test copies: a window, never full screen", Feature.None);
            try { Ultrawide.Frame(); }
            catch (System.Exception e) { Log.LogWarning($"[wide] test: the window is held from the first frame on: {e.Message}"); }
            try { HeldFocus.Start(); }
            catch (System.Exception e) { Log.LogWarning($"[wide] test: the foreground is not watched: {e.Message}"); }
        }

        if (Loopback.Requested) Apply(harmony, typeof(LoopbackSteamStub), "loopback steam stub", Feature.None);
        if (Loopback.Requested) Apply(harmony, typeof(LoopbackNoSteamLobbies), "loopback: a test copy never opens or joins a Steam lobby", Feature.None);

        SpawnHud();
        Log.LogInfo("=== Liar's Bar 8P loaded (bare) ===");
    }

    /// <summary>
    /// Ask Unity to say where an exception came from.
    ///
    /// This build logs exceptions as a single line - "IndexOutOfRangeException: Index was
    /// outside the bounds of the array" - and nothing else. Which array, in which method, in
    /// which of eight copies, is left to be guessed at, and guessing is how a day gets spent
    /// on the wrong candidate: the one that stopped Liar's Dice from resolving a liar call
    /// above four players was hunted through six collections before this was tried.
    ///
    /// Stack traces are a Unity setting, not a build-time one, so they can simply be asked
    /// for. Only in developer mode: they cost something to collect, and a player has no use
    /// for them.
    /// </summary>
    private static void AskForStackTraces()
    {
        try
        {
            UnityEngine.Application.SetStackTraceLogType(
                UnityEngine.LogType.Exception, UnityEngine.StackTraceLogType.ScriptOnly);
            UnityEngine.Application.SetStackTraceLogType(
                UnityEngine.LogType.Error, UnityEngine.StackTraceLogType.ScriptOnly);
            Log.LogInfo("  exceptions will be logged with a stack trace");
        }
        catch (System.Exception e)
        {
            Log.LogWarning($"  could not turn stack traces on: {e.Message}");
        }
    }

    /// <summary>
    /// Inject the HUD type into IL2CPP and attach it to a persistent object so the
    /// version is visible on every scene.
    /// </summary>
    private static void SpawnHud()
    {
        try
        {
            var go = new UnityEngine.GameObject("LiarsBar8P_VersionHud");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = UnityEngine.HideFlags.HideAndDontSave;

            // A bare test copy has the ticker alone, which then runs only the kit's parts.
            Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<ModTicker>();
            if (Bare || Off) { go.AddComponent<ModTicker>(); return; }

            Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<VersionHud>();
            go.AddComponent<VersionHud>();
            go.AddComponent<ModTicker>();

            // Whose turn it is, for every player - not a developer tool.
            Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<TurnHud>();
            go.AddComponent<TurnHud>();

            // Who you are pointing the revolver at. Three aiming poses cannot identify one of
            // seven people, so the choice is named as well as posed.
            Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<AimHud>();
            go.AddComponent<AimHud>();
            Log.LogInfo("  version HUD attached (top centre)");

            if (Dev.Enabled)
            {
                Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<DevHud>();
                go.AddComponent<DevHud>();
                Log.LogInfo("  DEVELOPER MODE on - press F8 in game for the debug panel");
            }
        }
        catch (System.Exception e)
        {
            Log.LogError($"  version HUD failed: {e.Message}");
        }
    }

    /// <summary>
    /// One step of the load that is not a patch, on its own as the patches are: one that throws costs
    /// only itself. The feature it belongs to hears how it went (<see cref="FeatureHealth"/>);
    /// <paramref name="needed"/> says whether that feature can run without it.
    /// </summary>
    private static void Step(string label, System.Action step, Feature feature, bool needed = true)
    {
        if (FeatureHealth.FailsOnPurpose(feature, label))
        {
            Log.LogError($"  FAILED: {label}: failed on purpose for a developer test (LIARSBAR8P_FAIL)");
            FeatureHealth.Report(feature, label, false, needed, onPurpose: true);
            return;
        }
        try
        {
            step();
            FeatureHealth.Report(feature, label, true, needed);
        }
        catch (System.Exception e)
        {
            var inner = e is System.TypeInitializationException && e.InnerException != null ? e.InnerException : e;
            Log.LogError($"  FAILED: {label}: {inner.GetType().Name}: {inner.Message}");
            FeatureHealth.Report(feature, label, false, needed);
        }
    }

    /// <summary>
    /// Takes a setting the mod no longer has out of the settings file. BepInEx keeps a line that
    /// nothing binds any more for ever (its orphaned entries), which would leave players a setting
    /// that does nothing. Quietly nothing when the line isn't there, or BepInEx keeps them otherwise.
    /// </summary>
    private void RetireSetting(string section, string key)
    {
        try
        {
            var orphans = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(Config)
                          as System.Collections.Generic.IDictionary<ConfigDefinition, string>;
            if (orphans == null || !orphans.Remove(new ConfigDefinition(section, key))) return;
            Config.Save();
            Log.LogInfo($"[settings] [{section}] {key} is gone from the mod, so it was taken out of the settings file");
        }
        catch (System.Exception e) { Log.LogWarning($"[settings] could not take [{section}] {key} out of the settings file: {e.Message}"); }
    }

    /// <summary>
    /// Patch one class. True if it went on, for a feature that must not claim what failed. The
    /// feature it belongs to hears how it went, as with <see cref="Step"/>.
    /// </summary>
    private static bool Apply(Harmony harmony, System.Type patchClass, string label, Feature feature, bool needed = true)
    {
        if (FeatureHealth.FailsOnPurpose(feature, label))
        {
            Log.LogError($"  FAILED to patch {label}: failed on purpose for a developer test (LIARSBAR8P_FAIL)");
            FeatureHealth.Report(feature, label, false, needed, onPurpose: true);
            return false;
        }
        try
        {
            harmony.PatchAll(patchClass);
            Log.LogInfo($"  patched: {label}");
            FeatureHealth.Report(feature, label, true, needed);
            return true;
        }
        catch (System.Exception e)
        {
            Log.LogError($"  FAILED to patch {label}: {e.Message}");
            FeatureHealth.Report(feature, label, false, needed);
            return false;
        }
    }

    /// <summary>
    /// A piece of the load that is a check, not a patch: told to its feature as one. A failed one the
    /// developer test switch named is marked as failed on purpose.
    /// </summary>
    private static bool Check(bool ok, string label, Feature feature, bool needed = true)
    {
        if (!ok) Log.LogError($"  FAILED: {label}");
        FeatureHealth.Report(feature, label, ok, needed, onPurpose: !ok && FeatureHealth.FailsOnPurpose(Feature.None, label));
        return ok;
    }

    /// <summary>The routines a rewrite of compiled code left as shipped, each a failed piece of the core.</summary>
    private static void LeftAsShipped(System.Collections.Generic.IEnumerable<string> labels)
    {
        foreach (string label in labels) Check(false, label, Feature.Seats);
    }
}




















