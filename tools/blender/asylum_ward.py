"""Строит палату лечебницы (локация «Лечебница») по образцу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python asylum_ward.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Длинный зал: r от -7 до 7, f от 0 до 40, стеклянный свод на железных рёбрах.
Слева койки и ширмы, справа кафель, двери палат и фонари.
В дальней стене решётчатые ворота, над ними часы с шестернями.
Под сводом висит кованый циферблат: луна через него рисует тень часов на полу.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

HALF, LENGTH, WALL_H = 7.0, 40.0, 7.0
GATE_W, GATE_H = 4.4, 5.4
CLOCK_U = 9.6


def extra_materials(K):
    K.tile = material("AS_FloorTile", "3A3F44", rough=0.18)
    K.tile2 = material("AS_FloorTile2", "2C3034", rough=0.22)
    K.tile_green = material("AS_WallTile", "4C6A5E", rough=0.3)
    K.tile_green2 = material("AS_WallTile2", "3E584E", rough=0.35)
    K.plaster = material("AS_Plaster", "6E6A62", rough=0.9)
    K.plaster_dark = material("AS_PlasterDark", "3A3934", rough=0.95)
    K.enamel = material("AS_Enamel", "8C8E8A", metal=0.3, rough=0.5)
    K.blood = material("AS_Stain", "4A0E10", rough=0.4)
    K.sheet = material("AS_Sheet", "A8A498", rough=0.95)
    K.door_lit = material("AS_DoorWindow", "FFB066", metal=0.2, rough=0.03, glow="FFB066", strength=4.0)


# ---------- предметы ----------
def bed(K, name="HospitalBed"):
    """Железная койка: изголовье в +f, длина 2 м вдоль f."""
    rt = root(name)
    P = Part(name)
    W, L = 0.95, 2.0
    for s in (-1, 1):
        P.tube([(s * W / 2, 0.08, -L / 2), (s * W / 2, 0.08, L / 2)], 0.018, K.enamel, k=6)
        P.tube([(s * W / 2, 0.5, -L / 2), (s * W / 2, 0.5, L / 2)], 0.02, K.enamel, k=6)
        P.tube([(s * W / 2, 0.0, L / 2), (s * W / 2, 1.15, L / 2)], 0.025, K.enamel, k=6)
        P.tube([(s * W / 2, 0.0, -L / 2), (s * W / 2, 0.85, -L / 2)], 0.025, K.enamel, k=6)
        for f in (-L / 2, L / 2):
            P.sphere((s * W / 2, 0.02, f), 0.04, K.iron, n=8)
    head = [(W / 2 * math.cos(rad(a)), 1.0 + 0.15 * math.sin(rad(a)), L / 2) for a in range(0, 181, 15)]
    P.tube(head, 0.02, K.enamel, k=6)
    P.tube([(-W / 2, 0.8, -L / 2), (W / 2, 0.8, -L / 2)], 0.02, K.enamel, k=6)
    for i in range(7):
        x = -W / 2 + W * (i + 1) / 8
        P.rod((x, 0.5, L / 2), (x, 1.05 + 0.15 * math.sqrt(max(0, 1 - (2 * x / W) ** 2)), L / 2), 0.01, K.enamel, n=5)
        P.rod((x, 0.5, -L / 2), (x, 0.8, -L / 2), 0.01, K.enamel, n=5)
    for i in range(10):
        f = -L / 2 + L * (i + 0.5) / 10
        P.box((0, 0.48, f), (W - 0.04, 0.01, 0.03), K.iron)
    P.box((0, 0.58, 0), (W - 0.08, 0.14, L - 0.1), K.cloth)
    P.sphere((0, 0.7, L / 2 - 0.3), 0.3, K.sheet, n=12, s=(1.2, 0.3, 0.6))
    P.drape((0, 0.68, -0.15), (W + 0.05, 0.16, L * 0.7), K.sheet, seed=random.uniform(0, 9))
    if random.random() < 0.5:
        P.sphere((random.uniform(-0.2, 0.2), 0.79, random.uniform(-0.5, 0.3)), 0.12, K.blood, n=8, s=(1.4, 0.05, 1))
    P.obj(parent=rt)
    return rt


def screen(K, name="FoldingScreen"):
    """Ширма из трёх створок, лицом в -f."""
    rt = root(name)
    P = Part(name)
    for i, (x, yaw) in enumerate(((-0.62, 20), (0, 0), (0.62, -20))):
        fx = x * math.cos(rad(yaw))
        fz = abs(x) * 0.3
        for dx in (-0.29, 0.29):
            P.rod((fx + dx, 0, fz), (fx + dx, 1.85, fz), 0.015, K.enamel, n=6)
        P.rod((fx - 0.29, 1.8, fz), (fx + 0.29, 1.8, fz), 0.012, K.enamel, n=6)
        P.rod((fx - 0.29, 0.25, fz), (fx + 0.29, 0.25, fz), 0.012, K.enamel, n=6)
        P.sheet((fx, 1.78, fz), 0.56, 1.5, K.sheet, seed=i * 2.3, wave=0.02, tatter=0.08, nx=6, ny=10, yaw=yaw)
        if i == 1:
            P.sphere((fx + 0.1, 1.0, fz - 0.01), 0.12, K.blood, n=8, s=(1.3, 1.8, 0.05))
    P.obj(parent=rt)
    return rt


def iv_stand(K, name="IVStand"):
    rt = root(name)
    P = Part(name)
    for k in range(5):
        a = rad(72 * k)
        P.rod((0, 0.08, 0), (math.sin(a) * 0.3, 0.02, math.cos(a) * 0.3), 0.012, K.enamel, n=5)
        P.sphere((math.sin(a) * 0.3, 0.02, math.cos(a) * 0.3), 0.025, K.iron, n=6)
    P.rod((0, 0.05, 0), (0, 2.0, 0), 0.014, K.enamel, n=6)
    P.tube([(-0.25, 1.95, 0), (-0.2, 2.0, 0), (0.2, 2.0, 0), (0.25, 1.95, 0)], 0.008, K.enamel, k=5)
    P.lathe((-0.22, 1.55, 0), [(0.0, 0.0), (0.012, 0.0), (0.05, 0.08), (0.055, 0.3), (0.02, 0.36), (0.0, 0.36)], K.glass, n=12)
    P.tube([(-0.22, 1.55, 0), (-0.25, 1.1, 0.05), (-0.15, 0.6, 0.2)], 0.004, K.glass, k=4)
    P.obj(parent=rt)
    return rt


def trolley(K, name="Trolley"):
    rt = root(name)
    P = Part(name)
    W, D = 0.9, 0.5
    for y in (0.3, 0.85):
        P.box((0, y, 0), (W, 0.02, D), K.enamel)
        P.tube([(-W / 2, y + 0.04, -D / 2), (W / 2, y + 0.04, -D / 2), (W / 2, y + 0.04, D / 2), (-W / 2, y + 0.04, D / 2),
                (-W / 2, y + 0.04, -D / 2)], 0.008, K.enamel, k=5)
    for x in (-W / 2, W / 2):
        for z in (-D / 2, D / 2):
            P.rod((x, 0.06, z), (x, 0.9, z), 0.012, K.enamel, n=6)
            P.torus((x, 0.04, z), 0.035, 0.012, K.iron, axis="r", n=10, k=5)
    for x, h in ((-0.3, 0.22), (-0.18, 0.26), (-0.06, 0.17)):
        P.lathe((x, 0.86, 0.1), [(0.0, 0), (0.04, 0), (0.04, h * 0.65), (0.015, h * 0.8), (0.015, h), (0.0, h)], K.bottle2, n=10)
    P.box((0.2, 0.875, 0.0), (0.4, 0.02, 0.28), K.iron)
    for i in range(5):
        P.rod((0.05, 0.89, -0.1 + 0.05 * i), (0.35, 0.89, -0.08 + 0.05 * i), 0.005, K.brass if i % 2 else K.iron, n=5)
    P.sphere((0.1, 0.885, 0.1), 0.06, K.blood, n=8, s=(1.5, 0.05, 1))
    P.obj(parent=rt)
    return rt


def wheelchair(K, name="Wheelchair"):
    """Старое кресло-коляска, передом в -f."""
    rt = root(name)
    P = Part(name)
    for s in (-1, 1):
        x = s * 0.32
        P.torus((x, 0.33, 0.1), 0.33, 0.015, K.iron, axis="r", n=32, k=6)
        P.torus((x + s * 0.03, 0.33, 0.1), 0.28, 0.008, K.brass, axis="r", n=28, k=4)
        for k in range(16):
            a = rad(22.5 * k)
            P.rod((x, 0.33, 0.1), (x, 0.33 + math.cos(a) * 0.32, 0.1 + math.sin(a) * 0.32), 0.004, K.iron, n=4)
        P.torus((s * 0.22, 0.07, -0.35), 0.07, 0.012, K.iron, axis="r", n=12, k=5)
        P.tube([(s * 0.24, 0.48, -0.3), (s * 0.24, 0.48, 0.2), (s * 0.24, 1.05, 0.28), (s * 0.24, 1.08, 0.42)], 0.015, K.iron, k=6)
        P.rod((s * 0.24, 0.48, -0.3), (s * 0.22, 0.12, -0.35), 0.012, K.iron, n=6)
        P.tube([(s * 0.24, 0.7, -0.2), (s * 0.24, 0.72, 0.15)], 0.02, K.leather, k=6)
    P.box((0, 0.5, -0.05), (0.46, 0.05, 0.45), K.leather)
    P.box((0, 0.8, 0.22), (0.46, 0.55, 0.04), K.leather, tilt=-12)
    P.box((0, 0.15, -0.45), (0.36, 0.02, 0.12), K.iron)
    P.obj(parent=rt)
    return rt


def wall_lamp(K, name="WallLamp"):
    """Фонарь на кронштейне: крепление к стене в начале координат, фонарь в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0, 0.02), (0.12, 0.25, 0.04), K.iron)
    P.tube([(0, 0, 0), (0, 0.05, -0.25), (0, -0.05, -0.4), (0, -0.15, -0.42)], 0.018, K.iron, k=6)
    P.torus((0, -0.12, -0.2), 0.1, 0.01, K.iron, axis="r", n=12, k=5)
    P.rod((0, -0.15, -0.42), (0, -0.25, -0.42), 0.008, K.iron)
    P.lathe((0, -0.33, -0.42), [(0.0, 0.08), (0.03, 0.08), (0.12, 0.0), (0.13, -0.02), (0.0, -0.02)], K.iron, n=6)
    P.cyl((0, -0.5, -0.42), 0.1, 0.32, K.lamp_glass, n=6)
    for k in range(6):
        a = rad(60 * k + 30)
        P.rod((math.sin(a) * 0.1, -0.66, -0.42 + math.cos(a) * 0.1), (math.sin(a) * 0.1, -0.34, -0.42 + math.cos(a) * 0.1),
              0.008, K.iron, n=4)
    P.cyl((0, -0.68, -0.42), 0.12, 0.04, K.iron, n=6)
    P.sphere((0, -0.5, -0.42), 0.03, K.flame, n=8, s=(1, 1.8, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, -0.5, -0.42))
    return rt


def cell_door(K, name="CellDoor"):
    """Арочная дверь палаты с окошком в решётку. Начало координат у пола по центру, лицом в -f."""
    rt = root(name)
    P = Part(name)
    w, h = 1.3, 2.3
    P.box((0, h / 2, 0), (w, h, 0.08), K.wood_dark)
    P.cyl((0, h, 0), w / 2, 0.08, K.wood_dark, axis="f", n=20)
    for y in (0.4, 1.2, 2.0):
        P.box((0, y, -0.05), (w, 0.07, 0.02), K.iron)
    P.box((0, 1.75, -0.05), (0.42, 0.5, 0.02), K.door_lit)
    for x in (-0.12, 0, 0.12):
        P.rod((x, 1.5, -0.07), (x, 2.0, -0.07), 0.012, K.iron, n=5)
    P.rod((-0.21, 1.75, -0.07), (0.21, 1.75, -0.07), 0.01, K.iron, n=5)
    P.box((0.5, 1.1, -0.07), (0.06, 0.18, 0.03), K.iron)
    for s in (-1, 1):
        P.box((s * (w / 2 + 0.12), h / 2 + 0.2, -0.05), (0.24, h + 0.4, 0.16), K.stone)
    P.torus((0, h, -0.05), w / 2 + 0.12, 0.1, K.stone, axis="f", n=24, k=4)
    P.obj(parent=rt)
    light_mark(rt, (0, 1.75, 0.3))
    return rt


def curtain(K, name="Curtain", w=1.8, h=3.2, seed=1.0):
    rt = root(name)
    P = Part(name)
    P.rod((-w / 2 - 0.1, 0, 0), (w / 2 + 0.1, 0, 0), 0.015, K.enamel)
    for i in range(3):
        P.sheet((-w / 3 + w / 3 * i, -0.02, 0), w / 3 + 0.05, h, K.sheet, seed=seed + i, wave=0.08, tatter=0.35, nx=6, ny=16)
    P.sphere((0.2, -h * 0.55, -0.02), 0.15, K.blood, n=8, s=(1, 1.6, 0.04))
    P.obj(parent=rt)
    return rt


# ---------- зал ----------
def vault_u(r):
    return WALL_H + math.sqrt(max(0.0, HALF ** 2 - r ** 2))


def hall(K, rt):
    F = Part("Floor")
    f = 0.0
    while f < LENGTH:
        r = -HALF
        while r < HALF - 0.01:
            broken = random.random() < 0.04
            F.box((r + 0.3, -0.03 + random.uniform(-0.008, 0.008) - (0.03 if broken else 0), f + 0.3), (0.58, 0.06, 0.58),
                  random.choice((K.tile, K.tile, K.tile2)), yaw=random.uniform(-1, 1))
            r += 0.6
        f += 0.6
    F.box((0, -0.12, LENGTH / 2), (2 * HALF + 1, 0.1, LENGTH + 2), K.stone_dark)
    F.obj(parent=rt)
    Pd = Part("Puddles")
    for _ in range(22):
        Pd.puddle((random.uniform(-5, 5), 0.006, random.uniform(2, 38)), random.uniform(0.3, 1.1), K,
                  stretch=random.uniform(0.5, 2.0), yaw=random.uniform(0, 180), ripples=random.randint(0, 1))
    for _ in range(6):
        Pd.cyl((random.uniform(-4, 4), 0.006, random.uniform(3, 30)), random.uniform(0.15, 0.4), 0.002, K.blood, n=10,
               s=(1, 1, random.uniform(0.5, 2.0)), yaw=random.uniform(0, 180))
    Pd.obj(parent=rt)

    W = Part("Walls")
    for s in (-1, 1):
        W.box((s * (HALF + 0.4), WALL_H / 2, LENGTH / 2), (0.8, WALL_H, LENGTH), K.plaster)
        W.box((s * (HALF - 0.1), WALL_H - 0.2, LENGTH / 2), (0.3, 0.4, LENGTH), K.stone_dark)
        for f in range(0, int(LENGTH) + 1, 4):
            W.box((s * (HALF - 0.15), WALL_H / 2, f), (0.35, WALL_H, 0.6), K.stone)
        # Облезлая штукатурка: тёмные пятна и отваленные куски.
        for _ in range(40):
            W.box((s * (HALF - 0.01), random.uniform(2.2, WALL_H - 0.5), random.uniform(0, LENGTH)),
                  (0.02, random.uniform(0.3, 1.5), random.uniform(0.3, 1.8)), K.plaster_dark, spin=random.uniform(-20, 20))
    # Кафель справа до высоты 2.2 м.
    f = 0.0
    while f < LENGTH:
        for y in range(7):
            if random.random() < 0.06:
                continue
            W.box((HALF - 0.02, 0.17 + y * 0.31, f + 0.15), (0.03, 0.29, 0.29), random.choice((K.tile_green, K.tile_green2)))
        f += 0.31
    W.box((HALF - 0.04, 2.35, LENGTH / 2), (0.08, 0.06, LENGTH), K.tile_green2)
    # Трубы вдоль правой стены и спуски.
    for y, r in ((5.6, 0.07), (5.85, 0.05)):
        W.tube([(HALF - 0.25, y, 0), (HALF - 0.25, y, LENGTH)], r, K.rust, k=8)
    for f in (6, 14, 22, 30, 38):
        W.tube([(HALF - 0.25, 5.6, f), (HALF - 0.2, 3.0, f), (HALF - 0.2, 0, f)], 0.04, K.rust, k=8)
        W.torus((HALF - 0.2, 4.5, f), 0.06, 0.015, K.rust, axis="u", n=10, k=5)
    # Высокие окна слева, под сводом.
    for f in range(2, int(LENGTH), 4):
        W.box((-HALF + 0.05, 5.3, f + 0), (0.04, 2.4, 1.6), K.glass_night)
        W.cyl((-HALF + 0.05, 6.5, f), 0.8, 0.04, K.glass_night, axis="r", n=16)
        for x in (-0.4, 0.4):
            W.rod((-HALF + 0.03, 4.1, f + x), (-HALF + 0.03, 6.9, f + x), 0.02, K.iron, n=5)
        W.rod((-HALF + 0.03, 5.5, f - 0.8), (-HALF + 0.03, 5.5, f + 0.8), 0.02, K.iron, n=5)
    W.box((0, WALL_H / 2 + 4, -0.4), (2 * HALF + 1.6, WALL_H + 8, 0.8), K.plaster)
    W.obj(parent=rt)

    E = Part("EndWall")
    E.box((0, (WALL_H + 8) / 2, LENGTH + 0.5), (2 * HALF + 1.6, WALL_H + 8, 1.0), K.plaster)
    end = E.obj(parent=rt)
    c = Part("cut")
    c.box((0, (GATE_H - GATE_W / 2) / 2, LENGTH + 0.5), (GATE_W, GATE_H - GATE_W / 2, 3), K.stone)
    c.cyl((0, GATE_H - GATE_W / 2, LENGTH + 0.5), GATE_W / 2, 3, K.stone, axis="f", n=32)
    boolean_cut(end, [c.obj()])

    G = Part("Gate")
    spring = GATE_H - GATE_W / 2
    G.torus((0, spring, LENGTH), GATE_W / 2 + 0.15, 0.15, K.stone, n=32, k=4)
    for s in (-1, 1):
        G.box((s * (GATE_W / 2 + 0.15), spring / 2, LENGTH), (0.3, spring, 0.3), K.stone)
    for i in range(13):
        x = -GATE_W / 2 + GATE_W * (i + 0.5) / 13
        top = spring + math.sqrt(max(0, (GATE_W / 2) ** 2 - x ** 2))
        G.rod((x, 0, LENGTH + 0.3), (x, top, LENGTH + 0.3), 0.025, K.iron, n=6)
    for y in (0.4, 2.0, spring):
        G.rod((-GATE_W / 2, y, LENGTH + 0.3), (GATE_W / 2, y, LENGTH + 0.3), 0.03, K.iron, n=6)
    G.torus((0, spring, LENGTH + 0.3), 1.0, 0.025, K.iron, n=24, k=5)
    G.box((0, 2.6, LENGTH + 4), (GATE_W + 2, 5.2, 6), K.plaster_dark)
    G.obj(parent=rt)

    # Часы над воротами.
    C = Part("WardClock")
    C.cyl((0, CLOCK_U, LENGTH - 0.05), 2.1, 0.2, K.iron, axis="f", n=48)
    C.cyl((0, CLOCK_U, LENGTH - 0.17), 1.85, 0.04, K.dial, axis="f", n=48)
    C.torus((0, CLOCK_U, LENGTH - 0.2), 1.95, 0.08, K.bronze, n=48, k=6)
    for i, s in enumerate(["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"]):
        a = 30 * i
        C.text(s, (math.sin(rad(a)) * 1.5, CLOCK_U + math.cos(rad(a)) * 1.5, LENGTH - 0.2), 0.32, K.ink, depth=0.01, spin=a)
    C.torus((0, CLOCK_U, LENGTH - 0.2), 1.2, 0.015, K.ink, n=40, k=4)
    for gx, gy, R, t in ((-3.0, CLOCK_U + 0.8, 1.0, 16), (2.9, CLOCK_U - 0.3, 1.15, 18), (-2.2, CLOCK_U + 2.3, 0.55, 10),
                         (2.1, CLOCK_U + 1.7, 0.5, 9)):
        C.gear((gx, gy, LENGTH - 0.08), R, t, 0.08, K.bronze if R > 0.8 else K.brass)
    C.obj(parent=rt)
    hands(rt, (0, CLOCK_U, LENGTH - 0.24), 1.85, K, hour=325, minute=0)

    # Стеклянный свод: рёбра, прогоны, стёкла (часть выбита).
    R = Part("GlassVault")
    rs = [HALF * math.cos(rad(a)) for a in range(0, 181, 10)]
    for f in range(0, int(LENGTH) + 1, 2):
        R.tube([(r, vault_u(r), f) for r in rs], 0.06 if f % 8 else 0.12, K.iron, k=4, w=0.06)
    for a in range(0, 181, 15):
        r = HALF * math.cos(rad(a))
        R.tube([(r, vault_u(r), 0), (r, vault_u(r), LENGTH)], 0.035, K.iron, k=4)
    G2 = Part("VaultGlass")
    for f in range(0, int(LENGTH), 2):
        for k in range(12):
            if random.random() < 0.15:
                continue
            a0, a1 = rad(15 * k), rad(15 * k + 15)
            p = [(HALF * math.cos(a), vault_u(HALF * math.cos(a)) - 0.02) for a in (a0, a1)]
            bm = bmesh.new()
            vs = [bm.verts.new(V(p[0][0], p[0][1], f)), bm.verts.new(V(p[1][0], p[1][1], f)),
                  bm.verts.new(V(p[1][0], p[1][1], f + 2)), bm.verts.new(V(p[0][0], p[0][1], f + 2))]
            bm.faces.new(vs)
            G2.add(bm, K.glass)
    R.obj(parent=rt)
    G2.obj(parent=rt)
    # Кованый циферблат под сводом: его тень ложится на пол.
    S = Part("SkylightDial")
    c = (0.0, 13.2, 22.0)
    S.torus(c, 3.2, 0.12, K.iron, n=48, k=6)
    S.torus(c, 2.3, 0.07, K.iron, n=48, k=6)
    S.torus(c, 0.6, 0.06, K.iron, n=24, k=6)
    for i, txt in enumerate(["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"]):
        a = 30 * i
        S.text(txt, (c[0] + math.sin(rad(a)) * 2.75, c[1] + math.cos(rad(a)) * 2.75, c[2]), 0.55, K.iron, depth=0.08, spin=a)
    for k in range(12):
        a = rad(30 * k + 15)
        S.rod((c[0] + math.sin(a) * 0.6, c[1] + math.cos(a) * 0.6, c[2]), (c[0] + math.sin(a) * 3.2, c[1] + math.cos(a) * 3.2, c[2]),
              0.04, K.iron, n=5)
    S.box((c[0] - 0.5, c[1] + 0.6, c[2]), (0.12, 2.0, 0.06), K.iron, spin=-35)
    S.box((c[0] + 0.7, c[1] + 0.9, c[2]), (0.1, 2.8, 0.06), K.iron, spin=25)
    dial_obj = S.obj(pivot=c, parent=rt)
    dial_obj.rotation_euler = (rad(90), 0, 0)
    H = Part("SkylightChains")
    for x in (-3.2, 3.2):
        H.rod((c[0] + x, c[1], c[2]), (c[0] + x, vault_u(x), c[2]), 0.02, K.iron, n=5)
    H.obj(parent=rt)
    return dial_obj


def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    for i, f in enumerate((3.5, 7.5, 11.5, 15.5, 19.5, 23.5, 27.5, 31.5)):
        I("HospitalBed", (-HALF + 1.2, 0, f), -90)
        if i in (1, 3, 5):
            I("FoldingScreen", (-HALF + 2.0, 0, f + 2.0), 80)
        if i in (0, 4):
            I("Curtain", (-HALF + 2.3, 3.4, f - 1.6), 90)
    I("IVStand", (-HALF + 2.4, 0, 2.2))
    I("IVStand", (-HALF + 2.3, 0, 14.0))
    I("Trolley", (-2.6, 0, 2.6), 15)
    I("Wheelchair", (HALF - 1.4, 0, 6.0), -120)
    for f in (8, 16, 24, 32):
        I("CellDoor", (HALF - 0.05, 0, f), 90)
    for f in (4, 12, 20, 28, 36):
        I("WallLamp", (HALF - 0.05, 3.3, f), 90)
    for f in (10, 26):
        I("WallLamp", (-HALF + 0.05, 3.3, f), -90)
    for p in ((-1.0, 0, 9.0), (1.5, 0, 14.0), (3.0, 0, 5.0), (-0.5, 0, 22.0), (2.5, 0, 28.0)):
        I("Papers", p, random.uniform(0, 180))


def build(K):
    extra_materials(K)
    T = {}
    T["HospitalBed"] = bed(K)
    T["FoldingScreen"] = screen(K)
    T["IVStand"] = iv_stand(K)
    T["Trolley"] = trolley(K)
    T["Wheelchair"] = wheelchair(K)
    T["WallLamp"] = wall_lamp(K)
    T["CellDoor"] = cell_door(K)
    T["Curtain"] = curtain(K)
    T["Papers"] = papers(K)
    rt = root("Asylum")
    dial_obj = hall(K, rt)
    furnish(K, rt, T)
    cfg = {
        "world": (0.01, 0.016, 0.028),
        "fog": ((0, 7, 20), (2 * HALF + 1, 16, LENGTH + 1), 0.014),
        "spots": [((1.5, 40, 16.0), (0, 0, 24.0), 260000, (0.6, 0.72, 1.0), 26, 0.3),
                  ((-14, 22, 30), (2, 0, 24), 60000, (0.5, 0.65, 1.0), 30, 1.0)],
        "areas": [((0, 3, 1), (0, 2, 20), 120, (0.7, 0.78, 1.0), 6.0),
                  ((0, 2.5, LENGTH + 4), (0, 2, LENGTH - 2), 300, (0.5, 0.65, 1.0), 3.0)],
        "warm": 25, "lamp": 70, "big_lamps": ("WallLamp",),
        "exposure": 0.7,
        "shots": [("asylum_main", (-1.6, 1.6, 0.8), (0.6, 5.2, LENGTH), 19),
                  ("asylum_beds", (2.5, 1.7, 16.0), (-6.0, 0.8, 8.0), 22),
                  ("asylum_back", (0.0, 1.8, 36.0), (0.0, 2.0, 4.0), 22)],
    }
    return rt, T, list(T), cfg


run(build, "Asylum")
