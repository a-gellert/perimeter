"""Assemble the restyled settler cast into an editable Blender master file.

Run:
    blender --background --factory-startup --python build_master_blend.py

Produces ArtSource/Craftpix/PerimeterSettlers.blend plus a casting render in
ArtSource/Craftpix/previews/people_apocalypse_after.png.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Craftpix"
SRC = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/People"
TEX = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_People_Apocalypse.png"
OUT_BLEND = BASE + "/PerimeterSettlers.blend"
OUT_PNG = BASE + "/previews/people_apocalypse_after.png"

NAMES = [
    "settler_warden", "settler_matriarch", "settler_guard", "settler_scout",
    "settler_scavenger", "settler_marksman", "settler_engineer", "settler_trader",
    "settler_quartermaster", "settler_mechanic", "settler_farmer",
    "settler_herbalist", "settler_forager", "settler_cook",
]

# ---------------------------------------------------------------- scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for im in list(bpy.data.images):
    bpy.data.images.remove(im)

image = bpy.data.images.load(TEX, check_existing=False)
image.name = "T_People_Apocalypse"
image.colorspace_settings.name = 'sRGB'

cols = 14
for i, name in enumerate(NAMES):
    path = os.path.join(SRC, name + ".fbx")
    if not os.path.exists(path):
        print("MISSING", path)
        continue
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    root = [o for o in new if o.parent is None]
    holder = bpy.data.objects.new("CAST_" + name, None)
    bpy.context.collection.objects.link(holder)
    col = i % cols
    row = i // cols
    holder.location = ((col - (cols - 1) / 2.0) * 1.30, 0.0, 0.0)
    holder.rotation_euler = (0, 0, math.radians((i % 5 - 2) * 3))
    for o in root:
        o.parent = holder
        o.matrix_parent_inverse = holder.matrix_world.inverted()
    for o in new:
        if o.type == 'MESH':
            for mat in o.data.materials:
                if not mat or not mat.node_tree:
                    continue
                for node in mat.node_tree.nodes:
                    if node.type == 'TEX_IMAGE':
                        node.image = image
                        node.interpolation = 'Closest'

# ground
bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, -0.012))
ground = bpy.context.object
gm = bpy.data.materials.new("SettlerGround")
gm.use_nodes = True
gb = next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
gb.inputs["Base Color"].default_value = (0.10, 0.105, 0.09, 1)
gb.inputs["Roughness"].default_value = 0.95
ground.data.materials.append(gm)

# lights
def light(name, kind, loc, energy, size=3.0, color=(1, 1, 1)):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    d.color = color
    if kind == 'AREA':
        d.size = size
    o = bpy.data.objects.new(name, d)
    bpy.context.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o

light("Key", 'AREA', (-6.0, -6.0, 6.0), 900, size=8.0, color=(1.0, 0.93, 0.84))
light("Fill", 'AREA', (6.0, -5.0, 4.0), 520, size=8.0, color=(0.70, 0.82, 0.96))
light("Rim", 'AREA', (0.0, 6.0, 5.0), 500, size=6.0, color=(0.86, 0.94, 1.0))

# camera: a wide orthographic casting plate plus a closer hero angle
cam_data = bpy.data.cameras.new("CastCam")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = 19.0
cam = bpy.data.objects.new("CastCam", cam_data)
bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam
target = Vector((0, 0.0, 0.95))
cam.location = (0, -15, 3.0)
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()

hero_data = bpy.data.cameras.new("HeroCam")
hero_data.lens = 58
hero = bpy.data.objects.new("HeroCam", hero_data)
bpy.context.collection.objects.link(hero)
hero.location = (0, -9.4, 3.2)
hero.rotation_euler = (Vector((0, 0.0, 0.92)) - hero.location).to_track_quat('-Z', 'Y').to_euler()

scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE'
scene.eevee.taa_render_samples = 48
scene.render.resolution_x = 2400
scene.render.resolution_y = 1000
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.view_settings.exposure = -0.15
world = bpy.data.worlds.new("CastWorld")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs["Color"].default_value = (0.035, 0.042, 0.045, 1)
bg.inputs["Strength"].default_value = 0.9
scene.render.image_settings.file_format = 'PNG'

os.makedirs(os.path.dirname(OUT_PNG), exist_ok=True)
scene.render.filepath = OUT_PNG
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
bpy.ops.render.render(write_still=True)

scene.camera = hero
hero_png = BASE + "/previews/people_hero.png"
scene.render.filepath = hero_png
bpy.ops.render.render(write_still=True)
scene.camera = cam
print("SAVED", OUT_BLEND)
print("RENDER", OUT_PNG)
print("RENDER", hero_png)

