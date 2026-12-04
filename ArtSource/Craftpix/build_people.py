"""Restyle the Craftpix medieval people into Perimeter's post-apocalyptic cast.

Run:
    blender --background --factory-startup --python build_people.py

Every source character keeps its Craftpix rig and silhouette, but gets:
  * the Perimeter palette (weathered canvas, rust, scrap steel, tectonic amber)
  * scavenged gear built in Blender (respirators, goggles, hoods, pauldrons,
    chest rigs, packs, wraps, ragged coats, amber charms, slung rifles)
  * a relaxed survivor idle pose
Outputs FBX files to Assets/Art/Models/People and a palette texture.
"""

import json
import math
import os
import random
import sys

import bpy
from mathutils import Vector

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Craftpix"
SRC = BASE + "/craftpix-net-700077-free-medieval-3d-people-low-poly-models/fbx/people_unity"
TEX_SRC = BASE + "/craftpix-net-700077-free-medieval-3d-people-low-poly-models/texture/people_texture_map.png"
OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/People"
TEX_OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_People_Apocalypse.png"
if BASE not in sys.path:
    sys.path.insert(0, BASE)

import craftpix_common as cp
import importlib
importlib.reload(cp)

from craftpix_common import Gear, BAND, band_v, band_v as _bv  # noqa: E402

# ---------------------------------------------------------------- roles
# source file -> archetype + gear loadout
ROLES = {
    "peasant_1": dict(
        name="settler_scout", role="Scout", mask="respirator", goggles=False,
        hood=True, pauldron=None, chest=False, pack="light", wraps=True,
        belt=True, satchel=False, ragged="short", charm=True, rifle=False,
        knee="L", scarf=False, cape=False, toolbelt=False),
    "peasant_2": dict(
        name="settler_herbalist", role="Herbalist", mask="bandana", goggles=False,
        hood=False, pauldron=None, chest=False, pack=None, wraps=True,
        belt=True, satchel=True, ragged="apron", charm=True, rifle=False,
        knee=None, scarf=True, cape=False, toolbelt=False),
    "peasant_3": dict(
        name="settler_scavenger", role="Scavenger", mask="respirator", goggles=False,
        hood=False, pauldron="R", chest=True, pack="full", wraps=True,
        belt=True, satchel=False, ragged="short", charm=False, rifle=False,
        knee="L", scarf=False, cape=False, toolbelt=False),
    "peasant_4": dict(
        name="settler_farmer", role="Farmer", mask="halfmask", goggles=False,
        hood=False, pauldron=None, chest=False, pack=None, wraps=True,
        belt=True, satchel=True, ragged="apron", charm=False, rifle=False,
        knee="R", scarf=False, cape=False, toolbelt=False),
    "peasant_5": dict(
        name="settler_mechanic", role="Mechanic", mask=None, goggles="forehead",
        hood=False, pauldron="L", chest=True, pack=None, wraps=True,
        belt=True, satchel=False, ragged="short", charm=False, rifle=False,
        knee="L", scarf=False, cape=False, toolbelt=True),
    "peasant_6": dict(
        name="settler_forager", role="Forager", mask="bandana", goggles=False,
        hood=False, pauldron=None, chest=False, pack=None, wraps=False,
        belt=True, satchel=True, ragged="short", charm=True, rifle=False,
        knee=None, scarf=True, cape=False, toolbelt=False),
    "city_dwellers_1": dict(
        name="settler_guard", role="Guard", mask="respirator", goggles=False,
        hood=True, pauldron="both", chest=True, pack=None, wraps=True,
        belt=True, satchel=False, ragged="short", charm=False, rifle=True,
        knee="R", scarf=False, cape=False, toolbelt=False),
    "city_dwellers_2": dict(
        name="settler_trader", role="Trader", mask="hang", goggles=True,
        hood=False, pauldron=None, chest=False, pack="full", wraps=False,
        belt=True, satchel=True, ragged="short", charm=True, rifle=False,
        knee=None, scarf=False, cape=False, toolbelt=False),
    "rich_citizzens_1": dict(
        name="settler_quartermaster", role="Quartermaster", mask=None, goggles=True,
        hood=False, pauldron=None, chest=True, pack=None, wraps=False,
        belt=True, satchel=True, ragged="short", charm=True, rifle=False,
        knee=None, scarf=False, cape=False, toolbelt=True),
    "rich_citizzens_2": dict(
        name="settler_cook", role="Cook", mask=None, goggles=False,
        hood=False, pauldron=None, chest=False, pack=None, wraps=False,
        belt=True, satchel=False, ragged="apron", charm=False, rifle=False,
        knee=None, scarf=True, cape=False, toolbelt=False),
    "rich_citizzens_3": dict(
        name="settler_engineer", role="Engineer", mask="halfmask", goggles=True,
        hood=True, pauldron="L", chest=True, pack="light", wraps=True,
        belt=True, satchel=False, ragged="short", charm=False, rifle=False,
        knee="L", scarf=False, cape=False, toolbelt=True),
    "rich_citizzens_4": dict(
        name="settler_marksman", role="Marksman", mask="respirator", goggles=False,
        hood=True, pauldron=None, chest=True, pack=None, wraps=True,
        belt=True, satchel=False, ragged="slit", charm=False, rifle=True,
        knee="R", scarf=False, cape=True, toolbelt=False),
    "king": dict(
        name="settler_warden", role="Warden", mask="respirator", goggles=False,
        hood=False, pauldron="both", chest=True, pack=None, wraps=True,
        belt=True, satchel=False, ragged="long", charm=True, rifle=False,
        knee=None, scarf=False, cape=True, toolbelt=False),
    "queen": dict(
        name="settler_matriarch", role="Matriarch", mask="hang", goggles=True,
        hood=False, pauldron=None, chest=False, pack=None, wraps=False,
        belt=True, satchel=True, ragged="long", charm=True, rifle=False,
        knee=None, scarf=True, cape=True, toolbelt=False),
}


# ---------------------------------------------------------------- measurements
def measure(ob, arm):
    m = {}
    for g in ("Head", "Spine_01", "Spine_02", "Spine_03", "Pelvis",
              "Upperarm_L", "Upperarm_R", "Lowerarm_L", "Lowerarm_R",
              "Calf_L", "Calf_R", "Hand_L", "Hand_R", "Neck_01"):
        bb = cp.group_bbox(ob, g, 0.4)
        if bb:
            m[g] = bb
    for g in ("Head", "Neck_01", "Spine_01", "Spine_02", "Spine_03", "Pelvis",
              "Clavicle_L", "Clavicle_R", "Upperarm_L", "Upperarm_R",
              "Lowerarm_L", "Lowerarm_R", "Hand_L", "Hand_R",
              "Thigh_L", "Thigh_R", "Calf_L", "Calf_R", "Foot_L", "Foot_R"):
        seg = cp.bone_seg(arm, g)
        if seg:
            m["bone_" + g] = seg
    return m


def face_metrics(ob, m):
    hb = m["Head"]
    mn, mx = hb
    h = mx.y - mn.y
    w = mx.x - mn.x
    d = mx.z - mn.z
    # frontmost nose area, ignoring hat brims and hair
    nose = []
    for v in ob.data.vertices:
        if abs(v.co.x) < max(0.045, w * 0.22) and mn.y + h * 0.16 <= v.co.y <= mn.y + h * 0.5:
            nose.append(v.co.z)
    nose.sort()
    nz = nose[int(len(nose) * 0.85)] if nose else mx.z
    return dict(hb=hb, h=h, w=w, d=d,
                mouth_y=mn.y + h * 0.27, eye_y=mn.y + h * 0.50,
                nose_z=nz, center_z=(mn.z + mx.z) * 0.5)


# ---------------------------------------------------------------- gear builders
def add_mask(g, ob, m, fm, style):
    if not style:
        return
    nx = max(0.095, min(0.125, fm["w"] * 0.55))
    ny = max(0.062, min(0.082, fm["h"] * 0.28))
    z = fm["nose_z"] + 0.012
    y = fm["mouth_y"]
    if style == "bandana":
        # cloth over the lower face, knotted at the back
        g.box((0, y + 0.012, z + 0.012), (nx * 1.20, ny * 1.45, 0.032),
              BAND["beige_faded"], "Head", taper=0.72)
        g.box((0, y - 0.02, z - 0.03), (nx * 0.9, ny * 0.6, 0.03),
              BAND["beige_faded"], "Head")
        g.ribbon([(nx * 0.55, y + 0.01, z - 0.02),
                  (nx * 0.55, y, -0.02),
                  (nx * 0.42, y - 0.02, -0.10)],
                 0.028, 0.012, BAND["beige_faded"], "Head", up=(0, 1, 0))
        return
    # respirator: narrow muzzle with one central filter canister
    g.box((0, y + 0.004, z + 0.034), (nx * 0.92, ny * 1.45, 0.070),
          BAND["charcoal"], "Head", taper=0.70)
    if style == "respirator":
        g.cyl((0, y - 0.004, z + 0.074), 0.034, 0.048, BAND["leather_dark"],
              "Head", segments=10, axis='Z')
        g.cyl((0, y - 0.004, z + 0.099), 0.025, 0.012, BAND["rust"],
              "Head", segments=10, axis='Z')
        g.cyl((0, y - 0.004, z + 0.106), 0.011, 0.008, BAND["charcoal"],
              "Head", segments=8, axis='Z')
    # cheek vents
    for sx in (-1, 1):
        g.cyl((sx * nx * 0.52, y + 0.012, z + 0.030), 0.013, 0.018,
              BAND["rust"], "Head", segments=6, axis='Z')
    # harness straps around the skull
    for sy in (-1, 1):
        g.ribbon([(sy * nx * 0.40, y + 0.005, z + 0.01),
                  (sy * (nx * 0.78), y + 0.02, z - 0.06),
                  (sy * (nx * 0.55), y + 0.04, -0.07),
                  (0, y + 0.05, -0.10)],
                 0.024, 0.012, BAND["leather_dark"], "Head", up=(0, 1, 0))


def add_goggles(g, ob, m, fm, mode):
    if not mode:
        return
    forehead = mode == "forehead"
    y = fm["eye_y"] + (fm["h"] * 0.16 if forehead else 0.0)
    z = fm["nose_z"] + 0.006
    rx = max(0.032, min(0.040, fm["w"] * 0.16))
    for sx in (-1, 1):
        # dark rim, amber iris ring, dark glass
        g.cyl((sx * rx * 1.55, y, z), rx * 1.06, 0.024, BAND["charcoal"],
              "Head", segments=10, axis='Z')
        g.cyl((sx * rx * 1.55, y, z + 0.013), rx * 0.72, 0.010, BAND["amber"],
              "Head", segments=10, axis='Z')
        g.cyl((sx * rx * 1.55, y, z + 0.021), rx * 0.42, 0.010,
              BAND["charcoal"], "Head", segments=10, axis='Z')
    # bridge + strap
    g.box((0, y, z + 0.002), (rx * 0.9, 0.014, 0.014), BAND["charcoal"], "Head")
    g.ribbon([(-rx * 1.7, y - 0.005, z - 0.005),
              (-fm["w"] * 0.5, y + 0.01, z - 0.05),
              (0, y + 0.01, -0.09),
              (fm["w"] * 0.5, y + 0.01, z - 0.05),
              (rx * 1.7, y - 0.005, z - 0.005)],
             0.020, 0.010, BAND["leather_dark"], "Head", up=(0, 1, 0))


def add_hood(g, ob, m, fm, band):
    hb = fm["hb"]
    cx = 0.0
    cz = fm["center_z"]
    rx = min(fm["w"], 0.26) * 0.5 + 0.022
    rz = min(fm["d"], 0.26) * 0.5 + 0.012
    g.hood_shell((cx, 0, cz), rx, rz,
                 crown_y=hb[1].y + 0.045,
                 front_y=fm["eye_y"] + 0.075,
                 jaw_y=hb[0].y + 0.020,
                 back_y=hb[0].y - 0.095,
                 band=band, bone="Head", seed=7)


def add_scarf(g, ob, m, fm):
    neck = m.get("bone_Neck_01") or m.get("bone_Head")
    if not neck:
        return
    _, tail = neck
    y = tail.y - 0.01
    t = m.get("Spine_03") or m.get("Spine_02")
    if not t:
        return
    rx = (t[1].x - t[0].x) * 0.5 + 0.01
    rz = (t[1].z - t[0].z) * 0.5 + 0.01
    g.ring((0, y, (t[0].z + t[1].z) * 0.5), rx, rz, 0.055,
           BAND["rust"], "Neck_01", segments=10, thickness=0.03)
    # hanging tail
    fz = t[1].z
    g.ribbon([(rx * 0.4, y - 0.02, fz + 0.01),
              (rx * 0.55, y - 0.12, fz + 0.02),
              (rx * 0.35, y - 0.22, fz + 0.01)],
             0.055, 0.012, BAND["rust"], "Neck_01", up=(0, 0, 1))


def add_cape(g, ob, m, fm, band):
    t = m.get("Spine_03") or m.get("Spine_02")
    p = m.get("Pelvis")
    if not t or not p:
        return
    rx = (t[1].x - t[0].x) * 0.5 + 0.05
    rz = (t[1].z - t[0].z) * 0.5 + 0.06
    g.ragged_panel(top_y=t[1].y - 0.02, bottom_y=p[0].y - 0.18,
                   rx=rx, rz=rz, band=band, bone="Spine_03",
                   rows=4, segments=8, front_gap=2.55, flare=1.35, seed=21)


def add_pauldron(g, ob, m, fm, side):
    sides = ["L", "R"] if side == "both" else [side]
    for s in sides:
        seg = m.get("bone_Upperarm_" + s)
        if not seg:
            continue
        head, tail = seg
        d = (tail - head).normalized()
        for i, (t, w, h) in enumerate(((0.02, 0.19, 0.055), (0.16, 0.16, 0.045))):
            c = head + d * t + Vector((0, 0.035 if i == 0 else 0.02, 0))
            g.plate((c.x, c.y, c.z), (w, 0.045, 0.17),
                    BAND["scrap_steel"] if i == 0 else BAND["rust"],
                    "Upperarm_" + s, tilt=0.7)
        # rivets
        for k in range(3):
            c = head + d * (0.02 + 0.05 * k) + Vector((0, 0.06, 0))
            g.box((c.x, c.y, c.z), (0.022, 0.022, 0.022),
                  BAND["leather_dark"], "Upperarm_" + s)


def add_chest_rig(g, ob, m, fm, side="L"):
    t = m.get("Spine_02") or m.get("Spine_03")
    p = m.get("Pelvis")
    if not t or not p:
        return
    ty0, ty1 = t[0].y, t[1].y
    tx = (t[1].x - t[0].x) * 0.5
    fz = t[1].z
    sh = m.get("bone_Clavicle_" + side)
    if not sh:
        return
    sx = sh[1].x
    pts = [(sx, ty1 - 0.02, fz + 0.012),
           (sx * 0.35, (ty0 + ty1) * 0.5, fz + 0.022),
           (-sx * 0.55, ty0 + 0.02, fz + 0.018)]
    g.ribbon(pts, 0.052, 0.014, BAND["leather_dark"], "Spine_02", up=(0, 1, 0))
    # ammo/utility pouches on the strap
    for i, (x, y, z) in enumerate(((sx * 0.62, (ty0 + ty1) * 0.5 + 0.03, fz + 0.03),
                                   (sx * 0.28, ty0 + 0.05, fz + 0.035))):
        g.box((x, y, z), (0.075, 0.09, 0.045), BAND["olive_faded"], "Spine_02")
        g.box((x, y + 0.055, z + 0.005), (0.07, 0.032, 0.05),
              BAND["leather_dark"], "Spine_02")
        g.box((x + 0.018, y + 0.075, z + 0.03), (0.012, 0.012, 0.012),
              BAND["scrap_steel"], "Spine_02")


def add_pack(g, ob, m, fm, style):
    t = m.get("Spine_02") or m.get("Spine_03")
    if not t:
        return
    y0, y1 = t[0].y, t[1].y
    cy = (y0 + y1) * 0.5 - 0.05
    bz = t[0].z
    depth = 0.16 if style == "full" else 0.12
    w = 0.27 if style == "full" else 0.21
    h = 0.32 if style == "full" else 0.22
    g.box((0, cy, bz - depth * 0.55), (w, h, depth), BAND["olive_faded"], "Spine_02")
    g.box((0, cy + h * 0.38, bz - depth * 0.55), (w * 1.02, h * 0.28, depth * 1.06),
          BAND["rust"], "Spine_02", taper=0.9)
    # bedroll
    g.cyl((0, cy + h * 0.56, bz - depth * 0.55), 0.05, w * 0.94,
          BAND["beige_faded"], "Spine_02", segments=8, axis='X')
    for sx in (-1, 1):
        g.ring((sx * w * 0.34, cy + h * 0.56, bz - depth * 0.55), 0.052, 0.052,
               0.02, BAND["leather_dark"], "Spine_02", segments=8)
    # shoulder straps
    for sx in (-1, 1):
        g.ribbon([(sx * w * 0.34, cy + h * 0.42, bz - depth * 0.15),
                  (sx * w * 0.40, y1 + 0.03, bz * 0.4),
                  (sx * w * 0.40, y1 - 0.01, t[1].z * 0.6),
                  (sx * w * 0.38, y1 - 0.04, t[1].z + 0.01)],
                 0.045, 0.014, BAND["leather_dark"], "Spine_02", up=(0, 1, 0))
    # side pouch
    g.box((w * 0.55, cy - h * 0.18, bz - depth * 0.5), (0.07, 0.10, 0.09),
          BAND["leather_worn"], "Spine_02")
    if style == "full":
        # rolled mat + radio antenna
        g.tube((w * 0.4, cy + h * 0.62, bz - depth * 0.3),
               (w * 0.55, cy + h * 0.95, bz - depth * 0.2),
               0.008, BAND["scrap_steel"], "Spine_02", segments=4)
        g.box((w * 0.4, cy + h * 0.60, bz - depth * 0.3), (0.03, 0.045, 0.03),
              BAND["charcoal"], "Spine_02")


def add_belt(g, ob, m, fm, mask_hang=False):
    p = m.get("Pelvis")
    if not p:
        return
    rx = (p[1].x - p[0].x) * 0.5 + 0.018
    rz = (p[1].z - p[0].z) * 0.5 + 0.018
    y = p[1].y - 0.015
    cz = (p[0].z + p[1].z) * 0.5
    g.ring((0, y, cz), rx, rz, 0.045, BAND["leather_dark"], "Pelvis",
           segments=12, thickness=0.022)
    g.box((0, y, cz + rz + 0.012), (0.06, 0.05, 0.02), BAND["scrap_steel"], "Pelvis")
    # pouches around the front
    for ang, sx in ((0.55, 1), (-0.55, -1)):
        x = math.sin(ang) * rx * 1.02
        z = math.cos(ang) * rz * 1.02 + cz
        g.box((sx * abs(x), y - 0.05, z), (0.085, 0.105, 0.055),
              BAND["leather_worn"], "Pelvis", rot=(0, 0, -sx * 0.25))
        g.box((sx * abs(x), y - 0.005, z + 0.005), (0.088, 0.035, 0.06),
              BAND["leather_dark"], "Pelvis", rot=(0, 0, -sx * 0.25))
    # canteen
    g.cyl((rx * 0.95, y - 0.03, cz - 0.02), 0.042, 0.075, BAND["scrap_steel"],
          "Pelvis", segments=8, axis='Z')
    g.cyl((rx * 0.95, y + 0.02, cz - 0.02), 0.018, 0.025, BAND["charcoal"],
          "Pelvis", segments=6, axis='Z')
    if mask_hang:
        # respirator clipped to the belt, matriarch/trader style
        g.box((rx * 0.62, y - 0.06, cz + rz * 0.5), (0.10, 0.075, 0.05),
              BAND["charcoal"], "Pelvis", rot=(0.15, 0, 0.3))


def add_wraps(g, ob, m, fm):
    for s in ("L", "R"):
        seg = m.get("bone_Lowerarm_" + s)
        if not seg:
            continue
        head, tail = seg
        d = tail - head
        for t, ln, band in ((0.18, 0.16, BAND["leather_worn"]),
                            (0.52, 0.14, BAND["beige_faded"])):
            a = head + d * t
            b = head + d * (t + ln)
            g.tube(a, b, 0.052, band, "Lowerarm_" + s, segments=6, taper=0.94)
            g.tube(a - d * 0.012, a + d * 0.012, 0.056, BAND["leather_dark"],
                   "Lowerarm_" + s, segments=6)
        # fingerless glove cuff
        hseg = m.get("bone_Hand_" + s)
        if hseg:
            g.tube(hseg[0], hseg[0] + (hseg[1] - hseg[0]) * 0.45, 0.048,
                   BAND["leather_dark"], "Hand_" + s, segments=6)


def add_knee(g, ob, m, fm, side):
    seg = m.get("bone_Calf_" + side)
    if not seg:
        return
    head, tail = seg
    d = (tail - head).normalized()
    c = head + d * 0.10
    fz = 0.0
    p = m.get("Pelvis")
    if p:
        fz = (p[0].z + p[1].z) * 0.5
    g.plate((c.x, c.y, c.z + 0.045), (0.105, 0.04, 0.12), BAND["scrap_steel"],
            "Calf_" + side, rot=(0.25, 0, 0))
    g.ribbon([(c.x - 0.05, c.y + 0.02, c.z + 0.02),
              (c.x, c.y, c.z - 0.03),
              (c.x + 0.05, c.y + 0.02, c.z + 0.02)],
             0.022, 0.012, BAND["leather_dark"], "Calf_" + side, up=(0, 1, 0))


def add_satchel(g, ob, m, fm, side="L"):
    p = m.get("Pelvis")
    t = m.get("Spine_03") or m.get("Spine_02")
    if not p or not t:
        return
    rx = (p[1].x - p[0].x) * 0.5
    cz = (p[0].z + p[1].z) * 0.5
    y = p[1].y - 0.06
    x = rx + 0.055
    g.box((x, y, cz), (0.09, 0.15, 0.19), BAND["leather_worn"], "Pelvis",
          rot=(0, 0.1, 0))
    g.box((x, y + 0.085, cz + 0.01), (0.095, 0.04, 0.20),
          BAND["leather_dark"], "Pelvis", rot=(0, 0.1, 0))
    g.box((x + 0.002, y + 0.08, cz + 0.10), (0.04, 0.02, 0.025),
          BAND["scrap_steel"], "Pelvis")
    # cross-body strap
    sx = t[1].x * 0.9
    g.ribbon([(-sx, t[1].y - 0.03, t[1].z + 0.012),
              (-sx * 0.3, (t[0].y + t[1].y) * 0.5, t[1].z + 0.02),
              (sx * 0.55, t[0].y, t[1].z + 0.01),
              (x * 0.85, y + 0.06, cz + 0.03)],
             0.04, 0.012, BAND["leather_dark"], "Spine_02", up=(0, 1, 0))


def add_toolbelt(g, ob, m, fm):
    p = m.get("Pelvis")
    if not p:
        return
    rx = (p[1].x - p[0].x) * 0.5 + 0.02
    cz = (p[0].z + p[1].z) * 0.5
    y = p[1].y - 0.04
    # hanging tools on the right hip
    for i, (dz, ln, band) in enumerate(((-0.02, 0.16, BAND["scrap_steel"]),
                                        (0.06, 0.13, BAND["rust"]))):
        g.tube((rx * 0.95, y, cz + dz), (rx * 0.95, y - ln, cz + dz),
               0.012, band, "Pelvis", segments=4)
    g.box((rx * 0.95, y - 0.01, cz + 0.02), (0.07, 0.06, 0.08),
          BAND["leather_dark"], "Pelvis")
    # wrench loop
    g.ring((rx * 0.9, y - 0.10, cz - 0.04), 0.028, 0.028, 0.012,
           BAND["scrap_steel"], "Pelvis", segments=6)


def add_ragged_coat(g, ob, m, fm, style, band):
    p = m.get("Pelvis")
    if not p:
        return
    rx = (p[1].x - p[0].x) * 0.5 + 0.035
    rz = (p[1].z - p[0].z) * 0.5 + 0.035
    top = p[1].y - 0.02
    if style == "long":
        bottom = p[0].y - 0.52
        flare = 1.30
    elif style == "slit":
        bottom = p[0].y - 0.38
        flare = 1.24
    elif style == "apron":
        bottom = p[0].y - 0.30
        flare = 1.12
    else:
        bottom = p[0].y - 0.24
        flare = 1.16
    if style == "apron": band = BAND["beige_faded"]
    g.ragged_panel(top_y=top, bottom_y=bottom, rx=rx, rz=rz, band=band,
                   bone="Pelvis", rows=4, segments=10,
                   front_gap={"long": 0.95, "slit": 1.30}.get(style, 1.25) if style != "apron" else 1.7,
                   flare=flare, seed=31 + len(style))
    # stitched repairs: small mismatched patches on the side panels
    rng = random.Random(77 + len(style))
    patch_bands = [BAND["rust"], BAND["beige_faded"], BAND["canvas_dirty"]]
    for i in range(3):
        a = rng.choice((0.95, 1.25, -0.95, -1.25, 2.35, -2.35))
        yy = top - (top - bottom) * rng.uniform(0.25, 0.7)
        rr = 1.02 + rng.uniform(0, 0.02)
        g.box((math.sin(a) * rx * rr, yy, math.cos(a) * rz * rr),
              (rng.uniform(0.05, 0.08), rng.uniform(0.055, 0.09), 0.012),
              patch_bands[i % len(patch_bands)], "Pelvis", rot=(0, a, 0))


def add_charm(g, ob, m, fm):
    t = m.get("Spine_03") or m.get("Spine_02")
    if not t:
        return
    y = (t[0].y + t[1].y) * 0.5
    z = t[1].z + 0.02
    # cord
    g.ribbon([(0, t[1].y - 0.02, z), (-0.012, y + 0.02, z + 0.01),
              (0, y - 0.03, z + 0.015)],
             0.008, 0.006, BAND["leather_dark"], "Spine_03", up=(0, 1, 0))
    # faceted amber shard
    g.box((0, y - 0.055, z + 0.02), (0.032, 0.05, 0.032), BAND["amber"],
          "Spine_03", rot=(0, 0, 0.785), taper=0.2)
    g.box((0, y - 0.055, z + 0.02), (0.02, 0.052, 0.02), BAND["ochre_pale"],
          "Spine_03", rot=(0, 0, 0.785), taper=0.1)


def add_rifle(g, ob, m, fm):
    t = m.get("Spine_02") or m.get("Spine_03")
    if not t:
        return
    cy = (t[0].y + t[1].y) * 0.5
    bz = t[0].z - 0.10
    rot = (0.0, 0.0, math.radians(26))
    g.box((0, cy - 0.02, bz), (0.055, 0.46, 0.055), BAND["leather_dark"],
          "Spine_02", rot=rot)
    g.box((0.10, cy + 0.20, bz), (0.030, 0.30, 0.030), BAND["charcoal"],
          "Spine_02", rot=rot)
    g.tube((0.16, cy + 0.31, bz), (0.23, cy + 0.47, bz), 0.010,
           BAND["scrap_steel"], "Spine_02", segments=5)
    g.box((-0.09, cy - 0.22, bz), (0.045, 0.16, 0.07), BAND["leather_worn"],
          "Spine_02", rot=rot)
    # sling
    g.ribbon([(0.14, cy + 0.26, bz + 0.02), (0.02, t[1].y - 0.04, t[1].z + 0.02),
              (-0.12, cy + 0.05, t[1].z + 0.03)],
             0.03, 0.01, BAND["leather_worn"], "Spine_02", up=(0, 1, 0))


def add_gear(gear, ob, m, fm, cfg):
    cloth = BAND[cfg.get("cloth", "olive_faded")]
    if cfg["hood"]:
        add_hood(gear, ob, m, fm, cloth)
    if cfg["mask"]:
        add_mask(gear, ob, m, fm, cfg["mask"])
    if cfg["goggles"]:
        add_goggles(gear, ob, m, fm, cfg["goggles"])
    if cfg["scarf"]:
        add_scarf(gear, ob, m, fm)
    if cfg["cape"]:
        add_cape(gear, ob, m, fm, cloth)
    if cfg["pauldron"]:
        add_pauldron(gear, ob, m, fm, cfg["pauldron"])
    if cfg["chest"]:
        add_chest_rig(gear, ob, m, fm)
    if cfg["pack"]:
        add_pack(gear, ob, m, fm, cfg["pack"])
    if cfg["belt"]:
        add_belt(gear, ob, m, fm, mask_hang=(cfg["mask"] == "hang"))
    if cfg["wraps"]:
        add_wraps(gear, ob, m, fm)
    if cfg["knee"]:
        add_knee(gear, ob, m, fm, cfg["knee"])
    if cfg["satchel"]:
        add_satchel(gear, ob, m, fm)
    if cfg["toolbelt"]:
        add_toolbelt(gear, ob, m, fm)
    if cfg["ragged"]:
        add_ragged_coat(gear, ob, m, fm, cfg["ragged"], cloth)
    if cfg["charm"]:
        add_charm(gear, ob, m, fm)
    if cfg["rifle"]:
        add_rifle(gear, ob, m, fm)


# per-archetype cloth colour, so the crowd does not read as one uniform
CLOTH = {
    "settler_scout": "olive_faded",
    "settler_herbalist": "rust",
    "settler_scavenger": "beige_faded",
    "settler_farmer": "beige_faded",
    "settler_mechanic": "canvas_dirty",
    "settler_forager": "olive_faded",
    "settler_guard": "charcoal",
    "settler_trader": "rust",
    "settler_quartermaster": "canvas_dirty",
    "settler_cook": "beige_faded",
    "settler_engineer": "olive_faded",
    "settler_marksman": "charcoal",
    "settler_warden": "olive_faded",
    "settler_matriarch": "rust",
}
for _src, _cfg in ROLES.items():
    _cfg["cloth"] = CLOTH[_cfg["name"]]


# ---------------------------------------------------------------- main
def main():
    cp.wipe_scene()
    tex = bpy.data.images.load(cp.write_palette_png(TEX_OUT), check_existing=False)
    tex.name = "T_People_Apocalypse"
    tex.colorspace_settings.name = 'sRGB'

    manifest = []
    variants = {}
    for i, (src, cfg) in enumerate(ROLES.items()):
        path = os.path.join(SRC, src + ".fbx")
        if not os.path.exists(path):
            print("MISSING", path)
            continue
        meshes, arm, new = cp.import_fbx(path)
        ob = meshes[0]
        ob.name = cfg["name"]
        cp.relink_texture(ob, tex)
        m = measure(ob, arm)
        fm = face_metrics(ob, m)

        before_tris = len(ob.data.loop_triangles)
        gear = Gear()
        add_gear(gear, ob, m, fm, cfg)
        gear_obj = gear.build_object(cfg["name"] + "_gear", ob.data.materials[0])
        # gear is authored in armature space; match the mesh's world matrix
        # so the join maps it into the mesh's local space without rotating it
        gear_obj.matrix_world = arm.matrix_world.copy()
        # keep UV layer naming consistent for the join
        if "map1" not in ob.data.uv_layers:
            ob.data.uv_layers[0].name = "map1"
        cp.join_into(ob, gear_obj)

        cp.apply_idle_pose(arm, variant=i,
                           lean=1.0 + (i % 3) * 0.8,
                           arm_drop=66 + (i % 4) * 2.5,
                           head_tilt=2.0 if i % 2 else 4.0)

        exported = cp.export_character([ob, arm], arm, cfg["name"], OUT)
        tris = len(ob.data.loop_triangles)
        manifest.append(dict(source=src, **{k: v for k, v in cfg.items()},
                             tris=tris, gear_tris=tris - before_tris,
                             height=round(ob.dimensions.y, 3),
                             fbx=os.path.basename(exported)))
        print(f"[people] {cfg['name']:24s} tris {before_tris} -> {tris}  "
              f"height {ob.dimensions.y:.2f}m")

    with open(os.path.join(BASE, "people_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print("DONE", len(manifest), "characters")


main()








