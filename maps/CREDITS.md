# Credits: custom maps

Every third-party asset in the maps is **CC0 1.0** (a public domain dedication). No attribution is required; the creators are credited here anyway. Each licence was checked on the asset's own page on the download date. Files, hashes and modifications: `assets-manifest.json`.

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
| RPG Audio (OGG) | Kenney (www.kenney.nl) | https://kenney.nl/assets/rpg-audio | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_hk_creak_1..3; one-shots, imported mono Vorbis q50 |
| Fireplace Sound loop (WAV, 29 s stereo 32-bit) | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed amb_hk_fire_3d; imported mono Vorbis q50; looped at two braziers (3D) |
| Fire Crackling (WAV, 2.9 s) | antumdeluge (OpenGameArt) | https://opengameart.org/content/fire-crackling | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_hk_crackle; one-shot, mono Vorbis q50 |
| wind whoosh loop (OGG) | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed amb_hk_wind; Vorbis q50; the 2D wind bed |
| Short wind sound (WAV, 4.2 s) | remaxim (OpenGameArt) | https://opengameart.org/content/short-wind-sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_hk_gust; one-shot, mono Vorbis q50 |
| Tree Creaking (OGG; recorded by Department64, cleaned by antumdeluge) | antumdeluge (OpenGameArt), source by Department64 | https://opengameart.org/content/tree-creaking | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_hk_beam; one-shot, mono Vorbis q50 |
| 100 CC0 SFX #2 (OGG) | rubberduck (OpenGameArt) | https://opengameart.org/content/100-cc0-sfx-2 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | only sfx100v2_thunder_01, renamed sfx_hk_thunder_1; one-shot, mono Vorbis q50 |

## The Twin-Sun Cantina (`twin_sun_cantina`)

Original work: the industrial room, panoramic opening, bar and booths, machinery, pipes, round metal card table and upholstered chairs; the eroded 3D desert basin, layered mesas, sunset, canyon outposts, port approach, spaceport towers, twin sun discs and asymmetrical cargo tug; panel and seat textures, lighting, ventilation fan, steam, dust and beacon effects. The map recipe generates these assets. Existing permitted textures and audio are reused as follows.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | ambientCG | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing albedo, normal and packed HDRP mask on worn metal; normal detail on painted panels |
| Fabric 061 | ambientCG | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing normal map beneath original upholstery art |
| Rock 035 | ambientCG | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Existing albedo and normal tinted for the slate floor |
| wind whoosh loop | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Map-owned copy `amb_tc_wind`; mono Vorbis q35, quiet ambience through the opening |

## The Crafting Lodge (`crafting_lodge`)

Our own work, not listed below: every texture of the map, drawn as pixel art in our own palette by the map recipe (the 512 px block atlas: planks, logs and beams, fieldstone, stone-brick paving, soot and cut stone, iron and gold, cloth, books, scrolls, potions, a crystal, plants and vines, our four tool emblems (a cog, a hammer and wrench, a saw and axe, an anvil), chest, crate, barrel, lantern, candle, door, grass, soil, rock, snow, water, falls, bark, pines, roofs, plaster, timber and lit windows, with hazed copies for the far land; the 128 px crafting top with its square grid; the stepped rug; the banner and its device, a gold cog round a cream anvil; the painted pixel sunset sky; the pixel flame, waterfall, sail, spray and light-shaft sprites). The map recipe builds the workshop from blocks: the lodge (plank and log walls on a fieldstone base, the stepped ceiling, cubic beams, the windows, the open bay and its railing, the door), the voxel crafting workbench, the hearth, lanterns, chests, crates, barrels, shelves and their clutter, the extruded tools, chairs, plants and vines, and the workshop fittings, including a stepped clock and bracket lamps at the entrance. The village, bridge, mill and waterfall use the same voxel style. An additional pixel atlas shades the stepped valley, snowcaps, pine groves and autumn orchards at four distances. Also the lighting and the layout. No third-party texture or model is used.

| Asset | Creator | Source | Licence | What we did with it |
|---|---|---|---|---|
| Fireplace Sound loop (WAV, 29 s stereo 32-bit) | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed amb_cl_fire_3d; imported mono Vorbis q50; looped in the hearth (3D) |
| Fire Crackling (WAV, 2.9 s) | antumdeluge (OpenGameArt) | https://opengameart.org/content/fire-crackling | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_cl_crackle; one-shot at the hearth, mono Vorbis q50 |
| wind whoosh loop (OGG) | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed amb_cl_wind; Vorbis q50; a quiet 2D wind bed through the open bay |
| Short wind sound (WAV, 4.2 s) | remaxim (OpenGameArt) | https://opengameart.org/content/short-wind-sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_cl_gust; one-shot at the open bay, mono Vorbis q50 |
| 100 CC0 SFX #2 (OGG) | rubberduck (OpenGameArt) | https://opengameart.org/content/100-cc0-sfx-2 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | only sfx100v2_loop_water_01 (the steadiest of the pack's three water loops, measured on the samples), renamed amb_cl_water_3d; mono Vorbis q50; looped below the open bay (3D) |
| RPG Audio (OGG) | Kenney (www.kenney.nl) | https://kenney.nl/assets/rpg-audio | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | renamed sfx_cl_creak_1..3; one-shots from the roof, mono Vorbis q50 |

## The Drowned Observatory (`drowned_observatory`)

The recipe builds the dome, bar, pressure gauges, wet laboratory, specimen reliefs, sampling cases, ballast pipes, compass table, scallop chairs, reef, ruined sanctuary and marine life. It paints the underwater light, caustics, reef palette, deck, compass face and rug. A synthesized pump hum accompanies the water sounds.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted metal surfaces and normal maps for brass trim, lantern cages, pressure ribs and table fittings. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on the walnut panelling, cabinetry and table pedestal. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the teal chair and bench upholstery. |
| wind whoosh loop | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Slowed the mono Vorbis q35 loop to suggest water moving past the observation dome. |

## Dead Man's Saloon (`dead_mans_saloon`)

The recipe builds a timber saloon, piano, gallery rooms, bar, banjo, tufted benches, carved sideboard, wheel chandeliers, spindle chairs and an octagonal poker table. It also builds the frontier street, wagon, scrub and eroded canyon, paints the dusty ground, playbills, framed landscape, woven floor rugs and shop signs, and animates the doors, hanging sign and tumbleweed.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for ironwork, wagon fittings and brass lamps. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps in several wood finishes on the saloon, furniture and town buildings. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the green felt, curtains and piano stool. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the sandstone, distant formations and scrub. |
| wind whoosh loop | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Used a pitched mono Vorbis q35 loop for the wind across the frontier street. |
| Fireplace Sound loop | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Mixed a quiet, slowed mono Vorbis q35 loop beneath the oil lamps. |

## Neon Vice (`neon_vice`)

The recipe builds the lounge, neon mountain relief, paper lanterns, serving sets, bar, plants, table, chairs, night market, lattice observation tower and elevated rail line. It paints the wet flooring, upholstery, foliage, façades, storm clouds, roof surfaces and displays. The shop signs use original hand-drawn Japanese lettering and illustrations. A train and passing traffic animate the skyline. The equipment hum is synthesized.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on room fittings, chairs and the table, and the unlit albedo on the train and traffic. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the bar joinery. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for the concrete shell. |
| wind whoosh loop | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Used a slowed mono Vorbis q35 loop for air movement above the streets. |

## The Blackwake (`the_blackwake`)

The recipe builds the curved hull, stern windows, navigation instruments, fitted cabinets, rigging, helm, chart desks, deck inlay, window seats, compass chairs and riveted table. It paints the chart, cabin flags, ship portrait, rug, sea, coastal cliffs, fortress masonry, moon and storm clouds. Animated waves, lanterns and a distant vessel frame the island fortress. The cabin resonance, swell, timber creaks and distant thunder are synthesized.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted metal surfaces and normal maps for brass fittings, chest hardware and the riveted table band. |
| Wood 060 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Wood060 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the albedo and normal maps on the deck, hull ribs, table, chairs and distant vessel. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the stern curtains and wine-coloured seat cushions. |
| Rock 035 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Rock035 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for wet rocks and island masonry. |
| wind whoosh loop | sketchman3 (OpenGameArt) | https://opengameart.org/content/wind-whoosh-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Mixed the same mono Vorbis q35 loop at two pitches for the storm and rigging. |
| Fireplace Sound loop | pagdev (OpenGameArt) | https://opengameart.org/content/fireplace-sound-loop | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Used a quiet mono Vorbis q35 loop for the candles in the cabin. |

## The Last Horizon (`the_last_horizon`)

The recipe builds the observation deck, pilot stations, flight seats, safety rails, service cylinders, illuminated deck guides, metallic table, swivel chairs and survey bow. It paints the nebula, planetary weather, cratered moon, rings, charts and hull plating. Native animations turn the cloud bands and move a survey satellite. Both the engine hum and telemetry tones are synthesized.

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| Metal 046 B | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Metal046B | [CC0 1.0](https://docs.ambientcg.com/license/) | Used tinted albedo maps and normal maps for alloy and graphite fittings, the card table and chair frames. |
| Fabric 061 | Lennart Demes (ambientCG) | https://ambientcg.com/view?id=Fabric061 | [CC0 1.0](https://docs.ambientcg.com/license/) | Used the normal map on the padded crew chairs. |
