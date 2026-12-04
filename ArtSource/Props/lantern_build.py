import bpy, bmesh, math
from mathutils import Vector

TAU = math.tau

# ---------------------------------------------------------------- palette (sRGB)
PAL = {
    "paint":      (0.300, 0.400, 0.320),   # weathered green paint
    "paint_dark": (0.235, 0.300, 0.245),   # vent, shadowed paint
    "iron":       (0.320, 0.330, 0.320),   # cast iron foot
    "brass":      (0.780, 0.600, 0.320),   # oxidized brass
    "brass_dark": (0.550, 0.400, 0.210),   # brass shadow parts
    "glass":      (1.000, 0.840, 0.620),   # warm globe
    "soot":       (0.090, 0.086, 0.082),
    "flame":      (1.000, 0.760, 0.380),
}

MAT_PAINT, MAT_BRASS, MAT_GLASS, MAT_EMIT = 0, 1, 2, 3


# ---------------------------------------------------------------- scene cleanup
for ob in [o for o in bpy.data.objects
           if o.name.startswith("LanternPreview_") or o.name == "SM_KeroseneLantern"]:
    bpy.data.objects.remove(ob, do_unlink=True)


# ---------------------------------------------------------------- bmesh builder
class Builder:
    def __init__(self):
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.color.new("Col")
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def _finish_face(self, face, color):
        face.smooth = False
        n = face.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in face.loops:
            loop[self.col] = (color[0], color[1], color[2], 1.0)
            co = loop.vert.co
            if ax == 0:
                u, v = co.y, co.z
            elif ax == 1:
                u, v = co.x, co.z
            else:
                u, v = co.x, co.y
            loop[self.uv].uv = (u, v)

    def lathe(self, profile, seg, color, mat, offset=0.0, xy=(0.0, 0.0), close_profile=False):
        rings = []
        for r, z in profile:
            if r <= 1e-9:
                rings.append([self.bm.verts.new((xy[0], xy[1], z))])
            else:
                ring = []
                for k in range(seg):
                    a = TAU * k / seg + offset
                    ring.append(self.bm.verts.new(
                        (xy[0] + r * math.cos(a), xy[1] + r * math.sin(a), z)))
                rings.append(ring)

        faces = []
        for i in range(len(rings) - 1):
            a, b = rings[i], rings[i + 1]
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
            a, b = rings[-1], rings[0]
            for k in range(seg):
                faces.append(self.bm.faces.new(
                    (a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k])))
        else:
            if len(rings[0]) > 1:
                faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            if len(rings[-1]) > 1:
                faces.append(self.bm.faces.new(rings[-1]))

        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        for f in faces:
            f.material_index = mat
            self._finish_face(f, color)
        return faces

    def sweep(self, pts, radius, sides, color, mat, cap=True):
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
        if cap:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(rings[-1]))

        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        for f in faces:
            f.material_index = mat
            self._finish_face(f, color)
        return faces

    def box(self, center, size, color, mat):
        cx, cy, cz = center
        sx, sy, sz = (s * 0.5 for s in size)
        v = [self.bm.verts.new((cx + x * sx, cy + y * sy, cz + z * sz))
             for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        idx = lambda a, b, c: a * 4 + b * 2 + c
        quads = [
            (idx(0, 0, 0), idx(0, 1, 0), idx(1, 1, 0), idx(1, 0, 0)),
            (idx(0, 0, 1), idx(1, 0, 1), idx(1, 1, 1), idx(0, 1, 1)),
            (idx(0, 0, 0), idx(1, 0, 0), idx(1, 0, 1), idx(0, 0, 1)),
            (idx(0, 1, 0), idx(0, 1, 1), idx(1, 1, 1), idx(1, 1, 0)),
            (idx(0, 0, 0), idx(0, 0, 1), idx(0, 1, 1), idx(0, 1, 0)),
            (idx(1, 0, 0), idx(1, 1, 0), idx(1, 1, 1), idx(1, 0, 1)),
        ]
        faces = [self.bm.faces.new([v[i] for i in q]) for q in quads]
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        for f in faces:
            f.material_index = mat
            self._finish_face(f, color)
        return faces


# ---------------------------------------------------------------- build lantern
b = Builder()
SEG = 12
Z_FOOT, Z_TANK, Z_COLLAR, Z_BURN = 0.018, 0.100, 0.108, 0.118
Z_GLOBE, Z_PLATE, Z_VENT, Z_CAP = 0.194, 0.204, 0.232, 0.248

# cast iron foot
b.lathe([
    (0.000, 0.000), (0.041, 0.000), (0.049, 0.006), (0.050, 0.016), (0.0545, 0.022),
], SEG, PAL["iron"], MAT_PAINT)

# brass seam between foot and tank
b.lathe([(0.0545, 0.022), (0.0560, 0.024), (0.0545, 0.026)], SEG, PAL["brass_dark"], MAT_BRASS, close_profile=True)

# painted fuel tank: near-cylindrical with a defined shoulder
b.lathe([
    (0.0540, 0.026), (0.0548, 0.048), (0.0555, 0.070), (0.0550, 0.086),
    (0.0500, 0.093), (0.0420, 0.098), (0.0345, Z_TANK),
    (0.000, Z_TANK),
], SEG, PAL["paint"], MAT_PAINT)

# brass collar
b.lathe([
    (0.0350, Z_TANK), (0.0380, 0.103), (0.0380, 0.109), (0.0330, 0.112),
], SEG, PAL["brass"], MAT_BRASS)

# burner
b.lathe([
    (0.000, 0.112), (0.019, 0.112), (0.019, 0.119), (0.012, 0.122), (0.000, 0.122),
], SEG, PAL["soot"], MAT_BRASS)

# glass globe
b.lathe([
    (0.034, 0.108), (0.041, 0.121), (0.046, 0.148), (0.046, 0.166),
    (0.043, 0.183), (0.037, 0.192), (0.034, Z_GLOBE),
], SEG, PAL["glass"], MAT_GLASS)

# bottom guard ring
b.lathe([(0.0468, 0.107), (0.0495, 0.110), (0.0468, 0.113)], SEG, PAL["brass_dark"], MAT_BRASS, close_profile=True)

# top plate
b.lathe([
    (0.034, Z_GLOBE), (0.047, 0.197), (0.049, 0.201), (0.044, Z_PLATE), (0.000, Z_PLATE),
], SEG, PAL["paint"], MAT_PAINT)

# vent cone
b.lathe([
    (0.041, Z_PLATE), (0.037, 0.217), (0.031, 0.231), (0.030, Z_VENT),
], SEG, PAL["paint_dark"], MAT_PAINT)

# chimney cap + finial
b.lathe([
    (0.030, Z_VENT), (0.023, 0.238), (0.020, 0.243), (0.012, 0.245),
    (0.008, 0.248), (0.000, 0.248),
], SEG, PAL["brass_dark"], MAT_BRASS)

# four cage rods
for a_deg in (45, 135, 225, 315):
    a = math.radians(a_deg)
    x, y = 0.0515 * math.cos(a), 0.0515 * math.sin(a)
    b.sweep([(x, y, 0.111), (x, y, 0.196)], 0.0040, 6, PAL["brass_dark"], MAT_BRASS)

# bail handle + lugs
arc = []
for i in range(17):
    th = math.pi * i / 16
    arc.append((0.051 * math.cos(th), 0.0, 0.201 + 0.080 * math.sin(th)))
b.sweep(arc, 0.0042, 6, PAL["brass_dark"], MAT_BRASS)
for sx in (-1, 1):
    b.box((sx * 0.047, 0.0, 0.201), (0.011, 0.015, 0.017), PAL["brass_dark"], MAT_BRASS)

# fuel cap
cap_a = math.radians(215)
b.lathe([
    (0.000, 0.088), (0.012, 0.088), (0.013, 0.095), (0.010, 0.098), (0.000, 0.098),
], 10, PAL["brass"], MAT_BRASS, xy=(0.030 * math.cos(cap_a), 0.030 * math.sin(cap_a)))

# brass control wheel on the front of the collar
b.sweep([(0.0, -0.030, 0.110), (0.0, -0.049, 0.110)], 0.010, 8, PAL["brass"], MAT_BRASS)

# flame
b.lathe([
    (0.000, 0.119), (0.0045, 0.124), (0.0070, 0.132), (0.0055, 0.141),
    (0.0028, 0.146), (0.000, 0.149),
], 8, PAL["flame"], MAT_EMIT)

# ---------------------------------------------------------------- to object
me = bpy.data.meshes.new("SM_KeroseneLantern")
b.bm.to_mesh(me)
b.bm.free()
me.shade_flat()
ob = bpy.data.objects.new("SM_KeroseneLantern", me)
bpy.context.scene.collection.objects.link(ob)


def vertex_color_material(name, metallic, roughness, alpha=1.0, emission=0.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "Col"
    nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    if emission > 0.0:
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    if alpha < 1.0:
        for prop, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
            try:
                setattr(mat, prop, val)
            except Exception:
                pass
    return mat


mats = [
    vertex_color_material("M_Prop_Paint", 0.02, 0.55),
    vertex_color_material("M_Prop_Brass", 0.55, 0.38),
    vertex_color_material("M_Prop_Glass", 0.00, 0.10, alpha=0.08, emission=0.25),
    vertex_color_material("M_Prop_Flame", 0.00, 0.90, alpha=1.0, emission=4.0),
]
for m in mats:
    ob.data.materials.append(m)

# ---------------------------------------------------------------- review stage
stage = bpy.data.collections.get("LanternPreview") or bpy.data.collections.new("LanternPreview")
if stage.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(stage)

gme = bpy.data.meshes.new("LanternPreview_Ground")
gb = bmesh.new()
bmesh.ops.create_grid(gb, x_segments=1, y_segments=1, size=4.0)
gb.to_mesh(gme)
gb.free()
ground = bpy.data.objects.new("LanternPreview_Ground", gme)
stage.objects.link(ground)
gmat = bpy.data.materials.get("M_Preview_Ground") or bpy.data.materials.new("M_Preview_Ground")
gmat.use_nodes = True
gbsdf = next(n for n in gmat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
gbsdf.inputs["Base Color"].default_value = (0.11, 0.115, 0.125, 1)
gbsdf.inputs["Roughness"].default_value = 0.60
gme.materials.append(gmat)


def area(name, loc, power, size, color, target=(0, 0, 0.14)):
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = power
    ld.size = size
    ld.color = color
    o = bpy.data.objects.new(name, ld)
    o.location = loc
    d = Vector(target) - Vector(loc)
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    stage.objects.link(o)
    return o


area("LanternPreview_Key", (0.85, -1.05, 1.10), 900.0, 0.55, (1.0, 0.94, 0.85))
area("LanternPreview_Fill", (-1.15, -0.75, 0.55), 320.0, 1.8, (0.72, 0.82, 1.0))
area("LanternPreview_Rim", (0.15, 1.25, 0.95), 700.0, 0.5, (0.95, 0.92, 1.0))
area("LanternPreview_Top", (0.0, 0.2, 2.2), 900.0, 3.0, (0.95, 0.97, 1.0))

# inner glow from the flame
ld = bpy.data.lights.new("LanternPreview_Glow", "POINT")
ld.energy = 1.2
ld.color = (1.0, 0.62, 0.28)
ld.shadow_soft_size = 0.004
glow = bpy.data.objects.new("LanternPreview_Glow", ld)
glow.location = (0.0, 0.0, 0.138)
stage.objects.link(glow)

cam_data = bpy.data.cameras.new("LanternPreview_Cam")
cam_data.lens = 85
cam = bpy.data.objects.new("LanternPreview_Cam", cam_data)
cam.location = (0.62, -0.95, 0.40)
d = Vector((0, 0, 0.13)) - cam.location
cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
stage.objects.link(cam)
bpy.context.scene.camera = cam

world = bpy.context.scene.world or bpy.data.worlds.new("World")
bpy.context.scene.world = world
world.use_nodes = True
bg = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
if bg:
    bg.inputs["Color"].default_value = (0.115, 0.130, 0.155, 1)
    bg.inputs["Strength"].default_value = 1.25

rd = bpy.context.scene.render
try:
    rd.engine = "BLENDER_EEVEE_NEXT"
except TypeError:
    for cand in ("BLENDER_EEVEE", "BLENDER_WORKBENCH"):
        try:
            rd.engine = cand
            break
        except TypeError:
            continue
rd.resolution_x = 900
rd.resolution_y = 1100
bpy.context.scene.view_settings.view_transform = "Standard"
bpy.context.scene.view_settings.look = "None"
bpy.context.scene.view_settings.exposure = 0.6

def auto_export(ob, path):
    import os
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
    print("exported", path, os.path.getsize(path), "bytes")


auto_export(ob, r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/SM_KeroseneLantern.fbx")

me.calc_loop_triangles()
bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
xs = [p.x for p in bb]; ys = [p.y for p in bb]; zs = [p.z for p in bb]
print("OBJECT:", ob.name)
print("FACES:", len(me.polygons), "TRIS:", len(me.loop_triangles), "VERTS:", len(me.vertices))
print("SIZE  W x D x H: %.3f x %.3f x %.3f m" % (
    max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)))
print("MATERIALS:", [m.name for m in ob.data.materials])
print("ENGINE:", rd.engine)
