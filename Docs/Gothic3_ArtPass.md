# Gothic 3 art pass — Perimeter

## Direction studied from Gothic 3 references

References: Gothic 3 (2006, Piranha Bytes) screenshots from the GameWatcher archive.

Visual rules extracted:

- **Palette:** desaturated moss green, olive and brown; cold slate shadows; warm amber only from fire/torches.
- **Architecture:** hand-built timber, steep shingle/thatch roofs, stone footings, overhanging eaves, irregular planks, iron straps, palisades and gatehouses.
- **Lighting:** low sun, long shadows, cool ambient sky, strong distance haze, warm point lights for contrast.
- **Materials:** rough weathered wood, gray-green stone, rusted iron, leather/rope, moss.
- **Silhouette first:** tall watchtowers, sharpened palisade logs, banners and shields, clustered props.

## Blender kit

Source file: `ArtSource/Gothic3/Gothic3_Kit.blend`
FBX exports: `ArtSource/Gothic3/Exports/`

| Asset | Tris | Materials | Notes |
|---|---:|---:|---|
| `G3_PalisadeSegment` | 1,780 | 1 | 2.5 × 2.69 m modular wall; consolidated from 4 materials to 1 for draw calls |
| `G3_Watchtower` | 4,070 | 6 | 8.5 m tower, 4.9 m deck, ladder, shingle roof, banner, stone base |
| `G3_Gate` | 1,848 | 6 | 5.2 m gatehouse, open doors, shingle roof, iron straps |
| `G3_Lodge` | 4,976 verts / 1,320 faces | 6 | 8.25 × 7.39 m Gothic gable lodge, stone footing, porch, glowing windows; replaces the WardenCabin visual |
| `G3_Barrel` | 600 | 3 | staves + iron hoops |
| `G3_Crate` | 132 | 3 | planks + iron trim |
| `G3_Torch` | 80 | 3 | wood pole, iron basket, emissive flame |

Textures are Poly Haven CC0 PBR sets (wood, stone, roof shingles, rust, leather, bark, forest ground).

## Unity integration

- `Assets/Prefabs/PalisadeWall.prefab` — new palisade mesh/material; all existing and future player-built wall segments use it.
- `Assets/Prefabs/Watchtower.prefab` — new completed visual, existing `Watchtower` build/quest logic preserved.
- `Assets/Prefabs/WardenCabin.prefab` — new Gothic lodge visual; gameplay interactions, interior light and journal anchors preserved.
- `Gothic3_Outpost` scene root — gatehouse, barrels, crates, torches, path, rocks, cabin lantern and framing pines.
- Watchtower moved from a buried shelf to the visible eastern edge of the compound.
- `Assets/Art/Gothic3/` — imported models, PBR materials, 512 px ASTC/DXT platform overrides.
- `MultiMeshForestFarBatch.cs` — global far-LOD batching for all forest chunks; near-LOD culling stays per chunk.
- `TaigaLighting.cs` — lower sun arc (max 58°), warmer side light, cooler ambient, longer haze.
- `M_SkyboxGradient.mat` — muted overcast sky.
- `Gothic3_PostProfile.asset` — ACES tonemapping, desaturated color grade, bloom, vignette, film grain.

## GPU optimization measured (Editor, Mobile quality, 1280×720 Game view)

| Metric | Original scene | After adding kit | Optimized + batching | Final + lodge |
|---|---:|---:|---:|---:|
| Draw calls | 414 | 664 | 409 | **434** |
| SetPass calls | 118 | 106 | 108 | 107 |
| Triangles | 269k | 373k | 372k | 376k |
| Texture memory | 203 MB | 236.6 MB | 183 MB | **192 MB** |
| GPU frame (median) | ~9.6 ms | ~10.5 ms | ~10.1 ms | **~8.4 ms** |
| CPU main thread (median) | ~5.6 ms | ~5.8 ms | ~5.5 ms | **~5.0 ms** |

Changes that produced the win:

- Palisade compressed from 4 submeshes to 1 → ~114 fewer draw calls.
- Far-LOD trees from all forest chunks batched into a few global instanced draws; near-LOD stays per chunk.
- New textures forced to 512 px ASTC 8×8 (Android) / DXT1-5 (WebGL); PC stays at 1k.
- Mobile URP render scale 0.80, shadow distance 35 m, one cascade.
- GPU instancing on shared environment materials; static batching/occlusion flags on non-moving props.
- Torches/point lights have no shadows; one cabin torch and the tower lantern were removed.
- New models are low-poly, material-light and reuse shared PBR sets.

## Current limitations / next targets

- The hand-placed pines and background forest use the original CedarValley cards. A custom Gothic pine was modeled in Blender (bark + alpha needle cards), but its silhouette did not beat the Cedar pines, so it was not kept. A proper tree pipeline is still the next big visual gain.
- Wildlife and NPC meshes are unchanged; replacing rigged animals is a separate animation-heavy task.
- The gate is intentionally a compact gatehouse; it can be refined with flanking towers and a more pronounced gable.
- Forest near-LOD draw calls remain; the far-LOD batching is done. Merging near chunks or using GPU Resident Drawer (desktop Forward+) is the next GPU task.
- Texture memory is still high; existing project textures need a separate Android ASTC audit.
- No Android device was attached (`adb devices` empty), so the numbers above are Editor Mobile-quality, not on-device thermal/GPU results.

## Screenshots

- `Screenshots/current_game.png` — before.
- `Screenshots/gothic_cabin_before.png` — old CedarValley cabin.
- `Screenshots/gothic_cabin_final.png` — new Blender Gothic lodge.
- `Screenshots/gothic_final_tower.png` — watchtower, lodge, palisade and torches.
- `Screenshots/gothic_final_gate.png` — gatehouse/outpost wide.
