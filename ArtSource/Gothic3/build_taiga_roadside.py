"""Build the original roadside meshes and export them through Blender MCP."""

import math
import random
from pathlib import Path

import bpy
from mathutils import Vector

PROJECT = Path(__file__).resolve().parents[2]
EXPORT = PROJECT / "Assets/Art/Gothic3/Models"
SOURCE = PROJECT / "ArtSource/Gothic3/Perimeter_Taiga_Roadside.blend"
RNG = random.Random(22064)
MATERIAL_COLORS = (
    ("Timber", (0.25, 0.15, 0.085, 1)),
    ("Shingles", (0.23, 0.20, 0.15, 1)),
    ("Mossy stone", (0.31, 0.32, 0.24, 1)),
    ("Fern", (0.19, 0.23, 0.055, 1)),
)


class Model:
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.materials = []
        self.uvs = []
        self.colors = []

    def face(self, points, material, uv=None, colors=None):
        first = len(self.vertices)
        self.vertices.extend(points)
        self.faces.append(tuple(range(first, first + len(points))))
        self.materials.append(material)
        self.uvs.extend(uv or [(point[0], point[2]) for point in points])
        self.colors.extend(colors or [(1, 1, 1, 1)] * len(points))

    def beam(self, start, end, width, depth, material=0):
        start, end = Vector(start), Vector(end)
        direction = (end - start).normalized()
        axis = Vector((0, 1, 0)) if abs(direction.y) < 0.85 else Vector((1, 0, 0))
        side = direction.cross(axis).normalized() * width / 2
        up = direction.cross(side).normalized() * depth / 2
        section = (side + up, -side + up, -side - up, side - up)
        tip = RNG.uniform(0.86, 1.04)
        length = (end - start).length
        for i, offset in enumerate(section):
            next_offset = section[(i + 1) % 4]
            span = (next_offset - offset).length
            u = RNG.random()
            self.face(
                (start + offset, start + next_offset, end + next_offset * tip, end + offset * tip),
                material, [(u, 0), (u + span, 0), (u + span, length), (u, length)],
            )
        uv = [(0, 0), (width, 0), (width, depth), (0, depth)]
        self.face([start + offset for offset in reversed(section)], material, uv)
        self.face([end + offset * tip for offset in section], material, uv)

    def rock(self, center, scale, sides, angle=0):
        position = Vector(center)
        rings = []
        for h, taper in ((-0.15, 0.73), (0.14, 1), (0.67, 0.61)):
            ring = []
            for i in range(sides):
                a = angle + math.tau * i / sides
                jitter = RNG.uniform(0.83, 1.14)
                ring.append(position + Vector((
                    math.cos(a) * scale[0] * taper * jitter,
                    math.sin(a) * scale[1] * taper * jitter,
                    (h + RNG.uniform(-0.09, 0.10)) * scale[2],
                )))
            rings.append(ring)
        crest = position + Vector((scale[0] * 0.14, -scale[1] * 0.12, scale[2] * 0.90))
        for i in range(sides):
            j = (i + 1) % sides
            for low, high in zip(rings, rings[1:]):
                quad = (low[i], low[j], high[j], high[i])
                for triangle in ((quad[0], quad[1], quad[2]), (quad[0], quad[2], quad[3])):
                    self.rock_face(triangle)
            self.rock_face((rings[-1][i], rings[-1][j], crest))

    def rock_face(self, points):
        a, b, c = points
        normal = (b - a).cross(c - a).normalized()
        axis = max(range(3), key=lambda i: abs(normal[i]))
        u, v = [i for i in range(3) if i != axis]
        self.face(points, 2, [(point[u], point[v]) for point in points])

    def mesh(self, name, collection, materials):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices, [], self.faces)
        mesh.update()
        indices = sorted(set(self.materials))
        for index in indices:
            mesh.materials.append(materials[index])
        uv = mesh.uv_layers.new(name="UVMap")
        for loop, coords in zip(uv.data, self.uvs):
            loop.uv = coords
        if 3 in indices:
            color = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
            for loop, value in zip(color.data, self.colors):
                loop.color = value
        for polygon, material in zip(mesh.polygons, self.materials):
            polygon.material_index = indices.index(material)
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        return obj


def shelter():
    model = Model()
    # Doorway faces the trail on the low-eave, open side of the hut.
    for x in (-1.47, 1.47):
        for y in (-0.90, 0.90):
            model.beam((x, y, 0.08), (x, y, 2.29), 0.16, 0.18)
            model.rock((x, y, -0.04), (0.24, 0.24, 0.28), 5)
        model.beam((x, -1.02, 2.15), (x, 1.02, 2.15), 0.16, 0.19)
        model.beam((x, -0.94, 2.14), (x, 0, 3.12), 0.13, 0.15)
        model.beam((x, 0.94, 2.14), (x, 0, 3.12), 0.13, 0.15)
        model.beam((x, 0, 2.15), (x, 0, 3.09), 0.10, 0.12)
        model.beam((x, -0.9, 1.56), (x, -0.44, 2.16), 0.11, 0.11)
        for row in range(2):
            for i in range(3):
                model.rock((x, -0.45 + i * 0.54 + row * 0.09, row * 0.24),
                           (0.20, RNG.uniform(0.27, 0.32), 0.31), 5)
    for y in (-0.9, 0.9):
        model.beam((-1.68, y, 2.21), (1.68, y, 2.21), 0.18, 0.17)
    for row in range(2):
        for i in range(7):
            model.rock((-1.37 + i * 0.43 + row * 0.10, 0.93, row * 0.22),
                       (RNG.uniform(0.22, 0.28), 0.18, 0.30), 5)
    for i in range(13):
        x = (i - 6) * 0.222
        model.beam((x, 0.94, 0.43), (x + RNG.uniform(-0.023, 0.023), 0.94, 2.16),
                   RNG.uniform(0.226, 0.243), 0.092)
    for x in (-1.45, 1.45):
        model.beam((x, -0.91, 0.51), (x, 0.92, 0.55), 0.14, 0.10)
        model.beam((x, -0.91, 0.66), (x, 0.92, 0.70), 0.13, 0.10)
    for x in (-1.2, 1.2):
        model.beam((x, 0.52, 0.03), (x, 0.52, 0.47), 0.12, 0.14)
    for y in (0.32, 0.54, 0.76):
        model.beam((-1.37, y, 0.44), (1.38, y, 0.44), 0.20, 0.075)
    model.beam((-1.89, 0, 3.15), (1.89, 0, 3.15), 0.18, 0.12, 1)
    # Three lapped courses, slim nonuniform planks, and a capped ridge.
    for side in (-1, 1):
        for course in range(3):
            a = course * 0.43
            b = min(1.37, a + 0.55)
            for i in range(13):
                x = -1.83 + i * 0.28 + RNG.uniform(-0.014, 0.014)
                offset = RNG.uniform(-0.018, 0.045)
                model.beam((x, side * a, 3.14 - 0.79 * a + offset),
                           (x + RNG.uniform(-0.025, 0.025), side * b, 3.14 - 0.79 * b + offset),
                           RNG.uniform(0.274, 0.294), 0.045, 1)
    return model


def fence():
    model = Model()
    for x in (-1.03, 1.03):
        model.beam((x, 0, -0.18), (x + RNG.uniform(-0.07, 0.07), 0.02, 0.96),
                   0.15, 0.17)
    model.beam((-1.26, -0.04, 0.37), (1.24, -0.06, 0.50), 0.11, 0.14)
    model.beam((-1.18, 0.02, 0.73), (1.26, 0.06, 0.79), 0.12, 0.13)
    return model


def rocks():
    model = Model()
    model.rock((-0.19, 0.03, 0), (0.78, 0.53, 0.79), 7, 0.2)
    model.rock((0.59, -0.16, -0.03), (0.40, 0.32, 0.37), 6, 0.6)
    return model


def fern():
    model = Model()
    for i in range(7):
        theta = math.tau * i / 7 + RNG.uniform(-0.16, 0.16)
        center = Vector((math.cos(theta), math.sin(theta), 0))
        across = Vector((-center.y, center.x, 0))
        reach = RNG.uniform(0.36, 0.65)
        height = RNG.uniform(0.28, 0.53)

        def spine(t):
            return center * (reach * t) + Vector((0, 0, height * math.sin(2.05 * t)))

        for segment in range(5):
            a, b = spine(segment / 5), spine((segment + 1) / 5)
            stem = [a - across * 0.007, b - across * 0.005,
                    b + across * 0.005, a + across * 0.007]
            color = (0.20, 0.18, 0.047, 1)
            model.face(stem, 3, colors=[color] * 4)
            for side in (-1, 1):
                spread = (0.13 - 0.017 * segment) * RNG.uniform(0.79, 1.11)
                root = a.lerp(b, 0.32)
                mid = root + across * (side * spread * 0.55) + center * 0.024
                tip = root + across * (side * spread) + center * (0.055 - segment * 0.003)
                tip.z -= 0.022
                margin = center * (0.022 - segment * 0.002)
                dark = (0.078, 0.121, 0.021, 1)
                light = (0.18 + segment * 0.013, 0.23 + segment * 0.012, 0.046, 1)
                points = [root, mid - margin, tip, mid + margin]
                if side < 0:
                    points.reverse()
                model.face(points, 3, colors=[dark, light, light, dark])
    # The foliage uses a single two-sided Unity material.
    return model


def sedge():
    model = Model()
    for i in range(11):
        theta = math.tau * i / 11 + RNG.uniform(-0.23, 0.23)
        forward = Vector((math.cos(theta), math.sin(theta), 0))
        side = Vector((-forward.y, forward.x, 0))
        root = forward * RNG.uniform(0.018, 0.095)
        height = RNG.uniform(0.18, 0.54)
        lean = RNG.uniform(0.08, 0.20)
        width = RNG.uniform(0.012, 0.030)
        middle = root + forward * lean * 0.34 + Vector((0, 0, height * 0.64))
        tip = root + forward * lean + Vector((0, 0, height))
        shade = RNG.uniform(0.80, 1.20)
        dark = (0.085 * shade, 0.103 * shade, 0.023, 1)
        light = (0.28 * shade, 0.31 * shade, 0.071, 1)
        model.face([root - side * width, root + side * width, middle + side * width * 0.44,
                    middle - side * width * 0.44], 3, colors=[dark, dark, light, light])
        model.face([middle - side * width * 0.44, middle + side * width * 0.44, tip],
                   3, colors=[light, light, light])
    return model


def meadow_grass():
    model = Model()
    rng = random.Random(4127)
    # Uneven tussock with narrow inner blades and longer blades that lean out.
    for i in range(31):
        angle = i * 2.399963 + rng.uniform(-0.3, 0.3)
        outward = Vector((math.cos(angle), math.sin(angle), 0))
        side = Vector((-outward.y, outward.x, 0))
        radius = math.sqrt(rng.random())
        root = Vector((outward.x * radius * 0.59, outward.y * radius * 0.42, -0.018))
        height = rng.uniform(0.20, 0.62) * (1.08 - 0.31 * radius)
        lean = rng.uniform(0.08, 0.31)
        width = rng.uniform(0.023, 0.051)
        mid = root + outward * lean * 0.28 + Vector((0, 0, height * 0.62))
        tip = root + outward * lean + side * rng.uniform(-0.041, 0.041) + Vector((0, 0, height))
        brightness = rng.uniform(0.76, 1.15)
        bottom = (0.13 * brightness, 0.17 * brightness, 0.036, 1)
        middle = (0.26 * brightness, 0.40 * brightness, 0.105, 1)
        top = (0.46, 0.40, 0.16, 1) if i % 6 == 0 else (0.35 * brightness, 0.47 * brightness, 0.13, 1)
        model.face([root - side * width, root + side * width, mid + side * width * 0.45,
                    mid - side * width * 0.45], 3, colors=[bottom, bottom, middle, middle])
        model.face([mid - side * width * 0.45, mid + side * width * 0.45, tip],
                   3, colors=[middle, middle, top])
    return model


def shrub(reduced=False):
    model = Model()
    rng = random.Random(74801)
    bark = (0.16, 0.108, 0.049, 1)
    for i in range(9):
        angle = i * 2.399963 + rng.uniform(-0.3, 0.3)
        outward = Vector((math.cos(angle), math.sin(angle), 0))
        across = Vector((-outward.y, outward.x, 0))
        reach = rng.uniform(0.39, 0.95)
        height = rng.uniform(0.57, 1.26)
        root = outward * rng.uniform(0, 0.11)
        elbow = outward * reach * 0.48 + Vector((0, 0, height * 0.48))
        end = outward * reach + Vector((0, 0, height))
        stems = ((root, elbow, 0.035, 0.018), (elbow, end, 0.018, 0.003))
        for a, b, start_width, end_width in (stems[:1] if reduced else stems):
            for side in (across, across.lerp(outward, 0.72).normalized()):
                model.face([a - side * start_width, a + side * start_width,
                            b + side * end_width, b - side * end_width], 3, colors=[bark] * 4)

        for j in range(6):
            t = 0.32 + j * 0.13
            center = root.lerp(elbow, t * 2) if t < 0.5 else elbow.lerp(end, (t - 0.5) * 2)
            for k in range(3):
                direction_angle = angle + k * math.tau / 3 + j * 0.95 + rng.uniform(-0.17, 0.17)
                face_out = Vector((math.cos(direction_angle), math.sin(direction_angle), rng.uniform(-0.32, 0.40)))
                face_side = Vector((-face_out.y, face_out.x, rng.uniform(-0.34, 0.34))).normalized()
                base = center + Vector((rng.uniform(-0.07, 0.07), rng.uniform(-0.07, 0.07), rng.uniform(-0.06, 0.06)))
                length = rng.uniform(0.22, 0.39) * (1.0 - t * 0.15)
                width = length * rng.uniform(0.34, 0.52)
                tint = rng.uniform(0.61, 1.10)
                if reduced and (j + 2 * k + i) % 3:
                    continue
                if reduced:
                    length *= 1.37
                    width *= 1.31
                tip = base + face_out * length
                ridge = base + face_out * length * 0.48 + Vector((0, 0, length * 0.09))
                left = ridge - face_side * width
                right = ridge + face_side * width
                dark = (0.08 * tint, 0.16 * tint, 0.036, 1)
                light = (0.21 * tint, 0.31 * tint, 0.086, 1)
                model.face([base, left, tip, ridge], 3, colors=[dark, dark, light, light])
                model.face([base, ridge, tip, right], 3, colors=[dark, light, light, dark])
    return model


def shrub_far():
    return shrub(reduced=True)



def build():
    window = bpy.context.window
    previous_scene = window.scene
    scene = bpy.data.scenes.new("Perimeter Taiga Roadside")
    collection = scene.collection
    materials = []
    for name, color in MATERIAL_COLORS:
        material = bpy.data.materials.new(name)
        material.diffuse_color = color
        materials.append(material)
    EXPORT.mkdir(parents=True, exist_ok=True)
    try:
        window.scene = scene
        for index, (name, create) in enumerate((
            ("Taiga_TrailShelter", shelter), ("Taiga_SplitRail", fence),
            ("Taiga_MossRocks", rocks), ("Taiga_Fern", fern), ("Taiga_Sedge", sedge),
            ("Taiga_MeadowGrass", meadow_grass), ("Taiga_Shrub", shrub), ("Taiga_Shrub_Far", shrub_far),
        )):
            obj = create().mesh(name, collection, materials)
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(
                filepath=str(EXPORT / (name + ".fbx")), use_selection=True,
                object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                bake_anim=False, add_leaf_bones=False, use_triangles=True,
                apply_scale_options="FBX_SCALE_UNITS",
            )
            obj.select_set(False)
            obj.location.x = 4.5 * index
            obj.data.calc_loop_triangles()
            print(f"{name}: {len(obj.data.loop_triangles)} triangles, {len(obj.data.materials)} materials")
        bpy.data.libraries.write(str(SOURCE), {scene}, compress=True)
    finally:
        window.scene = previous_scene
        for obj in list(collection.objects):
            mesh = obj.data
            bpy.data.objects.remove(obj, do_unlink=True)
            bpy.data.meshes.remove(mesh)
        bpy.data.scenes.remove(scene)
        for material in materials:
            bpy.data.materials.remove(material)


if __name__ == "__main__":
    build()

