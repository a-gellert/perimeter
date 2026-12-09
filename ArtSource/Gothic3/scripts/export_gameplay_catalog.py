"""Refresh catalog previews from the FBX files shipped with the Unity project."""

from pathlib import Path
import re
import runpy
import sys

import bpy
from mathutils import Matrix

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
UNITY_MODELS = HERE.parents[2] / "Assets" / "Art" / "Gothic3" / "Models"
sys.path.insert(0, str(HERE))

from g3_env_common import setup_materials


MODELS = {
    "G3_Gate_Gabled": "buildings",
    "Taiga_Arrow": "arrows",
    "Taiga_Bed": "buildings",
    "Taiga_Bolt": "arrows",
    "Taiga_Cave": "caves",
    "Taiga_DoorLeaf": "buildings",
    "Taiga_FieldAxe": "weapons",
    "Taiga_HuntingBow": "weapons",
    "Taiga_HuntingRifle": "weapons",
    "Taiga_Hut": "buildings",
    "Taiga_Lodge": "buildings",
    "Taiga_Mine": "caves",
    "Taiga_ReelRod": "weapons",
    "Taiga_StockCrossbow": "weapons",
    "Taiga_Workshop": "buildings",
}


def import_model(name, materials, glass):
    directory = UNITY_MODELS if name == "G3_Gate_Gabled" else UNITY_MODELS / "Gameplay"
    previous = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(directory / (name + ".fbx")))
    imported = set(bpy.data.objects) - previous
    meshes = [obj for obj in imported if obj.type == "MESH"]
    if len(meshes) != 1:
        raise RuntimeError(f"Expected one mesh in {name}, found {len(meshes)}")
    model = meshes[0]
    model.data.transform(model.matrix_world)
    model.parent = None
    model.matrix_world = Matrix.Identity(4)
    model.name = name + "_Catalog"
    for slot in model.material_slots:
        key = re.sub(r"\.\d{3}$", "", slot.material.name)
        slot.material = glass if key == "G3_ENV_WindowDark" else materials[key]
    return model


def main(render_thumbnails=True):
    setup_materials()
    materials = {mat.name: mat for mat in bpy.data.materials}
    glass = bpy.data.materials.new("M_Taiga_WindowGlass")
    glass.use_nodes = True
    glass.surface_render_method = "BLENDED"
    shader = glass.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (0.55, 0.72, 0.73, 1)
    shader.inputs["Alpha"].default_value = 0.27
    shader.inputs["Roughness"].default_value = 0.16
    output = ROOT / "Catalog" / "models"
    output.mkdir(parents=True, exist_ok=True)
    entries = []
    for name, category in MODELS.items():
        model = import_model(name, materials, glass)
        bpy.ops.object.select_all(action="DESELECT")
        model.select_set(True)
        bpy.context.view_layer.objects.active = model
        bpy.ops.export_scene.gltf(filepath=str(output / (name + ".glb")), export_format="GLB",
                                  use_selection=True, export_animations=False, export_cameras=False,
                                  export_image_format="WEBP", export_image_quality=70)
        entries.append((model, category, name))

    if render_thumbnails:
        runpy.run_path(str(HERE / "render_catalog_thumbs.py"), init_globals={"CATALOG_UNITY_ASSETS": entries})


if __name__ == "__main__":
    main(render_thumbnails="--models-only" not in sys.argv)
