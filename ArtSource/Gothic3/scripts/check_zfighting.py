"""Detect coplanar overlapping faces (z-fighting) in the environment library.

Run inside Blender:
    runpy.run_path(r"...\\scripts\\check_zfighting.py", run_name="__main__")
"""
from __future__ import annotations

import math
from collections import defaultdict

import bpy
from mathutils import Vector

ROOT = bpy.data.collections.get("G3_ENV_LIBRARY")
if ROOT is None:
    raise RuntimeError("G3_ENV_LIBRARY not found")

EPS = 1e-6
AREA_EPS = 2.0e-4  # m^2
PLANE_EPS = 0.0015  # m


def poly_area(p):
    if len(p) < 3:
        return 0.0
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]
        x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return s * 0.5


def clip_convex(subject, clip):
    if poly_area(clip) < 0:
        clip = list(reversed(clip))
    if poly_area(subject) < 0:
        subject = list(reversed(subject))
    out = subject
    for i in range(len(clip)):
        a = clip[i]
        b = clip[(i + 1) % len(clip)]
        if not out:
            break
        inp = out
        out = []
        s = inp[-1]
        for e in inp:
            # cross product of (b-a) x (point-a)
            def side(p):
                return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])
            se = side(e)
            ss = side(s)
            if se >= -EPS:
                if ss < -EPS:
                    t = ss / (ss - se)
                    out.append((s[0] + (e[0] - s[0]) * t,
                                s[1] + (e[1] - s[1]) * t))
                out.append(e)
            elif ss >= -EPS:
                t = ss / (ss - se)
                out.append((s[0] + (e[0] - s[0]) * t,
                            s[1] + (e[1] - s[1]) * t))
            s = e
    return out


def basis(n):
    u = Vector((1, 0, 0))
    if abs(n.dot(u)) > 0.9:
        u = Vector((0, 1, 0))
    u = (u - n * u.dot(n)).normalized()
    v = n.cross(u).normalized()
    return u, v


def project(poly, n):
    u, v = basis(n)
    return [(p.dot(u), p.dot(v)) for p in poly]


def check_object(ob):
    me = ob.data
    mw = ob.matrix_world
    verts = [mw @ v.co for v in me.vertices]
    if len(me.polygons) < 2:
        return []
    groups = defaultdict(list)
    faces = []
    for poly in me.polygons:
        idx = list(poly.vertices)
        pts = [verts[i] for i in idx]
        n = poly.normal.copy()
        # world normal for uniform scales used by this kit
        n = (mw.to_3x3() @ n).normalized()
        d = n.dot(pts[0])
        key = (round(n.x, 3), round(n.y, 3), round(n.z, 3))
        groups[key].append(poly.index)
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts),
                     min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts),
                     max(p.z for p in pts)))
        faces.append((idx, pts, n, d, mn, mx, poly.area,
                      poly.material_index))

    hits = []
    for key, indices in groups.items():
        if len(indices) < 2:
            continue
        for a in range(len(indices)):
            ia = indices[a]
            ida, pa, na, da, mna, mxa, ara, mata = faces[ia]
            seta = set(ida)
            for b in range(a + 1, len(indices)):
                ib = indices[b]
                idb, pb, nb, db, mnb, mxb, arb, matb = faces[ib]
                if abs(da - db) > PLANE_EPS:
                    continue
                if (mxa.x < mnb.x - 1e-5 or mxb.x < mna.x - 1e-5 or
                        mxa.y < mnb.y - 1e-5 or mxb.y < mna.y - 1e-5 or
                        mxa.z < mnb.z - 1e-5 or mxb.z < mna.z - 1e-5):
                    continue
                if seta & set(idb):
                    continue
                ca = sum(pa, Vector()) / len(pa)
                cb = sum(pb, Vector()) / len(pb)
                # ignore undersides and ground contacts: they are hidden
                if na.z < -0.8 and nb.z < -0.8:
                    continue
                if ca.z < 0.16 and cb.z < 0.16:
                    continue
                # stacked boxes share a hidden horizontal contact face
                if na.z > 0.8 and nb.z > 0.8:
                    if math.hypot(ca.x - cb.x, ca.y - cb.y) < 0.10:
                        continue
                p2a = project(pa, na)
                p2b = project(pb, nb)
                inter = clip_convex(p2a, p2b)
                area = abs(poly_area(inter))
                if area > AREA_EPS:
                    hits.append({
                        "object": ob.name,
                        "faces": (ia, ib),
                        "area": round(area, 5),
                        "materials": (mata, matb),
                        "centers": [tuple(round(v, 2) for v in
                                          (sum(pa, Vector()) / len(pa))),
                                    tuple(round(v, 2) for v in
                                          (sum(pb, Vector()) / len(pb)))],
                        "normal": tuple(round(v, 2) for v in na),
                    })
    return hits


all_hits = []
for ob in sorted(ROOT.all_objects, key=lambda o: o.name):
    if ob.type != "MESH":
        continue
    hits = check_object(ob)
    if hits:
        all_hits.extend(hits)
        print(f"--- {ob.name}: {len(hits)}")
        for h in hits[:20]:
            print("   ", h)
        if len(hits) > 20:
            print("    ...", len(hits) - 20, "more")

print("TOTAL Z-FIGHTING HITS:", len(all_hits))
