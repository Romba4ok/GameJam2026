"""Строит улицу Лондона (локация «Лондон») по образцу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python london_street.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Улица идёт вдоль +f. Мостовая r от -4 до 4, тротуары по бокам, слева лавка часовщика.
Вдали арочный мост через улицу и башня с часами.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

ROAD, WALK_L, WALK_R = 4.0, 7.0, 6.8     # полуширина мостовой, фасады слева и справа
LENGTH = 70.0
BRIDGE_F = 56.0


def extra_materials(K):
    K.cobble = material("LN_Cobble", "26272B", rough=0.22)
    K.cobble2 = material("LN_Cobble2", "302D2B", rough=0.3)
    K.slab = material("LN_Slab", "35332F", rough=0.35)
    K.brick = material("LN_Brick", "3A2A24", rough=0.8)
    K.facade = material("LN_Facade", "2E3036", rough=0.75)
    K.facade2 = material("LN_Facade2", "26282D", rough=0.8)
    K.awning = material("LN_Awning", "6A2A2C", rough=0.7)
    K.awning2 = material("LN_Awning2", "3E1C1F", rough=0.7)
    K.ivy = material("LN_Ivy", "142010", rough=0.6)
    K.banner = material("LN_Banner", "5A1E26", rough=0.85)
    K.paint = material("LN_BlackPaint", "141518", metal=0.2, rough=0.3)
    K.moon = material("LN_Moon", "E8EEF5", glow="E8EEF5", strength=10.0)
    K.window_dark = material("LN_WindowDark", "1A2230", metal=0.6, rough=0.02)
    K.fog = material("LN_FogWall", "7C8CA2", rough=1.0, alpha=0.55)
    K.fog_far = material("LN_FogWallFar", "6E7E96", rough=1.0, alpha=0.3)


# ---------- предметы улицы ----------
def street_lamp(K, name="StreetLamp", arm=False):
    """Фонарный столб, 4.2 м. С arm=True ещё один фонарь на кованом кронштейне."""
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0), (0.26, 0), (0.26, 0.12), (0.2, 0.2), (0.14, 0.45), (0.1, 0.6), (0.12, 0.75), (0.08, 0.85),
                        (0.0, 0.85)], K.paint, n=16)
    P.cyl((0, 2.1, 0), 0.07, 2.6, K.paint, n=12)
    for y in (1.1, 2.4, 3.3):
        P.torus((0, y, 0), 0.085, 0.02, K.paint, axis="u", n=12, k=6)
    P.box((0, 3.25, 0), (0.7, 0.05, 0.05), K.paint)
    for s in (-1, 1):
        P.sphere((s * 0.35, 3.25, 0), 0.04, K.paint, n=8)
    lamp_head(P, K, (0, 3.45, 0))
    marks = [(0, 3.75, 0)]
    if arm:
        P.tube([(0, 2.7, 0), (0.4, 2.85, 0), (0.85, 2.85, 0), (1.15, 2.75, 0)], 0.025, K.paint, k=6)
        P.torus((0.45, 2.62, 0), 0.18, 0.015, K.paint, n=16, k=5)
        P.rod((1.15, 2.75, 0), (1.15, 2.55, 0), 0.01, K.paint)
        lamp_head(P, K, (1.15, 1.95, 0), scale=0.8)
        marks.append((1.15, 2.2, 0))
    P.obj(parent=rt)
    for m in marks:
        light_mark(rt, m)
    return rt


def lamp_head(P, K, b, scale=1.0):
    """Викторианский фонарь: расширяется кверху, четыре стекла."""
    x, y, z = b
    s = scale
    P.cyl((x, y + 0.05 * s, z), 0.09 * s, 0.1 * s, K.paint, n=4, yaw=45)
    P.cyl((x, y + 0.33 * s, z), 0.12 * s, 0.46 * s, K.lamp_glass, r2=0.2 * s, n=4, yaw=45)
    for a in (45, 135, 225, 315):
        ra = rad(a)
        P.rod((x + math.sin(ra) * 0.12 * s, y + 0.1 * s, z + math.cos(ra) * 0.12 * s),
              (x + math.sin(ra) * 0.2 * s, y + 0.56 * s, z + math.cos(ra) * 0.2 * s), 0.012 * s, K.paint, n=5)
    P.cyl((x, y + 0.6 * s, z), 0.26 * s, 0.1 * s, K.paint, n=4, yaw=45)
    P.cyl((x, y + 0.75 * s, z), 0.24 * s, 0.22 * s, K.paint, r2=0.03, n=4, yaw=45)
    P.sphere((x, y + 0.9 * s, z), 0.04 * s, K.paint, n=8)
    P.sphere((x, y + 0.3 * s, z), 0.05 * s, K.flame, n=8, s=(1, 1.6, 1))


def railing(K, name="Railing", L=2.0, H=1.1):
    """Кованая ограда вдоль локальной оси f, длина L."""
    rt = root(name)
    P = Part(name)
    for y in (0.12, H - 0.15):
        P.box((0, y, 0), (0.04, 0.04, L), K.paint)
    n = int(L / 0.13)
    for i in range(n + 1):
        f = -L / 2 + L * i / n
        P.cyl((0, H / 2, f), 0.012, H, K.paint, n=6)
        P.cyl((0, H + 0.06, f), 0.025, 0.12, K.paint, r2=0.0, n=4)
    for f in (-L / 2, L / 2):
        P.box((0, (H + 0.1) / 2, f), (0.08, H + 0.1, 0.08), K.paint)
        P.sphere((0, H + 0.15, f), 0.05, K.paint, n=8)
    P.obj(parent=rt)
    return rt


def crate(K, name="Crate", s=0.7):
    rt = root(name)
    P = Part(name)
    P.box((0, s / 2, 0), (s, s, s), K.wood)
    for a in (-1, 1):
        for b in (-1, 1):
            P.box((a * s / 2, s / 2, b * s / 2), (0.06, s + 0.01, 0.06), K.wood_dark)
    for side in (-1, 1):
        P.box((0, s / 2, side * (s / 2 + 0.01)), (s * 1.3, 0.07, 0.02), K.wood_dark, spin=45 * side)
        P.box((side * (s / 2 + 0.01), s / 2, 0), (0.02, 0.07, s * 1.3), K.wood_dark, tilt=45 * side)
    P.obj(parent=rt)
    return rt


def barrel(K, name="Barrel"):
    rt = root(name)
    P = Part(name)
    prof = [(0.0, 0), (0.27, 0), (0.32, 0.2), (0.34, 0.45), (0.32, 0.7), (0.27, 0.9), (0.0, 0.9)]
    P.lathe((0, 0, 0), prof, K.wood, n=20)
    for y, r in ((0.08, 0.285), (0.3, 0.335), (0.6, 0.335), (0.82, 0.285)):
        P.torus((0, y, 0), r, 0.015, K.iron, axis="u", n=24, k=5)
    P.obj(parent=rt)
    return rt


def carriage(K, name="Carriage"):
    """Закрытый экипаж без лошади, передом в +f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 1.65, 0), (1.5, 1.4, 2.2), K.paint)
    P.box((0, 2.4, 0), (1.65, 0.1, 2.4), K.paint)
    P.box((0, 2.5, 0), (1.3, 0.08, 1.8), K.paint)
    for s in (-1, 1):
        P.box((s * 0.76, 1.85, -0.35), (0.02, 0.6, 0.6), K.lamp_glass)
        P.box((s * 0.76, 1.85, 0.45), (0.02, 0.6, 0.5), K.window_dark)
        P.box((s * 0.77, 1.5, 0), (0.02, 0.05, 2.0), K.brass)
        P.cyl((s * 0.85, 2.2, 1.0), 0.07, 0.25, K.lamp_glass, n=6)
    P.box((0, 0.95, 0), (1.2, 0.1, 2.4), K.paint)
    P.box((0, 2.0, 1.35), (1.4, 0.12, 0.5), K.leather)
    for f, R in ((-0.85, 0.72), (0.95, 0.55)):
        for s in (-1, 1):
            P.torus((s * 0.85, R, f), R, 0.035, K.paint, axis="r", n=28, k=6)
            P.cyl((s * 0.85, R, f), 0.09, 0.14, K.brass, axis="r", n=12)
            for k in range(12):
                a = rad(30 * k)
                P.rod((s * 0.85, R, f), (s * 0.85, R + math.cos(a) * R, f + math.sin(a) * R), 0.012, K.paint, n=4)
    for s in (-1, 1):
        P.rod((s * 0.5, 0.95, 1.2), (s * 0.55, 1.0, 3.6), 0.03, K.wood_dark, n=6)
    P.obj(parent=rt)
    light_mark(rt, (0.85, 2.2, 1.0))
    light_mark(rt, (0, 1.8, -0.2), "Warm")
    return rt


def banner(K, name="Banner"):
    """Флаг на кронштейне: крепление к стене в начале координат, кронштейн уходит в -r."""
    rt = root(name)
    P = Part(name)
    P.tube([(0, 0, 0), (-0.6, 0.05, 0), (-1.3, 0, 0)], 0.03, K.paint, k=6)
    P.tube([(0, -0.6, 0), (-0.5, -0.2, 0), (-0.9, 0, 0)], 0.02, K.paint, k=6)
    P.torus((-0.55, -0.05, 0), 0.18, 0.012, K.paint, n=16, k=5)
    P.rod((-1.15, -0.1, 0), (-0.25, -0.1, 0), 0.02, K.brass)
    P.sheet((-0.7, -0.12, 0), 0.8, 2.0, K.banner, seed=3.0, wave=0.04, notch=0.12)
    P.torus((-0.7, -0.8, -0.02), 0.2, 0.02, K.brass, n=24, k=6)
    P.gear((-0.7, -0.8, -0.02), 0.13, 10, 0.015, K.brass)
    P.obj(parent=rt)
    return rt


def newspapers(K, name="Newspapers"):
    rt = root(name)
    P = Part(name)
    for i in range(3):
        P.box((random.uniform(-0.3, 0.3), 0.003 + 0.002 * i, random.uniform(-0.2, 0.2)), (0.42, 0.003, 0.3), K.paper,
              yaw=random.uniform(-50, 50))
        P.box((random.uniform(-0.3, 0.3), 0.006 + 0.002 * i, random.uniform(-0.2, 0.2)), (0.14, 0.001, 0.09), K.ink,
              yaw=random.uniform(-50, 50))
    P.obj(parent=rt)
    return rt


# ---------- улица ----------
def ground(K, rt):
    G = Part("Road")
    f, row = BACK_COBBLE, 0
    while f < 34:
        r = -ROAD + (0.17 if row % 2 else 0.0)
        while r < ROAD - 0.05:
            w = random.uniform(0.28, 0.38)
            G.box((r + w / 2, -0.03 + random.uniform(-0.012, 0.012), f + 0.12), (w - 0.03, 0.1, 0.21),
                  random.choice((K.cobble, K.cobble, K.cobble2)), yaw=random.uniform(-3, 3))
            r += w
        f += 0.24
        row += 1
    G.box((0, -0.05, (34 + LENGTH + 60) / 2), (2 * ROAD, 0.1, LENGTH + 26), K.cobble)
    G.box((0, -0.12, LENGTH / 2), (2 * ROAD + 0.2, 0.1, LENGTH + 120), K.stone_dark)
    G.box((0, -0.05, (BACK + BACK_COBBLE) / 2), (2 * ROAD, 0.1, BACK_COBBLE - BACK), K.cobble)
    # Рельсы конки: изгибаются от правого края к середине.
    pts = [(1.6 + 1.6 * math.sin(f / 16.0) - f * 0.02, 0.02, float(f)) for f in range(int(BACK), int(LENGTH) + 1, 1)]
    for off in (-0.72, 0.72):
        G.tube([(r + off, u, f) for r, u, f in pts], 0.012, K.brass, k=4, w=0.035)
    G.obj(parent=rt)

    W = Part("Sidewalks")
    for a, b in ((-WALK_L, -ROAD), (ROAD, WALK_R)):
        f = BACK
        while f < LENGTH + 50:
            r = a
            while r < b - 0.01:
                w = min(0.9, b - r)
                W.box((r + w / 2, 0.08 + random.uniform(-0.01, 0.01), f + 0.45), (w - 0.02, 0.16, 0.88), K.slab,
                      yaw=random.uniform(-0.6, 0.6))
                r += w
            f += 0.9
        edge = -ROAD - 0.09 if a < 0 else ROAD + 0.09
        W.box((edge, 0.08, (LENGTH + 50 + BACK) / 2), (0.2, 0.18, LENGTH + 50 - BACK), K.stone)
    W.obj(parent=rt)

    Pd = Part("Puddles")
    for _ in range(30):
        Pd.puddle((random.uniform(-3.6, 3.6), 0.036, random.uniform(BACK_COBBLE, 40)), random.uniform(0.3, 1.0), K,
                  stretch=random.uniform(0.6, 2.2), yaw=random.uniform(0, 180), ripples=random.randint(1, 3))
    Pd.obj(parent=rt)


def building(P, K, side, f0, f1, h, mat, lit=0.4, arched=False, shop=False):
    """Фасад вдоль улицы. side=-1 слева (лицо в +r), +1 справа (лицо в -r)."""
    face = -WALK_L if side < 0 else WALK_R
    depth = 7.0
    c = face + side * depth / 2
    P.box((c, h / 2, (f0 + f1) / 2), (depth, h, f1 - f0 - 0.05), mat)
    out = face - side * 0.02
    P.box((face - side * 0.12, 0.4, (f0 + f1) / 2), (0.25, 0.8, f1 - f0), K.stone_dark)
    floors = [y for y in (4.4, 8.0, 11.4, 14.6) if y < h - 2.5]
    for y in floors:
        P.box((face - side * 0.1, y - 0.25, (f0 + f1) / 2), (0.22, 0.16, f1 - f0), K.stone_dark)
    P.box((face - side * 0.18, h - 0.2, (f0 + f1) / 2), (0.4, 0.4, f1 - f0 + 0.2), K.stone_dark)
    n = max(2, int((f1 - f0) / 3.2))
    for y in [0.9] + floors:
        if y < 1 and shop:
            continue
        for i in range(n):
            f = f0 + (f1 - f0) * (i + 0.5) / n
            wh = 2.4 if y < 1 else 2.0
            glass = K.window_lit if random.random() < lit else K.window_dark
            P.box((out, y + 0.3 + wh / 2, f), (0.05, wh, 1.15), glass)
            if arched or y < 1:
                P.cyl((out, y + 0.3 + wh, f), 0.575, 0.05, glass, axis="r", n=16)
                P.torus((out - side * 0.03, y + 0.3 + wh, f), 0.6, 0.06, K.stone_dark, axis="r", n=16, k=4)
            for x in (-0.62, 0.62):
                P.box((out - side * 0.03, y + 0.3 + wh / 2, f + x), (0.1, wh + 0.1, 0.1), K.stone_dark)
            P.box((out - side * 0.03, y + 0.3 + wh / 2, f), (0.05, wh, 0.04), K.paint)
            P.box((out - side * 0.03, y + 0.3 + wh * 0.6, f), (0.05, 0.04, 1.15), K.paint)
            P.box((out - side * 0.12, y + 0.24, f), (0.22, 0.1, 1.45), K.stone_dark)
    for k in range(random.randint(1, 3)):
        f = random.uniform(f0 + 1, f1 - 1)
        P.box((c + side * random.uniform(-1, 2), h + 1.2, f), (1.0, 2.4, 0.8), K.brick)
        for j in range(3):
            P.cyl((c + side * random.uniform(-1, 2), h + 2.6, f - 0.25 + 0.25 * j), 0.1, 0.5, K.brick, n=8)
    if random.random() < 0.6:
        P.cyl((c, h + 2.0, (f0 + f1) / 2), (f1 - f0) * 0.5, 4.0, mat, r2=0.0, n=4, yaw=45, s=(depth / (f1 - f0), 1, 1))


def facades(K, rt):
    L = Part("FacadesLeft")
    building(L, K, -1, BACK, -26, 16, K.facade2)
    building(L, K, -1, -26, -13, 14, K.facade, arched=True)
    building(L, K, -1, -13, 0, 17, K.facade2, lit=0.3)
    building(L, K, -1, 0, 12, 15, K.facade, shop=True)
    building(L, K, -1, 12, 26, 17, K.facade2)
    building(L, K, -1, 26, 40, 14, K.facade)
    building(L, K, -1, 40, 62, 18, K.facade2, arched=True)
    building(L, K, -1, 62, 90, 16, K.facade)
    left = L.obj(parent=rt)
    cut = Part("cut")
    cut.box((-WALK_L - 1.2, 2.0, 6.0), (2.6, 2.9, 7.4), K.stone)
    boolean_cut(left, [cut.obj()])
    R = Part("FacadesRight")
    building(R, K, 1, BACK, -30, 17, K.facade)
    building(R, K, 1, -30, -17, 15, K.facade2, lit=0.3, arched=True)
    building(R, K, 1, -17, -4, 18, K.facade, lit=0.5)
    building(R, K, 1, -4, 9, 15, K.facade2, lit=0.6, arched=True)
    building(R, K, 1, 9, 24, 18, K.facade, lit=0.5, arched=True)
    building(R, K, 1, 24, 44, 16, K.facade2, lit=0.4)
    building(R, K, 1, 44, 62, 19, K.facade, lit=0.4, arched=True)
    building(R, K, 1, 62, 90, 15, K.facade2)
    R.obj(parent=rt)


def shop(K, rt, T):
    """Витрина лавки часовщика слева: стекло, рамы, навес, вывеска и товар внутри."""
    S = Part("ClockShop")
    fw = -WALK_L + 0.05
    S.box((fw, 0.55, 6.0), (0.3, 0.3, 7.4), K.mahogany)
    S.box((fw, 3.5, 6.0), (0.3, 0.22, 7.6), K.mahogany)
    for f in (2.3, 4.15, 6.0, 7.85, 9.7):
        S.box((fw, 2.0, f), (0.16, 3.0, 0.14), K.mahogany)
    S.box((fw, 2.6, 6.0), (0.1, 0.06, 7.4), K.mahogany)
    S.box((fw - 0.05, 2.05, 6.0), (0.02, 2.9, 7.4), K.glass)
    S.box((fw, 4.1, 6.0), (0.15, 0.6, 5.0), K.wood_dark)
    S.text("CLOCKS  &  WATCHES", (-WALK_L + 0.16, 4.1, 6.0), 0.36, K.brass, depth=0.02, spin=0)
    # Товар: полки, механизм, часы, глобус.
    S.box((-WALK_L - 1.3, 0.62, 6.0), (1.6, 0.06, 7.0), K.wood_dark)
    S.box((-WALK_L - 2.45, 2.0, 6.0), (0.1, 3.0, 7.4), K.wood_dark)
    for y in (1.6, 2.4):
        S.box((-WALK_L - 2.2, y, 6.0), (0.45, 0.04, 7.0), K.wood_dark)
    S.gear((-WALK_L - 2.3, 2.1, 4.6), 1.0, 18, 0.06, K.brass, axis="r")
    S.gear((-WALK_L - 2.25, 1.4, 5.9), 0.55, 12, 0.05, K.bronze, axis="r")
    S.sphere((-WALK_L - 1.3, 1.1, 3.3), 0.3, K.brass, n=16)
    S.torus((-WALK_L - 1.3, 1.1, 3.3), 0.36, 0.015, K.brass, axis="u", n=24, k=5, tilt=23)
    S.cyl((-WALK_L - 1.3, 0.75, 3.3), 0.04, 0.3, K.brass, n=8)
    for f in (7.2, 8.0, 8.8, 9.5):
        S.lathe((-WALK_L - 2.2, 2.42, f), [(0.0, 0), (0.05, 0), (0.05, 0.12), (0.02, 0.18), (0.0, 0.18)],
                random.choice((K.bottle, K.bottle2)), n=10)
        S.lathe((-WALK_L - 2.2, 1.62, f), [(0.0, 0), (0.06, 0), (0.06, 0.1), (0.0, 0.1)], K.brass, n=10)
    shop_obj = S.obj(parent=rt)
    for f in (3.3, 6.0, 8.8):
        light_mark(rt, (-WALK_L - 1.2, 2.9, f))
    instance(T["WallClock"], rt, (-WALK_L - 2.38, 2.6, 6.8), -90)
    instance(T["PocketWatch_Hanging"], rt, (-WALK_L - 0.6, 2.3, 7.4), 90)
    # Навес в полоску с фестонами.
    A = Part("Awning")
    n = 16
    for i in range(n):
        f0 = 2.0 + 8.0 * i / n
        A.box((-WALK_L + 0.9, 3.45, f0 + 0.25), (2.0, 0.03, 0.5), K.awning if i % 2 else K.awning2)
    for i in range(n):
        f0 = 2.0 + 8.0 * (i + 0.5) / n
        A.cyl((-WALK_L + 1.88, 3.0, f0), 0.17, 0.02, K.awning if i % 2 else K.awning2, axis="r", n=12)
    A.tube([(-WALK_L, 3.8, 1.9), (-WALK_L + 1.9, 3.1, 1.9)], 0.02, K.paint, k=6)
    A.tube([(-WALK_L, 3.8, 10.1), (-WALK_L + 1.9, 3.1, 10.1)], 0.02, K.paint, k=6)
    aw = A.obj(parent=rt)
    # Наклон полотна: опускаем внешний край.
    for v in aw.data.vertices:
        r = -v.co.x
        if r > -WALK_L + 0.05 and v.co.z > 3.2 and v.co.z < 3.5:
            v.co.z += 0.35 - 0.37 * (r + WALK_L)
    # Плющ над витриной и по углу дома.
    I = Part("Ivy")
    for _ in range(700):
        if random.random() < 0.55:
            p = (-WALK_L + 0.06, random.uniform(3.6, 7.5), random.uniform(0.2, 3.5))
        else:
            p = (-WALK_L + 0.06, random.uniform(4.2, 5.5), random.uniform(1, 11))
        I.sphere(p, random.uniform(0.04, 0.08), K.ivy, n=6, s=(0.3, 1, 1.4))
    I.obj(parent=rt)
    return shop_obj


def pocket_watch_hanging(K, name="PocketWatch_Hanging"):
    rt = root(name)
    P = Part(name)
    P.rod((0, 0.4, 0), (0, 0.1, 0), 0.004, K.brass)
    P.cyl((0, 0, 0), 0.12, 0.04, K.brass, axis="f", n=24)
    P.obj(parent=rt)
    dial_part = Part(name + "_Dial")
    dial(dial_part, (0, 0, -0.022), 0.1, K)
    dial_part.obj(parent=rt)
    return rt


def bridge(K, rt):
    B = Part("Bridge")
    B.box((0, 6.0, BRIDGE_F), (26, 3.0, 3.0), K.facade)
    deck = B.obj(parent=rt)
    c = Part("cut")
    c.cyl((0, -1.2, BRIDGE_F), 8.4, 6.0, K.stone, axis="f", n=48)
    boolean_cut(deck, [c.obj()])
    D = Part("BridgeDetail")
    for s in (-1, 1):
        D.box((s * 8.6, 3.75, BRIDGE_F), (1.8, 7.5, 3.4), K.facade2)
        D.box((s * 8.6, 7.7, BRIDGE_F), (2.1, 0.3, 3.7), K.stone_dark)
    D.box((0, 7.55, BRIDGE_F), (26.2, 0.2, 3.2), K.stone_dark)
    for f in (BRIDGE_F - 1.45, BRIDGE_F + 1.45):
        n = 80
        D.box((0, 8.7, f), (26, 0.06, 0.06), K.paint)
        D.box((0, 7.85, f), (26, 0.05, 0.05), K.paint)
        for i in range(n + 1):
            D.cyl((-13 + 26 * i / n, 8.27, f), 0.012, 0.85, K.paint, n=5)
    arc = [(8.25 * math.cos(rad(a)), -1.2 + 8.25 * math.sin(rad(a)), BRIDGE_F - 1.52) for a in range(20, 161, 5)]
    D.tube(arc, 0.18, K.stone_dark, k=4, w=0.12)
    D.obj(parent=rt)
    for r in (-10, -4, 4, 10):
        instance(TEMPLATES["StreetLamp"], rt, (r, 7.65, BRIDGE_F - 1.3))


def skyline(K, rt):
    Sk = Part("Skyline")
    for _ in range(40):
        r = random.choice((-1, 1)) * random.uniform(9, 40)
        f = random.uniform(62, 160)
        w, d, h = random.uniform(5, 12), random.uniform(5, 10), random.uniform(14, 28)
        Sk.box((r, h / 2 - 2, f), (w, h, d), K.building)
        if random.random() < 0.5:
            Sk.cyl((r, h + 3, f), w * 0.25, 7, K.building, r2=0.0, n=4, yaw=45)
        for _ in range(random.randint(2, 8)):
            Sk.box((r - math.copysign(w / 2 + 0.05, r), random.uniform(3, h - 2), f + random.uniform(-d, d) * 0.4),
                   (0.05, 0.9, 0.6), K.window_lit)
    # Башня с часами за мостом.
    tr, tf = 5.0, 128.0
    Sk.box((tr, 19, tf), (8, 42, 8), K.building)
    Sk.box((tr, 41, tf), (9.2, 1.2, 9.2), K.building)
    for s in (-1, 1):
        for t in (-1, 1):
            Sk.cyl((tr + s * 4.2, 44, tf + t * 4.2), 0.6, 7, K.building, r2=0.0, n=4, yaw=45)
    Sk.cyl((tr, 35.2, tf - 4.05), 2.6, 0.1, K.tower_face, axis="f", n=40)
    Sk.torus((tr, 35.2, tf - 4.1), 2.65, 0.2, K.building, n=40, k=6)
    for k in range(12):
        a = rad(30 * k)
        Sk.box((tr + math.sin(a) * 2.2, 35.2 + math.cos(a) * 2.2, tf - 4.15), (0.15, 0.45, 0.04), K.building, spin=30 * k)
    Sk.box((tr - 0.4, 35.2 + 0.5, tf - 4.17), (0.12, 1.3, 0.04), K.building, spin=-25)
    Sk.box((tr + 0.8, 35.2 + 0.4, tf - 4.17), (0.1, 1.9, 0.04), K.building, spin=60)
    Sk.box((tr, 46, tf), (7, 9, 7), K.building)
    for x in (-2, 0, 2):
        Sk.box((tr + x, 46, tf - 3.52), (1.0, 4.0, 0.05), K.window_lit)
    Sk.cyl((tr, 58, tf), 5.0, 16, K.building, r2=0.2, n=4, yaw=45)
    Sk.cyl((tr, 67, tf), 0.12, 3, K.iron, n=6)
    # Готические шпили за башней.
    for _ in range(14):
        r, f = random.uniform(-30, 30), random.uniform(130, 200)
        h = random.uniform(20, 45)
        Sk.box((r, h / 2 - 2, f), (4, h, 4), K.building)
        Sk.cyl((r, h + 5, f), 2.4, 12, K.building, r2=0.0, n=4, yaw=45)
    Sk.box((0, 40, 320), (700, 140, 1), K.sky)
    Sk.sphere((24, 62, 300), 9.0, K.moon, n=24)
    Sk.obj(parent=rt)
    Rn = Part("Rain")
    for _ in range(1100):
        Rn.box((random.uniform(-9, 9), random.uniform(0.2, 16), random.uniform(1.5, 50)), (0.006, random.uniform(0.5, 1.1), 0.006),
               K.rain, spin=5)
    Rn.obj(parent=rt)


def barricade(K, rt, T):
    """Улица перекрыта сразу за началом уровня: полицейские козлы через мостовую, фонарь, табличка,
    ящики и бочки на тротуарах. Это видимая причина, почему туда нельзя пройти (стена игры на f=-0.2)."""
    B = Part("Barricade")
    f = -0.9
    for r0, r1 in ((-ROAD + 0.2, -0.3), (0.3, ROAD - 0.2)):
        w = r1 - r0
        c = (r0 + r1) / 2
        for y in (0.55, 0.95):
            for k in range(6):  # полосы чёрно-белые, как у полицейских ограждений
                seg = w / 6
                B.box((r0 + seg * (k + 0.5), y, f), (seg, 0.14, 0.05), K.paint if k % 2 else K.wax, yaw=0)
        for x in (r0 + 0.15, r1 - 0.15):
            for t in (-1, 1):
                B.box((x, 0.5, f + t * 0.22), (0.07, 1.1, 0.07), K.wood_dark, tilt=t * 22)
    B.box((0, 1.05, f), (0.12, 2.1, 0.12), K.wood_dark)
    B.box((0, 1.75, f + 0.08), (1.5, 0.42, 0.04), K.wood)
    B.box((0, 2.12, f), (0.16, 0.04, 0.16), K.paint)
    B.cyl((0, 2.26, f), 0.07, 0.22, K.lamp_glass, n=10)
    B.cyl((0, 2.4, f), 0.09, 0.06, K.paint, r2=0.02, n=10)
    B.obj(parent=rt)
    # Надпись смотрит к игроку (+f): text() ставит её лицом в -f, поэтому разворачиваем объект.
    Tx = Part("Barricade_Sign")
    Tx.text("ROAD  CLOSED", (0, 1.73, f + 0.105), 0.17, K.paint, depth=0.01, spin=0)
    bpy.context.view_layer.update()
    sign = Tx.obj(pivot=(0, 1.73, f + 0.105), parent=rt)
    sign.rotation_euler.z += math.pi
    light_mark(rt, (0, 2.26, f + 0.2))
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    I("Crate", (-WALK_L + 0.8, 0.16, -1.1), 12)
    I("Crate", (-WALK_L + 1.9, 0.16, -1.0), -7)
    I("CrateSmall", (-WALK_L + 1.2, 1.16, -1.1), 30)
    I("Barrel", (-ROAD - 0.6, 0.16, -1.0))
    I("Barrel", (ROAD + 0.7, 0.16, -1.0))
    I("Crate", (WALK_R - 1.0, 0.16, -1.1), 4)
    I("CrateSmall", (WALK_R - 2.0, 0.16, -0.9), -20)
    for f in (-8.0, -22.0, -36.0):
        I("StreetLamp", (-ROAD - 0.5, 0.16, f))
    for f in (-15.0, -29.0):
        I("StreetLamp", (ROAD + 0.5, 0.16, f))


def fog(K, rt):
    """Стены тумана за концами улицы, где модель обрывается. Несколько слоёв подряд: чем дальше, тем гуще.
    Карточки высотой FOG_H, текстура T_FogWall: густо внизу, к верху тает, по ширине клочьями.
    Всё стоит за невидимыми стенами игры (начало улицы f=-0.2, конец f=45.4), игроку не мешает.
    За началом улица продолжается (BACK), туман прячет её конец вдали."""
    F = Part("FogWall")
    for i, f in enumerate((-16.0, -20.0, -24.0, -29.0, -34.0, -40.0, -46.0)):
        w = 30 + i * 4
        F.box((random.uniform(-1.5, 1.5), FOG_H / 2, f), (w, FOG_H, 0.01), K.fog)
    for f in (47.0, 51.0, 56.0):
        F.box((random.uniform(-1.5, 1.5), FOG_H / 2, f), (34, FOG_H, 0.01), K.fog_far)
    F.obj(parent=rt)


FOG_H = 14.0
BACK = -50.0          # докуда улица продолжается за началом уровня (туда не пройти)
BACK_COBBLE = -14.0   # до сюда мостовая из отдельных камней, дальше гладкой плитой под туманом
TEMPLATES = {}


def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    I("StreetLampArm", (-ROAD - 0.6, 0.16, 11.0), 180)
    for f in (24, 38, 50):
        I("StreetLamp", (-ROAD - 0.5, 0.16, f))
    for f in (17, 33, 47, 63):
        I("StreetLamp", (ROAD + 0.5, 0.16, f))
    for f in (14, 16, 18, 20, 22):
        I("Railing", (-WALK_L + 0.5, 0.16, f))
    for f in (30, 32, 34, 36, 38, 40, 42, 44):
        I("Railing", (WALK_R - 0.6, 0.16, f))
    I("Barrel", (-WALK_L + 0.5, 0.16, 1.3))
    I("Crate", (-WALK_L + 0.7, 0.16, 0.2), 10)
    I("Crate", (-WALK_L + 0.6, 0.16, 11.2), -8)
    I("CrateSmall", (-WALK_L + 1.3, 0.16, 12.0), 25)
    I("Carriage", (2.6, 0, 40.0))
    I("Banner", (WALK_R, 6.0, 8.0))
    I("Banner", (WALK_R, 6.5, 30.0))
    for p in ((-5.4, 0.16, 2.0), (-2.6, 0.02, 6.5), (-1.0, 0.02, 2.5), (-4.6, 0.16, 8.0), (1.0, 0.02, 14.0)):
        I("Newspapers", p, random.uniform(0, 180))


def build(K):
    extra_materials(K)
    K.sky = material("LN_SkyGlow", "1E2A3A", glow="263650", strength=1.6)
    T = TEMPLATES
    T["StreetLamp"] = street_lamp(K)
    T["StreetLampArm"] = street_lamp(K, "StreetLampArm", arm=True)
    T["Railing"] = railing(K)
    T["Crate"] = crate(K)
    T["CrateSmall"] = crate(K, "CrateSmall", 0.5)
    T["Barrel"] = barrel(K)
    T["Carriage"] = carriage(K)
    T["Banner"] = banner(K)
    T["Newspapers"] = newspapers(K)
    T["WallClock"] = wall_clock(K)
    T["PocketWatch_Hanging"] = pocket_watch_hanging(K)
    rt = root("London")
    ground(K, rt)
    facades(K, rt)
    shop(K, rt, T)
    bridge(K, rt)
    skyline(K, rt)
    fog(K, rt)
    barricade(K, rt, T)
    furnish(K, rt, T)
    cfg = {
        "world": (0.01, 0.015, 0.028),
        "fog": ((0, 9, 45), (30, 20, 95), 0.011),
        "spots": [((20, 60, 150), (0, 0, 30), 300000, (0.55, 0.68, 1.0), 25, 4.0)],
        "areas": [((0, 4, -3), (0, 2, 20), 150, (0.7, 0.78, 1.0), 8.0)],
        "warm": 60, "lamp": 120, "big_lamps": ("StreetLamp", "Carriage"),
        "exposure": 0.55,
        "shots": [("london_main", (-1.2, 1.7, -2.0), (2.0, 7.0, 60), 20),
                  ("london_shop", (2.5, 1.7, 1.0), (-7.5, 2.2, 7.5), 24),
                  ("london_back", (1.0, 1.8, 52.0), (-2.0, 3.0, 5.0), 22)],
    }
    own = ["StreetLamp", "StreetLampArm", "Railing", "Crate", "CrateSmall", "Barrel", "Carriage", "Banner", "Newspapers"]
    return rt, T, own, cfg


run(build, "London")
