# Готовит ресурсы инвентаря из макета image/inventory.png и временные иконки предметов.
# Оригинал только читается. Запуск из корня репозитория: python -E tools/menu/prepare_inventory.py
# Чтобы заменить временную иконку на финальную, положи PNG с прозрачностью в Icons/<id предмета>.png
# и убери этот id из списка ниже (иначе следующий запуск скрипта перезапишет файл).
from pathlib import Path
import numpy as np
import cv2
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Game/Assets/UI/Inventory/Resources/Inventory"
ICONS = OUT / "Icons"
ICONS.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(13)

ref = np.array(Image.open(ROOT / "image/inventory.png").convert("RGB")).astype(np.float32)
H, W = ref.shape[:2]
assert (W, H) == (1672, 941), "референс инвентаря изменился: проверь координаты в этом скрипте и в InventoryLayout"


def save(path, pixels):
    Image.fromarray(np.clip(pixels + 0.5, 0, 255).astype(np.uint8)).save(path)


def lum(a):
    return a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11


def rect_mask(shape, *rects):
    mask = np.zeros(shape[:2], bool)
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


def polygon(width, height, points, scale=4, soft=0.7):
    """Маска многоугольника со сглаженным краем."""
    big = Image.new("L", (width * scale, height * scale), 0)
    ImageDraw.Draw(big).polygon([(x * scale, y * scale) for x, y in points], fill=255)
    small = np.array(big.resize((width, height), Image.LANCZOS)).astype(np.float32) / 255
    return blur(small, soft) if soft else small


def edge_fade(alpha, width):
    for k in range(width):
        f = k / width
        alpha[k, :] *= f; alpha[-1 - k, :] *= f; alpha[:, k] *= f; alpha[:, -1 - k] *= f
    return alpha


# ---------- пергамент: убираем сетку, предметы и надписи ----------
def quilt(image, patches, h, w):
    """Зерно бумаги: лоскуты настоящей бумаги с чистых мест макета, без средних частот."""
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


def parchment(image, hole, page, patches):
    """Тон внутри дыры плавно натягивается между чистой бумагой по её краям, сверху кладётся настоящее зерно."""
    x0, y0, x1, y1 = page
    area, gap = image[y0:y1, x0:x1], grow(hole, 2)[y0:y1, x0:x1]
    clean = (~gap).astype(np.float32)
    known = blur(area * clean[..., None], 5) / np.maximum(blur(clean, 5), 1e-3)[..., None]
    h, w = gap.shape
    small = cv2.resize(known.astype(np.float32), (w // 4, h // 4), interpolation=cv2.INTER_AREA)
    holes = cv2.resize(gap.astype(np.float32), (w // 4, h // 4), interpolation=cv2.INTER_AREA) > 0.01
    small = inpaint(small, holes, 6).astype(np.float64)
    for _ in range(2500):  # уравнение Лапласа: никаких пятен и пересветов внутри дыры
        around = np.pad(small, ((1, 1), (1, 1), (0, 0)), mode="edge")
        mean = (around[:-2, 1:-1] + around[2:, 1:-1] + around[1:-1, :-2] + around[1:-1, 2:]) / 4
        small[holes] = mean[holes]
    low = cv2.resize(small.astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    mottle = cv2.resize(rng.normal(0, 1, (h // 28 + 2, w // 28 + 2)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    new = low + quilt(image, patches, h, w) + mottle[..., None] * np.array([2.0, 1.8, 1.4])
    cover = np.maximum(blur(grow(hole, 3).astype(np.float32), 2.5), hole.astype(np.float32))[y0:y1, x0:x1, None]
    out = image.copy()
    out[y0:y1, x0:x1] = area * (1 - cover) + new * cover
    return out


# Ячейки макета: первый ряд выше остальных, как на референсе.
COLUMNS, LOWER = ((260, 396), (405, 540), (549, 684), (693, 829)), ((465, 603), (614, 754))
# Пустые ячейки нижних рядов чистые: убираются только их линии, а первый ряд с предметами — целиком.
lines = np.zeros(ref.shape[:2], bool)
for x0, x1 in COLUMNS:
    for y0, y1 in LOWER:
        lines |= rect_mask(ref.shape, (x0 - 3, y0 - 3, x1 + 3, y1 + 3)) & ~rect_mask(ref.shape, (x0 + 4, y0 + 4, x1 - 4, y1 - 4))
left_hole = rect_mask(ref.shape, (244, 272, 842, 460)) | lines
right_hole = rect_mask(ref.shape, (1006, 200, 1350, 604), (936, 606, 1428, 620), (1006, 622, 1362, 674), (936, 678, 1432, 695), (992, 703, 1376, 747))
paper = parchment(ref, left_hole, (224, 198, 852, 810), [(262, 212, 800, 268), (264, 471, 392, 597), (409, 620, 536, 748), (553, 471, 680, 597), (262, 769, 800, 806)])
paper = parchment(paper, right_hole, (870, 197, 1460, 810), [(888, 214, 1002, 592), (1356, 220, 1446, 592), (900, 756, 1440, 806)])

# ---------- книга с прозрачностью и тенью ----------
OUTLINE = [(168, 215), (170, 205), (176, 195), (184, 188), (196, 183), (220, 180), (260, 178), (300, 178), (500, 177), (700, 176), (778, 177), (800, 180), (820, 184),
           (850, 181), (878, 182), (910, 177), (1000, 176), (1200, 175), (1392, 176), (1475, 178), (1495, 180), (1507, 185), (1517, 192), (1523, 201), (1527, 215),
           (1529, 265), (1530, 380), (1531, 434), (1540, 436), (1543, 442), (1543, 531), (1540, 539), (1533, 541), (1533, 600), (1535, 780), (1533, 823), (1528, 833),
           (1520, 842), (1510, 847), (1498, 849), (1400, 851), (1000, 851), (920, 852), (860, 854), (800, 852), (700, 850), (305, 849), (205, 847), (190, 844),
           (178, 839), (169, 831), (164, 822), (162, 805), (161, 780), (163, 600), (164, 545), (156, 543), (153, 536), (153, 444), (157, 438), (166, 436), (166, 400), (167, 300)]
BOOK = (125, 150, 1575, 900)
x0, y0, x1, y1 = BOOK
solid = polygon(W, H, OUTLINE)[y0:y1, x0:x1]
shadow = np.zeros_like(solid)
shadow[14:, :] = solid[:-14, :]
shadow = np.maximum(blur(shadow, 13) * 0.82, blur(solid, 5) * 0.5)
alpha = solid + shadow * (1 - solid)
colour = paper[y0:y1, x0:x1] * (solid / np.maximum(alpha, 1e-3))[..., None]
save(OUT / "book.png", np.dstack([colour, edge_fade(alpha, 6) * 255]))

# ---------- фон: без книги, заголовка, вкладок и кнопки ----------
def blurred_fill(image, mask, sigma):
    small = inpaint(cv2.resize(image, (418, 235), interpolation=cv2.INTER_AREA),
                    cv2.resize(mask.astype(np.uint8) * 255, (418, 235), interpolation=cv2.INTER_NEAREST) > 0, 6)
    soft = np.maximum(blur(mask.astype(np.float32), 5), mask.astype(np.float32))[..., None]
    grain = rng.normal(0, 1.4, (H, W, 1))  # без зерна заливка читается ровной полосой
    return image * (1 - soft) + (blur(cv2.resize(small, (W, H), interpolation=cv2.INTER_CUBIC), sigma) + grain) * soft


GEAR, DIAL = (249.5, 48.8), (64.5, 164.5, 198.0)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
outside_dial = np.hypot(xx - DIAL[0], yy - DIAL[1]) - DIAL[2]
words = rect_mask(ref.shape, (645, 6, 1032, 92)) & (lum(ref) > 70)
rules = rect_mask(ref.shape, (338, 40, 612, 62), (1060, 40, 1334, 62)) & (lum(ref) > 36)
background = inpaint(ref, grow(words | rules, 3), 6)
background = blurred_fill(background, rect_mask(ref.shape, (172, 99, 1535, 165), (704, 855, 967, 924)) & (outside_dial > 0), 4)
background = blurred_fill(background, polygon(W, H, OUTLINE, soft=0) > 0.01, 12)
disc = (np.hypot(xx - GEAR[0], yy - GEAR[1]) < 66) & (outside_dial > 0.5)
dark = np.median(ref[8:96, 322:336].reshape(-1, 3), 0) + rng.normal(0, 1.6, (H, W, 1))
mix = (blur(disc.astype(np.float32), 1.5) * (outside_dial > 0))[..., None]
background = background * (1 - mix) + dark * mix
background = inpaint(background, rect_mask(ref.shape, (178, 103, 264, 158)), 6)  # угол первой вкладки поверх циферблата
save(OUT / "background.png", background)

# ---------- малая шестерня: целое кольцо из видимой правой стороны, чтобы она могла вращаться ----------
SIZE = 144
gy, gx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
dx, dy = gx + 0.5 - SIZE / 2, gy + 0.5 - SIZE / 2
radius, angle = np.hypot(dx, dy), np.degrees(np.arctan2(dy, dx))
source = inpaint(ref, rect_mask(ref.shape, (182, 105, 460, 160)), 4)


def sample(r, a):
    x = (GEAR[0] + r * np.cos(np.radians(a))).astype(np.float32)
    y = (GEAR[1] + r * np.sin(np.radians(a))).astype(np.float32)
    return cv2.remap(source, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)


# Обод и зубья: 30 зубьев, копируется окно в 60 градусов с чистой стороны.
turn = (angle - 12 + 30) % 60 - 30 + 12
colour = sample(radius, turn)
spokes = np.stack([(angle - a + 180) % 360 - 180 for a in (-92.0, -14.0, 55.0, 127.0, -164.0)])
off = np.take_along_axis(spokes, np.abs(spokes).argmin(0)[None], 0)[0]
inner = (radius > 16) & (radius <= 43)
colour[inner] = sample(radius, np.clip(off, -30, 30) - 14.0)[inner]
colour[radius <= 16] = sample(radius, angle)[radius <= 16]
alpha = np.clip((colour[..., 0] - colour[..., 2] - 3) / 11.0, 0, 1)
alpha[inner & (np.abs(off) >= 22)] = 0
alpha[(radius > 44) & (radius < 53)] = 1
alpha[radius <= 14] = 1
alpha[radius > 66] = 0
save(OUT / "gear.png", np.dstack([colour, alpha * 255]))

# ---------- линии у заголовка ----------
def lifted(rect, threshold=3.0, full=60.0):
    x0, y0, x1, y1 = rect
    under = blur(background, 2)[y0:y1, x0:x1]
    over = ref[y0:y1, x0:x1]
    a = np.clip((lum(over) - lum(under) - threshold) / full, 0, 1)
    return np.dstack([np.clip(under + (over - under) / np.maximum(a, 0.05)[..., None], 0, 255), a * 255])


save(OUT / "line_left.png", lifted((338, 38, 612, 62)))
save(OUT / "line_right.png", lifted((1060, 38, 1334, 62)))

# ---------- вкладки и «Назад» без надписей ----------
def unlettered(rect, text, threshold):
    letters = grow(rect_mask(ref.shape, text) & (lum(ref) > threshold), 3)
    return inpaint(ref, letters, 7)


plain = unlettered(None, (490, 113, 712, 150), 75)
save(OUT / "tab.png", plain[106:156, 470:729])


def glowing(image, rect, pad, name):
    x0, y0, x1, y1 = rect
    button = image[y0 - pad:y1 + pad, x0 - pad:x1 + pad]
    a = np.clip((button - background[y0 - pad:y1 + pad, x0 - pad:x1 + pad]).max(axis=2) / 24.0, 0, 1)
    a[pad:-pad, pad:-pad] = 1
    save(OUT / name, np.dstack([button, edge_fade(a, 5) * 255]))


glowing(unlettered(None, (990, 113, 1124, 150), 150), (961, 106, 1150, 156), 12, "tab_active.png")
glowing(unlettered(None, (775, 870, 902, 908), 100), (712, 862, 960, 916), 12, "back.png")

# ---------- ячейки, линии на странице, стрелка, свечение ----------
def rounded_distance(w, h, inset, r):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    qx = np.abs(xx + 0.5 - w / 2) - (w / 2 - inset - r)
    qy = np.abs(yy + 0.5 - h / 2) - (h / 2 - inset - r)
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def slot(name, size, pad, line, line_alpha, inner, inner_alpha, outer, outer_alpha, width=1.6):
    d = rounded_distance(size, size, pad, 1.0)
    layers = [
        (np.where(d > 0, np.exp(-((d / (pad * 0.5 + 0.1)) ** 2)), 0) * outer_alpha, outer),
        (np.where(d <= 0, np.exp(-((d / 8.0) ** 2)), 0) * inner_alpha, inner),
        (np.clip(width / 2 + 0.5 - np.abs(d + width / 2), 0, 1) * line_alpha, line),
    ]
    out_a = np.zeros((size, size), np.float32)
    out_c = np.zeros((size, size, 3), np.float32)
    for a, c in layers:
        total = a + out_a * (1 - a)
        out_c = (np.array(c, np.float32) * a[..., None] + out_c * (out_a * (1 - a))[..., None]) / np.maximum(total, 1e-3)[..., None]
        out_a = total
    save(OUT / name, np.dstack([out_c, out_a * 255]))


slot("slot.png", 64, 3, (52, 37, 20), 0.92, (80, 56, 30), 0.22, (255, 240, 205), 0.20)
slot("slot_hover.png", 64, 3, (138, 98, 52), 1.0, (255, 214, 140), 0.42, (230, 170, 90), 0.30, 2.0)
slot("slot_selected.png", 96, 14, (255, 222, 150), 1.0, (222, 150, 60), 0.62, (247, 178, 80), 0.88, 3.0)

yy, xx = np.mgrid[0:7, 0:480].astype(np.float32)
fade = np.clip(np.minimum(xx, 479 - xx) / 90.0, 0, 1)
a = np.clip(1.2 - np.abs(yy - 3), 0, 1) * fade * 0.9 + np.clip(1 - np.abs(yy - 5), 0, 1) * fade * 0.18
c = np.where((yy < 4.5)[..., None], np.array((55, 40, 22), np.float32), np.array((250, 230, 190), np.float32))
save(OUT / "rule.png", np.dstack([c, a * 255]))

big = Image.new("RGBA", (128, 160), (0, 0, 0, 0))
pen = ImageDraw.Draw(big)
pen.polygon([(104, 14), (20, 80), (104, 146), (84, 80)], fill=(74, 52, 28, 255))
pen.line([(104, 14), (20, 80), (104, 146)], fill=(166, 124, 72, 255), width=6)
big.resize((32, 40), Image.LANCZOS).save(OUT / "arrow.png")

# ---------- лист для просмотра документа ----------
def torn(w, h, depth=5.0, inset=6):
    points = []
    for (ax, ay), (bx, by) in (((inset, inset), (w - inset, inset)), ((w - inset, inset), (w - inset, h - inset)),
                               ((w - inset, h - inset), (inset, h - inset)), ((inset, h - inset), (inset, inset))):
        n = max(int(np.hypot(bx - ax, by - ay) / 7), 2)
        wander = np.cumsum(rng.normal(0, 0.7, n))
        wander -= np.linspace(wander[0], wander[-1], n)
        for k in range(n):
            t = k / n
            off = np.clip(wander[k] + rng.normal(0, 1.2), -depth, depth)
            nx, ny = -(by - ay), bx - ax
            length = np.hypot(nx, ny)
            points.append((ax + (bx - ax) * t + nx / length * off, ay + (by - ay) * t + ny / length * off))
    return polygon(w, h, points, soft=0.5)


page = paper[206:806, 244:826]


def sheet(w, h, tint=(1.0, 1.0, 1.0), depth=5.0):
    """Лист состаренной бумаги с рваным краем из настоящей страницы макета."""
    sx, sy = rng.integers(0, 30, 2)
    body = cv2.resize(page[sy:sy + 560, sx:sx + 540], (w, h), interpolation=cv2.INTER_CUBIC) * np.array(tint, np.float32) * 1.04
    a = torn(w, h, depth)
    near = np.clip(1 - blur(a, max(w, h) / 28.0), 0, 1)
    body = body * (1 - near * 0.55)[..., None] + np.array((96, 66, 34), np.float32) * (near * 0.25)[..., None]
    return np.dstack([body, a * 255])


big_sheet = sheet(700, 760, depth=4.0)
shade = np.pad(big_sheet[..., 3] / 255, 24)
under = blur(np.roll(shade, 8, 0), 10) * 0.7
top = np.pad(big_sheet, ((24, 24), (24, 24), (0, 0)))
a = shade + under * (1 - shade)
save(OUT / "sheet.png", np.dstack([top[..., :3] * (shade / np.maximum(a, 1e-3))[..., None], a * 255]))

# ---------- иконки: из макета ----------
def trimmed(rgba, margin=6):
    ys, xs = np.where(rgba[..., 3] > 8)
    cut = rgba[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    return np.pad(cut, ((margin, margin), (margin, margin), (0, 0)))


def icon(name, rgba, longest=480):
    rgba = trimmed(rgba)
    image = Image.fromarray(np.clip(rgba + 0.5, 0, 255).astype(np.uint8), "RGBA")
    scale = longest / max(image.size)
    image = image.convert("RGBa").resize((round(image.width * scale), round(image.height * scale)), Image.LANCZOS).convert("RGBA")
    if scale > 1.2:  # увеличенному из макета возвращаем немного резкости
        sharp = image.filter(ImageFilter.UnsharpMask(radius=2.2, percent=70, threshold=2))
        sharp.putalpha(image.getchannel("A"))
        image = sharp
    image.save(ICONS / (name + ".png"))


def cut(box, points):
    x0, y0, x1, y1 = box
    a = polygon(W, H, points, soft=0.6)[y0:y1, x0:x1]
    return np.dstack([ref[y0:y1, x0:x1], a * 255])


def grabbed(box, sure, likely, holes=()):
    """Вырезает предмет с пергамента: GrabCut с подсказками по форме."""
    x0, y0, x1, y1 = box
    area = np.clip(ref[y0:y1, x0:x1], 0, 255).astype(np.uint8)
    w, h = x1 - x0, y1 - y0
    mask = np.full((h, w), cv2.GC_BGD, np.uint8)
    shifted = lambda points: np.array([(x - x0, y - y0) for x, y in points], np.int32)
    for points in likely:
        cv2.fillPoly(mask, [shifted(points)], int(cv2.GC_PR_FGD))
    for points in holes:
        cv2.fillPoly(mask, [shifted(points)], int(cv2.GC_PR_BGD))
    for points in sure:
        cv2.fillPoly(mask, [shifted(points)], int(cv2.GC_FGD))
    models = np.zeros((1, 65)), np.zeros((1, 65))
    cv2.setRNGSeed(13)
    cv2.grabCut(area, mask, None, *models, 8, cv2.GC_INIT_WITH_MASK)
    keep = np.isin(mask, (cv2.GC_FGD, cv2.GC_PR_FGD)).astype(np.uint8)
    keep = cv2.morphologyEx(keep, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))
    count, labels, stats, _ = cv2.connectedComponentsWithStats(keep)
    keep = (labels == 1 + stats[1:, cv2.CC_STAT_AREA].argmax()).astype(np.float32)
    return np.dstack([area, blur(keep, 0.8) * 255])


def ellipse(cx, cy, rx, ry, n=72, tilt=0.0):
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    c, s = np.cos(np.radians(tilt)), np.sin(np.radians(tilt))
    return [(cx + rx * np.cos(a) * c - ry * np.sin(a) * s, cy + rx * np.cos(a) * s + ry * np.sin(a) * c) for a in t]


watch = grabbed((1012, 194, 1348, 604),
                sure=[ellipse(1176, 437.5, 143, 144)],
                likely=[ellipse(1176, 437.5, 153, 154), ellipse(1232, 247, 63, 42, tilt=8), [(1188, 232), (1262, 236), (1252, 300), (1196, 296)]],
                holes=[ellipse(1236, 238, 40, 17, tilt=8)])
icon("pocket_watch", watch, 440)
def traced(box, outline, holes):
    """Вырезка по точкам, снятым с увеличенного в 6 раз фрагмента макета."""
    x0, y0, x1, y1 = box
    to_ref = lambda points: [(x0 + x / 6, y0 + y / 6) for x, y in points]
    a = polygon(W, H, to_ref(outline), soft=0.6)
    for hole in holes:
        a = a * (1 - polygon(W, H, to_ref(hole), soft=0.6))
    return np.dstack([ref[y0:y1, x0:x1], a[y0:y1, x0:x1] * 255])


key = traced((415, 285, 540, 450),
             [(520, 80), (550, 72), (590, 78), (622, 100), (640, 135), (638, 170), (625, 200), (614, 212), (645, 232), (668, 268), (672, 305), (662, 340), (640, 368), (610, 388),
              (570, 398), (535, 392), (505, 375), (495, 362), (470, 372), (455, 388), (450, 404), (445, 422), (432, 442), (425, 458), (410, 470), (390, 502), (340, 572), (300, 640),
              (268, 690), (272, 702), (262, 728), (286, 738), (300, 762), (322, 760), (352, 782), (345, 802), (330, 826), (305, 818), (285, 806), (266, 822), (272, 840), (300, 856),
              (286, 886), (270, 908), (240, 892), (224, 874), (204, 862), (188, 858), (174, 850), (160, 862), (150, 884), (130, 897), (105, 893), (86, 878), (80, 858), (86, 836),
              (100, 824), (96, 808), (108, 790), (122, 782), (140, 756), (166, 720), (160, 700), (172, 678), (192, 665), (206, 660), (242, 600), (292, 522), (340, 448), (343, 438),
              (340, 424), (346, 406), (362, 395), (366, 378), (378, 362), (394, 348), (406, 334), (392, 316), (392, 298), (402, 284), (380, 280), (352, 262), (330, 236), (320, 205),
              (322, 172), (338, 142), (365, 120), (400, 108), (440, 108), (472, 122), (482, 106), (498, 88)],
             [[(360, 175), (385, 152), (415, 146), (448, 152), (470, 168), (480, 190), (482, 214), (510, 244), (525, 238), (552, 227), (588, 230), (620, 250), (640, 280), (640, 314),
               (620, 342), (590, 355), (556, 352), (530, 336), (516, 312), (510, 292), (494, 292), (472, 266), (448, 254), (428, 265), (402, 270), (376, 255), (358, 228), (354, 200)],
              [(520, 108), (550, 100), (580, 110), (600, 135), (601, 165), (588, 188), (564, 200), (538, 198), (520, 188), (504, 170), (498, 142), (506, 122)],
              [(428, 302), (446, 290), (468, 292), (483, 306), (485, 325), (474, 339), (450, 344), (432, 334), (425, 318)]])
icon("key_workshop", key, 440)
shift = lambda points: [(150 + x / 2, 180 + y / 2) for x, y in points]  # точки сняты с увеличенного в 2 раза фрагмента
news = cut((555, 288, 678, 449), shift([(822, 270), (862, 256), (902, 246), (942, 236), (1000, 229), (1046, 222), (1049, 242), (1038, 300), (1048, 312), (1040, 362), (1046, 420),
                                         (1049, 452), (1043, 486), (992, 494), (962, 506), (930, 521), (882, 522), (840, 531), (834, 514), (840, 480), (820, 470), (829, 430), (818, 402),
                                         (826, 360), (819, 320)]))
icon("doc_newspaper", news, 440)
shard = cut((702, 303, 815, 428), shift([(1115, 428), (1122, 408), (1181, 309), (1318, 256), (1323, 264), (1309, 338), (1300, 362), (1250, 489), (1236, 491), (1198, 470), (1140, 448), (1118, 441)]))
icon("fragment", shard, 420)


def recolour(rgba, hue, saturation=1.0, value=1.0):
    hsv = cv2.cvtColor(np.clip(rgba[..., :3], 0, 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
    hsv[..., 0] = (hue + (hsv[..., 0] + 90) % 180 - 90) % 180
    hsv[..., 1] = np.clip(hsv[..., 1] * saturation, 0, 255)
    hsv[..., 2] = np.clip(hsv[..., 2] * value, 0, 255)
    return np.dstack([cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2RGB).astype(np.float32), rgba[..., 3]])


icon("memory_clockmaker", recolour(shard[:, ::-1], 17, 0.95, 1.35), 420)
icon("memory_lullaby", recolour(shard, 137, 0.72, 1.3), 420)
icon("memory_emily", recolour(shard[:, ::-1], 98, 0.7, 1.45), 420)

# Револьвер: вырезается из превью собственной модели проекта (tools/blender).
side = np.array(Image.open(ROOT / "tools/blender/previews/side.png").convert("RGB")).astype(np.float32)
back = np.median(np.concatenate([side[:40].reshape(-1, 3), side[-40:].reshape(-1, 3)]), 0)
columns = np.median(side[:30], 0)[None]  # фон превью чуть неровный по горизонтали
distance = np.abs(side - columns).sum(2)
solid = cv2.morphologyEx((distance > 16).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
count, labels, stats, _ = cv2.connectedComponentsWithStats(solid)
solid = (labels == 1 + stats[1:, cv2.CC_STAT_AREA].argmax()).astype(np.float32)
gun = np.dstack([np.clip(side * 1.22 + 4, 0, 255), blur(solid, 0.8) * 255])
gun = np.array(Image.fromarray(np.clip(gun, 0, 255).astype(np.uint8), "RGBA").convert("RGBa").rotate(32, Image.BICUBIC, expand=True).convert("RGBA")).astype(np.float32)
icon("revolver", gun, 480)

# ---------- временные иконки документов и улик ----------
INK, FADED, RED, BLUE = (48, 34, 20), (92, 72, 48), (122, 32, 26), (34, 52, 84)
S = 2  # рисуем вдвое крупнее и уменьшаем: гладкие линии


class Sheet:
    def __init__(self, w=330, h=420, tint=(1.0, 1.0, 1.0)):
        base = sheet(w, h, tint, 6.0)
        self.alpha = Image.fromarray(np.clip(base[..., 3], 0, 255).astype(np.uint8)).resize((w * S, h * S), Image.LANCZOS)
        self.image = Image.fromarray(np.clip(base[..., :3], 0, 255).astype(np.uint8)).resize((w * S, h * S), Image.BICUBIC).convert("RGBA")
        self.ink = Image.new("RGBA", self.image.size, (0, 0, 0, 0))
        self.pen = ImageDraw.Draw(self.ink)
        self.w, self.h = w, h

    def line(self, points, colour=INK, width=2.0, alpha=220):
        self.pen.line([(x * S, y * S) for x, y in points], fill=colour + (alpha,), width=max(1, int(width * S)), joint="curve")

    def shape(self, points, colour=INK, alpha=220):
        self.pen.polygon([(x * S, y * S) for x, y in points], fill=colour + (alpha,))

    def circle(self, cx, cy, r, colour=INK, width=2.0, fill=None, alpha=220):
        self.pen.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S],
                         outline=colour + (alpha,) if width else None, width=int(width * S), fill=fill)

    def writing(self, x0, y0, x1, rows, gap=17, colour=INK, size=4.2):
        """Неразборчивый почерк: слова из мелких петель."""
        for row in range(rows):
            x, y = x0 + rng.uniform(-2, 3), y0 + row * gap
            end = x1 - (rng.uniform(40, 110) if row == rows - 1 else rng.uniform(0, 18))
            while x < end - 12:
                length = rng.uniform(14, 40)
                n = int(length / 2.2)
                xs = np.linspace(x, min(x + length, end), n)
                ys = y + rng.normal(0, size * 0.55, n) - np.where(rng.random(n) < 0.08, size * 1.5, 0)
                self.line(list(zip(xs + rng.normal(0, 0.9, n), ys)), colour, 1.25, 205)
                x += length + rng.uniform(6, 10)

    def seal(self, cx, cy, r, colour=(128, 30, 24)):
        edge = [(cx + (r + rng.uniform(-2.5, 2.5)) * np.cos(a), cy + (r + rng.uniform(-2.5, 2.5)) * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 30)]
        self.shape([(x + 3, y + 4) for x, y in edge], (30, 18, 8), 110)
        self.shape(edge, colour, 255)
        light = tuple(min(255, int(c * 1.55)) for c in colour)
        dark = tuple(int(c * 0.6) for c in colour)
        self.circle(cx, cy, r * 0.68, dark, 3.0, alpha=255)
        self.circle(cx - 1, cy - 1, r * 0.62, light, 1.4, alpha=200)
        self.line([(cx, cy - r * 0.42), (cx, cy), (cx + r * 0.3, cy + r * 0.18)], light, 2.6, 230)

    def stamp(self, cx, cy, r, colour):
        self.circle(cx, cy, r, colour, 3.0, alpha=165)
        self.circle(cx, cy, r * 0.72, colour, 1.5, alpha=150)
        for a in np.linspace(0, 2 * np.pi, 22, endpoint=False):
            self.line([(cx + np.cos(a) * r * 0.78, cy + np.sin(a) * r * 0.78), (cx + np.cos(a) * r * 0.92, cy + np.sin(a) * r * 0.92)], colour, 2.2, 150)
        star = [(cx + np.cos(a) * r * (0.5 if k % 2 == 0 else 0.22), cy + np.sin(a) * r * (0.5 if k % 2 == 0 else 0.22))
                for k, a in enumerate(np.linspace(-np.pi / 2, 1.5 * np.pi, 11))]
        self.shape(star, colour, 150)

    def save(self, name, tilt=0.0):
        self.image.alpha_composite(self.ink.filter(ImageFilter.GaussianBlur(0.5)))
        self.image.putalpha(self.alpha)
        out = self.image.convert("RGBa").rotate(tilt, Image.BICUBIC, expand=True).convert("RGBA")
        out = out.resize((out.width // S, out.height // S), Image.LANCZOS)
        icon(name, np.array(out).astype(np.float32), 440)


def signature(s, x, y):
    xs = np.linspace(x, x + 105, 60)
    s.line(list(zip(xs, y + np.sin(np.linspace(0, 17, 60)) * np.linspace(13, 3, 60) - np.linspace(0, 9, 60))), INK, 1.8)
    s.line([(x - 8, y + 16), (x + 118, y + 8)], FADED, 1.2)


d = Sheet(380, 300, (1.02, 1.0, 0.95))  # письмо самому себе: конверт с сургучом
d.line([(12, 18), (190, 168), (368, 18)], FADED, 2.4)
d.line([(12, 284), (146, 132)], FADED, 1.6, 150)
d.line([(368, 284), (234, 132)], FADED, 1.6, 150)
d.seal(190, 170, 38)
d.writing(52, 232, 200, 2, 20)
d.save("doc_letter", 7)

d = Sheet(340, 420, (0.97, 0.95, 0.9))  # второе письмо: сложенный лист
d.writing(36, 52, 305, 12, 21)
d.line([(8, 208), (332, 214)], (120, 92, 58), 2.0, 130)
d.writing(36, 320, 305, 2, 21)
d.seal(255, 358, 31, (40, 36, 70))
d.save("doc_second_letter", -6)

d = Sheet(340, 330)  # восстановленный документ: карта переулка
for x in (70, 150, 262):
    d.line([(x, 22), (x + rng.uniform(-30, 30), 310)], FADED, 2.0, 170)
for y in (78, 168, 246):
    d.line([(20, y), (320, y + rng.uniform(-24, 24))], FADED, 2.0, 170)
d.line([(42, 288), (120, 230), (150, 170), (214, 150), (232, 100)], RED, 3.6)
d.line([(218, 80), (250, 112)], RED, 5)
d.line([(250, 80), (218, 112)], RED, 5)
d.writing(170, 282, 310, 2, 18)
d.save("doc_address", 5)

d = Sheet(300, 320, (1.03, 0.98, 0.88))  # записка часовщика: без четверти двенадцать
d.circle(150, 118, 74, INK, 3.4)
for k in range(12):
    a = k * np.pi / 6
    d.line([(150 + np.sin(a) * 61, 118 - np.cos(a) * 61), (150 + np.sin(a) * 70, 118 - np.cos(a) * 70)], INK, 3.0 if k % 3 == 0 else 1.8)
d.line([(150, 118), (92, 118)], INK, 3.2)
d.line([(150, 118), (139, 77)], INK, 5.0)
d.circle(150, 118, 6, INK, 0, fill=INK + (255,))
d.writing(40, 232, 262, 3, 21)
d.save("doc_clock_hint", -9)

d = Sheet(340, 430, (0.9, 0.94, 0.98))  # заказ на механизм: чертёж
for cx, cy, r, teeth in ((135, 140, 76, 18), (232, 236, 46, 12)):
    gear = []
    for k in range(teeth * 4):
        a = k / (teeth * 4) * 2 * np.pi
        rr = r + (9 if k % 4 < 2 else -3)
        gear.append((cx + np.cos(a) * rr, cy + np.sin(a) * rr))
    d.line(gear + gear[:2], BLUE, 2.2)
    d.circle(cx, cy, r * 0.62, BLUE, 1.6)
    d.circle(cx, cy, r * 0.14, BLUE, 2.4)
    d.line([(cx - r - 18, cy), (cx + r + 18, cy)], BLUE, 0.8, 130)
    d.line([(cx, cy - r - 18), (cx, cy + r + 18)], BLUE, 0.8, 130)
d.writing(38, 322, 300, 3, 19)
signature(d, 186, 392)
d.save("doc_commission", 4)

d = Sheet(330, 430, (1.0, 1.0, 0.97))  # медицинская карта
d.shape([(145, 28), (175, 28), (175, 50), (197, 50), (197, 80), (175, 80), (175, 102), (145, 102), (145, 80), (123, 80), (123, 50), (145, 50)], RED, 200)
for y in range(130, 390, 33):
    d.line([(34, y), (296, y)], FADED, 1.3, 170)
    d.writing(44, y - 9, 120, 1)
    if rng.random() < 0.75:
        d.writing(152, y - 9, 290, 1)
d.line([(136, 108), (136, 365)], FADED, 1.3, 170)
for y in (262, 295, 328):
    d.line([(150, y - 8), (282, y - 14)], RED, 2.6, 200)
d.save("doc_medical", -4)


def journal():
    """Журнал опытов: кожаный переплёт из обложки книги макета."""
    w, h = 310, 400
    leather = cv2.resize(ref[300:700, 183:197], (w, h), interpolation=cv2.INTER_CUBIC)
    leather = blur(leather, 0.8) * 1.15 + rng.normal(0, 4.5, (h, w, 1))
    a = np.clip(0.5 - rounded_distance(w, h, 4, 16), 0, 1)
    d = rounded_distance(w, h, 4, 16)
    leather = leather * (1 - np.exp(-((d / 9.0) ** 2)) * 0.45)[..., None]
    leather[:, 34:40] *= 0.5
    brass = np.array((168, 126, 70), np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    for corner in ((xx - (w - 6)) - (yy - 6) > -52, (xx - (w - 6)) + (yy - (h - 6)) > -52):
        leather[corner & (a > 0.5)] = brass * rng.uniform(0.9, 1.05)
    plate = sheet(170, 92, depth=2.0)
    region = leather[84:176, 90:260]
    mix = plate[..., 3:] / 255
    leather[84:176, 90:260] = region * (1 - mix) + plate[..., :3] * mix
    image = Image.fromarray(np.clip(np.dstack([leather, a * 255]), 0, 255).astype(np.uint8), "RGBA")
    pen = ImageDraw.Draw(image)
    pen.rectangle([56, 24, w - 24, h - 26], outline=(150, 112, 64, 255), width=3)
    for row in range(3):
        xs = np.linspace(110, 240 - row * 16, 40)
        pen.line(list(zip(xs, 106 + row * 23 + rng.normal(0, 3, 40))), fill=INK + (230,), width=2)
    pen.ellipse([130, 220, 222, 312], outline=(176, 134, 76, 255), width=4)
    pen.line([(176, 232), (176, 266), (200, 286)], fill=(176, 134, 76, 255), width=4)
    pages = Image.new("RGBA", (w + 14, h + 12), (0, 0, 0, 0))
    edge = Image.new("RGBA", (w - 14, h - 18), (196, 170, 126, 255))
    pages.alpha_composite(edge, (22, 24))
    pages.alpha_composite(image, (0, 0))
    out = pages.convert("RGBa").rotate(8, Image.BICUBIC, expand=True).convert("RGBA")
    icon("doc_experiments", np.array(out).astype(np.float32), 440)


journal()

for name, tint, colour, tilt, rows in (("testimony_constable", (0.98, 0.98, 0.95), BLUE, -5, 11),
                                       ("testimony_eleanor", (1.03, 0.97, 0.93), RED, 6, 10),
                                       ("testimony_witness", (0.9, 0.93, 0.96), (58, 40, 82), -8, 9)):
    d = Sheet(330, 420, tint)  # показания: протокол с печатью и подписью
    d.line([(96, 44), (234, 44)], INK, 5.5)
    d.line([(40, 66), (290, 66)], FADED, 1.5)
    d.writing(36, 94, 295, rows, 21)
    d.stamp(92, 358, 40, colour)
    signature(d, 168, 366)
    d.save(name, tilt)


def photo(name, scene, ghost=False, tilt=-6.0):
    """Старая фотография: силуэт на сепии; «эхо» — тот же снимок в холодном свечении с двойной экспозицией."""
    w, h = 330, 410
    card = sheet(w, h, (1.08, 1.08, 1.05), 2.5)
    pw, ph = w - 50, h - 84
    yy, xx = np.mgrid[0:ph * S, 0:pw * S].astype(np.float32) / S
    light = np.exp(-(((xx - pw * 0.5) / (pw * 0.55)) ** 2 + ((yy - ph * 0.36) / (ph * 0.5)) ** 2))
    shade = Image.new("L", (pw * S, ph * S), 0)
    pen = ImageDraw.Draw(shade)
    dot = lambda cx, cy, rx, ry, v=235: pen.ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=v)
    shape = lambda points, v=235: pen.polygon([(x * S, y * S) for x, y in points], fill=v)
    if scene == "girl":
        dot(140, 112, 52, 60, 205)
        dot(140, 122, 36, 43, 120)
        shape([(122, 156), (158, 156), (168, 190), (222, 326), (58, 326), (112, 190)])
        dot(96, 220, 18, 30)
        dot(184, 220, 18, 30)
        shape([(112, 70), (140, 86), (168, 70), (162, 96), (140, 86), (118, 96)], 245)
    elif scene == "man":
        shape([(112, 40), (172, 40), (168, 106), (116, 106)])
        shape([(88, 104), (196, 104), (196, 117), (88, 117)])
        dot(142, 142, 34, 40, 190)
        shape([(104, 176), (180, 176), (232, 218), (250, 326), (30, 326), (52, 218)])
        shape([(130, 180), (154, 180), (142, 236)], 90)
    else:
        for x, top, width in ((0, 34, 66), (62, 92, 40), (190, 70, 36), (222, 18, 60)):
            shape([(x, 326), (x, top), (x + width, top - 14), (x + width, 326)], 170)
            for wy in range(int(top) + 26, 270, 44):
                shape([(x + 14, wy), (x + 28, wy), (x + 28, wy + 24), (x + 14, wy + 24)], 40)
        shape([(168, 100), (174, 100), (174, 300), (168, 300)])
        dot(171, 92, 13, 17, 20)
        dot(122, 214, 13, 15)
        shape([(104, 204), (140, 204), (134, 190), (110, 190)])
        shape([(108, 228), (136, 228), (150, 300), (94, 300)])
        shape([(0, 300), (280, 292), (280, 326), (0, 326)], 130)
    figure = cv2.GaussianBlur(np.array(shade).astype(np.float32) / 255, (0, 0), 2.2)
    if ghost:
        moved = np.roll(np.roll(figure, 22 * S, 1), -8 * S, 0)
        figure = np.clip(figure * 0.8 + moved * 0.4, 0, 1)
        dark, bright = np.array((14, 32, 46), np.float32), np.array((150, 214, 222), np.float32)
    else:
        dark, bright = np.array((40, 26, 14), np.float32), np.array((206, 178, 134), np.float32)
    tone = np.clip(0.16 + light * 0.86 - figure * (0.62 + light * 0.28) + rng.normal(0, 0.045, light.shape), 0, 1)
    if ghost:
        ring = np.abs(np.hypot(xx - pw * 0.5, yy - ph * 0.42) - 108)
        tone = np.clip(tone + np.exp(-(ring / 1.6) ** 2) * 0.35 + np.exp(-((ring - 17) / 1.1) ** 2) * 0.18, 0, 1)
    picture = dark + (bright - dark) * tone[..., None]
    base = Image.fromarray(np.clip(card, 0, 255).astype(np.uint8), "RGBA").resize((w * S, h * S), Image.BICUBIC)
    base.paste(Image.fromarray(picture.astype(np.uint8)), (25 * S, 24 * S))
    pen = ImageDraw.Draw(base)
    pen.rectangle([25 * S, 24 * S, (25 + pw) * S, (24 + ph) * S], outline=(70, 50, 30, 255), width=2 * S)
    for k in range(2):
        xs = np.linspace(80 + k * 24, 250 - k * 24, 50) * S
        pen.line(list(zip(xs, (360 + k * 17 + rng.normal(0, 2.4, 50)) * S)), fill=INK + (210,), width=int(1.4 * S))
    out = base.convert("RGBa").rotate(tilt, Image.BICUBIC, expand=True).convert("RGBA")
    out = out.resize((out.width // S, out.height // S), Image.LANCZOS)
    icon(name, np.array(out).astype(np.float32), 440)


photo("photo_emily", "girl")
photo("echo_alley", "street", ghost=True, tilt=5)
photo("echo_customer", "man", ghost=True, tilt=-4)
photo("echo_emily", "girl", ghost=True, tilt=7)

d = Sheet(300, 380)  # запасная иконка для предмета без своей картинки
d.seal(150, 190, 56)
d.save("unknown", -5)

print("готово:", len(list(OUT.glob("*.png"))), "картинок и", len(list(ICONS.glob("*.png"))), "иконок в", OUT.relative_to(ROOT))
