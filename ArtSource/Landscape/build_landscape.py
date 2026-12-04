"""Build the Perimeter landscape kit inside Blender.

Run:  exec(open(r'D:/UnityProjects/WEB/Perimeter/ArtSource/Landscape/build_landscape.py').read())

Creates rocks, cliffs, ledges, two mine entrances, a cave entrance and mine
props, bakes AO into vertex colours, exports LOD0 + LOD1 FBX files and renders
review sheets to ArtSource/Landscape.
"""

import sys
import os
import math
import importlib

import bpy
from mathutils import Vector

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Landscape"
PROPS = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Props"
OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/Landscape"
PREVIEW = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Landscape"

for p in (BASE, PROPS):
    if p not in sys.path:
        sys.path.insert(0, p)

import polylib
import landscape_lib

importlib.reload(polylib)
importlib.reload(landscape_lib)

from polylib import Kit, layout, export_prop
from landscape_lib import BUILDERS

# ---------------------------------------------------------------- scene prep
LAND_PREFIXES = (
    "SM_Cliff_", "SM_Rock_Big", "SM_Rock_Medium", "SM_Rock_Small",
    "SM_Rock_Cluster", "SM_Rock_Flat", "SM_Rock_Mossy", "SM_Rock_Spire",
    "SM_Mine", "SM_CaveEntrance", "SM_Land_",
)

for ob in list(bpy.data.objects):
    if any(ob.name.startswith(p) for p in LAND_PREFIXES):
        bpy.data.objects.remove(ob, do_unlink=True)

# Review collection
review = bpy.data.collections.get("LandscapeReview")
if review is None:
    review = bpy.data.collections.new("LandscapeReview")
    bpy.context.scene.collection.children.link(review)

for ob in list(review.objects):
    bpy.data.objects.remove(ob, do_unlink=True)


def move_to(ob, coll):
    for c in list(ob.users_collection):
        c.objects.unlink(ob)
    coll.objects.link(ob)


# ---------------------------------------------------------------- build
objects = []
errors = []
for name, fn in BUILDERS:
    try:
        k = Kit(seed=sum(ord(c) * (i + 3) for i, c in enumerate(name)))
        fn(k)
        ob = k.to_object(name)
        move_to(ob, review)
        objects.append(ob)
    except Exception as exc:  # noqa: BLE001
        import traceback
        errors.append((name, repr(exc)))
        traceback.print_exc()

print("BUILT:", len(objects))
for ob in objects:
    ob.data.calc_loop_triangles()
    print("  %-22s tris=%5d  dims=%.2f x %.2f x %.2f" % (
        ob.name, len(ob.data.loop_triangles), ob.dimensions.x, ob.dimensions.y, ob.dimensions.z))
if errors:
    print("ERRORS:", errors)


# ---------------------------------------------------------------- bake / LOD
from mathutils.bvhtree import BVHTree
from mathutils import kdtree


def _hemisphere_dirs(n):
    dirs = []
    golden = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(n):
        u = (i + 0.5) / n
        z = math.sqrt(1.0 - u)
        r = math.sqrt(u)
        phi = i * golden
        dirs.append(Vector((r * math.cos(phi), r * math.sin(phi), z)))
    return dirs


def bake_ao(ob, samples=24, dist=2.4, strength=0.88):
    me = ob.data
    verts = [v.co.copy() for v in me.vertices]
    polys = [list(p.vertices) for p in me.polygons]
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemisphere_dirs(samples)
    normals = [v.normal.copy() for v in me.vertices]
    ao = []
    for co, n in zip(verts, normals):
        n = n.normalized()
        up = Vector((0.0, 0.0, 1.0))
        if abs(n.dot(up)) > 0.95:
            up = Vector((1.0, 0.0, 0.0))
        tx = n.cross(up).normalized()
        ty = n.cross(tx).normalized()
        origin = co + n * 0.002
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
            v = ao[vi] ** 1.22
            v = 1.0 - (1.0 - v) * strength
            data[li].color = (v, v, v, 1.0)
    return ao


def make_lod(ob, ratio=0.42):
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
    review.objects.link(lod)

    mod = lod.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = lod
    try:
        with bpy.context.temp_override(object=lod, active_object=lod, selected_objects=[lod]):
            bpy.ops.object.modifier_apply(modifier=mod.name)
    except Exception:
        bpy.ops.object.modifier_apply(modifier=mod.name)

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


def lod_ratio_for(name):
    if name.startswith("SM_Cliff"):
        return 0.46
    if name.startswith("SM_Rock"):
        return 0.40
    return 0.52


# ---------------------------------------------------------------- layout helpers
def grid(objects, cols, sx, sy, y0, x0=0.0):
    for i, ob in enumerate(objects):
        col = i % cols
        row = i // cols
        ob.location = (x0 + (col - (cols - 1) * 0.5) * sx, y0 + row * sy, 0.0)


def by_prefix(prefixes):
    return [o for o in objects if any(o.name.startswith(p) for p in prefixes)]


rock_objs = by_prefix(("SM_Rock_Big", "SM_Rock_Medium", "SM_Rock_Small", "SM_Rock_Cluster",
                       "SM_Rock_Flat", "SM_Rock_Mossy", "SM_Rock_Spire"))
cliff_objs = by_prefix(("SM_Cliff_",))
portal_objs = by_prefix(("SM_MineEntrance", "SM_CaveEntrance"))
prop_objs = by_prefix(("SM_MineCart", "SM_MineRails"))

grid(rock_objs, 4, 8.0, 7.0, 60.0, x0=0.0)
# cliffs: 3 x 2
cliff_positions = [(-33.0, 92.0), (0.0, 92.0), (33.0, 92.0),
                   (-33.0, 124.0), (0.0, 124.0), (33.0, 124.0)]
for ob, (x, y) in zip(cliff_objs, cliff_positions):
    ob.location = (x, y, 0.0)
# portals + props
portal_x = (-22.0, 0.0, 22.0)
for ob, x in zip(portal_objs, portal_x):
    ob.location = (x, 148.0, 0.0)
for i, ob in enumerate(prop_objs):
    ob.location = (-11.0 + i * 11.0, 139.0, 0.0)


def show_only(objs):
    """Isolate one review sheet so rows behind it do not show through."""
    keep = {o.name for o in objs}
    keep.add("LandscapeReviewGround")
    for ob in review.objects:
        if ob.type == "MESH":
            ob.hide_render = ob.name not in keep


# ---------------------------------------------------------------- review scene
def bbox_points(objs):
    bpy.context.view_layer.update()
    pts = []
    for ob in objs:
        for c in ob.bound_box:
            pts.append(ob.matrix_world @ Vector(c))
    return pts


def add_camera(name, center, pts, direction=(0.42, 0.95, -0.45), margin=1.18):
    radius = max((p - center).length for p in pts)
    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = radius * 2.0 * margin
    cam_data.clip_end = radius * 14.0 + 200.0
    cam = bpy.data.objects.new(name, cam_data)
    review.objects.link(cam)
    d = Vector(direction).normalized()
    cam.location = center - d * (radius * 4.0 + 20.0)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return cam


def add_persp_camera(name, location, target, lens=42.0):
    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "PERSP"
    cam_data.lens = lens
    cam_data.clip_end = 800.0
    cam = bpy.data.objects.new(name, cam_data)
    review.objects.link(cam)
    cam.location = Vector(location)
    look = Vector(target) - cam.location
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    return cam


def add_light(name, kind, location, energy, color=(1, 1, 1), size=8.0,
              rotation=(0, 0, 0)):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if kind == "AREA":
        data.size = size
    if kind == "SUN":
        data.angle = math.radians(6.0)
    ob = bpy.data.objects.new(name, data)
    ob.location = location
    ob.rotation_euler = rotation
    review.objects.link(ob)
    return ob


def look_at(ob, target):
    look = Vector(target) - ob.location
    ob.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()


# ground for review sheets
mat_ground = bpy.data.materials.get("M_LandscapeReviewGround")
if mat_ground is None:
    mat_ground = bpy.data.materials.new("M_LandscapeReviewGround")
mat_ground.use_nodes = True
bsdf = mat_ground.node_tree.nodes.get("Principled BSDF")
if bsdf is not None:
    bsdf.inputs["Base Color"].default_value = (0.185, 0.19, 0.20, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
review_ground = bpy.data.objects.get("LandscapeReviewGround")
if review_ground is None:
    me = bpy.data.meshes.new("LandscapeReviewGround")
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=220.0)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat_ground)
    review_ground = bpy.data.objects.new("LandscapeReviewGround", me)
    review.objects.link(review_ground)
review_ground.location = (0.0, 95.0, -0.06)

sun = add_light("ReviewSun", "SUN", (-40, 20, 60), 2.5, (1.0, 0.93, 0.82),
                rotation=(math.radians(52), math.radians(8), math.radians(-38)))
fill = add_light("ReviewFill", "AREA", (30, 40, 30), 800.0, (0.62, 0.76, 1.0), size=40.0)
look_at(fill, (0, 95, 5))
rim = add_light("ReviewRim", "AREA", (0, 150, 35), 500.0, (1.0, 0.75, 0.55), size=30.0)
look_at(rim, (0, 95, 10))

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 1500
scene.render.resolution_y = 980
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.render.image_settings.file_format = "PNG"
try:
    scene.eevee.taa_render_samples = 24
except Exception:
    pass
# Literal palette colours, matching the Unity atlas look instead of AgX desaturation.
for attr, value in (("view_transform", "Standard"), ("look", "None"),
                    ("exposure", 0.0), ("gamma", 1.0)):
    try:
        setattr(scene.view_settings, attr, value)
    except Exception:
        pass

world = scene.world
if world is None:
    world = bpy.data.worlds.new("LandscapeWorld")
    scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
if bg is not None:
    bg.inputs["Color"].default_value = (0.075, 0.10, 0.14, 1.0)
    bg.inputs["Strength"].default_value = 0.75

# hide pre-existing scene content while rendering the review sheets
saved_hidden = {ob.name: ob.hide_render for ob in bpy.data.objects}
review_names = {ob.name for ob in review.objects}
for ob in bpy.data.objects:
    if ob.name not in review_names and ob.type in {"MESH", "LIGHT", "CAMERA"}:
        ob.hide_render = True
for ob in review.objects:
    ob.hide_render = False


def render_to(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)


def frame_objects(name, objs, y_shift=0.0, direction=(0.42, 0.95, -0.45), margin=1.18):
    pts = bbox_points(objs)
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (lo + hi) * 0.5
    center.y += y_shift
    cam = add_camera(name, center, pts, direction=direction, margin=margin)
    scene.camera = cam
    return cam


# --- rocks sheet
show_only(rock_objs)
cam = frame_objects("Cam_Rocks", rock_objs, margin=1.10)
render_to(os.path.join(PREVIEW, "preview_rocks.png"))

# --- cliffs sheet
show_only(cliff_objs)
cam = frame_objects("Cam_Cliffs", cliff_objs, margin=1.12)
render_to(os.path.join(PREVIEW, "preview_cliffs.png"))

# --- portals sheet
show_only(portal_objs + prop_objs)
cam = frame_objects("Cam_Portals", portal_objs + prop_objs, margin=1.12)
render_to(os.path.join(PREVIEW, "preview_portals.png"))


# ---------------------------------------------------------------- diorama
def terrain_h(x, y):
    """Gentle analytic ground undulation, always close to z=0."""
    return (math.sin(x * 0.075) * math.cos(y * 0.058) * 0.58
            + math.sin(x * 0.026 + y * 0.041 + 1.3) * 0.42) * 0.55 - 0.18


def duplicate(ob, name, location, rot_z=0.0, scale=1.0):
    dup = ob.copy()
    dup.data = ob.data
    dup.name = name
    review.objects.link(dup)
    sink = 0.28
    if ob.name == "SM_MineRails":
        sink = 0.02
    elif ob.name == "SM_MineCart":
        sink = 0.15
    elif ob.name in {"SM_Campfire", "SM_Workbench", "SM_Log"}:
        sink = 0.05
    dup.location = (location[0], location[1],
                    terrain_h(location[0], location[1]) - sink)
    dup.rotation_euler = (0.0, 0.0, rot_z)
    dup.scale = (scale, scale, scale)
    dup.hide_render = False
    return dup


diorama = []
byname = {o.name: o for o in objects}

for nm, loc, rz, sc in (
    ("SM_Cliff_Tower", (-29.0, 24.0, 0.0), 0.10, 1.0),
    ("SM_Cliff_Wall_A", (-11.0, 26.0, 0.0), 0.06, 1.0),
    ("SM_Cliff_Wall_B", (10.0, 29.0, 0.0), -0.12, 1.0),
    ("SM_Cliff_Corner", (27.0, 23.0, 0.0), -0.30, 1.0),
    ("SM_Cliff_Slope", (-1.0, 40.0, 0.0), 0.02, 1.0),
    ("SM_Cliff_Ledge", (30.0, 7.0, 0.0), -0.55, 0.9),
    ("SM_MineEntrance_A", (-18.0, -2.0, 0.0), 0.18, 1.0),
    ("SM_MineEntrance_B", (-2.5, 0.5, 0.0), -0.10, 1.0),
    ("SM_CaveEntrance", (13.0, 1.5, 0.0), 0.08, 1.0),
    ("SM_MineCart", (-3.1, -6.9, 0.0), -0.10, 1.0),
    ("SM_MineRails", (-3.1, -8.6, 0.0), -0.10, 1.0),
    ("SM_Rock_Big_A", (2.0, -9.0, 0.0), 0.5, 1.0),
    ("SM_Rock_Big_B", (-14.0, -10.0, 0.0), 0.2, 1.0),
    ("SM_Rock_Big_C", (22.0, -8.0, 0.0), -0.4, 1.0),
    ("SM_Rock_Cluster_A", (8.5, -13.0, 0.0), 0.8, 1.0),
    ("SM_Rock_Cluster_B", (-26.0, -10.0, 0.0), -0.3, 1.0),
    ("SM_Rock_Mossy_A", (31.0, -10.0, 0.0), 0.4, 1.0),
    ("SM_Rock_Medium_A", (18.0, -15.0, 0.0), 0.9, 1.0),
    ("SM_Rock_Flat_A", (-5.5, -16.0, 0.0), 0.1, 1.0),
    ("SM_Rock_Small_A", (-0.5, -13.5, 0.0), 0.3, 1.0),
    ("SM_Rock_Small_B", (11.0, -17.0, 0.0), 1.2, 1.0),
    ("SM_Rock_Spire", (35.0, -3.0, 0.0), 0.6, 1.0),
):
    if nm in byname:
        diorama.append(duplicate(byname[nm], "DIO_" + nm, loc, rz, sc))

# a few trees / camp props for scale
for src, name, loc, rz, sc in (
    ("SM_PineTall", "DIO_PineTall_1", (-33.0, 2.0, 0.0), 0.3, 1.15),
    ("SM_PineTall", "DIO_PineTall_2", (-28.0, -17.0, 0.0), 1.2, 0.95),
    ("SM_Spruce", "DIO_Spruce_1", (37.0, -1.0, 0.0), 0.7, 1.05),
    ("SM_PineSmall", "DIO_PineSmall_1", (24.0, -18.0, 0.0), 1.5, 1.0),
    ("SM_PineRed", "DIO_PineRed_1", (-37.0, -8.0, 0.0), 0.9, 1.0),
    ("SM_PineTall", "DIO_PineTall_3", (20.0, 37.0, 0.0), 0.2, 1.0),
    ("SM_PineSmall", "DIO_PineSmall_2", (-16.0, 34.0, 0.0), 1.1, 1.0),
    ("SM_Campfire", "DIO_Campfire", (-9.5, -18.0, 0.0), 0.0, 1.0),
    ("SM_Workbench", "DIO_Workbench", (-11.8, -17.2, 0.0), 0.35, 1.0),
    ("SM_Log", "DIO_Log", (-7.2, -18.6, 0.0), 1.2, 1.0),
):
    src_ob = bpy.data.objects.get(src)
    if src_ob is not None:
        diorama.append(duplicate(src_ob, name, loc, rz, sc))

# hide the catalog layout while rendering the diorama
for ob in objects:
    ob.hide_render = True
for ob in review.objects:
    if ob.type == "MESH" and ob.name not in {d.name for d in diorama}:
        ob.hide_render = True
for d in diorama:
    d.hide_render = False

# ground for the diorama: faceted, gently undulating terrain
import bmesh
dio_me = bpy.data.meshes.new("DioramaGround")
bm = bmesh.new()
bmesh.ops.create_grid(bm, x_segments=64, y_segments=64, size=200.0)
for v in bm.verts:
    v.co.y += 20.0
    v.co.z = terrain_h(v.co.x, v.co.y)
bm.to_mesh(dio_me)
bm.free()
dio_me.shade_flat()
mat = bpy.data.materials.get("M_DioramaGround")
if mat is None:
    mat = bpy.data.materials.new("M_DioramaGround")
mat.use_nodes = True
bsdf = mat.node_tree.nodes.get("Principled BSDF")
if bsdf is not None:
    bsdf.inputs["Base Color"].default_value = (0.115, 0.145, 0.085, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.95
dio_me.materials.append(mat)
dio_ground = bpy.data.objects.new("DioramaGround", dio_me)
review.objects.link(dio_ground)
dio_ground.hide_render = False

# diorama lighting
for lname, kind, loc, energy, color, size, target in (
    ("DioSun", "SUN", (-50.0, -24.0, 34.0), 3.0, (1.0, 0.72, 0.44), 8.0, (10.0, 10.0, 0.0)),
    ("DioFill", "AREA", (38.0, -30.0, 22.0), 700.0, (0.45, 0.62, 1.0), 38.0, (0.0, 6.0, 6.0)),
    ("DioRim", "AREA", (0.0, 60.0, 26.0), 700.0, (1.0, 0.62, 0.35), 30.0, (0.0, 10.0, 10.0)),
):
    l = add_light(lname, kind, loc, energy, color, size=size)
    if kind == "SUN":
        look_at(l, target)
    else:
        look_at(l, target)

# warmer sky for the hero shot
if bg is not None:
    bg.inputs["Color"].default_value = (0.11, 0.15, 0.23, 1.0)
    bg.inputs["Strength"].default_value = 0.8

scene.render.resolution_x = 1600
scene.render.resolution_y = 900

hero_cam = add_persp_camera("Cam_Hero", (0.0, -54.0, 18.0), (0.0, 6.0, 5.5), lens=31.0)
scene.camera = hero_cam
render_to(os.path.join(PREVIEW, "preview_hero.png"))


# ---------------------------------------------------------------- export
# restore visibility, export originals
for ob in review.objects:
    ob.hide_render = False
for ob in objects:
    ob.hide_render = False

os.makedirs(OUT, exist_ok=True)
lod_report = []
for ob in objects:
    bake_ao(ob)
    export_prop(ob, OUT)
    lod = make_lod(ob, lod_ratio_for(ob.name))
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
    print("  %-22s %5d -> %4d  (%.0f%%)" % (name, t0, t1, r * 100))
if ratios:
    print("AVG LOD1 RATIO: %.0f%%" % (100.0 * sum(ratios) / len(ratios)))

# restore pre-existing render flags
for ob in bpy.data.objects:
    if ob.name in saved_hidden:
        ob.hide_render = saved_hidden[ob.name]

# save the working scene next to the sources
try:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PREVIEW, "landscape_kit.blend"))
    print("SAVED BLEND", os.path.join(PREVIEW, "landscape_kit.blend"))
except Exception as exc:  # noqa: BLE001
    print("BLEND SAVE SKIPPED:", exc)
