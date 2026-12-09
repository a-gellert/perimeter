#!/usr/bin/env python3
"""Render transparent catalog thumbnails for every environment asset.

Run inside Blender (live or headless). Writes:
  Catalog/thumbs/<asset>.png
  Catalog/catalog_data.json
"""
from __future__ import annotations

import json
import math
import os
from pathlib import Path

import bpy
from mathutils import Vector

UNITY_ASSETS = globals().get("CATALOG_UNITY_ASSETS")
ROOT = Path(__file__).resolve().parents[1] if UNITY_ASSETS is not None else Path(bpy.data.filepath).resolve().parent
CAT = ROOT / "Catalog"
THUMBS = CAT / "thumbs"
THUMBS.mkdir(parents=True, exist_ok=True)

LIMIT = int(os.environ.get("G3_CATALOG_LIMIT", "0"))
START = int(os.environ.get("G3_CATALOG_START", "0"))
ONLY_CAT = os.environ.get("G3_CATALOG_CATEGORY", "").strip().upper()
ONLY_NAMES = [n.strip() for n in
              os.environ.get("G3_CATALOG_NAMES", "").split(",") if n.strip()]

if UNITY_ASSETS is None:
    LIB = bpy.data.collections.get("G3_ENV_LIBRARY")
    if LIB is None:
        raise RuntimeError("G3_ENV_LIBRARY not found")
    library = sorted([o for o in LIB.all_objects if o.type == "MESH"], key=lambda o: o.name)
    ASSETS = [(obj, obj.users_collection[0].name.removeprefix("G3_ENV_LIB_").lower(), obj.name)
              for obj in library]
    if ONLY_CAT:
        ASSETS = [asset for asset in ASSETS if asset[1] == ONLY_CAT.lower()]
    if ONLY_NAMES:
        wanted = set(ONLY_NAMES)
        ASSETS = [asset for asset in ASSETS if asset[2] in wanted]
    ASSETS = ASSETS[START:]
    if LIMIT:
        ASSETS = ASSETS[:LIMIT]
else:
    ASSETS = UNITY_ASSETS
BATCH = UNITY_ASSETS is None and (START > 0 or LIMIT > 0 or bool(ONLY_CAT)
                                  or bool(ONLY_NAMES))
print("catalog assets:", len(ASSETS), "start:", START)

# ---------------------------------------------------------------------------
# temporary studio scene
# ---------------------------------------------------------------------------
orig_scene = bpy.context.window.scene
scene = bpy.data.scenes.new("G3_CATALOG_TEMP")
bpy.context.window.scene = scene
scene.render.engine = "BLENDER_EEVEE"
try:
    scene.eevee.taa_render_samples = 16
except Exception:
    pass
scene.render.resolution_x = 640
scene.render.resolution_y = 640
scene.render.resolution_percentage = 100
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.image_settings.color_depth = "8"
try:
    scene.view_settings.look = "AgX - Medium High Contrast"
except Exception:
    pass
scene.view_settings.exposure = 0.65

# world: still lights the object, but stays transparent in the image
world = bpy.data.worlds.new("G3_CATALOG_WORLD")
world.use_nodes = True
nt = world.node_tree
nt.nodes.clear()
bg = nt.nodes.new("ShaderNodeBackground")
bg.inputs["Color"].default_value = (0.72, 0.75, 0.78, 1.0)
bg.inputs["Strength"].default_value = 0.38
out = nt.nodes.new("ShaderNodeOutputWorld")
nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
scene.world = world

temp_objects = []


def add_light(name, kind, loc, energy, size=None, color=(1.0, 0.95, 0.88)):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if size is not None and hasattr(data, "size"):
        data.size = size
    ob = bpy.data.objects.new(name, data)
    scene.collection.objects.link(ob)
    ob.location = loc
    direction = Vector((0, 0, 2.0)) - ob.location
    ob.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    temp_objects.append(ob)
    return ob


sun_data = bpy.data.lights.new("CAT_Sun", "SUN")
sun_data.energy = 3.2
sun_data.angle = math.radians(4)
sun_data.color = (1.0, 0.94, 0.84)
sun = bpy.data.objects.new("CAT_Sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(52), 0, math.radians(-28))
temp_objects.append(sun)

add_light("CAT_Key", "AREA", (6, -8, 7), 900, size=8, color=(1.0, 0.95, 0.88))
add_light("CAT_Fill", "AREA", (-6, -4, 4), 350, size=7, color=(0.65, 0.78, 1.0))
add_light("CAT_Rim", "AREA", (0, 7, 8), 600, size=6, color=(1.0, 0.88, 0.70))

cam_data = bpy.data.cameras.new("CAT_Camera")
cam_data.type = "ORTHO"
cam_data.clip_start = 0.01
cam_data.clip_end = 2000
cam = bpy.data.objects.new("CAT_Camera", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
temp_objects.append(cam)

# ---------------------------------------------------------------------------
# render each asset
# ---------------------------------------------------------------------------
CAT_DIRECTION = {
    "trees": Vector((1.0, -2.0, 0.62)),
    "arrows": Vector((2.0, -1.0, 0.70)),
    "weapons": Vector((1.0, -0.8, 1.15)),
    "caves": Vector((0.45, -2.4, 0.35)),
}
DEFAULT_DIRECTION = Vector((1.15, -2.0, 0.85))
CAT_EXPOSURE = {
    "trees": 0.72,
    "bushes": 0.98,
    "rocks": 0.78,
    "cliffs": 0.80,
    "caves": 0.92,
    "buildings": 0.82,
    "props": 0.80,
    "weapons": 0.95,
    "arrows": 0.88,
}

data = []
for idx, (src, cat, name) in enumerate(ASSETS, 1):
    inst = bpy.data.objects.new("CAT_" + src.name, src.data)
    scene.collection.objects.link(inst)
    inst.location = (0, 0, 0)
    inst.rotation_euler = (0, 0, 0)
    inst.scale = (1, 1, 1)
    temp_objects.append(inst)
    scene.view_settings.exposure = CAT_EXPOSURE.get(cat, 0.78)
    bpy.context.view_layer.update()

    corners = [inst.matrix_world @ Vector(c) for c in inst.bound_box]
    mn = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    mx = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    center = (mn + mx) * 0.5
    size = mx - mn
    max_dim = max(size.x, size.y, size.z, 0.05)

    if cat == "arrows":
        direction = Vector((1.0, -0.18, 0.28)).normalized()
        ortho_scale = max_dim * 1.18
    else:
        direction = CAT_DIRECTION.get(cat, DEFAULT_DIRECTION).normalized()
        ortho_scale = max_dim * 1.55
    cam.location = center + direction * (max_dim * 3.2)
    look_dir = center - cam.location
    cam.rotation_euler = look_dir.to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = ortho_scale

    scene.render.filepath = str(THUMBS / (name + ".png"))
    bpy.ops.render.render(write_still=True)

    dims = [round(v, 2) for v in size] if UNITY_ASSETS is not None else [round(v, 2) for v in src.dimensions]
    if UNITY_ASSETS is not None:
        src.data.calc_loop_triangles()
    data.append({
        "name": name,
        "category": cat,
        "faces": len(src.data.loop_triangles) if UNITY_ASSETS is not None else len(src.data.polygons),
        "verts": len(src.data.vertices),
        "dims": dims,
        "materials": [m.name for m in src.data.materials if m],
        "thumb": "thumbs/" + name + ".webp",
        "image": "thumbs/" + name + ".webp",
        **({"unity": True, "face_unit": "triangles"} if UNITY_ASSETS is not None else {}),
    })
    bpy.data.objects.remove(inst, do_unlink=True)
    temp_objects.remove(inst)
    print(f"[{idx}/{len(ASSETS)}] {name}", flush=True)

# ---------------------------------------------------------------------------
# save metadata and clean up
# ---------------------------------------------------------------------------
CAT.mkdir(parents=True, exist_ok=True)
out_name = ("catalog_data.json" if not BATCH else
            f"catalog_data_{START}_{START + len(data)}.json")
existing_path = CAT / out_name
if not BATCH and existing_path.exists():
    previous = json.loads(existing_path.read_text(encoding="utf-8"))
    if UNITY_ASSETS is None:
        data.extend(item for item in previous if item.get("unity"))
    else:
        data = [item for item in previous if not item.get("unity")] + data
with open(CAT / out_name, "w", encoding="utf-8") as f:
    json.dump(data, f, ensure_ascii=False, indent=2)
print("wrote", CAT / out_name)

bpy.context.window.scene = orig_scene
for ob in list(temp_objects):
    bpy.data.objects.remove(ob, do_unlink=True)
bpy.data.scenes.remove(scene)
bpy.data.worlds.remove(world)
print("catalog render done:", len(data), "assets")
