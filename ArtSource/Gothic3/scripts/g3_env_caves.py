"""Gothic 3-inspired caves, mines and cliff extensions.

The cave shells are closed, thick-walled tubes, so an opening is a real hole
with a rock rim, not a painted-on dark rectangle.
"""
from __future__ import annotations

import math
import random

from mathutils import Euler, Quaternion, Vector

from g3_env_common import Builder


def _b(name: str, materials: list[str], smooth: bool = False) -> Builder:
    b = Builder(name, materials, smooth=smooth)
    b.recalc = True
    return b


def _beam(b: Builder, p0, p1, width: float, depth: float, mat: int = 0,
          uv: float = 1.2):
    a, c = Vector(p0), Vector(p1)
    d = c - a
    length = d.length
    if length < 1e-6:
        return
    rot = d.to_track_quat("Z", "Y").to_euler()
    b.add_box((a + c) * 0.5, (width, depth, length),
              rotation=(rot.x, rot.y, rot.z), mat=mat, uv_scale=uv)


def _rock_tube(b: Builder, path, inner_r: float, outer_r: float, sides: int,
               seed: int, mat_out: int, mat_in: int, mat_rim: int,
               noise: float = 0.14, ring_scale=(1.0, 1.0), uv_tiles=(1.0, 1.0)):
    """Thick-walled rock tube with a real opening; one closed mesh.

    ring_scale stretches the cross-section on its two local axes, which lets a
    cave mouth be taller than it is wide without moving the floor up.
    """
    rng = random.Random(seed)
    pts = [Vector(p) for p in path]
    n = len(pts)
    tangents = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        tangents.append(t.normalized())

    u = Vector((1.0, 0.0, 0.0))
    if abs(tangents[0].dot(u)) > 0.9:
        u = Vector((0.0, 1.0, 0.0))
    u = (u - tangents[0] * u.dot(tangents[0])).normalized()
    frames = []
    for i, t in enumerate(tangents):
        if i > 0:
            prev = tangents[i - 1]
            axis = prev.cross(t)
            if axis.length > 1e-7:
                u = u.copy()
                u.rotate(Quaternion(axis.normalized(), prev.angle(t)))
        u = (u - t * u.dot(t)).normalized()
        frames.append((u.copy(), t.cross(u).normalized()))

    sx, sz = ring_scale
    inner, outer = [], []
    for i, p in enumerate(pts):
        uu, vv = frames[i]
        ri, ro = [], []
        for j in range(sides):
            a = math.tau * j / sides
            f = 1.0 + rng.uniform(-noise, noise)
            ca, sa = math.cos(a) * f, math.sin(a) * f
            inner_radius = inner_r[i] if isinstance(inner_r, (list, tuple)) else inner_r
            outer_radius = outer_r[i] if isinstance(outer_r, (list, tuple)) else outer_r
            ri.append(p + uu * (ca * inner_radius * sx)
                      + vv * (sa * inner_radius * sz))
            ro.append(p + uu * (ca * outer_radius * sx)
                      + vv * (sa * outer_radius * sz))
        inner.append(ri)
        outer.append(ro)

    verts = []
    bases = []
    for i in range(n):
        bases.append(len(verts))
        verts.extend(inner[i])
        verts.extend(outer[i])

    faces, mats, uvs = [], [], []
    for i in range(n - 1):
        base0, base1 = bases[i], bases[i + 1]
        for j in range(sides):
            j2 = (j + 1) % sides
            # outer wall
            faces.append((base0 + sides + j, base1 + sides + j,
                          base1 + sides + j2, base0 + sides + j2))
            mats.append(mat_out)
            uvs.append([(j / sides, i / (n - 1)),
                        (j / sides, (i + 1) / (n - 1)),
                        ((j + 1) / sides, (i + 1) / (n - 1)),
                        ((j + 1) / sides, i / (n - 1))])
            # inner wall
            faces.append((base0 + j, base0 + j2, base1 + j2, base1 + j))
            mats.append(mat_in)
            uvs.append([(j / sides, i / (n - 1)),
                        ((j + 1) / sides, i / (n - 1)),
                        ((j + 1) / sides, (i + 1) / (n - 1)),
                        (j / sides, (i + 1) / (n - 1))])
    for j in range(sides):
        j2 = (j + 1) % sides
        # start rim and end rim
        faces.append((bases[0] + j, bases[0] + sides + j,
                      bases[0] + sides + j2, bases[0] + j2))
        mats.append(mat_rim)
        uvs.append([(0, 0), (1, 0), (1, 1), (0, 1)])
        last = bases[-1]
        faces.append((last + j, last + j2, last + sides + j2, last + sides + j))
        mats.append(mat_rim)
        uvs.append([(0, 0), (1, 0), (1, 1), (0, 1)])
    b.add(verts, faces, mats, [[(u * uv_tiles[0], v * uv_tiles[1]) for u, v in face] for face in uvs])


def _disk(b: Builder, center, radius: float, mat: int, thickness: float = 0.04,
          sides: int = 24):
    cx, cy, cz = center
    b.add_tube([(cx, cy, cz), (cx, cy + thickness, cz)],
               [radius, radius], sides=sides, mat=mat, cap=True,
               uv_scale=1.0, noise_amt=0.0)


def _stalagmites(b: Builder, cx: float, cy: float, base_z: float,
                 scale: float, mat: int, seed: int, count: int = 7):
    rng = random.Random(seed)
    b.add_rock((cx, cy, base_z), (1.15 * scale, 1.0 * scale, 0.30 * scale),
               seed=seed, subdiv=2, mat=mat, moss=False, uv_scale=0.35)
    for i in range(count):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(0.05, 0.55) * scale
        x = cx + math.cos(a) * d
        y = cy + math.sin(a) * d
        h = rng.uniform(0.55, 2.15) * scale
        r = rng.uniform(0.10, 0.28) * scale
        b.add_cone((x, y, base_z + 0.05), (x + rng.uniform(-0.10, 0.10) * scale,
                                           y + rng.uniform(-0.10, 0.10) * scale,
                                           base_z + h), r, sides=6, mat=mat)


def _crystals(b: Builder, cx: float, cy: float, base_z: float, scale: float,
              rock_mat: int, crystal_mat: int, seed: int, count: int = 6):
    rng = random.Random(seed)
    b.add_rock((cx, cy, base_z), (0.85 * scale, 0.75 * scale, 0.26 * scale),
               seed=seed, subdiv=2, mat=rock_mat, moss=False, uv_scale=0.35)
    for i in range(count):
        a = math.tau * i / count + rng.uniform(-0.22, 0.22)
        d = rng.uniform(0.10, 0.42) * scale
        x = cx + math.cos(a) * d
        y = cy + math.sin(a) * d
        h = rng.uniform(0.42, 1.10) * scale
        r = rng.uniform(0.055, 0.125) * scale
        lean = Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0.05, 0.22)
        b.add_tube([(x, y, base_z + 0.04),
                    (x + lean.x, y + lean.y, base_z + h * 0.55),
                    (x + lean.x * 1.5, y + lean.y * 1.5, base_z + h)],
                   [r, r * 0.85, r * 0.55], sides=6, mat=crystal_mat,
                   cap=True, uv_scale=0.5, noise_amt=0.03, seed=seed + i)
    for i in range(4):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(0.45, 0.72) * scale
        b.add_sphere((cx + math.cos(a) * d, cy + math.sin(a) * d,
                      base_z + 0.10 * scale), rng.uniform(0.05, 0.10) * scale,
                     mat=crystal_mat, subdiv=1, smooth=True)


def _cliff_run(b: Builder, start, end, seed: int, rock_mat: int, moss_mat: int,
               height=(3.2, 6.4), depth=(1.6, 2.6), spacing=1.75):
    s, e = Vector(start), Vector(end)
    d = e - s
    length = d.length
    direction = d.normalized()
    rng = random.Random(seed)
    count = max(2, int(length / spacing) + 1)
    for i in range(count):
        t = (i + 0.5) / count
        p = s + d * t
        h = rng.uniform(*height)
        w = rng.uniform(1.6, 2.5)
        dep = rng.uniform(*depth)
        b.add_rock((p.x, p.y, 0), (w, dep, h), seed=seed + i * 31,
                   subdiv=3, mat=rock_mat, moss_mat=moss_mat, moss=True,
                   uv_scale=0.32)
        if rng.random() < 0.70:
            b.add_rock((p.x + rng.uniform(-0.5, 0.5),
                        p.y + rng.uniform(-0.35, 0.35), h * 0.80),
                       (w * 0.68, dep * 0.66, h * rng.uniform(0.30, 0.55)),
                       seed=seed + 500 + i * 17, subdiv=2, mat=rock_mat,
                       moss_mat=moss_mat, moss=True, uv_scale=0.32)
        if rng.random() < 0.55:
            b.add_rock((p.x + rng.uniform(-0.7, 0.7),
                        p.y - dep * 0.42, 0.0),
                       (rng.uniform(0.35, 0.75), rng.uniform(0.30, 0.60),
                        rng.uniform(0.30, 0.70)),
                       seed=seed + 900 + i * 13, subdiv=2, mat=rock_mat,
                       moss_mat=moss_mat, moss=True, uv_scale=0.32)


# ---------------------------------------------------------------------------
# cave entrance and tunnel
# ---------------------------------------------------------------------------

def build_cave_entrance(M: dict, seed: int = 1101, playable: bool = False) -> Builder:
    b = _b("G3_Cave_Entrance_01",
           [M["cave_rock"], M["cave_rock_dark"], M["cave_dark"],
            M["moss"], M["rock"]])
    rng = random.Random(seed)
    # cave floor and a dark interior wall, with a real gap between the rocks
    b.add_box((0, -0.10, 0.16), (2.70, 4.20, 0.32), mat=1, uv=0.8)
    if not playable:
        b.add_box((0, 1.55, 2.20), (3.20, 0.10, 4.00), mat=2, uv=1.0)
    # massive shoulders
    for side in (-1, 1):
        b.add_rock((side * 2.90, 0.55, 0.0),
                   (1.35, 2.00, 2.40), seed=seed + side * 20, subdiv=3,
                   mat=0, moss_mat=3, moss=True, uv_scale=0.30)
        b.add_rock((side * 2.35, -0.85, 0.0),
                   (0.95, 1.30, 1.65), seed=seed + side * 40, subdiv=2,
                   mat=0, moss_mat=3, moss=True, uv_scale=0.30)
        b.add_rock((side * 2.15, 0.75, 2.60),
                   (1.10, 1.55, 1.00), seed=seed + side * 60, subdiv=2,
                   mat=0, moss_mat=3, moss=True, uv_scale=0.30)
    # rock brow over the mouth
    b.add_rock((-1.05, 0.65, 3.30), (1.95, 1.70, 0.90), seed=seed + 100,
               subdiv=3, mat=0, moss_mat=3, moss=True, uv_scale=0.30)
    b.add_rock((1.15, 0.75, 3.10), (1.75, 1.60, 0.85), seed=seed + 110,
               subdiv=2, mat=0, moss_mat=3, moss=True, uv_scale=0.30)
    # broken boulders framing the approach
    for i, (x, y, sx, sy, sz) in enumerate(((-2.35, -2.15, 0.70, 0.65, 0.55),
                                             (-1.55, -2.45, 0.45, 0.40, 0.35),
                                             (1.65, -2.40, 0.50, 0.42, 0.38),
                                             (2.45, -2.10, 0.75, 0.65, 0.58))):
        b.add_rock((x, y, 0), (sx, sy, sz), seed=seed + 200 + i,
                   subdiv=2, mat=0, moss_mat=3, moss=True, uv_scale=0.30)
    # dim stalagmites just inside the mouth
    for i, (x, y, h, r) in enumerate(((-0.85, 0.95, 0.90, 0.16),
                                      (0.90, 1.15, 0.70, 0.13))):
        b.add_cone((x, y, 0.32), (x + 0.05, y, 0.32 + h), r, sides=6,
                   mat=1)
    # a little rubble and moss along the top
    for i in range(5):
        b.add_sphere((rng.uniform(-2.0, 2.0), rng.uniform(0.2, 1.0),
                      rng.uniform(2.9, 3.8)), rng.uniform(0.10, 0.20),
                     mat=3, subdiv=1, scale=(1.3, 1.0, 0.6), smooth=True)
    return b


def build_cave_tunnel(M: dict, seed: int = 1102) -> Builder:
    b = _b("G3_Cave_Tunnel_01",
           [M["cave_rock"], M["cave_rock_dark"], M["cave_dark"],
            M["moss"]])
    path = [(0, -2.1, 1.55), (0.10, -0.6, 1.52), (-0.08, 0.8, 1.50),
            (0.06, 2.1, 1.48)]
    _rock_tube(b, path, 1.34, 2.35, 12, seed, 0, 1, 0, noise=0.08)
    b.add_box((0, 0, 0.25), (1.15, 4.30, 0.50), mat=1, uv=0.8)
    rng = random.Random(seed)
    for i in range(8):
        a = math.tau * i / 8 + rng.uniform(-0.2, 0.2)
        if math.sin(a) < -0.50:
            continue
        d = rng.uniform(2.3, 2.9)
        b.add_rock((math.cos(a) * d, rng.uniform(-1.8, 1.8),
                    rng.uniform(0.8, 2.2)),
                   (rng.uniform(0.8, 1.4), rng.uniform(0.8, 1.5),
                    rng.uniform(0.9, 1.8)),
                   seed=seed + 30 + i, subdiv=2, mat=0, moss_mat=3, moss=True,
                   uv_scale=0.32)
    return b


def build_cave_chamber(M: dict, seed: int = 1103) -> Builder:
    b = _b("G3_Cave_Chamber_01",
           [M["cave_rock"], M["cave_rock_dark"], M["cave_dark"],
            M["moss"], M["rock"], "G3_ENV_Water", M["crystal"]])
    path = [(0, -3.0, 1.85), (0.1, -1.2, 1.92), (-0.1, 1.0, 1.88),
            (0, 3.0, 1.85)]
    _rock_tube(b, path, 3.00, 4.38, 16, seed, 0, 0, 0, noise=0.08)
    _disk(b, (0, 2.86, 1.85), 3.50, 2, 0.06, 28)
    b.add_box((0, 0, 0.24), (4.05, 6.0, 0.48), mat=1, uv=0.7)
    # broken rock floor and a lip hiding the cutaway slab edge
    for i, (x, y, sx, sy) in enumerate(((-1.35, -2.1, 0.85, 0.65),
                                         (0.15, -2.35, 1.0, 0.55),
                                         (1.45, -1.85, 0.75, 0.60),
                                         (-0.65, 0.10, 0.90, 0.70),
                                         (1.20, 1.85, 0.85, 0.65),
                                         (-1.55, 2.15, 0.80, 0.60))):
        b.add_rock((x, y, 0.46), (sx, sy, 0.16), seed=seed + 150 + i,
                   subdiv=2, mat=4, moss=False, uv_scale=0.32)
    for i, x in enumerate((-1.85, -0.60, 0.65, 1.85)):
        b.add_rock((x, -2.95, 0.02), (rng_size(seed + 170 + i),
                                     rng_size(seed + 180 + i) * 0.8,
                                     rng_size(seed + 190 + i) * 0.65),
                   seed=seed + 190 + i, subdiv=2, mat=4, moss_mat=3, moss=True,
                   uv_scale=0.32)
    # pool
    b.add_box((-1.25, 0.55, 0.51), (2.10, 1.55, 0.03), mat=5, uv=0.8)
    for i in range(7):
        a = math.tau * i / 7
        b.add_rock((-1.25 + math.cos(a) * 1.15, 0.55 + math.sin(a) * 0.88, 0),
                   (rng_size(seed + i), rng_size(seed + i + 9),
                    rng_size(seed + i + 18) * 0.8),
                   seed=seed + 200 + i, subdiv=2, mat=4, moss_mat=3, moss=True,
                   uv_scale=0.32)
    _stalagmites(b, 1.55, 1.15, 0.48, 1.25, 0, seed + 300, 8)
    _stalagmites(b, -1.85, -1.35, 0.48, 0.95, 0, seed + 400, 6)
    _stalagmites(b, 1.10, -1.85, 0.48, 0.75, 0, seed + 450, 5)
    _crystals(b, 1.00, -1.05, 0.48, 1.45, 4, 6, seed + 500, 8)
    _crystals(b, -1.35, -0.95, 0.48, 0.95, 4, 6, seed + 550, 5)
    # stalactites hanging from the vault
    rng = random.Random(seed + 600)
    for i in range(9):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(0.3, 2.0)
        x = math.cos(a) * d
        y = rng.uniform(-1.8, 1.8)
        top = 1.85 + math.sqrt(max(0.1, 3.0 ** 2 - d * d)) - 0.10
        h = rng.uniform(0.55, 1.65)
        b.add_cone((x, y, top), (x + rng.uniform(-0.12, 0.12),
                                 y + rng.uniform(-0.12, 0.12), top - h),
                   rng.uniform(0.10, 0.24), sides=6, mat=0)
    # outer boulders
    for i in range(10):
        a = rng.uniform(0, math.tau)
        d = rng.uniform(3.9, 4.8)
        b.add_rock((math.cos(a) * d, rng.uniform(-2.4, 2.4),
                    rng.uniform(0.4, 2.0)),
                   (rng.uniform(0.9, 1.7), rng.uniform(0.9, 1.7),
                    rng.uniform(0.8, 1.8)),
                   seed=seed + 700 + i, subdiv=2, mat=0, moss_mat=3, moss=True,
                   uv_scale=0.32)
    return b


def rng_size(seed: int) -> float:
    return random.Random(seed).uniform(0.35, 0.72)


# ---------------------------------------------------------------------------
# mine
# ---------------------------------------------------------------------------

def build_mine_entrance(M: dict, seed: int = 1104, playable: bool = False) -> Builder:
    b = _b("G3_Cave_Mine_Entrance_01",
           [M["cave_rock"], M["cave_dark"], M["wood_dark"], M["wood_planks"],
            M["iron"], M["rock"], M["moss"], M["crystal"]])
    rng = random.Random(seed)
    # rock face: two massive shoulders and a high brow, opening left clear
    for side in (-1, 1):
        b.add_rock((side * 3.05, 0.85, 0.0),
                   (1.45, 1.55, 3.10), seed=seed + side * 20, subdiv=3,
                   mat=0, moss_mat=6, moss=True, uv_scale=0.32)
        b.add_rock((side * 2.95, 0.95, 2.75),
                   (1.30, 1.30, 1.80), seed=seed + side * 40, subdiv=2,
                   mat=0, moss_mat=6, moss=True, uv_scale=0.32)
        b.add_rock((side * 2.55, -0.70, 0.0),
                   (0.85, 0.95, 1.70), seed=seed + side * 60, subdiv=2,
                   mat=0, moss_mat=6, moss=True, uv_scale=0.32)
    b.add_rock((0, 0.85, 4.20), (3.55, 1.75, 1.10), seed=seed + 100,
               subdiv=3, mat=0, moss_mat=6, moss=True, uv_scale=0.32)
    # dark interior and floor
    if not playable:
        b.add_box((0, 1.30, 1.42), (3.20, 0.10, 2.72), mat=1, uv=1.0)
    b.add_box((0, 0.0, 0.11), (2.70, 3.5, 0.22), mat=0, uv=0.8)
    # heavy timber portal
    for side in (-1, 1):
        b.add_box((side * 1.10, -0.38, 1.40), (0.26, 0.30, 2.80),
                  mat=2, uv=1.1)
        b.add_box((side * 1.10, -0.40, 0.20), (0.40, 0.46, 0.36),
                  mat=3, uv=1.1)
        b.add_box((side * 1.10, -0.50, 2.10), (0.22, 0.10, 0.70),
                  mat=3, uv=1.0)
        _beam(b, (side * 1.02, -0.55, 2.30), (side * 0.44, -0.55, 2.78),
              0.12, 0.09, 2, 1.0)
    b.add_box((0, -0.38, 2.94), (2.78, 0.34, 0.28), mat=2, uv=1.2)
    for i in range(4):
        b.add_box((-0.90 + i * 0.60, -0.38, 3.09 + (i % 2) * 0.04),
                  (0.56, 0.62, 0.16), rotation=(0, 0, 0.025 * (i - 1.5)),
                  mat=3, uv=1.0)
    # rails and sleepers
    for y in (-1.55, -0.95, -0.35, 0.25, 0.85):
        b.add_box((0, y, 0.26), (1.65, 0.18, 0.10), mat=3, uv=1.0)
    for side in (-1, 1):
        b.add_box((side * 0.56, -0.35, 0.34), (0.070, 2.7, 0.070),
                  mat=4, uv=1.2)
    if playable:
        return b
    # mine cart
    cy = -1.50
    b.add_box((0, cy, 0.74), (1.12, 0.78, 0.50), mat=3, uv=1.2)
    b.add_box((0, cy, 0.51), (0.92, 0.64, 0.12), mat=2, uv=1.1)
    for side in (-1, 1):
        b.add_box((side * 0.55, cy, 0.76), (0.055, 0.82, 0.44),
                  mat=4, uv=1.1)
        for yy in (cy - 0.25, cy + 0.25):
            b.add_tube([(side * 0.52, yy, 0.33), (side * 0.62, yy, 0.33)],
                       [0.20, 0.20], sides=10, mat=4, cap=True,
                       uv_scale=0.6, noise_amt=0.0)
    for i in range(4):
        b.add_rock((rng.uniform(-0.30, 0.30), cy + rng.uniform(-0.18, 0.18),
                    0.94), (rng.uniform(0.13, 0.24), rng.uniform(0.11, 0.20),
                            rng.uniform(0.11, 0.20)),
                   seed=seed + 200 + i, subdiv=1, mat=5, moss=False,
                   uv_scale=0.3)
    # ore pile beside the entrance
    for i in range(5):
        b.add_rock((1.75 + rng.uniform(-0.35, 0.35),
                    -0.95 + rng.uniform(-0.30, 0.30), 0.10),
                   (rng.uniform(0.18, 0.34), rng.uniform(0.16, 0.30),
                    rng.uniform(0.14, 0.28)),
                   seed=seed + 300 + i, subdiv=1, mat=5, moss=False,
                   uv_scale=0.3)
    _crystals(b, 1.75, -0.95, 0.18, 0.55, 5, 7, seed + 400, 4)
    return b


def build_mine_support(M: dict, seed: int = 1105) -> Builder:
    b = _b("G3_Cave_Mine_Support_01",
           [M["wood_dark"], M["wood_planks"], M["stone"], M["moss"]])
    for side in (-1, 1):
        b.add_box((side * 1.02, 0, 1.28), (0.24, 0.28, 2.56),
                  mat=0, uv=1.1)
        b.add_box((side * 1.02, 0, 0.16), (0.42, 0.48, 0.32),
                  mat=2, uv=1.0)
        _beam(b, (side * 0.92, -0.19, 2.00), (side * 0.42, -0.19, 2.48),
              0.10, 0.08, 0, 1.0)
    b.add_box((0, 0, 2.62), (2.72, 0.30, 0.26), mat=0, uv=1.2)
    for i in range(4):
        b.add_box((-0.90 + i * 0.60, 0, 2.78 + (i % 2) * 0.06),
                  (0.58, 0.60, 0.14), rotation=(0, 0, 0.03 * (i - 1.5)),
                  mat=1, uv=1.0)
    for side in (-1, 1):
        b.add_box((side * 1.22, 0, 1.55), (0.34, 0.42, 0.35),
                  mat=2, uv=0.9)
    return b


# ---------------------------------------------------------------------------
# cliffs
# ---------------------------------------------------------------------------

def build_cliff_overhang(M: dict, seed: int = 1106) -> Builder:
    b = _b("G3_Cliff_Overhang_01",
           [M["rock"], M["moss"]])
    rng = random.Random(seed)
    for i, x in enumerate((-3.6, -1.2, 1.2, 3.6)):
        b.add_rock((x, 0.9, 0), (rng.uniform(1.6, 2.1), rng.uniform(1.8, 2.3),
                                 rng.uniform(5.0, 6.6)),
                   seed=seed + i * 31, subdiv=3, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.30)
    # protruding shelf
    for i, x in enumerate((-3.4, -1.15, 1.15, 3.4)):
        b.add_rock((x, -1.35, 4.85 + (i % 2) * 0.18),
                   (rng.uniform(2.2, 2.7), rng.uniform(2.4, 3.0),
                    rng.uniform(0.65, 0.95)),
                   seed=seed + 100 + i * 17, subdiv=3, mat=0, moss_mat=1,
                   moss=True, uv_scale=0.30)
    b.add_rock((2.55, -2.0, 0), (0.85, 0.80, 4.40), seed=seed + 200,
               subdiv=3, mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    b.add_rock((2.60, -2.0, 4.30), (1.15, 1.05, 1.10), seed=seed + 210,
               subdiv=2, mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    for i in range(5):
        b.add_rock((rng.uniform(-3.2, 3.2), -2.1 + rng.uniform(-0.5, 0.3),
                    rng.uniform(3.9, 4.5)),
                   (rng.uniform(0.45, 0.9), rng.uniform(0.4, 0.8),
                    rng.uniform(0.35, 0.7)),
                   seed=seed + 300 + i, subdiv=2, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.30)
    for i in range(7):
        b.add_rock((rng.uniform(-5.0, 5.0), rng.uniform(-3.0, -1.8), 0),
                   (rng.uniform(0.3, 0.7), rng.uniform(0.3, 0.6),
                    rng.uniform(0.2, 0.5)),
                   seed=seed + 400 + i, subdiv=2, mat=0, moss_mat=1, moss=True,
                   uv_scale=0.30)
    return b


def build_cliff_corner(M: dict, seed: int = 1107) -> Builder:
    b = _b("G3_Cliff_Corner_01", [M["rock"], M["moss"]])
    _cliff_run(b, (-5.2, 0, 0), (-0.3, 0, 0), seed, 0, 1,
               height=(3.4, 6.5), depth=(1.8, 2.7))
    _cliff_run(b, (0, 0.3, 0), (0, 5.2, 0), seed + 100, 0, 1,
               height=(3.4, 6.5), depth=(1.8, 2.7))
    b.add_rock((0, 0, 0), (2.0, 2.0, 6.8), seed=seed + 300, subdiv=3,
               mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    b.add_rock((0, 0, 5.7), (1.4, 1.4, 1.3), seed=seed + 310, subdiv=2,
               mat=0, moss_mat=1, moss=True, uv_scale=0.30)
    return b


def build_cliff_stairs(M: dict, seed: int = 1108) -> Builder:
    b = _b("G3_Cliff_Stairs_01", [M["rock"], M["moss"]])
    rng = random.Random(seed)
    steps = 9
    rise, run = 0.34, 0.58
    for i in range(steps):
        z = (i + 1) * rise
        y = -steps * run * 0.5 + (i + 0.5) * run
        b.add_box((0, y, z - rise * 0.5), (1.90, run + 0.05, rise + 0.03),
                  rotation=(0, 0, rng.uniform(-0.012, 0.012)), mat=0, uv=0.7)
    total = steps * run
    for side in (-1, 1):
        for i in range(3):
            x = side * (1.35 + rng.uniform(-0.2, 0.2))
            y = -total * 0.5 + i * total * 0.5
            h = rng.uniform(2.2, 3.0)
            b.add_rock((x, y, 0), (rng.uniform(0.55, 0.95),
                                  rng.uniform(0.9, 1.5), h),
                       seed=seed + side * 20 + i, subdiv=2, mat=0, moss_mat=1,
                       moss=True, uv_scale=0.30)
            b.add_rock((x + rng.uniform(-0.15, 0.15), y, h * 0.72),
                       (rng.uniform(0.45, 0.80), rng.uniform(0.7, 1.2),
                        rng.uniform(0.8, 1.6)),
                       seed=seed + 50 + side * 20 + i, subdiv=2, mat=0,
                       moss_mat=1, moss=True, uv_scale=0.30)
    b.add_box((0, total * 0.5 + 0.45, steps * rise - 0.10),
              (2.1, 1.1, 0.20), mat=0, uv=0.7)
    return b


# ---------------------------------------------------------------------------
# cave props
# ---------------------------------------------------------------------------

def build_stalagmites(M: dict, seed: int = 1109) -> Builder:
    b = _b("G3_Cave_Stalagmites_01",
           [M["cave_rock"], M["cave_rock_dark"]])
    _stalagmites(b, 0, 0, 0, 1.0, 0, seed, 8)
    return b


def build_crystals(M: dict, seed: int = 1110) -> Builder:
    b = _b("G3_Cave_Crystals_01",
           [M["cave_rock"], M["crystal"], M["rock"]])
    _crystals(b, 0, 0, 0, 1.0, 0, 1, seed, 7)
    return b
