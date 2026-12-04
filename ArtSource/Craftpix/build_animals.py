"""Process the Craftpix wildlife pack into Perimeter-ready animals.

Run:
    blender --background --factory-startup --python build_animals.py

The source rigs have no animation clips, so the natural rest pose is baked
into a static mesh (the game's WildlifeAnimal already animates motion with a
procedural bob).  The palette is shifted to the taiga: cold greys, bark browns
and muted rust.
"""

import json
import os
import sys

import bpy

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Craftpix"
PACK = BASE + "/craftpix-net-636502-free-wild-animal-3d-low-poly-models"
SRC = PACK + "/fbx/unreal"
OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/AnimalsCraftpix"
TEX_OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_Wildlife_Apocalypse.png"
if BASE not in sys.path:
    sys.path.insert(0, BASE)

import craftpix_common as cp
import importlib
importlib.reload(cp)

BANDS = [(0, 6), (7, 14), (15, 21), (22, 26), (27, 31), (32, 37),
         (38, 44), (45, 51), (52, 59), (60, 63)]
COLORS = [
    "1E1E1B",  # 0  black
    "CFC8B4",  # 1  winter cream
    "6E6E6A",  # 2  cold grey fur
    "9A958C",  # 3  pale grey
    "B98C80",  # 4  skin / inner ear
    "8A7554",  # 5  tawny fur
    "5E5140",  # 6  dark fur
    "A85A2E",  # 7  fox rust
    "8E5A32",  # 8  bark brown
    "4E4A3C",  # 9  dark olive
]
NAMES = {
    "bear": "Bear", "boar": "Boar", "deer_1": "Deer", "deer_2": "Doe",
    "fox": "Fox", "hedgehog": "Hedgehog", "owl": "Owl", "rabbit": "Rabbit",
    "squirrel": "Squirrel", "wolf": "Wolf",
}


def bake_static(mesh_ob):
    """Apply the armature pose and return a clean static mesh object."""
    deps = bpy.context.evaluated_depsgraph_get()
    eval_ob = mesh_ob.evaluated_get(deps)
    me = bpy.data.meshes.new_from_object(eval_ob)
    new_ob = bpy.data.objects.new(mesh_ob.name + "_static", me)
    bpy.context.collection.objects.link(new_ob)
    new_ob.matrix_world = mesh_ob.matrix_world.copy()
    return new_ob


def main():
    cp.wipe_scene()
    image = bpy.data.images.load(
        cp.write_strip_palette(TEX_OUT, BANDS, COLORS, seed=909090),
        check_existing=False)
    image.name = "T_Wildlife_Apocalypse"
    image.colorspace_settings.name = 'sRGB'

    manifest = []
    for src in sorted(NAMES):
        path = os.path.join(SRC, src + ".fbx")
        if not os.path.exists(path):
            print("MISSING", path)
            continue
        meshes, arm, new = cp.import_fbx(path)
        mesh_ob = meshes[0]
        static = bake_static(mesh_ob)

        # drop the source rig and skinned mesh
        for o in list(bpy.data.objects):
            if o is not static:
                bpy.data.objects.remove(o, do_unlink=True)

        static.name = NAMES[src]
        cp.ensure_texture(static, image)
        tris = len(static.data.loop_triangles)
        # rotate from the pack's -X facing to Blender -Y (Unity +Z)
        dims = cp.prepare_static(static, rotate_z=90)
        name = "wild_" + src
        exported = cp.export_static(static, name, OUT)
        manifest.append(dict(
            source=src, name=NAMES[src], fbx=os.path.basename(exported),
            tris=tris, size=[round(d, 2) for d in dims]))
        print(f"[animal] {NAMES[src]:10s} -> {name:12s} tris {tris:5d} "
              f"size {dims[0]:.2f} x {dims[1]:.2f} x {dims[2]:.2f} m")

    with open(os.path.join(BASE, "animals_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print("DONE", len(manifest), "animals")


main()

