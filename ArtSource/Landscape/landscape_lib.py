"""Low-poly landscape kit for Perimeter: rocks, cliffs, mine and cave entrances.

Built on top of ArtSource/Props/polylib.py so every piece shares the 512px
palette atlas, flat shading and the M_POLY_Atlas material.

Authoring conventions (metres, Z-up):
  * rocks / cliffs: origin at the centre of the ground footprint, +Z up.
  * cliffs / portals: the visible face points to -Y (Blender front view).
  * portals: origin at the walkable threshold, ground level.
"""

import math
import random

import bmesh
from mathutils import Vector

from polylib import Kit, TAU

# ---------------------------------------------------------------- noise
def rnd01(*vals):
    """Deterministic 0..1 noise (no Python hash salt)."""
    x = math.sin(vals[0] * 12.9898 + vals[1] * 78.233 + vals[2] * 37.719) * 43758.5453
    return x - math.floor(x)


# ---------------------------------------------------------------- profiles
# (radius, height) pairs, normalised. Last entry with r > 0 gets a flat cap.
BOULDER = [
    (0.0, 0.0), (0.62, 0.04), (0.92, 0.17), (1.0, 0.38),
    (0.93, 0.60), (0.71, 0.80), (0.40, 0.94), (0.0, 1.0),
]
BOULDER_ANGULAR = [
    (0.0, 0.0), (0.70, 0.06), (1.0, 0.28), (0.92, 0.58),
    (0.60, 0.82), (0.0, 1.0),
]
BOULDER_TALL = [
    (0.0, 0.0), (0.70, 0.03), (0.96, 0.14), (1.0, 0.34),
    (0.88, 0.54), (0.96, 0.68), (0.68, 0.84), (0.28, 0.95), (0.0, 1.0),
]
SLAB = [
    (0.0, 0.0), (0.78, 0.03), (0.99, 0.16), (1.0, 0.54),
    (0.96, 0.82), (0.87, 0.96), (0.80, 1.0),
]
MESA = [
    (0.0, 0.0), (0.84, 0.03), (1.0, 0.13), (1.03, 0.36),
    (1.0, 0.62), (0.97, 0.82), (0.90, 0.94), (0.86, 1.0),
]
SPIRE = [
    (0.0, 0.0), (0.78, 0.04), (1.0, 0.15), (0.68, 0.33),
    (0.92, 0.49), (0.55, 0.67), (0.64, 0.81), (0.27, 0.93), (0.0, 1.0),
]
CLIFF = [
    (0.0, 0.0), (0.95, 0.02), (1.02, 0.10), (0.98, 0.28),
    (1.0, 0.46), (0.97, 0.63), (0.90, 0.79), (0.70, 0.92), (0.0, 1.0),
]
CLIFF_FLAT = [
    (0.0, 0.0), (0.95, 0.02), (1.02, 0.10), (0.98, 0.28),
    (1.0, 0.46), (0.97, 0.63), (0.88, 0.80), (0.64, 0.93), (0.52, 1.0),
]
CLIFF_MESA = [
    (0.0, 0.0), (0.95, 0.02), (1.02, 0.09), (0.99, 0.30),
    (1.0, 0.52), (1.0, 0.72), (0.99, 0.88), (0.97, 1.0),
]
COLUMN = [
    (0.0, 0.0), (0.92, 0.03), (1.0, 0.16), (0.88, 0.34),
    (0.94, 0.52), (0.82, 0.70), (0.70, 0.86), (0.42, 0.95), (0.0, 1.0),
]


# ---------------------------------------------------------------- shapes
def ring_stack(k, cx, cy, z0, height, rx, ry, sides, seed, profile,
               radial=0.16, twist=0.16, z_jitter=0.025,
               cap_bottom=True, cap_top=True, yaw=0.0, lean=(0.0, 0.0)):
    """Stack irregular polygon rings into a faceted rock mass."""
    rng = random.Random(seed)
    phase0 = rng.uniform(0.0, TAU)
    rings = []

    for i, (pr, pz) in enumerate(profile):
        z = z0 + pz * height
        ox = lean[0] * pz
        oy = lean[1] * pz
        if pr <= 1e-9:
            rings.append([k.bm.verts.new((cx + ox, cy + oy, z))])
            continue

        phase = phase0 + i * twist
        ring = []
        for j in range(sides):
            a = TAU * j / sides + phase + yaw
            rr = pr * (1.0 + rng.uniform(-1.0, 1.0) * radial)
            zz = z
            if 0 < i < len(profile) - 1:
                zz += rng.uniform(-1.0, 1.0) * z_jitter * height
            ring.append(k.bm.verts.new((
                cx + ox + math.cos(a) * rx * rr,
                cy + oy + math.sin(a) * ry * rr,
                zz,
            )))
        rings.append(ring)

    faces = []
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for j in range(sides):
                faces.append(k.bm.faces.new((a[0], b[j], b[(j + 1) % sides])))
        elif len(b) == 1:
            for j in range(sides):
                faces.append(k.bm.faces.new((a[j], a[(j + 1) % sides], b[0])))
        else:
            for j in range(sides):
                faces.append(k.bm.faces.new((
                    a[j], a[(j + 1) % sides],
                    b[(j + 1) % sides], b[j],
                )))

    if cap_bottom and len(rings[0]) > 1:
        faces.append(k.bm.faces.new(list(reversed(rings[0]))))
    if cap_top and len(rings[-1]) > 1:
        faces.append(k.bm.faces.new(rings[-1]))

    from bmesh.ops import recalc_face_normals
    recalc_face_normals(k.bm, faces=faces)
    return faces


def paint_rock(k, faces, height, z0=0.0, mid="stone_mid", top="stone_light",
               dark="stone_dark", moss=None, snow=None, tint=None,
               tint_chance=0.22, moss_chance=0.35,
               dark_chance=0.10, top_chance=0.08):
    """Vertical strata + occasional moss/snow patches, like the references."""
    for f in faces:
        c = f.calc_center_median()
        n = f.normal
        t = (c.z - z0) / max(height, 1e-6)
        r = rnd01(c.x * 1.31 + z0, c.y * 1.73, c.z * 2.11 + height)

        pal = mid
        if tint is not None and mid == pal and tint_chance > 0 and r > 0.52:
            if r < 0.52 + tint_chance:
                pal = tint
        if dark is not None and (t < 0.16 or n.z < -0.42 or r < dark_chance):
            pal = dark
        elif top is not None and ((t > 0.64 and n.z > 0.40) or r > 1.0 - top_chance):
            pal = top

        if moss is not None and n.z > 0.46 and t > 0.28 and r > moss_chance:
            pal = moss
        if snow is not None and n.z > 0.34 and t > 0.70 and r > 0.62:
            pal = snow
        k._paint([f], pal)


def ico_rock(k, center, size, seed, subdiv=0, jitter=0.18,
             mid="stone_mid", top="stone_light", dark="stone_dark",
             moss=None, snow=None, tint="stone_blue", moss_chance=0.35,
             dark_chance=0.10, top_chance=0.08, tint_chance=0.22,
             sink=0.22, yaw=None):
    """Angular boulder built from a lightly jittered icosahedron.

    Matches the 12-vert / 20-face rocks already used in the game: big flat
    planes, sharp edges, and a bottom sunk into the ground.
    """
    rng = random.Random(seed)
    cx, cy, z0 = center
    rx, ry, h = size
    try:
        res = bmesh.ops.create_icosphere(k.bm, subdivisions=subdiv, radius=1.0)
    except TypeError:
        res = bmesh.ops.create_icosphere(k.bm, subdivisions=subdiv, diameter=2.0)
    verts = res["verts"]
    ang = rng.uniform(0.0, TAU) if yaw is None else yaw
    ca, sa = math.cos(ang), math.sin(ang)
    for v in verts:
        x, y, z = v.co
        j = 1.0 + rng.uniform(-jitter, jitter)
        x = x * rx * j
        y = y * ry * j
        z = z0 + h * (0.5 - sink) + z * h * 0.5 * j
        v.co = (cx + x * ca - y * sa, cy + x * sa + y * ca, z)
    faces = list({f for v in verts for f in v.link_faces})
    bmesh.ops.recalc_face_normals(k.bm, faces=faces)
    paint_rock(k, faces, h, z0 - h * sink, mid=mid, top=top, dark=dark,
               moss=moss, snow=snow, tint=tint, moss_chance=moss_chance,
               dark_chance=dark_chance, top_chance=top_chance,
               tint_chance=tint_chance)
    return faces


def rock(k, center, size, seed, profile=None, sides=None, mid="stone_mid",
         top="stone_light", dark="stone_dark", moss=None, snow=None,
         tint=None, radial=0.20, twist=0.20, z_jitter=0.04, yaw=None,
         lean=(0.0, 0.0), moss_chance=0.35, dark_chance=0.10,
         top_chance=0.08, tint_chance=0.22, subdiv=0, jitter=0.18, sink=0.22):
    """One irregular angular rock mass. size = (radius_x, radius_y, height)."""
    return ico_rock(
        k, center, size, seed, subdiv=subdiv, jitter=jitter,
        mid=mid, top=top, dark=dark, moss=moss, snow=snow,
        tint=tint if tint is not None else "stone_blue",
        moss_chance=moss_chance, dark_chance=dark_chance,
        top_chance=top_chance, tint_chance=tint_chance if tint is not None else 0.0,
        sink=sink, yaw=yaw,
    )


def boulder(k, center, radius, seed, squash=0.78, sides=9, **kw):
    """Convenience wrapper: roughly spherical boulder."""
    return rock(k, center, (radius, radius * squash, radius * 0.92), seed, **kw)


def grass_cap(k, cx, cy, z, radius, sides=7, pal="grass", seed=0):
    """Thin grass/lichen plate for the top of a rock."""
    rng = random.Random(seed)
    ring = []
    for j in range(sides):
        a = TAU * j / sides + rng.uniform(-0.10, 0.10)
        rr = radius * rng.uniform(0.82, 1.05)
        ring.append(k.bm.verts.new(
            (cx + math.cos(a) * rr, cy + math.sin(a) * rr, z + rng.uniform(-0.03, 0.03))
        ))
    inner = k.bm.verts.new((cx, cy, z + 0.04))
    faces = []
    for j in range(sides):
        faces.append(k.bm.faces.new((ring[j], ring[(j + 1) % sides], inner)))
    for f in faces:
        k._paint([f], pal)
    return faces


# ---------------------------------------------------------------- boulders
def big_rock_a(k):
    rock(k, (0.0, 0.0, 0.0), (2.0, 1.55, 2.8), 101, BOULDER_TALL, sides=10,
         moss="pine_dark", moss_chance=0.55)
    rock(k, (1.85, 0.55, 0.0), (1.0, 0.90, 1.15), 102, BOULDER, sides=8,
         mid="stone_dark", top="stone_mid", dark="coal")
    rock(k, (-1.55, -0.85, 0.0), (0.75, 0.62, 0.70), 103, SLAB, sides=7,
         mid="stone_dark", top="stone_mid")


def big_rock_b(k):
    rock(k, (0.0, 0.0, 0.0), (2.7, 1.65, 1.9), 111, SLAB, sides=9,
         mid="stone_mid", top="stone_light", moss="grass", moss_chance=0.58)
    rock(k, (0.4, 0.35, 0.0), (1.55, 1.15, 2.45), 112, BOULDER_TALL, sides=8,
         mid="stone_blue", top="stone_light", dark="stone_dark")
    rock(k, (-2.0, 0.55, 0.0), (0.95, 0.70, 0.85), 113, BOULDER, sides=7,
         mid="stone_dark", top="stone_mid")


def big_rock_c(k):
    rock(k, (0.0, 0.0, 0.0), (1.45, 1.20, 3.7), 121, SPIRE, sides=8,
         mid="stone_blue", top="stone_light", snow="snow")
    rock(k, (1.45, 0.30, 0.0), (1.15, 1.00, 1.55), 122, BOULDER, sides=8,
         mid="stone_dark", top="stone_mid")
    rock(k, (-1.15, -0.55, 0.0), (0.62, 0.55, 0.48), 123, SLAB, sides=7)


def medium_rock_a(k):
    rock(k, (0.0, 0.0, 0.0), (1.15, 0.9, 1.55), 131, BOULDER, sides=9,
         mid="stone_mid", top="stone_light", moss="pine_dark", moss_chance=0.55)
    rock(k, (1.15, 0.35, 0.0), (0.55, 0.45, 0.48), 132, BOULDER, sides=7)


def medium_rock_b(k):
    rock(k, (0.0, 0.0, 0.0), (1.3, 0.85, 0.95), 141, SLAB, sides=8,
         mid="stone_dark", top="stone_mid", moss="grass", moss_chance=0.5)
    rock(k, (-1.05, 0.45, 0.0), (0.68, 0.52, 0.82), 142, SPIRE, sides=7,
         mid="stone_blue", top="stone_light")


def medium_rock_c(k):
    rock(k, (0.0, 0.0, 0.0), (0.85, 0.70, 2.0), 151, SPIRE, sides=8,
         mid="stone_blue", top="stone_light", snow="snow")
    rock(k, (0.9, 0.25, 0.0), (0.65, 0.55, 0.62), 152, BOULDER, sides=7,
         mid="stone_dark", top="stone_mid")


def small_rock_a(k):
    rock(k, (0.0, 0.0, 0.0), (0.52, 0.38, 0.55), 161, BOULDER, sides=8,
         mid="stone_mid", top="stone_light", moss="pine_dark", moss_chance=0.5)
    rock(k, (0.55, 0.18, 0.0), (0.28, 0.24, 0.26), 162, BOULDER, sides=7)


def small_rock_b(k):
    rock(k, (0.0, 0.0, 0.0), (0.72, 0.50, 0.36), 171, SLAB, sides=7,
         mid="stone_dark", top="stone_mid", moss="grass", moss_chance=0.45)
    rock(k, (-0.62, 0.20, 0.0), (0.22, 0.18, 0.19), 172, BOULDER, sides=6)


def small_rock_c(k):
    rock(k, (0.0, 0.0, 0.0), (0.34, 0.28, 0.85), 181, SPIRE, sides=6,
         mid="stone_blue", top="stone_light")
    rock(k, (0.42, 0.0, 0.0), (0.26, 0.22, 0.30), 182, BOULDER, sides=6,
         mid="stone_dark", top="stone_mid")


def rock_cluster_a(k):
    specs = (
        (0.0, 0.0, 0.0, 0.95, 0.80, 1.10, 201, BOULDER),
        (1.00, 0.35, 0.0, 0.62, 0.50, 0.64, 202, BOULDER),
        (-0.90, 0.35, 0.0, 0.55, 0.48, 0.52, 203, SLAB),
        (0.35, -0.85, 0.0, 0.42, 0.35, 0.40, 204, BOULDER),
        (-0.55, -0.62, 0.0, 0.30, 0.26, 0.28, 205, BOULDER),
    )
    for x, y, z, rx, ry, h, s, p in specs:
        rock(k, (x, y, z), (rx, ry, h), s, p, sides=7,
             mid="stone_mid" if s % 2 else "stone_dark",
             top="stone_light", moss="pine_dark" if s % 3 == 0 else None)


def rock_cluster_b(k):
    specs = (
        (0.0, 0.0, 0.0, 1.20, 0.90, 1.35, 211, SLAB),
        (1.30, -0.10, 0.0, 0.72, 0.55, 0.60, 212, BOULDER),
        (-1.15, -0.25, 0.0, 0.80, 0.65, 0.95, 213, SPIRE),
        (0.55, 0.95, 0.0, 0.48, 0.40, 0.42, 214, BOULDER),
        (-0.70, 0.80, 0.0, 0.36, 0.30, 0.34, 215, BOULDER),
    )
    for x, y, z, rx, ry, h, s, p in specs:
        rock(k, (x, y, z), (rx, ry, h), s, p, sides=8,
             mid="stone_blue" if s % 2 else "stone_mid",
             top="stone_light", snow="snow" if s % 2 else None)


def rock_flat_a(k):
    rock(k, (0.0, 0.0, 0.0), (1.05, 0.78, 0.26), 221, SLAB, sides=8,
         mid="stone_mid", top="stone_light", moss="grass", moss_chance=0.45)
    rock(k, (0.9, 0.55, 0.0), (0.45, 0.36, 0.18), 222, SLAB, sides=7)


def rock_flat_b(k):
    rock(k, (0.0, 0.0, 0.0), (1.35, 0.62, 0.22), 231, SLAB, sides=7,
         mid="stone_dark", top="stone_mid", moss="pine_dark", moss_chance=0.5)
    rock(k, (-1.30, -0.10, 0.0), (0.38, 0.32, 0.20), 232, SLAB, sides=6)


def rock_mossy_a(k):
    rock(k, (0.0, 0.0, 0.0), (1.20, 0.95, 1.45), 241, BOULDER, sides=9,
         mid="stone_dark", top="stone_mid", moss="leaf_mid", moss_chance=0.15)
    rock(k, (1.05, -0.45, 0.0), (0.55, 0.45, 0.42), 242, BOULDER, sides=7,
         mid="stone_dark", top="stone_mid", moss="leaf_dark", moss_chance=0.30)


def rock_mossy_b(k):
    rock(k, (0.0, 0.0, 0.0), (1.65, 1.05, 1.10), 251, MESA, sides=9,
         mid="stone_mid", top="stone_light", moss="grass", moss_chance=0.20)
    rock(k, (-1.25, 0.30, 0.0), (0.52, 0.44, 0.62), 252, SPIRE, sides=7,
         mid="stone_dark", top="stone_mid", moss="pine_dark", moss_chance=0.30)


def rock_spire(k):
    rock(k, (0.0, 0.0, 0.0), (0.95, 0.85, 4.4), 261, SPIRE, sides=7,
         mid="stone_blue", top="stone_light", snow="snow", radial=0.13)
    rock(k, (0.95, 0.25, 0.0), (0.62, 0.52, 0.48), 262, BOULDER, sides=7,
         mid="stone_dark", top="stone_mid")
    rock(k, (-0.85, -0.25, 0.0), (0.44, 0.38, 0.34), 263, SLAB, sides=6,
         mid="stone_dark", top="stone_mid")


# ---------------------------------------------------------------- cliffs
def mesa_mass(k, cx, cy, z0, rx, ry, height, sides, seed,
              radial=0.10, top_jitter=0.04, twist=0.04, lean=(0.0, 0.0),
              mid="stone_mid", top="stone_light", dark="stone_dark",
              moss=None, snow=None, moss_chance=0.55, dark_chance=0.14,
              top_chance=0.06, tint=None, tint_chance=0.0):
    """One continuous flat-topped mass with a ridged, faceted summit.

    Unlike ring_stack this keeps a coherent vertical wall (per-vertex radius
    noise is shared between rings) so it reads as a cliff face, not a bundle
    of tubes.
    """
    rng = random.Random(seed)
    phase = rng.uniform(0.0, TAU)
    rad = [1.0 + rng.uniform(-radial, radial) for _ in range(sides)]
    tops = [1.0 + rng.uniform(-top_jitter, top_jitter) for _ in range(sides)]
    levels = ((0.0, 0.90), (0.03, 1.0), (0.10, 1.0), (0.55, 1.0),
              (0.80, 0.99), (0.92, 0.96))

    rings = []
    for li, (tz, pr) in enumerate(levels):
        ring = []
        for j in range(sides):
            a = TAU * j / sides + phase + twist * li
            ring.append(k.bm.verts.new((
                cx + lean[0] * tz + math.cos(a) * rx * pr * rad[j],
                cy + lean[1] * tz + math.sin(a) * ry * pr * rad[j],
                z0 + height * tz,
            )))
        rings.append(ring)

    top_ring = []
    for j in range(sides):
        a = TAU * j / sides + phase + twist * len(levels)
        top_ring.append(k.bm.verts.new((
            cx + lean[0] + math.cos(a) * rx * 0.90 * rad[j],
            cy + lean[1] + math.sin(a) * ry * 0.90 * rad[j],
            z0 + height * tops[j],
        )))
    rings.append(top_ring)

    faces = []
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for j in range(sides):
            faces.append(k.bm.faces.new((
                a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j])))
    faces.append(k.bm.faces.new(list(reversed(rings[0]))))
    center = k.bm.verts.new((cx + lean[0], cy + lean[1],
                             sum(v.co.z for v in top_ring) / sides))
    for j in range(sides):
        faces.append(k.bm.faces.new((top_ring[j], top_ring[(j + 1) % sides], center)))

    from bmesh.ops import recalc_face_normals
    recalc_face_normals(k.bm, faces=faces)
    paint_rock(k, faces, height, z0, mid=mid, top=top, dark=dark, moss=moss,
               snow=snow, tint=tint, moss_chance=moss_chance,
               dark_chance=dark_chance, top_chance=top_chance,
               tint_chance=tint_chance)
    return faces, top_ring, center


def cliff_wall_geom(k, width, height, depth, columns, seed,
                    moss=True, snow=False, flat_top=True, core=True,
                    tint="stone_blue", tint_chance=0.18):
    """Build one broad wall segment in local space, visible face towards -Y."""
    rng = random.Random(seed)
    step = width / columns

    body_h = height * (0.96 if flat_top else 0.84) * rng.uniform(0.98, 1.0)
    mesa_mass(k, 0.0, depth * 0.10, 0.0, width * 0.50, depth * 0.50, body_h,
              rng.choice((10, 11, 12)), seed * 5 + 1,
              radial=0.12, top_jitter=0.055, twist=0.02,
              lean=(0.0, depth * 0.10),
              mid="stone_mid", top="stone_light", dark="stone_dark",
              moss="pine_dark" if moss else None, snow="snow" if snow else None,
              moss_chance=0.66, dark_chance=0.14, top_chance=0.05,
              tint=tint, tint_chance=tint_chance)

    # Broken blocks embedded in the face for relief and ledges.
    for j in range(2 + columns // 3):
        x = rng.uniform(-width * 0.40, width * 0.40)
        z = height * rng.uniform(0.16, 0.56)
        w = step * rng.uniform(0.55, 1.05)
        rh = height * rng.uniform(0.07, 0.15)
        ico_rock(k, (x, -depth * rng.uniform(0.30, 0.40), z),
                 (w, depth * rng.uniform(0.16, 0.26), rh),
                 seed * 41 + j, subdiv=0, jitter=0.22, sink=0.10,
                 mid="stone_dark" if j % 2 else "stone_mid",
                 top="stone_light", dark="stone_dark",
                 moss="pine_dark" if moss else None,
                 snow="snow" if snow else None, moss_chance=0.55,
                 dark_chance=0.16, top_chance=0.05, tint=tint,
                 tint_chance=tint_chance * 0.5)

    # Fallen blocks and scree along the foot.
    for j in range(3 + columns // 2):
        x = rng.uniform(-width * 0.52, width * 0.52)
        y = -depth * rng.uniform(0.30, 0.52)
        r = rng.uniform(0.6, 1.9)
        ico_rock(k, (x, y, 0.0),
                 (r, r * rng.uniform(0.65, 0.95), r * rng.uniform(0.55, 1.0)),
                 seed * 71 + j, subdiv=0, jitter=0.22,
                 mid="stone_dark", top="stone_mid", dark="coal",
                 moss="pine_dark" if moss and j % 3 == 0 else None,
                 moss_chance=0.45)


def cliff_wall_a(k):
    cliff_wall_geom(k, 17.0, 17.0, 9.0, 6, 301, moss=True, snow=False)


def cliff_wall_b(k):
    cliff_wall_geom(k, 22.0, 21.0, 10.0, 7, 311, moss=False, snow=True)


def cliff_corner(k):
    W, H, D = 14.0, 16.0, 9.0
    cliff_wall_geom(k, W, H, D, 5, 321, moss=True, snow=False)
    snap = k.snapshot()
    cliff_wall_geom(k, W, H, D, 5, 322, moss=True, snow=False)
    k.transform_new(snap, translate=(W * 0.5 - D * 0.5, W * 0.5, 0.0),
                    rotate=math.pi * 0.5, axis="Z")


def cliff_tower(k):
    cliff_wall_geom(k, 12.0, 22.0, 9.0, 3, 331, moss=False, snow=True, core=True)
    rock(k, (0.0, 0.8, 0.0), (4.6, 3.6, 2.2), 332, MESA, sides=9,
         mid="stone_dark", top="stone_mid", moss="pine_dark", moss_chance=0.55)
    rock(k, (3.6, -1.8, 0.0), (1.2, 1.0, 1.6), 333, BOULDER_ANGULAR, sides=7,
         mid="stone_dark", top="stone_mid")
    rock(k, (-3.4, -1.4, 0.0), (0.9, 0.8, 0.9), 334, SLAB, sides=7,
         mid="stone_dark", top="stone_mid")


def cliff_ledge(k):
    # Broad outcrop with a walkable terrace and a low front lip.
    cliff_wall_geom(k, 15.0, 13.0, 9.0, 4, 341, moss=True, snow=False)
    rock(k, (0.0, -5.2, 2.6), (6.6, 3.2, 1.0), 343, SLAB, sides=9,
         mid="stone_mid", top="stone_light", dark="stone_dark",
         moss="grass", moss_chance=0.45)
    rock(k, (0.0, -7.6, 0.0), (4.4, 1.3, 1.3), 344, SLAB, sides=8,
         mid="stone_dark", top="stone_mid", moss="grass_dry", moss_chance=0.52)
    rock(k, (-6.8, 0.5, 0.0), (1.8, 1.5, 2.4), 345, BOULDER_TALL, sides=8,
         mid="stone_dark", top="stone_mid", moss="pine_dark")
    rock(k, (6.4, -1.0, 0.0), (1.4, 1.2, 1.5), 346, BOULDER_ANGULAR, sides=7,
         mid="stone_dark", top="stone_mid")


def cliff_slope(k):
    # Stepped scree ramp rising towards +Y (climbable in a game level).
    steps = 5
    W, D, H = 16.0, 19.0, 10.0
    for i in range(steps):
        y = -D * 0.5 + (i + 0.5) * (D / steps)
        z = i * 1.55
        w = W * (0.34 + 0.05 * math.sin(i * 1.3))
        rock(k, (0.0, y, z), (w, D / steps * 0.80, 1.75),
             351 + i, SLAB, sides=9,
             mid="stone_mid" if i % 2 else "stone_dark",
             top="stone_light", moss="grass" if i % 2 else "grass_dry",
             moss_chance=0.45, radial=0.10)
        # loose blocks on the terrace edges
        for j in range(2):
            x = (-1 if j else 1) * (W * 0.30 + rnd01(360 + i, j, 2) * 1.6)
            r = 0.55 + rnd01(361 + i, j, 3) * 0.8
            rock(k, (x, y + rnd01(362 + i, j, 4) * 2.0 - 1.0, z + 1.2),
                 (r, r * 0.8, r * 0.65), 370 + i * 3 + j, BOULDER_ANGULAR, sides=7,
                 mid="stone_dark", top="stone_mid", moss="pine_dark" if j else None)

    # Top platform connecting the ramp to a cliff.
    rock(k, (0.0, D * 0.45, H * 0.78), (W * 0.46, D * 0.22, 1.4), 381, MESA,
         sides=10, mid="stone_mid", top="stone_light", moss="grass",
         moss_chance=0.40)
    rock(k, (0.0, D * 0.62, H * 0.35), (W * 0.46, D * 0.30, H * 0.80), 382,
         CLIFF_MESA, sides=9, mid="stone_dark", top="stone_mid",
         moss="pine_dark", moss_chance=0.55)


# ---------------------------------------------------------------- portal helpers
def dark_recess(k, half_w, height, depth, back_y=5.0, pal="black"):
    """A recessed dark interior: side walls, floor, ceiling and back plane."""
    x = half_w
    y0 = 0.35
    y1 = back_y
    z0 = 0.02
    z1 = height
    verts = {
        "lf": k.bm.verts.new((-x, y0, z0)), "lb": k.bm.verts.new((-x, y1, z0)),
        "rf": k.bm.verts.new((x, y0, z0)), "rb": k.bm.verts.new((x, y1, z0)),
        "lf_t": k.bm.verts.new((-x, y0, z1)), "lb_t": k.bm.verts.new((-x, y1, z1)),
        "rf_t": k.bm.verts.new((x, y0, z1)), "rb_t": k.bm.verts.new((x, y1, z1)),
    }
    faces = [
        # floor, facing up
        k.bm.faces.new((verts["lf"], verts["rf"], verts["rb"], verts["lb"])),
        # ceiling, facing down
        k.bm.faces.new((verts["lf_t"], verts["lb_t"], verts["rb_t"], verts["rf_t"])),
        # left wall, facing +X
        k.bm.faces.new((verts["lf"], verts["lb"], verts["lb_t"], verts["lf_t"])),
        # right wall, facing -X
        k.bm.faces.new((verts["rf"], verts["rf_t"], verts["rb_t"], verts["rb"])),
        # back, facing -Y
        k.bm.faces.new((verts["lb"], verts["rb"], verts["rb_t"], verts["lb_t"])),
    ]
    # Winding is authored to face into the tunnel; do not recalc an open shell.
    for f in faces:
        k._paint([f], pal)
    return faces


def timber_frame(k, half_w, height, y=0.0, thickness=0.34, pal="wood_dark",
                 header=True, braces=True):
    for sx in (-1, 1):
        k.box((sx * (half_w + thickness * 0.5), y, height * 0.5),
              (thickness, thickness * 1.08, height), pal)
    if header:
        k.box((0.0, y, height - thickness * 0.55),
              (half_w * 2 + thickness * 2.2, thickness * 1.1, thickness * 1.15), pal)
    if braces:
        for sx in (-1, 1):
            k.beam(
                (sx * (half_w - 0.15), y, height * 0.62),
                (sx * (half_w + thickness * 0.4), y, height - thickness * 0.75),
                0.17, 0.17, "wood_mid",
            )
    return


def rails(k, half_w=0.45, y_start=-2.8, y_end=5.0, gauge_pal="iron"):
    for sx in (-half_w, half_w):
        k.beam((sx, y_start, 0.11), (sx, y_end, 0.11), 0.11, 0.10, gauge_pal)
    rng = random.Random(int(y_end * 100 + half_w * 10))
    y = y_start + 0.15
    while y < y_end:
        k.box((0.0, y, 0.045), (half_w * 2.3, 0.20, 0.10), "wood_deep")
        y += 0.62


def lantern(k, x, y, z, size=1.0):
    k.beam((x, y, z + 0.42 * size), (x, y, z + 0.20 * size), 0.035, 0.035, "iron")
    k.box((x, y, z + 0.10 * size), (0.13 * size, 0.13 * size, 0.20 * size), "iron")
    k.box((x, y, z + 0.18 * size), (0.16 * size, 0.16 * size, 0.035 * size), "metal_dark")
    k.slot = 1
    k.box((x, y, z + 0.10 * size), (0.085 * size, 0.085 * size, 0.13 * size), "ember_hot")
    k.slot = 0
    k.box((x, y, z + 0.21 * size), (0.15 * size, 0.15 * size, 0.03 * size), "brass_dark")


def rubble(k, specs):
    for i, (x, y, z, r, pal, top) in enumerate(specs):
        rock(k, (x, y, z), (r, r * 0.82, r * 0.68), 900 + i, BOULDER,
             sides=7, mid=pal, top=top, dark="stone_dark")


def amber_glints(k, specs):
    k.slot = 1
    for i, (x, y, z, s, tilt) in enumerate(specs):
        snap = k.snapshot()
        k.lathe([(0.0, 0.0), (0.16 * s, 0.06), (0.12 * s, 0.42 * s),
                 (0.05 * s, 0.62 * s), (0.0, 0.72 * s)], 5, "amber")
        k.transform_new(snap, translate=(x, y, z), rotate=tilt, axis="X")
    k.slot = 0


# ---------------------------------------------------------------- mine entrances
def mine_entrance_a(k):
    W, H = 4.7, 4.0
    dark_recess(k, W * 0.56, H + 0.45, 5.0, back_y=5.4, pal="coal")

    # Rock masses framing the portal.
    rock(k, (-(W * 0.5 + 2.1), 1.9, 0.0), (2.8, 3.2, 7.0), 401, MESA,
         sides=8, mid="stone_mid", top="stone_light", dark="stone_dark",
         moss="pine_dark", moss_chance=0.62)
    rock(k, (W * 0.5 + 2.1, 1.9, 0.0), (2.8, 3.2, 6.6), 402, MESA,
         sides=9, mid="stone_mid", top="stone_light", dark="stone_dark",
         moss="pine_dark", moss_chance=0.62)
    rock(k, (0.0, 2.6, 4.15), (4.1, 3.5, 3.8), 403, MESA,
         sides=9, mid="stone_dark", top="stone_mid", moss="pine_dark",
         moss_chance=0.55)
    rock(k, (0.0, 4.6, 6.4), (5.1, 3.6, 3.4), 404, MESA,
         sides=9, mid="stone_mid", top="stone_light", moss="pine_dark",
         moss_chance=0.55)

    # Timber portal.
    timber_frame(k, W * 0.5, 3.75, y=-0.10, thickness=0.36)
    # Plank lintel / weather boards above the header.
    for i in range(7):
        x = -1.65 + i * 0.55
        k.box((x, -0.14, 4.02), (0.48, 0.16, 0.48), "wood_mid" if i % 2 else "wood_light",
              rot=(0.0, 0.0, 0.0))
    # Diagonal props.
    for sx in (-1, 1):
        k.beam((sx * 2.1, -0.20, 1.15), (sx * 3.05, -0.20, 3.3),
               0.22, 0.22, "wood_mid")
    # Side walls inside the tunnel (timber sets receding).
    for step, yy in enumerate((1.5, 3.0)):
        s = 1.0 - step * 0.10
        for sx in (-1, 1):
            k.box((sx * W * 0.5 * s, yy, H * 0.5 * s), (0.26, 0.28, H * s), "wood_deep")
        k.box((0.0, yy, H * s - 0.16), (W * s + 0.55, 0.28, 0.26), "wood_deep")

    rails(k, half_w=0.46, y_start=-3.1, y_end=5.0)
    lantern(k, 0.0, -0.32, 3.30, size=1.05)

    rubble(k, (
        (-3.9, -1.8, 0.0, 0.75, "stone_dark", "stone_mid"),
        (3.7, -2.0, 0.0, 0.65, "stone_dark", "stone_mid"),
        (-2.9, -2.7, 0.0, 0.42, "stone_mid", "stone_light"),
        (2.9, -2.8, 0.0, 0.38, "stone_mid", "stone_light"),
        (4.4, 0.6, 0.0, 0.95, "stone_dark", "stone_mid"),
        (-4.5, 0.4, 0.0, 0.85, "stone_dark", "stone_mid"),
    ))
    return


def mine_entrance_b(k):
    W, H = 5.6, 4.6
    dark_recess(k, W * 0.56, H + 0.4, 5.0, back_y=6.4, pal="coal")

    # A more terraced quarry-style rock face.
    rock(k, (-(W * 0.5 + 2.5), 2.0, 0.0), (3.1, 3.6, 8.4), 411, MESA,
         sides=9, mid="stone_dark", top="stone_mid", moss="pine_dark",
         moss_chance=0.5)
    rock(k, (W * 0.5 + 2.5, 2.0, 0.0), (3.1, 3.6, 7.6), 412, CLIFF_MESA,
         sides=8, mid="stone_mid", top="stone_light", moss="pine_dark",
         moss_chance=0.55)
    rock(k, (0.0, 2.8, 4.9), (5.0, 3.8, 4.5), 413, MESA,
         sides=10, mid="stone_mid", top="stone_light", dark="stone_dark",
         moss="grass_dry", moss_chance=0.66)
    rock(k, (-3.8, 6.8, 9.0), (5.2, 4.0, 4.2), 414, CLIFF_MESA,
         sides=9, mid="stone_dark", top="stone_mid", snow="snow")
    rock(k, (3.8, 7.0, 8.4), (4.6, 3.8, 3.8), 415, MESA,
         sides=8, mid="stone_mid", top="stone_light", moss="pine_dark",
         moss_chance=0.5)

    # Stone lintel blocks.
    for i in range(4):
        x = -1.95 + i * 1.30
        k.box((x, -0.30, 4.92), (1.22, 0.55, 0.62), "stone_dark",
              rot=(0.0, 0.0, 0.03 * (i - 1.5)))
    # Two timber sets inside.
    timber_frame(k, W * 0.5 - 0.30, H - 0.25, y=0.0, thickness=0.30,
                 pal="wood_deep", braces=True)
    for step, yy in enumerate((1.8, 3.4, 4.9)):
        s = 1.0 - step * 0.07
        for sx in (-1, 1):
            k.box((sx * (W * 0.5 - 0.35) * s, yy, H * 0.5 * s),
                  (0.24, 0.26, H * s), "wood_mid" if step % 2 else "wood_deep")
        k.box((0.0, yy, H * s - 0.15), (W * s, 0.26, 0.24), "wood_deep")

    rails(k, half_w=0.52, y_start=-6.0, y_end=6.0)
    # Broken support lying across the track.
    k.beam((-1.5, -1.4, 0.10), (1.4, -2.3, 0.22), 0.26, 0.26, "wood_deep")
    rubble(k, (
        (-4.6, -2.0, 0.0, 1.15, "stone_dark", "stone_mid"),
        (4.4, -2.2, 0.0, 0.95, "stone_dark", "stone_mid"),
        (-3.2, -3.1, 0.0, 0.55, "stone_mid", "stone_light"),
        (3.2, -3.2, 0.0, 0.48, "stone_mid", "stone_light"),
        (5.2, 0.4, 0.0, 1.20, "stone_dark", "stone_mid"),
        (-5.3, 0.6, 0.0, 1.05, "stone_dark", "stone_mid"),
        (2.0, 1.4, 0.0, 0.40, "stone_dark", "stone_mid"),
    ))
    return


# ---------------------------------------------------------------- cave
def cave_entrance(k):
    W, H = 5.4, 4.8
    dark_recess(k, W * 0.58, H + 0.5, 5.0, back_y=6.6, pal="black")

    # Heavy natural arch, no timber.
    rock(k, (-(W * 0.5 + 2.2), 1.8, 0.0), (3.0, 3.3, 7.4), 501, MESA,
         sides=9, mid="stone_mid", top="stone_light", dark="stone_dark",
         moss="pine_dark", moss_chance=0.55)
    rock(k, (W * 0.5 + 2.2, 1.8, 0.0), (2.9, 3.3, 7.8), 502, CLIFF_MESA,
         sides=8, mid="stone_blue", top="stone_light", dark="stone_dark",
         moss="pine_dark", moss_chance=0.55)
    rock(k, (0.0, 2.6, 5.05), (4.7, 3.9, 4.4), 503, MESA,
         sides=10, mid="stone_mid", top="stone_light", moss="leaf_mid",
         moss_chance=0.60)
    rock(k, (-3.2, 5.5, 8.6), (4.0, 3.4, 4.0), 504, CLIFF_MESA,
         sides=8, mid="stone_dark", top="stone_mid", moss="pine_dark",
         moss_chance=0.60)
    rock(k, (3.6, 5.2, 8.0), (3.4, 3.0, 3.6), 505, MESA,
         sides=8, mid="stone_mid", top="stone_light", moss="pine_dark",
         moss_chance=0.60)

    # Overhanging lip + stalactites.
    rock(k, (0.0, 0.2, 5.3), (3.6, 2.2, 1.7), 506, SLAB,
         sides=9, mid="stone_dark", top="stone_mid", moss="pine_dark",
         moss_chance=0.55)
    stal = ((-2.2, 0.5, 4.9, 0.55), (-1.1, 0.1, 4.7, 0.75),
            (0.1, 0.3, 4.8, 0.95), (1.25, 0.1, 4.7, 0.70),
            (2.3, 0.5, 4.9, 0.50))
    for i, (x, y, zt, r) in enumerate(stal):
        h = 0.8 + (i % 3) * 0.35
        k.lathe([(r, zt), (r * 0.55, zt - h * 0.55), (r * 0.18, zt - h * 0.88),
                 (0.0, zt - h)], 6, "stone_dark", xy=(x, y))

    # Mossy boulders at the mouth.
    rubble(k, (
        (-3.7, -2.0, 0.0, 0.95, "stone_dark", "stone_mid"),
        (3.6, -2.2, 0.0, 1.05, "stone_dark", "stone_mid"),
        (-2.6, -3.0, 0.0, 0.50, "stone_mid", "stone_light"),
        (2.8, -3.1, 0.0, 0.45, "stone_mid", "stone_light"),
        (5.6, -0.4, 0.0, 1.25, "stone_dark", "stone_mid"),
        (-5.4, -0.2, 0.0, 1.15, "stone_dark", "stone_mid"),
        (0.4, -3.9, 0.0, 0.42, "stone_mid", "stone_light"),
    ))

    # Flat stepping stones leading out of the mouth.
    for i in range(5):
        x = math.sin(i * 1.7) * 0.9
        y = -1.4 - i * 1.25
        rock(k, (x, y, 0.0), (0.72, 0.55, 0.18), 520 + i, SLAB,
             sides=7, mid="stone_mid", top="stone_light", moss="grass",
             moss_chance=0.38)

    amber_glints(k, (
        (-1.8, 2.2, 0.10, 0.8, -0.18),
        (1.9, 3.0, 0.12, 0.7, 0.22),
        (0.4, 4.6, 0.10, 0.55, 0.05),
    ))
    return


# ---------------------------------------------------------------- extra mine props
def mine_cart(k):
    # Body: open steel box, roughly 1.7m long.
    L, Wd, H = 1.65, 0.92, 0.72
    k.box((0.0, 0.0, 0.62), (Wd, L, 0.10), "iron")                    # floor
    for sx in (-1, 1):                                               # sides
        k.box((sx * Wd * 0.5, 0.0, 0.62 + H * 0.5), (0.08, L, H), "iron")
    for sy in (-1, 1):                                               # ends
        k.box((0.0, sy * L * 0.5, 0.62 + H * 0.5), (Wd, 0.08, H), "iron")
    for sx in (-1, 1):                                               # rim
        k.box((sx * Wd * 0.5, 0.0, 0.62 + H + 0.03), (0.12, L, 0.08), "metal_dark")
    for sy in (-1, 1):
        k.box((0.0, sy * L * 0.5, 0.62 + H + 0.03), (Wd, 0.12, 0.08), "metal_dark")
    # Wheels + axles.
    for sy in (-1, 1):
        k.beam((-Wd * 0.62, sy * L * 0.28, 0.40), (Wd * 0.62, sy * L * 0.28, 0.40),
               0.09, 0.09, "iron")
        for sx in (-1, 1):
            snap = k.snapshot()
            k.lathe([(0.0, -0.06), (0.25, -0.06), (0.27, 0.0), (0.25, 0.06),
                     (0.0, 0.06)], 10, "metal_dark",
                    rot=(0.0, math.pi * 0.5, 0.0))
            k.transform_new(snap, translate=(sx * Wd * 0.62, sy * L * 0.28, 0.40))
            snap = k.snapshot()
            k.lathe([(0.0, 0.25), (0.11, 0.25), (0.11, 0.30), (0.0, 0.30)], 8,
                    "rust", rot=(0.0, math.pi * 0.5, 0.0))
            k.transform_new(snap, translate=(sx * Wd * 0.62, sy * L * 0.28, 0.40))
    # Ore load.
    for i in range(9):
        x = (rnd01(601, i, 1) - 0.5) * Wd * 0.72
        y = (rnd01(602, i, 2) - 0.5) * L * 0.72
        z = 0.70 + rnd01(603, i, 3) * 0.28
        r = 0.10 + rnd01(604, i, 4) * 0.12
        rock(k, (x, y, z), (r, r, r), 610 + i, BOULDER, sides=5,
             mid="coal", top="stone_dark", dark="black")
    # A few amber chunks in the load.
    k.slot = 1
    for i, (x, y) in enumerate(((-0.2, 0.24), (0.18, -0.30), (0.05, 0.05))):
        k.lathe([(0.0, 0.74), (0.09, 0.80), (0.06, 0.98), (0.0, 1.10)], 5,
                "amber", xy=(x, y))
    k.slot = 0
    return


def mine_rails(k):
    rails(k, half_w=0.52, y_start=-2.0, y_end=2.0)
    return


# ---------------------------------------------------------------- builders table
BUILDERS = [
    # rocks
    ("SM_Rock_Big_A", big_rock_a),
    ("SM_Rock_Big_B", big_rock_b),
    ("SM_Rock_Big_C", big_rock_c),
    ("SM_Rock_Medium_A", medium_rock_a),
    ("SM_Rock_Medium_B", medium_rock_b),
    ("SM_Rock_Medium_C", medium_rock_c),
    ("SM_Rock_Small_A", small_rock_a),
    ("SM_Rock_Small_B", small_rock_b),
    ("SM_Rock_Small_C", small_rock_c),
    ("SM_Rock_Cluster_A", rock_cluster_a),
    ("SM_Rock_Cluster_B", rock_cluster_b),
    ("SM_Rock_Flat_A", rock_flat_a),
    ("SM_Rock_Flat_B", rock_flat_b),
    ("SM_Rock_Mossy_A", rock_mossy_a),
    ("SM_Rock_Mossy_B", rock_mossy_b),
    ("SM_Rock_Spire", rock_spire),
    # cliffs / ledges
    ("SM_Cliff_Wall_A", cliff_wall_a),
    ("SM_Cliff_Wall_B", cliff_wall_b),
    ("SM_Cliff_Corner", cliff_corner),
    ("SM_Cliff_Tower", cliff_tower),
    ("SM_Cliff_Ledge", cliff_ledge),
    ("SM_Cliff_Slope", cliff_slope),
    # landmarks
    ("SM_MineEntrance_A", mine_entrance_a),
    ("SM_MineEntrance_B", mine_entrance_b),
    ("SM_CaveEntrance", cave_entrance),
    # mine props
    ("SM_MineCart", mine_cart),
    ("SM_MineRails", mine_rails),
]
