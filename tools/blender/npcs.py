"""Люди из сюжета: констебль Эдвард Хейл, Элеонора, свидетель из петли.

Запуск:
  blender -b --factory-startup --python npcs.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Основа у всех — сама модель Артура: функция hero() из characters.py (пальто с полами, лацканы, ремень,
сапоги, голова, точки вращения Leg_L/R (±0.12, 0.8, 0) и Arm_L/R (±0.34, 1.38, 0)). Меняются только цвета
одежды и детали поверх: шлем, шляпка, зонт, фонарь. У Элеоноры платье вместо ног, как в Person(dress: true).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import characters  # noqa: E402
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403


def extra_materials(K):
    characters.extra_materials(K)
    K.skin_pale = material("NP_SkinPale", "B8A69A", rough=0.6)
    K.hair_brown = material("NP_HairBrown", "4A2E1E", rough=0.7)
    K.hair_grey = material("NP_HairGrey", "6E6A66", rough=0.9)
    K.silver = material("NP_Silver", "B8BCC2", metal=1.0, rough=0.3)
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


def detail(name, parent):
    """Часть-деталь поверх модели Артура, прикреплённая к Body или руке (двигается вместе с ней)."""
    P = Part(name)
    return P, (lambda: P.obj(pivot=tuple(V_inv(parent.matrix_world.translation)), parent=parent))


def V_inv(v):
    return (-v.x, v.z, -v.y)  # обратно к (r, u, f) из координат Blender


# ---------- Констебль Эдвард Хейл ----------
def constable(K):
    """Артур в форме лондонского констебля: тёмно-синий мундир, серебряные пуговицы, шлем-«бобби», дежурная повязка."""
    rt, o = characters.hero(K, "Constable", dict(
        coat=K.police, vest=K.police_dk, shirt=None, collar=K.police, trim=K.police_dk, trousers=K.police_dk, boots=K.boots,
        glove=K.lace, hat=None, buttons=K.silver, watch=False, lapels=False, tails=True, hem=0.62, brows=-14, slot=False))
    bpy.context.view_layer.update()
    B, done = detail("Constable_Uniform", o["Body"])
    for i in range(6):
        B.sphere((0, 0.72 + i * 0.13, 0.205), 0.017, K.silver, n=6)
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.09, 1.48), (0.09, 1.56), (0.0, 1.56)], K.police, n=16)
    for s in (-1, 1):
        B.box((s * 0.055, 1.525, 0.07), (0.03, 0.025, 0.004), K.silver, yaw=s * 40)
        B.box((s * 0.17, 1.2, 0.185), (0.1, 0.1, 0.02), K.police_dk, yaw=s * 25)
        B.sphere((s * 0.17, 1.24, 0.2), 0.01, K.silver, n=6)
        B.box((s * 0.11, 1.66, 0.05), (0.025, 0.09, 0.06), K.hair_brown)
    B.rod((0.06, 1.25, 0.2), (0.15, 1.12, 0.19), 0.004, K.silver)
    B.cyl((0.15, 1.1, 0.19), 0.01, 0.06, K.silver, n=8)
    B.cyl((-0.27, 0.85, 0.06), 0.025, 0.42, K.wood_dark, n=10, spin=8)
    B.box((0, 1.63, 0.118), (0.08, 0.018, 0.012), K.hair_brown)
    # Шлем-«бобби».
    B.lathe((0, 0, 0), [(0.0, 1.76), (0.15, 1.76), (0.16, 1.79), (0.15, 1.83), (0.14, 1.95), (0.11, 2.04), (0.05, 2.08), (0.0, 2.085)],
            K.police_dk, n=24, s=(1, 1, 1.12))
    B.lathe((0, 0, 0), [(0.0, 1.765), (0.165, 1.765), (0.165, 1.79), (0.0, 1.79)], K.boots, n=24, s=(1, 1, 1.15))
    B.cyl((0, 2.1, 0), 0.025, 0.04, K.silver, n=10)
    B.box((0, 2.04, 0.02), (0.02, 0.06, 0.24), K.police_dk)
    B.cyl((0, 1.88, 0.16), 0.04, 0.01, K.silver, axis="f", n=8, tilt=-10)
    B.box((0, 1.88, 0.168), (0.02, 0.03, 0.006), K.police_dk, tilt=-10)
    B.box((0, 1.6, 0.1), (0.2, 0.012, 0.012), K.boots)
    done()
    A, done = detail("Constable_Armband", o["Arm_L"])
    for k in range(4):
        A.lathe((-0.34, 0, 0), [(0.064, 0.94 + k * 0.022), (0.064, 0.96 + k * 0.022), (0.0, 0.96 + k * 0.022)],
                K.lace if k % 2 else K.police_dk, n=12)
    done()
    A, done = detail("Constable_Lantern", o["Arm_R"])
    A.cyl((0.34, 0.68, 0.06), 0.06, 0.14, K.brass, n=12)
    A.cyl((0.34, 0.68, 0.13), 0.045, 0.01, K.lamp_glass, axis="f", n=12)
    A.box((0.34, 0.79, 0.04), (0.02, 0.06, 0.06), K.brass)
    done()
    light_mark(rt, (0.34, 0.68, 0.2), "Warm")
    return rt


# ---------- Элеонора ----------
def eleanor(K):
    """Артур как основа, но в бордовом платье до пола (без ног, как Person(dress: true)), накидке и шляпке, промокшая."""
    rt, o = characters.hero(K, "Eleanor", dict(
        coat=K.dress, vest=K.dress_dk, shirt=K.lace, collar=K.lace, trim=K.dress_dk, skin=K.skin_pale, hair=K.hair_brown,
        glove=K.cape, hat=None, buttons=K.dress_dk, belt=False, watch=False, tails=False, moustache=False, brows=8,
        dress=K.dress, slim=0.88, hem=0.95, slot=False))
    bpy.context.view_layer.update()
    B, done = detail("Eleanor_Details", o["Body"])
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.08, 1.48), (0.085, 1.56), (0.0, 1.56)], K.lace, n=16)
    B.sphere((0, 1.45, 0.17), 0.02, K.gold, n=8, s=(1, 1, 0.5))
    B.lathe((0, 0, 0), [(0.0, 1.52), (0.16, 1.5), (0.29, 1.42), (0.31, 1.33), (0.0, 1.33)], K.cape, n=20, s=(1, 1, 0.78))
    B.lathe((0, 0, 0), [(0.47, 0.02), (0.47, 0.1), (0.44, 0.12), (0.44, 0.02)], K.dress_dk, n=24, s=(1, 1, 0.82))
    B.sphere((0, 1.72, -0.12), 0.07, K.hair_brown, n=10)
    for s in (-1, 1):
        B.box((s * 0.105, 1.64, 0.06), (0.02, 0.12, 0.03), K.hair_brown, spin=s * 6)
    B.lathe((0, 1.8, -0.02), [(0.0, 0.0), (0.19, 0.0), (0.2, 0.01), (0.11, 0.02), (0.1, 0.1), (0.0, 0.12)], K.dress_dk, n=24, tilt=-12)
    B.lathe((0, 1.8, -0.02), [(0.105, 0.03), (0.107, 0.06), (0.0, 0.06)], K.cape, n=24, tilt=-12)
    B.sphere((0.1, 1.93, -0.08), 0.035, K.feather, n=8, s=(0.5, 2.6, 0.9))
    B.sphere((0.09, 1.85, 0.05), 0.03, K.dress, n=8)
    random.seed(4)
    for _ in range(14):
        a = random.uniform(-90, 90)
        B.sphere((math.sin(rad(a)) * 0.29, random.uniform(1.34, 1.42), math.cos(rad(a)) * 0.22), 0.008, K.glass, n=5)
    done()
    A, done = detail("Eleanor_Umbrella", o["Arm_R"])
    A.cyl((0.34, 0.45, 0.05), 0.008, 0.75, K.wood_dark, n=6)
    A.cyl((0.34, 0.47, 0.05), 0.04, 0.5, K.cape, n=8, r2=0.012)
    A.torus((0.34, 0.85, 0.08), 0.03, 0.008, K.wood_dark, axis="r", n=10, k=5)
    done()
    A, done = detail("Eleanor_Reticule", o["Arm_L"])
    A.box((-0.34, 0.68, 0.04), (0.14, 0.12, 0.06), K.dress_dk)
    A.rod((-0.39, 0.74, 0.04), (-0.34, 0.84, 0.02), 0.004, K.gold)
    A.rod((-0.29, 0.74, 0.04), (-0.34, 0.84, 0.02), 0.004, K.gold)
    done()
    return rt


# ---------- Свидетель из петли ----------
def witness(K):
    """Артур как основа в больничной рубахе: босой, без шляпы, ремни на запястьях, за ним два голубых повтора."""
    rt, o = characters.hero(K, "Witness", dict(
        coat=K.gown, vest=None, shirt=None, collar=None, trim=K.gown_dk, skin=K.skin_pale, hair=K.hair_grey, trousers=K.skin_pale,
        boots=False, glove=K.skin_pale, hat=None, buttons=K.gown_dk, belt=False, watch=False, lapels=False, tails=False,
        moustache=False, brows=14, hem=0.5, slot=False))
    bpy.context.view_layer.update()
    B, done = detail("Witness_Details", o["Body"])
    B.lathe((0, 0, 0), [(0.0, 1.48), (0.1, 1.48), (0.13, 1.52), (0.0, 1.52)], K.gown_dk, n=16)
    B.box((0, 0.98, 0.18), (0.5, 0.04, 0.03), K.strap)
    B.box((0.15, 0.6, 0.21), (0.1, 0.06, 0.01), K.paper)
    random.seed(9)
    for _ in range(9):
        a = random.uniform(-150, 150)
        B.box((math.sin(rad(a)) * 0.1, 1.8, math.cos(rad(a)) * 0.08 - 0.03), (0.03, 0.08, 0.02), K.hair_grey, yaw=a,
              tilt=random.uniform(-40, 40), spin=random.uniform(-30, 30))
    B.box((0, 1.62, 0.11), (0.06, 0.012, 0.01), K.gown_dk)
    for s in (-1, 1):
        B.sphere((s * 0.045, 1.69, 0.1), 0.022, K.gown_dk, n=8, s=(1, 0.6, 0.4))
    done()
    for side, x in (("L", -0.34), ("R", 0.34)):
        A, done = detail("Witness_Strap_" + side, o["Arm_" + side])
        A.lathe((x, 0, 0), [(0.066, 0.9), (0.066, 0.93), (0.0, 0.93)], K.strap, n=12)
        done()
    bpy.context.view_layer.update()
    src = [c for c in rt.children if c.type == "MESH"]
    for k, (dx, dz, rot) in enumerate(((-0.14, -0.12, 8), (0.12, -0.26, -6))):
        G = root("Afterimage_%d" % (k + 1), (0, 0, 0), rt)
        for ob in src:
            for part in [ob, *ob.children_recursive]:
                if part.type != "MESH":
                    continue
                c = part.copy()
                c.data = part.data.copy()
                c.name = "Afterimage_%d_%s" % (k + 1, part.name)
                c.data.materials.clear()
                c.data.materials.append(K.ghost)
                kit.COLL.objects.link(c)
                c.parent = G
                c.matrix_world = part.matrix_world.copy()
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
