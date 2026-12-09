"""Gothic 3-inspired construction kit: palisades, watchtower, houses, ruins,
interior rooms and furniture.

All parts are built from closed blocks and beams. Attached details sit proud of
the base surface by at least 6 mm so that no two visible faces are coplanar.
"""
from __future__ import annotations

import math
import random

from mathutils import Euler, Vector

from g3_env_common import Builder


# ---------------------------------------------------------------------------
# helpers
# ---------------------------------------------------------------------------

def _b(name: str, materials: list[str], smooth: bool = False) -> Builder:
    b = Builder(name, materials, smooth=smooth)
    b.recalc = True
    return b


def _box(b: Builder, center, size, mat: int = 0, rot=(0, 0, 0), uv: float = 1.4):
    b.add_box(center, size, rotation=rot, mat=mat, uv_scale=uv)


def _beam(b: Builder, p0, p1, width: float, depth: float, mat: int = 0,
          uv: float = 1.4):
    """Rectangular beam whose local Z axis runs from p0 to p1."""
    a, c = Vector(p0), Vector(p1)
    d = c - a
    length = d.length
    if length < 1e-6:
        return
    rot = d.to_track_quat("Z", "Y").to_euler()
    b.add_box((a + c) * 0.5, (width, depth, length),
              rotation=(rot.x, rot.y, rot.z), mat=mat, uv_scale=uv)


def _gable_roof(b: Builder, length: float, half_width: float, eave_z: float,
                ridge_z: float, roof_mat: int, ridge_mat: int,
                overhang_x: float = 0.35, rows: int = 6, thickness: float = 0.12):
    """Two pitched roof slabs with raised shingle courses and a ridge cap."""
    h = ridge_z - eave_z
    w = half_width
    angle = math.atan2(h, w)
    slope = math.hypot(h, w)
    row_len = slope / max(1, rows)
    for side in (-1, 1):
        rot_x = -side * angle
        # the two slopes get slightly different lengths so their end faces
        # never lie in one plane at the ridge
        extra = 0.012 if side > 0 else -0.012
        slab_len = length + 2 * overhang_x + extra
        b.add_box((0, side * w * 0.5, (eave_z + ridge_z) * 0.5),
                  (slab_len, slope, thickness),
                  rotation=(rot_x, 0, 0), mat=roof_mat, uv_scale=1.5)
        for i in range(rows):
            t = (i + 0.5) / rows
            y = side * w * (1.0 - t)
            z = eave_z + h * t + 0.080 + i * 0.0028
            b.add_box((0, y, z),
                      (slab_len - 0.14 - i * 0.004,
                       row_len * 1.04, 0.030),
                      rotation=(rot_x, 0, 0), mat=roof_mat, uv_scale=1.5)
    b.add_box((0, 0, ridge_z + 0.085),
              (length + 2 * overhang_x + 0.12, 0.30, 0.13),
              mat=ridge_mat, uv_scale=1.5)


def _gable_wall(b: Builder, x: float, half_width: float, eave_z: float,
                ridge_z: float, thickness: float, mat: int, wood_mat: int,
                timber: bool = True):
    t = thickness * 0.5
    o = (x + t, x - t)
    w, re = half_width, ridge_z
    verts = [
        (o[0], -w, eave_z), (o[0], w, eave_z), (o[0], 0, re),
        (o[1], -w, eave_z), (o[1], w, eave_z), (o[1], 0, re),
    ]
    faces = [
        (0, 1, 2), (3, 5, 4),
        (0, 3, 4, 1),
        (0, 2, 5, 3),
        (1, 4, 5, 2),
    ]
    uvs = [
        [(0, 0), (1, 0), (0.5, 1)],
        [(0, 0), (0.5, 1), (1, 0)],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
    ]
    b.add(verts, faces, mat, uvs)
    if not timber:
        return
    outer = x + t if x > 0 else x - t
    face = outer + (0.012 if x > 0 else -0.012)
    # king post and two braces on the visible gable face
    b.add_box((face, 0, (eave_z + re) * 0.5), (0.05, 0.13, re - eave_z),
              mat=wood_mat, uv_scale=1.2)
    brace_face = face + (0.007 if x > 0 else -0.007)
    for side in (-1, 1):
        bf = brace_face + side * 0.004
        _beam(b, (bf, side * (w - 0.10), eave_z + 0.08),
              (bf, side * 0.05, re - 0.10), 0.06, 0.13, wood_mat, 1.2)


def _window(b: Builder, center, width: float, height: float, facing: str,
            dark_mat: int, wood_mat: int, shutters: bool = False,
            shutter_mat: int | None = None):
    """A dark inset panel with a proud timber frame; reads as a window."""
    cx, cy, cz = center
    if facing in ("front", "back"):
        s = -1.0 if facing == "front" else 1.0
        y0 = cy + s * 0.004
        b.add_box((cx, y0, cz), (width, 0.018, height), mat=dark_mat, uv=1.0)
        yf = cy + s * 0.038
        yfh = cy + s * 0.048
        for zz in (cz - height * 0.5 - 0.04, cz + height * 0.5 + 0.04):
            b.add_box((cx, yfh, zz), (width + 0.24, 0.075, 0.085),
                      mat=wood_mat, uv=1.2)
        for xx in (cx - width * 0.5 - 0.04, cx + width * 0.5 + 0.04):
            b.add_box((xx, yf, cz), (0.085, 0.075, height + 0.16),
                      mat=wood_mat, uv=1.2)
        b.add_box((cx, cy + s * 0.055, cz - height * 0.5 - 0.10),
                  (width + 0.34, 0.16, 0.10), mat=wood_mat, uv=1.2)
        # mullions, offset in front of the dark panel
        b.add_box((cx, cy + s * 0.030, cz), (0.055, 0.045, height),
                  mat=wood_mat, uv=1.2)
        b.add_box((cx, cy + s * 0.036, cz), (width, 0.045, 0.050),
                  mat=wood_mat, uv=1.2)
        if shutters:
            sm = shutter_mat if shutter_mat is not None else wood_mat
            for side in (-1, 1):
                xo = cx + side * (width * 0.5 + 0.30)
                b.add_box((xo, cy + s * 0.075, cz),
                          (width * 0.48, 0.055, height * 0.94),
                          rotation=(0, 0, side * 0.06), mat=sm, uv=1.3)
                b.add_box((xo, cy + s * 0.105, cz),
                          (width * 0.44, 0.018, height * 0.84),
                          mat=sm, uv=1.3)
    else:
        s = -1.0 if facing == "left" else 1.0
        x0 = cx + s * 0.004
        b.add_box((x0, cy, cz), (0.018, width, height), mat=dark_mat, uv=1.0)
        xf = cx + s * 0.038
        xfh = cx + s * 0.048
        for zz in (cz - height * 0.5 - 0.04, cz + height * 0.5 + 0.04):
            b.add_box((xfh, cy, zz), (0.075, width + 0.24, 0.085),
                      mat=wood_mat, uv=1.2)
        for yy in (cy - width * 0.5 - 0.04, cy + width * 0.5 + 0.04):
            b.add_box((xf, yy, cz), (0.075, 0.085, height + 0.16),
                      mat=wood_mat, uv=1.2)
        b.add_box((cx + s * 0.055, cy, cz - height * 0.5 - 0.10),
                  (0.16, width + 0.34, 0.10), mat=wood_mat, uv=1.2)
        b.add_box((cx + s * 0.030, cy, cz), (0.045, 0.055, height),
                  mat=wood_mat, uv=1.2)
        b.add_box((cx + s * 0.036, cy, cz), (0.045, width, 0.050),
                  mat=wood_mat, uv=1.2)


def _ring_handle(b: Builder, center, radius: float, mat: int,
                 thickness: float = 0.016, segments: int = 12):
    c = Vector(center)
    pts = [c + Vector((math.cos(math.tau * i / segments) * radius, 0.0,
                       math.sin(math.tau * i / segments) * radius))
           for i in range(segments)]
    for i in range(segments):
        _beam(b, pts[i], pts[(i + 1) % segments], thickness, thickness,
              mat, 0.6)
    b.add_box((c.x, c.y + 0.03, c.z + radius), (0.075, 0.035, 0.075),
              mat=mat, uv=1.0)


def _door_leaf(b: Builder, hinge, width: float, height: float, angle: float,
               wood_mat: int, iron_mat: int, planks: int = 4,
               handle: bool = True):
    """A plank door hinged on its left edge and rotated about Z."""
    hx, hy, hz = hinge
    rot = Euler((0, 0, angle), "XYZ").to_matrix()
    step = width / planks
    for i in range(planks):
        local = Vector(((i + 0.5) * step, 0.0, height * 0.5))
        p = Vector((hx, hy, hz)) + rot @ local
        b.add_box((p.x, p.y, p.z), (step - 0.008, 0.075, height),
                  rotation=(0, 0, angle), mat=wood_mat, uv=1.2)
    # horizontal iron bands and diagonal brace on the outer face
    for zz in (height * 0.24, height * 0.72):
        local = Vector((width * 0.5, -0.050, zz))
        p = Vector((hx, hy, hz)) + rot @ local
        b.add_box((p.x, p.y, p.z), (width - 0.06, 0.035, 0.07),
                  rotation=(0, 0, angle), mat=iron_mat, uv=1.2)
    a = Vector((hx, hy, hz)) + rot @ Vector((width * 0.08, -0.048,
                                             height * 0.14))
    c = Vector((hx, hy, hz)) + rot @ Vector((width * 0.92, -0.048,
                                             height * 0.86))
    _beam(b, a, c, 0.070, 0.030, wood_mat, 1.2)
    if handle:
        local = Vector((width - 0.18, -0.085, height * 0.50))
        p = Vector((hx, hy, hz)) + rot @ local
        normal = rot @ Vector((0, 1, 0))
        b.add_tube([p - normal * 0.02, p + normal * 0.02],
                   [0.055, 0.055], sides=10, mat=iron_mat, cap=False,
                   uv_scale=0.5, noise_amt=0.0)
        b.add_sphere((p.x, p.y, p.z - 0.055), 0.045, mat=iron_mat,
                     subdiv=1, scale=(1.0, 0.5, 1.0), smooth=True)


def _door_frame(b: Builder, center, width: float, height: float, wood_mat: int,
                facing: str = "front", threshold_mat: int | None = None,
                depth: float = 0.20):
    cx, cy, cz = center
    if facing in ("front", "back"):
        s = -1.0 if facing == "front" else 1.0
        for side in (-1, 1):
            b.add_box((cx + side * (width * 0.5 + 0.09), cy, cz),
                      (0.16, depth, height + 0.10), mat=wood_mat, uv=1.2)
        b.add_box((cx, cy + s * 0.012, cz + height * 0.5 + 0.08),
                  (width + 0.36, depth, 0.18), mat=wood_mat, uv=1.2)
        if threshold_mat is not None:
            b.add_box((cx, cy + s * 0.08, cz - height * 0.5 - 0.06),
                      (width + 0.42, 0.46, 0.16), mat=threshold_mat, uv=1.1)
    else:
        s = -1.0 if facing == "left" else 1.0
        for side in (-1, 1):
            b.add_box((cx, cy + side * (width * 0.5 + 0.09), cz),
                      (depth, 0.16, height + 0.10), mat=wood_mat, uv=1.2)
        b.add_box((cx + s * 0.012, cy, cz + height * 0.5 + 0.08),
                  (depth, width + 0.36, 0.18), mat=wood_mat, uv=1.2)
        if threshold_mat is not None:
            b.add_box((cx + s * 0.08, cy, cz - height * 0.5 - 0.06),
                      (0.50, width + 0.42, 0.16), mat=threshold_mat, uv=1.1)


def _plinth(b: Builder, length: float, depth: float, height: float,
            stone_mat: int, moss_mat: int, seed: int = 0):
    b.add_box((0, 0, height * 0.5), (length, depth, height),
              mat=stone_mat, uv=1.0)
    rng = random.Random(seed)
    # proud foundation stones on all four sides
    n = max(3, int(length / 0.7))
    for side_y in (-1, 1):
        for i in range(n):
            x = -length * 0.5 + (i + 0.5) * length / n
            b.add_box((x, side_y * (depth * 0.5 + 0.015),
                       height * (0.30 + 0.22 * (i % 2))),
                      (length / n * 0.92, 0.10, height * 0.44),
                      rotation=(0, 0, rng.uniform(-0.03, 0.03)),
                      mat=stone_mat, uv=1.0)
    m = max(2, int(depth / 0.7))
    for side_x in (-1, 1):
        for i in range(m):
            y = -depth * 0.5 + (i + 0.5) * depth / m
            b.add_box((side_x * (length * 0.5 + 0.015), y,
                       height * (0.30 + 0.22 * (i % 2))),
                      (0.10, depth / m * 0.92, height * 0.44),
                      rotation=(0, 0, rng.uniform(-0.03, 0.03)),
                      mat=stone_mat, uv=1.0)
    for i in range(5):
        x = rng.uniform(-length * 0.42, length * 0.42)
        y = rng.choice((-1, 1)) * (depth * 0.5 + 0.10)
        b.add_sphere((x, y, height * 0.74), rng.uniform(0.10, 0.20),
                     mat=moss_mat, subdiv=1, scale=(1.5, 0.5, 0.5),
                     smooth=True)


def _add_ladder(b: Builder, x: float, y: float, z0: float, z1: float,
                width: float, rail_mat: int, rung_mat: int,
                lean: float = 0.0):
    h = z1 - z0
    for side in (-1, 1):
        b.add_box((x + side * width * 0.5, y, (z0 + z1) * 0.5),
                  (0.075, 0.095, h),
                  rotation=(lean, 0, 0), mat=rail_mat, uv=1.2)
    rungs = max(3, int(h / 0.32))
    for i in range(rungs):
        z = z0 + (i + 0.5) * h / rungs
        yy = y + math.sin(lean) * (z - z0)
        b.add_tube([(x - width * 0.5, yy, z), (x + width * 0.5, yy, z)],
                   [0.035, 0.035], sides=7, mat=rung_mat, cap=True,
                   uv_scale=0.6, noise_amt=0.0)


def _palisade_run(b: Builder, start, end, height: float, seed: int,
                  log_mat: int, rail_mat: int,
                  spacing: float = 0.34, both_sides: bool = True):
    s, e = Vector(start), Vector(end)
    d = e - s
    length = d.length
    direction = d.normalized()
    tangent = Vector((-direction.y, direction.x, 0.0))
    rng = random.Random(seed)
    count = max(2, int(length / spacing) + 1)
    for i in range(count):
        t = (i + 0.5) / count
        p = s + d * t
        h = height * rng.uniform(0.90, 1.10)
        r = rng.uniform(0.145, 0.185)
        lean = tangent * rng.uniform(-0.035, 0.035) + direction * rng.uniform(-0.025, 0.025)
        pts = [p - Vector((0, 0, 0.06)),
               p + Vector((0, 0, h * 0.55)) + lean * 0.35,
               p + Vector((0, 0, h - 0.20)) + lean]
        b.add_tube(pts, [r, r * 0.96, r * 0.60], sides=7, mat=log_mat,
                   uv_scale=1.4, noise_amt=0.05, seed=seed + i)
        tip = pts[-1]
        b.add_cone(tip, tip + Vector((0, 0, 0.26)) + lean * 0.25,
                   r * 0.575, sides=6, mat=log_mat)
    mid = (s + e) * 0.5
    angle = math.atan2(direction.y, direction.x)
    for z in (0.58, height * 0.63):
        sides = (1, -1) if both_sides else (1,)
        for side in sides:
            off = tangent * side * 0.205
            b.add_box((mid.x + off.x, mid.y + off.y, z),
                      (length - 0.18, 0.085, 0.105),
                      rotation=(0, 0, angle), mat=rail_mat, uv=1.5)


# ---------------------------------------------------------------------------
# palisade
# ---------------------------------------------------------------------------

def build_palisade_straight(M: dict, seed: int = 1001) -> Builder:
    b = _b("G3_Build_Palisade_Straight_01",
           [M["wood_dark"], M["wood_planks"]])
    _palisade_run(b, (-2.0, 0, 0), (2.0, 0, 0), 2.55, seed,
                  log_mat=0, rail_mat=1)
    for x in (-2.0, 2.0):
        b.add_tube([(x, 0, -0.05), (x, 0, 1.4), (x, 0, 2.75)],
                   [0.21, 0.20, 0.17], sides=8, mat=0, uv_scale=1.4,
                   noise_amt=0.02, seed=seed + int(x * 7))
    return b


def build_palisade_corner(M: dict, seed: int = 1002) -> Builder:
    b = _b("G3_Build_Palisade_Corner_01",
           [M["wood_dark"], M["wood_planks"]])
    _palisade_run(b, (-3.0, 0, 0), (-0.28, 0, 0), 2.55, seed,
                  log_mat=0, rail_mat=1)
    _palisade_run(b, (0, 0.28, 0), (0, 3.0, 0), 2.55, seed + 50,
                  log_mat=0, rail_mat=1)
    b.add_tube([(0, 0, -0.06), (0, 0, 1.55), (0, 0, 2.95)],
               [0.28, 0.26, 0.20], sides=9, mat=0, uv_scale=1.4,
               noise_amt=0.03, seed=seed + 7)
    b.add_cone((0, 0, 2.90), (0, 0, 3.24), 0.20, sides=7, mat=0)
    return b


def build_palisade_gate(M: dict, seed: int = 1003) -> Builder:
    b = _b("G3_Build_Palisade_Gate_01",
           [M["wood_dark"], M["wood_planks"], M["iron"],
            M["roof_shingles"], M["stone"]])
    _palisade_run(b, (-4.3, 0, 0), (-1.58, 0, 0), 2.62, seed,
                  log_mat=0, rail_mat=1, both_sides=False)
    _palisade_run(b, (1.58, 0, 0), (4.3, 0, 0), 2.62, seed + 40,
                  log_mat=0, rail_mat=1, both_sides=False)
    for side in (-1, 1):
        b.add_tube([(side * 1.56, 0, -0.06), (side * 1.56, 0, 1.7),
                    (side * 1.56, 0, 3.40)],
                   [0.27, 0.25, 0.21], sides=9, mat=0, uv_scale=1.4,
                   noise_amt=0.02, seed=seed + side * 11)
        b.add_cone((side * 1.56, 0, 3.36), (side * 1.56, 0, 3.68),
                   0.21, sides=7, mat=0)
    b.add_box((0, 0, 3.18), (3.55, 0.20, 0.26), mat=0, uv=1.6)
    for side in (-1, 1):
        _beam(b, (side * 1.42, -0.11, 2.55), (side * 0.86, -0.11, 3.12),
              0.10, 0.08, 1, 1.2)
    # two plank leaves
    _door_leaf(b, (-1.36, -0.04, 0.10), 1.32, 2.44, 0.0, 1, 2,
               planks=6, handle=False)
    _door_leaf(b, (0.00, -0.04, 0.10), 1.32, 2.44, 0.0, 1, 2,
               planks=6, handle=False)
    for side in (-1, 1):
        _ring_handle(b, (side * 0.09, -0.12, 1.55), 0.085, 2)
    _door_frame(b, (0, 0, 1.26), 2.80, 2.46, 0, "front", threshold_mat=4)
    # small gate roof with closed gable ends
    _gable_roof(b, 3.9, 1.05, 3.45, 4.12, 3, 0, overhang_x=0.25, rows=4,
                thickness=0.10)
    for x in (-1.95, 1.95):
        _gable_wall(b, x, 1.05, 3.45, 4.12, 0.08, 0, 0, timber=False)
    return b


# ---------------------------------------------------------------------------
# tower, walkway, stairs
# ---------------------------------------------------------------------------

def build_watchtower(M: dict, seed: int = 1004) -> Builder:
    b = _b("G3_Build_Watchtower_01",
           [M["wood_dark"], M["wood_planks"], M["iron"],
            M["roof_shingles"]], smooth=False)
    leg = 1.35
    for x in (-leg, leg):
        for y in (-leg, leg):
            b.add_box((x, y, 2.65), (0.24, 0.24, 5.30),
                      rotation=(0.006, 0.006, 0), mat=0, uv=1.2)
    for z in (1.10, 2.75, 4.35):
        for y in (-leg, leg):
            b.add_box((0, y, z), (2.95, 0.16, 0.18), mat=0, uv=1.2)
        for x in (-leg, leg):
            b.add_box((x, 0, z + 0.006), (0.16, 2.95, 0.18), mat=0, uv=1.2)
    # one diagonal brace per side, outside the leg plane
    for side in (-1, 1):
        _beam(b, (-leg + 0.08, side * (leg + 0.13), 0.35),
              (leg - 0.08, side * (leg + 0.13), 3.95),
              0.13, 0.09, 0, 1.2)
        _beam(b, (side * (leg + 0.13), -leg + 0.08, 0.35),
              (side * (leg + 0.13), leg - 0.08, 3.95),
              0.13, 0.09, 0, 1.2)
    # platform frame and deck
    for y in (-1.55, 1.55):
        b.add_box((0, y, 4.66), (3.45, 0.18, 0.20), mat=0, uv=1.2)
    for x in (-1.55, 1.55):
        b.add_box((x, 0, 4.672), (0.18, 3.45, 0.20), mat=0, uv=1.2)
    for i in range(13):
        x = -1.62 + i * 0.27
        b.add_box((x, 0, 4.80), (0.245, 3.55, 0.075), mat=1, uv=1.6)
    # perimeter railing
    rail_z0, rail_z1 = 4.82, 5.88
    for x, y in ((-1.62, -1.62), (1.62, -1.62), (-1.62, 1.62), (1.62, 1.62),
                 (0, -1.62), (0, 1.62), (-1.62, 0), (1.62, 0)):
        b.add_box((x, y, (rail_z0 + rail_z1) * 0.5), (0.11, 0.11,
                  rail_z1 - rail_z0), mat=0, uv=1.2)
    for z in (5.28, 5.80):
        for y in (-1.62, 1.62):
            b.add_box((0, y, z), (3.30, 0.09, 0.10), mat=1, uv=1.5)
        for x in (-1.62, 1.62):
            b.add_box((x, 0, z + 0.006), (0.09, 3.30, 0.10),
                      mat=1, uv=1.5)
    # toe boards, just outside the deck edge
    for y in (-1.805, 1.805):
        b.add_box((0, y, 4.93), (3.60, 0.06, 0.18), mat=1, uv=1.4)
    for x in (-1.805, 1.805):
        b.add_box((x, 0, 4.93), (0.06, 3.50, 0.18), mat=1, uv=1.4)
    # roof posts, plates and gable roof
    for x in (-1.48, 1.48):
        for y in (-1.48, 1.48):
            b.add_box((x, y, 5.72), (0.13, 0.13, 1.82), mat=0, uv=1.2)
    for y in (-1.48, 1.48):
        b.add_box((0, y, 6.58), (3.20, 0.19, 0.16), mat=0, uv=1.2)
    for x in (-1.48, 1.48):
        b.add_box((x, 0, 6.586), (0.19, 3.20, 0.16), mat=0, uv=1.2)
    _beam(b, (-1.48, -1.48, 5.95), (1.48, -1.48, 6.52), 0.09, 0.07, 0)
    _beam(b, (1.48, 1.48, 5.95), (-1.48, 1.48, 6.52), 0.09, 0.07, 0)
    _gable_roof(b, 4.15, 2.05, 6.62, 7.58, 3, 0, overhang_x=0.38, rows=5,
                thickness=0.11)
    # built-in ladder
    _add_ladder(b, 0.0, -1.86, 0.05, 4.86, 0.72, 0, 1)
    for z in (1.2, 2.8, 4.2):
        b.add_box((0, -1.80, z), (0.86, 0.26, 0.10), mat=0, uv=1.2)
    return b


def build_walkway(M: dict, seed: int = 1005) -> Builder:
    b = _b("G3_Build_Walkway_01",
           [M["wood_dark"], M["wood_planks"], M["iron"]])
    deck_z = 2.20
    for x in (-1.75, 1.75):
        for y in (-0.60, 0.60):
            b.add_box((x, y, deck_z * 0.5), (0.20, 0.20, deck_z),
                      mat=0, uv=1.2)
        _beam(b, (x, -0.70, 0.30), (x, 0.70, deck_z - 0.35),
              0.14, 0.10, 0, 1.2)
    for x in (-1.75, 1.75):
        b.add_box((x, 0, deck_z - 0.16), (0.16, 1.55, 0.18), mat=0, uv=1.2)
    b.add_box((0, 0, deck_z - 0.16), (3.55, 0.16, 0.16), mat=0, uv=1.2)
    for i in range(15):
        x = -1.85 + i * 0.255
        b.add_box((x, 0, deck_z - 0.05), (0.235, 1.50, 0.070), mat=1, uv=1.6)
    # railings on both sides
    for y in (-0.72, 0.72):
        for x in (-1.80, -0.90, 0.0, 0.90, 1.80):
            b.add_box((x, y, deck_z + 0.485), (0.095, 0.095, 1.00),
                      mat=0, uv=1.2)
        for z in (deck_z + 0.42, deck_z + 0.92):
            b.add_box((0, y, z), (3.75, 0.075, 0.085), mat=1, uv=1.5)
        b.add_box((0, y + (0.06 if y > 0 else -0.06), deck_z + 0.06),
                  (3.60, 0.06, 0.16), mat=1, uv=1.4)
    return b


def build_stairs(M: dict, seed: int = 1006) -> Builder:
    b = _b("G3_Build_Stairs_01",
           [M["wood_planks"], M["wood_dark"], M["iron"]])
    steps = 8
    rise, run = 0.27, 0.34
    width = 1.30
    for i in range(steps):
        z = (i + 1) * rise
        y = -steps * run * 0.5 + (i + 0.5) * run
        b.add_box((0, y, z - rise * 0.5), (width, run, rise),
                  mat=0, uv=1.3)
        b.add_box((0, y - run * 0.5 + 0.02, z - rise - 0.06),
                  (width - 0.12, 0.05, 0.10), mat=1, uv=1.2)
    total_run = steps * run
    for x in (-width * 0.5 - 0.04, width * 0.5 + 0.04):
        _beam(b, (x, -total_run * 0.5 - 0.18, 0.10),
              (x, total_run * 0.5 + 0.10, steps * rise - 0.06),
              0.11, 0.22, 1, 1.2)
    # handrail on the right side
    for i in range(0, steps + 1, 2):
        z = i * rise
        y = -total_run * 0.5 + i * run
        b.add_box((width * 0.5 + 0.12, y, z + 0.52), (0.085, 0.085, 1.04),
                  mat=1, uv=1.2)
    _beam(b, (width * 0.5 + 0.12, -total_run * 0.5, 1.00),
          (width * 0.5 + 0.12, total_run * 0.5, steps * rise + 0.60),
          0.09, 0.09, 0, 1.2)
    return b


# ---------------------------------------------------------------------------
# lodge, hut, shed
# ---------------------------------------------------------------------------

def _window_wall(b, start, end, depth, low, high, windows, side=False, thickness=0.22):
    def section(left, right, bottom, top):
        if right - left <= 0.001 or top - bottom <= 0.001:
            return
        center = ((left + right) / 2, depth, (bottom + top) / 2)
        size = (right - left, thickness, top - bottom)
        if side:
            center = (center[1], center[0], center[2])
            size = (size[1], size[0], size[2])
        _box(b, center, size, mat=0, uv=1.75)

    for center, height, width, tall in windows:
        left, right = center - width / 2, center + width / 2
        section(start, left, low, high)
        section(left, right, low, height - tall / 2)
        section(left, right, height + tall / 2, high)
        start = right
    section(start, end, low, high)


def build_lodge(M: dict, seed: int = 1007, playable: bool = False) -> Builder:
    b = _b("G3_Build_Lodge_01",
           [M["plaster"], M["wood_dark"], M["stone"], M["moss"],
            M["roof_shingles"], M["window_dark"], M["wood_planks"],
            M["iron"]])
    L, D = 8.0, 4.6
    t = 0.22
    z0, z1 = 0.55, 3.25
    yf, yb = -D * 0.5, D * 0.5
    _plinth(b, L + 0.3, D + 0.3, 0.55, 2, 3, seed)
    # front wall with a real door opening
    front_left = [(-3.15, 1.75, 0.68, 0.78)] if playable else []
    front_right = [(3.15, 1.75, 0.68, 0.78)] if playable else []
    _window_wall(b, -4.0, -0.84, yf, z0, z1, front_left)
    _window_wall(b, 0.84, 4.0, yf, z0, z1, front_right)
    _box(b, (0, yf, 3.00), (1.70, t, 0.50), mat=0, uv=1.8)
    # back and side walls
    back = [(x, 1.75, 0.68, 0.78) for x in (-3.20, 3.20)] if playable else []
    _window_wall(b, -4.0, 4.0, yb, z0, z1, back)
    for x in (-L * 0.5, L * 0.5):
        side_windows = [(y, 1.72, 0.62, 0.72) for y in (-1.15, 1.15)] if playable else []
        _window_wall(b, yf + t / 2, yb - t / 2, x, z0, z1, side_windows, side=True)
    # timber frame on both faces
    for side in (-1, 1):
        yy = yf + side * (t * 0.5 + 0.035)
        _box(b, (0, yy, z1 - 0.08), (L + 0.10, 0.075, 0.14), mat=1, uv=1.6)
        for xx0, xx1 in ((-L * 0.5, -0.95), (0.95, L * 0.5)):
            _box(b, ((xx0 + xx1) * 0.5, yy, z0 + 0.08),
                 (xx1 - xx0, 0.075, 0.13), mat=1, uv=1.6)
        for x in (-L * 0.5, -2.50, -0.95, 0.95, 2.50, L * 0.5):
            _box(b, (x, yy + side * 0.006, (z0 + z1) * 0.5),
                 (0.115, 0.075, z1 - z0), mat=1, uv=1.2)
        for x0, x1 in ((-L * 0.5 + 0.12, -2.95), (2.95, L * 0.5 - 0.12)):
            _beam(b, (x0, yy + side * 0.014, z0 + 0.22),
                  (x1, yy + side * 0.014, z1 - 0.22),
                  0.09, 0.06, 1, 1.2)
    # back wall timbering
    for side in (-1, 1):
        yy = yb + side * (t * 0.5 + 0.035)
        _box(b, (0, yy, z1 - 0.08), (L + 0.10, 0.075, 0.14), mat=1, uv=1.6)
        _box(b, (0, yy, z0 + 0.08), (L, 0.075, 0.13), mat=1, uv=1.6)
        for x in (-L * 0.5, -2.55, -0.85, 0.85, 2.55, L * 0.5):
            _box(b, (x, yy + side * 0.006, (z0 + z1) * 0.5),
                 (0.115, 0.075, z1 - z0), mat=1, uv=1.2)
    # side wall timbering
    for x in (-L * 0.5, L * 0.5):
        for side in (-1, 1):
            xx = x + side * (t * 0.5 + 0.035)
            _box(b, (xx, 0, z1 - 0.08), (0.075, D - t, 0.14), mat=1, uv=1.6)
            _box(b, (xx, 0, z0 + 0.08), (0.075, D - t, 0.13), mat=1, uv=1.6)
            for y in (-D * 0.5 + 0.2, 0, D * 0.5 - 0.2):
                _box(b, (xx + side * 0.006, y, (z0 + z1) * 0.5),
                     (0.075, 0.115, z1 - z0), mat=1, uv=1.2)
    # corner posts, deliberately proud of the plaster
    for x in (-L * 0.5, L * 0.5):
        for y in (yf, yb):
            b.add_box((x, y, (0.45 + z1) * 0.5), (0.26, 0.26, z1 - 0.35),
                      mat=1, uv=1.2)
    # windows
    for x in (-3.15, 3.15):
        _window(b, (x, yf - t * 0.5, 1.75), 0.68, 0.78, "front", 5, 1,
                shutters=True, shutter_mat=1)
    for x in (-3.20, 3.20):
        _window(b, (x, yb + t * 0.5, 1.75), 0.68, 0.78, "back", 5, 1)
    for y in (-1.15, 1.15):
        _window(b, (-L * 0.5 - t * 0.5, y, 1.72), 0.62, 0.72, "left", 5, 1)
        _window(b, (L * 0.5 + t * 0.5, y, 1.72), 0.62, 0.72, "right", 5, 1)
    # door frame and two leaves
    _door_frame(b, (0, yf - t * 0.5, 1.62), 1.80, 2.25, 1, "front",
                threshold_mat=2)
    if playable:
        _box(b, (0, 0, z0 + 0.025), (L - 0.12, D - 0.12, 0.05), mat=6, uv=1.6)
    else:
        _door_leaf(b, (-0.84, yf - 0.015, z0 + 0.02), 0.84, 2.14, 0.0,
                   6, 7, planks=4, handle=False)
        _door_leaf(b, (0.00, yf - 0.015, z0 + 0.02), 0.84, 2.14, 0.0,
                   6, 7, planks=4, handle=False)
        for side in (-1, 1):
            _ring_handle(b, (side * 0.09, yf - 0.12, 1.62), 0.075, 7)
    # steps
    b.add_box((0, yf - 0.55, 0.11), (2.05, 0.55, 0.22), mat=2, uv=1.0)
    b.add_box((0, yf - 0.85, 0.055), (2.35, 0.55, 0.11), mat=2, uv=1.0)
    # chimney
    b.add_box((2.65, 0.75, 4.40), (0.62, 0.62, 3.55), mat=2, uv=1.0)
    b.add_box((2.65, 0.75, 6.22), (0.80, 0.80, 0.14), mat=2, uv=1.0)
    b.add_box((2.65, 0.75, 6.34), (0.46, 0.46, 0.12), mat=2, uv=1.0)
    # gable ends and roof
    for x in (-L * 0.5 + 0.10, L * 0.5 - 0.10):
        _gable_wall(b, x, D * 0.5 - 0.06, z1, 5.42, t, 0, 1)
    _gable_roof(b, L + 0.55, D * 0.5 + 0.38, z1, 5.42, 4, 1,
                overhang_x=0.42, rows=0 if playable else 8, thickness=0.13)
    return b


def build_hut(M: dict, seed: int = 1008, playable: bool = False) -> Builder:
    b = _b("G3_Build_Hut_01",
           [M["plaster"], M["wood_dark"], M["stone"], M["moss"],
            M["thatch"], M["window_dark"]])
    L, D = 4.4, 3.6
    t = 0.20
    z0, z1 = 0.45, 2.45
    yf, yb = -D * 0.5, D * 0.5
    _plinth(b, L + 0.24, D + 0.24, 0.45, 2, 3, seed)
    front_window_x = -1.38 if playable else -1.0
    front = [(front_window_x, 1.55, 0.58, 0.64)] if playable else []
    _window_wall(b, -2.2, -0.56, yf, z0, z1, front, thickness=t)
    _box(b, (1.38, yf, (z0 + z1) * 0.5), (1.64, t, z1 - z0), mat=0, uv=1.7)
    _box(b, (0, yf, 2.30), (1.10, t, 0.30), mat=0, uv=1.7)
    back = [(1.20, 1.55, 0.58, 0.64)] if playable else []
    _window_wall(b, -2.2, 2.2, yb, z0, z1, back, thickness=t)
    for x in (-L * 0.5, L * 0.5):
        _box(b, (x, 0, (z0 + z1) * 0.5), (t, D - t, z1 - z0),
             mat=0, uv=1.7)
    for side in (-1, 1):
        yy = yf + side * (t * 0.5 + 0.032)
        _box(b, (0, yy, z1 - 0.075), (L + 0.08, 0.07, 0.13), mat=1, uv=1.5)
        for xx0, xx1 in ((-L * 0.5, -0.60), (0.60, L * 0.5)):
            _box(b, ((xx0 + xx1) * 0.5, yy, z0 + 0.07),
                 (xx1 - xx0, 0.07, 0.12), mat=1, uv=1.5)
        for x in (-L * 0.5, -1.45, -0.60, 0.60, 1.45, L * 0.5):
            _box(b, (x, yy + side * 0.006, (z0 + z1) * 0.5),
                 (0.10, 0.07, z1 - z0), mat=1, uv=1.2)
        _beam(b, (-L * 0.5 + 0.10, yy + side * 0.014, z0 + 0.18),
              (-2.90, yy + side * 0.014, z1 - 0.18), 0.08, 0.055, 1, 1.2)
    for x in (-L * 0.5, L * 0.5):
        for side in (-1, 1):
            xx = x + side * (t * 0.5 + 0.032)
            _box(b, (xx, 0, z1 - 0.075), (0.07, D - t, 0.13), mat=1, uv=1.5)
            _box(b, (xx, 0, z0 + 0.07), (0.07, D - t, 0.12), mat=1, uv=1.5)
            for y in (-D * 0.5 + 0.18, 0, D * 0.5 - 0.18):
                _box(b, (xx + side * 0.006, y, (z0 + z1) * 0.5),
                     (0.07, 0.10, z1 - z0), mat=1, uv=1.2)
    for x in (-L * 0.5, L * 0.5):
        for y in (yf, yb):
            b.add_box((x, y, (0.35 + z1) * 0.5), (0.23, 0.23, z1 - 0.25),
                      mat=1, uv=1.2)
    _window(b, (front_window_x, yf - t * 0.5, 1.55), 0.58, 0.64, "front", 5, 1,
            shutters=True, shutter_mat=1)
    _window(b, (1.20, yb + t * 0.5, 1.55), 0.58, 0.64, "back", 5, 1)
    _door_frame(b, (0, yf - t * 0.5, 1.29), 1.02, 1.66, 1, "front",
                threshold_mat=2)
    if playable:
        b.materials.append(M["wood_planks"])
        _box(b, (0, 0, z0 + 0.025), (L - 0.12, D - 0.12, 0.05), mat=6, uv=1.6)
    else:
        _door_leaf(b, (-0.48, yf - 0.012, z0 + 0.02), 0.98, 1.62, 0.0,
                   1, 1, planks=4, handle=False)
        _ring_handle(b, (-0.10, yf - 0.11, 1.35), 0.065, 1)
    b.add_box((0, yf - 0.48, 0.09), (1.35, 0.46, 0.18), mat=2, uv=1.0)
    # small chimney
    b.add_box((1.28, 0.62, 3.65), (0.52, 0.52, 2.42), mat=2, uv=1.0)
    b.add_box((1.28, 0.62, 4.88), (0.68, 0.68, 0.12), mat=2, uv=1.0)
    for x in (-L * 0.5 + 0.09, L * 0.5 - 0.09):
        _gable_wall(b, x, D * 0.5 - 0.05, z1, 4.10, t, 0, 1)
    _gable_roof(b, L + 0.50, D * 0.5 + 0.34, z1, 4.10, 4, 1,
                overhang_x=0.34, rows=0, thickness=0.20)
    return b


def build_shed(M: dict, seed: int = 1009) -> Builder:
    b = _b("G3_Build_Shed_01",
           [M["wood_planks"], M["wood_dark"], M["roof_shingles"],
            M["stone"]])
    L, D = 3.2, 2.6
    yb = D * 0.5
    # back and side walls
    b.add_box((0, yb, 1.275), (L, 0.18, 2.35), mat=0, uv=1.5)
    for x in (-L * 0.5, L * 0.5):
        b.add_box((x, 0.10, 1.10), (0.18, D - 0.10, 2.00), mat=0, uv=1.5)
    for side in (-1, 1):
        yy = yb + side * 0.13
        b.add_box((0, yy, 2.38), (L + 0.06, 0.07, 0.12), mat=1, uv=1.4)
        for x in (-L * 0.5, -0.55, 0.55, L * 0.5):
            b.add_box((x, yy, 1.16), (0.10, 0.07, 2.10), mat=1, uv=1.2)
    for x in (-L * 0.5, L * 0.5):
        for side in (-1, 1):
            xx = x + side * 0.11
            b.add_box((xx, 0.10, 1.08), (0.07, D - 0.35, 1.96),
                      mat=1, uv=1.2)
    # front posts and plate
    for x in (-L * 0.5 + 0.08, L * 0.5 - 0.08):
        b.add_box((x, -D * 0.5 + 0.05, 1.02), (0.18, 0.18, 2.04),
                  mat=1, uv=1.2)
        _beam(b, (x, -D * 0.5 + 0.05, 1.85), (x, yb - 0.05, 2.38),
              0.10, 0.10, 1, 1.2)
    b.add_box((0, -D * 0.5 + 0.05, 2.00), (L - 0.12, 0.16, 0.18),
              mat=1, uv=1.3)
    # mono-pitch roof, high at the back
    slope = math.atan2(0.62, D + 0.35)
    b.add_box((0, 0, 2.22), (L + 0.55, 3.15, 0.13),
              rotation=(slope, 0, 0), mat=2, uv=1.5)
    for i in range(6):
        t = (i + 0.5) / 6
        y = -(D + 0.35) * 0.5 + (D + 0.35) * t
        z = 2.22 - 0.31 + 0.62 * t + 0.080 + i * 0.003
        b.add_box((0, y, z), (L + 0.45 - i * 0.016,
                              3.15 / 6 * 1.04, 0.028),
                  rotation=(slope, 0, 0), mat=2, uv=1.5)
    # firewood stack inside
    rng = random.Random(seed)
    for row in range(3):
        for i in range(4):
            x = -0.90 + i * 0.26 + (0.13 if row % 2 else 0)
            b.add_tube([(x, 0.55, 0.22 + row * 0.20),
                        (x, 1.12, 0.22 + row * 0.20)],
                       [0.085, 0.080], sides=7, mat=1, cap=True,
                       uv_scale=1.0, noise_amt=0.04, seed=seed + row * 7 + i)
    b.add_box((-1.05, -0.55, 0.26), (0.55, 0.55, 0.52), mat=1, uv=1.1)
    b.add_box((-1.05, -0.55, 0.54), (0.60, 0.60, 0.08), mat=3, uv=1.1)
    b.add_box((0.90, -0.42, 0.75), (1.0, 0.42, 0.08), mat=1, uv=1.2)
    for x in (0.48, 1.32):
        b.add_box((x, -0.42, 0.40), (0.08, 0.30, 0.78), mat=1, uv=1.2)
    return b


# ---------------------------------------------------------------------------
# ruins
# ---------------------------------------------------------------------------

def build_ruin_tower(M: dict, seed: int = 1010) -> Builder:
    b = _b("G3_Build_RuinTower_01",
           [M["stone"], M["moss"], M["rock"], M["cave_dark"]])
    rng = random.Random(seed)
    R = 1.92
    courses = 15
    block_h = 0.42
    windows = ((math.pi * 0.50, 4.12, 4.86),
               (math.pi * 1.18, 3.28, 3.98))
    for c in range(courses):
        z = 0.08 + c * block_h
        count = 16
        for i in range(count):
            a = math.tau * i / count + (math.pi / count if c % 2 else 0.0)
            # door gap on the south side
            door_zone = abs(((a - (-math.pi * 0.5) + math.pi) % math.tau) - math.pi)
            if z < 2.42 and door_zone < 0.42:
                continue
            # real window slits
            skip = False
            for wa, wz0, wz1 in windows:
                wz = abs(((a - wa + math.pi) % math.tau) - math.pi)
                if wz < 0.22 and z + block_h > wz0 and z < wz1:
                    skip = True
                    break
            if skip:
                continue
            # broken crown: per-angle height limit
            limit = 6.10 + 0.65 * math.sin(a * 3.0 + 0.4) + rng.uniform(-0.35, 0.35)
            if z > limit:
                continue
            rad = R + rng.uniform(-0.035, 0.035)
            b.add_box((math.cos(a) * rad, math.sin(a) * rad,
                       z + block_h * 0.5),
                      (0.62, 0.56, block_h - 0.006),
                      rotation=(0, 0, a + math.pi * 0.5),
                      mat=0, uv=0.9)
    # door jambs and lintel
    for side in (-1, 1):
        b.add_box((side * 0.83, -R - 0.02, 1.24), (0.34, 0.66, 2.48),
                  mat=0, uv=0.9)
    b.add_box((0, -R - 0.02, 2.55), (2.10, 0.68, 0.34), mat=0, uv=0.9)
    b.add_box((0, -R + 0.38, 1.20), (1.52, 0.10, 2.38), mat=3, uv=1.0)
    # window slits: dark backing and proud stone sill/lintel
    for a, z0, z1 in windows:
        zc = (z0 + z1) * 0.5
        b.add_box((math.cos(a) * (R - 0.04), math.sin(a) * (R - 0.04), zc),
                  (0.58, 0.07, z1 - z0 + 0.06),
                  rotation=(0, 0, a + math.pi * 0.5), mat=3, uv=1.0)
        for zz in (z0 - 0.09, z1 + 0.09):
            b.add_box((math.cos(a) * (R + 0.02), math.sin(a) * (R + 0.02), zz),
                      (0.78, 0.62, 0.17),
                      rotation=(0, 0, a + math.pi * 0.5), mat=0, uv=0.9)
    # interior floor
    seg = 20
    verts = [(0, 0, 0.06)]
    for i in range(seg):
        a = math.tau * i / seg
        verts.append((math.cos(a) * (R - 0.25), math.sin(a) * (R - 0.25), 0.06))
    faces = [(0, i + 1, (i + 1) % seg + 1) for i in range(seg)]
    uvs = []
    for i in range(seg):
        a0 = i * math.tau / seg
        a1 = (i + 1) * math.tau / seg
        uvs.append([(0.5, 0.5),
                    (0.5 + 0.5 * math.cos(a0), 0.5 + 0.5 * math.sin(a0)),
                    (0.5 + 0.5 * math.cos(a1), 0.5 + 0.5 * math.sin(a1))])
    b.add(verts, faces, 0, uvs)
    # rubble and moss
    for i in range(9):
        a = rng.uniform(0, math.tau)
        d = R + rng.uniform(0.55, 1.10)
        b.add_rock((math.cos(a) * d, math.sin(a) * d, 0),
                   (rng.uniform(0.20, 0.42), rng.uniform(0.18, 0.36),
                    rng.uniform(0.12, 0.30)),
                   seed=seed + 30 + i, subdiv=2, mat=2, moss_mat=1, moss=True,
                   uv_scale=0.4)
    for i in range(6):
        a = rng.uniform(0, math.tau)
        z = rng.uniform(3.0, 5.2)
        b.add_sphere((math.cos(a) * (R + 0.26), math.sin(a) * (R + 0.26), z),
                     rng.uniform(0.10, 0.22), mat=1, subdiv=1,
                     scale=(0.7, 1.3, 0.6), smooth=True)
    return b


def build_ruin_wall(M: dict, seed: int = 1011) -> Builder:
    b = _b("G3_Build_RuinWall_01",
           [M["stone"], M["moss"], M["rock"]])
    rng = random.Random(seed)
    depth = 0.72
    # piers built from staggered stone courses with real joints
    for side in (-1, 1):
        max_h = 3.90 if side < 0 else 3.20
        rows = int(max_h / 0.42)
        for r in range(rows):
            z = 0.06 + r * 0.42
            count = 3
            for i in range(count):
                x0 = 1.12 + i * 0.53
                x = side * (x0 + 0.26)
                if z + 0.40 > max_h + rng.uniform(-0.16, 0.04):
                    continue
                if r >= rows - 2 and rng.random() < 0.22:
                    continue
                d = depth + rng.uniform(-0.018, 0.018)
                b.add_box((x, 0, z + 0.20), (0.535, d, 0.43),
                          rotation=(0, 0, rng.uniform(-0.012, 0.012)),
                          mat=0, uv=0.9)
    # semicircular arch made of true wedge-shaped voussoirs
    spring = 1.95
    inner_r, outer_r = 1.15, 1.72
    seg = 11
    for i in range(seg):
        a0 = math.pi * i / seg
        a1 = math.pi * (i + 1) / seg
        y0, y1 = -depth * 0.5, depth * 0.5
        pts = [
            (math.cos(a0) * inner_r, y0, spring + math.sin(a0) * inner_r),
            (math.cos(a0) * outer_r, y0, spring + math.sin(a0) * outer_r),
            (math.cos(a1) * outer_r, y0, spring + math.sin(a1) * outer_r),
            (math.cos(a1) * inner_r, y0, spring + math.sin(a1) * inner_r),
            (math.cos(a0) * inner_r, y1, spring + math.sin(a0) * inner_r),
            (math.cos(a0) * outer_r, y1, spring + math.sin(a0) * outer_r),
            (math.cos(a1) * outer_r, y1, spring + math.sin(a1) * outer_r),
            (math.cos(a1) * inner_r, y1, spring + math.sin(a1) * inner_r),
        ]
        faces = [(0, 1, 2, 3), (4, 7, 6, 5),
                 (0, 4, 5, 1), (1, 5, 6, 2),
                 (2, 6, 7, 3), (3, 7, 4, 0)]
        uvs = [[(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)] for _ in faces]
        b.add(pts, faces, 0, uvs)
    # keystone, deliberately proud of the arch
    b.add_box((0, -0.01, spring + 1.43), (0.36, depth + 0.06, 0.44),
              mat=0, uv=0.9)
    # surviving masonry above the arch and on the taller pier
    for x, z, w, h in ((-0.62, 3.70, 0.56, 0.36),
                       (0.48, 3.70, 0.54, 0.36),
                       (-1.70, 3.94, 0.62, 0.38),
                       (2.05, 3.24, 0.58, 0.36)):
        b.add_box((x, 0, z), (w, depth - 0.02, h),
                  rotation=(0, 0, rng.uniform(-0.02, 0.02)), mat=0, uv=0.9)
    # moss and rubble
    for i in range(9):
        x = rng.uniform(-2.6, 2.6)
        z = rng.uniform(0.3, 3.2)
        if abs(x) < 1.28 and z < 2.9:
            continue
        if abs(x) > 1.2 and z > (3.9 if x < 0 else 3.2):
            continue
        b.add_sphere((x, rng.choice((-0.37, 0.37)), z),
                     rng.uniform(0.10, 0.20), mat=1, subdiv=1,
                     scale=(1.2, 0.35, 0.9), smooth=True)
    for i in range(8):
        b.add_rock((rng.uniform(-3.2, 3.2), rng.uniform(-1.2, 1.2), 0),
                   (rng.uniform(0.18, 0.40), rng.uniform(0.16, 0.34),
                    rng.uniform(0.10, 0.26)),
                   seed=seed + 40 + i, subdiv=2, mat=2, moss_mat=1, moss=True,
                   uv_scale=0.4)
    # a couple of large fallen blocks
    for i, (x, y, rz) in enumerate(((-2.9, -0.8, 0.3), (2.9, 0.7, -0.4))):
        b.add_box((x, y, 0.20), (0.62, 0.50, 0.38),
                  rotation=(0, 0, rz), mat=0, uv=0.9)
    return b


# ---------------------------------------------------------------------------
# interiors and furniture
# ---------------------------------------------------------------------------

def _add_fireplace(b: Builder, cx: float, back_y: float, scale: float = 1.0,
                   stone: int = 0, dark: int = 1, ember: int = 2):
    """Fireplace against a wall whose inner face is back_y (room side)."""
    w = 1.9 * scale
    d = 0.72 * scale
    h = 2.75 * scale
    front = back_y - d * 0.55
    b.add_box((cx, front, 0.13 * scale), (w + 0.20, d + 0.18, 0.26 * scale),
              mat=stone, uv=0.9)
    for side in (-1, 1):
        b.add_box((cx + side * (w * 0.5 - 0.20 * scale), front + d * 0.10,
                   0.92 * scale),
                  (0.40 * scale, d, 1.55 * scale), mat=stone, uv=0.9)
    b.add_box((cx, back_y - 0.05, 1.05 * scale),
              (w - 0.70 * scale, 0.22, 1.80 * scale), mat=stone, uv=0.9)
    b.add_box((cx, front - 0.04, 0.88 * scale),
              (w - 0.62 * scale, 0.10, 1.10 * scale), mat=dark, uv=1.0)
    b.add_box((cx, front - 0.11, 1.48 * scale),
              (w + 0.12, 0.30, 0.20 * scale), mat=stone, uv=0.9)
    # corbelled stone hood
    hood = ((1.65, 0.78), (1.38, 0.68), (1.10, 0.58), (0.82, 0.48),
            (0.58, 0.40))
    zz = 1.55
    for i, (hw, hd) in enumerate(hood):
        hh = 0.34 if i < len(hood) - 1 else 0.42
        # step the back faces into the wall so the stacked hood blocks do not
        # share one coplanar back plane
        b.add_box((cx, back_y - hd * 0.5 + i * 0.009,
                   (zz + hh * 0.5) * scale),
                  (hw * scale, hd * scale, hh * scale), mat=stone, uv=0.9)
        zz += hh * 0.92
    b.add_box((cx, back_y - 0.24, h * 0.98), (0.48 * scale, 0.36,
              0.18 * scale), mat=stone, uv=0.9)
    # embers and logs
    b.add_box((cx, front - 0.02, 0.35 * scale), (0.78 * scale, 0.28,
              0.10 * scale), mat=ember, uv=0.8)
    for i in range(3):
        b.add_tube([(cx - 0.34 + i * 0.02, front - 0.08, 0.40 + i * 0.05),
                    (cx + 0.30 - i * 0.03, front - 0.08, 0.42 + i * 0.05)],
                   [0.06, 0.055], sides=6, mat=0, cap=True, uv_scale=0.8,
                   noise_amt=0.05, seed=90 + i)


def _add_table(b: Builder, cx: float, cy: float, wood: int, dark: int,
               cloth: int | None = None, scale: float = 1.0):
    w, d, h = 1.55 * scale, 0.85 * scale, 0.76 * scale
    for i in range(4):
        x = cx - w * 0.42 + i * w * 0.28
        b.add_box((x, cy, h - 0.045 * scale), (w * 0.27, d, 0.08 * scale),
                  mat=wood, uv=1.3)
    for side in (-1, 1):
        x = cx + side * (w * 0.5 - 0.18 * scale)
        b.add_box((x, cy, h * 0.5), (0.14 * scale, d * 0.75, h),
                  mat=dark, uv=1.2)
        b.add_box((x, cy, 0.16 * scale), (0.34 * scale, d * 0.80, 0.12 * scale),
                  mat=dark, uv=1.2)
    b.add_box((cx, cy, h * 0.34), (w * 0.78, 0.12 * scale, 0.12 * scale),
              mat=dark, uv=1.2)
    # two benches
    for side in (-1, 1):
        yy = cy + side * (d * 0.5 + 0.28 * scale)
        b.add_box((cx, yy, 0.44 * scale), (w * 0.92, 0.28 * scale,
                  0.07 * scale), mat=wood, uv=1.3)
        for xx in (cx - w * 0.38, cx + w * 0.38):
            b.add_box((xx, yy, 0.22 * scale), (0.10 * scale, 0.24 * scale,
                      0.44 * scale), mat=dark, uv=1.2)
    if cloth is not None:
        b.add_box((cx, cy, 0.145), (w * 0.75, d * 0.65, 0.018),
                  mat=cloth, uv=1.0)
    # bowls and cups
    for side in (-1, 1):
        x = cx + side * 0.28 * scale
        y = cy - 0.05 * scale
        b.add_tube([(x, y, h + 0.02), (x, y, h + 0.07)],
                   [0.13 * scale, 0.16 * scale], sides=10, mat=wood,
                   cap=True, uv_scale=0.8, noise_amt=0.0)
        b.add_tube([(x, y, h + 0.045), (x, y, h + 0.046)],
                   [0.105 * scale, 0.105 * scale], sides=10, mat=dark,
                   cap=True, uv_scale=0.8, noise_amt=0.0)


def _add_bed(b: Builder, cx: float, cy: float, wood: int, dark: int,
             cloth: int, fur: int, straw: int, iron: int, rot: float = 0.0):
    """Rustic Gothic-style plank bed with a straw sack and wool blankets."""
    w, l = 1.18, 2.08
    ca, sa = math.cos(rot), math.sin(rot)

    def pt(lx, ly, lz):
        return (cx + lx * ca - ly * sa, cy + lx * sa + ly * ca, lz)

    # corner posts: tall at the head (+Y), lower at the foot (-Y)
    for lx in (-w * 0.5 + 0.07, w * 0.5 - 0.07):
        p = pt(lx, l * 0.5 - 0.09, 0.58)
        b.add_box(p, (0.09, 0.09, 1.16), rotation=(0, 0, rot),
                  mat=dark, uv=1.2)
        p = pt(lx, -l * 0.5 + 0.09, 0.42)
        b.add_box(p, (0.09, 0.09, 0.84), rotation=(0, 0, rot),
                  mat=dark, uv=1.2)
    # long side rails and low stretchers
    for lx in (-w * 0.5 + 0.07, w * 0.5 - 0.07):
        p = pt(lx, 0, 0.40)
        b.add_box(p, (0.08, l - 0.18, 0.12), rotation=(0, 0, rot),
                  mat=dark, uv=1.2)
        p = pt(lx, 0, 0.17)
        b.add_box(p, (0.06, l - 0.20, 0.07), rotation=(0, 0, rot),
                  mat=dark, uv=1.2)
    # head and foot rails between the posts
    p = pt(0, l * 0.5 - 0.09, 0.44)
    b.add_box(p, (w - 0.14, 0.08, 0.10), rotation=(0, 0, rot),
              mat=dark, uv=1.2)
    p = pt(0, -l * 0.5 + 0.09, 0.40)
    b.add_box(p, (w - 0.14, 0.08, 0.09), rotation=(0, 0, rot),
              mat=dark, uv=1.2)
    # vertical headboard planks
    for i in range(6):
        lx = -w * 0.5 + 0.13 + i * (w - 0.26) / 5
        p = pt(lx, l * 0.5 - 0.055, 0.76)
        b.add_box(p, (0.13, 0.055, 0.60), rotation=(0, 0, rot),
                  mat=wood, uv=1.3)
    p = pt(0, l * 0.5 - 0.055, 1.06)
    b.add_box(p, (w + 0.04, 0.10, 0.10), rotation=(0, 0, rot),
              mat=dark, uv=1.2)
    # shorter footboard planks
    for i in range(5):
        lx = -w * 0.5 + 0.14 + i * (w - 0.28) / 4
        p = pt(lx, -l * 0.5 + 0.055, 0.60)
        b.add_box(p, (0.14, 0.055, 0.34), rotation=(0, 0, rot),
                  mat=wood, uv=1.3)
    p = pt(0, -l * 0.5 + 0.055, 0.79)
    b.add_box(p, (w + 0.02, 0.10, 0.08), rotation=(0, 0, rot),
              mat=dark, uv=1.2)
    # loose plank platform
    for i in range(5):
        ly = -l * 0.5 + 0.17 + i * (l - 0.34) / 4
        p = pt(0, ly, 0.46)
        b.add_box(p, (w - 0.18, 0.31, 0.055), rotation=(0, 0, rot),
                  mat=wood, uv=1.3)
    # straw sack mattress, slightly irregular
    p = pt(0, 0.03, 0.58)
    b.add_box(p, (w - 0.16, l - 0.28, 0.18), rotation=(0, 0, rot),
              mat=straw, uv=1.5)
    # linen sheet, folded back at the head
    p = pt(0, 0.02, 0.675)
    b.add_box(p, (w - 0.10, l - 0.32, 0.025), rotation=(0, 0, rot),
              mat=cloth, uv=1.3)
    p = pt(0, l * 0.5 - 0.44, 0.70)
    b.add_box(p, (w - 0.10, 0.22, 0.045), rotation=(0, 0, rot),
              mat=cloth, uv=1.3)
    # heavy wool blanket over the lower half, with folds
    p = pt(0, -l * 0.20, 0.70)
    b.add_box(p, (w - 0.08, l * 0.50, 0.10), rotation=(0, 0, rot),
              mat=fur, uv=1.4)
    for i in range(3):
        p = pt(-w * 0.28 + i * w * 0.28, -l * 0.20 + i * 0.025,
               0.755 + i * 0.004)
        b.add_box(p, (w * 0.26, l * 0.44, 0.04),
                  rotation=(0, 0, rot + 0.015 * (i - 1)), mat=fur, uv=1.4)
    # soft canvas pillow at the head
    p = pt(0, l * 0.5 - 0.33, 0.72)
    b.add_sphere(p, 0.18, mat=cloth, subdiv=2,
                 scale=(1.7, 1.0, 0.45), smooth=True)
    # folded fur throw and a rolled blanket at the foot
    p = pt(0, -l * 0.5 + 0.30, 0.77)
    b.add_box(p, (w - 0.24, 0.44, 0.06), rotation=(0, 0, rot + 0.04),
              mat=fur, uv=1.4)
    b.add_tube([pt(-w * 0.34, -l * 0.5 + 0.20, 0.80),
                pt(w * 0.34, -l * 0.5 + 0.20, 0.80)],
               [0.075, 0.075], sides=8, mat=fur, cap=True,
               uv_scale=1.0, noise_amt=0.02, seed=77)
    # a few iron nails at the headboard
    for lx in (-w * 0.5 + 0.07, w * 0.5 - 0.07):
        p = pt(lx, l * 0.5 - 0.055, 0.99)
        b.add_sphere(p, 0.018, mat=iron, subdiv=1, smooth=True)


def build_interior_room(M: dict, seed: int = 1012) -> Builder:
    b = _b("G3_Build_Interior_Room_01",
           [M["stone"], M["wood_dark"], M["plaster"], M["wood_planks"],
            M["canvas"], M["window_dark"], M["iron"], M["ember"],
            M["leather"], M["moss"], M["straw"], M["linen"]], smooth=False)
    W, D = 5.0, 4.2
    z0, z1 = 0.13, 2.85
    t = 0.22
    yb = D * 0.5
    xl = -W * 0.5
    # stone floor with gaps between slabs
    b.add_box((0, -0.02, 0.025), (W - 0.06, D - 0.06, 0.05), mat=0, uv=1.0)
    cols, rows = 6, 5
    for i in range(cols):
        for j in range(rows):
            x = -W * 0.5 + (i + 0.5) * W / cols
            y = -D * 0.5 + (j + 0.5) * D / rows
            b.add_box((x, y, 0.09), (W / cols - 0.035, D / rows - 0.035,
                      0.08), mat=0, uv=1.1)
    # back wall with a window
    _box(b, (0, yb, (z0 + z1) * 0.5), (W, t, z1 - z0), mat=2, uv=1.8)
    # left wall with a real door opening; its top sits a little below the
    # back wall so the two top faces do not fight at the corner
    z1l = z1 - 0.02
    _box(b, (xl, -1.30, (z0 + z1l) * 0.5), (t, 1.60, z1l - z0),
         mat=2, uv=1.8)
    _box(b, (xl, 1.34, (z0 + z1l) * 0.5), (t, 1.52, z1l - z0),
         mat=2, uv=1.8)
    _box(b, (xl, 0.02, 2.61), (t, 1.04, 0.44), mat=2, uv=1.8)
    # timber on the inner faces
    yy = yb - (t * 0.5 + 0.035)
    b.add_box((0, yy, z1 - 0.08), (W + 0.06, 0.07, 0.14), mat=1, uv=1.5)
    b.add_box((0, yy, z0 + 0.08), (W + 0.06, 0.07, 0.13), mat=1, uv=1.5)
    for x in (-W * 0.5, -1.40, -0.25, 1.00, 2.50):
        b.add_box((x, yy - 0.006, (z0 + z1) * 0.5), (0.11, 0.07, z1 - z0),
                  mat=1, uv=1.2)
    xx = xl + (t * 0.5 + 0.035)
    b.add_box((xx, 0, z1 - 0.074), (0.07, D + 0.06, 0.14), mat=1, uv=1.5)
    for y in (-D * 0.5, -0.55, 0.60, D * 0.5):
        b.add_box((xx + 0.006, y, (z0 + z1l) * 0.5),
                  (0.07, 0.11, z1l - z0), mat=1, uv=1.2)
    # corner post proud of both walls
    b.add_box((xl, yb, 1.55), (0.26, 0.26, 2.80), mat=1, uv=1.2)
    # door in the left wall, opened into the room
    _door_frame(b, (xl + t * 0.5, 0.02, 1.27), 1.08, 2.24, 1, "right",
                threshold_mat=0)
    _door_leaf(b, (xl + 0.10, -0.49, z0 + 0.01), 0.98, 2.18, -1.02,
               1, 6, planks=4, handle=True)
    b.add_box((xl - 0.28, 0.02, 0.14), (0.56, 1.44, 0.24), mat=0, uv=1.0)
    # window and shutters on the inner wall face
    _window(b, (1.98, yb - t * 0.5, 1.82), 0.76, 0.86, "front", 5, 1,
            shutters=True, shutter_mat=1)
    # fireplace, table, bed
    _add_fireplace(b, -0.35, yb - t * 0.5, 1.0, 0, 5, 7)
    _add_table(b, 1.20, -0.15, 3, 1, cloth=4, scale=1.0)
    _add_bed(b, -1.68, -1.12, 3, 1, 11, 8, 10, 6, rot=0.0)
    # rug
    b.add_box((0.95, 0.75, 0.143), (2.40, 1.55, 0.015), mat=4, uv=1.1)
    # ceiling beams
    for x in (-1.55, 0.0, 1.55):
        b.add_box((x, 0, z1 + 0.09), (0.18, D + 0.20, 0.18), mat=1, uv=1.3)
    b.add_box((0, yb - 0.02, z1 + 0.02), (W + 0.08, 0.12, 0.10),
              mat=1, uv=1.4)
    b.add_box((xl + 0.02, -0.07, z1 + 0.028), (0.12, D - 0.06, 0.10),
              mat=1, uv=1.4)
    # a few wall pegs
    for z in (1.62, 1.90):
        b.add_tube([(xl + 0.14, -0.95, z), (xl + 0.34, -0.95, z)],
                   [0.035, 0.025], sides=6, mat=1, cap=True, uv_scale=0.5,
                   noise_amt=0.0)
    return b


def build_interior_wall(M: dict, seed: int = 1013) -> Builder:
    b = _b("G3_Build_Interior_Wall_01",
           [M["plaster"], M["wood_dark"], M["iron"], M["stone"]])
    L, H, t = 3.7, 2.8, 0.22
    z0 = 0.10
    # left, right and header panels around a 1.04 m door
    _box(b, (-1.19, 0, (z0 + H) * 0.5), (1.32, t, H - z0), mat=0, uv=1.8)
    _box(b, (1.19, 0, (z0 + H) * 0.5), (1.32, t, H - z0), mat=0, uv=1.8)
    _box(b, (0, 0, 2.58), (1.06, t, 0.44), mat=0, uv=1.8)
    for side in (-1, 1):
        yy = side * (t * 0.5 + 0.032)
        b.add_box((0, yy, H - 0.055), (L + 0.08, 0.07, 0.14), mat=1, uv=1.5)
        for x0, x1 in ((-L * 0.5 + 0.02, -0.52), (0.52, L * 0.5 - 0.02)):
            b.add_box(((x0 + x1) * 0.5, yy, z0 + 0.07),
                      (x1 - x0, 0.07, 0.13), mat=1, uv=1.5)
        for x in (-L * 0.5, -1.15, -0.52, 0.52, 1.15, L * 0.5):
            b.add_box((x, yy + side * 0.006, (z0 + H) * 0.5),
                      (0.10, 0.07, H - z0), mat=1, uv=1.2)
        _beam(b, (-L * 0.5 + 0.10, yy + side * 0.014, z0 + 0.18),
              (-1.34, yy + side * 0.014, H - 0.20), 0.08, 0.055, 1, 1.2)
        _beam(b, (L * 0.5 - 0.10, yy + side * 0.014, z0 + 0.18),
              (1.34, yy + side * 0.014, H - 0.20), 0.08, 0.055, 1, 1.2)
    # frame and opened door
    _door_frame(b, (0, 0, 1.33), 1.06, 2.16, 1, "front",
                threshold_mat=3, depth=0.34)
    _door_leaf(b, (-0.50, -0.02, z0 + 0.01), 1.02, 2.06, 0.95,
               1, 2, planks=4, handle=True)
    return b


def build_fireplace(M: dict, seed: int = 1014) -> Builder:
    b = _b("G3_Build_Fireplace_01",
           [M["stone"], M["cave_dark"], M["ember"], M["moss"]])
    _add_fireplace(b, 0.0, 0.55, 1.0, 0, 1, 2)
    # back and side stone skin so it reads from all angles
    b.add_box((0, 0.72, 1.28), (2.15, 0.36, 2.56), mat=0, uv=0.9)
    for side in (-1, 1):
        b.add_box((side * 1.10, 0.28, 1.20), (0.36, 0.90, 2.40),
                  mat=0, uv=0.9)
    for i in range(4):
        b.add_box((-1.0 + i * 0.64, 0.92, 2.80 + (i % 2) * 0.10),
                  (0.62, 0.40, 0.26), mat=0, uv=0.9)
    b.add_box((0, 0.92, 3.12), (2.40, 0.46, 0.22), mat=0, uv=0.9)
    for i in range(4):
        a = i * math.tau / 4 + 0.4
        b.add_sphere((math.cos(a) * 0.92, 0.28 + math.sin(a) * 0.30,
                      1.95 + (i % 2) * 0.45), 0.16, mat=3, subdiv=1,
                     scale=(1.4, 0.5, 0.7), smooth=True)
    return b


def build_table(M: dict, seed: int = 1015) -> Builder:
    b = _b("G3_Build_Table_01",
           [M["wood_planks"], M["wood_dark"], M["canvas"]])
    _add_table(b, 0.0, 0.0, 0, 1, cloth=None, scale=1.05)
    return b


def build_bed(M: dict, seed: int = 1016) -> Builder:
    b = _b("G3_Build_Bed_01",
           [M["wood_planks"], M["wood_dark"], M["linen"], M["leather"],
            M["straw"], M["iron"]])
    _add_bed(b, 0.0, 0.0, 0, 1, 2, 3, 4, 5, rot=0.0)
    return b


# ---------------------------------------------------------------------------
# door and ladder
# ---------------------------------------------------------------------------

def build_door(M: dict, seed: int = 1017) -> Builder:
    b = _b("G3_Build_Door_01",
           [M["wood_planks"], M["wood_dark"], M["iron"], M["stone"]])
    b.add_box((0, 0, 0.07), (1.46, 0.52, 0.14), mat=3, uv=1.0)
    _door_frame(b, (0, 0, 1.12), 1.14, 2.10, 1, "front", threshold_mat=None)
    _door_leaf(b, (-0.54, -0.02, 0.14), 1.08, 1.98, 0.0, 0, 2,
               planks=5, handle=True)
    # iron strap hinges on the outer face
    for z in (0.55, 1.45):
        b.add_box((-0.16, -0.065, z + 0.14), (0.78, 0.035, 0.075),
                  mat=2, uv=1.2)
        b.add_box((-0.52, -0.072, z + 0.14), (0.13, 0.045, 0.20),
                  mat=2, uv=1.2)
    return b


def build_ladder(M: dict, seed: int = 1018) -> Builder:
    b = _b("G3_Build_Ladder_01",
           [M["wood_dark"], M["wood_planks"], M["iron"]])
    _add_ladder(b, 0.0, 0.0, 0.02, 3.20, 0.72, 0, 1)
    for z in (0.35, 3.05):
        for side in (-1, 1):
            b.add_box((side * 0.36, 0.0, z), (0.11, 0.12, 0.10),
                      mat=2, uv=1.0)
    return b
