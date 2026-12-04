"""Build Cedar Valley Starter Pack (Gothic 2/3 x Valheim style) in a new .blend file."""
import os
import math
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

BASE_DIR = r"D:\UnityProjects\WEB\Perimeter\ArtSource\CedarValley"
TEX_DIR = os.path.join(BASE_DIR, "Textures")
PREVIEW_DIR = os.path.join(BASE_DIR, "Previews")
BLEND_PATH = os.path.join(BASE_DIR, "CedarValley_StarterPack.blend")
UNITY_MODELS_DIR = r"D:\UnityProjects\WEB\Perimeter\Assets\Art\CedarValley\Models"

# Atlas UV boxes: (u_min, v_min, u_max, v_max)
UV_WOOD_BARK = (0.015, 0.515, 0.485, 0.985)
UV_WOOD_DARKLOG = (0.515, 0.515, 0.985, 0.985)
UV_WOOD_PLANK = (0.015, 0.015, 0.485, 0.485)
UV_WOOD_END = (0.515, 0.015, 0.985, 0.485)

UV_FOL_PINE_A = (0.01, 0.51, 0.49, 0.99)
UV_FOL_PINE_B = (0.01, 0.01, 0.49, 0.49)
UV_FOL_FERN = (0.51, 0.51, 0.99, 0.99)
UV_FOL_GRASS = (0.51, 0.01, 0.99, 0.49)

UV_PROP_STONE = (0.015, 0.515, 0.485, 0.985)
UV_PROP_METAL = (0.515, 0.515, 0.985, 0.985)
UV_PROP_CANVAS = (0.015, 0.275, 0.485, 0.485)
UV_PROP_LEATHER = (0.015, 0.015, 0.485, 0.225)
UV_PROP_GLASS = (0.505, 0.005, 0.995, 0.495)

UV_TERR_MUD = (0.015, 0.515, 0.485, 0.985)
UV_TERR_MOSS = (0.515, 0.515, 0.985, 0.985)
UV_TERR_TRAIL = (0.015, 0.015, 0.485, 0.485)
UV_TERR_ROCK = (0.515, 0.015, 0.985, 0.485)


def clear_scene():
    bpy.ops.wm.read_homefile(use_empty=True)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        bpy.data.meshes.remove(mesh)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img)


def get_or_create_collection(name, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        if parent is None:
            bpy.context.scene.collection.children.link(col)
        else:
            parent.children.link(col)
    return col


def load_image(name):
    path = os.path.join(TEX_DIR, f"{name}.png")
    img = bpy.data.images.load(path, check_existing=True)
    img.name = name
    img.pack()
    return img


def make_vertex_lit_material(name, img, roughness=0.88, metallic=0.0, alpha_clip=False, emission_strength=0.0, interpolation="Linear"):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (500, 0)

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25 if metallic == 0.0 else 0.55

    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.location = (-360, 120)
    tex.image = img
    tex.interpolation = interpolation
    tex.extension = "EXTEND"

    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.location = (-360, -140)
    vcol.layer_name = "Col"

    mix = nt.nodes.new("ShaderNodeMix")
    mix.location = (-40, 60)
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0

    nt.links.new(tex.outputs["Color"], mix.inputs["A"])
    nt.links.new(vcol.outputs["Color"], mix.inputs["B"])
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])

    if alpha_clip:
        math_clip = nt.nodes.new("ShaderNodeMath")
        math_clip.location = (-40, -160)
        math_clip.operation = "GREATER_THAN"
        math_clip.inputs[1].default_value = 0.42
        nt.links.new(tex.outputs["Alpha"], math_clip.inputs[0])
        nt.links.new(math_clip.outputs["Value"], bsdf.inputs["Alpha"])
        mat.blend_method = "CLIP" if hasattr(mat, "blend_method") else "OPAQUE"
        if hasattr(mat, "alpha_threshold"):
            mat.alpha_threshold = 0.42
        mat.use_backface_culling = False
    else:
        mat.use_backface_culling = True

    if emission_strength > 0.0:
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


# --- BMesh & UV / Vertex Color Helpers ---

def map_face_uv(face, uv_layer, box, u_proj="box", v_scale=1.0, u_scale=1.0):
    umin, vmin, umax, vmax = box
    du = umax - umin
    dv = vmax - vmin
    n = face.normal
    ax, ay, az = abs(n.x), abs(n.y), abs(n.z)

    coords = []
    for loop in face.loops:
        co = loop.vert.co
        if u_proj == "z_up":
            u_raw, v_raw = co.x, co.z
        elif u_proj == "top":
            u_raw, v_raw = co.x, co.y
        else:
            if az >= ax and az >= ay:
                u_raw, v_raw = co.x, co.y
            elif ax >= ay:
                u_raw, v_raw = co.y, co.z
            else:
                u_raw, v_raw = co.x, co.z
        coords.append((u_raw * u_scale, v_raw * v_scale))

    us = [c[0] for c in coords]
    vs = [c[1] for c in coords]
    min_u, max_u = min(us), max(us)
    min_v, max_v = min(vs), max(vs)
    span_u = max(max_u - min_u, 1e-4)
    span_v = max(max_v - min_v, 1e-4)

    for loop, (uu, vv) in zip(face.loops, coords):
        nu = (uu - min_u) / span_u
        nv = (vv - min_v) / span_v
        loop[uv_layer].uv = (umin + nu * du, vmin + nv * dv)


def map_ring_cap_uv(face, uv_layer, box, center, radius):
    umin, vmin, umax, vmax = box
    cu = 0.5 * (umin + umax)
    cv = 0.5 * (vmin + vmax)
    rad_uv = 0.42 * min(umax - umin, vmax - vmin)
    n = face.normal
    # Orthonormal basis on cap plane
    ref = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))
    t1 = n.cross(ref).normalized()
    t2 = n.cross(t1).normalized()
    for loop in face.loops:
        d = loop.vert.co - center
        x = d.dot(t1) / max(radius, 1e-4)
        y = d.dot(t2) / max(radius, 1e-4)
        loop[uv_layer].uv = (cu + x * rad_uv, cv + y * rad_uv)


def add_cylinder_log(bm, uv_layer, p0, p1, r0, r1, segs=6, mat_side=0, mat_cap=0,
                     uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END, cap_ends=True, twist=0.0):
    """Add an angled 6-8 sided log between p0 and p1 with proper cylindrical UVs and optional ringed caps."""
    p0 = Vector(p0)
    p1 = Vector(p1)
    axis = p1 - p0
    length = axis.length
    if length < 1e-5:
        return []
    z_dir = axis.normalized()
    ref = Vector((0, 0, 1)) if abs(z_dir.z) < 0.9 else Vector((1, 0, 0))
    x_dir = z_dir.cross(ref).normalized()
    y_dir = z_dir.cross(x_dir).normalized()

    ring0 = []
    ring1 = []
    for i in range(segs):
        a0 = (i / segs) * math.tau
        a1 = a0 + twist
        d0 = x_dir * math.cos(a0) + y_dir * math.sin(a0)
        d1 = x_dir * math.cos(a1) + y_dir * math.sin(a1)
        ring0.append(bm.verts.new(p0 + d0 * r0))
        ring1.append(bm.verts.new(p1 + d1 * r1))

    umin, vmin, umax, vmax = uv_side
    du = umax - umin
    dv = vmax - vmin
    faces = []
    for i in range(segs):
        j = (i + 1) % segs
        f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        f.material_index = mat_side
        u0 = i / segs
        u1 = (i + 1) / segs
        f.loops[0][uv_layer].uv = (umin + u0 * du, vmin)
        f.loops[1][uv_layer].uv = (umin + u1 * du, vmin)
        f.loops[2][uv_layer].uv = (umin + u1 * du, vmax)
        f.loops[3][uv_layer].uv = (umin + u0 * du, vmax)
        faces.append(f)

    if cap_ends:
        f_bot = bm.faces.new(list(reversed(ring0)))
        f_bot.material_index = mat_cap
        map_ring_cap_uv(f_bot, uv_layer, uv_end, p0, r0)
        faces.append(f_bot)

        f_top = bm.faces.new(ring1)
        f_top.material_index = mat_cap
        map_ring_cap_uv(f_top, uv_layer, uv_end, p1, r1)
        faces.append(f_top)

    return faces


def add_box(bm, uv_layer, center, size, mat_idx=0, uv_box=UV_WOOD_PLANK, rot_euler=None):
    """Add an oriented box with clean face UVs."""
    sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    corners = [
        Vector((-sx, -sy, -sz)), Vector((sx, -sy, -sz)),
        Vector((sx, sy, -sz)), Vector((-sx, sy, -sz)),
        Vector((-sx, -sy, sz)), Vector((sx, -sy, sz)),
        Vector((sx, sy, sz)), Vector((-sx, sy, sz)),
    ]
    mat_rot = Euler(rot_euler).to_matrix() if rot_euler else Matrix.Identity(3)
    cvec = Vector(center)
    verts = [bm.verts.new(cvec + mat_rot @ p) for p in corners]
    quads = [
        (0, 3, 2, 1),  # bottom
        (4, 5, 6, 7),  # top
        (0, 1, 5, 4),  # front -Y
        (1, 2, 6, 5),  # right +X
        (2, 3, 7, 6),  # back +Y
        (3, 0, 4, 7),  # left -X
    ]
    umin, vmin, umax, vmax = uv_box
    faces = []
    for q in quads:
        f = bm.faces.new([verts[i] for i in q])
        f.material_index = mat_idx
        f.loops[0][uv_layer].uv = (umin, vmin)
        f.loops[1][uv_layer].uv = (umax, vmin)
        f.loops[2][uv_layer].uv = (umax, vmax)
        f.loops[3][uv_layer].uv = (umin, vmax)
        faces.append(f)
    return faces


def add_beam(bm, uv_layer, p0, p1, width, thickness, mat_idx=0, uv_box=UV_WOOD_PLANK):
    """Add a 4-sided rectangular timber beam between p0 and p1."""
    p0, p1 = Vector(p0), Vector(p1)
    axis = p1 - p0
    length = axis.length
    if length < 1e-5:
        return []
    z_dir = axis.normalized()
    ref = Vector((0, 0, 1)) if abs(z_dir.z) < 0.9 else Vector((1, 0, 0))
    x_dir = z_dir.cross(ref).normalized() * (width * 0.5)
    y_dir = z_dir.cross(x_dir.normalized()).normalized() * (thickness * 0.5)

    pts0 = [p0 - x_dir - y_dir, p0 + x_dir - y_dir, p0 + x_dir + y_dir, p0 - x_dir + y_dir]
    pts1 = [p1 - x_dir - y_dir, p1 + x_dir - y_dir, p1 + x_dir + y_dir, p1 - x_dir + y_dir]
    v0 = [bm.verts.new(p) for p in pts0]
    v1 = [bm.verts.new(p) for p in pts1]
    umin, vmin, umax, vmax = uv_box
    faces = []
    for i in range(4):
        j = (i + 1) % 4
        f = bm.faces.new((v0[i], v0[j], v1[j], v1[i]))
        f.material_index = mat_idx
        f.loops[0][uv_layer].uv = (umin, vmin)
        f.loops[1][uv_layer].uv = (umax, vmin)
        f.loops[2][uv_layer].uv = (umax, vmax)
        f.loops[3][uv_layer].uv = (umin, vmax)
        faces.append(f)
    for cap in (list(reversed(v0)), v1):
        f = bm.faces.new(cap)
        f.material_index = mat_idx
        f.loops[0][uv_layer].uv = (umin, vmin)
        f.loops[1][uv_layer].uv = (umax, vmin)
        f.loops[2][uv_layer].uv = (umax, vmax)
        f.loops[3][uv_layer].uv = (umin, vmax)
        faces.append(f)
    return faces


def apply_ao_vertex_colors(bm, ao_fn):
    """Create 'Col' color attribute and evaluate ao_fn(vert.co, normal) -> (r, g, b, a)."""
    color_layer = bm.loops.layers.color.get("Col")
    if color_layer is None:
        color_layer = bm.loops.layers.color.new("Col")
    bm.normal_update()
    for face in bm.faces:
        for loop in face.loops:
            col = ao_fn(loop.vert.co, face.normal)
            loop[color_layer] = col


def finalize_mesh(name, bm, materials, collection, location=(0, 0, 0), rotation=(0, 0, 0), triangulate=True):
    if triangulate:
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for m in materials:
        mesh.materials.append(m)
    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    obj.rotation_euler = rotation
    collection.objects.link(obj)
    tri_count = sum(len(p.vertices) - 2 for p in mesh.polygons)
    print(f"Built {name:24s} | {tri_count:4d} tris | pos={tuple(round(x, 2) for x in location)}")
    return obj, tri_count


# --- 1. Pine Foliage Card (Tightly Cut 6-8 Tri Fan) ---

def add_pine_bough_card(bm, uv_layer, origin, direction, length, width, droop=0.22, roll=0.0, mat_idx=0, uv_box=UV_FOL_PINE_A):
    """Build a 7-triangle curved polygon tightly cut around the pine bough silhouette (no empty rectangle)."""
    origin = Vector(origin)
    fwd = Vector(direction).normalized()
    ref = Vector((0, 0, 1)) if abs(fwd.z) < 0.9 else Vector((1, 0, 0))
    right = fwd.cross(ref).normalized()
    up = right.cross(fwd).normalized()

    # Apply roll around fwd
    c_r, s_r = math.cos(roll), math.sin(roll)
    right_r = right * c_r + up * s_r
    up_r = -right * s_r + up * c_r

    umin, vmin, umax, vmax = uv_box
    uc = 0.5 * (umin + umax)
    du = umax - umin
    dv = vmax - vmin

    # Diamond/kite contour hugging the triangular spruce bough silhouette (7 tris)
    # Spine vertices: base (0), mid (0.45), upper (0.78), tip (1.0)
    v_base = bm.verts.new(origin)
    v_mid_c = bm.verts.new(origin + fwd * (length * 0.42) - Vector((0, 0, droop * length * 0.25)) + up_r * 0.06)
    v_upp_c = bm.verts.new(origin + fwd * (length * 0.78) - Vector((0, 0, droop * length * 0.70)) + up_r * 0.03)
    v_tip = bm.verts.new(origin + fwd * length - Vector((0, 0, droop * length)))

    # Side wing vertices at t=0.28 and t=0.66
    v_low_l = bm.verts.new(origin + fwd * (length * 0.26) - right_r * (width * 0.46) - Vector((0, 0, droop * length * 0.16)) - up_r * 0.05)
    v_low_r = bm.verts.new(origin + fwd * (length * 0.26) + right_r * (width * 0.46) - Vector((0, 0, droop * length * 0.16)) - up_r * 0.05)
    v_hi_l = bm.verts.new(origin + fwd * (length * 0.64) - right_r * (width * 0.30) - Vector((0, 0, droop * length * 0.52)) - up_r * 0.03)
    v_hi_r = bm.verts.new(origin + fwd * (length * 0.64) + right_r * (width * 0.30) - Vector((0, 0, droop * length * 0.52)) - up_r * 0.03)

    uv_map = {
        v_base: (uc, vmin + 0.02 * dv),
        v_mid_c: (uc, vmin + 0.44 * dv),
        v_upp_c: (uc, vmin + 0.78 * dv),
        v_tip: (uc, vmax - 0.01 * dv),
        v_low_l: (umin + 0.05 * du, vmin + 0.28 * dv),
        v_low_r: (umax - 0.05 * du, vmin + 0.28 * dv),
        v_hi_l: (umin + 0.18 * du, vmin + 0.66 * dv),
        v_hi_r: (umax - 0.18 * du, vmin + 0.66 * dv),
    }

    tris = [
        (v_base, v_low_r, v_mid_c),
        (v_base, v_mid_c, v_low_l),
        (v_low_r, v_hi_r, v_mid_c),
        (v_mid_c, v_hi_r, v_upp_c),
        (v_low_l, v_mid_c, v_hi_l),
        (v_mid_c, v_upp_c, v_hi_l),
        (v_hi_l, v_upp_c, v_tip),
        (v_upp_c, v_hi_r, v_tip),
    ]
    for t in tris:
        f = bm.faces.new(t)
        f.material_index = mat_idx
        for loop in f.loops:
            loop[uv_layer].uv = uv_map[loop.vert]


# --- Asset Builders ---

def build_pine_tree(name, mats, col, location, height=11.0, radius_base=0.34, seed=11, variant=0):
    rng = random.Random(seed)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # 8-sided tapered trunk in 4 vertical segments with subtle organic bend
    segs = 8
    z_steps = [0.0, height * 0.22, height * 0.52, height * 0.78, height]
    r_steps = [radius_base, radius_base * 0.72, radius_base * 0.50, radius_base * 0.28, 0.04]
    offsets = [
        Vector((0, 0, 0)),
        Vector((0.05 * variant, -0.04, 0)),
        Vector((-0.06, 0.07 * (1 if variant == 0 else -1), 0)),
        Vector((0.04, 0.03, 0)),
        Vector((0.0, 0.0, 0)),
    ]
    umin, vmin, umax, vmax = UV_WOOD_BARK
    du = umax - umin
    dv = vmax - vmin

    rings = []
    for k, (z, r, off) in enumerate(zip(z_steps, r_steps, offsets)):
        ring = []
        for i in range(segs):
            ang = (i / segs) * math.tau
            flare = 1.24 if (k == 0 and i % 2 == 0) else 1.0
            p = off + Vector((math.cos(ang) * r * flare, math.sin(ang) * r * flare, z))
            ring.append(bm.verts.new(p))
        rings.append(ring)

    for k in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            f.material_index = 0  # M_Wood_Trim
            u0 = i / segs
            u1 = (i + 1) / segs
            v0 = (k / (len(rings) - 1))
            v1 = ((k + 1) / (len(rings) - 1))
            f.loops[0][uv].uv = (umin + u0 * du, vmin + v0 * dv)
            f.loops[1][uv].uv = (umin + u1 * du, vmin + v0 * dv)
            f.loops[2][uv].uv = (umin + u1 * du, vmin + v1 * dv)
            f.loops[3][uv].uv = (umin + u0 * du, vmin + v1 * dv)

    # Top cone tip
    f_top = bm.faces.new(rings[-1])
    f_top.material_index = 0
    map_face_uv(f_top, uv, UV_WOOD_BARK)

    # Deadwood lower stubs (Gothic 3 / Valheim flavor)
    for sz, sang in [(height * 0.24, 0.6), (height * 0.31, 3.8)]:
        p0 = Vector((0, 0, sz))
        p1 = Vector((math.cos(sang) * 0.75, math.sin(sang) * 0.75, sz - 0.14))
        add_cylinder_log(bm, uv, p0, p1, 0.055, 0.015, segs=5, mat_side=0, mat_cap=0,
                         uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END, cap_ends=False)

    # 5 tiers of drooping spruce/pine needle bough cards (mat_idx = 1 -> M_Foliage_Cutout)
    tiers = [
        (height * 0.36, 7, 2.35, 1.55),
        (height * 0.50, 7, 2.10, 1.45),
        (height * 0.64, 6, 1.75, 1.25),
        (height * 0.78, 5, 1.35, 1.00),
        (height * 0.90, 4, 0.90, 0.72),
    ]
    for t_idx, (tz, count, blen, bwid) in enumerate(tiers):
        ang_off = t_idx * 0.55 + variant * 0.4
        for b in range(count):
            ang = ang_off + (b / count) * math.tau + rng.uniform(-0.18, 0.18)
            dir_v = Vector((math.cos(ang), math.sin(ang), -0.18 + t_idx * 0.05)).normalized()
            orig = Vector((math.cos(ang) * 0.10, math.sin(ang) * 0.10, tz + rng.uniform(-0.12, 0.12)))
            uv_box = UV_FOL_PINE_A if (b + t_idx) % 2 == 0 else UV_FOL_PINE_B
            add_pine_bough_card(bm, uv, orig, dir_v, blen * rng.uniform(0.92, 1.08), bwid,
                                droop=0.28 - t_idx * 0.03, roll=rng.uniform(-0.35, 0.35),
                                mat_idx=1, uv_box=uv_box)
            # Crossed tilted sub-card on lower tiers for rich 3D volume from below/above
            if t_idx < 3 and b % 2 == 0:
                add_pine_bough_card(bm, uv, orig + Vector((0, 0, 0.14)), dir_v, blen * 0.80, bwid * 0.85,
                                    droop=0.18, roll=0.65, mat_idx=1, uv_box=UV_FOL_PINE_B)

    # Crown apex crossed cards
    for r in (0.0, 1.57):
        add_pine_bough_card(bm, uv, Vector((0, 0, height * 0.92)), Vector((0.05, 0.0, 1.0)),
                            1.35, 0.85, droop=0.04, roll=r, mat_idx=1, uv_box=UV_FOL_PINE_A)

    def ao(co, n):
        # Darken roots & inner crown underside
        g = max(0.33, min(1.0, 0.33 + 0.67 * (co.z / 1.4)))
        if co.z > height * 0.32 and (co.x ** 2 + co.y ** 2) < 0.8:
            g *= 0.72
        return (g, g, g, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh(name, bm, mats, col, location=location)


def build_pine_far_lod(name, mats, col, location, height=10.5, radius_base=0.34):
    """Lightweight far LOD (~48 tris) for distant forest chunks: 5-sided trunk + 3 crossed needle cards."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    segs = 5
    z_steps = [0.0, height * 0.45, height]
    r_steps = [radius_base, radius_base * 0.52, 0.05]
    umin, vmin, umax, vmax = UV_WOOD_BARK
    du = umax - umin
    dv = vmax - vmin

    rings = []
    for k, (z, r) in enumerate(zip(z_steps, r_steps)):
        ring = []
        for i in range(segs):
            ang = (i / segs) * math.tau
            ring.append(bm.verts.new(Vector((math.cos(ang) * r, math.sin(ang) * r, z))))
        rings.append(ring)

    for k in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            f.material_index = 0
            f.loops[0][uv].uv = (umin + (i / segs) * du, vmin + (k / 2.0) * dv)
            f.loops[1][uv].uv = (umin + ((i + 1) / segs) * du, vmin + (k / 2.0) * dv)
            f.loops[2][uv].uv = (umin + ((i + 1) / segs) * du, vmin + ((k + 1) / 2.0) * dv)
            f.loops[3][uv].uv = (umin + (i / segs) * du, vmin + ((k + 1) / 2.0) * dv)

    # 3 vertical crossed pine needle cards spanning the crown (material_index = 1)
    u0, v0, u1, v1 = UV_FOL_PINE_A
    crown_z0 = height * 0.30
    crown_z1 = height * 1.02
    for idx in range(3):
        ang = idx * (math.pi / 3.0)
        dx = math.cos(ang) * 2.15
        dy = math.sin(ang) * 2.15
        v_bl = bm.verts.new(Vector((-dx, -dy, crown_z0)))
        v_br = bm.verts.new(Vector((dx, dy, crown_z0)))
        v_tr = bm.verts.new(Vector((dx * 0.48, dy * 0.48, crown_z1)))
        v_tl = bm.verts.new(Vector((-dx * 0.48, -dy * 0.48, crown_z1)))
        fc = bm.faces.new((v_bl, v_br, v_tr, v_tl))
        fc.material_index = 1
        fc.loops[0][uv].uv = (u0, v0)
        fc.loops[1][uv].uv = (u1, v0)
        fc.loops[2][uv].uv = (u1, v1)
        fc.loops[3][uv].uv = (u0, v1)

    apply_ao_vertex_colors(bm, lambda co, n: (max(0.35, min(1.0, 0.35 + 0.65 * (co.z / 1.4))),) * 3 + (1.0,))
    return finalize_mesh(name, bm, mats, col, location=location)


def build_falling_tree_pair(mats, col, loc_stump, loc_trunk):
    # Stump (cut height = 0.85m)
    bm_s = bmesh.new()
    uv_s = bm_s.loops.layers.uv.new("UVMap")
    segs = 8
    z0, z1 = 0.0, 0.85
    r0, r1 = 0.42, 0.28
    ring0, ring1 = [], []
    for i in range(segs):
        a = (i / segs) * math.tau
        flare = 1.25 if i % 2 == 0 else 0.96
        ring0.append(bm_s.verts.new(Vector((math.cos(a) * r0 * flare, math.sin(a) * r0 * flare, z0))))
        # Slight axe wedge notch on +X side
        dz = -0.10 if (math.cos(a) > 0.35) else 0.0
        ring1.append(bm_s.verts.new(Vector((math.cos(a) * r1, math.sin(a) * r1, z1 + dz))))

    umin, vmin, umax, vmax = UV_WOOD_BARK
    du, dv = umax - umin, vmax - vmin
    for i in range(segs):
        j = (i + 1) % segs
        f = bm_s.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        f.material_index = 0
        f.loops[0][uv_s].uv = (umin + (i / segs) * du, vmin)
        f.loops[1][uv_s].uv = (umin + ((i + 1) / segs) * du, vmin)
        f.loops[2][uv_s].uv = (umin + ((i + 1) / segs) * du, vmax)
        f.loops[3][uv_s].uv = (umin + (i / segs) * du, vmax)
    f_cap = bm_s.faces.new(ring1)
    f_cap.material_index = 0
    map_ring_cap_uv(f_cap, uv_s, UV_WOOD_END, Vector((0, 0, z1)), r1)

    apply_ao_vertex_colors(bm_s, lambda co, n: (max(0.33, 0.33 + 0.67 * (co.z / 0.8)),) * 3 + (1.0,))
    stump_obj, _ = finalize_mesh("TREE_Pine_Stump", bm_s, mats, col, location=loc_stump)

    # Falling trunk (pivot at Z=0 cut face so rotating in Unity fells it cleanly!)
    bm_t = bmesh.new()
    uv_t = bm_t.loops.layers.uv.new("UVMap")
    h = 9.2
    z_steps = [0.0, 2.4, 5.2, 7.6, h]
    r_steps = [0.27, 0.21, 0.15, 0.09, 0.03]
    rings = []
    for k, (z, r) in enumerate(zip(z_steps, r_steps)):
        ring = []
        for i in range(segs):
            a = (i / segs) * math.tau
            ring.append(bm_t.verts.new(Vector((math.cos(a) * r, math.sin(a) * r, z))))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm_t.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            f.material_index = 0
            f.loops[0][uv_t].uv = (umin + (i / segs) * du, vmin)
            f.loops[1][uv_t].uv = (umin + ((i + 1) / segs) * du, vmin)
            f.loops[2][uv_t].uv = (umin + ((i + 1) / segs) * du, vmax)
            f.loops[3][uv_t].uv = (umin + (i / segs) * du, vmax)
    f_bot = bm_t.faces.new(list(reversed(rings[0])))
    f_bot.material_index = 0
    map_ring_cap_uv(f_bot, uv_t, UV_WOOD_END, Vector((0, 0, 0)), r_steps[0])

    for t_idx, (tz, count, blen, bwid) in enumerate([
        (2.8, 6, 2.0, 1.35), (4.6, 6, 1.75, 1.2), (6.4, 5, 1.4, 1.0), (8.0, 4, 0.95, 0.72)
    ]):
        for b in range(count):
            ang = t_idx * 0.6 + (b / count) * math.tau
            dir_v = Vector((math.cos(ang), math.sin(ang), -0.15)).normalized()
            add_pine_bough_card(bm_t, uv_t, Vector((0, 0, tz)), dir_v, blen, bwid,
                                droop=0.24, mat_idx=1, uv_box=UV_FOL_PINE_A if b % 2 == 0 else UV_FOL_PINE_B)
    add_pine_bough_card(bm_t, uv_t, Vector((0, 0, h - 0.6)), Vector((0.04, 0, 1)), 1.2, 0.75, droop=0.05, mat_idx=1)

    apply_ao_vertex_colors(bm_t, lambda co, n: (0.85, 0.85, 0.85, 1.0) if (co.x ** 2 + co.y ** 2) > 0.6 else (0.72, 0.72, 0.72, 1.0))
    trunk_obj, _ = finalize_mesh("TREE_Pine_FallingTrunk", bm_t, mats, col, location=loc_trunk)
    return stump_obj, trunk_obj


def build_log_220cm(mats, col, location):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    add_cylinder_log(bm, uv, (-1.1, 0, 0.15), (1.1, 0, 0.15), 0.15, 0.145, segs=8,
                     mat_side=0, mat_cap=0, uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END, cap_ends=True)
    apply_ao_vertex_colors(bm, lambda co, n: (max(0.38, min(1.0, 0.40 + 0.60 * (co.z / 0.28))),) * 3 + (1.0,))
    return finalize_mesh("PROP_Log_220cm", bm, mats, col, location=location)


def build_chopping_stump(mats, col, location):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 8
    r0, r1, h = 0.31, 0.24, 0.66
    ring0, ring1 = [], []
    for i in range(segs):
        a = (i / segs) * math.tau
        flare = 1.18 if i % 2 == 0 else 0.98
        ring0.append(bm.verts.new(Vector((math.cos(a) * r0 * flare, math.sin(a) * r0 * flare, 0.0))))
        ring1.append(bm.verts.new(Vector((math.cos(a) * r1, math.sin(a) * r1, h))))
    umin, vmin, umax, vmax = UV_WOOD_BARK
    du, dv = umax - umin, vmax - vmin
    for i in range(segs):
        j = (i + 1) % segs
        f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        f.material_index = 0
        f.loops[0][uv].uv = (umin + (i / segs) * du, vmin)
        f.loops[1][uv].uv = (umin + ((i + 1) / segs) * du, vmin)
        f.loops[2][uv].uv = (umin + ((i + 1) / segs) * du, vmax)
        f.loops[3][uv].uv = (umin + (i / segs) * du, vmax)
    f_top = bm.faces.new(ring1)
    f_top.material_index = 0
    map_ring_cap_uv(f_top, uv, UV_WOOD_END, Vector((0, 0, h)), r1)
    apply_ao_vertex_colors(bm, lambda co, n: (max(0.33, min(1.0, 0.33 + 0.67 * (co.z / 0.55))),) * 3 + (1.0,))
    return finalize_mesh("PROP_ChoppingStump", bm, mats, col, location=location)


def build_log_stack(mats, col, location):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    r = 0.13
    rows = [(0, r, [-0.28, 0.0, 0.28]), (1, r * 2.75, [-0.14, 0.14]), (2, r * 4.5, [0.0])]
    for _, z, xs in rows:
        for x in xs:
            add_cylinder_log(bm, uv, (x, -1.05, z), (x, 1.05, z), r, r * 0.96, segs=6,
                             mat_side=0, mat_cap=0, uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END, cap_ends=True)
    apply_ao_vertex_colors(bm, lambda co, n: (max(0.35, min(1.0, 0.35 + 0.65 * (co.z / 0.65))),) * 3 + (1.0,))
    return finalize_mesh("PROP_LogStack", bm, mats, col, location=location)


def build_ranger_cabin(mats, col, location):
    """Build BLD_RangerCabin (<= 2,500 tris) with notched log walls, stone chimney, roof rafters, porch, and glowing window."""
    # Materials order: [0: M_Wood_Trim, 1: M_Props_Metal_Stone, 2: M_Window_Emissive]
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    w_half, d_half = 2.45, 2.05
    wall_h = 2.25
    ridge_z = 3.95
    log_r = 0.14

    # 1. Stone foundation plinth (subtle dark stone base under log walls)
    add_box(bm, uv, (0, 0, 0.12), (w_half * 2 + 0.18, d_half * 2 + 0.18, 0.24), mat_idx=1, uv_box=UV_PROP_STONE)

    # 2. Interior dark floor & back shell so doorway/window never look hollow
    add_box(bm, uv, (0, 0, 0.26), (w_half * 2 - 0.12, d_half * 2 - 0.12, 0.06), mat_idx=0, uv_box=UV_WOOD_PLANK)

    # 3. Horizontal log courses (7 courses, 6-sided logs with notched protruding ends!)
    # Front wall is -Y, Back is +Y, Left is -X, Right is +X
    courses = 7
    z_start = 0.35
    dz = (wall_h - z_start) / (courses - 0.5)
    overhang = 0.26

    for c in range(courses):
        zc = z_start + c * dz
        # Back (+Y) full log
        add_cylinder_log(bm, uv, (-w_half - overhang, d_half, zc), (w_half + overhang, d_half, zc),
                         log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
        # Left (-X) and Right (+X) logs (interleaved half-step height like true notched log cabin)
        zc_side = zc + dz * 0.45
        add_cylinder_log(bm, uv, (-w_half, -d_half - overhang, zc_side), (-w_half, d_half + overhang, zc_side),
                         log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
        add_cylinder_log(bm, uv, (w_half, -d_half - overhang, zc_side), (w_half, d_half + overhang, zc_side),
                         log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)

        # Front (-Y) wall: doorway gap x in [-1.55, -0.55] up to c=5, window gap x in [0.45, 1.35] for c in (3, 4)
        if c <= 5:
            # Left corner stub to door
            add_cylinder_log(bm, uv, (-w_half - overhang, -d_half, zc), (-1.55, -d_half, zc),
                             log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
            if c in (3, 4):
                # Center pier between door and window
                add_cylinder_log(bm, uv, (-0.55, -d_half, zc), (0.45, -d_half, zc),
                                 log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
                # Right of window to corner
                add_cylinder_log(bm, uv, (1.35, -d_half, zc), (w_half + overhang, -d_half, zc),
                                 log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
            else:
                add_cylinder_log(bm, uv, (-0.55, -d_half, zc), (w_half + overhang, -d_half, zc),
                                 log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
        else:
            # Full lintel log over door & window
            add_cylinder_log(bm, uv, (-w_half - overhang, -d_half, zc), (w_half + overhang, -d_half, zc),
                             log_r, log_r, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)

    # 4. Gable triangles (front -Y and back +Y) — flush with roof midplane
    for y_g, flip in [(-d_half, False), (d_half, True)]:
        v0 = bm.verts.new((-w_half - 0.12, y_g, wall_h - 0.25))
        v1 = bm.verts.new((w_half + 0.12, y_g, wall_h - 0.25))
        v2 = bm.verts.new((0.0, y_g, ridge_z + 0.02))
        f = bm.faces.new((v0, v1, v2) if not flip else (v1, v0, v2))
        f.material_index = 0
        map_face_uv(f, uv, UV_WOOD_PLANK, u_proj="z_up")

    # 5. Pitched Plank Roof (built directly from eave-to-ridge beam slabs + rafter tails)
    eave_x = w_half + 0.62
    eave_z = wall_h - 0.34
    roof_len = d_half * 2 + 1.25
    # Left slope: from (-eave_x, 0, eave_z) to (0.04, 0, ridge_z + 0.05)
    add_beam(bm, uv, (-eave_x, 0.0, eave_z), (0.04, 0.0, ridge_z + 0.05),
             roof_len, 0.14, mat_idx=0, uv_box=UV_WOOD_PLANK)
    # Right slope: from (eave_x, 0, eave_z) to (-0.04, 0, ridge_z + 0.05)
    add_beam(bm, uv, (eave_x, 0.0, eave_z), (-0.04, 0.0, ridge_z + 0.05),
             roof_len, 0.14, mat_idx=0, uv_box=UV_WOOD_PLANK)
    # Exposed rafter tails along left & right eaves (Gothic 3 timber detail)
    for ry in (-1.6, -0.55, 0.55, 1.6):
        add_beam(bm, uv, (-eave_x + 0.06, ry, eave_z - 0.05), (-w_half + 0.1, ry, wall_h - 0.08),
                 0.09, 0.09, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
        add_beam(bm, uv, (eave_x - 0.06, ry, eave_z - 0.05), (w_half - 0.1, ry, wall_h - 0.08),
                 0.09, 0.09, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
    # Ridge pole
    add_cylinder_log(bm, uv, (0, -d_half - 0.70, ridge_z + 0.09), (0, d_half + 0.70, ridge_z + 0.09),
                     0.11, 0.11, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
    # Decorative Gothic/Valheim crossed bargeboard horns on front gable
    add_beam(bm, uv, (-eave_x, -d_half - 0.48, eave_z), (0.20, -d_half - 0.48, ridge_z + 0.28), 0.10, 0.10, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
    add_beam(bm, uv, (eave_x, -d_half - 0.48, eave_z), (-0.20, -d_half - 0.48, ridge_z + 0.28), 0.10, 0.10, mat_idx=0, uv_box=UV_WOOD_DARKLOG)

    # 6. Door frame & plank door (recessed slightly)
    add_beam(bm, uv, (-1.56, -d_half, 0.24), (-1.56, -d_half, 1.98), 0.10, 0.18, mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_beam(bm, uv, (-0.54, -d_half, 0.24), (-0.54, -d_half, 1.98), 0.10, 0.18, mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_box(bm, uv, (-1.05, -d_half + 0.04, 1.10), (0.94, 0.07, 1.72), mat_idx=0, uv_box=UV_WOOD_PLANK)
    # Iron hinges on door
    add_box(bm, uv, (-1.34, -d_half - 0.01, 1.55), (0.34, 0.03, 0.06), mat_idx=1, uv_box=UV_PROP_METAL)
    add_box(bm, uv, (-1.34, -d_half - 0.01, 0.68), (0.34, 0.03, 0.06), mat_idx=1, uv_box=UV_PROP_METAL)

    # 7. Glowing Window + Frame + Sill + Lantern Hook (Right of door, matching Image 1!)
    win_cx, win_cz = 0.90, 1.40
    # Frame
    add_box(bm, uv, (win_cx, -d_half - 0.06, win_cz - 0.42), (1.02, 0.14, 0.08), mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_box(bm, uv, (win_cx, -d_half - 0.04, win_cz + 0.42), (1.00, 0.12, 0.08), mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_box(bm, uv, (win_cx - 0.46, -d_half - 0.03, win_cz), (0.08, 0.12, 0.80), mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_box(bm, uv, (win_cx + 0.46, -d_half - 0.03, win_cz), (0.08, 0.12, 0.80), mat_idx=0, uv_box=UV_WOOD_PLANK)
    # Emissive Glass Pane (material_index = 2 -> M_Window_Emissive)
    add_box(bm, uv, (win_cx, -d_half + 0.02, win_cz), (0.84, 0.04, 0.76), mat_idx=2, uv_box=UV_PROP_GLASS)
    # Lantern timber bracket beside window
    add_beam(bm, uv, (1.65, -d_half - 0.05, 1.88), (1.65, -d_half - 0.45, 1.92), 0.07, 0.07, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
    add_beam(bm, uv, (1.65, -d_half - 0.05, 1.62), (1.65, -d_half - 0.34, 1.90), 0.06, 0.06, mat_idx=0, uv_box=UV_WOOD_DARKLOG)

    # 8. Stone Chimney (Right wall +X, rising past roof!)
    ch_x, ch_y = w_half + 0.18, 0.45
    add_box(bm, uv, (ch_x, ch_y, 1.05), (0.82, 0.95, 2.10), mat_idx=1, uv_box=UV_PROP_STONE)
    add_box(bm, uv, (ch_x - 0.06, ch_y, 3.05), (0.58, 0.64, 1.95), mat_idx=1, uv_box=UV_PROP_STONE)
    add_box(bm, uv, (ch_x - 0.06, ch_y, 4.10), (0.72, 0.78, 0.16), mat_idx=1, uv_box=UV_PROP_STONE)

    # 9. Porch log step
    add_box(bm, uv, (-1.05, -d_half - 0.35, 0.12), (1.35, 0.65, 0.24), mat_idx=0, uv_box=UV_WOOD_PLANK)

    def ao(co, n):
        # Ground AO + under-eave shadow + corner log notch darkening
        g = max(0.34, min(1.0, 0.36 + 0.64 * (co.z / 1.1)))
        if co.z > 1.8 and co.z < 2.55 and abs(n.z) < 0.4:
            g *= 0.62  # under roof eaves
        if abs(co.x) > w_half - 0.25 and abs(co.y) > d_half - 0.25:
            g *= 0.78  # corner joints
        return (g, g, g, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh("BLD_RangerCabin", bm, mats, col, location=location)


def build_palisade_section(mats, col, location):
    """2.5m modular palisade section matching ArchitectBuilder 2.5m grid with Gothic 3 stakes & rails."""
    rng = random.Random(42)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    count = 9
    width = 2.5
    spacing = width / count
    for i in range(count):
        cx = -width * 0.5 + spacing * (i + 0.5)
        h = rng.uniform(2.25, 2.65)
        r = rng.uniform(0.112, 0.135)
        tilt_x = rng.uniform(-0.04, 0.04)
        tilt_y = rng.uniform(-0.045, 0.045)
        # Main stake shaft
        add_cylinder_log(bm, uv, (cx, 0, -0.05), (cx + tilt_x, tilt_y, h - 0.34),
                         r, r * 0.92, segs=6, mat_side=0, mat_cap=0,
                         uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END, cap_ends=False)
        # Sharpened conical tip
        add_cylinder_log(bm, uv, (cx + tilt_x, tilt_y, h - 0.34), (cx + tilt_x * 1.2, tilt_y * 1.2, h),
                         r * 0.92, 0.015, segs=6, mat_side=0, mat_cap=0,
                         uv_side=UV_WOOD_PLANK, uv_end=UV_WOOD_END, cap_ends=True)

    # Two horizontal binder rails + diagonal brace (Gothic 3 palisade feel)
    for rz in (0.72, 1.65):
        add_beam(bm, uv, (-width * 0.5, 0.13, rz), (width * 0.5, 0.13, rz), 0.11, 0.09, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
    add_beam(bm, uv, (-width * 0.42, 0.14, 0.72), (width * 0.42, 0.14, 1.65), 0.08, 0.07, mat_idx=0, uv_box=UV_WOOD_PLANK)

    def ao(co, n):
        g = max(0.33, min(1.0, 0.33 + 0.67 * (co.z / 0.9)))
        if co.y > 0.05:
            g *= 0.80  # inner face darker
        return (g, g, g, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh("BLD_Palisade_3m", bm, mats, col, location=location)


def build_palisade_gate(mats, col, location):
    """3.0m double gate frame + 2 pivoted hinged leaves (BLD_Gate_Leaf_L / R)."""
    # Frame
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    post_x = 1.32
    add_cylinder_log(bm, uv, (-post_x, 0, -0.05), (-post_x, 0, 2.75), 0.18, 0.16, segs=6,
                     mat_side=0, mat_cap=0, uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END)
    add_cylinder_log(bm, uv, (post_x, 0, -0.05), (post_x, 0, 2.75), 0.18, 0.16, segs=6,
                     mat_side=0, mat_cap=0, uv_side=UV_WOOD_BARK, uv_end=UV_WOOD_END)
    # Heavy overhead lintel beam
    add_cylinder_log(bm, uv, (-1.68, 0, 2.58), (1.68, 0, 2.58), 0.17, 0.17, segs=6,
                     mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)
    apply_ao_vertex_colors(bm, lambda co, n: (max(0.33, min(1.0, 0.33 + 0.67 * (co.z / 1.0))),) * 3 + (1.0,))
    frame_obj, _ = finalize_mesh("BLD_Palisade_GateFrame", bm, mats, col, location=location)

    # Hinged leaves (origin at hinge post edge so rotating Z opens cleanly)
    leaves = []
    for side, name, hx in [(-1, "BLD_Gate_Leaf_L", -1.16), (1, "BLD_Gate_Leaf_R", 1.16)]:
        bm_l = bmesh.new()
        uv_l = bm_l.loops.layers.uv.new("UVMap")
        leaf_w = 1.14
        sign = -side  # +1 for Left leaf (grows +X), -1 for Right leaf (grows -X)
        # 5 vertical planks
        pw = leaf_w / 5.0
        for p in range(5):
            px = sign * (pw * (p + 0.5))
            ph = 1.92 + (0.08 if p % 2 == 0 else 0.0)
            add_box(bm_l, uv_l, (px, 0, ph * 0.5), (pw * 0.92, 0.07, ph), mat_idx=0, uv_box=UV_WOOD_PLANK)
        # Cross rails + diagonal brace
        add_beam(bm_l, uv_l, (0, 0.05, 0.42), (sign * leaf_w, 0.05, 0.42), 0.10, 0.06, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
        add_beam(bm_l, uv_l, (0, 0.05, 1.52), (sign * leaf_w, 0.05, 1.52), 0.10, 0.06, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
        add_beam(bm_l, uv_l, (sign * 0.08, 0.05, 0.44), (sign * (leaf_w - 0.08), 0.05, 1.50), 0.09, 0.06, mat_idx=0, uv_box=UV_WOOD_DARKLOG)
        # Iron hinge straps (mat_idx=1)
        add_box(bm_l, uv_l, (sign * 0.25, -0.045, 0.42), (0.48, 0.025, 0.06), mat_idx=1, uv_box=UV_PROP_METAL)
        add_box(bm_l, uv_l, (sign * 0.25, -0.045, 1.52), (0.48, 0.025, 0.06), mat_idx=1, uv_box=UV_PROP_METAL)

        apply_ao_vertex_colors(bm_l, lambda co, n: (max(0.35, min(1.0, 0.35 + 0.65 * (co.z / 0.8))),) * 3 + (1.0,))
        leaf_obj, _ = finalize_mesh(name, bm_l, mats, col, location=(location[0] + hx, location[1], location[2]))
        leaf_obj.parent = frame_obj
        leaf_obj.matrix_parent_inverse = frame_obj.matrix_world.inverted()
        leaves.append(leaf_obj)
    return frame_obj, leaves


def build_watchtower(mats, col, location):
    """Build BLD_Watchtower matching Unity Watchtower.prefab (4.85m deck, ladder on +Y/+Z)."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    bot_r, top_r = 1.45, 1.22
    plat_z, roof_eave_z, ridge_z = 4.82, 6.55, 7.25

    corners_b = [(-bot_r, -bot_r), (bot_r, -bot_r), (bot_r, bot_r), (-bot_r, bot_r)]
    corners_t = [(-top_r, -top_r), (top_r, -top_r), (top_r, top_r), (-top_r, top_r)]

    # 4 corner posts (4-sided timbers)
    for (bx, by), (tx, ty) in zip(corners_b, corners_t):
        add_beam(bm, uv, (bx, by, -0.05), (tx, ty, roof_eave_z), 0.18, 0.18, mat_idx=0, uv_box=UV_WOOD_DARKLOG)

    # Two tiers of diagonal X-braces
    for tier_z0, tier_z1 in [(0.20, 2.35), (2.45, plat_z - 0.18)]:
        t0_f = tier_z0 / roof_eave_z
        t1_f = tier_z1 / roof_eave_z
        for i0, i1 in [(0, 1), (1, 2), (3, 0)]:
            p00 = (corners_b[i0][0] * (1 - t0_f) + corners_t[i0][0] * t0_f,
                   corners_b[i0][1] * (1 - t0_f) + corners_t[i0][1] * t0_f, tier_z0)
            p10 = (corners_b[i1][0] * (1 - t0_f) + corners_t[i1][0] * t0_f,
                   corners_b[i1][1] * (1 - t0_f) + corners_t[i1][1] * t0_f, tier_z0)
            p01 = (corners_b[i0][0] * (1 - t1_f) + corners_t[i0][0] * t1_f,
                   corners_b[i0][1] * (1 - t1_f) + corners_t[i0][1] * t1_f, tier_z1)
            p11 = (corners_b[i1][0] * (1 - t1_f) + corners_t[i1][0] * t1_f,
                   corners_b[i1][1] * (1 - t1_f) + corners_t[i1][1] * t1_f, tier_z1)
            add_beam(bm, uv, p00, p11, 0.10, 0.10, mat_idx=0, uv_box=UV_WOOD_PLANK)
            add_beam(bm, uv, p10, p01, 0.10, 0.10, mat_idx=0, uv_box=UV_WOOD_PLANK)

    # Platform floor deck
    add_box(bm, uv, (0, 0, plat_z), (top_r * 2 + 0.45, top_r * 2 + 0.45, 0.16), mat_idx=0, uv_box=UV_WOOD_PLANK)

    # Parapet rails (gap on +Y center for ladder entry)
    for pz in (plat_z + 0.48, plat_z + 0.92):
        add_beam(bm, uv, (-top_r, -top_r, pz), (top_r, -top_r, pz), 0.15, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)
        add_beam(bm, uv, (-top_r, -top_r, pz), (-top_r, top_r, pz), 0.15, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)
        add_beam(bm, uv, (top_r, -top_r, pz), (top_r, top_r, pz), 0.15, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)
        add_beam(bm, uv, (-top_r, top_r, pz), (-0.42, top_r, pz), 0.15, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)
        add_beam(bm, uv, (0.42, top_r, pz), (top_r, top_r, pz), 0.15, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)

    # Ladder centered on +Y (matches Unity +Z ladderBottomLocal=(0,0.05,1.8) -> ladderTopLocal=(0,4.96,1.1))
    bot_y, top_y = 1.80, 1.15
    for sx in (-0.26, 0.26):
        add_beam(bm, uv, (sx, bot_y, 0.0), (sx, top_y, plat_z + 0.14), 0.08, 0.08, mat_idx=0, uv_box=UV_WOOD_PLANK)
    for r in range(12):
        t = (r + 0.6) / 12.2
        ry = bot_y * (1 - t) + top_y * t
        rz = t * (plat_z + 0.06)
        add_beam(bm, uv, (-0.26, ry, rz), (0.26, ry, rz), 0.06, 0.06, mat_idx=0, uv_box=UV_WOOD_PLANK)

    # Roof pitched slabs
    eave_x = top_r + 0.42
    add_beam(bm, uv, (-eave_x, 0.0, roof_eave_z - 0.08), (0.04, 0.0, ridge_z + 0.04),
             top_r * 2 + 0.85, 0.10, mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_beam(bm, uv, (eave_x, 0.0, roof_eave_z - 0.08), (-0.04, 0.0, ridge_z + 0.04),
             top_r * 2 + 0.85, 0.10, mat_idx=0, uv_box=UV_WOOD_PLANK)
    add_cylinder_log(bm, uv, (0, -top_r - 0.45, ridge_z + 0.06), (0, top_r + 0.45, ridge_z + 0.06),
                     0.09, 0.09, segs=6, mat_side=0, mat_cap=0, uv_side=UV_WOOD_DARKLOG, uv_end=UV_WOOD_END)

    def ao(co, n):
        g = max(0.34, min(1.0, 0.35 + 0.65 * (co.z / 1.6)))
        if plat_z - 0.35 < co.z < plat_z - 0.02:
            g *= 0.65
        if roof_eave_z - 0.3 < co.z < roof_eave_z + 0.05 and abs(n.z) < 0.5:
            g *= 0.70
        return (g, g, g, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh("BLD_Watchtower", bm, mats, col, location=location)


def build_forged_axe(mats, col, location):
    """Build WPN_Axe strictly within 300-400 triangles, forged bearded iron head + curved ash handle."""
    # Materials: [0: M_Wood_Trim, 1: M_Props_Metal_Stone]
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # 1. Curved handle (10 segments along Z, 10 sides -> ~200 tris)
    segs = 10
    handle_pts = [
        (0.00, 0.00, 0.00, 0.026, 0.034),  # flared pommel base
        (0.00, 0.00, 0.05, 0.021, 0.027),
        (0.00, -0.008, 0.12, 0.019, 0.024),
        (0.00, -0.014, 0.22, 0.018, 0.023),
        (0.00, -0.012, 0.34, 0.018, 0.023),
        (0.00, -0.004, 0.46, 0.020, 0.025),
        (0.00, 0.012, 0.56, 0.022, 0.028),
        (0.00, 0.022, 0.65, 0.023, 0.031),
        (0.00, 0.024, 0.70, 0.021, 0.029),
        (0.00, 0.024, 0.72, 0.019, 0.026),
    ]
    umin, vmin, umax, vmax = UV_WOOD_PLANK
    du, dv = umax - umin, vmax - vmin
    rings = []
    for k, (hx, hy, hz, rx, ry) in enumerate(handle_pts):
        ring = []
        for i in range(segs):
            a = (i / segs) * math.tau
            ring.append(bm.verts.new(Vector((hx + math.cos(a) * rx, hy + math.sin(a) * ry, hz))))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
            f.material_index = 0
            f.loops[0][uv].uv = (umin + (i / segs) * du, vmin + (k / 9.0) * dv)
            f.loops[1][uv].uv = (umin + ((i + 1) / segs) * du, vmin + (k / 9.0) * dv)
            f.loops[2][uv].uv = (umin + ((i + 1) / segs) * du, vmin + ((k + 1) / 9.0) * dv)
            f.loops[3][uv].uv = (umin + (i / segs) * du, vmin + ((k + 1) / 9.0) * dv)
    f_bot = bm.faces.new(list(reversed(rings[0])))
    f_bot.material_index = 0
    map_ring_cap_uv(f_bot, uv, UV_WOOD_END, Vector((0, 0, 0)), 0.03)
    f_top = bm.faces.new(rings[-1])
    f_top.material_index = 0
    map_ring_cap_uv(f_top, uv, UV_WOOD_END, Vector((0, 0.024, 0.72)), 0.026)

    # 2. Forged Bearded Axe Head (socket + flared cheeks + sharp bevel edge)
    # 8-point cross-section stations along Y -> ~130 tris (total axe ~330 tris!)
    stations = [
        (-0.028, 0.029, 0.570, 0.672),  # heavy hammer poll
        (0.012,  0.032, 0.566, 0.674),  # eye around shaft
        (0.055,  0.022, 0.560, 0.668),  # neck pinch
        (0.105,  0.017, 0.518, 0.684),  # bearded flare
        (0.148,  0.010, 0.492, 0.696),  # bevel shoulder
        (0.178,  0.004, 0.482, 0.704),  # primary grind
        (0.192,  0.001, 0.478, 0.708),  # sharp curved edge
    ]
    m_umin, m_vmin, m_umax, m_vmax = UV_PROP_METAL
    m_du, m_dv = m_umax - m_umin, m_vmax - m_vmin

    h_rings = []
    for k, (sy, tx, zb, zt) in enumerate(stations):
        zc = 0.5 * (zb + zt)
        zh = 0.32 * (zt - zb)
        pts = [
            (-tx, sy, zb),
            (tx, sy, zb),
            (tx * 1.08, sy, zc - zh * 0.5),
            (tx * 1.08, sy, zc + zh * 0.5),
            (tx, sy, zt),
            (-tx, sy, zt),
            (-tx * 1.08, sy, zc + zh * 0.5),
            (-tx * 1.08, sy, zc - zh * 0.5),
        ]
        h_rings.append([bm.verts.new(Vector(p)) for p in pts])

    for k in range(len(h_rings) - 1):
        v_uv0 = m_vmin + (k / (len(h_rings) - 1)) * m_dv
        v_uv1 = m_vmin + ((k + 1) / (len(h_rings) - 1)) * m_dv
        for i in range(8):
            j = (i + 1) % 8
            f = bm.faces.new((h_rings[k][i], h_rings[k][j], h_rings[k + 1][j], h_rings[k + 1][i]))
            f.material_index = 1
            f.loops[0][uv].uv = (m_umin + (i / 8.0) * m_du, v_uv0)
            f.loops[1][uv].uv = (m_umin + ((i + 1) / 8.0) * m_du, v_uv0)
            f.loops[2][uv].uv = (m_umin + ((i + 1) / 8.0) * m_du, v_uv1)
            f.loops[3][uv].uv = (m_umin + (i / 8.0) * m_du, v_uv1)

    f_poll = bm.faces.new(list(reversed(h_rings[0])))
    f_poll.material_index = 1
    map_face_uv(f_poll, uv, (m_umin, m_vmin, m_umax, m_vmin + 0.4 * m_dv))
    f_edge = bm.faces.new(h_rings[-1])
    f_edge.material_index = 1
    map_face_uv(f_edge, uv, (m_umin, m_vmax - 0.15 * m_dv, m_umax, m_vmax))

    def ao(co, n):
        if 0.14 < co.z < 0.34:
            return (0.86, 0.86, 0.86, 1.0)
        if 0.54 < co.z < 0.68 and co.y < 0.06:
            return (0.80, 0.80, 0.80, 1.0)
        return (1.0, 1.0, 1.0, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh("WPN_Axe", bm, mats, col, location=location)


def build_fps_right_arm(mats, col, location):
    """Build FPS_RightArm: rolled canvas sleeve + fingerless leather glove + faceted fingers gripping axe."""
    # Materials: [0: M_Props_Metal_Stone]
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Forearm sleeve built perpendicular to forearm direction (from elbow to wrist)
    segs = 8
    elbow = Vector((0.18, -0.46, -0.05))
    wrist = Vector((0.022, -0.032, 0.195))
    axis = (wrist - elbow).normalized()
    ref = Vector((0, 0, 1))
    right_v = axis.cross(ref).normalized()
    up_v = right_v.cross(axis).normalized()

    stations = [
        (0.00, 0.085),
        (0.38, 0.078),
        (0.76, 0.072),
        (0.84, 0.084),  # rolled canvas cuff rim
        (0.92, 0.074),
        (1.00, 0.048),  # wrist tucked cleanly inside glove palm
    ]
    c_umin, c_vmin, c_umax, c_vmax = UV_PROP_CANVAS
    c_du, c_dv = c_umax - c_umin, c_vmax - c_vmin
    s_rings = []
    for t, sr in stations:
        center = elbow.lerp(wrist, t)
        ring = []
        for i in range(segs):
            a = (i / segs) * math.tau
            p = center + right_v * (math.cos(a) * sr) + up_v * (math.sin(a) * sr * 0.92)
            ring.append(bm.verts.new(p))
        s_rings.append(ring)

    for k in range(len(s_rings) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((s_rings[k][i], s_rings[k][j], s_rings[k + 1][j], s_rings[k + 1][i]))
            f.material_index = 0
            f.loops[0][uv].uv = (c_umin + (i / segs) * c_du, c_vmin + (k / 5.0) * c_dv)
            f.loops[1][uv].uv = (c_umin + ((i + 1) / segs) * c_du, c_vmin + (k / 5.0) * c_dv)
            f.loops[2][uv].uv = (c_umin + ((i + 1) / segs) * c_du, c_vmin + ((k + 1) / 5.0) * c_dv)
            f.loops[3][uv].uv = (c_umin + (i / segs) * c_du, c_vmin + ((k + 1) / 5.0) * c_dv)
    f_cap0 = bm.faces.new(list(reversed(s_rings[0])))
    f_cap0.material_index = 0
    map_face_uv(f_cap0, uv, UV_PROP_CANVAS)
    f_cap1 = bm.faces.new(s_rings[-1])
    f_cap1.material_index = 0
    map_face_uv(f_cap1, uv, UV_PROP_LEATHER)

    # Palm in fingerless leather glove wrapping tightly around grip (0.0, -0.01, 0.21)
    add_box(bm, uv, (0.018, -0.012, 0.215), (0.056, 0.078, 0.105), mat_idx=0, uv_box=UV_PROP_LEATHER, rot_euler=(0.12, 0.0, 0.0))

    # 4 wrapped fingers + thumb (skin tint via vertex color)
    finger_faces = []
    for fi in range(4):
        fz = 0.170 + fi * 0.026
        finger_faces += add_box(bm, uv, (-0.012, 0.014, fz), (0.038, 0.044, 0.021), mat_idx=0, uv_box=UV_PROP_CANVAS, rot_euler=(0, 0, 0.12))
    finger_faces += add_box(bm, uv, (0.014, 0.028, 0.275), (0.034, 0.032, 0.048), mat_idx=0, uv_box=UV_PROP_CANVAS, rot_euler=(-0.50, 0.30, 0))

    skin_set = set(finger_faces)
    color_layer = bm.loops.layers.color.new("Col")
    bm.normal_update()
    for face in bm.faces:
        is_skin = face in skin_set
        for loop in face.loops:
            if is_skin:
                loop[color_layer] = (1.0, 0.72, 0.56, 1.0)
            else:
                g = 0.62 if loop.vert.co.y < -0.22 else 0.94
                loop[color_layer] = (g, g, g, 1.0)

    return finalize_mesh("FPS_RightArm", bm, mats, col, location=location)


def build_lantern(mats, col, location):
    """Build PROP_Lantern: iron frame + glowing amber glass core + hanging ring."""
    # Materials: [0: M_Props_Metal_Stone, 1: M_Window_Emissive]
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Base reservoir
    add_cylinder_log(bm, uv, (0, 0, 0.0), (0, 0, 0.07), 0.095, 0.085, segs=8,
                     mat_side=0, mat_cap=0, uv_side=UV_PROP_METAL, uv_end=UV_PROP_METAL)
    # Glowing glass core
    add_cylinder_log(bm, uv, (0, 0, 0.07), (0, 0, 0.26), 0.068, 0.078, segs=8,
                     mat_side=1, mat_cap=1, uv_side=UV_PROP_GLASS, uv_end=UV_PROP_GLASS)
    # Conical hood cap
    add_cylinder_log(bm, uv, (0, 0, 0.26), (0, 0, 0.34), 0.11, 0.028, segs=8,
                     mat_side=0, mat_cap=0, uv_side=UV_PROP_METAL, uv_end=UV_PROP_METAL)
    # 4 vertical cage struts
    for i in range(4):
        a = (i / 4) * math.tau + 0.4
        px, py = math.cos(a) * 0.088, math.sin(a) * 0.088
        add_beam(bm, uv, (px, py, 0.05), (px * 0.95, py * 0.95, 0.27), 0.015, 0.015, mat_idx=0, uv_box=UV_PROP_METAL)
    # Top hanging loop
    add_beam(bm, uv, (-0.03, 0, 0.34), (-0.03, 0, 0.41), 0.012, 0.012, mat_idx=0, uv_box=UV_PROP_METAL)
    add_beam(bm, uv, (0.03, 0, 0.34), (0.03, 0, 0.41), 0.012, 0.012, mat_idx=0, uv_box=UV_PROP_METAL)
    add_beam(bm, uv, (-0.03, 0, 0.41), (0.03, 0, 0.41), 0.012, 0.012, mat_idx=0, uv_box=UV_PROP_METAL)

    apply_ao_vertex_colors(bm, lambda co, n: (0.75 if co.z < 0.08 else 1.0,) * 3 + (1.0,))
    return finalize_mesh("PROP_Lantern", bm, mats, col, location=location)


def build_grass_tuft(mats, col, location):
    """Build FOL_Grass_01 using 3 intersecting curved 4-tri cards mapped to UV_FOL_GRASS."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    umin, vmin, umax, vmax = UV_FOL_GRASS
    uc = 0.5 * (umin + umax)

    for k in range(3):
        ang = (k / 3.0) * math.pi + 0.2
        dx, dy = math.cos(ang), math.sin(ang)
        nx, ny = -dy, dx
        w = 0.34
        h = 0.48 + (k % 2) * 0.08
        v_bl = bm.verts.new((-dx * w, -dy * w, 0.0))
        v_br = bm.verts.new((dx * w, dy * w, 0.0))
        v_ml = bm.verts.new((-dx * w * 0.8 + nx * 0.06, -dy * w * 0.8 + ny * 0.06, h * 0.55))
        v_mr = bm.verts.new((dx * w * 0.8 + nx * 0.06, dy * w * 0.8 + ny * 0.06, h * 0.55))
        v_top = bm.verts.new((nx * 0.14, ny * 0.14, h))

        f1 = bm.faces.new((v_bl, v_br, v_mr, v_ml))
        f1.material_index = 0
        f1.loops[0][uv].uv = (umin, vmin)
        f1.loops[1][uv].uv = (umax, vmin)
        f1.loops[2][uv].uv = (umax, vmin + 0.55 * (vmax - vmin))
        f1.loops[3][uv].uv = (umin, vmin + 0.55 * (vmax - vmin))

        f2 = bm.faces.new((v_ml, v_mr, v_top))
        f2.material_index = 0
        f2.loops[0][uv].uv = (umin, vmin + 0.55 * (vmax - vmin))
        f2.loops[1][uv].uv = (umax, vmin + 0.55 * (vmax - vmin))
        f2.loops[2][uv].uv = (uc, vmax)

    apply_ao_vertex_colors(bm, lambda co, n: (max(0.32, min(1.0, 0.32 + 0.68 * (co.z / 0.42))),) * 3 + (1.0,))
    return finalize_mesh("FOL_Grass_01", bm, mats, col, location=location)


def build_fern(mats, col, location):
    """Build FOL_Fern_01 using 5 arched 6-tri cutout fronds mapped to UV_FOL_FERN."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for k in range(5):
        ang = (k / 5.0) * math.tau + 0.3
        dir_v = Vector((math.cos(ang), math.sin(ang), 0.55 + (k % 2) * 0.18)).normalized()
        add_pine_bough_card(bm, uv, Vector((0, 0, 0.02)), dir_v, 0.72, 0.52,
                            droop=0.42, roll=0.0, mat_idx=0, uv_box=UV_FOL_FERN)
    apply_ao_vertex_colors(bm, lambda co, n: (max(0.35, min(1.0, 0.35 + 0.65 * (co.z / 0.38))),) * 3 + (1.0,))
    return finalize_mesh("FOL_Fern_01", bm, mats, col, location=location)


def build_cliff_rock(mats, col, location, name="ENV_CliffRock_01", seed=77, scale_xyz=(1.45, 1.15, 0.85)):
    """Build faceted Gothic 3 cliff rock/boulder with mossy upper tint & dark ground AO."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    rng = random.Random(seed)
    for v in bm.verts:
        noise = 0.76 + 0.42 * rng.random()
        # Terraced flat-ish top strata feel like Gothic 3 outcrops
        z_norm = (v.co.z + 0.60) * 0.68
        if z_norm > 0.75:
            z_norm = 0.75 + (z_norm - 0.75) * 0.35
        v.co.x *= scale_xyz[0] * noise
        v.co.y *= scale_xyz[1] * noise
        v.co.z = max(-0.18, z_norm * scale_xyz[2] * noise)
    for f in bm.faces:
        f.material_index = 0
        map_face_uv(f, uv, UV_TERR_ROCK)

    def ao(co, n):
        g = max(0.35, min(1.0, 0.35 + 0.65 * (co.z / max(scale_xyz[2], 0.4))))
        # Subtle mossy green tint on upward-facing rock surfaces (Gothic 3 look!)
        if n.z > 0.55 and co.z > 0.25:
            return (g * 0.76, g * 0.96, g * 0.64, 1.0)
        return (g, g, g, 1.0)

    apply_ao_vertex_colors(bm, ao)
    return finalize_mesh(name, bm, mats, col, location=location)


def build_terrain_patch(mats, col, location=(0, 0, 0)):
    """Build ENV_TerrainPatch (32m x 32m glade clearing with trail & gentle rim hills)."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    nx, ny = 24, 24
    size = 32.0
    grid = []
    for j in range(ny + 1):
        row = []
        y = -size * 0.5 + (j / ny) * size
        for i in range(nx + 1):
            x = -size * 0.5 + (i / nx) * size
            r = math.sqrt(x * x + y * y)
            # Flat clearing inside r < 8m, gentle hills outside
            hill = max(0.0, (r - 8.5) * 0.16) + 0.25 * math.sin(x * 0.35) * math.cos(y * 0.35) * min(1.0, r / 10.0)
            if abs(x) < 2.2 and y < -2.0:
                hill *= 0.15  # trail depression
            row.append(bm.verts.new(Vector((x, y, hill))))
        grid.append(row)

    for j in range(ny):
        for i in range(nx):
            v0, v1, v2, v3 = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
            f = bm.faces.new((v0, v1, v2, v3))
            f.material_index = 0
            cx = 0.25 * (v0.co.x + v1.co.x + v2.co.x + v3.co.x)
            cy = 0.25 * (v0.co.y + v1.co.y + v2.co.y + v3.co.y)
            # Pick tile: trail along center path, mud near log pile, moss elsewhere
            if abs(cx + 0.4) < 2.1 and cy < 3.5:
                box = UV_TERR_TRAIL
            elif cx < -3.5 and cy < 2.0:
                box = UV_TERR_MUD
            else:
                box = UV_TERR_MOSS
            umin, vmin, umax, vmax = box
            f.loops[0][uv].uv = (umin, vmin)
            f.loops[1][uv].uv = (umax, vmin)
            f.loops[2][uv].uv = (umax, vmax)
            f.loops[3][uv].uv = (umin, vmax)

    apply_ao_vertex_colors(bm, lambda co, n: (0.85, 0.85, 0.85, 1.0))
    return finalize_mesh("ENV_TerrainPatch", bm, mats, col, location=location)


# --- Assembly, Lighting & Render ---

def instance_asset(src_obj, col, loc, rot_z=0.0, scale=1.0, name_prefix="Inst"):
    obj = bpy.data.objects.new(f"{name_prefix}_{src_obj.name}", src_obj.data)
    obj.location = loc
    obj.rotation_euler = (0, 0, rot_z)
    obj.scale = (scale, scale, scale)
    col.objects.link(obj)
    for child in src_obj.children:
        c_inst = bpy.data.objects.new(f"{name_prefix}_{child.name}", child.data)
        c_inst.parent = obj
        c_inst.location = child.location
        c_inst.rotation_euler = child.rotation_euler
        col.objects.link(c_inst)
    return obj


def build_rigged_fps_arms_axe(axe_obj, arm_obj, col, location):
    """Build an armature with Idle, Walk, and Chop_Swing animations driving the FPS arm & axe."""
    arm_data = bpy.data.armatures.new("FPS_ArmsAxe_Armature")
    rig = bpy.data.objects.new("FPS_ArmsAxe_Rig", arm_data)
    rig.location = location
    col.objects.link(rig)

    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    b_root = arm_data.edit_bones.new("Root")
    b_root.head = (0.0, 0.0, 0.0)
    b_root.tail = (0.0, 0.15, 0.0)

    b_shoulder = arm_data.edit_bones.new("Shoulder_R")
    b_shoulder.head = (0.18, -0.46, -0.05)
    b_shoulder.tail = (0.09, -0.22, 0.08)
    b_shoulder.parent = b_root

    b_forearm = arm_data.edit_bones.new("Forearm_R")
    b_forearm.head = (0.09, -0.22, 0.08)
    b_forearm.tail = (0.02, -0.02, 0.20)
    b_forearm.parent = b_shoulder

    b_hand = arm_data.edit_bones.new("Hand_R")
    b_hand.head = (0.02, -0.02, 0.20)
    b_hand.tail = (0.00, 0.02, 0.32)
    b_hand.parent = b_forearm
    bpy.ops.object.mode_set(mode="OBJECT")

    # Duplicate meshes cleanly under the rig for animation export
    arm_clone = bpy.data.objects.new("Rig_FPS_RightArm", arm_obj.data.copy())
    axe_clone = bpy.data.objects.new("Rig_WPN_Axe", axe_obj.data.copy())
    col.objects.link(arm_clone)
    col.objects.link(axe_clone)

    for child, bone_name in [(arm_clone, "Hand_R"), (axe_clone, "Hand_R")]:
        child.parent = rig
        child.parent_type = "BONE"
        child.parent_bone = bone_name
        # Offset from bone tail back to bone local space
        child.matrix_parent_inverse = (rig.matrix_world @ rig.pose.bones[bone_name].matrix).inverted() @ rig.matrix_world

    # Create 3 animation actions: Idle, Walk, Chop_Swing
    rig.animation_data_create()

    def make_action(name, keyframes):
        act = bpy.data.actions.new(name=name)
        rig.animation_data.action = act
        for bone_name, frame, loc, rot_deg in keyframes:
            pb = rig.pose.bones[bone_name]
            pb.rotation_mode = "XYZ"
            pb.location = loc
            pb.rotation_euler = tuple(math.radians(a) for a in rot_deg)
            pb.keyframe_insert(data_path="location", frame=frame)
            pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        return act

    make_action("Idle", [
        ("Shoulder_R", 1, (0, 0, 0), (0, 0, 0)),
        ("Shoulder_R", 30, (0, 0, 0.006), (1.5, -1.0, 0.8)),
        ("Shoulder_R", 60, (0, 0, 0), (0, 0, 0)),
        ("Hand_R", 1, (0, 0, 0), (0, 0, 0)),
        ("Hand_R", 30, (0, 0, 0), (2.0, 0.0, -1.5)),
        ("Hand_R", 60, (0, 0, 0), (0, 0, 0)),
    ])
    make_action("Walk", [
        ("Shoulder_R", 1, (0, 0, 0), (-3, 0, 2)),
        ("Shoulder_R", 10, (0.012, 0.008, -0.010), (4, -3, -3)),
        ("Shoulder_R", 20, (0, 0, 0), (-3, 0, 2)),
        ("Hand_R", 1, (0, 0, 0), (2, -2, 3)),
        ("Hand_R", 10, (0, 0, 0), (-4, 3, -3)),
        ("Hand_R", 20, (0, 0, 0), (2, -2, 3)),
    ])
    act_chop = make_action("Chop_Swing", [
        ("Shoulder_R", 1, (0, 0, 0), (0, 0, 0)),
        ("Shoulder_R", 7, (0.05, -0.06, 0.08), (-28, 18, -22)),
        ("Shoulder_R", 13, (-0.04, 0.12, -0.09), (38, -24, 28)),
        ("Shoulder_R", 24, (0.01, 0.02, -0.02), (8, -6, 6)),
        ("Shoulder_R", 34, (0, 0, 0), (0, 0, 0)),
        ("Hand_R", 1, (0, 0, 0), (0, 0, 0)),
        ("Hand_R", 7, (0, 0, 0), (-22, 10, -15)),
        ("Hand_R", 13, (0, 0, 0), (34, -12, 18)),
        ("Hand_R", 24, (0, 0, 0), (6, -3, 4)),
        ("Hand_R", 34, (0, 0, 0), (0, 0, 0)),
    ])
    rig.animation_data.action = act_chop
    return rig


def export_unity_fbx_assets(export_list, rig_obj):
    """Export each modular mesh cleanly to Unity Assets/Art/CedarValley/Models/*.fbx."""
    os.makedirs(UNITY_MODELS_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")

    for obj in export_list:
        orig_loc = obj.location.copy()
        orig_rot = obj.rotation_euler.copy()
        orig_children_locs = [(c, c.location.copy()) for c in obj.children]

        # Move temporarily to world origin so Unity prefab root sits cleanly at (0,0,0)
        obj.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        for c in obj.children:
            c.select_set(True)
        bpy.context.view_layer.objects.active = obj

        fbx_path = os.path.join(UNITY_MODELS_DIR, f"{obj.name}.fbx")
        bpy.ops.export_scene.fbx(
            filepath=fbx_path,
            use_selection=True,
            apply_unit_scale=True,
            global_scale=1.0,
            apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z",
            axis_up="Y",
            bake_space_transform=True,
            object_types={"MESH"},
            use_mesh_modifiers=True,
            mesh_smooth_type="OFF",
            colors_type="SRGB",
            bake_anim=False,
        )
        obj.location = orig_loc
        obj.rotation_euler = orig_rot
        for c, cloc in orig_children_locs:
            c.location = cloc
        print(f"Exported FBX: {fbx_path}")

    # Export Rigged FPS Arms + Axe with animation clips
    if rig_obj is not None:
        orig_loc = rig_obj.location.copy()
        rig_obj.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        rig_obj.select_set(True)
        for c in rig_obj.children:
            c.select_set(True)
        bpy.context.view_layer.objects.active = rig_obj
        rig_fbx = os.path.join(UNITY_MODELS_DIR, "FPS_ArmsAxe.fbx")
        bpy.ops.export_scene.fbx(
            filepath=rig_fbx,
            use_selection=True,
            apply_unit_scale=True,
            global_scale=1.0,
            apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z",
            axis_up="Y",
            object_types={"ARMATURE", "MESH"},
            use_mesh_modifiers=True,
            colors_type="SRGB",
            bake_anim=True,
            bake_anim_use_all_actions=True,
            bake_anim_use_nla_strips=False,
            add_leaf_bones=False,
        )
        rig_obj.location = orig_loc
        print(f"Exported Animated FBX: {rig_fbx}")


def setup_atmosphere_and_lights(col):
    scene = bpy.context.scene
    # Render engine
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            pass

    # World: Cold slate blue sky -> muted grey-green horizon -> dark damp ground
    world = bpy.data.worlds.new("CedarValley_World")
    scene.world = world
    world.use_nodes = True
    wnt = world.node_tree
    wnt.nodes.clear()
    wout = wnt.nodes.new("ShaderNodeOutputWorld")
    bg = wnt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.045, 0.075, 0.11, 1.0)  # sRGB ~#3A4E61 linear
    bg.inputs["Strength"].default_value = 1.0
    wnt.links.new(bg.outputs["Background"], wout.inputs["Surface"])

    # Main Sunset Sun: Warm Amber (#FFB46E), low angle 20 deg
    sun_data = bpy.data.lights.new("Sunset_MainLight", type="SUN")
    sun_data.color = (1.0, 0.46, 0.16)  # linear warm amber
    sun_data.energy = 3.6
    sun_data.angle = math.radians(2.5)
    sun_obj = bpy.data.objects.new("Sunset_MainLight", sun_data)
    sun_obj.rotation_euler = (math.radians(70.0), 0.0, math.radians(-130.0))
    col.objects.link(sun_obj)

    # Subtle cool sky fill sun (no shadows)
    fill_data = bpy.data.lights.new("Sky_FillLight", type="SUN")
    fill_data.color = (0.28, 0.42, 0.62)
    fill_data.energy = 0.85
    fill_data.use_shadow = False
    fill_obj = bpy.data.objects.new("Sky_FillLight", fill_data)
    fill_obj.rotation_euler = (math.radians(35.0), 0.0, math.radians(45.0))
    col.objects.link(fill_obj)

    # Porch Lantern Point Light (#FF9929)
    pt_data = bpy.data.lights.new("Porch_LanternLight", type="POINT")
    pt_data.color = (1.0, 0.36, 0.03)
    pt_data.energy = 110.0
    pt_data.shadow_soft_size = 0.2
    pt_obj = bpy.data.objects.new("Porch_LanternLight", pt_data)
    pt_obj.location = (2.35, 2.28, 1.68)
    col.objects.link(pt_obj)

    # Color management ACES-like Filmic/AgX contrast
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720


def render_camera(name, loc, target, col, filename, lens=32.0):
    cam_data = bpy.data.cameras.new(name)
    cam_data.lens = lens
    cam_obj = bpy.data.objects.new(name, cam_data)
    cam_obj.location = loc
    direction = Vector(target) - Vector(loc)
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    col.objects.link(cam_obj)

    scene = bpy.context.scene
    scene.camera = cam_obj
    scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
    bpy.ops.render.render(write_still=True)
    return cam_obj


def main():
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    clear_scene()

    # Load 4 atlases
    img_wood = load_image("T_Wood_Trim")
    img_fol = load_image("T_Foliage_Cutout")
    img_prop = load_image("T_Props_Metal_Stone")
    img_terr = load_image("T_Terrain_Layers")

    # Create URP-matching materials (Simple Lit + Vertex Color AO)
    mat_wood = make_vertex_lit_material("M_Wood_Trim", img_wood, roughness=0.88)
    mat_fol = make_vertex_lit_material("M_Foliage_Cutout", img_fol, roughness=0.86, alpha_clip=True)
    mat_props = make_vertex_lit_material("M_Props_Metal_Stone", img_prop, roughness=0.68, metallic=0.15)
    mat_window = make_vertex_lit_material("M_Window_Emissive", img_prop, roughness=0.25, emission_strength=3.2)
    mat_terr = make_vertex_lit_material("M_Terrain_Preview", img_terr, roughness=0.94)

    # Collections
    col_assets = get_or_create_collection("01_StarterPack_Assets")
    col_diorama = get_or_create_collection("02_Glade_Preview")
    col_cams = get_or_create_collection("03_Lighting_And_Cameras")

    # --- Build all Starter Pack Assets in tidy Lineup (Y = -22m, spaced cleanly along X) ---
    ly = -22.0
    stats = {}

    p1, stats["TREE_Pine_01"] = build_pine_tree("TREE_Pine_01", [mat_wood, mat_fol], col_assets, (-16.0, ly, 0), height=11.0, radius_base=0.35, seed=11, variant=0)
    p2, stats["TREE_Pine_02"] = build_pine_tree("TREE_Pine_02", [mat_wood, mat_fol], col_assets, (-11.0, ly, 0), height=8.6, radius_base=0.28, seed=29, variant=1)
    p_far, stats["TREE_Pine_Far"] = build_pine_far_lod("TREE_Pine_Far", [mat_wood, mat_fol], col_assets, (-20.0, ly, 0), height=10.5, radius_base=0.34)
    stump, ftrunk = build_falling_tree_pair([mat_wood, mat_fol], col_assets, (-6.5, ly, 0), (-4.0, ly, 0))
    log220, _ = build_log_220cm([mat_wood], col_assets, (-1.0, ly, 0))
    chop, _ = build_chopping_stump([mat_wood], col_assets, (1.5, ly, 0))
    lstack, _ = build_log_stack([mat_wood], col_assets, (4.0, ly, 0))
    cabin, stats["BLD_RangerCabin"] = build_ranger_cabin([mat_wood, mat_props, mat_window], col_assets, (10.0, ly, 0))
    pal, _ = build_palisade_section([mat_wood], col_assets, (16.0, ly, 0))
    gate, _ = build_palisade_gate([mat_wood, mat_props], col_assets, (20.5, ly, 0))
    tower, _ = build_watchtower([mat_wood], col_assets, (25.5, ly, 0))
    axe, stats["WPN_Axe"] = build_forged_axe([mat_wood, mat_props], col_assets, (29.0, ly, 0.2))
    arm, _ = build_fps_right_arm([mat_props], col_assets, (29.0, ly, 0.2))
    lantern, _ = build_lantern([mat_props, mat_window], col_assets, (30.2, ly, 0))
    grass, _ = build_grass_tuft([mat_fol], col_assets, (31.5, ly, 0))
    fern, _ = build_fern([mat_fol], col_assets, (32.8, ly, 0))
    rock, _ = build_cliff_rock([mat_terr], col_assets, (35.0, ly, 0), name="ENV_CliffRock_01", seed=77, scale_xyz=(1.45, 1.15, 0.85))
    rock2, _ = build_cliff_rock([mat_terr], col_assets, (38.0, ly, 0), name="ENV_CliffRock_02", seed=199, scale_xyz=(1.85, 1.30, 1.35))
    terr, _ = build_terrain_patch([mat_terr], col_diorama, (0, 0, 0))
    fps_rig = build_rigged_fps_arms_axe(axe, arm, col_assets, (29.0, ly - 2.5, 0.2))

    # --- Assemble Atmospheric Glade Preview Diorama at (0, 0, 0) ---
    instance_asset(cabin, col_diorama, (0.5, 4.8, 0.0), rot_z=0.08, name_prefix="Glade")
    instance_asset(lantern, col_diorama, (2.35, 2.42, 1.49), rot_z=0.0, name_prefix="Glade")
    instance_asset(tower, col_diorama, (-3.9, 3.6, 0.0), rot_z=-0.12, name_prefix="Glade")

    # Palisade perimeter arc + gate in center
    instance_asset(gate, col_diorama, (-0.3, -1.2, 0.0), rot_z=0.0, name_prefix="Glade")
    instance_asset(pal, col_diorama, (-3.3, -1.2, 0.0), rot_z=0.0, name_prefix="Glade")
    instance_asset(pal, col_diorama, (2.7, -1.2, 0.0), rot_z=0.0, name_prefix="Glade")
    instance_asset(pal, col_diorama, (-5.8, 0.3, 0.0), rot_z=math.radians(-48), name_prefix="Glade")
    instance_asset(pal, col_diorama, (5.2, 0.3, 0.0), rot_z=math.radians(48), name_prefix="Glade")

    # Log piles & chopping stump outside palisade
    instance_asset(lstack, col_diorama, (2.1, -2.5, 0.0), rot_z=math.radians(82), name_prefix="Glade")
    instance_asset(lstack, col_diorama, (-5.5, -2.8, 0.0), rot_z=math.radians(15), name_prefix="Glade")
    instance_asset(chop, col_diorama, (-3.6, -2.9, 0.0), rot_z=0.4, name_prefix="Glade")
    instance_asset(log220, col_diorama, (-4.2, -4.1, 0.0), rot_z=0.25, name_prefix="Glade")

    # Surrounding old-growth pines & rocks
    tree_spots = [
        (p1, (-8.5, -2.0, 0.0), 0.2, 1.05),
        (p2, (-7.8, 6.2, 0.2), 1.4, 0.95),
        (p1, (-4.5, 10.2, 0.4), 2.1, 1.12),
        (p2, (1.5, 11.0, 0.3), 0.9, 1.0),
        (p1, (7.2, 7.5, 0.2), 2.8, 1.08),
        (p1, (8.6, -1.8, 0.1), 1.1, 0.96),
        (p2, (10.5, 3.0, 0.4), 0.5, 1.1),
        (p2, (-11.0, 3.0, 0.5), 2.5, 1.0),
    ]
    for idx, (src, pos, rz, sc) in enumerate(tree_spots):
        instance_asset(src, col_diorama, pos, rot_z=rz, scale=sc, name_prefix=f"GladeT{idx}")

    instance_asset(stump, col_diorama, (-1.9, -4.2, 0.0), rot_z=0.7, name_prefix="Glade")
    instance_asset(rock, col_diorama, (-9.2, -4.8, 0.0), rot_z=0.4, scale=1.2, name_prefix="GladeR1")
    instance_asset(rock, col_diorama, (6.5, -4.5, 0.0), rot_z=1.9, scale=0.9, name_prefix="GladeR2")

    # Scatter grass & ferns near palisade base
    rng = random.Random(333)
    for idx in range(18):
        gx = rng.uniform(-6.5, 6.5)
        gy = rng.uniform(-5.5, 0.5)
        if abs(gx + 0.3) < 1.2 and gy < -0.5:
            continue
        src = grass if idx % 3 != 0 else fern
        instance_asset(src, col_diorama, (gx, gy, 0.0), rot_z=rng.uniform(0, math.tau),
                       scale=rng.uniform(0.85, 1.25), name_prefix=f"GladeF{idx}")

    # Lighting + Cameras + Save + Render Previews
    setup_atmosphere_and_lights(col_cams)

    # Save .blend before rendering
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("Saved blend file:", BLEND_PATH)
    print("KEY TRIANGLE COUNTS:", stats)

    # Export modular FBX models directly into Unity Assets/Art/CedarValley/Models/
    export_unity_fbx_assets([
        p1, p2, p_far, stump, ftrunk, log220, chop, lstack,
        cabin, pal, gate, tower, axe, arm, lantern,
        grass, fern, rock, rock2
    ], fps_rig)

    # Render 3 verification screenshots
    render_camera("Cam_Glade_Hero", (-1.8, -9.8, 2.35), (0.2, 2.8, 1.9), col_cams, "preview_glade_hero.png", lens=28.0)
    render_camera("Cam_Assets_Lineup", (9.5, -56.0, 9.5), (9.5, -22.0, 2.4), col_cams, "preview_assets_lineup.png", lens=26.0)
    render_camera("Cam_Axe_FPS", (28.15, -22.55, 0.68), (29.05, -21.95, 0.52), col_cams, "preview_axe_fps.png", lens=28.0)

    # Set active camera to Hero and save final state
    bpy.context.scene.camera = bpy.data.objects["Cam_Glade_Hero"]
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)


if __name__ == "__main__":
    main()
