# Готовит ресурсы меню из референсов image/menu.png, image/settings.png и image/controls.png.
# Оригиналы только читаются. Запуск из корня репозитория: python -E tools/menu/prepare.py
from pathlib import Path
import numpy as np
import cv2
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Game/Assets/UI/MainMenu/Resources/Menu"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(13)

def load(name):
    return np.array(Image.open(ROOT / "image" / name).convert("RGB")).astype(np.float32)

def save(name, pixels):
    Image.fromarray(np.clip(pixels + 0.5, 0, 255).astype(np.uint8)).save(OUT / (name + ".png"))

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

def smooth_fill(image, mask, grain_rect):
    """Заливка больших областей на почти ровном тёмном фоне: низкие частоты плюс зерно с чистого участка."""
    h, w = mask.shape
    small = cv2.resize(image, (w // 4, h // 4), interpolation=cv2.INTER_AREA)
    hole = cv2.resize(mask.astype(np.uint8) * 255, (w // 4, h // 4), interpolation=cv2.INTER_NEAREST) > 0
    small = inpaint(small, grow(hole, 1), 4)
    low = cv2.GaussianBlur(cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC), (0, 0), 5)
    x0, y0, x1, y1 = grain_rect
    patch = image[y0:y1, x0:x1]
    detail = patch - cv2.GaussianBlur(patch, (0, 0), 3)
    grain = detail[rng.integers(0, detail.shape[0], (h, w)), rng.integers(0, detail.shape[1], (h, w))]
    soft = cv2.GaussianBlur(mask.astype(np.float32), (0, 0), 3)
    soft = np.maximum(soft, mask.astype(np.float32))[..., None]
    return image * (1 - soft) + (low + grain * 0.8) * soft

def matte(image, rect, threshold, full, shadow=0.0):
    """Вырезает светлые буквы с прозрачностью. Возвращает RGBA и маску букв на всём изображении."""
    x0, y0, x1, y1 = rect
    area = rect_mask(image.shape, rect)
    core = area & (lum(image) > threshold)
    wide = grow(core, 3) & area
    under = inpaint(image, wide, 6)
    base = lum(under)
    alpha = np.clip((lum(image) - base - 6) / np.maximum(full - base - 6, 20), 0, 1) * wide
    colour = inpaint(image, grow(wide, 2) & ~(alpha > 0.7), 3)
    letters = np.where((alpha > 0.7)[..., None], image, colour)
    a, c = alpha[y0:y1, x0:x1], letters[y0:y1, x0:x1]
    if shadow:
        s = cv2.GaussianBlur(np.roll(np.roll(grow(alpha > 0.5, 1).astype(np.float32)[y0:y1, x0:x1], 2, 0), 1, 1), (0, 0), 2.2) * shadow
        out = a + s * (1 - a)
        c = c * (a / np.maximum(out, 1e-3))[..., None]
        a = out
    return np.dstack([c, a * 255]), wide

# ---------- главное меню ----------
ref = load("menu.png")
H, W = ref.shape[:2]
assert (W, H) == (1672, 941), "референс изменился: проверь координаты в этом скрипте и в MenuLayout"

BUTTONS = [(66, 368, 558, 439), (66, 459, 558, 530), (66, 549, 558, 620), (66, 640, 558, 712), (66, 733, 558, 804)]

title, title_mask = matte(ref, (56, 138, 984, 250), 112, 215, shadow=0.6)
_, line_mask = matte(ref, (66, 249, 640, 262), 52, 135)
subtitle, subtitle_mask = matte(ref, (66, 264, 502, 308), 78, 178, shadow=0.5)
save("title", title)
save("subtitle", subtitle)

for i, (x0, y0, x1, y1) in enumerate(BUTTONS):
    label, _ = matte(ref, (96, y0 + 7, 400, y0 + 65), 128 if i == 0 else 100, 222)
    save("label%d" % i, label)

# Заливаются только сами буквы: между ними остаётся оригинальный обод часов и фасад.
text_mask = grow(title_mask | line_mask | subtitle_mask, 1)
clean = inpaint(ref, text_mask, 5)
buttons = rect_mask(ref.shape, *[(x0 - 15, y0 - 15, x1 + 15, y1 + 15) for x0, y0, x1, y1 in BUTTONS])
clean = smooth_fill(clean, buttons, (8, 400, 46, 900))
# Черта под названием: берётся как есть, прозрачность по отличию от очищенного фона.
x0, y0, x1, y1 = 66, 249, 640, 262
over, base = ref[y0:y1, x0:x1], clean[y0:y1, x0:x1]
alpha = np.clip(((over - base).max(axis=2) - 5) / 30.0, 0, 1)
alpha[:, -40:] *= np.linspace(1, 0, 40)
save("line", np.dstack([over, alpha * 255]))

def blank_button(index):
    """Кнопка из референса без надписи."""
    x0, y0, x1, y1 = BUTTONS[index]
    inside = rect_mask(ref.shape, (x0 + 4, y0 + 4, x1 - 4, y1 - 4))
    letters = grow(inside & (lum(ref) > (128 if index == 0 else 70)) & rect_mask(ref.shape, (96, y0, 400, y1)), 4)
    return inpaint(ref, letters, 8)

# Активная кнопка: янтарь и свечение за рамкой.
pad = 14
x0, y0, x1, y1 = BUTTONS[0]
active = blank_button(0)[y0 - pad:y1 + pad, x0 - pad:x1 + pad]
under = clean[y0 - pad:y1 + pad, x0 - pad:x1 + pad]
alpha = np.clip((active - under).max(axis=2) / 22.0, 0, 1)
alpha[pad:-pad, pad:-pad] = 1
edge = np.ones_like(alpha)
for k in range(5):
    fade = k / 5.0
    edge[k, :] = np.minimum(edge[k, :], fade); edge[-1 - k, :] = np.minimum(edge[-1 - k, :], fade)
    edge[:, k] = np.minimum(edge[:, k], fade); edge[:, -1 - k] = np.minimum(edge[:, -1 - k], fade)
save("button_active", np.dstack([active, alpha * edge * 255]))

x0, y0, x1, y1 = BUTTONS[1]
normal = blank_button(1)[y0:y1, x0:x1]
alpha = np.full(normal.shape[:2], 0.88)
alpha[:3, :] = alpha[-3:, :] = 1
alpha[:, :3] = alpha[:, -3:] = 1
save("button", np.dstack([normal, alpha * 255]))

# Шестерня: отдельный слой, собранный из хорошо освещённой правой стороны (видна целиком), чтобы он мог вращаться.
# Тень от обода часов при вращении должна стоять на месте, поэтому её накладывает шейдер.
GEAR = (337.5, 84.2)
RING = (81.5, 226.3, 267.5)
SIZE = 180
source = inpaint(ref, grow(title_mask, 4), 6)
yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
dx, dy = xx + 0.5 - SIZE / 2, yy + 0.5 - SIZE / 2
radius, angle = np.hypot(dx, dy), np.degrees(np.arctan2(dy, dx))

def sample(r, a):
    x = (GEAR[0] + r * np.cos(np.radians(a))).astype(np.float32)
    y = (GEAR[1] + r * np.sin(np.radians(a))).astype(np.float32)
    return cv2.remap(source, x, y, cv2.INTER_LINEAR)

# Обод и зубья: поворот на целое число зубьев (их 29) в окно справа.
step = 360.0 / 29 * 6
colour = sample(radius, angle - np.round(angle / step) * step)
# Спицы: пять копий правой. Ступица видна целиком и берётся как есть.
turns = np.stack([(angle - spoke + 180) % 360 - 180 for spoke in (-85.0, -3.0, 64.0, 133.0, -149.0)])
turn = np.take_along_axis(turns, np.abs(turns).argmin(0)[None], 0)[0]
inner = (radius > 20) & (radius <= 61.5)
colour[inner] = sample(radius, np.clip(turn, -24, 24) - 3.0)[inner]
hub = radius <= 20
colour[hub] = sample(radius, angle)[hub]
alpha = np.clip((colour[..., 0] - colour[..., 2] - 1) / 9.0, 0, 1)
alpha[inner & (np.abs(turn) >= 24)] = 0
alpha[(radius > 61.5) & (radius < 70.5)] = 1
alpha[radius <= 21] = 1
alpha[radius > 86] = 0
save("gear", np.dstack([colour, alpha * 255]))

gx, gy = np.meshgrid(np.arange(W) - GEAR[0], np.arange(H) - GEAR[1])
outside = np.hypot(*np.meshgrid(np.arange(W) - RING[0], np.arange(H) - RING[1])) - RING[2]
behind = (np.hypot(gx, gy) < 88) & (outside > -1)
patch = ref[20:120, 440:530]
backdrop = np.median(patch.reshape(-1, 3), 0) + (patch - cv2.GaussianBlur(patch, (0, 0), 3))[
    rng.integers(0, patch.shape[0], (H, W)), rng.integers(0, patch.shape[1], (H, W))]
soft = np.where(outside > 0, np.maximum(cv2.GaussianBlur(behind.astype(np.float32), (0, 0), 3), behind), behind)[..., None]
clean = clean * (1 - soft) + backdrop * soft

# Биг-Бен: убираем нарисованные стрелки, их рисует шейдер.
BEN = (1542.0, 242.8)
bx, by = np.meshgrid(np.arange(W) - BEN[0], np.arange(H) - BEN[1])
along = np.array([-48.0, -70.0]) / np.hypot(48, 70)
t = bx * along[0] + by * along[1]
hand = (t > -7) & (t < 21) & (np.abs(bx * along[1] - by * along[0]) < 2.2)
hands = (hand | ((np.hypot(bx, by) < 13) & (lum(ref) < 150))) & (np.hypot(bx, by) < 23)
clean = inpaint(clean, grow(hands, 1), 4)
save("background", clean)

# ---------- экран настроек ----------
settings = load("settings.png")
assert settings.shape[:2] == (941, 1672), "референс настроек изменился: проверь координаты"
PANEL = (235, 152, 1437, 774)
behind = rect_mask(settings.shape, (PANEL[0] - 4, PANEL[1] - 4, PANEL[2] + 4, PANEL[3] + 4))
blurred = inpaint(cv2.resize(settings, (418, 235), interpolation=cv2.INTER_AREA),
                  cv2.resize(behind.astype(np.uint8) * 255, (418, 235), interpolation=cv2.INTER_NEAREST) > 0, 6)
blurred = cv2.GaussianBlur(cv2.resize(blurred, (1672, 941), interpolation=cv2.INTER_CUBIC), (0, 0), 14)
soft = behind.astype(np.float32)[..., None]
save("settings_bg", settings * (1 - soft) + blurred * soft)

# Панель берётся из референса целиком (рамка, фактура, тени); нарисованные надписи, ползунки и кнопка убираются.
drawn = rect_mask(settings.shape, (600, 176, 1075, 270), (288, 270, 1390, 306), (292, 344, 700, 590), (712, 346, 1280, 590),
                  (1284, 344, 1400, 590), (286, 646, 594, 742))
bare = smooth_fill(settings, drawn, (660, 640, 1380, 740))
save("panel", bare[PANEL[1]:PANEL[3], PANEL[0]:PANEL[2]])

# Кнопка «Назад» без надписи: рамка и тёмный фон из референса.
BACK = (294, 654, 584, 734)
plain = inpaint(settings, rect_mask(settings.shape, (340, 665, 540, 724)), 6)
save("back", plain[BACK[1]:BACK[3], BACK[0]:BACK[2]])

# Разделитель вместе с гаснущими концами: всё, чем референс светлее панели без него.
x0, y0, x1, y1 = (296, 272, 1384, 304)
under = cv2.GaussianBlur(bare, (0, 0), 2)[y0:y1, x0:x1]
over = settings[y0:y1, x0:x1]
alpha = np.clip((lum(over) - lum(under) - 2.5) / 55, 0, 1)
colour = np.clip(under + (over - under) / np.maximum(alpha, 0.05)[..., None], 0, 255)
save("divider", np.dstack([colour, alpha * 255]))

cx, cy, r = 1141, 376, 23
knob = settings[cy - r:cy + r, cx - r:cx + r]
yy, xx = np.mgrid[0:2 * r, 0:2 * r]
distance = np.hypot(xx + 0.5 - r, yy + 0.5 - r)
save("knob", np.dstack([knob, np.clip(21.5 - distance, 0, 1) * 255]))

def capsule(cap_x, mid_x, flip):
    top, bottom = 367, 387
    cap = settings[top:bottom, cap_x:cap_x + 13]
    if flip:
        cap = cap[:, ::-1]
    middle = np.repeat(settings[top:bottom, mid_x:mid_x + 1], 6, axis=1)
    image = np.concatenate([cap, middle, cap[:, ::-1]], axis=1)
    h, w = image.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    half = 8.6
    px = np.clip(xx + 0.5, half + 1, w - half - 1)
    inside = np.clip(half + 0.8 - np.hypot(xx + 0.5 - px, yy + 0.5 - h / 2), 0, 1)
    return np.dstack([image, inside * 255])

save("track_fill", capsule(734, 800, False))
save("track_empty", capsule(1248, 1200, True))

# Мягкое янтарное свечение регулятора при наведении.
yy, xx = np.mgrid[0:96, 0:96]
fade = np.clip(1 - np.hypot(xx + 0.5 - 48, yy + 0.5 - 48) / 48, 0, 1) ** 2
save("glow", np.dstack([np.full((96, 96, 3), (255, 190, 100)), fade * 255]))

# ---------- экран управления ----------
saved_state = rng.bit_generator.state  # чтобы зерно этого раздела не меняло дождь и туман ниже
controls = load("controls.png")
assert controls.shape[:2] == (941, 1672), "референс управления изменился: проверь координаты"
PANEL = (342, 56, 1329, 859)
behind = rect_mask(controls.shape, (PANEL[0] - 4, PANEL[1] - 4, PANEL[2] + 4, PANEL[3] + 4))
blurred = inpaint(cv2.resize(controls, (418, 235), interpolation=cv2.INTER_AREA),
                  cv2.resize(behind.astype(np.uint8) * 255, (418, 235), interpolation=cv2.INTER_NEAREST) > 0, 6)
blurred = cv2.GaussianBlur(cv2.resize(blurred, (1672, 941), interpolation=cv2.INTER_CUBIC), (0, 0), 8)
soft = behind.astype(np.float32)[..., None]
save("controls_bg", controls * (1 - soft) + blurred * soft)

LINES = (272, 348, 416, 484, 552, 620, 689)
drawn = rect_mask(controls.shape, (600, 86, 1072, 178), (530, 173, 1142, 199), (422, 214, 612, 264), (922, 214, 1112, 264),
                  *[(402, y - 4, 1272, y + 5) for y in LINES],
                  (430, 287, 628, 336), (430, 356, 734, 406), (430, 424, 642, 474), (430, 492, 594, 542), (430, 560, 748, 610), (430, 628, 558, 678),
                  (886, 276, 1202, 344), (1001, 349, 1081, 415), (1001, 417, 1081, 483), (1001, 485, 1081, 551), (1001, 553, 1081, 619),
                  (991, 622, 1093, 688), (618, 727, 1054, 832))
bare = smooth_fill(controls, drawn, (372, 700, 610, 838))
save("controls_panel", bare[PANEL[1]:PANEL[3], PANEL[0]:PANEL[2]])

def lifted(rect, threshold=2.5, full=55.0):
    """Всё, чем референс светлее панели без деталей, с прозрачностью: линии ложатся на панель как в оригинале."""
    x0, y0, x1, y1 = rect
    under = cv2.GaussianBlur(bare, (0, 0), 2)[y0:y1, x0:x1]
    over = controls[y0:y1, x0:x1]
    alpha = np.clip((lum(over) - lum(under) - threshold) / full, 0, 1)
    return np.dstack([np.clip(under + (over - under) / np.maximum(alpha, 0.05)[..., None], 0, 255), alpha * 255])

save("controls_divider", lifted((535, 174, 1135, 198)))
save("header_line", lifted((402, 268, 1272, 277)))
save("row_line", lifted((402, 412, 1272, 421)))

# Латунная клавиша: «E» из референса без буквы, со скруглёнными углами и своей мягкой тенью.
KEY, PAD = (1011, 357, 1070, 407), 6
x0, y0, x1, y1 = KEY
face = rect_mask(controls.shape, (x0 + 8, y0 + 7, x1 - 8, y1 - 7))
letter = grow(face & (lum(controls) < 78), 2) & rect_mask(controls.shape, (x0 + 7, y0 + 6, x1 - 7, y1 - 6))
plate = inpaint(controls, letter, 5)
clean_face = plate[y0 + 8:y1 - 8, x0 + 8:x0 + 17]
grain = clean_face - cv2.GaussianBlur(clean_face, (0, 0), 2)
noise = grain[rng.integers(0, grain.shape[0], letter.shape), rng.integers(0, grain.shape[1], letter.shape)]
plate = plate + noise * letter[..., None]
w, h = x1 - x0 + PAD * 2, y1 - y0 + PAD * 2
yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

def rounded(radius, shift=0.0):
    px = np.clip(xx + 0.5, PAD + radius, w - PAD - radius)
    py = np.clip(yy + 0.5 - shift, PAD + radius, h - PAD - radius)
    return np.clip(radius + 0.5 - np.hypot(xx + 0.5 - px, yy + 0.5 - shift - py), 0, 1)

solid = rounded(6.0)
shadow = cv2.GaussianBlur(rounded(6.0, 2.0), (0, 0), 2.4) * 0.75
alpha = solid + shadow * (1 - solid)
colour = plate[y0 - PAD:y1 + PAD, x0 - PAD:x1 + PAD] * (solid / np.maximum(alpha, 1e-3))[..., None]
save("keycap", np.dstack([colour, alpha * 255]))

# Кнопка «Назад» без надписи, вместе со свечением за рамкой.
BACK, pad = (635, 744, 1037, 814), 14
text = grow(rect_mask(controls.shape, (766, 756, 910, 804)) & (lum(controls) > 105), 3)
plain = inpaint(controls, text, 7)
x0, y0, x1, y1 = BACK
button = plain[y0 - pad:y1 + pad, x0 - pad:x1 + pad]
alpha = np.clip((button - bare[y0 - pad:y1 + pad, x0 - pad:x1 + pad]).max(axis=2) / 20.0, 0, 1)
alpha[pad:-pad, pad:-pad] = 1
for k in range(6):
    alpha[k, :] *= k / 6.0; alpha[-1 - k, :] *= k / 6.0; alpha[:, k] *= k / 6.0; alpha[:, -1 - k] *= k / 6.0
save("controls_back", np.dstack([button, alpha * 255]))
rng.bit_generator.state = saved_state

# ---------- атмосфера ----------
def tile_noise(size, cells):
    total = np.zeros((size, size), np.float32)
    weight = 0.0
    for octave, amount in enumerate((1.0, 0.55, 0.3, 0.16)):
        n = cells * 2 ** octave
        grid = rng.random((n, n)).astype(np.float32)
        grid = np.tile(grid, (3, 3))
        big = cv2.resize(grid, (size * 3, size * 3), interpolation=cv2.INTER_CUBIC)
        total += big[size:size * 2, size:size * 2] * amount
        weight += amount
    total /= weight
    low, high = np.percentile(total, (2, 98))
    return np.clip((total - low) / (high - low), 0, 1)

def streaks(size, count, length, width, blur):
    canvas = np.zeros((size, size), np.float32)
    for _ in range(count):
        x, y = rng.integers(0, size, 2)
        n = int(rng.uniform(*length))
        strength = rng.uniform(0.35, 1.0)
        ys = (y + np.arange(n)) % size
        for k in range(width):
            canvas[ys, (x + k) % size] = np.maximum(canvas[ys, (x + k) % size], np.sin(np.linspace(0, np.pi, n)) * strength)
    wrapped = np.tile(canvas, (3, 3))
    wrapped = cv2.GaussianBlur(wrapped, (0, 0), blur)[size:size * 2, size:size * 2]
    return np.clip(wrapped / max(np.percentile(wrapped, 99.8), 1e-3), 0, 1)

N = 512
rain = np.dstack([streaks(N, 900, (8, 18), 1, 0.45), streaks(N, 300, (18, 34), 1, 0.6), streaks(N, 60, (34, 70), 3, 1.3), tile_noise(N, 5)])
save("noise", rain * 255)

def blobs(*items):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    total = np.zeros((H, W), np.float32)
    for x, y, rx, ry, amount in items:
        total = np.maximum(total, amount * np.exp(-(((xx - x) / rx) ** 2 + ((yy - y) / ry) ** 2) * 1.6))
    return cv2.resize(total, (418, 235), interpolation=cv2.INTER_AREA)

fog = blobs((1240, 610, 260, 90, 1.0), (1520, 440, 200, 100, 1.0), (1090, 380, 90, 170, 0.55), (1400, 700, 330, 60, 0.55),
            (1610, 860, 260, 120, 0.8), (1330, 140, 260, 90, 0.35))
road = blobs((1330, 800, 330, 130, 1.0), (1080, 880, 220, 80, 0.7), (1590, 760, 160, 90, 0.7))
# Где появляется интерфейс: там дождь и туман приглушены.
calm = np.zeros((H, W), np.float32)
calm[:, :640] = 1
calm[140:250, 640:990] = 0.85
calm = cv2.resize(cv2.GaussianBlur(calm, (0, 0), 30), (418, 235), interpolation=cv2.INTER_AREA)
save("masks", np.dstack([fog, road, calm]) * 255)

print("готово:", len(list(OUT.glob("*.png"))), "файлов в", OUT.relative_to(ROOT))
