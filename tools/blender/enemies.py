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
    K.pale = material("EN_FacelessSkin", "8C9199", rough=0.45, metal=0.2)
    K.pale_dark = material("EN_FacelessShadow", "5A5F66", rough=0.7)
    K.rag = material("EN_Rag", "34383F", rough=0.95)
    K.crack = material("EN_TimeCrack", "5CAFCF", glow="5CAFCF", strength=6.0)
    K.mist = material("EN_Mist", "6F7A9E", rough=0.6, glow="8966B5", strength=0.8, alpha=0.35)
    K.mist_dark = material("EN_MistDark", "0E0B16", rough=0.9)
    K.eye = material("EN_GhostEye", "B9A0E8", glow="B9A0E8", strength=8.0)
    K.photo = material("EN_Photo", "8A8274", rough=0.6, glow="D7C5A1", strength=0.4)


# ---------- Часовой ----------
def clockwork(K):
    """Бронированный страж из латуни. Слабое место: ядро на груди под заслонкой."""
    rt = root("Clockwork")
    B = Part("Body")
    B.box((0, 1.36, 0), (0.95, 0.82, 0.62), K.steel)
    for y, w, d in ((1.62, 1.0, 0.66), (1.36, 1.02, 0.6), (1.1, 0.92, 0.58)):
        B.box((0, y, 0.03), (w, 0.24, d), K.armor)
        for x in (-0.42, -0.21, 0.21, 0.42):
            B.sphere((x, y, 0.34), 0.025, K.armor_dark, n=6)
    B.torus((0, 1.33, 0.33), 0.24, 0.045, K.armor_dark, n=24, k=6)
    for k in range(8):
        a = rad(45 * k)
        B.sphere((math.sin(a) * 0.24, 1.33 + math.cos(a) * 0.24, 0.38), 0.022, K.steel, n=6)
    B.torus((0, 1.79, 0), 0.3, 0.06, K.armor_dark, axis="u", n=20, k=6)
    B.lathe((0, 0, 0), [(0.0, 0.7), (0.3, 0.7), (0.24, 0.84), (0.34, 0.98), (0.0, 0.98)], K.steel, n=16)
    for k in range(6):
        a = 60 * k
        B.box((math.sin(rad(a)) * 0.33, 0.78, math.cos(rad(a)) * 0.3), (0.3, 0.3, 0.05), K.armor, yaw=a, tilt=-12)
    # Шлем с забралом.
    B.lathe((0, 0, 0), [(0.0, 1.76), (0.24, 1.76), (0.26, 1.98), (0.19, 2.13), (0.05, 2.19), (0.0, 2.19)], K.armor, n=20)
    B.box((0, 2.12, 0), (0.05, 0.12, 0.46), K.armor_dark)
    B.box((0, 1.95, 0.24), (0.3, 0.05, 0.04), K.visor)
    B.box((0, 1.88, 0.25), (0.34, 0.03, 0.04), K.steel)
    for s in (-1, 1):
        B.cyl((s * 0.26, 1.95, 0), 0.07, 0.06, K.armor_dark, axis="r", n=12)
        # Наплечники из трёх пластин.
        B.sphere((s * 0.6, 1.66, 0), 0.24, K.armor, n=14, s=(1, 0.75, 1))
        for i in range(2):
            B.sphere((s * (0.62 + 0.03 * i), 1.5 - 0.1 * i, 0), 0.22 - 0.02 * i, K.armor_dark, n=12, s=(1, 0.35, 1))
        # Трубы на спине.
        B.lathe((s * 0.27, 0, -0.33), [(0.0, 1.5), (0.05, 1.5), (0.05, 2.05), (0.075, 2.07), (0.075, 2.15), (0.0, 2.15)], K.steel, n=10)
    B.cyl((0, 1.4, -0.38), 0.2, 0.62, K.armor_dark, n=16)
    B.obj(parent=rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.66
        A.sphere((x, 1.6, 0), 0.12, K.steel, n=10)
        A.lathe((x, 0, 0), [(0.0, 1.05), (0.13, 1.05), (0.15, 1.3), (0.11, 1.58), (0.0, 1.58)], K.steel, n=12)
        A.sphere((x, 1.05, 0), 0.11, K.armor_dark, n=10)
        A.lathe((x, 0, 0.02), [(0.0, 0.66), (0.15, 0.66), (0.18, 0.8), (0.16, 1.0), (0.0, 1.0)], K.armor, n=12)
        A.box((x, 0.56, 0.02), (0.28, 0.22, 0.3), K.armor)
        for i in range(4):
            A.box((x - 0.1 + 0.067 * i, 0.43, 0.12), (0.055, 0.1, 0.07), K.steel)
        A.box((x + s * 0.15, 0.55, 0.12), (0.06, 0.12, 0.07), K.steel)
        A.obj(pivot=(x, 1.62, 0), parent=rt)
        L = Part("Leg_" + name)
        x = s * 0.23
        L.lathe((x, 0, 0), [(0.0, 0.46), (0.13, 0.46), (0.15, 0.62), (0.12, 0.8), (0.0, 0.8)], K.steel, n=12)
        L.sphere((x, 0.46, 0.04), 0.1, K.armor_dark, n=10)
        L.lathe((x, 0, 0), [(0.0, 0.1), (0.15, 0.1), (0.11, 0.38), (0.13, 0.44), (0.0, 0.44)], K.armor, n=12)
        L.box((x, 0.07, 0.05), (0.28, 0.13, 0.42), K.armor)
        L.box((x, 0.05, 0.28), (0.24, 0.08, 0.1), K.armor_dark)
        L.obj(pivot=(x, 0.82, 0), parent=rt)
    G = Part("Gear")
    G.gear((0, 1.35, -0.36), 0.32, 12, 0.06, K.armor, axis="f")
    G.obj(pivot=(0, 1.35, -0.36), parent=rt)
    C = Part("Core")
    C.sphere((0, 1.33, 0.31), 0.15, K.core, n=16)
    C.torus((0, 1.33, 0.36), 0.16, 0.015, K.armor, n=20, k=5)
    C.obj(pivot=(0, 1.33, 0.31), parent=rt)
    S = Part("Shutter")
    S.box((0, 1.33, 0.4), (0.44, 0.44, 0.06), K.steel)
    S.box((0, 1.33, 0.44), (0.3, 0.06, 0.03), K.armor)
    S.box((0, 1.33, 0.44), (0.06, 0.3, 0.03), K.armor)
    S.cyl((0, 1.55, 0.4), 0.025, 0.46, K.armor_dark, axis="r", n=8)
    S.obj(pivot=(0, 1.55, 0.4), parent=rt)
    light_mark(rt, (0, 1.33, 0.5), "Magic")
    return rt


# ---------- Безликий ----------
def faceless(K):
    """Высокий безликий из разбитой линии времени: гладкая голова, светящиеся трещины, обломок циферблата в груди."""
    rt = root("Faceless")
    B = Part("Body")
    B.lathe((0, 0, 0), [(0.0, 0.8), (0.17, 0.8), (0.2, 0.95), (0.16, 1.15), (0.22, 1.45), (0.26, 1.62), (0.2, 1.74), (0.07, 1.8),
                        (0.0, 1.8)], K.pale, n=16, s=(1, 1, 0.7))
    B.cyl((0, 1.86, 0), 0.06, 0.16, K.pale, n=10)
    B.sphere((0, 2.08, 0.02), 0.14, K.pale, n=18, s=(0.95, 1.45, 1.05))
    B.sphere((0, 2.03, 0.12), 0.08, K.pale_dark, n=10, s=(1, 0.8, 0.4))
    # Обломок циферблата в груди.
    B.cyl((0.05, 1.45, 0.16), 0.13, 0.03, K.dial, axis="f", n=24)
    B.torus((0.05, 1.45, 0.17), 0.13, 0.012, K.brass, n=20, k=5)
    for k in range(0, 12, 2):
        a = rad(30 * k)
        B.box((0.05 + math.sin(a) * 0.1, 1.45 + math.cos(a) * 0.1, 0.185), (0.008, 0.025, 0.005), K.ink, spin=30 * k)
    B.box((0.05, 1.49, 0.19), (0.008, 0.08, 0.004), K.ink, spin=20)
    # Трещины времени.
    random.seed(5)
    for _ in range(16):
        y = random.uniform(0.9, 2.15)
        a = random.uniform(-70, 70)
        r = 0.2 if y < 1.8 else 0.13
        B.box((math.sin(rad(a)) * r * 0.9, y, math.cos(rad(a)) * r * 0.75), (0.012, random.uniform(0.08, 0.2), 0.01), K.crack,
              yaw=a, spin=random.uniform(-40, 40))
    # Лохмотья у пояса.
    for i in range(7):
        a = rad(-90 + 30 * i)
        B.sheet((math.sin(a) * 0.18, 0.92, math.cos(a) * 0.15), 0.12, random.uniform(0.25, 0.45), K.rag, seed=i, wave=0.02,
                tatter=0.4, nx=3, ny=6, yaw=-math.degrees(a) + 180)
    B.obj(parent=rt)
    for s, name in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + name)
        x = s * 0.33
        A.sphere((x, 1.66, 0.02), 0.07, K.pale, n=10)
        A.tube([(x, 1.66, 0.02), (x + s * 0.06, 1.25, 0.04), (x + s * 0.08, 1.2, 0.05)], 0.05, K.pale, k=8)
        A.tube([(x + s * 0.08, 1.2, 0.05), (x + s * 0.1, 0.75, 0.1), (x + s * 0.1, 0.7, 0.1)], 0.04, K.pale, k=8)
        A.sphere((x + s * 0.1, 0.66, 0.1), 0.05, K.pale, n=8, s=(0.8, 1.2, 0.6))
        for i in (-1, 0, 1):
            A.tube([(x + s * 0.1 + i * 0.025, 0.62, 0.11), (x + s * 0.1 + i * 0.03, 0.5, 0.14), (x + s * 0.1 + i * 0.03, 0.44, 0.17)],
                   0.008, K.pale_dark, k=5)
        A.box((x + s * 0.05, 1.0, 0.08), (0.01, 0.15, 0.01), K.crack, yaw=s * 20)
        A.obj(pivot=(x, 1.66, 0.02), parent=rt)
        L = Part("Leg_" + name)
        x = s * 0.13
        L.tube([(x, 0.82, 0), (x + s * 0.01, 0.45, 0.02), (x, 0.42, 0.02)], 0.075, K.pale, k=8)
        L.tube([(x, 0.42, 0.02), (x, 0.08, -0.02)], 0.055, K.pale, k=8)
        L.sphere((x, 0.04, 0.05), 0.06, K.pale_dark, n=8, s=(0.9, 0.6, 2.0))
        L.box((x, 0.6, 0.07), (0.01, 0.12, 0.01), K.crack, spin=15)
        L.obj(pivot=(x, 0.82, 0), parent=rt)
    Sh = Part("Shards")
    for k in range(9):
        a = rad(40 * k)
        Sh.box((math.sin(a) * 0.45, 1.75 + 0.25 * math.sin(a * 3), math.cos(a) * 0.4), (0.05, 0.12, 0.012), K.crack,
               yaw=random.uniform(0, 180), spin=random.uniform(0, 90))
    Sh.obj(pivot=(0, 1.75, 0), parent=rt)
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
        export(os.path.join(fbx, e.name + ".fbx"), e)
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


main()
