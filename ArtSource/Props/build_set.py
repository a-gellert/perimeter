"""Perimeter prop set - authoring script.

Run inside Blender:  exec(open('build_set.py').read())
Rebuilds the atlas, every prop, lays them out for review and exports FBX files.
"""

import sys
import os
import math
import importlib

import bpy

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Props"
OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/Props"
ATLAS = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_POLY_Atlas.png"
if BASE not in sys.path:
    sys.path.insert(0, BASE)
import polylib
importlib.reload(polylib)

from polylib import Kit, PAL, TAU, layout, export_prop, write_atlas_png
from mathutils import Vector

os.makedirs(os.path.dirname(ATLAS), exist_ok=True)
write_atlas_png(ATLAS)

# fresh atlas image in Blender
_img = None
for im in list(bpy.data.images):  # noqa: F821  (bpy is a Blender global)
    if im.name == "T_POLY_Atlas":
        bpy.data.images.remove(im)
bpy.data.images.load(ATLAS, check_existing=False).name = "T_POLY_Atlas"

# clear previous props
for ob in [o for o in bpy.data.objects if o.name.startswith("SM_")]:  # noqa: F821
    bpy.data.objects.remove(ob, do_unlink=True)


# ---------------------------------------------------------------- builders
def campfire():
    k = Kit(seed=11)
    k.lathe([(0.0, 0.0), (0.40, 0.0), (0.38, 0.05), (0.0, 0.05)], 9, "ash")
    for i in range(9):
        a = TAU * i / 9 + 0.25
        r = 0.44 + k.rng.uniform(-0.03, 0.03)
        rad = k.rng.uniform(0.075, 0.115)
        k.blob((r * math.cos(a), r * math.sin(a), rad * 0.5), rad,
               (1.15, 0.95, 0.68), "stone_mid" if i % 2 else "stone_light",
               subdiv=1, jitter=0.16)
    for i in range(5):
        a = TAU * i / 5 + 0.4
        k.beam((0.30 * math.cos(a), 0.30 * math.sin(a), 0.02),
               (0.04 * math.cos(a + 0.7), 0.04 * math.sin(a + 0.7), 0.40),
               0.095, 0.095, "bark")
    k.slot = 1
    k.lathe([(0.0, 0.01), (0.21, 0.01), (0.19, 0.045), (0.0, 0.045)], 8, "ember")
    for dx, dy, h, r in ((0.0, 0.0, 0.58, 0.13), (0.09, 0.07, 0.36, 0.085), (-0.08, 0.06, 0.42, 0.095)):
        k.lathe([(0.0, 0.02), (r, 0.09), (r * 0.8, h * 0.55), (r * 0.35, h * 0.88), (0.0, h)],
                7, "ember_hot", xy=(dx, dy))
    k.slot = 0
    return k.to_object("SM_Campfire")


def tripod():
    k = Kit(seed=12)
    apex = (0.0, 0.0, 1.62)
    for i in range(3):
        a = TAU * i / 3 + 0.5
        k.beam((0.54 * math.cos(a), 0.54 * math.sin(a), 0.0), apex, 0.055, 0.055, "wood_mid")
    for i in range(6):
        k.ring((0.0, 0.0, 1.54 - i * 0.055), 0.026, 0.008, 6, 4,
               "iron", axis="X" if i % 2 else "Y")
    k.lathe([(0.0, 1.00), (0.16, 1.00), (0.19, 1.08), (0.19, 1.18),
             (0.165, 1.22), (0.0, 1.22)], 10, "iron")
    k.sweep([(-0.19, 0.0, 1.19), (0.0, 0.0, 1.30), (0.19, 0.0, 1.19)], 0.011, 5, "iron")
    return k.to_object("SM_Tripod")


def workbench():
    k = Kit(seed=13)
    W, D, H = 1.85, 0.80, 0.90
    for i in range(3):
        y = -D / 2 + 0.135 + i * 0.265
        k.box((0.0, y, H - 0.03), (W, 0.255, 0.06), "wood_light" if i % 2 == 0 else "wood_mid")
    lx, ly = W / 2 - 0.10, D / 2 - 0.09
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.beam((sx * lx, sy * ly, 0.0), (sx * lx, sy * ly, H - 0.07), 0.09, 0.09, "wood_dark")
    for sy in (-1, 1):
        k.box((0.0, sy * ly, H - 0.14), (W - 0.22, 0.055, 0.10), "wood_dark")
    k.box((0.0, 0.0, 0.26), (W - 0.24, D - 0.16, 0.045), "wood_mid")
    k.box((0.0, -D / 2 + 0.02, H + 0.20), (W - 0.12, 0.04, 0.32), "wood_mid")
    k.box((W / 2 - 0.20, 0.03, H + 0.055), (0.22, 0.17, 0.13), "metal_dark")
    k.sweep([(W / 2 - 0.30, 0.0, H + 0.075), (W / 2 - 0.08, 0.0, H + 0.075)], 0.017, 6, "metal_mid")
    return k.to_object("SM_Workbench")


def table():
    k = Kit(seed=14)
    W, D, H = 1.30, 0.76, 0.75
    for i in range(3):
        y = -D / 2 + 0.13 + i * 0.25
        k.box((0.0, y, H - 0.028), (W, 0.24, 0.056), "wood_light" if i % 2 == 0 else "wood_mid")
    lx, ly = W / 2 - 0.09, D / 2 - 0.08
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.beam((sx * lx, sy * ly, 0.0), (sx * lx, sy * ly, H - 0.06), 0.075, 0.075, "wood_dark")
    for sy in (-1, 1):
        k.box((0.0, sy * ly, H - 0.12), (W - 0.2, 0.05, 0.08), "wood_dark")
    for sx in (-1, 1):
        k.box((sx * lx, 0.0, H - 0.12), (0.05, D - 0.2, 0.08), "wood_dark")
    return k.to_object("SM_Table")


def chair():
    k = Kit(seed=15)
    S, H = 0.46, 0.44
    k.box((0.0, 0.0, H), (S, S, 0.05), "wood_mid")
    for sx in (-1, 1):
        for sy in (-1, 1):
            h = H if sy < 0 else 0.86
            k.beam((sx * (S / 2 - 0.04), sy * (S / 2 - 0.04), 0.0),
                   (sx * (S / 2 - 0.04), sy * (S / 2 - 0.04), h - 0.02), 0.05, 0.05, "wood_dark")
    for h in (0.60, 0.78):
        k.box((0.0, -S / 2 + 0.04, h), (S - 0.06, 0.04, 0.09), "wood_mid")
    return k.to_object("SM_Chair")


def bed():
    k = Kit(seed=16)
    W, L = 0.94, 1.98
    for sx in (-1, 1):
        k.box((sx * (W / 2 - 0.04), 0.0, 0.34), (0.07, L, 0.10), "wood_dark")
    for sy in (-1, 1):
        for sx in (-1, 1):
            k.beam((sx * (W / 2 - 0.04), sy * (L / 2 - 0.05), 0.0),
                   (sx * (W / 2 - 0.04), sy * (L / 2 - 0.05), 0.36), 0.07, 0.07, "wood_dark")
    k.box((0.0, 0.0, 0.27), (W - 0.10, L - 0.14, 0.05), "wood_mid")
    k.box((0.0, 0.0, 0.40), (W - 0.06, L - 0.10, 0.18), "cloth_beige")
    k.box((0.0, -0.42, 0.50), (W - 0.02, 1.06, 0.06), "cloth_red")
    k.box((0.0, L / 2 - 0.30, 0.52), (0.52, 0.32, 0.11), "cloth_beige")
    return k.to_object("SM_Bed")


def chest():
    k = Kit(seed=17)
    W, D, H = 0.92, 0.56, 0.40
    k.box((0.0, 0.0, H / 2 + 0.04), (W, D, H), "wood_mid")
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((sx * (W / 2 - 0.015), sy * (D / 2 - 0.015), H / 2 + 0.04),
                  (0.05, 0.05, H + 0.02), "wood_dark")
    for sx in (-1, 1):
        k.box((sx * (W / 2 - 0.015), 0.0, H / 2 + 0.04), (0.05, D + 0.01, H + 0.02), "wood_dark")

    def lid_profile(rz):
        pts = [(-D / 2, 0.0)]
        for i in range(1, 6):
            a = math.pi * i / 6
            pts.append((-(D / 2) * math.cos(a), rz * math.sin(a)))
        pts.append((D / 2, 0.0))
        return pts

    k.prism(lid_profile(0.16), "X", W, (0.0, 0.0, H + 0.04), "wood_mid")
    for bx in (-W / 2 + 0.11, W / 2 - 0.11):
        k.prism(lid_profile(0.172), "X", 0.07, (bx, 0.0, H + 0.04), "iron")
        k.box((bx, 0.0, H / 2 + 0.04), (0.07, D + 0.015, H + 0.02), "iron")
    k.box((0.0, -D / 2 - 0.015, H + 0.02), (0.13, 0.04, 0.12), "brass")
    k.box((0.0, -D / 2 - 0.03, H + 0.02), (0.05, 0.03, 0.05), "brass_dark")
    return k.to_object("SM_Chest")


def barrel():
    k = Kit(seed=18)
    prof = [(0.0, 0.0), (0.26, 0.0), (0.29, 0.06), (0.315, 0.24),
            (0.318, 0.44), (0.305, 0.66), (0.275, 0.82), (0.25, 0.86), (0.0, 0.86)]
    k.lathe(prof, 14, "wood_mid")
    for z, r in ((0.10, 0.300), (0.30, 0.317), (0.60, 0.312), (0.80, 0.283)):
        k.lathe([(r, z - 0.025), (r + 0.012, z), (r, z + 0.025)], 14, "iron", close_profile=True)
    k.lathe([(0.0, 0.845), (0.25, 0.845), (0.25, 0.862), (0.0, 0.862)], 14, "wood_light")
    return k.to_object("SM_Barrel")


def crate():
    k = Kit(seed=19)
    S, H = 0.58, 0.52
    k.box((0.0, 0.0, H / 2), (S, S, H), "wood_mid")
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((sx * (S / 2 - 0.02), sy * (S / 2 - 0.02), H / 2),
                  (0.06, 0.06, H + 0.01), "wood_dark")
    for z in (0.05, H - 0.05):
        for sy in (-1, 1):
            k.box((0.0, sy * (S / 2 - 0.01), z), (S + 0.01, 0.05, 0.07), "wood_dark")
        for sx in (-1, 1):
            k.box((sx * (S / 2 - 0.01), 0.0, z), (0.05, S + 0.01, 0.07), "wood_dark")
    k.box((0.0, -S / 2 - 0.005, H / 2), (S - 0.10, 0.02, 0.30), "wood_light")
    return k.to_object("SM_Crate")


def stove():
    k = Kit(seed=20)
    k.box((0.0, 0.0, 0.33), (0.52, 0.40, 0.46), "iron")
    k.box((0.0, 0.0, 0.575), (0.58, 0.46, 0.04), "metal_dark")
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((sx * 0.20, sy * 0.14, 0.05), (0.06, 0.06, 0.10), "iron")
    k.box((0.0, -0.205, 0.30), (0.28, 0.02, 0.20), "black")
    k.box((0.0, -0.215, 0.30), (0.30, 0.015, 0.23), "metal_dark")
    k.sweep([(0.10, -0.235, 0.30), (0.16, -0.235, 0.30)], 0.014, 5, "metal_light")
    k.lathe([(0.0, 0.59), (0.055, 0.59), (0.055, 1.30), (0.075, 1.32), (0.075, 1.36), (0.0, 1.36)],
            10, "metal_dark", xy=(0.13, -0.06))
    return k.to_object("SM_Stove")


def log_prop():
    k = Kit(seed=21)
    k.lathe([(0.0, -0.62), (0.16, -0.62), (0.175, -0.50), (0.18, 0.0),
             (0.175, 0.50), (0.16, 0.62), (0.0, 0.62)], 10, "bark")
    k.lathe([(0.0, -0.626), (0.15, -0.626), (0.0, -0.620)], 10, "wood_light")
    k.lathe([(0.0, 0.620), (0.15, 0.620), (0.0, 0.626)], 10, "wood_light")
    k.rotate_all(math.pi / 2, "Y")
    k.translate_all((0.0, 0.0, 0.18))
    return k.to_object("SM_Log")


# ---------------------------------------------------------------- nature
def _cone(k, z0, z1, r, pal, seg=8):
    k.lathe([(0.0, z0), (r, z0), (r * 0.55, z0 + (z1 - z0) * 0.62), (0.0, z1)], seg, pal)


def _conifer(name, height, radius, tiers, seed, dark="pine_dark", mid="pine_mid",
             light="leaf_mid", trunk_pal="bark"):
    k = Kit(seed)
    seg = 9
    tr = max(0.05, radius * 0.070)
    prof = [(0.0, 0.0), (tr * 1.7, 0.0), (tr * 1.15, height * 0.10)]
    offs = [0.0, 0.0, 0.0]
    bands = []
    step = height * 0.88 / tiers
    for i in range(tiers):
        t = i / max(1, tiers - 1)
        r_out = radius * (1.0 - 0.80 * t) * (0.94 + 0.06 * math.cos(i * 1.7))
        z_bot = height * 0.10 + i * step * 0.90
        z_top = z_bot + step * 1.62
        off = (i % 2) * (math.pi / seg)
        prof.append((r_out, z_bot))
        offs.append(off)
        prof.append((r_out * 0.24, z_top))
        offs.append(off)
        bands.append((z_bot, i))
    prof.append((0.0, height))
    offs.append(0.0)

    faces = k.lathe(prof, seg, dark, offsets=offs)
    for f in faces:
        cz = f.calc_center_median().z
        t = (cz - height * 0.10) / max(0.001, height * 0.90)
        if f.normal.z < -0.15:
            pal = dark          # undersides of the branches
        elif t > 0.62:
            pal = light         # sunlit crown
        else:
            pal = mid
        k._paint([f], pal)

    # organic silhouette jitter
    for v in k.bm.verts:
        if v.co.z > height * 0.12:
            f = 1.0 + (k.rng.random() - 0.5) * 0.07
            v.co.x *= f
            v.co.y *= f
    return k.to_object(name)


def pine_tall():
    return _conifer("SM_PineTall", 8.6, 2.10, 6, 31)


def pine_small():
    return _conifer("SM_PineSmall", 5.0, 1.45, 5, 32)


def spruce():
    return _conifer("SM_Spruce", 6.4, 1.10, 7, 37)


def pine_red():
    return _conifer("SM_PineRed", 6.0, 1.70, 6, 38,
                    dark="rust_dark", mid="rust", light="veg_orange")


def birch():
    k = Kit(seed=33)
    k.lathe([(0.0, 0.0), (0.20, 0.0), (0.155, 0.7), (0.115, 2.6),
             (0.085, 3.9), (0.0, 3.9)], 7, "bone")
    for i in range(7):
        z = 0.7 + i * 0.42
        a = k.rng.uniform(0, TAU)
        k.box((0.13 * math.cos(a), 0.13 * math.sin(a), z), (0.07, 0.03, 0.045), "black")
    for cx, cy, cz, r, pal in ((0.0, 0.0, 4.55, 1.15, "leaf_light"),
                               (0.62, 0.20, 4.05, 0.78, "leaf_mid"),
                               (-0.58, -0.26, 4.15, 0.72, "leaf_mid"),
                               (0.10, -0.55, 5.05, 0.70, "leaf_light")):
        k.blob((cx, cy, cz), r, (1.0, 1.0, 0.82), pal, subdiv=1, jitter=0.20)
    return k.to_object("SM_Birch")


def dead_tree():
    k = Kit(seed=34)
    k.lathe([(0.0, 0.0), (0.22, 0.0), (0.16, 0.8), (0.10, 2.4), (0.07, 3.6), (0.0, 3.6)], 7, "bark_dark")
    branches = [
        ((0.0, 0.0, 2.0), (1.05, 0.25, 3.05), 0.085),
        ((0.0, 0.0, 2.5), (-0.90, -0.35, 3.35), 0.075),
        ((0.0, 0.0, 1.5), (0.75, -0.65, 2.35), 0.070),
        ((0.0, 0.0, 3.1), (-0.55, 0.60, 3.95), 0.060),
        ((0.0, 0.0, 3.4), (0.30, -0.20, 4.25), 0.055),
    ]
    for a, b, w in branches:
        k.beam(a, b, w, w, "bark_dark")
    return k.to_object("SM_DeadTree")


def bush_berry():
    k = Kit(seed=35)
    for cx, cy, cz, r in ((0.0, 0.0, 0.42, 0.48), (0.34, 0.12, 0.34, 0.34), (-0.30, -0.10, 0.36, 0.36)):
        k.blob((cx, cy, cz), r, (1.0, 1.0, 0.9), "leaf_mid", subdiv=1, jitter=0.22)
    for i in range(9):
        a = k.rng.uniform(0, TAU)
        r = k.rng.uniform(0.20, 0.46)
        k.blob((r * math.cos(a), r * math.sin(a), k.rng.uniform(0.30, 0.62)),
               0.045, (1, 1, 1), "bush_berry", subdiv=0, jitter=0.15)
    return k.to_object("SM_BushBerry")


def bush_dry():
    k = Kit(seed=36)
    for i in range(7):
        a = TAU * i / 7 + 0.3
        r = k.rng.uniform(0.10, 0.30)
        k.beam((0.06 * math.cos(a), 0.06 * math.sin(a), 0.0),
               (r * math.cos(a), r * math.sin(a), k.rng.uniform(0.35, 0.62)),
               0.025, 0.025, "wood_deep")
    for cx, cy, cz in ((0.18, 0.10, 0.48), (-0.20, -0.06, 0.44), (0.0, -0.22, 0.52)):
        k.blob((cx, cy, cz), 0.20, (1.0, 1.0, 0.55), "grass_dry", subdiv=1, jitter=0.25)
    return k.to_object("SM_BushDry")


def rocks():
    k = Kit(seed=37)
    specs = ((0.0, 0.0, 0.22, 0.42, "stone_mid"),
             (0.48, 0.22, 0.13, 0.26, "stone_light"),
             (-0.42, 0.28, 0.10, 0.22, "stone_dark"),
             (0.22, -0.45, 0.11, 0.24, "stone_mid"),
             (-0.30, -0.34, 0.08, 0.17, "stone_light"))
    for x, y, z, r, pal in specs:
        k.blob((x, y, z), r, (1.25, 1.0, 0.75), pal, subdiv=1, jitter=0.28)
    return k.to_object("SM_Rocks")


# ---------------------------------------------------------------- structures
def palisade():
    k = Kit(seed=41)
    for i in range(9):
        x = -1.44 + i * 0.36
        h = 2.15 + (0.18 if i % 2 else 0.0)
        k.lathe([(0.0, 0.0), (0.15, 0.0), (0.15, h), (0.0, h + 0.30)], 6, "wood_mid",
                xy=(x, 0.055 if i % 3 == 0 else 0.0))
    for z in (0.55, 1.75):
        k.beam((-1.55, -0.16, z), (1.55, -0.16, z), 0.12, 0.12, "wood_dark")
    return k.to_object("SM_Palisade")


def gate():
    k = Kit(seed=42)
    for sx in (-1, 1):
        k.box((sx * 1.30, 0.0, 1.25), (0.20, 0.20, 2.50), "wood_dark")
    k.box((0.0, 0.0, 2.56), (2.90, 0.22, 0.20), "wood_dark")
    for sx in (-1, 1):
        for i in range(4):
            k.box((sx * (0.18 + i * 0.27), 0.0, 1.18), (0.24, 0.07, 2.05),
                  "wood_light" if i % 2 == 0 else "wood_mid")
        for z in (0.35, 1.15, 1.95):
            k.box((sx * 0.60, 0.02, z), (1.20, 0.08, 0.13), "wood_dark")
        k.box((sx * 0.60, 0.05, 1.15), (1.05, 0.06, 0.11), "iron",
              rot=(0.0, 0.0, 0.0))
        k.box((sx * 0.12, -0.05, 1.15), (0.08, 0.10, 0.16), "iron")
    return k.to_object("SM_Gate")


def watchtower():
    k = Kit(seed=43)
    P = 3.4
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.beam((sx * 1.05, sy * 1.05, 0.0), (sx * 0.86, sy * 0.86, P), 0.16, 0.16, "wood_dark")
    for i in range(3):
        z = 0.5 + i * 1.0
        for sx in (-1, 1):
            k.beam((sx * 1.02, -1.02, z), (sx * 1.02, 1.02, z + 1.0), 0.09, 0.09, "wood_mid")
            k.beam((sx * 1.02, 1.02, z), (sx * 1.02, -1.02, z + 1.0), 0.09, 0.09, "wood_mid")
            k.beam((-1.02, sx * 1.02, z), (1.02, sx * 1.02, z + 1.0), 0.09, 0.09, "wood_mid")
    k.box((0.0, 0.0, P + 0.08), (2.5, 2.5, 0.16), "wood_light")
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((sx * 1.18, sy * 1.18, P + 0.62), (0.10, 0.10, 1.10), "wood_dark")
    for i, z in enumerate((P + 0.50, P + 1.05)):
        for sy in (-1, 1):
            k.box((0.0, sy * 1.18, z), (2.45, 0.08, 0.09), "wood_mid")
        for sx in (-1, 1):
            k.box((sx * 1.18, 0.0, z), (0.08, 2.45, 0.09), "wood_mid")
    roof = [(-1.42, 0.0), (1.42, 0.0), (0.0, 0.72)]
    k.prism(roof, "Y", 2.95, (0.0, 0.0, P + 1.25), "plank_grey")
    for i in range(5):
        k.box((0.0, -1.18, 0.55 + i * 0.62), (0.55, 0.07, 0.06), "wood_mid")
    for sx in (-1, 1):
        k.box((sx * 0.30, -1.18, 1.75), (0.06, 0.07, 3.0), "wood_mid")
    return k.to_object("SM_Watchtower")


def wall():
    k = Kit(seed=44)
    for i in range(9):
        z = 0.15 + i * 0.29
        y = 0.03 * (1 if i % 2 else -1)
        k.sweep([(-1.5, y, z), (1.5, y, z)], 0.145, 7, "wood_mid")
    for sx in (-1, 1):
        k.box((sx * 1.55, 0.0, 1.32), (0.16, 0.36, 2.70), "wood_dark")
    return k.to_object("SM_Wall")


def door():
    k = Kit(seed=45)
    k.box((0.0, 0.0, 1.02), (0.84, 0.06, 1.96), "wood_mid")
    for sx in (-1, 1):
        k.box((sx * 0.40, 0.0, 1.02), (0.08, 0.09, 2.00), "wood_dark")
    k.box((0.0, 0.0, 2.00), (0.88, 0.09, 0.08), "wood_dark")
    for z in (0.30, 0.75, 1.70):
        k.box((0.0, -0.04, z), (0.66, 0.03, 0.16), "wood_light")
    k.box((0.26, -0.06, 0.98), (0.09, 0.05, 0.05), "brass")
    return k.to_object("SM_Door")


def window():
    k = Kit(seed=46)
    W, H, T = 1.00, 1.10, 0.12
    for sx in (-1, 1):
        k.box((sx * (W / 2 - 0.05), 0.0, 0.0), (0.10, T, H), "wood_dark")
    for sz in (-1, 1):
        k.box((0.0, 0.0, sz * (H / 2 - 0.05)), (W, T, 0.10), "wood_dark")
    k.box((0.0, 0.0, 0.0), (0.07, T * 0.7, H - 0.1), "wood_dark")
    k.box((0.0, 0.0, 0.0), (W - 0.1, T * 0.7, 0.07), "wood_dark")
    for sx in (-1, 1):
        for sz in (-1, 1):
            k.box((sx * W / 4, 0.0, sz * H / 4), (W / 2 - 0.09, 0.03, H / 2 - 0.09), "water_light")
    k.translate_all((0.0, 0.0, H / 2 + 0.6))
    return k.to_object("SM_Window")


# ---------------------------------------------------------------- items
def jerry_can():
    k = Kit(seed=51)
    k.box((0.0, 0.0, 0.21), (0.34, 0.16, 0.42), "cloth_green")
    k.box((0.0, 0.0, 0.395), (0.30, 0.14, 0.04), "cloth_green")
    for i in range(3):
        k.sweep([(-0.09 + i * 0.09, 0.0, 0.42), (-0.09 + i * 0.09, 0.0, 0.47),
                 (-0.06 + i * 0.09, 0.0, 0.47)], 0.012, 5, "metal_dark")
    k.lathe([(0.0, 0.42), (0.035, 0.42), (0.035, 0.46), (0.028, 0.47), (0.0, 0.47)],
            7, "metal_dark", xy=(0.11, 0.0))
    k.box((-0.145, 0.0, 0.21), (0.02, 0.10, 0.30), "metal_dark")
    return k.to_object("SM_JerryCan")


def canned_food():
    k = Kit(seed=52)
    k.lathe([(0.0, 0.0), (0.043, 0.0), (0.045, 0.008), (0.045, 0.10), (0.043, 0.108), (0.0, 0.108)],
            10, "tin")
    k.lathe([(0.0462, 0.014), (0.0482, 0.054), (0.0462, 0.094)], 10, "label_green", close_profile=True)
    k.lathe([(0.0, 0.108), (0.040, 0.108), (0.040, 0.114), (0.0, 0.114)], 10, "metal_light")
    return k.to_object("SM_CannedFood")


def water_bottle():
    k = Kit(seed=53)
    k.lathe([(0.0, 0.0), (0.038, 0.0), (0.040, 0.02), (0.040, 0.17), (0.030, 0.20),
             (0.018, 0.215), (0.018, 0.245), (0.0, 0.245)], 8, "water_light")
    k.lathe([(0.0, 0.225), (0.022, 0.225), (0.022, 0.255), (0.0, 0.255)], 8, "cloth_blue")
    k.lathe([(0.0, 0.02), (0.036, 0.02), (0.036, 0.14), (0.0, 0.14)], 8, "water")
    return k.to_object("SM_WaterBottle")


def _fish(name, pal, smoke):
    k = Kit(seed=54 if not smoke else 55)
    body = [(0.0, -0.17), (0.045, -0.15), (0.070, -0.06), (0.072, 0.04),
            (0.055, 0.12), (0.030, 0.165), (0.0, 0.175)]
    k.lathe(body, 8, pal)
    k.scale_all((1.0, 0.55, 1.0))
    k.rotate_all(math.pi / 2, "Y")
    k.translate_all((0.0, 0.0, 0.075))
    # tail
    k.prism([(-0.02, 0.0), (0.02, 0.0), (0.045, 0.115), (-0.045, 0.115)],
            "Y", 0.02, (-0.185, 0.0, 0.075), pal)
    k.rotate_all(0.0, "Z")
    k.prism([(-0.02, 0.0), (0.02, 0.0), (0.035, 0.06), (-0.035, 0.06)],
            "Y", 0.02, (0.0, 0.0, 0.135), pal)
    if smoke:
        k.beam((-0.26, 0.0, 0.075), (0.26, 0.0, 0.075), 0.016, 0.016, "wood_deep")
    k.blob((0.11, -0.035, 0.075), 0.018, (1, 1, 1), "black", subdiv=0, jitter=0.0)
    k.blob((0.11, 0.035, 0.075), 0.018, (1, 1, 1), "black", subdiv=0, jitter=0.0)
    return k.to_object(name)


def fish_raw():
    return _fish("SM_FishRaw", "fish_body", False)


def fish_smoked():
    return _fish("SM_FishSmoked", "fish_smoked", True)


def smoker():
    k = Kit(seed=56)
    k.box((0.0, 0.0, 0.30), (0.34, 0.28, 0.42), "metal_dark")
    k.box((0.0, 0.0, 0.525), (0.36, 0.30, 0.05), "metal_mid")
    k.box((0.0, 0.0, 0.565), (0.10, 0.10, 0.04), "iron")
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((sx * 0.12, sy * 0.10, 0.045), (0.05, 0.05, 0.09), "iron")
    k.box((0.0, -0.145, 0.30), (0.24, 0.02, 0.16), "black")
    k.sweep([(0.08, -0.16, 0.30), (0.14, -0.16, 0.30)], 0.012, 5, "metal_light")
    k.lathe([(0.0, 0.545), (0.035, 0.545), (0.035, 0.72), (0.0, 0.72)], 8, "metal_dark", xy=(0.10, 0.06))
    return k.to_object("SM_Smoker")


def frying_pan():
    k = Kit(seed=57)
    k.lathe([(0.0, 0.0), (0.125, 0.0), (0.132, 0.012), (0.132, 0.055), (0.120, 0.060), (0.0, 0.060)],
            12, "iron")
    k.lathe([(0.0, 0.055), (0.112, 0.055), (0.112, 0.062), (0.0, 0.062)], 12, "coal")
    k.beam((0.135, 0.0, 0.045), (0.36, 0.0, 0.075), 0.045, 0.028, "wood_dark")
    return k.to_object("SM_FryingPan")


def vegetables():
    k = Kit(seed=58)
    # carrot (lying down)
    snap = k.snapshot()
    k.lathe([(0.0, 0.0), (0.030, 0.012), (0.038, 0.13), (0.0, 0.20)], 7, "veg_orange")
    k.lathe([(0.0, 0.20), (0.028, 0.235), (0.0, 0.27)], 6, "veg_green")
    k.transform_new(snap, translate=(-0.20, 0.0, 0.045), rotate=1.35, axis="Y")
    # potato
    k.blob((0.09, -0.03, 0.058), 0.075, (1.35, 1.0, 0.78), "sand", subdiv=1, jitter=0.18)
    # onion
    snap = k.snapshot()
    k.lathe([(0.0, 0.0), (0.045, 0.012), (0.050, 0.050), (0.030, 0.085), (0.0, 0.10)], 8, "veg_purple")
    k.lathe([(0.0, 0.10), (0.012, 0.115), (0.0, 0.13)], 5, "veg_green")
    k.transform_new(snap, translate=(0.21, 0.08, 0.0))
    return k.to_object("SM_Vegetables")


def amber():
    k = Kit(seed=59)
    specs = ((0.0, 0.0, 0.02, 1.00, 1.00, 0.00),
             (0.17, 0.07, 0.0, 0.62, 0.70, 0.30),
             (-0.14, 0.10, 0.0, 0.52, 0.58, -0.34),
             (0.04, -0.17, 0.0, 0.46, 0.50, 0.14))
    k.slot = 1
    for x, y, z, s, hs, tilt in specs:
        snap = k.snapshot()
        k.lathe([(0.0, 0.0), (0.070 * s, 0.014), (0.080 * s, 0.10 * hs),
                 (0.052 * s, 0.22 * hs), (0.0, 0.32 * hs)], 6, "amber")
        k.transform_new(snap, translate=(x, y, z), rotate=tilt, axis="Y")
    k.slot = 0
    k.blob((0.0, 0.0, 0.02), 0.13, (1.5, 1.3, 0.40), "stone_mid", subdiv=1, jitter=0.25)
    return k.to_object("SM_Amber")


def lantern():
    k = Kit(seed=61)
    SEG = 12
    # iron foot
    k.lathe([(0.0, 0.0), (0.041, 0.0), (0.049, 0.006), (0.050, 0.016), (0.0545, 0.022)],
            SEG, "iron")
    k.lathe([(0.0545, 0.022), (0.0560, 0.024), (0.0545, 0.026)], SEG, "brass_dark",
            close_profile=True)
    # painted tank
    k.lathe([(0.0540, 0.026), (0.0548, 0.048), (0.0555, 0.070), (0.0550, 0.086),
             (0.0500, 0.093), (0.0420, 0.098), (0.0345, 0.100), (0.0, 0.100)],
            SEG, "label_green")
    # brass collar / burner
    k.lathe([(0.0350, 0.100), (0.0380, 0.103), (0.0380, 0.109), (0.0330, 0.112)],
            SEG, "brass")
    k.lathe([(0.0, 0.112), (0.019, 0.112), (0.019, 0.119), (0.012, 0.122), (0.0, 0.122)],
            SEG, "coal")
    # globe (emissive glass)
    k.slot = 1
    k.lathe([(0.034, 0.108), (0.041, 0.121), (0.046, 0.148), (0.046, 0.166),
             (0.043, 0.183), (0.037, 0.192), (0.034, 0.194)], SEG, "ember_hot")
    k.slot = 0
    k.lathe([(0.0468, 0.107), (0.0495, 0.110), (0.0468, 0.113)], SEG, "brass_dark",
            close_profile=True)
    # top plate / vent / cap
    k.lathe([(0.034, 0.194), (0.047, 0.197), (0.049, 0.201), (0.044, 0.204), (0.0, 0.204)],
            SEG, "label_green")
    k.lathe([(0.041, 0.204), (0.037, 0.217), (0.031, 0.231), (0.030, 0.232)],
            SEG, "plank_grey_d")
    k.lathe([(0.030, 0.232), (0.023, 0.238), (0.020, 0.243), (0.012, 0.245),
             (0.008, 0.248), (0.0, 0.248)], SEG, "brass_dark")
    # cage rods
    for a_deg in (45, 135, 225, 315):
        a = math.radians(a_deg)
        x, y = 0.0515 * math.cos(a), 0.0515 * math.sin(a)
        k.sweep([(x, y, 0.111), (x, y, 0.196)], 0.0040, 6, "brass_dark")
    # bail handle + lugs
    arc = []
    for i in range(17):
        th = math.pi * i / 16
        arc.append((0.051 * math.cos(th), 0.0, 0.201 + 0.080 * math.sin(th)))
    k.sweep(arc, 0.0042, 6, "brass_dark")
    for sx in (-1, 1):
        k.box((sx * 0.047, 0.0, 0.201), (0.011, 0.015, 0.017), "brass_dark")
    # fuel cap
    cap_a = math.radians(215)
    k.lathe([(0.0, 0.088), (0.012, 0.088), (0.013, 0.095), (0.010, 0.098), (0.0, 0.098)],
            10, "brass", xy=(0.030 * math.cos(cap_a), 0.030 * math.sin(cap_a)))
    # control wheel
    k.sweep([(0.0, -0.030, 0.110), (0.0, -0.049, 0.110)], 0.010, 8, "brass")
    # flame
    k.slot = 1
    k.lathe([(0.0, 0.119), (0.0045, 0.124), (0.0070, 0.132), (0.0055, 0.141),
             (0.0028, 0.146), (0.0, 0.149)], 8, "ember_hot")
    k.slot = 0
    return k.to_object("SM_KeroseneLantern")


# ---------------------------------------------------------------- weapons
import weapons as W

W = importlib.reload(W)


# ---------------------------------------------------------------- post-process
from mathutils.bvhtree import BVHTree
from mathutils import kdtree


def _hemisphere_dirs(n):
    dirs = []
    golden = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(n):
        u = (i + 0.5) / n
        z = math.sqrt(1.0 - u)      # cosine weighted
        r = math.sqrt(u)
        phi = i * golden
        dirs.append(Vector((r * math.cos(phi), r * math.sin(phi), z)))
    return dirs


def bake_ao(ob, samples=26, dist=1.6, strength=0.85):
    """Analytic ambient occlusion written into a corner colour layer."""
    me = ob.data
    verts = [v.co.copy() for v in me.vertices]
    polys = [list(p.vertices) for p in me.polygons]
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemisphere_dirs(samples)
    normals = [v.normal.copy() for v in me.vertices]
    ao = []
    for co, n in zip(verts, normals):
        n = n.normalized()
        # basis
        up = Vector((0.0, 0.0, 1.0))
        if abs(n.dot(up)) > 0.95:
            up = Vector((1.0, 0.0, 0.0))
        tx = n.cross(up).normalized()
        ty = n.cross(tx).normalized()
        origin = co + n * 0.0015
        hits = 0
        for d in dirs:
            wd = tx * d.x + ty * d.y + n * d.z
            loc, nrm, idx, dd = tree.ray_cast(origin, wd, dist)
            if loc is not None:
                hits += 1
        ao.append(1.0 - (hits / float(samples)))

    for name in list(me.color_attributes.keys()):
        if name == "AO":
            me.color_attributes.remove(me.color_attributes[name])
    attr = me.color_attributes.new(name="AO", type="BYTE_COLOR", domain="CORNER")
    data = attr.data
    for p in me.polygons:
        for li in p.loop_indices:
            vi = me.loops[li].vertex_index
            v = ao[vi] ** 1.25
            v = 1.0 - (1.0 - v) * strength
            data[li].color = (v, v, v, 1.0)
    return ao


def make_lod(ob, ratio=0.38):
    """Decimated copy that keeps flat palette colours (UVs re-derived per face)."""
    src = ob.data
    centers = [p.center.copy() for p in src.polygons]
    uv0 = src.uv_layers[0].data
    cell = []
    for p in src.polygons:
        uv = uv0[p.loop_start].uv
        cx = min(7, max(0, int(uv.x * 8)))
        cy = min(7, max(0, int(uv.y * 8)))
        cell.append((cx, cy))

    lod = ob.copy()
    lod.data = src.copy()
    lod.name = ob.name + "_LOD1"
    lod.data.name = lod.name
    bpy.context.scene.collection.objects.link(lod)  # noqa: F821

    mod = lod.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = lod  # noqa: F821
    try:
        with bpy.context.temp_override(object=lod, active_object=lod, selected_objects=[lod]):  # noqa: F821
            bpy.ops.object.modifier_apply(modifier=mod.name)  # noqa: F821
    except Exception:
        bpy.ops.object.modifier_apply(modifier=mod.name)  # noqa: F821

    me = lod.data
    kd = kdtree.KDTree(len(centers))
    for i, c in enumerate(centers):
        kd.insert(c, i)
    kd.balance()

    uv = me.uv_layers[0].data
    for p in me.polygons:
        co, idx, d = kd.find(p.center)
        cx, cy = cell[idx]
        u = (cx * 64 + 32) / 512.0
        v = (cy * 64 + 32) / 512.0
        for li in p.loop_indices:
            uv[li].uv = (u, v)
        p.use_smooth = False
    return lod


BUILDERS = [
    campfire, tripod, workbench, table, chair, bed, chest, barrel, crate, stove, log_prop,
    pine_tall, pine_small, spruce, pine_red, birch, dead_tree, bush_berry, bush_dry, rocks,
    palisade, gate, watchtower, wall, door, window,
    jerry_can, canned_food, water_bottle, fish_raw, fish_smoked, smoker, frying_pan,
    vegetables, amber, lantern,
    W.axe, W.knife, W.toz, W.ak74, W.rifle, W.pm, W.tt, W.bow, W.arrow, W.crossbow, W.bolt,
    W.ammo_shell, W.ammo_rifle, W.ammo_pistol, W.ammo_box, W.nail_bat, W.fishing_rod,
    W.wattle_fence, W.woodpile,
]

objects = []
errors = []
for fn in BUILDERS:
    try:
        objects.append(fn())
    except Exception as exc:  # noqa: BLE001
        import traceback
        errors.append((fn.__name__, repr(exc)))
        traceback.print_exc()

layout(objects, columns=4, spacing=2.4)

print("BUILT:", len(objects))
for ob in objects:
    me = ob.data
    me.calc_loop_triangles()
    print("  %-16s tris=%4d  dims=%.2f x %.2f x %.2f" % (
        ob.name, len(me.loop_triangles), ob.dimensions.x, ob.dimensions.y, ob.dimensions.z))
if errors:
    print("ERRORS:", errors)

# bake AO, export LOD0 + LOD1
lod_report = []
for ob in objects:
    bake_ao(ob)
    export_prop(ob, OUT)
    lod = make_lod(ob, 0.38)
    bake_ao(lod)
    export_prop(lod, OUT, name=lod.name)
    ob.data.calc_loop_triangles()
    lod.data.calc_loop_triangles()
    lod_report.append((ob.name, len(ob.data.loop_triangles), len(lod.data.loop_triangles)))
print("EXPORTED to", OUT)

print("LOD RATIOS:")
ratios = []
for name, t0, t1 in lod_report:
    r = (t1 / float(t0)) if t0 else 0.0
    ratios.append(r)
    print("  %-18s %4d -> %3d  (%.0f%%)" % (name, t0, t1, r * 100))
if ratios:
    print("AVG LOD1 RATIO: %.0f%%" % (100.0 * sum(ratios) / len(ratios)))
