# Готовит ресурсы журнала заданий из макета image/quests.new.png (под панелью и пергаментом подставляется фон главного меню).
# Оригинал только читается. Запуск из корня репозитория: python -E tools/menu/prepare_quests.py
# В копии без папки image путь к макету можно передать первым аргументом.
import sys
from pathlib import Path
import numpy as np
import cv2
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "image/quests.new.png"
OUT = ROOT / "Game/Assets/UI/Quests/Resources/Quests"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(13)

ref = np.array(Image.open(SOURCE).convert("RGB")).astype(np.float32)
H, W = ref.shape[:2]
assert (W, H) == (1672, 941), "референс журнала изменился: проверь координаты в этом скрипте и в QuestLog"
menu = np.array(Image.open(ROOT / "Game/Assets/UI/MainMenu/Resources/Menu/background.png").convert("RGB")).astype(np.float32)


def save(name, pixels):
    Image.fromarray(np.clip(pixels + 0.5, 0, 255).astype(np.uint8)).save(OUT / name)


def lum(a):
    return a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11


def rect_mask(*rects):
    mask = np.zeros((H, W), bool)
    for x0, y0, x1, y1 in rects:
        mask[max(0, y0):y1, max(0, x0):x1] = True
    return mask


def grow(mask, radius):
    kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (radius * 2 + 1, radius * 2 + 1))
    return cv2.dilate(mask.astype(np.uint8), kernel).astype(bool)


def inpaint(image, mask, radius=5):
    return cv2.inpaint(np.clip(image, 0, 255).astype(np.uint8), mask.astype(np.uint8) * 255, radius, cv2.INPAINT_TELEA).astype(np.float32)


def blur(a, sigma):
    return cv2.GaussianBlur(a, (0, 0), sigma)


def polygon(points, scale=4, soft=0.6):
    """Маска многоугольника во весь макет со сглаженным краем."""
    big = Image.new("L", (W * scale, H * scale), 0)
    ImageDraw.Draw(big).polygon([(x * scale, y * scale) for x, y in points], fill=255)
    small = np.array(big.resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
    return blur(small, soft) if soft else small


def edge_fade(alpha, width):
    for k in range(width):
        f = k / width
        alpha[k, :] *= f; alpha[-1 - k, :] *= f; alpha[:, k] *= f; alpha[:, -1 - k] *= f
    return alpha


def quilt(image, patches, h, w):
    """Зерно: лоскуты настоящей фактуры с чистых мест макета, без средних частот."""
    details = [image[b:d, a:c] - blur(image[b:d, a:c], 9) for a, b, c, d in patches]
    size, step = 32, 19
    total = np.zeros((h + size * 2, w + size * 2, 3))
    weight = np.zeros((h + size * 2, w + size * 2, 1))
    ramp = np.sin(np.linspace(0, np.pi, size + 2)[1:-1]) ** 2
    window = np.outer(ramp, ramp)[..., None]
    for py in range(0, h + size, step):
        for px in range(0, w + size, step):
            d = details[rng.integers(len(details))]
            sx, sy = rng.integers(0, d.shape[1] - size), rng.integers(0, d.shape[0] - size)
            block = d[sy:sy + size, sx:sx + size]
            if rng.random() < 0.5:
                block = block[:, ::-1]
            if rng.random() < 0.5:
                block = block[::-1]
            total[py:py + size, px:px + size] += block * window
            weight[py:py + size, px:px + size] += window ** 2
    return (total / np.sqrt(np.maximum(weight, 1e-3)))[:h, :w]


def refill(image, hole, page, patches, mottling=1.0):
    """Тон внутри дыры плавно натягивается между чистыми краями (уравнение Лапласа), сверху кладётся настоящее зерно."""
    x0, y0, x1, y1 = page
    area, gap = image[y0:y1, x0:x1], grow(hole, 2)[y0:y1, x0:x1]
    clean = (~gap).astype(np.float32)
    known = blur(area * clean[..., None], 5) / np.maximum(blur(clean, 5), 1e-3)[..., None]
    h, w = gap.shape
    small = cv2.resize(known.astype(np.float32), (w // 4, h // 4), interpolation=cv2.INTER_AREA)
    holes = cv2.resize(gap.astype(np.float32), (w // 4, h // 4), interpolation=cv2.INTER_AREA) > 0.01
    small = inpaint(small, holes, 6).astype(np.float64)
    for _ in range(2500):
        around = np.pad(small, ((1, 1), (1, 1), (0, 0)), mode="edge")
        mean = (around[:-2, 1:-1] + around[2:, 1:-1] + around[1:-1, :-2] + around[1:-1, 2:]) / 4
        small[holes] = mean[holes]
    low = cv2.resize(small.astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    mottle = cv2.resize(rng.normal(0, 1, (h // 28 + 2, w // 28 + 2)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    new = low + quilt(image, patches, h, w) + mottle[..., None] * np.array([2.0, 1.8, 1.4]) * mottling
    cover = np.maximum(blur(grow(hole, 3).astype(np.float32), 2.5), hole.astype(np.float32))[y0:y1, x0:x1, None]
    out = image.copy()
    out[y0:y1, x0:x1] = area * (1 - cover) + new * cover
    return out


def lifted(under, rect, name, dark=False, threshold=3.0, full=60.0):
    """Линия или значок с прозрачностью: отличие макета от чистой подложки."""
    x0, y0, x1, y1 = rect
    below = blur(under, 1.5)[y0:y1, x0:x1]
    over = ref[y0:y1, x0:x1]
    a = np.clip(((lum(over) - lum(below)) * (-1 if dark else 1) - threshold) / full, 0, 1)
    colour = np.clip(below + (over - below) / np.maximum(a, 0.08)[..., None], 0, 255)
    alpha = a.copy()
    for k in range(3):
        alpha[:, k] *= k / 3; alpha[:, -1 - k] *= k / 3
    save(name, np.dstack([colour, alpha * 255]))


# ---------- пергамент без надписей ----------
PAPER = (620, 200, 1470, 906)
lines = rect_mask((700, 352, 1378, 374), (857, 429, 1362, 442), (895, 607, 1350, 620))
words = rect_mask((698, 266, 1312, 352), (708, 475, 1292, 526), (778, 668, 1196, 714))
plates = rect_mask((684, 404, 864, 468), (684, 584, 902, 645), (699, 656, 770, 727))
clear = lines & rect_mask((0, 0, 1255, H), (0, 0, W, 374))  # справа внизу линии идут по гравюре: там локальная заливка
paper = inpaint(ref, lines & ~clear, 4)
paper = refill(paper, words | plates | clear, (650, 242, 1420, 760),
               [(720, 244, 1060, 278), (730, 740, 1000, 850), (1020, 530, 1200, 596), (880, 536, 1200, 580), (920, 628, 1200, 664)])

# ---------- контур листа: тёплая светлая бумага на холодном тёмном фоне ----------
warm = ((ref[..., 0] - ref[..., 2] > 14) & (lum(ref) > 34) | words | plates) & rect_mask((626, 205, 1466, 898))
warm = cv2.morphologyEx(warm.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
warm = cv2.morphologyEx(warm, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
count, labels, stats, _ = cv2.connectedComponentsWithStats(warm)
warm = (labels == 1 + stats[1:, cv2.CC_STAT_AREA].argmax()).astype(np.uint8)
contours, _ = cv2.findContours(warm, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
solid = np.zeros((H, W), np.uint8)
cv2.drawContours(solid, contours, -1, 1, cv2.FILLED)
solid = blur(solid.astype(np.float32), 0.8)
x0, y0, x1, y1 = PAPER
sheet = solid[y0:y1, x0:x1]
shadow = np.zeros_like(sheet)
shadow[9:, :] = sheet[:-9, :]
shadow = np.maximum(blur(shadow, 9) * 0.75, blur(sheet, 4) * 0.55)
alpha = sheet + shadow * (1 - sheet)
colour = paper[y0:y1, x0:x1] * (sheet / np.maximum(alpha, 1e-3))[..., None]
save("paper.png", np.dstack([colour, edge_fade(alpha, 5) * 255]))

lifted(paper, (700, 352, 1380, 374), "rule_title.png", dark=True, threshold=7, full=95)
lifted(paper, (897, 607, 1347, 620), "rule_plate.png", dark=True, threshold=7, full=95)

# ---------- левая панель без содержимого ----------
PANEL = (92, 237, 614, 790)
# Внутренность панели — ровное тёмное поле: тон и зерно берутся из пустого низа панели, надписи не участвуют.
panel = ref.copy()
tone = np.median(ref[690:778, 105:600].reshape(-1, 3), 0)
panel[240:787, 95:610] = tone + quilt(ref, [(105, 690, 340, 780), (340, 690, 600, 780)], 547, 515)
save("panel.png", panel[PANEL[1]:PANEL[3], PANEL[0]:PANEL[2]])

lifted(panel, (133, 312, 590, 331), "rule_head.png")
lifted(panel, (141, 541, 182, 577), "check.png", threshold=10, full=70)

# ---------- кнопки без надписей ----------
def unlettered(rect, text, patches):
    """Кнопка с вычищенной надписью: letters — всё заметно светлее подложки внутри text."""
    x0, y0, x1, y1 = text
    letters = rect_mask(text) & (lum(ref) > np.percentile(lum(ref[y0:y1, x0:x1]), 55) + 22)
    return refill(ref, grow(letters, 2), rect, patches, mottling=0.2)


def glowing(image, under, rect, pad, name, floor=26.0):
    x0, y0, x1, y1 = rect
    button = image[y0 - pad:y1 + pad, x0 - pad:x1 + pad]
    a = np.clip((button - under[y0 - pad:y1 + pad, x0 - pad:x1 + pad]).max(axis=2) / floor, 0, 1)
    a[pad:-pad, pad:-pad] = 1
    save(name, np.dstack([button, edge_fade(a, 4) * 255]))


ACTIVE, ROW, BACK = (115, 346, 597, 415), (117, 529, 596, 590), (99, 810, 609, 885)
active = unlettered(ACTIVE, (138, 358, 505, 405), [(505, 354, 590, 408), (500, 360, 560, 408)])
glowing(active, panel, ACTIVE, 10, "row_on.png")
row = unlettered(ROW, (138, 537, 545, 585), [(545, 535, 590, 585), (420, 676, 590, 740)])
save("row.png", row[ROW[1]:ROW[3], ROW[0]:ROW[2]])

# ---------- фон: видимое из макета, под интерфейсом — фон главного меню (та же улица) ----------
letters = rect_mask((66, 72, 800, 152), (84, 170, 304, 222)) & (ref[..., 2] > 112) & (ref[..., 1] > 135)
rules = rect_mask((82, 154, 912, 169)) & (lum(ref) > 34)
hidden = grow(letters | rules, 7)
background = inpaint(ref, hidden, 6)
CX, CY, R = 85.0, 137.0, 158.0
gy, gx = np.mgrid[0:H, 0:W].astype(np.float32)
radius, angle = np.hypot(gx - CX, gy - CY), np.arctan2(gy - CY, gx - CX)
todo = hidden & (radius < R)
for turn in (-1, -2, 1, -3, 2, 3, -4, 4, -5, 5, 6):
    sx = (CX + radius * np.cos(angle + turn * np.pi / 6)).astype(np.float32)
    sy = (CY + radius * np.sin(angle + turn * np.pi / 6)).astype(np.float32)
    inside = (sx >= 0) & (sx < W - 1) & (sy >= 0) & (sy < H - 1)
    bad = cv2.remap(hidden.astype(np.float32), sx, sy, cv2.INTER_LINEAR, borderValue=1) > 0.01
    take = todo & inside & ~bad
    copy = cv2.remap(ref, sx, sy, cv2.INTER_LINEAR)
    # яркость берётся у окружения: низ циферблата в макете темнее верха
    gain = (blur(lum(background), 12) + 6) / (blur(lum(copy), 12) + 6)
    background[take] = np.clip(copy * np.clip(gain, 0.4, 1.3)[..., None], 0, 255)[take]
    todo &= ~take
lifted(background, (82, 151, 900, 171), "rule_game.png")
covered = rect_mask((84, 230, 622, 800), (90, 800, 620, 896), (620, 197, 1470, 906))
# Надписей и рамок в подложке быть не должно даже на переходе: сначала всё закрытое выглаживается.
small = inpaint(cv2.resize(background, (418, 235), interpolation=cv2.INTER_AREA),
                cv2.resize(grow(covered, 6).astype(np.uint8) * 255, (418, 235), interpolation=cv2.INTER_NEAREST) > 0, 6)
smooth = blur(cv2.resize(small, (W, H), interpolation=cv2.INTER_CUBIC), 7)
inside = cv2.distanceTransform(grow(covered, 4).astype(np.uint8), cv2.DIST_L2, 5)
near = np.clip(inside / 8.0, 0, 1)[..., None]
far = np.clip((inside - 8) / 40.0, 0, 1)[..., None]
background = background * (1 - near) + smooth * near
# Фон меню чуть другого тона: на границе он подгоняется под макет, поправка гаснет вглубь.
ring = grow(covered, 12) & ~grow(covered, 4)
small_ring = cv2.resize(ring.astype(np.float32), (418, 235), interpolation=cv2.INTER_AREA) > 0.3
gap = blur((background - menu) * ring[..., None], 6) / np.maximum(blur(ring.astype(np.float32), 6), 1e-3)[..., None]
gap = cv2.resize(gap.astype(np.float32), (418, 235), interpolation=cv2.INTER_AREA) + 128
gap = inpaint(gap, ~small_ring, 6) - 128
fix = blur(cv2.resize(gap, (W, H), interpolation=cv2.INTER_CUBIC), 9) * np.clip(1 - inside / 150.0, 0, 1)[..., None]
background = background * (1 - far) + np.clip(menu + fix, 0, 255) * far
# Малая шестерня вынимается из фона: в игре она вращается за ободом циферблата.
GEAR, DIAL = (251.0, 62.0), (85.0, 137.0, 156.0)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
outside = np.hypot(xx - DIAL[0], yy - DIAL[1]) - DIAL[2]
disc = ((np.hypot(xx - GEAR[0], yy - GEAR[1]) < 66) & (outside > 0.5)).astype(np.float32)
dark = np.median(ref[14:60, 330:352].reshape(-1, 3), 0) + rng.normal(0, 1.5, (H, W, 1))
mix = (blur(disc, 1.5) * (outside > 0))[..., None]
background = background * (1 - mix) + dark * mix
save("background.png", background)

# ---------- «Назад» ----------
back = unlettered(BACK, (270, 818, 445, 878), [(120, 822, 262, 874), (450, 822, 590, 874)])
glowing(back, smooth, BACK, 8, "back.png", floor=40.0)


# ---------- таблички «Цель» и «Награда», значок часов ----------
def plate(box, chamfer, source, name):
    x0, y0, x1, y1 = box
    c = chamfer
    shape = polygon([(x0, y0 + c), (x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c)])
    box = (x0 - 3, y0 - 3, x1 + 3, y1 + 4)
    cut = shape[box[1]:box[3], box[0]:box[2]]
    drop = np.zeros_like(cut)
    drop[2:, :] = cut[:-2, :]
    drop = blur(drop, 1.6) * 0.55
    a = cut + drop * (1 - cut)
    pixels = source[box[1]:box[3], box[0]:box[2]] * (cut / np.maximum(a, 1e-3))[..., None] + np.array((40, 24, 10)) * (1 - cut / np.maximum(a, 1e-3))[..., None]
    save(name, np.dstack([pixels, a * 255]))


sample = np.median(ref[418:456, 814:850].reshape(-1, 3), 0)
shade = sample * (1.1 - 0.2 * np.clip((np.mgrid[0:H, 0:W][0] - 416) / 40.0, 0, 1))[..., None] + rng.normal(0, 2.2, (H, W, 1))
inner = polygon([(694, 423), (701, 416), (844, 416), (852, 423), (852, 449), (844, 456), (701, 456), (694, 449)], soft=0.8)[..., None]
plain = ref * (1 - inner) + shade * inner
plate((688, 410, 859, 462), 11, plain, "plate.png")
plate((704, 661, 766, 723), 8, ref, "hourglass.png")

print("готово:", len(list(OUT.glob("*.png"))), "картинок в", OUT.relative_to(ROOT))
