"""Turn the Craftpix farming crops into Perimeter's feral spore-garden props.

Run:
    blender --background --factory-startup --python build_crops.py

The pack ships as 64x64 palette strips, so the restyle is mostly a palette
shift (sun-bleached greens, rust, violet spores) plus a handful of fungal
growths on the larger plants.  Output is metric, origin at the footprint
centre, and ready to instance in Unity.
"""

import json
import math
import os
import random
import sys

import bpy
from mathutils import Vector

BASE = r"D:/UnityProjects/WEB/Perimeter/ArtSource/Craftpix"
PACK = BASE + "/craftpix-891167-free-farming-crops-3d-low-poly-models"
SRC = PACK + "/fbx"
OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Models/Crops"
TEX_OUT = r"D:/UnityProjects/WEB/Perimeter/Assets/Art/Textures/T_Crops_Apocalypse.png"
if BASE not in sys.path:
    sys.path.insert(0, BASE)

import craftpix_common as cp
import importlib
importlib.reload(cp)

BANDS = [(0, 5), (6, 13), (14, 19), (20, 25), (26, 29), (30, 34),
         (35, 38), (39, 43), (44, 49), (50, 56), (57, 63)]
COLORS = [
    "6E8C52",  # 0  feral leaf green
    "5A7050",  # 1  shadowed foliage
    "C67A34",  # 2  rust orange
    "A34A36",  # 3  rust red
    "7A5A8A",  # 4  spore violet
    "647A56",  # 5  secondary green
    "8E4A60",  # 6  bruised beet
    "C9A84E",  # 7  amber / cured grain
    "2A2A24",  # 8  black
    "5A4230",  # 9  wet soil
    "D8CFB8",  # 10 dirty cream
]
TITLES = {
    "artichoke": "Artichoke", "beet": "Beet", "brokoly": "Broccoli",
    "cabbage": "Cabbage", "carrot": "Carrot", "corn": "Corn",
    "corn2": "CornTall", "cucumber": "Cucumber", "eggplant": "Eggplant",
    "garlic": "Garlic", "grap": "Grapes", "grap2": "GrapesTrellis",
    "onion": "Onion", "pepper": "Pepper", "poppy": "Poppy",
    "potato": "Potato", "pumpkin": "Pumpkin",
    "sunflowe_broken": "SunflowerBroken", "sunflower": "Sunflower",
    "tomato": "Tomato", "wheat1": "Wheat", "wheat2": "WheatShort",
}
SPORES = {
    "pumpkin": ("amber", 3), "corn": ("violet", 3), "corn2": ("violet", 2),
    "cabbage": ("violet", 3), "tomato": ("amber", 2),
    "sunflowe_broken": ("violet", 3), "potato": ("amber", 2),
}


def band_v(band):
    r0, r1 = BANDS[band]
    return 1.0 - (((r0 + r1 + 1) * 0.5) / 64.0)


def _cap_band(kind):
    return 7


def add_mushroom(verts, faces, uvs, loc, radius, height, kind, seed):
    """Append a low-poly spore cap (stem + dome) to the accumulation buffers."""
    rng = random.Random(seed)
    base = len(verts)
    seg = 6
    stem_r = radius * 0.30
    stem_h = height * 0.55
    # stem
    for i in range(seg):
        a = math.tau * i / seg
        verts.append((loc[0] + math.cos(a) * stem_r, loc[1] + math.sin(a) * stem_r, loc[2]))
    for i in range(seg):
        a = math.tau * i / seg
        verts.append((loc[0] + math.cos(a) * stem_r * 0.8, loc[1] + math.sin(a) * stem_r * 0.8,
                      loc[2] + stem_h))
    for i in range(seg):
        j = (i + 1) % seg
        faces.append([base + i, base + j, base + seg + j, base + seg + i])
        uvs.append([(0.2, band_v(10))] * 4)
    # cap: two rings + point
    cap_base = len(verts)
    for ring, (rr, zz) in enumerate(((radius, stem_h * 0.92), (radius * 0.66, stem_h + height * 0.30))):
        for i in range(seg):
            a = math.tau * i / seg
            verts.append((loc[0] + math.cos(a) * rr, loc[1] + math.sin(a) * rr,
                          loc[2] + zz + rng.uniform(-0.005, 0.005)))
    top = len(verts)
    verts.append((loc[0], loc[1], loc[2] + stem_h + height * 0.55))
    band = _cap_band(kind)
    for i in range(seg):
        j = (i + 1) % seg
        faces.append([base + seg + i, base + seg + j, cap_base + seg + j, cap_base + seg + i])
        uvs.append([(0.3, band_v(10))] * 4)
        faces.append([cap_base + i, cap_base + j, cap_base + seg + j, cap_base + seg + i])
        uvs.append([(0.4, band_v(band))] * 4)
        faces.append([cap_base + seg + i, cap_base + seg + j, top])
        uvs.append([(0.5, band_v(band))] * 3)


def spore_cluster(ob, kind, count, seed):
    me = ob.data
    verts = [v.co.copy() for v in me.vertices]
    faces = [list(p.vertices) for p in me.polygons]
    # seed UVs for the original faces so the join keeps valid bands
    uvl = me.uv_layers.active.data
    uvs = [[tuple(uvl[li].uv) for li in p.loop_indices] for p in me.polygons]

    xs = [v.x for v in verts]
    ys = [v.y for v in verts]
    zs = [v.z for v in verts]
    rx = (max(xs) - min(xs)) * 0.5
    ry = (max(ys) - min(ys)) * 0.5
    top = max(zs)
    rng = random.Random(seed)
    for i in range(count):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0.2, 0.65)
        loc = (math.cos(a) * rx * rr, math.sin(a) * ry * rr, top * rng.uniform(0.22, 0.52))
        add_mushroom(verts, faces, uvs, loc, rng.uniform(0.028, 0.05),
                     rng.uniform(0.045, 0.08), kind, seed + i)

    new_me = bpy.data.meshes.new(ob.data.name + "_spores")
    new_me.from_pydata(verts, [], faces)
    new_me.validate()
    new_me.update()
    uv = new_me.uv_layers.new(name="map1")
    for poly, loop_uvs in zip(new_me.polygons, uvs):
        for li, uvco in zip(poly.loop_indices, loop_uvs):
            uv.data[li].uv = uvco
    for mat in ob.data.materials:
        new_me.materials.append(mat)
    ob.data = new_me
    for poly in ob.data.polygons:
        poly.use_smooth = False


def main():
    cp.wipe_scene()
    image = bpy.data.images.load(
        cp.write_strip_palette(TEX_OUT, BANDS, COLORS, seed=424242),
        check_existing=False)
    image.name = "T_Crops_Apocalypse"
    image.colorspace_settings.name = 'sRGB'

    manifest = []
    for i, src in enumerate(sorted(TITLES)):
        path = os.path.join(SRC, src + ".fbx")
        if not os.path.exists(path):
            print("MISSING", path)
            continue
        meshes, arm, new = cp.import_fbx(path)
        # join multi-part plants into one prop
        ob = meshes[0]
        if len(meshes) > 1:
            bpy.ops.object.select_all(action='DESELECT')
            for m in meshes:
                m.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.join()
        ob.name = "SM_Crop_" + TITLES[src]
        cp.ensure_texture(ob, image)
        tris = len(ob.data.loop_triangles)

        if src in SPORES:
            kind, count = SPORES[src]
            spore_cluster(ob, kind, count, seed=100 + i)
        dims = cp.prepare_static(ob, rotate_z=0)
        exported = cp.export_static(ob, ob.name, OUT)
        tris2 = len(ob.data.loop_triangles)
        manifest.append(dict(
            source=src, name=ob.name, tris=tris2,
            size=[round(d, 2) for d in dims],
            spores=SPORES.get(src, (None, 0))[1],
            fbx=os.path.basename(exported)))
        print(f"[crop] {ob.name:26s} tris {tris} -> {tris2}  "
              f"size {dims[0]:.2f} x {dims[1]:.2f} x {dims[2]:.2f} m")

    with open(os.path.join(BASE, "crops_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print("DONE", len(manifest), "crops")


main()
