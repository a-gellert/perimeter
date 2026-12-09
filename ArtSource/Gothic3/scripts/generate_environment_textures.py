#!/usr/bin/env python3
"""Generate original Gothic 3-inspired environment textures for the kit.

Outputs to ArtSource/Gothic3/Textures/Environment/.
All textures are generated from scratch (no third-party source images).
"""
from __future__ import annotations

import math
import os
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Textures" / "Environment"
OUT.mkdir(parents=True, exist_ok=True)
TEX_SIZE = 1024
DRAW_SIZE = 2048
FOLIAGE_SIZE = 1024
FOLIAGE_OUT = 512


# ---------------------------------------------------------------------------
# noise helpers
# ---------------------------------------------------------------------------

def fft_noise(size: int, beta: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    freqs = np.fft.fftfreq(size)
    fx, fy = np.meshgrid(freqs, freqs)
    radius = np.sqrt(fx * fx + fy * fy)
    amplitude = 1.0 / (radius ** beta + 1e-6)
    phase = rng.random((size, size)) * 2.0 * math.pi
    spectrum = amplitude * np.exp(1j * phase)
    noise = np.real(np.fft.ifft2(spectrum))
    noise -= noise.min()
    noise /= max(noise.max(), 1e-9)
    return noise


def fractal(size: int, beta: float, seed: int, octaves: int = 4) -> np.ndarray:
    out = np.zeros((size, size), dtype=np.float64)
    total = 0.0
    for i in range(octaves):
        n = fft_noise(size, beta, seed + i * 7919)
        out += n * (0.5 ** i)
        total += 0.5 ** i
    out /= total
    out -= out.min()
    out /= max(out.max(), 1e-9)
    return out


def to_image(arr: np.ndarray) -> Image.Image:
    a = np.clip(arr, 0.0, 1.0)
    return Image.fromarray((a * 255.0 + 0.5).astype(np.uint8), "L")


def normal_from_height(height: np.ndarray, strength: float = 2.0) -> Image.Image:
    dx = np.gradient(height, axis=1)
    dy = np.gradient(height, axis=0)
    n = np.dstack((-dx * strength, -dy * strength, np.ones_like(height)))
    n /= np.linalg.norm(n, axis=2, keepdims=True) + 1e-9
    rgb = (n * 0.5 + 0.5) * 255.0
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB")


def save_jpg(img: Image.Image, name: str) -> None:
    img.convert("RGB").save(OUT / name, quality=92, subsampling=0)
    print("wrote", name)


# ---------------------------------------------------------------------------
# rock
# ---------------------------------------------------------------------------

def make_rock() -> None:
    size = TEX_SIZE
    base = fractal(size, 1.9, 1001, 5)
    detail = fractal(size, 1.45, 2002, 4)
    height = np.clip(base * 0.75 + detail * 0.35, 0, 1)

    # ridged cracks
    crack_noise = fractal(size, 1.1, 3003, 4)
    cracks = np.clip(1.0 - np.abs(crack_noise * 2.0 - 1.0) * 9.0, 0, 1) ** 2
    height = np.clip(height - cracks * 0.18, 0, 1)

    # color: cold grey-brown stone with lighter quartz flecks
    dark = np.array([0.20, 0.195, 0.18])
    mid = np.array([0.34, 0.33, 0.30])
    light = np.array([0.50, 0.49, 0.45])
    t = np.clip((height - 0.18) / 0.72, 0, 1)
    color = dark[None, None, :] * (1 - t[..., None]) + mid[None, None, :] * t[..., None]
    color = color * (1 - cracks[..., None] * 0.55)
    fleck = fractal(size, 0.7, 4004, 3)
    color += (fleck[..., None] - 0.5) * 0.10
    # subtle brown iron staining
    stain = fractal(size, 2.2, 5005, 3)
    color += np.array([0.045, 0.028, 0.010])[None, None, :] * np.clip(stain - 0.55, 0, 1)[..., None] * 2.0
    color = np.clip(color, 0, 1)

    save_jpg(Image.fromarray((color * 255).astype(np.uint8), "RGB"), "G3_Rock_Diff.jpg")
    save_jpg(normal_from_height(height, 2.6), "G3_Rock_Nor.jpg")
    rough = np.clip(0.72 + (1.0 - height) * 0.18 + (fleck - 0.5) * 0.08, 0.55, 0.98)
    save_jpg(to_image(rough), "G3_Rock_Rough.jpg")
    save_jpg(to_image(np.clip(height * 0.7 + 0.3, 0, 1)), "G3_Rock_AO.jpg")


# ---------------------------------------------------------------------------
# bark
# ---------------------------------------------------------------------------

def make_birch_bark() -> None:
    size = TEX_SIZE
    vertical = fractal(size, 2.4, 6101, 4)
    fine = fractal(size, 1.2, 6202, 4)
    height = np.clip(vertical * 0.65 + fine * 0.35, 0, 1)

    base = np.array([0.72, 0.68, 0.58])
    dark = np.array([0.34, 0.30, 0.24])
    t = np.clip((height - 0.25) / 0.7, 0, 1)
    color = base[None, None, :] * (1 - t[..., None] * 0.35) + np.array([0.84, 0.80, 0.70])[None, None, :] * t[..., None] * 0.35
    color += (fine[..., None] - 0.5) * 0.08

    # horizontal lenticels and scars
    img = Image.fromarray((np.clip(color, 0, 1) * 255).astype(np.uint8), "RGB")
    draw = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(771)
    for _ in range(420):
        y = rng.randrange(0, size)
        x = rng.randrange(0, size)
        w = rng.randint(6, 55)
        h = rng.randint(1, 5)
        alpha = rng.randint(110, 230)
        col = (rng.randint(35, 65), rng.randint(30, 55), rng.randint(25, 45), alpha)
        draw.rectangle([x, y, x + w, y + h], fill=col)
        if rng.random() < 0.28:
            draw.line([x, y + h // 2, x + w, y + h // 2 + rng.randint(-2, 2)], fill=col, width=1)
    for _ in range(50):
        x = rng.randrange(0, size)
        y = rng.randrange(0, size)
        w = rng.randint(1, 4)
        h = rng.randint(40, 240)
        draw.rectangle([x, y, x + w, y + h], fill=(50, 42, 34, rng.randint(40, 100)))

    img = img.filter(ImageFilter.GaussianBlur(0.6))
    save_jpg(img, "G3_BirchBark_Diff.jpg")
    save_jpg(normal_from_height(height, 1.3), "G3_BirchBark_Nor.jpg")
    save_jpg(to_image(np.clip(0.74 + (1 - height) * 0.16, 0.55, 0.96)), "G3_BirchBark_Rough.jpg")


def make_dark_bark() -> None:
    size = TEX_SIZE
    vertical = fractal(size, 2.8, 7101, 5)
    fine = fractal(size, 1.3, 7202, 4)
    # stretch noise vertically for ridges
    ridges = np.repeat(vertical[:, : size // 4], 4, axis=1)[:, :size]
    height = np.clip(ridges * 0.7 + fine * 0.3, 0, 1)

    color = np.array([0.17, 0.13, 0.095])[None, None, :] * np.ones((size, size, 1))
    color += (height[..., None] - 0.45) * np.array([0.20, 0.15, 0.10])[None, None, :]
    color += (fine[..., None] - 0.5) * 0.06
    color = np.clip(color, 0, 1)
    save_jpg(Image.fromarray((color * 255).astype(np.uint8), "RGB"), "G3_DarkBark_Diff.jpg")
    save_jpg(normal_from_height(height, 2.0), "G3_DarkBark_Nor.jpg")
    save_jpg(to_image(np.clip(0.78 + (1 - height) * 0.16, 0.6, 0.98)), "G3_DarkBark_Rough.jpg")


# ---------------------------------------------------------------------------
# foliage card drawing
# ---------------------------------------------------------------------------

def oak_leaf_polygon(length: float, width: float, lobes: int = 5, n: int = 90):
    pts = []
    for i in range(n + 1):
        t = i / n
        w = width * (math.sin(math.pi * t) ** 0.62) * (0.78 + 0.22 * math.cos(2 * math.pi * lobes * t))
        pts.append((t * length, -w * 0.5))
    for i in range(n, -1, -1):
        t = i / n
        w = width * (math.sin(math.pi * t) ** 0.62) * (0.78 + 0.22 * math.cos(2 * math.pi * lobes * t))
        pts.append((t * length, w * 0.5))
    return pts


def simple_leaf_polygon(length: float, width: float, serrated: int = 0, n: int = 70):
    pts = []
    for i in range(n + 1):
        t = i / n
        w = width * (math.sin(math.pi * t) ** 0.55)
        if serrated:
            w *= 0.92 + 0.08 * math.cos(2 * math.pi * serrated * t)
        pts.append((t * length, -w * 0.5))
    for i in range(n, -1, -1):
        t = i / n
        w = width * (math.sin(math.pi * t) ** 0.55)
        if serrated:
            w *= 0.92 + 0.08 * math.cos(2 * math.pi * serrated * t)
        pts.append((t * length, w * 0.5))
    return pts


def transform(pts, x, y, angle, scale):
    ca, sa = math.cos(angle), math.sin(angle)
    out = []
    for px, py in pts:
        px *= scale
        py *= scale
        out.append((x + px * ca - py * sa, y + px * sa + py * ca))
    return out


def draw_twig(draw, x0, y0, x1, y1, width, color):
    draw.line([(x0, y0), (x1, y1)], fill=color, width=max(1, int(width)))


def draw_leaf(draw, x, y, length, width, angle, base, light, vein, lobed=False, serrated=0):
    pts = oak_leaf_polygon(length, width, 5) if lobed else simple_leaf_polygon(length, width, serrated)
    poly = transform(pts, x, y, angle, 1.0)
    draw.polygon(poly, fill=base)
    # tip highlight: a smaller polygon shifted towards the tip
    hi = transform(pts, x + math.cos(angle) * length * 0.16, y + math.sin(angle) * length * 0.16, angle, 0.62)
    draw.polygon(hi, fill=light)
    # midrib
    ex = x + math.cos(angle) * length
    ey = y + math.sin(angle) * length
    draw.line([(x, y), (ex, ey)], fill=vein, width=2)
    # side veins
    for i in range(1, 5):
        t = i / 5.5
        bx = x + math.cos(angle) * length * t
        by = y + math.sin(angle) * length * t
        w = width * (math.sin(math.pi * t) ** 0.6) * 0.42
        for s in (-1, 1):
            vx = bx + math.cos(angle + s * 0.9) * w
            vy = by + math.sin(angle + s * 0.9) * w
            draw.line([(bx, by), (vx, vy)], fill=vein, width=1)


def new_canvas():
    return Image.new("RGBA", (DRAW_SIZE, DRAW_SIZE), (0, 0, 0, 0))


def downsample(img):
    return img.resize((FOLIAGE_OUT, FOLIAGE_OUT), Image.LANCZOS)


def draw_leaf_cloud(draw, rng, name, count, rx, ry, size_range, palette,
                    lobed=False, serrated=0, twigs=6, berries=False):
    """Draw a dense, rounded foliage card with a dark back layer and light front layer."""
    cx, cy = DRAW_SIZE * 0.5, DRAW_SIZE * 0.94
    center_y = cy - ry * 0.50
    twig_col = (88, 64, 40, 255)
    for i in range(twigs):
        ang = -math.pi / 2 + (i - (twigs - 1) * 0.5) * 0.30
        ex = cx + math.cos(ang) * rx * 0.55
        ey = cy + math.sin(ang) * ry * 0.92
        draw_twig(draw, cx, cy, ex, ey, 12 if name == "oak" else 8, twig_col)

    def one_leaf(layer: int, idx: int):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.random())
        x = cx + math.cos(a) * rx * r
        y = center_y + math.sin(a) * ry * r
        # keep the cluster above the base
        y = min(y, cy - 10)
        # random leaf orientation gives a dense mass instead of a starburst
        angle = rng.uniform(-math.pi, math.pi)
        lo, hi = size_range
        scale = 0.78 + 0.22 * layer
        L = rng.uniform(lo, hi) * scale
        W = L * (0.56 if name in ("oak", "bush", "berry") else 0.62)
        base, light, vein = palette[layer]
        # centre the leaf body on the sampled point
        bx = x - math.cos(angle) * L * 0.5
        by = y - math.sin(angle) * L * 0.5
        draw_leaf(draw, bx, by, L, W, angle, base, light, vein,
                  lobed=lobed, serrated=serrated)
        return x, y

    for layer in range(2):
        for i in range(count // 2):
            one_leaf(layer, i)

    if berries:
        for _ in range(42):
            a = rng.uniform(0, 2 * math.pi)
            r = math.sqrt(rng.random()) * 0.92
            x = cx + math.cos(a) * rx * r
            y = center_y + math.sin(a) * ry * r
            rr = rng.uniform(10, 17)
            draw.ellipse([x - rr, y - rr, x + rr, y + rr], fill=(86, 18, 24, 255))
            draw.ellipse([x - rr * 0.35, y - rr * 0.6, x + rr * 0.15, y - rr * 0.1],
                         fill=(198, 78, 68, 210))


def finish_cluster(img, filename, blur=0.6):
    img = img.filter(ImageFilter.GaussianBlur(blur))
    downsample(img).save(OUT / filename)
    print("wrote", filename)


def make_oak_cluster():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(11)
    draw_leaf_cloud(
        d, rng, "oak", count=150, rx=DRAW_SIZE * 0.40, ry=DRAW_SIZE * 0.38,
        size_range=(125, 190),
        palette=[((34, 54, 24, 255), (60, 86, 36, 170), (96, 120, 60, 210)),
                 ((46, 70, 30, 255), (80, 110, 46, 180), (120, 142, 76, 220))],
        lobed=True, twigs=6)
    finish_cluster(img, "G3_Leaf_Oak.png", 0.7)


def make_birch_cluster():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(22)
    draw_leaf_cloud(
        d, rng, "birch", count=260, rx=DRAW_SIZE * 0.42, ry=DRAW_SIZE * 0.40,
        size_range=(68, 102),
        palette=[((56, 84, 36, 255), (88, 118, 52, 170), (120, 146, 78, 200)),
                 ((74, 104, 44, 255), (112, 142, 64, 180), (146, 168, 94, 210))],
        serrated=11, twigs=6)
    finish_cluster(img, "G3_Leaf_Birch.png", 0.6)


def make_bush_cluster(berry=False):
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(44 if berry else 33)
    draw_leaf_cloud(
        d, rng, "berry" if berry else "bush", count=190,
        rx=DRAW_SIZE * 0.38, ry=DRAW_SIZE * 0.34,
        size_range=(46, 72),
        palette=[((30, 50, 22, 255), (52, 76, 32, 170), (86, 110, 54, 200)),
                 ((40, 62, 28, 255), (70, 96, 40, 180), (104, 128, 62, 210))],
        serrated=9, twigs=7, berries=berry)
    name = "G3_Leaf_BerryBush.png" if berry else "G3_Leaf_Bush.png"
    finish_cluster(img, name, 0.6)


def make_dry_cluster():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(55)
    draw_leaf_cloud(
        d, rng, "dry", count=105, rx=DRAW_SIZE * 0.40, ry=DRAW_SIZE * 0.38,
        size_range=(34, 58),
        palette=[((78, 66, 34, 255), (106, 92, 50, 160), (126, 110, 64, 180)),
                 ((94, 80, 42, 255), (126, 108, 58, 170), (146, 128, 74, 190))],
        serrated=7, twigs=9)
    # a few sharp thorns
    for _ in range(16):
        x = DRAW_SIZE * rng.uniform(0.25, 0.75)
        y = DRAW_SIZE * rng.uniform(0.2, 0.85)
        draw_twig(d, x, y, x + rng.uniform(-18, 18), y - rng.uniform(18, 38), 3, (70, 58, 40, 255))
    finish_cluster(img, "G3_Leaf_Dry.png", 0.5)


def make_fern():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(66)
    base_x, base_y = DRAW_SIZE * 0.5, DRAW_SIZE * 0.97
    for f in range(5):
        angle = -math.pi / 2 + (f - 2) * 0.30
        length = DRAW_SIZE * rng.uniform(0.62, 0.86)
        ex = base_x + math.cos(angle) * length
        ey = base_y + math.sin(angle) * length
        # curved stem
        pts = []
        for i in range(30):
            t = i / 29
            bend = math.sin(t * math.pi) * 0.10 * DRAW_SIZE * (1 if f % 2 == 0 else -1)
            pts.append((base_x + math.cos(angle) * length * t + math.cos(angle + math.pi / 2) * bend,
                        base_y + math.sin(angle) * length * t + math.sin(angle + math.pi / 2) * bend))
        d.line(pts, fill=(58, 78, 36, 255), width=7)
        for k in range(13):
            t = 0.12 + k * 0.065
            i = int(t * 29)
            bx, by = pts[i]
            side = -1 if k % 2 == 0 else 1
            la = angle + side * rng.uniform(0.85, 1.12)
            L = DRAW_SIZE * (0.12 * (1 - t * 0.55))
            W = L * 0.30
            leaf = simple_leaf_polygon(L, W, serrated=13)
            poly = transform(leaf, bx, by, la, 1.0)
            d.polygon(poly, fill=(48, 74, 32, 255))
            # highlight
            hi = transform(leaf, bx + math.cos(la) * L * 0.2, by + math.sin(la) * L * 0.2, la, 0.55)
            d.polygon(hi, fill=(78, 108, 48, 150))
    img = img.filter(ImageFilter.GaussianBlur(0.5))
    downsample(img).save(OUT / "G3_Fern.png")
    print("wrote G3_Fern.png")


def make_grass():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(77)
    base_x, base_y = DRAW_SIZE * 0.5, DRAW_SIZE * 0.98
    for i in range(36):
        ang = -math.pi / 2 + rng.uniform(-0.75, 0.75)
        L = DRAW_SIZE * rng.uniform(0.35, 0.82)
        W = rng.uniform(10, 26)
        tipx = base_x + math.cos(ang) * L
        tipy = base_y + math.sin(ang) * L
        # curved blade
        ctrlx = base_x + math.cos(ang) * L * 0.55 + rng.uniform(-40, 40)
        ctrly = base_y + math.sin(ang) * L * 0.55 + rng.uniform(-20, 20)
        pts = []
        for k in range(20):
            t = k / 19
            x = (1 - t) ** 2 * base_x + 2 * (1 - t) * t * ctrlx + t ** 2 * tipx
            y = (1 - t) ** 2 * base_y + 2 * (1 - t) * t * ctrly + t ** 2 * tipy
            pts.append((x, y))
        left = [(x - W * (1 - t) * 0.5, y) for t, (x, y) in zip([k / 19 for k in range(20)], pts)]
        right = [(x + W * (1 - t) * 0.5, y) for t, (x, y) in zip([k / 19 for k in range(20)], pts)]
        poly = left + right[::-1]
        col = rng.choice([(64, 92, 40, 255), (78, 104, 44, 255), (54, 78, 34, 255), (96, 104, 52, 255)])
        d.polygon(poly, fill=col)
    img = img.filter(ImageFilter.GaussianBlur(0.5))
    downsample(img).save(OUT / "G3_Grass.png")
    print("wrote G3_Grass.png")


def make_wheat():
    img = new_canvas()
    d = ImageDraw.Draw(img, "RGBA")
    rng = random.Random(88)
    base_x, base_y = DRAW_SIZE * 0.5, DRAW_SIZE * 0.99
    for i in range(34):
        ang = -math.pi / 2 + rng.uniform(-0.42, 0.42)
        L = DRAW_SIZE * rng.uniform(0.58, 0.92)
        tipx = base_x + math.cos(ang) * L
        tipy = base_y + math.sin(ang) * L
        ctrlx = base_x + math.cos(ang) * L * 0.55 + rng.uniform(-35, 35)
        ctrly = base_y + math.sin(ang) * L * 0.55
        pts = []
        for k in range(22):
            t = k / 21
            x = (1 - t) ** 2 * base_x + 2 * (1 - t) * t * ctrlx + t ** 2 * tipx
            y = (1 - t) ** 2 * base_y + 2 * (1 - t) * t * ctrly + t ** 2 * tipy
            pts.append((x, y))
        d.line(pts, fill=(164, 132, 62, 255), width=4)
        # ear: an elongated golden head near the top
        ear_start = int(len(pts) * 0.72)
        ex, ey = pts[ear_start]
        ear_len = L * 0.24
        ear_w = ear_len * 0.16
        ea = math.atan2(tipy - ey, tipx - ex)
        ca, sa = math.cos(ea), math.sin(ea)
        for k in range(13):
            t = k / 12
            cx = ex + ca * ear_len * t
            cy = ey + sa * ear_len * t
            w = ear_w * math.sin(math.pi * t) ** 0.45
            for side in (-1, 1):
                gx = cx - sa * side * w * rng.uniform(0.7, 1.0)
                gy = cy + ca * side * w * rng.uniform(0.7, 1.0)
                rr = max(2, w * 0.55)
                d.ellipse([gx - rr, gy - rr, gx + rr, gy + rr],
                          fill=(190, 158, 78, 255))
                d.ellipse([gx - rr * 0.5, gy - rr * 0.6, gx + rr * 0.2, gy - rr * 0.1],
                          fill=(220, 190, 110, 220))
        # awns
        for k in range(6):
            ax = ex + ca * ear_len + rng.uniform(-ear_w, ear_w) - sa * rng.uniform(-ear_w, ear_w)
            ay = ey + sa * ear_len + ca * rng.uniform(-ear_w, ear_w)
            d.line([(ax, ay), (ax + ca * rng.uniform(20, 55) - sa * rng.uniform(-20, 20),
                               ay + sa * rng.uniform(20, 55))],
                   fill=(178, 148, 74, 230), width=2)
    # long dry/green leaves at the base
    for i in range(18):
        ang = -math.pi / 2 + rng.uniform(-0.8, 0.8)
        L = DRAW_SIZE * rng.uniform(0.35, 0.65)
        W = rng.uniform(10, 22)
        tipx = base_x + math.cos(ang) * L
        tipy = base_y + math.sin(ang) * L
        ctrlx = base_x + math.cos(ang) * L * 0.5 + rng.uniform(-40, 40)
        ctrly = base_y + math.sin(ang) * L * 0.5
        pts = []
        for k in range(18):
            t = k / 17
            x = (1 - t) ** 2 * base_x + 2 * (1 - t) * t * ctrlx + t ** 2 * tipx
            y = (1 - t) ** 2 * base_y + 2 * (1 - t) * t * ctrly + t ** 2 * tipy
            pts.append((x, y))
        left = [(x - W * (1 - k / 17) * 0.5, y) for k, (x, y) in enumerate(pts)]
        right = [(x + W * (1 - k / 17) * 0.5, y) for k, (x, y) in enumerate(pts)]
        d.polygon(left + right[::-1], fill=(118, 108, 48, 240))
    img = img.filter(ImageFilter.GaussianBlur(0.45))
    downsample(img).save(OUT / "G3_Wheat.png")
    print("wrote G3_Wheat.png")


def main():
    make_rock()
    make_birch_bark()
    make_dark_bark()
    make_oak_cluster()
    make_birch_cluster()
    make_bush_cluster(False)
    make_bush_cluster(True)
    make_dry_cluster()
    make_fern()
    make_grass()
    make_wheat()
    print("done ->", OUT)


if __name__ == "__main__":
    main()
