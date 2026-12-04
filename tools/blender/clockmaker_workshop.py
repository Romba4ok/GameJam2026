"""Строит мастерскую часовщика (локация «Мастерская») по образцу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python clockmaker_workshop.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Игрок входит у f=0 и смотрит на круглое окно-циферблат в дальней стене (f=24).
Общие детали (координаты, материалы, предметы, экспорт) в location_kit.py.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

WIDTH, DEPTH, WALL_H = 16.0, 24.0, 8.0      # зал: r от -8 до 8, f от 0 до 24
VAULT_C, VAULT_R = 3.139, 9.361             # свод: u = VAULT_C + sqrt(VAULT_R^2 - r^2), пик 12.5
WINDOW_C, WINDOW_R = (0.0, 7.2), 4.6        # круглое окно в задней стене
MEZZ_U, MEZZ_R = 5.2, 4.6                   # галерея справа: высота пола и край


# ---------- помещение ----------
def vault_u(r):
    return VAULT_C + math.sqrt(VAULT_R ** 2 - r ** 2)



ARCHES = [(-6.2, 1.1), (-4.8, 1.1), (-3.4, 1.1)]   # окна под циферблатом: центр r, ширина
ARCH_LOW, ARCH_SPRING = 0.9, 3.0


def room(K, rt):
    # Пол из досок.
    F = Part("Floor")
    x = -WIDTH / 2
    while x < WIDTH / 2 - 0.01:
        f = 0.0
        while f < DEPTH - 0.01:
            L = min(random.uniform(1.8, 4.5), DEPTH - f)
            F.box((x + 0.16, -0.03 + random.uniform(-0.006, 0.006), f + L / 2), (0.31, 0.06, L - 0.01),
                  random.choice((K.plank, K.plank, K.plank2)), yaw=random.uniform(-0.15, 0.15))
            f += L
        x += 0.32
    F.box((0, -0.15, DEPTH / 2), (WIDTH + 1.6, 0.2, DEPTH + 1.6), K.stone_dark)
    # Рельсы в полу: тянутся от входа к дальнему правому углу.
    pts = [(-0.3 + 4.2 * (k / 24) ** 1.7, 0.003, float(k)) for k in range(25)]
    for off in (-0.36, 0.36):
        F.tube([(r + off, u, f) for r, u, f in pts], 0.008, K.bronze, k=4, w=0.03)
    F.obj(parent=rt)

    P = Part("Puddles")
    for _ in range(12):
        r = random.uniform(-6, 6)
        f = random.uniform(2, 23)
        P.puddle((r, 0.006, f), random.uniform(0.2, 0.6), K, stretch=random.uniform(0.5, 1.6),
                 yaw=random.uniform(0, 180), ripples=random.randint(0, 1))
    P.obj(parent=rt)

    # Стены, пилястры, плинтус, карниз.
    W = Part("Walls")
    for s in (-1, 1):
        W.box((s * (WIDTH / 2 + 0.4), WALL_H / 2 + 0.3, DEPTH / 2), (0.8, WALL_H + 0.6, DEPTH + 1.6), K.stone)
        W.box((s * (WIDTH / 2 - 0.05), 0.15, DEPTH / 2), (0.1, 0.3, DEPTH), K.wood_dark)
        W.box((s * (WIDTH / 2 - 0.15), WALL_H - 0.12, DEPTH / 2), (0.3, 0.24, DEPTH), K.stone_dark)
        for f in range(4, 24, 4):
            W.box((s * (WIDTH / 2 - 0.2), WALL_H / 2, f), (0.4, WALL_H, 0.6), K.stone_dark)
            W.box((s * (WIDTH / 2 - 0.25), 0.2, f), (0.5, 0.4, 0.7), K.stone_dark)
    W.box((0, 6.5, -0.4), (WIDTH + 1.6, 13, 0.8), K.stone)
    W.box((0, 1.2, -0.02), (1.6, 2.4, 0.1), K.wood_dark)
    W.box((0, 1.15, -0.06), (1.4, 2.3, 0.08), K.mahogany)
    W.sphere((0.55, 1.1, -0.12), 0.04, K.brass, n=8)
    W.obj(parent=rt)

    # Задняя стена с круглым окном и тремя арочными.
    B = Part("BackWall")
    B.box((0, 6.5, DEPTH + 0.4), (WIDTH + 1.6, 13, 0.8), K.stone)
    back = B.obj(parent=rt)
    cutters = []
    c = Part("cut")
    c.cyl((WINDOW_C[0], WINDOW_C[1], DEPTH + 0.4), WINDOW_R, 2.0, K.stone, axis="f", n=64)
    cutters.append(c.obj())
    for r, w in ARCHES:
        c = Part("cut")
        c.box((r, (ARCH_LOW + ARCH_SPRING) / 2, DEPTH + 0.4), (w, ARCH_SPRING - ARCH_LOW, 2.0), K.stone)
        c.cyl((r, ARCH_SPRING, DEPTH + 0.4), w / 2, 2.0, K.stone, axis="f", n=24)
        cutters.append(c.obj())
    boolean_cut(back, cutters)

    # Свод с рёбрами.
    S = Part("Vault")
    rs = [-WIDTH / 2 + WIDTH * i / 32 for i in range(33)]
    bm = bmesh.new()
    rows = []
    for f in (-0.5, DEPTH + 0.5):
        rows.append([bm.verts.new(V(r, vault_u(r), f)) for r in rs])
    for i in range(len(rs) - 1):
        bm.faces.new((rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    probe = bm.faces[16]
    if probe.normal.dot(V(0, 6, 12) - probe.calc_center_median()) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    S.add(bm, K.stone_dark)
    for f in range(4, 24, 4):
        S.tube([(r, vault_u(r) - 0.12, f) for r in rs], 0.15, K.rust, k=4, w=0.3)
    S.tube([(0, vault_u(0) - 0.1, f) for f in (0, DEPTH)], 0.12, K.rust, k=4, w=0.2)
    S.obj(parent=rt)

    great_window(K, rt)
    arch_windows(K, rt)
    mezzanine(K, rt)
    spiral_stair(K, rt, (3.3, 18.0))
    columns(K, rt)
    skyline(K, rt)


def great_window(K, rt):
    cr, cu = WINDOW_C
    f0 = DEPTH
    G = Part("GreatWindow")
    G.torus((cr, cu, f0 + 0.05), WINDOW_R, 0.2, K.iron, n=72, k=10)
    G.torus((cr, cu, f0 + 0.75), WINDOW_R, 0.12, K.iron, n=72, k=8)
    G.torus((cr, cu, f0 + 0.35), WINDOW_R - 0.15, 0.06, K.iron, n=72, k=6)
    G.torus((cr, cu, f0 + 0.35), 3.45, 0.07, K.iron, n=64, k=6)
    G.torus((cr, cu, f0 + 0.35), 1.2, 0.05, K.iron, n=40, k=6)
    numerals = ["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"]
    for i, s in enumerate(numerals):
        a = 30 * i
        x, y = math.sin(rad(a)) * 3.98, math.cos(rad(a)) * 3.98
        G.text(s, (cr + x, cu + y, f0 + 0.3), 0.62, K.iron, depth=0.04, spin=a)
        b = rad(a + 15)
        G.rod((cr + math.sin(b) * 3.45, cu + math.cos(b) * 3.45, f0 + 0.35),
              (cr + math.sin(b) * WINDOW_R, cu + math.cos(b) * WINDOW_R, f0 + 0.35), 0.035, K.iron, n=6)
    for k in range(60):
        if k % 5 == 0:
            continue
        a = rad(6 * k)
        G.box((cr + math.sin(a) * 4.42, cu + math.cos(a) * 4.42, f0 + 0.33), (0.03, 0.12, 0.03), K.iron, spin=6 * k)
    G.rod((cr, cu - WINDOW_R, f0 + 0.4), (cr, cu + WINDOW_R, f0 + 0.4), 0.05, K.iron, n=6)
    G.rod((cr - WINDOW_R, cu, f0 + 0.4), (cr + WINDOW_R, cu, f0 + 0.4), 0.04, K.iron, n=6)
    G.cyl((cr, cu, f0 + 0.45), WINDOW_R + 0.05, 0.02, K.glass_night, axis="f", n=72)
    G.cyl((cr, cu, f0 + 0.28), 0.3, 0.2, K.iron, axis="f", n=24)
    G.obj(parent=rt)
    # Стрелки окна: точка вращения в центре, крутить вокруг локальной Z.
    for name, L, w, ang in (("GreatWindow_HourHand", 2.5, 0.2, 300), ("GreatWindow_MinuteHand", 3.4, 0.13, 37)):
        h = Part(name)
        h.box((cr, cu + L / 2 - 0.3, f0 + 0.22), (w, L, 0.06), K.iron)
        h.box((cr, cu + L * 0.8, f0 + 0.22), (w * 2.2, w * 2.2, 0.06), K.iron, spin=45)
        h.torus((cr, cu + L * 0.55, f0 + 0.22), w * 1.1, 0.03, K.iron, n=16, k=4)
        o = h.obj(pivot=(cr, cu, f0 + 0.22), parent=rt)
        o.rotation_euler = (0, rad(-ang), 0)


def arch_windows(K, rt):
    A = Part("ArchWindows")
    f0 = DEPTH + 0.45
    for r, w in ARCHES:
        A.box((r, (ARCH_LOW + ARCH_SPRING) / 2, f0), (w, ARCH_SPRING - ARCH_LOW, 0.02), K.glass_night)
        A.cyl((r, ARCH_SPRING, f0), w / 2, 0.02, K.glass_night, axis="f", n=24)
        A.rod((r, ARCH_LOW, f0 - 0.05), (r, ARCH_SPRING + w / 2, f0 - 0.05), 0.03, K.iron, n=6)
        for y in (1.6, 2.3, ARCH_SPRING):
            A.rod((r - w / 2, y, f0 - 0.05), (r + w / 2, y, f0 - 0.05), 0.025, K.iron, n=6)
        A.box((r, ARCH_LOW - 0.06, DEPTH - 0.05), (w + 0.2, 0.12, 0.3), K.stone_dark)
    A.obj(parent=rt)


def mezzanine(K, rt):
    Mz = Part("Mezzanine")
    r0, r1, f0, f1 = MEZZ_R, WIDTH / 2, 9.0, DEPTH
    x = r0
    while x < r1 - 0.01:
        Mz.box((x + 0.15, MEZZ_U + 0.07, (f0 + f1) / 2), (0.29, 0.06, f1 - f0), random.choice((K.plank, K.plank2)))
        x += 0.3
    Mz.box(((r0 + r1) / 2, MEZZ_U - 0.02, (f0 + f1) / 2), (r1 - r0, 0.1, f1 - f0), K.wood_dark)
    for f in range(10, 24, 2):
        Mz.box(((r0 + r1) / 2, MEZZ_U - 0.22, f), (r1 - r0, 0.3, 0.18), K.wood_dark)
    Mz.box((r0, MEZZ_U - 0.1, (f0 + f1) / 2), (0.2, 0.45, f1 - f0), K.iron)
    Mz.box(((r0 + r1) / 2, MEZZ_U - 0.1, f0), (r1 - r0, 0.45, 0.2), K.iron)
    # Перила: по краю вдоль зала (с проходом к лестнице) и по торцу.
    top = MEZZ_U + 1.05
    runs = [((r0, f0), (r0, 17.2)), ((r0, 18.8), (r0, f1)), ((r1, f0), (r0, f0))]
    for (ra, fa), (rb, fb) in runs:
        L = math.hypot(rb - ra, fb - fa)
        n = int(L / 0.18)
        Mz.tube([(ra, top, fa), (rb, top, fb)], 0.035, K.brass, k=4, w=0.05)
        Mz.tube([(ra, MEZZ_U + 0.18, fa), (rb, MEZZ_U + 0.18, fb)], 0.025, K.iron, k=4, w=0.04)
        for i in range(n + 1):
            t = i / n
            rr, ff = ra + (rb - ra) * t, fa + (fb - fa) * t
            if i % 10 == 0:
                Mz.box((rr, (MEZZ_U + top) / 2 + 0.05, ff), (0.08, top - MEZZ_U, 0.08), K.iron)
                Mz.sphere((rr, top + 0.07, ff), 0.05, K.brass, n=8)
            else:
                Mz.cyl((rr, (MEZZ_U + top) / 2 + 0.07, ff), 0.012, top - MEZZ_U - 0.1, K.iron, n=6)
    Mz.obj(parent=rt)


def spiral_stair(K, rt, c, n=26, R=1.15):
    St = Part("SpiralStair")
    rise = MEZZ_U / n
    St.cyl((c[0], (MEZZ_U + 1.2) / 2, c[1]), 0.09, MEZZ_U + 1.2, K.iron, n=16)
    St.lathe((c[0], 0, c[1]), [(0.0, 0), (0.25, 0), (0.25, 0.05), (0.12, 0.12), (0.0, 0.12)], K.iron, n=16)
    St.sphere((c[0], MEZZ_U + 1.25, c[1]), 0.12, K.brass, n=12)
    rail = []
    for i in range(n):
        yaw = 90 - (n - 1 - i) * 21
        d = (math.sin(rad(yaw)), math.cos(rad(yaw)))
        u = (i + 1) * rise
        St.box((c[0] + d[0] * R / 2, u - 0.025, c[1] + d[1] * R / 2), (0.36, 0.05, R), K.iron, yaw=yaw)
        St.box((c[0] + d[0] * R / 2, u - 0.07, c[1] + d[1] * R / 2), (0.05, 0.08, R - 0.1), K.rust, yaw=yaw + 8)
        p = (c[0] + d[0] * (R - 0.04), u, c[1] + d[1] * (R - 0.04))
        St.rod(p, (p[0], u + 0.95, p[2]), 0.012, K.iron, n=6)
        for k in range(3):
            y2 = 90 - (n - 1 - i - k / 3) * 21
            rail.append((c[0] + math.sin(rad(y2)) * (R - 0.04), u + 0.95 + rise * k / 3, c[1] + math.cos(rad(y2)) * (R - 0.04)))
    St.tube(rail, 0.025, K.brass, k=6)
    St.obj(parent=rt)


def columns(K, rt):
    C = Part("Columns")
    prof = [(0.0, 0), (0.34, 0), (0.34, 0.2), (0.24, 0.3), (0.16, 0.45), (0.14, 0.6), (0.13, WALL_H - 0.7), (0.16, WALL_H - 0.55),
            (0.3, WALL_H - 0.3), (0.32, WALL_H), (0.0, WALL_H)]
    for f in (9.0, 15.0, 21.0):
        C.lathe((MEZZ_R, 0, f), prof, K.iron, n=16)
        C.torus((MEZZ_R, 2.2, f), 0.15, 0.03, K.brass, axis="u", n=16, k=6)
        for s in (-1, 1):
            C.rod((MEZZ_R, MEZZ_U - 1.3, f), (MEZZ_R, MEZZ_U - 0.3, f + s * 1.0), 0.04, K.iron, n=6)
    C.obj(parent=rt)


def skyline(K, rt):
    """Город за окном: дома с огнями, башня с часами, дождь."""
    Sk = Part("Skyline")
    for _ in range(46):
        r = random.uniform(-34, 34)
        f = random.uniform(34, 80)
        if abs(r - 1) < 4 and f < 55:
            continue
        w, d = random.uniform(4, 9), random.uniform(4, 8)
        h = random.uniform(-2, 9) + (f - 34) * 0.12
        Sk.box((r, (h - 20) / 2, f), (w, h + 20, d), K.building)
        if random.random() < 0.35:
            Sk.cyl((r, h + 2.0, f), w * 0.3, 4.0, K.building, r2=0.0, n=4, yaw=45)
        for _ in range(random.randint(1, 6)):
            Sk.box((r + random.uniform(-w, w) * 0.4, random.uniform(h - 8, h - 1), f - d / 2 - 0.05), (0.5, 0.7, 0.05), K.window_lit)
    tr, tf = 1.0, 48.0
    Sk.box((tr, -2, tf), (3.4, 36, 3.4), K.building)
    Sk.box((tr, 16.2, tf), (4.0, 0.4, 4.0), K.building)
    Sk.box((tr, 16.9, tf), (3.6, 1.0, 3.6), K.building)
    Sk.cyl((tr, 15.4, tf - 1.75), 1.3, 0.1, K.tower_face, axis="f", n=32)
    Sk.torus((tr, 15.4, tf - 1.8), 1.3, 0.1, K.building, n=32, k=6)
    for k in range(12):
        a = rad(30 * k)
        Sk.box((tr + math.sin(a) * 1.05, 15.4 + math.cos(a) * 1.05, tf - 1.82), (0.08, 0.25, 0.02), K.building, spin=30 * k)
    Sk.box((tr, 15.4 + 0.35, tf - 1.83), (0.08, 0.75, 0.02), K.building)
    Sk.box((tr + 0.25, 15.4, tf - 1.84), (0.55, 0.07, 0.02), K.building)
    Sk.box((tr, 18.6, tf), (3.0, 2.4, 3.0), K.building)
    for x in (-0.8, 0, 0.8):
        Sk.box((tr + x, 18.6, tf - 1.52), (0.4, 1.6, 0.05), K.window_lit)
    Sk.cyl((tr, 22.4, tf), 2.3, 5.2, K.building, r2=0.05, n=4, yaw=45)
    for x in (-1.4, 1.4):
        Sk.cyl((tr + x, 20.6, tf - 1.4), 0.25, 1.6, K.building, r2=0.0, n=4, yaw=45)
    Sk.obj(parent=rt)
    Rn = Part("Rain")
    for _ in range(420):
        Rn.box((random.uniform(-8, 8), random.uniform(1, 16), random.uniform(25.2, 34)), (0.008, random.uniform(0.4, 0.9), 0.008),
               K.rain, spin=6)
    Rn.obj(parent=rt)
    root("Light_Moon", (0.5, 17, 36), rt)
    sky = Part("SkyGlow")
    sky.box((0, 20, 100), (220, 80, 1), K.sky)
    sky.obj(parent=rt)



def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    I("DrawerCabinet", (-7.68, 0, 3.2), -90)
    I("GrandfatherClock", (-6.9, 0, 7.6), -60)
    I("GrandfatherClock", (-5.0, 0, 21.0), -25)
    I("Workbench", (-3.6, 0, 3.4), 0)
    I("OilLamp", (-4.7, 0.95, 3.25))
    I("PocketWatch", (-3.9, 0.95, 3.05), 20)
    I("PocketWatch", (-3.55, 0.95, 3.3), -50)
    I("Papers", (-3.0, 0.95, 3.3))
    I("Tools", (-2.4, 0.95, 3.2), 10)
    I("ClothDrape", (-2.2, 0.95, 3.45), 15)
    for p, yaw in (((-7.93, 4.6, 2.0), -90), ((-7.93, 3.4, 9.6), -90), ((-7.93, 5.2, 12.2), -90), ((-7.93, 3.0, 17.5), -90),
                   ((-6.6, 4.4, 23.95), 0), ((6.4, 3.6, 23.95), 0), ((7.93, 6.9, 10.5), 90), ((-7.93, 6.3, 6.0), -90)):
        I("WallClock", p, yaw)
    I("ClothHeap", (-3.8, 0, 13.0), 30)
    I("Desk", (-1.2, 0, 21.2), 0)
    I("OilLamp", (-0.5, 0.79, 21.3))
    I("Papers", (-1.5, 0.79, 21.0))
    I("Stool", (-0.6, 0, 20.0))
    I("BellJarClock", (1.6, 0, 16.4), -10)
    I("Gear_Large", (7.7, 2.7, 12.8), 90)
    I("Gear_Medium", (7.62, 3.45, 16.4), 90)
    I("Gear_Large", (7.7, 8.0, 19.0), 90)
    I("Gear_Small", (7.62, 7.1, 15.7), 90)
    I("Gear_Medium", (-7.7, 7.0, 15.0), -90)
    I("Table", (6.0, 0, 11.6), 90)
    I("Candle", (6.0, 0.92, 11.0))
    I("Candle", (5.9, 0.92, 12.3))
    I("ClothDrapeSmall", (6.1, 0.92, 11.8), 80)
    I("Chest", (6.7, 0, 6.2), 80)
    I("Chest", (5.0, 0, 4.6), 15)
    I("Chest", (6.9, 0.7, 6.3), 70)
    I("Candle", (6.6, 1.38, 6.3))
    I("Lantern", (3.6, vault_u(3.6) - 0.2, 8.5))
    I("Lantern", (6.4, vault_u(6.4) - 0.2, 3.5))
    I("Lantern", (-2.6, vault_u(-2.6) - 0.2, 10.5))
    I("Armillary", (2.3, vault_u(2.3) - 0.2, 11.0))
    I("Papers", (2.2, 0, 7.5))
    I("Papers", (4.0, 0, 19.0))
    I("Papers", (-1.0, 0, 14.0))


def build(K):
    T = {}
    T["GrandfatherClock"] = grandfather_clock(K)
    T["WallClock"] = wall_clock(K)
    T["Workbench"] = workbench(K)
    T["Desk"] = desk(K)
    T["Stool"] = stool(K)
    T["Table"] = table(K)
    T["Chest"] = chest(K)
    T["DrawerCabinet"] = cabinet(K)
    T["Gear_Large"] = gear_prop(K, "Gear_Large", 2.4, 36)
    T["Gear_Medium"] = gear_prop(K, "Gear_Medium", 1.4, 22, K.bronze)
    T["Gear_Small"] = gear_prop(K, "Gear_Small", 0.9, 14)
    T["Lantern"] = lantern(K)
    T["Armillary"] = armillary(K)
    T["BellJarClock"] = bell_jar(K)
    T["OilLamp"] = oil_lamp(K)
    T["Candle"] = candle(K)
    T["PocketWatch"] = pocket_watch(K)
    T["Tools"] = tools_set(K)
    T["Papers"] = papers(K)
    T["ClothDrape"] = drape_prop(K, "ClothDrape", (0.7, 0.22, 0.5), K.cloth_dark, 2.0)
    T["ClothDrapeSmall"] = drape_prop(K, "ClothDrapeSmall", (0.7, 0.12, 0.5), K.cloth, 4.0)
    T["ClothHeap"] = drape_prop(K, "ClothHeap", (1.3, 1.25, 0.9), K.cloth_dark, 7.0)
    rt = root("Workshop")
    room(K, rt)
    furnish(K, rt, T)
    cfg = {
        "world": (0.012, 0.018, 0.03),
        "fog": ((0, 7, 12.2), (WIDTH + 1.4, 16, 24.6), 0.03),
        "spots": [((0.5, 17, 36), (-0.5, 0, 12), 32000, (0.55, 0.7, 1.0), 38, 0.4),
                  ((-4.8, 4, 34), (-4.8, 0, 18), 6000, (0.5, 0.65, 1.0), 25, 0.3)],
        "areas": [((0, 3, 2), (0, 2, 14), 120, (0.75, 0.8, 1.0), 6.0)],
        "shots": [("workshop_main", (-0.6, 1.65, 1.2), (0.4, 5.6, 24), 17),
                  ("workshop_gallery", (6.6, MEZZ_U + 1.7, 22.5), (-3.0, 2.0, 6.0), 18),
                  ("workshop_left", (3.0, 1.7, 12.0), (-7.0, 1.6, 4.0), 22)],
    }
    return rt, T, list(T), cfg


run(build, "Workshop")
