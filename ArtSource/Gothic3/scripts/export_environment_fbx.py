#!/usr/bin/env python3
"""Re-export every environment asset as FBX (for Unity/other engines)."""
from __future__ import annotations

import traceback
from pathlib import Path

import bpy

ROOT = Path(bpy.data.filepath).resolve().parent
OUT = ROOT / "Exports" / "EnvironmentPack"
OUT.mkdir(parents=True, exist_ok=True)
LIB = bpy.data.collections.get("G3_ENV_LIBRARY")
ASSETS = sorted([o for o in LIB.all_objects if o.type == "MESH"], key=lambda o: o.name)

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
        bpy.ops.export_scene.fbx(
            filepath=str(OUT / (ob.name + ".fbx")),
            use_selection=True,
            object_types={"MESH"},
            path_mode="COPY",
            embed_textures=False,
            axis_forward="-Z",
            axis_up="Y",
        )
        ok += 1
    except Exception:
        fail.append(ob.name)
        print("FAILED", ob.name)
        print(traceback.format_exc())
    finally:
        ob.location, ob.rotation_euler, ob.scale = loc, rot, scl

print("FBX exported", ok, "of", len(ASSETS))
if fail:
    print("failed", fail)
