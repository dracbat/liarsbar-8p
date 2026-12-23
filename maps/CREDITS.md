# Credits: custom maps

Every third-party asset in the maps is **CC0 1.0** (a public domain dedication). No attribution is required; the creators are credited here anyway. Each licence was checked on the asset's own page on the download date. Files, hashes and modifications: `assets-manifest.json`.

Music and sounds: "cut" means that a passage was taken out, faded or looped, filtered where needed, and brought to one common loudness. All are Vorbis q35 in the maps, the crickets of the Crafting Lodge q60.

## The Hollow Keep (`hollow_keep`)

Our own work, not listed below: the hall's architecture (clustered pillars, pointed arcades, groin vaults and ribs, lancet windows and tracery, the ruined end wall, stairs, alcoves, balustrade), the octagonal table, the chairs, chandeliers, braziers, candles and candelabra, the banner print and its two devices, the cathedral and rose tracery, cliffside wards, weathered stone atlas, round towers, slate roofs, lancets, mountain ranges, pines, river, waterfall, viaduct and mist cards, the glow and mist textures, the lighting and the layout. All of it is built by the map recipe in the Unity project.

| Asset | Creator | Source | Licence | What we did with it |
|---|---|---|---|---|
| Castle Wall Variation (texture, 1K) | Rob Tuytel (Poly Haven) | https://polyhaven.com/a/castle_wall_varriation | [CC0 1.0](https://polyhaven.com/license) | albedo at 1K (BC7) and normal at 512 (BC5); arm repacked into an HDRP mask map (R metal, G AO, A smoothness) at 512; tinted cooler in the material; mapped with our own box and arc-length UVs on the hall architecture (walls, pillars, arcades, vaults, ribs, stairs, tracery) |
| Monastery Stone Floor (texture, 2K hero) | Amal Kumar (Poly Haven) | https://polyhaven.com/a/monastery_stone_floor | [CC0 1.0](https://polyhaven.com/license) | albedo and normal imported at 1K (the 2K download is not shipped); arm repacked into a 512 HDRP mask; tinted cooler; smoothness range raised for a damp sheen |
| Broken Wall (texture, 1K) | Rob Tuytel (Poly Haven) | https://polyhaven.com/a/broken_wall | [CC0 1.0](https://polyhaven.com/license) | all at 512; arm repacked into a mask; on rubble piles, the terrace edge and the stones along the great opening |
| Rogland Moonlit Night (HDRI, 2K .hdr) | Greg Zaal (Poly Haven) | https://polyhaven.com/a/rogland_moonlit_night | [CC0 1.0](https://polyhaven.com/license) | our copy rogland_moonlit_night_hk.hdr: everything below 20 deg elevation (the photographed land) replaced by a misty glow that continues the sky colour and darkens below the horizon; imported as a 512 cubemap (BC6H); rotated 138.9 deg in the HDRI Sky so its moon (30 deg up) stands over the ruined end. Not used for the bake (a gradient night sky is). |
| Wooden Crate 01 (model, 1K, gltf + fbx) | James Ray Cock (Poly Haven) | https://polyhaven.com/a/wooden_crate_01 | [CC0 1.0](https://polyhaven.com/license) | model used as is (5.5k triangles), scaled to 1 m; textures at 512, arm repacked into a mask; five crates in the aisles (Tier_MediumUp) |
| Wood 060 (texture, 2K-JPG; Color, NormalGL, Roughness, AO kept) | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | albedo at 1K, normal at 512; AO and roughness packed into a 512 HDRP mask; tinted dark; on our own octagonal table and gothic chairs |
| Metal 046 B (texture, 1K-JPG) | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | all at 512; metalness and roughness packed into a mask; on the table bands, chandeliers, braziers, candelabra and banner rods (our own meshes) |
| Fabric 061 (texture, 1K-JPG) | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | the colour map is only the weave under our own banner print (deep red and black, original gold devices: a four-pointed star in a ring and a keep tower; torn hem, frayed sides and holes in alpha), 512; normal at 512; AO and roughness packed into a 256 mask |
| Rock 035 (texture, 1K-JPG) | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | albedo and normal at 512 on our own crag meshes (box-projected UVs) |
| Particle Pack (PNG) | Kenney (www.kenney.nl) | https://kenney.nl/assets/particle-pack | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | four flames downsized into one 512 2x2 flipbook (edges faded) for additive flame cards and flame particles |
| Fantasy: Lament for a Warrior's Soul (REUPLOAD version) | RandomMind (OpenGameArt) | https://opengameart.org/content/fantasy-lament-for-a-warriors-soul | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_hollow_keep_start` |
| Dark Forest Theme | cynicmusic (OpenGameArt) | https://opengameart.org/content/dark-forest-theme | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_hollow_keep_match_1` |
| Lichfield Cathedral, Interior, Recording 02 | JW_Audio (Freesound) | https://freesound.org/people/JW_Audio/sounds/841923/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_hollow_keep_hall` |
| Fireplace Sound loop (WAV, 29 s stereo 32-bit) | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_hollow_keep_fire` |
| St Peters Church, Kinver - Distant Tolling Bell | TicAshfield (Freesound) | https://freesound.org/people/TicAshfield/sounds/824588/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_hollow_keep_bell_1` to `_3` |
| Hooded crow | straget (Freesound) | https://freesound.org/people/straget/sounds/404687/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_hollow_keep_crow_1` to `_3` |
| Perfect Spooky Owls | DreamSavvyr (Freesound) | https://freesound.org/people/DreamSavvyr/sounds/787733/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_hollow_keep_owl_1` to `_4` |

## The Twin-Sun Cantina (`twin_sun_cantina`)

Original work: the industrial room, panoramic opening, bar and booths, machinery, pipes, round metal card table and upholstered chairs; the eroded 3D desert basin, layered mesas, sunset, canyon outposts, port approach, spaceport towers, twin sun discs and asymmetrical cargo tug; panel and seat textures, lighting, ventilation fan, steam, dust and beacon effects. The map recipe generates these assets. Existing permitted textures and recorded sounds are used as follows.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | ambientCG | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing albedo, normal and packed HDRP mask on worn metal; normal detail on painted panels |
| Fabric 061 | ambientCG | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing normal map beneath original upholstery art |
| Rock 035 | ambientCG | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing albedo and normal tinted for the slate floor |
| duduk, kanun. loop | muri_kuri (Freesound) | https://freesound.org/people/muri_kuri/sounds/690455/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_twin_sun_cantina_start` |
| Moroccan Guimbri Lute | iluppai (Freesound) | https://freesound.org/people/iluppai/sounds/178443/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_twin_sun_cantina_match_1` to `_2` |
| Scifi_Generator_Lp | Euphrosyyn (Freesound) | https://freesound.org/people/Euphrosyyn/sounds/452768/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_twin_sun_cantina_generator` |
| Medium Crowd Murmering | jentlemen (Freesound) | https://freesound.org/people/jentlemen/sounds/432331/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_twin_sun_cantina_murmur` |
| Desert sand - Dune atmosphere | Vrymaa (Freesound) | https://freesound.org/people/Vrymaa/sounds/825860/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_twin_sun_cantina_wind` |
| Fighter Cockpit Flight Loop | Qvantor (Freesound) | https://freesound.org/people/Qvantor/sounds/883850/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_twin_sun_cantina_fighter` |
| SpaceShip Land | thepodcastdoctor (Freesound) | https://freesound.org/people/thepodcastdoctor/sounds/534692/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sound: cut to `sfx_twin_sun_cantina_landing` |

## The Crafting Lodge (`crafting_lodge`)

Our own work, not listed below: every texture of the map, drawn as pixel art in our own palette by the map recipe (the 512 px block atlas: planks, logs and beams, fieldstone, stone-brick paving, soot and cut stone, iron and gold, cloth, books, scrolls, potions, a crystal, plants and vines, our four tool emblems (a cog, a hammer and wrench, a saw and axe, an anvil), chest, crate, barrel, lantern, candle, door, grass, soil, rock, snow, water, falls, bark, pines, roofs, plaster, timber and lit windows, with hazed copies for the far land; the 128 px crafting top with its square grid; the stepped rug; the banner and its device, a gold cog round a cream anvil; the painted pixel sunset sky; the pixel flame, waterfall, sail, spray and light-shaft sprites). The map recipe builds the workshop from blocks: the lodge (plank and log walls on a fieldstone base, the stepped ceiling, cubic beams, the windows, the open bay and its railing, the door), the voxel crafting workbench, the hearth, lanterns, chests, crates, barrels, shelves and their clutter, the extruded tools, chairs, plants and vines, and the workshop fittings, including a stepped clock and bracket lamps at the entrance. The village, bridge, mill and waterfall use the same voxel style. An additional pixel atlas shades the stepped valley, snowcaps, pine groves and autumn orchards at four distances. Also the lighting and the layout. No third-party texture or model is used.

| Asset | Creator | Source | Licence | What we did with it |
|---|---|---|---|---|
| Fireplace Sound loop (WAV, 29 s stereo 32-bit) | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_cl_fire_3d` |
| Calm Ambient Piano Loop | Jadis0x (Freesound) | https://freesound.org/people/Jadis0x/sounds/832628/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_cl_start` |
| Another August | cynicmusic (The Cynic Project) (OpenGameArt) | https://opengameart.org/content/another-august | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_cl_match_1` |
| FarmLandEvening | Dr. Macak (Freesound) | https://freesound.org/people/Dr.%20Macak/sounds/434776/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_cl_crickets_3d` |
| 100 CC0 SFX #2 (OGG) | rubberduck (OpenGameArt) | https://opengameart.org/content/100-cc0-sfx-2 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | only sfx100v2_loop_water_01; steady sound of the room: cut to `amb_cl_water_3d` |
| Blackbird Forest Evening April Vienna | stujun (Freesound) | https://freesound.org/people/stujun/sounds/517816/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_cl_blackbird_1` to `_5` |
| Wind Chimes 02 | Adelantemos (Freesound) | https://freesound.org/people/Adelantemos/sounds/222893/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_cl_chimes_1` to `_2` |
| Wooden Wind Chimes outside | GoatsheadCastle (Freesound) | https://freesound.org/people/GoatsheadCastle/sounds/739142/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_cl_woodchimes_1` to `_2` |
| RPG Audio (OGG) | Kenney (www.kenney.nl) | https://kenney.nl/assets/rpg-audio | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | only creak1 to creak3; single sounds: cut to `sfx_cl_creak_1` to `_3` |

## The Drowned Observatory (`drowned_observatory`)

The recipe builds the dome, bar, pressure gauges, wet laboratory, specimen reliefs, sampling cases, ballast pipes, compass table, scallop chairs, reef, ruined sanctuary and marine life. It paints the underwater light, caustics, reef palette, deck, compass face and rug.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted metal surfaces and normal maps for brass trim, lantern cages, pressure ribs and table fittings. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on the walnut panelling, cabinetry and table pedestal. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the teal chair and bench upholstery. |
| Aquarium (from The Carnival of the Animals) | Camille Saint-Saëns; recording by Kevin MacLeod (FreePD) | https://web.archive.org/web/20231213063125/https://freepd.com/misc.php | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_drowned_observatory_start` |
| Nautilus | poinl (OpenGameArt) | https://opengameart.org/content/nautilus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_drowned_observatory_match_1` |
| Underwater Ambience (Fission9) | Fission9 (Freesound) | https://freesound.org/people/Fission9/sounds/504641/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_drowned_observatory_water` |
| Diving with whales | KEVOY (Freesound) | https://freesound.org/people/KEVOY/sounds/82325/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_drowned_observatory_whale_1` to `_4` |
| Liner gangplank groaning | phonoflora (Freesound) | https://freesound.org/people/phonoflora/sounds/500008/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_drowned_observatory_groan_1` to `_3` |
| Bubbles In Water | calebrankin (Freesound) | https://freesound.org/people/calebrankin/sounds/529383/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_drowned_observatory_bubbles_1` to `_3` |
| Water Dripping in Cave | Sclolex (Freesound) | https://freesound.org/people/Sclolex/sounds/177958/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_drowned_observatory_drip_1` to `_4` |

## Dead Man's Saloon (`dead_mans_saloon`)

The recipe builds a timber saloon, piano, gallery rooms, bar, banjo, tufted benches, carved sideboard, wheel chandeliers, spindle chairs and an octagonal poker table. It also builds the frontier street, wagon, scrub and eroded canyon, paints the dusty ground, playbills, framed landscape, woven floor rugs and shop signs, and animates the doors, hanging sign and tumbleweed.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for ironwork, wagon fittings and brass lamps. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps in several wood finishes on the saloon, furniture and town buildings. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the green felt, curtains and piano stool. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the sandstone, distant formations and scrub. |
| Sun Up Gunned Down | Bryan Teoh (FreePD) | https://web.archive.org/web/20231213063125/https://freepd.com/misc.php | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_dead_mans_saloon_start` |
| Un désert | Komiku / Loyalty Freak Music (OpenGameArt) | https://opengameart.org/content/un-d%C3%A9sert | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_dead_mans_saloon_match_1` |
| Night ambiance, cricket, calm (loop, stereo) | Nox_Sound (Freesound) | https://freesound.org/people/Nox_Sound/sounds/637083/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_dead_mans_saloon_crickets` |
| A coyote is howling at night in the Gran Sabana | felix.blume (Freesound) | https://freesound.org/people/felix.blume/sounds/376832/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_dead_mans_saloon_coyote_1` to `_3` |
| Wood Creaking | laft2k (Freesound) | https://freesound.org/people/laft2k/sounds/397620/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_dead_mans_saloon_creak_1` to `_5` |
| Horse snort (walking) | bruno.auzet (Freesound) | https://freesound.org/people/bruno.auzet/sounds/538697/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_dead_mans_saloon_horse_1` to `_3` |
| Old-Timey Saloon Sign | SoundsCoolio (Freesound) | https://freesound.org/people/SoundsCoolio/sounds/820118/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_dead_mans_saloon_sign_1` to `_4` |

## Neon Vice (`neon_vice`)

The recipe builds the lounge, neon mountain relief, paper lanterns, serving sets, bar, plants, table, chairs, night market, lattice observation tower and elevated rail line. It paints the wet flooring, upholstery, foliage, façades, storm clouds, roof surfaces and displays. The shop signs use original hand-drawn Japanese lettering and illustrations. A train and passing traffic animate the skyline.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on room fittings, chairs and the table, and the unlit albedo on the train and traffic. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the bar joinery. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the concrete shell. |
| Space City | MintoDog (OpenGameArt) | https://opengameart.org/content/space-city | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_neon_vice_start` |
| Electric City, part 1 (loop) | Tsorthan Grove (OpenGameArt) | https://opengameart.org/content/electric-city | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_neon_vice_match_1` |
| Rain on skylight window, interior | TRP (Freesound) | https://freesound.org/people/TRP/sounds/616530/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_neon_vice_rain` |
| City hum, night, river ambience | softwalls (Freesound) | https://freesound.org/people/softwalls/sounds/385104/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_neon_vice_city_3d` |
| Neon sign buzz hum frizzy | kyles (Freesound) | https://freesound.org/people/kyles/sounds/637729/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_neon_vice_sign_3d` |
| Dry storm thunders | fran_marenco (Freesound) | https://freesound.org/people/fran_marenco/sounds/796529/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_neon_vice_thunder_1` to `_4` |

## The Blackwake (`the_blackwake`)

The recipe builds the curved hull, stern windows, navigation instruments, fitted cabinets, rigging, helm, chart desks, deck inlay, window seats, compass chairs and riveted table. It paints the chart, cabin flags, ship portrait, rug, sea, coastal cliffs, fortress masonry, moon and storm clouds. Animated waves, lanterns and a distant vessel frame the island fortress.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted metal surfaces and normal maps for brass fittings, chest hardware and the riveted table band. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on the deck, hull ribs, table, chairs and distant vessel. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the stern curtains and wine-coloured seat cushions. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for wet rocks and island masonry. |
| Pirate's Orchestra | Dizzy Crow (OpenGameArt) | https://opengameart.org/content/pirates-orchestra-208 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_the_blackwake_start` |
| Dark Eyes of the Ocean | Tsorthan Grove (OpenGameArt) | https://opengameart.org/content/eyes-of-the-ocean | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_the_blackwake_match_1` |
| Ammersee Sailboat Cabin, gentle lake waves from inside | myLoop (Freesound) | https://freesound.org/people/myLoop/sounds/851577/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_the_blackwake_sea` |
| ship_creak | Walter_Odington (Freesound) | https://freesound.org/people/Walter_Odington/sounds/31574/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_the_blackwake_creak_1` to `_4` |
| Hemp rope creaks | 6polnic (Freesound) | https://freesound.org/people/6polnic/sounds/231438/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_the_blackwake_rope_1` to `_4` |
| 6 Bell Ring | gsparrysound (Freesound) | https://freesound.org/people/gsparrysound/sounds/582523/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sound: cut to `sfx_the_blackwake_bell_1` |
| Harbour, seagulls | Further_Roman (Freesound) | https://freesound.org/people/Further_Roman/sounds/208074/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_the_blackwake_gulls_1` to `_2` |

## The Last Horizon (`the_last_horizon`)

The recipe builds the observation deck, pilot stations, flight seats, safety rails, service cylinders, illuminated deck guides, metallic table, swivel chairs and survey bow. It paints the nebula, planetary weather, cratered moon, rings, charts and hull plating. Native animations turn the cloud bands and move a survey satellite.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for alloy and graphite fittings, the card table and chair frames. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the padded crew chairs. |
| Infinite Wonder | Kevin MacLeod (FreePD) | https://web.archive.org/web/20230604072458/https://freepd.com/misc.php | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | start music: cut to `mus_the_last_horizon_start` |
| An Exercise in Ambience | SoundslikeSwimmer (Freesound) | https://freesound.org/people/SoundslikeSwimmer/sounds/871662/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | match music: cut to `mus_the_last_horizon_match_1` |
| 17. flying spaceship interior (roomtone) | secondbody (Freesound) | https://freesound.org/people/secondbody/sounds/614461/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_the_last_horizon_air` |
| Spaceship Bridge Ambience | Qvantor (Freesound) | https://freesound.org/people/Qvantor/sounds/883847/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | steady sound of the room: cut to `amb_the_last_horizon_bridge_3d` |
| sfx-radio-static | Starscade (Freesound) | https://freesound.org/people/Starscade/sounds/397311/ | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | single sounds: cut to `sfx_the_last_horizon_radio_1` to `_3` |
