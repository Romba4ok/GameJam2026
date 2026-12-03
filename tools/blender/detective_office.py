"""Строит кабинет детектива (локация «Кабинет») по образцу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python detective_office.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Комната: r от -5 до 5, f от 0 до 8, потолок 4.5 м. Игрок стоит у f=0.
Впереди стол с лампой, книгами и шкатулкой для револьвера, за ним кресло.
У дальней стены доска улик, книжный шкаф, напольные часы и арочное окно на ночной Лондон.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

HALF, DEPTH, CEIL = 5.0, 8.0, 4.5
WIN_C, WIN_W, WIN_LOW, WIN_SPRING = 3.7, 2.4, 0.9, 3.0


def extra_materials(K):
    K.wallpaper = material("OF_Wallpaper", "231A1E", rough=0.85)
    K.cork = material("OF_Cork", "6A5038", rough=0.95)
    K.string = material("OF_RedString", "8A1E22", rough=0.6)
    K.pin = material("OF_Pin", "A0202A", rough=0.3)
    K.photo = material("OF_Photo", "4A4844", rough=0.5)
    K.books = [material("OF_Book%d" % i, c, rough=0.6) for i, c in
               enumerate(("5A1E1E", "1E3A2A", "2A2A4A", "5A4A2A", "3A2418", "2A1A14"))]
    K.curtain = material("OF_Curtain", "2E1A2A", rough=0.9)
    K.chair = material("OF_ChairLeather", "2A1A14", rough=0.45)
    K.china = material("OF_China", "D8D4CC", rough=0.2)
    K.tea = material("OF_Tea", "3A1E0E", rough=0.05)
    K.rug = material("OF_Rug", "4A1A1E", rough=0.95)
    K.rug2 = material("OF_RugPattern", "7A5A30", rough=0.95)
    K.coat = material("OF_Coat", "1A1A1E", rough=0.9)
    K.globe = material("OF_Globe", "5A5238", rough=0.6)
    K.moon = material("OF_Moon", "E8EEF5", glow="E8EEF5", strength=10.0)


# ---------- предметы ----------
def detective_desk(K, name="DetectiveDesk", W=2.6, D=1.1):
    """Большой резной стол, лицом (ящиками) в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0.78, 0), (W + 0.08, 0.06, D + 0.08), K.mahogany)
    P.box((0, 0.812, 0), (W - 0.2, 0.004, D - 0.2), K.leather)
    for s in (-1, 1):
        x = s * (W / 2 - 0.4)
        P.box((x, 0.38, 0), (0.78, 0.76, D - 0.04), K.wood_dark)
        for k in range(3):
            y = 0.15 + k * 0.22
            P.box((x, y, -D / 2 + 0.005), (0.7, 0.19, 0.02), K.mahogany)
            P.box((x, y, -D / 2 - 0.012), (0.14, 0.03, 0.015), K.brass)
            P.box((x, y + 0.05, -D / 2 - 0.006), (0.05, 0.05, 0.01), K.brass)
    P.box((0, 0.66, -D / 2 + 0.03), (W - 1.62, 0.2, 0.04), K.mahogany)
    P.box((0, 0.66, -D / 2 + 0.006), (0.16, 0.03, 0.015), K.brass)
    P.box((0, 0.4, D / 2 - 0.04), (W - 1.6, 0.6, 0.03), K.wood_dark)
    for s in (-1, 1):
        for y in (0.05, 0.74):
            P.box((s * (W / 2 - 0.4), y, -D / 2 - 0.01), (0.8, 0.04, 0.03), K.wood_dark)
    P.obj(parent=rt)
    return rt


def chesterfield(K, name="ChesterfieldChair"):
    """Кожаное кресло с пуговицами, лицом в -f; на спинке брошен плащ."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0.25, 0), (0.85, 0.3, 0.8), K.chair)
    P.box((0, 0.46, -0.02), (0.68, 0.12, 0.7), K.chair)
    P.box((0, 0.75, 0.33), (0.85, 0.9, 0.2), K.chair, tilt=-6)
    P.cyl((0, 1.2, 0.36), 0.12, 0.85, K.chair, axis="r", n=16)
    for s in (-1, 1):
        P.box((s * 0.38, 0.48, 0), (0.14, 0.42, 0.8), K.chair)
        P.cyl((s * 0.38, 0.7, -0.02), 0.1, 0.82, K.chair, axis="f", n=14)
    for i in range(4):
        for j in range(3):
            P.sphere((-0.3 + 0.2 * i, 0.6 + 0.18 * j, 0.22), 0.015, K.brass, n=6)
    for x in (-0.36, 0.36):
        for z in (-0.32, 0.32):
            P.lathe((x, 0, z), [(0.0, 0), (0.03, 0), (0.04, 0.05), (0.03, 0.1), (0.0, 0.1)], K.wood_dark, n=8)
    P.drape((-0.12, 0.85, 0.3), (0.62, 0.75, 0.35), K.coat, seed=4.0)
    P.obj(parent=rt)
    return rt


def globe(K, name="Globe"):
    rt = root(name)
    P = Part(name)
    for k in range(3):
        a = rad(120 * k)
        P.tube([(0, 0.45, 0), (math.sin(a) * 0.2, 0.2, math.cos(a) * 0.2), (math.sin(a) * 0.3, 0, math.cos(a) * 0.3)], 0.02,
               K.wood_dark, k=6)
    P.lathe((0, 0.4, 0), [(0.0, 0), (0.06, 0), (0.04, 0.2), (0.07, 0.35), (0.0, 0.35)], K.wood_dark, n=12)
    P.torus((0, 1.12, 0), 0.4, 0.02, K.brass, axis="u", n=32, k=6)
    P.torus((0, 1.12, 0), 0.42, 0.015, K.brass, axis="r", n=32, k=6, spin=23)
    P.obj(parent=rt)
    g = Part("Globe_Sphere")
    g.sphere((0, 1.12, 0), 0.36, K.globe, n=24)
    for _ in range(8):
        g.sphere((random.uniform(-0.25, 0.25), 1.12 + random.uniform(-0.25, 0.25), -0.33), random.uniform(0.05, 0.12), K.wood,
                 n=8, s=(1, 0.8, 0.15))
    o = g.obj(pivot=(0, 1.12, 0), parent=rt)
    o.rotation_euler = (0, rad(-23), 0)
    return rt


def book_stack(K, name="BookStack", n=3):
    rt = root(name)
    P = Part(name)
    y = 0.0
    for i in range(n):
        h = random.uniform(0.05, 0.08)
        w, d = random.uniform(0.22, 0.3), random.uniform(0.3, 0.38)
        P.box((0, y + h / 2, 0), (w, h, d), random.choice(K.books), yaw=random.uniform(-10, 10))
        P.box((0.005, y + h / 2, 0.005), (w - 0.02, h - 0.012, d - 0.005), K.paper, yaw=random.uniform(-10, 10))
        y += h
    P.obj(parent=rt)
    return rt


def revolver_case(K, name="RevolverCase"):
    """Открытая шкатулка с ложементом. Пустышка RevolverSlot: куда положить модель Vanderbilt M.1879."""
    rt = root(name)
    P = Part(name)
    W, D, H = 0.5, 0.3, 0.1
    P.box((0, H / 2, 0), (W, H, D), K.mahogany)
    P.box((0, H - 0.01, 0), (W - 0.04, 0.02, D - 0.04), K.velvet)
    P.box((0, H + 0.13, D / 2 + 0.03), (W, 0.28, 0.04), K.mahogany, tilt=-75)
    P.box((0, H + 0.13, D / 2 + 0.01), (W - 0.04, 0.24, 0.01), K.velvet, tilt=-75)
    for i in range(6):
        P.cyl((0.12 + 0.025 * (i % 3), H + 0.015, -0.07 + 0.03 * (i // 3)), 0.007, 0.03, K.brass, n=8)
    P.box((-W / 2 + 0.03, H / 2, -D / 2 - 0.005), (0.04, 0.03, 0.01), K.brass)
    P.obj(parent=rt)
    root("RevolverSlot", (-0.05, H + 0.02, 0), rt)
    return rt


def tea_set(K, name="TeaCup"):
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0), (0.07, 0), (0.08, 0.008), (0.0, 0.008)], K.china, n=24)
    P.lathe((0, 0.008, 0), [(0.0, 0), (0.025, 0), (0.045, 0.03), (0.05, 0.07), (0.045, 0.07), (0.04, 0.035), (0.0, 0.035)],
            K.china, n=20)
    P.cyl((0, 0.07, 0), 0.044, 0.004, K.tea, n=20)
    P.torus((0.055, 0.045, 0), 0.016, 0.004, K.china, axis="f", n=12, k=5)
    P.obj(parent=rt)
    return rt


def inkwell(K, name="Inkwell"):
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0), (0.035, 0), (0.04, 0.03), (0.02, 0.05), (0.015, 0.06), (0.0, 0.06)], K.ink, n=12)
    P.sheet((0.0, 0.25, 0), 0.03, 0.22, K.paper, wave=0.004, nx=2, ny=6, spin=-20, tilt=0)
    P.rod((0.0, 0.04, 0), (0.035, 0.25, 0), 0.003, K.paper)
    P.obj(parent=rt)
    return rt


def magnifier(K, name="Magnifier"):
    rt = root(name)
    P = Part(name)
    P.torus((0, 0.006, 0), 0.045, 0.006, K.brass, axis="u", n=24, k=6)
    P.cyl((0, 0.006, 0), 0.042, 0.004, K.glass, n=24)
    P.rod((0.05, 0.006, 0), (0.16, 0.008, 0.02), 0.008, K.wood_dark)
    P.obj(parent=rt)
    return rt


def coat_rack(K, name="CoatRack"):
    rt = root(name)
    P = Part(name)
    for k in range(4):
        a = rad(90 * k + 45)
        P.tube([(0, 0.25, 0), (math.sin(a) * 0.3, 0.03, math.cos(a) * 0.3), (math.sin(a) * 0.34, 0, math.cos(a) * 0.34)], 0.02,
               K.brass, k=6)
    P.cyl((0, 1.0, 0), 0.025, 1.9, K.brass, n=10)
    P.sphere((0, 1.98, 0), 0.04, K.brass, n=8)
    for k in range(4):
        a = rad(90 * k)
        P.tube([(0, 1.75, 0), (math.sin(a) * 0.12, 1.82, math.cos(a) * 0.12), (math.sin(a) * 0.17, 1.9, math.cos(a) * 0.17)],
               0.012, K.brass, k=5)
    P.drape((0.05, 0.55, 0.0), (0.55, 1.25, 0.4), K.coat, seed=8.0)
    P.lathe((0.0, 1.93, 0.08), [(0.0, 0), (0.2, 0), (0.2, 0.012), (0.11, 0.015), (0.1, 0.15), (0.0, 0.16)], K.coat, n=20, tilt=-10)
    P.obj(parent=rt)
    return rt


def corkboard(K, name="EvidenceBoard", W=3.0, H=1.8):
    """Доска улик на стене: фото, записки, карта, булавки и красные нити. Крепление сзади по центру, лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0, -0.02), (W, H, 0.04), K.cork)
    for y in (-H / 2, H / 2):
        P.box((0, y, -0.03), (W + 0.1, 0.06, 0.06), K.wood_dark)
    for x in (-W / 2, W / 2):
        P.box((x, 0, -0.03), (0.06, H + 0.1, 0.06), K.wood_dark)
    pins = []
    items = [(-1.2, 0.55, 0.35, 0.45, True), (-0.65, 0.6, 0.3, 0.38, True), (0.05, 0.5, 0.45, 0.55, True), (0.75, 0.6, 0.3, 0.4, True),
             (1.25, 0.45, 0.3, 0.38, True), (-1.25, -0.15, 0.3, 0.4, True), (-0.6, -0.05, 0.4, 0.3, False), (0.2, -0.4, 0.8, 0.6, False),
             (0.95, -0.1, 0.3, 0.42, True), (1.2, -0.6, 0.32, 0.25, False), (-0.95, -0.6, 0.35, 0.3, False)]
    for x, y, w, h, photo in items:
        rot = random.uniform(-6, 6)
        P.box((x, y, -0.045), (w, h, 0.004), K.paper, spin=rot)
        if photo:
            P.box((x, y + 0.02, -0.048), (w - 0.05, h - 0.12, 0.002), K.photo, spin=rot)
        else:
            for k in range(4):
                P.box((x, y + h * 0.3 - k * h * 0.17, -0.048), (w * 0.7, 0.012, 0.002), K.ink, spin=rot)
        P.sphere((x, y + h / 2 - 0.03, -0.055), 0.012, K.pin, n=6)
        pins.append((x, y + h / 2 - 0.03, -0.058))
    random.seed(11)
    for a, b in ((0, 2), (2, 4), (1, 6), (6, 7), (2, 7), (5, 6), (7, 8), (3, 8), (8, 9), (7, 10), (4, 8)):
        P.tube([pins[a], pins[b]], 0.003, K.string, k=4)
    P.obj(parent=rt)
    return rt


def bookshelf(K, name="Bookshelf", W=2.6, H=4.0, D=0.4):
    rt = root(name)
    P = Part(name)
    P.box((0, H / 2, D / 2 - 0.02), (W, H, 0.04), K.wood_dark)
    for x in (-W / 2, 0, W / 2):
        P.box((x, H / 2, 0), (0.05, H, D), K.wood_dark)
    shelves = [0.1 + i * 0.48 for i in range(9) if 0.1 + i * 0.48 < H - 0.1]
    for y in shelves:
        P.box((0, y, 0), (W, 0.04, D), K.wood_dark)
    P.box((0, H - 0.08, -0.02), (W + 0.1, 0.16, D + 0.06), K.mahogany)
    for y in shelves[:-1]:
        for side in (-1, 1):
            x = -W / 2 + 0.05 if side < 0 else 0.03
            end = -0.03 if side < 0 else W / 2 - 0.05
            while x < end - 0.04:
                t = random.uniform(0.03, 0.07)
                h = random.uniform(0.28, 0.42)
                lean = random.random() < 0.06
                P.box((x + t / 2, y + 0.02 + h / 2, -0.02), (t, h, D - 0.1), random.choice(K.books), spin=-12 if lean else 0)
                P.box((x + t / 2, y + 0.02 + h * 0.75, -D / 2 + 0.045), (t + 0.002, 0.015, 0.004), K.brass)
                x += t + 0.004 + (0.05 if lean else 0)
                if random.random() < 0.03:
                    x += 0.15
    P.obj(parent=rt)
    return rt


def sconce(K, name="CandleSconce"):
    """Настенный подсвечник на две свечи: крепление к стене, лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0.0), (0.06, 0.0), (0.06, 0.02), (0.0, 0.02)], K.brass, n=16, axis="f")
    for s in (-1, 1):
        P.tube([(0, 0, -0.02), (s * 0.08, 0.02, -0.1), (s * 0.15, 0.06, -0.12)], 0.01, K.brass, k=6)
        P.lathe((s * 0.15, 0.06, -0.12), [(0.0, 0), (0.04, 0), (0.04, 0.01), (0.015, 0.03), (0.0, 0.03)], K.brass, n=12)
        P.cyl((s * 0.15, 0.17, -0.12), 0.016, 0.16, K.wax, n=10)
        P.sphere((s * 0.15, 0.27, -0.12), 0.009, K.flame, n=8, s=(1, 2.4, 1))
    P.obj(parent=rt)
    for s in (-1, 1):
        light_mark(rt, (s * 0.15, 0.28, -0.12))
    return rt


# ---------- комната ----------
def room(K, rt, T):
    F = Part("Floor")
    x = -HALF
    while x < HALF - 0.01:
        f = 0.0
        while f < DEPTH - 0.01:
            L = min(random.uniform(0.8, 1.6), DEPTH - f)
            F.box((x + 0.09, -0.02, f + L / 2), (0.175, 0.04, L - 0.005), random.choice((K.plank, K.plank2, K.wood_dark)))
            f += L
        x += 0.18
    F.box((0.3, 0.003, 3.8), (4.6, 0.006, 3.4), K.rug)
    F.box((0.3, 0.004, 3.8), (4.2, 0.006, 3.0), K.rug2)
    F.box((0.3, 0.005, 3.8), (3.9, 0.006, 2.7), K.rug)
    F.obj(parent=rt)

    W = Part("Walls")
    for s in (-1, 1):
        W.box((s * (HALF + 0.2), CEIL / 2, DEPTH / 2), (0.4, CEIL, DEPTH + 0.8), K.wallpaper)
        W.box((s * (HALF - 0.02), 0.55, DEPTH / 2), (0.05, 1.1, DEPTH), K.wood_dark)
        W.box((s * (HALF - 0.04), 1.12, DEPTH / 2), (0.08, 0.06, DEPTH), K.mahogany)
        for f in [i * 0.8 + 0.4 for i in range(10)]:
            W.box((s * (HALF - 0.05), 0.55, f), (0.02, 0.8, 0.6), K.mahogany)
    W.box((0, CEIL + 0.1, DEPTH / 2), (2 * HALF + 0.8, 0.2, DEPTH + 0.8), K.wood_dark)
    for f in (1.5, 4.0, 6.5):
        W.box((0, CEIL - 0.1, f), (2 * HALF, 0.2, 0.25), K.wood_dark)
    W.box((0, CEIL / 2, -0.2), (2 * HALF + 0.8, CEIL, 0.4), K.wallpaper)
    for s in (-1, 1):
        W.box((0, CEIL - 0.08, DEPTH / 2 + s * DEPTH / 2 * 0), (0.01, 0.01, 0.01), K.wood_dark)
    W.obj(parent=rt)

    B = Part("BackWall")
    B.box((0, CEIL / 2, DEPTH + 0.2), (2 * HALF + 0.8, CEIL, 0.4), K.wallpaper)
    back = B.obj(parent=rt)
    c = Part("cut")
    c.box((WIN_C, (WIN_LOW + WIN_SPRING) / 2, DEPTH + 0.2), (WIN_W, WIN_SPRING - WIN_LOW, 2), K.stone)
    c.cyl((WIN_C, WIN_SPRING, DEPTH + 0.2), WIN_W / 2, 2, K.stone, axis="f", n=32)
    boolean_cut(back, [c.obj()])

    Wd = Part("Window")
    f0 = DEPTH + 0.25
    Wd.box((WIN_C, (WIN_LOW + WIN_SPRING) / 2, f0), (WIN_W, WIN_SPRING - WIN_LOW, 0.02), K.glass_night)
    Wd.cyl((WIN_C, WIN_SPRING, f0), WIN_W / 2, 0.02, K.glass_night, axis="f", n=32)
    for k in range(5):
        x = WIN_C - WIN_W / 2 + WIN_W * k / 4
        top = WIN_SPRING + math.sqrt(max(0, (WIN_W / 2) ** 2 - (x - WIN_C) ** 2))
        Wd.box((x, (WIN_LOW + top) / 2, f0 - 0.04), (0.06 if k % 4 else 0.12, top - WIN_LOW, 0.08), K.wood_dark)
    for y in (WIN_LOW, 1.6, 2.3, WIN_SPRING):
        Wd.box((WIN_C, y, f0 - 0.04), (WIN_W, 0.06 if WIN_LOW < y < WIN_SPRING else 0.12, 0.08), K.wood_dark)
    Wd.torus((WIN_C, WIN_SPRING, f0 - 0.04), WIN_W / 2, 0.06, K.wood_dark, n=32, k=4)
    Wd.box((WIN_C, WIN_LOW - 0.05, DEPTH - 0.1), (WIN_W + 0.4, 0.1, 0.5), K.mahogany)
    Wd.box((WIN_C, WIN_LOW - 0.45, DEPTH - 0.05), (WIN_W + 0.2, 0.8, 0.3), K.wood_dark)
    Wd.rod((WIN_C - WIN_W / 2 - 0.7, CEIL - 0.15, DEPTH - 0.15), (WIN_C + WIN_W / 2 + 0.7, CEIL - 0.15, DEPTH - 0.15), 0.025, K.brass)
    for x, seed in ((WIN_C - WIN_W / 2 - 0.35, 1.0), (WIN_C + WIN_W / 2 + 0.3, 2.0)):
        Wd.sheet((x, CEIL - 0.18, DEPTH - 0.18), 0.75, CEIL - 0.2, K.curtain, seed=seed, wave=0.07, nx=8, ny=14)
    Wd.obj(parent=rt)
    # Город за окном.
    Sk = Part("Skyline")
    for _ in range(45):
        r, f = random.uniform(6, 60), random.uniform(16, 70)
        w, h = random.uniform(3, 7), random.uniform(-6, 2) + f * 0.05
        Sk.box((r, h / 2 - 8, f), (w, h + 16, w), K.building)
        if random.random() < 0.4:
            Sk.cyl((r, h + 1.5, f), w * 0.3, 3.5, K.building, r2=0.0, n=4, yaw=45)
        for _ in range(random.randint(1, 4)):
            Sk.box((r + random.uniform(-w, w) * 0.4, random.uniform(h - 5, h - 0.5), f - w / 2 - 0.05), (0.35, 0.5, 0.05),
                   K.window_lit)
    tr, tf = 25.0, 40.0
    Sk.box((tr, 5, tf), (2.4, 30, 2.4), K.building)
    Sk.cyl((tr, 14.0, tf - 1.25), 0.9, 0.08, K.tower_face, axis="f", n=32)
    Sk.box((tr, 17, tf), (2.0, 2.0, 2.0), K.building)
    Sk.cyl((tr, 20.5, tf), 1.6, 5.0, K.building, r2=0.05, n=4, yaw=45)
    Sk.sphere((47.0, 17.0, 80), 3.0, K.moon, n=20)
    Sk.box((0, 10, 120), (300, 80, 1), K.sky)
    Sk.obj(parent=rt)
    Rn = Part("Rain")
    for _ in range(300):
        Rn.box((random.uniform(WIN_C - 2.5, WIN_C + 2.5), random.uniform(0.3, 5), random.uniform(DEPTH + 0.8, DEPTH + 6)),
               (0.005, random.uniform(0.3, 0.6), 0.005), K.rain, spin=4)
    Rn.obj(parent=rt)


def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    I("EvidenceBoard", (-3.05, 2.2, DEPTH))
    I("Bookshelf", (0.1, 0, DEPTH - 0.21))
    I("Bookshelf", (-HALF + 0.21, 0, 6.2), -90)
    I("GrandfatherClock", (1.95, 0, DEPTH - 0.32))
    I("WallClock", (-1.6, 3.6, DEPTH - 0.02))
    I("CandleSconce", (-1.45, 2.0, DEPTH - 0.02))
    I("CandleSconce", (HALF - 0.02, 2.2, 2.4), 90)
    I("DetectiveDesk", (0.4, 0, 3.4))
    I("ChesterfieldChair", (0.3, 0, 4.6), 180)
    I("Globe", (-3.9, 0, 2.4), 30)
    I("CoatRack", (4.4, 0, 6.0))
    I("OilLamp", (-0.55, 0.815, 3.25))
    I("BookStack", (-0.2, 0.815, 3.05), 8)
    I("BookStack", (-0.75, 0.815, 3.65), -12)
    I("PocketWatch", (-0.15, 0.815, 2.95), 40)
    I("Magnifier", (0.05, 0.815, 3.0), -20)
    I("Papers", (0.55, 0.815, 3.2))
    I("RevolverCase", (1.0, 0.815, 3.45), -8)
    I("Inkwell", (0.5, 0.815, 3.7))
    I("Candle", (1.4, 0.815, 3.55))
    I("TeaCup", (1.5, 0.815, 3.05))
    I("BellJarClock", (WIN_C + 0.9, WIN_LOW, DEPTH - 0.1)).scale = (0.45, 0.45, 0.45)
    I("Candle", (WIN_C - 0.6, WIN_LOW, DEPTH - 0.15))
    I("Candle", (WIN_C - 0.8, WIN_LOW, DEPTH - 0.1))


def build(K):
    extra_materials(K)
    K.sky = material("OF_SkyGlow", "1E2A3A", glow="2E4262", strength=3.0)
    T = {}
    T["DetectiveDesk"] = detective_desk(K)
    T["ChesterfieldChair"] = chesterfield(K)
    T["Globe"] = globe(K)
    T["BookStack"] = book_stack(K)
    T["RevolverCase"] = revolver_case(K)
    T["TeaCup"] = tea_set(K)
    T["Inkwell"] = inkwell(K)
    T["Magnifier"] = magnifier(K)
    T["CoatRack"] = coat_rack(K)
    T["EvidenceBoard"] = corkboard(K)
    T["Bookshelf"] = bookshelf(K)
    T["CandleSconce"] = sconce(K)
    own = list(T)
    T["GrandfatherClock"] = grandfather_clock(K)
    T["WallClock"] = wall_clock(K)
    T["OilLamp"] = oil_lamp(K)
    T["PocketWatch"] = pocket_watch(K)
    T["Papers"] = papers(K)
    T["Candle"] = candle(K)
    T["BellJarClock"] = bell_jar(K)
    rt = root("Office")
    room(K, rt, T)
    furnish(K, rt, T)
    cfg = {
        "world": (0.01, 0.015, 0.028),
        "fog": ((0, 2.25, 4), (2 * HALF, CEIL, DEPTH), 0.012),
        "spots": [((WIN_C + 3, 8, DEPTH + 12), (WIN_C - 1.5, 0.5, 3.5), 9000, (0.55, 0.7, 1.0), 30, 0.6)],
        "areas": [((0, 2.5, 0.4), (0.5, 1.2, 5), 25, (0.7, 0.78, 1.0), 3.0)],
        "warm": 18, "lamp": 45, "big_lamps": ("OilLamp",),
        "exposure": 1.0,
        "shots": [("office_main", (-1.3, 1.55, 0.5), (1.2, 1.6, DEPTH), 22),
                  ("office_board", (0.8, 1.65, 2.0), (-3.0, 2.0, DEPTH), 24),
                  ("office_desk", (1.6, 1.35, 1.9), (0.3, 0.85, 3.4), 30)],
    }
    return rt, T, own, cfg


run(build, "Office")
