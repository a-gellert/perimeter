"""Detailed weapon and gear builders for the Perimeter kit."""

import math
from polylib import Kit, TAU


def _bore(k, x0, x1, r, z, pal="metal_dark", sides=8, y=0.0):
    k.sweep([(x0, y, z), (x1, y, z)], r, sides, pal)


def axe():
    k = Kit(seed=71)
    k.sweep([(0.0, 0.0, 0.0), (0.0, 0.0, 0.10), (0.004, 0.0, 0.42),
             (0.012, 0.0, 0.66), (0.014, 0.0, 0.76)], 0.019, 6, "wood_mid")
    k.lathe([(0.0, 0.02), (0.024, 0.02), (0.023, 0.20), (0.0, 0.20)], 8, "leather")
    k.ring((0.0, 0.0, 0.052), 0.013, 0.004, 8, 4, "leather_dark", axis="Y")
    k.prism([(-0.075, 0.640), (0.020, 0.622), (0.140, 0.652), (0.192, 0.700),
             (0.186, 0.748), (0.020, 0.778), (-0.075, 0.762)],
            "Y", 0.030, (0.0, 0.0, 0.0), "metal_dark")
    k.prism([(0.135, 0.660), (0.192, 0.700), (0.186, 0.748), (0.130, 0.766)],
            "Y", 0.021, (0.0, 0.0, 0.0), "metal_light")
    k.box((-0.088, 0.0, 0.702), (0.032, 0.036, 0.104), "metal_mid")
    k.box((0.008, 0.0, 0.702), (0.052, 0.044, 0.112), "metal_mid")
    k.box((-0.020, 0.0, 0.702), (0.090, 0.010, 0.140), "metal_light")
    return k.to_object("SM_Axe")


def knife():
    k = Kit(seed=72)
    k.prism([(0.020, 0.000), (0.046, 0.000), (0.052, 0.095), (0.044, 0.185),
             (0.022, 0.232), (0.012, 0.238)],
            "Y", 0.010, (0.0, 0.0, 0.0), "metal_light")
    k.prism([(0.038, 0.045), (0.048, 0.070), (0.043, 0.165), (0.032, 0.150)],
            "Y", 0.011, (0.0, 0.0, 0.0), "metal_mid")
    k.box((0.0, 0.0, 0.0), (0.092, 0.022, 0.017), "metal_dark")
    k.lathe([(0.0, -0.008), (0.022, -0.014), (0.024, -0.040), (0.022, -0.112),
             (0.019, -0.138), (0.0, -0.144)], 8, "leather")
    for z in (-0.045, -0.080, -0.115):
        k.sweep([(-0.025, 0.0, z), (0.025, 0.0, z)], 0.005, 6, "brass")
    k.rotate_all(1.35, "Y")
    k.translate_all((0.0, 0.0, 0.06))
    return k.to_object("SM_Knife")


def nail_bat():
    k = Kit(seed=86)
    k.lathe([(0.0, 0.0), (0.026, 0.0), (0.028, 0.05), (0.030, 0.16), (0.040, 0.46),
             (0.050, 0.78), (0.044, 0.86), (0.0, 0.90)], 9, "wood_mid")
    k.lathe([(0.0, 0.02), (0.031, 0.02), (0.031, 0.17), (0.0, 0.17)], 9, "leather_dark")
    k.ring((0.0, 0.0, 0.015), 0.024, 0.006, 9, 4, "leather", axis="Z")
    for ring, count in ((0, 5), (1, 5), (2, 4)):
        for i in range(count):
            a = TAU * i / count + ring * 0.6
            z = 0.58 + ring * 0.085
            r = 0.046
            base = (r * math.cos(a), r * math.sin(a), z)
            tip = ((r + 0.062) * math.cos(a), (r + 0.062) * math.sin(a), z + 0.018)
            k.sweep([base, tip], 0.0038, 4, "metal_light")
            k.lathe([(0.0, 0.0), (0.009, 0.0), (0.0, 0.004)], 6, "metal_mid",
                    xy=(base[0], base[1]))
    return k.to_object("SM_NailBat")


def toz():
    k = Kit(seed=73)
    Z = 0.150
    for sy in (-0.020, 0.020):
        k.sweep([(0.30, sy, Z), (1.02, sy, Z)], 0.017, 8, "metal_dark")
        k.sweep([(0.98, sy, Z), (1.03, sy, Z)], 0.019, 8, "metal_mid")
    k.box((0.66, 0.0, Z + 0.020), (0.62, 0.012, 0.020), "metal_mid")
    k.sweep([(1.01, 0.0, Z + 0.030), (1.01, 0.0, Z + 0.045)], 0.005, 6, "brass")
    k.box((0.24, 0.0, Z - 0.012), (0.17, 0.090, 0.088), "iron")
    k.box((0.245, 0.0, Z + 0.036), (0.10, 0.030, 0.016), "metal_mid")
    k.sweep([(0.30, 0.0, Z + 0.040), (0.34, 0.0, Z + 0.040)], 0.010, 6, "metal_light")
    k.sweep([(0.10, 0.0, Z - 0.048), (0.16, 0.0, Z - 0.048)], 0.008, 6, "metal_dark")
    k.prism([(0.40, Z - 0.082), (0.40, Z - 0.012), (0.72, Z - 0.018), (0.76, Z - 0.062),
             (0.62, Z - 0.086)], "Y", 0.090, (0.0, 0.0, 0.0), "wood_mid")
    k.box((0.70, 0.0, Z - 0.070), (0.05, 0.094, 0.016), "metal_dark")
    k.prism([(0.17, Z - 0.052), (0.17, Z + 0.022), (0.02, Z + 0.012), (-0.16, Z - 0.022),
             (-0.21, Z - 0.118), (0.00, Z - 0.140), (0.17, Z - 0.104)],
            "Y", 0.078, (0.0, 0.0, 0.0), "wood_mid")
    k.box((-0.20, 0.0, Z - 0.070), (0.02, 0.080, 0.070), "leather_dark")
    k.sweep([(0.14, 0.0, Z - 0.080), (0.18, 0.0, Z - 0.104), (0.25, 0.0, Z - 0.100),
             (0.29, 0.0, Z - 0.072)], 0.006, 5, "metal_dark")
    for dx in (0.185, 0.225):
        k.sweep([(dx, 0.0, Z - 0.075), (dx, 0.0, Z - 0.055)], 0.004, 5, "metal_light")
    k.box((0.06, 0.0, Z - 0.052), (0.05, 0.030, 0.020), "metal_mid")
    return k.to_object("SM_TOZ")


def ak74():
    k = Kit(seed=74)
    Z = 0.225
    # butt stock + butt plate
    k.prism([(-0.03, Z - 0.060), (-0.03, Z + 0.050), (0.22, Z + 0.034), (0.22, Z - 0.048)],
            "Y", 0.052, (0.0, 0.0, 0.0), "wood_mid")
    k.box((-0.030, 0.0, Z - 0.005), (0.020, 0.054, 0.112), "leather_dark")
    k.box((0.03, 0.0, Z - 0.052), (0.06, 0.014, 0.016), "metal_dark")
    # receiver
    k.box((0.37, 0.0, Z - 0.020), (0.30, 0.055, 0.105), "iron")
    k.box((0.35, 0.0, Z + 0.042), (0.26, 0.045, 0.026), "metal_dark")
    for i in range(3):
        k.box((0.28 + i * 0.045, 0.0, Z + 0.058), (0.016, 0.040, 0.010), "metal_mid")
    k.box((0.30, 0.0, Z - 0.005), (0.16, 0.058, 0.030), "metal_mid")
    k.sweep([(0.36, 0.0, Z + 0.012), (0.50, 0.0, Z + 0.012)], 0.010, 6, "metal_mid")
    # selector lever
    k.box((0.44, 0.036, Z + 0.020), (0.13, 0.010, 0.026), "metal_light")
    # pistol grip
    k.box((0.445, 0.0, Z - 0.140), (0.048, 0.044, 0.140), "wood_dark", rot=(0.0, 0.22, 0.0))
    # curved magazine with ribs
    k.box((0.555, 0.0, Z - 0.115), (0.085, 0.046, 0.150), "metal_dark", rot=(0.0, 0.16, 0.0))
    k.box((0.590, 0.0, Z - 0.240), (0.080, 0.046, 0.100), "metal_dark", rot=(0.0, 0.42, 0.0))
    for i in range(3):
        k.box((0.545 + i * 0.030, 0.0, Z - 0.095 - i * 0.052), (0.012, 0.050, 0.060),
              "iron", rot=(0.0, 0.24, 0.0))
    # trigger guard + trigger
    k.sweep([(0.435, 0.0, Z - 0.072), (0.485, 0.0, Z - 0.104), (0.550, 0.0, Z - 0.100),
             (0.580, 0.0, Z - 0.072)], 0.006, 5, "metal_dark")
    k.box((0.500, 0.0, Z - 0.090), (0.014, 0.012, 0.040), "metal_light", rot=(0.0, 0.25, 0.0))
    # handguards
    k.box((0.625, 0.0, Z - 0.014), (0.20, 0.058, 0.072), "wood_mid")
    k.box((0.625, 0.0, Z + 0.048), (0.18, 0.040, 0.028), "wood_dark")
    k.box((0.530, 0.0, Z + 0.020), (0.030, 0.048, 0.036), "metal_dark")
    # barrel, gas block, front sight, brake
    k.sweep([(0.72, 0.0, Z + 0.008), (0.945, 0.0, Z + 0.008)], 0.013, 8, "metal_dark")
    k.sweep([(0.720, 0.0, Z + 0.062), (0.905, 0.0, Z + 0.062)], 0.009, 6, "metal_mid")
    k.box((0.905, 0.0, Z + 0.020), (0.048, 0.038, 0.100), "metal_dark")
    k.box((0.920, 0.0, Z + 0.072), (0.020, 0.016, 0.040), "metal_light")
    for sy in (-1, 1):
        k.box((0.920, sy * 0.020, Z + 0.062), (0.018, 0.008, 0.048), "metal_dark")
    k.sweep([(0.945, 0.0, Z + 0.008), (0.995, 0.0, Z + 0.008)], 0.018, 8, "metal_mid")
    k.box((0.518, 0.0, Z + 0.070), (0.040, 0.028, 0.030), "metal_dark")
    return k.to_object("SM_AK74")


def rifle():
    k = Kit(seed=75)
    Z = 0.115
    k.sweep([(0.52, 0.0, Z), (1.06, 0.0, Z)], 0.012, 8, "metal_dark")
    k.sweep([(0.99, 0.0, Z), (1.10, 0.0, Z)], 0.016, 8, "metal_mid")
    k.box((1.02, 0.0, Z + 0.030), (0.024, 0.020, 0.026), "metal_dark")
    k.prism([(-0.03, Z - 0.052), (-0.03, Z + 0.052), (0.26, Z + 0.038), (0.40, Z + 0.008),
             (0.42, Z - 0.032), (0.10, Z - 0.072), (-0.03, Z - 0.110)],
            "Y", 0.052, (0.0, 0.0, 0.0), "wood_mid")
    k.box((-0.030, 0.0, Z - 0.008), (0.020, 0.054, 0.118), "leather_dark")
    k.box((0.20, 0.0, Z + 0.050), (0.16, 0.040, 0.022), "wood_dark")
    k.prism([(0.42, Z - 0.058), (0.42, Z - 0.004), (0.72, Z - 0.014), (0.74, Z - 0.052)],
            "Y", 0.060, (0.0, 0.0, 0.0), "wood_mid")
    k.box((0.73, 0.0, Z - 0.040), (0.05, 0.064, 0.014), "metal_dark")
    k.box((0.42, 0.0, Z - 0.012), (0.14, 0.048, 0.070), "iron")
    k.sweep([(0.44, 0.0, Z + 0.010), (0.44, 0.070, Z - 0.008), (0.45, 0.090, Z - 0.032)],
            0.010, 6, "metal_mid")
    k.lathe([(0.0, 0.0), (0.014, 0.0), (0.014, 0.020), (0.0, 0.024)], 7, "metal_light",
            xy=(0.45, 0.090))
    k.box((0.56, 0.0, Z + 0.032), (0.05, 0.030, 0.026), "metal_dark")
    k.box((0.96, 0.0, Z + 0.028), (0.016, 0.016, 0.024), "metal_dark")
    k.sweep([(0.38, 0.0, Z - 0.062), (0.43, 0.0, Z - 0.092), (0.49, 0.0, Z - 0.088),
             (0.51, 0.0, Z - 0.062)], 0.006, 5, "metal_dark")
    k.box((0.44, 0.0, Z - 0.082), (0.012, 0.010, 0.034), "metal_light", rot=(0.0, 0.3, 0.0))
    k.box((0.46, 0.0, Z - 0.040), (0.07, 0.030, 0.016), "metal_mid")
    return k.to_object("SM_Rifle")


def _pistol(name, seed, length, slide_pal="metal_dark", grip_pal="wood_dark"):
    k = Kit(seed=seed)
    Z = 0.125
    k.box((0.0, 0.0, Z), (length, 0.028, 0.046), slide_pal)
    k.box((0.0, 0.0, Z - 0.026), (length * 0.85, 0.026, 0.020), "metal_mid")
    k.box((0.0, 0.0, Z + 0.024), (length * 0.9, 0.022, 0.006), "metal_light")
    _bore(k, -length * 0.52, -length * 0.34, 0.009, Z, "iron")
    k.lathe([(0.0, 0.0), (0.012, 0.0), (0.012, 0.010), (0.0, 0.010)], 7, "metal_mid",
            xy=(-length * 0.50, 0.0))
    for i in range(3):
        k.box((length * 0.42 + i * 0.012, 0.0, Z), (0.006, 0.030, 0.040), "iron")
    k.box((length * 0.30, 0.0, Z + 0.002), (0.030, 0.032, 0.030), "black")
    k.box((length * 0.10, 0.0, Z - 0.070), (0.034, 0.028, 0.086), grip_pal, rot=(0.0, -0.20, 0.0))
    k.box((length * 0.10, 0.0, Z - 0.070), (0.038, 0.032, 0.012), "leather_dark", rot=(0.0, -0.20, 0.0))
    k.sweep([(-length * 0.30, 0.0, Z - 0.040), (-length * 0.24, 0.0, Z - 0.072),
             (-length * 0.04, 0.0, Z - 0.072), (length * 0.02, 0.0, Z - 0.042)],
            0.006, 5, "metal_dark")
    k.box((-length * 0.20, 0.0, Z - 0.058), (0.012, 0.010, 0.030), "metal_light", rot=(0.0, 0.3, 0.0))
    k.box((-length * 0.48, 0.0, Z + 0.030), (0.010, 0.008, 0.012), "metal_light")
    k.box((length * 0.44, 0.0, Z + 0.026), (0.014, 0.020, 0.010), "metal_mid")
    return k.to_object(name)


def pm():
    return _pistol("SM_PM", 76, 0.165, "metal_dark", "leather_dark")


def tt():
    return _pistol("SM_TT", 77, 0.195, "iron", "wood_dark")


def bow():
    k = Kit(seed=78)
    for sign in (1, -1):
        pts = []
        for i in range(8):
            t = i / 7.0
            z = 0.06 + t * 0.66
            x = math.sin(math.pi * t * 0.5) * 0.19
            pts.append((x, 0.0, z if sign > 0 else -z))
        if sign < 0:
            pts.reverse()
        k.sweep(pts, 0.015, 6, "wood_mid")
        tip_z = 0.72 if sign > 0 else -0.72
        k.sweep([(0.19, 0.0, tip_z * 0.92), (0.20, 0.0, tip_z)], 0.011, 6, "bone")
        k.box((0.20, 0.0, tip_z), (0.014, 0.020, 0.020), "brass")
    k.box((0.0, 0.0, 0.0), (0.045, 0.040, 0.26), "wood_dark")
    k.box((0.0, 0.0, 0.0), (0.050, 0.044, 0.13), "leather")
    k.box((0.02, 0.0, 0.10), (0.030, 0.030, 0.016), "metal_mid")
    k.sweep([(0.20, 0.0, 0.72), (0.205, 0.0, 0.0), (0.20, 0.0, -0.72)], 0.004, 4, "bone")
    for z in (0.62, -0.62):
        k.sweep([(0.20, 0.0, z), (0.202, 0.0, z + 0.06)], 0.006, 5, "cloth_red")
    k.translate_all((0.0, 0.0, 0.78))
    return k.to_object("SM_Bow")


def arrow():
    k = Kit(seed=79)
    k.sweep([(0.0, 0.0, 0.78), (0.0, 0.0, 0.05)], 0.005, 5, "wood_light")
    k.prism([(-0.018, 0.0), (0.018, 0.0), (0.0, 0.085)], "Y", 0.007, (0.0, 0.0, 0.0), "metal_mid")
    k.box((0.0, 0.0, 0.055), (0.026, 0.008, 0.030), "metal_dark")
    for fx in (1, -1):
        k.prism([(fx * 0.004, 0.18), (fx * 0.004, 0.30), (fx * 0.040, 0.26)],
                "Y", 0.005, (0.0, 0.0, 0.0), "cloth_red")
    k.box((0.0, 0.0, 0.775), (0.012, 0.010, 0.020), "bone")
    return k.to_object("SM_Arrow")


def crossbow():
    k = Kit(seed=80)
    Z = 0.105
    k.box((0.10, 0.0, Z), (0.60, 0.055, 0.060), "wood_dark")
    k.box((-0.12, 0.0, Z + 0.026), (0.38, 0.030, 0.014), "iron")
    k.prism([(0.40, Z + 0.020), (0.40, Z + 0.070), (0.55, Z + 0.060), (0.63, Z + 0.010),
             (0.61, Z - 0.030), (0.42, Z - 0.030)],
            "Y", 0.052, (0.0, 0.0, 0.0), "wood_mid")
    k.box((0.60, 0.0, Z - 0.010), (0.020, 0.056, 0.070), "leather_dark")
    for sy in (-1, 1):
        k.sweep([(-0.06, sy * 0.03, Z + 0.020), (0.02, sy * 0.20, Z + 0.018),
                 (0.10, sy * 0.33, Z + 0.014)], 0.014, 5, "wood_mid")
        k.sweep([(0.10, sy * 0.33, Z + 0.014), (0.12, sy * 0.36, Z + 0.012)], 0.009, 5, "metal_mid")
        k.box((0.12, sy * 0.36, Z + 0.012), (0.020, 0.020, 0.026), "brass")
    k.sweep([(0.12, -0.36, Z + 0.012), (-0.10, 0.0, Z + 0.055), (0.12, 0.36, Z + 0.012)],
            0.004, 4, "bone")
    k.box((-0.14, 0.0, Z - 0.010), (0.16, 0.036, 0.054), "iron")
    k.sweep([(-0.20, 0.0, Z - 0.020), (-0.26, 0.0, Z - 0.045), (-0.20, 0.0, Z - 0.062)],
            0.007, 5, "metal_dark")
    k.sweep([(-0.32, 0.0, Z - 0.020), (-0.36, 0.0, Z + 0.005), (-0.36, 0.0, Z + 0.040),
             (-0.30, 0.0, Z + 0.050)], 0.006, 5, "metal_dark")
    k.box((0.05, 0.0, Z + 0.038), (0.10, 0.026, 0.016), "metal_dark")
    k.box((0.05, 0.0, Z + 0.052), (0.012, 0.012, 0.014), "metal_light")
    k.box((0.22, 0.0, Z + 0.010), (0.24, 0.012, 0.008), "coal")
    return k.to_object("SM_Crossbow")


def bolt():
    k = Kit(seed=81)
    k.sweep([(0.0, 0.0, 0.36), (0.0, 0.0, 0.04)], 0.005, 5, "wood_light")
    k.sweep([(0.0, 0.0, 0.06), (0.0, 0.0, 0.12)], 0.007, 6, "metal_dark")
    k.prism([(-0.012, 0.0), (0.012, 0.0), (0.0, 0.048)], "Y", 0.006, (0.0, 0.0, 0.0), "metal_mid")
    for fx in (1, -1):
        k.prism([(fx * 0.003, 0.10), (fx * 0.003, 0.16), (fx * 0.022, 0.13)],
                "Y", 0.005, (0.0, 0.0, 0.0), "cloth_blue")
    k.box((0.0, 0.0, 0.356), (0.010, 0.008, 0.014), "bone")
    return k.to_object("SM_Bolt")


def ammo_shell():
    k = Kit(seed=82)
    for i in range(5):
        x = (i - 2) * 0.034
        k.lathe([(0.0, 0.0), (0.012, 0.0), (0.012, 0.014), (0.0, 0.014)], 9, "brass", xy=(x, 0.0))
        k.lathe([(0.0, 0.014), (0.012, 0.014), (0.012, 0.062), (0.009, 0.070), (0.0, 0.070)],
                9, "veg_red", xy=(x, 0.0))
        k.lathe([(0.0, 0.070), (0.009, 0.070), (0.0, 0.074)], 9, "rust_dark", xy=(x, 0.0))
        k.ring((x, 0.0, 0.012), 0.0128, 0.0022, 9, 4, "copper", axis="Z")
    return k.to_object("SM_AmmoShell")


def ammo_rifle():
    k = Kit(seed=83)
    for i in range(8):
        x = (i - 3.5) * 0.027
        k.lathe([(0.0, 0.0), (0.009, 0.0), (0.009, 0.006), (0.008, 0.042), (0.0065, 0.050),
                 (0.0, 0.050)], 8, "brass", xy=(x, 0.0))
        k.lathe([(0.0, 0.050), (0.0065, 0.050), (0.0068, 0.062), (0.004, 0.078), (0.0, 0.090)],
                8, "copper", xy=(x, 0.0))
    return k.to_object("SM_AmmoRifle")


def ammo_pistol():
    k = Kit(seed=84)
    for i in range(8):
        x = (i - 3.5) * 0.023
        k.lathe([(0.0, 0.0), (0.007, 0.0), (0.007, 0.005), (0.0065, 0.026), (0.0, 0.028)],
                7, "brass", xy=(x, 0.0))
        k.lathe([(0.0, 0.028), (0.0055, 0.028), (0.0055, 0.038), (0.0, 0.048)], 7, "copper",
                xy=(x, 0.0))
    return k.to_object("SM_AmmoPistol")


def ammo_box():
    k = Kit(seed=85)
    k.box((0.0, 0.0, 0.048), (0.17, 0.10, 0.096), "cloth_beige")
    k.box((0.0, 0.0, 0.100), (0.175, 0.105, 0.012), "paper")
    k.box((0.0, 0.0, 0.107), (0.15, 0.085, 0.006), "label_green")
    k.box((0.0, -0.052, 0.048), (0.11, 0.004, 0.050), "label_green")
    k.box((0.0, -0.052, 0.070), (0.06, 0.006, 0.010), "paper")
    k.box((0.088, 0.0, 0.048), (0.006, 0.06, 0.03), "brass")
    return k.to_object("SM_AmmoBox")


def fishing_rod():
    k = Kit(seed=87)
    pts = []
    for i in range(10):
        t = i / 9.0
        pts.append((0.12 + t * 1.55, 0.0, 0.05 + math.sin(t * 1.35) * 0.30 + t * 0.34))
    for i in range(len(pts) - 1):
        r = 0.017 * (1.0 - i / float(len(pts))) + 0.0028
        k.sweep([pts[i], pts[i + 1]], r, 6, "wood_light" if i < 3 else "metal_dark")
    for i in (3, 5, 7, 9):
        p = pts[i]
        k.ring((p[0], p[1], p[2]), 0.010, 0.0025, 8, 4, "metal_light", axis="X")
    k.lathe([(0.0, 0.0), (0.028, 0.0), (0.030, 0.09), (0.026, 0.17), (0.0, 0.17)], 9, "leather")
    k.rotate_all(0.5, "Y")
    k.translate_all((0.16, 0.0, 0.06))
    k.lathe([(0.0, 0.0), (0.048, 0.0), (0.048, 0.022), (0.0, 0.022)], 10, "metal_mid")
    k.translate_all((0.42, 0.0, 0.18))
    k.sweep([(0.42, 0.0, 0.20), (0.46, 0.0, 0.30)], 0.006, 5, "brass")
    k.sweep([(0.46, 0.0, 0.30), (0.52, 0.0, 0.34)], 0.010, 5, "wood_dark")
    k.sweep([(1.67, 0.0, 0.75), (1.72, 0.0, 0.40), (1.70, 0.0, 0.03)], 0.0025, 4, "bone")
    k.sweep([(1.70, 0.0, 0.03), (1.68, 0.0, 0.005), (1.71, 0.0, 0.0)], 0.0022, 4, "metal_light")
    return k.to_object("SM_FishingRod")

def wattle_fence():
    k = Kit(seed=88)
    for i in range(10):
        x = -1.05 + i * 0.235
        k.lathe([(0.0, 0.0), (0.030, 0.0), (0.024, 1.15), (0.0, 1.34)], 5, "wood_deep", xy=(x, 0.0))
        k.box((x, 0.0, 0.62), (0.014, 0.014, 0.10), "leather_dark")
    for row in range(5):
        z = 0.20 + row * 0.235
        pts = []
        for i in range(11):
            x = -1.10 + i * 0.22
            pts.append((x, 0.055 * math.sin(i * 1.9 + row) + (0.03 if i % 2 else -0.03), z))
        k.sweep(pts, 0.022, 5, "wood_mid")
    return k.to_object("SM_WattleFence")


def woodpile():
    k = Kit(seed=89)
    for row in range(4):
        z = 0.12 + row * 0.215
        count = 5 - row // 2
        for i in range(count):
            x = (i - (count - 1) * 0.5) * 0.235 + (0.11 if row % 2 else 0.0)
            k.sweep([(x - 0.55, 0.0, z), (x + 0.55, 0.0, z)], 0.105, 7, "bark")
            k.lathe([(0.0, 0.0), (0.095, 0.0), (0.0, 0.008)], 7, "wood_light", xy=(x - 0.552, 0.0))
    for sx in (-1, 1):
        k.box((sx * 0.62, 0.0, 0.44), (0.07, 0.42, 0.90), "wood_dark")
    k.beam((-0.66, -0.21, 0.90), (-0.66, 0.21, 0.90), 0.08, 0.08, "wood_dark")
    k.beam((0.66, -0.21, 0.90), (0.66, 0.21, 0.90), 0.08, 0.08, "wood_dark")
    return k.to_object("SM_Woodpile")
