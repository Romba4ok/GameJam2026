"""Строит подземный собор (локация «Собор») по образцу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python underground_cathedral.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Неф: r от -6 до 6 между рядами колонн, боковые нефы до r=±11, f от 0 до 52.
По центру красная дорожка к лестнице и алтарю с песочными часами.
За алтарём огромный циферблат, вокруг него парят разорванные кольца времени.
Вдоль нефа фигуры в капюшонах, канделябры, рваные знамёна и обломки.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

NAVE, AISLE, LENGTH = 6.0, 11.0, 52.0
ARCADE_U, CLERE_U = 10.0, 14.0
STAIR_F, ALTAR_F, ALTAR_U = 37.0, 40.2, 1.6
CLOCK = (0.0, 13.0, 50.0)
PILLARS_F = (6.0, 12.0, 18.0, 24.0, 30.0, 36.0)


def extra_materials(K):
    K.slab = material("CH_Slab", "3A3A3E", rough=0.25)
    K.slab2 = material("CH_Slab2", "2E2E33", rough=0.3)
    K.marble = material("CH_Marble", "4A4844", rough=0.2)
    K.carpet = material("CH_Carpet", "5A1420", rough=0.95)
    K.gold = material("CH_GoldThread", "9A7A3A", metal=0.6, rough=0.5)
    K.statue = material("CH_Statue", "3E3E44", rough=0.7)
    K.stained = material("CH_Stained", "3A5A8A", metal=0.3, rough=0.03, glow="3A5A8A", strength=1.5, alpha=0.45)
    K.sand = material("CH_Sand", "E0B060", glow="E0B060", strength=5.0)
    K.clock_glow = material("CH_ClockFace", "E8D8B0", glow="E8C890", strength=1.8)


def pointed(a0, a1, u0, n=8):
    """Стрельчатая арка от a0 до a1 на высоте пяты u0: список (координата, высота)."""
    span = a1 - a0
    pts = [(a1 + span * math.cos(rad(t)), u0 + span * math.sin(rad(t))) for t in [180 - 60 * i / n for i in range(n + 1)]]
    pts += [(a0 + span * math.cos(rad(t)), u0 + span * math.sin(rad(t))) for t in [60 - 60 * i / n for i in range(1, n + 1)]]
    return pts


# ---------- предметы ----------
def statue(K, name="HoodedStatue"):
    """Фигура в капюшоне на постаменте, лицом в -f. Высота 3.6 м."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0.5, 0), (1.1, 1.0, 1.1), K.stone)
    P.box((0, 1.05, 0), (1.25, 0.12, 1.25), K.stone_dark)
    P.box((0, 0.06, 0), (1.3, 0.12, 1.3), K.stone_dark)
    y0 = 1.11
    P.lathe((0, y0, 0), [(0.0, 0), (0.48, 0), (0.46, 0.25), (0.38, 1.0), (0.32, 1.6), (0.36, 1.78), (0.3, 1.92), (0.16, 2.0),
                         (0.0, 2.02)], K.statue, n=20)
    P.sphere((0, y0 + 2.15, 0.02), 0.26, K.statue, n=14, s=(1, 1.2, 1.1))
    P.sphere((0, y0 + 2.08, -0.12), 0.17, K.ink, n=10, s=(0.9, 1.1, 0.6))
    P.sphere((0, y0 + 2.3, 0.08), 0.22, K.statue, n=10, s=(1, 0.8, 1.2))
    P.sphere((0, y0 + 1.45, -0.32), 0.13, K.statue, n=10, s=(1.3, 1, 0.8))
    for s in (-1, 1):
        P.rod((s * 0.3, y0 + 1.75, -0.05), (s * 0.1, y0 + 1.45, -0.3), 0.09, K.statue, n=8)
    P.obj(parent=rt)
    return rt


def candelabra(K, name="Candelabra", arms=6):
    rt = root(name)
    P = Part(name)
    for k in range(3):
        a = rad(120 * k)
        P.tube([(0, 0.25, 0), (math.sin(a) * 0.2, 0.08, math.cos(a) * 0.2), (math.sin(a) * 0.28, 0, math.cos(a) * 0.28)], 0.02,
               K.brass, k=6)
    P.lathe((0, 0.2, 0), [(0.0, 0), (0.05, 0), (0.03, 0.3), (0.05, 0.4), (0.025, 0.5), (0.025, 1.2), (0.05, 1.3), (0.0, 1.32)],
            K.brass, n=12)
    tips = [(0, 1.62, 0)]
    for k in range(arms):
        a = rad(360 * k / arms)
        tip = (math.sin(a) * 0.35, 1.5, math.cos(a) * 0.35)
        P.tube([(0, 1.45, 0), (math.sin(a) * 0.2, 1.4, math.cos(a) * 0.2), tip], 0.012, K.brass, k=6)
        tips.append(tip)
    P.cyl((0, 1.5, 0), 0.03, 0.12, K.brass, n=8)
    for x, y, z in tips:
        h = random.uniform(0.12, 0.22)
        P.lathe((x, y, z), [(0.0, 0), (0.04, 0), (0.04, 0.01), (0.0, 0.01)], K.brass, n=10)
        P.cyl((x, y + 0.01 + h / 2, z), 0.016, h, K.wax, n=8)
        P.sphere((x, y + 0.02 + h + 0.015, z), 0.008, K.flame, n=6, s=(1, 2.4, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, 1.75, 0))
    return rt


def candle_cluster(K, name="CandleCluster", n=9):
    """Группа свечей разной высоты на каменной плите."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0.1, 0), (0.7, 0.2, 0.5), K.stone, yaw=random.uniform(-10, 10))
    for _ in range(n):
        x, z = random.uniform(-0.28, 0.28), random.uniform(-0.18, 0.18)
        h = random.uniform(0.08, 0.45)
        r = random.uniform(0.02, 0.035)
        P.cyl((x, 0.2 + h / 2, z), r, h, K.wax, n=8)
        P.sphere((x, 0.2 + h, z), r * 1.15, K.wax, n=6, s=(1, 0.4, 1))
        P.sphere((x, 0.2 + h + 0.02, z), 0.008, K.flame, n=6, s=(1, 2.4, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, 0.6, 0))
    return rt


def debris(K, name="Debris", n=14, spread=1.4):
    rt = root(name)
    P = Part(name)
    for _ in range(n):
        s = random.uniform(0.15, 0.6)
        P.box((random.uniform(-spread, spread), s * 0.35, random.uniform(-spread, spread) * 0.6),
              (s, s * random.uniform(0.5, 1), s * random.uniform(0.6, 1.4)), random.choice((K.stone, K.stone_dark, K.statue)),
              yaw=random.uniform(0, 90), tilt=random.uniform(-25, 25), spin=random.uniform(-25, 25))
    P.obj(parent=rt)
    return rt


def fallen_column(K, name="FallenColumn"):
    rt = root(name)
    P = Part(name)
    P.cyl((0, 0.55, 0), 0.55, 2.6, K.stone, axis="r", n=16, yaw=12)
    P.cyl((1.7, 0.5, 0.6), 0.55, 1.1, K.stone, axis="r", n=16, yaw=40, spin=8)
    P.box((-1.5, 0.6, -0.2), (0.6, 1.2, 1.3), K.stone_dark, yaw=12)
    P.obj(parent=rt)
    return rt


def hanging_gear(K, name="HangingGear", R=0.9, chain=6.0):
    """Шестерня на цепи: точка опоры наверху, сама шестерня отдельным объектом (крутить вокруг Z)."""
    rt = root(name)
    P = Part(name + "_Chain")
    for i in range(int(chain / 0.12)):
        P.torus((0, -i * 0.12 - 0.06, 0), 0.045, 0.01, K.iron, axis="f" if i % 2 else "r", n=8, k=4)
    P.obj(parent=rt)
    g = Part(name + "_Wheel")
    g.gear((0, -chain - R, 0), R, max(10, int(R * 14)), 0.1, K.bronze)
    g.obj(pivot=(0, -chain - R, 0), parent=rt)
    return rt


def banner_pillar(K, name="PillarBanner"):
    """Рваное знамя: верхняя перекладина в начале координат, лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.rod((-0.75, 0, 0), (0.75, 0, 0), 0.03, K.brass)
    for s in (-1, 1):
        P.sphere((s * 0.78, 0, 0), 0.05, K.brass, n=8)
    P.sheet((0, -0.03, 0), 1.3, 4.5, K.velvet, seed=random.uniform(0, 9), wave=0.05, notch=0.08, tatter=0.35, nx=10, ny=20)
    P.torus((0, -1.2, -0.03), 0.35, 0.025, K.gold, n=24, k=5)
    P.gear((0, -1.2, -0.03), 0.22, 10, 0.01, K.gold)
    P.obj(parent=rt)
    return rt


# ---------- собор ----------
def pillar(P, K, r, f):
    P.box((r, 0.3, f), (1.9, 0.6, 1.9), K.stone_dark)
    P.cyl((r, 0.75, f), 0.85, 0.3, K.stone, n=16)
    P.cyl((r, ARCADE_U / 2, f), 0.6, ARCADE_U, K.stone, n=16)
    for a in range(0, 360, 90):
        P.cyl((r + math.sin(rad(a)) * 0.6, CLERE_U / 2, f + math.cos(rad(a)) * 0.6), 0.2, CLERE_U, K.stone, n=10)
    P.cyl((r, ARCADE_U - 0.3, f), 0.9, 0.6, K.stone_dark, r2=0.7, n=16)


def nave(K, rt):
    F = Part("Floor")
    f = 0.0
    while f < STAIR_F:
        r = -AISLE
        while r < AISLE - 0.01:
            F.box((r + 0.6, -0.04 + random.uniform(-0.02, 0.02), f + 0.6), (1.17, 0.08, 1.17), random.choice((K.slab, K.slab, K.slab2)),
                  yaw=random.uniform(-1.5, 1.5), tilt=random.uniform(-0.8, 0.8))
            r += 1.2
        f += 1.2
    F.box((0, -0.15, LENGTH / 2), (2 * AISLE + 2, 0.1, LENGTH + 2), K.stone_dark)
    for f in (8.0, 20.0, 32.0):
        for s in (-1, 1):
            F.torus((s * 3.6, 0.01, f), 1.4, 0.04, K.brass, axis="u", n=40, k=4)
            F.cyl((s * 3.6, 0.005, f), 1.3, 0.01, K.marble, n=40)
            F.torus((s * 3.6, 0.012, f), 0.7, 0.03, K.brass, axis="u", n=32, k=4)
    for _ in range(26):
        F.puddle((random.uniform(-9, 9), 0.01, random.uniform(1, 36)), random.uniform(0.3, 1.1), K,
                 stretch=random.uniform(0.5, 2.0), yaw=random.uniform(0, 180), ripples=random.randint(0, 1))
    # Дорожка с золотой каймой и знаками.
    F.box((0, 0.02, STAIR_F / 2), (2.2, 0.02, STAIR_F), K.carpet)
    for s in (-1, 1):
        F.box((s * 0.95, 0.032, STAIR_F / 2), (0.06, 0.004, STAIR_F), K.gold)
    for f in range(3, int(STAIR_F), 5):
        F.torus((0, 0.033, f), 0.55, 0.02, K.gold, axis="u", n=32, k=4)
        F.torus((0, 0.033, f), 0.3, 0.015, K.gold, axis="u", n=24, k=4)
    # Лестница и алтарная площадка.
    steps = 8
    for i in range(steps):
        d = (ALTAR_F - STAIR_F) / steps
        F.box((0, ALTAR_U * (i + 1) / steps / 2, STAIR_F + d * i + d / 2 + (steps - i - 1) * d / 2 * 0),
              (7.0, ALTAR_U * (i + 1) / steps, d), K.slab)
        F.box((0, ALTAR_U * (i + 1) / steps + 0.005, STAIR_F + d * i + d / 2), (2.2, 0.01, d), K.carpet)
    F.box((0, ALTAR_U / 2, (ALTAR_F + LENGTH) / 2), (2 * AISLE, ALTAR_U, LENGTH - ALTAR_F), K.slab)
    F.box((0, ALTAR_U + 0.005, (ALTAR_F + 46) / 2), (2.2, 0.01, 46 - ALTAR_F), K.carpet)
    for s in (-1, 1):
        F.box((s * 3.7, ALTAR_U / 2 + 0.3, (STAIR_F + ALTAR_F) / 2), (0.4, ALTAR_U + 0.6, ALTAR_F - STAIR_F), K.stone_dark,
              tilt=0)
        F.box((s * 6.5, ALTAR_U + 0.5, ALTAR_F + 0.2), (5.2, 1.0, 0.4), K.stone_dark)
    F.obj(parent=rt)

    W = Part("Walls")
    for s in (-1, 1):
        W.box((s * (AISLE + 0.5), 7, LENGTH / 2), (1.0, 14, LENGTH + 2), K.stone)
        for f in [i * 6.0 for i in range(10)]:
            W.box((s * (AISLE - 0.25), 6.5, f), (0.6, 13, 1.0), K.stone_dark)
        W.box((s * (NAVE + 0.3), (ARCADE_U + CLERE_U) / 2 + 1, 20), (0.6, CLERE_U - ARCADE_U + 2, 40), K.stone)
        W.box((s * (NAVE + 2.8), 12.2, 20), (5.4, 0.3, 40), K.stone_dark, spin=-14 * s)
    W.box((0, 15, -0.5), (2 * AISLE + 2, 30, 1.0), K.stone)
    side = W.obj(parent=rt)
    cutters = []
    for s in (-1, 1):
        for f in (3, 9, 15, 21, 27, 33):
            c = Part("cut")
            c.box((s * (AISLE + 0.5), 5.5, f), (3, 7, 2.2), K.stone)
            c.cyl((s * (AISLE + 0.5), 9.0, f), 1.1, 3, K.stone, axis="r", n=16, s=(1, 1.8, 1))
            cutters.append(c.obj())
    boolean_cut(side, cutters)

    Wi = Part("LancetWindows")
    for s in (-1, 1):
        for f in (3, 9, 15, 21, 27, 33):
            x = s * (AISLE + 0.4)
            Wi.box((x, 5.5, f), (0.04, 7, 2.2), K.stained)
            Wi.cyl((x, 9.0, f), 1.1, 0.04, K.stained, axis="r", n=16, s=(1, 1.8, 1))
            Wi.rod((x - s * 0.05, 2.0, f), (x - s * 0.05, 10.8, f), 0.05, K.stone_dark, n=6)
            for y in (4.0, 6.0, 8.0):
                Wi.rod((x - s * 0.05, y, f - 1.1), (x - s * 0.05, y, f + 1.1), 0.04, K.stone_dark, n=6)
            Wi.torus((x - s * 0.05, 9.0, f), 0.55, 0.05, K.stone_dark, axis="r", n=16, k=4)
            Wi.box((x - s * 0.3, 1.95, f), (0.6, 0.12, 2.6), K.stone_dark)
    Wi.obj(parent=rt)

    Pl = Part("Pillars")
    for s in (-1, 1):
        for f in PILLARS_F:
            pillar(Pl, K, s * NAVE, f)
        for f0, f1 in zip((0.0,) + PILLARS_F, PILLARS_F + (42.0,)):
            arc = pointed(f0 + 0.6, f1 - 0.6, ARCADE_U - 4.5)
            Pl.tube([(s * NAVE, u, a) for a, u in arc], 0.35, K.stone_dark, k=4, w=0.5)
    Pl.obj(parent=rt)

    Vt = Part("Vault")
    prof = pointed(-NAVE - 0.3, NAVE + 0.3, CLERE_U, n=14)
    bm = bmesh.new()
    rows = [[bm.verts.new(V(a, u, f)) for a, u in prof] for f in (-0.5, LENGTH + 0.5)]
    for i in range(len(prof) - 1):
        bm.faces.new((rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]))
    bm.faces.ensure_lookup_table()
    probe = bm.faces[len(prof) // 2]
    if probe.normal.dot(V(0, 10, 20) - probe.calc_center_median()) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    Vt.add(bm, K.stone_dark)
    for f in [i * 6.0 for i in range(9)]:
        Vt.tube([(a, u - 0.15, f) for a, u in prof], 0.2, K.stone, k=4, w=0.3)
    for f0 in [i * 6.0 for i in range(8)]:
        for s in (-1, 1):
            Vt.tube([(s * NAVE, CLERE_U, f0), (0, CLERE_U + 10.0, f0 + 3), (-s * NAVE, CLERE_U, f0 + 6)], 0.12, K.stone, k=4)
    Vt.obj(parent=rt)


def sanctuary(K, rt):
    """Алтарь-святилище с песочными часами и огромный циферблат за ним."""
    A = Part("Shrine")
    b = (0.0, ALTAR_U, 45.0)
    A.box((0, b[1] + 0.4, b[2]), (3.2, 0.8, 3.2), K.stone)
    A.box((0, b[1] + 0.85, b[2]), (3.5, 0.1, 3.5), K.brass)
    A.box((0, b[1] + 1.4, b[2]), (2.4, 1.0, 2.4), K.stone_dark)
    for x in (-1.0, 1.0):
        for z in (-1.0, 1.0):
            A.cyl((x, b[1] + 3.6, b[2] + z), 0.12, 3.4, K.brass, n=10)
            A.cyl((x, b[1] + 6.1, b[2] + z), 0.18, 1.6, K.brass, r2=0.0, n=6)
    for side in range(4):
        yaw = 90 * side
        arc = pointed(-0.9, 0.9, b[1] + 4.6, n=6)
        d = (math.sin(rad(yaw)), math.cos(rad(yaw)))
        pts = []
        for a, u in arc:
            pts.append((a * d[1] + d[0] * 1.0, u, b[2] - a * d[0] + d[1] * 1.0))
        A.tube(pts, 0.06, K.brass, k=6)
    A.box((0, b[1] + 6.2, b[2]), (2.4, 0.2, 2.4), K.brass)
    A.cyl((0, b[1] + 8.0, b[2]), 0.9, 3.4, K.brass, r2=0.04, n=8)
    A.sphere((0, b[1] + 9.8, b[2]), 0.12, K.brass, n=10)
    hg = [(0.0, 0.0), (0.45, 0.0), (0.5, 0.3), (0.42, 0.75), (0.12, 1.05), (0.06, 1.15), (0.12, 1.25), (0.42, 1.55), (0.5, 2.0),
          (0.45, 2.3), (0.0, 2.3)]
    A.lathe((0, b[1] + 1.9, b[2]), hg, K.glass, n=24)
    A.lathe((0, b[1] + 1.95, b[2]), [(0.0, 0), (0.42, 0), (0.4, 0.3), (0.0, 0.62)], K.sand, n=20)
    A.lathe((0, b[1] + 3.15, b[2]), [(0.0, 0.0), (0.3, 0.0), (0.38, 0.3), (0.0, 0.3)], K.sand, n=20)
    A.cyl((0, b[1] + 3.0, b[2]), 0.015, 0.25, K.sand, n=6)
    for y in (1.9, 4.2):
        A.cyl((0, b[1] + y, b[2]), 0.6, 0.12, K.brass, n=24)
    for x in (-0.55, 0.55):
        for z in (-0.55, 0.55):
            A.cyl((x, b[1] + 3.05, b[2] + z), 0.04, 2.3, K.brass, n=8)
    A.obj(parent=rt)
    light_mark(rt, (0, b[1] + 3.0, b[2]), "Magic")

    C = Part("GreatClock")
    cr, cu, cf = CLOCK
    C.box((0, 15, LENGTH + 0.5), (2 * AISLE + 2, 30, 1.0), K.stone)
    C.cyl((cr, cu, cf), 6.6, 0.6, K.stone_dark, axis="f", n=64)
    C.cyl((cr, cu, cf - 0.32), 6.0, 0.04, K.clock_glow, axis="f", n=64)
    C.torus((cr, cu, cf - 0.35), 6.2, 0.22, K.bronze, n=64, k=8)
    C.torus((cr, cu, cf - 0.35), 4.6, 0.08, K.bronze, n=64, k=6)
    C.torus((cr, cu, cf - 0.35), 2.2, 0.06, K.bronze, n=48, k=6)
    for i, s in enumerate(["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"]):
        a = 30 * i
        C.text(s, (cr + math.sin(rad(a)) * 5.3, cu + math.cos(rad(a)) * 5.3, cf - 0.38), 1.0, K.ink, depth=0.06, spin=a)
    for k in range(60):
        a = rad(6 * k)
        C.box((cr + math.sin(a) * 4.75, cu + math.cos(a) * 4.75, cf - 0.37), (0.06, 0.25 if k % 5 else 0.45, 0.03), K.ink, spin=6 * k)
    for k in range(12):
        a = rad(30 * k + 15)
        C.rod((cr + math.sin(a) * 2.2, cu + math.cos(a) * 2.2, cf - 0.36), (cr + math.sin(a) * 4.6, cu + math.cos(a) * 4.6, cf - 0.36),
              0.04, K.bronze, n=5)
    C.cyl((cr, cu, cf - 0.4), 0.45, 0.2, K.bronze, axis="f", n=24)
    C.obj(parent=rt)
    for name, L, w, ang in (("GreatClock_HourHand", 3.4, 0.28, 300), ("GreatClock_MinuteHand", 5.0, 0.18, 10)):
        h = Part(name)
        h.box((cr, cu + L / 2 - 0.5, cf - 0.5), (w, L, 0.08), K.ink)
        h.box((cr, cu + L * 0.85, cf - 0.5), (w * 2.4, w * 2.4, 0.08), K.ink, spin=45)
        h.torus((cr, cu + L * 0.5, cf - 0.5), w * 1.3, 0.04, K.ink, n=16, k=4)
        o = h.obj(pivot=(cr, cu, cf - 0.5), parent=rt)
        o.rotation_euler = (0, rad(-ang), 0)
    # Парящие кольца времени: каждое отдельным объектом, крутить вокруг локальной Z.
    for i, (R, tilt, spin, arc0, arc1) in enumerate(((7.6, 35, 0, 20, 300), (9.0, 55, 35, -40, 160), (5.8, 25, -20, 120, 330))):
        ring = Part("TimeRing_%d" % (i + 1))
        pts = [(cr + math.sin(rad(a)) * R, cu + math.cos(rad(a)) * R, cf - 2.0) for a in range(arc0, arc1 + 1, 4)]
        ring.tube(pts, 0.14, K.bronze, k=4, w=0.35)
        for a in range(arc0 + 10, arc1, 30):
            ring.box((cr + math.sin(rad(a)) * R, cu + math.cos(rad(a)) * R, cf - 2.0), (0.3, 0.5, 0.75), K.brass, spin=a)
        o = ring.obj(pivot=(cr, cu, cf - 2.0), parent=rt)
        o.rotation_euler = (rad(tilt - 90), rad(spin), 0)


def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    for f in (9.0, 21.0, 33.0):
        I("HoodedStatue", (-NAVE + 1.4, 0, f), 70)
        I("HoodedStatue", (NAVE - 1.4, 0, f), -70)
    for s in (-1, 1):
        I("HoodedStatue", (s * 5.5, ALTAR_U, 44.0), -s * 30)
    for f in (6.0, 18.0, 30.0):
        for s in (-1, 1):
            I("Candelabra", (s * (NAVE - 1.6), 0, f + 1.6))
            I("PillarBanner", (s * NAVE, 9.0, f - 0.85))
    for s in (-1, 1):
        I("Candelabra", (s * 2.6, ALTAR_U, 42.0))
        I("Candelabra", (s * 2.6, ALTAR_U, 47.5))
        I("Candelabra", (s * 4.2, 0, STAIR_F - 1.0))
    for p in ((-8.9, 0, 2.0), (-8.6, 0, 13.0), (8.9, 0, 4.0), (9.0, 0, 16.0), (-4.2, 0, 26.5), (4.4, 0, 14.0), (-1.8, ALTAR_U, 42.0),
              (1.8, ALTAR_U, 42.5), (-4.4, 0, 36.0), (4.8, 0, 35.5)):
        I("CandleCluster", p, random.uniform(0, 180))
    for p in ((-8.5, 0, 6.5), (8.4, 0, 9.0), (-7.2, 0, 24.0), (7.8, 0, 27.0), (-3.6, 0, 15.0), (6.4, ALTAR_U, 49.0)):
        I("Debris", p, random.uniform(0, 180))
    I("FallenColumn", (-8.3, 0, 18.5), 20)
    I("FallenColumn", (8.0, 0, 21.0), -35)
    for p, R, chain in (((-3.0, 22.5, 26.0), 0.9, 8.0), ((3.2, 22.5, 31.0), 1.2, 6.5), ((-2.0, 22.0, 36.0), 0.6, 5.0),
                        ((4.0, 21.5, 20.0), 0.7, 9.0)):
        g = hanging_gear(K, "HangingGear", R, chain)
        g.parent = rt
        g.location = V(*p)


def build(K):
    extra_materials(K)
    T = {}
    T["HoodedStatue"] = statue(K)
    T["Candelabra"] = candelabra(K)
    T["CandleCluster"] = candle_cluster(K)
    T["Debris"] = debris(K)
    T["FallenColumn"] = fallen_column(K)
    T["PillarBanner"] = banner_pillar(K)
    T["HangingGear"] = hanging_gear(K)
    rt = root("Cathedral")
    nave(K, rt)
    sanctuary(K, rt)
    furnish(K, rt, T)
    cfg = {
        "world": (0.008, 0.012, 0.022),
        "fog": ((0, 12, 26), (2 * AISLE + 1, 24, LENGTH + 1), 0.016),
        "spots": [((-32, 13, 12), (0, 0, 16), 90000, (0.5, 0.65, 1.0), 30, 1.0),
                  ((-32, 13, 26), (0, 0, 30), 90000, (0.5, 0.65, 1.0), 30, 1.0)],
        "areas": [((0, 3, 0.5), (0, 3, 20), 120, (0.7, 0.78, 1.0), 6.0),
                  ((0, 13, LENGTH - 0.2), (0, 13, 30), 900, (1.0, 0.75, 0.45), 8.0)],
        "warm": 30, "lamp": 60, "big_lamps": ("Candelabra",), "magic": 200,
        "exposure": 0.8,
        "shots": [("cathedral_main", (-0.8, 1.7, 1.0), (1.0, 9.0, LENGTH), 17),
                  ("cathedral_altar", (3.0, 2.6, 33.0), (0.0, 6.5, 46.0), 20),
                  ("cathedral_aisle", (-8.5, 1.8, 2.0), (-3.0, 4.0, 30.0), 20)],
    }
    return rt, T, list(T), cfg


run(build, "Cathedral")
