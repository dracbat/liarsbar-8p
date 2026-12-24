# Custom maps: the build pipeline

A map is a visual layer loaded over one fixed base bar (v1: the Underground, scene `Game`). The game's table,
colliders, seats and networking stay; the map hides the bar's dressing and shows its own scene around the table.
This folder holds the public half of the pipeline: editor code, base-bar data and the map definitions. The Unity
project that holds the scenes and third-party assets is local only and never published.

| Path | What it is |
|---|---|
| `unity-tools/` | `com.lb8p.maptools`, a local Unity package (editor code only) |
| `unity-tools/BaseBars/Underground.json` | the base bar as measured in game: table pose (yaw 0), cameras, keyword sets the game's shaders use |
| `defs/_schema.json` | the definition format (JSON Schema) |
| `defs/<id>.json` | one definition per map; `_example.json` is the one to copy |
| `thumbs/<id>.jpg` | the picker's picture per map (150 KB or less) |
| `assets-manifest.json`, `CREDITS.md` | every third-party asset the maps ship or were made with: source, author, licence, files and SHA-256, what was changed |
| `../tools/build-maps.ps1` | runs the build in Unity batchmode |

## New in v4.1.0, for people who build maps
- **A sign and an opening shot.** Every map that ships has its own LIAR'S BAR FULLY LOADED sign (`Sign_FullyLoaded`)
  and a camera marker in front of it (`Anchors/Cam_Waiting`); the match opens there and glides to the seat. Step 5 has
  the measures, the validator's `INTRO` rule refuses the rest, and `LB8P.MapIntro.Batch` draws the shot and the glide.
- **Sounds and music.** A map brings its own start music and match music (`audio.start`, `audio.music`) and its own room
  sounds. There are firm limits, so that nobody has to turn a map down to follow a friend: "How loud a map may be" and "The
  map's own music". `MUSIC_LEVEL` and `AMBIENCE_LEVEL` refuse what is too loud, `SOUND_MISSING` what would never be heard.
- **Up to 8 different chairs** round one table (`chair.variants`).
- **New limits** in the definition's `budgets`. The rebuilt maps allow themselves 300,000 triangles, 220 renderers, 45 materials, 128 MB of
  textures on the graphics card and 25 MB in the release zip. What a map needs beyond that stands in its definition: The Hollow Keep
  318,000 triangles, 405 renderers, 50 materials and 4 realtime lights; The Drowned Observatory, The Hollow Keep, Neon Vice and The Last Horizon up to 28 MB. A chair may go to 12,000 triangles, 8 renderers
  and 4 materials.
- **LZMA bundles.** About a sixth smaller in the zip; the mod opens the match's map ahead of time to make up for the slower
  opening. Step 4 has the rest.
- **Two new checks before the game:** `LB8P.MapAudit.Batch` looks all round from the table, a seat and the floor, marks every hole
  in hot pink and plays every clip through; the validator refuses anything that moves through the players or the table.
- **Textures are stored so that they arrive whole at every quality level.** On the maps of this release every 2D texture, baked light
  too, has `streamingMipmaps` off and `ignoreMipmapLimit` on in its import settings (cubemaps arrive whole without it); a map's
  textures take 7 to 52 MB of graphics memory that way. The import rules here still switch streaming on, so change both by hand, and
  switch off Lightmap Streaming in the Player settings, or the next bake brings it back. For a streamed texture the mod asks for the
  finest mip that the player's level allows, but below the highest level the game's own textures overfill the streaming budget, and
  the engine then drops up to two more mips from every streamed one.
- **Meshes that stand still keep plain float vertices** (`VERTEX_FORMAT`): static batching reads nothing smaller, and packed ones
  turn to zeros in the bundle while the editor still looks right. The build makes them smaller by itself after the merge.

## Setting up the Unity project (once)
- Unity **2022.3.27f1** (the game's version) with HDRP **14.0.11**, linear colour space, Direct3D 11, static batching
  on, and the four HDRP assets named like the game's (see the design notes on matching the game).
- In the project's `Packages/manifest.json`, reference this folder:
  `"com.lb8p.maptools": "file:<path to this repo>/maps/unity-tools"`.
- Set `LB8P_MAPS_PROJECT` (the project folder) and `LB8P_UNITY` (Unity.exe), or pass `-Project` and `-Unity`.
- `tools\build-maps.ps1 -Template` writes `Assets/LB8P/Template/MapTemplate.unity`.

## Adding a map
1. **Pick an id** (`[a-z0-9_]{1,32}`; not `stock` or `random`; a leading `_` means a dev map that never ships). Copy
   `defs/_example.json` to `defs/<id>.json`. Fill in the name (English, upper case, in every language), the
   descriptions (en, tr, ru, zh-Hans; no `<` or `>`; at most 180 characters, the picker cuts the rest), `base: "Game"`, the budgets and the audio. Set `cameras.waiting` to
   `"Anchors/Cam_Waiting"`: the example has null, which only a developer map may keep.
2. **Source the assets.** CC0 and public domain first. Other licences only when they allow sharing a changed copy with credit (CC BY)
   or are font licences (SIL OFL: draw the letters into meshes or pictures, no font file ships); the credit line goes word for word
   into `CREDITS.md`. No NonCommercial, NoDerivatives or ShareAlike, no logos, and nothing that hints at an endorsement. Record every
   asset in `maps/assets-manifest.json` before it is used, those that are only rendered into a picture or painted into a sheet too. Put raw
   downloads in the project's `_downloads/` (never in a repo) and the imported copies in
   `Assets/ThirdParty/<site>/<asset>/`. Import rules apply on the first import under `Assets/Maps/` and
   `Assets/ThirdParty/`: textures 1024 max (2048 with a `_hero` name or `hero` label) with mipmaps, mip streaming
   (switch it off, see "New in v4.1.0") and compression, `*_Normal` as normal maps, `*_Mask`/`*_ORM` linear; models
   without cameras or lights and with generated lightmap UVs; audio Vorbis q50, and q35 for a map's own music (`mus_*`).
3. **Make the scene.** `-executeMethod LB8P.MapTemplate.NewMap -id <id>` copies the template to
   `Assets/Maps/<Id>/<Id>.unity` with the root `MAP_<id>`. Write `Assets/Maps/<Id>/Editor/<Id>Recipe.cs`, which
   places everything by code (see `unity-tools/Editor/Recipes/ExampleRecipe.cs`). Hand edits go under `Manual`.
   The rules:
   - the root stays at the table pose (Underground: (0.363, 0.309, -8.459), **yaw 0**) and stays **active**;
     local (0,0,0) is the table centre on the floor, the floor top is at y 0;
   - keep `Anchors/TableTop` and `table.top` at +0.830 m. The anchor is a reference, not the mesh height.
     Put the flat playing surface at **+0.825 m** so cards clear it during the deal and on landing.
     Leave the game's collider alone. Check both animations in a match, not just a still preview;
   - keep ambience and one-shots well under voice chat ("How loud a map may be" below; the validator measures it). The
     loader applies a common 0.7 gain, and the game's mixer then lifts the ambience by 12 dB: a flat wind of -20 LUFS
     belongs at a volume of about 0.016, not 0.5;
   - nothing within **r 2.5 m, up to 3.2 m** except the floor, `Table` (r 1.12 or less) and
     `Tier_MediumUp/TableDressing` (r 0.45-0.75, at most 0.25 m above the top; `Static/TableDressing` when its light or
     shadow is baked, because that part must then stay on at every quality); things hanging over the table
     start at 3.4 m;
   - keep the base cameras' sight lines open (the `_Guides/BaseCameras` markers), or give an anchor in
     `cameras` in the definition. `cameras.spectators` is a list of `{ "camera", "anchor" }`: the far spectator camera to
     move, by its name in `BaseBars/Underground.json`, and where to. A plain string (an anchor that takes the far camera
     nearest to it) is the first form of the list: still read by the mod and the tools, not for new maps;
   - materials are asset files on `HDRP/Lit` or `HDRP/Unlit` with a keyword set the game's own materials use
     (listed in `BaseBars/Underground.json`), or on one of our shaders in `Assets/LB8P/Shaders`; no GPU instancing;
   - only Unity renderers, lights, probes, audio, particles, animators, LOD groups and HDRP's light, probe, fog and
     Volume components; no colliders, cameras, scripts of our own, Terrain or TextMeshPro;
   - save `Tier_MediumUp` and `Tier_HighOnly` switched on: the mod turns them on and off by itself, and what is off in
     the saved scene is not checked;
   - at most 3 realtime lights (The Hollow Keep 4) and 1 shadow caster; at most 3 lightmaps of 1024.
   - **what moves** gets its clip from `MapAnim.Make`, `Store` and `Play` (`unity-tools/Editor/MapAnim.cs`). Place, turn
     and scale the object first, then give the channels that move: Make holds the others at the object's own value. (A
     position, rotation or scale channel that a clip leaves out plays as 0, which takes a prop to the table.) Nothing
     that moves may come within 2.25 m of the table's axis (the players and their chairs) below 2.6 m at any point of
     its loop. The validator plays every clip through and refuses both faults, and a clip that moves a child which is
     no longer there. It measures ordinary meshes only: when a clip carries a skinned mesh about, put a still copy of it
     (MeshFilter and MeshRenderer) under the object that moves, tagged `EditorOnly` so it never ships;
   - **the look every map shares** (`unity-tools/Editor/MapLook.cs`; the validator refuses a map without it):
     - **Exposure is owned** by the map's Volume: `MapLook.OwnVolume(profile, ev)` writes Fixed exposure with every
       parameter overridden (the bar's Automatic 2.08-4.50 EV limits blew a hall out when only the mode was set), sets
       the indirect multipliers and turns SSR and SSGI off. Light the map for EV 8 or more: below that the game's own
       leftover light on the players (the bar's probe volumes, CharLights and key light) shows. The Hollow Keep raises
       every source by `LightStops` in its recipe so its hall reads at EV 8.
     - **Light layers:** `MapLook.ApplyLayers(root)` puts every map renderer on light layer 7 only (the players, cards,
       guns and props the game spawns are on the default layer), map lights on both, reflection probes on both.
     - **The players' rig**, `Lights/Players`: realtime, shadowless lights on the players' layer only (a warm key over
       the table, fire or lamp fills, a cool rim), on at every tier. `Lights/Players/ApvOnly` is switched on by the
       loader only at quality 0 and 3, where the game lights the players with the bar's probe volumes and a map's light
       probes never reach them: after the bake, `MapLook.ApvFill(root)` sets it from the map's own probes at the seats,
       with their colour as it is. A recipe leaves the two lights alone afterwards; the validator says `APV_FILL` when they are
       not what the probes call for (an error when they are more coloured). `-executeMethod LB8P.MapLook.RefillBatch
       -maps <id>` sets them again without a bake.
       At quality 0 nothing is thrown back from the table and the floor, and chins would sink into black: there the mod
       adds one weak lamp low under the table (`MapFromBelow`, a seventh of what the rig gives the faces). A map that
       brings its own `ApvOnly/Bounce` keeps that one, at quality 3 as well.
       A map with hot probes at the seats scales them on the players' layer only (`OwnVolume(..., playersIndirect)`).
     - **Directional lightmaps** (CombinedDirectional): the game renders every lightmap with `DIRLIGHTMAP_COMBINED`. A
       non-directional bake shows black floors and glowing edges on every surface facing -X, -Y or -Z.
     - **Black squares in a lightmap:** where a lit texel sits beside an empty one, the packing now and then stores a whole
       square of 4 x 4 texels black, and only the packed picture shows it. `MapLightmaps.Mend()` after the bake finds and
       mends them in the open scene's lightmaps. `-executeMethod LB8P.MapLightmaps.CheckBatch -maps <id,id|all>` only counts
       them, `MendBatch` mends.
     - **The waiting view:** `Anchors/Cam_Waiting` (`MapLook.WaitingMarker`), named in the definition's
       `cameras.waiting`; the validator refuses a map that ships without it. The game's WaitingCamera has no
       look-at target and faces the bar's sign wall, away from the table, unless a marker moves it.
4. **Build.** `tools\build-maps.ps1 -Maps <id>` validates, bakes, builds and writes `Build/maps/`:
   `lb8p_map_<id>` (the scene), `lb8p_map_<id>_assets` (materials, light probes, one-shot clips, music),
   `lb8p_shared`, `fragments/<id>.json` (the definition plus files, hashes, materials and stats) and
   `build-report.txt`. Fix until the report says `RESULT: OK`. The report gives the size of each map's two bundles **in the
   release zip**, and their sum: at most **25 MB per map** with its sound, up to 28 for the fullest (`budgets.zipMB`; what a definition does not say is
   20), or the build fails and `assemble-maps.ps1` refuses it, which also gives the sum of all maps; and all of them
   together have to leave the whole release zip at or under 200 MiB, which every in-game updater checks: about 155 MB for
   eight maps. `package.ps1` and `release.ps1` say so from 190 MiB on, with the biggest files, and `release.ps1` refuses a zip
   over 200. The validator's `SIZE` is a guess before the build, up to a fifth off either way (a small room is guessed too
   high), so it warns as soon as the room may not fit and is an error only when it cannot; the build measures.
   The bundles are packed with **LZMA**: about a sixth smaller in the zip than LZ4. The engine unpacks such a bundle whole
   into memory when it opens it, so the mod opens the match's map ahead of time, in the lobby and while the table loads
   (`MapAhead.cs`), keeps it open through the match and closes it after. `-Lz4` packs the old way for a quick trial: the mod
   loads both, but do not ship it. The report's second line says which it was.
   `lb8p_shared` holds our own shaders (`Assets/LB8P/Shaders`, `LB8P/*`) with every variant the maps' materials use, and
   there is one for all maps. When maps are built in different projects, `assemble-maps.ps1` takes the copy that has all
   those variants (`variants` in `fragments/_shared.json`) and refuses when none has: a missing one is drawn magenta.
   `-ValidateOnly` checks without building; `-SelfTest` proves the validator still rejects seeded faults.
   A build that passes is then assembled (`tools\assemble-maps.ps1`) into the folder the mod reads: `maps.json`
   with the game's fingerprint, the bundles, `thumbs/` (from the build folder's `thumbs/`; pictures never go in the repo), `CREDITS.txt` and `release.txt`, in
   `dist\LiarsBar8P.Maps`, which `package.ps1` ships. A developer map goes to `dist\maps-dev\LiarsBar8P.Maps`,
   for test copies only. `-NoAssemble` skips it.
5. **Look at it before the game does.** `LB8P.PreviewRender.Render "<id>" "<dir>"` (an open editor) or
   `-executeMethod LB8P.PreviewRender.Batch -maps <id> [-out <dir>]` (batchmode with a GPU) renders the 8 seat views,
   the WaitingCamera as the game will show it (the `cameras.waiting` marker, plus the stock pose), the overview and the
   far spectator cameras with grey stand-in players at the seats (on the characters' rendering layers), then the
   seats, overview and waiting view again as at quality 0 and 3 (`*-apv`: the players' probe light off, the rig's
   ApvOnly fill on), plus a contact sheet and `views.txt`. `RenderWith "<id>" "<dir>" "ev=<n> views=<a,b> q=<level>"`
   is for calibration runs. `PreviewRender.Thumb` renders any pose into a JPG kept under 150 KB: the picker's picture
   goes in the build folder's `thumbs/<id>.jpg` (`Build/maps/thumbs/`), never in the repo (release.ps1 refuses any
   picture outside docs/images).
   Then look all round. `-executeMethod LB8P.MapAudit.Batch -maps <id,id|all> [-out <dir>] [-quality <0-3>]`
   takes six 90 degree faces, so all there is to see, from over the table, from a seat and from the floor beside it
   (`<view>-sheet.jpg`), and again with everything that no surface covers in hot pink (`<view>-holes.jpg`). `rays.txt`
   lists what a picture hides: surfaces seen from behind, surfaces that share a plane, missing materials, coarse and
   stretched textures. `motion.txt` plays every clip through and says how near it comes to the table and the room.
   Look at quality 2 (what it takes by itself) and 3. It opens the scene and never saves it.
   Then the opening shot. Before a match the game waits at `Anchors/Cam_Waiting`, on the map's own LIAR'S BAR FULLY
   LOADED sign (an object named `Sign_FullyLoaded`), and then glides to the player's seat in 2 seconds. The sign hangs
   7 to 13 m from the table and faces it; the camera stands 3 to 6 m in front of it, 1.6 to 2.4 m high and at most 9.5 m
   from the table's centre; the sign fills 55 to 75 percent of the picture's width with its lettering out of the outer
   12 percent; and 0.35 m stays free along the straight lines to the eight seats' cameras, 1.48 m from the table's
   centre and 1.56 m high as measured in the game, and to a low, a near and a far one, because the camera rides the
   character's head (1.16 to 1.73 m out, 1.30 to 1.66 m high). The validator's INTRO rule refuses the
   rest (developer maps get warnings). What it does not check: the camera leaves those lines on its way. It rises to
   as much as 2.9 m, over the heads of all who sit there, and comes down into its seat, so whatever hangs between the
   sign and the table hangs at 3.4 m or higher. And it leaves out layer 5, the game's own interface, until it is there:
   nothing of a map belongs on that. `-executeMethod LB8P.MapIntro.Batch -maps <id> [-out <dir>]` renders the shot, the
   same with the margins drawn in, eight moments of the glide to two opposite seats, and `intro.txt` with the numbers.
6. **Test in game** with the test kit (map list, pick, the performance run and the acceptance tests), and retake the
   thumbnail from an in-game shot if the in-game look differs.

## The map's own chair (optional)
The game's chair comes with each seated character, not with the bar: a `Chair` (or `Chair (1)`) object straight under
the character, 0.55 m wide, 0.64 m deep, seat top 0.49 m, back 1.06 m, no arms, 16,278 triangles. A map that names a
chair gets it at every seat: the mod hides only the game chair's renderers (its collider stays) and stands the map's
prefab in its place, as a child of the game's chair, for every player and bot, joins and replacements included
(`src/LiarsBar8P/Maps/MapChairs.cs`). Without a chair entry the game's chairs show.

- **The definition:** `"chair": { "prefab": "CH_<id>" }`. Optional fine-tunes: `"offset": [x, y, z]` (x and z within
  0.15 m, y within 0.05 m), `"rotation": [x, y, z]` (x and z within 10 degrees), `"scale"` (0.8-1.25),
  `"layers": "players"` (the default: the game chair's light and decal layers, so it is lit like the players) or
  `"own"`. An entry the mod cannot use is dropped and the game's chairs show; list `"chairs"` in `needs` only if the
  map cannot be shown without them (then it is refused instead).
- **Different chairs round the table (optional):** `"variants": ["CH_<id>_B", "CH_<id>_C", "CH_<id>_D"]` in the chair
  entry, at most 7 more prefabs. The seat with the game's number n (from 0) shows chair n modulo (1 + variants), `prefab`
  being chair 0, so every player at the table sees the same chair at the same seat. At a table of eight, seat 0 is at
  -Z, 1 at 45 degrees from it towards +X, 2 at +X, and so on round; the previews show exactly that. The fine-tunes, the
  rules below and the chair budgets apply to each variant by itself. The validator refuses a map with a variant that is
  missing or breaks a rule; in the game such a variant's seats show `prefab` instead, with one line in the log. A mod
  from before variants ignores the list and shows `prefab` at every seat.
- **The prefab** lives anywhere under `Assets/Maps/<Id>/`, as do its variants; the build puts them in
  `lb8p_map_<id>_assets` and their materials in the definition's materials table.
- **The seat frame:** the prefab's root is the pivot, at position 0, rotation 0, scale 1: the chair's base centre on
  the floor, +Z the way the sitter faces (towards the table), +Y up, metres. The mod puts that pivot where the game's
  chair stands under each character (each sits its own 0.03-0.47 m behind the seat point).
- **What fits** (the validator, `unity-tools/Editor/MapChair.cs`, refuses the rest):
  - footprint x within +-0.32 m, z from -0.40 to +0.34 m (neighbours at 8 seats stay 0.19 m apart);
  - from the floor (feet at y 0) to at most 1.35 m (the shortest sitter's eyes are at 1.30 m);
  - the seat top at 0.47-0.51 m over x +-0.15, z -0.10 to +0.20 (the seated pose rests at 0.49 m);
  - nothing above 0.62 m ahead of z +0.10 (arms and finials off the cards, hands and gun, and under the table's
    edge), and above 0.75 m only the backrest, behind z -0.15;
  - by default 3,000 LOD0 triangles, 4 renderers and 2 materials (aim for about 1,500 triangles and the map's own
    trim sheet). A definition may raise them in `budgets` (`chairTris`, `chairRenderers`, `chairMaterials`), but the mod
    never takes more than 12,000 triangles with all LODs together, 8 renderers and 4 materials. A LODGroup is welcome,
    and its lower LODs count towards the 12,000;
  - meshes only: Transform, MeshFilter, MeshRenderer and LODGroup. No colliders (the game's chair keeps its own; the
    dice mode's falling bottle lands on it), lights, audio, animation, particles or scripts;
  - materials are asset files on HDRP/Lit or HDRP/Unlit with a keyword set the game's materials use (the game's own
    chair uses `_DISABLE_SSR_TRANSPARENT,_MASKMAP,_NORMALMAP,_NORMALMAP_TANGENT_SPACE`), no GPU instancing. Their
    textures keep the map's texture sizes and count in its texture budget (one the room uses too counts once).
- **Light:** the chair is made at run time, so it is not lightmapped. With `"layers": "players"` it takes the light
  the players get: the players' rig, the game's key light, the probes. Shadow casting is the prefab's own (the game's
  chair casts).
- The previews draw the chair at all 8 seats; in game, `map chairs` lists what was swapped, seat by seat, and which model
  each seat shows.

## How loud a map may be
People play with voice chat. **A map's sound stays well under a voice: loud enough to hear, never so loud that somebody has to
turn it down to follow a friend.** This comes before every other wish about sound. With the game's sliders at full, a voice
reaches a player at about -20 dB (an assumption: the game levels voices itself). At a seat:

| What | Aim | Under a voice | Never above |
|---|---|---|---|
| start music | -34 dB | 14 dB | -31 dB, in any 3 seconds |
| match music | -45 dB | 25 dB | -42 dB, in any 3 seconds |
| all steady sounds of the room together | -47 dB | 27 dB | -44 dB |
| a single sound now and then (thunder, an owl), its loudest 0.4 s | -38 dB | 18 dB | -33 dB |

10 dB less is heard as about half as loud. To compare: the game's own start music is at about -25 dB there and its bar music at
about -48.

- **Bring every music file to -20 LUFS** (ITU-R BS.1770, the average most sound editors show). Then one volume means the same on
  every map: **0.2 for the start music, 0.091 for the match music**, which is also what a definition gets that names none.
- **No surges.** The loudest 3 seconds of a piece, start or match, stand at most 3 dB over its average at that volume, or the
  volume goes down.
- **The mod holds the top.** It plays start music at 0.28 and match music at 0.127 at most (11 and 22 dB under a voice for a file at
  -20 LUFS). A higher number in a definition is brought down to that, and the log says so in one line.
- **The validator measures every clip** as the build stores it, works out the level at a seat, and refuses what is over "never above"
  (`MUSIC_LEVEL`, `AMBIENCE_LEVEL`) with the volume that would fit. It warns about music that nobody would hear: start music under
  -39 dB, match music under -50. It prints every level, also when all is well.
- It counts the scene's sources that play by themselves, at the loudest of the 8 seats, and the one-shots at their anchors, those in
  `fx` (`oneShot`, and the thunder of `lightning`) included. It does not count reverb zones, a source's pitch, or how the engine
  spreads a mono sound over two speakers (up to 3 dB each): aim for the aim, not for the limit.
- **In the game,** `map music level` in the test kit listens for 3 seconds and says how loud the music really is and what its
  sliders add up to. It works on a stock bar too, so both can be compared in one session.

## The map's own music (optional)
A map may bring its own start music and its own music for the match. Without the fields the game's plays, as in its own
bars. The winner music is always the game's.

```json
"audio": {
  "start": { "clip": "mus_<xx>_start", "volume": 0.2 },
  "music": { "clips": ["mus_<xx>_1", "mus_<xx>_2"], "volume": 0.091, "gap": [20, 60] }
}
```

- **`start`** plays once, at the moment the game plays its own start music, or as the room comes into view if the loading
  picture is still up then. If the room is not in when the picture goes, or 6 s after the start, the game's own plays: music
  that begins in the middle of the first turn belongs to nothing on the screen. **6 to 40 s, best 10 to 15 s:** a shot,
  the end of the match or the game's music for the first round fades it out, and in Liar's Deck and Liar's Chaos that
  round music begins 16 to 19 s after the start.
- **`music`** replaces the bar's music and does what that does: it pauses for each shot, goes on after it, and stops for
  the winner music. It fades in once the start music is over. The clips play in the order given, and a match begins with
  any one of them. In Liar's Texas the game begins its music again with a new hand: there the next clip fades in, so
  how each one begins matters most. **`gap`** is the quiet between two plays in seconds, least and most. Without it one
  clip follows the other at once, and a single clip loops. **45 s to 7 min** each, at most 8 clips.
- **`volume`** is the source's own (0.2 and 0.091 when left out, at most 0.28 and 0.127); the player's music slider comes after
  it. The numbers are for files at -20 LUFS and keep the music well under voice chat: see "How loud a map may be". The 0.7
  gain of the room's ambience does not apply here.
- **What stays the game's.** In Liar's Deck and Liar's Chaos every new round has a short music of its own (5.6 s). It is
  heard over a map's music as it is over the bar's: choose pieces that bear it.
- **How it sounds in the room.** Both play from the game's own sources, and both are heard flat, in full stereo and equally loud
  at every seat. (The Underground's own bar music comes from one point 4.6 m from the table's centre, 5 dB louder at one seat
  than at another. That source is flat only while a map's piece is on it.)
- **The files** lie anywhere under `Assets/Maps/<Id>/`, named as the definition names them, letter for letter and without
  the extension. The build puts them in `lb8p_map_<id>_assets`. Names that begin with `mus_` get the right import settings
  by themselves: Vorbis quality 35, Compressed In Memory, channels kept (`sfx_*` and `*_3d` are made mono). Streaming is
  refused: it reads from the bundle's file, which the mod closes when the map goes.
- **At most 6 MB** for all sound of a map together, the room's own included.
- **What the validator refuses** (`unity-tools/Editor/MapSound.cs`): a field the mod could not read (`MUSIC_DEF`), a clip that
  is not there (`MUSIC_CLIP`; for the room's own sounds, and for a one-shot's place, `SOUND_MISSING`), a length outside the limits (`MUSIC_LENGTH`), anything but mono or stereo Vorbis
  (`MUSIC_FORMAT`), the wrong load type (`MUSIC_LOAD`), too much sound (`SOUND_SIZE`), music that gets in the way of voices
  (`MUSIC_LEVEL`), and, when `gap` begins under 1 s, a
  click or a leap in loudness between the end of a clip and the beginning of the next (`MUSIC_JOIN`). It warns about
  music that stops at full level (`MUSIC_END`), start music over 16 s (`MUSIC_LENGTH`) and music nobody would hear (`MUSIC_LEVEL`).
- **If something is wrong in the game,** the game's own music plays and the log says why, on a line with `music:`. A player can
  turn it off for themselves with Map Music. Record the tracks in `assets-manifest.json` like every other asset.
- **To try it without tracks,** `map music tones` in the test kit plays made tones in place of every map's music, and
  `map music` says what is on the game's two sources. The tones are as loud as a map's music.

## What the build checks for you
- **Our shaders' variants.** A shader's optional variants are compiled into a bundle only when a material in the
  same bundle uses them, so `lb8p_shared` gets a generated carrier material for every keyword set the maps use
  with our shaders. `shader-variants.txt` lists what survived stripping, and the build fails if a carrier's set
  is missing from a colour pass.
- **Static batching.** It builds an uncompressed copy and looks for the `Combined Mesh (root: scene)` mesh. In
  game, check batching by that mesh name on the renderers, never by `isPartOfStaticBatch`.
- **Route B.** HDRP's own shaders go to `lb8p_hdrp_excluded`, which is moved out of the output and never ships;
  the mod points the materials at the game's own HDRP/Lit and Unlit before the scene loads.
