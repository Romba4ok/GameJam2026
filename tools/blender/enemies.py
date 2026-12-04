"""Строит врагов: Часовой, Безликий, Забытый. Экспорт FBX и превью.

Запуск:
  blender -b --factory-startup --python enemies.py -- <папка FBX> [<папка превью и .blend>] [--fast] [--forgotten]

В отличие от предметов локаций, персонажи смотрят лицом вперёд, в +f (в Unity +Z).
Начало координат на полу между ступнями. Части, которые игра двигает, отдельные объекты
со своей точкой вращения: Leg_L/R (бедро), Arm_L/R (плечо), у Часового Gear, Core, Shutter.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403


def extra_materials(K):
    K.armor = material("EN_Brass", "A8864A", metal=1.0, rough=0.35)
    K.armor_dark = material("EN_BrassDark", "6B5434", metal=1.0, rough=0.5)
    K.steel = material("EN_Iron", "4A4F56", metal=0.9, rough=0.45)
    K.visor = material("EN_Visor", "FFB45E", glow="FFB45E", strength=8.0)
    K.core = material("EN_Core", "5CAFCF", glow="5CAFCF", strength=10.0)
    K.pale = material("EN_FacelessSkin", "7A746C", rough=0.45, metal=0.12)
    K.pale_dark = material("EN_FacelessShadow", "1C1917", rough=0.9)
    K.tatters = material("EN_FacelessRag", "1E1B19", rough=0.95)
    K.page = material("EN_Page", "D9C49A", rough=0.85)
    K.rag = material("EN_Rag", "34383F", rough=0.95)
    K.crack = material("EN_TimeCrack", "5CAFCF", glow="5CAFCF", strength=6.0)
    K.mist = material("EN_Mist", "9E93AE", rough=0.75, glow="7A5CB8", strength=0.25, alpha=0.22)
    K.mist_hem = material("EN_MistHem", "B3A3D6", rough=0.75, glow="9C78F0", strength=0.8, alpha=0.3)
    K.mist_core = material("EN_MistCore", "6E6680", rough=0.8, glow="6A4CA8", strength=0.3, alpha=0.18)
    K.mist_dark = material("EN_MistDark", "0E0B12", rough=0.9)
    K.eye = material("EN_GhostEye", "F6F0FF", glow="F2E6FF", strength=12.0)
    K.porcelain = material("EN_Porcelain", "CFC3B0", rough=0.55)
    K.porcelain_dark = material("EN_PorcelainJoint", "8E8474", rough=0.6)
    K.helm_crack = material("EN_HelmCrack", "2A221E", rough=0.9)
    K.cuff = material("EN_Cuff", "2B2629", metal=0.7, rough=0.45)
    K.soul = material("EN_SoulGlow", "C8A8FF", glow="C8A8FF", strength=8.0)
    K.wisp = material("EN_Wisp", "E4D6FF", glow="D2BCFF", strength=6.0, alpha=0.8)
    K.letter = material("EN_Letter", "C8B27E", rough=0.85, glow="C8B27E", strength=0.15)


# ---------- Часовой ----------
def clockwork(K):
    """Латунный страж по эскизу: большой клёпаный корпус, крест-ядро под заслонкой, на спине манометр и окно с шестернями."""
    rt = root("Clockwork")
    B = Part("Body")
    # Корпус: латунный короб с выпуклыми пластинами и тёмными швами.
    B.box((0, 1.38, 0), (1.0, 0.82, 0.64), K.armor)
    for y, h in ((1.68, 0.2), (1.08, 0.2)):
        B.box((0, y, 0.325), (0.98, h, 0.02), K.armor)
        B.box((0, y, -0.325), (0.98, h, 0.02), K.armor)
    for y in (1.575, 1.185):
        B.box((0, y, 0.33), (1.0, 0.012, 0.012), K.armor_dark)
        B.box((0, y, -0.33), (1.0, 0.012, 0.012), K.armor_dark)
    for x in (-0.3, 0.3):
        B.box((x, 1.38, 0.33), (0.012, 0.38, 0.012), K.armor_dark)
    for s in (-1, 1):
        B.box((s * 0.505, 1.38, 0), (0.012, 0.8, 0.012), K.armor_dark)
        B.box((s * 0.505, 1.38, 0.0), (0.012, 0.012, 0.62), K.armor_dark)
    for y in (1.76, 1.0):
        for k in range(9):
            x = -0.44 + 0.11 * k
            B.sphere((x, y, 0.335), 0.018, K.armor_dark, n=6)
            B.sphere((x, y, -0.335), 0.018, K.armor_dark, n=6)
    for x in (-0.44, -0.38, 0.38, 0.44):
        for y in (1.25, 1.5):
            B.sphere((x, y, 0.335), 0.018, K.armor_dark, n=6)
    # Гнездо ядра: тёмная ниша, кольцо и рамка вокруг заслонки.
    B.box((0, 1.33, 0.3), (0.46, 0.46, 0.06), K.steel)
    B.torus((0, 1.33, 0.33), 0.29, 0.022, K.armor_dark, n=28, k=6)
    for dx, dy, w, h in ((0, 0.255, 0.56, 0.05), (0, -0.255, 0.56, 0.05), (0.255, 0, 0.05, 0.46), (-0.255, 0, 0.05, 0.46)):
        B.box((dx, 1.33 + dy, 0.345), (w, h, 0.03), K.armor_dark)
    # Таз и юбка из плоских пластин.
    B.lathe((0, 0, 0), [(0.0, 0.72), (0.3, 0.72), (0.27, 0.86), (0.36, 0.97), (0.0, 0.97)], K.steel, n=16)
    for x in (-0.17, 0.17):
        B.box((x, 0.8, 0.27), (0.31, 0.38, 0.04), K.armor, tilt=-8)
        B.box((x, 0.8, -0.27), (0.31, 0.38, 0.04), K.armor, tilt=8)
        B.box((x, 0.97, 0.3), (0.31, 0.03, 0.05), K.armor_dark)
    for s in (-1, 1):
        B.box((s * 0.4, 0.8, 0), (0.04, 0.36, 0.42), K.armor, spin=-s * 8)
    # Голова: широкий воротник-поля, купол с гребнем, щель забрала, болты-уши.
    B.cyl((0, 1.8, 0), 0.16, 0.06, K.steel, n=16)
    B.cyl((0, 1.83, 0), 0.31, 0.05, K.armor_dark, n=28)
    B.cyl((0, 1.865, 0), 0.27, 0.03, K.armor, n=28)
    B.lathe((0, 0, 0), [(0.0, 1.88), (0.235, 1.88), (0.245, 2.02), (0.21, 2.13), (0.12, 2.2), (0.0, 2.22)], K.armor, n=24)
    B.box((0, 2.2, -0.02), (0.06, 0.12, 0.3), K.armor_dark)
    B.cyl((0, 2.26, 0.06), 0.05, 0.06, K.armor_dark, axis="r", n=10)
    B.box((0, 1.985, 0.2), (0.38, 0.1, 0.08), K.steel)
    B.box((0, 1.985, 0.235), (0.32, 0.05, 0.03), K.visor)
    B.box((0, 1.925, 0.235), (0.4, 0.025, 0.04), K.armor_dark)
    for s in (-1, 1):
        B.cyl((s * 0.245, 1.99, 0), 0.065, 0.05, K.armor_dark, axis="r", n=12)
        B.cyl((s * 0.27, 1.99, 0), 0.03, 0.03, K.steel, axis="r", n=8)
        # Плечевые шары.
        B.sphere((s * 0.64, 1.66, 0), 0.21, K.armor, n=16, s=(1, 0.9, 1))
    # Труба сбоку за головой.
    B.lathe((0.33, 0, -0.14), [(0.0, 1.76), (0.055, 1.76), (0.055, 2.2), (0.075, 2.21), (0.075, 2.3), (0.0, 2.3)], K.steel, n=12)
    B.torus((0.33, 2.02, -0.14), 0.06, 0.012, K.armor_dark, axis="u", n=12, k=4)
    # Спина: окно с шестернями и манометр над ним.
    B.box((0, 1.35, -0.31), (0.44, 0.44, 0.04), K.steel)
    B.gear((0.1, 1.27, -0.33), 0.11, 9, 0.03, K.armor_dark)
    for dx, dy, w, h in ((0, 0.24, 0.52, 0.05), (0, -0.24, 0.52, 0.05), (0.24, 0, 0.05, 0.44), (-0.24, 0, 0.05, 0.44)):
        B.box((dx, 1.35 + dy, -0.345), (w, h, 0.03), K.armor_dark)
    for dx in (-0.24, 0.24):
        for dy in (-0.24, 0.24):
            B.sphere((dx, 1.35 + dy, -0.365), 0.02, K.steel, n=6)
    B.cyl((0, 1.68, -0.335), 0.085, 0.03, K.dial, axis="f", n=24)
    B.torus((0, 1.68, -0.35), 0.09, 0.014, K.armor_dark, n=24, k=5)
    for i in range(12):
        a = rad(30 * i)
        B.box((math.sin(a) * 0.07, 1.68 + math.cos(a) * 0.07, -0.352), (0.006, 0.016, 0.004), K.ink, spin=-30 * i)
    B.box((0.02, 1.7, -0.354), (0.006, 0.06, 0.004), K.ink, spin=-40)
    B.obj(parent=rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.68
        # Расширяющийся воротник под шаром, тёмное плечо, латунное предплечье, кулак-коробка.
        A.lathe((x, 0, 0), [(0.0, 1.34), (0.15, 1.34), (0.2, 1.37), (0.16, 1.41), (0.2, 1.45), (0.17, 1.5), (0.0, 1.5)],
                K.armor_dark, n=16)
        A.lathe((x, 0, 0), [(0.0, 1.0), (0.12, 1.0), (0.14, 1.12), (0.13, 1.34), (0.0, 1.34)], K.steel, n=14)
        A.lathe((x, 0, 0), [(0.0, 0.7), (0.15, 0.7), (0.17, 0.8), (0.165, 0.94), (0.14, 1.0), (0.0, 1.0)], K.armor, n=14)
        A.box((x, 0.58, 0.0), (0.28, 0.24, 0.3), K.armor)
        A.box((x, 0.68, 0.0), (0.3, 0.02, 0.32), K.armor_dark)
        for i in range(4):
            A.box((x - 0.1 + 0.067 * i, 0.43, 0.06), (0.055, 0.08, 0.14), K.steel)
        A.cyl((x + s * 0.15, 0.6, 0), 0.05, 0.03, K.steel, axis="r", n=10)
        A.obj(pivot=(x, 1.62, 0), parent=rt)
        L = Part("Leg_" + name)
        x = s * 0.23
        L.lathe((x, 0, 0), [(0.0, 0.52), (0.13, 0.52), (0.14, 0.66), (0.12, 0.8), (0.0, 0.8)], K.steel, n=14)
        L.lathe((x, 0, 0), [(0.0, 0.2), (0.14, 0.2), (0.12, 0.42), (0.16, 0.46), (0.15, 0.52), (0.0, 0.52)], K.armor, n=14)
        # Ступенчатый сапог.
        L.box((x, 0.16, 0.03), (0.3, 0.1, 0.34), K.armor)
        L.box((x, 0.06, 0.05), (0.36, 0.1, 0.44), K.armor)
        L.box((x, 0.03, 0.3), (0.34, 0.06, 0.1), K.armor_dark)
        L.box((x, 0.11, 0.05), (0.37, 0.012, 0.45), K.armor_dark)
        L.obj(pivot=(x, 0.82, 0), parent=rt)
    G = Part("Gear")
    G.gear((0, 1.35, -0.36), 0.18, 12, 0.04, K.armor, axis="f")
    G.obj(pivot=(0, 1.35, -0.36), parent=rt)
    C = Part("Core")
    C.sphere((0, 1.33, 0.3), 0.12, K.core, n=16)
    C.box((0, 1.33, 0.37), (0.34, 0.09, 0.02), K.core)
    C.box((0, 1.33, 0.37), (0.09, 0.34, 0.02), K.core)
    C.obj(pivot=(0, 1.33, 0.31), parent=rt)
    S = Part("Shutter")
    # Заслонка с крестообразной прорезью: сквозь неё светит ядро.
    for dx, dy, w, h in ((0, 0.2, 0.44, 0.04), (0, -0.2, 0.44, 0.04), (0.2, 0, 0.04, 0.44), (-0.2, 0, 0.04, 0.44)):
        S.box((dx, 1.33 + dy, 0.4), (w, h, 0.05), K.steel)
    for dx in (-0.1075, 0.1075):
        for dy in (-0.1075, 0.1075):
            S.box((dx, 1.33 + dy, 0.4), (0.145, 0.145, 0.04), K.steel)
            S.sphere((dx * 1.75, 1.33 + dy * 1.75, 0.425), 0.016, K.armor_dark, n=6)
    S.cyl((0, 1.55, 0.4), 0.025, 0.46, K.armor_dark, axis="r", n=8)
    S.obj(pivot=(0, 1.55, 0.4), parent=rt)
    light_mark(rt, (0, 1.33, 0.5), "Magic")
    return rt


# ---------- Безликий ----------
FACELESS_TORSO = [(0.0, 0.88), (0.15, 0.88), (0.17, 0.95), (0.16, 1.05), (0.13, 1.18), (0.14, 1.3), (0.18, 1.45), (0.2, 1.58),
                  (0.2, 1.66), (0.16, 1.73), (0.09, 1.78), (0.04, 1.8), (0.0, 1.8)]
FACELESS_DEPTH = 0.62


def faceless_radius(y):
    """Радиус торса манекена на высоте y (по профилю FACELESS_TORSO)."""
    for (r0, y0), (r1, y1) in zip(FACELESS_TORSO, FACELESS_TORSO[1:]):
        if y0 <= y <= y1 and y1 > y0:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return 0.15


def faceless_crack(part, m, y, a, steps, seed, depth=FACELESS_DEPTH, back=False):
    """Ломаная трещина по поверхности торса: от точки (y, угол a) несколько отрезков вниз-вбок."""
    rnd = random.Random(seed)
    for _ in range(steps):
        dy = rnd.uniform(-0.09, 0.04)
        da = rnd.uniform(-14, 14)
        y2, a2 = y + dy, a + da
        ym, am = (y + y2) / 2, (a + a2) / 2
        r = faceless_radius(ym)
        x, z = math.sin(rad(am)) * r, math.cos(rad(am)) * r * depth
        length = math.hypot(dy, rad(da) * r)
        spin = math.degrees(math.atan2(rad(da) * r, dy)) * (-1 if back else 1)
        yaw = math.degrees(math.atan2(math.sin(rad(am)) * depth, math.cos(rad(am))))
        part.box((x, ym, z), (0.0032, length + 0.008, 0.004), m, yaw=yaw, spin=spin)
        y, a = y2, a2


def faceless_tatters(K, rt):
    """Рваная ткань у пояса, как на эскизе: два слоя полос, спереди и сзади длиннее, до середины бедра.
    Каждая полоса отдельный объект Tatter_NN, точка вращения на верхнем крае: её качает анимация из faceless_sway()."""
    rnd = random.Random(31)
    k = 0
    # (сколько, верх, отступ от тела, длина, ширина): нижний слой длиннее, верхний короче и поверх.
    for count, top, off, (h0, h1), w in ((16, 1.0, 0.004, (0.46, 0.62), 0.12), (14, 1.04, 0.02, (0.3, 0.44), 0.13)):
        for i in range(count):
            a = 360 * i / count + rnd.uniform(-6, 6) + (180 / count if off > 0.01 else 0)
            r = faceless_radius(top) + off
            p = (math.sin(rad(a)) * r, top, math.cos(rad(a)) * r * FACELESS_DEPTH)
            h = rnd.uniform(h0, h1) * (0.85 + 0.3 * abs(math.cos(rad(a))))
            k += 1
            T = Part("Tatter_%02d" % k)
            T.sheet(p, w * rnd.uniform(0.85, 1.2), h, K.tatters, seed=k * 1.7, wave=0.02, tatter=0.6, notch=rnd.uniform(0, 0.35),
                    nx=4, ny=8, yaw=-a + 180, tilt=-6 - 4 * (off > 0.01))
            o = T.obj(pivot=p, parent=rt)
            o["sway"] = (a, rnd.uniform(0, 2 * math.pi), h)


def faceless_sway(rt, frames=48):
    """Запекает покачивание ткани: петля 2 с (48 кадров при 24 к/с). Ключи на delta_rotation_euler сразу в осях Unity,
    потому что export() переводит оси через matrix_world. Возвращает функцию, которая снимает анимацию после экспорта."""
    sc = bpy.context.scene
    sc.render.fps, sc.frame_start, sc.frame_end = 24, 0, frames
    C = C_UNITY.to_3x3()
    Ci = C.inverted()
    parts = [o for o in rt.children if o.name.startswith("Tatter_")]
    for o in parts:
        a, ph, h = o["sway"]
        side = V(math.cos(rad(a)), 0, -math.sin(rad(a))).normalized()  # ось петли вдоль пояса
        up = V(0, 1, 0)
        amp = 5.0 + 6.0 * h  # длинные полосы качаются сильнее
        for f in range(frames + 1):
            t = 2 * math.pi * f / frames
            swing = rad(amp) * (0.7 * math.sin(t + ph) + 0.3 * math.sin(2 * t + 1.7 * ph))
            twist = rad(3.0) * math.sin(t + ph + 1.3)
            D = Matrix.Rotation(swing, 3, side) @ Matrix.Rotation(twist, 3, up)
            o.delta_rotation_euler = (C @ D @ Ci).to_euler()
            o.keyframe_insert("delta_rotation_euler", frame=f)

    def clear():
        for o in parts:
            o.animation_data_clear()
            o.delta_rotation_euler = (0, 0, 0)
        sc.frame_set(0)
    return clear


def faceless(K):
    """Манекен «Тринадцатого часа» по эскизу: яйцевидная голова без лица, шарниры, часы в груди, трещины, рваная ткань, листы вокруг."""
    rt = root("Faceless")
    random.seed(13)
    B = Part("Body")
    # Торс манекена и шея.
    B.lathe((0, 0, 0), FACELESS_TORSO, K.pale, n=28, s=(1, 1, FACELESS_DEPTH))
    B.lathe((0, 0, 0), [(0.0, 1.76), (0.034, 1.76), (0.03, 1.86), (0.033, 1.95), (0.0, 1.96)], K.pale, n=12)
    B.torus((0, 1.79, 0), 0.036, 0.006, K.pale_dark, axis="u", n=14, k=4)
    # Голова: гладкое яйцо, узкое снизу.
    B.lathe((0, 0, 0.005), [(0.0, 1.91), (0.06, 1.925), (0.105, 1.97), (0.125, 2.04), (0.125, 2.11), (0.11, 2.17), (0.075, 2.22),
                            (0.0, 2.245)], K.pale, n=24, s=(1, 1, 1.12))
    # Часы, вделанные в грудь: латунный корпус, циферблат, римские метки, стрелки у двенадцати.
    c = (0.0, 1.47, 0.0)
    front = faceless_radius(c[1]) * FACELESS_DEPTH
    R = 0.11
    B.cyl((0, c[1], front - 0.01), R + 0.012, 0.05, K.pale_dark, axis="f", n=32)
    B.cyl((0, c[1], front + 0.012), R, 0.012, K.dial, axis="f", n=32)
    B.torus((0, c[1], front + 0.02), R + 0.006, 0.013, K.brass, n=32, k=8)
    B.torus((0, c[1], front + 0.019), R * 0.8, 0.0025, K.bronze, n=28, k=4)
    z = front + 0.0195
    for i in range(12):
        a = 30 * i
        rr = R * 0.86
        bars = (2, 1, 2, 3, 3, 2, 1, 2, 3, 2, 1, 2)[i]
        for j in range(bars):
            off = (j - (bars - 1) / 2) * 0.006
            tx, ty = math.cos(rad(a)), -math.sin(rad(a))
            px = -(math.sin(rad(a)) * rr + tx * off)
            py = math.cos(rad(a)) * rr + ty * off
            B.box((px, c[1] + py, z), (0.0028, 0.016, 0.003), K.ink, spin=-a)
    for ang, length, width in ((-8.0, 0.055, 0.007), (118.0, 0.085, 0.0045)):
        dx, dy = -math.sin(rad(ang)) * length / 2, math.cos(rad(ang)) * length / 2
        B.box((dx, c[1] + dy, z + 0.003), (width, length, 0.003), K.ink, spin=-ang)
    B.cyl((0, c[1], z + 0.004), 0.008, 0.006, K.brass, axis="f", n=10)
    # Трещины по фарфору: от часов, на плечах, большая на спине.
    for y, a, n, sd in ((1.55, 25, 5, 1), (1.4, -28, 4, 2), (1.62, -40, 3, 3), (1.3, 40, 4, 4), (1.7, 60, 3, 5), (1.2, -60, 3, 6),
                        (1.05, 15, 2, 7), (1.68, -75, 3, 8)):
        faceless_crack(B, K.pale_dark, y, a, n, sd)
    for y, a, n, sd in ((1.66, 180, 6, 11), (1.62, 175, 4, 12), (1.6, 190, 4, 13), (1.45, 150, 3, 14), (1.3, 210, 3, 15)):
        faceless_crack(B, K.pale_dark, y, a, n, sd, back=True)
    B.box((0.0, 1.6, -faceless_radius(1.6) * FACELESS_DEPTH), (0.05, 0.07, 0.02), K.pale_dark, spin=20)
    B.box((0.01, 1.555, -faceless_radius(1.55) * FACELESS_DEPTH), (0.02, 0.06, 0.02), K.pale_dark, spin=-15)
    for y, a, n, sd in ((2.12, 30, 2, 21), (2.0, -50, 2, 22)):
        rnd = random.Random(sd)
        for k in range(n):
            yy = y - 0.04 * k
            aa = a + rnd.uniform(-10, 10)
            B.box((math.sin(rad(aa)) * 0.127, yy, math.cos(rad(aa)) * 0.14), (0.006, 0.05, 0.01), K.pale_dark, yaw=aa,
                  spin=rnd.uniform(-30, 30))
    # Собранная ткань на поясе: закрывает верх полос, край неровный.
    for y0, y1, off in ((0.985, 1.07, 0.012), (1.03, 1.085, 0.02)):
        prof = [(faceless_radius(y) + off + 0.006 * math.sin(y * 90), y) for y in (y0, (y0 + y1) / 2, y1)]
        B.lathe((0, 0, 0), [(0.0, y0)] + prof + [(0.0, y1)], K.tatters, n=28, s=(1, 1, FACELESS_DEPTH + 0.02))
    for i in range(10):
        a = 360 * i / 10 + 13
        r = faceless_radius(1.0) + 0.02
        B.sheet((math.sin(rad(a)) * r, 1.0, math.cos(rad(a)) * r * FACELESS_DEPTH), 0.1, 0.06, K.tatters, seed=40 + i, wave=0.01,
                tatter=0.7, nx=3, ny=3, yaw=-a + 180, tilt=-12)
    B.obj(parent=rt)
    faceless_tatters(K, rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.255
        xl = x + s * 0.02
        # Шар плеча, плечо, шар локтя, предплечье, шар запястья, костлявая кисть.
        A.sphere((x, 1.665, 0), 0.058, K.pale, n=14)
        A.lathe((x, 0, 0), [(0.0, 1.22), (0.034, 1.22), (0.041, 1.4), (0.045, 1.58), (0.0, 1.63)], K.pale, n=14)
        A.torus((x, 1.235, 0), 0.034, 0.004, K.pale_dark, axis="u", n=16, k=6)
        A.sphere(((x + xl) / 2, 1.2, 0), 0.04, K.pale, n=12)
        A.lathe((xl, 0, 0), [(0.0, 0.83), (0.027, 0.83), (0.034, 0.98), (0.035, 1.15), (0.0, 1.19)], K.pale, n=14)
        A.torus((xl, 0.85, 0), 0.027, 0.004, K.pale_dark, axis="u", n=16, k=6)
        A.sphere((xl, 0.81, 0), 0.028, K.pale, n=10)
        A.sphere((xl, 0.755, 0.0), 0.03, K.pale, n=10, s=(0.6, 1.3, 1.15))
        # Длинные костлявые пальцы, чуть согнуты вперёд.
        for z in (-0.03, -0.01, 0.01, 0.03):
            p0 = (xl, 0.725, z * 0.8)
            p1 = (xl + s * 0.004, 0.655, z * 1.1 + 0.004)
            p2 = (xl + s * 0.002, 0.585, z * 1.3 + 0.014)
            p3 = (xl - s * 0.004, 0.53, z * 1.4 + 0.03)
            p4 = (xl - s * 0.008, 0.495, z * 1.45 + 0.048)
            for q, qn, r in ((p0, p1, 0.0068), (p1, p2, 0.006), (p2, p3, 0.0052), (p3, p4, 0.0044)):
                A.rod(q, qn, r, K.pale, n=6)
            for q in (p1, p2, p3):
                A.sphere(q, 0.0088, K.pale, n=6)
        for q0, q1 in (((xl, 0.745, 0.03), (xl - s * 0.004, 0.69, 0.05)), ((xl - s * 0.004, 0.69, 0.05), (xl - s * 0.006, 0.64, 0.062))):
            A.rod(q0, q1, 0.0062, K.pale, n=6)
        A.obj(pivot=(x, 1.665, 0), parent=rt)
        L = Part("Leg_" + name)
        x = s * 0.09
        # Бедро, коленный шарнир, голень, щиколотка, гладкая стопа манекена.
        L.sphere((x, 0.86, 0), 0.07, K.pale, n=12)
        L.lathe((x, 0, 0), [(0.0, 0.47), (0.052, 0.47), (0.062, 0.6), (0.072, 0.78), (0.07, 0.86), (0.0, 0.88)], K.pale, n=14)
        L.torus((x, 0.475, 0), 0.052, 0.005, K.pale_dark, axis="u", n=14, k=4)
        L.sphere((x, 0.45, 0.005), 0.048, K.pale, n=12)
        L.lathe((x, 0, 0), [(0.0, 0.09), (0.036, 0.09), (0.046, 0.2), (0.054, 0.34), (0.048, 0.43), (0.0, 0.44)], K.pale, n=14)
        L.torus((x, 0.42, 0), 0.047, 0.004, K.pale_dark, axis="u", n=14, k=4)
        L.sphere((x, 0.085, 0.0), 0.034, K.pale, n=10)
        L.sphere((x, 0.04, 0.045), 0.055, K.pale, n=12, s=(0.82, 0.72, 1.9))
        L.box((x, 0.6, 0.061), (0.004, 0.08, 0.005), K.pale_dark, spin=s * 12)
        L.obj(pivot=(x, 0.82, 0), parent=rt)
    # Листы бумаги кружат вокруг (часть Shards: игра вращает её вокруг вертикали).
    Sh = Part("Shards")
    for k in range(11):
        a = 360 * k / 11 + random.uniform(-12, 12)
        r = random.uniform(0.45, 0.62)
        p = (math.sin(rad(a)) * r, random.uniform(1.1, 2.05), math.cos(rad(a)) * r * 0.85)
        w, h = random.uniform(0.07, 0.1), random.uniform(0.09, 0.12)
        yaw, tilt, spin = random.uniform(0, 180), random.uniform(-40, 40), random.uniform(-60, 60)
        Sh.box(p, (w, h, 0.003), K.page, yaw=yaw, tilt=tilt, spin=spin)
    Sh.obj(pivot=(0, 1.75, 0), parent=rt)
    return rt


# ---------- Забытый ----------
# Профиль фарфорового шлема-колокола: (радиус, высота) от края вниз до макушки.
GHOST_HELM = [(0.19, 1.84), (0.186, 1.92), (0.178, 2.06), (0.168, 2.18), (0.145, 2.27), (0.1, 2.33), (0.05, 2.355), (0.0, 2.362)]


def helm_at(a, y, out=0.0):
    """Точка на шлеме Забытого: угол a от фронта (градусы, вправо), высота y; и наклон поверхности."""
    for (r0, y0), (r1, y1) in zip(GHOST_HELM, GHOST_HELM[1:]):
        if y0 <= y <= y1:
            k = (y - y0) / (y1 - y0)
            r = r0 + (r1 - r0) * k + out
            return (math.sin(rad(a)) * r, y, math.cos(rad(a)) * r), -math.degrees(math.atan2(r0 - r1, y1 - y0))
    r = GHOST_HELM[0][0] + out
    return (math.sin(rad(a)) * r, y, math.cos(rad(a)) * r), 0.0


def skirt(P, y0, r0, y1, r1, m, n=24, ny=8, jag=0.4, seed=0, wave=0.018):
    """Рваный подол вокруг оси: сверху кольцо r0 на y0, книзу расширяется к r1 на y1; низ острыми клиньями. Двусторонний."""
    rnd = random.Random(seed)
    full = y0 - y1
    drop = []
    for i in range(n):
        d = full * (1 - jag * rnd.random())
        if i % 2:
            d *= 1 - jag * (0.25 + 0.5 * rnd.random())
        drop.append(d)
    turn = [360.0 * (i + 0.3 * (rnd.random() - 0.5)) / n for i in range(n)]
    bm = bmesh.new()
    outer, inner = [], []
    for j in range(ny + 1):
        t = j / ny
        ro, ri = [], []
        for i in range(n):
            a = rad(turn[i])
            d = drop[i] * t
            r = r0 + (r1 - r0) * d / full + wave * (math.sin(a * 7 + seed + t * 3) + 0.5 * math.sin(a * 13 - seed)) * min(1, t * 2)
            y = y0 - d
            ro.append(bm.verts.new(V(math.sin(a) * r, y, math.cos(a) * r)))
            ri.append(bm.verts.new(V(math.sin(a) * (r - 0.004), y, math.cos(a) * (r - 0.004))))
        outer.append(ro)
        inner.append(ri)
    for j in range(ny):
        for i in range(n):
            k = (i + 1) % n
            bm.faces.new((outer[j][i], outer[j][k], outer[j + 1][k], outer[j + 1][i]))
            bm.faces.new((inner[j + 1][i], inner[j + 1][k], inner[j][k], inner[j][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    P.add(bm, m)


def letter(P, p, K, yaw=0.0, tilt=0.0, spin=0.0, w=0.17, h=0.22, seed=0, clock=False):
    """Старое письмо: лист с рядами строк с обеих сторон; clock рисует циферблат вместо части строк."""
    base = M(p, yaw=yaw, tilt=tilt, spin=spin)
    rnd = random.Random(seed)

    def piece(c, s, m, turn=0.0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        P.add(bm, m, base @ Matrix.Translation(V(*c)) @ Matrix.Rotation(rad(-turn), 4, "Y")
              @ Matrix.Diagonal((s[0], s[2], s[1], 1.0)))

    piece((0, 0, 0), (w, h, 0.004), K.letter)
    rows = int((h - 0.05) / 0.022)
    for side in (-1, 1):
        for i in range(rows):
            y = h / 2 - 0.03 - i * 0.022
            if clock and side == 1 and y < 0.02:
                break
            L = (w - 0.04) * (0.55 + 0.45 * rnd.random())
            piece((-(w - 0.04) / 2 + L / 2, y, side * 0.0025), (L, 0.004, 0.001), K.ink)
    if clock:
        c, R = (0, -h * 0.22, 0.0025), min(w, h) * 0.28
        for k in range(24):
            a = rad(15 * k)
            piece((c[0] + math.sin(a) * R, c[1] + math.cos(a) * R, c[2]), (0.012 if k % 2 else 0.007, 0.003, 0.001), K.ink, turn=-15 * k + 90)
        piece((c[0] + 0.25 * R * 0.7, c[1] + 0.43 * R * 0.7, c[2]), (0.003, R * 0.9, 0.001), K.ink, turn=30)
        piece((c[0] - 0.4 * R * 0.5, c[1] + 0.2 * R * 0.5, c[2]), (0.003, R * 0.55, 0.001), K.ink, turn=-63)


def forgotten(K):
    """Призрак из забытых писем: фарфоровый колокол-шлем с маской из ромбов, под ним фиолетовое кольцо души,
    длинный рваный полупрозрачный балахон, тонкие руки на шарнирах с пальцами-спицами, вокруг кружат письма."""
    rt = root("Forgotten")
    random.seed(13)
    B = Part("Body")
    # Шлем-колокол, губа по краю и трещины.
    B.lathe((0, 0, 0), GHOST_HELM, K.porcelain, n=28)
    B.torus((0, 1.846, 0), 0.19, 0.011, K.porcelain_dark, axis="u", n=28, k=6)
    rnd = random.Random(7)
    for a0, y0, dy in ((-150, 2.3, -1), (35, 1.85, 1), (-40, 1.86, 1), (120, 1.85, 1), (175, 2.33, -1), (70, 2.28, -1), (-95, 1.85, 1)):
        pts, a, y = [], a0, y0
        for _ in range(5):
            pts.append(helm_at(a, y, 0.002)[0])
            a += rnd.uniform(-12, 12)
            y += dy * rnd.uniform(0.03, 0.06)
            y = min(max(y, 1.85), 2.34)
        B.tube(pts, 0.0035, K.helm_crack, k=4)
    # Маска: верхний ряд из трёх ромбов, нижний из двух; в нижних горят глаза.
    for x, y, s in ((-0.07, 2.2, 0.07), (0.0, 2.205, 0.07), (0.07, 2.2, 0.07), (-0.048, 2.12, 0.086), (0.048, 2.12, 0.086)):
        a = math.degrees(math.asin(x / 0.17))
        p, tl = helm_at(a, y, 0.002)
        B.box(p, (s, s, 0.012), K.mist_dark, yaw=a, tilt=tl, spin=45)
    for x in (-0.048, 0.048):
        a = math.degrees(math.asin(x / 0.17))
        p, tl = helm_at(a, 2.116, 0.008)
        B.sphere(p, 0.018, K.eye, n=10, s=(1, 0.8, 0.5))
    # Кольцо души под шлемом.
    B.torus((0, 1.826, 0), 0.165, 0.018, K.soul, axis="u", n=32, k=8)
    B.cyl((0, 1.832, 0), 0.168, 0.008, K.soul, n=28)
    # Полупрозрачное тело и слои рваного балахона.
    # Все слои растут от плеч, поэтому видны только рваные края разной длины, без ступенек.
    B.lathe((0, 0, 0), [(0.0, 0.9), (0.2, 0.95), (0.21, 1.4), (0.2, 1.64), (0.15, 1.77), (0.0, 1.82)], K.mist_core, n=18)
    B.obj(parent=rt)
    # Балахон отдельной частью: точка вращения под кольцом, чтобы он мог раскачиваться и развеваться.
    Cl = Part("Cloak")
    skirt(Cl, 1.8, 0.15, 0.0, 0.32, K.mist_hem, n=26, ny=12, jag=0.42, seed=3, wave=0.03)
    skirt(Cl, 1.79, 0.165, 0.3, 0.33, K.mist, n=22, ny=10, jag=0.5, seed=1, wave=0.03)
    skirt(Cl, 1.78, 0.18, 0.72, 0.31, K.mist, n=18, ny=8, jag=0.55, seed=2, wave=0.025)
    skirt(Cl, 1.77, 0.19, 1.25, 0.27, K.mist, n=14, ny=5, jag=0.5, seed=4, wave=0.02)
    Cl.obj(pivot=(0, 1.78, 0), parent=rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.25
        # Плечевой шарнир со светящимся ободком.
        A.sphere((x, 1.7, 0), 0.05, K.porcelain_dark, n=12)
        A.torus((x + s * 0.012, 1.7, 0), 0.055, 0.007, K.soul, axis="r", n=18, k=5)
        # Плечо, локоть, предплечье.
        A.tube([(x + s * 0.02, 1.68, 0), (x + s * 0.1, 1.4, 0.02)], 0.034, K.porcelain, k=10)
        A.sphere((x + s * 0.105, 1.375, 0.022), 0.04, K.porcelain_dark, n=10)
        A.torus((x + s * 0.105, 1.375, 0.022), 0.04, 0.006, K.cuff, axis="u", n=14, k=4)
        A.tube([(x + s * 0.11, 1.35, 0.025), (x + s * 0.15, 1.09, 0.05)], 0.031, K.porcelain, k=10)
        # Манжета и кисть: пять длинных пальцев-спиц веером.
        w = (x + s * 0.152, 1.07, 0.052)
        A.torus(w, 0.038, 0.013, K.cuff, axis="u", n=16, k=5)
        A.cyl((w[0], 1.06, w[2]), 0.035, 0.035, K.cuff, n=14)
        A.cyl((w[0], 1.03, w[2]), 0.028, 0.04, K.porcelain_dark, n=12)
        for j in range(5):
            ang = rad(-70 + 35 * j)
            dx, dz = math.sin(ang) * 0.02 * s, math.cos(ang) * 0.02
            base = (w[0] + dx, 1.01, w[2] + dz)
            A.tube([base, (w[0] + dx * 2.2, 0.88, w[2] + dz * 2.2 + 0.01), (w[0] + dx * 2.6, 0.73, w[2] + dz * 1.8 + 0.015)], 0.0055,
                   K.porcelain, k=5)
            A.sphere((w[0] + dx * 2.2, 0.88, w[2] + dz * 2.2 + 0.01), 0.008, K.porcelain_dark, n=6)
        if s > 0:
            # Медное кольцо, подвешенное к правому плечу.
            A.torus((x - 0.03, 1.66, 0.13), 0.032, 0.006, K.brass, axis="f", n=18, k=5)
        A.obj(pivot=(x, 1.7, 0), parent=rt)
    # Кружат вокруг: шесть писем (одно с часами), клочки бумаги и световые росчерки.
    M_ = root("Memories", (0, 0, 0), rt)
    heights = (1.85, 1.15, 1.6, 0.95, 1.95, 1.35)
    for k in range(6):
        a = 60 * k + 15
        p = (math.sin(rad(a)) * 0.72, heights[k], math.cos(rad(a)) * 0.72)
        P = Part("Memory_%d" % (k + 1))
        letter(P, p, K, yaw=a + 90 + random.uniform(-30, 30), tilt=random.uniform(-25, 25), spin=random.uniform(-35, 35),
               w=0.15 + 0.04 * random.random(), h=0.2 + 0.04 * random.random(), seed=k, clock=k == 1)
        P.obj(pivot=p, parent=M_)
    Pg = Part("Pages")
    for k in range(7):
        a = 51 * k + 40
        r = random.uniform(0.6, 0.95)
        Pg.box((math.sin(rad(a)) * r, random.uniform(0.6, 1.75), math.cos(rad(a)) * r), (0.07, 0.09, 0.003), K.letter,
               yaw=random.uniform(0, 180), tilt=random.uniform(-40, 40), spin=random.uniform(0, 90))
    Pg.obj(pivot=(0, 1.4, 0), parent=M_)
    Wi = Part("Wisps")
    for k in range(9):
        R = random.uniform(0.4, 0.62)
        y = random.uniform(0.8, 2.1)
        a0, span, rise = random.uniform(0, 360), random.uniform(30, 70), random.choice((-1, 1)) * random.uniform(0.25, 0.6)
        pts = [(math.sin(rad(a0 + span * t / 9)) * R, y + rise * t / 9, math.cos(rad(a0 + span * t / 9)) * R) for t in range(10)]
        Wi.tube(pts, 0.0025, K.wisp, k=4)
    Wi.obj(pivot=(0, 1.4, 0), parent=M_)
    light_mark(rt, (0, 1.8, 0), "Magic")
    return rt


def preview_forgotten(out, enemies, K):
    """Снимки одного Забытого спереди, сбоку, сзади и крупно, как на эскизе."""
    os.makedirs(out, exist_ok=True)
    top = root("Stage")
    for e in enemies[:2]:
        for o in [e, *e.children_recursive]:
            o.hide_render = True
    ghost = enemies[2]
    ghost.parent = top
    ghost.location = V(0, 0.25, 0)
    Fl = Part("Floor")
    Fl.box((0, -0.05, 0), (12, 0.1, 12), K.stone_dark)
    Fl.box((0, 4, -3.5), (12, 8, 0.2), K.stone_dark)
    Fl.obj(parent=top)
    cfg = {
        "world": (0.012, 0.008, 0.009),
        "fog": ((0, 1.5, 0), (8, 4, 8), 0.004),
        "fog_color": (0.85, 0.75, 0.9),
        "areas": [((-2.5, 3.2, 3.5), (0, 1.4, 0), 320, (1.0, 0.85, 0.7), 2.5),
                  ((2.8, 2.2, 2.5), (0, 1.3, 0), 140, (0.75, 0.65, 1.0), 2.5),
                  ((0, 3.0, -3.0), (0, 1.6, 0), 450, (0.7, 0.6, 1.0), 3.0)],
        "points": [((0, 1.85, 0.0), 6, (0.75, 0.6, 1.0), 0.1), ((0, 0.6, 0.0), 12, (0.75, 0.6, 1.0), 0.2)],
        "magic": 0, "exposure": 0.0, "samples": 64,
        "shots": [("forgotten_front", (0, 1.45, 5.4), (0, 1.3, 0), 36),
                  ("forgotten_side", (5.4, 1.45, 0), (0, 1.3, 0), 36),
                  ("forgotten_back", (0, 1.45, -3.25), (0, 1.3, 0), 22),
                  ("forgotten_head", (0.55, 2.5, 1.8), (0, 2.3, 0), 50)],
    }
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "forgotten.blend"))
    render(out, top, {}, cfg, fast="--fast" in sys.argv)


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    extra_materials(K)
    enemies = [clockwork(K), faceless(K), forgotten(K)]
    bpy.context.view_layer.update()
    os.makedirs(fbx, exist_ok=True)
    for e in enemies:
        clear = faceless_sway(e) if e.name == "Faceless" else None
        # Один клип на всю модель и только каналы, которые меняются: руки и ноги игра двигает сама.
        anim = dict(bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=False,
                    bake_anim_simplify_factor=0.5) if clear else {"bake_anim": False}
        export(os.path.join(fbx, e.name + ".fbx"), e, **anim)
        if clear:
            clear()
        print("ENEMY", e.name, count_tris(e))
    if len(args) > 1 and "--forgotten" in sys.argv:
        preview_forgotten(os.path.abspath(args[1]), enemies, K)
    elif len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        top = root("Lineup")
        for e, r in zip(enemies, (-1.6, 0.0, 1.6)):
            e.parent = top
            e.location = V(r, 0, 0)
        forg = enemies[2]
        forg.location = V(1.6, 0.25, 0)
        Fl = Part("Floor")
        Fl.box((0, -0.05, 0), (12, 0.1, 12), K.stone_dark)
        Fl.box((0, 4, -3.5), (12, 8, 0.2), K.stone_dark)
        Fl.obj(parent=top)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "enemies.blend"))
        cfg = {
            "world": (0.03, 0.035, 0.045),
            "fog": ((0, 1.5, 0), (8, 4, 8), 0.004),
            "areas": [((-2.5, 3.5, 4), (0, 1.2, 0), 700, (1.0, 0.85, 0.7), 3.0),
                      ((3.0, 2.5, 3), (0, 1.2, 0), 300, (0.6, 0.75, 1.0), 3.0),
                      ((0, 3.5, -3), (0, 1.5, 0), 500, (0.7, 0.8, 1.0), 4.0)],
            "magic": 15, "exposure": 0.2, "samples": 128,
            "shots": [("enemies_front", (0, 1.3, 6.5), (0, 1.15, 0), 35),
                      ("enemies_angle", (-4.5, 1.8, 4.5), (0, 1.1, 0), 32),
                      ("enemies_back", (3.5, 1.6, -4.0), (0, 1.2, 0), 32)],
        }
        render(out, top, {}, cfg, fast="--fast" in sys.argv)


if __name__ == "__main__":  # clockwork_anim.py берёт отсюда модели, не запуская сборку
    main()
