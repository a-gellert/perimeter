"""Shared builders and materials for the Gothic 3-inspired environment kit."""
from __future__ import annotations

import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Matrix, Quaternion, Vector, noise

BLEND_PATH = Path(bpy.data.filepath).resolve()
PROJECT = BLEND_PATH.parents[2]
TEX_ENV = PROJECT / "ArtSource" / "Gothic3" / "Textures" / "Environment"
TEX_BASE = PROJECT / "ArtSource" / "Gothic3" / "Textures"
TEX_ASSETS = PROJECT / "Assets" / "Art" / "Gothic3" / "Textures"
TEX_CEDAR = PROJECT / "Assets" / "Art" / "CedarValley" / "Textures"


# ---------------------------------------------------------------------------
# images and materials
# ---------------------------------------------------------------------------

def load_image(name: str, colorspace: str = "sRGB"):
    for folder in (TEX_ENV, TEX_BASE, TEX_ASSETS, TEX_CEDAR):
        path = folder / name
        if path.exists():
            img = bpy.data.images.load(str(path), check_existing=True)
            img.colorspace_settings.name = colorspace
            try:
                img.filepath = bpy.path.relpath(str(path))
            except Exception:
                img.filepath = str(path)
            return img
    print("MISSING IMAGE:", name)
    return None


def fix_existing_image_paths() -> None:
    """Point old kit materials at the copies that live inside the project."""
    for img in bpy.data.images:
        if not img.name:
            continue
        candidates = [TEX_ENV / img.name, TEX_BASE / img.name, TEX_ASSETS / img.name]
        for path in candidates:
            if path.exists():
                img.filepath = str(path)
                try:
                    img.filepath = bpy.path.relpath(str(path))
                except Exception:
                    pass
                if not img.has_data:
                    img.reload()
                break


def _base_material(name: str):
    mat = bpy.data.materials.get(name)
    if mat:
        bpy.data.materials.remove(mat)
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (500, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (200, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, nt


def flat_mat(name: str, color, roughness: float = 0.8, metallic: float = 0.0,
             emission=None, emission_strength: float = 1.0):
    mat, bsdf, nt = _base_material(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    mat.diffuse_color = (*color, 1.0)
    return mat


def textured_mat(name: str, diffuse: str, normal: str | None = None,
                 rough: str | None = None, alpha: bool = False,
                 tint=None, uv_scale: float = 1.0):
    mat, bsdf, nt = _base_material(name)
    bsdf.inputs["Roughness"].default_value = 0.75
    bsdf.inputs["Metallic"].default_value = 0.0
    img = load_image(diffuse, "sRGB")
    if img:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.interpolation = "Linear"
        tex.location = (-500, 200)
        color_out = tex.outputs["Color"]
        if tint is not None:
            mix = nt.nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs["Fac"].default_value = 1.0
            mix.inputs["Color2"].default_value = (*tint, 1.0)
            mix.location = (-220, 200)
            nt.links.new(color_out, mix.inputs["Color1"])
            color_out = mix.outputs["Color"]
        nt.links.new(color_out, bsdf.inputs["Base Color"])
        if alpha:
            nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
            mat.blend_method = "HASHED"
            try:
                mat.surface_render_method = "DITHERED"
            except Exception:
                pass
            mat.use_backface_culling = False
            try:
                mat.show_transparent_back = False
            except Exception:
                pass
    if normal:
        nimg = load_image(normal, "Non-Color")
        if nimg:
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = nimg
            ntex.location = (-500, -120)
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.location = (-220, -120)
            nmap.inputs["Strength"].default_value = 1.0
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if rough:
        rimg = load_image(rough, "Non-Color")
        if rimg:
            rtex = nt.nodes.new("ShaderNodeTexImage")
            rtex.image = rimg
            rtex.location = (-500, -360)
            nt.links.new(rtex.outputs["Color"], bsdf.inputs["Roughness"])
    mat.diffuse_color = (0.5, 0.5, 0.5, 1.0)
    return mat


def setup_materials() -> dict[str, str]:
    """Create/refresh all environment materials. Returns a name map for assets."""
    fix_existing_image_paths()

    M = {}
    M["bark"] = "G3_Bark"
    M["birch_bark"] = "G3_ENV_BirchBark"
    M["dark_bark"] = "G3_ENV_DarkBark"
    M["rock"] = "G3_ENV_Rock"
    M["moss"] = "G3_ENV_Moss"
    M["stone"] = "G3_Stone"
    M["stone_mossy"] = "G3_Stone_Mossy"
    M["wood_dark"] = "G3_Wood_Dark"
    M["wood_planks"] = "G3_Wood_Planks"
    M["iron"] = "G3_Iron_Rusty"
    M["leather"] = "G3_Leather_Rope"
    M["canvas"] = "G3_ENV_Canvas"
    M["thatch"] = "G3_Thatch"
    M["flame"] = "G3_Flame"
    M["pine"] = "G3_PineNeedles"
    M["pine_env"] = "G3_ENV_PineNeedles"
    M["iron_dark"] = "G3_ENV_IronDark"
    M["leaf_oak"] = "G3_ENV_Leaf_Oak"
    M["leaf_birch"] = "G3_ENV_Leaf_Birch"
    M["leaf_bush"] = "G3_ENV_Leaf_Bush"
    M["leaf_berry"] = "G3_ENV_Leaf_Berry"
    M["leaf_dry"] = "G3_ENV_Leaf_Dry"
    M["fern"] = "G3_ENV_Fern"
    M["grass"] = "G3_ENV_Grass"
    M["grass_dry"] = "G3_ENV_Grass_Dry"
    M["berry"] = "G3_ENV_Berry"
    M["flower"] = "G3_ENV_Flower"
    M["flower_yellow"] = "G3_ENV_Flower_Yellow"
    M["stem"] = "G3_ENV_Stem"
    M["mushroom_cap"] = "G3_ENV_MushroomCap"
    M["mushroom_cap_red"] = "G3_ENV_MushroomCap_Red"
    M["mushroom_cap_pale"] = "G3_ENV_MushroomCap_Pale"
    M["mushroom_cap_dark"] = "G3_ENV_MushroomCap_Dark"
    M["mushroom_cap_orange"] = "G3_ENV_MushroomCap_Orange"
    M["mushroom_spot"] = "G3_ENV_MushroomSpot"
    M["mushroom_gills"] = "G3_ENV_MushroomGills"
    M["mushroom_stem"] = "G3_ENV_MushroomStem"
    M["oven_interior"] = "G3_ENV_OvenInterior"
    M["hay"] = "G3_ENV_Hay"
    M["wheat"] = "G3_ENV_Wheat"
    M["straw"] = "G3_ENV_Straw"
    M["linen"] = "G3_ENV_Linen"
    M["plaster"] = "G3_ENV_Plaster"
    M["cave_rock"] = "G3_ENV_CaveRock"
    M["cave_rock_dark"] = "G3_ENV_CaveRockDark"
    M["cave_dark"] = "G3_ENV_CaveDark"
    M["window_dark"] = "G3_ENV_WindowDark"
    M["roof_shingles"] = "G3_ENV_RoofShingles"
    M["window_glow"] = "G3_WindowGlow"
    M["feather_dark"] = "G3_ENV_FeatherDark"
    M["feather_light"] = "G3_ENV_FeatherLight"
    M["ember"] = "G3_ENV_Ember"
    M["crystal"] = "G3_ENV_Crystal"
    M["cut_wood"] = "G3_ENV_CutWood"
    M["ring"] = "G3_ENV_Ring"

    textured_mat("G3_ENV_BirchBark", "G3_BirchBark_Diff.jpg", "G3_BirchBark_Nor.jpg",
                 "G3_BirchBark_Rough.jpg")
    textured_mat("G3_ENV_DarkBark", "G3_DarkBark_Diff.jpg", "G3_DarkBark_Nor.jpg",
                 "G3_DarkBark_Rough.jpg")
    textured_mat("G3_ENV_Rock", "G3_Rock_Diff.jpg", "G3_Rock_Nor.jpg",
                 "G3_Rock_Rough.jpg")
    textured_mat("G3_ENV_Canvas", "fabric_leather_02_diff.jpg",
                 "fabric_leather_02_nor.jpg", "fabric_leather_02_rough.jpg",
                 tint=(0.85, 0.78, 0.62))
    flat_mat("G3_ENV_Moss", (0.028, 0.045, 0.015), 1.0)
    textured_mat("G3_ENV_PineNeedles", "G3_PineNeedles.png", alpha=True,
                 tint=(0.68, 0.82, 0.62))
    flat_mat("G3_ENV_IronDark", (0.055, 0.060, 0.065), 0.45, metallic=0.7)
    textured_mat("G3_ENV_Leaf_Oak", "G3_Leaf_Oak.png", alpha=True,
                 tint=(0.72, 0.84, 0.62))
    textured_mat("G3_ENV_Leaf_Birch", "G3_Leaf_Birch.png", alpha=True,
                 tint=(0.78, 0.90, 0.62))
    textured_mat("G3_ENV_Leaf_Bush", "G3_Leaf_Bush.png", alpha=True,
                 tint=(0.66, 0.78, 0.52))
    textured_mat("G3_ENV_Leaf_Berry", "G3_Leaf_BerryBush.png", alpha=True,
                 tint=(0.70, 0.82, 0.55))
    textured_mat("G3_ENV_Leaf_Dry", "G3_Leaf_Dry.png", alpha=True,
                 tint=(0.88, 0.82, 0.65))
    textured_mat("G3_ENV_Fern", "G3_Fern.png", alpha=True,
                 tint=(0.74, 0.90, 0.62))
    textured_mat("G3_ENV_Grass", "G3_Grass.png", alpha=True,
                 tint=(0.78, 0.92, 0.66))
    textured_mat("G3_ENV_Grass_Dry", "G3_Grass.png", alpha=True,
                 tint=(0.86, 0.68, 0.36))
    flat_mat("G3_ENV_Berry", (0.34, 0.025, 0.025), 0.35)
    flat_mat("G3_ENV_Flower", (0.82, 0.78, 0.62), 0.65)
    flat_mat("G3_ENV_Flower_Yellow", (0.86, 0.66, 0.12), 0.6)
    flat_mat("G3_ENV_Stem", (0.10, 0.18, 0.045), 0.85)
    flat_mat("G3_ENV_MushroomCap", (0.33, 0.15, 0.07), 0.7)
    flat_mat("G3_ENV_MushroomCap_Red", (0.48, 0.045, 0.025), 0.55)
    flat_mat("G3_ENV_MushroomCap_Pale", (0.76, 0.70, 0.55), 0.65)
    flat_mat("G3_ENV_MushroomCap_Dark", (0.10, 0.075, 0.055), 0.55)
    flat_mat("G3_ENV_MushroomCap_Orange", (0.56, 0.23, 0.045), 0.6)
    flat_mat("G3_ENV_MushroomSpot", (0.92, 0.89, 0.80), 0.4)
    flat_mat("G3_ENV_MushroomGills", (0.66, 0.58, 0.44), 0.9)
    flat_mat("G3_ENV_MushroomStem", (0.66, 0.58, 0.43), 0.85)
    flat_mat("G3_ENV_OvenInterior", (0.012, 0.010, 0.008), 1.0)
    flat_mat("G3_ENV_Hay", (0.46, 0.35, 0.13), 1.0)
    textured_mat("G3_ENV_Wheat", "G3_Wheat.png", alpha=True,
                 tint=(0.95, 0.86, 0.58))
    textured_mat("G3_ENV_Straw", "thatch_roof_angled_diff.jpg",
                 "thatch_roof_angled_nor.jpg", "thatch_roof_angled_rough.jpg",
                 tint=(0.58, 0.44, 0.23))
    flat_mat("G3_ENV_Linen", (0.60, 0.55, 0.44), 0.92)
    flat_mat("G3_ENV_Plaster", (0.46, 0.39, 0.28), 0.92)
    textured_mat("G3_ENV_RoofShingles", "roof_planks_diff.jpg",
                 "roof_planks_nor.jpg", "roof_planks_rough.jpg",
                 tint=(0.50, 0.39, 0.29))
    textured_mat("G3_ENV_CaveRock", "G3_Rock_Diff.jpg", "G3_Rock_Nor.jpg",
                 "G3_Rock_Rough.jpg", tint=(0.42, 0.39, 0.36))
    textured_mat("G3_ENV_CaveRockDark", "G3_Rock_Diff.jpg", "G3_Rock_Nor.jpg",
                 "G3_Rock_Rough.jpg", tint=(0.17, 0.16, 0.15))
    flat_mat("G3_ENV_CaveDark", (0.006, 0.006, 0.006), 1.0)
    flat_mat("G3_ENV_WindowDark", (0.012, 0.018, 0.022), 0.25)
    flat_mat("G3_ENV_FeatherDark", (0.20, 0.12, 0.08), 0.9)
    flat_mat("G3_ENV_FeatherLight", (0.55, 0.48, 0.36), 0.9)
    flat_mat("G3_ENV_Ember", (0.55, 0.08, 0.01), 0.4, emission=(1.0, 0.25, 0.02),
             emission_strength=5.0)
    flat_mat("G3_ENV_Crystal", (0.75, 0.48, 0.08), 0.25, emission=(1.0, 0.45, 0.05),
             emission_strength=1.5)
    flat_mat("G3_ENV_CutWood", (0.45, 0.34, 0.20), 0.85)
    flat_mat("G3_ENV_Ring", (0.20, 0.115, 0.050), 0.92)

    # legacy materials can be absent in a fresh scene; recreate the two we rely on
    if bpy.data.materials.get("G3_Roof_Shingles") is None:
        textured_mat("G3_Roof_Shingles", "roof_planks_diff.jpg",
                     "roof_planks_nor.jpg", "roof_planks_rough.jpg")
    if bpy.data.materials.get("G3_WindowGlow") is None:
        flat_mat("G3_WindowGlow", (1.0, 0.55, 0.18), 0.4,
                 emission=(1.0, 0.45, 0.1), emission_strength=4.0)

    return M


# ---------------------------------------------------------------------------
# mesh builder
# ---------------------------------------------------------------------------

class Builder:
    def __init__(self, name: str, materials: list[str], smooth: bool = False):
        self.name = name
        self.materials = materials
        self.smooth = smooth
        self.verts: list[tuple[float, float, float]] = []
        self.faces: list[tuple[int, ...]] = []
        self.face_mats: list[int] = []
        self.face_uvs: list[list[tuple[float, float]]] = []
        self.rng = random.Random(hash(name) & 0xFFFFFFFF)
        self.recalc = False

    # -- low level ---------------------------------------------------------
    def add(self, verts, faces, mat: int = 0, uvs=None):
        off = len(self.verts)
        self.verts.extend([(float(v[0]), float(v[1]), float(v[2])) for v in verts])
        for fi, f in enumerate(faces):
            self.faces.append(tuple(off + int(i) for i in f))
            self.face_mats.append(int(mat[fi]) if isinstance(mat, (list, tuple))
                                 else int(mat))
            if uvs is None:
                self.face_uvs.append([(0.0, 0.0)] * len(f))
            elif len(faces) == 1 and len(uvs) == len(f):
                self.face_uvs.append([(float(u), float(v)) for u, v in uvs])
            else:
                self.face_uvs.append([(float(u), float(v)) for u, v in uvs[fi]])

    def merge(self, other: "Builder"):
        off = len(self.verts)
        self.verts.extend(other.verts)
        for f, m, uv in zip(other.faces, other.face_mats, other.face_uvs):
            self.faces.append(tuple(off + i for i in f))
            self.face_mats.append(m)
            self.face_uvs.append(list(uv))

    def transform(self, matrix: Matrix):
        self.verts = [tuple(matrix @ Vector(v)) for v in self.verts]

    # -- primitives --------------------------------------------------------
    def add_tube(self, points, radii, sides: int = 8, mat: int = 0,
                 cap: bool = True, uv_scale: float = 2.0,
                 noise_amt: float = 0.03, seed: int = 0):
        pts = [Vector(p) for p in points]
        n = len(pts)
        if len(radii) == 1:
            radii = [radii[0]] * n
        rng = random.Random(seed)
        tangents = []
        for i in range(n):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            tangents.append(t.normalized())

        u = Vector((1.0, 0.0, 0.0))
        if abs(tangents[0].dot(u)) > 0.9:
            u = Vector((0.0, 1.0, 0.0))
        u = (u - tangents[0] * u.dot(tangents[0])).normalized()
        frames = []
        for i, t in enumerate(tangents):
            if i > 0:
                prev = tangents[i - 1]
                axis = prev.cross(t)
                if axis.length > 1e-7:
                    angle = prev.angle(t)
                    u = u.copy()
                    u.rotate(Quaternion(axis.normalized(), angle))
                u = (u - t * u.dot(t)).normalized()
            frames.append((u.copy(), t.cross(u).normalized()))

        rings = []
        for i, (p, _t) in enumerate(zip(pts, tangents)):
            uu, vv = frames[i]
            ring = []
            for j in range(sides):
                a = 2.0 * math.pi * j / sides
                r = radii[i] * (1.0 + rng.uniform(-noise_amt, noise_amt))
                ring.append(p + uu * (math.cos(a) * r) + vv * (math.sin(a) * r))
            rings.append(ring)

        verts = [v for ring in rings for v in ring]
        faces = []
        uvs = []
        cum = [0.0]
        for i in range(1, n):
            cum.append(cum[-1] + (pts[i] - pts[i - 1]).length)
        for i in range(n - 1):
            for j in range(sides):
                j2 = (j + 1) % sides
                a = i * sides + j
                b = i * sides + j2
                c = (i + 1) * sides + j2
                d = (i + 1) * sides + j
                faces.append((a, b, c, d))
                u0, u1 = j / sides, (j + 1) / sides
                v0, v1 = cum[i] / uv_scale, cum[i + 1] / uv_scale
                uvs.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
        if cap and n >= 2:
            faces.append(tuple(range(sides - 1, -1, -1)))
            uvs.append([((v.x) * 0.4 + 0.5, (v.y) * 0.4 + 0.5) for v in rings[0]])
            base = (n - 1) * sides
            faces.append(tuple(base + j for j in range(sides)))
            uvs.append([((v.x) * 0.4 + 0.5, (v.y) * 0.4 + 0.5) for v in rings[-1]])
        self.add(verts, faces, mat, uvs)

    def add_card(self, center, width: float, height: float, yaw: float = 0.0,
                 pitch: float = 0.0, roll: float = 0.0, mat: int = 0,
                 anchor: str = "bottom"):
        c = Vector(center)
        rot = Euler((pitch, roll, yaw), "XYZ").to_matrix()
        z0 = 0.0 if anchor == "bottom" else -height * 0.5
        if anchor == "top":
            z0 = -height
        local = [
            (-width * 0.5, 0.0, z0),
            (width * 0.5, 0.0, z0),
            (width * 0.5, 0.0, z0 + height),
            (-width * 0.5, 0.0, z0 + height),
        ]
        verts = [c + rot @ Vector(p) for p in local]
        self.add(verts, [(0, 1, 2, 3)], mat, [(0, 0), (1, 0), (1, 1), (0, 1)])

    def add_cross_cards(self, center, width: float, height: float, count: int = 3,
                        yaw: float = 0.0, pitch: float = 0.0, mat: int = 0,
                        anchor: str = "center", spread: float = 0.0):
        for i in range(count):
            a = yaw + i * math.pi / count + self.rng.uniform(-0.15, 0.15)
            dx = self.rng.uniform(-spread, spread)
            dy = self.rng.uniform(-spread, spread)
            self.add_card((center[0] + dx, center[1] + dy, center[2]),
                          width, height, a, pitch + self.rng.uniform(-0.08, 0.08),
                          self.rng.uniform(-0.08, 0.08), mat, anchor)

    def add_sphere(self, center, radius, mat: int = 0, subdiv: int = 2,
                   scale=(1, 1, 1), roughness: float = 0.0, seed: int = 0,
                   smooth: bool = True):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        rng = random.Random(seed)
        for v in bm.verts:
            p = v.co.copy()
            if roughness:
                n1 = noise.noise(p * 2.1 + Vector((seed, seed * 2.0, seed * 3.0)))
                n2 = noise.noise(p * 5.3 + Vector((seed * 3.0, seed, seed * 2.0)))
                v.co *= 1.0 + roughness * (0.7 * n1 + 0.3 * n2)
            v.co = Vector((v.co.x * radius * scale[0],
                           v.co.y * radius * scale[1],
                           v.co.z * radius * scale[2]))
        bm.verts.index_update()
        bm.faces.index_update()
        bm.normal_update()
        verts = [v.co + Vector(center) for v in bm.verts]
        faces = []
        uvs = []
        for f in bm.faces:
            faces.append([v.index for v in f.verts])
            fuv = []
            for v in f.verts:
                p = v.co.copy()
                if p.length < 1e-9:
                    p = Vector((0, 0, 1))
                p.normalize()
                u = math.atan2(p.y, p.x) / math.tau + 0.5
                vv = math.asin(max(-1.0, min(1.0, p.z))) / math.pi + 0.5
                fuv.append((u, vv))
            uvs.append(fuv)
        self.add(verts, faces, mat, uvs)
        bm.free()

    def add_rock(self, center, size, seed: int = 0, subdiv: int = 2,
                 mat: int = 0, moss_mat: int | None = None, moss: bool = True,
                 uv_scale: float = 0.38, ground: bool = True):
        rng = random.Random(seed)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        for v in bm.verts:
            p = v.co.copy()
            n1 = noise.noise(p * 1.65 + Vector((seed * 0.11, seed * 0.23, seed * 0.37)))
            n2 = noise.noise(p * 4.3 + Vector((seed * 0.31, seed * 0.07, seed * 0.53)))
            n3 = noise.noise(p * 8.5 + Vector((seed * 0.41, seed * 0.13, seed * 0.29)))
            v.co *= 1.0 + 0.26 * n1 + 0.10 * n2 + 0.035 * n3
        bm.normal_update()
        rot = Euler((rng.uniform(-0.16, 0.16), rng.uniform(-0.16, 0.16),
                     rng.uniform(0, math.tau)), "XYZ").to_matrix()
        sx, sy, sz = size
        for v in bm.verts:
            v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
            v.co = rot @ v.co
        minz = min(v.co.z for v in bm.verts)
        maxz = max(v.co.z for v in bm.verts)
        base_z = center[2] if ground else center[2]
        z_shift = -minz + base_z
        for v in bm.verts:
            v.co += Vector((center[0], center[1], z_shift))
        bm.normal_update()
        bm.verts.index_update()
        bm.faces.index_update()

        verts = [v.co.copy() for v in bm.verts]
        faces = []
        mats = []
        uvs = []
        height = max(1e-5, maxz - minz)
        for f in bm.faces:
            fc = [verts[v.index] for v in f.verts]
            faces.append([v.index for v in f.verts])
            n = f.normal
            c = sum(fc, Vector()) / len(fc)
            moss_mask = noise.noise(Vector((c.x * 2.7, c.y * 2.7, c.z * 2.7))
                                    + Vector((seed * 0.13, seed * 0.27, seed * 0.41)))
            is_moss = (moss and moss_mat is not None and n.z > 0.50
                       and (c.z - base_z) > height * 0.70 and moss_mask > -0.05)
            mats.append(moss_mat if is_moss else mat)
            if abs(n.z) >= abs(n.x) and abs(n.z) >= abs(n.y):
                axis_a, axis_b = 0, 1
            elif abs(n.x) >= abs(n.y):
                axis_a, axis_b = 1, 2
            else:
                axis_a, axis_b = 0, 2
            uvs.append([(p[axis_a] * uv_scale, p[axis_b] * uv_scale) for p in fc])
        # add per-face materials manually
        off = len(self.verts)
        self.verts.extend([(float(v.x), float(v.y), float(v.z)) for v in verts])
        for f, m, fuv in zip(faces, mats, uvs):
            self.faces.append(tuple(off + i for i in f))
            self.face_mats.append(int(m))
            self.face_uvs.append(fuv)
        bm.free()
        return height

    def add_box(self, center, size, rotation=(0, 0, 0), mat: int = 0,
                uv_scale: float = 1.0, uv: float | None = None):
        if uv is not None:
            uv_scale = uv
        cx, cy, cz = center
        sx, sy, sz = size
        rot = Euler(rotation, "XYZ").to_matrix()
        local = [
            (-sx / 2, -sy / 2, -sz / 2), (sx / 2, -sy / 2, -sz / 2),
            (sx / 2, sy / 2, -sz / 2), (-sx / 2, sy / 2, -sz / 2),
            (-sx / 2, -sy / 2, sz / 2), (sx / 2, -sy / 2, sz / 2),
            (sx / 2, sy / 2, sz / 2), (-sx / 2, sy / 2, sz / 2),
        ]
        verts = [Vector((cx, cy, cz)) + rot @ Vector(p) for p in local]
        # outward winding: bottom, top, front, right, back, left
        faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
                 (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        uvs = []
        for f in faces:
            fuv = []
            for idx in f:
                p = verts[idx]
                fuv.append(((p.x + p.y) * uv_scale, (p.z + p.y) * uv_scale))
            uvs.append(fuv)
        self.add(verts, faces, mat, uvs)

    def add_cone(self, base, tip, radius: float, sides: int = 6, mat: int = 0):
        self.add_tube([base, tip], [radius, 0.001], sides=sides, mat=mat,
                      cap=True, uv_scale=1.0, noise_amt=0.0)

    def build(self, collection, location=(0, 0, 0), rotation=(0, 0, 0),
              scale=(1, 1, 1)) -> bpy.types.Object:
        me = bpy.data.meshes.new(self.name + "_Mesh")
        me.from_pydata(self.verts, [], self.faces)
        me.validate(verbose=False)
        if self.recalc:
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()
        for mname in self.materials:
            mat = bpy.data.materials.get(mname)
            if mat is None:
                print("MISSING MATERIAL:", mname)
                mat = bpy.data.materials.get("Material")
            me.materials.append(mat)
        for i, poly in enumerate(me.polygons):
            if i < len(self.face_mats):
                poly.material_index = self.face_mats[i]
            poly.use_smooth = self.smooth
        uv = me.uv_layers.new(name="UVMap")
        for i, poly in enumerate(me.polygons):
            if i >= len(self.face_uvs):
                continue
            fuv = self.face_uvs[i]
            for li, uvco in zip(poly.loop_indices, fuv):
                uv.data[li].uv = uvco
        ob = bpy.data.objects.new(self.name, me)
        collection.objects.link(ob)
        ob.location = location
        ob.rotation_euler = rotation
        ob.scale = scale
        return ob


# ---------------------------------------------------------------------------
# collection helpers
# ---------------------------------------------------------------------------

def ensure_collection(name: str, parent=None) -> bpy.types.Collection:
    target = parent or bpy.context.scene.collection
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        target.children.link(col)
    elif col.name not in {c.name for c in target.children}:
        target.children.link(col)
    return col


def clear_collection(name: str) -> None:
    col = bpy.data.collections.get(name)
    if col is None:
        return

    def remove_tree(c):
        for ob in list(c.objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        for child in list(c.children):
            remove_tree(child)
        bpy.data.collections.remove(c)

    remove_tree(col)


def purge_orphan_meshes() -> None:
    for me in list(bpy.data.meshes):
        if me.users == 0:
            bpy.data.meshes.remove(me)
