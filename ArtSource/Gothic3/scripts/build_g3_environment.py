#!/usr/bin/env python3
"""Build the complete Gothic 3-inspired environment kit and diorama.

Run inside Blender through the MCP:
    import runpy
    runpy.run_path(r"...\\build_g3_environment.py", run_name="__main__")
"""
from __future__ import annotations

import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))
for _mod in list(sys.modules):
    if _mod.startswith("g3_env_"):
        del sys.modules[_mod]

import g3_env_common as C
import g3_env_flora_rocks as F
import g3_env_props as P
import g3_env_buildings as B
import g3_env_caves as K
import g3_env_weapons as W

ROOT_NAME = "GOTHIC3_ENVIRONMENT"
NEW_BLEND = Path(bpy.data.filepath).resolve().parent / "Gothic3_Environment_Kit.blend"


# ---------------------------------------------------------------------------
# asset registry
# ---------------------------------------------------------------------------

def registry(M):
    return [
        # trees
        ("trees", "G3_Tree_Oak_Large_01", lambda: F.build_oak_large(M)),
        ("trees", "G3_Tree_Oak_Young_01", lambda: F.build_oak_young(M)),
        ("trees", "G3_Tree_Beech_01", lambda: F.build_beech(M)),
        ("trees", "G3_Tree_Birch_01", lambda: F.build_birch(M)),
        ("trees", "G3_Tree_Willow_01", lambda: F.build_willow(M)),
        ("trees", "G3_Tree_Pine_Tall_01", lambda: F.build_pine_tall(M)),
        ("trees", "G3_Tree_Pine_Young_01", lambda: F.build_pine_young(M)),
        ("trees", "G3_Tree_Dead_01", lambda: F.build_dead_tree_tall(M)),
        ("trees", "G3_Tree_Dead_Broken_01", lambda: F.build_dead_snag(M)),
        # bushes
        ("bushes", "G3_Bush_Forest_01", lambda: F.build_bush_forest(M)),
        ("bushes", "G3_Bush_Forest_02", lambda: F.build_bush_forest_small(M)),
        ("bushes", "G3_Bush_Berry_01", lambda: F.build_bush_berry(M)),
        ("bushes", "G3_Bush_Flower_01", lambda: F.build_bush_flower(M)),
        ("bushes", "G3_Bush_Dry_01", lambda: F.build_bush_dry(M)),
        # ground cover
        ("bushes", "G3_Plant_Fern_01", lambda: F.build_fern(M)),
        ("bushes", "G3_Plant_Grass_01", lambda: F.build_grass(M, dry=False)),
        ("bushes", "G3_Plant_Grass_Dry_01", lambda: F.build_grass(M, dry=True)),
        ("bushes", "G3_Plant_Reed_01", lambda: F.build_reeds(M)),
        ("bushes", "G3_Plant_Wheat_01", lambda: F.build_wheat(M)),
        # rocks
        ("rocks", "G3_Rock_Small_01", lambda: F.build_rock_small_a(M)),
        ("rocks", "G3_Rock_Small_02", lambda: F.build_rock_small_b(M)),
        ("rocks", "G3_Boulder_Medium_01", lambda: F.build_boulder_medium(M)),
        ("rocks", "G3_Boulder_Large_01", lambda: F.build_boulder_large(M)),
        ("rocks", "G3_Rock_Flat_01", lambda: F.build_flat_rock(M)),
        ("rocks", "G3_Rock_Pile_01", lambda: F.build_rock_pile(M)),
        # cliffs
        ("cliffs", "G3_Cliff_Spire_01", lambda: F.build_cliff_spire(M)),
        ("cliffs", "G3_Cliff_Wall_01", lambda: F.build_cliff_wall(M)),
        ("cliffs", "G3_Cliff_Arch_01", lambda: F.build_cliff_arch(M)),
        # props
        ("props", "G3_Prop_Stump_01", lambda: P.build_stump(M)),
        ("props", "G3_Prop_Stump_Oak_Large_01", lambda: P.build_stump_oak_large(M)),
        ("props", "G3_Prop_Stump_Oak_Young_01", lambda: P.build_stump_oak_young(M)),
        ("props", "G3_Prop_Stump_Pine_Tall_01", lambda: P.build_stump_pine_tall(M)),
        ("props", "G3_Prop_Stump_Pine_Young_01", lambda: P.build_stump_pine_young(M)),
        ("props", "G3_Prop_Stump_Birch_01", lambda: P.build_stump_birch(M)),
        ("props", "G3_Prop_Stump_Beech_01", lambda: P.build_stump_beech(M)),
        ("props", "G3_Prop_Stump_Willow_01", lambda: P.build_stump_willow(M)),
        ("props", "G3_Prop_Stump_Dead_01", lambda: P.build_stump_dead(M)),
        ("props", "G3_Prop_Stump_Dead_Broken_01", lambda: P.build_stump_dead_broken(M)),
        ("props", "G3_Prop_Log_01", lambda: P.build_log(M)),
        ("props", "G3_Prop_Mushrooms_01", lambda: P.build_mushroom_bolete(M)),
        ("props", "G3_Prop_Mushrooms_02", lambda: P.build_mushroom_amanita(M)),
        ("props", "G3_Prop_Mushrooms_03", lambda: P.build_mushroom_honey(M)),
        ("props", "G3_Prop_Mushrooms_04", lambda: P.build_mushroom_parasol(M)),
        ("props", "G3_Prop_Mushrooms_05", lambda: P.build_mushroom_inkcap(M)),
        ("props", "G3_Prop_Campfire_01", lambda: P.build_campfire(M)),
        ("props", "G3_Prop_Signpost_01", lambda: P.build_signpost(M)),
        ("props", "G3_Prop_Bench_01", lambda: P.build_bench(M)),
        ("props", "G3_Prop_Fence_01", lambda: P.build_fence(M)),
        ("props", "G3_Prop_StandingStone_01", lambda: P.build_standing_stone(M)),
        ("props", "G3_Prop_RuinPillar_01", lambda: P.build_ruin_pillar(M)),
        ("props", "G3_Prop_Gravestone_01", lambda: P.build_gravestone(M)),
        ("props", "G3_Prop_OreVein_01", lambda: P.build_ore_vein(M)),
        ("props", "G3_Prop_Flowers_01", lambda: P.build_flowers(M)),
        ("props", "G3_Prop_Tent_01", lambda: P.build_tent(M)),
        ("props", "G3_Prop_Cart_01", lambda: P.build_cart(M)),
        ("props", "G3_Prop_Well_01", lambda: P.build_well(M)),
        ("props", "G3_Prop_Stove_01", lambda: P.build_stove(M)),
        ("props", "G3_Prop_Chest_01", lambda: P.build_chest(M)),
        ("props", "G3_Prop_Bridge_01", lambda: P.build_bridge(M)),
        ("props", "G3_Prop_Crate_01", lambda: P.build_crate(M)),
        ("props", "G3_Prop_Barrel_01", lambda: P.build_barrel(M)),
        ("props", "G3_Prop_Haystack_01", lambda: P.build_haystack(M)),
        ("props", "G3_Prop_StoneWall_01", lambda: P.build_stone_wall(M)),
        # construction kit
        ("buildings", "G3_Build_Palisade_Straight_01", lambda: B.build_palisade_straight(M)),
        ("buildings", "G3_Build_Palisade_Corner_01", lambda: B.build_palisade_corner(M)),
        ("buildings", "G3_Build_Palisade_Gate_01", lambda: B.build_palisade_gate(M)),
        ("buildings", "G3_Build_Watchtower_01", lambda: B.build_watchtower(M)),
        ("buildings", "G3_Build_Walkway_01", lambda: B.build_walkway(M)),
        ("buildings", "G3_Build_Stairs_01", lambda: B.build_stairs(M)),
        ("buildings", "G3_Build_Lodge_01", lambda: B.build_lodge(M)),
        ("buildings", "G3_Build_Hut_01", lambda: B.build_hut(M)),
        ("buildings", "G3_Build_Shed_01", lambda: B.build_shed(M)),
        ("buildings", "G3_Build_RuinTower_01", lambda: B.build_ruin_tower(M)),
        ("buildings", "G3_Build_RuinWall_01", lambda: B.build_ruin_wall(M)),
        ("buildings", "G3_Build_Interior_Room_01", lambda: B.build_interior_room(M)),
        ("buildings", "G3_Build_Interior_Wall_01", lambda: B.build_interior_wall(M)),
        ("buildings", "G3_Build_Fireplace_01", lambda: B.build_fireplace(M)),
        ("buildings", "G3_Build_Table_01", lambda: B.build_table(M)),
        ("buildings", "G3_Build_Bed_01", lambda: B.build_bed(M)),
        ("buildings", "G3_Build_Door_01", lambda: B.build_door(M)),
        ("buildings", "G3_Build_Ladder_01", lambda: B.build_ladder(M)),
        # caves and cliffs
        ("caves", "G3_Cave_Entrance_01", lambda: K.build_cave_entrance(M)),
        ("caves", "G3_Cave_Tunnel_01", lambda: K.build_cave_tunnel(M)),
        ("caves", "G3_Cave_Chamber_01", lambda: K.build_cave_chamber(M)),
        ("caves", "G3_Cave_Mine_Entrance_01", lambda: K.build_mine_entrance(M)),
        ("caves", "G3_Cave_Mine_Support_01", lambda: K.build_mine_support(M)),
        ("caves", "G3_Cliff_Overhang_01", lambda: K.build_cliff_overhang(M)),
        ("caves", "G3_Cliff_Corner_01", lambda: K.build_cliff_corner(M)),
        ("caves", "G3_Cliff_Stairs_01", lambda: K.build_cliff_stairs(M)),
        ("caves", "G3_Cave_Stalagmites_01", lambda: K.build_stalagmites(M)),
        ("caves", "G3_Cave_Crystals_01", lambda: K.build_crystals(M)),
        # weapons and fishing gear
        ("weapons", "G3_Weapon_Bow_01", lambda: W.build_bow(M)),
        ("weapons", "G3_Weapon_Crossbow_01", lambda: W.build_crossbow(M)),
        ("weapons", "G3_Weapon_Rifle_01", lambda: W.build_rifle(M)),
        ("weapons", "G3_Weapon_FishingRod_01", lambda: W.build_fishing_rod(M)),
        ("weapons", "G3_Weapon_TOZ_01", lambda: W.build_toz(M)),
        # arrows
        ("arrows", "G3_Arrow_Hunting_01", lambda: P.build_arrow_hunting(M)),
        ("arrows", "G3_Arrow_War_01", lambda: P.build_arrow_war(M)),
        ("arrows", "G3_Arrow_Fire_01", lambda: P.build_arrow_fire(M)),
        ("arrows", "G3_Quiver_01", lambda: P.build_quiver(M)),
    ]


# ---------------------------------------------------------------------------
# scene setup
# ---------------------------------------------------------------------------

def remove_old_root():
    for col in list(bpy.data.collections):
        if col.name == ROOT_NAME or col.name.startswith("G3_ENV_"):
            C.clear_collection(col.name)


def setup_base_materials():
    C.textured_mat("G3_ENV_Ground", "T_Terr_GrassMoss.png",
                   tint=(0.72, 0.78, 0.62))
    C.textured_mat("G3_ENV_Path", "forest_ground_04_diff.jpg",
                   "forest_ground_04_nor.jpg", "forest_ground_04_rough.jpg",
                   tint=(0.18, 0.12, 0.075))
    C.flat_mat("G3_ENV_Water", (0.035, 0.09, 0.08), roughness=0.10, metallic=0.15)
    C.flat_mat("G3_ENV_Dirt", (0.105, 0.075, 0.042), roughness=1.0)


def build_library(M, root):
    lib = C.ensure_collection("G3_ENV_LIBRARY", root)
    groups = {
        "trees": (0.0, 420.0, 16.0),
        "bushes": (0.0, 440.0, 4.2),
        "rocks": (0.0, 454.0, 6.0),
        "cliffs": (0.0, 472.0, 14.0),
        "props": (0.0, 492.0, 5.2),
        "arrows": (0.0, 510.0, 2.4),
        "buildings": (0.0, 535.0, 11.0),
        "caves": (0.0, 570.0, 11.0),
        "weapons": (0.0, 598.0, 2.6),
    }
    counters = {k: 0 for k in groups}
    assets = {}
    for category, name, make in registry(M):
        col = C.ensure_collection("G3_ENV_LIB_" + category.upper(), lib)
        b = make()
        x0, y0, step = groups[category]
        idx = counters[category]
        counters[category] += 1
        loc = (x0 + idx * step, y0, 0.0)
        rot = (0, 0, 0)
        if category == "arrows":
            rot = (0, 0, math.pi * 0.5)
        elif category == "trees":
            rot = (0, 0, (idx * 0.7) % math.tau)
        ob = b.build(col, location=loc, rotation=rot)
        assets[name] = ob
    print(f"built {len(assets)} library assets")
    return assets


# ---------------------------------------------------------------------------
# diorama
# ---------------------------------------------------------------------------

def build_ground(col):
    b = C.Builder("G3_ENV_Diorama_Ground", ["G3_ENV_Ground"], smooth=False)
    b.add([(-300, -300, 0), (300, -300, 0), (300, 300, 0), (-300, 300, 0)],
          [(0, 1, 2, 3)], 0, [(0, 0), (76, 0), (76, 76), (0, 76)])
    b.build(col, location=(0, 250, -0.035))

    # small marsh pond
    wb = C.Builder("G3_ENV_Diorama_Pond", ["G3_ENV_Water"], smooth=False)
    wb.add([(-4.0, -3.0, 0), (4.0, -3.0, 0), (4.0, 3.0, 0), (-4.0, 3.0, 0)],
           [(0, 1, 2, 3)], 0, [(0, 0), (1, 0), (1, 1), (0, 1)])
    wb.build(col, location=(-14, 231, 0.012))

    # winding dirt path from the south edge to the camp
    pts = [(-6, 211), (-3, 220), (-5, 229), (-1, 238), (1, 244), (4, 249), (6, 256)]
    left, right = [], []
    for i, (x, y) in enumerate(pts):
        if i == 0:
            t = Vector((pts[1][0] - x, pts[1][1] - y))
        elif i == len(pts) - 1:
            t = Vector((x - pts[i - 1][0], y - pts[i - 1][1]))
        else:
            t = Vector((pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]))
        t.normalize()
        n = Vector((-t.y, t.x))
        w = 0.80 + i * 0.03
        left.append((x + n.x * w, y + n.y * w))
        right.append((x - n.x * w, y - n.y * w))
    pb = C.Builder("G3_ENV_Diorama_Path", ["G3_ENV_Path"], smooth=False)
    verts = [(x, y, 0) for x, y in left] + [(x, y, 0) for x, y in right]
    faces = []
    uvs = []
    n = len(pts)
    for i in range(n - 1):
        a, b_, c, d = i, i + 1, n + i + 1, n + i
        faces.append((a, b_, c, d))
        v0, v1 = i * 0.55, (i + 1) * 0.55
        uvs.append([(0, v0), (0, v1), (1, v1), (1, v0)])
    pb.add(verts, faces, 0, uvs)
    pb.build(col, location=(0, 0, 0.002))


def add_dirt_patch(col, name, loc, radius, segments=24):
    b = C.Builder(name, ["G3_ENV_Path"], smooth=False)
    verts = [(0, 0, 0)]
    for i in range(segments):
        a = i * math.tau / segments
        r = radius * (0.84 + 0.16 * ((i * 37) % 11) / 10.0)
        verts.append((math.cos(a) * r, math.sin(a) * r, 0))
    faces = [(0, i + 1, (i + 1) % segments + 1) for i in range(segments)]
    uvs = []
    for i in range(segments):
        a = i * math.tau / segments
        b_ = (i + 1) * math.tau / segments
        uvs.append([(0.5, 0.5),
                    (0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a)),
                    (0.5 + 0.5 * math.cos(b_), 0.5 + 0.5 * math.sin(b_))])
    b.add(verts, faces, 0, uvs)
    b.build(col, location=(loc[0], loc[1], 0.004))


def build_ground_patches(col):
    patches = [
        ("Camp", (0, 247), 3.8), ("Tent", (-10.5, 252), 3.0),
        ("Cart", (11.5, 238), 2.6), ("Well", (13.5, 248), 2.2),
        ("OakA", (-18, 246), 3.0), ("OakB", (17, 261), 2.8),
        ("PineA", (25, 250), 2.6), ("PineB", (-28, 241), 2.4),
        ("Beech", (-25, 258), 2.4), ("Willow", (4, 232), 2.4),
        ("Standing", (-11, 249), 2.0), ("Grave", (-4, 254), 1.8),
        ("VillageGate", (110, 236), 4.2), ("VillageYard", (110, 245), 5.4),
        ("Lodge", (110, 252), 3.6), ("CaveMouth", (0, 288), 4.0),
        ("MineMouth", (32, 288), 3.6),
    ]
    for i, (tag, loc, r) in enumerate(patches):
        add_dirt_patch(col, f"G3_ENV_DirtPatch_{tag}", loc, r, 14 + (i % 3) * 2)


def _in_village(x, y):
    return 80.0 <= x <= 134.0 and 227.0 <= y <= 262.0


def add_instance(col, assets, asset_name, loc, rot=0.0, scale=1.0, idx=0):
    src = assets[asset_name]
    ob = bpy.data.objects.new(f"DIORAMA_{asset_name}_{idx:02d}", src.data)
    col.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (0, 0, rot)
    ob.scale = (scale, scale, scale)
    return ob


def build_diorama(assets):
    dia = C.ensure_collection("G3_ENV_DIORAMA", bpy.data.collections.get(ROOT_NAME))
    build_ground(dia)
    build_ground_patches(dia)

    placements = [
        # trees around the clearing
        ("G3_Tree_Oak_Large_01", (-18, 246, 0), 0.4, 1.0),
        ("G3_Tree_Oak_Large_01", (17, 261, 0), 2.1, 0.92),
        ("G3_Tree_Oak_Young_01", (-12, 235, 0), 1.0, 0.92),
        ("G3_Tree_Beech_01", (-25, 258, 0), 0.7, 1.0),
        ("G3_Tree_Birch_01", (19, 243, 0), 2.4, 0.80),
        ("G3_Tree_Birch_01", (-16, 268, 0), 0.2, 1.1),
        ("G3_Tree_Pine_Tall_01", (25, 250, 0), 1.2, 1.0),
        ("G3_Tree_Pine_Tall_01", (-28, 241, 0), 2.8, 0.9),
        ("G3_Tree_Pine_Young_01", (3, 269, 0), 0.5, 1.0),
        ("G3_Tree_Dead_01", (-3, 259, 0), 1.8, 1.0),
        ("G3_Tree_Dead_Broken_01", (27, 266, 0), 3.0, 1.0),
        ("G3_Tree_Willow_01", (4, 232, 0), 0.0, 1.0),
        # bushes
        ("G3_Bush_Forest_01", (-13, 241, 0), 0.2, 1.0),
        ("G3_Bush_Forest_02", (10, 247, 0), 1.3, 1.0),
        ("G3_Bush_Berry_01", (20, 255, 0), 0.7, 1.0),
        ("G3_Bush_Flower_01", (-20, 250, 0), 2.2, 1.0),
        ("G3_Bush_Dry_01", (14, 237, 0), 0.4, 1.0),
        ("G3_Bush_Forest_01", (0, 256, 0), 1.8, 0.8),
        ("G3_Bush_Forest_02", (-6, 263, 0), 2.5, 1.0),
        ("G3_Bush_Flower_01", (24, 239, 0), 1.1, 1.0),
        # rocks
        ("G3_Rock_Small_01", (-4, 243, 0), 0.4, 1.0),
        ("G3_Rock_Small_02", (6, 251, 0), 1.2, 1.0),
        ("G3_Rock_Small_01", (-18, 244, 0), 2.1, 1.2),
        ("G3_Rock_Small_02", (18, 246, 0), 0.6, 1.0),
        ("G3_Boulder_Medium_01", (-12, 256, 0), 0.9, 1.0),
        ("G3_Boulder_Medium_01", (14, 268, 0), 2.3, 1.0),
        ("G3_Boulder_Large_01", (-24, 252, 0), 1.7, 1.0),
        ("G3_Boulder_Large_01", (23, 271, 0), 0.3, 0.9),
        ("G3_Rock_Pile_01", (-1, 264, 0), 0.8, 1.0),
        ("G3_Rock_Pile_01", (20, 240, 0), 2.6, 0.8),
        ("G3_Rock_Flat_01", (0.5, 244, 0), 0.5, 0.9),
        # cliffs at the northern edge
        ("G3_Cliff_Wall_01", (-16, 280, 0), 0.0, 1.1),
        ("G3_Cliff_Wall_01", (14, 282, 0), 0.15, 1.0),
        ("G3_Cliff_Spire_01", (-29, 272, 0), 0.5, 1.0),
        ("G3_Cliff_Arch_01", (23, 274, 0), -0.30, 1.0),
        # camp and props
        ("G3_Prop_Campfire_01", (0, 248, 0), 0.3, 1.35),
        ("G3_Prop_Stump_01", (-3.2, 246.5, 0), 0.4, 1.0),
        ("G3_Prop_Log_01", (3.4, 244.5, 0), 0.65, 1.0),
        ("G3_Prop_Log_01", (-5.3, 252.2, 0), 1.25, 0.9),
        ("G3_Quiver_01", (-3.2, 246.5, 0.74), 0.4, 1.0),
        ("G3_Arrow_Hunting_01", (1.2, 246.1, 0.035), 0.8, 1.0),
        ("G3_Arrow_War_01", (1.6, 246.35, 0.035), 1.0, 1.0),
        ("G3_Arrow_Fire_01", (0.9, 246.45, 0.035), 0.6, 1.0),
        ("G3_Prop_Signpost_01", (6.2, 241.5, 0), 0.35, 1.0),
        ("G3_Prop_Bench_01", (-6.2, 244.5, 0), 0.8, 1.0),
        ("G3_Prop_Fence_01", (-10.0, 239.0, 0), 0.2, 1.0),
        ("G3_Prop_StandingStone_01", (-11, 249, 0), 0.1, 1.0),
        ("G3_Prop_RuinPillar_01", (8.5, 254.5, 0), 0.0, 1.0),
        ("G3_Prop_Gravestone_01", (-4, 254, 0), 0.6, 1.0),
        ("G3_Prop_OreVein_01", (-15, 250, 0), 0.4, 1.0),
        ("G3_Prop_Mushrooms_01", (4.0, 250.0, 0), 0.2, 1.10),
        ("G3_Prop_Mushrooms_01", (4.6, 250.8, 0), 1.0, 0.90),
        ("G3_Prop_Mushrooms_01", (-4.2, 242.3, 0), 1.4, 1.0),
        ("G3_Prop_Mushrooms_02", (3.0, 251.8, 0), 0.8, 1.0),
        ("G3_Prop_Mushrooms_02", (12.0, 252.0, 0), 0.3, 1.0),
        ("G3_Prop_Mushrooms_02", (2.4, 252.4, 0), 1.9, 0.90),
        ("G3_Prop_Mushrooms_03", (5.4, 245.7, 0), 0.4, 1.0),
        ("G3_Prop_Mushrooms_03", (5.8, 246.1, 0), 1.2, 0.85),
        ("G3_Prop_Mushrooms_03", (5.1, 246.4, 0), 2.0, 0.90),
        ("G3_Prop_Mushrooms_04", (-6.5, 257.0, 0), 1.2, 1.0),
        ("G3_Prop_Mushrooms_04", (-6.0, 256.4, 0), 2.3, 0.85),
        ("G3_Prop_Mushrooms_05", (-12.0, 243.0, 0), 2.2, 1.0),
        ("G3_Prop_Mushrooms_05", (-11.4, 243.8, 0), 0.7, 0.90),
        ("G3_Prop_Stove_01", (-8.5, 258.5, 0), 0.25, 1.0),
        ("G3_Prop_Chest_01", (-2.5, 251.5, 0), 0.5, 1.0),
        ("G3_Prop_Bridge_01", (-14.0, 233.5, 0), 0.05, 1.0),
        ("G3_Prop_Crate_01", (3.5, 252.0, 0), 0.2, 1.0),
        ("G3_Prop_Barrel_01", (5.0, 251.0, 0), 0.6, 1.0),
        ("G3_Prop_Haystack_01", (15.2, 234.5, 0), 0.4, 1.0),
        ("G3_Prop_StoneWall_01", (20.0, 243.0, 0), 0.0, 1.0),
        ("G3_Prop_Flowers_01", (-4.5, 245.5, 0), 0.2, 1.0),
        ("G3_Prop_Flowers_01", (3.0, 242.5, 0), 1.3, 1.1),
        ("G3_Prop_Flowers_01", (-8.0, 247.5, 0), 2.1, 0.9),
        ("G3_Prop_Flowers_01", (7.5, 249.0, 0), 0.5, 1.0),
        ("G3_Prop_Flowers_01", (-2.0, 254.0, 0), 1.7, 0.9),
        ("G3_Prop_Flowers_01", (11.0, 244.0, 0), 2.8, 1.0),
        ("G3_Prop_Tent_01", (-10.5, 252.0, 0), 0.4, 1.0),
        ("G3_Prop_Cart_01", (11.5, 238.0, 0), -0.4, 1.0),
        ("G3_Prop_Well_01", (13.5, 248.0, 0), 0.0, 1.0),
        ("G3_Prop_Log_01", (-16.0, 238.0, 0), 0.8, 1.0),
        ("G3_Prop_Log_01", (18.0, 260.0, 0), 2.1, 0.9),
        ("G3_Prop_Log_01", (-4.0, 270.0, 0), 1.3, 1.0),
        ("G3_Prop_Stump_01", (-20.0, 244.0, 0), 0.4, 1.0),
        ("G3_Prop_Stump_01", (12.0, 256.0, 0), 1.2, 0.9),
        ("G3_Prop_Stump_01", (4.0, 236.0, 0), 2.2, 1.0),
        ("G3_Prop_Stump_Oak_Large_01", (-16.0, 271.0, 0), 0.4, 1.0),
        ("G3_Prop_Stump_Pine_Tall_01", (24.0, 242.0, 0), 1.2, 1.0),
        ("G3_Prop_Stump_Birch_01", (9.0, 258.0, 0), 2.0, 1.0),
        ("G3_Prop_Stump_Beech_01", (-22.0, 249.0, 0), 0.8, 1.0),
        ("G3_Prop_Stump_Willow_01", (-19.0, 229.0, 0), 1.1, 1.0),
        ("G3_Prop_Stump_Dead_01", (6.0, 264.0, 0), 1.5, 1.0),
        ("G3_Prop_Stump_Oak_Young_01", (-6.0, 235.0, 0), 2.4, 1.0),
        ("G3_Prop_Stump_Pine_Young_01", (27.0, 232.0, 0), 0.7, 1.0),
        ("G3_Prop_Stump_Dead_Broken_01", (14.0, 265.0, 0), 0.3, 1.0),
        ("G3_Rock_Pile_01", (-28.0, 250.0, 0), 0.9, 1.0),
        ("G3_Rock_Pile_01", (30.0, 252.0, 0), 1.7, 0.9),
        ("G3_Boulder_Medium_01", (18.0, 233.0, 0), 2.4, 1.0),
        # ground cover scattered around the clearing
        ("G3_Plant_Fern_01", (-8.5, 248.0, 0), 0.5, 1.0),
        ("G3_Plant_Fern_01", (7.0, 257.0, 0), 1.8, 1.0),
        ("G3_Plant_Fern_01", (-19.0, 241.0, 0), 2.4, 1.0),
        ("G3_Plant_Fern_01", (13.0, 244.0, 0), 0.9, 1.0),
        ("G3_Plant_Fern_01", (21.0, 259.0, 0), 1.2, 1.0),
        ("G3_Plant_Grass_01", (-5.5, 240.0, 0), 0.0, 1.0),
        ("G3_Plant_Grass_01", (3.0, 240.0, 0), 1.0, 1.0),
        ("G3_Plant_Grass_01", (-12.0, 249.0, 0), 2.0, 1.0),
        ("G3_Plant_Grass_01", (9.0, 243.0, 0), 0.3, 1.0),
        ("G3_Plant_Grass_01", (17.0, 253.0, 0), 1.6, 1.0),
        ("G3_Plant_Grass_01", (-21.0, 256.0, 0), 2.8, 1.0),
        ("G3_Plant_Grass_Dry_01", (-2.0, 253.5, 0), 0.7, 1.0),
        ("G3_Plant_Grass_Dry_01", (11.0, 261.0, 0), 1.9, 1.0),
        ("G3_Plant_Grass_Dry_01", (-17.0, 251.0, 0), 2.2, 1.0),
        ("G3_Plant_Reed_01", (-17.5, 232.0, 0), 0.0, 1.0),
        ("G3_Plant_Reed_01", (-16.0, 228.5, 0), 1.2, 1.1),
        ("G3_Plant_Reed_01", (-11.0, 232.0, 0), 2.0, 0.9),
        ("G3_Plant_Reed_01", (-10.0, 229.5, 0), 0.7, 1.0),
        ("G3_Plant_Wheat_01", (9.0, 233.0, 0), 0.1, 1.0),
        ("G3_Plant_Wheat_01", (10.2, 234.0, 0), 0.9, 1.1),
        ("G3_Plant_Wheat_01", (11.5, 233.2, 0), 1.7, 0.9),
        ("G3_Plant_Wheat_01", (12.7, 234.3, 0), 2.4, 1.0),
        ("G3_Plant_Wheat_01", (13.5, 235.4, 0), 0.5, 1.1),
        ("G3_Plant_Wheat_01", (8.2, 235.0, 0), 1.3, 0.95),
        # extra framing trees and undergrowth at the edges
        ("G3_Tree_Pine_Tall_01", (-35, 238, 0), 1.5, 0.9),
        ("G3_Tree_Oak_Young_01", (34, 238, 0), 2.0, 1.0),
        ("G3_Tree_Beech_01", (-34, 262, 0), 0.8, 1.0),
        ("G3_Tree_Dead_Broken_01", (33, 270, 0), 0.4, 1.0),
        ("G3_Bush_Forest_01", (-31, 247, 0), 1.4, 1.1),
        ("G3_Bush_Berry_01", (31, 257, 0), 0.6, 1.0),
        ("G3_Bush_Dry_01", (-27, 235, 0), 2.2, 1.0),
        ("G3_Bush_Flower_01", (29, 244, 0), 0.2, 1.1),
        # village wall and gate
        ("G3_Build_Palisade_Corner_01", (97.7, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Straight_01", (99.7, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Straight_01", (103.7, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Gate_01", (110.0, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Straight_01", (116.3, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Straight_01", (120.3, 236.0, 0), 0.0, 1.0),
        ("G3_Build_Palisade_Corner_01", (122.3, 236.0, 0), -1.5708, 1.0),
        ("G3_Build_Palisade_Straight_01", (97.7, 241.7, 0), 1.5708, 1.0),
        ("G3_Build_Palisade_Straight_01", (97.7, 245.7, 0), 1.5708, 1.0),
        ("G3_Build_Palisade_Straight_01", (122.3, 241.7, 0), 1.5708, 1.0),
        ("G3_Build_Palisade_Straight_01", (122.3, 245.7, 0), 1.5708, 1.0),
        # village buildings
        ("G3_Build_Lodge_01", (110.0, 252.0, 0), 0.0, 1.0),
        ("G3_Build_Hut_01", (101.0, 246.0, 0), 0.10, 1.0),
        ("G3_Build_Shed_01", (119.0, 246.0, 0), -0.15, 1.0),
        ("G3_Build_Watchtower_01", (119.0, 239.5, 0), 0.0, 1.0),
        ("G3_Build_Walkway_01", (103.0, 239.3, 0), 0.0, 1.0),
        ("G3_Build_Stairs_01", (100.2, 240.0, 0), -1.5708, 1.0),
        ("G3_Build_Door_01", (105.5, 247.5, 0), 0.30, 1.0),
        ("G3_Build_Ladder_01", (116.8, 248.5, 0), 0.0, 1.0),
        ("G3_Build_Interior_Room_01", (85.0, 238.0, 0), 0.0, 1.0),
        ("G3_Build_Table_01", (88.5, 243.5, 0), 0.20, 1.0),
        ("G3_Build_RuinTower_01", (129.0, 246.0, 0), 0.0, 1.0),
        ("G3_Build_RuinWall_01", (91.0, 248.0, 0), 0.15, 1.0),
        # village props
        ("G3_Prop_Well_01", (114.0, 244.0, 0), 0.0, 1.0),
        ("G3_Prop_Campfire_01", (108.0, 245.0, 0), 0.3, 1.1),
        ("G3_Prop_Bench_01", (106.0, 243.5, 0), -0.2, 1.0),
        ("G3_Prop_Barrel_01", (112.0, 247.0, 0), 0.5, 1.0),
        ("G3_Prop_Crate_01", (108.0, 247.5, 0), 0.2, 1.0),
        ("G3_Prop_Haystack_01", (116.0, 250.0, 0), 0.4, 1.0),
        ("G3_Prop_Cart_01", (102.0, 240.5, 0), 0.5, 1.0),
        ("G3_Prop_Signpost_01", (114.8, 237.5, 0), 0.1, 1.0),
        # weapons and fishing gear
        ("G3_Weapon_Bow_01", (106.5, 245.0, 0), 0.4, 1.0),
        ("G3_Weapon_Crossbow_01", (109.0, 244.5, 0), 1.2, 1.0),
        ("G3_Weapon_Rifle_01", (111.5, 244.8, 0), -0.3, 1.0),
        ("G3_Weapon_TOZ_01", (104.0, 243.5, 0), 0.7, 1.0),
        ("G3_Weapon_FishingRod_01", (-13.5, 232.5, 0), 0.3, 1.0),
        # caves, mines and cliff extensions
        ("G3_Cave_Entrance_01", (0.0, 288.0, 0), 0.0, 1.0),
        ("G3_Cave_Tunnel_01", (-14.0, 296.0, 0), 0.3, 1.0),
        ("G3_Cave_Chamber_01", (18.0, 306.0, 0), 0.0, 1.0),
        ("G3_Cave_Mine_Entrance_01", (32.0, 288.0, 0), 0.0, 1.0),
        ("G3_Cave_Mine_Support_01", (37.0, 285.5, 0), 0.2, 1.0),
        ("G3_Cliff_Overhang_01", (-42.0, 282.0, 0), 0.2, 1.0),
        ("G3_Cliff_Corner_01", (48.0, 285.0, 0), -0.2, 1.0),
        ("G3_Cliff_Stairs_01", (-55.0, 280.0, 0), 0.4, 1.0),
        ("G3_Cave_Stalagmites_01", (3.5, 285.0, 0), 0.5, 0.9),
        ("G3_Cave_Crystals_01", (34.5, 286.0, 0), 0.5, 0.8),
    ]
    counts = {}
    for i, (name, loc, rot, scale) in enumerate(placements):
        idx = counts.get(name, 0)
        counts[name] = idx + 1
        add_instance(dia, assets, name, loc, rot, scale, idx)

    # deterministic scatter for a fuller, more natural clearing
    rng = random.Random(777)
    grass_kinds = ["G3_Plant_Fern_01", "G3_Plant_Grass_01",
                   "G3_Plant_Grass_Dry_01", "G3_Plant_Grass_01"]
    for i in range(130):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(7.0, 34.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        if abs(x) < 5.0 and abs(y - 247.0) < 6.0:
            continue
        kind = rng.choice(grass_kinds)
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(1.2, 2.2), 1000 + i)
    for i in range(34):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(11.0, 32.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(["G3_Bush_Forest_01", "G3_Bush_Forest_02",
                           "G3_Bush_Flower_01", "G3_Bush_Berry_01",
                           "G3_Bush_Dry_01"])
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.70, 1.25), 2000 + i)
    for i in range(24):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(8.0, 32.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(["G3_Rock_Small_01", "G3_Rock_Small_02"])
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.6, 1.3), 3000 + i)
    for i in range(16):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(5.0, 24.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(["G3_Prop_Mushrooms_01", "G3_Prop_Mushrooms_02",
                           "G3_Prop_Mushrooms_03", "G3_Prop_Mushrooms_04",
                           "G3_Prop_Mushrooms_05"])
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.8, 1.4), 4000 + i)

    # distant forest ring hides the horizon and gives the clearing depth
    bg_kinds = ["G3_Tree_Pine_Tall_01", "G3_Tree_Oak_Young_01",
                "G3_Tree_Beech_01", "G3_Tree_Dead_01",
                "G3_Tree_Pine_Young_01"]
    for i in range(30):
        a = math.radians(rng.uniform(12, 168))
        r = rng.uniform(38.0, 58.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(bg_kinds)
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.75, 1.15), 6000 + i)
    for i in range(10):
        side = -1 if i % 2 == 0 else 1
        x = side * rng.uniform(42.0, 55.0)
        y = 250.0 + rng.uniform(-22, 22)
        kind = rng.choice(bg_kinds)
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.8, 1.1), 7000 + i)

    # dense shrub/fern fringe in front of the distant forest
    fringe_kinds = ["G3_Bush_Forest_01", "G3_Bush_Forest_02",
                    "G3_Plant_Fern_01", "G3_Bush_Dry_01", "G3_Plant_Reed_01"]
    for i in range(30):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(27.0, 39.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(fringe_kinds)
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(1.0, 1.8), 8000 + i)

    # very distant tree silhouettes to break the horizon line
    for i in range(26):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(62.0, 92.0)
        x, y = math.cos(a) * r, 250.0 + math.sin(a) * r
        if _in_village(x, y):
            continue
        kind = rng.choice(bg_kinds)
        add_instance(dia, assets, kind, (x, y, 0), rng.uniform(0, math.tau),
                     rng.uniform(0.55, 0.9), 9000 + i)

    # flower clusters close to the camp and path
    for i, (x, y, s) in enumerate(((-7.5, 240.5, 0.8), (4.5, 238.5, 0.7),
                                   (-3.5, 254.5, 0.9), (9.5, 247.0, 0.75),
                                   (-11.0, 244.0, 0.7), (6.0, 255.0, 0.8),
                                   (-16.0, 239.0, 0.85), (12.5, 251.0, 0.7))):
        add_instance(dia, assets, "G3_Bush_Flower_01", (x, y, 0),
                     rng.uniform(0, math.tau), s, 5000 + i)

    # reuse the existing camp props from the original kit
    for name, loc, rot, scale in (
        ("G3_Barrel", (5.6, 243.2, 0), 0.2, 1.0),
        ("G3_Crate", (-5.9, 245.4, 0), 0.5, 1.0),
    ):
        src = bpy.data.objects.get(name)
        if src is None:
            continue
        ob = bpy.data.objects.new(f"DIORAMA_{name}", src.data)
        dia.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (0, 0, rot)
        ob.scale = (scale, scale, scale)

    print("diorama instances:",
          sum(1 for o in dia.objects if o.name.startswith("DIORAMA_")))


# ---------------------------------------------------------------------------
# lights, world, camera
# ---------------------------------------------------------------------------

def setup_lights_and_camera(root):
    col = C.ensure_collection("G3_ENV_LIGHTS", root)
    for ob in list(col.objects):
        bpy.data.objects.remove(ob, do_unlink=True)

    sun_data = bpy.data.lights.new("G3_ENV_Sun", "SUN")
    sun_data.energy = 8.0
    sun_data.angle = math.radians(2.0)
    sun_data.color = (1.0, 0.84, 0.64)
    sun = bpy.data.objects.new("G3_ENV_Sun", sun_data)
    col.objects.link(sun)
    sun.location = (0, 250, 35)
    sun.rotation_euler = (math.radians(48), 0, math.radians(-40))

    fill_data = bpy.data.lights.new("G3_ENV_Fill", "AREA")
    fill_data.energy = 250
    fill_data.size = 28
    fill_data.color = (0.58, 0.72, 1.0)
    fill = bpy.data.objects.new("G3_ENV_Fill", fill_data)
    col.objects.link(fill)
    fill.location = (30, 205, 20)
    direction = Vector((0, 250, 4)) - fill.location
    fill.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    fire_data = bpy.data.lights.new("G3_ENV_FireGlow", "POINT")
    fire_data.energy = 260
    fire_data.color = (1.0, 0.38, 0.10)
    fire_data.shadow_soft_size = 0.8
    fire = bpy.data.objects.new("G3_ENV_FireGlow", fire_data)
    col.objects.link(fire)
    fire.location = (0, 248, 0.75)

    cam_data = bpy.data.cameras.new("G3_ENV_DioramaCamera")
    cam_data.lens = 46
    cam = bpy.data.objects.new("G3_ENV_DioramaCamera", cam_data)
    col.objects.link(cam)
    cam.location = (40, 208, 17)
    direction = Vector((0, 252, 5.0)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.resolution_x = 1600
    bpy.context.scene.render.resolution_y = 900
    bpy.context.scene.render.resolution_percentage = 100
    bpy.context.scene.camera = cam

    try:
        bpy.context.scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    bpy.context.scene.view_settings.exposure = 0.2

    # sky world
    world = bpy.context.scene.world
    if world is None:
        world = bpy.data.worlds.new("G3_ENV_World")
        bpy.context.scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Strength"].default_value = 0.22
    sky = nt.nodes.new("ShaderNodeTexSky")
    sky.sky_type = "MULTIPLE_SCATTERING"
    sky.sun_elevation = math.radians(28)
    sky.sun_rotation = math.radians(-40)
    sky.altitude = 200
    sky.air_density = 1.0
    nt.links.new(sky.outputs["Color"], bg.inputs["Color"])
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


# ---------------------------------------------------------------------------
# main
# ---------------------------------------------------------------------------

def main():
    print("=== GOTHIC 3 ENVIRONMENT KIT BUILD ===")
    remove_old_root()
    C.purge_orphan_meshes()
    M = C.setup_materials()
    setup_base_materials()

    root = C.ensure_collection(ROOT_NAME)
    assets = build_library(M, root)
    build_diorama(assets)
    setup_lights_and_camera(root)

    # report and save
    total_faces = sum(len(o.data.polygons) for o in assets.values())
    total_verts = sum(len(o.data.vertices) for o in assets.values())
    print(f"TOTAL: {len(assets)} assets, {total_faces} faces, {total_verts} verts")
    print("saving to", NEW_BLEND)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(NEW_BLEND))
    print("saved", NEW_BLEND)


if __name__ == "__main__":
    main()
