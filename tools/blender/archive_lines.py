"""Строит «Архив разрушенных линий» и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python archive_lines.py -- <папка FBX> [<папка превью и .blend>] [--fast]

Зал: r от -6 до 6, f от 0 до 20.2, потолок 4.6 м (как Archive() в SceneBuilder.cs). Игрок входит у f=0.
Вдоль стен стеллажи с папками, слева портреты одного и того же человека и свидетельства о смерти,
посередине ковёр, картотека и стол с журналом. В воздухе висят фиолетовые трещины времени,
в конце зала арка со спуском в собор и остановленные часы.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from location_kit import *  # noqa: E402,F403

HALF, DEPTH, CEIL = 6.0, 20.2, 4.6


def extra_materials(K):
    K.wall_violet = material("AR_Wall", "2A2236", rough=0.85)
    K.wall_trim = material("AR_Trim", "17121F", rough=0.6)
    K.folder = [material("AR_Folder%d" % i, c, rough=0.75) for i, c in
                enumerate(("8A7A5A", "6E5A3E", "5A4A3A", "7A6A4E", "4A3A2E"))]
    K.box_card = material("AR_Box", "5E4A34", rough=0.8)
    K.portrait = material("AR_Portrait", "3A3430", rough=0.6)
    K.face = material("AR_Face", "8A7666", rough=0.6)
    K.coat_dark = material("AR_PortraitCoat", "16161A", rough=0.8)
    K.cert = material("AR_Certificate", "C8B690", rough=0.7)
    K.seal = material("AR_Seal", "752E35", rough=0.4)
    K.rift = material("AR_Rift", "7A4FC0", glow="8A5AD8", strength=2.5)
    K.rift_blue = material("AR_RiftBlue", "5CAFCF", glow="3C9FCF", strength=2.5)
    K.lamp_violet = material("AR_LampGlass", "B9A0E8", glow="B9A0E8", strength=3.0)
    K.rug = material("AR_Rug", "3A1A2A", rough=0.95)
    K.rug2 = material("AR_RugPattern", "7A5A30", rough=0.95)
    K.ribbon = material("AR_Ribbon", "8A1E22", rough=0.5)
    K.memory = material("AR_MemoryLight", "5CAFCF", glow="5CAFCF", strength=5.0, alpha=0.6)


# ---------- предметы ----------
def archive_shelf(K, name="ArchiveShelf", W=2.2, H=3.4, D=0.45):
    """Высокий стеллаж с папками, коробками и свёртками; лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, H / 2, D / 2 - 0.02), (W, H, 0.04), K.wood_dark)
    for x in (-W / 2, W / 2):
        P.box((x, H / 2, 0), (0.06, H, D), K.wood_dark)
    shelves = [0.08 + i * 0.47 for i in range(8) if 0.08 + i * 0.47 < H - 0.15]
    for y in shelves:
        P.box((0, y, 0), (W, 0.035, D), K.wood_dark)
        P.box((0, y - 0.02, -D / 2 + 0.01), (W, 0.05, 0.02), K.mahogany)
    P.box((0, H - 0.06, -0.02), (W + 0.12, 0.12, D + 0.06), K.mahogany)
    for y in shelves[:-1]:
        x = -W / 2 + 0.06
        while x < W / 2 - 0.12:
            kind = random.random()
            if kind < 0.55:
                t = random.uniform(0.03, 0.06)
                h = random.uniform(0.26, 0.36)
                P.box((x + t / 2, y + 0.02 + h / 2, -0.02), (t, h, D - 0.12), random.choice(K.folder),
                      spin=random.choice((0, 0, 0, -8)))
                P.box((x + t / 2, y + 0.02 + h * 0.7, -D / 2 + 0.06), (t + 0.002, 0.04, 0.004), K.paper)
                x += t + 0.004
            elif kind < 0.8:
                w = random.uniform(0.25, 0.4)
                h = random.uniform(0.2, 0.3)
                P.box((x + w / 2, y + 0.02 + h / 2, -0.01), (w, h, D - 0.1), K.box_card)
                P.box((x + w / 2, y + 0.02 + h * 0.6, -D / 2 + 0.04), (0.08, 0.05, 0.004), K.paper)
                x += w + 0.02
            elif kind < 0.92:
                for k in range(random.randint(2, 4)):
                    P.cyl((x + 0.05, y + 0.06 + k * 0.07, -0.02), 0.035, D - 0.12, K.paper, axis="f", n=8)
                P.box((x + 0.05, y + 0.1, -D / 2 + 0.07), (0.075, 0.015, 0.01), K.ribbon)
                x += 0.12
            else:
                x += random.uniform(0.15, 0.3)
    P.obj(parent=rt)
    return rt


def portrait(K, name="Portrait", W=0.5, H=0.64, variant=0):
    """Портрет одного и того же человека в цилиндре; висит на стене, лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0, 0), (W + 0.1, H + 0.1, 0.05), K.brass if variant % 2 else K.mahogany)
    P.box((0, 0, -0.027), (W, H, 0.01), K.portrait)
    P.sphere((0, H * 0.08, -0.034), W * 0.17, K.face, n=12, s=(1, 1.25, 0.2))
    P.box((0, H * 0.27, -0.035), (W * 0.28, H * 0.2, 0.006), K.coat_dark)
    P.box((0, H * 0.17, -0.035), (W * 0.48, 0.015, 0.006), K.coat_dark)
    P.box((0, -H * 0.3, -0.034), (W * 0.75, H * 0.38, 0.006), K.coat_dark)
    if variant == 2:  # перечёркнутый
        for s in (-1, 1):
            P.box((0, 0, -0.04), (0.02, H * 1.1, 0.004), K.seal, spin=s * 38)
    P.box((0, -H / 2 - 0.02, -0.035), (W * 0.5, 0.04, 0.005), K.brass)
    P.obj(parent=rt)
    return rt


def certificate(K, name="DeathCertificate"):
    """Свидетельство о смерти в рамке с красной печатью; на стене, лицом в -f."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0, 0), (0.42, 0.56, 0.03), K.wood_dark)
    P.box((0, 0, -0.017), (0.36, 0.5, 0.004), K.cert)
    for i in range(7):
        P.box((0, 0.17 - i * 0.045, -0.02), (0.26 if i else 0.18, 0.012, 0.002), K.ink)
    P.cyl((0.1, -0.17, -0.02), 0.035, 0.005, K.seal, axis="f", n=12)
    P.obj(parent=rt)
    return rt


def card_catalog(K, name="CardCatalog", W=1.4, H=1.1, D=0.6):
    """Картотека с медными ручками; ящики лицом в -f, один выдвинут."""
    rt = root(name)
    P = Part(name)
    P.box((0, H / 2, 0), (W, H, D), K.wood_dark)
    P.box((0, H + 0.02, 0), (W + 0.06, 0.04, D + 0.06), K.mahogany)
    for i in range(6):
        for j in range(5):
            x = -W / 2 + W * (i + 0.5) / 6
            y = 0.1 + (H - 0.15) * (j + 0.5) / 5
            out = 0.25 if (i, j) == (2, 2) else 0.0
            P.box((x, y, -D / 2 - out + 0.005), (W / 6 - 0.02, (H - 0.15) / 5 - 0.02, 0.02), K.mahogany)
            P.box((x, y + 0.03, -D / 2 - out - 0.008), (0.06, 0.03, 0.006), K.brass)
            P.box((x, y - 0.02, -D / 2 - out - 0.012), (0.05, 0.012, 0.012), K.brass)
            if out:
                P.box((x, y, -D / 2 - out / 2), (W / 6 - 0.04, (H - 0.15) / 5 - 0.04, out), K.wood_dark)
                for k in range(8):
                    P.box((x, y + 0.03, -D / 2 - out + 0.03 + k * 0.025), (W / 6 - 0.06, 0.08, 0.003), K.paper)
    P.obj(parent=rt)
    return rt


def reading_desk(K, name="ReadingDesk"):
    """Наклонная конторка с раскрытым журналом и лампой; лицом в -f."""
    rt = root(name)
    P = Part(name)
    for x in (-0.5, 0.5):
        for z in (-0.25, 0.25):
            P.box((x, 0.5, z), (0.06, 1.0, 0.06), K.wood_dark)
    P.box((0, 1.05, 0), (1.2, 0.05, 0.65), K.mahogany, tilt=14)
    P.box((0, 0.25, 0), (1.05, 0.03, 0.55), K.wood_dark)
    P.box((-0.14, 1.11, -0.02), (0.26, 0.02, 0.36), K.paper, tilt=14, spin=-4)
    P.box((0.14, 1.11, -0.02), (0.26, 0.02, 0.36), K.paper, tilt=14, spin=4)
    P.box((0, 1.1, -0.02), (0.56, 0.015, 0.38), K.leather, tilt=14)
    for i in range(6):
        P.box((-0.14, 1.125, -0.12 + i * 0.04), (0.18, 0.003, 0.008), K.ink, tilt=14)
    P.obj(parent=rt)
    return rt


def violet_lamp(K, name="VioletLamp", chain=1.0):
    """Подвесная лампа с фиолетовым стеклом: точка опоры наверху цепи."""
    rt = root(name)
    P = Part(name)
    for i in range(int(chain / 0.09)):
        P.torus((0, -i * 0.09 - 0.045, 0), 0.03, 0.007, K.iron, axis="f" if i % 2 else "r", n=10, k=5)
    y0 = -chain
    P.lathe((0, y0, 0), [(0.0, 0.0), (0.06, 0.0), (0.32, -0.16), (0.34, -0.2), (0.0, -0.2)], K.brass, n=16)
    P.sphere((0, y0 - 0.28, 0), 0.13, K.lamp_violet, n=14, s=(1, 0.8, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, y0 - 0.3, 0), "Cold")
    return rt


def rift(K, name="TimeRift", R=1.0, seed=1, mat=None):
    """Висящая в воздухе трещина времени: ломаные светящиеся осколки и пара часовых обломков."""
    rt = root(name)
    P = Part(name)
    random.seed(seed)
    mat = mat or K.rift
    for _ in range(14):
        a = random.uniform(0, 360)
        d = random.uniform(0, R * 0.5)
        P.box((math.cos(rad(a)) * d, math.sin(rad(a)) * d * 1.3, random.uniform(-0.1, 0.1)),
              (0.025, random.uniform(0.2, 0.5) * R, 0.012), mat, spin=random.uniform(-60, 60), yaw=random.uniform(-30, 30))
    for _ in range(6):
        a = random.uniform(0, 360)
        d = random.uniform(R * 0.5, R)
        P.box((math.cos(rad(a)) * d, math.sin(rad(a)) * d, random.uniform(-0.3, 0.3)), (0.08, 0.1, 0.01), K.paper,
              yaw=random.uniform(0, 180), spin=random.uniform(0, 90))
    P.torus((R * 0.6, -R * 0.4, 0), 0.1, 0.012, K.brass, n=16, k=5, tilt=30)
    P.obj(parent=rt)
    light_mark(rt, (0, 0, 0), "Magic")
    return rt


def stopped_clock(K, name="StoppedClock", R=0.55):
    """Большие остановленные часы над аркой: 13 делений, трещина через циферблат."""
    rt = root(name)
    P = Part(name)
    P.cyl((0, 0, 0), R, 0.12, K.wood_dark, axis="f", n=48)
    P.torus((0, 0, -0.07), R, 0.06, K.brass, n=48, k=6)
    P.cyl((0, 0, -0.065), R - 0.08, 0.01, K.dial, axis="f", n=48)
    for i in range(13):
        a = rad(360 * i / 13)
        P.box((math.sin(a) * (R - 0.13), math.cos(a) * (R - 0.13), -0.075), (0.03, 0.09, 0.01), K.ink, spin=-360 * i / 13)
    P.box((0.15, 0.1, -0.08), (0.015, R * 1.5, 0.006), K.rift, spin=-20)
    P.box((-0.2, -0.4, -0.08), (0.012, R * 0.6, 0.006), K.rift, spin=35)
    P.obj(parent=rt)
    for nm, ln, sp in (("Hand_Hour", 0.25, -360 * 12 / 13), ("Hand_Minute", 0.4, 0.0)):
        H = Part(name + "_" + nm)
        H.box((0, ln / 2, -0.09 if nm == "Hand_Hour" else -0.1), (0.05, ln, 0.01), K.iron)
        H.obj(pivot=(0, 0, -0.09), parent=rt)
    return rt


# ---------- зал ----------
def hall(K, rt):
    F = Part("Floor")
    x = -HALF
    while x < HALF - 0.01:
        f = 0.0
        while f < DEPTH - 0.01:
            L = min(random.uniform(0.8, 1.8), DEPTH - f)
            F.box((x + 0.1, -0.02, f + L / 2), (0.195, 0.04, L - 0.005), random.choice((K.plank, K.plank2, K.wood_dark)))
            f += L
        x += 0.2
    F.box((0, 0.003, 9.5), (3.4, 0.006, 15), K.rug)
    F.box((0, 0.004, 9.5), (3.0, 0.006, 14.6), K.rug2)
    F.box((0, 0.005, 9.5), (2.7, 0.006, 14.3), K.rug)
    F.obj(parent=rt)

    W = Part("Walls")
    for s in (-1, 1):
        W.box((s * (HALF + 0.2), CEIL / 2, DEPTH / 2), (0.4, CEIL, DEPTH + 0.8), K.wall_violet)
        W.box((s * (HALF - 0.03), 0.5, DEPTH / 2), (0.06, 1.0, DEPTH), K.wood_dark)
        W.box((s * (HALF - 0.05), 1.03, DEPTH / 2), (0.1, 0.06, DEPTH), K.mahogany)
        for f in range(1, 20, 3):
            W.box((s * (HALF - 0.12), CEIL / 2, f + 0.5), (0.25, CEIL, 0.3), K.wall_trim)
    W.box((0, CEIL / 2, -0.2), (2 * HALF + 0.8, CEIL, 0.4), K.wall_violet)
    walls = W.obj(parent=rt)
    c = Part("cut_walls")
    c.box((0, 1.25, -0.2), (1.4, 2.5, 2), K.stone)
    c.box((-HALF - 0.2, 2.2, 6.9), (1.0, 1.7, 1.2), K.stone)
    boolean_cut(walls, [c.obj()])

    C = Part("Ceiling")
    C.box((0, CEIL + 0.1, DEPTH / 2), (2 * HALF + 0.8, 0.2, DEPTH + 0.8), K.wall_trim)
    for f in range(1, 20, 3):
        C.box((0, CEIL - 0.15, f + 0.5), (2 * HALF, 0.3, 0.3), K.wood_dark)
        for s in (-1, 1):
            C.box((s * (HALF - 0.6), CEIL - 0.5, f + 0.5), (1.0, 0.15, 0.25), K.wood_dark, spin=s * 30)
    C.box((0, CEIL - 0.1, DEPTH / 2), (0.3, 0.2, DEPTH), K.wood_dark)
    C.obj(parent=rt)

    B = Part("EndWall")
    B.box((0, CEIL / 2, DEPTH + 0.2), (2 * HALF + 0.8, CEIL, 0.4), K.wall_violet)
    back = B.obj(parent=rt)
    c = Part("cut_end")
    c.box((0, 1.2, DEPTH + 0.2), (1.6, 2.4, 2), K.stone)
    c.cyl((0, 2.4, DEPTH + 0.2), 0.8, 2, K.stone, axis="f", n=32)
    boolean_cut(back, [c.obj()])
    # Арка спуска: каменное обрамление, ступени вниз, голубое свечение снизу.
    A = Part("DescentArch")
    for s in (-1, 1):
        A.box((s * 0.95, 1.2, DEPTH - 0.02), (0.3, 2.4, 0.2), K.stone)
    A.torus((0, 2.4, DEPTH - 0.02), 0.95, 0.15, K.stone, n=32, k=4)
    for i in range(6):
        A.box((0, -0.1 - i * 0.18, DEPTH + 0.5 + i * 0.3), (1.6, 0.18, 0.3), K.stone)
    A.box((0, -1.2, DEPTH + 2.5), (1.8, 0.05, 1.0), K.rift_blue)
    A.box((0, 1.0, DEPTH + 2.2), (1.8, 4, 0.1), K.stone_dark)
    A.obj(parent=rt)
    light_mark(rt, (0, 0.2, DEPTH + 1.5), "Magic")

    # Окно с фиолетовым туманом (Window в SceneBuilder: слева, f=6.9).
    Wd = Part("Window")
    Wd.box((-HALF + 0.02, 2.2, 6.9), (0.04, 1.7, 1.2), K.glass_night)
    for k in range(3):
        Wd.box((-HALF + 0.04, 2.2, 6.3 + 0.6 * k), (0.06, 1.7, 0.06), K.wood_dark)
    for y in (1.35, 2.2, 3.05):
        Wd.box((-HALF + 0.04, y, 6.9), (0.06, 0.06, 1.3), K.wood_dark)
    Wd.obj(parent=rt)


def furnish(K, rt, T):
    I = lambda key, p, yaw=0.0: instance(T[key], rt, p, yaw)
    # Стеллажи вдоль правой и левой стен (как в SceneBuilder).
    for f in (5.6, 10.4, 15.2, 17.6):
        I("ArchiveShelf", (HALF - 0.25, 0, f), 90)
    I("ArchiveShelf", (HALF - 0.25, 0, 1.6), 90)
    for f in (8.6, 13.0):
        I("ArchiveShelf", (-HALF + 0.25, 0, f), -90)
    # Портреты одного человека и свидетельства о смерти на левой стене.
    for n, f in enumerate((1.6, 2.7, 3.9, 4.9, 15.9, 17.0, 18.9)):
        I("Portrait_%d" % (n % 3), (-HALF + 0.03, 1.7 + n % 2 * 0.85, f), -90)
    for k, (f, y) in enumerate(((10.3, 3.3), (10.8, 3.4), (11.3, 3.25), (10.55, 2.7), (11.05, 2.75))):
        I("DeathCertificate", (-HALF + 0.03, y, f), -90)
    I("CardCatalog", (3.4, 0, 11.0), 90)
    I("CardCatalog", (-3.6, 0, 3.8), -90)
    I("ReadingDesk", (3.5, 0, 13.2), 90)
    I("Stool", (2.9, 0, 13.0))
    I("Chest", (-5.4, 0, 17.4), -90)
    I("Papers", (-3.5, 0.0, 6.0))
    I("Papers", (3.6, 1.12, 13.0))
    I("Papers", (0.6, 0.0, 9.2))
    I("Papers", (-0.8, 0.0, 14.5))
    I("Candle", (-5.42, 1.03, 1.1))
    I("Candle", (4.9, 3.25, 7.9))
    for f in (4, 10, 16):
        I("VioletLamp", (0, CEIL - 0.1, f))
    I("TimeRift_Violet", (-2.2, 2.7, 12))
    I("TimeRift_Blue", (2.6, 2.8, 4.8))
    I("StoppedClock", (0, 4.0, DEPTH - 0.1))


def build(K):
    extra_materials(K)
    random.seed(20)
    T = {}
    T["ArchiveShelf"] = archive_shelf(K)
    for v in range(3):
        T["Portrait_%d" % v] = portrait(K, "Portrait_%d" % v, variant=v)
    T["DeathCertificate"] = certificate(K)
    T["CardCatalog"] = card_catalog(K)
    T["ReadingDesk"] = reading_desk(K)
    T["VioletLamp"] = violet_lamp(K)
    T["TimeRift_Violet"] = rift(K, "TimeRift_Violet", 1.2, 3)
    T["TimeRift_Blue"] = rift(K, "TimeRift_Blue", 0.9, 8, K.rift_blue)
    T["StoppedClock"] = stopped_clock(K)
    own = list(T)
    T["Stool"] = stool(K)
    T["Chest"] = chest(K)
    T["Papers"] = papers(K)
    T["Candle"] = candle(K)
    rt = root("Archive")
    hall(K, rt)
    furnish(K, rt, T)
    cfg = {
        "world": (0.02, 0.015, 0.03),
        "fog": ((0, CEIL / 2, DEPTH / 2), (2 * HALF, CEIL, DEPTH), 0.02),
        "fog_color": (0.75, 0.65, 0.95),
        "spots": [((-HALF - 3, 4.5, 6.9), (0, 0.3, 8.5), 1500, (0.7, 0.6, 1.0), 25, 0.5)],
        "areas": [((0, 2.5, 0.5), (0, 1.5, 10), 80, (0.7, 0.6, 1.0), 3.0)],
        "points": [((0, CEIL - 1.5, f), 220, (0.72, 0.55, 1.0), 0.2) for f in (4, 10, 16)]
                  + [((0, 0.5, DEPTH + 1.2), 120, (0.4, 0.75, 0.9), 0.3), ((-4.5, 2.5, 3.0), 60, (0.7, 0.55, 1.0), 0.5),
                     ((-4.5, 2.5, 17.0), 60, (0.7, 0.55, 1.0), 0.5)],
        "cold": 0, "warm": 15, "magic": 30, "exposure": 1.4,
        "shots": [("archive_main", (0, 1.7, 0.6), (0, 1.6, DEPTH), 20),
                  ("archive_portraits", (1.5, 1.8, 7.0), (-HALF, 2.2, 3.5), 26),
                  ("archive_end", (-2.5, 1.7, 9.0), (1.0, 2.0, DEPTH), 24)],
    }
    return rt, T, own, cfg


run(build, "Archive")
