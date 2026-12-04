"""Строит Элеонору тем же способом, что и Реджинальда (reginald_character.py), и экспортирует FBX.
Сделано по эскизу-листу персонажа (спереди, сбоку, сзади, крупные планы).

Запуск:
  blender -b --factory-startup --python eleanor_character.py -- <папка FBX> [<папка превью и .blend>]

Голова, глаза, губы, уши, нос, кожа, скелет, рукава с тканью и экспорт берутся из reginald_character.py
и подстраиваются: женское лицо и шея, зелёные глаза, длинные ресницы, каштановые волосы.
Своё здесь: жакет-корсаж с лацканами и мысом, кружевной воротник с камеей, пышные рукава,
юбка в складку с тёмной полосой у подола, ботильоны, причёска с узлом из валиков и локонами.
Модель строится в размерах Реджинальда и при экспорте уменьшается в SCALE раз (рост около 1,74 м).
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

V = Vector
HERE = os.path.dirname(os.path.abspath(__file__))

# ---------- основа: скрипт Реджинальда без запуска main() ----------
REPLACE = (
    ('"Reginald_', '"Eleanor_'),
    # зелёные глаза с карим ободком у зрачка
    ("(92, 110, 104)", "(74, 112, 74)"), ("(143, 160, 150)", "(136, 166, 104)"),
    ("(44, 58, 58)", "(36, 60, 40)"), ("(168, 176, 165)", "(176, 186, 128)"),
    # губы розовее
    ("(160, 98, 88)", "(172, 88, 88)"), ("(177, 112, 100)", "(190, 104, 100)"),
    # ресницы длиннее и гуще
    ("(True, 54, 0.0050, 1.0), (False, 30, 0.0024, -1.0)", "(True, 80, 0.0072, 1.0), (False, 36, 0.0028, -1.0)"),
    # каштановые волосы
    ("rgb[:] = np.array((20, 13, 10)", "rgb[:] = np.array((26, 15, 9)"),
    ("color = np.array((43, 28, 20)", "color = np.array((66, 38, 22)"),
    ("material(name, (0.025, 0.014, 0.008)", "material(name, (0.05, 0.026, 0.013)"),
    # тонкая шея
    ("(1.555, 0.056), (1.60, 0.051), (1.65, 0.050), (1.70, 0.050)",
     "(1.555, 0.050), (1.60, 0.0445), (1.65, 0.0435), (1.70, 0.046)"),
    # череп строится от подбородка, а он у Элеоноры выше
    ("zs = [1.662 + (1.895 - 1.662) * i / 40", "zs = [SKULL[0][0] + (1.895 - SKULL[0][0]) * i / 40"),
    # нос меньше и мягче
    ("base + 0.0006 - (out + 0.0006) * bell", "base + 0.0006 - (out * 0.78 + 0.0006) * bell"),
    ("V((0, base - 0.0150, 1.7318)), (0.0046, 0.0050, 0.0048)", "V((0, base - 0.0124, 1.7322)), (0.0041, 0.0044, 0.0042)"),
    ("V((0, base - 0.0085, 1.7262)), (0.0022, 0.0085, 0.0025)", "V((0, base - 0.0072, 1.7266)), (0.0020, 0.0072, 0.0023)"),
    ("(0.0042, 0.0062, 0.0040),\n             \"Skin\"", "(0.0036, 0.0054, 0.0036),\n             \"Skin\""),
)
src = open(os.path.join(HERE, "reginald_character.py"), encoding="utf-8").read()
src = src[:src.rindex("\nmain()")]
for a, b in REPLACE:
    assert a in src, a
    src = src.replace(a, b)
R = {"__name__": "reginald_base"}
exec(compile(src, "reginald_character.py", "exec"), R)
for k, v in R.items():
    if not k.startswith("__"):
        globals()[k] = v

SCALE = 0.92

# женская голова: уже челюсть, мягче подбородок
def feminine(z, w, f, b):
    """Нижняя часть лица короче, челюсть уже, щёки круглее."""
    w *= (1 - 0.13 * smooth(1.725, 1.662, z)) * (1 + 0.045 * math.exp(-((z - 1.716) / 0.018) ** 2))
    f += 0.0065 * smooth(1.705, 1.662, z)
    if z < 1.705:
        z = 1.705 - (1.705 - z) * 0.80
    return z, w, f, b


SKULL = [feminine(*row) for row in R["SKULL"]]
R["SKULL"] = SKULL
R["MOUTH_W"] = 0.0212
SKIN = (0.62, 0.40, 0.30)
R["SKIN_LINEAR"] = SKIN

# корсаж: узкая талия, грудь, покатые плечи
#        z      полуширина  вперёд  назад
TORSO = [(1.00, 0.128, 0.090, 0.100), (1.062, 0.126, 0.089, 0.098), (1.14, 0.106, 0.077, 0.080),
         (1.22, 0.118, 0.085, 0.084), (1.30, 0.140, 0.110, 0.092), (1.36, 0.149, 0.118, 0.096),
         (1.42, 0.155, 0.104, 0.100), (1.49, 0.156, 0.092, 0.098), (1.535, 0.138, 0.079, 0.086),
         (1.57, 0.098, 0.064, 0.073), (1.595, 0.056, 0.049, 0.055)]
R["TORSO"] = TORSO


def materials():
    for args in (("Skin", SKIN, 0, 0.5), ("Lips", (0.42, 0.14, 0.12), 0, 0.45),
                 ("Hair", (0.045, 0.023, 0.012), 0, 0.5), ("HairWarm", (0.07, 0.036, 0.018), 0, 0.5),
                 ("NostrilDark", (0.10, 0.035, 0.03), 0, 0.8),
                 ("Coat", (0.082, 0.012, 0.018), 0, 0.62), ("Skirt", (0.078, 0.011, 0.017), 0, 0.68),
                 ("Lapel", (0.034, 0.010, 0.008), 0, 0.5), ("Vest", (0.020, 0.007, 0.006), 0, 0.55),
                 ("Shirt", (0.74, 0.69, 0.60), 0, 0.7), ("Gold", (0.62, 0.40, 0.12), 1, 0.32),
                 ("Boot", (0.085, 0.036, 0.018), 0.05, 0.35), ("Sole", (0.012, 0.008, 0.006), 0, 0.5),
                 ("Stocking", (0.012, 0.009, 0.009), 0, 0.6),
                 ("Cameo", (0.74, 0.66, 0.58), 0, 0.4), ("CameoBack", (0.16, 0.06, 0.04), 0, 0.4),
                 ("Nail", (0.62, 0.42, 0.36), 0, 0.25)):
        material(*args)


# ---------- корсаж ----------
def ring_at(z, off, n=48):
    w, f, b = lerp_table(TORSO, z)
    ring = ellipse(V((0, 0, z)), V((w + off, 0, 0)), V((0, 1, 0)), n, POWER)
    for p in ring:
        p.y *= (b + off) if p.y > 0 else (f + off)
    return ring


OPENING = [(1.36, 0.0005), (1.40, 0.012), (1.46, 0.027), (1.52, 0.037), (1.56, 0.040), (1.593, 0.040)]


def bodice():
    loft("coat_body", [ring_at(1.0 + 0.595 * i / 40, 0) for i in range(41)], "Coat", torso_w)
    edge = lambda z: lerp_table(OPENING, z)[0]
    # тёмная шемизетка в вырезе
    patch("chemisette", 1.355, 1.593, lambda z: -edge(z) - 0.004, lambda z: edge(z) + 0.004, 0.0035, "Vest", 24, 8)
    for s in (1, -1):
        # лацканы с вырезом-«ступенькой» и воротник над ним
        lapel = [(1.36, 0.002), (1.42, 0.024), (1.47, 0.036), (1.505, 0.042), (1.512, 0.020), (1.52, 0.024),
                 (1.56, 0.022), (1.593, 0.014)]
        patch("lapel", 1.36, 1.593, lambda z, s=s: s * (edge(z) - 0.002),
              lambda z, s=s: s * (edge(z) + lerp_table(lapel, z)[0]), 0.010, "Lapel", 40, 6)
        line_on_torso("lapel_edge", [(s * (edge(z) + lerp_table(lapel, z)[0]), z)
                                     for z in (1.36, 1.40, 1.44, 1.48, 1.503)], 0.0105, 0.0020, "Lapel")
        line_on_torso("opening_edge", [(s * edge(z), z) for z in (1.36, 1.42, 1.48, 1.54, 1.592)], 0.0105, 0.0018,
                      "Lapel")
        # рельефные швы спереди и сзади
        line_on_torso("seam", [(s * 0.048, 1.07), (s * 0.052, 1.15), (s * 0.068, 1.25), (s * 0.090, 1.36),
                               (s * 0.110, 1.46)], 0.0018, 0.0014, "Coat")
        line_on_torso("seam", [(s * 0.042, 1.07), (s * 0.048, 1.15), (s * 0.066, 1.25), (s * 0.088, 1.36),
                               (s * 0.106, 1.46)], 0.0018, 0.0014, "Coat", back=True)
    line_on_torso("back_seam", [(0, 1.07), (0, 1.25), (0, 1.45), (0, 1.58)], 0.0018, 0.0014, "Coat", back=True)
    line_on_torso("front_edge", [(0, 1.07), (0, 1.2), (0, 1.36)], 0.0030, 0.0014, "Coat")
    for z in [1.075 + 0.031 * i for i in range(10)]:
        ball("button", torso_point(0, z, 0.0075), (0.0052, 0.0034, 0.0052), "Gold", torso_w, 10, 6)


def lace_collar():
    neck = rigid("UpperChest")
    stand = [collar_ring(*v) for v in ((1.560, 1.566, 0.0600), (1.596, 1.606, 0.0505), (1.626, 1.642, 0.0478),
                                       (1.634, 1.650, 0.0488))]
    loft("collar_stand", stand, "Vest", neck, caps=False)
    # кружевной рюш по верхнему краю
    n = 120
    rows = []
    for k, (lift, out) in enumerate(((-0.004, -0.0004), (0.004, 0.0035), (0.011, 0.0085))):
        row = []
        for i in range(n):
            a = 2 * math.pi * i / n
            wave = math.sin(a * 24) * 0.0028 * (k / 2)
            z = 1.634 + (1.650 - 1.634) * (0.5 - 0.5 * math.cos(a)) + lift + abs(math.sin(a * 12)) * 0.002 * (k / 2)
            r = 0.0490 + out + wave
            row.append(V((r * math.sin(a), 0.008 - r * math.cos(a), z)))
        rows.append(row)
    thicken(loft("collar_frill", rows, "Shirt", neck, caps=False), 0.0010, neck)
    # камея
    c = V((0, 0.008 - 0.0535, 1.604))
    tube("brooch", [c + V((0.0115 * math.sin(a), 0, 0.0145 * math.cos(a))) for a in
                    [2 * math.pi * i / 24 for i in range(25)]], [0.0019], "Gold", neck, 8, 1, 0)
    ball("cameo_back", c + V((0, 0.0005, 0)), (0.0108, 0.0022, 0.0138), "CameoBack", neck, 16, 10)
    ball("cameo", c + V((0.001, -0.0016, 0.001)), (0.0055, 0.0018, 0.0088), "Cameo", neck, 14, 8)
    for a in range(0, 360, 30):  # зернь по краю оправы
        t = math.radians(a)
        ball("bead", c + V((0.0135 * math.sin(t), -0.0005, 0.0170 * math.cos(t))), (0.0016,) * 3, "Gold", neck, 6, 4)


def jabot():
    w = torso_w
    width = [(0.0, 0.006), (0.25, 0.011), (0.7, 0.013), (1.0, 0.011)]
    rows = []
    for r in range(21):
        t = r / 20
        z = 1.590 - 0.165 * t
        half = lerp_table(width, t)[0]
        row = []
        for c in range(13):
            k = -1 + 2 * c / 12
            ripple = 0.0025 * math.sin(2 * math.pi * (z * 55)) * (1 - k * k)
            pleat = 0.0016 * math.sin(k * 3 * math.pi)
            row.append(torso_point(half * k, z, 0.0055 + ripple + pleat + 0.003 * (1 - k * k)))
        rows.append(row)
    thicken(loft("jabot", rows, "Shirt", w, closed=False), 0.0012, w)


# ---------- рукава: пышные у плеча, тёмная манжета, кружево, открытые кисти ----------
def arm_shapes():
    table = [(0.115, 0.060, 0.058, 1.470), (0.15, 0.075, 0.077, 1.482), (0.20, 0.081, 0.083, 1.490),
             (0.255, 0.070, 0.072, 1.495), (0.30, 0.050, 0.052, 1.497), (0.36, 0.041, 0.042, 1.500),
             (0.56, 0.036, 0.037, 1.500), (0.715, 0.031, 0.032, 1.500)]
    for s in (1, -1):
        hand = side_name(s) + "Hand"
        rings = []
        for i in range(37):
            x = 0.115 + 0.60 * i / 36
            rz, ry, z = lerp_table(table, x)
            gather = 0.055 * bump_range(x, 0.13, 0.27, 0.04)  # собранные складки на буфе
            ring = []
            for k in range(40):
                a = 2 * math.pi * k / 40
                g = 1 + gather * math.sin(12 * a + 0.4) * (1 - 0.5 * abs(math.sin(a)))
                ring.append(V((s * x, ry * g * math.cos(a), z + rz * g * math.sin(a))))
            rings.append(ring)
        loft("sleeve", rings, "Coat", arm_w)

        def band(name, x0, x1, r0, r1, mat):
            loft(name, [ellipse(V((s * x, 0, 1.5)), V((0, r, 0)), V((0, 0, r * 0.92)), 32)
                        for x, r in ((x0, r0), (x0 + 0.004, r0 + 0.001), (x1 - 0.004, r1 + 0.001), (x1, r1))],
                 mat, arm_w)

        band("cuff", 0.625, 0.713, 0.0368, 0.0350, "Lapel")
        for x in (0.660, 0.690):
            ball("cuff_button", V((s * x, -0.0355, 1.50)), (0.0036, 0.0030, 0.0036), "Gold", arm_w, 8, 5)
        rows = []
        for k, (x, r) in enumerate(((0.706, 0.031), (0.716, 0.036), (0.728, 0.042))):
            rows.append([V((s * x, r * math.cos(a) * (1 + 0.09 * math.sin(16 * a) * k / 2),
                            1.5 + r * 0.92 * math.sin(a) * (1 + 0.09 * math.sin(16 * a) * k / 2)))
                         for a in [2 * math.pi * i / 64 for i in range(64)]])
        thicken(loft("cuff_lace", rows, "Shirt", arm_w, caps=False), 0.0009, arm_w)
        # открытая кисть
        loft("wrist", [ellipse(V((s * x, -0.001, 1.499)), V((0, w, 0)), V((0, 0, h)), 20)
                       for x, w, h in ((0.700, 0.021, 0.019), (0.725, 0.020, 0.0165), (0.748, 0.022, 0.0145))],
             "Skin", arm_w)
        palm = [(0.742, 0.022, 0.0150), (0.770, 0.034, 0.0145), (0.806, 0.037, 0.0118), (0.822, 0.034, 0.0098)]
        loft("palm", [ellipse(V((s * x, -0.002, 1.498)), V((0, w, 0)), V((0, 0, h)), 20, 2.4) for x, w, h in palm],
             "Skin", rigid(hand))
        for y, length in ((-0.026, 0.070), (-0.0088, 0.081), (0.0088, 0.076), (0.025, 0.059)):
            tip = V((s * (0.815 + length), y * 1.08, 1.484))
            tube("finger", [(s * 0.810, y, 1.499), (s * (0.815 + length * 0.5), y * 1.04, 1.495), tip],
                 [0.0086, 0.0076, 0.0062], "Skin", rigid(hand), 10)
            ball("tip", tip, (0.0062, 0.0062, 0.0062), "Skin", rigid(hand), 10, 6)
            ball("nail", tip + V((-s * 0.004, 0, 0.0045)), (0.0058, 0.0042, 0.0016), "Nail", rigid(hand), 10, 6)
        tube("thumb", [(s * 0.754, -0.022, 1.494), (s * 0.785, -0.044, 1.488), (s * 0.818, -0.055, 1.483)],
             [0.0135, 0.0098, 0.0072], "Skin", rigid(hand), 10)
        ball("thumb_tip", V((s * 0.818, -0.055, 1.483)), (0.0072, 0.0072, 0.0072), "Skin", rigid(hand), 10, 6)


R["arm_shapes"] = arm_shapes


# ---------- юбка в складку ----------
WAIST_Z = 1.062
HEM_Z = 0.10


def skirt_w(co):
    leg = clamp((1.0 - co.z) / 0.7, 0, 0.45)
    both = clamp(0.5 + co.x / 0.30)
    return {"Hips": 1 - leg, "LeftUpperLeg": leg * both, "RightUpperLeg": leg * (1 - both)}


WOBBLE = []


def skirt_folds(theta, z):
    """Ровные складки от талии, к подолу глубже и шире."""
    t = clamp((WAIST_Z - z) / (WAIST_Z - HEM_Z))
    amp = 0.0030 + 0.0120 * smooth(0.0, 1.0, t) ** 0.7
    shift = sum(a * math.sin(n * theta + ph) for n, a, ph in WOBBLE) * (0.3 + t)
    wave = math.sin(22 * theta + shift)
    vary = 0.75 + 0.25 * math.sin(5 * theta + 1.3) + 0.15 * math.sin(13 * theta + 0.4)
    return amp * vary * (wave + 0.35 * math.sin(9 * theta + 2.1 + 2 * t) * t)


def skirt_point(theta, z, off=0.0, folds=True):
    """theta = 0 спереди (-Y), pi сзади."""
    t = clamp((WAIST_Z - z) / (WAIST_Z - HEM_Z))
    g = 1 - (1 - t) ** 2.0
    g = 0.75 * g + 0.25 * t
    c, s = math.cos(theta), math.sin(theta)
    hip = 0.018 * math.exp(-((z - 0.95) / 0.09) ** 2)
    front = 0.089 + (0.31 - 0.089) * g + 0.3 * hip
    side = 0.127 + (0.38 - 0.127) * g + hip
    back = 0.098 + (0.37 - 0.098) * g + 0.5 * hip
    p = 2.15
    ex = math.copysign(abs(s) ** (2 / p), s)
    ey = math.copysign(abs(c) ** (2 / p), c)
    depth = front if c > 0 else back
    x, y = side * ex, -depth * ey
    n = V((x / side ** 2, y / depth ** 2, 0)).normalized()
    d = off + (skirt_folds(theta, z) if folds else 0)
    return V((x, y, z)) + n * d


def basque_z(theta):
    """Нижний край корсажа: мысом спереди и сзади."""
    return WAIST_Z - 0.070 * abs(math.cos(theta)) ** 6 - 0.004


def skirt():
    random.seed(11)
    WOBBLE[:] = [(n, a, random.uniform(0, 6.3)) for n, a in ((3, 0.35), (5, 0.25), (9, 0.15))]
    cols, rows = 240, 64
    rings = []
    for r in range(rows + 1):
        z = WAIST_Z + (HEM_Z - WAIST_Z) * r / rows
        rings.append([skirt_point(2 * math.pi * i / cols, z) for i in range(cols)])
    thicken(loft("skirt", rings, "Skirt", skirt_w, caps=False), 0.005, skirt_w)
    # тёмная полоса у подола и тонкий кант над ней
    for z0, z1, off in ((HEM_Z + 0.002, HEM_Z + 0.085, 0.0042), (HEM_Z + 0.108, HEM_Z + 0.118, 0.0042)):
        rings = []
        for r in range(5):
            z = z0 + (z1 - z0) * r / 4
            rings.append([skirt_point(2 * math.pi * i / cols, z, off) for i in range(cols)])
        loft("hem_band", rings, "Lapel", skirt_w, caps=False)
    pts = [skirt_point(2 * math.pi * i / cols, HEM_Z + 0.004, 0.0050) for i in range(cols + 1)]
    tube("hem_edge", pts, [0.0035], "Lapel", skirt_w, 6, 1, 0)

    # мыс корсажа поверх юбки
    rings = []
    for r in range(13):
        q = r / 12
        ring = []
        for i in range(96):
            th = 2 * math.pi * i / 96
            z = WAIST_Z + 0.004 + (basque_z(th) - WAIST_Z - 0.004) * q
            ring.append(skirt_point(th, z, 0.0042 + 0.002 * q, folds=False) * 1 + V((0, 0, 0)))
        rings.append(ring)
    thicken(loft("basque", rings, "Coat", torso_w, caps=False), 0.003, torso_w)
    bottom = rings[-1]
    tube("basque_edge", bottom + bottom[:1], [0.0030], "Coat", torso_w, 6, 1, 0)
    waist = [skirt_point(2 * math.pi * i / 96, WAIST_Z + 0.004, 0.0030, folds=False) for i in range(97)]
    tube("waist_seam", waist, [0.0032], "Coat", torso_w, 8, 1, 0)


def legs():
    #       z     x центра  ширина  глубина  y
    table = [(0.090, 0.082, 0.030, 0.037, 0.004), (0.16, 0.082, 0.032, 0.036, 0.004),
             (0.30, 0.083, 0.042, 0.045, 0.004), (0.50, 0.084, 0.040, 0.042, -0.006),
             (0.75, 0.084, 0.058, 0.064, 0.0), (0.95, 0.080, 0.070, 0.080, 0.004)]
    for s in (1, -1):
        foot = rigid(side_name(s) + "Foot")
        rings = []
        for i in range(25):
            z = 0.09 + 0.86 * i / 24
            x, w, d, y = lerp_table(table, z)
            rings.append(ellipse(V((s * x, y, z)), V((w, 0, 0)), V((0, d, 0)), 18))
        loft("stocking", rings, "Stocking", leg_w)
        # ботильон на каблуке: носок, подъём, голенище
        #         y       полуширина  высота  низ
        shoe = [(-0.168, 0.008, 0.010, 0.010), (-0.158, 0.022, 0.024, 0.009), (-0.130, 0.032, 0.036, 0.009),
                (-0.090, 0.036, 0.046, 0.011), (-0.050, 0.035, 0.060, 0.018), (-0.020, 0.034, 0.080, 0.026),
                (0.010, 0.034, 0.090, 0.036), (0.035, 0.032, 0.090, 0.040), (0.050, 0.022, 0.080, 0.042)]
        rings = []
        for i in range(31):
            y = -0.168 + 0.218 * i / 30
            w, h, low = lerp_table(shoe, y)
            rings.append(ellipse(V((s * 0.082, y, low + h / 2)), V((w, 0, 0)), V((0, 0, h / 2)), 22, 2.3))
        loft("shoe", rings, "Boot", shoe_w)
        rings = [ellipse(V((s * 0.082, yc, z)), V((w, 0, 0)), V((0, d, 0)), 22) for z, w, d, yc in
                 ((0.090, 0.034, 0.042, 0.004), (0.13, 0.032, 0.036, 0.006), (0.175, 0.033, 0.036, 0.006),
                  (0.180, 0.035, 0.038, 0.006))]
        loft("boot_shaft", rings, "Boot", foot, caps=False)
        sole = []
        for i in range(21):  # подмётка до каблука
            y = -0.170 + 0.14 * i / 20
            w = lerp_table(shoe, y)[0] + 0.003
            low = lerp_table(shoe, y)[2]
            sole.append(ellipse(V((s * 0.082, y, low - 0.002)), V((w, 0, 0)), V((0, 0, 0.0045)), 20, 4))
        loft("sole", sole, "Sole", shoe_w)
        loft("heel", [ellipse(V((s * 0.082, 0.028 - 0.006 * (z / 0.04), z)), V((r, 0, 0)), V((0, r * 1.15, 0)), 16, 2.6)
                      for z, r in ((0.0, 0.013), (0.02, 0.015), (0.042, 0.019))], "Sole", shoe_w)
        for z in (0.075, 0.098, 0.121, 0.144, 0.167):  # пуговицы сбоку
            ball("boot_button", V((s * 0.115, -0.012, z)), (0.0028, 0.0034, 0.0034), "Sole", foot, 8, 5)


# ---------- волосы: прямой пробор, валики над ушами, узел из валиков, локоны ----------
BUN = V((0, 0.130, 1.760))
BUN_R = (0.050, 0.040, 0.046)


def hairline(a):
    deg = abs(math.degrees(a))
    return lerp_table([(0, 1.842), (30, 1.838), (50, 1.828), (64, 1.808), (80, 1.797), (100, 1.786),
                       (118, 1.722), (180, 1.700)], deg)[0]


R["hairline"] = hairline


def card_out(points, width, column, outf, segments=9, lift=0.2, taper=0.45):
    """Как card() Реджинальда, но наружу смотрит по outf(p): для узла и валиков."""
    dense = spline(points, 12)
    pts = [dense[round(i * (len(dense) - 1) / (segments - 1))] for i in range(segments)]
    verts, uvs, faces = [], [], []
    for i, p in enumerate(pts):
        s = i / (segments - 1)
        tangent = (pts[min(i + 1, segments - 1)] - pts[max(i - 1, 0)]).normalized()
        out = outf(p).normalized()
        side = tangent.cross(out).normalized()
        half = width * 0.5 * (1 - taper * s ** 2)
        for k, f in ((-1, 0.02), (0, 0.5), (1, 0.98)):
            verts.append(p + side * (k * half) + out * (half * lift * (1 - abs(k))))
            uvs.append(((column + f) / 4, 0.995 - 0.99 * s))
    for i in range(segments - 1):
        for k in range(2):
            a = i * 3 + k
            faces.append((a, a + 1, a + 4, a + 3))
    textured("card", verts, faces, uvs, "HairCards")


TORI = []


def torus_roll(center, axis, radius, tube_r, count, span, twist, column):
    """Валик волос: пряди закручены жгутом вокруг кольца."""
    axis = V(axis).normalized()
    e1 = axis.orthogonal().normalized()
    e2 = axis.cross(e1)
    TORI.append((center, axis, radius))

    def at(phi, psi):
        radial = e1 * math.cos(phi) + e2 * math.sin(phi)
        return center + radial * (radius + tube_r * math.cos(psi)) + axis * tube_r * math.sin(psi)

    def outf(p):
        d = p - center
        flat = d - axis * d.dot(axis)
        core = center + flat.normalized() * radius
        return p - core

    for _ in range(count):
        phi0, psi0 = random.uniform(0, 2 * math.pi), random.uniform(-math.pi, math.pi)
        pts = [at(phi0 + span * k / 11, psi0 + twist * k / 11) for k in range(12)]
        card_out(pts, random.uniform(0.012, 0.018), column(), outf, 14, 0.25, 0.35)


def hair():
    n, rows = 64, 18
    verts, uvs, faces = [], [], []
    for r in range(rows + 1):
        for i in range(n + 1):
            a = wrap(-math.pi + 2 * math.pi * i / n) if 0 < i < n else (-math.pi if i == 0 else math.pi)
            z = hairline(a) - 0.004 + (1.8956 - hairline(a) + 0.004) * r / rows
            grow = 0.0035 * clamp(r / 3 + 0.35) + 0.0012 * math.sin(a * 17 + z * 110) * clamp((rows - r) / 4)
            verts.append(skull_point(a, z, grow))
            uvs.append((5 * i / n, 0.995 * r / rows))
    for r in range(rows):
        for i in range(n):
            a = r * (n + 1) + i
            faces.append((a, a + 1, a + n + 2, a + n + 1))
    textured("cap", verts, faces, uvs, "HairCap")
    top = [skull_point(2 * math.pi * i / 64, 1.8956, 0.0030) for i in range(64)] + [V((0, 0.005, 1.8990))]
    textured("cap_top", top, [(i, (i + 1) % 64, 64) for i in range(64)],
             [(5 * i / 64, 0.55) for i in range(64)] + [(2.5, 0.5)], "HairCap")

    random.seed(23)
    column = lambda: random.randrange(4)
    # от пробора: по темени в стороны, валиком над ухом, к узлу
    for layer, count, base in ((0, 75, 0.0050), (1, 65, 0.0095)):
        for side in (1, -1):
            for i in range(count):
                t = random.random()
                a0 = side * math.radians(random.uniform(0.5, 4))
                z0 = 1.842 + 0.052 * t
                a1 = side * math.radians(random.uniform(150, 172))
                z_ear = random.uniform(1.772, 1.786) + 0.030 * t
                z1 = BUN.z + random.uniform(0.010, 0.040)
                phase = random.uniform(0, 6.3)
                pts = []
                for k in range(8):
                    s = k / 7
                    aa = a0 + (a1 - a0) * s ** (0.85 + 0.25 * t)
                    zz = z0 + (z_ear - z0) * smooth(0, 0.5, s) + (z1 - z_ear) * smooth(0.5, 1.0, s)
                    zz += 0.004 * math.sin(phase + s * 9) * s
                    roll = (0.021 - 0.008 * t) * math.sin(math.pi * clamp(s * 1.1)) ** 1.4
                    grow = base + roll + 0.004 * math.sin(phase + s * 7.5) * s
                    pts.append(skull_point(aa, min(zz, 1.8945), max(grow, 0.003)))
                card(pts, random.uniform(0.014, 0.022), column(), 12)
    # темя: зачёс назад к узлу
    for i in range(200):
        side = random.choice((1, -1))
        a0 = side * math.radians(random.uniform(25, 180))
        z0 = random.uniform(1.872, 1.893)
        a1 = side * math.radians(random.uniform(158, 180))
        z1 = BUN.z + random.uniform(0.030, 0.050)
        phase = random.uniform(0, 6.3)
        pts = [skull_point(a0 + (a1 - a0) * k / 5, z0 + (z1 - z0) * (k / 5) ** 1.3,
                           0.0060 + 0.0045 * math.sin(math.pi * k / 5) + 0.002 * math.sin(phase + k))
               for k in range(6)]
        card(pts, random.uniform(0.020, 0.030), column(), 8)
    for i in range(150):  # продолжение пробора через темя: волосы расходятся в стороны и назад
        side = random.choice((1, -1))
        a0 = side * math.radians(random.uniform(4, 176))
        a1 = side * math.radians(random.uniform(95, 165))
        z1 = random.uniform(1.800, 1.835)
        phase = random.uniform(0, 6.3)
        pts = [skull_point(a0 + (a1 - a0) * k / 5, 1.8948 + (z1 - 1.8948) * (k / 5) ** 1.5,
                           0.0070 + 0.0060 * math.sin(math.pi * k / 5) + 0.0015 * math.sin(phase + 2 * k))
               for k in range(6)]
        pts.insert(0, V((random.uniform(-0.004, 0.004), 0.005 + random.uniform(-0.006, 0.006), 1.9045)))
        card(pts, random.uniform(0.020, 0.028), column(), 10)
    for i in range(90):  # макушка
        a = random.uniform(-math.pi, math.pi)
        a2 = a + (math.pi - abs(a)) * random.uniform(0.3, 0.6) * (1 if a > 0 else -1)
        pts = [skull_point(a, 1.8945, 0.0055), skull_point((a + a2) / 2, 1.886, 0.010),
               skull_point(a2, random.uniform(1.862, 1.876), 0.011)]
        card(pts, random.uniform(0.016, 0.024), column(), 7)
    # затылок: снизу вверх к узлу
    for i in range(90):
        side = random.choice((1, -1))
        a0 = side * math.radians(random.uniform(112, 180))
        z0 = hairline(a0) - random.uniform(0.002, 0.008)
        a1 = side * math.radians(random.uniform(165, 180))
        z1 = BUN.z - random.uniform(0.030, 0.042)
        pts = [skull_point(a0 + (a1 - a0) * k / 4, z0 + (z1 - z0) * k / 4, 0.0045 + 0.004 * k / 4) for k in range(5)]
        card(pts, random.uniform(0.014, 0.020), column(), 7, 0.15, 0.3)
    # пушок у линии роста
    for i in range(60):
        a = math.radians(random.uniform(10, 120)) * random.choice((1, -1))
        z = hairline(a)
        pts = [skull_point(a, z + 0.014, 0.0040), skull_point(a * 1.05, z + 0.004, 0.0050),
               skull_point(a * 1.12, z + 0.010, random.uniform(0.006, 0.010))]
        card(pts, random.uniform(0.006, 0.010), column(), 5, 0.1, 0.7)
    # узел: большой валик-кольцо, в середине завиток, сверху и по бокам малые валики
    back = V((0, 1, 0))
    torus_roll(BUN + V((0, 0.004, 0)), back, 0.040, 0.025, 130, 1.3 * math.pi, 2.4 * math.pi, column)
    R["HAIR_CENTER"] = BUN + V((0, -0.01, 0))
    for i in range(30):
        phi0 = random.uniform(0, 2 * math.pi)
        rr0 = random.uniform(0.2, 0.55)
        pts = [BUN + V((0, 0.024, 0)) + V((0.048 * rr0 * (1 - 0.6 * k / 9) * math.cos(phi0 + 1.8 * math.pi * k / 9),
                                            0.006 * (1 - k / 9),
                                            0.044 * rr0 * (1 - 0.6 * k / 9) * math.sin(phi0 + 1.8 * math.pi * k / 9)))
               for k in range(10)]
        card(pts, random.uniform(0.010, 0.016), column(), 12, 0.25, 0.4)
    R["HAIR_CENTER"] = V((0, 0.008, 1.775))
    for s in (1, -1):
        c = BUN + V((s * 0.048, -0.020, 0.030))
        torus_roll(c, V((s * 0.5, 0.8, 0.3)), 0.014, 0.010, 26, 1.6 * math.pi, 2.0 * math.pi, column)
        c = BUN + V((s * 0.052, -0.022, -0.026))
        torus_roll(c, V((s * 0.6, 0.7, -0.2)), 0.012, 0.009, 22, 1.6 * math.pi, 2.0 * math.pi, column)
    torus_roll(BUN + V((0, -0.012, 0.050)), V((0, 0.6, 0.8)), 0.016, 0.010, 28, 1.6 * math.pi, 2.0 * math.pi, column)
    # локоны: у висков до щёк и за ушами
    R["HAIR_CENTER"] = V((0, 0.008, 1.775))
    for s in (1, -1):
        for j, (deg, z, length, spin) in enumerate(((72, 1.800, 0.115, 3.2), (78, 1.795, 0.090, 2.6),
                                                    (104, 1.775, 0.080, 2.4))):
            root = skull_point(s * math.radians(deg), z, 0.012)
            pts = []
            for k in range(18):
                q = k / 17
                ang = q * spin * 2 * math.pi + j
                rad = 0.0035 + 0.0045 * q
                pts.append(root + V((s * (rad * math.cos(ang) + 0.010 * q), -rad * math.sin(ang) - 0.006 * q,
                                     -length * q)))
            card(pts, 0.0065, column(), 22, 0.3, 0.55)
    brows()


def brows():
    hairs = Strands()
    rnd = random.uniform
    random.seed(41)
    for s in (1, -1):
        arch = [(0.0125, 1.7870), (0.026, 1.7915), (0.042, 1.7925), (0.056, 1.7885), (0.062, 1.7850)]
        for i in range(330):
            u = random.random() ** 0.9
            x = 0.0122 + 0.049 * u + rnd(-0.0006, 0.0006)
            thick = lerp_table([(0, 0.0021), (0.35, 0.0019), (0.75, 0.0012), (1, 0.0004)], u)[0]
            z = lerp_table(arch, x)[0] + random.gauss(0, thick * 0.45)
            angle = math.radians(lerp_table([(0, 40), (0.18, 22), (0.5, 8), (0.75, -6), (1, -22)], u)[0] + rnd(-8, 8))
            length = rnd(0.0038, 0.0062) * (1 - 0.3 * u)
            dx, dz = math.cos(angle) * length, math.sin(angle) * length
            hairs.add([on_face(s * x, z, 0.0002), on_face(s * (x + dx * 0.5), z + dz * 0.55, rnd(0.0008, 0.0012)),
                       on_face(s * (x + dx), z + dz * 0.9, rnd(0.0005, 0.0010))], rnd(0.00020, 0.00030), "Hair")
    hairs.build()


def hair_object():
    o = join("Hair", CARDS)
    for p in o.data.polygons:
        p.use_smooth = True
    head_c = V((0, 0.008, 1.775))
    normals = []
    for v in o.data.vertices:
        d = v.co - BUN
        k = 1 - smooth(0.050, 0.075, d.length)
        n = (v.co - head_c).normalized() * (1 - k) + d.normalized() * k
        normals.append((n.normalized() + V((0, 0, 0.05))).normalized())
    o.data.normals_split_custom_set_from_vertices(normals)
    return o


# ---------- сборка ----------
def build(folder):
    materials()
    eye_material(eye_texture(folder))
    lip_material(lip_texture(folder))
    hair_material("HairCards", hair_texture(folder, "Eleanor_HairStrands", 1024, 1024, 4, 105, False))
    hair_material("HairCap", hair_texture(folder, "Eleanor_HairBase", 512, 512, 1, 620, True))
    bodice()
    arms()
    clothes()
    coat()
    skirt()
    legs()
    head()
    face_skin()
    hair()
    lace_collar()
    jabot()
    rig = skeleton()
    body = join("Body", PARTS)
    locks = hair_object()
    brow = join("Brows", FUZZ)
    for o in (locks, brow, body):
        skin(o, rig)
    return rig, body, locks, brow


def previews(folder, rig):
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.23, 0.21, 0.19, 1)
    for pos, energy, color, size in (((-1.6, -1.9, 2.8), 85, (1.0, 0.92, 0.82), 1.2),
                                     ((2.0, -1.2, 1.4), 30, (0.78, 0.85, 1.0), 1.5),
                                     ((1.0, 1.8, 2.5), 90, (1.0, 0.78, 0.55), 0.8),
                                     ((-1.8, 1.2, 1.6), 40, (0.65, 0.75, 1.0), 1.0),
                                     ((0.2, -2.2, 1.75), 18, (1.0, 0.94, 0.88), 1.2)):
        light = bpy.data.lights.new("l", "AREA")
        light.energy, light.color, light.size = energy, color, size
        o = bpy.data.objects.new("l", light)
        scene.collection.objects.link(o)
        look(o, V(pos), V((0, 0, 1.3)))
    cam = bpy.data.cameras.new("cam")
    camera = bpy.data.objects.new("cam", cam)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 64
    scene.cycles.transparent_max_bounces = 96
    scene.cycles.use_denoising = True
    only = os.environ.get("ELEANOR_SHOTS", "").split(",")

    def shot(name, direction, target, scale, size):
        if only != [""] and name not in only:
            return
        cam.type, cam.ortho_scale = "ORTHO", scale
        look(camera, target + V(direction).normalized() * 4, target)
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.filepath = os.path.join(folder, "eleanor_" + name + ".png")
        bpy.ops.render.render(write_still=True)

    shot("tpose", (0, -1, 0), V((0, 0, 1.0)), 2.2, (1000, 1000))
    shot("face", (-0.45, -1, 0.02), V((0, 0.01, 1.76)), 0.42, (900, 900))
    shot("face_front", (0, -1, 0.0), V((0, 0, 1.76)), 0.34, (900, 900))
    shot("profile", (-1, -0.02, 0.0), V((0, 0.02, 1.76)), 0.36, (900, 900))
    shot("hair_back", (0.35, 1, 0.12), V((0, 0.04, 1.77)), 0.40, (900, 900))
    shot("top", (-0.2, -0.5, 1), V((0, 0.02, 1.84)), 0.36, (900, 900))
    for s, n in ((1, "Left"), (-1, "Right")):
        turn(rig, n + "Shoulder", "Y", s * 4)
        turn(rig, n + "UpperArm", "Y", s * 72)
        turn(rig, n + "LowerArm", "Y", -s * 4)
        turn(rig, n + "LowerArm", "X", -8)
    bpy.context.view_layer.update()
    target = V((0, 0, 0.98))
    shot("front", (0, -1, 0.02), target, 2.1, (800, 1300))
    shot("side", (-1, 0, 0.02), target, 2.1, (800, 1300))
    shot("back", (0, 1, 0.02), target, 2.1, (800, 1300))
    shot("angle", (-0.65, -1, 0.12), target, 2.1, (800, 1300))
    shot("bust", (-0.3, -1, 0.05), V((0, 0, 1.60)), 0.80, (900, 900))
    shot("collar", (-0.25, -1, 0.1), V((0, -0.04, 1.60)), 0.22, (900, 900))
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    fbx = os.path.abspath(args[0])
    os.makedirs(fbx, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rig, body, locks, brow = build(fbx)
    export(os.path.join(fbx, "Eleanor.fbx"), [rig, body, locks, brow], TO_UNITY @ Matrix.Scale(SCALE, 4))
    for o in (body, locks, brow):
        o.data.calc_loop_triangles()
        print("TRIANGLES", o.name, len(o.data.loop_triangles))
    print("UNWEIGHTED", sum(1 for v in body.data.vertices if not v.groups))
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        previews(out, rig)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "eleanor.blend"))


main()
