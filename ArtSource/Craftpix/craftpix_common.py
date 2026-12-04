"""Shared toolkit for the Perimeter Craftpix restyle pipeline.

The Craftpix packs are palette-textured low-poly models: every face samples a
flat colour band from a 64x64 strip.  That makes them a perfect fit for
Perimeter's flat-shaded look - we only have to replace the palette and bolt on
some scavenged gear.

Conventions
-----------
* Characters are authored by Craftpix in Y-up, facing +Z (mesh local space).
  All helpers here work in that space so geometry can be joined into the
  imported mesh without extra transforms.
* Band ids are the original top-to-bottom palette rows (0..13).  UVs are
  remapped to the matching row of the new 256x256 palette, so the models keep
  their original colour semantics (skin stays skin, trim stays trim).
"""

import math
import os
import random
import struct
import zlib

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

TAU = math.tau

# ---------------------------------------------------------------- palette
# Original Craftpix bands, top-to-bottom.  Kept verbatim so the new palette
# lines up with the UVs baked into the models.
BAND_ROWS = [
    (0, 6), (7, 10), (11, 14), (15, 18), (19, 22), (23, 27), (28, 31),
    (32, 35), (36, 39), (40, 43), (44, 48), (49, 53), (54, 57), (58, 63),
]

# Post-apocalyptic palette, band 0..13.  Weathered canvas, oiled leather,
# scrap steel, rust and tectonic amber.  Skin is kept warm so faces still read.
PALETTE = [
    ("charcoal",       "262522"),  # 0  black cloth / deep shadow
    ("canvas_dirty",   "A89C84"),  # 1  bleached, filthy linen
    ("skin",           "D0A47C"),  # 2  weathered skin
    ("skin_pale",      "D9B892"),  # 3  weathered skin, lighter
    ("hair_grey",      "5A4B3E"),  # 4  grey-brown hair / old leather
    ("beige_faded",    "A28D6B"),  # 5  faded hemp cloth
    ("blue_faded",     "56605B"),  # 6  washed-out canvas, cold grey-green
    ("olive_faded",    "4B5541"),  # 7  military olive, sun-bleached
    ("rust",           "7C3C2C"),  # 8  rusted red cloth and oxide
    ("ochre_pale",     "B4A279"),  # 9  sun-faded ochre canvas
    ("scrap_steel",    "3F4549"),  # 10 hammered scrap plate
    ("leather_worn",   "8B7352"),  # 11 worn tan leather
    ("amber",          "A37B3E"),  # 12 tectonic amber / tarnished brass
    ("leather_dark",   "40352A"),  # 13 oiled dark leather
]
BAND = {name: i for i, (name, _) in enumerate(PALETTE)}

ATLAS_PX = 256
ATLAS_SCALE = ATLAS_PX // 64  # 4


def _hex_rgb(h):
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def band_v(band):
    """Vertical UV coordinate at the middle of a palette band."""
    r0, r1 = BAND_ROWS[band]
    return 1.0 - (((r0 + r1 + 1) * 0.5) / 64.0)


def _srgb_grain(base, rng):
    """A little pigment noise so flat palette bands read as worn cloth."""
    out = []
    for c in base:
        n = (rng.random() - 0.5) * 0.10
        out.append(max(0, min(255, int(round(c * (1.0 + n))))))
    return out


def write_palette_png(path):
    """Write the 256x256 post-apoc humans palette."""
    return write_strip_palette(path, BAND_ROWS, [c for _, c in PALETTE],
                               seed=20261116)


def write_strip_palette(path, band_rows, colors, seed=1):
    """Write a 256x256 palette strip matching an original 64px band layout.

    ``band_rows`` is a list of (first_row, last_row) in top-down image space;
    ``colors`` holds one '#RRGGBB' string per band, in the same order.
    """
    rng = random.Random(seed)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    rows = []
    streak = [1.0 + (rng.random() - 0.5) * 0.05 for _ in range(ATLAS_PX)]
    for y in range(ATLAS_PX):  # bottom-up
        top_row = 63 - (y // ATLAS_SCALE)
        band = next(i for i, (a, b) in enumerate(band_rows) if a <= top_row <= b)
        base = _hex_rgb(colors[band])
        row = bytearray([0])
        for x in range(ATLAS_PX):
            amount = 0.35 if band in (10, 12) else 1.0
            r, g, b = _srgb_grain(base, rng)
            f = 1.0 + ((streak[x] - 1.0) * amount)
            if rng.random() < 0.012:
                f *= 0.90
            row += bytes((max(0, min(255, int(r * f))),
                          max(0, min(255, int(g * f))),
                          max(0, min(255, int(b * f)))))
        rows.append(bytes(row))

    raw = b"".join(rows)

    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data +
                struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

    png = (b"\x89PNG\r\n\x1a\n" +
           chunk(b"IHDR", struct.pack(">IIBBBBB", ATLAS_PX, ATLAS_PX, 8, 2, 0, 0, 0)) +
           chunk(b"IDAT", zlib.compress(raw, 9)) +
           chunk(b"IEND", b""))
    with open(path, "wb") as f:
        f.write(png)
    return path


# ---------------------------------------------------------------- scene utils
def wipe_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for blocks in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials,
                   bpy.data.images, bpy.data.actions):
        for block in list(blocks):
            if block.users == 0:
                blocks.remove(block)


def relink_texture(mesh_obj, image):
    for mat in mesh_obj.data.materials:
        if not mat or not mat.node_tree:
            continue
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE':
                node.image = image


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    arm = next((o for o in new if o.type == 'ARMATURE'), None)
    return meshes, arm, new


# ---------------------------------------------------------------- rig queries
def group_bbox(ob, gname, thresh=0.5):
    vg = ob.vertex_groups.get(gname)
    if vg is None:
        return None
    idx = vg.index
    pts = []
    for v in ob.data.vertices:
        for g in v.groups:
            if g.group == idx and g.weight >= thresh:
                pts.append(v.co)
                break
    if not pts:
        return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def group_points(ob, gname, thresh=0.5):
    vg = ob.vertex_groups.get(gname)
    if vg is None:
        return []
    idx = vg.index
    return [v.co.copy() for v in ob.data.vertices
            if any(g.group == idx and g.weight >= thresh for g in v.groups)]


def bone_seg(arm, name):
    b = arm.data.bones.get(name)
    if b is None:
        return None
    return b.head_local.copy(), b.tail_local.copy()


def dominant_groups(ob):
    """Map vertex index -> strongest vertex group name."""
    names = {g.index: g.name for g in ob.vertex_groups}
    out = {}
    for v in ob.data.vertices:
        if not v.groups:
            continue
        g = max(v.groups, key=lambda x: x.weight)
        out[v.index] = names.get(g.group)
    return out


def front_z(ob, bone_bbox, band=None):
    """Frontmost Z of a body region, optionally restricted to a band of verts."""
    mn, mx = bone_bbox
    h = max(1e-5, mx.y - mn.y)
    pts = []
    for v in ob.data.vertices:
        if mn.y + h * 0.2 <= v.co.y <= mn.y + h * 0.75 and abs(v.co.x) <= (mx.x - mn.x) * 0.5 + 1e-4:
            pts.append(v.co.z)
    if not pts:
        return mx.z
    pts.sort()
    # robust: ignore stray hat brim verts far in front
    return pts[int(len(pts) * 0.8)] if len(pts) > 4 else max(pts)


# ---------------------------------------------------------------- geometry kit
class Gear:
    """Accumulates low-poly gear and remembers which bone each piece follows."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.uvs = []
        self.bones = []

    # -- low level -------------------------------------------------------
    def _emit(self, coords, faces, band, bone, u0=0.15, u1=0.35):
        base = len(self.verts)
        self.verts.extend([Vector(c) for c in coords])
        self.bones.extend([bone] * len(coords))
        v = band_v(band)
        for f in faces:
            n = len(f)
            self.faces.append([base + i for i in f])
            self.uvs.append([(u0 + (u1 - u0) * ((k + 0.5) / n), v) for k in range(n)])

    # -- primitives ------------------------------------------------------
    def box(self, center, size, band, bone, rot=None, taper=1.0, shear=(0, 0)):
        cx, cy, cz = center
        sx, sy, sz = (s * 0.5 for s in size)
        coords = []
        for iy in (-1, 1):
            t = 1.0 if iy < 0 else taper
            for ix, iz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                coords.append((ix * sx * t + shear[0] * iy,
                               iy * sy,
                               iz * sz * t + shear[1] * iy))
        m = Matrix.Translation((cx, cy, cz))
        if rot is not None:
            m = m @ Euler(rot, 'XYZ').to_matrix().to_4x4()
        coords = [m @ Vector(c) for c in coords]
        faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2),
                 (2, 6, 7, 3), (3, 7, 4, 0)]
        self._emit(coords, faces, band, bone)

    def plate(self, center, size, band, bone, rot=None, tilt=0.5):
        """Flattened wedge that reads as a hammered armour plate."""
        cx, cy, cz = center
        sx, sy, sz = (s * 0.5 for s in size)
        coords = [
            (-sx, -sy, -sz), (sx, -sy, -sz), (sx * 0.85, -sy, sz), (-sx * 0.85, -sy, sz),
            (-sx * tilt, sy, -sz * 0.6), (sx * tilt, sy, -sz * 0.6),
            (sx * tilt * 0.8, sy, sz * 0.8), (-sx * tilt * 0.8, sy, sz * 0.8),
        ]
        m = Matrix.Translation((cx, cy, cz))
        if rot is not None:
            m = m @ Euler(rot, 'XYZ').to_matrix().to_4x4()
        coords = [m @ Vector(c) for c in coords]
        faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2),
                 (2, 6, 7, 3), (3, 7, 4, 0)]
        self._emit(coords, faces, band, bone)

    def cyl(self, center, radius, height, band, bone, segments=8, axis='Z',
            taper=1.0, rot=None):
        cx, cy, cz = center
        half = height * 0.5
        coords = []
        for iy in (-1, 1):
            r = radius * (1.0 if iy < 0 else taper)
            for i in range(segments):
                a = TAU * i / segments
                x, y, z = math.cos(a) * r, iy * half, math.sin(a) * r
                if axis == 'X':
                    x, y, z = y, x, z
                elif axis == 'Y':
                    x, y, z = x, z, y
                coords.append((cx + x, cy + y, cz + z))
        faces = []
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((i, j, segments + j, segments + i))
        faces.append(tuple(range(segments - 1, -1, -1)))
        faces.append(tuple(range(segments, segments * 2)))
        m = Matrix.Translation((0, 0, 0))
        if rot is not None:
            m = Matrix.Translation((cx, cy, cz)) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Translation((-cx, -cy, -cz))
            coords = [m @ Vector(c) for c in coords]
        self._emit(coords, faces, band, bone)

    def tube(self, p0, p1, radius, band, bone, segments=6, taper=1.0):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        length = d.length
        if length < 1e-5:
            return
        d.normalize()
        up = Vector((0, 1, 0)) if abs(d.y) < 0.95 else Vector((1, 0, 0))
        u = d.cross(up).normalized()
        v = d.cross(u).normalized()
        coords = []
        for iy, r in ((0, radius), (1, radius * taper)):
            c = p0 + d * (length * iy)
            for i in range(segments):
                a = TAU * i / segments
                coords.append(c + u * (math.cos(a) * r) + v * (math.sin(a) * r))
        faces = []
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((i, j, segments + j, segments + i))
        faces.append(tuple(range(segments - 1, -1, -1)))
        faces.append(tuple(range(segments, segments * 2)))
        self._emit(coords, faces, band, bone)

    def ribbon(self, points, width, thickness, band, bone, up=(0, 0, 1)):
        """Chain of thin boxes following a path, for straps and slings."""
        up = Vector(up)
        for a, b in zip(points, points[1:]):
            a, b = Vector(a), Vector(b)
            d = b - a
            if d.length < 1e-5:
                continue
            d.normalize()
            side = d.cross(up)
            if side.length < 1e-4:
                side = d.cross(Vector((1, 0, 0)))
            side.normalize()
            n = side.cross(d).normalized()
            w = width * 0.5
            t = thickness * 0.5
            quad = [a - side * w - n * t, a + side * w - n * t,
                    b + side * w - n * t, b - side * w - n * t]
            quad2 = [a - side * w + n * t, a + side * w + n * t,
                     b + side * w + n * t, b - side * w + n * t]
            coords = quad + quad2
            faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1),
                     (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
            self._emit(coords, faces, band, bone)

    def ring(self, center, rx, rz, height, band, bone, segments=12, thickness=0.02):
        cx, cy, cz = center
        coords = []
        for iy in (-1, 1):
            for i in range(segments):
                a = TAU * i / segments
                coords.append((cx + math.cos(a) * rx, cy + iy * height * 0.5,
                               cz + math.sin(a) * rz))
        faces = []
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((i, j, segments + j, segments + i))
        # inner wall + top/bottom rims so the band reads from any angle
        off = len(coords)
        for iy in (-1, 1):
            for i in range(segments):
                a = TAU * i / segments
                coords.append((cx + math.cos(a) * (rx - thickness),
                               cy + iy * height * 0.5,
                               cz + math.sin(a) * (rz - thickness)))
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((off + i, off + segments + i, off + segments + j, off + j))
            faces.append((i, off + i, off + j, j))
            faces.append((segments + i, segments + j, off + segments + j, off + segments + i))
        self._emit(coords, faces, band, bone)

    def ragged_panel(self, top_y, bottom_y, rx, rz, band, bone, rows=4,
                     segments=9, front_gap=1.4, flare=1.25, seed=1):
        """Open-front coat/poncho skirt with a torn, uneven hem."""
        rng = random.Random(seed)
        a0 = front_gap * 0.5
        a1 = TAU - a0
        coords = []
        levels = []
        for r in range(rows + 1):
            t = r / rows
            y = top_y + (bottom_y - top_y) * t
            k = 1.0 + (flare - 1.0) * t
            ring = []
            for s in range(segments + 1):
                a = a0 + (a1 - a0) * s / segments
                jitter = 0.0
                if r == rows:
                    jitter = -abs(rng.gauss(0, 0.055)) if rng.random() < 0.75 else 0.0
                rr = 1.0 + (rng.random() - 0.5) * 0.04 * t
                ring.append(len(coords))
                coords.append((math.sin(a) * rx * k * rr, y + jitter,
                               math.cos(a) * rz * k * rr))
            levels.append(ring)
        faces = []
        for r in range(rows):
            for s in range(segments):
                a = levels[r][s]
                b = levels[r][s + 1]
                c = levels[r + 1][s + 1]
                d = levels[r + 1][s]
                faces.append((a, b, c, d))
        self._emit(coords, faces, band, bone)

    def hood(self, center, rx, rz, top_y, bottom_y, band, bone, opening=1.9,
             segments=11, rows=5, seed=3):
        """Cloth cowl that wraps the back of the head and drapes on the shoulders."""
        rng = random.Random(seed)
        cx, cy, cz = center
        a0 = opening * 0.5
        a1 = TAU - a0
        coords = []
        levels = []
        for r in range(rows + 1):
            t = r / rows
            y = bottom_y + (top_y - bottom_y) * t
            # widest at the shoulders, snug at the crown
            k = 1.38 - 0.66 * (t ** 0.7)
            ring = []
            for s in range(segments + 1):
                a = a0 + (a1 - a0) * s / segments
                jitter = 1.0 + (rng.random() - 0.5) * 0.05
                ring.append(len(coords))
                coords.append((cx + math.sin(a) * rx * k * jitter,
                               y,
                               cz + math.cos(a) * rz * k * jitter))
            levels.append(ring)
        faces = []
        for r in range(rows):
            for s in range(segments):
                faces.append((levels[r][s], levels[r][s + 1],
                              levels[r + 1][s + 1], levels[r + 1][s]))
        self._emit(coords, faces, band, bone)

    def hood_shell(self, center, rx, rz, crown_y, front_y, jaw_y, back_y,
                   band, bone, segments=16, rows=6, seed=5):
        """Skull-fitting cowl with an oval face opening.

        The lower edge rides high on the forehead, drops to the jaw at the
        sides and continues down to the shoulders at the back, so the face
        stays clear while the neck and crown are covered.
        """
        rng = random.Random(seed)
        cx, cy, cz = center
        coords = []
        levels = []
        for s in range(segments + 1):
            a = -math.pi + TAU * s / segments
            aa = abs(a)
            if aa <= 1.10:
                bottom = front_y
            elif aa <= 1.80:
                bottom = front_y + (jaw_y - front_y) * ((aa - 1.10) / 0.70)
            else:
                bottom = jaw_y + (back_y - jaw_y) * ((aa - 1.80) / (math.pi - 1.80))
            ring = []
            for r in range(rows + 1):
                t = r / rows
                y = bottom + (crown_y - bottom) * t
                # rounded skull rather than a cone
                k = 1.12 * math.sqrt(max(0.0, 1.0 - t * t))
                jitter = 1.0 + (rng.random() - 0.5) * 0.03
                ring.append(len(coords))
                coords.append((cx + math.sin(a) * rx * k * jitter,
                               y,
                               cz + math.cos(a) * rz * k * jitter))
            levels.append(ring)
        faces = []
        for s in range(segments):
            for r in range(rows):
                faces.append((levels[s][r], levels[s + 1][r],
                              levels[s + 1][r + 1], levels[s][r + 1]))
        top = len(coords)
        coords.append((cx, crown_y + 0.012, cz))
        for s in range(segments):
            faces.append((levels[s][rows], levels[s + 1][rows], top))
        self._emit(coords, faces, band, bone)

    # -- finalise --------------------------------------------------------
    def build_object(self, name, material):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.verts, [], self.faces)
        me.validate()
        me.update()
        uv = me.uv_layers.new(name="map1")
        for poly, uvs in zip(me.polygons, self.uvs):
            for li, (u, v) in zip(poly.loop_indices, uvs):
                uv.data[li].uv = (u, v)
        me.materials.append(material)
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        # normals + flat shading
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        for poly in me.polygons:
            poly.use_smooth = False
        # rigid skin weights
        groups = {}
        for bone in set(self.bones):
            groups[bone] = ob.vertex_groups.new(name=bone)
        for vi, bone in enumerate(self.bones):
            groups[bone].add([vi], 1.0, 'REPLACE')
        return ob


def join_into(character, gear_obj):
    bpy.ops.object.select_all(action='DESELECT')
    character.select_set(True)
    gear_obj.select_set(True)
    bpy.context.view_layer.objects.active = character
    bpy.ops.object.join()
    return character


# ---------------------------------------------------------------- posing
def rotate_bone_world(arm_obj, bone_name, axis, angle_deg, pivot="head"):
    """Rotate a pose bone around a world axis, about its head (or tail)."""
    bpy.context.view_layer.objects.active = arm_obj
    if arm_obj.mode != 'POSE':
        bpy.ops.object.mode_set(mode='POSE')
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    ang = math.radians(angle_deg)
    m = pb.matrix.copy()
    origin = m.translation if pivot == "head" else (m @ Vector((0, pb.length, 0)))
    R = (Matrix.Translation(origin) @ Matrix.Rotation(ang, 4, Vector(axis)) @
         Matrix.Translation(-origin))
    pb.matrix = R @ m
    bpy.context.view_layer.update()


def apply_idle_pose(arm_obj, variant=0, lean=0.0, arm_drop=68.0, head_tilt=0.0):
    """A relaxed, slightly asymmetric survivor stance for a rest-pose rig."""
    rng = random.Random(1000 + variant)
    drop = arm_drop + rng.uniform(-4.0, 4.0)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    # torso lean
    rotate_bone_world(arm_obj, "Spine_01", (1, 0, 0), lean + rng.uniform(-1, 1))
    rotate_bone_world(arm_obj, "Spine_02", (1, 0, 0), rng.uniform(-1, 1))
    # arms down, elbows softened, forearms angled forward
    rotate_bone_world(arm_obj, "Upperarm_L", (0, 0, 1), -drop)
    rotate_bone_world(arm_obj, "Upperarm_R", (0, 0, 1), drop)
    rotate_bone_world(arm_obj, "Upperarm_L", (1, 0, 0), rng.uniform(-6, 6))
    rotate_bone_world(arm_obj, "Upperarm_R", (1, 0, 0), rng.uniform(-6, 6))
    rotate_bone_world(arm_obj, "Lowerarm_L", (1, 0, 0), -16 + rng.uniform(-6, 6))
    rotate_bone_world(arm_obj, "Lowerarm_R", (1, 0, 0), -16 + rng.uniform(-6, 6))
    rotate_bone_world(arm_obj, "Hand_L", (1, 0, 0), -4)
    rotate_bone_world(arm_obj, "Hand_R", (1, 0, 0), -4)
    # relax the splayed fingers into a loose curl
    for side, sign in (("L", -1), ("R", 1)):
        for finger in ("Index", "Ring"):
            for seg in ("01", "02", "03"):
                rotate_bone_world(arm_obj, f"{finger}_{seg}_{side}", (0, 0, 1), sign * 22)
        for seg in ("01", "02"):
            rotate_bone_world(arm_obj, f"Thumb_{seg}_{side}", (0, 1, 0), sign * 12)
    # weight shift and head
    rotate_bone_world(arm_obj, "Pelvis", (0, 1, 0), rng.uniform(-2, 2))
    rotate_bone_world(arm_obj, "Head", (1, 0, 0), head_tilt + rng.uniform(-2, 2))
    rotate_bone_world(arm_obj, "Head", (0, 1, 0), rng.uniform(-4, 4))
    bpy.ops.object.mode_set(mode='OBJECT')


# ---------------------------------------------------------------- static assets
def ensure_texture(ob, image):
    """Make sure the object's material samples ``image`` from Base Color."""
    for mat in ob.data.materials:
        if not mat:
            continue
        if not mat.use_nodes:
            mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        tex_node = next((n for n in nt.nodes if n.type == 'TEX_IMAGE'), None)
        if tex_node is None:
            tex_node = nt.nodes.new('ShaderNodeTexImage')
            tex_node.location = (-420, 220)
            if bsdf:
                nt.links.new(tex_node.outputs['Color'], bsdf.inputs['Base Color'])
        tex_node.image = image
        tex_node.interpolation = 'Closest'
        if bsdf:
            bsdf.inputs["Roughness"].default_value = 0.85
            bsdf.inputs["Metallic"].default_value = 0.0
    return ob


def prepare_static(ob, rotate_z=0.0, ground=True):
    """Apply transforms, face -Y, and put the origin at the footprint centre."""
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    if rotate_z:
        ob.rotation_euler[2] += math.radians(rotate_z)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    me = ob.data
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    cz = min(zs) if ground else 0.0
    for v in me.vertices:
        v.co.x -= cx
        v.co.y -= cy
        if ground:
            v.co.z -= cz
    me.update()
    dims = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
    return dims


def export_static(ob, name, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".fbx")
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        global_scale=1.0,
        apply_scale_options='FBX_SCALE_UNITS',
        apply_unit_scale=True,
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        embed_textures=False,
        colors_type='SRGB',
    )
    return path


# ---------------------------------------------------------------- export
def export_character(objs, arm, name, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".fbx")
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    if arm:
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        global_scale=1.0,
        apply_scale_options='FBX_SCALE_UNITS',
        apply_unit_scale=True,
        bake_space_transform=False,
        use_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        bake_anim=False,
        use_armature_deform_only=False,
        path_mode='AUTO',
        embed_textures=False,
        colors_type='SRGB',
    )
    return path



