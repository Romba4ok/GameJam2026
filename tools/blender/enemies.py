"""Строит врагов: Часовой, Безликий, Забытый. Экспорт FBX и превью.

Запуск:
  blender -b --factory-startup --python enemies.py -- <папка FBX> [<папка превью и .blend>] [--fast]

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
    K.ooze = material("EN_FacelessOoze", "0B0908", rough=0.12)
    K.ember = material("EN_FacelessEmber", "752E35", glow="C2303C", strength=4.0)
    K.tatters = material("EN_FacelessRag", "1E1B19", rough=0.95)
    K.page = material("EN_Page", "D9C49A", rough=0.85)
    K.rag = material("EN_Rag", "34383F", rough=0.95)
    K.crack = material("EN_TimeCrack", "5CAFCF", glow="5CAFCF", strength=6.0)
    K.mist = material("EN_Mist", "6F7A9E", rough=0.6, glow="8966B5", strength=0.8, alpha=0.35)
    K.mist_dark = material("EN_MistDark", "0E0B16", rough=0.9)
    K.eye = material("EN_GhostEye", "B9A0E8", glow="B9A0E8", strength=8.0)
    K.photo = material("EN_Photo", "8A8274", rough=0.6, glow="D7C5A1", strength=0.4)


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
FACELESS_WAIST = (0, 1.0, 0)  # точка наклона корпуса: на уровне пояса, чтобы ткань у пояса не расходилась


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


# Клипы Безликого на одной шкале кадров (24 к/с); в Unity режутся по этим границам (Legacy, см. README_enemies.md).
FACELESS_CLIPS = {"Sway": (0, 48), "Walk": (50, 98), "Attack": (100, 130)}  # между клипами пустой кадр


FACELESS_JOINTS = ("Body", "Head", "Arm_L", "Arm_R", "Forearm_L", "Forearm_R", "Leg_L", "Leg_R", "Shin_L", "Shin_R")


def _ease(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def _jitter(f, part, amp):
    """Мелкая дрожь сломанной куклы: детерминированный шум, повторяется каждые 48 кадров (петли не рвутся)."""
    k = (f % 48) + 7 * sum(map(ord, part))
    return amp * (math.sin(k * 2.17) * 0.6 + math.sin(k * 5.3 + 1.1) * 0.4)


def _snaps(f, keys, length):
    """Рывки: значение держится до следующего ключа и перескакивает за 1 кадр. keys: [(кадр, (вперёд, вбок, вокруг))]."""
    f = f % length
    cur = keys[-1][1]
    prev = keys[-1][1]
    for k, v in keys:
        if f >= k:
            prev, cur = cur, v
            start = k
    t = min(1.0, f - start) if f >= keys[0][0] else 1.0
    return tuple(p + (c - p) * t for p, c in zip(prev, cur))


WIND_UP, WIND_YAW, WIND_FOLD = 120, 35, -95  # замах удара: подъём плеча, разворот влево, сгиб локтя


def faceless_pose(f):
    """Поза на кадре f: {часть: (вперёд, вбок, вокруг вертикали)} в градусах, повороты в своей точке вращения.
    Вперёд: низ части уходит в +f (у корпуса и головы минус — наклон вперёд). Вбок: низ уходит в +r. Вокруг: + поворачивает перёд влево."""
    pose = {}
    s0, s1 = FACELESS_CLIPS["Sway"]
    w0, w1 = FACELESS_CLIPS["Walk"]
    a0, a1 = FACELESS_CLIPS["Attack"]
    if s0 <= f <= s1:
        # Стойка: сутулится, голова свёрнута набок, плечи вразнобой; дважды за петлю голова дёргается и замирает.
        k = f - s0
        head = _snaps(k, [(0, (-12, 26, 8)), (17, (-4, -18, -24)), (20, (-12, 26, 8)), (33, (-20, 34, 14)), (36, (-12, 26, 8))],
                      s1 - s0)
        pose["Head"] = tuple(h + _jitter(f, "IdleHead" + str(i), 1.2) for i, h in enumerate(head))
        pose["Body"] = (-9 + _jitter(f, "IdleBody", 0.6), 3, -4)
        pose["Arm_L"] = (7, -3, 0)
        pose["Forearm_L"] = (10 + _jitter(f, "IdleFl", 2.0), 0, 0)
        twitch = 22 if 26 <= k < 28 else 0
        pose["Arm_R"] = (4, 5, 0)
        pose["Forearm_R"] = (22 + twitch + _jitter(f, "IdleFr", 2.5), -4, 0)
        pose["Leg_L"] = (3, 0, 0)
        pose["Shin_L"] = (-6, 0, 0)
        pose["Leg_R"] = (-2, 0, 0)
    elif w0 <= f <= w1:
        # Быстрая ходьба сломанной куклы: 4 цикла за 2 с, широкий шаг, рывок-замирание-рывок в каждом шаге.
        k = f - w0
        steps = 8 * k / (w1 - w0)
        n, p = int(steps), steps - int(steps)
        if p < 0.4:
            q = 0.72 * _ease(p / 0.4)
        elif p < 0.62:
            q = 0.72 + 0.03 * (p - 0.4) / 0.22
        else:
            q = 0.75 + 0.25 * _ease((p - 0.62) / 0.38)
        g = math.pi * (n + q)
        leg = 32 * math.cos(g)
        pose["Leg_L"] = (leg + _jitter(f, "Leg_L", 1.5), 0, 0)
        pose["Leg_R"] = (-leg + _jitter(f, "Leg_R", 1.5), 0, 0)
        pose["Shin_L"] = (-6 - 55 * max(0.0, -math.sin(g)), 0, 0)
        pose["Shin_R"] = (-6 - 55 * max(0.0, math.sin(g)), 0, 0)
        # Корпус: наклон вперёд, переваливается с ноги на ногу и подкручивается.
        pose["Body"] = (-17 + 3 * abs(math.sin(g)) + _jitter(f, "Body", 1.2), 6 * math.sin(g), 7 * math.sin(g) + _jitter(f, "BodyY", 2))
        # Голова: свёрнута набок и дёргается рывками.
        head = _snaps(k, [(0, (-10, 22, 0)), (9, (-24, -14, 28)), (14, (-8, 26, -6)), (27, (12, 34, -22)), (31, (-12, 20, 4)),
                          (39, (-20, -26, 12)), (43, (-10, 22, 0))], w1 - w0)
        pose["Head"] = tuple(h + _jitter(f, "Head" + str(i), 2.5) for i, h in enumerate(head))
        # Левая рука висит плетью и болтается с опозданием, правая тянется вперёд к жертве и подёргивается.
        pose["Arm_L"] = (14 * math.sin(g + 1.2) + 4, -8, 0)
        pose["Forearm_L"] = (18 + 16 * math.sin(g + 2.4), 0, 0)
        tw = _snaps(k, [(0, (0, 0, 0)), (6, (14, 6, 0)), (8, (0, 0, 0)), (22, (-10, 10, 8)), (25, (0, 0, 0)), (35, (18, -4, 0)),
                        (37, (0, 0, 0))], w1 - w0)
        pose["Arm_R"] = (48 + 6 * math.sin(g) + tw[0], 10 + tw[1], -10 + tw[2])
        pose["Forearm_R"] = (28 + _jitter(f, "Fr", 4), -6, 0)
    elif a0 <= f <= a1:
        # Удар правой наотмашь: резкий замах поперёк груди (5 кадров), дрожь в напряжении, хлёст вправо на 12-15 кадре
        # (замах в игре 0.55 с), застывает в вывернутой позе, рывком возвращается.
        k = f - a0
        wind = _ease(k / 5.0)
        hit = _ease((k - 12) / 3.0)
        back = _ease((k - 24) / 6.0)
        hold = 1 - back
        tr = _jitter(f, "Tr", 2.0) * (1 if 5 <= k < 12 else 0.5 if 15 <= k < 24 else 0)
        # Замах: локоть вверх-вперёд над плечом, кисть заносится к левому плечу перед лицом, а не сквозь грудь.
        yaw_r = (WIND_YAW * wind - (WIND_YAW + 120) * hit) * hold
        pose["Arm_R"] = ((WIND_UP * wind + (85 - WIND_UP) * hit) * hold + tr, 0, yaw_r)
        pose["Forearm_R"] = (0, (WIND_FOLD * wind - WIND_FOLD * hit) * hold + tr, 0)
        pose["Body"] = ((-6 * wind - 10 * hit) * hold, (-4 * hit) * hold, (30 * wind - 68 * hit) * hold + tr)
        pose["Head"] = ((-10 * wind + 18 * hit) * hold, (24 * wind - 58 * hit) * hold + tr, (-20 * wind + 55 * hit) * hold)
        pose["Arm_L"] = ((-10 * wind - 18 * hit) * hold, (-10 * hit) * hold, 0)
        pose["Forearm_L"] = ((10 + 30 * hit) * hold, 0, 0)
        step = (20 * hit) * hold
        pose["Leg_L"] = (step - 4 * wind * hold, 0, 0)
        pose["Shin_L"] = (-10 * hit * hold, 0, 0)
        pose["Leg_R"] = (-12 * hit * hold, 0, 0)
        pose["Shin_R"] = (-14 * hit * hold, 0, 0)
    return pose


def faceless_sway(rt):
    """Запекает клипы Безликого: качание ткани по всей шкале (петля 48 кадров), позы суставов в Walk и Attack.
    Полосы ткани отходят от ног: бедро, ушедшее вперёд или назад, не пробивает ткань.
    Ключи на delta_rotation_euler сразу в осях Unity, потому что export() переводит оси через matrix_world.
    Возвращает функцию, которая снимает анимацию после экспорта."""
    frames = 48
    end = max(e for _, e in FACELESS_CLIPS.values())
    sc = bpy.context.scene
    sc.render.fps, sc.frame_start, sc.frame_end = 24, 0, end
    C = C_UNITY.to_3x3()
    Ci = C.inverted()
    up, right, fwd = V(0, 1, 0), V(1, 0, 0), V(0, 0, -1)  # fwd: оси игры левые, как в Unity, так «вбок +» уводит низ в +r
    tatters = [o for o in rt.children if o.name.split(".")[0].startswith("Tatter_")]
    for o in tatters:
        a, ph, h = o["sway"]
        side = V(math.cos(rad(a)), 0, -math.sin(rad(a))).normalized()  # ось петли вдоль пояса; + уводит низ наружу
        amp = 5.0 + 6.0 * h  # длинные полосы качаются сильнее
        for f in range(end + 1):
            t = 2 * math.pi * f / frames
            boost = 1.6 if FACELESS_CLIPS["Walk"][0] <= f <= FACELESS_CLIPS["Walk"][1] else 1.0
            sway = amp * boost * (0.7 * math.sin(t + ph) + 0.3 * math.sin(2 * t + 1.7 * ph))
            pose = faceless_pose(f)
            push = 0.0
            for leg, sgn in (("Leg_L", -1), ("Leg_R", 1)):
                ang = pose.get(leg, (0, 0, 0))[0]
                near = 0.65 + 0.35 * sgn * math.sin(rad(a))           # полосы со стороны этой ноги отходят сильнее
                out = ang * math.cos(rad(a)) if math.cos(rad(a)) > 0 else -ang * -math.cos(rad(a))
                push = max(push, near * out * 1.15 + (4 if out > 2 else 0))
            swing = rad(max(sway, push + sway * 0.4) if push > 0 else sway)
            twist = rad(3.0) * math.sin(t + ph + 1.3)
            D = Matrix.Rotation(swing, 3, side) @ Matrix.Rotation(twist, 3, up)
            o.delta_rotation_euler = (C @ D @ Ci).to_euler()
            o.keyframe_insert("delta_rotation_euler", frame=f)
    pages = [o for o in rt.children_recursive if o.name.split(".")[0].startswith("Page_")]
    starts = sorted(b for b, _ in FACELESS_CLIPS.values())
    for o in pages:
        a0, r0, y0, seed = o["fly"]
        rnd = random.Random(seed)
        sign = rnd.choice((-1, 1))
        A1, A2 = sign * rnd.uniform(70, 140), rnd.uniform(-50, 50)
        ph = [rnd.uniform(0, 2 * math.pi) for _ in range(7)]
        axis = V(rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)).normalized()
        turns = rnd.choice((-1, 1)) * rnd.choice((1, 1, 2))
        p0 = V(math.sin(rad(a0)) * r0, y0, math.cos(rad(a0)) * r0 * 0.85)
        for f in range(end + 1):
            u = f - max(b for b in starts if b <= f)     # время внутри своего клипа: у каждого клипа своя петля
            w = 2 * math.pi * u / frames
            th = A1 * math.sin(w + ph[0]) + A2 * math.sin(2 * w + ph[1])
            r = r0 + 0.08 * math.sin(w + ph[2])
            y = y0 + 0.12 * math.sin(2 * w + ph[3]) + 0.05 * math.sin(3 * w + ph[4])
            a = a0 + th
            pos = V(math.sin(rad(a)) * r, y, math.cos(rad(a)) * r * 0.85)
            o.delta_location = C @ (pos - p0)
            D = (Matrix.Rotation(rad(th), 3, up) @ Matrix.Rotation(2 * math.pi * turns * u / frames, 3, axis)
                 @ Matrix.Rotation(rad(25 * math.sin(4 * w + ph[5])), 3, right))
            o.delta_rotation_euler = (C @ D @ Ci).to_euler()
            o.keyframe_insert("delta_location", frame=f)
            o.keyframe_insert("delta_rotation_euler", frame=f)
    joints = [o for o in rt.children_recursive if o.name.split(".")[0] in FACELESS_JOINTS]
    for o in joints:
        name = o.name.split(".")[0]
        for f in range(end + 1):
            pf, ps, py = faceless_pose(f).get(name, (0, 0, 0))
            D = Matrix.Rotation(rad(py), 3, up) @ Matrix.Rotation(rad(pf), 3, right) @ Matrix.Rotation(rad(ps), 3, fwd)
            o.delta_rotation_euler = (C @ D @ Ci).to_euler()
            o.keyframe_insert("delta_rotation_euler", frame=f)
    parts = tatters + joints + pages

    def clear():
        for o in parts:
            o.animation_data_clear()
            o.delta_rotation_euler = (0, 0, 0)
            o.delta_location = (0, 0, 0)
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
    # Голова: гладкое яйцо, узкое снизу. Отдельная часть Head (кивки и рывки), трещины на ней ниже.
    Hd = Part("Head")
    Hd.lathe((0, 0, 0.005), [(0.0, 1.91), (0.06, 1.925), (0.105, 1.97), (0.125, 2.04), (0.125, 2.11), (0.11, 2.17), (0.075, 2.22),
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
    # Треснувшее стекло: лучи от точки удара у «двух часов».
    hit = (-0.045, c[1] + 0.035)
    for ang, ln in ((10, 0.07), (75, 0.05), (140, 0.09), (200, 0.06), (260, 0.1), (320, 0.05)):
        dx, dy = -math.sin(rad(ang)) * ln / 2, math.cos(rad(ang)) * ln / 2
        B.box((hit[0] + dx, hit[1] + dy, z + 0.008), (0.002, ln, 0.002), K.ink, spin=-ang)
    # Из-под корпуса часов сочится чёрное масло и стекает к поясу.
    for x0, ln, w in ((-0.05, 0.3, 0.014), (0.015, 0.4, 0.011), (0.07, 0.22, 0.012)):
        y = c[1] - R * 0.85
        for k in range(6):
            y2 = y - ln / 6
            ym = (y + y2) / 2
            xx = x0 + 0.008 * math.sin(k * 1.7 + x0 * 40)
            zz = math.sqrt(max(faceless_radius(ym) ** 2 - xx * xx, 0.0)) * FACELESS_DEPTH + 0.002
            B.box((xx, ym, zz), (w * (1 - k / 8), ln / 6 + 0.006, 0.004), K.ooze)
            y = y2
        B.sphere((xx, y, zz + 0.002), w * 0.45, K.ooze, n=8, s=(1, 1.4, 0.5))
    # Трещины по фарфору: от часов, на плечах, большая на спине.
    for y, a, n, sd in ((1.55, 25, 5, 1), (1.4, -28, 4, 2), (1.62, -40, 3, 3), (1.3, 40, 4, 4), (1.7, 60, 3, 5), (1.2, -60, 3, 6),
                        (1.05, 15, 2, 7), (1.68, -75, 3, 8)):
        faceless_crack(B, K.pale_dark, y, a, n, sd)
    for y, a, n, sd in ((1.66, 180, 6, 11), (1.62, 175, 4, 12), (1.6, 190, 4, 13), (1.45, 150, 3, 14), (1.3, 210, 3, 15)):
        faceless_crack(B, K.pale_dark, y, a, n, sd, back=True)
    # Скол на спине: тёмный провал в оболочке, внутри ржавые шестерни, по краю зубцы фарфора.
    zb = -faceless_radius(1.6) * FACELESS_DEPTH
    B.sphere((0.0, 1.6, zb + 0.01), 0.075, K.pale_dark, n=14, s=(1, 1.25, 0.35))
    B.gear((0.02, 1.62, zb - 0.012), 0.04, 9, 0.012, K.bronze, axis="f")
    B.gear((-0.035, 1.57, zb - 0.006), 0.028, 7, 0.012, K.brass, axis="f")
    for i in range(10):
        a = 36 * i
        B.box((math.sin(rad(a)) * 0.078, 1.6 + math.cos(rad(a)) * 0.095, zb - 0.002), (0.022, 0.035, 0.008), K.pale,
              spin=-a + random.uniform(-25, 25))
    # Собранная ткань на поясе: закрывает верх полос, край неровный.
    for y0, y1, off in ((0.985, 1.07, 0.012), (1.03, 1.085, 0.02)):
        prof = [(faceless_radius(y) + off + 0.006 * math.sin(y * 90), y) for y in (y0, (y0 + y1) / 2, y1)]
        B.lathe((0, 0, 0), [(0.0, y0)] + prof + [(0.0, y1)], K.tatters, n=28, s=(1, 1, FACELESS_DEPTH + 0.02))
    for i in range(10):
        a = 360 * i / 10 + 13
        r = faceless_radius(1.0) + 0.02
        B.sheet((math.sin(rad(a)) * r, 1.0, math.cos(rad(a)) * r * FACELESS_DEPTH), 0.1, 0.06, K.tatters, seed=40 + i, wave=0.01,
                tatter=0.7, nx=3, ny=3, yaw=-a + 180, tilt=-12)
    for y, a, n, sd in ((2.12, 30, 2, 21), (2.0, -50, 2, 22)):
        rnd = random.Random(sd)
        for k in range(n):
            yy = y - 0.04 * k
            aa = a + rnd.uniform(-10, 10)
            Hd.box((math.sin(rad(aa)) * 0.127, yy, math.cos(rad(aa)) * 0.14), (0.006, 0.05, 0.01), K.pale_dark, yaw=aa,
                  spin=rnd.uniform(-30, 30))
    body = B.obj(pivot=FACELESS_WAIST, parent=rt)
    bpy.context.view_layer.update()
    # Чёрные «слёзы»: текут из мест, где были бы глаза, хотя глаз нет.
    def head_z(x, y):
        r = 0.125 * math.sqrt(max(0.0, 1 - ((y - 2.07) / 0.17) ** 2))
        return math.sqrt(max(r * r - x * x, 0.0)) * 1.12 + 0.005
    for sx, ln in ((-1, 0.19), (1, 0.15)):
        x0, y = sx * 0.045, 2.07
        Hd.sphere((x0, y, head_z(x0, y) - 0.004), 0.016, K.ooze, n=10, s=(1.2, 0.8, 0.4))
        pts = []
        for k in range(9):
            yy = y - ln * k / 8
            xx = x0 + sx * 0.003 * k + 0.002 * math.sin(k * 2.1)
            pts.append((xx, yy, head_z(xx, yy) + 0.002))
        Hd.tube(pts, 0.0055, K.ooze, k=6)
        Hd.sphere(pts[-1], 0.0075, K.ooze, n=8, s=(1, 1.5, 0.7))
    # Пролом в черепе сверху слева: тёмная дыра, внутри тлеет красный огонёк, края отколоты.
    ha = rad(-40)
    hc = (math.sin(ha) * 0.105, 2.15, math.cos(ha) * 0.1)
    Hd.sphere(hc, 0.05, K.pale_dark, n=12, s=(1, 0.8, 1))
    Hd.sphere((hc[0] * 0.75, hc[1] - 0.01, hc[2] * 0.75), 0.016, K.ember, n=8)
    for i in range(8):
        a = 45 * i
        Hd.box((hc[0] + math.cos(rad(a)) * 0.05, hc[1] + math.sin(rad(a)) * 0.042, hc[2] + 0.004), (0.022, 0.03, 0.01), K.pale,
               yaw=math.degrees(ha), spin=a + random.uniform(-30, 30))
    head = Hd.obj(pivot=(0, 1.86, 0), parent=body)
    bpy.context.view_layer.update()
    light_mark(head, (hc[0] * 0.6, hc[1], hc[2] * 0.6), "Ember")  # слабый красный свет из пролома, по желанию
    faceless_tatters(K, rt)
    for s, name in ((-1, "L"), (1, "R")):
        # Рука: плечо (Arm_*, точка в плечевом шаре) и предплечье с кистью (Forearm_*, точка в локтевом шаре).
        A = Part("Arm_" + name)
        x = s * 0.255
        xl = x + s * 0.02
        xe = (x + xl) / 2
        A.sphere((x, 1.665, 0), 0.058, K.pale, n=14)
        A.lathe((x, 0, 0), [(0.0, 1.22), (0.034, 1.22), (0.041, 1.4), (0.045, 1.58), (0.0, 1.63)], K.pale, n=14)
        A.torus((x, 1.235, 0), 0.034, 0.004, K.pale_dark, axis="u", n=16, k=6)
        arm = A.obj(pivot=(x, 1.665, 0), parent=body)
        F = Part("Forearm_" + name)
        F.sphere((xe, 1.2, 0), 0.04, K.pale, n=12)
        F.lathe((xl, 0, 0), [(0.0, 0.83), (0.027, 0.83), (0.034, 0.98), (0.035, 1.15), (0.0, 1.19)], K.pale, n=14)
        F.torus((xl, 0.85, 0), 0.027, 0.004, K.pale_dark, axis="u", n=16, k=6)
        F.sphere((xl, 0.81, 0), 0.028, K.pale, n=10)
        F.sphere((xl, 0.755, 0.0), 0.03, K.pale, n=10, s=(0.6, 1.3, 1.15))
        # Длинные костлявые пальцы, чуть согнуты вперёд.
        for z in (-0.03, -0.01, 0.01, 0.03):
            p0 = (xl, 0.725, z * 0.8)
            p1 = (xl + s * 0.004, 0.655, z * 1.1 + 0.004)
            p2 = (xl + s * 0.002, 0.585, z * 1.3 + 0.014)
            p3 = (xl - s * 0.004, 0.53, z * 1.4 + 0.03)
            p4 = (xl - s * 0.008, 0.48, z * 1.45 + 0.052)
            p5 = (xl - s * 0.01, 0.445, z * 1.5 + 0.072)
            for q, qn, r in ((p0, p1, 0.0068), (p1, p2, 0.006), (p2, p3, 0.0052), (p3, p4, 0.0044)):
                F.rod(q, qn, r, K.pale, n=6)
            F.rod(p4, p5, 0.0034, K.ooze, n=5)  # тёмный коготь
            for q in (p1, p2, p3):
                F.sphere(q, 0.0088, K.pale, n=6)
        for q0, q1 in (((xl, 0.745, 0.03), (xl - s * 0.004, 0.69, 0.05)), ((xl - s * 0.004, 0.69, 0.05), (xl - s * 0.006, 0.64, 0.062))):
            F.rod(q0, q1, 0.0062, K.pale, n=6)
        bpy.context.view_layer.update()
        F.obj(pivot=(xe, 1.2, 0), parent=arm)
        # Нога: бедро (Leg_*, точка в тазобедренном) и голень со стопой (Shin_*, точка в колене).
        L = Part("Leg_" + name)
        x = s * 0.09
        L.sphere((x, 0.86, 0), 0.07, K.pale, n=12)
        L.lathe((x, 0, 0), [(0.0, 0.47), (0.052, 0.47), (0.062, 0.6), (0.072, 0.78), (0.07, 0.86), (0.0, 0.88)], K.pale, n=14)
        L.torus((x, 0.475, 0), 0.052, 0.005, K.pale_dark, axis="u", n=14, k=4)
        L.box((x, 0.6, 0.061), (0.004, 0.08, 0.005), K.pale_dark, spin=s * 12)
        leg = L.obj(pivot=(x, 0.82, 0), parent=rt)
        Sn = Part("Shin_" + name)
        Sn.sphere((x, 0.45, 0.005), 0.048, K.pale, n=12)
        Sn.lathe((x, 0, 0), [(0.0, 0.09), (0.036, 0.09), (0.046, 0.2), (0.054, 0.34), (0.048, 0.43), (0.0, 0.44)], K.pale, n=14)
        Sn.torus((x, 0.42, 0), 0.047, 0.004, K.pale_dark, axis="u", n=14, k=4)
        Sn.sphere((x, 0.085, 0.0), 0.034, K.pale, n=10)
        Sn.sphere((x, 0.04, 0.045), 0.055, K.pale, n=12, s=(0.82, 0.72, 1.9))
        bpy.context.view_layer.update()
        Sn.obj(pivot=(x, 0.45, 0), parent=leg)
    # Листы бумаги вокруг. Shards — пустышка, которую игра крутит вокруг вертикали; каждый лист Page_NN — отдельный объект
    # со своим запечённым полётом (faceless_sway): туда-обратно в разные стороны, от тела и к телу, вверх-вниз, кувырком.
    shards = root("Shards", (0, 1.75, 0), rt)
    bpy.context.view_layer.update()
    fly = random.Random(77)
    for k in range(11):
        a = 360 * k / 11 + random.uniform(-12, 12)
        r = random.uniform(0.48, 0.64)
        p = (math.sin(rad(a)) * r, random.uniform(1.1, 2.05), math.cos(rad(a)) * r * 0.85)
        w, h = random.uniform(0.07, 0.1), random.uniform(0.09, 0.12)
        yaw, tilt, spin = random.uniform(0, 180), random.uniform(-40, 40), random.uniform(-60, 60)
        P = Part("Page_%02d" % (k + 1))
        P.box(p, (w, h, 0.003), K.page, yaw=yaw, tilt=tilt, spin=spin)
        o = P.obj(pivot=p, parent=shards)
        o["fly"] = (a, r, p[1], fly.random() * 1000)
    return rt


# ---------- Забытый ----------
def forgotten(K):
    """Призрак лечебницы из выцветших воспоминаний: парит, полупрозрачный, вокруг кружат фотографии."""
    rt = root("Forgotten")
    B = Part("Body")
    B.lathe((0, 0, 0), [(0.02, 0.12), (0.4, 0.35), (0.3, 0.7), (0.24, 0.95), (0.32, 1.45), (0.33, 1.6), (0.2, 1.8), (0.0, 1.84)],
            K.mist, n=20)
    B.lathe((0, 0, -0.04), [(0.0, 1.76), (0.26, 1.8), (0.25, 2.12), (0.14, 2.3), (0.0, 2.36)], K.mist, n=18)
    B.sphere((0, 2.05, 0.12), 0.16, K.mist_dark, n=12, s=(1, 1.25, 0.6))
    for s in (-1, 1):
        B.sphere((s * 0.055, 2.08, 0.2), 0.02, K.eye, n=8, s=(1, 0.6, 0.5))
    for i in range(10):
        a = 360 * i / 10
        B.sheet((math.sin(rad(a)) * 0.36, 0.4, math.cos(rad(a)) * 0.36), 0.25, random.uniform(0.3, 0.55), K.mist, seed=i * 1.7,
                wave=0.04, tatter=0.5, nx=3, ny=6, yaw=-a + 180)
    # Оковы на шее: память о лечебнице.
    B.torus((0, 1.8, 0), 0.2, 0.025, K.rust, axis="u", n=20, k=6)
    B.obj(parent=rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.36
        A.tube([(x, 1.62, 0.02), (x + s * 0.12, 1.2, 0.12), (x + s * 0.14, 0.85, 0.2)], 0.05, K.mist, k=8)
        for i in (-1, 0, 1):
            A.tube([(x + s * 0.14, 0.85, 0.2), (x + s * 0.14 + i * 0.03, 0.68, 0.25), (x + s * 0.14 + i * 0.05, 0.6, 0.28)], 0.01,
                   K.mist, k=5)
        A.torus((x + s * 0.13, 0.95, 0.18), 0.07, 0.015, K.rust, axis="u", n=14, k=5)
        for k in range(5):
            A.torus((x + s * 0.13, 0.86 - k * 0.07, 0.18), 0.025, 0.007, K.rust, axis="f" if k % 2 else "r", n=8, k=4)
        A.obj(pivot=(x, 1.62, 0.02), parent=rt)
    M = root("Memories", (0, 0, 0), rt)
    for k in range(6):
        a = rad(60 * k)
        P = Part("Memory_%d" % (k + 1))
        p = (math.sin(a) * 0.75, 1.3 + 0.35 * math.sin(a * 2), math.cos(a) * 0.75)
        P.box(p, (0.16, 0.2, 0.006), K.paper, yaw=math.degrees(a) + 90, spin=random.uniform(-20, 20))
        P.box((p[0], p[1] + 0.015, p[2]), (0.13, 0.13, 0.008), K.photo, yaw=math.degrees(a) + 90, spin=random.uniform(-20, 20))
        P.obj(pivot=p, parent=M)
    light_mark(rt, (0, 1.4, 0), "Magic")
    return rt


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
    if len(args) > 1:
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
