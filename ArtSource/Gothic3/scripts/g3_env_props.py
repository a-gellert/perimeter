"""Props, arrows and camp objects for the Gothic 3-inspired environment kit."""
from __future__ import annotations

import math
import random

from mathutils import Matrix, Vector

from g3_env_common import Builder


# ---------------------------------------------------------------------------
# stumps, logs, mushrooms
# ---------------------------------------------------------------------------

def _add_stump_cut(b: Builder, top_r: float, top_z: float):
    """Cut surface with growth rings, heartwood and radial cracks."""
    b.add_tube([Vector((0, 0, top_z - 0.025)), Vector((0, 0, top_z - 0.005))],
               [top_r, top_r * 0.99], sides=24, mat=1, cap=True,
               uv_scale=0.5, noise_amt=0.0)
    seg = 32
    for frac in (0.16, 0.32, 0.48, 0.64, 0.80):
        ring_r = top_r * frac
        ring_w = top_r * 0.028
        for i in range(seg):
            a0 = math.tau * i / seg
            a1 = math.tau * (i + 1) / seg
            vi0 = Vector((math.cos(a0) * ring_r, math.sin(a0) * ring_r, top_z))
            vi1 = Vector((math.cos(a1) * ring_r, math.sin(a1) * ring_r, top_z))
            vo0 = Vector((math.cos(a0) * (ring_r + ring_w),
                          math.sin(a0) * (ring_r + ring_w), top_z))
            vo1 = Vector((math.cos(a1) * (ring_r + ring_w),
                          math.sin(a1) * (ring_r + ring_w), top_z))
            b.add([vi0, vo0, vo1, vi1], [(0, 1, 2, 3)], mat=3,
                  uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])
    b.add_tube([Vector((0, 0, top_z - 0.001)), Vector((0, 0, top_z + 0.001))],
               [top_r * 0.09, top_r * 0.09], sides=24, mat=3, cap=True,
               uv_scale=0.5, noise_amt=0.0)
    for a in (0.45, 2.25, 4.70):
        inner = Vector((math.cos(a) * top_r * 0.10, math.sin(a) * top_r * 0.10,
                        top_z + 0.001))
        outer = Vector((math.cos(a) * top_r * 0.86, math.sin(a) * top_r * 0.86,
                        top_z + 0.001))
        side = Vector((-math.sin(a) * 0.004, math.cos(a) * 0.004, 0))
        b.add([inner - side, outer - side, outer + side, inner + side],
              [(0, 1, 2, 3)], mat=3, uvs=[(0, 0), (1, 0), (1, 1), (0, 1)])


def _build_stump_variant(name: str, M: dict, seed: int, bark_mat: str,
                         base_r: float, height: float, root_count: int,
                         root_spread: float, moss_count: int,
                         sides: int = 10) -> Builder:
    b = Builder(name, [bark_mat, M["cut_wood"], M["moss"], M["ring"]], smooth=True)
    rng = random.Random(seed)
    top_r = base_r * 0.92
    b.add_tube([Vector((0, 0, 0)), Vector((0.02, 0.01, height * 0.55)),
                Vector((0, 0, height))],
               [base_r, base_r * 0.97, top_r * 1.03], sides=sides,
               mat=0, uv_scale=1.6, noise_amt=0.05, seed=seed)
    _add_stump_cut(b, top_r, height + 0.007)
    for i in range(root_count):
        a = math.tau * i / root_count + rng.uniform(-0.22, 0.22)
        start = Vector((0, 0, base_r * 0.45))
        mid = Vector((math.cos(a) * root_spread * 0.45,
                      math.sin(a) * root_spread * 0.45, base_r * 0.16))
        end = Vector((math.cos(a) * root_spread * 0.90,
                      math.sin(a) * root_spread * 0.90, 0.02))
        b.add_tube([start, mid, end],
                   [base_r * 0.30, base_r * 0.20, base_r * 0.055],
                   sides=5, mat=0, uv_scale=1.0, noise_amt=0.08,
                   seed=seed + i)
    for i in range(moss_count):
        a = rng.uniform(0, math.tau)
        p = Vector((math.cos(a) * top_r * 1.04, math.sin(a) * top_r * 1.04,
                    rng.uniform(height * 0.18, height * 0.80)))
        b.add_sphere(p, rng.uniform(base_r * 0.10, base_r * 0.18), mat=2,
                     subdiv=1, scale=(0.6, 1.0, 0.8), smooth=True)
    return b


def build_stump(M: dict, seed: int = 801) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_01", M, seed, M["bark"],
                                0.34, 0.72, 5, 0.60, 6, sides=10)


def build_stump_oak_large(M: dict, seed: int = 821) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Oak_Large_01", M, seed, M["bark"],
                                0.58, 0.66, 7, 1.20, 6, sides=12)


def build_stump_oak_young(M: dict, seed: int = 822) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Oak_Young_01", M, seed, M["bark"],
                                0.32, 0.45, 5, 0.70, 3, sides=9)


def build_stump_pine_tall(M: dict, seed: int = 823) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Pine_Tall_01", M, seed, M["bark"],
                                0.42, 0.56, 5, 0.80, 2, sides=10)


def build_stump_pine_young(M: dict, seed: int = 824) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Pine_Young_01", M, seed, M["bark"],
                                0.23, 0.40, 4, 0.55, 1, sides=8)


def build_stump_birch(M: dict, seed: int = 825) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Birch_01", M, seed,
                                M["birch_bark"], 0.25, 0.50, 5, 0.70, 1, sides=8)


def build_stump_beech(M: dict, seed: int = 826) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Beech_01", M, seed, M["bark"],
                                0.38, 0.48, 6, 0.90, 3, sides=10)


def build_stump_willow(M: dict, seed: int = 827) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Willow_01", M, seed, M["bark"],
                                0.36, 0.45, 6, 1.00, 5, sides=10)


def build_stump_dead(M: dict, seed: int = 828) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Dead_01", M, seed, M["dark_bark"],
                                0.36, 0.55, 5, 0.80, 1, sides=9)


def build_stump_dead_broken(M: dict, seed: int = 829) -> Builder:
    return _build_stump_variant("G3_Prop_Stump_Dead_Broken_01", M, seed,
                                M["dark_bark"], 0.22, 0.36, 4, 0.55, 0, sides=8)


def build_log(M: dict, seed: int = 802) -> Builder:
    b = Builder("G3_Prop_Log_01", [M["bark"], M["cut_wood"], M["moss"],
                                   M["mushroom_cap"], M["mushroom_stem"]], smooth=True)
    rng = random.Random(seed)
    b.add_tube([Vector((-1.55, 0, 0.30)), Vector((0, 0.03, 0.31)), Vector((1.55, 0, 0.30))],
               [0.29, 0.27, 0.25], sides=10, mat=0, uv_scale=1.7,
               noise_amt=0.04, seed=seed)
    # cut ends
    b.add_tube([Vector((-1.56, 0, 0.30)), Vector((-1.50, 0, 0.30))],
               [0.285, 0.285], sides=10, mat=1, uv_scale=0.5, noise_amt=0.0)
    b.add_tube([Vector((1.50, 0, 0.30)), Vector((1.56, 0, 0.30))],
               [0.255, 0.255], sides=10, mat=1, uv_scale=0.5, noise_amt=0.0)
    # broken branch stubs
    for i in range(4):
        x = rng.uniform(-1.1, 1.1)
        a = rng.uniform(0, math.tau)
        p = Vector((x, math.cos(a) * 0.24, 0.30 + math.sin(a) * 0.15))
        tip = p + Vector((rng.uniform(-0.2, 0.2), math.cos(a) * 0.35,
                          math.sin(a) * 0.25 + 0.1))
        b.add_tube([p, tip], [0.07, 0.015], sides=5, mat=0, uv_scale=0.8,
                   noise_amt=0.06, seed=seed + i)
    # moss patches on top
    for i in range(8):
        x = rng.uniform(-1.2, 1.2)
        y = rng.uniform(-0.17, 0.17)
        b.add_sphere((x, y, 0.53), rng.uniform(0.07, 0.13), mat=2, subdiv=1,
                     scale=(1.2, 0.9, 0.25), smooth=True)
    # a few mushrooms growing from the log
    for i in range(3):
        x = rng.uniform(-1.0, 0.8)
        y = rng.uniform(-0.12, 0.12)
        h = rng.uniform(0.10, 0.17)
        b.add_tube([Vector((x, y, 0.52)), Vector((x, y, 0.52 + h))],
                   [0.018, 0.012], sides=5, mat=4, uv_scale=0.4, noise_amt=0.0)
        b.add_sphere((x, y, 0.52 + h), rng.uniform(0.07, 0.12), mat=3, subdiv=2,
                     scale=(1, 1, 0.45), smooth=True)
    return b


def _add_mushroom(b: Builder, rng: random.Random, cap_mat: int, stem_mat: int,
                  gill_mat: int, spot_mat: int, x: float, y: float,
                  stem_h: float, stem_r: float, cap_r: float, cap_h: float,
                  cap_style: str = "round", spots: int = 0, ring: bool = False,
                  gills: bool = True, base_z: float = 0.0):
    lean_x = rng.uniform(-0.025, 0.025)
    lean_y = rng.uniform(-0.025, 0.025)
    top = Vector((x + lean_x, y + lean_y, stem_h))
    b.add_tube([Vector((x, y, base_z)), top], [stem_r, stem_r * 0.72],
               sides=7, mat=stem_mat, uv_scale=0.5, noise_amt=0.03,
               seed=int((x + y) * 10000) + 7)
    if gills:
        b.add_tube([Vector((top.x, top.y, stem_h - 0.008)),
                    Vector((top.x, top.y, stem_h + 0.008))],
                   [cap_r * 0.74, cap_r * 0.52], sides=12, mat=gill_mat,
                   cap=True, uv_scale=0.4, noise_amt=0.0)
    if ring:
        b.add_tube([Vector((top.x, top.y, stem_h * 0.55)),
                    Vector((top.x, top.y, stem_h * 0.55 + 0.014))],
                   [stem_r * 1.95, stem_r * 1.70], sides=8, mat=gill_mat,
                   cap=False, uv_scale=0.4, noise_amt=0.0)
    if cap_style == "cone":
        b.add_sphere((top.x, top.y, stem_h + cap_h * 0.45), cap_r * 0.72,
                     mat=cap_mat, subdiv=2, scale=(1, 1, 0.55), smooth=True)
        b.add_cone(Vector((top.x, top.y, stem_h + cap_h * 0.55)),
                   Vector((top.x, top.y, stem_h + cap_h * 2.15)),
                   cap_r * 0.72, sides=9, mat=cap_mat)
        cap_center_z = stem_h + cap_h * 0.55
        cap_vertical = cap_h * 1.6
    elif cap_style == "flat":
        cap_center_z = stem_h + cap_h * 0.55
        cap_vertical = cap_h
        b.add_sphere((top.x, top.y, cap_center_z), cap_r, mat=cap_mat,
                     subdiv=2, scale=(1, 1, cap_h / cap_r), smooth=True)
        b.add_sphere((top.x, top.y, cap_center_z + cap_h * 0.82),
                     cap_r * 0.20, mat=cap_mat, subdiv=1,
                     scale=(1, 1, 0.55), smooth=True)
    else:
        cap_center_z = stem_h + cap_h
        cap_vertical = cap_h
        b.add_sphere((top.x, top.y, cap_center_z), cap_r, mat=cap_mat,
                     subdiv=2, scale=(1, 1, cap_h / cap_r), smooth=True)
    if spots:
        for _ in range(spots):
            a = rng.uniform(0, math.tau)
            d = rng.uniform(0.08, 0.72) * cap_r
            sx = top.x + math.cos(a) * d
            sy = top.y + math.sin(a) * d
            h = math.sqrt(max(0.0, 1.0 - (d / cap_r) ** 2))
            sz = cap_center_z + cap_vertical * h + 0.004
            b.add_sphere((sx, sy, sz), rng.uniform(0.016, 0.030),
                         mat=spot_mat, subdiv=1, scale=(1, 1, 0.35),
                         smooth=True)


def build_mushroom_bolete(M: dict, seed: int = 803) -> Builder:
    b = Builder("G3_Prop_Mushrooms_01",
                [M["mushroom_cap"], M["mushroom_stem"], M["mushroom_gills"]],
                smooth=True)
    rng = random.Random(seed)
    _add_mushroom(b, rng, 0, 1, 2, 2, 0, 0,
                  stem_h=0.21, stem_r=0.042,
                  cap_r=0.16, cap_h=0.075,
                  cap_style="round", gills=True)
    return b


def build_mushroom_amanita(M: dict, seed: int = 804) -> Builder:
    b = Builder("G3_Prop_Mushrooms_02",
                [M["mushroom_cap_red"], M["mushroom_stem"],
                 M["mushroom_gills"], M["mushroom_spot"]], smooth=True)
    rng = random.Random(seed)
    _add_mushroom(b, rng, 0, 1, 2, 3, 0, 0,
                  stem_h=0.33, stem_r=0.023,
                  cap_r=0.21, cap_h=0.040,
                  cap_style="flat", spots=13, ring=True, gills=True)
    return b


def build_mushroom_honey(M: dict, seed: int = 805) -> Builder:
    b = Builder("G3_Prop_Mushrooms_03",
                [M["mushroom_cap_orange"], M["mushroom_stem"],
                 M["mushroom_gills"]], smooth=True)
    rng = random.Random(seed)
    _add_mushroom(b, rng, 0, 1, 2, 2, 0, 0,
                  stem_h=0.23, stem_r=0.012,
                  cap_r=0.075, cap_h=0.030,
                  cap_style="round", gills=True)
    return b


def build_mushroom_parasol(M: dict, seed: int = 806) -> Builder:
    b = Builder("G3_Prop_Mushrooms_04",
                [M["mushroom_cap_pale"], M["mushroom_stem"],
                 M["mushroom_gills"]], smooth=True)
    rng = random.Random(seed)
    _add_mushroom(b, rng, 0, 1, 2, 2, 0, 0,
                  stem_h=0.48, stem_r=0.018,
                  cap_r=0.24, cap_h=0.034,
                  cap_style="flat", ring=True, gills=True)
    return b


def build_mushroom_inkcap(M: dict, seed: int = 807) -> Builder:
    b = Builder("G3_Prop_Mushrooms_05",
                [M["mushroom_cap_dark"], M["mushroom_stem"],
                 M["mushroom_gills"]], smooth=True)
    rng = random.Random(seed)
    _add_mushroom(b, rng, 0, 1, 2, 2, 0, 0,
                  stem_h=0.30, stem_r=0.022,
                  cap_r=0.095, cap_h=0.125,
                  cap_style="cone", gills=True)
    return b


# ---------------------------------------------------------------------------
# camp props
# ---------------------------------------------------------------------------

def build_campfire(M: dict, seed: int = 901) -> Builder:
    b = Builder("G3_Prop_Campfire_01", [M["rock"], M["moss"], M["bark"],
                                        M["flame"], M["ember"], M["iron_dark"]], smooth=True)
    rng = random.Random(seed)
    for i in range(9):
        a = math.tau * i / 9 + rng.uniform(-0.12, 0.12)
        b.add_rock((math.cos(a) * 0.78, math.sin(a) * 0.78, 0),
                   (rng.uniform(0.18, 0.27), rng.uniform(0.17, 0.25),
                    rng.uniform(0.14, 0.22)), seed=seed + i,
                   subdiv=2, mat=0, moss_mat=1, moss=False, uv_scale=0.4)
    for i in range(4):
        a = math.tau * i / 4 + rng.uniform(-0.2, 0.2)
        start = Vector((math.cos(a) * 0.52, math.sin(a) * 0.52, 0.05))
        end = Vector((math.cos(a) * 0.10, math.sin(a) * 0.10, 0.72))
        mid = start.lerp(end, 0.5) + Vector((0, 0, 0.12))
        b.add_tube([start, mid, end], [0.055, 0.045, 0.035], sides=6, mat=2,
                   uv_scale=0.9, noise_amt=0.05, seed=seed + 10 + i)
    # tripod and hanging cauldron
    for i in range(3):
        a = math.tau * i / 3 + 0.35
        start = Vector((math.cos(a) * 0.58, math.sin(a) * 0.58, 0.02))
        top = Vector((0, 0, 1.28))
        b.add_tube([start, start.lerp(top, 0.5) + Vector((0, 0, 0.05)), top],
                   [0.032, 0.024, 0.014], sides=4, mat=2, uv_scale=1.0,
                   noise_amt=0.03, seed=seed + 20 + i)
    b.add_tube([Vector((0, 0, 1.26)), Vector((0, 0, 0.99))],
               [0.007, 0.007], sides=4, mat=5, uv_scale=0.4, noise_amt=0.0)
    b.add_sphere((0, 0, 0.86), 0.18, mat=5, subdiv=2,
                 scale=(1.0, 1.0, 0.72), smooth=True)
    b.add_tube([Vector((0, 0, 0.925)), Vector((0, 0, 0.945))],
               [0.17, 0.16], sides=10, mat=5, cap=False, uv_scale=0.4, noise_amt=0.0)
    # flame shapes under the pot
    for i, (r, h) in enumerate(((0.19, 0.70), (0.12, 0.80), (0.07, 0.60))):
        b.add_cone(Vector((0, 0, 0.20)), Vector((rng.uniform(-0.06, 0.06),
                                                 rng.uniform(-0.06, 0.06), h)),
                   r, sides=7, mat=3)
    b.add_sphere((0, 0, 0.18), 0.13, mat=4, subdiv=2, scale=(1, 1, 0.45), smooth=True)
    return b


def build_flowers(M: dict, seed: int = 909) -> Builder:
    b = Builder("G3_Prop_Flowers_01", [M["stem"], M["flower"],
                                       M["flower_yellow"], M["grass"]], smooth=True)
    rng = random.Random(seed)
    for i in range(14):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(0.0, 0.34)
        x, y = math.cos(a) * d, math.sin(a) * d
        h = rng.uniform(0.24, 0.58)
        lean = rng.uniform(-0.06, 0.06)
        b.add_tube([Vector((x, y, 0)), Vector((x + lean, y + lean, h))],
                   [0.011, 0.006], sides=4, mat=0, uv_scale=0.4,
                   noise_amt=0.02, seed=seed + i)
        col = 1 if rng.random() < 0.6 else 2
        b.add_sphere((x + lean, y + lean, h + 0.015), rng.uniform(0.028, 0.042),
                     mat=col, subdiv=1, scale=(1.0, 1.0, 0.55), smooth=True)
    for i in range(3):
        b.add_card((0, 0, 0.01), 0.55, 0.40, yaw=i * math.pi / 3 + 0.2,
                   pitch=rng.uniform(-0.05, 0.05), mat=3, anchor="bottom")
    return b


def build_signpost(M: dict, seed: int = 902) -> Builder:
    b = Builder("G3_Prop_Signpost_01", [M["wood_dark"], M["wood_planks"], M["iron"]],
                smooth=False)
    b.add_box((0, 0, 1.10), (0.13, 0.13, 2.2), rotation=(0, 0, 0.04), mat=0, uv_scale=1.2)
    b.add_box((-0.22, 0, 1.72), (0.95, 0.07, 0.20), rotation=(0, 0, 0.14), mat=1, uv_scale=1.5)
    b.add_box((0.20, 0, 1.46), (0.85, 0.07, 0.18), rotation=(0, 0, -0.20), mat=1, uv_scale=1.5)
    # pointed tips
    b.add_cone((-0.69, -0.02, 1.72), (-0.82, -0.02, 1.72), 0.10, sides=4, mat=1)
    b.add_cone((0.62, 0.02, 1.46), (0.74, 0.02, 1.46), 0.09, sides=4, mat=1)
    # iron nails
    for x, z in ((0.0, 1.72), (0.0, 1.46), (0.0, 0.95)):
        b.add_sphere((x, -0.04, z), 0.022, mat=2, subdiv=1, smooth=True)
    return b


def build_bench(M: dict, seed: int = 903) -> Builder:
    b = Builder("G3_Prop_Bench_01", [M["wood_planks"], M["wood_dark"],
                                     M["iron"]], smooth=False)
    rng = random.Random(seed)
    # sturdy legs and stretchers
    for x in (-0.72, 0.72):
        for y in (-0.20, 0.20):
            b.add_box((x, y, 0.235), (0.10, 0.10, 0.47), mat=1, uv_scale=1.2)
    for y in (-0.20, 0.20):
        b.add_box((0, y, 0.17), (1.48, 0.075, 0.075), mat=1, uv_scale=1.5)
    # seat frame
    for x in (-0.78, 0.78):
        b.add_box((x, 0, 0.43), (0.08, 0.56, 0.09), mat=1, uv_scale=1.3)
    for y in (-0.20, 0.20):
        b.add_box((0, y, 0.43), (1.62, 0.08, 0.09), mat=1, uv_scale=1.5)
    # three seat planks with small gaps
    for y in (-0.18, 0.0, 0.18):
        b.add_box((0, y, 0.49), (1.74, 0.155, 0.055), mat=0, uv_scale=1.7)
    # back posts, slightly tilted
    for x in (-0.78, 0.78):
        b.add_box((x, 0.235, 0.79), (0.09, 0.09, 0.64),
                  rotation=(-0.10, 0, 0), mat=1, uv_scale=1.2)
    # back slats
    for z in (0.80, 0.98):
        b.add_box((0, 0.285, z), (1.72, 0.055, 0.15),
                  rotation=(-0.10, 0, 0), mat=0, uv_scale=1.6)
    # armrests and front supports
    for x in (-0.86, 0.86):
        b.add_box((x, 0.02, 0.72), (0.08, 0.52, 0.07), mat=1, uv_scale=1.3)
        b.add_box((x, -0.20, 0.60), (0.07, 0.07, 0.24), mat=1, uv_scale=1.0)
    # iron nails at the visible joints
    for x in (-0.78, 0.78):
        for y, z in ((-0.20, 0.42), (0.235, 0.70), (0.235, 0.92)):
            b.add_sphere((x - 0.05, y - 0.055, z), 0.018, mat=2,
                         subdiv=1, smooth=True)
    return b


def build_fence(M: dict, seed: int = 904) -> Builder:
    b = Builder("G3_Prop_Fence_01", [M["wood_dark"], M["wood_planks"]], smooth=False)
    for x in (-1.3, 0.0, 1.3):
        b.add_box((x, 0, 0.58), (0.13, 0.13, 1.16), rotation=(0, 0, 0.03), mat=0, uv_scale=1.2)
    b.add_box((0, 0, 0.46), (2.7, 0.08, 0.13), mat=1, uv_scale=1.8)
    b.add_box((0, 0, 0.90), (2.7, 0.08, 0.13), mat=1, uv_scale=1.8)
    return b


def build_standing_stone(M: dict, seed: int = 905) -> Builder:
    b = Builder("G3_Prop_StandingStone_01", [M["rock"], M["moss"], M["crystal"]],
                smooth=False)
    rng = random.Random(seed)
    b.add_rock((0, 0, 0), (0.45, 0.32, 1.35), seed=seed, subdiv=3,
               mat=0, moss_mat=1, moss=True, uv_scale=0.3)
    for i in range(4):
        a = math.tau * i / 4 + rng.uniform(-0.2, 0.2)
        b.add_rock((math.cos(a) * 0.42, math.sin(a) * 0.42, 0),
                   (rng.uniform(0.12, 0.20), rng.uniform(0.10, 0.18),
                    rng.uniform(0.08, 0.14)),
                   seed=seed + 10 + i, subdiv=2, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.3)
    # faint rune marks on the front face
    for i, z in enumerate((0.55, 0.70, 0.85)):
        b.add_box((rng.uniform(-0.07, 0.07), -0.19, z), (0.022, 0.012, 0.14),
                  rotation=(0, 0, rng.uniform(-0.25, 0.25)), mat=2, uv_scale=1.0)
    return b


def build_ruin_pillar(M: dict, seed: int = 906) -> Builder:
    b = Builder("G3_Prop_RuinPillar_01", [M["stone"], M["moss"], M["rock"]],
                smooth=True)
    rng = random.Random(seed)
    b.add_box((0, 0, 0.18), (1.05, 1.05, 0.36), mat=0, uv_scale=1.2)
    b.add_tube([Vector((0, 0, 0.36)), Vector((0, 0, 1.6)), Vector((0, 0, 2.92))],
               [0.39, 0.37, 0.33], sides=10, mat=0, uv_scale=2.2,
               noise_amt=0.015, seed=seed)
    b.add_box((0, 0, 3.05), (0.92, 0.92, 0.24), mat=0, uv_scale=1.2)
    b.add_rock((0, 0, 3.12), (0.52, 0.50, 0.32), seed=seed + 5, subdiv=2,
               mat=2, moss_mat=1, moss=True, uv_scale=0.3)
    for i in range(5):
        a = math.tau * i / 5
        b.add_sphere((math.cos(a) * 0.43, math.sin(a) * 0.43, 0.12),
                     rng.uniform(0.05, 0.09), mat=1, subdiv=1,
                     scale=(1.4, 1.0, 0.35), smooth=True)
    return b


def build_gravestone(M: dict, seed: int = 907) -> Builder:
    b = Builder("G3_Prop_Gravestone_01", [M["stone"], M["moss"], M["iron"]],
                smooth=False)
    rng = random.Random(seed)
    b.add_box((0, 0, 0.10), (0.95, 0.55, 0.20), mat=0, uv_scale=1.3)
    b.add_box((0, 0, 0.64), (0.72, 0.17, 0.98), rotation=(0.06, 0, 0.03),
              mat=0, uv_scale=1.5)
    b.add_box((0, -0.10, 0.76), (0.055, 0.02, 0.38), rotation=(0.06, 0, 0.0),
              mat=2, uv_scale=1.0)
    b.add_box((0, -0.10, 0.86), (0.30, 0.02, 0.055), rotation=(0.06, 0, 0.0),
              mat=2, uv_scale=1.0)
    for i in range(4):
        a = math.tau * i / 4
        b.add_sphere((math.cos(a) * 0.38, math.sin(a) * 0.22, 0.23),
                     rng.uniform(0.04, 0.08), mat=1, subdiv=1,
                     scale=(1.2, 1.0, 0.4), smooth=True)
    return b


def build_ore_vein(M: dict, seed: int = 908) -> Builder:
    b = Builder("G3_Prop_OreVein_01", [M["rock"], M["moss"], M["crystal"]],
                smooth=False)
    rng = random.Random(seed)
    b.add_rock((0, 0, 0), (1.55, 1.20, 1.10), seed=seed, subdiv=3,
               mat=0, moss_mat=1, moss=True, uv_scale=0.32)
    b.add_rock((0.9, 0.4, 0), (0.55, 0.5, 0.45), seed=seed + 2, subdiv=2,
               mat=0, moss_mat=1, moss=True, uv_scale=0.32)
    for i in range(7):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(0.15, 0.62)
        x, y = math.cos(a) * d, math.sin(a) * d
        z = rng.uniform(0.55, 0.95)
        base = Vector((x, y, z))
        tip = base + Vector((math.cos(a) * rng.uniform(0.06, 0.18),
                             math.sin(a) * rng.uniform(0.06, 0.18),
                             rng.uniform(0.22, 0.48)))
        b.add_cone(base, tip, rng.uniform(0.05, 0.10), sides=5, mat=2)
    return b


def build_tent(M: dict, seed: int = 910) -> Builder:
    b = Builder("G3_Prop_Tent_01", [M["canvas"], M["wood_dark"],
                                    M["wood_planks"], M["iron"]], smooth=True)
    rng = random.Random(seed)
    # ridge pole
    b.add_tube([Vector((-1.35, 0, 1.36)), Vector((1.35, 0, 1.36))],
               [0.045, 0.045], sides=6, mat=1, uv_scale=1.0, noise_amt=0.02, seed=seed)
    # A-frame poles
    for x in (-1.2, 1.2):
        for side in (-1, 1):
            b.add_tube([Vector((x, side * 1.02, 0.02)), Vector((x, 0, 1.38))],
                       [0.035, 0.028], sides=5, mat=1, uv_scale=0.8,
                       noise_amt=0.03, seed=seed + int(x * 10) + side)
    # canvas panels
    for side in (-1, 1):
        verts = [Vector((-1.42, side * 0.02, 1.34)), Vector((1.42, side * 0.02, 1.34)),
                 Vector((1.42, side * 1.06, 0.04)), Vector((-1.42, side * 1.06, 0.04))]
        b.add(verts, [(0, 1, 2, 3)], mat=0, uvs=[(0, 1), (1, 1), (1, 0), (0, 0)])
    # back triangle
    b.add([Vector((-1.40, 0, 1.34)), Vector((-1.40, -1.04, 0.03)),
           Vector((-1.40, 1.04, 0.03))], [(0, 1, 2)], mat=0,
          uvs=[(0, 1), (1, 0), (1, 1)])
    # stakes and ropes
    for x in (-1.30, 1.30):
        for side in (-1, 1):
            b.add_cone((x, side * 1.0, 0), (x, side * 1.0, 0.18),
                       0.026, sides=4, mat=1)
            b.add_tube([Vector((x, 0, 1.34)), Vector((x, side * 1.0, 0.05))],
                       [0.007, 0.007], sides=3, mat=3, uv_scale=0.4, noise_amt=0.0)
    # bedroll inside
    b.add_tube([Vector((-0.85, -0.42, 0.12)), Vector((-0.85, 0.38, 0.12)),
                Vector((0.18, 0.38, 0.12)), Vector((0.18, -0.42, 0.12))],
               [0.115, 0.115, 0.115, 0.115], sides=8, mat=0,
               uv_scale=0.5, noise_amt=0.03, seed=seed + 20)
    return b


def build_cart(M: dict, seed: int = 911) -> Builder:
    b = Builder("G3_Prop_Cart_01", [M["wood_planks"], M["wood_dark"],
                                    M["iron"]], smooth=True)
    # bed and rails
    b.add_box((0, 0, 0.55), (1.70, 1.00, 0.16), mat=0, uv_scale=1.5)
    for side in (-1, 1):
        b.add_box((0, side * 0.50, 0.72), (1.70, 0.08, 0.24), mat=1, uv_scale=1.4)
    for x in (-0.85, 0.85):
        b.add_box((x, 0, 0.717), (0.08, 1.02, 0.24), mat=1, uv_scale=1.4)
    # four wheels with hubs and spokes
    for x in (-0.55, 0.55):
        for side in (-1, 1):
            y = side * 0.56
            b.add_tube([Vector((x, y, 0.45)), Vector((x, y + side * 0.08, 0.45))],
                       [0.42, 0.42], sides=12, mat=1, cap=True,
                       uv_scale=1.0, noise_amt=0.0)
            b.add_tube([Vector((x, y + side * 0.08, 0.45)),
                        Vector((x, y + side * 0.15, 0.45))],
                       [0.08, 0.08], sides=8, mat=2, cap=True,
                       uv_scale=0.5, noise_amt=0.0)
            for k in range(6):
                a = k * math.pi / 3
                p0 = Vector((x, y + side * 0.04, 0.45))
                p1 = Vector((x + math.cos(a) * 0.37, y + side * 0.04,
                             0.45 + math.sin(a) * 0.37))
                b.add_tube([p0, p1], [0.022, 0.016], sides=4, mat=1,
                           uv_scale=0.5, noise_amt=0.0)
    # axles
    for x in (-0.55, 0.55):
        b.add_tube([Vector((x, -0.64, 0.45)), Vector((x, 0.64, 0.45))],
                   [0.04, 0.04], sides=6, mat=2, uv_scale=1.0, noise_amt=0.0)
    # handles
    for side in (-1, 1):
        b.add_tube([Vector((0.80, side * 0.35, 0.52)),
                    Vector((1.85, side * 0.35, 0.62))],
                   [0.045, 0.032], sides=5, mat=1, uv_scale=0.8,
                   noise_amt=0.03, seed=seed + side)
    # back support legs
    for side in (-1, 1):
        b.add_box((-0.72, side * 0.34, 0.30), (0.08, 0.08, 0.55),
                  rotation=(0, 0, side * 0.18), mat=1, uv_scale=1.0)
    return b


def build_well(M: dict, seed: int = 912) -> Builder:
    b = Builder("G3_Prop_Well_01", [M["stone"], M["wood_dark"], M["wood_planks"],
                                    M["thatch"], M["iron"], "G3_ENV_Water",
                                    M["leather"], M["moss"]], smooth=True)
    rng = random.Random(seed)
    # heavy octagonal-ish stone ring and rim
    for i in range(10):
        a = i * math.tau / 10
        b.add_box((math.cos(a) * 0.88, math.sin(a) * 0.88, 0.39),
                  (0.42, 0.36, 0.78), rotation=(0, 0, a + math.pi / 2),
                  mat=0, uv_scale=1.2)
        b.add_box((math.cos(a) * 0.88, math.sin(a) * 0.88, 0.80),
                  (0.50, 0.16, 0.10), rotation=(0, 0, a + math.pi / 2),
                  mat=0, uv_scale=1.3)
    # water and moss
    b.add_tube([Vector((0, 0, 0.14)), Vector((0, 0, 0.16))],
               [0.66, 0.66], sides=18, mat=5, cap=True, uv_scale=0.5, noise_amt=0.0)
    for i in range(8):
        a = rng.uniform(0, math.tau)
        b.add_sphere((math.cos(a) * 0.88, math.sin(a) * 0.88, rng.uniform(0.82, 0.9)),
                     rng.uniform(0.06, 0.12), mat=7, subdiv=1,
                     scale=(1.3, 1.0, 0.35), smooth=True)
    # heavy posts with braces
    for side in (-1, 1):
        b.add_box((side * 1.02, 0, 1.15), (0.16, 0.16, 2.30),
                  rotation=(0, 0, 0.03), mat=1, uv_scale=1.2)
        b.add_tube([Vector((side * 1.02, 0, 1.62)),
                    Vector((side * 0.58, 0, 2.28))],
                   [0.045, 0.035], sides=4, mat=1, uv_scale=0.8, noise_amt=0.02,
                   seed=seed + side)
    # crossbeam and roof
    b.add_tube([Vector((-1.12, 0, 2.20)), Vector((1.12, 0, 2.20))],
               [0.065, 0.065], sides=6, mat=1, uv_scale=1.0,
               noise_amt=0.02, seed=seed + 1)
    for side in (-1, 1):
        b.add_box((0, side * 0.453, 2.45), (2.55, 1.30, 0.08),
                  rotation=(-side * 0.80, 0, 0), mat=3, uv_scale=1.5)
    b.add_box((0, 0, 2.92), (2.60, 0.34, 0.12), rotation=(0, 0, 0),
              mat=3, uv_scale=1.4)
    # triangular gable ends
    for x in (-1.02, 1.02):
        b.add([(x, -0.90, 1.99), (x, 0.90, 1.99), (x, 0.0, 2.92)],
              [(0, 1, 2)], mat=1, uvs=[(0, 0), (1, 0), (0.5, 1)])
    b.add_tube([Vector((-1.28, 0, 2.89)), Vector((1.28, 0, 2.89))],
               [0.045, 0.045], sides=5, mat=1, uv_scale=1.0,
               noise_amt=0.02, seed=seed + 2)
    # windlass, crank and rope
    b.add_tube([Vector((-0.96, 0, 1.84)), Vector((0.96, 0, 1.84))],
               [0.13, 0.13], sides=10, mat=2, uv_scale=0.7,
               noise_amt=0.015, seed=seed + 3)
    for side in (-1, 1):
        b.add_tube([Vector((side * 0.96, 0, 1.84)),
                    Vector((side * 1.01, 0, 1.84))],
                   [0.16, 0.16], sides=10, mat=1, cap=True,
                   uv_scale=0.5, noise_amt=0.0)
    b.add_tube([Vector((1.0, 0, 1.84)), Vector((1.28, 0, 1.84))],
               [0.030, 0.030], sides=5, mat=1, uv_scale=0.5, noise_amt=0.0)
    b.add_tube([Vector((1.28, 0, 1.84)), Vector((1.28, 0, 1.61))],
               [0.027, 0.027], sides=5, mat=1, uv_scale=0.5, noise_amt=0.0)
    for x in (-0.25, 0.20):
        pts = [Vector((x, math.cos(a) * 0.145, 1.84 + math.sin(a) * 0.145))
               for a in [i * math.tau / 10 for i in range(11)]]
        b.add_tube(pts, [0.012] * len(pts), sides=4, mat=6, cap=True,
                   uv_scale=0.4, noise_amt=0.0, seed=seed + int(x * 10))
    b.add_tube([Vector((0.0, 0, 1.73)), Vector((0.0, 0, 0.98))],
               [0.008, 0.008], sides=3, mat=6, uv_scale=0.4, noise_amt=0.0)
    # hanging bucket with iron hoops and handle
    b.add_tube([Vector((0, 0, 0.78)), Vector((0, 0, 1.00))],
               [0.14, 0.125], sides=10, mat=2, cap=True,
               uv_scale=0.5, noise_amt=0.0)
    for z in (0.82, 0.96):
        b.add_tube([Vector((0, 0, z)), Vector((0, 0, z + 0.018))],
                   [0.142, 0.142], sides=10, mat=4, cap=False,
                   uv_scale=0.4, noise_amt=0.0)
    handle_pts = [Vector((math.cos(a) * 0.13, 0, 1.0 + math.sin(a) * 0.13))
                  for a in [i * math.pi / 8 for i in range(9)]]
    b.add_tube(handle_pts, [0.012] * len(handle_pts), sides=4, mat=4,
               cap=True, uv_scale=0.4, noise_amt=0.0, seed=seed + 10)
    return b


def build_stove(M: dict, seed: int = 913) -> Builder:
    """Cast-iron potbelly stove ("burzhuyka") with a firebox and chimney."""
    b = Builder("G3_Prop_Stove_01",
                [M["iron_dark"], M["iron"], M["ember"], M["stone"]],
                smooth=False)
    # stone hearth slab and four cast-iron legs
    b.add_box((0, 0, 0.035), (0.98, 0.82, 0.07), mat=3, uv_scale=1.4)
    for x in (-0.28, 0.28):
        for y in (-0.22, 0.22):
            b.add_box((x, y, 0.20), (0.055, 0.055, 0.26), mat=0, uv_scale=1.0)
            b.add_box((x, y, 0.08), (0.11, 0.11, 0.03), mat=1, uv_scale=0.8)
    # ash drum
    b.add_tube([(0, 0, 0.32), (0, 0, 0.46)], [0.31, 0.33], sides=16,
               mat=0, cap=True, uv_scale=0.8, noise_amt=0.0)
    b.add_tube([(0, 0, 0.33), (0, 0, 0.37)], [0.345, 0.345], sides=16,
               mat=1, cap=False, uv_scale=0.6, noise_amt=0.0)
    # potbelly body
    b.add_tube([(0, 0, 0.44), (0, 0, 0.56), (0, 0, 0.72), (0, 0, 0.90),
                (0, 0, 1.07), (0, 0, 1.19)],
               [0.29, 0.34, 0.38, 0.37, 0.33, 0.29], sides=16,
               mat=0, cap=True, uv_scale=0.9, noise_amt=0.006, seed=seed)
    for z, r in ((0.52, 0.35), (0.78, 0.395), (1.04, 0.34)):
        b.add_tube([(0, 0, z), (0, 0, z + 0.035)], [r, r], sides=16,
                   mat=1, cap=False, uv_scale=0.6, noise_amt=0.0)
    b.add_tube([(0, 0, 1.18), (0, 0, 1.23)], [0.30, 0.32], sides=16,
               mat=0, cap=False, uv_scale=0.6, noise_amt=0.0)
    # top cooking plate, rim and lid
    b.add_tube([(0, 0, 1.22), (0, 0, 1.28)], [0.35, 0.35], sides=16,
               mat=0, cap=True, uv_scale=0.7, noise_amt=0.0)
    b.add_tube([(0, 0, 1.28), (0, 0, 1.31)], [0.37, 0.37], sides=16,
               mat=1, cap=False, uv_scale=0.6, noise_amt=0.0)
    b.add_tube([(0, 0, 1.29), (0, 0, 1.315)], [0.19, 0.19], sides=16,
               mat=1, cap=True, uv_scale=0.6, noise_amt=0.0)
    b.add_tube([(0, 0, 1.315), (0, 0, 1.345)], [0.045, 0.045], sides=8,
               mat=0, cap=True, uv_scale=0.5, noise_amt=0.0)
    b.add_box((0, -0.02, 1.33), (0.16, 0.035, 0.035), mat=1, uv_scale=0.8)
    # chimney pipe with collars and damper
    b.add_tube([(0, 0, 1.30), (0, 0, 2.14)], [0.105, 0.095], sides=12,
               mat=0, cap=True, uv_scale=1.0, noise_amt=0.004, seed=seed + 1)
    for z in (1.36, 1.90):
        b.add_tube([(0, 0, z), (0, 0, z + 0.045)], [0.13, 0.13], sides=12,
                   mat=1, cap=False, uv_scale=0.6, noise_amt=0.0)
    b.add_tube([(0.07, 0, 1.60), (0.23, 0, 1.64)], [0.018, 0.018], sides=6,
               mat=1, cap=True, uv_scale=0.5, noise_amt=0.0)
    b.add_sphere((0.24, 0, 1.645), 0.035, mat=0, subdiv=1, smooth=True)
    # firebox door with a glowing grate and iron fittings
    b.add_box((0, -0.365, 0.77), (0.40, 0.075, 0.44), mat=0, uv_scale=0.9)
    b.add_box((0, -0.410, 0.77), (0.32, 0.035, 0.36), mat=1, uv_scale=0.8)
    b.add_box((0, -0.432, 0.75), (0.19, 0.015, 0.18), mat=2, uv_scale=0.8)
    for z in (0.69, 0.81):
        b.add_box((0, -0.444, z), (0.21, 0.018, 0.020), mat=0, uv_scale=0.6)
    b.add_box((0, -0.444, 0.75), (0.018, 0.018, 0.22), mat=0, uv_scale=0.6)
    for z in (0.62, 0.92):
        b.add_box((-0.215, -0.400, z), (0.075, 0.035, 0.09), mat=1,
                  uv_scale=0.7)
    b.add_box((0.225, -0.405, 0.77), (0.06, 0.035, 0.05), mat=1, uv_scale=0.7)
    b.add_tube([(0.245, -0.425, 0.77), (0.245, -0.470, 0.77)],
               [0.035, 0.030], sides=8, mat=0, cap=True, uv_scale=0.5,
               noise_amt=0.0)
    # ash door and lip
    b.add_box((0, -0.305, 0.42), (0.29, 0.065, 0.17), mat=0, uv_scale=0.8)
    b.add_box((0, -0.342, 0.42), (0.22, 0.025, 0.11), mat=1, uv_scale=0.7)
    b.add_box((0.11, -0.345, 0.42), (0.045, 0.025, 0.035), mat=1,
              uv_scale=0.6)
    b.add_box((0, -0.40, 0.31), (0.56, 0.10, 0.035), mat=0, uv_scale=0.8)
    # side handles
    for side in (-1, 1):
        x = side * 0.37
        b.add_tube([(x, -0.10, 0.99), (x + side * 0.07, -0.10, 0.99),
                    (x + side * 0.07, 0.10, 0.99), (x, 0.10, 0.99)],
                   [0.020, 0.020, 0.020, 0.020], sides=6, mat=1, cap=True,
                   uv_scale=0.5, noise_amt=0.0)
    # small iron kettle on the hot plate
    b.add_sphere((0.08, 0.04, 1.38), 0.13, mat=0, subdiv=2,
                 scale=(1.0, 0.82, 0.78), smooth=True)
    b.add_tube([(0.08, 0.04, 1.43), (0.08, 0.04, 1.50)], [0.075, 0.055],
               sides=10, mat=0, cap=True, uv_scale=0.5, noise_amt=0.0)
    b.add_tube([(0.18, 0.02, 1.40), (0.31, 0.02, 1.47)], [0.025, 0.018],
               sides=6, mat=0, cap=True, uv_scale=0.5, noise_amt=0.0)
    handle_pts = [Vector((0.08 + math.cos(a) * 0.075,
                          0.04 + math.sin(a) * 0.075, 1.50 + math.sin(a) * 0.04))
                  for a in [i * math.pi / 8 for i in range(9)]]
    b.add_tube(handle_pts, [0.012] * len(handle_pts), sides=4, mat=1,
               cap=True, uv_scale=0.4, noise_amt=0.0, seed=seed + 2)
    return b


def build_chest(M: dict, seed: int = 914) -> Builder:
    b = Builder("G3_Prop_Chest_01", [M["wood_planks"], M["wood_dark"],
                                     M["iron"], M["oven_interior"]], smooth=False)
    # body and feet
    b.add_box((0, 0, 0.235), (0.90, 0.55, 0.45), mat=0, uv_scale=1.5)
    for x in (-0.36, 0.36):
        for y in (-0.18, 0.18):
            b.add_box((x, y, 0.035), (0.10, 0.10, 0.07), mat=1, uv_scale=1.0)
    # curved lid: half-cylinder along X
    arc = []
    for j in range(9):
        a = math.pi * j / 8
        arc.append((math.cos(a) * 0.28, 0.45 + math.sin(a) * 0.28))
    left = [(-0.455, y, z) for y, z in arc]
    right = [(0.455, y, z) for y, z in arc]
    verts = left + right
    faces = []
    for j in range(8):
        faces.append((j, j + 1, 9 + j + 1, 9 + j))
    faces.append(tuple(range(8, -1, -1)))
    faces.append(tuple(9 + j for j in range(9)))
    b.add(verts, faces, 0)
    # iron bands over the lid and body
    for x in (-0.28, 0.28):
        pts = [(x, math.cos(math.pi * j / 8) * 0.287,
                0.45 + math.sin(math.pi * j / 8) * 0.287) for j in range(9)]
        b.add_tube([Vector(p) for p in pts], [0.022] * 9, sides=4, mat=2,
                   cap=True, uv_scale=0.4, noise_amt=0.0)
        b.add_box((x, -0.285, 0.235), (0.045, 0.03, 0.47), mat=2, uv_scale=0.8)
    # lock plate, keyhole, hinges and side handles
    b.add_box((0, -0.292, 0.38), (0.14, 0.035, 0.17), mat=2, uv_scale=1.0)
    b.add_sphere((0, -0.312, 0.38), 0.018, mat=3, subdiv=1, smooth=True)
    for x in (-0.30, 0.30):
        b.add_box((x, 0.282, 0.48), (0.08, 0.025, 0.12), mat=2, uv_scale=0.8)
    for x in (-0.465, 0.465):
        pts = [Vector((x, math.cos(a) * 0.065, 0.30 + math.sin(a) * 0.065))
               for a in [i * math.tau / 10 for i in range(10)]]
        b.add_tube(pts, [0.012] * 10, sides=4, mat=2, cap=True,
                   uv_scale=0.4, noise_amt=0.0)
    return b


def build_bridge(M: dict, seed: int = 915) -> Builder:
    b = Builder("G3_Prop_Bridge_01", [M["wood_planks"], M["wood_dark"],
                                      M["stone"], M["iron"]], smooth=False)
    # stone abutments
    for x in (-1.85, 1.85):
        b.add_box((x, 0, 0.18), (0.60, 1.70, 0.36), mat=2, uv_scale=1.3)
    # long side beams
    for y in (-0.65, 0.65):
        b.add_box((0, y, 0.37), (4.05, 0.16, 0.22), mat=1, uv_scale=1.8)
    # arched deck planks
    for i in range(13):
        x = -1.8 + i * 0.30
        z = 0.46 + 0.07 * (1.0 - (x / 1.9) ** 2)
        b.add_box((x, 0, z), (0.15, 1.50, 0.06), mat=0, uv_scale=1.4)
    # posts, handrails and corner braces
    for x in (-1.85, 1.85):
        for y in (-0.65, 0.65):
            b.add_box((x, y, 0.92), (0.12, 0.12, 0.96), mat=1, uv_scale=1.1)
            b.add_box((x + (-0.18 if x < 0 else 0.18), y, 0.72),
                      (0.10, 0.10, 0.62), rotation=(0, 0.55 if x < 0 else -0.55, 0),
                      mat=1, uv_scale=0.9)
    for y in (-0.65, 0.65):
        b.add_box((0, y, 1.38), (4.05, 0.09, 0.09), mat=1, uv_scale=1.8)
    # support blocks under the deck
    for x in (-1.4, 1.4):
        b.add_box((x, 0, 0.20), (0.20, 1.50, 0.16), mat=1, uv_scale=1.2)
    return b


def build_crate(M: dict, seed: int = 916) -> Builder:
    b = Builder("G3_Prop_Crate_01", [M["wood_planks"], M["wood_dark"],
                                     M["iron"]], smooth=False)
    b.add_box((0, 0, 0.33), (0.80, 0.60, 0.60), mat=0, uv_scale=1.5)
    for x in (-0.37, 0.37):
        for y in (-0.28, 0.28):
            b.add_box((x, y, 0.34), (0.07, 0.07, 0.66), mat=1, uv_scale=1.0)
    for y in (-0.30, 0.30):
        for z in (0.035, 0.625):
            b.add_box((0, y, z), (0.82, 0.07, 0.07), mat=1, uv_scale=1.3)
    for x in (-0.39, 0.39):
        for z in (0.032, 0.628):
            b.add_box((x, 0, z), (0.07, 0.62, 0.07), mat=1, uv_scale=1.3)
    for x in (-0.39, 0.39):
        for y in (-0.30, 0.30):
            for z in (0.035, 0.625):
                b.add_box((x, y, z), (0.10, 0.10, 0.03), mat=2, uv_scale=0.8)
    return b


def build_barrel(M: dict, seed: int = 917) -> Builder:
    b = Builder("G3_Prop_Barrel_01", [M["wood_planks"], M["wood_dark"],
                                      M["iron"]], smooth=True)
    b.add_tube([Vector((0, 0, 0.02)), Vector((0, 0, 0.15)),
                Vector((0, 0, 0.45)), Vector((0, 0, 0.75)),
                Vector((0, 0, 0.88))],
               [0.26, 0.31, 0.36, 0.31, 0.26], sides=12, mat=0,
               uv_scale=0.9, noise_amt=0.02, seed=seed)
    for z, r in ((0.025, 0.25), (0.875, 0.25)):
        b.add_tube([Vector((0, 0, z)), Vector((0, 0, z + 0.02))],
                   [r, r], sides=12, mat=1, cap=True, uv_scale=0.5, noise_amt=0.0)
    for z, r in ((0.12, 0.315), (0.45, 0.365), (0.78, 0.315)):
        pts = [Vector((math.cos(a) * (r + 0.005), math.sin(a) * (r + 0.005), z))
               for a in [i * math.tau / 12 for i in range(13)]]
        b.add_tube(pts, [0.018] * len(pts), sides=4, mat=2, cap=True,
                   uv_scale=0.4, noise_amt=0.0, seed=seed + int(z * 10))
    b.add_tube([Vector((0.34, 0, 0.45)), Vector((0.40, 0, 0.45))],
               [0.04, 0.04], sides=6, mat=2, cap=True, uv_scale=0.4, noise_amt=0.0)
    return b


def build_haystack(M: dict, seed: int = 918) -> Builder:
    b = Builder("G3_Prop_Haystack_01", [M["hay"], M["wood_dark"]], smooth=True)
    rng = random.Random(seed)
    b.add_sphere((0, 0, 0.55), 0.85, mat=0, subdiv=3,
                 scale=(1.0, 1.0, 0.80), smooth=True)
    b.add_sphere((0, 0, 0.98), 0.68, mat=0, subdiv=3,
                 scale=(1.0, 1.0, 0.85), smooth=True)
    b.add_sphere((0, 0, 1.30), 0.46, mat=0, subdiv=2,
                 scale=(1.0, 1.0, 0.95), smooth=True)
    b.add_tube([Vector((0, 0, 0)), Vector((0, 0, 1.95))],
               [0.04, 0.035], sides=5, mat=1, uv_scale=0.8,
               noise_amt=0.02, seed=seed)
    # stray straws around the base
    for i in range(8):
        a = rng.uniform(0, math.tau)
        p = Vector((math.cos(a) * 0.72, math.sin(a) * 0.72, 0.10))
        b.add_cone(p, p + Vector((math.cos(a) * 0.25, math.sin(a) * 0.25, 0.18)),
                   0.012, sides=3, mat=0)
    return b


def build_stone_wall(M: dict, seed: int = 919) -> Builder:
    b = Builder("G3_Prop_StoneWall_01", [M["stone"], M["moss"]], smooth=False)
    rng = random.Random(seed)
    for row in range(3):
        z = 0.12 + row * 0.24
        offset = 0.25 if row % 2 else 0.0
        for i in range(6):
            x = -1.25 + i * 0.50 + offset
            b.add_box((x, 0, z), (0.46, 0.52, 0.22),
                      rotation=(0, 0, rng.uniform(-0.05, 0.05)),
                      mat=0, uv_scale=1.2)
    for i in range(5):
        x = -1.10 + i * 0.55
        b.add_box((x, 0, 0.84), (0.50, 0.46, 0.18),
                  rotation=(0, 0, rng.uniform(-0.04, 0.04)),
                  mat=0, uv_scale=1.2)
    for i in range(9):
        x = rng.uniform(-1.4, 1.4)
        y = rng.uniform(-0.22, 0.22)
        b.add_sphere((x, y, rng.uniform(0.30, 0.88)),
                     rng.uniform(0.05, 0.10), mat=1, subdiv=1,
                     scale=(1.3, 1.0, 0.3), smooth=True)
    return b


# ---------------------------------------------------------------------------
# arrows and quiver
# ---------------------------------------------------------------------------

def _add_arrow_geometry(b: Builder, M: dict, length: float = 0.92,
                        shaft_r: float = 0.006, head: str = "hunting",
                        fletch_mat: int = 2, origin=(0, 0, 0.035)):
    o = Vector(origin)
    y0, y1 = -length * 0.5, length * 0.5
    b.add_tube([o + Vector((0, y0, 0)), o + Vector((0, y1, 0))],
               [shaft_r, shaft_r], sides=6, mat=0, cap=True,
               uv_scale=0.7, noise_amt=0.0)
    # nock
    b.add_tube([o + Vector((0, y0 - 0.005, 0)), o + Vector((0, y0 + 0.02, 0))],
               [shaft_r * 1.35, shaft_r * 1.35], sides=6, mat=0,
               cap=True, uv_scale=0.4, noise_amt=0.0)

    if head == "war":
        # flat broadhead blade in the YZ plane
        blade = [
            (0.0, y1 - 0.01, 0.0),
            (0.0, y1 + 0.035, -0.055),
            (0.0, y1 + 0.16, 0.0),
            (0.0, y1 + 0.035, 0.055),
        ]
        for xoff in (-0.003, 0.003):
            verts = [o + Vector((xoff, y, z)) for y, z in ((p[1], p[2]) for p in blade)]
            b.add(verts, [(0, 1, 2, 3)], mat=1, uvs=[(0.1, 0.5), (0.4, 0.0), (1.0, 0.5), (0.4, 1.0)])
        # side faces to close the blade
        for i in range(4):
            j = (i + 1) % 4
            p0 = blade[i]
            p1 = blade[j]
            verts = [o + Vector((-0.003, p0[1], p0[2])), o + Vector((0.003, p0[1], p0[2])),
                     o + Vector((0.003, p1[1], p1[2])), o + Vector((-0.003, p1[1], p1[2]))]
            b.add(verts, [(0, 1, 2, 3)], mat=1, uvs=[(0, 0), (0, 1), (1, 1), (1, 0)])
    else:
        b.add_cone(o + Vector((0, y1, 0)), o + Vector((0, y1 + 0.10, 0)),
                   0.019 if head == "hunting" else 0.026, sides=6, mat=1)
        if head == "fire":
            b.add_sphere(o + Vector((0, y1 + 0.075, 0)), 0.030, mat=4,
                         subdiv=2, smooth=True)

    # three feather vanes
    for i in range(3):
        angle = i * math.tau / 3 + 0.35
        rot = Matrix.Rotation(angle, 4, "Y")
        # broad trailing edge at the nock, tapering toward the head:
        # this is the correct direction for arrow fletching.
        pts = [
            (y0 + 0.030, 0.0),
            (y0 + 0.055, 0.062),
            (y0 + 0.225, 0.050),
            (y0 + 0.335, 0.012),
            (y0 + 0.335, 0.0),
            (y0 + 0.225, -0.012),
            (y0 + 0.055, -0.018),
        ]
        verts = [o + rot @ Vector((0, y, z)) for y, z in pts]
        b.add(verts, [(0, 1, 2, 3, 4, 5, 6)], mat=fletch_mat,
              uvs=[(0, 0.5), (0.06, 1), (0.72, 0.85), (1, 0.55),
                   (1, 0.5), (0.72, 0.15), (0.06, 0)])


def build_arrow_hunting(M: dict, seed: int = 1001) -> Builder:
    b = Builder("G3_Arrow_Hunting_01", [M["wood_dark"], M["iron"],
                                        M["feather_dark"], M["feather_light"],
                                        M["ember"]], smooth=True)
    _add_arrow_geometry(b, M, 0.94, 0.006, "hunting", 2)
    return b


def build_arrow_war(M: dict, seed: int = 1002) -> Builder:
    b = Builder("G3_Arrow_War_01", [M["wood_dark"], M["iron"],
                                    M["feather_dark"], M["feather_light"],
                                    M["ember"]], smooth=True)
    _add_arrow_geometry(b, M, 1.02, 0.008, "war", 3)
    return b


def build_arrow_fire(M: dict, seed: int = 1003) -> Builder:
    b = Builder("G3_Arrow_Fire_01", [M["wood_dark"], M["iron"],
                                     M["feather_dark"], M["feather_light"],
                                     M["ember"]], smooth=True)
    _add_arrow_geometry(b, M, 0.96, 0.007, "fire", 2)
    return b


def build_quiver(M: dict, seed: int = 1004) -> Builder:
    b = Builder("G3_Quiver_01", [M["leather"], M["wood_dark"], M["iron"],
                                 M["feather_dark"], M["feather_light"],
                                 M["ember"]], smooth=True)
    # body
    b.add_tube([Vector((0, 0, 0.04)), Vector((0, 0, 0.38)), Vector((0, 0, 0.72))],
               [0.145, 0.150, 0.135], sides=10, mat=0, cap=True,
               uv_scale=0.8, noise_amt=0.02, seed=seed)
    # rims
    for z, r in ((0.06, 0.150), (0.70, 0.140)):
        b.add_tube([Vector((0, 0, z - 0.015)), Vector((0, 0, z + 0.015))],
                   [r, r], sides=10, mat=0, cap=False, uv_scale=0.4, noise_amt=0.0)
    # strap loop
    for z in (0.24, 0.54):
        pts = [Vector((math.cos(a) * 0.155, math.sin(a) * 0.155, z)) for a in
               [i * math.tau / 10 for i in range(11)]]
        b.add_tube(pts, [0.014] * len(pts), sides=4, mat=0, cap=True,
                   uv_scale=0.5, noise_amt=0.0, seed=seed + int(z * 10))
    # three arrows standing in the quiver, heads down
    for i, (x, y, tilt) in enumerate(((-0.055, -0.025, -0.16), (0.055, -0.02, 0.12),
                                      (0.0, 0.055, 0.02))):
        ab = Builder("arrow_tmp", [M["wood_dark"], M["iron"], M["feather_dark"],
                                   M["feather_light"], M["ember"]], smooth=True)
        _add_arrow_geometry(ab, M, 0.98, 0.006, "hunting", 2, origin=(0, 0, 0))
        mat_rot = Matrix.Rotation(-math.pi / 2 + tilt, 4, "X")
        ab.transform(Matrix.Translation((x, y, 1.02)) @ mat_rot)
        b.merge(ab)
    # closure flap and buckle
    b.add_box((0, -0.13, 0.68), (0.20, 0.03, 0.16), mat=0, uv_scale=1.0)
    b.add_sphere((0, -0.15, 0.66), 0.022, mat=2, subdiv=1, smooth=True)
    return b
