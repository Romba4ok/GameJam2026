# Вырезает из макетов окон и диалогов (image/ui_*.png, присланы Romba4ok) рамки, кнопки, портреты и
# картинки; надписи стираются, чтобы игра печатала свой текст. Оригиналы только читаются.
# Запуск из корня репозитория: python -E tools/menu/prepare_windows.py
import sys
from pathlib import Path
import numpy as np
import cv2
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Game/Assets/UI/Documents/Resources/Papers"
rng = np.random.default_rng(13)


def load(name):
    a = np.array(Image.open(ROOT / "image" / f"{name}.png").convert("RGB"))
    assert abs(a.shape[1] - 1672) <= 1 and a.shape[0] == 941, f"макет {name} изменился: проверь координаты"
    return a


def lum(a):
    return cv2.cvtColor(np.clip(a, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY).astype(np.float32)


def save(name, rgb, alpha=None):
    rgb = np.clip(rgb, 0, 255).astype(np.uint8)
    if alpha is not None:
        rgb = np.dstack([rgb, np.clip(alpha * 255, 0, 255).astype(np.uint8)])
    Image.fromarray(rgb).save(OUT / f"ui_{name}.png")
    print(name, rgb.shape[1], rgb.shape[0])


def crop(a, box):
    x0, y0, x1, y1 = box
    return a[y0:y1, x0:x1].copy()


def strip(a, boxes, level=18, grow=3):
    """Стирает светлые буквы внутри прямоугольников."""
    gray = lum(a)
    mask = np.zeros(gray.shape, np.uint8)
    for x0, y0, x1, y1 in boxes:
        part = gray[y0:y1, x0:x1]
        ground = cv2.medianBlur(part.astype(np.uint8), 31).astype(np.float32)
        mask[y0:y1, x0:x1] |= ((part - ground) > level).astype(np.uint8) * 255
    mask = cv2.dilate(mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (grow * 2 + 1,) * 2))
    return cv2.inpaint(a, mask, 6, cv2.INPAINT_TELEA)


def flat(a, box, sample, edge=14):
    """Заливает область цветом и зерном чистого участка окна."""
    clean = crop(a, sample).astype(np.float32)
    base = np.median(clean.reshape(-1, 3), axis=0)
    grain = clean - cv2.GaussianBlur(clean, (0, 0), 5)
    x0, y0, x1, y1 = box
    reps = ((y1 - y0) // grain.shape[0] + 1, (x1 - x0) // grain.shape[1] + 1, 1)
    out = a.astype(np.float32).copy()
    mask = np.zeros(a.shape[:2], np.float32)
    mask[y0:y1, x0:x1] = 1
    mask = cv2.GaussianBlur(mask, (0, 0), edge / 2)[..., None]
    layer = out.copy()
    layer[y0:y1, x0:x1] = base + np.tile(grain, reps)[:y1 - y0, :x1 - x0]
    layer = cv2.copyMakeBorder(layer[y0:y1, x0:x1], y0, a.shape[0] - y1, x0, a.shape[1] - x1, cv2.BORDER_REPLICATE)
    return np.clip(out * (1 - mask) + layer * mask, 0, 255).astype(np.uint8)


def gold(a, value=105, warm=22):
    f = a.astype(np.float32)
    return ((lum(a) > value) & (f[..., 0] > f[..., 2] + warm)).astype(np.float32)


def shape(size, rects=(), circles=(), polys=(), soft=0.8):
    mask = np.zeros(size, np.uint8)
    for x0, y0, x1, y1 in rects:
        cv2.rectangle(mask, (x0, y0), (x1, y1), 255, -1)
    for cx, cy, r in circles:
        cv2.circle(mask, (cx, cy), r, 255, -1)
    for p in polys:
        cv2.fillPoly(mask, [np.array(p, np.int32)], 255)
    return cv2.GaussianBlur(mask, (0, 0), soft).astype(np.float32) / 255


def cut(a, box, alpha):
    x0, y0, x1, y1 = box
    return crop(a, box), alpha[y0:y1, x0:x1]


def feather(part, width=18):
    h, w = part.shape[:2]
    y, x = np.mgrid[0:h, 0:w]
    return np.clip(np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y)) / width, 0, 1)


def lit(part, low=14, span=34):
    """Предмет на тёмно-синем окне: прозрачность по превышению яркости над фоном плюс мягкий край."""
    gray = lum(part)
    ground = np.percentile(gray, 12)
    mask = np.clip((gray - ground - low) / span, 0, 1)
    # Тёмные части предметов не должны стать дырами: силуэт заливается целиком.
    near = cv2.morphologyEx((mask > 0.3).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((31, 31), np.uint8))
    contours, _ = cv2.findContours(near, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    solid = np.zeros(near.shape, np.uint8)
    cv2.drawContours(solid, [c for c in contours if cv2.contourArea(c) > 600], -1, 1, -1)
    return np.maximum(mask, cv2.GaussianBlur(solid.astype(np.float32), (0, 0), 3)) * feather(part, 14)


# ---------- окно (из «Дверь на улицу»): рамка без надписей и кнопки ----------
door = load("ui_door")
window = flat(door, (398, 140, 1292, 792), (470, 420, 1200, 640), 12)
size = window.shape[:2]
body = shape(size, rects=[(337, 114, 1335, 819)])
over = shape(size, rects=[(640, 58, 1040, 118), (780, 815, 900, 842), (1278, 104, 1342, 175), (330, 755, 375, 824)],
             circles=[(343, 142, 38), (379, 103, 39), (1297, 789, 44), (1338, 764, 29)])
trim = cv2.GaussianBlur(cv2.dilate(gold(window, 95), np.ones((3, 3), np.uint8)), (0, 0), 0.7)
alpha = np.maximum(body, over * trim)
alpha = np.maximum(alpha, shape(size, circles=[(343, 142, 24), (379, 103, 24), (1297, 789, 28), (1338, 764, 17)]))
save("window", *cut(window, (300, 58, 1366, 844), alpha))

part = crop(door, (430, 216, 1246, 258))
save("rule", part, np.clip((lum(part) - 45) / 70, 0, 1) * feather(part, 6))


def plaque(a, name, box, text, points, level=14):
    a = strip(a, [text], level)
    mask = shape(a.shape[:2], polys=[points])
    save(name, *cut(a, box, mask))


plaque(door, "button", (466, 692, 1208, 768), (720, 712, 955, 748),
       [(469, 730), (478, 708), (495, 699), (1178, 699), (1196, 708), (1204, 730), (1196, 752), (1178, 762), (495, 762), (478, 752)])
clock = load("ui_clock")
plaque(clock, "button_on", (498, 478, 1236, 550), (705, 498, 1015, 532), [(504, 486), (514, 481), (1220, 481), (1231, 492), (1231, 536), (1220, 547), (514, 547), (504, 536)])
plaque(clock, "small", (451, 395, 630, 454), (480, 408, 610, 440), [(453, 400), (458, 396), (624, 396), (629, 402), (629, 446), (624, 452), (458, 452), (453, 446)])
box = strip(clock, [(752, 300, 925, 368)], 20, 4)
mask = np.maximum(shape(box.shape[:2], rects=[(706, 291, 970, 374)]), np.clip((lum(box) - 55) / 70, 0, 1))
save("timebox", *cut(box, (540, 286, 1136, 380), mask * 1.0))

# ---------- картинки внутри окна ----------
echo = load("ui_echo")
watch = shape(echo.shape[:2], circles=[(423, 522, 99), (394, 372, 27)], rects=[(381, 385, 409, 430)], soft=1.2)
chain = cv2.GaussianBlur(gold(echo, 48, 12), (0, 0), 0.7) * shape(echo.shape[:2], polys=[[(425, 165), (460, 165), (405, 285), (385, 350), (362, 350), (350, 290)]])
save("watch", *cut(echo, (322, 160, 528, 626), np.maximum(watch, chain)))

for name, source, area in (("news", "ui_murder", (384, 396, 902, 690)), ("memory", "ui_memory", (354, 368, 644, 720)),
                           ("witness", "ui_witness", (340, 452, 724, 733)), ("eleanor", "ui_eleanor", (342, 528, 730, 724)),
                           ("ink", "ui_missing", (948, 478, 1388, 712))):
    part = crop(load(source), area)
    alpha = lit(part)
    if name == "memory":
        alpha[:52, 104:] = 0  # конец строки из макета над пером
    save(name, part, alpha)

seal = load("ui_eleanor")
mask = cv2.GaussianBlur(((lum(seal) > 62) & (seal[..., 0].astype(int) > seal[..., 2].astype(int) + 12)).astype(np.float32), (0, 0), 0.8)
mask = np.maximum(mask * shape(seal.shape[:2], polys=[[(1222, 232), (1262, 200), (1318, 122), (1332, 128), (1318, 200), (1302, 215), (1325, 305), (1275, 300), (1262, 262), (1222, 250)]]),
                  shape(seal.shape[:2], circles=[(1292, 233, 29)]))
save("seal", *cut(seal, (1215, 115, 1335, 308), mask))

missing = load("ui_missing")
save("photos", *cut(missing, (276, 86, 450, 270), shape(missing.shape[:2], polys=[[(280, 136), (318, 129), (318, 92), (338, 90), (348, 122), (407, 108), (445, 238), (312, 266)]])))

hale = load("ui_hale")
arch = shape(hale.shape[:2], polys=[[(392, 292), (400, 290), (408, 272), (425, 262), (440, 250), (470, 244), (488, 234), (502, 234), (520, 244), (552, 250), (568, 262), (584, 272), (591, 290), (600, 292), (600, 537), (576, 545), (540, 560), (497, 586), (454, 560), (416, 545), (392, 537)]])
save("portrait_hale", *cut(hale, (388, 230, 606, 590), arch))

# ---------- диалог снизу (из «Голос Элеоноры за дверью») ----------
voice = load("ui_voice")
part = crop(voice, (206, 580, 260, 626))
save("wave", part, np.clip((lum(part) - 55) / 80, 0, 1))

talk = voice.copy()
talk[562:645, 188:724] = talk[562:645, 964:1500]  # под табличкой имени: чистый участок той же кромки
talk = flat(talk, (176, 628, 1436, 862), (240, 815, 760, 856), 10)
size = talk.shape[:2]
alpha = np.maximum(shape(size, rects=[(131, 606, 1546, 875)]), shape(size, circles=[(146, 620, 27), (1528, 619, 29), (146, 861, 27), (1528, 861, 27)]))
save("talk", *cut(talk, (116, 590, 1558, 892), alpha))

tag = strip(voice, [(288, 585, 672, 622), (206, 578, 262, 628)], 22, 3)
mask = shape(tag.shape[:2], polys=[[(190, 590), (202, 572), (222, 564), (262, 563), (278, 564), (684, 564), (699, 572), (706, 589), (720, 603), (704, 618), (698, 634), (682, 640), (268, 639), (252, 640), (222, 639), (202, 630), (190, 612)]])
save("plate", *cut(tag, (188, 564, 722, 642), mask))

eleanor = load("ui_talk_eleanor")
mask = shape(eleanor.shape[:2], polys=[[(95, 722), (100, 705), (112, 698), (122, 681), (142, 672), (170, 666), (222, 666), (250, 672), (270, 681), (280, 698), (292, 705), (296, 722), (296, 868), (284, 888), (270, 893), (122, 893), (104, 886), (95, 868)]])
save("talk_eleanor", *cut(eleanor, (92, 662, 300, 896), mask))

arthur = load("ui_talk_arthur")
mask = shape(arthur.shape[:2], polys=[[(258, 730), (266, 716), (288, 708), (302, 700), (301, 678), (312, 671), (366, 671), (374, 678), (374, 699), (384, 704), (398, 710), (410, 726), (413, 740), (413, 862), (400, 880), (375, 886), (292, 886), (270, 879), (258, 862)]])
save("talk_arthur", *cut(arthur, (255, 665, 416, 889), mask))

# ---------- финал: фон целиком без надписей, знак бесконечности отдельно ----------
ending = load("ui_ending")
part = crop(ending, (600, 458, 1076, 540))
save("infinity", part, np.clip((lum(part) - 40) / 60, 0, 1) * feather(part, 10))
clean = strip(ending, [(590, 160, 1100, 222), (370, 305, 1300, 432), (715, 665, 960, 705)], 16, 4)
clean = flat(clean, (596, 456, 1080, 542), (1090, 460, 1260, 540), 12)
save("ending", clean)
