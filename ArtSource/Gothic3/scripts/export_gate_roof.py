"""Keep the existing gate and fit a new plank roof to its gable."""

import math
from pathlib import Path
import sys

import bmesh
import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from g3_env_common import Builder


def remove_old_roof(obj):
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    pending = set(mesh.verts)
    discard = []
    try:
        while pending:
            start = pending.pop()
            stack = [start]
            island = []
            while stack:
                vert = stack.pop()
                island.append(vert)
                for edge in vert.link_edges:
                    neighbor = edge.other_vert(vert)
                    if neighbor in pending:
                        pending.remove(neighbor)
                        stack.append(neighbor)
            faces = {face for vert in island for face in vert.link_faces}
            materials = [obj.material_slots[face.material_index].material.name for face in faces]
            points = [obj.matrix_world @ vert.co for vert in island]
            elevated_beam = min(p.z for p in points) > 4.15 and max(p.x for p in points) - min(p.x for p in points) > 5
            if materials and (all(name.startswith("G3_Roof_Shingles") for name in materials)
                              or elevated_beam and all(name.startswith("G3_Wood_Dark") for name in materials)):
                discard.extend(island)
        if not discard:
            raise RuntimeError("The original gate roof sections were not found.")
        bmesh.ops.delete(mesh, geom=discard, context="VERTS")
        mesh.to_mesh(obj.data)
    finally:
        mesh.free()


def roof(materials):
    builder = Builder("GatePlanks", materials)
    pitch = math.atan2(1.40, 2.45)
    span, depth, ridge_height = 2.58, 2.36, 5.43
    length = span / math.cos(pitch)
    for side in (-1, 1):
        rotation = (0, side * pitch, 0)
        height = ridge_height - span * math.tan(pitch) / 2
        builder.add_box((side * span / 2, 0, height - 0.065), (length, depth, 0.105),
                        rotation=rotation, mat=1, uv=0.65)
        for row in range(12):
            width = depth / 12
            y = -depth / 2 + (row + 0.5) * width
            builder.add_box((side * span / 2, y, height + 0.02), (length, width - 0.008, 0.044),
                            rotation=rotation, mat=0, uv=0.60 + (row % 3) * 0.07)
        for y in (-0.86, 0.86):
            builder.add_box((side * span / 2, y, height - 0.15), (length, 0.16, 0.15),
                            rotation=rotation, mat=1, uv=0.7)
    builder.add_box((0, 0, ridge_height + 0.04), (0.24, depth + 0.09, 0.12), mat=1, uv=0.7)
    return builder


def main():
    assets = HERE.parents[2] / "Assets" / "Art" / "Gothic3" / "Models"
    before = set(bpy.data.objects)
    selected = list(bpy.context.selected_objects)
    previous_active = bpy.context.view_layer.objects.active
    try:
        bpy.ops.import_scene.fbx(filepath=str(HERE.parent / "Exports" / "G3_Gate.fbx"))
        gate = next(obj for obj in set(bpy.data.objects) - before if obj.type == "MESH")
        remove_old_roof(gate)
        for slot in gate.material_slots:
            name = slot.material.name.rsplit(".", 1)[0] if slot.material.name[-4:-3] == "." else slot.material.name
            canonical = bpy.data.materials.get(name)
            if canonical is not None:
                slot.material = canonical
        slots = [slot.material.name for slot in gate.material_slots]
        parts = roof([next(name for name in slots if name.startswith(prefix))
                      for prefix in ("G3_Roof_Shingles", "G3_Wood_Dark")])
        planks = parts.build(gate.users_collection[0])
        bpy.ops.object.select_all(action="DESELECT")
        gate.select_set(True)
        planks.select_set(True)
        bpy.context.view_layer.objects.active = gate
        bpy.ops.object.join()
        gate.name = "G3_Gate_Gabled"
        bpy.ops.export_scene.fbx(filepath=str(assets / "G3_Gate_Gabled.fbx"),
                                 use_selection=True, object_types={"MESH"}, path_mode="STRIP",
                                 axis_forward="-Z", axis_up="Y", add_leaf_bones=False)
    finally:
        for obj in set(bpy.data.objects) - before:
            bpy.data.objects.remove(obj, do_unlink=True)
        for obj in selected:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = previous_active


if __name__ == "__main__":
    main()
