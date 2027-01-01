# Changelog

Every player in a lobby must run the **same version**. The running version is shown in game,
beside the game's own version on the main menu, in the lobby's bottom bar and on the Tab board,
and every player is warned at the top of the screen when someone's build differs.

**What v1.0.0 means here.** It was going to be reserved for the first release proven with
eight people in a Steam lobby. It is not that, and saying so plainly is better than quietly
moving the goalposts: eight people on eight machines had still never happened then. What it does
mean is that every mode a player can choose has been played through at every table size from
one to eight, in every bar, by eight separate copies of the game holding eight real network
connections — and that the mechanics inside those modes, not merely the seating and the
dealing, were watched doing their job. Five real people on five real machines played this
build's predecessor over Steam. Eight people on eight machines came later, in October 2026, when a
group of eight played at one table and reported what went wrong (issue #2, fixed in v1.1.2).

Versions that were once numbered 1.x and 2.x were folded into the same 0.x line to make
room — `1.x.y` became `0.1x.y` and `2.x.y` became `0.2x.y`, so the order is unchanged: what
was v2.1.0 is now v0.21.0. Nothing else about those releases changed.

## v4.1.1 — In step with the game again

- **Works with the game's updates of 25 and 28 December.** The update of 25 December moved several
  things that the mod relies on. This version follows it, and was played on the game's version of
  28 December.
- **Liar's Poker: an all-in counts for everybody again.** Since 25 December, a player who joined
  somebody else's all-in at another player's table was turned down without a word, and their hand
  wasn't shown.
- **Liar's Poker: every hand is shown at the showdown.** There is one row for each hand still in,
  up to eight, on every player's screen. Before, there was only room for four.
- **No more turns that never end.** If a player's clock runs out and their game doesn't make a move
  for them, the host's game now ends the turn a few seconds later: with the smallest move at Liar's
  Poker and Liar's Dice, and by passing the turn on at the Chaos deck. At these three, a player whose
  connection stops for a moment gets longer, so their own move still counts.
- **Calling a liar no longer stops the table.** A call that can't count is now dropped, and the round
  goes on. At Liar's Slots, a call or an EXECUTE that the game allows is no longer turned down.
- **A call is judged on the cards it was about.** Once a player has called a liar or made a Devil's
  Deal, nothing that comes after it changes what the call is judged on. The next player's turn comes
  when the call is settled.
- **Liar's Slots: spins are shown again after a survived death spin.** Until now, everybody else
  stopped seeing that player's reels for the rest of the match.
- **Liar's Slots: claims are checked by fair play on the game's new version as well.**
- **The previews open again.** After every update of the game they stay closed until they have been
  checked. All seven were opened on the current version.
- **The turn line no longer names a player who has just died.** It stays empty until the next deal.
- **The lobby list after the game's update:** the BLOCKED button is back, the mod's version has its
  place again, and QUICK JOIN works on every return to the menu.

## v4.1.0 — The maps, rebuilt

- **Works with the game's update of 24 December.** A game update closes all previews until they
  have been checked. All seven were opened and played on the new version, so they are open again.
  The game's new countdown for Liar's Roulette keeps the top of the main menu to itself: the mod's
  news sits below it, and a click on it asks first, just like the LIAR'S ROULETTE button.
- **Fuller, more realistic rooms.** Seven of the eight custom maps are rebuilt from wall to
  wall: a night watch's tavern in The Hollow Keep, a divers' club in The Drowned Observatory,
  a card club in Neon Vice, and more to look at from every seat. The Crafting Lodge keeps its
  look, with small faults fixed.
- **Real-looking views outside.** A cathedral city under the moon, a reef full of life, Main
  Street at sunset, a rainy city at night, a storm at sea, and fighter ships over the desert.
- **Sharper textures.** Signs, prints and the views outside were blurrier than they had to be on
  every custom map, most of all at the lower quality levels. Now they are sharp at every level,
  and so is the loading picture. A map's pictures take up to about 50 MB of graphics memory.
- **The Last Horizon looks out at a black hole now.** Its glowing gas turns outside the
  windows, in front of clouds from real photographs of space.
- **No more fish in the room.** In The Drowned Observatory all sea life now stays outside the
  glass.
- **A fight outside The Hollow Keep.** On a broken bridge beyond the hall, a lone knight stands
  against a giant while you play.
- **The Hollow Keep's fallen vault looks like stone now.** Where the roof has come down, it ends in
  broken masonry under the night sky instead of thin, jagged edges. The stray dark room behind a
  doorway is gone.
- **The names over the players are easy to read everywhere.** On the custom maps a soft dark
  shade lies behind the name, the rank and the bullet count, so they no longer vanish in front
  of a bright window, a sun or a lantern.
- **Faces are easier to read at the lowest quality level.** On the custom maps, mouths and chins no
  longer sink into black there.
- **Every custom map has its own Liar's Bar - Fully Loaded sign,** and a match opens on it: the
  camera waits at the sign, then flies to your seat at the table.
- **The game's own bar no longer flashes up before a custom map.** The loading picture stays
  until the map is ready, for up to 20 seconds on a slow PC.
- **Every custom map has its own sound:** the sounds of the room, a short piece of music at the
  start, and very quiet music during the match. All of it is set low so that voice chat stays
  easy to hear. Switch off **Map Music** in the Fully Loaded settings and you hear the game's own
  music instead; the others at the table keep theirs.
- **Nobody is given the turn before the deal any more.** In Liar's Deck the first seat had it for
  a few seconds before the first cards came, from the second match in a row on.
- **The turn line in the top left corner waits for the first turn.** It used to name a player
  while the match was still opening and the cards were being dealt, and mostly the wrong one.
- **Bots pull the trigger when they fold in Liar's Poker.** A bot that folded said its line and
  then froze for the rest of the match, its gun half loaded. Now it loads its bullets, fires, and
  dies or plays on, like everyone else.
- **Bots in Liar's Poker act out their turns.** They never touched their cards before, and a raise
  only made their stake go up. Now they pick up their cards, load the bullets of a raise or an all
  in, and swap a card where everyone can see it. What they hold stays hidden.
- **The Fully Loaded tab fits its screen again.** With the rows for the maps, its page in the
  settings ran over the line at the bottom. In a match, the tab's name now has the same letters
  as the tabs beside it.
- **The download is bigger.** It is now about 200 MB, up from about 105 MB, and most of that
  is the maps.

## v4.0.1 — Custom map fixes

- Cards stay visible when they spread across the table and when someone plays a hand. All eight maps now leave room for the cards without changing the game's physics.
- Returning to the lobby no longer turns off custom maps when the game reapplies settings as the previous map closes.
- Custom map ambience and effects play at 70% of their previous levels. Music, voices and the original bar are unchanged.
- The stone floor in The Hollow Keep now continues through the doorway opposite the breach.

## v4.0.0 — Eight custom maps

- **Choose a new setting for your table.** The host can select a map in the Fully Loaded
  lobby or choose Random. Guests see the selection before the match. Choose Stock or
  use Switch Bar to go back to the game's own bars.
- **Eight original rooms** come with their own tables, chairs, lighting and animated
  views. Play in Hollow Keep, Twin-Sun Cantina, Crafting Lodge, The Drowned Observatory,
  Dead Man's Saloon, Neon Vice, The Blackwake or The Last Horizon.
- **Keep playing together.** Guests without the matching map see the original bar.
  The rules, cards and seats stay the same for everyone. You can switch off custom maps
  or lower Map Effects in the Fully Loaded settings.
- **The maps ship with the mod.** If a previous GitHub updater installed only the plugin,
  accept the map download when prompted and restart the game, or run the installer again.
- **Windows installer fixes.** Installing from a separate folder backs up the mod's old
  settings in `LiarsBar8P-settings-backups` under the game folder. Reinstalling clears
  duplicate plugin copies, and running the installer after extracting into the game
  folder keeps the files you just extracted.

## v3.3.1 — The previews on the game's latest update

- **COMING SOON (PREVIEWS) is back.** Liar's Bar updated again on 21 December, a few hours after
  v3.3.0 came out, and the previews switch themselves off on a game version they haven't been
  checked on, so the entry was hidden. They are now checked on the new version and show again.
  Everything else in v3.3.0 already worked on it.

## v3.3.0 — The Liar's Roulette update, settings in the game and previews

- **Tables of five to eight start again.** The game's December update built its four-player limit
  into the lobby itself, so above four the host's START stayed dark and a fifth player was turned
  away at the door. Fully Loaded puts your table size back in all three places the lobby keeps it.
  Liar's Roulette keeps its own limit. Should a later game update move them again, the mod holds
  tables to four rather than leave half of it working.
- **Bots play Liar's Deck again.** The update took out a flag the bots read at Liar's Deck. The first
  match there with a bot stopped every bot, and bots then stayed off at every table until the game
  restarted.
- **At a table of two or three, your shot goes to the player you're aiming at.** Fully Loaded
  used to spread two or three players evenly round the table, but the game's own aiming in the Chaos
  deck is made for its four chairs, so a player could look at one person and shoot another, or an
  empty chair. At four or fewer the table is now exactly the base game's: its own four chairs, two
  players face to face, three in three of the four chairs. The game's aim, its look left, ahead and
  right, and the finger all point at whoever sits there. Tables of five to eight keep the mod's own
  aiming.
- **At five or more, you can aim at players who have played out their hand.** In the Chaos deck the
  mod's aiming counted a player with no cards left as out, though the game's shot still hits them. So
  when everyone else still in had emptied their hand, A and D could not move the gun, the line on
  screen read "Aiming at nobody", and the shot went to whoever sat across anyway, or at a player who
  was already out, wasting a live round. Now the keys reach everyone still alive, the aim never opens
  on a player who is out while there is someone to shoot, and the line always names the player your
  shot will hit.
- **Dead Man's Spin is back** in Liar's Slots' house rules. The update renumbered the spin it changes,
  so the rule switched itself off; the mod now finds the spin by name, so a renumbering can't take it
  away again.
- **LIAR'S ROULETTE now offers to turn the mod off.** Liar's Roulette is out, and it is played on the
  developers' own servers, so Fully Loaded still stays out of it. Press LIAR'S ROULETTE (on ENTER THE
  BAR's page) and the main menu comes back with the FULLY LOADED switch reading TURN OFF AND
  RESTART: one click, or one press on a controller, and the game restarts as the base game, Liar's
  Roulette included. Before, it only said why, in the lobby list. Doing nothing changes nothing.
- **The Liar's Roulette preview is gone**, now that the game has its own Liar's Roulette. Its
  `[Liars Roulette] Preview` line is taken out of your settings file.
- **The lobby's new ESC menu comes first.** While it is open, clicking your character at a table of
  five or more and the Y or N answer to Quick Join's offer of bots wait for it, as the game's own
  lobby keys do.
- **SAVE BUG REPORT is in the lobby's settings too**, now that the lobby has its own.
- **ADD BOT and REMOVE BOT step aside once START is pressed.** A bot added while the match was
  loading came back to the lobby with no place of its own: the game's log filled with errors until it
  was removed, and START could then stay dark with eight at the table.
- **The update window no longer fills the game's log with errors** while it is up, and a
  controller's buttons no longer reach the main menu under it.
- **The Nexus Mods download says where automatic updates are.** Nexus Mods doesn't allow a mod to
  update itself, so that download never has. Once for each new version, the main menu now says so,
  with the address of the GitHub download, which does update itself, and OPEN GITHUB to open it in
  your browser (or OK to carry on). Mod Updates on the FULLY LOADED tab says the same and opens it
  too.

### Settings in the game

- **A FULLY LOADED tab in SETTINGS.** At the main menu, in the lobby's ESC menu and in a match's
  pause menu, the game's own SETTINGS screen has a FULLY LOADED tab, last in its row (LB/RB or Q/E
  reach it). Every player setting is there, so the settings file no longer needs editing: Coming
  Soon (Previews) (main menu only), Lobby Search, Emote Cooldown, Allow Bots, Auto-Ready, Kick
  Cheaters, Max Players and Mod Updates (in the Nexus Mods download, which doesn't update itself, it
  opens the GitHub download's page instead). Each change is saved at once.
- **Max Players changes when the game restarts.** This game keeps the number it started with,
  so a table is never set up for two sizes at once; Restart Now restarts the game for you. It's
  on the main menu's tab only.
- **Installing again resets them, as before**: the installers write the settings file afresh.
  An update from inside the game keeps them.
- **If a game update ever breaks the tab, only the tab switches off**, the main menu says so,
  and the settings file keeps working.
- The update window and the lobby list point to the tab, and a lobby on a newer version no
  longer says the game will offer the update when Mod Updates is Off.

### Coming soon: previews

- **COMING SOON (PREVIEWS)** is a new entry on the main menu, under the FULLY LOADED switch. It lists
  previews of the developers' unannounced and coming-soon content: things the game already has in its
  files but hasn't released. Each opens in a window over the main menu and runs from the game's own
  code and files, offline and on your PC only. They're shown by Fully Loaded and none of them is the
  developers' finished feature: they will change or go when the game releases them.
- **Nothing in them goes online.** No coins, no Steam lobbies, nothing sent anywhere, and the game's
  own settings are never written: high scores and choices are kept by the mod, in
  `%LOCALAPPDATA%\LiarsBar8P\previews`. They open only on the main menu and close the moment anything
  else starts. ESC leaves a preview, and so does a controller's B (or START, where B is the
  preview's own).
- **THE ARCADE SHOOTER**: the developers' unreleased arcade game, played from their own code. Silent;
  P or SELECT pauses.
- **THE BARTENDER GAME**: their unreleased arcade game about serving drinks, from their own code, with
  stand-in pictures drawn by Fully Loaded. Silent.
- **THE PIANO**: their unreleased piano. Play along to its songs, or play freely with the mouse, the
  keyboard or a MIDI keyboard you pick. No coins, no prizes, and only you hear it.
- **THE SLOT MACHINE**: their unreleased slot machine's own rules, sign, paytable and lever sounds, in
  a cabinet with reels drawn by Fully Loaded. Played for nothing: no bet and no winnings, only the
  line's multiple.
- **DARTS**: their unannounced darts, from their own code, with a board and darts drawn by Fully
  Loaded. Silent.
- **WALK THE BARS**: walk around the game's four bars, moving the way the developers' unreleased
  content moves, with their switched-off Christmas and Halloween decorations put up if you like. A
  Fully Loaded extra built from their parts, not their feature.
- **THE OLD REVOLVER TABLE**: the developers' early, unused revolver table. Its three characters,
  Bristle, Foxy and Toar, and the animations made for it, with the game's own revolver sounds. The
  table itself is no longer in the game, so it can't be played, and its blood isn't shown. The
  revolver is drawn in a plain stand-in colour, as its own look is missing from the game's files.
- **The entry shows only on a game version the previews have been checked on**: after a game update
  it stays hidden until an update of Fully Loaded has checked them again. To hide it yourself, turn
  off Coming Soon (Previews) on the FULLY LOADED tab in SETTINGS, at the main menu.

## v3.2.1 — The Liar's Roulette preview comes to life

- **The bots in the Liar's Roulette preview come to life.** In this version of the game only
  Scubby has all of Liar's Roulette's animations, so the other characters sat frozen, or slumped
  into an empty pose whenever the game asked for one they lacked. In the preview they now use
  Scubby's: the bots stand for the opening and sit down, press their buttons and pull their green
  levers when they bet, and slump when they're shot. Three characters with a few animations of
  their own keep theirs, so they don't stand up, press, lean in or celebrate, and use Scubby's
  only to die.
- **They keep moving all match.** Between bets the bots look round at their desks, their
  neighbours and the wheel. While the ball runs, many of them lean in to watch it and the others
  wait. When it drops, the winners have their moment, and the bots that can see whoever was
  condemned turn to watch, you included. Only in your own preview.
- **Your view stays put.** Pressing your buttons or pulling your lever no longer drops your view
  under the desk for a moment.
- **The leaderboard counts who is there.** Through the first round it read "100 ALIVE" with 90 at
  the table; now it shows the real count from the start.

## v3.2.0 — Bots at every table

- **Bots play Liar's Poker and Liar's Slots too**, so every table can be filled with them. At Liar's
  Poker a bot stays in with a bullet or folds, takes its Coward's Fold, swaps a card now and then,
  goes all in with a strong hand and answers anybody else's all in. At Liar's Slots it spins, claims
  what its reels show or bluffs a little, and calls out claims it doesn't believe. Like every bot, it
  knows only what its own chair knows, and nobody sees its cards: if a game update ever stops the mod
  keeping them hidden, bots stay away from Liar's Poker on that version. Hosting with BOTS, ADD BOT
  and Quick Join's bots work at these tables as well.
- **Host a game with bots.** HOST GAME has a new BOTS row, 0 to 7: your lobby opens as the type
  you picked with that many bots already seated, and anyone who joins takes a bot's seat. You pick
  the table and house rules and press Start as usual. It remembers your choice; 0 hosts exactly as
  before.
- **Quick Join offers bots while you wait.** When Quick Join opens a lobby and nobody turns up in
  its first 45 seconds, it asks whether to play with bots meanwhile (Y or A for yes, N or B for
  no). Yes fills the table to four with bots and the lobby stays listed, so the next person takes
  a bot's seat. A lobby with bots shows how many on its row in the lobby list, like +3 BOTS.
- **Steam achievements don't count while a bot is at the table**, for anybody at it, host or not.
  A table of only people works exactly as before.
- **Inviting friends has no dead ends.** COPY INVITE, beside the lobby's ID, copies a ready-made
  invite in your language: the mod's name and version, the ID to type into JOIN WITH ID, and where
  to get the mod. A Steam invite accepted while the game is closed now takes you to the table once
  the main menu has settled (unless you have gone to another table first, or the game has been
  open for ten minutes by then). A friend without the mod is told in the lobby chat where to get it,
  and a table on another version names its version and says whether you or the host must update.
- **Update and come back.** Turned away from a table on the newest release, you are offered it
  there and then: yes installs it, restarts the game and takes you back to that table. The main
  menu also says when tables on a newer version are open.
- **FULLY LOADED is part of the main menu's neon sign now.** It glows under LIAR'S BAR in neon
  letters drawn to match the sign's own: tall, narrow and leaning back, every stroke a pair of glass
  tubes with the red glowing between them. It flickers, dims and goes dark with the sign, and is
  drawn sharp at every screen size up to 3440x1440 and beyond. The version moved to where the game
  keeps its own small print: beside the game's version at the bottom left of the main menu, in the
  bar along the bottom of every lobby, at the right of the lobby list's footer, and at the foot of
  the Tab board. In Liar's Slots, which has no Tab board, holding Tab shows the version at the top.
  The strip at the top of the screen now shows only when there is something to say: an update, a
  player on another version, a saved bug report, or a feature that's off on this game version. The
  installers' last words now say where to look for the version.
- **The installers and uninstallers stop when Vortex manages the game,** changing nothing, and
  name the files Vortex left there, to delete if you no longer use it. Fully Loaded isn't
  installed with Vortex: on Nexus Mods, use Manual Download.
- **Two-Card Poker isn't coming back.** The game's Season 6 update removed it, so the Poker tab
  stays the released Liar's Poker. v3.1.0 said it would return; that is no longer planned.
- **Where the settings are.** The settings file the installer writes holds only MaxPlayers and
  VerboseDiagnostics. Every other setting is added the first time you start the game with the mod:
  start it once, then edit the file with the game closed. README and INSTALL.txt now say so, and
  MaxPlayers 9 to 16 are marked experimental, since no table above eight has ever been played.
- **Official downloads, and antivirus.** README and INSTALL.txt list the only places Fully Loaded
  is published, GitHub, Nexus Mods and GameBanana, and say what to do when an antivirus blocks
  BepInEx's winhttp.dll and the game can't load the mod.
- **A Liar's Roulette preview.** The main menu has a LIAR'S ROULETTE (PREVIEW) button: Liar's
  Roulette played alone on your own PC against the game's own bots, by the game's own rules. Nothing goes to the
  developers' servers, and nothing of the mod plays in it: its bots, house rules, seats, awards,
  Tab board, fair-play checks and logging all stand aside in Liar's Roulette, and Steam
  achievements don't count there. The match ends back at the main menu. The button only appears
  on a game version the preview has been checked on, and never with Easy Anti-Cheat in the game.
  Once the official Liar's Roulette opens, the button reads PLAY LIAR'S ROULETTE and offers to
  turn FULLY LOADED off to play it there. It's heavy: in testing, the game used about 13 GB of
  memory during a preview match. To hide the button, set `Preview = false` under
  `[Liars Roulette]` in the settings file.

### When the game updates

- **A game update that breaks part of the mod now switches off only that part, and the main menu
  says which.** Every part checks at start whether it went on in the game you have, and a part
  that didn't is no longer offered: no ADD BOT if bots can't sit, no rule arrows if house rules
  can't run. The main menu shows one line, such as "FULLY LOADED: 2 features are off on this game
  version: bots, house rules", and Save Bug Report lists every part and whether it loaded.
- **Tables above four only with every part they need.** If any part that seats more than four
  players didn't go on, your game keeps every table to four for that session, hosting and joining
  alike, says so on the main menu, and the version beside the game's own reads MAX 4.
- **Everyone at a table agrees on what's on.** When bots, house rules, awards or the Tab board
  are off on any player's game, the host doesn't use them at that table.
- **If Easy Anti-Cheat becomes part of Liar's Bar, FULLY LOADED switches itself off** before it
  changes anything, and the main menu says why. Only the FULLY LOADED switch is left. The
  installers don't install into a game that has it.
- **Liar's Roulette, when it opens:** its button offers to turn FULLY LOADED off and restart the
  game, since it's played on the developers' servers. The mod's lobby, seat and table features
  stay out of it.

## v3.1.1 — Fixes at Liar's Slots, Liar's Dice and Liar's Poker

- **Liar's Slots no longer logs an error every frame while someone plays Toar.** The game's Toar at
  that table lists outfit pieces it doesn't have, and every copy at the table stopped on them every
  frame, all match long. The mod leaves the missing pieces out.
- **A bot's dice are there at the Liar's Dice reveal.** A bot with the first turn of a round could
  bid while its cup was still being shaken, which cut the shake short and kept its dice hidden all
  round, so the reveal showed none of them. Bots now wait for their cup to settle before they move,
  as a person's keys do.
- **No error after someone else's card swap in Liar's Poker.** The game only tells a swapped card
  to the player who swapped it and to the host, but its swap animation looked the card up on every
  copy at the table, so each other player's game logged an error at every swap. The mod skips that
  step where the card isn't known; the swap looks just the same.

## v3.1.0 — Works with Liar's Bar's Season 6 update

- **Works with the game's 14 November update (Season 6).** That update moved and renamed a large
  part of the game's code, so v3.0.2 stopped loading part of the way through: lobbies stayed at
  four, and much of the rest never switched on. Eight seats, bots, house rules, awards, the Tab
  board and fair play all work again.
- **The update check now starts first.** v3.0.2's check came last, so it never ran on the new game
  and could not offer this update: if you are reading this after updating by hand, that is why.
  From now on a game update that breaks part of the mod can't also stop the fix reaching you.
- **Liar's Deck 2 and Chaos 2 are on the game's own deck arrows now**, for everyone, so the mod no
  longer adds Deck 2 there or keeps it to tables where everyone has the mod. Deck 2, Chaos and
  Chaos 2 all seat eight, and the house rules treat Chaos 2 as a Chaos table: Chaos Storm puts a
  second chaos card in either deck.
- **Bots call liar at the Chaos deck.** The game's update changed the chaos card: thrown, it stays
  face down like any other until somebody calls it, and only then does everyone take aim. Bots now
  throw it as a bluff and call often enough for the shooting to start.
- **The lobby's outfit arrows are gone**: the game has its own SKINS tab in the lobby now.
- **Two-Card Poker is coming back soon.** The game's update removed its table, cards and all, so
  the Poker tab is the released Liar's Poker for now. Its plate still reads LIAR'S POKER.
- **START works at a table of five or more.** The updated lobby hid the button above four players.
- **Ranked stays off while Fully Loaded is on**, including the searches the new ranked screen
  starts by itself, and the Arena's ranked screen.
- **Fair play:** the game now settles every revolver pull in Liar's Deck and Liar's Poker on the
  host by itself, and fills in each chat line's name, so the mod leaves those to the game. The
  mod's own messages in the chat now come from FULLY LOADED.

## v3.0.2 — Liar calls work again in Liar's Dice and Liar's Slots

- **Fixed: a liar call froze Liar's Dice and Liar's Slots.** When anyone but the host called a player a liar (or called spot on in Liar's Dice), the table stopped and only restarting the game got out of it. The host's fair-play check counted the call as out of turn, because the game ends the caller's turn as it announces the call. The host now accepts a call that the caller announced on their own turn, so the check still turns away calls made out of turn. Reported in issue #5.

## v3.0.1 — Turn Fully Loaded off without uninstalling

- A **FULLY LOADED: ON / OFF** button on the main menu. Click it twice to turn the mod off: the game restarts and plays exactly like the base game, ranked included, with only that button left. Click it twice again to turn everything back on.
- The **RANKED** button now says to turn Fully Loaded off on the main menu, instead of telling you to uninstall.

## v3.0.0 — Fully Loaded: bots, house rules, awards and fair play

- **A new name: Liar's Bar: Fully Loaded.** It is the same mod, with the same eight seats,
  the same lobby pool and the same settings, and it updates itself as before. The tag at the top
  of the screen now reads **FULLY LOADED**, and so does the label on each row of the lobby list.
  The seat count is still in the pill beside it.
- **Ranked is off while the mod is installed.** The ranked button now says so and opens the lobby
  list instead, so a copy with the mod never plays there. To play ranked, start the game without
  the mod.
- **The shorter emote wait only applies at tables where everyone has the mod.** Anywhere else your
  emotes keep the game's own 12 seconds.
- **Liar's Deck 2 is back.** The game's own fourth deck table is on the deck arrows again: right
  from Chaos, or left from Basic, with a mouse or a controller. Seven cards each, and your hand
  carries over from round to round, nothing new dealt, until no more than one player still has
  cards. Its card, its help page and its sound are the game's own. Characters that only hold five
  cards in their hand, Gerk and Rasim among them, are given room for all seven. Only the host can
  choose it, only at a table where everyone has the mod, and it stays chosen when the table comes
  back from a match. A lobby that stops being one where everyone has the mod goes back to Basic
  after 20 seconds.
- **The Poker tab's plate says LIAR'S POKER.** The game's own plate there is a picture that still
  reads TEXAS, the name Liar's Poker had before it came out. It now carries the mode's real name,
  in Russian and Simplified Chinese as the game's own loading tips write it. It only changes what
  you see, so it shows at any table, with the mod or without it.
- **Two-Card Poker, a table the game carries but never put on a menu.** The Poker tab now has
  arrows like the deck tab's, stepping between LIAR'S POKER and TWO-CARD POKER, an
  older bluffing game of its own: two cards each from a deck of 21, swap or pass, then challenge,
  call liar or show down, and the best hand takes the shotgun. Its table, cards and sounds are the
  game's own, and the ? beside the tab opens a rules page for it. Everyone plays as Scubby there,
  the only character the table was made for. Only the host can choose it, only at a table where
  everyone has this version of the mod, never near ranked, and never with bots. It always plays
  CLASSIC house rules, and the rules row says so. It stays chosen when the table comes back from a
  Two-Card Poker match. A new lobby starts on the released Liar's Poker, and so does a lobby that
  comes back from any other match, or that stops being one where everyone has this version of the
  mod, after 20 seconds. Other players see the choice on their own lobby screen.
- **The mod speaks Turkish, Russian and Simplified Chinese.** Its words follow the language chosen in
  the game's own settings, and change as soon as it does: the tag, the lobby count, the update window,
  the ranked notice, Quick Join and the lobby list's messages, the turn line, the line that says who you
  are aiming at, the Tab board, the awards, the house rules row, the wardrobe, the block list, the
  version warning and the What's New window. Russian is drawn in the game's own face for Russian, and
  its counts take the form Russian gives each number. These translations are machine made: corrections
  from native speakers are very welcome.
  Mode names, the mod's name and the presets CLASSIC, QUICK and HARSH stay as they are, and so does
  anything sent to the whole table's chat, since everyone there may read a different language.
- **Once you are out, A and D walk round the table.** The game's own spectator cameras now come
  with one for every other seat, the same camera the game cuts to when that seat wins, in every
  mode, so you can watch each player in turn instead of only the game's fixed views. They show
  what anyone at the table could see: hands, dice, reels and hole cards stay as hidden as they are
  from a chair. Only at tables where everyone has the mod. Liar's Poker with four players or fewer
  keeps just the game's own views, and so does Two-Card Poker at any size.
- **The copy icon beside LOBBY ID now copies the ID every time**, and says *(Copied)* for a moment.
- **JOIN WITH ID says what is wrong** when what was typed or pasted cannot be a lobby ID, instead of
  doing nothing or trying to join a lobby that does not exist.
- **The main menu says how many FULLY LOADED lobbies are open**, and how many players are waiting in
  them, beside ENTER THE BAR. It is looked up once a minute while the menu is up, counts only lobbies
  you could join, and says nothing at all when there are none. With `ShowUnmoddedLobbies` on it is
  not shown.
- **A host who accepts an invite no longer leaves their own lobby untended.** It goes on being
  shown as alive, shut while a match runs and opened again after, and players without the mod are
  still turned away. When you stop hosting it closes, as it would have without the invite. Before,
  all of that stopped the moment the invite was accepted, and the lobby was never closed.
- **The tag at the top of the screen steps aside from the lobby's round help button** in Liar's
  Poker and Liar's Dice, where the two used to touch.
- **Save a bug report with one press.** Save Bug Report in the settings, in the menu and during a
  match, or F11 anywhere but ranked, writes a short file to `BepInEx\bug-reports` in the game
  folder, and the top of the screen says where. Attach it to an issue instead of the whole log. It
  holds the mod's own recent log lines and a few plain facts (versions, mode, table size, system,
  language). Names, Steam and lobby IDs, file paths and anything that looks like a key are taken out
  first, and nothing is sent anywhere. The newest five are kept.
- **The log no longer records players' names.** The mod's lines now name players by seat, so
  `LogOutput.log` is safer to share as well.
- **Change outfit in the lobby.** At a table where everyone has the mod, two arrows at the top
  right, under Ready, step your character through the wardrobe's outfit sets, and everyone sees the
  change at once. It carries into the match and is still on when the table comes back to the lobby.
  A controller's D-pad up and down do the same. Dubai and Rasim have no outfits to choose from, so it
  does not show for them. Right after you change character it waits for the new one, so it never
  dresses the character you just left.
- **Hold Tab to see the whole table.** During a match at a table where everyone has the mod, hold
  Tab for a board of everybody seated: name, still in or out, and the two numbers that matter in
  that game. Cards in hand and shots survived in Liar's Deck, cards and the chamber in the Chaos
  deck, lives and each player's bid in Liar's Dice, bullets and folds in Liar's Poker. On a
  controller, hold the button that shows the hints in Liar's Slots; the key hint at the bottom of the
  screen shows that button while you play with one. In Liar's Poker, Tab (LB on a
  controller) still opens the game's hands chart, and the board sits beside it. Liar's Slots keeps
  its own leaderboard, which is always on screen. A player who leaves stays on the board, marked
  LEFT. The cards in each hand come from the host, so they show when the host has this version too.
- **Awards at the end of a match.** The win screen now names up to five award winners: Best Liar,
  Lie Detector, Nerves of Steel, Luckiest, Sharpshooter, Spot On, Card Shark and more, depending on
  the game. Every screen at the table shows the same ones. Nobody gets more than two, and nobody who
  left before the end gets one. At a table where everyone has the mod, the win screen stays up for
  15 seconds instead of 10, so there is time to read them. You see awards when the host's version
  has them too; anyone on an older version sees the game's own win screen as before. There are none
  after the host has left in the middle of a match.
- **House rules.** At a table where everyone has the mod, the host picks CLASSIC, QUICK or HARSH
  with two arrows at the top left of the lobby, beside LEAVE. Everyone sees the choice there, with a
  line saying what it does at the table picked, and the room is told in the chat. CLASSIC is the
  game as it ships. Every new lobby starts on CLASSIC, a lobby Quick Join opens included, and
  nothing is saved. The choice is fixed once the match starts and stays for the next match. If
  anyone in the lobby is on another version of the mod, the table plays CLASSIC until they leave,
  and the lobby says so. Start stays unlit for 5 seconds after a change, so nobody starts into
  rules they have not seen. A lobby with house rules says QUICK or HARSH on its row in the lobby
  list, and when two lobbies are equally full, Quick Join picks the CLASSIC one. On a controller,
  the D-pad's up and down stay with the wardrobe, so the arrows take the mouse or a Steam Deck's
  trackpad. What QUICK and HARSH do:
  - Liar's Deck, Basic and Devil: QUICK gives 15-second turns, a revolver with 4 chambers instead
    of 6, and 3 cards each instead of 5. HARSH gives 15-second turns and a revolver with 3 chambers.
    Deck 2 is the same without the shorter hand.
  - The Chaos deck: QUICK gives 15-second turns and a 4-chamber revolver. HARSH gives a 3-chamber
    revolver and two chaos cards in every twelve instead of one.
  - Liar's Dice: QUICK gives 15-second turns and 3 dice each instead of 5. HARSH gives 3 dice each
    and one drink and you are out.
  - Liar's Poker: QUICK gives 15-second turns, and every hand starts on 1 bullet instead of none,
    so even a Coward's Fold can kill. HARSH starts every hand on 1 bullet and takes the Coward's
    Fold away.
  - Liar's Slots: QUICK starts everyone on 2 points each round. HARSH makes the dead spin spare
    about 1 in 7 instead of 2 in 7.
  - Two-Card Poker: always CLASSIC.
- **Block a player.** In the lobby, a red cross sits just after every other player's name. Click it
  twice to block them: the first click turns it gold and asks, the second blocks. After that their
  lobbies are not in your lobby list, the main menu's count or Quick Join, and when you host, they
  cannot join: all they see is Failed To Connect. Blocking somebody in a lobby you host also sends
  them back to the menu. A blocked player's cross stays gold, and one click on it unblocks them.
  BLOCKED in the lobby list, beside QUICK JOIN, lists everyone you have blocked, each with
  UNBLOCK. Only Steam IDs are kept, in `%LOCALAPPDATA%\LiarsBar8P\blocked.txt`, never in the log or
  a bug report. Steam's own block list is not used. An invite or a lobby ID you type still goes
  through, and a lobby a blocked player is only sitting in cannot be seen from the list, so it is
  not hidden. In a lobby whose host has an older version of the mod there are no crosses, because
  an older host can give a player somebody else's Steam ID.
- **The host's Kick works on podiums 5 to 8.** It was only ever on the game's own four.
- **Each joiner's Steam ID is now right.** The game gives a new player the Steam ID at their place
  in the lobby's member list, which is somebody else's when people arrive out of order or a bot is
  in the room. The host now takes it from the player's own connection.
- **Ultrawide screens are filled, at 21:9 and 32:9.** The display settings now offer your monitor's
  own shape after the game's sizes (on 3440x1440 that includes 1720x720, 2580x1080 and 3440x1440),
  and the first time the game runs full screen on such a monitor it picks that shape at the height
  you already play at, so 1920x1080 becomes 2580x1080 and the black bars are gone. The menus and
  the match HUD keep their height, so nothing is cut off at the top or bottom, the menu's video is
  cropped rather than stretched, and Table Stories gets black at its sides. Liar's Poker's hand
  rankings open from the left edge and its showdown rows stay out of sight until a showdown, as on a
  16:9 screen, and the pause screen's fade, loading screen and credits cover the whole width. Your own
  choice in the settings always wins. It is kept in `%LOCALAPPDATA%\LiarsBar8P\display.txt`, so
  reinstalling or updating the mod keeps it and never picks again, and playing once on a smaller
  monitor does not lose it. The game without the mod finds the last of its own sizes you used
  saved, or 1920x1080 if you never chose one.
- **Bots can fill empty seats in Liar's Dice, Liar's Deck and the Chaos deck.** A bot is now a real
  seat at the table on every player's screen: a body and a name (Bot Ace, Bot King, Bot Queen and so
  on), a character nobody else at the table plays, and its own dice or cards. In Liar's Dice, Basic
  and Traditional, bots bid, call liar and call spot on, drink when they lose, and can die and win.
  In Liar's Deck, Basic, Devil and Deck 2, a bot raises its cards as a person does, throws one to
  three as the round's card, lies now and then, calls liar on a throw it doubts, plays the devil
  card on its own, and pulls its own trigger when it loses a call. In the Chaos deck it throws one
  card at a time and plays the chaos card, and when the gun comes to it, it aims at somebody still
  in the match, most often at whoever has survived the most pulls of their revolver. They play fair:
  a bot knows only what a person in its chair would, its own dice or cards, the bids and claims,
  how many dice or cards each player holds, and what everybody has been shown, and it bluffs now
  and then. Nothing about a bot's hidden dice or cards is shown on the host's screen or written to
  the log before the game's own reveal, and at a table where everyone runs this version none of it
  is sent to another player either. If a bot cannot make its move, as can
  happen after a game update, its turn is passed on as its clock runs out (or 20 seconds later, if
  the game cannot say whether a liar call is still being settled), so the table never waits on it
  for long, and no more bots can be added until the game is restarted. The other tables, Liar's Poker,
  Two-Card Poker and Liar's Slots, still play without bots, and a lobby that switches to one of them
  sends its bots away and says so in the chat.
  The host adds and removes them with **ADD BOT** and **REMOVE BOT**, above INVITE in the lobby, at a
  table where everybody has the mod. REMOVE BOT sends the newest away, and the host's Kick takes a
  bot away on any podium. At a full table, or one bots do not play yet, ADD BOT says why in the chat.
  A bot gives its seat to anybody who joins a full table, and a bot whose name somebody in the room
  also has takes another. The lobby list and Quick Join count the people at a table, not its bots,
  and a lobby with bots stays listed. A bot is never picked to take over as host, but a host who
  leaves a table with bots may still end its match. To host without bots, turn off `AllowBots` in
  the config.
- **In Liar's Dice, nobody's dice but your own are drawn on your screen until the reveal**, and the
  reveal shows them all as before. This applies at every table, with the mod or without: it only
  changes what your own screen draws, so nobody with the mod gets a look that a player without it
  does not.
- **Logs and bug reports stay free of anything the table keeps hidden.** Nothing else changes.
- **At Liar's Poker the mod's turn line no longer covers the ranking ladder on players' screens.**
  The game shows whose turn it is there itself, and the mod's line was left out only on the host's
  screen: every other player saw it drawn across the ladder.

### Fair play

- At a table you host, your game settles every revolver and shotgun pull from its own record,
  counts every Two-Card Poker hand it deals, and removes a player caught cheating. A removed player
  can't come back until you stop hosting.
- At a table where everyone runs this version, Liar's Deck and the Chaos deck send each player only
  their own cards, keep thrown cards face down until the game turns them over, and keep every
  revolver's loaded chamber with the host. No screen there shows the cards in another player's
  hand, the host's own screen included.
- At a table you host, your game checks each player's moves against the rules: only cards that
  player was dealt, no more of them than a throw allows, bids that go up, dice faces that exist,
  and moves made on that player's own turn while they are still in. Anything a slow connection
  could explain is quietly refused, never punished.
- At a table you host, each chat line shows the name of the player who sent it, and names are
  tidied so no two players share one.
- At a table someone else hosts with this version, your game watches for things the rules make
  impossible, such as a player still alive after more pulls than the revolver has chambers, or a
  player who was out coming back. If it sees one, it tells you why, leaves the table and puts that
  host on your BLOCKED list.
- Everyone at a table needs the same version of Fully Loaded. A table you host won't start until
  everyone seated at it runs your version, and your game won't join a table on another version,
  however you reach it: the list, Quick Join, an invite or a lobby ID.
- New setting `[Fair play] KickCheaters` (on by default). Turn it off to keep a caught player at
  the table: your game still settles every pull itself and refuses the move.

## v2.0.0 — Find a game without seven friends

- **Find a game without seven friends.** The lobby list and Quick Join now search a pool of
  lobbies of their own for players who have the mod, worldwide, built only on Steam lobbies and
  the game's own menus. There is no server, and nothing is hosted by anyone. A public lobby hosted
  with the mod joins the pool by itself. A Friends Only lobby stays unlisted.
- **This is a clean break from every earlier version.** Lobbies hosted with an older version do
  not appear in the pool, and lobbies in the pool do not appear for older versions. Players without
  the mod never see modded lobbies in their list or Quick Join, which was how they used to walk in
  and desync the table.
- **A lobby stays listed all the way to full.** The game's list only asks for lobbies under four
  players, so a modded lobby vanished from everybody's list at four and the last seats could only
  be filled by invitation. Its date filters could also lose a lobby after fifteen minutes of waiting
  or around midnight UTC. All of that is gone from the pool, along with the "Lobby is not Visible"
  line that went with it. JOIN now goes by whether there is a seat, not by the count being exactly
  four.
- **A lobby whose host has gone drops off the list.** Hosts in the pool send a heartbeat, on Steam's
  clock so nobody's PC clock matters, and a lobby leaves the list within five minutes of the last
  one. Everyone also now leaves a lobby they have lost the connection to, because nothing in the
  game did: a crashed host left the others members of it for as long as they kept the game open.
- **Every lobby gets a row.** The game hides any lobby whose name contains "cc" or looks like
  another one already listed, which in a short list means a Rebecca's lobby never shows, and a
  default name in Chinese, Japanese, Korean or Arabic can hide every other default name. Those rules
  are off for the pool. Each row says **8 PLAYER MOD** in a copy of the count's own pill.
- **Quick Join does something when nobody is hosting.** It used to leave "Connecting. Please
  Wait..." on screen forever. Now it joins the fullest lobby with a seat, and if there is none it
  opens a public lobby for you. A lobby that turns out to be full or dead is noted and the next one
  tried. Two people pressing it together should end up at one table, as long as the lobby's mode is
  one they ticked: a lobby it opened keeps looking for 45 seconds and one of the two moves, with a
  line on screen to say so. Back stops it while it is looking or opening a lobby, and a connection
  gives up by itself within 20 seconds. It respects all four mode boxes, SLOTS included.
- **Another version is shown, not hidden.** Everyone at a table needs the same version, so a lobby
  on another one is listed with the version it runs, and JOIN says what it needs rather than letting
  you in. In a small pool an empty list would read as nobody playing. `MaxPlayers` is checked the
  same way, for the first time. Quick Join only looks at your own version.
- **Hosts turn away players without the mod.** A friend without it can still arrive through a Steam
  invite or a lobby ID. After 12 seconds the lobby chat should say the table needs the mod, and 5
  seconds later the host's game uses the game's own kick to send them back to the menu. The host sees
  why, and Start stays unlit until it is settled, so nobody can be taken into a match by accident.
  Invites and JOIN WITH ID are otherwise unchanged, including between different versions of the mod,
  where the mismatch banner is still the warning.
- **A lobby closes while its match runs and reopens after.** A row can sit on somebody's screen for
  minutes, and joining from one during a match could land you in the game with no character. Start
  also waits up to 15 seconds for anybody still arriving, and a connection that still reaches a
  running match with no character is sent back to the menu after two minutes. An invite to a lobby
  in a match is refused, and now says so.
- **A lobby comes back to the list after a match.** Two things in the game write its state when
  everyone returns, in no fixed order, and one of them could take it off the list for good.
- **Lobby names from other players are tidied before they are shown**: one line, no markup, no
  control characters, and a sensible length.
- `ShowUnmoddedLobbies` in the config, off by default, puts the game's normal list and Quick Join
  back. Lobbies you host stay in the pool either way.
- **An old error after returning to the menu is gone.** The game never told its old lobby code to
  stop listening to Steam, so after your first trip back to the menu every message from Steam went
  to something that no longer existed, and threw an error, before reaching the live code. Only the
  live code listens now.
- **See what changed after an update.** When the mod has updated itself, the main menu shows that
  version's changelog, once, in a window that says it is the mod's. It comes inside the mod, so it
  needs no internet.
- **The mod's own text now looks like part of the game.** The tag at the top of the screen, the turn
  and aiming lines and the update window all use the game's type and colours, and the lines scale
  with the screen.
- **What has run, and what has not.** One Steam account cannot join its own lobby, so nobody has yet
  joined anybody through any of this. Testers wanted.
  - *Seen on real Steam:* a public lobby published with its tag and found by a modded search and not
    by a plain one, among real lobbies; rows with their label, and two lobbies with the same name; a
    lobby still listed after 16 minutes; a lobby with a stopped heartbeat dropping off the list; the
    refusal for another mod version and for another `MaxPlayers`; Quick Join looking, opening a lobby,
    and starting a join in a lobby it found; two lobbies noticing each other, one leaving with its line
    on screen and its boxes kept, up to the join; Back while looking and while opening; a failed join
    ending cleanly; a real match closing the lobby, and the lobby reopening and listing again after it;
    the normal list with `ShowUnmoddedLobbies` on.
  - *Seen only with a test switch:* JOIN on a row forced to read 4/8, and Start held by a pretend
    arrival.
  - *Never run, needs a second account:* a join connecting; a lobby listed with more than one real member; two people ending at one
    table; a friend without the mod being told and sent back; another version arriving by invite;
    an invite refused during a match; a crashed host's players leaving its lobby; a connection
    reaching a running match with no character.

## v1.1.3 — The finger reaches everyone, and updates ask first

- **The mod can now update itself - when you say so.** Each time the game starts it asks this
  mod's GitHub releases for the newest version. If there is a newer one, a window in the game
  says so and asks whether to install it: yes downloads it and restarts the game with it, not
  now asks again next time. Two tick boxes in the window stop the asking - one installs updates
  automatically from then on (they load the next time the game starts), the other stops the mod
  checking at all - and the same three choices are `Updates` in the config (`Ask`,
  `Automatic`, `Off`). Only this mod's own release files are accepted, only the
  plugin is replaced (BepInEx and your settings are left alone), and the downloaded file has to
  be this mod at exactly the release's version. Copies from anywhere - including mod sites that
  take days to approve a new upload - can catch up without anyone downloading anything by hand.
  This is the first release that can do it, so it is installed the usual way; the ones after it
  are offered in the game.
- **The Windows installer and uninstaller no longer stop on a missing drive.** Steam can keep
  listing a library on a drive that is no longer there (after moving games to another disk),
  and the search for the game failed on it before looking anywhere else. Such libraries are now
  skipped. Found and fixed by @BreezeDelegate in pull request #3 - thank you.
- **The middle finger reaches everyone at the table.** The emote panel has three keys under
  the finger - left, across, right - which at four players are the other three people, and at
  eight left most of the table out of reach (issue #4). At five to nine players there is now one
  key per other player, numbered left to right as they sit: 1 is the person on your left, the
  last number the person on your right. The game's other two emotes move up to the next two
  numbers, so the panel still reads in order - at six the finger is 1 to 5 and the others 6 and
  7, at eight the finger is 1 to 7 and the others 8 and 9. Everyone else sees the finger land on
  the person it was meant for. The D-pad does what it always did - left and right are your
  neighbours, up the person across, down the first of the other two emotes - and its arrows on
  the panel move onto the keys that match. At four or fewer nothing changes. Everyone at the
  table needs this version: on an older one the gesture arrives as the sound with no finger.
  Tested with copies of the game on one machine at six and eight seats, not yet with real players.
  The idea was @BreezeDelegate's, in issue #4 - thank you.
- **Emotes come back sooner: after 10 seconds instead of the game's 12.** `EmoteCooldownSeconds`
  in the config sets it, from 1 to 60. The wait is counted on each player's own machine, as the
  game counts it, so your setting is yours whatever the others have.
- **Liar's Poker: the card held up mid-swap now gets the blank template above four players**, like
  every other card of another player's. Not yet confirmed in a real game — it needs players to
  watch a neighbour swap at a table of five or more.

## v1.1.2 — Fixes from a real eight-player game

The second report from real tables, this time with all eight seats filled. Thank you again.

**Everyone at the table needs to update.** The version check compares version numbers, so a
player still on 1.1.1 is flagged as a mismatch. Run your saved `Install-LiarsBar8P.bat` (or
`Install-LiarsBar8P.sh` on Linux) again; both fetch the newest release.

### Fixed

- **In the Chaos deck you could only aim at three people.** The game's aiming keys (A / D,
  LB / RB or the D-pad) are handled inside the game's own per-frame code, and that code can only
  move the aim between three positions. The mod's eight-seat aiming was never reached by a key
  press, so at five to eight players three opponents could not be chosen at all. The mod now
  handles those keys itself while you are choosing: every opponent can be picked, players who
  are out are skipped, and pressing past the last seat wraps round to the first. The line on
  screen now says who you are aiming at, where they sit ("2 seats to your right"), and which
  keys move it, and shows "Locked on" when the choice closes. With four or fewer, aiming is
  exactly the game's own.
- **Liar's Poker now keeps every other player's cards hidden through a swap.** Every swap ends
  on time, and every machine keeps the question mark on every card it does not own until the
  showdown.
- **Liar's Texas at eight ran out of cards.** Eight players need 53 cards from a 52-card deck,
  so the fifth table card was never dealt. One player is now offered three cards to switch to
  instead of four in the first betting round, which leaves the deck enough.
- **Liar's Dice: the panel in the middle of the table faced the wrong way.** It is turned by an
  animation that only knows the four original seats, so at eight most seats saw the bid total,
  "LIAR!" and the loser's name sideways or upside down. It now faces every seat.
- **Liar's Dice: the dice shown at a reveal sat under the neighbour's arm.** With eight seats
  the row of dice icons in front of each player was covered by the next player's hand and
  bottles. It now sits a little higher and further in. The dice themselves never move.
- **Liar's Dice: a reveal of more than twenty dice stopped drawing.** The panel had room for
  twenty. It now adds rows, so every die is shown.
- **Liar's Dice: the camera after you are poisoned out could sit inside someone.** Two of the
  spectator cameras were placed for four seats; at five or more they are moved out from behind
  the seat they were sitting in.
- **The version in the corner covered the game's own text** — the table card in Liar's Deck,
  the last bid in Liar's Dice, the last call in Texas. It is now at the top of the screen, in
  the middle.
- **In Liar's Texas the mod's "whose turn" line was drawn over the ranking down the left
  edge**, and could disagree with the game's own turn display. Texas says whose turn it is
  itself, so the mod's line is no longer shown there.
- **Liar's Spin only listed four players on its leaderboard.** The board has four rows built
  into the scene and stopped there, so the fifth player onwards was missing or stacked on the
  fourth row. It now has a row for every player, continuing the column at the game's spacing
  and drawn a little smaller if eight rows would not fit on screen.

### Added

- **Players are readied for you when they join.** When you host, everyone who arrives in your
  lobby is marked ready once — and again when the table comes back from a match — so you only
  have to press Start instead of waiting for whoever is reading the rules. They can still
  un-ready with the game's own button, and being ready locks nothing in the lobby. It never
  applies to you, only the host's setting matters, and it can be turned off with
  `AutoReadyJoiners` in the config.

### What was checked

Copies of the game running together on one machine, with the table filled out by the mod's
test bots:

- Liar's Texas at seven and eight seats: swaps made on every seat, every machine checking for
  any face it should not see (none), and at eight the deck message and all five table cards.
- Liar's Dice at eight: the centre panel's angle logged for each seat against the rule, a
  reveal of twenty-two dice drawn in full, and screenshots of the result from the extra seats.
- Chaos deck at seven: every seat can reach all six opponents with the keys, where the game's
  own keys reached three.
- Liar's Spin at eight: the leaderboard grows from four rows to eight, with no errors on any
  copy.
- A player joining a hosted lobby was marked ready about a second after reaching their podium.

### Not yet true

- **Two of these fixes have not been seen with five real players yet**, because the test machine
  cannot run five copies of the game at once and the test bots are not real network players:
  - the new Chaos aiming has been checked seat by seat, not played with real key presses;
  - the extra rows on the Liar's Spin leaderboard are added, but only real players fill them,
    so rows five to eight have not been seen filled.

## v1.1.1 — Fixes from the first real six-player games

The first bug report from people playing it for real: six players on six machines. Thank you
for it, and for the log that came with it — every fix below was found by reading it.

**Everyone at the table needs to update.** The version check compares version numbers, so a
player still on 1.1.0 is flagged as a mismatch. Players on Windows can run their saved
`Install-LiarsBar8P.bat` again, and players on Linux their `Install-LiarsBar8P.sh` — both fetch
the newest release.

### Fixed

- **A big bid in Liar's Dice disconnected people.** The game has a spoken line for each bid
  from one to twenty — as many dice as four players hold. From five players up there are more
  dice than that, and the first bid past twenty asked every game at the table to play a line
  that does not exist. Players running the mod carried on; anyone whose mod was not loading
  was disconnected on the spot. The host now leaves out the spoken line when there is none to
  play. The bid itself is unchanged — it is on the table and on everybody's screen as before.
- **With five or more in the lobby, changing your character meant hunting for the right
  spot.** The camera pulls back for the bigger lobby and the name plates lift above the
  players, and the game's click-to-change spot went up with them — over somebody else's head,
  and for players on the extra podiums, not reachable at all. Now your own character lights
  up under the mouse and changes when clicked (left for the next, right for the one before),
  on every podium, the way it does with four. The old spot up by the name no longer answers
  the mouse. With four or fewer, nothing is different.
- **The log warned "DUPLICATE seat 0" in every lobby.** Nobody has a table seat until the
  match starts, so in the lobby everybody reads seat 0. It was never a fault, and it sent a
  bug report looking for one. It now only warns once a match is under way.

### If one player's game misbehaves

If the warning in the top-left says somebody is on **OLD or NO MOD**, their copy of the mod is
not running — and that player's game will fight the others over where everyone sits. Every
player should see **Liar's Bar 8P v1.1.1** in the top-left corner. Anyone who does not should
install again.

### What was checked

- Liar's Dice with six copies of the game holding six real network connections, every round
  opening at twenty-five dice: no errors on any copy, nobody disconnected, the match played to
  a winner. One copy was then closed in the middle of a round, and the turn went on round the
  table in seat order, skipping the seat that had gone.
- The lobby with five copies: hovering and clicking your own character on an original podium
  and on an extra one, and the old spot by the name staying quiet.

### Not yet true

- **A reveal of a bid past twenty does not finish drawing the dice.** When somebody calls a
  bid of more than twenty, the panel that lays out the dice has room for twenty and stops
  there. The round itself carries on normally. Next on the list.

## v1.1.0 — Linux and the Steam Deck

People play Liar's Bar on Linux, and asked for the mod there. There is no Linux version of
the game to port it to: Steam lists Liar's Bar as Windows-only, and on Linux and the Steam Deck
it is the Windows game running through Proton. So this is the same mod, running through Proton
with it — the same files, the same version number on both. **What the mod does in game is
unchanged from v1.0.0**; only its version number has moved.

That is also why Windows and Linux players should be able to share a table. Every player in a
lobby must run the same version, and here they literally do.

**Windows players: update too.** The version check compares version numbers, so a player
still on 1.0.0 is flagged as a mismatch at a table of 1.1.0 players, even though nothing they
would see has changed. **Download `Install-LiarsBar8P.bat` again from this release** rather
than re-running the copy you kept: it would fetch 1.1.0 too, but the 1.0.0 copy also deletes
any other mod with "LiarsBar" in its file name on the way, which this release's copy no longer
does.

### What Linux needed

- **An installer.** `install.sh` and `uninstall.sh` in the zip, and `Install-LiarsBar8P.sh` on
  the release page, doing what the Windows ones do: find the game through Steam's own library
  files, clear out the previous copy, install, verify. They look in every place Steam lives on
  Linux — the normal client, the Debian package, Flatpak, Snap, every library, SD cards — and
  when the game turns up under two Steams at once they ask which one, rather than install into
  the copy that never gets launched. The online one downloads from this project's own release
  files on GitHub and nowhere else, over https all the way. The uninstaller removes the loader
  only when nothing else is using it — any other mod's file in `plugins/` or `patchers/`, even
  one switched off by renaming it, keeps it — and never deletes another mod's settings. None of
  them need `sudo`, and they refuse to run with it, because files root leaves in a game folder
  are files neither the game nor Steam can replace.
- **One launch option.** Proton has a `winhttp.dll` of its own and uses it in preference to the
  one the mod puts beside the game, so the loader never starts — no error, just a game that is
  quietly not modded. `WINEDLLOVERRIDES="winhttp=n,b" %command%` tells it otherwise. A loader
  under some other DLL name would not escape it: the game loads only two that the loader can
  stand in for early enough, `winhttp` and `version`, and Proton has its own copy of both. (The same override set inside the game's Proton prefix
  with protontricks works too; the launch option is simply the easier of the two.) The
  installer says what to paste, and reads Steam's settings — for the Steam and the accounts
  that actually have the game — to tell you whether it is set, and whether it is set *right*.
  It does not set it for you: Steam rewrites that file while it runs, and an edit made
  underneath it would be undone.

### The zip used Windows paths

Windows PowerShell's `Compress-Archive` writes every path inside a zip with backslashes —
`BepInEx\core\0Harmony.dll` — where the zip format says forward slashes. v1.0.0 shipped that
way: 225 of its 235 entries. Windows does not mind, and neither does Linux's usual `unzip`,
which repairs them with a warning. But some Linux tools — Python's among them — take the format
at its word and unpack one flat folder full of files with backslashes in their names, where the
loader finds nothing. The zip is now written entry by entry with forward slashes, the shell
scripts inside it carry the permission that lets them run, packaging refuses to finish if
either has picked up Windows line endings, and a zip that fails any check on the way is never
left lying where a release could pick it up.

### The Windows installers now do what the Linux ones do

Reviewing the Linux installers turned up three things the Windows ones had always done wrong.

- **Installing deleted other Liar's Bar mods.** Clearing out an old copy of this mod removed
  everything in `BepInEx\plugins` with `LiarsBar` in its name, so another mod like
  `LiarsBarEnhance.dll` went with it. The plugin has only ever been `LiarsBar8P.dll`, so only
  names containing `LiarsBar8P` are touched now. This applies to `install.bat` and
  `Install-LiarsBar8P.bat`.
- **Uninstalling could take the loader from under another mod.** It decided BepInEx was unused
  when no `.dll` was left in `plugins`, so a mod switched off by renaming it (`.dll.disabled`,
  `.dll.old`) or a patcher in `patchers` did not count. The whole of `BepInEx` was then deleted,
  including every other mod's settings. Now any file left in `plugins\` or `patchers\` keeps
  the loader, and when it does go, other mods' files in `BepInEx\config` stay.
- **The online installer accepted any repository's release.** It checked only that the download
  link was on GitHub, and every repository's release files are. The link now has to be this
  project's own release file for the tag GitHub named, and the version is not printed until
  that check has passed.

The `.bat` files are also now checked out with Windows line endings. With bare line feeds,
`cmd.exe` can misread a batch file and jump to the wrong place.

A review before this release found three more, all there since v1.0.0:

- **An apostrophe in the folder stopped every `.bat` file at once.** Each handed its own path
  to PowerShell inside a quoted string, so a folder like `C:\Users\O'Brien\Downloads`, or the
  zip unpacked into the game's own `Liar's Bar` folder, ended the string early and the window
  closed on an error. The path now reaches PowerShell without being quoted into anything.
- **Asking for administrator rights could repeat for ever.** The `.bat` files checked with
  `net session`, which also fails when Windows' Server service is switched off — so the
  elevated copy believed it was not elevated and started another, which did the same, with no
  prompt to stop it. They now ask `fltmc`, and a copy that has already been elevated says it
  could not get the rights and stops instead of asking again.
- **A Steam library with `[` or `]` in its folder name was invisible.** PowerShell reads
  `[SSD]` in `D:\Games [SSD]\SteamLibrary` as a wildcard, so the game was never found there,
  and pasting its folder in by hand was refused. Both installers and the uninstaller now take
  every path literally.

### The licences travel with it now

Everything in the download apart from the mod itself is BepInEx and what BepInEx needs, and
v1.0.0 shipped all of it without a single licence text — the notices file in the repository
pointed at a `licenses/` folder that did not exist, and was never put in the zip either. Now
`LICENSE`, `THIRD-PARTY-NOTICES.txt` and `licenses/` ship in the zip, with every text fetched
from its official source and checked byte for byte. Going through it properly also corrected
the notices themselves: every one of the 226 third-party files was matched to BepInEx's
official be.697 build, and several were credited to the wrong project or not listed at all.
One file is now left out: `Microsoft.DiaSymReader.Native.amd64.dll`, from BepInEx's .NET
folder, is under a Microsoft licence whose terms for passing it on cannot be met by
including a text file. It only adds line numbers to .NET stack traces; the loader and the
mod were run without it, on a Steam Deck, and loaded every patch.

### Why nothing in the mod had to change

Everything the mod does that other players' machines have to agree with — seat numbers, the
size of the table, the aim, the turn order, the deck sizes written into the game's own code —
is whole numbers, sent over the network or written as constants. The arithmetic with
fractions in it only places things on your own screen. The mod's memory patches search for
the same bytes in the same `GameAssembly.dll`, because under Proton it *is* the same file, and
Wine supports the memory call they make. That was checked line by line rather than assumed.

### What a real Steam Deck showed

A Steam Deck (SteamOS 3.7, Proton 11), driven over SSH:

- **The game is the same game.** `GameAssembly.dll`, `UnityPlayer.dll` and the IL2CPP metadata
  are byte-for-byte the files on a Windows PC — so the code the mod patches is the same code.
- **The installer found the game and installed first time**, and the shell scripts came out of
  the zip already executable.
- **Without the launch option, nothing happens** — exactly as documented. The game started
  unmodded, and no `BepInEx/LogOutput.log` appeared at all.
- **With it, everything loaded.** BepInEx reported "Windows 10 (Wine 11.0) 64-bit", fetched
  Unity's base libraries and built its interop assemblies without trouble, and the mod applied
  all 25 of its patch groups and the same rewrites of the game's compiled code it makes on
  Windows. Its 61 start-up
  lines match a Windows run of v1.0.0 word for word. The version showed in the corner.
- **An eight-seat table played.** The mod's developer mode hosted a private lobby, filled it
  with bots and started Liar's Deck: all eight dealt five cards, the turn walked 1 → 7 and
  wrapped to 0 again and again, liar calls resolved, no errors from the mod.
- **The online installer and the uninstaller** did their jobs against the real release and the
  real game folder. The online one found a real bug on the way: Linux's `unzip` repairs
  v1.0.0's backslash paths but reports that as a warning, which had been taken for a failure.

And one thing Deck players need to know: **on Ultra graphics, the table never loads.** The
Deck's GPU can use about 9 GB, and loading the table at Ultra wanted more — with four players
as well as eight, so it is the setting, not the size of the table. The game sits on its
loading screen while the graphics driver logs that it is out of memory. At High an
eight-player table takes about 7 GB, at Low about 6 GB. The installer now says so when it
finds itself on a Deck.

### Not yet true

A Windows player and a Linux player have not yet shared a table. They run the same game and
the same mod, byte for byte, so nothing on the mod's side should tell them apart — but that is
reasoning, not a result. Shots fired at the Deck table were not seen either: a bot that loses a
liar call could not yet pull its own trigger in that version — the same on Windows. The installers are covered by
`tools/test-linux-installers.sh` — every Steam layout above, a download link pointing anywhere
but this project's releases, a release from before Linux support, a game that is still running.

## v1.0.0 — two modes were broken in ways nothing had ever looked at

A player asked whether, in the Chaos deck at eight players, they would be able to choose any
of the other seven to shoot. The answer was no. Following that question found a second thing
that was worse.

### Half the table could not be shot at

When a chaos card lands the round stops and everyone picks somebody to shoot. Two pieces of
the game decide who that can be, and both were written for four chairs.

`GetAimTargetSlot` is a hand-written table of four seats by three directions: seats 0 to 3
have a row each, and anything above that falls off the end and returns nothing. `LeftAim` and
`RightAim` — the arrow keys — walk a single number between −1 and 1 and refuse to go past
either end. Three values, three targets.

So at eight players:

- **seats four to seven could not aim at anybody.** There was no row for them, the shot
  resolved against nothing, and the chaos card was spent for free;
- **seats zero to three could only ever pick each other.** The other half of the table was not
  hard to hit — it was unreachable, because no value the aim was permitted to hold referred to
  it.

Read as arithmetic rather than as a list, the shipped table is
`target = (mySlot + (2 - aim)) mod 4`, which generalises on its own:

```
target = (mySlot + (n/2 - aim)) mod n,   aim from n/2-(n-1) up to n/2-1
```

At four players that is the same three answers for the same three inputs — so this is the
shipped rule with the four taken out of it, not a new rule that happens to agree. Below five
players none of it runs at all. The aim also steps over chairs whose player is dead or gone,
which four seats could do without and seven cannot.

**The pose could not be fixed, so the mod says the name instead.** Aiming is shown by an
animation — look left, look ahead, look right — and the game never turns anyone to face a
particular chair, at four players or eight. With four players those three poses *are* the
three opponents. With eight they identify nobody, so the animator is given whichever pose
matches the third of the table the target is in, and the chosen player is named on screen
while you choose. Reachable but not choosable would have been a different bug, not a fixed one.

### Liar's Dice stopped dead on the first liar call

Above four players, resolving a liar call threw part way through the routine that shows
everyone's dice. The coroutine stopped where it threw, so no dice were shown, no loser was
chosen, nobody was given the turn, and the table sat there. The only way out was to quit.

**Liar's Dice has been unplayable above four players in every release of this mod**, and
nothing had noticed because nothing in the test rig had ever called liar in that mode — the
harness only knew how to play Liar's Deck.

The cause was the same trap as the seven deal routines: a four-player array and a four-seat
cursor built inside a coroutine. It is in a mode that deals no cards, which is why looking for
"the deal" never went near it.

Finding it needed measuring rather than reading. The decompiler gives up at that routine's
state-machine switch and emits no body at all, and this build logs exceptions without a stack,
so neither the method nor the line was available. What was available was the size at which it
broke — clean at four, broken at five, six and eight — which puts the array at exactly four
entries. Nothing reachable from outside the routine is four long. An array of four that
nothing outside can see is an array built inside, and that shape is one this mod already knows
how to rewrite.

### Why neither had been caught

Both were reachable only by playing further into a mode than any test had gone.

The aiming phase needs a chaos card to be dealt into somebody's hand and then thrown before
the round ends. Every run so far had opened that phase, let it time out, and logged
`chaos aim resolved` — which was true, and meant only that it had resolved the way it resolves
when nobody is playing. The liar call in Liar's Dice needed a harness that could play Liar's
Dice, and there wasn't one.

Three things changed so that this class of bug cannot hide again:

- **the harness plays every mode**, and takes the shot through the same methods a keypress
  reaches rather than by writing state;
- **the aim ring is measured directly** once a match, on every machine rather than only the
  host, so it does not depend on a chaos card turning up to be tested;
- **the shipped code was swept** for the six shapes a four-player assumption takes, instead of
  waiting for the next one to cost a session. What that found, and what it cannot see, is in
  `docs/PLAYER-LIMITS.md`.

### A test run that drove nobody

Developer mode — which is what makes the harness fill the seats and play them — is a setting in
the BepInEx config file, and installing a build rewrites that file with its shipped defaults. A
run with it off throws no cards, takes no turns, and finishes with a zero in every column,
which is indistinguishable from a mode that works perfectly. A whole run was collected that way
before the pattern of zeroes looked wrong. The harness sets it itself now, and refuses to
report a run in which it was not on.

The same run was also measuring about thirty-five seconds of play per cell while reporting four
minutes: it started its clock when the host pressed start, and eight copies of an HDRP game
take three and a half minutes to load the bar between them. Timing now starts when the table is
actually up.

### Also fixed

- **`Manager.GiveTurnSpinDeadSpinMoment`** — the handover after a dead spin kills somebody in
  Liar's Spin — walks a four-seat ring and had been shipping unpatched. Its `GiveTurnSpin`
  sibling was found long ago because it uses the plain `cmp` shape the scanner knew; this one
  writes the wrap as a bitmask, so the scanner walked past it. Above four seats it tries four
  chairs out of eight, and if those four are dead or gone it hands the turn to nobody.

- **Liar's Texas and Liar's Spin can be played by the harness at all**, so those modes are now
  tested past seating and dealing.

- **There is no fourth deck variant.** The lobby reports four and the arrow cycles three, so a
  test cell asking for a fourth had been quietly playing Basic a second time and filing the
  result under a table that does not exist.

### Left alone on purpose

The ceiling on a claim in Liar's Spin is a fixed number in the scene that nothing recomputes,
and the bid keys clamp against it. It looked like a four-player assumption worth raising. Read
at runtime it is **four** — not sixteen — so it was already far below an honest count of what
four players have on the table, and cannot have been derived from the seat count. Raising it
would have been changing what the mode is on a guess about a constant. It is measured, printed,
and left exactly as shipped.

### What was played this time

Every mode a player can choose from the lobby arrows, at every table size from one to eight, in
all four bars. **Sixty-five matches over eight and a half hours**, each a real table of that
many separate copies of the game with its own network connection, seating measured on *every*
machine rather than only the host's.

| Table | 8 | 7 | 6 | 5 | 4 | 3 | 2 | 1 |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| Liar's Deck — Basic | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |
| Liar's Deck — Devil | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |
| Chaos Deck | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |
| Liar's Dice (both) | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |
| Liar's Texas | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |
| Liar's Spin | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | lobby |

A table of one is a lobby: it forms, holds, reports nothing wrong, and no match begins.

Seats, measured on every machine: 44.9–45.1° apart at eight, 51.2–51.7° at seven, 59.7–60.3° at
six, 71.7–72.2° at five, with nobody more than 0.11 m from their own chair.

The aim ring was measured separately, on every machine, in every Chaos deck match: **every seat
could point at every other seat at every size from two to eight.**

### Still not true

**Eight people on eight machines has never happened.** Every table above is eight copies of the
game talking to each other on one PC. The largest real game so far is five people on five PCs.

**Two faults belong to the game and are still there.** The Chaos deck makes every client log a
handful of `NullReferenceException`s handling two of its own remote calls, and Liar's Spin logs
a few per round. Both happen at four players as well, so neither is a seat-count fault and
neither is introduced here. The mod catches the first kind so Mirror does not drop the
connection, which is what used to end the session for everybody.

**Liar's Texas throws once as a round sets up** above four players. The round plays on; the
cause is not isolated. Its `WinStats` list was four entries long at an eight-seat table and has
been grown, which did not stop it - so that list was a latent fault worth fixing on its own
merits, and not this one.

## v0.31.0 — every mode except Liar's Deck was dealing to nobody

v0.30.0 signed off Liar's Dice at six and eight and Liar's Poker at seven. The seating was
right. **Nobody was dealt a hand.** Every mode except Liar's Deck stopped on the first step of
its deal, silently, and the only thing watching a deal read Liar's Deck's own component — so
there was nothing to notice. Liar's Poker at five players did worse than fail to deal: it
dropped every connection in the game.

### What was actually played this time

Each of these is a real table of that many separate copies of the game, each with its own
Mirror connection, on the build being released. "Dealt" means every seat holding the cards it
was dealt; "turn ring" means the turn was handed round on purpose and reached every seat still
in the game.

| Table | 5 | 6 | 7 | 8 |
|---|---|---|---|---|
| **Liar's Deck — Basic** | ✅ | ✅ | ✅ | ✅ |
| **Liar's Deck — Devil** | ✅ | ✅ | ✅ · devil's deal fired | ✅ |
| **Chaos Deck** | ✅ · chaos thrown | ✅ · chaos thrown | ✅ · chaos thrown | ✅ · chaos thrown |
| **Liar's Dice** | ✅ | ✅ | ⚠️ turn ring | ⚠️ turn ring |

Seats correct on **every machine**, not just the host's, at every size; nobody more than a
centimetre from the seat their own slot maps to. Liar's Texas at eight and Liar's Poker at
five were verified separately earlier in the same day's work.

Two things that table does not say:

- **Liar's Dice's turn ring is unresolved.** At seven and eight the probe reached five of
  seven and seven of eight seats. It hands the turn on with the generic method, and Dice may
  not use it — so this is as likely to be the wrong question as a wrong answer. It is written
  down rather than explained away.
- The lobby's deck arrow has **three** variants that can be reached reliably — Basic, Devil
  and Chaos Deck. A fourth position exists in the game's cycling code; runs asking for it
  landed on one of the other three, so whatever is there is untested and unnamed.

### One deal, seven copies of it, one of them patched

The routine that physically hands cards out builds a player array sized for four seats,
indexes it by seat number, and deals one seat at a time until a cursor reaches four. Both
numbers are constants compiled into machine code, so both are rewritten in memory. That has
been true since v0.20.0 — for Liar's Deck.

There are **seven copies of that routine**, one per mode family, each with its own four:

| Routine | Mode |
|---|---|
| `DeckGamePlayManager.GiveCardsVisualRoutine` | Liar's Deck |
| `ChaosDeckGamePlayManager.GiveCardsVisualRoutine` | the Chaos deck |
| `PokerGamePlayManager.GiveCardPlayer` | Liar's Poker |
| `TexasGamePlayManager.GiveCardPlayer` | Liar's Texas |
| `ChaosGamePlayManager.GiveCardPlayer` | Liar's Chaos |
| `BlorfGamePlayManager.GiveCardPlayer` | Blorf |
| `BlorfMatchMakingGamePlayManager.GiveCardPlayer` | Blorf, matchmade |

Only the first was ever patched. The second was named as a target and refused every launch —
one warning line in a log with hundreds. The other five were never targeted at all, because
"the caps, the turn order and the seat ring are mode-independent" was taken to cover the deal.
It does not. Above four players each threw `IndexOutOfRangeException` on the coroutine's first
step, Unity swallowed it without a word, and the round went quiet with the cards recorded as
dealt and nobody holding any.

The compiler emitted the two sites three different ways across the seven, which is why
matching bytes literally found one of them:

- the array length is followed straight by the call in four copies and separated from it by
  the element type load in the other three;
- the seat cursor's compare sits after its store in some and before it in others, and Texas
  puts two unrelated instructions between them;
- the loop jump goes **forwards**. A coroutine's "go round again" is a jump on to the next
  handout's setup, not a loop back to the top — and assuming it went backwards made the
  rewritten matcher find nothing at all on its first attempt, Liar's Deck included, where it
  had been working for ten releases.

Both matchers now describe the shape rather than the byte string, each site must still be the
only one of its shape inside the method, and the scan is bounded by the padding between
methods so "the only one" means something. **All fourteen sites now patch.**

### One missing animation clip ended the whole game

Five of the seven modes play a per-seat round-reset animation as part of dealing:

```
PlayResetAnim(player.Slot)          // a ClientRpc
if (slot >= clips.Length) throw     // four clips shipped
```

Seat four throws — and because it throws inside a remote call, Mirror's answer is to drop the
connection. So a five player table of Liar's Texas did not get a missing animation: it got
*"Disconnecting connection … caused an Exception"* on all five copies inside the same tenth of
a second, and the game was over. Liar's Poker did the same.

Liar's Deck and the Chaos deck are the only two modes that never call it, which is exactly why
this survived every eight-player test ever run here — the one mode under test is one of the
two that cannot reach it.

The fix has to go on the **receiving** end. Texas and Chaos call the sending method for real,
but Poker and both Blorf tables have it inlined into their deal, so there is no call site to
patch and a fix there would silently do nothing — the same trap `ToCardTypeBasic` falls into.
Seats now share the clips that exist, dividing the ring evenly, so at eight players each of the
four serves two neighbouring seats. At four or fewer nothing is translated and the game behaves
exactly as it shipped.

### The log now names the call that broke the game, and the game survives it

Mirror's account of the above is one line that does not say which call, on which component, in
which mode: it addresses remote calls by a two-byte hash and writes the message before turning
the hash back into a name. It will hand the name over if asked, so the mod asks — and prints
`ClientRpc PlayResetAnim__Int32 on TexasGamePlayManager threw`. That one line is the whole
distance between "the mod broke Texas" and a method to go and read, and it is what found this.

**It also keeps everybody connected.** Dropping eight people to the main menu because one seat
had no animation clip is not a graceful failure, so a remote call that throws is now logged and
survived rather than fatal. This is the one place in the mod that deliberately swallows an
error; it is paired with an unmissable line naming the call, and anything found this way still
gets fixed at its source.

It immediately earned that twice. The Chaos deck makes every client throw a
`NullReferenceException` handling `ChangeRoundCardMesh` and `ShowSlotOk` — and **the same
faults appear at four players**, a table size this mod changes nothing about. That is the
game's, not the mod's; Mirror also warns at startup that this build ships colliding two-byte
remote-call hashes. Without this class those faults end the session; with it they are noise in
a log.

### The lobby name plates

At five players and up the plates hung at the height the lobby laid them out for while the
camera moved back and up to fit everybody in — so the names landed around the players' knees,
several dropped off the bottom of the screen, and two of eight could not be seen at all.

They are now lifted above the head of the podium they belong to, turned to face the camera, and
scaled from one shared baseline so a name is the same size in the back row as the front. The
shot is framed to the plates rather than to the tops of people's heads, or the outermost name
hangs over the edge of the picture.

Three attempts, and the two failures are worth recording because each looked right:

- Aiming the group's pivot at head height wrote every name across its player's chest. The name
  is a child sitting at its own offset inside the group.
- Correcting that with a world-space offset sent the names wandering off across the bar: the
  offset depends on which way the group is facing, and the group was being turned immediately
  afterwards, so each frame corrected for the way it had pointed the frame before.
- Correcting with the rect's own middle barely moved them. A text box is far wider than a short
  name, so a left-aligned "Player1" sits well off to one side of its own box.

What works is the bounds of the glyphs the text component actually drew, which it will report
if asked. Two rewrites went by on guesswork before the numbers were printed instead.

### The deck arrow picks a game, not a ruleset

`DeckMode 2` is dealt by an entirely separate manager with its own copy of everything, so
"tested Liar's Deck" left part of that menu untried — and untestable: everything that drove a
seat went through `DeckGameplay` directly, and in the Chaos deck that component is not there,
so every seat quietly did nothing. Seats are now driven through whichever component the mode
uses, and each run records the variant it actually ran on.

Two things about those variants that only turned up by playing them:

- **The Chaos deck plays itself**, throwing for anyone too slow — well inside the one to three
  seconds a test seat took to decide, so every turn was taken by the game's timer and a four
  minute round produced three deliberate plays and not one chaos card.
- **The devil card is `-1`.** The first attempt at making a seat lead with its special card
  picked the highest value in hand, on the reasoning that a deck is built by mapping numbers
  onto faces in order. That did not merely fail to help: it actively avoided the one card the
  test existed to play. Seats now lead with whatever the table has fewest of, which needs no
  guess about what the special card is.

The Chaos deck also never got a start-of-round reset, because all of that hung off Liar's
Deck's own round start. Who threw last carried over between rounds, so a seat could be called a
liar for a claim made before the cards were re-dealt.

### One mistake, made four times

Every mode's manager object is awake in the scene whatever is being played, so "is this
manager active" identifies nothing at all. That was found once, fixed in the census — and then
written again in three more places, each looking perfectly reasonable: the turn probe handed
the turn on with Texas's method during a Liar's Deck round and filled the log with exceptions,
the bots decided in half a second at tables that do not take the turn away, and the liar-call
check consulted the wrong manager. One place now decides which mode is running, from the
component bolted onto the players, and everything else asks it.

### Caught by reviewing this release before shipping it

- **The reset-animation fix sized the ring from a server-only list.** `Manager.Players` is
  empty on every client — a rule this project has written down three times and this broke
  anyway. The mapping happens on each machine, so the host divided the ring by the real
  number and every client divided it by the fallback of eight, and the same seat played a
  different animation on different screens. At four players it was worse: the host passed the
  seat through as shipped while the clients remapped it. It now reads the SyncVar every peer
  agrees on.
- **Everyone's exact cards were being written to the host's log,** on by default, in a game
  whose entire subject is not knowing what anybody else is holding. A host who opened their
  own log mid-game could read the table. The counts stay — they are what makes a bad round
  diagnosable and they give nothing away — and the values are now developer-only.
- **The seat cursor could be raised when the array had not grown.** The two writes were
  independent, so a future game update that moved one pattern and not the other would leave
  the deal walking eight seats into an array holding four — the exact failure this release
  removes, reintroduced at every table size including four. Both, or neither.
- **The turn watchdog could reach into other modes.** Its record of who has been dealt is
  cleared from the deck managers' round reset, which no other mode calls, so playing Liar's
  Deck and then switching to Poker or Texas in the same launch left it populated with the old
  seats — and it could decide a healthy round had stalled and hand somebody the turn in the
  middle of it.
- `deploy.ps1` **copied the plugin even when the build had failed**, and said "Deployed". That
  is how a version bump got tested against the build before it.

### Also

- A **mode-agnostic census** reports one line per seat in any mode: what it was dealt, the
  card values, how much of it reached the player, and whether the game thinks they are holding
  it. The old account was Liar's Deck only, which is precisely why the broken modes had nothing
  watching them.
- A **turn-ring probe** hands the turn round on purpose and writes down which seats it reached,
  so `GiveTurnTexas` and `GiveTurnSpin` can be checked without anyone at a keyboard.
- The harness reaches the deck and dice **variants** and the **bar** — there are four bars,
  chosen by a host setting remembered in PlayerPrefs, and every test this project had ever run
  happened in whichever one the machine last played in.
- Runs wait for the log line that says a copy is ready instead of a fixed forty-five seconds
  plus thirty a joiner, and for the host's roster rather than the connection — a lobby of eight
  was once photographed with seven people in it and the mod blamed for the missing plate.
- `[dealcards] all 0 hands arrived on their own`, printed directly under five lines saying five
  hands had arrived, counted only the hands that also had their flag set.
- The seat ring's list of live tables was missing Liar's Spin and Roulette and now has them. No
  claim that this fixed anything — the same list is satisfied by the deck manager, which is
  awake in every mode, so the gate was probably already open.

## v0.30.0 — eight players, and a table that stays a table

**Eight players have now sat down together and played.** Eight real connections, every one
of them a separate copy of the game with its own Mirror connection — not bots. All eight
seated, dealt from a 56 card deck in vanilla proportions (16 Aces, 16 Kings, 16 Queens,
8 Jokers), taking turns in order, with no errors from the mod on any of the eight machines.
That is the thing this project exists for and it had never been done.

Verified at **five, six, seven and eight**, on every machine in the game rather than just
the host's: gaps of 72.0°, 60.0°, 51.4° and 45.0°, everybody within a centimetre of the
seat their own slot maps to.

### The seat ring, rebuilt

Seats had been landing under the map and, after that was fixed, scattered metres across
the bar. Both were the same underlying mistake, and two rules now make it impossible
rather than merely avoided:

**Every seat stays on the table's own circle.** Empty ones included. An empty seat is only
empty until the player count this works from turns out to be wrong, and then somebody is
standing wherever it was put — four metres down, or outside the ring. There was never
anything to gain by moving one: the only thing hanging off a seat is a name plate, and
those are now switched off for seats nobody is in. (They were not, on any machine but the
host, which meant the rewrite briefly parked live name plates on the table between
players.)

**The table is measured once and never measured again.** The circle used to be re-fitted
from the live seat transforms on every pass — which is fine until one of the seats it reads
is one this code has already moved. Then each pass fits a bigger circle than the last: the
table inflated by exactly the parking multiplier per round, 1.33 m to 3.19 to 7.66 to
18.38, with the players strewn across the level and the check cheerfully reporting them
"evenly spaced".

Three more faults came out of testing each table size rather than reasoning about them:

- **The ring was sized from a number the machines did not agree on.** It took the highest
  seat index this machine could see, which is the server's roster on the host and a scene
  scan on a client. One peer divided the table by six while another used seven.
- **Clients lost a tug of war they were not aware of.** The host lays out at the round
  reset, before the game seats anybody; a client has no such hook and lays out afterwards,
  so the game put everyone straight back. The same four players were moved from the same
  wrong places on every attempt. Clients now hold the arrangement for a few seconds, which
  is long enough, and then check that it stayed.
- **The check could never pass on a client.** It judged the table by the gaps between the
  bodies it could see, and a client cannot see a bot at all — so a perfectly correct eight
  player table measured as two players 45° apart and was called wrong. It now asks a
  question that needs no agreement about population: is each player on the seat their own
  slot maps to.

### It is not only Liar's Deck any more

The seat ring was a Liar's Deck feature by accident: its trigger was a patch on the deck
manager's round reset, so Liar's Dice, Poker and the rest kept the shipped eight-seat
arrangement and bunched five, six or seven players along one side. Every mode now counts,
and both the host and the clients drive it from the same place, so the trigger no longer
depends on which game is being played. Verified in Liar's Dice at six and eight and Liar's
Poker at seven.

### Things that would have hurt a real player

- **The host was playing everyone's cards for them.** Running one bot test and then hosting
  a lobby for friends in the same session meant every friend's turn was played for them a
  second or two after it arrived — about every third of those forced moves calling them a
  liar in their own name. "The test option is switched on" stays true for a whole launch;
  it now tracks whether a test is actually driving a match.
- **Nobody but the host could see whose turn it was.** The readout walked the server's
  roster, so it was blank on every other machine — while the tabletop markings it replaced
  are hidden on all of them. Other players had no indicator at all.
- **Who is across from me** disagreed between machines for any seat above the third.
- **The online installer removed the mod before checking it could download a replacement.**
  Update with the connection down and the game still launches, looks perfectly normal, and
  is silently vanilla — then desyncs in a friend's lobby.
- **The uninstaller deleted the whole of BepInEx**, taking every other mod with it, while
  its own header promised it only removed what it had added.
- **Both deal methods were Harmony-patched *and* natively rewritten** — the one thing this
  project's notes say never to do, because a detour overwrites the bytes the scan reads.
- A release could publish a stale plugin under a new tag, and the "nothing sensitive"
  check only looked at files already tracked by git, moments before committing everything
  untracked and making the repository public.

### Also

- Screenshots go in a folder per run instead of overwriting the previous one, and the
  pruner can no longer delete anything it did not create.
- Ordinary players are no longer written a megabyte and a half of duplicate log per launch
  into a folder nothing ever tidied.
- One match produced 18,966 lines of elimination spam, because the game re-asserts the dead
  flag constantly and every write was being logged.
- The harness can pick a game mode (`LIARSBAR8P_MODE`), photograph the joining copies
  (`LIARSBAR8P_SHOTS_CLIENTS`) and hide the developer overlay for clean captures
  (`LIARSBAR8P_CLEAN_SHOTS`). It also names every copy Player1–PlayerN, the host included,
  so no Steam persona ends up in a screenshot.

## v0.29.0 — a round that can actually end

Bots could deal, sit down and take turns, but they could never *finish* a game, and three
separate faults were hiding behind that.

**Bots can call liar.** They only ever threw cards, so every round ended the one way: with
everybody's hand empty. Nobody was ever shot, nobody was ever eliminated, and a winner was
unreachable no matter how long a test was left running. They now call liar on roughly every
third move, and always when they have nothing left to throw.

Which player to challenge is tracked by the mod rather than read from the game's own
`LastBetPlayer`. That field is filled in by the announcing half of a claim, which never runs
for a player with no connection, so at a table of bots it stays empty and every call was
declined as "nothing to challenge".

**The turn stopped dead at the end of the first lap.** A bot remembered which turn it had
already played on by the seat number that was active at the time. Seat numbers come round
again: once play had gone all the way round the table and arrived back at seat 0, that bot
found it had "already played on turn 0", declined to act, and the table sat there
permanently. Turns are counted now, so the same seat a lap later is a different turn.

**A bot's throw did not move the turn on.** The game passes the turn on from a scheduled step
that a bot never ran. Clearing the turn flag
was not enough — that left the active slot still pointing at the bot that had just played,
so the watchdog handed the turn straight back to it. The turn is now actually moved on, and
only if the game has not done it itself two and a half seconds later, so a real player's
turn is untouched.

**The round started before the cards were dealt.** The turn watchdog waits for every player
to be holding cards, and this mod puts cards straight into a bot's hands itself because a
bot has no connection to be dealt over — so "everyone is holding" became true while the game
was still dealing. The watchdog started the round early, the bots played a full lap, and
then the real deal finished and handed the first turn back to seat 0, throwing that lap
away. The watchdog now stands aside while a deal is running.

### Everyone except the host was looking at the old table

Five players were reported as bunched on one side. Measuring the host's table said the
opposite — gaps of 72.0° where even is 72.0°, every player 1.33 m from the middle — and
that turned out to be the whole problem: **only the host had an evenly spaced table.**

The seats are re-spaced from `ResetRound`, which is server-side code. A client never runs
it, so nothing on a client's machine ever laid its table out: every player except the host
was still looking at the four seats the game ships with, which is exactly what "they are
all on one side" looks like from a player's seat. It could not be seen from the host's
screen, which is the screen it was being judged on.

Every machine now lays out its own table. That is safe because the answer does not depend
on the machine: the ring is fitted from seats that are identical in every copy of the game
and divided by a player count everyone agrees on, so each peer arrives at the same
positions and a client is only moving a body to where the host already put it.

That last clause was not true when it was first written, and an audit of the change caught
it. The count came from `Manager.Players` — the server's roster, empty on a client — falling
back to `StartPlayerCount`, which the mod was writing to the **SyncVar's backing field** and
therefore never sending. A client would have sized the ring for four at a table of eight and
parked the seats the extra players were sitting in four metres under the floor, taking their
nameplates and their own cameras with them. The count is now written through the syncing
property, read from it in preference to the roster, and the parking loop refuses to move a
seat anyone occupies whatever the count says. Three separate reviewers found this one.

A client also laid out only once, when the player count changed — which on a client happens
before the other players have spawned. It laid the table out for one body and left everyone
who arrived a few frames later at the shipped positions, on that screen, for the whole match.
It now re-lays out when the bodies change too, and forgets what it knew when a new match
starts.

The seat ring also reports what it actually produced now, a few seconds *after* the round
is under way rather than at the moment it places anything — where everyone was put and
where they ended up are different questions, and only the second one is worth anything.

The chair, it turns out, is part of the character rather than part of the room, so it
travels with them — there was no furniture left behind.

### Found by auditing the above

Everything in this release was then read back over, and these came out of it. Several are
faults in the fixes themselves; two would have shipped a broken release to everybody.

- **Nobody but the host could see whose turn it was.** The turn readout walked the server's
  roster, so it was permanently blank on every client — and the tabletop markings it replaced
  are switched off on *every* machine. Other players had no indicator at all. It now reads
  the synced active slot and finds players in the scene, and names the seat when it cannot
  find a player for it.
- **Aiming at a neighbour disagreed between machines.** "Who is across from me" also keyed
  off the server's roster, so a client fell through to the shipped four-seat table and
  answered seat 0 for every seat above the third, while the host answered correctly.
- **Both deal methods were Harmony-patched *and* natively rewritten.** The mod's own rule is
  never to do both to one method, because a detour overwrites the bytes the scan reads. Two
  logging patches were quietly breaking it; they are gone, and the safety net that was on the
  deal has moved to `ResetRound`, which nothing scans.
- **The turn watchdog switched itself off the moment anyone emptied their hand** — for the
  rest of the round, at exactly the point in a round when stalls are likeliest. It now tells
  "played out" apart from "not dealt yet", and stands aside during a liar resolution rather
  than handing somebody the turn in the middle of one.
- **A release could publish a stale plugin.** Nothing checked that the zip's plugin matched
  the tag. The zip on disk really did contain 0.28.0 while the tag would have been v0.29.0 —
  and the installer tells every downloader to check exactly that number on screen, so a
  correct install would have looked broken to everyone. Now verified inside the zip, and the
  release aborts naming both numbers.
- **The "nothing sensitive would be published" gate only looked at tracked files**, and the
  very next step commits untracked ones and makes the repo public. A stray decompilation
  dump or a log carrying local paths would have passed. It now checks everything that would
  actually be committed.
- **The installer crashed instead of asking.** With no Steam in the registry it died on a raw
  PowerShell error rather than reaching the "type the folder in yourself" prompt, and its
  fallback guess for the standard Steam folder expanded to `C:\Program Files(x86)\Steam` —
  no space, a path that can never exist.
- **Ordinary players were being written a log they never asked for**: about a megabyte and a
  half per launch, mirroring BepInEx's own log into a folder nothing ever tidied and the
  uninstaller does not touch. It is now only written when several copies run at once, which
  is the case it exists for, and old ones are pruned.
- The table markings could come back permanently: one transient exception latched the whole
  thing off for the rest of the process, so later matches showed the misleading chevrons
  again with nothing in the log to say why. It now retries and gives up per match, loudly.
- The red version-mismatch banner was never cleared once the lobby ended, so it stayed across
  the screen for the whole match and back at the main menu, naming somebody who had left.
- Screenshots overwrote the previous run's in place; each run now gets its own folder, and
  old ones are capped.
- A lobby that failed to arrange podiums pushed a 30-second back-off that the *next* lobby
  inherited, so it spent its first half minute doing nothing.
- Developer logging was silent on clients — the hooks are on SyncVar setters, which Mirror
  only calls on the server. Clients now poll, tagged `seen` to be honest that a poll
  edge-samples.
- Documentation corrected where it asserted things the code does not do: the version audit
  runs on every peer rather than the host, `CardTypeFix` has never fired (the thresholds are
  rewritten inside the deals instead), the turn watchdog does not fire once per round, and
  the bots no longer clear `HaveTurn` themselves.

### Also

- A liar call that never resolves now says so in the log and restarts the round, instead of
  freezing the table silently. A bot could not pull that trigger, so this
  is a step that can genuinely stop. It also checks that the match is
  not simply *over*: it fired at the exact moment a match was won and dealt a fresh hand to a
  table with one player left, stepping on the victory screen.
- `AutoTestPlayers` sets how many sit down in an automatic test. A partly full table has to
  re-space its seats and a full one does not, so they are different cases — and testing the
  five player case by lowering `MaxPlayers` would change what is being tested.


## v0.28.0 — tested with real players at last

Every test until now used fake players made inside the host's own process. They fill seats
and play cards, but they have no network connection at all, so nothing that happens *between*
machines was ever exercised — which is exactly where a real table breaks. Twice now, "it
worked with bots" has meant nothing.

**Several real copies of the game can now be run on one machine and played against each
other.** Two facts made it possible: copies of the game will run side by side, and the build
already contains a plain TCP transport (Telepathy) beside the Steam one, so Mirror can be
pointed at 127.0.0.1 instead of Steam. Steam itself cannot do this — every copy signs into
the same account, so they cannot be distinct members of one lobby.

A five player game has now been played this way, with five genuine connections: all five
seated on their own seats, a deck of 25 dealt in the right proportions, every player holding
their cards, and the turn passing from one to the next. No errors from the mod on any of the
five.

What that immediately found and fixed:

- **The deal fallback was re-dealing to everybody, every round.** With real clients the cards
  arrive correctly but the flag saying a player is holding them lags behind. The fallback saw
  "not holding" and handed out five fresh hands over the network each round. It now tells the
  two cases apart: cards present but unflagged is just a flag to set, and only a genuinely
  empty hand is dealt again.
- **Two players with the same name were treated as the same person.** The guard against one
  player being seated twice fell back to matching on display name, so two friends who happen
  to share a Steam name would have had one of them silently dropped from the table. It now
  only falls back to names when there is no Steam id to go on at all.
- **Every copy of the game now writes its own log.** BepInEx writes one log file in the game
  folder, so a second copy could not open it and everything it had to say was lost.

Developer-only and off unless asked for: the harness is driven by environment variables, so a
normal installation is untouched.

## v0.27.0 — the turn is written down, and the table is clean

- **Whose turn it is now appears in words**, top left, under the round card and the claim.
  "BOT-7's turn", or "Your turn" in green when it is you. This is the thing the markings on
  the table were being read as, and it says it plainly instead.

- **The markings on the table are gone.** They were never a turn indicator: at four players
  all four are switched on at once on every turn, nothing drawn on the tabletop changes
  angle when the turn moves, and nothing in the game aims anything at a player. They are
  four static seat markings, so with eight seats they sit in front of every *other* seat and
  the one nearest the player up is usually their neighbour's. They are switched off and held
  off, because the game turns them back on as each round begins.

- **The lobby camera steps back rather than climbing.** It was rising four metres and looking
  down at the tops of everyone's heads - which also put each name plate, and the
  character-select panel in the same group, on top of the character's own body, so nobody
  could find where to click to change character. It now prefers stepping back, rises only as
  much as it must, and chooses the framing that leaves the fewest people hidden behind
  somebody rather than the first one that merely fits everybody in.

- **The name plates are turned to face the camera and otherwise left alone.** Moving them was
  the mistake above; the game already puts each one beside the podium it belongs to.

- **The camera move is smooth.** The blend was being stepped on the half-second sweep that
  does the podium bookkeeping, so a move lasting a second and a bit was sampled about three
  times. It runs every frame now; the bookkeeping still does not.

Four defects found by an audit of the whole mod and fixed:

- **The seat ring sank a metre every round at two or three players.** The ring is fitted from
  the first four seats, and unused seats are parked four metres down - below four players
  those two sets overlap, so each round fitted the ring partly from a seat the previous round
  had dropped. The table, and everyone at it, sank and drifted until the game was unplayable.
- **Renumbered seats never reached the other players.** Compacting seat indices wrote the
  SyncVar's backing field instead of the synced property, so the host renumbered everybody
  and told nobody: the seat a player is drawn at, dealt to and given the turn at could
  disagree between machines.
- **Clearing the table markings switched off card furniture with them.** Fixed by touching
  only the marking group's children and, for the discs beside it, only what they draw.

## v0.26.1 — developer mode stops taking photographs

- **Screenshots are off unless asked for.** Developer mode had begun taking a picture every
  five seconds, which is right for an unattended test run and wrong for anybody actually
  playing with the panel open: a few megabytes a shot and a visible pause each time. It is
  now its own setting, `ScreenshotEverySeconds` under `[Developer]`, and it defaults to zero.
  Set it to 5 when a run needs a picture record.

Nothing else changed. Developer mode itself is still off by default, so a normal install is
unaffected either way.

## v0.26.0 — every seat is dealt, and dealt a fair deck

The night's work. Two constants found by reading the compiled deal account for most of what
was wrong with a round of more than four players.

- **The deal only ever visited four seats.** It does not deal everyone in one pass: it deals
  one seat, steps a cursor on, and re-launches itself for the next — and the cursor stops at
  four. So with the player array already widened, all eight players were placed into it
  correctly and then only the first four were ever visited. Seats five to eight were never
  told the round had begun and never told they were holding cards: dealt on paper, empty in
  the hand. The deal then declared itself finished and handed out the first turn regardless,
  which is why a turn could arrive before anybody was holding anything. One constant, and it
  explains the empty corner seats, the missing hands and the early turn together.

- **More than half the deck was Jokers.** Which face a card gets is decided by three
  thresholds on its index — under 6 an Ace, under 12 a King, under 18 a Queen, otherwise a
  Joker — and those are the numbers for a twenty card deck. Doubling the deck without
  touching them made every card from nineteen up a Joker: twenty-two of forty, against two
  in twenty as shipped. Not a crash, and worse for it — the game ran and the bluffing was
  ruined. The mod had patched the method that does this arithmetic, but the compiler had
  inlined that method into both deals, so the patch had no call site and had never once run.
  Eight players now get **12 Aces, 12 Kings, 12 Queens and 4 Jokers** — exactly two vanilla
  decks, which is the composition this was always meant to have.

- **The turn no longer skips every other player.** When the safety net stepped in it advanced
  from a seat the game had already moved on, so seat 1 was followed by seat 3, then 5. It now
  distinguishes a seat that is merely waiting to be handed the turn from a table with nobody
  due, and gives rather than advances.

- **Turns no longer begin before the cards arrive.** The watchdog was watching for card
  *values* to exist, which happens well before the cards reach anyone's hands.

- **The lobby camera pulls back only when a fifth player joins**, and eases there over about
  a second rather than cutting; it returns when the table drops back to four. It also had to
  be taken off the Cinemachine brain that owns the lobby shot — the brain re-poses the camera
  every frame after everything else runs, so the raised shot was being applied and then
  overwritten before the frame was drawn.

- **Lobby name plates** hang above the player they name and turn to face the camera while the
  wider shot is held, so it is clear whose name is whose.

- **Table name plates for the added seats** follow the ring of seats. They had been placed by
  taking one seat's offset in world space and reusing it for all of them, which left all
  three at the same angle and outside the ring.

- **A player dropping mid-round** no longer strands the turn: the ring walked to find the next
  player who can act was four seats wide.

- **The seat markings on the table.** The group the game calls `TurnArrows` is not a turn
  indicator, despite the name — at four players all four are switched on at once on every
  turn, and nothing drawn on the table changes angle when the turn moves. They are markings,
  one per shipped seat. With eight players they land on every *other* seat, so the marking
  nearest whoever is playing usually belongs to their neighbour, which is what "the arrow is
  pointing at the person to the right" is. Every seat now has one, copied from the game's own
  and turned to that seat's bearing.

## v0.25.1 — the version it says it is

v0.25.0 called itself v0.24.0. **Install this over it.**

- **The version was written down twice and the two disagreed.** The number in the corner of
  the screen, the name the loader logs, and the handshake that compares builds between
  players all come from a constant in the source; the release number comes from the project
  file. Only the second was raised. So v0.25.0 shipped announcing itself as v0.24.0 — the
  wrong number on screen, and, far more serious, a handshake that would have told somebody
  on a genuine v0.24.0 that their build matched. Everyone in a lobby has to be on the same
  build, and that check is what enforces it.
- **The build now refuses to run when those two numbers disagree**, with a message saying
  which file to change. This was a shipping defect rather than a typo, so it is stopped at
  the point where it is made rather than noticed afterwards.
- A podium fix that only shows above eight: podiums past the eighth were all placed on the
  same spot as the eighth instead of continuing into a further row. Eight never reaches it,
  but the maximum is a setting that accepts more.

Everything in v0.25.0 below is in this build too.

## v0.25.0 — everyone is one player again

**If you have v0.24.0, update.** With five real players it seated every one of them twice.

- **The mod was seating people before the game had started the match.** A five player game
  showed it: the match scene loads, the lobby already holds five, and the table roster is
  still empty because `StartGame` has not been called yet. Seeing five in the lobby and
  nobody at the table, this decided the game had missed everyone and seated all five itself
  — and then `StartGame` ran and seated them properly on top. Ten characters, ten roster
  entries, eight seats, and every player standing inside another one, with the camera
  looking out of somebody else's face.

  It now waits for the game to seat people and for the table to stop changing before it
  believes a seat is empty. Two further guards sit behind that: one person can no longer
  enter the roster twice whatever else goes wrong, and a duplicate entry is dropped rather
  than moved to a seat of its own, which is what pulled the copies apart across the table.

Three more things reported from an eight player table, each with a definite cause.

- **Players in the seats this mod adds were not dealt a hand.** The safety net that hands
  out cards when the game's own animation does not asked the game a simple question — is
  this player holding cards? — and the game answered yes for all eight while the added
  seats' hands were empty. That false yes is why the net never caught them. It now counts
  the card objects actually switched on in a hand and compares that with the number of cards
  dealt, so an empty hand is dealt regardless of what the flag claims. It still does nothing
  when the hands arrive by themselves.

- **The arrow on the table pointed one seat past the player whose turn it was.** The table
  carries four arrows, standing at its centre and turned to face the four seats the game
  shipped with — ninety degrees apart. Eight players sit forty-five degrees apart, so those
  four arrows land on every *other* seat: showing arrow number three for the player in seat
  three points at seat six. Nothing in the game aims an arrow at anybody, so one is now aimed
  straight at the seat in play, and the rest are kept switched off so only one ever shows.
  At four players the shipped arrows already line up and are left alone.

- **Players five to eight in the lobby stood off the side of the screen.** The four shipped
  podiums are a row, and the extras were continuing it sideways past both ends — twice the
  width the lobby camera frames. The row is now doubled instead of lengthened: each extra
  podium stands behind the shipped one in the same place along the row, half a space to the
  side so a character at the back is seen in the gap between two at the front rather than
  hidden behind one. The camera lifts and tilts down until nobody at the back is standing
  behind somebody at the front, and is left exactly as the game had it if no amount of
  lifting achieves that.

## v0.24.0 — everyone is actually dealt a hand

The deal happens in two halves. The first works: every player is given five card values,
and that half is plain server code. The second — the animation that puts the card objects
into people's hands, and then gives out the first turn — is a coroutine, and above four
players it does not run to completion. The table ends up dealt on paper and empty in the
hands, with nobody able to act and nothing in any log to say why.

- **The cards are now handed over directly when that animation does not deliver them.**
  Each waiting player has their hand applied and shown, and the game's own message is sent
  afterwards so a player on another computer receives theirs the usual way. It waits three
  seconds first and does nothing at all if the hands arrive on their own, so a table where
  the game manages by itself is untouched.
- Sending the message alone is not enough on the machine it is sent from — the hand has to
  be applied there as well. That distinction cost a test run to find and is the difference
  between a full hand and an empty one.

Verified at eight players with none of the test tooling driving it: a real player is dealt
a visible hand where before they got nothing.

## v0.23.3 — the diagnostic was breaking the deal

- **A watcher added to find out why cards were not handed out was itself stopping them.**
  Harmony could not patch the coroutine it was watching, and a half-applied patch on a
  `MoveNext` leaves the coroutine unusable — so the routine that hands out the cards and
  gives the first turn stopped running. The diagnostic was causing the fault it was meant
  to explain. It found the four-element player array first, which is a real fix and stays.
- What replaces it patches only the ordinary methods that *create* those coroutines, never
  their `MoveNext`, which is safe and answers the same question.
- Bots are shown their hand rather than only recorded as holding one: applying the card
  state records the cards, showing the hand is a separate step, and it is the one that puts
  the meshes in a player's hands.

## v0.23.2 — bots hold cards and carry a loaded gun

- Everything a player physically receives arrives over their own connection: the card
  objects, the flag saying they are holding cards, the revolver being loaded. A bot has no
  connection, so none of it reached them — dealt a hand that existed only as numbers, sat
  there empty handed with no gun, and the round waited for everyone to be holding cards
  before giving out the first turn. The host now runs the receiving end on their behalf,
  calling the same methods a real client runs on the message rather than sending one.
  All eight now hold five cards and a loaded revolver.

## v0.23.1 — the cards reach every seat

- **The deal built a four-element array and indexed it by seat number.** The routine that
  physically hands the cards out starts with `new PlayerStats[4]` and then does
  `array[player.Slot] = player`, so a player in seat four or beyond was off the end of it.
  It threw on the routine's first step — and because that routine is a coroutine, the
  exception was swallowed silently. No card objects were handed out, the first turn was
  never given, and nothing in any log said why: every card was recorded as dealt while the
  deck sat untouched on the table. The four is an immediate operand handed to the array
  allocator, so it is rewritten in memory like the deck size and the turn wrap.
- Bots can no longer be added once a match has started. One added mid-match has no podium,
  so the game's own seating throws for it, and the resulting errors read like a dealing
  fault when they were nothing of the kind.
- Developer mode reports how far the deal gets, because a coroutine that dies part way
  through is otherwise completely silent. That is what found the above.

Still outstanding: a bot receives no card objects and does not load its revolver. Both
arrive over a player's own connection and a bot has not got one — a limit of the test
harness, not of eight players. A real player in seat five is dealt normally.

## v0.23.0 — eight players actually play

The core loop, end to end at eight: everyone registers, everyone is seated, everyone is
dealt, and the turn goes all the way around the table and wraps back to the first seat.

- **The fifth player could not be seated, and that was one missing component.** When a
  match starts, the game does not number a player by the order it seats them — it reads
  the number off the seat itself: `Slots[n].GetComponent<Slot>().SlotID`. The seats this
  mod adds were bare markers with no such component, so that returned null and the whole
  seating sweep threw a NullReferenceException on the first added seat. It stopped after
  four because four is exactly how many seats the game shipped with — everyone after that
  was left in the lobby roster, never at the table. Added seats now carry a real `Slot`
  numbered to match their position, with their own seat camera copied across so a person
  sitting there sees the table from their own chair.
- **Seat numbers are checked rather than assumed.** Every seat must carry its own list
  position and no two may share one; a duplicate puts two players on one number and one of
  them never gets a turn. Anything wrong is reported, not silently patched over.
- **The first turn was never handed out**, so a fully dealt table simply sat there. The
  game gives it from inside the deal's animation, behind a filter that does not always
  produce anybody. A round that is dealt, holding cards and has nobody able to act is now
  recognised as the stall it is and moved on through the game's own `GiveTurn`.
- With eight at the table the deal is right: forty cards, forty card objects, five each.

Developer mode gained enough to prove all of the above by itself — bots take a turn,
throw one card and hand the turn on, and the host's own seat is played too while an
automatic test is running, so a whole round runs unattended.

Lobby podium placement was also corrected: the shipped podiums are a row, not a ring, and
extending them as a ring put the extra four *behind* the original four. Wider table
layout, seat spacing and camera framing are deliberately still outstanding — playable
first.

## v0.22.0 — a way to test eight players without eight people

Everything here is off unless `DeveloperMode` is switched on, and none of it changes an
ordinary game. It exists because every remaining fault needed eight people in a room to
see, and that is not a test anybody can run twice.

- **Bots that fill the empty seats.** A bot is the game's own player object, spawned
  through the networking layer, registered in the same roster, given a lobby podium by the
  same method and dealt to by the same deal — not a simulation. Eight players now assemble
  in a lobby on demand, and the four extra podiums added in v0.21.0 have been seen in use
  for the first time. On its turn a bot waits a second or three and throws one card, which
  is always a legal move; it is not meant to play well.
- **A debug panel on F8**, with the same commands on function keys: add or remove a bot,
  fill the table, print the player list, the seat assignments, the lobby podiums, the deck
  state or whose turn it is, skip a turn, start the match. It also shows a live count of
  players, seats, the active slot and the deck size.
- **A full account in the log** of registration, lobby creation, seat assignment, dealing,
  turn changes, eliminations, round boundaries and deck size — each tagged so one concern
  can be read back on its own. It calls out the things that have gone wrong before:
  a player dealt nothing, two players on one seat, the turn indicator disagreeing with
  whose turn it is.
- **`AutoTestFullTable`** runs the whole thing by itself: host, fill, start, report. One
  launch, one round, no keyboard.

What it found in its first hour, all of it previously invisible:

- **`Manager.StartGame` throws part way through seating.** It seats about four players and
  then stops, so at eight only five reach the table and the rest are simply lost — in the
  lobby, in the roster, never at the table. This is the largest remaining limit, and it is
  now visible in one line rather than costing a session to notice.
- The game's own `SpawnPlayerwithskin` seats a player without adding them to the roster,
  so seating anyone outside that sweep does not count them.
- `OrderSprtes`, a per-player list, ships with **three** entries and was only grown once a
  round was already being set up — after seating had needed it. It is now grown first.
- A player with no connection is never told they are holding cards, and the round waits
  for everyone to be holding cards before the first turn.

## v0.21.2 — the installer is reusable, and says so

- The installer always asked GitHub for the newest release, so re-running the same file
  has always been enough to update - but nothing said so, and it told people to check the
  bottom left for their version, which is no longer where it is. It now says both.

## v0.21.1 — the version moves to the top left

- The version was drawn along the bottom of the screen, on the same line as the game's
  own version string. Two of them overlapped into one unreadable smear, which defeats
  the point of showing it at all. It now sits in the top left, on a dark panel so it
  stays legible over a bright menu as well as a dark bar.

## v0.21.0 — the sixth player, and turn order that skipped seats

Everything here came from mapping the game's compiled code for hard-coded fours before
changing anything. That map is now `docs/PLAYER-LIMITS.md`.

- **The sixth player was refused by the Steam transport, underneath the game.** There is a
  third connection limit nobody had found: the Steam transport's own server checks its
  connection count before the game or its networking layer ever see the attempt, and
  rejects with *"would exceed max connection count"*. The host does not connect to itself
  over Steam, so that count holds only the other players — a limit of four meant four
  guests plus the host, exactly the five that worked, and the sixth bounced with nothing
  in anyone's log. Raised wherever that server is built.
- **Turn order silently skipped seats five to eight.** Advancing a turn searches for the
  next living player and, on finding an empty seat, checks `seat > 3` before wrapping to
  seat zero. A full table happened to work; the moment anyone in the first four seats died
  — which is most of a round in this game — the search stepped past seat 3 and jumped
  straight back to the start, never visiting the later seats. That is the reported "it
  makes players play when the arrow isn't pointing at them". The same hard-coded seat
  three governed going backwards. All five places are now rewritten in memory, the same
  way the deck size is.
- **Who is on your left, right and across was a fixed four-by-four table.** Anything
  outside the first four seats fell through to "seat zero", so every extra player thought
  seat zero lay in all three directions. It is now worked out from the number of players
  present, and at four players produces exactly the table the game shipped with.
- **Players beyond the fourth now appear in the lobby.** The lobby has four podiums and
  the host picks a free one for each arriving player; the fifth threw, and because that
  same code is what places their body, they had no podium and no avatar until the match
  started. Extra podiums are now built from the existing ones — with a fresh, never-spawned
  identity, so the networking layer ignores them entirely — placed by continuing the arc
  the originals stand on, and each is given its own name plate rather than sharing one.
- **A seat given to an extra player never reached anybody else.** The fallback that seats
  a player the game could not place was writing the plain field instead of the synced one,
  so only the host knew about it. Every other player kept seeing them in seat zero.
- **Removed a deck patch that was attached to the wrong method.** It was scaling the list
  of cards handed to `AddCards`, which is not the deal — it is a player *playing* cards.
  Above four players it would have replaced a two-card play with a whole deck's worth. The
  deal itself has been handled properly since v0.20.0.
- One configurable maximum. Everything that raises a cap now reads a single value, and the
  count the game shipped with is kept separate from it, since scaling the deck in
  proportion needs the original and must not follow the setting.
- The plugin no longer waits a fixed number of frames before its optional self-test; it
  waits for Steam, which was not ready and made the test fail every time.

## v0.20.2

- The build no longer emits a symbol file or records source paths.
- The old settings file is matched by its ending rather than its full name, so a copy left
  behind by an earlier version is cleared on install.
- Every release page now describes what actually changed in it. They had all carried the
  same text, and that text still claimed seats and dealing were untested.

## v0.20.1

- The plugin id is now `liarsbar.eightplayers`, so the settings file is now
  `BepInEx/config/liarsbar.eightplayers.cfg`. The installer wipes the old file, so nothing
  needs doing by hand.
- Added this changelog. Release notes now come from it rather than being written twice.

## v0.20.0 — the deck was hardcoded

The real cause of cards never working above four players.

- **The deal's deck size is a constant compiled into the game.** Decompiling showed
  `DealBasicOrDevil` builds `Enumerable.Range(1, 20)` and `DealDeck2` builds
  `Range(1, 28)`. Adding card objects never changed it, so every round produced twenty
  cards no matter how many people sat down: four full hands, nothing for the fifth player,
  and an index past the end. That single constant explains the crash, the missing cards,
  and why the deck never appeared to double.
- The constant is now rewritten in memory, scaled by the cards-per-player the game itself
  uses. Five players get 25 and 35; eight get 40 and 56.
- **Card faces are computed, not looked up.** `n<=6` Ace, `n<=12` King, `n<=18` Queen, else
  Joker. Nothing threw on a bigger deck — everything past the last threshold simply became
  a Joker, so a 25 card deck would have dealt six Aces, six Kings, six Queens and *seven*
  Jokers. Thresholds now scale with the deck, giving exactly 12/12/12/4 at eight players:
  two vanilla decks.

## v0.15.1 — installers always start clean

- Both installers delete this mod's plugin and settings before installing, including any
  renamed or duplicated copies. Keeping settings across an update had let a stale option
  silently disable a fix, and a leftover plugin had put players on different builds in the
  same lobby. Both cost whole test sessions.
- BepInEx's generated `interop` folder is deliberately left alone; rebuilding it is slow
  and it does not belong to this mod.

## v0.15.0 — fixes to the mod's own patching

- **Patches were cancelling each other out.** Two of this mod's handlers sat on the same
  game method with no ordering between them. Once one absorbed the error the next saw
  nothing, so the code that seats an extra player may never have run at all. The handler
  that acts now runs first and passes the error on, so the one that reports it still does.
- **Trimming seats was a one-way door.** Spare seats were removed so turn order could not
  land on an empty chair, but they were discarded — if someone joined and the table grew,
  there was no seat for them. Trimmed seats and nameplates are now kept and restored.

## v0.14.1 — simpler card index wrapping

- Removed a "learn the deck size" branch that the following bounds check already covered.
  It only added state that could mislead. An ordinary four player round is unaffected.

## v0.14.0 — lists match the players present

- **Seats and per-player lists were expanded to the maximum and left there**, so anything
  walking them visited empty chairs. The turn indicator pointed at nobody while a real
  player acted, and dealing that walks seats skipped people. Both symptoms were one cause,
  not two. Everything is now sized to the players actually present, and seat indices are
  compacted so no index can exceed the roster.
- Seats this mod added are deactivated rather than destroyed, and seats the game shipped
  with are never removed, so a later round can grow again.
- The card index is wrapped against the vanilla deck so a second deck is an exact copy of
  the first, keeping 6/6/6/2 rather than inventing a distribution. (Superseded by v0.20.0,
  which found the deck size itself was fixed in the game's own code.)

## v0.12.0 — best-effort fixes for dealing above four

- `StartPlayerCount` is corrected before the round is set up. It lagged at four while five
  players were seated, so anything looping over it dealt to four people and left the fifth
  with nothing — exactly the reported symptom.
- Seat indices are compacted into a contiguous range, so a player cannot hold a seat index
  beyond the number of players present and send something indexing off the end.

## v0.11.1 — players move with their seats

- Re-spacing the ring moved the seats, but bodies were placed when they spawned and stayed
  put. The turn arrow follows the seat, so it pointed at empty space while the player acted
  from where they had originally spawned. Players are now moved onto their seats, on the
  host only, so a client cannot fight the position sync.
- The release script had created a version as a draft, which is invisible to the "latest"
  link the online installer fetches — anyone installing "the latest version" silently got
  the previous one, and the script reported success anyway. It now publishes drafts and
  fails outright if the latest release is not the one it just built.

## v0.11.0 — the ring fits the players present

- With five players in an eight seat ring, the occupied seats covered only half the table:
  players bunched on one side, gaps opposite, and the turn indicator pointing into a gap.
  Seats are now spaced evenly for the number of players actually present, and unused seats
  are parked out of the way.
- A player the game could not register now receives the lowest unclaimed seat instead of
  remaining a ghost with no body, no cards and an arrow pointing at their empty chair.

## v0.10.0 — version visibility, and a doubled deck

- The running version is drawn in the top-left corner, and the host names anyone whose
  build differs. Three different builds had been in one lobby at once, and that mismatch
  corrupts shared state for everybody.
- Above four players the deck is doubled outright rather than sized per player, keeping the
  vanilla ratios exactly.
- Seats are laid out in index order around the table. New seats had been appended to the
  end of the list but placed physically between the original four, so list order and
  seating order disagreed and the indicator pointed at one seat while someone elsewhere
  acted.

## v0.9.0 — mismatched builds report themselves

- Each client publishes its version through Steam's lobby data and the host checks every
  member, naming anyone who does not match. Steam data rather than an in-game message on
  purpose: it works between mismatched builds, which is exactly when it is needed. Two
  sessions had been spent chasing symptoms that turned out to be one player who had not
  reinstalled.
- Three more per-player collections are grown so the deal can complete, and every remaining
  collection is logged at round setup so a further surprise names itself in one round.

## v0.8.0 — dealing to five, and skipped turns

- More than one collection is involved in a deal; only one was being topped up. The card
  pools and the per-seat list are now all grown.
- Turn order skipped the extra player because the roster count stayed at four. It is now
  corrected after the round starts, even though the game's own start method throws.

## v0.7.0 — the deck is topped up

- With five players seated the deal failed outright: five players need 25 cards from a deck
  built for 20. Spare card objects the game already owns are used first, and cards are only
  duplicated after confirming at runtime that they carry no networking component.

## v0.6.0 — in-game seats instead of lobby panels

- Lobby panels are networked scene objects and **cannot** be added by a mod. Three
  approaches were tried and the first cost several test sessions; the mod now reports the
  limit once instead of attempting it.
- The in-game seat ring is plain markers, so that *is* extended. New seats are placed on
  the circle fitted from the seats the game shipped with, so the original four never move.
  Nameplates are extended too.

## v0.5.0 — a stale setting was disabling the fix

- The previous version had shipped the lobby expansion switched off, and the installer
  preserved existing settings, so that "off" survived the update and the fix silently never
  ran. The option was removed entirely rather than defaulted on.
- The plugin reports its real version instead of a hardcoded one, which had made it
  impossible to tell from a log which build someone was running.

## v0.4.0 — the fifth player can be seated

- Four lobby podiums is a hard ceiling of four players: the game picks a free one from a
  list and fails when none are left. Expanding that list turned out to be required, not
  cosmetic as v0.3.0 had assumed. (v0.6.0 later established this cannot be done safely at
  all, and took a different route.)

## v0.3.0 — clients no longer disconnect

- The mod had been duplicating networked scene objects to add lobby podiums. That corrupted
  spawn handling and disconnected everyone in the lobby. An error inside the game's own
  code, blamed earlier on the game, was a downstream symptom of this.

## v0.2.0 — the fifth player can join

- **The networking layer keeps two connection limits.** Only the visible one was being
  raised; the one actually checked when a client connects is installed separately, and the
  game always set it to four. Steam admitted a fifth player and they were dropped straight
  back to the menu.
- Fixed the lobby seat arc: angles were sorted by a raw value that wraps at 180 degrees, so
  a ring straddling that boundary produced a 113 degree step instead of 22 and scattered
  the podiums, stacking some on top of each other.

## v0.1.0 — first release

- Raises the Steam lobby limit and the connection cap from 4 to 8.
- One-click installer that finds the game through Steam automatically, plus a matching
  uninstaller.
