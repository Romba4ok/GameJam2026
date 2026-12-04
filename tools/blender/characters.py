"""Артур Блэквуд, Первый Артур (босс), Пожиратель времени, магические часы, дверь с часовым замком и временной якорь.

Запуск:
  blender -b --factory-startup --python characters.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Персонажи смотрят в +f (Unity +Z), начало координат на полу. Точки вращения как в
PlayerModel.cs / Figure.cs / Doppelganger.cs / TimeEater.cs: Leg_L/R (±0.12, 0.8), Arm_L/R (±0.34, 1.38).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403


def extra_materials(K):
    K.coat = material("CH_Coat", "2B2A2C", rough=0.85)
    K.coat_navy = material("CH_CoatNavy", "172330", rough=0.85)
    K.trousers = material("CH_Trousers", "1E1C1D", rough=0.9)
    K.vest = material("CH_Vest", "752E35", rough=0.7)
    K.shirt = material("CH_Shirt", "D7C5A1", rough=0.8)
    K.leather_dk = material("CH_Leather", "3A2A22", rough=0.55)
    K.skin = material("CH_Skin", "C29C84", rough=0.6)
    K.hair = material("CH_Hair", "191412", rough=0.8)
    K.gold = material("CH_Gold", "B89758", metal=1.0, rough=0.3)
    K.blue_glow = material("CH_MagicBlue", "5CAFCF", glow="5CAFCF", strength=8.0)
    K.boss_coat = material("BS_Coat", "5A1F27", rough=0.85)
    K.boss_dark = material("BS_Dark", "1C1013", rough=0.9)
    K.boss_skin = material("BS_Skin", "8A7A78", rough=0.6)
    K.rift = material("BS_Rift", "8966B5", glow="8966B5", strength=8.0)
    K.hide = material("TE_Hide", "6E3F7E", rough=0.7)
    K.hide_dark = material("TE_HideDark", "3A2244", rough=0.8)
    K.bone = material("TE_Bone", "C9BBA2", rough=0.5)
    K.maw = material("TE_Maw", "8966B5", glow="B58CF0", strength=6.0)
    K.eye_y = material("TE_Eye", "FFD27A", glow="FFD27A", strength=10.0)
    K.crystal = material("AN_Crystal", "5CAFCF", rough=0.1, glow="5CAFCF", strength=4.0, alpha=0.75)
    K.door_wood = material("DR_Wood", "3B2418", rough=0.6)
    K.door_trim = material("DR_Trim", "241510", rough=0.5)


# ---------- Артур: общая основа для всех людей ----------
def hero(K, name, look=None, boss=False):
    """Модель Артура. look меняет только одежду и детали, тело, голова и точки вращения у всех одни:
    так из неё же собраны босс (boss=True) и люди из сюжета (npcs.py).
    Возвращает корень и словарь объектов {"Body", "Arm_L", "Arm_R", "Leg_L", "Leg_R"} для добавления деталей.

    Ключи look: coat, vest, shirt, collar, trim, skin, hair, trousers, boots (False — босые ступни), glove,
    hat ("top" или None), hat_mat, band, tails, lapels, belt, buttons, watch, moustache, brows, dress (материал юбки),
    slim (сужение торса по X), hem (низ пальто), slot (пустышка для револьвера).
    """
    L = dict(coat=K.boss_coat if boss else K.coat, vest=K.vest, shirt=K.shirt, collar=K.boss_dark if boss else K.vest,
             trim=K.boss_dark if boss else K.leather_dk, skin=K.boss_skin if boss else K.skin, hair=K.hair, trousers=K.trousers,
             boots=None, glove=None, hat="top", hat_mat=K.hair, band=K.gold if boss else K.vest, tails=True, lapels=True,
             belt=True, buttons=K.gold, watch=True, moustache=True, brows=15 if boss else -8, dress=None, slim=1.0, hem=0.42,
             slot=not boss)
    L.update(look or {})
    coat, skin, trim = L["coat"], L["skin"], L["trim"]
    boots = L["boots"] or trim
    rt = root(name)
    B = Part("Body")
    # Пальто: от бёдер до плеч, сзади длинные полы.
    B.lathe((0, 0, 0), [(0.0, 1.5), (0.17, 1.5), (0.29, 1.41), (0.27, 1.2), (0.23, 1.05), (0.26, 0.98), (0.29, 0.6), (0.3, L["hem"]),
                        (0.0, L["hem"])], coat, n=20, s=(L["slim"], 1, 0.72))
    if L["vest"]:
        B.box((0, 1.21, 0.16), (0.16, 0.5, 0.05), L["vest"])
    if L["shirt"]:
        B.box((0, 1.36, 0.175), (0.08, 0.2, 0.03), L["shirt"])
    if L["collar"]:
        B.box((0, 1.42, 0.19), (0.05, 0.05, 0.02), L["collar"])
    for s in (-1, 1):
        if L["lapels"]:
            B.box((s * 0.09 * L["slim"], 1.3, 0.2), (0.07, 0.32, 0.02), trim, spin=s * 17)
        B.box((s * 0.1, 1.5, 0.06), (0.14, 0.11, 0.05), coat, yaw=s * 35, tilt=12, spin=-s * 14)
        if not L["dress"]:
            B.box((s * 0.17 * L["slim"], 0.83, 0.19), (0.15, 0.035, 0.03), trim, yaw=s * 32)
    if L["belt"]:
        B.lathe((0, 0, 0), [(0.258, 0.98), (0.262, 1.0), (0.262, 1.045), (0.258, 1.065)], trim, n=20, s=(1.03 * L["slim"], 1, 0.74))
        B.box((0, 1.022, 0.2), (0.085, 0.07, 0.025), K.gold)
    if L["buttons"]:
        for i in range(3):
            B.box((0.05, 1.13 + i * 0.1, 0.2 + i * 0.012), (0.028, 0.028, 0.018), L["buttons"])
    if L["dress"]:
        B.lathe((0, 0, 0), [(0.0, 0.02), (0.46, 0.02), (0.43, 0.08), (0.3, 0.55), (0.25, 0.9), (0.24, 1.0), (0.0, 1.0)], L["dress"], n=24,
                s=(1, 1, 0.82))
    # Полы пальто: у Артура цельные, у босса рваные.
    if L["tails"]:
        for s in (-1, 1):
            B.sheet((s * 0.12, 0.55, -0.2), 0.26, 0.5 if not boss else 0.62, coat, seed=s + (3 if boss else 0), wave=0.03,
                    tatter=0.6 if boss else 0.05, nx=4, ny=8, yaw=180 + s * 12, tilt=-8)
    # Голова.
    B.cyl((0, 1.55, 0), 0.07, 0.1, skin, n=12)
    B.sphere((0, 1.69, 0), 0.118, skin, n=16, s=(1, 1.15, 1.04))
    B.sphere((0, 1.715, -0.025), 0.128, L["hair"], n=14, s=(1, 0.95, 0.95))
    B.sphere((0, 1.675, 0.122), 0.022, skin, n=8, s=(0.8, 1.3, 1))
    if L["moustache"]:
        B.box((0, 1.635, 0.11), (0.06, 0.012, 0.01), L["hair"])
    for s in (-1, 1):
        B.sphere((s * 0.045, 1.71, 0.108), 0.014, K.rift if boss else K.hair, n=8, s=(1, 0.6, 0.5))
        B.box((s * 0.046, 1.735, 0.112), (0.04, 0.008, 0.01), L["hair"], spin=s * L["brows"])
    # Цилиндр.
    if L["hat"] == "top":
        B.lathe((0, 0, 0), [(0.0, 1.79), (0.235, 1.79), (0.245, 1.806), (0.225, 1.81), (0.135, 1.806), (0.0, 1.806)], L["hat_mat"], n=24)
        B.lathe((0, 0, 0), [(0.138, 1.805), (0.128, 1.9), (0.146, 2.03), (0.135, 2.045), (0.0, 2.045)], L["hat_mat"], n=24)
        B.lathe((0, 0, 0), [(0.141, 1.822), (0.142, 1.865), (0.0, 1.865)], L["band"], n=24)
    # Карманные часы на цепочке.
    if L["watch"]:
        B.cyl((-0.19, 0.99, 0.19), 0.042, 0.02, K.gold, axis="f", n=20)
        B.cyl((-0.19, 0.99, 0.2), 0.035, 0.004, K.blue_glow if not boss else K.rift, axis="f", n=20)
        B.rod((-0.19, 1.03, 0.2), (0.0, 1.07, 0.205), 0.004, K.gold)
        light_mark(rt, (-0.19, 0.99, 0.28), "Magic")
    if boss:
        random.seed(13)
        for i in range(10):
            a = random.uniform(-80, 80)
            y = random.uniform(0.7, 1.45)
            B.box((math.sin(rad(a)) * 0.27, y, math.cos(rad(a)) * 0.2), (0.012, random.uniform(0.08, 0.22), 0.01), K.rift, yaw=a,
                  spin=random.uniform(-50, 50))
        B.gear((0.12, 1.3, 0.2), 0.07, 8, 0.02, K.gold, axis="f")
        B.gear((-0.24, 0.62, 0.12), 0.06, 8, 0.02, K.brass, axis="f", yaw=-50)
        B.box((0.08, 1.74, 0.1), (0.012, 0.12, 0.01), K.rift, spin=20)
    objs = {"Body": B.obj(parent=rt)}
    for s, side in ((-1, "L"), (1, "R")):
        if not L["dress"]:
            G = Part("Leg_" + side)
            x = s * 0.12
            G.lathe((x, 0, 0), [(0.0, 0.08), (0.062, 0.08), (0.074, 0.35), (0.095, 0.75), (0.0, 0.82)], L["trousers"], n=12)
            if L["boots"] is False:
                G.box((x, 0.03, 0.05), (0.1, 0.06, 0.22), skin)
            else:
                G.lathe((x, 0, 0), [(0.0, 0.04), (0.076, 0.04), (0.073, 0.22), (0.082, 0.24), (0.0, 0.24)], boots, n=12)
                G.box((x, 0.045, 0.055), (0.15, 0.085, 0.27), boots)
            objs["Leg_" + side] = G.obj(pivot=(x, 0.8, 0), parent=rt)
        A = Part("Arm_" + side)
        x = s * 0.34
        A.lathe((x, 0, 0), [(0.0, 0.88), (0.05, 0.88), (0.058, 1.1), (0.078, 1.34), (0.06, 1.42), (0.0, 1.435)], coat, n=12)
        A.lathe((x, 0, 0), [(0.062, 0.86), (0.062, 0.915), (0.0, 0.915)], trim, n=12)
        A.box((x, 0.81, 0.008), (0.075, 0.11, 0.09), L["glove"] or (K.boss_dark if boss else K.leather_dk))
        if boss:
            A.box((x, 0.64, 0.03), (0.07, 0.34, 0.09), K.boss_dark)
            A.sheet((x + s * 0.06, 1.0, -0.02), 0.08, 0.22, coat, seed=s, tatter=0.6, nx=2, ny=5, yaw=s * 90)
        objs["Arm_" + side] = A.obj(pivot=(x, 1.38, 0), parent=rt)
    if boss:
        for i, (p, R, sp) in enumerate((((-0.38, 1.68, 0.08), 0.17, 40), ((0.1, 1.2, 0.27), 0.12, -70))):
            G = Part("Gear_%d" % (i + 1))
            G.gear(p, R, 10, 0.04, K.gold, axis="f")
            G.obj(pivot=p, parent=rt)
        light_mark(rt, (0, 1.2, 0.4), "Magic")
    elif L["slot"]:
        root("RevolverSlot", (0.34, 0.78, 0.02), rt)
    return rt, objs


def detective(K, name, boss=False):
    return hero(K, name, boss=boss)[0]


# ---------- Пожиратель времени ----------
def time_eater(K):
    rt = root("TimeEater")
    B = Part("Body")
    B.sphere((0, 0.95, 0), 0.5, K.hide, n=20, s=(1.15, 1.3, 1.0))
    B.sphere((0, 1.5, -0.12), 0.5, K.hide, n=16, s=(0.75, 0.55, 0.68))
    B.sphere((0, 0.98, 0.42), 0.5, K.maw, n=16, s=(0.6, 0.46, 0.16))
    B.torus((0, 0.98, 0.45), 0.3, 0.05, K.hide_dark, n=24, k=6, s=(1, 0.78, 1))
    for i in range(14):
        a = rad(360 * i / 14)
        p = (math.cos(a) * 0.29, 0.98 + math.sin(a) * 0.22, 0.5)
        B.lathe(p, [(0.0, 0.0), (0.035, 0.0), (0.0, 0.13)], K.bone, n=6, spin=math.degrees(a) + 90)
    for i in range(6):
        B.lathe((0, 1.72 - i * 0.2, -0.35 - math.sin(i * 0.7) * 0.14), [(0.0, 0.0), (0.07, 0.0), (0.0, 0.34)], K.bone, n=6,
                tilt=-35 - i * 17)
    for s in (-1, 1):
        B.sphere((s * 0.22, 1.5, 0.24), 0.055, K.eye_y, n=10)
        B.sphere((s * 0.12, 1.62, 0.2), 0.035, K.eye_y, n=8)
        B.lathe((s * 0.34, 0, 0.05), [(0.0, 0.02), (0.17, 0.02), (0.09, 0.16), (0.15, 0.5), (0.0, 0.5)], K.hide, n=10)
        for k in (-1, 0, 1):
            B.lathe((s * 0.34 + k * 0.07, 0, 0.2), [(0.0, 0.0), (0.03, 0.0), (0.0, 0.1)], K.bone, n=5, tilt=70)
    # Проглоченные часы торчат из боков.
    B.cyl((0.45, 1.0, 0.1), 0.12, 0.03, K.dial, axis="r", n=20, yaw=20)
    B.torus((0.465, 1.0, 0.1), 0.12, 0.015, K.brass, axis="r", n=20, k=5)
    B.gear((-0.42, 1.25, -0.1), 0.1, 8, 0.025, K.brass, axis="r")
    B.obj(parent=rt)
    for s, side in ((-1, "L"), (1, "R")):
        A = Part("Arm_" + side)
        x = s * 0.55
        A.lathe((x, 0, 0.15), [(0.0, 0.53), (0.02, 0.53), (0.07, 0.75), (0.12, 1.17), (0.0, 1.17)], K.hide, n=8)
        for k in (-1, 0, 1):
            A.lathe((x + k * 0.03, 0.5, 0.17), [(0.0, 0.0), (0.02, 0.0), (0.0, 0.14)], K.bone, n=5, tilt=180 - 20)
        A.obj(pivot=(x, 1.15, 0.15), parent=rt)
    light_mark(rt, (0, 0.98, 0.7), "Magic")
    return rt


# ---------- Магические часы ----------
def magic_watch(K):
    """Часы стоят циферблатом к +f, 13 отметок, крышка на петле сверху. Размер в 3 раза больше настоящих: для крупного плана."""
    rt = root("MagicPocketWatch")
    P = Part("MagicPocketWatch")
    c = (0, 0.1, 0)
    P.cyl(c, 0.075, 0.03, K.gold, axis="f", n=32)
    P.torus((0, 0.1, 0.016), 0.075, 0.008, K.gold, n=32, k=6)
    P.cyl((0, 0.1, 0.012), 0.068, 0.004, K.dial, axis="f", n=32)
    P.torus((0, 0.1, 0.016), 0.05, 0.002, K.blue_glow, n=32, k=4)
    for i in range(13):
        a = rad(360 * i / 13)
        big = i == 0
        P.box((math.sin(a) * 0.058, 0.1 + math.cos(a) * 0.058, 0.016), (0.004 if not big else 0.007, 0.012, 0.002),
              K.blue_glow if big else K.ink, spin=-360 * i / 13)
    P.cyl((0, 0.18, 0), 0.008, 0.012, K.gold, n=12)
    P.torus((0, 0.2, 0), 0.014, 0.004, K.gold, axis="r", n=16, k=5)
    P.cyl((0, 0.172, 0), 0.012, 0.008, K.gold, n=12)
    P.obj(parent=rt)
    for nm, ang, ln in (("Hand_Hour", 0.0, 0.032), ("Hand_Minute", 0.0, 0.05)):
        H = Part(nm)
        H.box((0, 0.1 + ln / 2, 0.02 if nm == "Hand_Hour" else 0.022), (0.004, ln, 0.002), K.gold)
        H.obj(pivot=(0, 0.1, 0.02), parent=rt)
    Lid = Part("Lid")
    # Крышка открыта вверх, как у медальона; внутри светится гравировка.
    Lid.cyl((0, 0.25, 0.012), 0.075, 0.006, K.gold, axis="f", n=32)
    Lid.torus((0, 0.25, 0.016), 0.06, 0.003, K.blue_glow, n=32, k=4)
    for i in range(13):
        a = rad(360 * i / 13)
        Lid.sphere((math.sin(a) * 0.045, 0.25 + math.cos(a) * 0.045, 0.016), 0.004, K.blue_glow, n=6)
    Lid.obj(pivot=(0, 0.175, 0.02), parent=rt)  # закрыть: повернуть на 180° вокруг локальной X
    light_mark(rt, (0, 0.1, 0.06), "Magic")
    return rt


# ---------- Дверь с часовым замком ----------
def clock_door(K):
    rt = root("ClockDoor")
    F = Part("ClockDoor_Frame")
    F.box((-0.78, 1.3, 0), (0.22, 2.6, 0.3), K.door_trim)
    F.box((0.78, 1.3, 0), (0.22, 2.6, 0.3), K.door_trim)
    F.box((0, 2.72, 0), (1.8, 0.24, 0.34), K.door_trim)
    F.lathe((0, 2.84, 0), [(0.0, 0.0), (0.2, 0.0), (0.0, 0.25)], K.door_trim, n=4, s=(4, 1, 0.8))
    F.cyl((0, 2.98, 0.12), 0.14, 0.04, K.dial, axis="f", n=24)
    F.torus((0, 2.98, 0.14), 0.14, 0.02, K.brass, n=24, k=6)
    F.box((0, 0.02, 0), (1.8, 0.04, 0.4), K.stone)
    F.obj(parent=rt)
    D = Part("ClockDoor_Leaf")
    D.box((0, 1.3, 0), (1.34, 2.56, 0.08), K.door_wood)
    for y in (0.6, 1.9):
        for x in (-0.33, 0.33):
            D.box((x, y, 0.045), (0.46, 0.9 if y > 1 else 0.85, 0.02), K.door_trim)
            D.box((x, y, 0.055), (0.38, 0.82 if y > 1 else 0.77, 0.02), K.door_wood)
    for y in (0.4, 2.2):
        D.box((-0.5, y, 0.05), (0.3, 0.06, 0.02), K.iron)
    # Часовой замок: циферблат с 13 отметками, стрелки и шестерни вокруг.
    D.cyl((0.3, 1.25, 0.05), 0.2, 0.03, K.brass, axis="f", n=32)
    D.cyl((0.3, 1.25, 0.067), 0.16, 0.006, K.dial, axis="f", n=32)
    for i in range(13):
        a = rad(360 * i / 13)
        D.box((0.3 + math.sin(a) * 0.13, 1.25 + math.cos(a) * 0.13, 0.072), (0.008, 0.03, 0.004), K.ink, spin=-360 * i / 13)
    D.gear((0.12, 1.47, 0.05), 0.08, 9, 0.02, K.brass)
    D.gear((0.5, 1.05, 0.05), 0.07, 8, 0.02, K.bronze)
    D.box((0.3, 0.92, 0.07), (0.05, 0.1, 0.03), K.iron)
    D.obj(pivot=(-0.67, 0, 0), parent=rt)
    Hd = Part("ClockDoor_LockHand")
    Hd.box((0.3, 1.31, 0.076), (0.012, 0.12, 0.004), K.gold)
    Hd.obj(pivot=(0.3, 1.25, 0.07), parent=bpy.data.objects["ClockDoor_Leaf"])
    light_mark(rt, (0.3, 1.25, 0.3), "Magic")
    return rt


# ---------- Временной якорь ----------
def time_anchor(K):
    rt = root("TimeAnchor")
    Base = Part("TimeAnchor_Base")
    Base.lathe((0, 0, 0), [(0.0, 0.0), (0.38, 0.0), (0.38, 0.08), (0.28, 0.14), (0.24, 0.24), (0.3, 0.3), (0.0, 0.3)], K.stone, n=8)
    for k in range(4):
        a = rad(90 * k + 45)
        Base.box((math.sin(a) * 0.28, 0.4, math.cos(a) * 0.28), (0.05, 0.25, 0.05), K.brass, yaw=90 * k + 45, tilt=-20)
    Base.obj(parent=rt)
    C = Part("TimeAnchor_Crystal")
    C.lathe((0, 0, 0), [(0.0, 0.7), (0.17, 0.95), (0.13, 1.35), (0.0, 1.6)], K.crystal, n=6)
    for k in range(3):
        a = rad(120 * k)
        C.lathe((math.sin(a) * 0.15, 0, math.cos(a) * 0.15), [(0.0, 0.78), (0.06, 0.88), (0.0, 1.1)], K.crystal, n=5,
                yaw=120 * k, tilt=20)
    C.obj(pivot=(0, 1.1, 0), parent=rt)
    for i, (R, tilt) in enumerate(((0.36, 70), (0.42, 110), (0.3, 0))):
        Rg = Part("TimeAnchor_Ring_%d" % (i + 1))
        Rg.torus((0, 1.1, 0), R, 0.012, K.gold, n=40, k=5, tilt=tilt, yaw=60 * i)
        for k in range(4):
            a = rad(90 * k)
            Rg.box((0, 1.1, 0), (0.02, 0.02, 0.02), K.blue_glow)
        Rg.obj(pivot=(0, 1.1, 0), parent=rt)
    light_mark(rt, (0, 1.1, 0), "Magic")
    return rt


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    extra_materials(K)
    items = [("Characters/Artur", detective(K, "Artur")), ("Characters/Bosses", detective(K, "FirstArtur", boss=True)),
             ("Characters/Enemies", time_eater(K)), ("Props", magic_watch(K)), ("Props", clock_door(K)), ("Props", time_anchor(K))]
    boss = items[1][1]
    boss.scale = (1.07, 1.07, 1.07)  # 2.2 м, как в Doppelganger.cs
    bpy.context.view_layer.update()
    for folder, ob in items:
        d = os.path.join(fbx, folder)
        os.makedirs(d, exist_ok=True)
        export(os.path.join(d, ob.name + ".fbx"), ob)
        print("MODEL", folder, ob.name, count_tris(ob))
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        top = root("Lineup")
        place = {"Artur": (-1.4, 0, 0), "FirstArtur": (-0.4, 0, 0), "TimeEater": (0.9, 0, 0), "MagicPocketWatch": (-2.1, 0.9, 1.4),
                 "ClockDoor": (2.8, 0, -1.2), "TimeAnchor": (-2.7, 0, -0.8)}
        for _, ob in items:
            ob.parent = top
            ob.location = V(*place[ob.name])
        stand = Part("Stand")
        stand.cyl((-2.1, 0.45, 1.4), 0.12, 0.9, K.stone_dark, n=12)
        stand.obj(parent=top)
        Fl = Part("Floor")
        Fl.box((0, -0.05, 0), (14, 0.1, 12), K.stone_dark)
        Fl.box((0, 4, -3.5), (14, 8, 0.2), K.stone_dark)
        Fl.obj(parent=top)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "characters.blend"))
        cfg = {
            "world": (0.03, 0.035, 0.045),
            "fog": ((0, 1.5, 0), (10, 4, 8), 0.004),
            "areas": [((-2.5, 3.5, 4), (0, 1.2, 0), 700, (1.0, 0.85, 0.7), 3.0),
                      ((3.0, 2.5, 3), (0, 1.2, 0), 300, (0.6, 0.75, 1.0), 3.0),
                      ((0, 3.5, -3), (0, 1.5, 0), 500, (0.7, 0.8, 1.0), 4.0)],
            "magic": 15, "exposure": 0.2, "samples": 128,
            "shots": [("characters_front", (0, 1.4, 7.0), (0, 1.15, 0), 32),
                      ("characters_heroes", (-2.0, 1.6, 2.6), (-0.9, 1.25, 0), 45),
                      ("characters_props", (-1.2, 1.5, 3.4), (-2.3, 1.05, 0.2), 30)],
        }
        render(out, top, {}, cfg, fast="--fast" in sys.argv)


if __name__ == "__main__":
    main()
