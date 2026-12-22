using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Mirror;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiarsBar8P.Maps;

// The table's map, host to clients (design §2). Modelled on HouseRules, with three differences
// that come from a map only ever drawing:
//  - nobody needs to be on this version: a copy that cannot show the map shows the game's bar and
//    plays exactly the same match, so a map never holds or refuses a table;
//  - the pick moves the game's own bar (CurrentMap) to the map's base bar, through the game's own
//    ChangeMap() as the loopback harness does, so every copy loads the scene the map was built on;
//  - the host's last pick is kept between sessions in %LOCALAPPDATA%\LiarsBar8P\map.txt (the cfg
//    is wiped on every install, so it is no place for a player's choice).
//
// Who knows what:
//  - Picked: the host's choice (stock, random or an ID).
//  - Shown: what the table will play after the checks (host), or what the host said (client).
//  - TableMap: the table's map as an ID or stock; random until the lock reveals it.
//  - Live: the map THIS copy shows this match, frozen at the lock; null means the game's bar.
//    It is already checked here (allowed, installed, same hash, custom maps on), so the loader can
//    take it as it is. Upcoming is the same answer before the lock, for the loader's pre-open.
internal static partial class MapSync
{
    // ------------------------------------------------------------------ the wire

    /// <summary>The Map body's layout. Raise it only if the body ever means something else; it grows at the end.</summary>
    private const byte Layout = 1;

    private const byte StateLobby = 0;
    private const byte StateLocked = 1;
    private const byte FlagRandom = 1;

    /// <summary>A frame's base index when there is no map: stock, or random before it is rolled.</summary>
    private const byte NoBase = 255;

    /// <summary>The most maps one MapsHave report may list; anything above is a broken or hostile report.</summary>
    private const int MostReported = 64;

    /// <summary>The map's English name rides at the end of the Map body, for a guest that does not have the map.</summary>
    private const int NameBytes = 48;

    // ------------------------------------------------------------------ timings

    /// <summary>How long after a session starts the host may still put back last time's pick (the lobby needs a moment to say it is modded).</summary>
    private const float RestoreWithin = 30f;

    /// <summary>
    /// How long the lobby must look unlocked before the lock is let go. The countdown's end and the
    /// loading fade's start are a few frames apart, and letting go in between would send the
    /// lobby's frame and the lock frame again for nothing.
    /// </summary>
    private const float UnlockAfter = 2f;

    /// <summary>The game's four bars, in CurrentMap order (startforround: 0 Game ... 3 RusBari).</summary>
    private static readonly string[] BaseScenes = { "Game", "Game_JaponBar\u0131", "Game_CinBar\u0131", "RusBari" };

    private const string FileName = "map.txt";
    private const string Folder = "LiarsBar8P";

    // ------------------------------------------------------------------ state

    /// <summary>The table's map: stock, random (before the lock) or an ID.</summary>
    internal static string TableMap { get; private set; } = MapApi.StockId;

    /// <summary>The table's map came out of RANDOM: guests see RANDOM until the lock reveals it.</summary>
    internal static bool TableRandom { get; private set; }

    /// <summary>Why this copy shows the game's bar for the table's map (one of <see cref="MapWords"/>'s reasons), or null.</summary>
    internal static string WhyBar { get; private set; }

    /// <summary>The lock has frozen this match's map (<see cref="Live"/>) on this copy.</summary>
    internal static bool Locked => _locked;

    private static int _session = -1;
    private static bool _locked;
    private static bool _matchSeen;
    private static bool _unlockWhenBack;
    private static float _unlockedSince = -1f;

    // What the host said, as the frames carried it.
    private static uint _tableHash;
    private static int _tableBase = NoBase;
    private static string _tableName = "";
    private static bool _heard;
    private static bool _fromKey;
    private static float _nextRead;

    // The host's own bookkeeping.
    private static string _rolled;          // RANDOM's map for the next match, known only to the host
    private static string _lastRandom;      // the last match's random map, so the next one differs
    private static int _ownBar = -1;        // the game's bar before the host left STOCK
    private static int _wantBase = -1;      // the bar a pick stepped to; any other means the game's button was used
    private static string _publishedKey = "";
    private static string _keptFrame;
    private static bool _restorePending;
    private static float _restoreUntil;
    private static string _harnessPending;
    private static float _harnessUntil;
    // The harness's last pick, kept across a new session that starts within RestoreWithin of it: the
    // loopback picks in the same frames it hosts, and the session can advance a tick after the pick.
    private static string _harnessWant;
    private static float _harnessWantUntil;
    private static string _whyNot = "not looked yet";
    private static int _fails;

    /// <summary>Host: the maps each connection says it can show (MapsHave), by connection id.</summary>
    private static readonly Dictionary<int, Dictionary<string, uint>> _reports = new();

    // Client: what it last told the host, so it only says it again when that changes.
    private static int _saidCount = -1;
    private static bool _saidEnabled;

    // The kept pick.
    private static string _path;
    private static bool _testFile;

    // ------------------------------------------------------------------ the stubs' parts

    static partial void InstallPart(Func<Type, string, bool, bool> apply)
    {
        // No Harmony patch: the lock is the house rules' own test, polled four times a second, and
        // everything else is the channel and the lobby key. So nothing here can break a game call.
        ModNet.On(ModKind.Map, Received);
        ModNet.On(ModKind.MapsHave, ReceivedHave);
        ModNet.Opened += Opened;
        ModNet.PeerLeft += id => _reports.Remove(id);
    }

    static partial void AllowedPart(ref bool ok, ref string why)
    {
        ok = Gates(out why);
    }

    static partial void HarnessPickPart(string id, ref string said)
    {
        said = Harness(id);
    }

    static partial void TickPart()
    {
        try
        {
            Run();
            _fails = 0;
        }
        catch (Exception e)
        {
            // A sync that keeps throwing must not leave a half-told table: the whole feature goes
            // off and every copy shows the game's bar, which plays the same match.
            _fails++;
            if (_fails <= 3) MapApi.Log($"sync tick failed: {e.Message}");
            if (_fails == 5)
            {
                RetractKey();
                Clear();
                FeatureHealth.Withdraw(Feature.Maps, $"the map sync kept failing ({e.Message})");
            }
        }
    }

    // ------------------------------------------------------------------ the gates (design §2.5)

    /// <summary>
    /// May this table have a custom map at all, on this copy? Never with FULLY LOADED off, never near
    /// ranked, never in the Velvet Room, the Arena (Liar's Roulette) or the hidden two-card table,
    /// never in a preview's scene, and only at a modded table. Unlike the house rules this never asks
    /// for every member on this version: a copy without the map just sees the game's bar.
    /// </summary>
    private static bool Gates(out string why)
    {
        if (Plugin.Off) { why = "FULLY LOADED is off"; return false; }
        if (!FeatureHealth.On(Feature.Maps)) { why = MapWords.CouldNotLoad; return false; }
        if (RankedGuard.Near) { why = "ranked"; return false; }
        if (!NetAllows(out why)) return false;
        if (ArenaGuard.InArena) { why = "the Arena"; return false; }
        if (TwoCardPoker.Shown) { why = "the two-card table"; return false; }
        if (PreviewHub.OwnsScene) { why = "a preview"; return false; }
        if (!Table.Modded) { why = $"not a modded table ({Table.Why})"; return false; }
        why = null;
        return true;
    }

    /// <summary>The network manager's side of the gates, kept apart so a renamed field throws here, at the call.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool NetAllows(out string why)
    {
        try
        {
            var nm = NetworkManager.singleton != null ? NetworkManager.singleton.TryCast<CustomNetworkManager>() : null;
            if (nm == null || nm.Matchmaking) { why = "ranked"; return false; }
            if (nm.isVelvetRoom || nm.Mode == CustomNetworkManager.GameMode.VelvetRoom) { why = "the Velvet Room"; return false; }
            why = null;
            return true;
        }
        catch (Exception e)
        {
            why = $"could not read the table ({e.GetType().Name})";
            return false;
        }
    }

    /// <summary>The host may pick now: the gates, its own custom maps on, in the lobby, and not yet starting.</summary>
    internal static bool CanPick() => CanPick(Room(), out _);

    private static bool CanPick(LobbyController room, out string why)
    {
        if (!NetworkServer.active) { why = "only the host picks"; return false; }
        if (room == null) { why = "not in a lobby"; return false; }
        if (!Gates(out why)) return false;
        if (!MapApi.Enabled) { why = MapWords.MapsOff; return false; }
        if (InMatch() || HouseRules.Locked(room)) { why = "the match is starting"; return false; }
        why = null;
        return true;
    }

    /// <summary>
    /// Can this copy show that map? Custom maps on, the gates, installed, and (when the host sent
    /// one) the same hash. False gives the reason a player is shown.
    /// </summary>
    private static bool Here(string id, uint hash, bool hashKnown, out string why)
    {
        if (!MapApi.IsMapId(id, Dev.Enabled)) { why = MapWords.NotInstalled; return false; }
        if (!MapApi.Enabled) { why = MapWords.MapsOff; return false; }
        if (!Gates(out _)) { why = MapWords.CouldNotLoad; return false; }
        if (!MapRegistry.TryGet(id, out var def, out why)) return false;
        if (hashKnown && def.Hash != hash) { why = MapWords.OtherVersion; return false; }
        if (BaseIndex(def.Base) < 0) { why = MapWords.NeedsNewer; return false; }
        why = null;
        return true;
    }

    // ------------------------------------------------------------------ picking (host)

    /// <summary>
    /// The host picks: <c>stock</c>, <c>random</c> or a map's ID (the picker's arrows). Moves the
    /// game's bar to the map's base, holds Start a moment, and keeps the pick for next time.
    /// </summary>
    internal static bool Pick(string id)
    {
        _harnessWant = null;   // the host's own choice outranks a harness pick a new session would bring back
        return PickAs(id, "the host", save: true);
    }

    /// <summary>
    /// Every pick in the arrows' order: STOCK, RANDOM, then the maps as <c>maps.json</c> lists them.
    /// RANDOM is offered only with two maps or more (the picker's rule, kept at the merge): with one
    /// it is that map every time. The harness and <c>map pick random</c> can still pick it by name.
    /// </summary>
    internal static List<string> Order()
    {
        var order = new List<string> { MapApi.StockId };
        var maps = new List<string>();
        foreach (var def in MapRegistry.All())
            if (def != null && MapApi.IsMapId(def.Id, Dev.Enabled) && BaseIndex(def.Base) >= 0) maps.Add(def.Id);
        if (maps.Count >= 2) order.Add(MapApi.RandomId);
        order.AddRange(maps);
        return order;
    }

    /// <summary>The host's arrows: one step along <see cref="Order"/>, wrapping round.</summary>
    internal static bool Step(int by)
    {
        var order = Order();
        if (order.Count < 2) return false;
        int at = Math.Max(0, order.IndexOf(Picked));
        int to = ((at + by) % order.Count + order.Count) % order.Count;
        return Pick(order[to]);
    }

    private static bool PickAs(string id, string by, bool save)
    {
        var room = Room();
        if (!CanPick(room, out string why))
        {
            MapApi.Log($"{by} could not pick {id}: {why}");
            return false;
        }

        id = string.IsNullOrEmpty(id) ? MapApi.StockId : id;
        bool isMap = id != MapApi.StockId && id != MapApi.RandomId;
        if (isMap && !Here(id, 0, false, out why))
        {
            MapApi.Log($"{by} could not pick {id}: {why}");
            return false;
        }

        // Any choice, the kept one and the harness's included, ends the waits for them.
        _restorePending = false;
        _harnessPending = null;
        if (id == Picked) return true;

        // Leaving STOCK: remember the game's own bar, to put it back when STOCK is picked again.
        if (Picked == MapApi.StockId) _ownBar = CurrentMap(room);

        if (id == MapApi.StockId)
        {
            if (_ownBar >= 0 && !StepTo(room, _ownBar))
                MapApi.Log($"the game's bar would not go back to {_ownBar}: it stays on {CurrentMap(room)}");
            _ownBar = -1;
            _wantBase = -1;
            _rolled = null;
        }
        else if (id == MapApi.RandomId)
        {
            if (!Roll(room, _lastRandom))
            {
                MapApi.Log($"{by} could not pick RANDOM: no map to choose from");
                return false;
            }
        }
        else
        {
            MapRegistry.TryGet(id, out var def, out _);
            int target = BaseIndex(def.Base);
            if (!StepTo(room, target))
            {
                MapApi.Log($"{by} could not pick {id}: the game's bar would not move to {target} (it is on {CurrentMap(room)})");
                return false;
            }
            _wantBase = target;
            _rolled = null;
        }

        Picked = id;
        Check();
        _holdUntil = Time.unscaledTime + HoldSeconds;

        // A host who picked a map chose this lobby: Quick Join's merge must not move it.
        if (Picked != MapApi.StockId) QuickMatch.StopLooking();
        if (save) Save();

        MapApi.Log($"{by} picked {Picked} - the table shows {Shown}" + (Shown != Picked ? $" ({_whyNot})" : "") +
                   $", the game's bar is {CurrentMap(room)}");
        return true;
    }

    /// <summary>
    /// RANDOM's map for the next match, chosen now so the game's bar can go to its base before
    /// anyone presses Start. Among the maps every reporting copy can show, or the host's own when no
    /// map suits them all, and never last match's when there is another.
    /// </summary>
    private static bool Roll(LobbyController room, string avoid)
    {
        var pool = Pool();
        int from = pool.Count;
        if (from == 0) return false;
        if (from > 1 && avoid != null) pool.Remove(avoid);

        string id = pool[UnityEngine.Random.Range(0, pool.Count)];
        MapRegistry.TryGet(id, out var def, out _);
        int target = BaseIndex(def.Base);
        if (!StepTo(room, target))
        {
            MapApi.Log($"RANDOM could not move the game's bar to {target} for its map");
            return false;
        }

        _rolled = id;
        _wantBase = target;
        MapApi.Log($"RANDOM will be {id} next match (one of {from})");
        return true;
    }

    /// <summary>The maps RANDOM may choose: the host's own that every reporting copy has too, or all the host's own.</summary>
    private static List<string> Pool()
    {
        var own = new List<(string Id, uint Hash)>();
        foreach (var def in MapRegistry.All())
            if (def != null && Here(def.Id, def.Hash, true, out _)) own.Add((def.Id, def.Hash));

        var everyone = new List<string>();
        foreach (var (id, hash) in own)
        {
            bool all = true;
            foreach (var report in _reports.Values)
                if (!report.TryGetValue(id, out uint theirs) || theirs != hash) { all = false; break; }
            if (all) everyone.Add(id);
        }
        if (everyone.Count > 0) return everyone;

        var mine = new List<string>();
        foreach (var (id, _) in own) mine.Add(id);
        return mine;
    }

    // ------------------------------------------------------------------ the tick

    private static void Run()
    {
        if (!FeatureHealth.On(Feature.Maps) || RankedGuard.Near || !NetAllows(out _))
        {
            // Nothing at all near ranked or when the feature is off: no state, and no Steam beyond
            // taking back a key this host already set, once, so the lobby list and a guest that reads
            // only the key stop naming a map nobody plays. Never near ranked.
            if (!FeatureHealth.On(Feature.Maps) && !RankedGuard.Near) RetractKey();
            Clear();
            return;
        }

        bool inMatch = InMatch();

        // A new lobby, joining one, or leaving one starts from STOCK. A host migration in a match is
        // a new session too, and that match keeps the map it started with.
        Settle(inMatch);

        if (inMatch) _matchSeen = _matchSeen || _locked;

        if (NetworkServer.active) HostTick(inMatch);
        else if (NetworkClient.active) ClientTick(inMatch);
    }

    /// <summary>
    /// Follow the table's session: a new one runs <see cref="NewSession"/> first. The tick does this,
    /// and so does a pick, so a pick made before the tick saw the new session is not wiped by it.
    /// </summary>
    private static void Settle(bool inMatch)
    {
        int session = Table.Session;
        if (session == _session) return;
        _session = session;
        NewSession(inMatch);
    }

    private static void NewSession(bool inMatch)
    {
        _reports.Clear();
        _publishedKey = "";
        _keptFrame = Signature(StateLobby, MapApi.StockId, 0, NoBase, 0);
        _heard = false;
        _fromKey = false;
        _saidCount = -1;
        _restorePending = false;
        _harnessPending = null;
        _rolled = null;
        _ownBar = -1;
        _wantBase = -1;
        Picked = MapApi.StockId;

        if (inMatch && _locked)
        {
            // This copy is still at the same table in a match: the map stays. A copy that became
            // the server now owns the lock frame and sends it again for everyone who is left.
            _matchSeen = true;
            if (NetworkServer.active)
            {
                _keptFrame = null;
                MapApi.Log($"took over the table - the match's map stays {TableMap}");
            }
            return;
        }

        Unlock(quiet: true);
        Shown = MapApi.StockId;
        SetTable(MapApi.StockId, 0, NoBase, "", false);

        if (NetworkServer.active && !inMatch)
        {
            _restorePending = true;
            _restoreUntil = Time.unscaledTime + RestoreWithin;
        }

        // A harness pick made moments ago (the loopback picks in the frames it hosts) is picked again
        // in the new session, instead of last time's pick; anything older is forgotten.
        if (_harnessWant != null && NetworkServer.active && !inMatch && Time.unscaledTime <= _harnessWantUntil)
        {
            _restorePending = false;
            _harnessPending = _harnessWant;
            _harnessUntil = _harnessWantUntil;
            MapApi.Log($"a new session began just after the harness picked {_harnessWant}: picking it again");
        }
        else _harnessWant = null;
    }

    private static void HostTick(bool inMatch)
    {
        var room = Room();

        if (inMatch)
        {
            // The lock normally happens in the lobby; a tick that missed it locks as the match starts.
            if (!_locked) Lock(room, late: true);
            Publish();
            return;
        }

        if (room == null) return;   // between scenes

        if (HouseRules.Locked(room))
        {
            _unlockedSince = -1f;
            if (!_locked) Lock(room, late: false);
            Publish();
            return;
        }

        if (_locked)
        {
            float now = Time.unscaledTime;
            if (_unlockedSince < 0f) _unlockedSince = now;
            if (now - _unlockedSince < UnlockAfter) return;
            BackInLobby(room);
        }

        Waiting(room);
        WatchTheBarButton(room);
        Check();
        Publish();
    }

    /// <summary>The kept pick and the harness's, each once the lobby lets the host pick.</summary>
    private static void Waiting(LobbyController room)
    {
        float now = Time.unscaledTime;

        if (_harnessPending != null)
        {
            string id = _harnessPending;
            if (now > _harnessUntil)
            {
                _harnessPending = null;
                MapApi.Log($"the harness's map {id} was never picked: {Why(room)}");
            }
            else if (CanPick(room, out _))
            {
                _harnessPending = null;
                bool ok = PickAs(id, "the harness", save: false);
                MapApi.Log($"the harness's map {id}: {(ok ? $"picked, the table shows {Shown}" : "refused")}");
            }
            return;
        }

        if (!_restorePending) return;
        if (now > _restoreUntil)
        {
            _restorePending = false;
            return;
        }
        if (!CanPick(room, out _)) return;

        _restorePending = false;
        string kept = Load();
        if (kept == null || kept == MapApi.StockId) return;
        if (kept != MapApi.RandomId && !Here(kept, 0, false, out string why))
        {
            MapApi.Log($"the map kept from last time, {kept}, stays unpicked: {why}");
            return;
        }
        PickAs(kept, "last time's pick", save: false);
    }

    /// <summary>
    /// The game's own bar button stays. A host who uses it while a map is picked has chosen one of
    /// the game's bars: the pick goes back to STOCK on the bar they chose.
    /// </summary>
    private static void WatchTheBarButton(LobbyController room)
    {
        if (Picked == MapApi.StockId || _wantBase < 0) return;
        int now = CurrentMap(room);
        if (now == _wantBase || now < 0) return;

        MapApi.Log($"the game's bar button moved the bar to {now}: the map goes back to STOCK");
        Picked = MapApi.StockId;
        _ownBar = -1;
        _wantBase = -1;
        _rolled = null;
        Check();
        Save();
    }

    /// <summary>What the table will play: the pick, once the gates and the host's own copy allow it.</summary>
    private static void Check()
    {
        string shown = MapApi.StockId;
        if (Picked == MapApi.StockId) _whyNot = "";
        else if (!Gates(out _whyNot)) { }
        else if (!MapApi.Enabled) _whyNot = MapWords.MapsOff;
        else if (Picked == MapApi.RandomId)
        {
            // A rolled map that is gone, or that a copy has since said it lacks while another map
            // suits everyone, is rolled again; the base moves with it, still in the lobby.
            var pool = Pool();
            if (_rolled == null || !pool.Contains(_rolled))
            {
                var room = Room();
                if (pool.Count > 0 && room != null) Roll(room, _rolled ?? _lastRandom);
            }
            if (_rolled != null && pool.Contains(_rolled)) { shown = MapApi.RandomId; _whyNot = ""; }
            else _whyNot = "no map to choose from";
        }
        else if (Here(Picked, 0, false, out _whyNot)) shown = Picked;

        Shown = shown;
        TableMap = shown;
        TableRandom = shown == MapApi.RandomId;
    }

    /// <summary>
    /// The lock (design §2.6): the house rules' own test, before the game's start reads CurrentMap.
    /// RANDOM is revealed here. A late lock, in the match, checks the loaded scene instead.
    /// </summary>
    private static void Lock(LobbyController room, bool late)
    {
        string live = null;
        bool random = Shown == MapApi.RandomId;
        string id = random ? _rolled : Shown;

        if (id != null && id != MapApi.StockId && MapRegistry.TryGet(id, out var def, out _))
        {
            int target = BaseIndex(def.Base);
            bool onBase = late ? SceneManager.GetActiveScene().name == def.Base : CurrentMap(room) == target;
            if (onBase && Here(id, def.Hash, true, out _))
            {
                live = id;
                SetTable(id, def.Hash, target, def.Name, random);
            }
            else MapApi.Log($"{id} is not played this match: the bar is not its base ({def.Base})");
        }

        if (live == null) SetTable(MapApi.StockId, 0, NoBase, "", false);

        _locked = true;
        _matchSeen = late;
        _unlockedSince = -1f;
        Live = live;
        WhyBar = null;
        if (random && live != null) _lastRandom = live;
        _keptFrame = null;   // the lock frame goes out at once
        MapApi.Log($"locked{(late ? " late, in the match" : "")}: this match shows {live ?? "the game's bar"}" +
                   (random ? " (RANDOM)" : ""));
    }

    /// <summary>Back in the lobby after a match, or a countdown that was called off.</summary>
    private static void BackInLobby(LobbyController room)
    {
        bool played = _matchSeen;
        Unlock(quiet: false);
        _keptFrame = null;
        if (played && Picked == MapApi.RandomId) Roll(room, _lastRandom);
        Check();
    }

    private static void Unlock(bool quiet)
    {
        if (_locked && !quiet) MapApi.Log($"unlocked: {(_matchSeen ? "back in the lobby" : "the start was called off")}, the pick {Picked} stands");
        _locked = false;
        _matchSeen = false;
        _unlockWhenBack = false;
        _unlockedSince = -1f;
        Live = null;
        WhyBar = null;
    }

    /// <summary>The table's map on the Steam lobby, for the list and shut channels, and over the channel, for the table.</summary>
    private static void Publish()
    {
        string key = _locked ? (TableMap == MapApi.StockId ? "" : TableMap)
                   : Shown == MapApi.StockId ? "" : Shown;
        if (key != _publishedKey && Table.Hosted(out var lobby) && SetKey(lobby, key))
        {
            _publishedKey = key;
            MapApi.Log($"the lobby says {(key.Length == 0 ? "STOCK" : key)}");
        }

        byte state = _locked ? StateLocked : StateLobby;
        string id;
        uint hash = 0;
        int baseIndex = NoBase;
        string name = "";
        byte flags = 0;
        if (_locked)
        {
            id = TableMap;
            hash = _tableHash;
            baseIndex = _tableBase;
            name = _tableName;
            if (TableRandom) flags |= FlagRandom;
        }
        else if (Shown == MapApi.RandomId)
        {
            // Before the lock a guest learns only that it is RANDOM, never which.
            id = MapApi.RandomId;
            flags |= FlagRandom;
        }
        else
        {
            id = Shown;
            if (id != MapApi.StockId && MapRegistry.TryGet(id, out var def, out _))
            {
                hash = def.Hash;
                baseIndex = BaseIndex(def.Base);
                name = def.Name ?? "";
            }
        }

        string sig = Signature(state, id, hash, baseIndex, flags);
        if (sig == _keptFrame) return;
        var body = new ModWriter().U8(Layout).U8(state).Text(id, MapApi.MaxIdLength)
                                  .I32(unchecked((int)hash)).U8((byte)baseIndex).U8(flags)
                                  .Text(name, NameBytes);
        if (ModNet.Keep(ModKind.Map, body)) _keptFrame = sig;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    /// <summary>
    /// The feature went off while this host's lobby key still names a map: empty it once. Clear()
    /// forgets _publishedKey and Publish() never runs again, so without this the key would outlive
    /// the map for the rest of the lobby.
    /// </summary>
    private static void RetractKey()
    {
        if (_publishedKey.Length == 0) return;
        try
        {
            if (Table.Hosted(out var lobby) && SetKey(lobby, ""))
                MapApi.Log("the lobby says STOCK (the maps feature went off)");
        }
        catch (Exception e)
        {
            MapApi.Log($"could not take the map off the lobby: {e.Message}");
        }
        _publishedKey = "";
    }

    private static bool SetKey(CSteamID lobby, string value) => SteamMatchmaking.SetLobbyData(lobby, MapApi.LobbyKey, value);

    private static string Signature(byte state, string id, uint hash, int baseIndex, byte flags) =>
        $"{state}|{id}|{hash}|{baseIndex}|{flags}";

    // ------------------------------------------------------------------ clients

    private static void Received(int from, ModReader body)
    {
        if (from != ModNet.FromHost || NetworkServer.active || RankedGuard.Near) return;

        int layout = body.U8();
        int state = body.U8();
        string id = body.Text();
        uint hash = unchecked((uint)body.I32());
        int baseIndex = body.U8();
        int flags = body.U8();
        if (body.Failed || layout != Layout || state > StateLocked) return;
        // The name came later in the body's life; one that is missing is fine.
        string name = body.Remaining > 0 ? ModReader.Plain(body.Text(), 32) : "";

        bool isMap = MapApi.IsMapId(id, Dev.Enabled);
        if (id != MapApi.StockId && id != MapApi.RandomId && !isMap)
        {
            MapApi.Log("the host sent a map this copy cannot read: the game's bar");
            id = MapApi.StockId;
            isMap = false;
        }

        _heard = true;
        _fromKey = false;
        bool random = (flags & FlagRandom) != 0;

        if (state == StateLobby)
        {
            // The host is back in the lobby a moment before this copy may be: the match's map stays
            // up until this copy has left the match's scene too.
            if (_locked && InMatch()) _unlockWhenBack = true;
            else if (_locked) Unlock(quiet: false);
            Shown = id;
            SetTable(id, hash, baseIndex, name, random || id == MapApi.RandomId);
            WhyBar = isMap && !Here(id, hash, true, out string why) ? why
                   : id == MapApi.RandomId && !MapApi.Enabled ? MapWords.MapsOff : null;
            // Each lobby frame is also the host asking what this copy has: a report sent during a
            // scene change can be lost (the ModNet header), and this one cannot.
            SayWhatWeHave(force: true);
            return;
        }

        Shown = id;
        SetTable(id, hash, baseIndex, name, random);
        _locked = true;
        _unlockWhenBack = false;
        _matchSeen = InMatch();
        _unlockedSince = -1f;
        string whyNot = null;
        if (isMap && Here(id, hash, true, out whyNot))
        {
            Live = id;
            WhyBar = null;
        }
        else
        {
            Live = null;
            WhyBar = isMap ? whyNot : null;
        }
        MapApi.Log($"the host locked {(isMap ? id : "the game's bar")}{(random ? " (RANDOM)" : "")}: " +
                   $"this copy shows {Live ?? "the game's bar"}{(WhyBar != null ? $" ({WhyBar})" : "")}");
    }

    private static void ClientTick(bool inMatch)
    {
        var room = Room();

        if (_unlockWhenBack && !inMatch)
        {
            _unlockWhenBack = false;
            if (_locked) Unlock(quiet: false);
        }

        // Back in the lobby: the host's lobby frame lets the lock go; a copy that hears nothing
        // (a shut channel, or a host that went quiet) lets it go itself a little later.
        if (_locked && !inMatch && room != null && !HouseRules.Locked(room) && (_matchSeen || _fromKey))
        {
            float now = Time.unscaledTime;
            if (_unlockedSince < 0f) _unlockedSince = now;
            if (now - _unlockedSince >= UnlockAfter * 2f) Unlock(quiet: false);
        }
        else _unlockedSince = -1f;

        // A change to this copy's own maps or its switch is told to the host at once.
        if (!inMatch) SayWhatWeHave(force: false);

        if (!_heard) ReadTheKey(room, inMatch);
    }

    /// <summary>
    /// A client with no word over the channel reads the lobby key once a second, as the house rules
    /// do. The key carries no hash, so the map is shown only when this copy has a map of that ID.
    /// Steam is asked only after the ranked check, and only about the table's own lobby.
    /// </summary>
    private static void ReadTheKey(LobbyController room, bool inMatch)
    {
        if (inMatch || Loopback.Active || _locked || ModNet.Open) return;

        float now = Time.unscaledTime;
        if (now < _nextRead) return;
        _nextRead = now + 1f;

        if (!Table.Modded || !Table.Lobby(out var lobby, out _)) return;
        string raw = Matchmaking.Clean(GetKey(lobby), MapApi.MaxIdLength + 1).Trim().ToLowerInvariant();
        string id = raw.Length == 0 ? MapApi.StockId
                  : raw == MapApi.RandomId ? MapApi.RandomId
                  : MapApi.IsMapId(raw, Dev.Enabled) ? raw : MapApi.StockId;

        Shown = id;
        SetTable(id, 0, NoBase, "", id == MapApi.RandomId);
        bool isMap = id != MapApi.StockId && id != MapApi.RandomId;
        WhyBar = isMap && !Here(id, 0, false, out string why) ? why : null;

        // The host writes the revealed map to the key at its lock; the load needs it before the
        // scene, so the lobby closing (or starting) is this copy's lock.
        if (room == null || HouseRules.Locked(room))
        {
            if (id == MapApi.RandomId) return;   // not revealed yet: read again next second
            _locked = true;
            _fromKey = true;
            _matchSeen = false;
            Live = isMap && WhyBar == null ? id : null;
            MapApi.Log($"the lobby key says {id} as the match starts: this copy shows {Live ?? "the game's bar"}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string GetKey(CSteamID lobby) => SteamMatchmaking.GetLobbyData(lobby, MapApi.LobbyKey);

    // ------------------------------------------------------------------ MapsHave (design §2.8)

    private static void Opened()
    {
        // The host hears from its clients; a client speaks once the host has welcomed it, and only
        // when it has maps (a host with a map picked asks everyone with its lobby frame anyway).
        if (NetworkServer.active) return;
        _saidCount = -1;
        if (MapRegistry.Count > 0) SayWhatWeHave(force: true);
    }

    /// <summary>Client: tell the host which maps this copy can show, with their hashes. Never blocks the table.</summary>
    private static void SayWhatWeHave(bool force)
    {
        if (NetworkServer.active || !ModNet.Open) return;

        int count = MapRegistry.Count;
        bool enabled = MapApi.Enabled;
        if (!force && (_saidCount < 0 || (count == _saidCount && enabled == _saidEnabled))) return;

        var have = new List<MapDefinition>();
        if (enabled)
            foreach (var def in MapRegistry.All())
                if (def != null && MapApi.IsMapId(def.Id, Dev.Enabled) && BaseIndex(def.Base) >= 0 && have.Count < MostReported)
                    have.Add(def);

        var body = new ModWriter().U8((byte)have.Count);
        foreach (var def in have) body.Text(def.Id, MapApi.MaxIdLength).I32(unchecked((int)def.Hash));
        if (!ModNet.SendToHost(ModKind.MapsHave, body)) return;

        if (count != _saidCount || enabled != _saidEnabled)
            MapApi.Log($"told the host this copy can show {have.Count} map(s){(enabled ? "" : " (custom maps are off)")}");
        _saidCount = count;
        _saidEnabled = enabled;
    }

    private static void ReceivedHave(int from, ModReader body)
    {
        if (!NetworkServer.active || from == ModNet.FromHost) return;

        int count = body.U8();
        if (count > MostReported) return;
        var have = new Dictionary<string, uint>();
        for (int i = 0; i < count; i++)
        {
            string id = body.Text();
            uint hash = unchecked((uint)body.I32());
            if (body.Failed) return;
            if (MapApi.IsMapId(id, Dev.Enabled)) have[id] = hash;
        }
        if (body.Failed) return;

        bool changed = !_reports.TryGetValue(from, out var before) || before.Count != have.Count;
        if (!changed)
            foreach (var pair in have)
                if (!before.TryGetValue(pair.Key, out uint h) || h != pair.Value) { changed = true; break; }

        _reports[from] = have;
        if (changed) MapApi.Log($"connection {from} can show {have.Count} map(s)");
    }

    // ------------------------------------------------------------------ what the picker shows

    /// <summary>
    /// The picker's status line, in the player's language, or null for none: for the host, whether
    /// everyone sees the map; for a guest, why it will see the game's bar.
    /// </summary>
    internal static string Status()
    {
        if (TableMap == MapApi.StockId) return null;

        if (NetworkServer.active)
        {
            int n = SeeTheBar();
            return n == 0 ? Words.T(MapWords.EveryoneSees) : Words.N(MapWords.OthersSeeBarOne, MapWords.OthersSeeBarMany, n);
        }

        return WhyBar != null ? Words.F(MapWords.YouSeeBar, Words.T(WhyBar)) : null;
    }

    /// <summary>The table's map's name for the picker: null for STOCK (the game's own bar name shows), RANDOM, or the map's name.</summary>
    internal static string ShownName()
    {
        if (TableMap == MapApi.StockId) return null;
        if (TableMap == MapApi.RandomId || (TableRandom && !_locked)) return Words.T(MapWords.Random);
        if (MapRegistry.TryGet(TableMap, out var def, out _) && !string.IsNullOrEmpty(def.Name)) return def.Name;
        return string.IsNullOrEmpty(_tableName) ? TableMap : _tableName;
    }

    /// <summary>
    /// Host: how many other copies will see the game's bar for the table's map. A copy with no
    /// channel counts; a copy that has the channel but has not reported yet does not, until it does.
    /// </summary>
    internal static int SeeTheBar()
    {
        if (!NetworkServer.active) return 0;
        string id = _locked ? TableMap : Shown;
        if (id == MapApi.StockId) return 0;

        var pool = id == MapApi.RandomId ? Pool() : null;
        uint hash = 0;
        if (pool == null && MapRegistry.TryGet(id, out var def, out _)) hash = def.Hash;

        int n = 0;
        int local = LocalConnection();
        foreach (var pair in NetworkServer.connections)
        {
            int conn = pair.Key;
            if (conn == local) continue;
            if (!ModNet.Hears(conn)) { n++; continue; }
            if (!_reports.TryGetValue(conn, out var report)) continue;

            bool sees;
            if (pool == null) sees = report.TryGetValue(id, out uint theirs) && theirs == hash;
            else
            {
                sees = false;
                foreach (string candidate in pool)
                    if (report.ContainsKey(candidate)) { sees = true; break; }
            }
            if (!sees) n++;
        }
        return n;
    }

    /// <summary>
    /// The map this copy would show if the match started now (the loader's pre-open in the lobby),
    /// or null. RANDOM gives null: nobody but the host knows it before the lock.
    /// </summary>
    internal static string Upcoming
    {
        get
        {
            if (_locked) return Live;
            string id = TableMap;
            if (id == MapApi.StockId || id == MapApi.RandomId) return null;
            return Here(id, _tableHash, _heard && !_fromKey && !NetworkServer.active, out _) ? id : null;
        }
    }

    /// <summary>The table's pick is RANDOM and nothing has said yet which map it is.</summary>
    internal static bool Untold => !_locked && TableMap == MapApi.RandomId;

    /// <summary>For the driver's <c>map state</c> and the log.</summary>
    internal static string Describe() =>
        $"picked {Picked}, shown {Shown}, table {TableMap}{(TableRandom ? " (random)" : "")}, live {Live ?? "none"}, " +
        $"locked {_locked}, upcoming {Upcoming ?? "none"}, why-bar {WhyBar ?? "-"}, rolled {(NetworkServer.active ? _rolled ?? "-" : "?")}, " +
        $"reports {_reports.Count}, see-the-bar {SeeTheBar()}, heard {(_heard ? "channel" : _fromKey ? "key" : "nothing")}, " +
        $"allowed {(Allowed(out string why) ? "yes" : $"no ({why})")}, holding {Holding}";

    // ------------------------------------------------------------------ the harness

    private static string Harness(string id)
    {
        id = (id ?? "").Trim().ToLowerInvariant();
        if (id.Length == 0) id = MapApi.StockId;
        if (id != MapApi.StockId && id != MapApi.RandomId && !MapApi.IsMapId(id, true))
            return $"'{id}' is not a map ID: the game's bar stays";
        if (!NetworkServer.active) return "only the host picks: the game's bar stays until the host says";

        // Settle the session first: a tick that sees the new session after this pick would wipe it.
        if (FeatureHealth.On(Feature.Maps) && !RankedGuard.Near && NetAllows(out _)) Settle(InMatch());
        _harnessWant = id;
        _harnessWantUntil = Time.unscaledTime + RestoreWithin;

        _restorePending = false;
        var room = Room();
        if (CanPick(room, out string why))
            return PickAs(id, "the harness", save: false) ? $"picked {id}, the table shows {Shown}" : $"{id} was refused (see the [maps] line above)";

        // The lobby may not say it is modded yet: pick as soon as it may.
        _harnessPending = id;
        _harnessUntil = Time.unscaledTime + RestoreWithin;
        return $"waiting to pick {id} ({why})";
    }

    private static string Why(LobbyController room) => CanPick(room, out string why) ? "it could have been" : why;

    // ------------------------------------------------------------------ the kept pick

    private static string PathOf()
    {
        if (_path != null) return _path;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder);
        string role = null;
        try { role = Environment.GetEnvironmentVariable("LIARSBAR8P_ROLE"); }
        catch { }
        // A test copy with a role keeps a file of its own, as PracticeRow does.
        _testFile = Dev.Enabled && !string.IsNullOrEmpty(role) && role.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        _path = Path.Combine(root, _testFile ? $"map-{role}.txt" : FileName);
        return _path;
    }

    /// <summary>Last time's pick, or null. Only the file's own line is read, and only a valid ID is believed.</summary>
    private static string Load()
    {
        try
        {
            string path = PathOf();
            if (!File.Exists(path)) return null;
            foreach (string raw in File.ReadAllLines(path))
            {
                int cut = raw.IndexOf('=');
                if (cut <= 0 || raw.Substring(0, cut).Trim() != "map") continue;
                string id = raw.Substring(cut + 1).Trim().ToLowerInvariant();
                if (id == MapApi.StockId || id == MapApi.RandomId || MapApi.IsMapId(id, Dev.Enabled))
                {
                    MapApi.Log($"the map kept from last time{(_testFile ? " (this copy's test file)" : "")}: {id}");
                    return id;
                }
            }
        }
        catch (Exception e) { MapApi.Log($"could not read the map kept from last time - STOCK: {e.Message}"); }
        return null;
    }

    /// <summary>Through a temporary file and a replace, as the BOTS choice is kept.</summary>
    private static void Save()
    {
        try
        {
            string path = PathOf();
            // A harness copy without a test file of its own never writes over the player's pick.
            if (Loopback.Active && !_testFile) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllLines(temp, new[] { $"map={Picked}" });
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception e) { MapApi.Log($"could not keep the map choice: {e.Message}"); }
    }

    // ------------------------------------------------------------------ small helpers

    private static void SetTable(string id, uint hash, int baseIndex, string name, bool random)
    {
        TableMap = id;
        TableRandom = random;
        _tableHash = hash;
        _tableBase = baseIndex;
        _tableName = name ?? "";
    }

    /// <summary>Everything back to STOCK, with no Steam call: near ranked, with the feature off, or after repeated faults.</summary>
    private static void Clear()
    {
        bool had = Picked != MapApi.StockId || Live != null || _locked;
        Picked = MapApi.StockId;
        Shown = MapApi.StockId;
        SetTable(MapApi.StockId, 0, NoBase, "", false);
        Unlock(quiet: true);
        _reports.Clear();
        _publishedKey = "";
        _keptFrame = Signature(StateLobby, MapApi.StockId, 0, NoBase, 0);
        _heard = false;
        _fromKey = false;
        _rolled = null;
        _ownBar = -1;
        _wantBase = -1;
        _restorePending = false;
        _harnessPending = null;
        _harnessWant = null;
        _holdUntil = 0f;
        _session = -1;
        if (had) MapApi.Log("the map is back to STOCK (ranked, the feature off, or the sync failing)");
    }

    /// <summary>The game's bar for a base scene, in CurrentMap's numbering, or -1 for a scene that is not one of the four.</summary>
    internal static int BaseIndex(string scene)
    {
        if (string.IsNullOrEmpty(scene)) return -1;
        for (int i = 0; i < BaseScenes.Length; i++)
            if (string.Equals(BaseScenes[i], scene, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static int LocalConnection()
    {
        try
        {
            var local = NetworkServer.localConnection;
            return local is null ? 0 : local.connectionId;
        }
        catch { return 0; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static LobbyController Room()
    {
        try { return LobbyController.Instance; }
        catch { return null; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool InMatch()
    {
        try { return Manager.Instance != null; }
        catch { return false; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CurrentMap(LobbyController room)
    {
        try { return room != null ? room.CurrentMap : -1; }
        catch { return -1; }
    }

    /// <summary>
    /// Press the game's own bar button until the bar is <paramref name="target"/>, never more times
    /// than there are bars, as the loopback harness does: the button also syncs the bar to every
    /// copy and plays its sound. Like the player's own click, it rewrites the game's saved bar.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool StepTo(LobbyController room, int target)
    {
        if (room == null || target < 0 || target >= BaseScenes.Length) return false;
        try
        {
            for (int i = 0; i < BaseScenes.Length && room.CurrentMap != target; i++) room.ChangeMap();
            return room.CurrentMap == target;
        }
        catch (Exception e)
        {
            MapApi.Log($"could not step the game's bar: {e.Message}");
            return false;
        }
    }
}

// ---------------------------------------------------------------------- the picker's parts (filled at the merge)
//
// MapPicker.cs asks these through partial methods so it built on its own. The answers come from the
// sync's own state, so the strip, the driver and the lobby key never disagree.

internal static partial class MapSync
{
    static partial void PickerCanPickPart(ref bool can) => can = CanPick();

    static partial void PickerPickPart(string id, bool keepGameBar, ref bool done, ref string why)
    {
        id = string.IsNullOrEmpty(id) ? MapApi.StockId : id;
        if (id == MapApi.StockId)
        {
            done = ToStock(keepGameBar, out why);
            return;
        }
        done = Pick(id);
        if (!done) why = CanPick(Room(), out string cannot) ? $"{id} could not be picked (see the line above)" : cannot;
    }

    static partial void PickerOthersSeeBarPart(ref int count) => count = NetworkServer.active ? SeeTheBar() : -1;

    static partial void PickerLocalViewPart(string id, ref bool sees, ref string why)
    {
        // A guest's own checks against what the host sent (the hash: "a different version", the base bar).
        if (!NetworkServer.active && id == TableMap && WhyBar != null)
        {
            sees = false;
            why = WhyBar;
        }
    }

    static partial void PickerShownNamePart(string id, ref string name)
    {
        if (id == TableMap && !string.IsNullOrEmpty(_tableName)) name = _tableName;
    }

    /// <summary>
    /// Back to STOCK from the picker: always allowed for the host before the lock, even with its own
    /// CUSTOM MAPS off (that is when the picker asks: the host can no longer see the map). With
    /// <paramref name="keepGameBar"/> the game's bar stays where it is (the strip broke); otherwise the
    /// host's own bar from before the pick comes back, as a STOCK pick through the arrows does.
    /// </summary>
    private static bool ToStock(bool keepGameBar, out string why)
    {
        var room = Room();
        if (!NetworkServer.active) { why = "only the host picks"; return false; }
        if (room == null) { why = "not in a lobby"; return false; }
        if (InMatch() || HouseRules.Locked(room)) { why = "the match is starting"; return false; }

        _restorePending = false;
        _harnessPending = null;
        _harnessWant = null;
        why = null;
        if (Picked == MapApi.StockId) return true;

        if (!keepGameBar && _ownBar >= 0)
        {
            if (!StepTo(room, _ownBar))
                MapApi.Log($"the game's bar would not go back to {_ownBar}: it stays on {CurrentMap(room)}");
            _holdUntil = Time.unscaledTime + HoldSeconds;   // the bar moved: Start waits, as after any pick
        }
        _ownBar = -1;
        _wantBase = -1;
        _rolled = null;
        Picked = MapApi.StockId;
        Check();
        Save();
        MapApi.Log($"the picker took the table back to STOCK{(keepGameBar ? " on the game's bar as it is" : "")}; the game's bar is {CurrentMap(room)}");
        return true;
    }
}
