"""Мебель и обстановка вместо временных фигур из SceneBuilder.Props.cs / SceneBuilder.Rooms.cs.

Запуск:
  blender -b --factory-startup --python furniture.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Размеры и точка опоры как у одноимённых функций SceneBuilder: начало координат на полу,
лицевая сторона (ящики, дверцы) смотрит в +f (Unity +Z), как Node(..., yaw) в игре.
Crate сделан размером 1 м (в игре масштабировать на size), Bookshelf 1.6 × 2.4 м,
Column высотой 8.2 м и радиусом 0.65, как в вызовах SceneBuilder.cs.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403


def extra_materials(K):
    K.linen = material("FN_Linen", "C8C0B0", rough=0.9)
    K.linen_dk = material("FN_LinenStain", "9A9080", rough=0.9)
    K.mirror = material("FN_Mirror", "5A6E76", metal=1.0, rough=0.05)
    K.soot = material("FN_Soot", "1A1716", rough=0.8)
    K.banner = material("FN_Banner", "5A1E27", rough=0.8)
    K.books = [material("FN_Book%d" % i, c, rough=0.6) for i, c in
               enumerate(("5A1E1E", "1E3A2A", "2A2A4A", "5A4A2A", "3A2418"))]
    K.seat = material("FN_Velvet", "4A1A24", rough=0.85)
    K.desk_top = material("FN_DeskLeather", "4A6252", rough=0.6)


def item(name):
    return root(name), Part(name)


def desk(K):
    rt, P = item("Desk")
    P.box((0, 0.8, 0), (1.7, 0.07, 0.85), K.wood_dark)
    P.box((0, 0.838, 0.02), (1.35, 0.006, 0.6), K.desk_top)
    for x in (-0.76, 0.76):
        for z in (-0.34, 0.34):
            P.lathe((x, 0, z), [(0.0, 0.0), (0.03, 0.0), (0.045, 0.08), (0.028, 0.2), (0.05, 0.62), (0.055, 0.77), (0.0, 0.77)], K.wood, n=10)
    for x in (-0.52, 0.52):
        P.box((x, 0.68, 0), (0.5, 0.17, 0.76), K.wood)
        P.box((x, 0.68, 0.39), (0.43, 0.12, 0.02), K.wood_dark)
        P.box((x, 0.68, 0.41), (0.1, 0.022, 0.022), K.brass)
    P.box((0, 0.73, -0.4), (1.5, 0.12, 0.02), K.wood_dark)
    P.obj(parent=rt)
    return rt


def chair(K):
    rt, P = item("Chair")
    P.box((0, 0.47, 0), (0.48, 0.06, 0.46), K.wood_dark)
    P.box((0, 0.515, 0.01), (0.4, 0.045, 0.38), K.seat)
    for x in (-0.2, 0.2):
        P.lathe((x, 0, 0.19), [(0.0, 0.0), (0.018, 0.0), (0.03, 0.45), (0.0, 0.45)], K.wood, n=8)
        P.lathe((x, 0, -0.2), [(0.0, 0.0), (0.022, 0.0), (0.028, 1.05), (0.038, 1.08), (0.0, 1.1)], K.wood, n=8)
        P.box((x, 0.18, 0), (0.025, 0.025, 0.38), K.wood)
    P.box((0, 0.96, -0.2), (0.42, 0.13, 0.035), K.wood_dark)
    P.box((0, 0.72, -0.2), (0.12, 0.36, 0.02), K.wood)
    for k in (-1, 1):
        P.box((k * 0.09, 0.72, -0.2), (0.025, 0.36, 0.018), K.wood_dark)
    P.obj(parent=rt)
    return rt


def cabinet(K):
    rt, P = item("Cabinet")
    P.box((0, 0.5, 0), (1.1, 0.9, 0.5), K.wood_dark)
    P.box((0, 0.975, 0.01), (1.2, 0.05, 0.57), K.wood)
    P.box((0, 0.04, 0.01), (1.14, 0.08, 0.54), K.wood)
    for row in range(3):
        for x in (-0.26, 0.26):
            y = 0.24 + row * 0.27
            P.box((x, y, 0.257), (0.47, 0.22, 0.02), K.wood)
            P.box((x, y, 0.27), (0.4, 0.16, 0.01), K.wood_dark)
            P.box((x, y, 0.285), (0.09, 0.025, 0.025), K.brass)
    for x, z, c in ((-0.35, 0.02, K.bottle), (-0.22, -0.08, K.bottle2)):
        P.lathe((x, 1.0, z), [(0.0, 0.0), (0.045, 0.0), (0.047, 0.15), (0.016, 0.2), (0.016, 0.26), (0.0, 0.265)], c, n=10)
    P.obj(parent=rt)
    return rt


def bookshelf(K, W=1.6, H=2.4):
    rt, P = item("Bookshelf")
    P.box((0, H / 2, -0.26), (W, H, 0.05), K.wood_dark)
    for s in (-1, 1):
        P.box((s * (W / 2 - 0.035), H / 2, 0), (0.07, H, 0.56), K.wood_dark)
    P.box((0, H + 0.05, 0.02), (W + 0.12, 0.1, 0.66), K.wood)
    P.box((0, 0.06, 0.01), (W + 0.04, 0.12, 0.6), K.wood_dark)
    random.seed(11)
    y = 0.12
    while y < H - 0.35:
        P.box((0, y + 0.015, 0), (W - 0.1, 0.035, 0.52), K.wood)
        x = -W / 2 + 0.09
        while x < W / 2 - 0.14:
            t = random.uniform(0.03, 0.07)
            h = random.uniform(0.26, 0.38)
            lean = random.random() < 0.07
            P.box((x + t / 2, y + 0.035 + h / 2, 0.02), (t, h, 0.34), random.choice(K.books), spin=-10 if lean else 0)
            P.box((x + t / 2, y + 0.035 + h * 0.78, 0.192), (t + 0.002, 0.014, 0.004), K.brass)
            x += t + 0.004 + (0.05 if lean else 0)
            if random.random() < 0.04:
                x += 0.18
        y += 0.47
    P.obj(parent=rt)
    return rt


def crate(K):
    rt, P = item("Crate")
    P.box((0, 0.5, 0), (0.92, 0.92, 0.92), K.plank)
    P.box((0, 0.99, 0), (0.92, 0.02, 0.92), K.plank)
    for k in range(4):
        P.box((0, 0.17 + k * 0.22, 0.465), (0.9, 0.012, 0.004), K.wood_dark)
    for a in (-1, 1):
        for b in (-1, 1):
            P.box((a * 0.45, 0.5, b * 0.45), (0.11, 1.0, 0.11), K.wood)
            P.box((0, 0.5 + a * 0.45, b * 0.45), (1.0, 0.11, 0.11), K.wood)
            P.box((a * 0.45, 0.5 + b * 0.45, 0), (0.11, 0.11, 1.0), K.wood)
    P.box((0, 0.5, 0.47), (1.15, 0.09, 0.03), K.wood, spin=45)
    P.box((0, 0.5, -0.47), (1.15, 0.09, 0.03), K.wood, spin=-45)
    P.box((0.2, 0.62, 0.487), (0.3, 0.12, 0.002), K.soot)  # клеймо
    P.obj(parent=rt)
    return rt


def barrel(K):
    rt, P = item("Barrel")
    P.lathe((0, 0, 0), [(0.0, 0.0), (0.27, 0.0), (0.34, 0.28), (0.35, 0.48), (0.34, 0.68), (0.27, 0.96), (0.24, 0.93), (0.0, 0.93)],
            K.wood, n=20)
    for k in range(20):
        a = 360 * k / 20
        P.box((math.sin(rad(a)) * 0.352, 0.48, math.cos(rad(a)) * 0.352), (0.006, 0.6, 0.004), K.wood_dark, yaw=a)
    for y in (0.08, 0.29, 0.67, 0.86):
        r = 0.292 if y < 0.15 or y > 0.8 else 0.346
        P.lathe((0, 0, 0), [(r, y), (r + 0.008, y + 0.025), (r - 0.002, y + 0.05)], K.iron, n=20)
    P.cyl((0, 0.94, 0), 0.24, 0.01, K.wood_dark, n=20)
    P.obj(parent=rt)
    return rt


def suitcase(K):
    rt, P = item("Suitcase")
    P.box((0, 0.15, 0), (0.7, 0.3, 0.44), K.leather)
    P.box((0, 0.2, 0), (0.71, 0.012, 0.45), K.soot)
    for x in (-0.2, 0.2):
        P.box((x, 0.15, 0), (0.06, 0.312, 0.452), K.soot)
        P.box((x, 0.22, 0.228), (0.05, 0.05, 0.015), K.brass)
    P.box((0, 0.33, 0), (0.18, 0.035, 0.035), K.soot)
    for x in (-0.07, 0.07):
        P.box((x, 0.3, 0), (0.025, 0.05, 0.025), K.soot)
    for x in (-0.33, 0.33):
        for z in (-0.2, 0.2):
            P.sphere((x, 0.02, z), 0.02, K.brass, n=6)
    P.box((-0.15, 0.2, -0.223), (0.12, 0.08, 0.003), K.paper, spin=8)  # бирка
    P.obj(parent=rt)
    return rt


def bed(K):
    rt, P = item("Bed")
    for x in (-0.88, 0.88):
        top = 1.15 if x < 0 else 0.85
        for z in (-0.42, 0.42):
            P.lathe((x, 0, z), [(0.0, 0.0), (0.028, 0.0), (0.028, top), (0.045, top + 0.04), (0.0, top + 0.07)], K.iron, n=8)
        P.cyl((x, top - 0.05, 0), 0.018, 0.84, K.iron, axis="f", n=8)
        for i in range(-2, 3):
            P.cyl((x, (top + 0.35) / 2, i * 0.14), 0.01, top - 0.4, K.iron, n=6)
    for z in (-0.42, 0.42):
        P.box((0, 0.36, z), (1.76, 0.06, 0.04), K.iron)
    P.box((0, 0.48, 0), (1.72, 0.2, 0.8), K.linen)
    P.box((-0.62, 0.63, 0), (0.34, 0.12, 0.58), K.linen, yaw=4)
    P.box((0.22, 0.595, 0), (1.25, 0.04, 0.86), K.linen_dk)
    for s in (-1, 1):
        P.box((0.22, 0.48, s * 0.425), (1.25, 0.24, 0.02), K.linen_dk)
    P.box((-0.38, 0.62, 0), (0.12, 0.03, 0.86), K.linen)
    P.obj(parent=rt)
    return rt


def coat_stand(K):
    rt, P = item("CoatStand")
    P.lathe((0, 0, 0), [(0.0, 0.0), (0.24, 0.0), (0.2, 0.04), (0.032, 0.09), (0.028, 1.7), (0.05, 1.74), (0.0, 1.8)], K.wood_dark, n=12)
    for i in range(4):
        a = rad(i * 90)
        P.rod((math.sin(a) * 0.03, 1.6, math.cos(a) * 0.03), (math.sin(a) * 0.16, 1.72, math.cos(a) * 0.16), 0.012, K.brass)
    P.lathe((0.11, 0, 0), [(0.0, 0.62), (0.2, 0.62), (0.19, 0.9), (0.15, 1.38), (0.09, 1.56), (0.0, 1.62)], material("FN_HungCoat", "3C342C", rough=0.8),
            n=12, s=(0.65, 1, 1))
    P.lathe((-0.13, 1.69, 0.02), [(0.0, 0.0), (0.15, 0.0), (0.15, 0.012), (0.082, 0.016), (0.078, 0.12), (0.0, 0.125)], K.soot, n=16, spin=24)
    P.obj(parent=rt)
    return rt


def workbench(K):
    rt, P = item("Workbench")
    P.box((0, 0.88, 0), (1.9, 0.1, 0.7), K.plank)
    for x in (-0.84, 0.84):
        for z in (-0.27, 0.27):
            P.box((x, 0.42, z), (0.1, 0.84, 0.1), K.wood_dark)
    P.box((0, 0.25, 0), (1.75, 0.05, 0.6), K.wood_dark)
    for x in (-0.84, 0.84):
        P.box((x, 1.2, -0.36), (0.06, 0.7, 0.06), K.wood_dark)
    P.box((0, 1.5, -0.36), (1.9, 0.05, 0.24), K.wood)
    P.box((0, 1.2, -0.39), (1.8, 0.6, 0.02), K.wood_dark)
    random.seed(3)
    for i in range(6):
        P.gear((random.uniform(-0.75, 0.75), 0.945, random.uniform(-0.2, 0.2)), random.uniform(0.05, 0.12), 8, 0.02, K.brass, axis="u")
    for i in range(4):
        x = -0.6 + i * 0.4
        P.rod((x, 0.95, 0.1), (x + 0.2, 0.95, 0.2), 0.012, K.iron if i % 2 == 0 else K.brass)
    for i in range(5):
        P.lathe((-0.75 + i * 0.34, 1.525, -0.36), [(0.0, 0.0), (0.04, 0.0), (0.042, 0.14), (0.015, 0.19), (0.015, 0.24), (0.0, 0.245)],
                random.choice((K.bottle, K.bottle2)), n=10)
    P.box((-0.45, 0.936, 0.1), (0.3, 0.003, 0.4), K.paper, yaw=17)
    P.cyl((0.8, 1.0, -0.18), 0.02, 0.14, K.wax, n=8)
    P.sphere((0.8, 1.09, -0.18), 0.01, K.flame, n=6, s=(1, 2.2, 1))
    P.box((0.5, 0.97, 0.25), (0.12, 0.08, 0.1), K.iron)  # тиски
    P.obj(parent=rt)
    light_mark(rt, (0.8, 1.1, -0.18))
    return rt


def screen(K):
    """Больничная ширма из трёх створок; створки отдельными объектами (Leaf_1…3) с осью у края."""
    rt = root("Screen")
    for i in (-1, 0, 1):
        L = Part("Screen_Leaf_%d" % (i + 2))
        x0, z0 = i * 0.56, abs(i) * 0.09
        yaw = -i * 18
        c, s_ = math.cos(rad(yaw)), math.sin(rad(yaw))
        for s in (-1, 1):
            L.cyl((x0 + s * 0.27 * c, 0.85, z0 - s * 0.27 * s_), 0.016, 1.7, K.iron, n=8)
            L.sphere((x0 + s * 0.27 * c, 1.71, z0 - s * 0.27 * s_), 0.022, K.brass, n=6)
            L.sphere((x0 + s * 0.27 * c, 0.02, z0 - s * 0.27 * s_), 0.025, K.iron, n=6)
        L.cyl((x0, 1.66, z0), 0.012, 0.54, K.iron, axis="r", n=6, yaw=yaw)
        L.cyl((x0, 0.25, z0), 0.012, 0.54, K.iron, axis="r", n=6, yaw=yaw)
        L.sheet((x0, 1.64, z0), 0.52, 1.36, K.linen, seed=i + 2, wave=0.02, nx=6, ny=10, yaw=yaw + 180)
        if i == 0:
            L.box((x0, 0.9, z0 + 0.012), (0.2, 0.3, 0.002), K.linen_dk, spin=12)
        L.obj(pivot=(x0, 0, z0), parent=rt)
    return rt


def gate(K):
    """Решётка-ворота лечебницы: 2.95 × 3.48 м, как Gate() в SceneBuilder."""
    rt = root("Gate")
    P = Part("Gate_Bars")
    x = -1.25
    while x <= 1.26:
        P.lathe((x, 0, 0), [(0.0, 0.0), (0.045, 0.0), (0.045, 3.2), (0.07, 3.24), (0.0, 3.48)], K.iron, n=8)
        x += 0.3125
    for y in (0.25, 1.3, 2.9):
        P.box((0, y, 0), (2.95, 0.1, 0.14), K.iron)
        x = -1.25
        while x <= 1.26:
            P.box((x, y, 0), (0.11, 0.13, 0.17), K.brass, spin=45)
            x += 0.625
    P.torus((0, 2.1, 0), 0.4, 0.03, K.iron, n=24, k=6)
    P.cyl((0, 2.1, 0.03), 0.22, 0.03, K.dial, axis="f", n=24)
    P.box((0.3, 1.3, 0.1), (0.14, 0.2, 0.08), K.iron)  # замок
    P.obj(parent=rt)
    return rt


def grand_door(K):
    """Двустворчатая дверь 3 × 3.5 м с рамой, как Door() в SceneBuilder. Створки Door_L/Door_R открываются вокруг Y на петлях."""
    rt = root("GrandDoor")
    F = Part("GrandDoor_Frame")
    for s in (-1, 1):
        F.box((s * 1.62, 1.8, 0.08), (0.24, 3.6, 0.3), K.wood_dark)
        F.box((s * 1.62, 1.8, 0.24), (0.12, 3.4, 0.03), K.wood)
    F.box((0, 3.65, 0.08), (3.6, 0.22, 0.32), K.wood_dark)
    F.box((0, 3.8, 0.1), (3.8, 0.08, 0.36), K.wood)
    F.box((0, 0.02, 0.2), (3.1, 0.04, 0.3), K.stone)
    F.rod((0, 3.52, 0.36), (0, 3.3, 0.86), 0.018, K.brass)
    F.lathe((0, 3.1, 0.86), [(0.0, 0.0), (0.08, 0.05), (0.12, 0.2), (0.06, 0.25), (0.0, 0.25)], K.lamp_glass, n=8)
    F.obj(parent=rt)
    light_mark(rt, (0, 3.2, 0.86))
    for s, nm in ((-1, "L"), (1, "R")):
        D = Part("GrandDoor_" + nm)
        cx = s * 0.75
        D.box((cx, 1.75, 0), (1.5, 3.5, 0.2), K.wood_dark)
        D.box((cx, 1.75, 0.11), (1.42, 3.42, 0.04), K.wood)
        for y, h in ((0.62, 0.7), (1.68, 1.05), (2.86, 0.9)):
            D.box((cx, y, 0.135), (1.02, h, 0.03), K.wood_dark)
            D.box((cx, y, 0.155), (0.82, h - 0.2, 0.025), K.wood)
        D.box((s * 0.14, 1.2, 0.16), (0.09, 0.28, 0.025), K.brass)
        D.sphere((s * 0.14, 1.22, 0.2), 0.045, K.brass, n=10)
        for y in (0.5, 3.0):
            D.box((s * 1.25, y, 0.14), (0.45, 0.07, 0.025), K.iron)
        D.obj(pivot=(s * 1.5, 0, 0), parent=rt)
    return rt


def ajar_door(K):
    """Приоткрытая дверь 1.1 × 2.4 м: рама и створка Hinge с осью у левого края, как AjarDoor()."""
    rt = root("AjarDoor")
    F = Part("AjarDoor_Frame")
    F.box((0, 1.2, 0.01), (1.1, 2.4, 0.02), K.soot)
    for s in (-1, 1):
        F.box((s * 0.61, 1.22, 0.06), (0.13, 2.44, 0.12), K.wood_dark)
    F.box((0, 2.5, 0.06), (1.35, 0.13, 0.14), K.wood_dark)
    F.obj(parent=rt)
    H = Part("AjarDoor_Hinge")
    H.box((0, 1.18, 0.09), (1.06, 2.36, 0.06), K.wood)
    for y in (0.65, 1.72):
        H.box((0, y, 0.125), (0.74, 0.82, 0.02), K.wood_dark)
    H.sphere((0.4, 1.12, 0.16), 0.035, K.brass, n=10)
    H.box((0.4, 1.0, 0.125), (0.05, 0.1, 0.01), K.brass)
    H.obj(pivot=(-0.54, 0, 0.09), parent=rt)
    return rt


def column(K, h=8.2, r=0.65):
    rt, P = item("Column")
    P.box((0, 0.22, 0), (r * 2.6, 0.44, r * 2.6), K.stone)
    P.lathe((0, 0, 0), [(0.0, 0.44), (r * 1.2, 0.44), (r * 1.2, 0.62), (r, 0.72), (r * 0.86, h - 0.8), (r * 1.05, h - 0.7),
                        (r * 1.25, h - 0.35), (0.0, h - 0.35)], K.stone, n=24)
    P.box((0, h - 0.18, 0), (r * 2.8, 0.36, r * 2.8), K.stone)
    for i in range(8):
        a = rad(i * 45)
        P.box((math.cos(a) * r * 0.93, h * 0.5, math.sin(a) * r * 0.93), (0.09, h - 1.7, 0.09), K.stone, yaw=-i * 45)
    for y in (1.5, h - 1.3):
        P.torus((0, y, 0), r * 0.96, 0.05, K.stone, axis="u", n=24, k=6)
    P.obj(parent=rt)
    return rt


def mirror(K, w=0.8, h=1.2):
    """Зеркало на стену (центр в начале координат, лицом в +f). Mirror_Crack — трещина отдельно, можно спрятать."""
    rt = root("Mirror")
    P = Part("Mirror")
    P.box((0, 0, 0.015), (w, h, 0.01), K.mirror)
    for s in (-1, 1):
        P.box((s * (w / 2 + 0.035), 0, 0.03), (0.07, h + 0.14, 0.05), K.wood_dark)
        P.box((0, s * (h / 2 + 0.035), 0.03), (w + 0.14, 0.07, 0.05), K.wood_dark)
    P.sphere((0, h / 2 + 0.1, 0.03), 0.06, K.brass, n=10, s=(1.6, 1, 0.5))
    P.obj(parent=rt)
    C = Part("Mirror_Crack")
    random.seed(6)
    for _ in range(8):
        a = random.uniform(0, 360)
        ln = random.uniform(0.15, 0.4)
        C.box((0.1 + math.cos(rad(a)) * ln / 2, 0.15 + math.sin(rad(a)) * ln / 2, 0.022), (ln, 0.006, 0.002), K.linen, spin=a)
    C.obj(parent=rt)
    return rt


def banner(K, w=0.9, h=2.6):
    """Знамя собора: верхняя кромка в начале координат, ткань Banner_Cloth качается вокруг X."""
    rt = root("Banner")
    P = Part("Banner_Rod")
    P.cyl((0, 0.03, 0.08), 0.03, w + 0.3, K.brass, axis="r", n=10)
    for s in (-1, 1):
        P.sphere((s * (w / 2 + 0.17), 0.03, 0.08), 0.05, K.brass, n=8)
    P.obj(parent=rt)
    C = Part("Banner_Cloth")
    C.sheet((0, 0, 0.09), w, h, K.banner, seed=3, wave=0.04, notch=0.25, nx=6, ny=14, yaw=180)
    C.torus((0, -h * 0.45, 0.16), 0.2, 0.02, K.brass, n=24, k=5)
    C.cyl((0, -h * 0.45, 0.15), 0.17, 0.02, K.dial, axis="f", n=24)
    C.obj(pivot=(0, 0, 0.09), parent=rt)
    return rt


def street_lamp(K, H=3.4):
    """Уличный газовый фонарь: столб и фонарь наверху (Lamp(post: true)). Пустышка Light_Warm — источник света."""
    rt, P = item("StreetLamp")
    P.lathe((0, 0, 0), [(0.0, 0.0), (0.22, 0.0), (0.2, 0.1), (0.11, 0.22), (0.075, 0.5), (0.05, H - 0.28), (0.09, H - 0.22),
                        (0.0, H - 0.2)], K.iron, n=12)
    P.rod((-0.28, H - 0.55, 0), (0.28, H - 0.55, 0), 0.018, K.iron)
    P.lathe((0, H - 0.2, 0), [(0.0, 0.0), (0.07, 0.0), (0.16, 0.08), (0.12, 0.42), (0.0, 0.42)], K.lamp_glass, n=4, yaw=45)
    for k in range(4):
        a = rad(90 * k + 45)
        P.box((math.sin(a) * 0.135, H + 0.05, math.cos(a) * 0.135), (0.015, 0.46, 0.015), K.iron, yaw=90 * k + 45, tilt=-5)
    P.lathe((0, H + 0.22, 0), [(0.0, 0.0), (0.22, 0.0), (0.0, 0.18)], K.iron, n=4, yaw=45)
    P.sphere((0, H + 0.32, 0), 0.03, K.iron, n=6)
    P.sphere((0, H + 0.02, 0), 0.04, K.flame, n=8, s=(1, 1.6, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, H + 0.05, 0))
    return rt


BUILDERS = [desk, chair, cabinet, bookshelf, crate, barrel, suitcase, bed, coat_stand, workbench, screen, gate, grand_door,
            ajar_door, column, mirror, banner, street_lamp]


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    extra_materials(K)
    items = [b(K) for b in BUILDERS]
    bpy.context.view_layer.update()
    os.makedirs(fbx, exist_ok=True)
    for ob in items:
        export(os.path.join(fbx, ob.name + ".fbx"), ob)
        print("ITEM", ob.name, count_tris(ob))
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        top = root("Showroom")
        place = {  # r, u, f
            "GrandDoor": (-3.2, 0, -3.0), "Gate": (3.2, 0, -3.0), "Column": (0.0, 0, -4.2), "Bookshelf": (-5.4, 0, -3.2),
            "Banner": (5.4, 3.4, -3.6), "Mirror": (-1.2, 1.7, -3.55), "AjarDoor": (1.3, 0, -3.6),
            "Desk": (-3.0, 0, 0.2), "Chair": (-3.0, 0, -0.5), "Cabinet": (-5.2, 0, 0.0), "CoatStand": (-1.4, 0, -0.6),
            "Workbench": (3.0, 0, 0.0), "Bed": (5.6, 0, 1.2), "Screen": (0.2, 0, -1.4), "Crate": (1.4, 0, 1.0),
            "Barrel": (0.2, 0, 1.4), "Suitcase": (-1.2, 0, 1.8), "StreetLamp": (6.6, 0, -1.5),
        }
        for ob in items:
            ob.parent = top
            ob.location = V(*place[ob.name])
        crate_ob = [o for o in items if o.name == "Crate"][0]
        crate_ob.scale = (0.8, 0.8, 0.8)
        Fl = Part("Floor")
        Fl.box((0, -0.05, 0), (18, 0.1, 14), K.stone_dark)
        Fl.box((0, 5, -4.9), (18, 10, 0.2), K.stone_dark)
        Fl.obj(parent=top)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "furniture.blend"))
        cfg = {
            "world": (0.03, 0.035, 0.045),
            "fog": ((0, 2, 0), (18, 6, 12), 0.003),
            "areas": [((-4, 6, 7), (0, 1.2, -1), 2200, (1.0, 0.85, 0.7), 5.0),
                      ((5, 4, 6), (0, 1.2, -1), 900, (0.6, 0.75, 1.0), 4.0),
                      ((0, 6, -2), (0, 0, 0), 400, (0.8, 0.85, 1.0), 6.0)],
            "warm": 25, "lamp": 80, "big_lamps": ("StreetLamp", "GrandDoor"), "exposure": 0.2, "samples": 128,
            "shots": [("furniture_all", (0, 3.2, 10.5), (0, 1.4, -1.5), 30),
                      ("furniture_left", (-1.5, 1.8, 4.2), (-3.6, 1.0, -1.2), 32),
                      ("furniture_right", (1.8, 1.8, 4.6), (3.8, 1.2, -0.8), 32)],
        }
        render(out, top, {}, cfg, fast="--fast" in sys.argv)


main()
