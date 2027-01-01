# Liar's Bar: Fully Loaded (formerly the 8 Player Mod): Technical Notes

## Target build

| | |
|---|---|
| Steam AppID | `3097560` |
| Build ID | `24035789` (as of 2026-09-04) |
| Unity | 2022.3.27f1, HDRP |
| Scripting backend | **IL2CPP** |
| Networking | **Mirror** + FizzySteamworks (Steam P2P), kcp2k fallback |
| Voice | Dissonance (MirrorIgnorance integration) |

Vanilla hashes (backed up in `backup/vanilla/`):

- `GameAssembly.dll` — `542782A64107C13FF6FF12C5EDF018BBBE614BEA8BC03FA20093602E21D02D9C`
- `global-metadata.dat` — `119F7F0E9A8A882D8FCFE92BB281025137E1B81BB2D6C8302BF237BE3FACD084`

If these hashes change, the game updated and the mod must be re-verified.

## Modding approach

IL2CPP compiles C# to native code, so the game's methods cannot be edited on disk.
Everything is done with **BepInEx 6 (IL2CPP) + Harmony runtime patches**.

BepInEx regenerates readable "interop" assemblies into `BepInEx/interop/` on first
launch. Those carry the real type/method/field *names* but **not** the method bodies —
the bodies live as native code in `GameAssembly.dll`. Practical consequence:

- Names and signatures: fully available. Patch by name; survives most updates.
- Hardcoded literals inside methods: **not** readable without native decompilation.

That is why values were first discovered by *instrumenting at runtime* rather than by
reading constants. Most caps in this game turn out to be serialized Unity inspector
fields anyway, which can simply be written at runtime.

The ones that are not — the deck size and the seat number turn order wraps at — were
found by decompiling `GameAssembly.dll` with Cpp2IL, whose output resolves call targets
to real names. Those constants are immediate operands in machine code, out of reach of
any Harmony patch, so the mod rewrites them in memory at startup (`NativeCode`,
`DeckSizePatch`, `TurnOrderFix`). Every such write is guarded: the surrounding
instruction sequence must match exactly and be the only match in the method, or the fix
reports itself and is skipped.

The decompiler's output is the game's own code in readable form and is never committed.
What was learned from it lives in `docs/PLAYER-LIMITS.md`.

**The only programs the mod starts** are the game itself again, the same exe with the same
command line, from two places: the updater's restart after an update (`AutoUpdate.Restart`) and
the main-menu switch's restart after FullyLoaded is turned on or off (`FullyLoadedSwitch.Restart`,
which does not set the updater's restart mark); and the updater's short `cmd` file move after the
game quits (`AutoUpdate.OnQuit`). Each restart starts the new copy and quits the old one at once,
so there is never a second copy. Bots, and everything else, live inside the host's own game.

**FullyLoaded off** (`Plugin.LoadOff`): the config is bound and the ticker runs the switch, its
words and the test kit's parts, and nothing else goes on: no patch, no lobby key, no update check,
no ranked block.

## Architecture

The developers are Turkish, so expect Turkish identifiers (`MasaCards` = table cards, `Sansur` =
censor, `Sayilar` = numbers). (An older line here said the game's internal codename was "Velvet";
nothing supports that. Velvet is the developers' unreleased Velvet Room: the main menu's VELVET
ROOM button opens their "coming soon" panel, and the game's patch notes announce it as coming soon.)

**Update day:** run `tools/isil_out/updateday/preflight.ps1` (git-ignored) before anything else.
It checks names only. Build 27511429 showed why that is not enough: it compiled
`CustomNetworkManager.LobbyMaxPlayers` into the lobby's code (`LobbyCap`), which no name check
can see. So also compare which methods still call what the mod patches, and read the changed
bodies of every method the mod patches or reads. Build 27674055 (25 Dec 2026) did the same twice: the
request to go all in at Liar's Poker now goes out from inside `TexasGamePlay.ServerAllIn`, and a
Liar's Slots claim goes straight to `SpinGamePlay.ServerBid`. The methods the mod hooked until then
were still there, so nothing reported an error: only comparing their callers shows such a move.
Look for new scenes in the build and for the
VELVET ROOM button, which the main-menu switch is copied from, being changed.
The settings tab checks the game's settings classes' shape at load (its bullet below has the
lists to compare). The previews stay off on any build missing from `PreviewHub.Verified` until
they are checked again, and the preflight does not cover them: each preview finds the developers'
classes, methods and fields by name at run time, the bar walk's floors and walk areas were
measured on one build, and the developers may have changed or released what a preview shows.

### Networking / lobby

- `CustomNetworkManager : Mirror.NetworkManager`
  - `maxConnections` — **vanilla 4** (inherited Mirror field)
  - `List<PlayerObjectController> GamePlayers` — dynamic, no fixed cap
  - `GameMode Mode`, `int DeckMode`, `int DiceMode`, `int LobbyType`
- `SteamLobby` — `HostLobby()` calls `SteamMatchmaking.CreateLobby(type, maxMembers)`
  with **maxMembers = 4** in vanilla
- `LobbyController` — `List<> SpawnSlots` = **4** podium slots (lobby UI)
- `PlayerObjectController.InGameSlot` (SyncVar) — seat assignment, index into `Manager.Slots`

### In-game

- `Manager` (central, `NetworkBehaviour`)
  - `List<Transform> Slots` — seat transforms
  - `List<> Players`, `List<> NameTexts`
  - Per-mode seated-character lists: `DicePlayerPrefabs`, `PokerPlayerPrefabs`,
    `TexasPlayerPrefabs`, `ChaosPlayerPrefabs`, `ChaosDeckPlayerPrefabs`,
    `RoulettePlayerPrefabs`, `LiarsSpinPrefabs`, `MatchMakingPlayerPrefabs`
  - `int ActivePlayerSlot`, `int StartPlayerCount`
- `PlayerStats` — `int Slot`, `Health`, `Dead`, `HaveTurn`, `Winner`
- `CharController : NetworkBehaviour` — base for every per-mode gameplay controller

### Game modes (`CustomNetworkManager.GameMode`)

| Value | Mode | Manager |
|---|---|---|
| 0 | LiarsDeck | `DeckGamePlayManager` |
| 1 | LiarsDice | `DiceGamePlayManager` |
| 2 | LiarsChaos | `ChaosGamePlayManager` |
| 3 | LiarsPoker, gone since the 14 Nov 2026 update | was `PokerGamePlayManager` |
| 4 | VelvetRoom | `VelvetRoomManager` |
| 5 | LiarsTexas | `TexasGamePlayManager` |
| 6 | LiarsSpin | `LiarsSpinGameplayManager` |
| 7 | Arena | `ArenaGamePlayManager` |

The enum names are not the released names: 5 `LiarsTexas` is the released Liar's Poker and 6
`LiarsSpin` is Liar's Slots. 3 `LiarsPoker` was never released; the mod called it Two-Card Poker
and reached it by swapping 5 for 3 on the host as the match started. The game's Season 6 update
removed it, value, manager and art, so `TwoCardPoker.cs` is now a stub that answers as if the
released Liar's Poker were chosen.
Never pass 3 to `ChangeGameMode`: it writes `LastMode`, which the next lobby reads back.

### Deck construction (Liar's Deck)

Relevant members on `DeckGamePlayManager`:

- `void AddCards(List<int> types)` — builds the deck from a type list
- `int ToCardTypeBasic(int n)` / `int ToCardTypeDeck2(int n)` — index → card type mapping.
  **Do not patch these**: they are inlined into both deal methods at every site the deal
  uses, so a Harmony patch on them has no call site and never runs. The thresholds
  (6/12/18 basic, 8/16/24 deck2) are rewritten as immediate operands inside the deals
  instead — `DealBasicOrDevil` contains the block twice.
- `void DealBasicOrDevil()`, `void DealDeck2()` — dealing entry points
- `IEnumerator GiveCardPlayer()` — per-player card handout
- `void ResetRound(bool first)` — round setup
- `List<> MasaCards` / `ResetCards` / `OpenCards` / `ExtraCards`

Also present and potentially useful: `bool EditorSoloDeckTest(Manager mgr)` — a
developer solo-test hook.

## Verified findings

| Cap | Vanilla | Patched | Verified by |
|---|---|---|---|
| `NetworkManager.maxConnections` | 4 | 8 | plugin log at runtime |
| Steam lobby `maxMembers` | 4 | 8 | **Steam API** `GetLobbyMemberLimit` = 8 |
| `LobbyController.SpawnSlots` | 4 | — | runtime count |

## Things that are not obvious and cost a day each

- **Every mode's manager object is awake in the scene, whatever is being played.** So
  `manager.SomeGame != null && activeInHierarchy` identifies *nothing*. The only reliable
  discriminator is the gameplay component bolted onto the players — exactly one of
  `DeckGameplay`, `ChaosDeckGameplay`, `PokerGamePlay`, `TexasGamePlay`, … is added, and it
  is the mode. `TableHand.Playing()` is the single place that decides this; nothing else
  should ask the question its own way. It was got wrong four separate times before that rule
  existed.

- **The deal is not mode-independent.** Seven managers each carry their own copy of the
  card-handout coroutine, each with its own `new PlayerStats[4]` and its own four-seat
  cursor. See `docs/PLAYER-LIMITS.md` §4b. The caps, the turn order and the seat ring *are*
  mode-independent, and that fact was over-generalised into "so is everything else".

- **The lobby's deck arrow picks a game, not a ruleset.** `DeckMode 2` is dealt by
  `ChaosDeckGamePlayManager`, a different manager with a different round, which never calls
  `DeckGamePlayManager.ResetRound` — so anything hung off that hook simply does not happen
  there. Three variants are reachable: Basic, Devil, Chaos Deck.

- **The devil card's type value is `-1`,** not a value above the ordinary faces. Any
  "special cards come last" reasoning is backwards.

- **The venue is a host setting remembered in PlayerPrefs (`CurrentMap`), not a default.**
  There are four bars — `Game`, `Game_JaponBarı`, `Game_CinBarı`, `RusBari` — with four
  different rooms, and a test runs in whichever one that machine last played in.

- **This build ships colliding two-byte Mirror RPC hashes.** Mirror warns about one pair at
  startup, and the Chaos deck makes every client throw handling remote calls that arrive on
  the wrong component. It reproduces at four players: it is the game's, not this mod's.
  `RpcTrace` names the offending call and keeps the connection rather than letting Mirror
  drop everybody. One pair is `ChaosDeckGameplay::RpcSyncRevolverUi` and
  `ChaosDeckGamePlayManager::PlayHeartBeat` (26549): two seconds after every Chaos deck shot,
  every copy logs `Found no receiver for incoming ClientRpc [26549]`.

- **`LobbyController.UpdatePlayerCountInSteam` is never called: its body is inlined.** The game
  writes the lobby's `playercount` from the lobby's `OnStartClient`, `OnStopClient` and `Update`,
  so a patch on the method itself never runs (batch B3 found `JoinFix`'s logging postfix there
  silent all session). `playercount` counts bots; the lists read Steam's member count first.

- **A spectator camera added under the game's spectator camera parent joins A and D for free.**
  The game steps through that parent's children by index and wraps on their count, so
  `SeatCams` only puts a switched-off copy of each seat's winner camera there, made under a
  switched-off holder so it cannot wake and take the view for a frame. Anything that moves the
  game's spectator cameras (`DiceTable.SpectatorCams`) must skip the copies by name.

- **A class with a member called `Words` hides the word table.** Several features keep a table
  or method named `Words`; inside those, the word table is `LiarsBar8P.Words`. Everything the
  player reads goes through `Words.T`, `Words.F` or `Words.N` with its English text, and a line
  shown and logged at once is built twice: English for the log, the game's language for the
  screen (`Matchmaking.WhyNot(lobby, shown: true)`).

- **A test copy's "main window" is BepInEx's console, not the game.** A launcher that starts the
  game minimised and then places its main window places the console; the game's own window
  (`UnityWndClass`) opens where the game last saved it, which is the main screen, and comes back
  there whenever something restores it. Launched at 3440x1440 it covered the main screen. The kit
  now writes each copy's place into the game's saved window position before it starts it, starts
  copies at its small size, and names the place in `LIARSBAR8P_WINDOW_AT`; a copy with that set,
  a plain one as well, finds its game window by class and holds its place there every frame,
  minimised or not, without activating it (`Ultrawide.Spot`), and never asks for full screen. The
  kit starts no build without that hold (it looks for `Ultrawide.HoldsEveryCopy` in the plugin): at
  the first menu the game resizes its window to the saved size, and every size in its list is wider
  than the second screen, so 2.0.0, 1.1.3 or any older build would come up on the main screen.

- **A check every frame comes after the move.** The game shows its own window, centred on the
  screen it is on, the moment the plugins have loaded, and centres it again whenever it resizes it:
  a window wider than its screen is centred onto the next one. So the copy's hold also wraps the
  window's own procedure from `Plugin.Load` on, and turns every move Windows is about to make into
  a move to the named place, the parking place of a minimised window excepted.

- **Moving another process's window waits for that process.** `ShowWindow` and
  `SetWindowPlacement` on a window of another thread return only once that thread has handled
  them, so a guard that used them stalled with the window still on show whenever the copy was not
  pumping messages. The kit's guard posts its minimise (`ShowWindowAsync`), sets the restored
  place on a thread of its own, kills a copy whose window is still over the main screen a second
  after it was seen or is not answering, and writes a heartbeat the launchers require.

- **A window started minimised can still be activated.** `Start-Process -WindowStyle Minimized`
  asks for SW_SHOWMINIMIZED, which activates the first window the process shows (BepInEx's console)
  and so hands the new process the foreground. Start test copies with SW_SHOWMINNOACTIVE through
  `CreateProcess` instead, and leave the game window alone afterwards: restoring it from minimised
  let the game take the foreground by itself once the desktop had been idle past Windows'
  foreground lock. A minimised copy still renders and takes its screenshots.

- **The saved window place only counts on the monitor Unity remembers.** With no monitor
  remembered (no `UnitySelectMonitor` value), Unity opened a test copy on the main screen, centred
  there at its launch size, before the plugin had started loading, so the copy's hold could not
  reach it, and the guard killed it a second later. The kit writes the remembered monitor (1 is
  the second screen) along with the place before each start, and puts the machine's own value back
  afterwards; with it a copy opened wholly on the second screen. Unity's own `-monitor 2` argument, which
  would leave the saved state alone, was tried instead and is not used: it picks the right screen
  but ignores the saved place and opens the window in that screen's top left corner, where the
  frame's invisible 7 px border lies over the main screen, about 0.8 s before the plugin starts
  loading, and the guard killed that copy too.

- **A test copy can take the foreground with nobody touching it.** It happened twice in one run,
  during the menu load and as the lobby loaded, around the times the game applies its display
  settings.
  Of the calls that can do it, Unity's player imports SetForegroundWindow (two call sites),
  SetFocus, ShowWindow and SetWindowPos, and not SetActiveWindow or BringWindowToTop; the game's own
  code calls none of them. A held copy now answers in its own window procedure: every move or show
  goes without activation (SWP_NOACTIVATE), a click activates nothing (MA_NOACTIVATE), and every
  activation message is logged with its time. SetForegroundWindow cannot be turned down by a
  message, so `HeldFocus` hands a foreground the copy gets straight back to the window that had it,
  from a thread of its own that notes the last outside foreground window every 25 ms, since the
  game's thread stops while a scene loads. It never notes another held copy's window (each held
  copy makes a named mark the others look for), or two copies would pass the foreground back and
  forth, each counting a fresh steal, and the window in front would never get it back. It makes at
  most six hand-backs in any ten seconds. Unity can take the foreground as its window opens,
  before any plugin runs, so the launcher hands the copy the window that was in front when it
  started. No native code is patched. Windows' foreground lock
  explains less than it seemed: `SystemParametersInfo` can read a different value from the
  registry, so an idle desktop alone may not let a process through.

- **Every test copy runs on a desktop of its own.** Since batch K2 the launchers start each copy on
  the desktop `LiarsBar8P-kit` in the user's window station (`WinSta0\LiarsBar8P-kit` as
  STARTUPINFO's desktop), made if it is not there. Only the input desktop is ever drawn on a screen
  and only a window on it can be in front, so nothing a copy or Unity does can reach the user's
  screens or focus, which nothing inside the plugin could promise: Unity took the foreground
  as its window first opened, before any plugin had loaded. The game's own child processes, its
  console host and crash handler, inherit the desktop. The kit never switches desktops and changes
  no Windows setting. Three things follow. The launcher keeps its desktop handle until the copy has
  a window there: a desktop with no handle and nothing on it is gone at once, and a process whose
  desktop is gone before it joins cannot start. `EnumWindows` sees only the caller's desktop, so
  the guard and the watcher, which run on the main desktop, see no window of such a copy (the watcher
  writes ON THE OWNER'S DESKTOP for any window of a registered copy there, which must never
  appear), and the kit lists the copy's windows with `EnumDesktopWindows`. And `HeldFocus` hands
  nothing back on that desktop (`LIARSBAR8P_DESKTOP` tells it), since its target would be a window
  on the main desktop. The desktop goes by itself with its last process, which `stop-test.ps1`
  checks. A copy that can be seen, for picture work, takes `mm-launch.ps1 -Shown -OwnerDesktop`.
  The probe for it was `charmap.exe`, not Notepad: on this PC `notepad.exe` is redirected to the
  Store app (Image File Execution Options, AppExecutionAliasRedirect), which may not start where
  it is told. On that desktop the copies drew at the game's own cap of 60 frames a second, and
  their screenshots were whole pictures.

- **Never pipe a kit script into `Select-Object -First`.** PowerShell stops the script once it has
  that many lines: a `screen-settings.ps1 -Save` cut short that way (batch K2) saved the display
  settings and not the game's choices, so the restore after that run had no `LastMode` to put back.

- **`stop-test.ps1` restores the settings and drops the saved copy.** Its restore puts the game's
  choices and graphics quality back and deletes their saved copies, so a second launch under the
  same lock needs `screen-settings.ps1 -Save` again first. Without it (7 Nov, the board picture
  run) the second copy's mode and deck variant (`LastMode` and `DeckMode`, both 0 after it) had
  nothing to be put back from.

- **Two sessions share one game.** One install, one set of saved settings, one loopback port and
  room for two copies: only one session tests at a time. The kit's `lock.ps1 -Take <name> -For
  <what>` takes the test lock (one atomic create; of two takes at once exactly one wins), and every
  kit call after it sets `LIARSBAR8P_TESTLOCK` to that name. Starting copies, `deploy-test.ps1`
  (the lock check, then the repo's `deploy.ps1`, which names nothing of the kit), `restore-owner.ps1`
  (the installed plugin and config back from a backup, checked byte for byte), `screen-settings.ps1`
  `-Save`, `-Lower` and `-Restore`, and `stop-test.ps1` all refuse without it, and `stop-test.ps1`
  stops only the holder's own copies. The lock names the session's own process, so a lock whose
  session has ended can be taken over, with a line in the kit's lock log, and the new holder
  inherits its copies. `lock.ps1 -Release <name>` refuses until the holder's copies are gone, the
  game's plugin and config are the ones recorded at the take, and `screen-settings.ps1 -Check`
  finds the settings restored. `lock.ps1 -Status` says who holds it.

- **A bare test copy measures the game without the mod.** With `LIARSBAR8P_DEV=1` set, as the kit
  does, `LIARSBAR8P_BARE=1` makes `Plugin.Load` put on only the window hold, the kit's driver, the
  loopback harness, the ranked block and the self test's private lobby (`DiagAutoHost`), and the
  ticker run only those. A copy compared with a bare one at the same state shows what the mod itself
  holds. The config file's developer setting does not count for it, so a player cannot reach it. A
  bare copy hosts no public Steam lobby and joins none: the driver's `host`, `hostgame`, `quick`,
  `join` and `idjoin`, and the self test's `host` role, refuse there. With none of the mod's lobby
  parts its lobby would carry no modded tag, and the game's own list would show it to players
  without the mod. Its one Steam lobby is `hostprivate`, kept private as in a full copy. Below a bare
  copy, `mm-launch.ps1 -NoMod` starts the game with Doorstop's own switch off (`--doorstop-enabled
  false`, which this install honours: its `doorstop_config.ini` has `ignore_disable_switch = false`):
  no BepInEx and no mod, so no `coreclr.dll` in the process, no log and no console window. Nothing
  then holds its window, so it runs on the kit desktop only.

- **What a copy holds is the game's own, and its graphics quality decides most of it** (batch M2,
  6 Nov, one copy at a time on the kit desktop, `mem-run.ps1`). Full, bare and no mod at all agree
  within about 0.1 GB of committed private memory wherever they were compared: 8.9 GB at the menu
  (no mod 8.9 too), 10.2 GB in the lobby, 13.2 GB at a table at Ultra quality. The
  working set, what is actually resident, is smaller: 2.6 to 2.7 GB at the menu, 4.1 to 4.2 GB in
  the lobby, 7.7 to 8.2 GB at a table of one copy and its bots, and 10.1 to 11.0 GB for each of two
  copies at a table of two. Seats and characters barely count: 4 seats to 8 adds about 0.06 GB, and
  eight different characters hold no more than eight of one. Quality does: at an 8-seat table High
  (2) holds 8.5 GB private and 2.6 GB resident, Low (0) 7.0 GB and 1.7 GB, against Ultra's 13.3 GB
  and 8.0 GB. So the test PC's cap of two copies is the game at Ultra, and a player short of memory
  should lower the quality, not the table size. Two things these figures are not:
  - **The two-copy working sets are the test PC's, not a player's.** They are two copies of the
    game side by side on one machine, with the harness playing their seats. A player runs one copy,
    and the one-copy rows are the nearest to what theirs holds, at any table size.
  - **The no-mod menu figure was taken in a bigger window.** With no mod nothing holds a copy's
    window, so at its first menu the game sized it to the saved display size, not the kit's 960x540
    the full and bare copies were held at. Its 8.9 GB private agrees with theirs all the same; its
    working set is not a like-for-like comparison.

- **The harness's house rules need a settled lobby.** A lone host (`LIARSBAR8P_EXPECT=1`) chose
  `LIARSBAR8P_RULES` in the tick its hosting began, and the new session `HouseRules` noticed later in
  that same tick put the lobby back on CLASSIC: the first QUICK runs of batch M2 played CLASSIC, with
  `[rules] host picked QUICK` in the log and `match starts at Dice on CLASSIC` after it. With more
  copies the pick came minutes later and held. The harness now picks again before the start if the
  lobby has dropped it (`Loopback.KeepRules`, once a run). A test of a rule checks the log's
  `match starts at ... on <rules>` line, never only that the rule was asked for.

- **The game starts no match for one player.** On the host, the lobby's Start stays dark until it
  holds two players or more, all of them ready, and `StartGameOrReady` does nothing while Start is
  dark. So a lone harness copy needs at least one bot, and a bare copy, which has no bots, needs a
  second copy. The harness's `all N copies are here` line only says a start was asked for, and it
  is now said only when Start is lit; `[loopback] the match is up with N seats` comes once the match
  has its seats, in bare copies too, and is the line a test that measures a table waits for.

- **The display settings save in one place and reload from another.** Every save goes through
  `SettingsManager.SaveToPrefs` (Apply, closing the settings, quitting), and the size is a place
  in the settings' own list, so `Ultrawide` writes a wide place as the game's 1920x1080 there.
  The arrows only move the selector; Apply applies. F7 reloads the selector from the
  `PlayerPreferences` object, not from `SettingsManager`, so nothing that is meant to survive an
  F7 may be written into that object.

- **The mod's config is not a place to keep a player's choices.** Both installers delete
  `liarsbar.eightplayers.cfg` on every install, on purpose, so a stale setting can never survive
  an update. Anything the player chose and must keep goes under `%LOCALAPPDATA%\LiarsBar8P`, which
  no installer or uninstaller touches: the block list (`blocked.txt`) and the kept wide size and
  spent one-time pick (`display.txt`). A developer copy with a role keeps its own copy of each.
  The FULLY LOADED tab in the game's settings writes the cfg on purpose: its choices last until
  the next install, by the same rule. A choice that must survive an install still goes under
  `%LOCALAPPDATA%`.

- **The FULLY LOADED settings tab is appended to the game's own `SettingsMenu`, last, all or
  nothing** (`SettingsTab.cs`, rows in `SettingsTabRows.cs`). A prefix on `SettingsMenu.Awake`
  builds the toggle, page and rows from clean copies of the game's own (UiClone's settings mode)
  under a switched-off holder, and only when every part exists appends one `SettingsMenu.Tab`
  (`showApply` false); the game's own Awake then wires it like its own tabs (toggle listener, pad
  stops, LB/RB, up/down, left/right, A/Enter, B/Esc). The same screen is in three places: the main
  menu, the lobby's ESC menu (since the game's 19 Dec 2026 update, build 27511429) and a match's
  pause menu. Which one is decided by the screen's own scene when it wakes: with a pause menu above
  it, `SteamLobby` is the lobby and any other scene a match. The lobby and a match get every row but
  Max Players and Restart Now, so neither ever offers a restart; Mod Updates (GitHub build) is on
  those pages too and, as everywhere, is read at the next start. The previews' own setting,
  `[Previews] Show` (`Plugin.ShowPreviews`), has a row on the main menu's page only. The previews
  set themselves up at load only when it is on (`PreviewHub.Installed`), so turned on after a start
  with it off, its help says COMING SOON comes back at the next start. The Arena, ranked and preview
  guards are asked when their screen wakes and each time it opens: no tab in the Arena, with ranked
  near, or in a scene a preview has loaded (the bar walk's bar, a match's scene with no connection:
  `PreviewHub.OwnsScene`, and `OwnsSceneNamed` with the screen's own scene as it wakes, since the
  active scene can still be the main menu then); the game's own ESC menu keeps the lobby's keys and
  clicks off the lobby underneath while it is open. The screen is only ever found from its own
  component: the tab never reads or calls the game's `ChangeSettings`, which in the lobby sits on
  the scene's root object `LobbySettings`, apart from the screen, and gained a field in that update,
  and it holds no raw field offsets. A verify postfix checks `_stops` against
  `tabs`, a finalizer sees any exception from Awake, and three upkeep failures in a row take every
  tab out; each failure calls `FeatureHealth.Withdraw(Feature.Settings)`, so only the tab goes off
  and the cfg keeps working. The game's RESTORE DEFAULTS (found by its saved call to
  `SettingsRestoreDefaults.Restore` on `footerStop`) is hidden while our tab is open, because it
  resets the game's settings, never ours; a screen where it cannot be identified gets no tab. After
  a game update, compare the shape-check lists in `SettingsTab` (`TabFields`, `MenuFields`,
  `RowFields`, `MenuMethods`, `RowMethods`, and `SettingsRow.Kind` = Selector 0, Toggle 1, Slider 2,
  Button 3) with the new dump, then run `flset dump`. `Limits.Pin` keeps the Max Players this
  process started with, so caps, joins, the transport, the lobby's table size (`LobbyCap`), turn
  order, the deal and the lobby list never disagree; a change on the tab is saved at once and used
  from the next start, and Restart Now runs `FullyLoadedSwitch.Restart` (dry under the test
  harness: it logs what it would start and never quits). The test driver's `flset` commands (dump,
  open, tab, state, read, step, submit, click, set, nav, back, help, restart, reset, prefs, words,
  seatwords, room, and the kit-only guard, breaknext and fit) reach the same code a pad, a keyboard or a mouse
  does; `settings` and `flset open` open the lobby's settings through its ESC menu, as ESC does. The
  main menu's SETTINGS comes up through the game's own canvas transition, so `flset open` and
  `flset open look` (which leaves the tabs alone) answer there in the log once the screen is up and
  again a second later; `flset fit` lays out every help a page can show and names any cut short.
  The help area shrinks its words to fit, to 0.7 of its size at most: the face the game swaps in for
  Russian sets lines further apart, and at one fixed size a second line was cut to an ellipsis there
  (the in-game proof, 20 Dec 2026). When SETTINGS (or the lobby's or a match's) comes back with our
  tab as the last one used, the game's `FocusPage` runs before our rows are live and the selection
  stays on the menu behind it; for 1.5 s after our tab opens, while nothing on the screen holds the
  selection, the upkeep asks `FocusPage` again (`SettingsTab.Refocus`), and never once it does.
  The page's height stands nowhere as a number: with v4.1.0's third map row the help and the frame ran
  over the footer's line. `SettingsTabRoom` reckons it from the lines on the page and the room between
  the tabs' row and that line: rows as high as the game's own (44 units) while they fit, else lower,
  all alike (40 at the main menu with maps, on a 16:9 screen), 32 at the least, and with still more
  rows the whole page drawn smaller. The frame is centred as the game's own pages are. A row that comes
  and goes while the tab is open has its room from the start (`Row.KeepsRoom`, Restart Now), so no row
  above it moves away from under the pointer. `SettingsTab.MakeRoom` asks at the build, as the tab opens
  and four times a second after that, so a new screen size or the wide screens' scaling is followed;
  `flset room` measures the page as it is laid out and tries the mouse on every row.

- **A bot is a lobby object with a connection number below zero, and its seat is spawned with no
  owner.** `BotManager.IsBot` reads `ConnectionID < 0` (a SyncVar, so a client can ask it too);
  never the name. At the table the host knows its bots' seats by network id (`BotSeats.Is`); a
  client matches a seat's `Player_Id` to the lobby. Bot Steam ids are `Loopback.FirstId + 100000 +
  n`, clear of the harness's copies. `NetworkServer.Spawn(seat, lobbyPlayer)` refuses an owner with
  no connection, so `BotSeats.Spawn` calls the other overload with a null connection: the seat is
  then a real networked object, the server paths run (`isServer` is true on it), and its
  `NetworkAnimator` is driven by the server, so animator values set on the host reach everyone.
- **A seat with no owner has nobody to send its commands or receive its target calls.**
  `BotSeats.Calls` catches both in Mirror's `SendCommandInternal` / `SendTargetRPCInternal` and runs
  the body on the host through `RemoteProcedureCalls.Invoke` (a target call is a `ClientRpc` there).
  Target calls go by the table in `BotSeats.Rules`: Run, or Drop for anything that would paint the
  owner's own screen or hand the host a secret (`TargetSetDiceValues` is one). A name not in the table
  is dropped with one warning. The Dice rows are proven; the Deck and Chaos rows were read but not
  yet run; the Texas and Slots rows are the design's and unproven. `AsOwner` sets `isOwned` for one
  synchronous call on a seat only; a coroutine it starts runs unowned.
- **The bot brain calls the server-side bodies, not the commands.** `BotBrain` moves with
  `UserCode_*` (no hash can misroute them) and sends only the voice lines as real commands, which
  the redirect runs; the end-of-match `[bot]` line counts both. It reads only what the seat could
  know. `BotBehaviour`, `ModePlay` and `AimDrive` are test instruments for real seats now and skip
  bot seats, so a seat is never played twice; `BotBehaviour` lost the hand building that only bots
  used, and in batch B2 `AdvanceIfStuck`: the game's own throw passes the turn. `CountTheDeck` stays
  for the harness's people's seats only; a bot never reads another seat's hand. At the deck tables a
  bot's throw is the game's `ThrowCards` from its look pose, and its calls are `PlayLiarCommand` (the
  voice line, on its own) then `RequestCallLiar`, or `TryCallSpotOn` for the Devil's Deal after the
  game's own `CanCallDevilsDeal`, which shows nothing on any screen.
- **Liar's Dice, Liar's Deck and the Chaos deck take bots.** `BotManager.Unwelcome` names every other
  table, and a lobby that switches to one sends its bots away; take a table's line out when its brain
  passes. Each table needs its own patches on as well (`HiddenDice.On`; `BotSeats.ThrowsOn` with
  `TriggerOn` for Liar's Deck or `GunDownOn` for the Chaos deck), so a patch that fails after a game
  update keeps bots from that table only. In the
  lobby a bot holds only `Ready`: `Loaded` there means "back from a match", and the game answers it
  by re-seating the player and clearing both flags. In the match it is set `Loaded` once, as a
  person's copy does. The game's own dice arrows stop at 20 once a bid stands; the brain does too.
- **No bot comes or goes once the lobby has begun to start its match** (`BotManager.Starting`: the
  game's `gamestarted`, set by START and never cleared, since every lobby is a new scene; a ranked
  lobby's `countdownstarted`; Mirror's `NetworkServer.isLoadingScene`). START changes scene at once,
  and while the server changes scene the host's own copy is shown nothing newly spawned until the
  next scene is up, so a bot made after START reached `GamePlayers` (its `OnStartClient`) only at the
  table, where its `CmdSetPlayer` found no live lobby (it takes the first podium of
  `LobbyController.Instance.SpawnSlots` that is not `Dolu`, and names it in `SlotName`). It played
  the match with no podium of the lobby's, and back there the host's `PlayerObjectController.Update`,
  which re-seats a `Loaded` player with `SpawnSlots.First(s => s.name == SlotName)` every frame until
  that succeeds, threw "Sequence contains no elements" about 95 times a second. REMOVE BOT stopped
  it but left the bot on `GamePlayers`: the game's `OnStopClient` looks the podium up with
  `GameObject.Find(SlotName)` and threw before `GamePlayers.Remove`, and START, lit only while the
  list holds two to the table size and every one of them is ready, stayed dark with eight at the
  table (the in-game proof, 20 Dec 2026). So once the lobby is starting, every way of adding a bot
  refuses (`WhyNot`: ADD BOT, Quick Join's offer, HOST with BOTS, the test tools), ADD BOT and REMOVE
  BOT are hidden, the host's REMOVE BOT and Kick on a bot refuse (the test tools' `RemoveBot`, whose
  loops empty a table, does not), and the seats kept warm wait for the next lobby. A person let in
  at a full table still takes a bot's seat, more people than seats still send the newest bot away,
  and bots still leave a table they cannot play. Nothing needs putting right when a start is called
  off: a casual START cannot be, and no bot sits at a ranked table.
- **There are eleven characters, and two of them carry another's outfit setter.** The lobby's
  `Skins` list runs 0 to 10; 9 and 10 (Dubai and Rasim) have no outfits, and the `SkinSetter` on their
  seats reports another character's number. Ask the lobby object's `PlayerSkin` which character a
  seat is, never the seat's setter.
- **The game's own "Die" state does not exist.** A Liar's Dice seat's second drink calls
  `Animator.Play("Die")`, and the copy that runs it logs `Animator.GotoState: State could not be
  found`. That is the game's, for people as much as bots; the slump comes from the seat's `Dead`
  value, which `BotPuppet` sets for a bot.
- **`HiddenDiceLog` keeps dice values out of every log, at every table.** Before a mode takes bots,
  check that no log holds its cards, reels or hole cards either.
- **`HiddenDice` keeps every other seat's dice undrawn from each roll until a reveal starts, at
  every table.** It switches other seats' dice off as each round is rolled and keeps them off until
  a reveal starts, then switches back on only what it switched off. An earlier build checked at
  4 Hz instead, which came too late: `WaitforNextRound` clears the call flags and rolls in the same
  frame. A die's face pictures count among its renderers. The driver's `botstate` counts, for every
  seat on the host, the dice drawn (counts only); `dicewatch on` counts every frame in which another
  seat's die is drawn outside a reveal (the answer must be none); `dicerow` and `dicerowat N` list
  each seat's dice (faces only during a reveal). All three work only in the loopback harness.
- **Nothing in the game ends a bot's turn for it.** Only the owner's copy acts when a turn's clock
  runs out (in Liar's Dice it bids, inside `DiceGamePlay.DiceGame()`); `Manager.Update` counts
  `CountDown` down only while the active seat holds the turn and stops at nought, and a caller keeps
  the turn while the call is settled. So `BotTurnGuard` passes a bot's turn on (`NetworkHaveTurn =
  false`, `GiveTurn()`) once its clock, seen running this turn, is under one second outside a
  reveal, and then refuses new bots for the session. It reads only the turn and the clock, so it
  works when the brain cannot run. The driver's `botfail move` / `botfail brain` exercise it. At the
  deck tables it also stands aside while the game holds every move (`BlocksBidInput`), which it does
  while it makes the liar call itself for the last player still holding cards.
- **A person's turn can be lost as well, and the host then moves it on (`TurnRescue`).** A person's
  own copy makes the automatic move as the clock runs out. Since build 27674055 the game's host steps
  in itself at Liar's Deck and Liar's Slots, three seconds after nought, and `TurnRescue` leaves those
  two to it. At Liar's Poker, Liar's Dice and the Chaos deck the mod's host ends the turn after five
  seconds, or after twelve for a seat whose own move is under way: with the smallest move at the first
  two, and by passing the turn on at the Chaos deck. It asks `BotTurnGuard.Settling` first and stands
  down if that cannot be asked. A copy that has sent nothing for 1.5 s (`lastMessageTime`; a live one
  sends at least ten messages a second) is waited for, up to twelve seconds more: a move made in time
  may be on its way and still counts. The driver's `stall` and `hiccup` test it, and `rescues` counts
  the turns it moved on.
- **The player's own move can still arrive after the host's, and it must change nothing.** It takes a
  connection that hung for longer than that. A copy that only froze hears that its turn is gone
  before it moves. At Liar's Poker a late call is refused and so is the bullet that came before it
  (`FairStake`); a late fold is refused with everything behind it, and its player is told that the
  shot missed, or their copy would wait for the answer. At Liar's Dice the hand-on behind a late bid
  is dropped with it (`FairBids.HandOn`). At the Chaos deck the guest's copy has already put the cards
  away, so the host sends that guest its hand once more (`FairThrows.ShowAgain`). The driver's `hold`
  makes a guest's messages wait, and `tablestate` prints every seat as a copy has it.
- **A call that is refused takes its announcement with it (`FairCalls`).** A liar call is two
  commands, the announcement and the call. Both are judged by the same rule, so a call out of turn
  leaves the round as it was. The driver's `fair callorder deck|chaos|dice|spoton|spin late` sends
  both out of turn.
- **A call that was announced is the caller's last move of the turn (`FairCalls.HasCalled`).** The
  announcement leaves a mark on the seat until its next turn, and a throw or a second call behind it
  is refused: the call is settled once, on the cards it was about. At Liar's Slots the announcement is
  judged by the call's whole rule (`FairSpin.CallRefused`). The driver's `fair callorder deck|chaos
  twice` and `spin double` play both. A Devil's Deal (`CmdCallSpotOn`) has no announcement, so it
  leaves the same mark once the game has taken it (`DeckGamePlayManager.spotOnResolveActive` went up):
  with fewer than four cards down the game shows a warning and the seat plays on. `fair callorder
  deal` and `deal early` play both.
- **At Liar's Slots the message that ends a turn is judged too (`FairSpinHandOn`).** A seat hands on
  only the turn it holds, and once. An execution that is refused takes its message with it, and the
  seat keeps its turn. The "may bid" flag says nothing about an execution: the game's host doesn't
  ask for it, and the host and the player's copy don't change it at the same moment. The driver's
  `fair callorder spin claim|again|kill|nokill` play the four.
- **A hook on a method that only newer versions of the game have gets a class of its own
  (`NewerGame`).** Harmony looks up every target of a class before it patches the first, so one that
  is missing leaves the whole class out, and the checks in it that would have worked. Its
  `[HarmonyPrepare]` says whether this copy of the game has the method. `SpinGamePlay.ServerBid` and
  `TexasGamePlay.ServerAllIn` are there since build 27674055.
- **Liar's Poker shows each hand on the row of its number in `WinStats`, on every copy, and ships
  four rows.** A fifth number throws inside the host's message. `ShowdownRows` makes the missing rows
  on every copy once the match has started, and sizes them all as a hand is shown. Repeating the four
  rows on the host, as the mod did before, wrote the fifth hand over the first there and threw
  everywhere else.
- **The lobby list's buttons have a row of their own since build 27674055** (`footer/Buttons`, which
  lays itself out, BACK first). `LobbyFooter` finds them there or in the footer itself. The driver's
  `footer` lists them with their places on the screen; `menuagain` loads the main menu once more with
  the lobby object alive, which is when their saved clicks go dead.
- **A game member that an update renames fails the whole method that names it, as it is compiled.**
  The exception comes out of the call to that method, so a `try` inside the method never runs; only
  the caller's `try` catches it. That is why every `BotTurnGuard.Settling` overload (private flags
  such as `chaosThrowResolving`) is asked inside a `try` by its callers, and why ModTicker's two bot
  catches trip the bots. When the flags cannot be read, no bot moves and the guard passes a bot's
  turn once its clock has sat under a second for 20 s. `botfail settle` and `botfail tick` exercise
  both. This is exactly what the game's 19 Dec 2026 update (build 27511429) did to v3.2.1: it took
  out Liar's Deck's `liarResolveRoutineActive`, so the first Liar's Deck match with a bot tripped bots
  off in every mode until the game restarted. The flag was only ever written by the game, and
  `LiarCalled` and `BlocksBidInput` cover the same stretch, so it is no longer asked.
- **A bot's throw takes its own cards out of its hand.** At both deck tables a bot that throws
  without the look calls the server's hide for the cards it threw (`ServerHideCards` or
  `ServerChaosHideCards`) itself, so its hand is right however the throw was made. `botlook off`
  makes every bot throw that way.
- **`Manager.Players` is the server's roster.** On a client it is empty, so anything that runs on
  every copy finds the seats in the scene instead (`FindObjectsOfType<PlayerStats>()` or the mode's
  own component). `TableHand.Playing()` asks the roster, so on a client it says None. A first build
  of the dice hiding read the roster and hid nothing on any client.
- **Liar's Deck asks whether a seat has a connection before every trigger pull.**
  `DeckGamePlayManager.IsPlayerAvailableForRevolver` needs the seat's `connectionToClient`, so a bot's
  seat never pulled, after a lost call or in the devil card's volley, and the round went on as if
  it had pulled and lived. `BotSeats.Trigger` answers yes for a living bot's seat; the pull then
  runs on the host through the game's own branch for a seat with no connection. The Chaos deck has
  no such check.
- **The Chaos deck's aim mark is taken down by the seat's own copy.** `TakingAim` goes false only in
  `ClearAimStateAfterFire`, which runs from the shot's picture on each copy, and `CmdClearAimState`.
  A bot's stayed up after the chaos card's volley (a seat killed mid-volley keeps its mark too), so
  read the manager's `ChaosStarted`, `MasterStarted` and `chaosThrowResolving` for whether the guns
  are out, never a seat's mark. `BotSeats.GunDown` notes when the server fires a bot's gun
  (`ServerResolveFire`), and `BotPuppet` takes its mark down the server's way two seconds later.
- **A deck seat's hand is its switched-on card objects.** `cardTypes` is the deal and no throw shortens
  it; Liar's Deck 2 sends it back out by place when a round keeps the hands, with the places of the
  cards still switched on. The harness used to throw from that list and shorten it, which misplaced
  every card in Deck 2 and left its seats' hands full on every screen; it now throws from the card
  objects and takes the card from the hand the server's way (`TableHand.InHand`, `Hide`). A bot's
  throw picks its cards on the card objects (`Card.Selected`, and the hand's `selectedCards` in Deck
  2, which the game's throw reads there instead) and calls the game's own `ThrowCards` once its look
  pose is up.
- **Awards count bots.** `MatchStats` counts at the server bodies a bot's moves reach too, so a bot
  can take an award, as in a run where four of the five went to bots. Bots keep counting: awards are not for people only.
- **Test copies write the game's saved mode and character.** The lobby's mode and arrows save
  `LastMode`, `DeckMode`, `DiceMode` and `CurrentMap` in the game's PlayerPrefs, which a player's own game uses
  too, and a copy whose character the driver changes (`skinfor`) saves `LastSkin`. Read all five
  before a test session and put them back after it.
- **A changelog heading is `## vX.Y.Z — title`.** `release.ps1` takes a release's notes from the
  section headed with its tag (`v3.0.0`), and the What's New window finds a version's section by the
  same `## v` heading, so a section headed `## 3.0.0` would reach neither. `release.ps1` also refuses
  while any `## Unreleased` is left. A `### ` heading inside a section is drawn as a gold line in the
  What's New window.
- **Strict versions count only seated players.** The host's Start waits for a seated player on
  another version (they have a connection, so the game's kick reaches them), never for a Steam lobby
  member who is not seated: nothing on the host can remove one of those, and somebody who has not
  sat down yet is the arriving wait's, which has its own limit. A joiner leaves a lobby of the pool
  whose host shows another version, and also an untagged lobby whose host's own member data shows a
  mod version, which is what releases from before the pool publish.
- **A Liar's Deck host migration always deals a new round.** The game's own restore on the new host
  (`HostMigration.TryFinalizeDeckRoundRestore`) ends with `PrepareForMigrationHardReset` and
  `WaitforNextRoundMigration` once every seat has spawned, at every table, with the mod or without
  it. So the release notes promise no change there.
- **The pause screen's panels follow their canvas two frames late.** When a bar loads at a wide size,
  `UltrawideArt.FitCanvases` changes the canvases' scaling in the same tick as the panel pass, and the
  canvas only takes its new size a frame or two later, so the pass sized the fade, loading and credits
  panels from the old one (2488x1044 instead of 2584x1084 at 1032x432). The panel pass now runs again
  two frames after any canvas's scaling changes.
- **The test driver needs `LIARSBAR8P_MMTEST`, in loopback too.** Without it the copy reads no
  commands at all; `mm-launch.ps1 -Test idle` is enough for a loopback copy.
- **The game numbers its own four seats 0, 2, 3, 1 down `Manager.Slots`, and aims by number.**
  `StartGame` seats players down the list and gives each the number on the seat (`Slot.SlotID`), so
  two players get 0 and 2, across the table, and three get 0, 2 and 3. The Chaos deck's aim is a
  table by number (aim 1 = number + 1, aim 0 = number + 2, aim -1 = number + 3, mod 4) with three
  canned poses made for those chairs (`AnimHash.LookDirection` 1, 0, -1); its keys walk -1..1 and
  skip nothing. The mod renumbers every seat by list place as the table loads, because its ring for
  five or more is laid out by number. Until v3.3.0 the ring also re-spaced two and three players,
  and at three two of the players looked at one person and shot another or an empty chair. So at
  four or fewer `BaseTable` puts the game's own table back, poses and numbers - as the table loads
  when the lobby is that small, on the host just before `StartGame` seats anybody, and from the seat
  ring on every machine - and `RosterFix` leaves a gap in the game's own numbers alone. Anything that
  looks a seat up by number asks `BaseTable.SeatOf`, never `Slots[number]`: at the game's table the
  two differ. Anything that shows a player a seat's number shows `MatchBoard.SeatNumber`, the seat's
  place among the match's seats (1 and 2 at two players, not 1 and 3), never the number + 1; at four
  and above the two agree. The driver's `aimmap` prints, on each copy, where every seat sits and, for
  every aim the keys reach, who the shot would go to beside who the pose looks at; a developer copy
  prints it once per Chaos match as well (`[aimmap] ... -> PASS`).
  An aim phase opens on the game's own pick (ahead if somebody sits there, else right, else left, or
  the forced target), and the view only turns there once the revolver is drawn, about two seconds in:
  `aimmap watch` measures the screen once the view has settled (`held X.Xs`), never at one second.
- **In the Chaos deck a player who has emptied their hand can still be shot.** `Finished` is set when
  a seat throws or hides its last card (`ServerThrowCards`, `ServerChaosHideCards`) and cleared by the
  round's reset. `Manager.GetTargetPlayer(slot, checkdead: true)` leaves out the dead AND the finished,
  but `ServerResolveFire` fires at whoever is in the chair (`GetAim(aim, false)` first) and
  `ServerApplyShotToTarget` refuses only the dead: a finished player dies, a live round at a dead chair
  is thrown away. A forced shot (`ResolveForcedShotTarget`) goes to the last bidder unless dead. The
  game's opening (`GetFirstAim`) tries ahead, right, left for somebody still holding cards, then the
  same three for anybody in the chair, a dead one included; its keys walk -1..1 and skip nothing. The
  round's last call is the game's own: once every other player still alive has emptied their hand it
  calls liar for the last one holding cards (`GetAutoLiarCaller`), so the gun regularly comes to
  somebody while all the others are finished. At five or more the mod's keys, opening and readout went
  by `checkdead: true` until v3.3.0, so then the keys could not move, the aim opened across, the
  readout said nobody and the shot still hit whoever sat there (or was refused at a dead chair). The
  ring now goes by `AimRing.ShotAt`: in the Chaos deck anybody alive, finished or not; dead and empty
  chairs stepped over; the opening asks for somebody still holding cards first, then anybody alive.
  The standalone Chaos mode keeps `checkdead: true`, as its own shot does. The driver's `playout on`
  (host) makes every round end with that call; a developer copy logs each opening and what the keys
  reach (`[aimkeys] ... aim opens`) and checks the readout against the server's shot (`[aimhud]`).
- **A window of the mod's over the main menu holds the menu's input five ways, and never clears its
  selection.** The previews' windows (`Previews/`, `PreviewInput`) turn the event system's
  navigation off (Enter, Space or a pad's A would press the selected menu button underneath), switch
  off the menu canvas's `UIInputManager` (its own Submit, Navigate and Cancel actions on the same keys),
  the menu's `GamepadManager` (it reads the pad itself: the triggers skip the radio's song, the
  shoulders change the wardrobe's skin, which saves the game's PlayerPrefs) and the main menu's own
  `ChangeSettings` (its only frame resets every setting of the game on F7 while the main menu is up),
  and make the mod's update window and changelog wait, since a yes there restarts the game.
  Disabling the event system instead leaves `EventSystem.current` empty, and `UIInputManager.Update`
  (all it does is copy the selection) reads it unchecked. The update window does disable it, since it
  is drawn with Unity's immediate GUI, which no event system sees, so only that keeps a click on it
  off the menu underneath; with nothing else held, the window threw about 150 times a second in
  `UIInputManager.Update` for as long as it was up (the in-game proof, 20 Dec 2026), and that
  manager's keys and the pad manager's buttons still reached the menu. So it switches every
  `UIInputManager` and `GamepadManager` off first and back on after the event system
  (`UpdatePrompt.Hold`). Clearing the selection starts a fight with the canvas's `UIAlwaysSelect`,
  which selects the last selection again on every frame it is empty, and `UIInputManager`'s
  callbacks read the selection unchecked. The mod's own buttons there take no part in navigation, so
  a click on one never takes the menu's selection (a click anywhere empties it for a frame, as on the
  menu itself, and `UIAlwaysSelect` puts it back), and everything held comes back the frame after
  the window closes, so the key that closed it reaches nothing.
- **The Nexus Mods build says, once per version, that it doesn't update itself** (`NexusNote`,
  compiled only with `NEXUS`). Nexus Mods does not allow a mod to update itself, so that build has
  no updater, and its players are told so at the main menu's own page, with the GitHub releases
  page's address and OPEN GITHUB. It waits for the page to be clear (no table, connection, join,
  ranked or Arena; no settings screen, Steam connection panel or ranked matchmaker; no changelog,
  which goes first through `WhatsNew.Pending`; no preview and no question from the switch) and three
  seconds more. It is drawn with Unity's immediate GUI from `VersionHud`, like the update window,
  and holds the menu the same way: every `UIInputManager` and `GamepadManager` switched off, then
  the event system; all of it back the frame after it goes. Enter and a pad's A are OPEN GITHUB, Esc
  and B are OK (the pad by place, `PreviewPad`), and nothing answers in its first 0.75 s. An answer
  is kept in `nexus-note.txt` under `%LOCALAPPDATA%\LiarsBar8P` (a developer copy with a role keeps
  `nexus-note-<role>.txt`), never in the game's PlayerPrefs; leaving the page unanswered brings it
  back later. Its height follows its words and its buttons' words shrink to fit, so no language is
  cut. That build's Mod Updates row on the FULLY LOADED tab is an action row with a fixed word where
  a value would be (`Row.ValueWord`) and a deed of its own on the second press (`Row.Act`): the same
  page. A developer or harness copy never opens a browser: `NexusNote.Open` logs `[nexusnote] would
  open <url>` instead. The driver's `nexusnote state|reset|open|ok|link|key enter|esc|a|b|fit` works
  it; `deploy.ps1 -Nexus` builds that build into `bin\nexus`.
- **A pad's buttons in the previews are read by their place on the pad, not their number.** The
  developers' code inside the previews and the game's menu read the pad through the Input System by
  place (the bottom button, the right one); Unity's older input numbers buttons as an Xbox pad does,
  and on a pad numbered otherwise (a PlayStation pad without Steam's Xbox emulation numbers Cross 1)
  the bottom button was the developers' pour and throw and the window's B at once. `PreviewPad` takes
  a button by its Xbox number and reads that place on any pad the Input System knows, and the number
  only when there is none. The game's Vertical axis has the left stick but not the pad's arrows,
  which are an axis of their own, so the previews' lists read the arrows there too.
- **A class of the developers' unreleased code is asked for by name before its interop type is
  touched.** The first touch of most interop types, their class pointer store included, looks the
  class up and has the game set it up at once, unchecked, its own static set-up included. So a class
  a later build lacks would crash the game there instead of keeping one preview shut, and a preview
  that only says whether it can open could run the developers' code for every player who sees the
  main menu. (The interop leaves that step out for the networked classes, as for the game's
  `Manager`: their static set-up, which registers their network calls with Mirror, runs the first
  time their own code does, such as reading their `Instance`.) Each preview finds its classes in the
  game's own tables first (`IL2CPP.GetIl2CppClass`, then methods by name and argument count) and
  touches an interop type only after that, and `PreviewHub` asks the previews at all only on a game
  build they were checked on.
- **The two arcade previews are hosted by the mod, never by the developers' own hosts for them.**
  Those keep the records in the game's PlayerPrefs, written on every new record, and one of them quits
  the game from the arcade's EXIT. The previews make the arcades' engine-free machines themselves,
  keep the records in the mod's own storage (`PreviewStore`) and close their window on EXIT.
- **A struct the game's code takes by reference must sit on the stack.** Il2CppInterop passes a `ref`
  or `in` struct argument as a raw pointer to the caller's variable, without pinning it, so a field of
  a managed object passed that way can be moved by a garbage collection during the native call. The
  bar walk copies its state into a local, passes that, and copies it back.
- **The bar walk is the one preview that loads scenes.** The bar comes up in place of the main menu
  (loaded in the background by its build index, then checked by name) and is quieted in `sceneLoaded`,
  after the bar's Awake and OnEnable and before any Start: its settings script, pause menus, voice
  chat and anything else that could leave, quit, save the game's settings or open the microphone are
  switched off there, and every collider on its camera too. It is walked with the developers'
  unreleased movement code at its own tick rate and default tuning around a character controller, on
  floors and walk areas of the mod's own, since the bars have few colliders of theirs. It goes back
  with `LoadScene("SteamTest")`, the game's own way back from a bar, after moving Mirror's network
  manager (kept across scenes since the menu made it) into the bar's scene, as Mirror itself does when
  the game leaves a table for the menu, so the menu makes a fresh one. A kept one wins over the menu's
  new one, and its lobby code still points at the last menu's buttons: HOST GAME then throws in the
  game's own code until the game restarts. While it holds a bar, and until
  the main menu is back after it, `PreviewHub.OwnsScene` keeps the mod's table, lobby and bot parts
  and the FULLY LOADED settings tab out, and a Steam join request is turned down. A walk left while
  its bar loads leaves the main menu usable, so the game can start a connection of its own before
  that bar arrives (JOIN, Quick Join, HOST, or a Steam invite, which is let through then): scenes
  come up in the order they were asked for, so the first one after is the walk's bar, and it is
  quieted whatever the connection; any other scene first means it is not coming, and no later bar is
  ever taken for the walk's. The connection's own scene comes next; should the connection end first
  (a join refused, a host gone), nothing of the game's would take the player out of a quieted bar,
  so the walk watches that bar for a minute and, once no connection runs and no scene is on its way,
  takes them back to the main menu itself. It never acts in any other scene or while a connection
  runs.
- **The slot machine preview shows the game's own paytable with its coin words written over.** The
  rules, sign, paytable, countdown and lever sounds are the game's; the cabinet, reels and symbols are
  the mod's. The payouts are worked out from the rules as multiples and every text on the paytable is
  read back: one that still says coins is not shown.
- **A preview that shows the game's own 3D characters films them itself.** The previews' window covers
  the menu with its dark backing, so THE OLD REVOLVER TABLE draws its characters with a camera and
  lights of its own into a picture the window shows, far above the menu's scene (out of the menu's
  cameras' view and above the game's ground fog). Its copies are made under a switched-off holder
  and every one of the game's scripts is taken off before they are ever switched on, so none of the
  game's code runs on them and Mirror never sees them. The camera keeps the menu's own volumes, so the
  picture waits about a second and a half for the game's automatic exposure.
- **A see-through shade over the menu hides much less than its alpha says.** The game blends in
  linear colour, so a 0.96 black still let the menu's white words read through at about a fifth of
  their brightness, across a preview's own lines. The previews' window backing is solid for that.
- **The interop's copy of a game struct can be a byte shorter than the game's.** It gives each field
  the game's place but gives the struct no size, so .NET ends it at its last field where the game
  pads it to its widest one: a struct of a double, a float, a byte, a float and three one-byte
  fields is 23 bytes in .NET and 24 in the game. Reading an array of them through the interop's
  indexer then slides a byte further off with every element (the piano's test bot read nonsense
  times and lanes). Read such arrays at `il2cpp_array_element_size` from the first element instead.
- **A game model copied from its files can arrive without its look.** The old revolver table's
  revolver draws pure white (its material's picture is not in the game's files) with an error-magenta
  cylinder (no material at all). The preview gives those parts a plain gunmetal of its own, made from
  the gun's own HDRP material and destroyed at the close; a part whose picture is there keeps it.

## Known constraints

1. **Every player must run the mod, with the same `MaxPlayers` value.** Mirror
   requires host and clients to agree on spawned objects and seat indices; a vanilla
   client in a modded lobby will desync.
2. **Game updates can break it.** Patches are name-based rather than offset-based,
   which survives most patches, but re-verify after every update (check the hashes above).
