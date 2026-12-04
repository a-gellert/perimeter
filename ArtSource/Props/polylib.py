"""Shared toolkit for the Perimeter low-poly prop set.

Everything is authored in metres, Z-up, origin at the centre of the footprint
on the ground. Faces are flat shaded and coloured by picking a texel from a
single 512x512 palette atlas, so the whole set renders with one material.
"""

import bpy
import bmesh
import math
import random
import struct
import zlib
from mathutils import Vector, Matrix, Euler

TAU = math.tau

# ---------------------------------------------------------------- palette
# Ordered list: index -> atlas cell. 8x8 grid of 64px cells in a 512px atlas.
PALETTE = [
    ("wood_light",    "C99A5F"),
    ("wood_mid",      "9E7440"),
    ("wood_dark",     "5A3D24"),
    ("wood_deep",     "3C2A18"),
    ("bark",          "54402C"),
    ("bark_dark",     "3A291B"),
    ("plank_grey",    "8D8577"),
    ("plank_grey_d",  "6A6357"),

    ("leaf_dark",     "326B39"),
    ("leaf_mid",      "4C9440"),
    ("leaf_light",    "74B84B"),
    ("pine_dark",     "2C5F42"),
    ("pine_mid",      "43835A"),
    ("grass",         "6E9A4E"),
    ("grass_dry",     "A8A05B"),
    ("bush_berry",    "8E3752"),

    ("stone_light",   "A3A8A6"),
    ("stone_mid",     "7C8384"),
    ("stone_dark",    "5A6062"),
    ("stone_blue",    "6C7A86"),
    ("sand",          "C8B48B"),
    ("dirt",          "6B5844"),
    ("ash",           "4A4744"),
    ("coal",          "2B2926"),

    ("metal_light",   "ADB4BA"),
    ("metal_mid",     "7E868C"),
    ("metal_dark",    "5C646A"),
    ("iron",          "41474C"),
    ("rust",          "A05C33"),
    ("rust_dark",     "6E3D22"),
    ("tin",           "CFD4D6"),
    ("brass",         "C99A4E"),

    ("brass_dark",    "8E6A31"),
    ("copper",        "B06E3E"),
    ("cloth_red",     "B04B3C"),
    ("cloth_blue",    "48688C"),
    ("cloth_beige",   "C9B392"),
    ("cloth_green",   "5C7A55"),
    ("leather",       "7A5233"),
    ("leather_dark",  "513520"),

    ("fur",           "B3A48C"),
    ("skin",          "D8B08A"),
    ("fish_body",     "B9AC93"),
    ("fish_belly",    "E2D6BC"),
    ("fish_smoked",   "9A6A44"),
    ("bone",          "CFC6B0"),
    ("rope",          "B9A176"),
    ("paper",         "E6DFCF"),

    ("amber",         "E8A33C"),
    ("amber_light",   "F7CB6E"),
    ("ember",         "E8762A"),
    ("ember_hot",     "FFC24A"),
    ("water",         "4E8FA8"),
    ("water_light",   "7FBECB"),
    ("veg_green",     "6FA33C"),
    ("veg_orange",    "D97B2E"),

    ("veg_red",       "B93B32"),
    ("veg_purple",    "6B4A7A"),
    ("veg_yellow",    "D9B84A"),
    ("snow",          "E8EEF2"),
    ("ice",           "BFD8E0"),
    ("black",         "1B1B1D"),
    ("white",         "F2F0E8"),
    ("label_green",   "3F6B45"),
]
PAL = {name: i for i, (name, _) in enumerate(PALETTE)}

ATLAS_PX = 512
CELL_PX = 64
GRID = 8
UV_MARGIN = 6.0


def _hex_to_rgb(h):
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0)


def write_atlas_png(path):
    """512x512 sRGB atlas: one cell per palette entry, with subtle grain."""
    rng = random.Random(20261106)
    rows = []
    for y in range(ATLAS_PX):
        row = bytearray()
        row.append(0)  # filter type 0
        cell_y = y // CELL_PX
        for x in range(ATLAS_PX):
            cell_x = x // CELL_PX
            idx = cell_y * GRID + cell_x
            if idx < len(PALETTE):
                r, g, b = _hex_to_rgb(PALETTE[idx][1])
                # soft vertical gradient + fine grain so faces read as slightly varied
                ty = (y % CELL_PX) / CELL_PX
                grain = (rng.random() - 0.5) * 0.045
                v = 1.0 + (0.5 - ty) * 0.09 + grain
                row += bytes((
                    max(0, min(255, int(r * v * 255))),
                    max(0, min(255, int(g * v * 255))),
                    max(0, min(255, int(b * v * 255))),
                ))
            else:
                row += b"\x00\x00\x00"
        rows.append(bytes(row))

    raw = b"".join(rows)
    compressed = zlib.compress(raw, 9)

    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data
                + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", ATLAS_PX, ATLAS_PX, 8, 2, 0, 0, 0))
    png += chunk(b"IDAT", compressed)
    png += chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)
    return path


def cell_uv(pal_idx, jitter_u=0.5, jitter_v=0.5):
    cx = pal_idx % GRID
    cy = (GRID - 1) - (pal_idx // GRID)  # PNG rows run top-down, UV v runs bottom-up
    span = CELL_PX - 2 * UV_MARGIN
    u = (cx * CELL_PX + UV_MARGIN + jitter_u * span) / ATLAS_PX
    v = (cy * CELL_PX + UV_MARGIN + jitter_v * span) / ATLAS_PX
    return u, v


class Kit:
    """Small bmesh builder: every primitive takes a palette index."""

    def __init__(self, seed=1):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.rng = random.Random(seed)
        self.slot = 0  # 0 = atlas, 1 = emissive

    # ------------------------------------------------------------ helpers
    def _paint(self, faces, pal):
        idx = PAL[pal] if isinstance(pal, str) else pal
        for f in faces:
            f.material_index = self.slot
            f.smooth = False
            c = f.calc_center_median()
            h = (hash((round(c.x, 4), round(c.y, 4), round(c.z, 4))) >> 3) & 0xFFFF
            u, v = cell_uv(idx, ((h >> 4) & 63) / 63.0, ((h >> 10) & 63) / 63.0)
            for loop in f.loops:
                loop[self.uv].uv = (u, v)

    @staticmethod
    def _euler_matrix(rot):
        if rot is None:
            return None
        return Euler(rot, "XYZ").to_matrix()

    # ------------------------------------------------------------ primitives
    def lathe(self, profile, seg, pal, xy=(0.0, 0.0), close_profile=False, rot=None,
              offsets=None):
        verts_rings = []
        for i, (r, z) in enumerate(profile):
            off = offsets[i] if offsets else 0.0
            if r <= 1e-9:
                ring = [self.bm.verts.new((xy[0], xy[1], z))]
            else:
                ring = []
                for k in range(seg):
                    a = TAU * k / seg + off
                    ring.append(self.bm.verts.new(
                        (xy[0] + r * math.cos(a), xy[1] + r * math.sin(a), z)))
            verts_rings.append(ring)

        faces = []
        for i in range(len(verts_rings) - 1):
            a, b = verts_rings[i], verts_rings[i + 1]
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                for k in range(seg):
                    faces.append(self.bm.faces.new((a[0], b[k], b[(k + 1) % seg])))
            elif len(b) == 1:
                for k in range(seg):
                    faces.append(self.bm.faces.new((a[k], a[(k + 1) % seg], b[0])))
            else:
                for k in range(seg):
                    faces.append(self.bm.faces.new(
                        (a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k])))
        if close_profile:
            a, b = verts_rings[-1], verts_rings[0]
            for k in range(seg):
                faces.append(self.bm.faces.new(
                    (a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k])))
        else:
            if len(verts_rings[0]) > 1:
                faces.append(self.bm.faces.new(list(reversed(verts_rings[0]))))
            if len(verts_rings[-1]) > 1:
                faces.append(self.bm.faces.new(verts_rings[-1]))

        if rot is not None:
            m = self._euler_matrix(rot)
            for v in {v for ring in verts_rings for v in ring}:
                v.co = m @ v.co

        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._paint(faces, pal)
        return faces

    def cylinder(self, center, radius, height, seg, pal, top_radius=None, rot=None):
        r1 = radius if top_radius is None else top_radius
        m = self._euler_matrix(rot)
        prof = [(0.0, 0.0), (radius, 0.0), (r1, height), (0.0, height)]
        faces = self.lathe(prof, seg, pal)
        self._translate_verts(faces, Vector(center))
        return faces

    def _translate_verts(self, faces, offset):
        seen = set()
        for f in faces:
            for v in f.verts:
                if v not in seen:
                    seen.add(v)
                    v.co += offset

    def sweep(self, pts, radius, sides, pal, caps=True):
        pts = [Vector(p) for p in pts]
        n = len(pts)
        rings = []
        for i, p in enumerate(pts):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            t.normalize()
            ref = Vector((0.0, 0.0, 1.0))
            if abs(t.dot(ref)) > 0.98:
                ref = Vector((0.0, 1.0, 0.0))
            u = t.cross(ref).normalized()
            v = t.cross(u).normalized()
            ring = []
            for k in range(sides):
                a = TAU * k / sides
                ring.append(self.bm.verts.new(
                    p + u * (radius * math.cos(a)) + v * (radius * math.sin(a))))
            rings.append(ring)

        faces = []
        for i in range(len(rings) - 1):
            a, b = rings[i], rings[i + 1]
            for k in range(sides):
                faces.append(self.bm.faces.new(
                    (a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k])))
        if caps:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._paint(faces, pal)
        return faces

    def box(self, center, size, pal, rot=None):
        cx, cy, cz = center
        sx, sy, sz = (s * 0.5 for s in size)
        m = self._euler_matrix(rot)
        pts = []
        for x in (-1, 1):
            for y in (-1, 1):
                for z in (-1, 1):
                    p = Vector((x * sx, y * sy, z * sz))
                    if m is not None:
                        p = m @ p
                    pts.append(self.bm.verts.new((cx + p.x, cy + p.y, cz + p.z)))
        idx = lambda a, b, c: a * 4 + b * 2 + c
        quads = [
            (idx(0, 0, 0), idx(0, 1, 0), idx(1, 1, 0), idx(1, 0, 0)),
            (idx(0, 0, 1), idx(1, 0, 1), idx(1, 1, 1), idx(0, 1, 1)),
            (idx(0, 0, 0), idx(1, 0, 0), idx(1, 0, 1), idx(0, 0, 1)),
            (idx(0, 1, 0), idx(0, 1, 1), idx(1, 1, 1), idx(1, 1, 0)),
            (idx(0, 0, 0), idx(0, 0, 1), idx(0, 1, 1), idx(0, 1, 0)),
            (idx(1, 0, 0), idx(1, 1, 0), idx(1, 1, 1), idx(1, 0, 1)),
        ]
        faces = [self.bm.faces.new([pts[i] for i in q]) for q in quads]
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._paint(faces, pal)
        return faces

    def beam(self, a, b, width, height, pal, up=(0.0, 0.0, 1.0)):
        """Rectangular beam from a to b; width across, height along `up`."""
        a = Vector(a)
        b = Vector(b)
        axis = (b - a)
        length = axis.length
        axis.normalize()
        upv = Vector(up)
        if abs(axis.dot(upv)) > 0.97:
            upv = Vector((1.0, 0.0, 0.0))
        side = axis.cross(upv).normalized()
        upv = side.cross(axis).normalized()
        hw = width * 0.5
        hh = height * 0.5
        corners = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
        ring_a = [self.bm.verts.new(a + side * cx + upv * cy) for cx, cy in corners]
        ring_b = [self.bm.verts.new(b + side * cx + upv * cy) for cx, cy in corners]
        faces = []
        for k in range(4):
            faces.append(self.bm.faces.new(
                (ring_a[k], ring_a[(k + 1) % 4], ring_b[(k + 1) % 4], ring_b[k])))
        faces.append(self.bm.faces.new(list(reversed(ring_a))))
        faces.append(self.bm.faces.new(ring_b))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._paint(faces, pal)
        return faces

    def quad(self, p1, p2, p3, p4, pal):
        vs = [self.bm.verts.new(p) for p in (p1, p2, p3, p4)]
        f = self.bm.faces.new(vs)
        bmesh.ops.recalc_face_normals(self.bm, faces=[f])
        self._paint([f], pal)
        return [f]

    def prism(self, profile, axis, length, offset, pal):
        """Extrude a closed 2D profile along an axis.

        profile: [(a, b), ...] in the plane perpendicular to `axis`.
        axis: 'X' -> profile is (y, z); 'Y' -> (x, z); 'Z' -> (x, y).
        """
        a_pts = []
        b_pts = []
        half = length * 0.5
        ox, oy, oz = offset

        def place(pa, pb, side):
            if axis == "X":
                return (ox + side * half, oy + pa, oz + pb)
            if axis == "Y":
                return (ox + pa, oy + side * half, oz + pb)
            return (ox + pa, oy + pb, oz + side * half)

        for (pa, pb) in profile:
            a_pts.append(self.bm.verts.new(place(pa, pb, -1)))
            b_pts.append(self.bm.verts.new(place(pa, pb, 1)))

        n = len(profile)
        faces = []
        faces.append(self.bm.faces.new(list(reversed(a_pts))))
        faces.append(self.bm.faces.new(b_pts))
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new((a_pts[i], a_pts[j], b_pts[j], b_pts[i])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._paint(faces, pal)
        return faces

    def ring(self, center, radius, tube, seg, sides, pal, axis="Z"):
        pts = []
        for k in range(seg + 1):
            a = TAU * k / seg
            if axis == "Z":
                pts.append((radius * math.cos(a), radius * math.sin(a), 0.0))
            elif axis == "X":
                pts.append((0.0, radius * math.cos(a), radius * math.sin(a)))
            else:
                pts.append((radius * math.cos(a), 0.0, radius * math.sin(a)))
        verts_rings = []
        for i, p in enumerate(pts[:-1]):
            nxt = pts[(i + 1) % seg]
            prv = pts[i - 1]
            t = Vector(nxt) - Vector(prv)
            t.normalize()
            ref = Vector((0.0, 0.0, 1.0)) if axis != "Z" else Vector((0.0, 1.0, 0.0))
            u = t.cross(ref).normalized()
            v = t.cross(u).normalized()
            ring = []
            for k in range(sides):
                ang = TAU * k / sides
                ring.append(self.bm.verts.new(
                    Vector(p) + u * (tube * math.cos(ang)) + v * (tube * math.sin(ang))))
            verts_rings.append(ring)
        faces = []
        for i in range(len(verts_rings)):
            a = verts_rings[i]
            b = verts_rings[(i + 1) % len(verts_rings)]
            for k in range(sides):
                faces.append(self.bm.faces.new(
                    (a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._translate_verts(faces, Vector(center))
        self._paint(faces, pal)
        return faces

    def blob(self, center, radius, scale, pal, subdiv=1, jitter=0.22):
        try:
            res = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=radius)
        except TypeError:
            res = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, diameter=radius * 2)
        verts = res["verts"]
        c = Vector(center)
        for v in verts:
            k = 1.0 + (self.rng.random() - 0.5) * 2.0 * jitter
            v.co = Vector((v.co.x * scale[0] * k, v.co.y * scale[1] * k, v.co.z * scale[2] * k)) + c
        faces = {f for v in verts for f in v.link_faces}
        bmesh.ops.recalc_face_normals(self.bm, faces=list(faces))
        self._paint(list(faces), pal)
        return list(faces)

    def frond(self, base, tip, width, pal_top, pal_bottom=None, rise=0.0):
        """Flat tapered leaf/branch card, folded into a shallow V."""
        b = Vector(base)
        t = Vector(tip)
        d = t - b
        side = Vector((-d.y, d.x, 0.0))
        if side.length < 1e-6:
            side = Vector((1.0, 0.0, 0.0))
        side.normalize()
        lift = Vector((0.0, 0.0, rise))
        top = [self.bm.verts.new(b + side * width + lift),
               self.bm.verts.new(b - side * width + lift),
               self.bm.verts.new(t - side * width * 0.12),
               self.bm.verts.new(t + side * width * 0.12)]
        f_top = self.bm.faces.new((top[0], top[1], top[2], top[3]))
        self._paint([f_top], pal_top)
        if pal_bottom is not None:
            bot = [self.bm.verts.new(v.co) for v in top]
            f_bot = self.bm.faces.new((bot[3], bot[2], bot[1], bot[0]))
            self._paint([f_bot], pal_bottom)
            return [f_top, f_bot]
        return [f_top]

    # ------------------------------------------------------------ output
    def rotate_all(self, angle, axis="Z", pivot=(0.0, 0.0, 0.0)):
        m = Matrix.Rotation(angle, 4, axis)
        p = Vector(pivot)
        for v in self.bm.verts:
            v.co = (m @ (v.co - p)) + p

    def translate_all(self, offset):
        o = Vector(offset)
        for v in self.bm.verts:
            v.co += o

    def scale_all(self, factor, pivot=(0.0, 0.0, 0.0)):
        p = Vector(pivot)
        sx, sy, sz = factor
        for v in self.bm.verts:
            v.co = Vector(((v.co.x - p.x) * sx + p.x,
                           (v.co.y - p.y) * sy + p.y,
                           (v.co.z - p.z) * sz + p.z))

    def snapshot(self):
        return set(self.bm.verts)

    def transform_new(self, snap, translate=(0.0, 0.0, 0.0), rotate=0.0, axis="Y"):
        new = [v for v in self.bm.verts if v not in snap]
        if rotate:
            m = Matrix.Rotation(rotate, 4, axis)
            for v in new:
                v.co = m @ v.co
        o = Vector(translate)
        if o.length > 0:
            for v in new:
                v.co += o

    def to_object(self, name, origin=(0.0, 0.0, 0.0)):
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.shade_flat()
        me.materials.append(get_atlas_material())
        me.materials.append(get_emissive_material())
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = origin
        return ob


# ---------------------------------------------------------------- materials
ATLAS_PATH = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_POLY_Atlas.png"
ATLAS_REL = "//T_POLY_Atlas.png"


def _atlas_image():
    img = bpy.data.images.get("T_POLY_Atlas")
    if img is None:
        img = bpy.data.images.load(ATLAS_PATH, check_existing=False)
        img.name = "T_POLY_Atlas"
    return img


def _atlas_material(name, emission):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = _atlas_image()
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.62
    if emission:
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.85
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    return mat


def get_atlas_material():
    return _atlas_material("M_POLY_Atlas", False)


def get_emissive_material():
    return _atlas_material("M_POLY_Emissive", True)


# ---------------------------------------------------------------- export
def export_prop(ob, out_dir, name=None):
    import os
    name = name or ob.name
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".fbx")
    prev_loc = ob.location.copy()
    ob.location = (0.0, 0.0, 0.0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, global_scale=1.0,
        apply_scale_options="FBX_SCALE_UNITS", apply_unit_scale=True,
        bake_space_transform=True,
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE",
        use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
        path_mode="AUTO", embed_textures=False, colors_type="SRGB",
    )
    ob.location = prev_loc
    return path


def layout(objects, columns=6, spacing=2.2):
    """Place objects on a review grid without changing their local geometry."""
    for i, ob in enumerate(objects):
        col = i % columns
        row = i // columns
        ob.location = ((col - (columns - 1) / 2.0) * spacing,
                       (row - 0.5) * spacing + 4.0, 0.0)
