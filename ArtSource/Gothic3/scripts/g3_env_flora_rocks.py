"""Procedural Gothic 3-inspired environment assets.

Every function returns a Builder.  Geometry is authored in metres, +Z up,
front is -Y, and each asset's origin is at the centre of its base.
"""
from __future__ import annotations

import math
import random

from mathutils import Euler, Matrix, Vector

from g3_env_common import Builder


# ---------------------------------------------------------------------------
# helpers
# ---------------------------------------------------------------------------

def _sample_polyline(points, t: float) -> Vector:
    if t <= 0:
        return Vector(points[0])
    if t >= 1:
        return Vector(points[-1])
    lengths = [0.0]
    for i in range(1, len(points)):
        lengths.append(lengths[-1] + (Vector(points[i]) - Vector(points[i - 1])).length)
    target = lengths[-1] * t
    for i in range(1, len(points)):
        if lengths[i] >= target:
            f = (target - lengths[i - 1]) / max(1e-9, lengths[i] - lengths[i - 1])
            return Vector(points[i - 1]).lerp(Vector(points[i]), f)
    return Vector(points[-1])


def _point_in_ellipsoid(rng: random.Random, center, radii) -> Vector:
    while True:
        p = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
        if p.length <= 1.0:
            break
    return Vector(center) + Vector((p.x * radii[0], p.y * radii[1], p.z * radii[2]))


def _add_roots(b: Builder, count: int, spread: float, radius: float,
               seed: int, sides: int = 5):
    rng = random.Random(seed)
    for i in range(count):
        a = math.tau * i / count + rng.uniform(-0.25, 0.25)
        r = spread * rng.uniform(0.55, 1.0)
        start = Vector((0, 0, radius * 1.2))
        mid = Vector((math.cos(a) * r * 0.5, math.sin(a) * r * 0.5, radius * 0.9))
        end = Vector((math.cos(a) * r, math.sin(a) * r, 0.02))
        b.add_tube([start, mid, end],
                   [radius * 1.1, radius * 0.55, radius * 0.08],
                   sides=sides, mat=0, cap=True, uv_scale=1.5,
                   noise_amt=0.08, seed=seed + i * 13)


# ---------------------------------------------------------------------------
# broadleaf trees
# ---------------------------------------------------------------------------

def build_broadleaf(name: str, M: dict, seed: int, height: float, spread: float,
                    bark_mat: str, leaf_mat: str, card_count: int,
                    card_size: float, branch_count: int = 6,
                    slender: bool = False, droop: bool = False) -> Builder:
    b = Builder(name, [bark_mat, leaf_mat], smooth=True)
    rng = random.Random(seed)
    lean = height * (0.012 if slender else 0.025)
    trunk = [
        Vector((0, 0, 0)),
        Vector((lean * 0.4, 0.05, height * 0.22)),
        Vector((lean, -0.10, height * 0.46)),
        Vector((lean * 0.7, 0.12, height * 0.64)),
    ]
    radii = [height * (0.024 if slender else 0.044),
             height * (0.018 if slender else 0.032),
             height * (0.012 if slender else 0.021),
             height * (0.006 if slender else 0.012)]
    b.add_tube(trunk, radii, sides=9, mat=0, uv_scale=2.3, seed=seed)
    _add_roots(b, 5 if slender else 7, spread * 0.30,
               radii[0] * 0.55, seed + 100, sides=5)

    branch_ends = []
    for i in range(branch_count):
        t = 0.44 + (i / max(1, branch_count - 1)) * 0.20
        start = _sample_polyline(trunk, t)
        a = math.tau * i / branch_count + rng.uniform(-0.30, 0.30)
        length = spread * rng.uniform(0.34, 0.52)
        rise = height * (rng.uniform(0.12, 0.22) if not droop else rng.uniform(0.02, 0.10))
        end = start + Vector((math.cos(a) * length, math.sin(a) * length, rise))
        mid = start.lerp(end, 0.5) + Vector((0, 0, height * 0.035))
        mid.x += rng.uniform(-0.18, 0.18) * spread
        mid.y += rng.uniform(-0.18, 0.18) * spread
        b.add_tube([start, mid, end],
                   [radii[2] * 0.95, radii[2] * 0.48, radii[3] * 0.6],
                   sides=5, mat=0, uv_scale=1.8, noise_amt=0.06,
                   seed=seed + 200 + i)
        branch_ends.append(end)
        # two secondary branches
        for k in range(2):
            # follow the curved branch itself, not the straight chord
            base = _sample_polyline([start, mid, end], 0.55 if k == 0 else 0.78)
            aa = a + rng.choice((-1, 1)) * rng.uniform(0.35, 0.8)
            ll = length * rng.uniform(0.36, 0.58)
            ee = base + Vector((math.cos(aa) * ll, math.sin(aa) * ll,
                                rise * rng.uniform(0.3, 0.7)))
            b.add_tube([base, base.lerp(ee, 0.55) + Vector((0, 0, 0.15)), ee],
                       [radii[2] * 0.35, radii[3] * 0.45, radii[3] * 0.12],
                       sides=4, mat=0, uv_scale=1.4, noise_amt=0.05,
                       seed=seed + 250 + i * 10 + k)
            if not droop:
                branch_ends.append(ee)

    crown_center = Vector((0, 0, height * (0.78 if not droop else 0.70)))
    crown_radii = (spread * 0.52, spread * 0.52, height * 0.20)
    for p in branch_ends:
        b.add_cross_cards(p, card_size * 0.95, card_size * 0.95, count=2,
                          yaw=rng.uniform(0, math.tau), pitch=rng.uniform(-0.18, 0.18),
                          mat=1, anchor="center", spread=card_size * 0.12)
    for i in range(card_count):
        p = _point_in_ellipsoid(rng, crown_center, crown_radii)
        b.add_cross_cards(p, card_size * rng.uniform(0.82, 1.12),
                          card_size * rng.uniform(0.82, 1.12), count=3,
                          yaw=rng.uniform(0, math.tau),
                          pitch=rng.uniform(-0.16, 0.16),
                          mat=1, anchor="center", spread=card_size * 0.10)
    if droop:
        for i in range(card_count // 3):
            p = _point_in_ellipsoid(rng, crown_center - Vector((0, 0, height * 0.16)),
                                    (spread * 0.55, spread * 0.55, height * 0.08))
            b.add_cross_cards(p, card_size * 0.65, card_size * 0.85, count=2,
                              yaw=rng.uniform(0, math.tau), pitch=rng.uniform(-0.1, 0.1),
                              mat=1, anchor="top", spread=card_size * 0.08)
    return b


def build_oak_large(M: dict, seed: int = 101) -> Builder:
    return build_broadleaf("G3_Tree_Oak_Large_01", M, seed, 13.0, 9.0,
                           M["bark"], M["leaf_oak"], 38, 3.9, 7)


def build_oak_young(M: dict, seed: int = 102) -> Builder:
    return build_broadleaf("G3_Tree_Oak_Young_01", M, seed, 7.2, 5.2,
                           M["bark"], M["leaf_oak"], 28, 2.8, 5)


def build_beech(M: dict, seed: int = 103) -> Builder:
    return build_broadleaf("G3_Tree_Beech_01", M, seed, 8.6, 6.0,
                           M["bark"], M["leaf_birch"], 32, 2.9, 6)


def build_birch(M: dict, seed: int = 104) -> Builder:
    return build_broadleaf("G3_Tree_Birch_01", M, seed, 10.2, 4.8,
                           M["birch_bark"], M["leaf_birch"], 36, 2.65, 7,
                           slender=True)


def build_willow(M: dict, seed: int = 105) -> Builder:
    return build_broadleaf("G3_Tree_Willow_01", M, seed, 8.0, 6.4,
                           M["bark"], M["leaf_birch"], 36, 3.0, 7,
                           droop=True)


# ---------------------------------------------------------------------------
# conifers
# ---------------------------------------------------------------------------

def build_pine(name: str, M: dict, seed: int, height: float,
               young: bool = False) -> Builder:
    """Irregular Gothic-style pine with needle clusters along the branches."""
    b = Builder(name, [M["bark"], M["pine_env"]], smooth=True)
    rng = random.Random(seed)
    trunk = [
        Vector((0, 0, 0)),
        Vector((0.12, 0.04, height * 0.28)),
        Vector((-0.06, 0.10, height * 0.58)),
        Vector((0.05, 0.02, height * 0.82)),
        Vector((0.0, 0.0, height * 0.99)),
    ]
    radii = [height * 0.024, height * 0.018, height * 0.011,
             height * 0.006, height * 0.003]
    b.add_tube(trunk, radii, sides=8, mat=0, uv_scale=2.4, seed=seed)
    _add_roots(b, 5, height * 0.075, radii[0] * 0.55, seed + 100, sides=5)

    def trunk_at(z: float) -> Vector:
        return _sample_polyline(trunk, max(0.0, min(1.0, z / (height * 0.99))))

    z0 = height * 0.115
    z1 = height * 0.90
    z = z0 + rng.uniform(0.0, 0.35)
    whorl = 0
    while z < z1:
        frac = (z - z0) / max(1e-6, z1 - z0)
        n = rng.randint(7, 9) if young else rng.randint(6, 8)
        base_len = max(0.40, height * (0.175 if young else 0.155) * (1.0 - frac) ** 0.80)
        center = trunk_at(z)
        r0 = max(0.016, height * 0.0048 * (1.0 - frac * 0.65))
        for i in range(n):
            a = math.tau * i / n + whorl * 0.27 + rng.uniform(-0.35, 0.35)
            length = base_len * rng.uniform(0.70, 1.20)
            drop = length * rng.uniform(-0.05, 0.38)
            start = center + Vector((math.cos(a) * 0.02, math.sin(a) * 0.02, 0))
            end = start + Vector((math.cos(a) * length, math.sin(a) * length, -drop))
            mid = start + Vector((math.cos(a) * length * 0.55,
                                  math.sin(a) * length * 0.55,
                                  length * 0.05 + rng.uniform(-0.04, 0.04)))
            b.add_tube([start, mid, end], [r0, r0 * 0.55, 0.008],
                       sides=4, mat=0, uv_scale=1.2, noise_amt=0.04,
                       seed=seed + 300 + whorl * 20 + i)
            # some branches stay bare or dead; this breaks the Christmas-tree look
            if rng.random() < 0.14:
                continue
            # three large overlapping sprays form a full, irregular whorl
            for k in range(3):
                b.add_card(start, length * rng.uniform(1.65, 1.95),
                           length * rng.uniform(1.15, 1.45),
                           yaw=a + (k - 1) * 0.28 + rng.uniform(-0.10, 0.10),
                           pitch=0.95 - k * 0.13,
                           roll=rng.uniform(-0.08, 0.08), mat=1,
                           anchor="bottom")
            # a clump of needles at the outer end
            for k in range(2):
                b.add_card(end, length * rng.uniform(1.00, 1.20),
                           length * rng.uniform(0.80, 0.95),
                           yaw=a + k * math.pi / 2 + rng.uniform(-0.25, 0.25),
                           pitch=rng.uniform(0.10, 0.35),
                           roll=rng.uniform(-0.12, 0.12),
                           mat=1, anchor="center")
            # a near-horizontal spray gives the branch its silhouette
            b.add_card(end, length * rng.uniform(0.90, 1.10), length * 0.75,
                       yaw=a + rng.uniform(-0.2, 0.2),
                       pitch=rng.uniform(0.65, 0.85),
                       roll=rng.uniform(-0.1, 0.1), mat=1, anchor="center")
            # a smaller cluster midway along the branch
            p = _sample_polyline([start, mid, end], rng.uniform(0.45, 0.62))
            for k in range(2):
                b.add_card(p, length * rng.uniform(0.65, 0.85),
                           length * rng.uniform(0.50, 0.70),
                           yaw=a + k * math.pi / 2 + rng.uniform(-0.25, 0.25),
                           pitch=rng.uniform(0.10, 0.30),
                           roll=rng.uniform(-0.1, 0.1), mat=1, anchor="center")
        # a few bare dead branches low on the trunk
        if whorl < 3 and rng.random() < 0.8:
            a = rng.uniform(0, math.tau)
            length = base_len * rng.uniform(0.45, 0.70)
            end = center + Vector((math.cos(a) * length,
                                   math.sin(a) * length, -length * 0.40))
            b.add_tube([center, end], [r0 * 0.55, 0.008], sides=4, mat=0,
                       uv_scale=1.0, noise_amt=0.04,
                       seed=seed + 500 + whorl)
        z += (rng.uniform(0.95, 1.35) if not young else rng.uniform(0.80, 1.10))
        whorl += 1

    # irregular top spire
    top = trunk_at(height * 0.94)
    for i in range(4):
        b.add_card(top, 1.45 if young else 1.25, 2.15 if young else 1.90,
                   yaw=i * math.pi / 2 + rng.uniform(-0.2, 0.2),
                   pitch=rng.uniform(0.10, 0.25), mat=1, anchor="bottom")
    return b


def build_pine_tall(M: dict, seed: int = 201) -> Builder:
    return build_pine("G3_Tree_Pine_Tall_01", M, seed, 17.0)


def build_pine_young(M: dict, seed: int = 202) -> Builder:
    return build_pine("G3_Tree_Pine_Young_01", M, seed, 9.5, young=True)


# ---------------------------------------------------------------------------
# dead trees
# ---------------------------------------------------------------------------

def build_dead_tree(name: str, M: dict, seed: int, height: float,
                    broken: bool = False) -> Builder:
    b = Builder(name, [M["dark_bark"]], smooth=True)
    rng = random.Random(seed)
    trunk = [
        Vector((0, 0, 0)),
        Vector((0.15, 0.05, height * 0.25)),
        Vector((-0.10, 0.12, height * 0.50)),
        Vector((0.10, -0.05, height * 0.68)),
    ]
    radii = [height * 0.038, height * 0.027, height * 0.017, height * 0.009]
    b.add_tube(trunk, radii, sides=7, mat=0, uv_scale=2.0, noise_amt=0.08, seed=seed)
    _add_roots(b, 5, height * 0.12, radii[0] * 0.55, seed + 10, sides=4)

    def limb(start: Vector, direction: Vector, length: float, radius: float, depth: int):
        end = start + direction.normalized() * length
        mid = start.lerp(end, 0.55) + Vector((rng.uniform(-0.2, 0.2),
                                              rng.uniform(-0.2, 0.2),
                                              length * 0.10))
        b.add_tube([start, mid, end], [radius, radius * 0.55, radius * 0.16],
                   sides=5, mat=0, uv_scale=1.6, noise_amt=0.1,
                   seed=seed + int(length * 100) + depth * 17)
        if depth > 0:
            for k in range(2):
                d = direction.normalized()
                axis = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.2, 0.4)))
                d = (d + axis * rng.uniform(0.45, 0.9)).normalized()
                limb(end, d, length * rng.uniform(0.48, 0.68), radius * 0.55, depth - 1)
        elif rng.random() < 0.5:
            b.add_cone(end, end + direction.normalized() * length * 0.25,
                       radius * 0.4, sides=4, mat=0)

    main_count = 5 if not broken else 3
    for i in range(main_count):
        t = 0.46 + i * 0.055
        start = _sample_polyline(trunk, t)
        a = math.tau * i / main_count + rng.uniform(-0.4, 0.4)
        direction = Vector((math.cos(a), math.sin(a), rng.uniform(0.35, 0.9)))
        limb(start, direction, height * rng.uniform(0.16, 0.25),
             radii[2] * rng.uniform(0.65, 0.95), 2 if not broken else 1)
    if broken:
        b.add_cone(Vector((0.1, -0.05, height * 0.68)),
                   Vector((0.2, -0.1, height * 0.78)), radii[3] * 1.2, sides=5, mat=0)
    return b


def build_dead_tree_tall(M: dict, seed: int = 301) -> Builder:
    return build_dead_tree("G3_Tree_Dead_01", M, seed, 9.5)


def build_dead_snag(M: dict, seed: int = 302) -> Builder:
    return build_dead_tree("G3_Tree_Dead_Broken_01", M, seed, 5.6, broken=True)


# ---------------------------------------------------------------------------
# bushes and ground cover
# ---------------------------------------------------------------------------

def build_bush(name: str, M: dict, seed: int, height: float, width: float,
               leaf_mat: str, berry: bool = False, flower: bool = False,
               dry: bool = False) -> Builder:
    mats = [M["bark"], leaf_mat, M["berry"], M["flower"]]
    b = Builder(name, mats, smooth=True)
    rng = random.Random(seed)
    for i in range(7 if not dry else 9):
        a = math.tau * i / 7 + rng.uniform(-0.25, 0.25)
        start = Vector((0, 0, 0.02))
        end = Vector((math.cos(a) * width * rng.uniform(0.20, 0.42),
                      math.sin(a) * width * rng.uniform(0.20, 0.42),
                      height * rng.uniform(0.45, 0.85)))
        mid = start.lerp(end, 0.55) + Vector((0, 0, height * 0.12))
        b.add_tube([start, mid, end], [0.035, 0.018, 0.006], sides=4,
                   mat=0, uv_scale=0.8, noise_amt=0.1, seed=seed + i)
    center = Vector((0, 0, height * 0.55))
    for i in range(14 if not dry else 6):
        p = _point_in_ellipsoid(rng, center, (width * 0.42, width * 0.42, height * 0.34))
        b.add_cross_cards(p, width * rng.uniform(0.68, 0.92),
                          height * rng.uniform(0.82, 1.12), count=3,
                          yaw=rng.uniform(0, math.tau), pitch=rng.uniform(-0.12, 0.12),
                          mat=1, anchor="center", spread=width * 0.08)
    if berry:
        for i in range(16):
            p = _point_in_ellipsoid(rng, center, (width * 0.38, width * 0.38, height * 0.30))
            b.add_sphere(p, rng.uniform(0.016, 0.030), mat=2, subdiv=1,
                         scale=(1, 1, 1), smooth=True)
    if flower:
        for i in range(26):
            p = _point_in_ellipsoid(rng, center, (width * 0.40, width * 0.40, height * 0.32))
            b.add_sphere(p, rng.uniform(0.018, 0.030), mat=3, subdiv=1,
                         scale=(1, 1, 0.7), smooth=True)
    if dry:
        for i in range(14):
            a = rng.uniform(0, math.tau)
            p = center + Vector((math.cos(a) * width * 0.45,
                                 math.sin(a) * width * 0.45,
                                 rng.uniform(-0.1, 0.4) * height))
            b.add_cone(p, p + Vector((math.cos(a) * 0.12, math.sin(a) * 0.12, 0.10)),
                       0.012, sides=4, mat=0)
    return b


def build_bush_forest(M: dict, seed: int = 401) -> Builder:
    return build_bush("G3_Bush_Forest_01", M, seed, 1.45, 1.75, M["leaf_bush"])


def build_bush_forest_small(M: dict, seed: int = 402) -> Builder:
    return build_bush("G3_Bush_Forest_02", M, seed, 1.05, 1.25, M["leaf_bush"])


def build_bush_berry(M: dict, seed: int = 403) -> Builder:
    return build_bush("G3_Bush_Berry_01", M, seed, 1.30, 1.50, M["leaf_berry"], berry=True)


def build_bush_flower(M: dict, seed: int = 404) -> Builder:
    return build_bush("G3_Bush_Flower_01", M, seed, 1.15, 1.35, M["leaf_bush"], flower=True)


def build_bush_dry(M: dict, seed: int = 405) -> Builder:
    return build_bush("G3_Bush_Dry_01", M, seed, 1.05, 1.45, M["leaf_dry"], dry=True)


def build_fern(M: dict, seed: int = 501) -> Builder:
    b = Builder("G3_Plant_Fern_01", [M["fern"], M["bark"]], smooth=True)
    rng = random.Random(seed)
    b.add_tube([Vector((0, 0, 0)), Vector((0, 0, 0.25))], [0.03, 0.012],
               sides=5, mat=1, uv_scale=0.5, seed=seed)
    for i in range(7):
        a = math.tau * i / 7 + rng.uniform(-0.2, 0.2)
        b.add_card((0, 0, 0.04), 1.15, 0.95, yaw=a, pitch=0.18,
                   roll=rng.uniform(-0.1, 0.1), mat=0, anchor="bottom")
    b.add_cross_cards((0, 0, 0.55), 0.85, 0.75, count=2,
                      yaw=0.5, pitch=0.1, mat=0, anchor="center")
    return b


def build_grass(M: dict, seed: int = 502, dry: bool = False) -> Builder:
    name = "G3_Plant_Grass_Dry_01" if dry else "G3_Plant_Grass_01"
    b = Builder(name, [M["grass_dry"] if dry else M["grass"]], smooth=False)
    rng = random.Random(seed)
    for i in range(4):
        b.add_card((0, 0, 0), 0.72, 0.55, yaw=i * math.pi / 4 + rng.uniform(-0.15, 0.15),
                   pitch=rng.uniform(-0.08, 0.08), mat=0, anchor="bottom")
    return b


def build_wheat(M: dict, seed: int = 504) -> Builder:
    b = Builder("G3_Plant_Wheat_01", [M["wheat"]], smooth=True)
    rng = random.Random(seed)
    for i in range(5):
        b.add_card((0, 0, 0.0), 0.95, 1.15, yaw=i * math.pi / 5 + rng.uniform(-0.08, 0.08),
                   pitch=rng.uniform(-0.04, 0.04), mat=0, anchor="bottom")
    return b


def build_reeds(M: dict, seed: int = 503) -> Builder:
    b = Builder("G3_Plant_Reed_01", [M["grass"], M["bark"], M["grass_dry"]], smooth=True)
    rng = random.Random(seed)
    for i in range(9):
        a = math.tau * i / 9 + rng.uniform(-0.2, 0.2)
        x, y = math.cos(a) * 0.18, math.sin(a) * 0.18
        h = rng.uniform(0.9, 1.75)
        b.add_tube([Vector((x, y, 0)), Vector((x * 0.8, y * 0.8, h))],
                   [0.012, 0.006], sides=4, mat=1, uv_scale=0.5, seed=seed + i)
        b.add_sphere((x * 0.8, y * 0.8, h + 0.05), 0.05, mat=2, subdiv=1,
                     scale=(0.7, 0.7, 1.4), smooth=True)
    for i in range(5):
        b.add_card((0, 0, 0.02), 0.9, 1.5, yaw=i * math.pi / 5 + rng.uniform(-0.1, 0.1),
                   pitch=rng.uniform(-0.06, 0.06), mat=0, anchor="bottom")
    return b


# ---------------------------------------------------------------------------
# rocks and cliffs
# ---------------------------------------------------------------------------

def build_rock(name: str, M: dict, seed: int, size, companions: int = 0) -> Builder:
    b = Builder(name, [M["rock"], M["moss"]], smooth=False)
    rng = random.Random(seed)
    b.add_rock((0, 0, 0), size, seed=seed, subdiv=3, mat=0, moss_mat=1, moss=True,
               uv_scale=0.32)
    for i in range(companions):
        a = rng.uniform(0, math.tau)
        dist = max(size[0], size[1]) * rng.uniform(0.65, 1.15)
        s = rng.uniform(0.25, 0.55)
        b.add_rock((math.cos(a) * dist, math.sin(a) * dist, 0),
                   (size[0] * s, size[1] * s, size[2] * s * 0.8),
                   seed=seed + 10 + i, subdiv=2, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.32)
    return b


def build_rock_small_a(M: dict, seed: int = 601) -> Builder:
    return build_rock("G3_Rock_Small_01", M, seed, (0.62, 0.50, 0.42), 1)


def build_rock_small_b(M: dict, seed: int = 602) -> Builder:
    return build_rock("G3_Rock_Small_02", M, seed, (0.95, 0.72, 0.58), 0)


def build_boulder_medium(M: dict, seed: int = 603) -> Builder:
    return build_rock("G3_Boulder_Medium_01", M, seed, (1.55, 1.15, 0.95), 1)


def build_boulder_large(M: dict, seed: int = 604) -> Builder:
    return build_rock("G3_Boulder_Large_01", M, seed, (2.8, 2.0, 1.7), 2)


def build_flat_rock(M: dict, seed: int = 605) -> Builder:
    b = Builder("G3_Rock_Flat_01", [M["rock"], M["moss"]], smooth=False)
    b.add_rock((0, 0, 0), (1.9, 1.4, 0.38), seed=seed, subdiv=3, mat=0, moss_mat=1,
               moss=True, uv_scale=0.32)
    b.add_rock((0.6, 0.4, 0.05), (0.55, 0.45, 0.25), seed=seed + 1, subdiv=2,
               mat=0, moss_mat=1, moss=True, uv_scale=0.32)
    return b


def build_rock_pile(M: dict, seed: int = 606) -> Builder:
    b = Builder("G3_Rock_Pile_01", [M["rock"], M["moss"]], smooth=False)
    rng = random.Random(seed)
    for i in range(7):
        a = rng.uniform(0, math.tau)
        dist = rng.uniform(0.2, 1.2)
        s = rng.uniform(0.35, 0.8)
        b.add_rock((math.cos(a) * dist, math.sin(a) * dist, 0),
                   (s * 1.2, s, s * 0.8), seed=seed + i * 13, subdiv=2,
                   mat=0, moss_mat=1, moss=True, uv_scale=0.32)
    return b


def build_cliff_spire(M: dict, seed: int = 701) -> Builder:
    b = Builder("G3_Cliff_Spire_01", [M["rock"], M["moss"]], smooth=False)
    rng = random.Random(seed)
    layers = [
        ((0, 0, 0), (2.6, 2.1, 3.2)),
        ((0.25, 0.1, 2.35), (2.2, 1.8, 2.9)),
        ((-0.15, 0.05, 4.55), (1.7, 1.4, 2.4)),
        ((0.1, -0.1, 6.35), (1.25, 1.05, 2.0)),
        ((0, 0, 7.9), (0.8, 0.7, 1.6)),
    ]
    for i, (c, s) in enumerate(layers):
        b.add_rock(c, s, seed=seed + i * 31, subdiv=3, mat=0, moss_mat=1,
                   moss=True, uv_scale=0.30)
    # a couple of broken boulders at the foot
    for i in range(3):
        a = rng.uniform(0, math.tau)
        b.add_rock((math.cos(a) * 2.4, math.sin(a) * 2.4, 0),
                   (rng.uniform(0.5, 0.9), rng.uniform(0.45, 0.8), rng.uniform(0.35, 0.65)),
                   seed=seed + 100 + i, subdiv=2, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.3)
    return b


def build_cliff_wall(M: dict, seed: int = 702) -> Builder:
    b = Builder("G3_Cliff_Wall_01", [M["rock"], M["moss"]], smooth=False)
    rng = random.Random(seed)
    x = -7.5
    i = 0
    while x <= 7.5:
        h = rng.uniform(3.2, 6.2)
        w = rng.uniform(1.8, 2.8)
        d = rng.uniform(1.6, 2.6)
        b.add_rock((x, rng.uniform(-0.4, 0.4), 0), (w, d, h),
                   seed=seed + i * 41, subdiv=3, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.30)
        if rng.random() < 0.75:
            b.add_rock((x + rng.uniform(-0.4, 0.4), rng.uniform(-0.2, 0.2), h * 0.78),
                       (w * 0.7, d * 0.7, h * rng.uniform(0.4, 0.7)),
                       seed=seed + 500 + i * 17, subdiv=2, mat=0, moss_mat=1,
                       moss=True, uv_scale=0.30)
        x += w * 0.82
        i += 1
    return b


def build_cliff_arch(M: dict, seed: int = 703) -> Builder:
    b = Builder("G3_Cliff_Arch_01", [M["rock"], M["moss"]], smooth=False)
    for side in (-1, 1):
        b.add_rock((side * 2.6, 0, 0), (1.7, 1.5, 3.6), seed=seed + side * 11,
                   subdiv=3, mat=0, moss_mat=1, moss=True, uv_scale=0.30)
        b.add_rock((side * 2.4, 0.1, 3.1), (1.4, 1.3, 2.0), seed=seed + side * 23,
                   subdiv=3, mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    b.add_rock((0, 0, 4.6), (3.6, 1.6, 1.3), seed=seed + 77, subdiv=3,
               mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    b.add_rock((0.4, 0.2, 5.5), (1.6, 1.1, 0.8), seed=seed + 88, subdiv=2,
               mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    return b
