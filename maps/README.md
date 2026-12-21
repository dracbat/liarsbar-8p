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
| `assets-manifest.json`, `CREDITS.md` | every third-party asset the maps ship: source, licence, files and SHA-256, what was changed |
| `../tools/build-maps.ps1` | runs the build in Unity batchmode |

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
   descriptions (en, tr, ru, zh-Hans; no `<` or `>`), `base: "Game"`, the budgets and the audio.
2. **Source the assets.** CC0 first. Record every asset in `maps/assets-manifest.json` before it is used. Put raw
   downloads in the project's `_downloads/` (never in a repo) and the imported copies in
   `Assets/ThirdParty/<site>/<asset>/`. Import rules apply on the first import under `Assets/Maps/` and
   `Assets/ThirdParty/`: textures 1024 max (2048 with a `_hero` name or `hero` label) with mipmaps and
   compression, `*_Normal` as normal maps, `*_Mask`/`*_ORM` linear; models without cameras or lights and with
   generated lightmap UVs; audio Vorbis q50.
3. **Make the scene.** `-executeMethod LB8P.MapTemplate.NewMap -id <id>` copies the template to
   `Assets/Maps/<Id>/<Id>.unity` with the root `MAP_<id>`. Write `Assets/Maps/<Id>/Editor/<Id>Recipe.cs`, which
   places everything by code (see `unity-tools/Editor/Recipes/ExampleRecipe.cs`). Hand edits go under `Manual`.
   The rules:
   - the root stays at the table pose (Underground: (0.363, 0.309, -8.459), **yaw 0**) and stays **active**;
     local (0,0,0) is the table centre on the floor, the floor top is at y 0;
   - nothing within **r 2.5 m, up to 3.2 m** except the floor, `Table` (top at +0.830, r 1.12 or less) and
     `Tier_MediumUp/TableDressing` (r 0.45-0.75, at most 0.25 m above the top); things hanging over the table
     start at 3.4 m;
   - keep the base cameras' sight lines open (the `_Guides/BaseCameras` markers), or give an anchor in
     `cameras` in the definition;
   - materials are asset files on `HDRP/Lit` or `HDRP/Unlit` with a keyword set the game's own materials use
     (listed in `BaseBars/Underground.json`), or on one of our shaders in `Assets/LB8P/Shaders`; no GPU instancing;
   - only Unity renderers, lights, probes, audio, particles, animators, LOD groups and HDRP's light, probe, fog and
     Volume components; no colliders, cameras, scripts of our own, Terrain or TextMeshPro;
   - at most 3 realtime lights and 1 shadow caster; at most 3 lightmaps of 1024.
4. **Build.** `tools\build-maps.ps1 -Maps <id>` validates, bakes, builds and writes `Build/maps/`:
   `lb8p_map_<id>` (the scene), `lb8p_map_<id>_assets` (materials, light probes, one-shot clips),
   `lb8p_shared`, `fragments/<id>.json` (the definition plus files, hashes, materials and stats) and
   `build-report.txt`. Fix until the report says `RESULT: OK`. The report gives each map's size **in the release
   zip**: the budget is about **20 MB per map**, because the whole release zip stays at or under 200 MiB.
   `-ValidateOnly` checks without building; `-SelfTest` proves the validator still rejects seeded faults.
5. **Look at it before the game does.** `LB8P.PreviewRender.Render "<id>" "<dir>"` (an open editor) or
   `-executeMethod LB8P.PreviewRender.Batch -maps <id> [-out <dir>]` (batchmode with a GPU) renders the 8 seat views,
   the WaitingCamera (aimed at the table, and as logged), the overview and the far spectator cameras, plus a contact
   sheet and `views.txt`. `PreviewRender.Thumb` renders any pose into a JPG kept under 150 KB: the picker's picture
   goes in `thumbs/<id>.jpg`.
6. **Test in game** with the test kit (map list, pick, the performance run and the acceptance tests), and retake the
   thumbnail from an in-game shot if the in-game look differs.

## What the build checks for you
- **Our shaders' variants.** A shader's optional variants are compiled into a bundle only when a material in the
  same bundle uses them, so `lb8p_shared` gets a generated carrier material for every keyword set the maps use
  with our shaders. `shader-variants.txt` lists what survived stripping, and the build fails if a carrier's set
  is missing from a colour pass.
- **Static batching.** It builds an uncompressed copy and looks for the `Combined Mesh (root: scene)` mesh. In
  game, check batching by that mesh name on the renderers, never by `isPartOfStaticBatch`.
- **Route B.** HDRP's own shaders go to `lb8p_hdrp_excluded`, which is moved out of the output and never ships;
  the mod points the materials at the game's own HDRP/Lit and Unlit before the scene loads.
