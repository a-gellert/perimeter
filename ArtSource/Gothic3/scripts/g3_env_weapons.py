"""Gothic 3-inspired hand weapons and fishing gear.

Bows and rods stand upright; crossbows, rifles and the TOZ shotgun lie flat so
they read clearly in the catalog viewer.
"""
from __future__ import annotations

import math

from mathutils import Euler, Vector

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


def _ring(b: Builder, center, radius: float, mat: int, axis: str = "y",
          thickness: float = 0.012, segments: int = 12):
    c = Vector(center)
    pts = []
    for i in range(segments):
        a = math.tau * i / segments
        if axis == "y":
            pts.append(c + Vector((math.cos(a) * radius, 0,
                                   math.sin(a) * radius)))
        elif axis == "x":
            pts.append(c + Vector((0, math.cos(a) * radius,
                                   math.sin(a) * radius)))
        else:
            pts.append(c + Vector((math.cos(a) * radius,
                                   math.sin(a) * radius, 0)))
    for i in range(segments):
        _beam(b, pts[i], pts[(i + 1) % segments], thickness, thickness, mat, 0.6)


# ---------------------------------------------------------------------------
# bow
# ---------------------------------------------------------------------------

def build_bow(M: dict, seed: int = 1201, rigged: bool = False) -> Builder:
    b = _b("G3_Weapon_Bow_01",
           [M["wood_dark"], M["leather"], M["iron"], M["canvas"]])
    pts = [
        (0.00, 0, 0.03), (0.09, 0, 0.18), (0.16, 0, 0.42),
        (0.20, 0, 0.68), (0.22, 0, 0.95), (0.20, 0, 1.22),
        (0.16, 0, 1.50), (0.09, 0, 1.72), (0.00, 0, 1.86),
    ]
    radii = [0.008, 0.014, 0.022, 0.029, 0.034, 0.029, 0.022, 0.014, 0.008]
    b.add_tube(pts, radii, sides=12, mat=0, uv_scale=1.0, noise_amt=0.02,
               seed=seed)
    # leather grip and arrow rest
    b.add_tube([(0.22, 0, 0.80), (0.22, 0, 1.10)], [0.040, 0.040], sides=12,
               mat=1, cap=True, uv_scale=0.5, noise_amt=0.01, seed=seed + 2)
    b.add_box((0.23, -0.035, 1.02), (0.085, 0.075, 0.045), mat=1, uv=1.0)
    # horn nocks
    for z in (0.035, 1.845):
        b.add_sphere((0.0, 0, z), 0.020, mat=2, subdiv=1,
                     scale=(1.0, 0.7, 1.4), smooth=True)
    # string and centre serving
    if not rigged:
        b.add_tube([(0, 0, 0.05), (0, 0, 1.84)], [0.0045, 0.0045], sides=5,
                   mat=3, cap=False, uv_scale=0.4, noise_amt=0.0)
        b.add_tube([(0, 0, 0.87), (0, 0, 1.06)], [0.011, 0.011], sides=6,
                   mat=1, cap=True, uv_scale=0.4, noise_amt=0.0)
    # small decorative bindings along the limbs
    for z in (0.43, 1.48):
        b.add_tube([(0.16, 0, z - 0.02), (0.16, 0, z + 0.02)],
                   [0.030, 0.030], sides=7, mat=1, cap=False,
                   uv_scale=0.4, noise_amt=0.0)
    return b


# ---------------------------------------------------------------------------
# crossbow
# ---------------------------------------------------------------------------

def build_crossbow(M: dict, seed: int = 1202, rigged: bool = False) -> Builder:
    b = _b("G3_Weapon_Crossbow_01",
           [M["wood_dark"], M["wood_planks"], M["iron"], M["leather"],
            M["feather_dark"]])
    # stock
    b.add_box((0, -0.62, 0.15), (0.18, 0.30, 0.17), mat=0, uv=1.2)
    b.add_box((0, -0.30, 0.15), (0.13, 0.38, 0.13), mat=0, uv=1.2)
    b.add_box((0, 0.18, 0.145), (0.15, 0.60, 0.13), mat=0, uv=1.2)
    b.add_box((0, 0.12, 0.228), (0.060, 1.02, 0.035), mat=1, uv=1.2)
    # iron butt plate and bands
    b.add_box((0, -0.78, 0.15), (0.20, 0.035, 0.19), mat=2, uv=1.1)
    for y in (-0.53, -0.12, 0.40):
        b.add_box((0, y, 0.15), (0.17, 0.045, 0.145), mat=2, uv=1.1)
    # limbs
    for side in (-1, 1):
        limb = [
            (side * 0.06, 0.40, 0.235), (side * 0.30, 0.40, 0.235),
            (side * 0.56, 0.46, 0.235), (side * 0.82, 0.58, 0.235),
        ]
        b.add_tube(limb, [0.045, 0.040, 0.034, 0.024], sides=7, mat=0,
                   uv_scale=0.8, noise_amt=0.02, seed=seed + side)
        b.add_sphere((side * 0.82, 0.58, 0.235), 0.030, mat=2, subdiv=1,
                     smooth=True)
    # string
    if not rigged:
        b.add_tube([(-0.82, 0.58, 0.235), (0, 0.06, 0.245), (0.82, 0.58, 0.235)],
                   [0.0045, 0.0045, 0.0045], sides=5, mat=3, cap=False,
                   uv_scale=0.4, noise_amt=0.0)
    # nut, trigger guard and stirrup
    b.add_tube([(0, 0.04, 0.235), (0, 0.04, 0.285)], [0.045, 0.045],
               sides=8, mat=2, cap=True, uv_scale=0.5, noise_amt=0.0)
    _beam(b, (0, -0.30, 0.08), (0, -0.10, 0.04), 0.055, 0.035, 2, 1.0)
    _beam(b, (0, -0.10, 0.04), (0, -0.02, 0.08), 0.055, 0.035, 2, 1.0)
    _beam(b, (0, -0.02, 0.08), (0, -0.04, 0.15), 0.045, 0.035, 2, 1.0)
    for side in (-1, 1):
        b.add_tube([(side * 0.18, 0.58, 0.14), (side * 0.20, 0.74, 0.10),
                    (0, 0.84, 0.09)], [0.020, 0.020, 0.020], sides=6,
                   mat=2, cap=True, uv_scale=0.6, noise_amt=0.0)
    # loaded bolt
    if not rigged:
        b.add_tube([(0, 0.02, 0.266), (0, 0.92, 0.266)], [0.013, 0.012], sides=6,
                   mat=1, cap=True, uv_scale=0.6, noise_amt=0.0)
        b.add_cone((0, 0.92, 0.266), (0, 1.05, 0.266), 0.026, sides=6, mat=2)
        for yaw in (0.0, math.pi * 0.5):
            b.add_card((0, 0.07, 0.266), 0.10, 0.13, yaw=yaw,
                       pitch=0.0, roll=0.0, mat=4, anchor="center")
    # leather cheek pad
    b.add_box((0.08, -0.48, 0.245), (0.035, 0.24, 0.055), mat=3, uv=1.0)
    return b


# ---------------------------------------------------------------------------
# rifle
# ---------------------------------------------------------------------------

def build_rifle(M: dict, seed: int = 1203) -> Builder:
    b = _b("G3_Weapon_Rifle_01",
           [M["wood_dark"], M["wood_planks"], M["iron"], M["iron_dark"],
            M["leather"]])
    # buttstock and wrist
    b.add_box((0, -0.62, 0.16), (0.15, 0.46, 0.22), mat=0, uv=1.2)
    b.add_box((0, -0.40, 0.29), (0.12, 0.34, 0.09), mat=0, uv=1.2)
    b.add_box((0, -0.18, 0.18), (0.11, 0.22, 0.13), mat=0, uv=1.2)
    b.add_box((0, 0.18, 0.16), (0.12, 0.54, 0.11), mat=0, uv=1.2)
    b.add_box((0, -0.84, 0.16), (0.17, 0.035, 0.24), mat=3, uv=1.1)
    # barrel and muzzle
    b.add_tube([(0, 0.28, 0.24), (0, 1.10, 0.24)], [0.034, 0.028], sides=10,
               mat=3, cap=True, uv_scale=1.3, noise_amt=0.0)
    for y in (0.38, 0.72, 1.04):
        b.add_tube([(0, y - 0.018, 0.24), (0, y + 0.018, 0.24)],
                   [0.042, 0.042], sides=10, mat=2, cap=False,
                   uv_scale=0.5, noise_amt=0.0)
    b.add_box((0, 1.06, 0.285), (0.018, 0.045, 0.035), mat=2, uv=1.0)
    b.add_box((0, 0.52, 0.292), (0.016, 0.040, 0.028), mat=2, uv=1.0)
    # lock plate, hammer and pan
    b.add_box((0.076, -0.16, 0.235), (0.035, 0.24, 0.11), mat=2, uv=1.0)
    _beam(b, (0.086, -0.14, 0.30), (0.086, -0.23, 0.36), 0.035, 0.045, 3, 1.0)
    b.add_box((0.078, -0.24, 0.33), (0.040, 0.055, 0.075), mat=2, uv=1.0)
    b.add_box((0.080, -0.06, 0.265), (0.030, 0.10, 0.040), mat=2, uv=1.0)
    # trigger guard, trigger, ramrod
    _beam(b, (0, -0.36, 0.08), (0, -0.18, 0.035), 0.060, 0.035, 2, 1.0)
    _beam(b, (0, -0.18, 0.035), (0, -0.02, 0.09), 0.060, 0.035, 2, 1.0)
    _beam(b, (0, -0.04, 0.09), (0, -0.06, 0.17), 0.050, 0.035, 2, 1.0)
    b.add_box((0, -0.19, 0.15), (0.028, 0.055, 0.10), mat=3, uv=1.0)
    b.add_tube([(0, 0.34, 0.145), (0, 0.92, 0.145)], [0.012, 0.011], sides=6,
               mat=1, cap=True, uv_scale=0.6, noise_amt=0.0)
    # leather sling, hanging in a shallow loop
    _beam(b, (-0.07, -0.58, 0.11), (-0.07, -0.10, 0.035), 0.035, 0.012, 4, 1.0)
    _beam(b, (-0.07, -0.10, 0.035), (-0.07, 0.36, 0.12), 0.035, 0.012, 4, 1.0)
    b.add_box((-0.07, -0.20, 0.080), (0.045, 0.10, 0.035), mat=4, uv=1.0)
    return b


# ---------------------------------------------------------------------------
# fishing rod
# ---------------------------------------------------------------------------

def build_fishing_rod(M: dict, seed: int = 1204, rigged: bool = False) -> Builder:
    b = _b("G3_Weapon_FishingRod_01",
           [M["wood_dark"], M["leather"], M["iron"], M["canvas"],
            M["berry"], M["wood_planks"]])
    pts = [(0, 0, 0.08), (0.06, 0, 0.40), (0.20, 0, 0.90),
           (0.42, 0, 1.50), (0.67, 0, 2.10), (0.90, 0, 2.55)]
    radii = [0.034, 0.030, 0.023, 0.016, 0.010, 0.005]
    b.add_tube(pts, radii, sides=12, mat=0, uv_scale=1.2, noise_amt=0.015,
               seed=seed)
    # cork/leather handle
    b.add_tube([(0, 0, 0.0), (0, 0, 0.38)], [0.048, 0.042], sides=12,
               mat=1, cap=True, uv_scale=0.6, noise_amt=0.01, seed=seed + 1)
    b.add_tube([(0, 0, 0.36), (0, 0, 0.46)], [0.036, 0.030], sides=10,
               mat=5, cap=True, uv_scale=0.5, noise_amt=0.0)
    # reel
    b.add_tube([(-0.075, -0.015, 0.42), (0.075, -0.015, 0.42)],
               [0.095, 0.095], sides=12, mat=2, cap=True, uv_scale=0.6,
               noise_amt=0.0)
    b.add_tube([(0.075, -0.015, 0.42), (0.11, -0.015, 0.42)],
               [0.035, 0.030], sides=8, mat=5, cap=True, uv_scale=0.5,
               noise_amt=0.0)
    _beam(b, (0.11, -0.015, 0.42), (0.16, -0.015, 0.50), 0.018, 0.018, 2, 0.8)
    b.add_sphere((0.165, -0.015, 0.51), 0.028, mat=1, subdiv=1, smooth=True)
    # line guides
    for t in (0.35, 0.65, 0.88):
        idx = int(t * (len(pts) - 1))
        p = Vector(pts[idx])
        b.add_tube([p + Vector((0, 0, -0.018)), p + Vector((0, 0, 0.018))],
                   [0.014, 0.014], sides=8, mat=2, cap=False, uv_scale=0.4,
                   noise_amt=0.0)
    if rigged:
        # The cast, float and loose end are supplied by the fishing controller.
        b.add_tube([(0, -0.04, 0.42), *[(x, -0.015, z) for x, _, z in pts[2:]]],
                   [0.003] * 5, sides=4, mat=3, cap=False, uv_scale=0.4, noise_amt=0.0)
        return b
    # line, float and hook
    b.add_tube([(0.90, 0, 2.55), (0.94, 0, 0.62)], [0.004, 0.004], sides=4,
               mat=3, cap=False, uv_scale=0.4, noise_amt=0.0)
    b.add_sphere((0.94, 0, 0.58), 0.055, mat=4, subdiv=1,
                 scale=(0.8, 0.8, 1.4), smooth=True)
    b.add_sphere((0.94, 0, 0.50), 0.045, mat=3, subdiv=1,
                 scale=(0.8, 0.8, 1.0), smooth=True)
    b.add_tube([(0.94, 0, 0.48), (0.94, 0.02, 0.18), (0.94, 0.06, 0.10),
                (0.94, 0.02, 0.06)], [0.004, 0.004, 0.004, 0.004], sides=4,
               mat=2, cap=False, uv_scale=0.4, noise_amt=0.0)
    return b


# ---------------------------------------------------------------------------
# TOZ double-barrel shotgun
# ---------------------------------------------------------------------------

def build_toz(M: dict, seed: int = 1205) -> Builder:
    b = _b("G3_Weapon_TOZ_01",
           [M["wood_dark"], M["wood_planks"], M["iron"], M["iron_dark"],
            M["leather"]])
    # buttstock
    b.add_box((0, -0.62, 0.17), (0.16, 0.48, 0.23), mat=0, uv=1.2)
    b.add_box((0, -0.42, 0.30), (0.13, 0.32, 0.09), mat=0, uv=1.2)
    b.add_box((0, -0.86, 0.17), (0.18, 0.035, 0.25), mat=3, uv=1.1)
    b.add_box((0, -0.20, 0.17), (0.11, 0.24, 0.12), mat=0, uv=1.2)
    # receiver
    b.add_box((0, -0.02, 0.21), (0.19, 0.28, 0.18), mat=2, uv=1.1)
    b.add_box((0, -0.02, 0.31), (0.15, 0.22, 0.05), mat=3, uv=1.1)
    b.add_box((0, -0.13, 0.33), (0.045, 0.14, 0.025), mat=3, uv=1.0)
    # two barrels
    for side in (-1, 1):
        b.add_tube([(side * 0.055, 0.10, 0.27), (side * 0.055, 1.08, 0.27)],
                   [0.037, 0.031], sides=10, mat=3, cap=True, uv_scale=1.2,
                   noise_amt=0.0)
        b.add_tube([(side * 0.055, 1.03, 0.27), (side * 0.055, 1.07, 0.27)],
                   [0.043, 0.043], sides=10, mat=2, cap=False, uv_scale=0.5,
                   noise_amt=0.0)
        b.add_tube([(side * 0.055, 0.24, 0.27), (side * 0.055, 0.28, 0.27)],
                   [0.044, 0.044], sides=10, mat=2, cap=False, uv_scale=0.5,
                   noise_amt=0.0)
    b.add_box((0, 0.58, 0.315), (0.035, 0.92, 0.018), mat=2, uv=1.2)
    b.add_box((0, 1.03, 0.325), (0.030, 0.035, 0.028), mat=2, uv=1.0)
    # fore-end
    b.add_box((0, 0.36, 0.19), (0.17, 0.56, 0.12), mat=0, uv=1.2)
    b.add_box((0, 0.66, 0.18), (0.15, 0.12, 0.10), mat=0, uv=1.1)
    # trigger guard and trigger
    _beam(b, (0, -0.30, 0.09), (0, -0.12, 0.04), 0.060, 0.035, 2, 1.0)
    _beam(b, (0, -0.12, 0.04), (0, 0.02, 0.10), 0.060, 0.035, 2, 1.0)
    _beam(b, (0, -0.12, 0.10), (0, -0.08, 0.17), 0.045, 0.035, 3, 1.0)
    # sling swivels
    for y in (-0.62, 0.58):
        b.add_tube([(-0.10, y, 0.10), (-0.10, y, 0.16)], [0.018, 0.018],
                   sides=6, mat=2, cap=True, uv_scale=0.5, noise_amt=0.0)
    _beam(b, (-0.10, -0.62, 0.13), (-0.10, -0.05, 0.035), 0.030, 0.010, 4, 1.0)
    _beam(b, (-0.10, -0.05, 0.035), (-0.10, 0.58, 0.13), 0.030, 0.010, 4, 1.0)
    return b
