# Animated cast assets

## Characters and animals

Source packs (all CC0 / public domain, downloaded from Poly Pizza mirrors of
Quaternius packs):

- Animated Men Pack — https://poly.pizza/bundle/Animated-Men-Pack-DAC9SDgMQT
  - `Survivor_Animated.fbx` (Man in Long Sleeves)
  - `Sleeper_Animated.fbx` (Man)
- Animated Animal Pack — https://poly.pizza/bundle/Animated-Animal-Pack-ILAPXeUYiS
  - `Skinner_Animated.fbx` (Wolf)
  - `GeoTitan_Animated.fbx` (Bull)

Original author: Quaternius — https://quaternius.com

The source files were imported from glTF and re-exported as FBX with only the
clips used by the game. The original Perimeter creature meshes were static
(modular MeshFilters, no skeleton), so the rigged CC0 models replace them. The
spore silhouette is preserved with small procedural fungus clusters parented to
the head/torso bones (see `proc_spore_cluster.asset`).

Clip budget per character (kept deliberately small):

- Survivor: Idle, Walk, Run, Punch, Death, Sitting, Wave
- Sleeper: Idle, Walk, Run, Punch, Death
- Skinner / GeoTitan: Idle, Walk, Gallop, Attack, Death

Animation controllers: `Assets/Art/Animations/Controllers`.
Rig type: Generic (no humanoid retargeting), root motion disabled.

## First-person hands

`Hands/Hand_L.fbx` and `Hands/Hand_R.fbx` are derived from:

- “Low Poly Hands” by **Anastasiia Ku**
- Source: https://poly.pizza/m/cGaYRuiPCMe
- License: **CC-BY 3.0** — https://creativecommons.org/licenses/by/3.0/
- Changes: fingers curled into a grip, wrists re-centered, scaled, split into
  left/right meshes and exported as FBX for the first-person viewmodel.

Attribution is required when shipping the game. Keep this notice with the
project or add it to the game credits.

## First-person animation authoring

Open **Perimeter → First Person Animation Studio** (the old **Hand Pose Editor**
menu entry still works). The window renders a temporary Player prefab in Edit
Mode, so grip poses and procedural motion can be judged without entering Play
Mode. It includes:

- per-slot hand position / rotation / roll editing;
- palm direction presets that roll the hand around the handle axis;
- idle / walk / sprint / swim / recoil previews;
- axe-swing, shot, bow and crossbow pose previews;
- automatic validation of two-handed grips;
- saving poses, hand model calibration and elbow hints into `Player.prefab`.

Per-hand roll values live in `WeaponHandPose`. Grip points are authored on the
actual weapon anchors (axe handle line, rifle/stock surfaces, bow riser/string,
crossbow pistol grip/fore-end, rod handle), not by eye relative to the HandSlot.
The first-person rig mirrors the curled right-hand mesh for the left hand: the
shipped `Hand_L` mesh has much longer open fingers and reads as a splayed hand.

