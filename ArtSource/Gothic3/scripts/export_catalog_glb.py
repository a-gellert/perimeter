#!/usr/bin/env python3
"""Export every environment asset as a self-contained GLB for the web viewer."""
from __future__ import annotations

import traceback
from pathlib import Path

import bpy

ROOT = Path(bpy.data.filepath).resolve().parent
OUT = ROOT / "Catalog" / "models"
OUT.mkdir(parents=True, exist_ok=True)

LIB = bpy.data.collections.get("G3_ENV_LIBRARY")
ASSETS = sorted([o for o in LIB.all_objects if o.type == "MESH"], key=lambda o: o.name)
print("GLB assets:", len(ASSETS))

ok = 0
fail = []
for ob in ASSETS:
    loc, rot, scl = ob.location.copy(), ob.rotation_euler.copy(), ob.scale.copy()
    ob.location = (0, 0, 0)
    ob.rotation_euler = (0, 0, 0)
    ob.scale = (1, 1, 1)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    try:
        bpy.ops.export_scene.gltf(
            filepath=str(OUT / (ob.name + ".glb")),
            export_format="GLB",
            use_selection=True,
            export_apply=False,
            export_image_format="WEBP",
            export_image_quality=70,
            export_cameras=False,
            export_lights=False,
            export_animations=False,
            export_yup=True,
        )
        ok += 1
    except Exception:
        fail.append(ob.name)
        print("FAILED", ob.name)
        print(traceback.format_exc())
    finally:
        ob.location, ob.rotation_euler, ob.scale = loc, rot, scl

files = list(OUT.glob("*.glb"))
total = sum(f.stat().st_size for f in files)
print("exported", ok, "of", len(ASSETS))
print("GLB files", len(files), "total MB", round(total / 1024 / 1024, 2))
if fail:
    print("failed", fail)
