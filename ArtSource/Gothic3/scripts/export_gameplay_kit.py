"""Export the interactive Unity variants without modifying the catalog blend."""

from pathlib import Path
import math
import sys

import bpy
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from g3_env_common import Builder, setup_materials
from g3_env_buildings import build_bed, build_hut, build_lodge, _door_leaf, _window, _window_wall
from g3_env_caves import build_cave_entrance, build_mine_entrance, _disk, _rock_tube
from g3_env_weapons import build_bow, build_crossbow, build_fishing_rod, build_rifle

OUT = HERE.parents[2] / "Assets" / "Art" / "Gothic3" / "Models" / "Gameplay"


def convert(builder, rows):
    builder.transform(Matrix((*rows, (0, 0, 0, 1))))
    return builder


def build_axe(m):
    axe = Builder("Taiga_FieldAxe", [m["wood_dark"], m["iron_dark"], m["iron"], m["leather"]])
    axe.add_tube([(0, 0, -0.14), (0.016, 0, 0.13), (0.04, 0, 0.43), (0.036, 0, 0.57)],
                 [0.027, 0.023, 0.020, 0.022], sides=8, mat=0, cap=True, seed=1281)
    axe.add_tube([(0, 0, -0.12), (0.011, 0, 0.09)], [0.030, 0.027],
                 sides=8, mat=3, cap=True, seed=1282)
    outline = [(0.014, 0.46), (0.11, 0.44), (0.217, 0.395), (0.263, 0.43),
               (0.274, 0.495), (0.248, 0.548), (0.111, 0.545), (0.014, 0.565)]
    n = len(outline)
    verts = [(x, side * (0.026 if x < 0.17 else 0.008), z)
             for side in (-1, 1) for x, z in outline]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    axe.add(verts, faces, [1, 1, *(2 if 2 <= i <= 4 else 1 for i in range(n))])
    axe.add_box((-0.022, 0, 0.512), (0.068, 0.058, 0.092), mat=1, uv=0.8)
    axe.recalc = True
    return axe


def build_projectile(m, bolt):
    shot = Builder("Taiga_Bolt" if bolt else "Taiga_Arrow",
                   [m["wood_planks"], m["iron_dark"], m["feather_light"]])
    length = 0.44 if bolt else 0.72
    radius = 0.007 if bolt else 0.004
    shot.add_tube([(0, 0, 0), (0, -length, 0)], [radius, radius],
                  sides=6, mat=0, cap=True)
    shot.add_cone((0, -length + 0.04, 0), (0, -length - 0.065, 0),
                  radius * 2.7, sides=5, mat=1)
    for yaw in (0.0, 1.0472, 2.0944):
        angle = Matrix.Rotation(yaw, 3, "Y")
        fan = [angle @ Vector(p) for p in ((0, -0.025, 0), (0, -0.045, 0.023),
                                               (0, -0.098, 0.019), (0, -0.135, 0))]
        shot.add(fan, [(0, 1, 2, 3), (3, 2, 1, 0)], 2)
    return shot


def build_door(m):
    door = Builder("Taiga_DoorLeaf", [m["wood_planks"], m["iron"]])
    _door_leaf(door, (0, 0, 0), 1.0, 2.1, 0.0, 0, 1, planks=5, handle=True)
    for z in (0.44, 1.62):
        door.add_box((0.30, -0.049, z), (0.60, 0.024, 0.053), mat=1)
    return door


def build_workshop(m):
    workshop = Builder("Taiga_Workshop", [m["wood_planks"], m["wood_dark"], m["stone"],
                                         m["roof_shingles"], m["window_dark"]])
    front, side, floor, eave = 1.85, 2.4, 0.43, 2.80
    workshop.add_box((0, 0, floor / 2), (2 * side, 2 * front, floor), mat=2)
    workshop.add_box((0, 0, floor + 0.025), (2 * side, 2 * front, 0.05), mat=0)
    _window_wall(workshop, -side, -0.70, -front, floor, eave, [(-1.55, 1.70, 0.92, 0.80)])
    _window_wall(workshop, 0.70, side, -front, floor, eave, [(1.55, 1.70, 0.92, 0.80)])
    _window_wall(workshop, -side, side, front, floor, eave + 0.61, [(0.1, 1.77, 1.25, 0.75)])
    workshop.add_box((0, -front, 2.73), (1.4, 0.22, 0.14), mat=1)
    for x in (-side, side):
        workshop.add_box((x, 0, (floor + eave) / 2), (0.20, 2 * front, eave - floor), mat=0)
        slope = [(-0.105 + x, -front, eave), (-0.105 + x, front, eave),
                 (-0.105 + x, front, eave + 0.61), (0.105 + x, -front, eave),
                 (0.105 + x, front, eave), (0.105 + x, front, eave + 0.61)]
        workshop.add(slope, [(2, 1, 0), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], 0)
        for y in (-front, front):
            workshop.add_box((x, y, 1.53), (0.25, 0.24, 2.28), mat=1, uv=1.3)
    rise, run = 0.61, 2 * front
    workshop.add_box((0, 0, eave + rise / 2 + 0.06), (5.5, math.hypot(rise, run) + 0.8, 0.19),
                     rotation=(math.atan2(rise, run), 0, 0), mat=3, uv=1.4)
    for x in (-1.55, 1.55):
        _window(workshop, (x, -front - 0.11, 1.70), 0.92, 0.80, "front", 4, 1)
    _window(workshop, (0.1, front + 0.11, 1.77), 1.25, 0.75, "back", 4, 1)
    for x in (-0.76, 0.76):
        workshop.add_box((x, -front - 0.01, 1.55), (0.14, 0.25, 2.26), mat=1)
    workshop.add_box((0, 1.28, 0.97), (2.4, 0.57, 0.14), mat=1, uv=1.3)
    for x in (-1.02, 1.02):
        workshop.add_box((x, 1.28, 0.70), (0.13, 0.41, 0.53), mat=0, uv=1.0)
    return workshop


def build_cave(m, mine):
    cave = build_mine_entrance(m, playable=True) if mine else build_cave_entrance(m, playable=True)
    rock, dark = (0, 1)
    # The portal material slot for the old dark plug is now an interior rock surface.
    cave.materials[dark] = m["cave_rock_dark"]
    floor = 0.30 if mine else 0.32
    path = [(0, 1.2, 1.66), (0, 3.2, 1.69), (0.18, 5.7, 1.77),
            (0.62, 8.0, 1.85), (0.72, 10.8, 1.91), (0.63, 13.8, 1.85),
            (0.50, 15.7, 1.72)]
    radii = [1.52, 1.53, 1.64, 2.16, 2.8, 2.75, 2.2]
    _rock_tube(cave, path, radii, [r + 0.62 for r in radii], 16,
               1290 if mine else 1291, rock, dark, rock, noise=0.105,
               ring_scale=(1.02, 0.98), uv_tiles=(5.5, 8.0))
    _disk(cave, (0.50, 15.65, 1.72), 2.50, dark, 0.30, 18)
    # A level, continuous walkable strip joins the cut in the entrance to the chamber.
    strip = []
    for (x, y, _), width in zip(path, radii):
        strip.extend(((x - width, y - 0.16, floor), (x + width, y - 0.16, floor)))
    start = len(strip) - 2
    strip.extend(((path[-1][0] - 2.20, 16.65, floor), (path[-1][0] + 2.20, 16.65, floor)))
    for i in range(0, start + 1, 2):
        points = (strip[i], strip[i + 1], strip[i + 3], strip[i + 2])
        cave.add(points, [(0, 1, 2, 3)], dark, [(p[0] * 0.6, p[1] * 0.6) for p in points])
    cave.add_box((0.24, 8.85, 0.13), (2.5, 15.6, 0.27), mat=dark, uv=0.45)
    for i, (x, y) in enumerate(((-1.5, 9.7), (2.1, 10.9), (-1.85, 12.4), (2.35, 13.7))):
        cave.add_rock(Vector((x, y, floor + 0.01)), (0.5, 0.68, 0.75),
                      seed=1300 + i, subdiv=2, mat=rock, moss=False, uv_scale=0.33)
    if mine:
        for y, center in ((3.2, 0), (6.8, 0.4), (10.3, 0.67)):
            for x in (center - 1.12, center + 1.12):
                cave.add_box((x, y, 1.39), (0.20, 0.22, 2.21), mat=2, uv=1.1)
            cave.add_box((center, y, 2.53), (2.48, 0.25, 0.22), mat=2, uv=1.2)
    else:
        for i, (x, y, z) in enumerate(((-0.96, 6.8, 2.95), (1.20, 8.5, 3.31),
                                       (-1.62, 11.1, 3.7), (1.42, 12.8, 3.72))):
            cave.add_cone((x, y, z), (x + 0.13, y + 0.09, z - 0.60),
                          0.22 + (i % 2) * 0.11, sides=7, mat=dark)
    return cave


def main(only=None):
    OUT.mkdir(parents=True, exist_ok=True)
    names = setup_materials()
    bow = convert(build_bow(names, rigged=True), ((0, -0.50, 0, 0), (-0.50, 0, 0, 0.11),
                                                  (0, 0, 0.50, -0.475)))
    crossbow = convert(build_crossbow(names, rigged=True), ((0.61, 0, 0, 0), (0, -0.61, 0, 0),
                                                            (0, 0, 0.61, -0.095)))
    rifle = convert(build_rifle(names), ((0.59, 0, 0, 0), (0, -0.59, 0, -0.12), (0, 0, 0.59, -0.10)))
    rod = convert(build_fishing_rod(names, rigged=True), ((0, 0.82, 0, 0), (0, 0, -0.82, 0.20),
                                                          (0.47, 0, 0, 0)))
    lodge = build_lodge(names, playable=True)
    hut = convert(build_hut(names, playable=True), ((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1.30, 0)))
    assets = {
        "Taiga_FieldAxe": build_axe(names),
        "Taiga_HuntingBow": bow,
        "Taiga_StockCrossbow": crossbow,
        "Taiga_HuntingRifle": rifle,
        "Taiga_ReelRod": rod,
        "Taiga_Arrow": build_projectile(names, False),
        "Taiga_Bolt": build_projectile(names, True),
        "Taiga_Lodge": lodge,
        "Taiga_Hut": hut,
        "Taiga_Workshop": build_workshop(names),
        "Taiga_DoorLeaf": build_door(names),
        "Taiga_Bed": build_bed(names),
        "Taiga_Cave": build_cave(names, False),
        "Taiga_Mine": build_cave(names, True),
    }
    collection = bpy.data.collections.new("Temporary Unity exports")
    bpy.context.scene.collection.children.link(collection)
    selected = list(bpy.context.selected_objects)
    active = bpy.context.view_layer.objects.active
    try:
        bpy.ops.object.select_all(action="DESELECT")
        for name, builder in assets.items():
            if only is not None and name not in only:
                continue
            builder.name = name
            model = builder.build(collection)
            model.select_set(True)
            bpy.context.view_layer.objects.active = model
            try:
                bpy.ops.export_scene.fbx(filepath=str(OUT / (name + ".fbx")),
                                         use_selection=True, object_types={"MESH"}, path_mode="STRIP",
                                         axis_forward="-Z", axis_up="Y", apply_unit_scale=False,
                                         apply_scale_options="FBX_SCALE_NONE", add_leaf_bones=False)
            finally:
                mesh = model.data
                bpy.data.objects.remove(model, do_unlink=True)
                bpy.data.meshes.remove(mesh)
    finally:
        bpy.data.collections.remove(collection)
        for model in selected:
            model.select_set(True)
        bpy.context.view_layer.objects.active = active
    print(f"Exported {len(assets) if only is None else len(assets.keys() & only)} Unity gameplay models to {OUT}")


if __name__ == "__main__":
    main()
