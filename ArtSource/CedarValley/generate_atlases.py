"""Generate the 4 compact 512x512 texture atlases for Cedar Valley (Gothic 2/3 x Valheim style)."""
import os
import math
import numpy as np
import bpy


def _value_noise(h, w, scale_y, scale_x, seed=0):
    rng = np.random.default_rng(seed)
    gh = max(2, int(round(h / scale_y)))
    gw = max(2, int(round(w / scale_x)))
    grid = rng.random((gh, gw), dtype=np.float32)

    y = np.linspace(0, gh, h, endpoint=False, dtype=np.float32)
    x = np.linspace(0, gw, w, endpoint=False, dtype=np.float32)
    yi = np.floor(y).astype(np.int32) % gh
    xi = np.floor(x).astype(np.int32) % gw
    yi1 = (yi + 1) % gh
    xi1 = (xi + 1) % gw
    yf = (y - np.floor(y))[:, None]
    xf = (x - np.floor(x))[None, :]
    # Smoothstep
    yf = yf * yf * (3.0 - 2.0 * yf)
    xf = xf * xf * (3.0 - 2.0 * xf)

    c00 = grid[yi[:, None], xi[None, :]]
    c10 = grid[yi1[:, None], xi[None, :]]
    c01 = grid[yi[:, None], xi1[None, :]]
    c11 = grid[yi1[:, None], xi1[None, :]]

    top = c00 * (1.0 - xf) + c01 * xf
    bot = c10 * (1.0 - xf) + c11 * xf
    return top * (1.0 - yf) + bot * yf


def fbm(h, w, scales, weights=None, seed=0):
    if weights is None:
        weights = [0.5 ** i for i in range(len(scales))]
    acc = np.zeros((h, w), dtype=np.float32)
    wsum = 0.0
    for i, ((sy, sx), wt) in enumerate(zip(scales, weights)):
        acc += _value_noise(h, w, sy, sx, seed=seed + i * 37) * wt
        wsum += wt
    return np.clip(acc / max(wsum, 1e-6), 0.0, 1.0)


def sharpen_rgb(img, strength=0.35):
    """Apply subtle unsharp mask on RGB channels (H, W, C)."""
    c = img[..., :3]
    blur = (
        np.roll(c, 1, axis=0)
        + np.roll(c, -1, axis=0)
        + np.roll(c, 1, axis=1)
        + np.roll(c, -1, axis=1)
        + c * 2.0
    ) / 6.0
    out = img.copy()
    out[..., :3] = np.clip(c + (c - blur) * strength, 0.0, 1.0)
    return out


def lerp_color(t, c0, c1):
    t3 = t[..., None]
    return np.array(c0, dtype=np.float32) * (1.0 - t3) + np.array(c1, dtype=np.float32) * t3


def make_pine_bark(size=256):
    # Vertical stretched fissures + scaly pine plates
    n1 = fbm(size, size, [(96, 14), (48, 7), (20, 4), (8, 2)], seed=101)
    n2 = fbm(size, size, [(32, 32), (12, 12)], seed=102)
    fissure = np.clip((n1 - 0.36) * 2.6, 0.0, 1.0)
    rgb = lerp_color(fissure, [0.09, 0.065, 0.05], [0.34, 0.22, 0.14])
    # Subtle lichen/moss and highlight plates
    moss_mask = np.clip((n2 - 0.66) * 4.0, 0.0, 1.0) * fissure
    rgb = rgb * (1.0 - moss_mask[..., None] * 0.45) + np.array([0.19, 0.24, 0.16]) * (moss_mask[..., None] * 0.45)
    # Fine grain noise
    grain = _value_noise(size, size, 4, 2, seed=103) * 0.08 - 0.04
    rgb = np.clip(rgb + grain[..., None], 0.0, 1.0)
    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_dark_logs(size=256):
    # Horizontal weathered timber logs with grain, knots, dark soot
    n_grain = fbm(size, size, [(10, 96), (5, 42), (3, 16)], seed=201)
    n_blotch = fbm(size, size, [(64, 64), (24, 24)], seed=202)
    y = np.linspace(0, 1, size, endpoint=False)[:, None]
    # 3 subtle horizontal log bands so tiling on log courses looks rich
    band = np.abs(np.sin(y * math.pi * 3.0)) ** 0.35
    val = np.clip(n_grain * 0.65 + n_blotch * 0.35, 0.0, 1.0) * (0.55 + 0.45 * band)
    rgb = lerp_color(val, [0.11, 0.085, 0.07], [0.33, 0.25, 0.19])
    # Add 2 dark knots
    yy, xx = np.mgrid[0:size, 0:size]
    for ky, kx, ry, rx in [(82, 95, 11, 18), (195, 180, 9, 15)]:
        d = np.sqrt(((yy - ky) / ry) ** 2 + ((xx - kx) / rx) ** 2)
        knot = np.clip(1.0 - d, 0.0, 1.0) ** 1.6
        rgb = rgb * (1.0 - knot[..., None] * 0.55)
    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_old_planks(size=256):
    # 4 vertical planks with bevel gaps, varied wood tone, iron nail dots
    n_grain = fbm(size, size, [(96, 12), (40, 6), (12, 3)], seed=301)
    n_var = fbm(size, size, [(48, 48), (16, 16)], seed=302)
    xx = np.arange(size)[None, :]
    yy = np.arange(size)[:, None]
    plank_w = size // 4
    plank_idx = (xx // plank_w) % 4
    in_plank_x = xx % plank_w
    gap = (in_plank_x < 2) | (in_plank_x >= plank_w - 2)
    plank_tint = np.array([0.92, 1.05, 0.86, 1.0], dtype=np.float32)[plank_idx]

    val = np.clip((n_grain * 0.72 + n_var * 0.28) * plank_tint, 0.0, 1.0)
    rgb = lerp_color(val, [0.14, 0.11, 0.085], [0.38, 0.30, 0.23])
    rgb[:, gap[0]] *= 0.28

    # Iron nail heads near top & bottom of planks
    for p in range(4):
        cx = p * plank_w + plank_w // 2
        for ny, dx in [(22, -12), (22, 12), (size - 22, -12), (size - 22, 12)]:
            d = np.sqrt((yy - ny) ** 2 + (xx - (cx + dx)) ** 2)
            nail = d < 3.0
            rgb[nail] = [0.10, 0.10, 0.11]

    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_log_end(size=256):
    # Concentric growth rings + radial cracks + outer bark ring
    yy, xx = np.mgrid[0:size, 0:size]
    cy, cx = size * 0.5, size * 0.5
    dy = (yy - cy) / (size * 0.48)
    dx = (xx - cx) / (size * 0.48)
    r = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)

    wobble = fbm(size, size, [(32, 32), (12, 12)], seed=401) * 0.09
    rw = r + wobble
    rings = 0.5 + 0.5 * np.sin(rw * 46.0)
    heartwood = np.clip(1.0 - r * 0.85, 0.0, 1.0)
    base_val = np.clip(0.35 + 0.42 * rings + 0.18 * (1.0 - heartwood), 0.0, 1.0)
    rgb = lerp_color(base_val, [0.35, 0.22, 0.12], [0.76, 0.57, 0.36])

    # Bark rim at r > 0.84
    bark_mask = np.clip((rw - 0.84) * 14.0, 0.0, 1.0)
    bark_col = make_pine_bark(size)[..., :3]
    rgb = rgb * (1.0 - bark_mask[..., None]) + bark_col * bark_mask[..., None]

    # Radial drying cracks
    for crack_ang, length in [(0.45, 0.72), (-1.9, 0.55), (2.35, 0.62)]:
        da = np.abs(np.arctan2(np.sin(ang - crack_ang), np.cos(ang - crack_ang)))
        crack = (da < 0.035 * (1.0 - r * 0.5)) & (r < length)
        rgb[crack] *= 0.22

    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def draw_pine_branch(h, w, seed=501, dense=False):
    """Paint a lush layered spruce/pine needle bough growing upward from bottom-center."""
    rng = np.random.default_rng(seed)
    canvas = np.zeros((h, w, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:h, 0:w]

    def paint_segment(x0, y0, x1, y1, r0, r1, col):
        x0, x1 = max(2, min(w - 3, x0)), max(2, min(w - 3, x1))
        y0, y1 = max(2, min(h - 3, y0)), max(2, min(h - 3, y1))
        vx, vy = x1 - x0, y1 - y0
        l2 = vx * vx + vy * vy + 1e-6
        t = np.clip(((xx - x0) * vx + (yy - y0) * vy) / l2, 0.0, 1.0)
        px = x0 + vx * t
        py = y0 + vy * t
        rad = r0 * (1.0 - t) + r1 * t
        dist = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
        mask = dist <= rad
        canvas[mask, :3] = col
        canvas[mask, 3] = 1.0

    cx = w * 0.5
    sub_twigs = []
    steps = 12 if not dense else 15
    for i in range(steps):
        frac = (i + 0.5) / (steps + 0.5)
        ty = h * (0.10 + frac * 0.80)
        envelope = (1.0 - frac * 0.72) * (0.75 + 0.25 * math.sin(frac * math.pi))
        span = w * 0.42 * envelope
        for side in (-1, 1):
            ang_up = h * (0.06 + 0.06 * frac)
            tx = cx + side * span * rng.uniform(0.88, 1.05)
            ey = ty + ang_up * rng.uniform(0.85, 1.15)
            sub_twigs.append((cx, ty, tx, ey, frac))

    # Layer 1: dark shadow interior needle tufts
    # Layer 2: mid-tone dense pine needles
    # Layer 3: outer tip highlights
    n_needles = 480 if not dense else 580
    for idx in range(n_needles):
        layer = idx / n_needles
        if sub_twigs and rng.random() < 0.84:
            x0, y0, x1, y1, frac = sub_twigs[rng.integers(0, len(sub_twigs))]
            t = rng.uniform(0.05, 1.0)
            bx = x0 + (x1 - x0) * t
            by = y0 + (y1 - y0) * t
            base_ang = math.atan2(y1 - y0, x1 - x0)
            dir_ang = base_ang + rng.uniform(-0.95, 0.95)
        else:
            t = rng.uniform(0.14, 0.96)
            bx = cx + rng.uniform(-6, 6)
            by = h * t
            dir_ang = math.pi * 0.5 + rng.uniform(-0.85, 0.85)

        nlen = rng.uniform(14, 28) * (1.0 - 0.28 * (by / h))
        nx = bx + math.cos(dir_ang) * nlen
        ny = by + math.sin(dir_ang) * nlen
        if layer < 0.40:
            col = [0.055, 0.11, 0.065]
            r0, r1 = 3.6, 1.4
        elif layer < 0.82:
            col = [0.11, 0.21, 0.105]
            r0, r1 = 2.8, 1.0
        else:
            col = [0.19, 0.31, 0.14]
            r0, r1 = 2.1, 0.7
        paint_segment(bx, by, nx, ny, r0, r1, col)

    # Woody stem only near the base & subtle inner spine
    paint_segment(cx, 4, cx, h * 0.72, 4.2, 1.1, [0.18, 0.11, 0.07])
    return canvas


def draw_fern(size=256):
    rng = np.random.default_rng(601)
    canvas = np.zeros((size, size, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:size, 0:size]
    cx = size * 0.5

    def paint_leaf(x0, y0, x1, y1, width, col):
        vx, vy = x1 - x0, y1 - y0
        l2 = vx * vx + vy * vy + 1e-6
        t = np.clip(((xx - x0) * vx + (yy - y0) * vy) / l2, 0.0, 1.0)
        px = x0 + vx * t
        py = y0 + vy * t
        rad = width * np.sin(t * math.pi) ** 0.7 + 0.8
        dist = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
        m = dist <= rad
        canvas[m, :3] = col
        canvas[m, 3] = 1.0

    # Central rachis + 12 pairs of serrated pinnae
    for i in range(13):
        frac = (i + 1) / 14.0
        sy = size * (0.12 + frac * 0.80)
        arch = math.sin(frac * math.pi) ** 0.65
        plen = size * (0.40 * arch + 0.05)
        for side in (-1, 1):
            ex = cx + side * plen
            ey = sy + size * 0.07
            col = [0.13, 0.25, 0.11] if i % 2 == 0 else [0.18, 0.31, 0.14]
            paint_leaf(cx, sy, ex, ey, 6.5 * arch + 2.0, col)
    paint_leaf(cx, 6, cx, size * 0.93, 2.4, [0.16, 0.26, 0.12])
    return canvas


def draw_grass_tuft(size=256):
    rng = np.random.default_rng(701)
    canvas = np.zeros((size, size, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:size, 0:size]

    for i in range(22):
        bx = size * 0.5 + rng.uniform(-36, 36)
        by = 4.0
        bend = rng.uniform(-65, 65) + (bx - size * 0.5) * 0.85
        tip_y = size * rng.uniform(0.55, 0.94)
        base_w = rng.uniform(4.2, 7.0)
        dry = rng.random() < 0.18

        t = np.clip((yy - by) / max(tip_y - by, 1.0), 0.0, 1.0)
        cx_curve = bx + bend * (t ** 1.6)
        half_w = base_w * (1.0 - t * 0.92)
        mask = (yy >= by) & (yy <= tip_y) & (np.abs(xx - cx_curve) <= half_w)

        if dry:
            c0, c1 = np.array([0.18, 0.16, 0.09]), np.array([0.42, 0.37, 0.19])
        else:
            c0, c1 = np.array([0.08, 0.13, 0.06]), np.array([0.25, 0.36, 0.16])
        col = c0[None, None, :] * (1.0 - t[..., None]) + c1[None, None, :] * t[..., None]
        canvas[mask, :3] = col[mask]
        canvas[mask, 3] = 1.0
    return canvas


def make_stone_masonry(size=256):
    rng = np.random.default_rng(801)
    # 6 staggered stone courses
    n_tex = fbm(size, size, [(28, 28), (10, 10), (4, 4)], seed=802)
    yy, xx = np.mgrid[0:size, 0:size]
    rows = 6
    row_h = size / rows
    pts = []
    for r in range(rows):
        cols = rng.integers(4, 6)
        cw = size / cols
        offset = (r % 2) * (cw * 0.5)
        for c in range(cols):
            px = (c * cw + offset + rng.uniform(-cw * 0.20, cw * 0.20)) % size
            py = r * row_h + row_h * 0.5 + rng.uniform(-row_h * 0.20, row_h * 0.20)
            tone = rng.uniform(0.75, 1.25)
            warm = rng.uniform(-0.04, 0.04)
            pts.append((py, px, tone, warm))

    best_d1 = np.full((size, size), 1e9, dtype=np.float32)
    best_d2 = np.full((size, size), 1e9, dtype=np.float32)
    cell_tone = np.ones((size, size), dtype=np.float32)
    cell_warm = np.zeros((size, size), dtype=np.float32)

    for py, px, tone, warm in pts:
        dy = np.minimum(np.abs(yy - py), size - np.abs(yy - py))
        dx = np.minimum(np.abs(xx - px), size - np.abs(xx - px))
        d = np.sqrt((dy * 1.25) ** 2 + dx ** 2)
        m1 = d < best_d1
        best_d2 = np.where(m1, best_d1, np.minimum(best_d2, d))
        best_d1 = np.where(m1, d, best_d1)
        cell_tone = np.where(m1, tone, cell_tone)
        cell_warm = np.where(m1, warm, cell_warm)

    mortar = np.clip((best_d2 - best_d1) / 5.5, 0.0, 1.0)
    val = np.clip((0.36 + 0.40 * n_tex) * cell_tone, 0.0, 1.0)
    rgb = lerp_color(val, [0.16, 0.16, 0.16], [0.45, 0.43, 0.40])
    rgb[..., 0] = np.clip(rgb[..., 0] + cell_warm, 0.0, 1.0)
    rgb[..., 2] = np.clip(rgb[..., 2] - cell_warm, 0.0, 1.0)
    rgb = rgb * mortar[..., None] + np.array([0.09, 0.085, 0.08]) * (1.0 - mortar[..., None])

    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_forged_metal(size=256):
    n_hammer = fbm(size, size, [(24, 24), (10, 10), (4, 4)], seed=901)
    n_rust = fbm(size, size, [(48, 48), (18, 18)], seed=902)
    yy = np.linspace(0.0, 1.0, size)[:, None]
    # Bright sharpened bevel band at top (v near 1) so axe blade edge gleams
    edge_gleam = np.clip((yy - 0.78) / 0.22, 0.0, 1.0) ** 1.4
    base_steel = lerp_color(n_hammer, [0.16, 0.18, 0.20], [0.42, 0.45, 0.48])
    rust_mask = np.clip((n_rust - 0.58) * 3.5, 0.0, 1.0) * (1.0 - edge_gleam)
    rust_col = np.array([0.38, 0.18, 0.09], dtype=np.float32)
    rgb = base_steel * (1.0 - rust_mask[..., None] * 0.7) + rust_col * (rust_mask[..., None] * 0.7)
    # Sharpened bright edge
    rgb = rgb * (1.0 - edge_gleam[..., None] * 0.75) + np.array([0.68, 0.72, 0.76]) * (edge_gleam[..., None] * 0.75)
    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_cloth_leather(size=256):
    # Top half (y >= size//2): coarse olive-khaki canvas sleeve; Bottom half: dark weathered leather glove
    n_w = fbm(size, size, [(32, 32), (8, 8)], seed=1001)
    yy, xx = np.mgrid[0:size, 0:size]
    weave = 0.5 + 0.25 * np.sin(xx * 1.4) + 0.25 * np.sin(yy * 1.4)

    canvas_rgb = lerp_color(np.clip(n_w * 0.75 + weave * 0.25, 0.0, 1.0), [0.21, 0.20, 0.14], [0.41, 0.39, 0.29])
    leather_rgb = lerp_color(n_w, [0.10, 0.075, 0.055], [0.24, 0.18, 0.13])

    rgb = np.where(yy[..., None] >= size // 2, canvas_rgb, leather_rgb)
    # Stitch seam near split
    seam = np.abs(yy[:, 0] - (size // 2 + 8)) < 2
    rgb[seam, :] *= 0.55
    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_emissive_glass(size=256):
    # Warm amber window/lantern glow with dark wood/iron muntin crossbars
    yy, xx = np.mgrid[0:size, 0:size]
    ny = np.abs(yy / (size * 0.5) - 1.0)
    nx = np.abs(xx / (size * 0.5) - 1.0)
    rad = np.sqrt(nx * nx + ny * ny)
    glow = np.clip(1.0 - rad * 0.45, 0.2, 1.0)
    n_var = fbm(size, size, [(32, 32), (12, 12)], seed=1101) * 0.14
    glow = np.clip(glow + n_var - 0.07, 0.0, 1.0)
    rgb = lerp_color(glow, [0.75, 0.28, 0.03], [1.0, 0.74, 0.28])

    # Frame border and crossbars
    frame = (xx < 12) | (xx >= size - 12) | (yy < 12) | (yy >= size - 12) | (np.abs(xx - size // 2) < 6) | (np.abs(yy - size // 2) < 6)
    rgb[frame] = [0.09, 0.07, 0.05]
    out = np.ones((size, size, 4), dtype=np.float32)
    out[..., :3] = rgb
    return out


def make_terrain_layers(size=512):
    q = size // 2
    # TL: Mud, TR: Moss + Needles, BL: Trail, BR: Dark Rock
    n1 = fbm(q, q, [(40, 40), (14, 14), (5, 5)], seed=1201)
    mud = lerp_color(n1, [0.09, 0.065, 0.045], [0.22, 0.16, 0.11])

    n2 = fbm(q, q, [(48, 48), (16, 16), (4, 4)], seed=1202)
    moss = lerp_color(n2, [0.09, 0.13, 0.07], [0.23, 0.28, 0.13])
    # Scatter brown pine needles
    rng = np.random.default_rng(1203)
    needles = rng.random((q, q)) > 0.94
    moss[needles] = [0.30, 0.20, 0.11]

    n3 = fbm(q, q, [(32, 32), (10, 10), (3, 3)], seed=1204)
    trail = lerp_color(n3, [0.18, 0.14, 0.10], [0.35, 0.28, 0.20])

    n4 = fbm(q, q, [(48, 48), (16, 16), (6, 6)], seed=1205)
    cracks = np.abs(n4 - 0.5) * 4.0
    rock = lerp_color(np.clip(cracks, 0.0, 1.0), [0.11, 0.12, 0.13], [0.28, 0.30, 0.31])

    atlas = np.ones((size, size, 4), dtype=np.float32)
    atlas[q:, :q, :3] = mud
    atlas[q:, q:, :3] = moss
    atlas[:q, :q, :3] = trail
    atlas[:q, q:, :3] = rock
    return sharpen_rgb(atlas, 0.28)


def save_rgba_png(name, arr, tex_dir):
    h, w, _ = arr.shape
    img = bpy.data.images.get(name)
    if img is None:
        img = bpy.data.images.new(name, width=w, height=h, alpha=True)
    else:
        img.scale(w, h)
    # Blender expects float RGBA flattened bottom-to-top
    img.pixels.foreach_set(np.clip(arr, 0.0, 1.0).astype(np.float32).ravel())
    out_path = os.path.join(tex_dir, f"{name}.png")
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    img.pack()
    print(f"Saved & packed {out_path} ({w}x{h})")
    return out_path


def make_gothic_terrain_tiles(size=512):
    """Create 4 seamless 512x512 Gothic 3 Terrain Layer tiles + packed preview sheet."""
    rng = np.random.default_rng(1400)

    # 1. Lush Gothic 3 Meadow Grass + Moss
    n_g1 = fbm(size, size, [(128, 128), (64, 64), (24, 24), (8, 8)], seed=1401)
    n_g2 = fbm(size, size, [(48, 48), (12, 12), (4, 4)], seed=1402)
    grass = lerp_color(n_g1, [0.15, 0.23, 0.085], [0.34, 0.43, 0.14])
    dry_mask = np.clip((n_g2 - 0.58) * 3.2, 0.0, 1.0)
    grass = grass * (1.0 - dry_mask[..., None] * 0.45) + np.array([0.40, 0.36, 0.16]) * (dry_mask[..., None] * 0.45)
    # Fine grass blade speckles
    speck = (rng.random((size, size)) > 0.90)
    grass[speck] *= 0.80
    t_grass = np.ones((size, size, 4), dtype=np.float32)
    t_grass[..., :3] = grass
    t_grass = sharpen_rgb(t_grass, 0.30)

    # 2. Forest Floor (Pine Needles + Dark Moss)
    n_f1 = fbm(size, size, [(96, 96), (32, 32), (10, 10), (4, 4)], seed=1403)
    forest = lerp_color(n_f1, [0.095, 0.11, 0.06], [0.22, 0.24, 0.11])
    needles = rng.random((size, size)) > 0.88
    forest[needles] = [0.32, 0.21, 0.11]
    t_forest = np.ones((size, size, 4), dtype=np.float32)
    t_forest[..., :3] = forest
    t_forest = sharpen_rgb(t_forest, 0.28)

    # 3. Dirt Trail (Warm Ochre Earth + Pebbles)
    n_d1 = fbm(size, size, [(80, 80), (28, 28), (8, 8), (3, 3)], seed=1404)
    dirt = lerp_color(n_d1, [0.22, 0.17, 0.11], [0.44, 0.35, 0.23])
    pebble = rng.random((size, size)) > 0.965
    dirt[pebble] = [0.48, 0.45, 0.39]
    t_dirt = np.ones((size, size, 4), dtype=np.float32)
    t_dirt[..., :3] = dirt
    t_dirt = sharpen_rgb(t_dirt, 0.30)

    # 4. Cliff Rock (Striated Granite/Shale + Moss Seams)
    n_r1 = fbm(size, size, [(32, 128), (14, 56), (6, 20), (3, 8)], seed=1405)
    n_r2 = fbm(size, size, [(64, 64), (20, 20)], seed=1406)
    cracks = np.clip(np.abs(n_r1 - 0.5) * 3.2, 0.0, 1.0)
    rock = lerp_color(cracks, [0.11, 0.115, 0.11], [0.33, 0.33, 0.30])
    moss_r = np.clip((n_r2 - 0.64) * 3.5, 0.0, 1.0) * cracks
    rock = rock * (1.0 - moss_r[..., None] * 0.50) + np.array([0.19, 0.25, 0.13]) * (moss_r[..., None] * 0.50)
    t_rock = np.ones((size, size, 4), dtype=np.float32)
    t_rock[..., :3] = rock
    t_rock = sharpen_rgb(t_rock, 0.36)

    return t_grass, t_forest, t_dirt, t_rock


def generate_all(tex_dir, unity_tex_dir=None):
    os.makedirs(tex_dir, exist_ok=True)
    if unity_tex_dir:
        os.makedirs(unity_tex_dir, exist_ok=True)

    def emit(name, arr):
        save_rgba_png(name, arr, tex_dir)
        if unity_tex_dir:
            save_rgba_png(name, arr, unity_tex_dir)

    # 1. T_Wood_Trim (512x512)
    wood = np.ones((512, 512, 4), dtype=np.float32)
    wood[256:, :256] = make_pine_bark(256)
    wood[256:, 256:] = make_dark_logs(256)
    wood[:256, :256] = make_old_planks(256)
    wood[:256, 256:] = make_log_end(256)
    wood = sharpen_rgb(wood, 0.32)
    emit("T_Wood_Trim", wood)

    # 2. T_Foliage_Cutout (512x512 RGBA)
    fol = np.zeros((512, 512, 4), dtype=np.float32)
    fol[256:, :256] = draw_pine_branch(256, 256, seed=501, dense=False)
    fol[:256, :256] = draw_pine_branch(256, 256, seed=509, dense=True)
    fol[256:, 256:] = draw_fern(256)
    fol[:256, 256:] = draw_grass_tuft(256)
    rgb_sharp = sharpen_rgb(fol, 0.25)
    fol[..., :3] = np.where(fol[..., 3:4] > 0.5, rgb_sharp[..., :3], fol[..., :3])
    emit("T_Foliage_Cutout", fol)

    # 3. T_Props_Metal_Stone (512x512)
    props = np.ones((512, 512, 4), dtype=np.float32)
    props[256:, :256] = make_stone_masonry(256)
    props[256:, 256:] = make_forged_metal(256)
    props[:256, :256] = make_cloth_leather(256)
    props[:256, 256:] = make_emissive_glass(256)
    props = sharpen_rgb(props, 0.30)
    emit("T_Props_Metal_Stone", props)

    # 4. Packed T_Terrain_Layers + 4 seamless 512x512 Unity Terrain tiles
    terr = make_terrain_layers(512)
    emit("T_Terrain_Layers", terr)

    t_grass, t_forest, t_dirt, t_rock = make_gothic_terrain_tiles(512)
    emit("T_Terr_GrassMoss", t_grass)
    emit("T_Terr_ForestFloor", t_forest)
    emit("T_Terr_DirtTrail", t_dirt)
    emit("T_Terr_CliffRock", t_rock)


if __name__ == "__main__":
    tex_dir = r"D:\UnityProjects\WEB\Perimeter\ArtSource\CedarValley\Textures"
    unity_tex_dir = r"D:\UnityProjects\WEB\Perimeter\Assets\Art\CedarValley\Textures"
    generate_all(tex_dir, unity_tex_dir)
