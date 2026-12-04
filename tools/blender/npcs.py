"""Люди из сюжета: констебль Эдвард Хейл, Элеонора, свидетель из петли.

Запуск:
  blender -b --factory-startup --python npcs.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Основа у всех одна: фигура Артура из characters.py (рост, голова, плечи, точки вращения
Leg_L/R (±0.12, 0.8, 0) и Arm_L/R (±0.34, 1.38, 0), как в Figure.cs и Person() в SceneBuilder.Rooms.cs).
Меняются одежда, головной убор и детали. У Элеоноры платье вместо ног, как в Person(dress: true).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403


def extra_materials(K):
    K.skin = material("CH_Skin", "C29C84", rough=0.6)
    K.skin_pale = material("NP_SkinPale", "B8A69A", rough=0.6)
    K.hair = material("CH_Hair", "191412", rough=0.8)
    K.hair_brown = material("NP_HairBrown", "4A2E1E", rough=0.7)
    K.hair_grey = material("NP_HairGrey", "6E6A66", rough=0.9)
    K.gold = material("CH_Gold", "B89758", metal=1.0, rough=0.3)
    K.silver = material("NP_Silver", "B8BCC2", metal=1.0, rough=0.3)
    K.leather_dk = material("CH_Leather", "3A2A22", rough=0.55)
    K.boots = material("NP_Boots", "121214", rough=0.35)
    K.police = material("NP_PoliceBlue", "172330", rough=0.8)
    K.police_dk = material("NP_PoliceDark", "0E151E", rough=0.8)
    K.cape = material("NP_Cape", "1E1A1C", rough=0.4)
    K.dress = material("NP_Dress", "752E35", rough=0.35)
    K.dress_dk = material("NP_DressDark", "4A1E24", rough=0.4)
    K.lace = material("NP_Lace", "D7C5A1", rough=0.8)
    K.feather = material("NP_Feather", "2A2430", rough=0.9)
    K.gown = material("NP_Gown", "68747D", rough=0.9)
    K.gown_dk = material("NP_GownDark", "4A5258", rough=0.9)
    K.strap = material("NP_Strap", "8A7A5A", rough=0.7)
    K.ghost = material("NP_Afterimage", "5CAFCF", glow="5CAFCF", strength=1.5, alpha=0.25)


def figure(K, name, coat, trim, skin=None, hair=None, hem=0.42, legs=None, boots=None, dress=None, sleeve=None, glove=None,
           moustache=True, brows=0, torso=None):
    """Тело Артура. Возвращает (корень, Part тела, Part головы) — головной убор и детали добавляются снаружи."""
    skin = skin or K.skin
    hair = hair or K.hair
    sleeve = sleeve or coat
    rt = root(name)
    B = Part("Body")
    torso = torso or [(0.0, 1.5), (0.17, 1.5), (0.29, 1.41), (0.27, 1.2), (0.23, 1.05), (0.26, 0.98), (0.29, 0.6), (0.3, hem),
                      (0.0, hem)]
    B.lathe((0, 0, 0), torso, coat, n=20, s=(1, 1, 0.72))
    if dress:
        # Юбка-колокол как в Person(dress: true): от пола до талии.
        B.lathe((0, 0, 0), [(0.0, 0.02), (0.46, 0.02), (0.43, 0.08), (0.3, 0.55), (0.25, 0.9), (0.24, 1.0), (0.0, 1.0)], dress, n=24,
                s=(1, 1, 0.82))
    B.cyl((0, 1.55, 0), 0.07, 0.1, skin, n=12)
    B.sphere((0, 1.69, 0), 0.118, skin, n=16, s=(1, 1.15, 1.04))
    B.sphere((0, 1.715, -0.025), 0.128, hair, n=14, s=(1, 0.95, 0.95))
    B.sphere((0, 1.675, 0.122), 0.022, skin, n=8, s=(0.8, 1.3, 1))
    if moustache:
        B.box((0, 1.635, 0.11), (0.06, 0.012, 0.01), hair)
    for s in (-1, 1):
        B.sphere((s * 0.045, 1.71, 0.108), 0.014, K.hair, n=8, s=(1, 0.6, 0.5))
        B.box((s * 0.046, 1.735, 0.112), (0.04, 0.008, 0.01), hair, spin=s * brows)
    if not dress:
        for s, side in ((-1, "L"), (1, "R")):
            L = Part("Leg_" + side)
            x = s * 0.12
            L.lathe((x, 0, 0), [(0.0, 0.08), (0.062, 0.08), (0.074, 0.35), (0.095, 0.75), (0.0, 0.82)], legs or K.police_dk, n=12)
            if boots is not False:
                L.lathe((x, 0, 0), [(0.0, 0.04), (0.076, 0.04), (0.073, 0.22), (0.082, 0.24), (0.0, 0.24)], boots or K.boots, n=12)
                L.box((x, 0.045, 0.055), (0.15, 0.085, 0.27), boots or K.boots)
            else:  # босые ступни
                L.box((x, 0.03, 0.05), (0.1, 0.06, 0.22), skin)
            L.obj(pivot=(x, 0.8, 0), parent=rt)
    arms = {}
    for s, side in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + side)
        x = s * 0.34
        A.lathe((x, 0, 0), [(0.0, 0.88), (0.05, 0.88), (0.058, 1.1), (0.078, 1.34), (0.06, 1.42), (0.0, 1.435)], sleeve, n=12)
        A.lathe((x, 0, 0), [(0.062, 0.86), (0.062, 0.915), (0.0, 0.915)], trim, n=12)
        A.box((x, 0.81, 0.008), (0.075, 0.11, 0.09), glove or skin)
        arms[side] = (A, x)
    return rt, B, arms


def finish(rt, B, arms):
    B.obj(parent=rt)
    for side, (A, x) in arms.items():
        A.obj(pivot=(x, 1.38, 0), parent=rt)
    return rt


# ---------- Констебль Эдвард Хейл ----------
def constable(K):
    """Лондонский констебль 1890-х: тёмно-синий мундир со стоячим воротником, шлем-«бобби», дежурная повязка на рукаве."""
    rt, B, arms = figure(K, "Constable", K.police, K.police_dk, hem=0.62, legs=K.police_dk, glove=K.lace, brows=-12)
    # Ряд серебряных пуговиц, ремень с пряжкой, стоячий воротник с номером.
    for i in range(6):
        B.sphere((0, 0.72 + i * 0.13, 0.2 + (0.0 if i < 2 else 0.005)), 0.017, K.silver, n=6)
    B.lathe((0, 0, 0), [(0.258, 0.98), (0.262, 1.0), (0.262, 1.045), (0.258, 1.065)], K.boots, n=20, s=(1.03, 1, 0.74))
    B.box((0, 1.022, 0.2), (0.085, 0.065, 0.02), K.silver)
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.09, 1.48), (0.09, 1.56), (0.0, 1.56)], K.police, n=16)
    for s in (-1, 1):
        B.box((s * 0.055, 1.525, 0.07), (0.03, 0.025, 0.004), K.silver, yaw=s * 40)
        B.box((s * 0.17, 1.2, 0.18), (0.1, 0.1, 0.02), K.police_dk, yaw=s * 25)  # нагрудные карманы
        B.sphere((s * 0.17, 1.24, 0.195), 0.01, K.silver, n=6)
    # Свисток на цепочке и дубинка на поясе.
    B.rod((0.06, 1.25, 0.2), (0.15, 1.12, 0.19), 0.004, K.silver)
    B.cyl((0.15, 1.1, 0.19), 0.01, 0.06, K.silver, n=8)
    B.cyl((-0.27, 0.85, 0.06), 0.025, 0.42, K.wood_dark, n=10, spin=8)
    # Бакенбарды, усы гуще.
    for s in (-1, 1):
        B.box((s * 0.11, 1.66, 0.05), (0.025, 0.09, 0.06), K.hair_brown)
    B.box((0, 1.63, 0.115), (0.08, 0.018, 0.012), K.hair_brown)
    # Шлем-«бобби»: высокий купол, гребень, звезда-кокарда.
    B.lathe((0, 0, 0), [(0.0, 1.76), (0.15, 1.76), (0.16, 1.79), (0.15, 1.83), (0.14, 1.95), (0.11, 2.04), (0.05, 2.08), (0.0, 2.085)],
            K.police_dk, n=24, s=(1, 1, 1.12))
    B.lathe((0, 0, 0), [(0.0, 1.765), (0.165, 1.765), (0.165, 1.79), (0.0, 1.79)], K.boots, n=24, s=(1, 1, 1.15))
    B.cyl((0, 2.1, 0), 0.025, 0.04, K.silver, n=10)
    B.box((0, 2.04, 0.02), (0.02, 0.06, 0.24), K.police_dk)
    B.cyl((0, 1.88, 0.16), 0.04, 0.01, K.silver, axis="f", n=8, tilt=-10)
    B.box((0, 1.88, 0.168), (0.02, 0.03, 0.006), K.police_dk, tilt=-10)
    B.box((0, 1.6, 0.1), (0.2, 0.012, 0.012), K.boots)  # ремешок под подбородком
    for side, (A, x) in arms.items():
        if side == "L":
            # Дежурная повязка в бело-синюю полоску.
            for k in range(4):
                A.lathe((x, 0, 0), [(0.064, 0.94 + k * 0.022), (0.064, 0.96 + k * 0.022), (0.0, 0.96 + k * 0.022)],
                        K.lace if k % 2 else K.police_dk, n=12)
    # Фонарь-«бычий глаз» в правой руке.
    A, x = arms["R"]
    A.cyl((x, 0.68, 0.06), 0.06, 0.14, K.brass, n=12)
    A.cyl((x, 0.68, 0.13), 0.045, 0.01, K.lamp_glass, axis="f", n=12)
    A.box((x, 0.79, 0.04), (0.02, 0.06, 0.06), K.brass)
    finish(rt, B, arms)
    light_mark(rt, (0.34, 0.68, 0.2), "Warm")
    return rt


# ---------- Элеонора ----------
def eleanor(K):
    """Женщина в бордовом платье и шляпке, промокшая под дождём (материалы с блеском), с закрытым зонтом."""
    rt, B, arms = figure(K, "Eleanor", K.dress, K.lace, skin=K.skin_pale, hair=K.hair_brown, hem=0.95, dress=K.dress,
                         glove=K.cape, moustache=False, brows=8,
                         torso=[(0.0, 1.5), (0.14, 1.5), (0.26, 1.42), (0.22, 1.25), (0.17, 1.06), (0.2, 0.98), (0.0, 0.95)])
    # Приталенный лиф: тоньше в талии, кружевной воротничок, брошь.
    for k in range(5):
        B.box((0, 1.0 + k * 0.08, 0.15 - k * 0.004), (0.12 - k * 0.012, 0.012, 0.01), K.dress_dk)
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.08, 1.48), (0.085, 1.56), (0.0, 1.56)], K.lace, n=16)
    B.sphere((0, 1.45, 0.17), 0.02, K.gold, n=8, s=(1, 1, 0.5))
    for i in range(5):
        B.sphere((0, 1.05 + i * 0.08, 0.17), 0.012, K.dress_dk, n=6)
    # Накидка на плечах.
    B.lathe((0, 0, 0), [(0.0, 1.52), (0.16, 1.5), (0.29, 1.42), (0.31, 1.33), (0.0, 1.33)], K.cape, n=20, s=(1, 1, 0.78))
    # Оборки по подолу.
    B.lathe((0, 0, 0), [(0.47, 0.02), (0.47, 0.1), (0.44, 0.12), (0.44, 0.02)], K.dress_dk, n=24, s=(1, 1, 0.82))
    # Причёска: пучок, пряди у лица.
    B.sphere((0, 1.72, -0.12), 0.07, K.hair_brown, n=10)
    for s in (-1, 1):
        B.box((s * 0.105, 1.64, 0.06), (0.02, 0.12, 0.03), K.hair_brown, spin=s * 6)
    # Шляпка с вуалью-лентой и пером.
    B.lathe((0, 1.8, -0.02), [(0.0, 0.0), (0.19, 0.0), (0.2, 0.01), (0.11, 0.02), (0.1, 0.1), (0.0, 0.12)], K.dress_dk, n=24, tilt=-12)
    B.lathe((0, 1.8, -0.02), [(0.105, 0.03), (0.107, 0.06), (0.0, 0.06)], K.cape, n=24, tilt=-12)
    B.sphere((0.1, 1.93, -0.08), 0.035, K.feather, n=8, s=(0.5, 2.6, 0.9))
    B.sphere((0.09, 1.85, 0.05), 0.03, K.dress, n=8)
    # Капли дождя на плечах и шляпе.
    random.seed(4)
    for _ in range(14):
        a = random.uniform(-90, 90)
        B.sphere((math.sin(rad(a)) * 0.29, random.uniform(1.34, 1.42), math.cos(rad(a)) * 0.22), 0.008, K.glass, n=5)
    # Закрытый зонт в правой руке, ридикюль на левой.
    A, x = arms["R"]
    A.cyl((x, 0.45, 0.05), 0.008, 0.75, K.wood_dark, n=6)
    A.cyl((x, 0.47, 0.05), 0.04, 0.5, K.cape, n=8, r2=0.012)
    A.torus((x, 0.85, 0.08), 0.03, 0.008, K.wood_dark, axis="r", n=10, k=5)
    A, x = arms["L"]
    A.box((x, 0.68, 0.04), (0.14, 0.12, 0.06), K.dress_dk)
    A.rod((x - 0.05, 0.74, 0.04), (x, 0.84, 0.02), 0.004, K.gold)
    A.rod((x + 0.05, 0.74, 0.04), (x, 0.84, 0.02), 0.004, K.gold)
    return finish(rt, B, arms)


# ---------- Свидетель из петли ----------
def witness(K):
    """Пациент лечебницы, застрявший в петле времени: серая рубаха, босой, за ним два голубых отпечатка-повтора."""
    rt, B, arms = figure(K, "Witness", K.gown, K.gown_dk, skin=K.skin_pale, hair=K.hair_grey, hem=0.5, legs=K.skin_pale,
                         boots=False, moustache=False, brows=14)
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.1, 1.48), (0.13, 1.52), (0.0, 1.52)], K.gown_dk, n=16)
    for i in range(3):
        B.box((0, 1.2 - i * 0.18, 0.205), (0.025, 0.025, 0.01), K.gown_dk)
    B.box((0, 0.98, 0.18), (0.5, 0.04, 0.03), K.strap)
    B.box((0.15, 0.6, 0.21), (0.1, 0.06, 0.01), K.paper)  # бирка с номером
    # Всклокоченные волосы.
    random.seed(9)
    for _ in range(9):
        a = random.uniform(-150, 150)
        B.box((math.sin(rad(a)) * 0.1, 1.8, math.cos(rad(a)) * 0.08 - 0.03), (0.03, 0.08, 0.02), K.hair_grey, yaw=a,
              tilt=random.uniform(-40, 40), spin=random.uniform(-30, 30))
    B.box((0, 1.62, 0.11), (0.06, 0.012, 0.01), K.gown_dk)  # приоткрытый рот
    for s in (-1, 1):
        B.sphere((s * 0.045, 1.69, 0.1), 0.022, K.gown_dk, n=8, s=(1, 0.6, 0.4))  # круги под глазами
    # Ремни на запястьях.
    for side, (A, x) in arms.items():
        A.lathe((x, 0, 0), [(0.066, 0.9), (0.066, 0.93), (0.0, 0.93)], K.strap, n=12)
    finish(rt, B, arms)
    # Два отпечатка-повтора: копии тела, сдвинутые назад и вбок, полупрозрачные.
    bpy.context.view_layer.update()
    src = [o for o in rt.children if o.type == "MESH"]
    for k, (dx, dz, rot) in enumerate(((-0.14, -0.12, 8), (0.12, -0.26, -6))):
        G = root("Afterimage_%d" % (k + 1), (0, 0, 0), rt)
        for o in src:
            c = o.copy()
            c.data = o.data.copy()
            c.name = "Afterimage_%d_%s" % (k + 1, o.name)
            c.data.materials.clear()
            c.data.materials.append(K.ghost)
            kit.COLL.objects.link(c)
            c.parent = G
            c.matrix_parent_inverse = G.matrix_world.inverted()
        G.location = G.location + V(dx, 0, dz)
        G.rotation_euler.z += rad(rot)
    light_mark(rt, (0, 1.2, -0.3), "Magic")
    return rt


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    extra_materials(K)
    people = [constable(K), eleanor(K), witness(K)]
    bpy.context.view_layer.update()
    os.makedirs(fbx, exist_ok=True)
    for p in people:
        export(os.path.join(fbx, p.name + ".fbx"), p)
        print("NPC", p.name, count_tris(p))
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        top = root("Lineup")
        for p, r in zip(people, (-1.2, 0.0, 1.3)):
            p.parent = top
            p.location = V(r, 0, 0)
        Fl = Part("Floor")
        Fl.box((0, -0.05, 0), (12, 0.1, 12), K.stone_dark)
        Fl.box((0, 4, -3.5), (12, 8, 0.2), K.stone_dark)
        Fl.obj(parent=top)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "npcs.blend"))
        cfg = {
            "world": (0.03, 0.035, 0.045),
            "fog": ((0, 1.5, 0), (8, 4, 8), 0.004),
            "areas": [((-2.5, 3.5, 4), (0, 1.2, 0), 700, (1.0, 0.85, 0.7), 3.0),
                      ((3.0, 2.5, 3), (0, 1.2, 0), 300, (0.6, 0.75, 1.0), 3.0),
                      ((0, 3.5, -3), (0, 1.5, 0), 500, (0.7, 0.8, 1.0), 4.0)],
            "magic": 15, "warm": 20, "exposure": 0.2, "samples": 128,
            "shots": [("npcs_front", (0, 1.3, 5.5), (0, 1.1, 0), 35),
                      ("npcs_angle", (-3.5, 1.7, 3.5), (0, 1.15, 0), 35),
                      ("npcs_faces", (-0.2, 1.75, 2.6), (0, 1.6, 0), 40)],
        }
        render(out, top, {}, cfg, fast="--fast" in sys.argv)


main()
