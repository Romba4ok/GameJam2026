# Рисует ресурсы доски расследования: деревянную доску с бронзовой рамкой, бумаги, портреты, кнопку и нить.
# Макета доски в проекте нет, поэтому всё нарисовано по описанию. Основа: дерево ambientCG (CC0) из проекта
# и пергамент/Биг-Бен из ресурсов инвентаря. Запуск из корня репозитория: python -E tools/menu/prepare_investigation.py
# Чтобы заменить временную картинку, положи PNG с тем же именем и убери её из скрипта.
from pathlib import Path
import numpy as np
import cv2
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
UI = ROOT / "Game/Assets/UI"
BAG = UI / "Inventory/Resources/Inventory"
OUT = UI / "Investigation/Resources/Investigation"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(1313)


def load(path, mode="RGB"):
    return np.array(Image.open(path).convert(mode)).astype(np.float32)


def save(name, rgb, alpha=None):
    a = np.clip(rgb + 0.5, 0, 255)
    if alpha is not None:
        a = np.dstack([a, np.clip(alpha * 255 + 0.5, 0, 255)])
    Image.fromarray(a.astype(np.uint8)).save(OUT / (name + ".png"))


def hexa(code):
    return np.array([int(code[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


def blur(a, sigma):
    return cv2.GaussianBlur(a, (0, 0), sigma)


def noise(h, w, cell, amount=1.0):
    small = rng.normal(0, 1, (h // cell + 3, w // cell + 3)).astype(np.float32)
    return cv2.resize(small, (w + cell, h + cell), interpolation=cv2.INTER_CUBIC)[:h, :w] * amount


def lum(a):
    return a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11


def mix(base, colour, amount):
    amount = np.clip(amount, 0, 1)[..., None]
    return base * (1 - amount) + colour * amount


def polygon(w, h, points, scale=4, soft=0.6):
    big = Image.new("L", (w * scale, h * scale), 0)
    ImageDraw.Draw(big).polygon([(x * scale, y * scale) for x, y in points], fill=255)
    small = np.array(big.resize((w, h), Image.LANCZOS)).astype(np.float32) / 255
    return blur(small, soft) if soft else small


def rounded(w, h, inset, r):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    qx = np.abs(xx + 0.5 - w / 2) - (w / 2 - inset - r)
    qy = np.abs(yy + 0.5 - h / 2) - (h / 2 - inset - r)
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


# ---------- доска: дерево, бронзовая рамка, накладки с заклёпками ----------
BW, BH, PAD, EDGE = 1600, 810, 30, 34


def wood():
    grain = lum(load(ROOT / "Game/Assets/World/Placeholder/Textures/darkwood_c.jpg"))
    grain = (grain - grain.mean()) / grain.std()
    surface = np.zeros((BH, BW, 3), np.float32)
    plank = BH // 6
    for row in range(6):
        y0, y1 = row * plank, BH if row == 5 else (row + 1) * plank
        tile = cv2.resize(grain, (760, 430), interpolation=cv2.INTER_CUBIC)
        shift, drop = rng.integers(0, 760), rng.integers(0, 430 - (y1 - y0))
        part = np.tile(tile, (1, 4))[drop:drop + y1 - y0, shift:shift + BW]
        tone = rng.uniform(-0.18, 0.18)
        t = np.clip(0.44 + part * 0.17 + tone + noise(y1 - y0, BW, 90, 0.09), 0, 1)
        surface[y0:y1] = hexa("251710") * (1 - t[..., None]) + hexa("684B33") * t[..., None]
        if row:  # щель между досками и светлая кромка под ней
            surface[y0 - 2:y0 + 2] *= 0.36
            surface[y0 + 2:y0 + 4] *= 1.28
    marks = np.zeros((BH, BW), np.float32)
    dark = np.zeros((BH, BW), np.float32)
    for _ in range(520):  # царапины и следы булавок
        x, y = rng.uniform(0, BW), rng.uniform(0, BH)
        length, angle = rng.exponential(22) + 4, rng.normal(0, 0.45) + (rng.random() < 0.15) * 1.4
        end = (int(x + length * np.cos(angle)), int(y + length * np.sin(angle)))
        cv2.line(marks if rng.random() < 0.55 else dark, (int(x), int(y)), end, float(rng.uniform(0.2, 0.8)), 1, cv2.LINE_AA)
    for _ in range(90):
        cv2.circle(dark, (int(rng.uniform(40, BW - 40)), int(rng.uniform(40, BH - 40))), int(rng.integers(1, 3)), float(rng.uniform(0.6, 1)), -1, cv2.LINE_AA)
    surface = mix(surface, hexa("8A6A4A"), blur(marks, 0.5) * 0.55)
    surface = mix(surface, hexa("0C0704"), blur(dark, 0.6) * 0.85)
    surface += noise(BH, BW, 2, 2.6)[..., None]
    surface *= (1 + noise(BH, BW, 210, 0.08))[..., None]
    yy, xx = np.mgrid[0:BH, 0:BW].astype(np.float32)
    lamp = np.exp(-(((xx - 260) / 620) ** 2 + ((yy - 110) / 420) ** 2))
    surface *= 0.9 + lamp[..., None] * np.array((0.36, 0.27, 0.15), np.float32)
    inner = np.minimum(np.minimum(xx, BW - 1 - xx), np.minimum(yy, BH - 1 - yy)) - EDGE
    surface *= (1 - 0.62 * np.exp(-np.maximum(inner, 0) / 20.0) - 0.22 * np.exp(-np.maximum(inner, 0) / 110.0))[..., None]
    return surface


def bronze(height, w, h, wear=1.0):
    """Освещает рельеф металла: свет сверху слева, потёртости и тёмная окись."""
    gy, gx = np.gradient(blur(height, 0.9))
    n = np.dstack([-gx, -gy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    light = np.array((-0.45, -0.72, 0.53), np.float32)
    lit = np.clip((n * light).sum(2), 0, 1)
    gloss = np.clip((n * np.array((-0.25, -0.45, 0.86), np.float32)).sum(2), 0, 1) ** 26
    colour = hexa("24180C") + (hexa("967044") - hexa("24180C")) * (lit / 0.70)[..., None]
    colour += gloss[..., None] * hexa("E6C28A") * 0.36
    patina = np.clip(noise(h, w, 14, 0.9) + noise(h, w, 4, 0.5) - 0.7, 0, 1) * wear
    colour = mix(colour, hexa("23271B"), patina * 0.34)
    colour = mix(colour, hexa("120B05"), np.clip(noise(h, w, 36, 0.7) - 0.4, 0, 1) * 0.5 * wear)
    scratch = np.zeros((h, w), np.float32)
    for _ in range(int(260 * wear)):
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        angle = rng.uniform(0, np.pi)
        cv2.line(scratch, (int(x), int(y)), (int(x + 9 * np.cos(angle)), int(y + 9 * np.sin(angle))), float(rng.uniform(0.3, 1)), 1, cv2.LINE_AA)
    colour = mix(colour, hexa("E0BC84"), scratch * 0.4)
    return colour + noise(h, w, 2, 4.0)[..., None]


def ridge(d, centre, width, tall):
    return tall * np.sqrt(np.clip(1 - ((d - centre) / (width / 2)) ** 2, 0, 1))


def board():
    surface = wood()
    yy, xx = np.mgrid[0:BH, 0:BW].astype(np.float32)
    d = np.minimum(np.minimum(xx + 0.5, BW - xx - 0.5), np.minimum(yy + 0.5, BH - yy - 0.5))
    # Двойная декоративная граница: внешний валик, канавка, внутренний кант.
    height = ridge(d, 9, 20, 9) + ridge(d, 19, 3, 1.5) + ridge(d, 27, 11, 5) + np.where(d < EDGE, 1.0, 0)
    frame = bronze(height, BW, BH)
    frame = mix(frame, hexa("0B0603"), ridge(d, 19.5, 6, 1) * 0.6)
    surface = mix(surface, frame, np.clip(EDGE + 0.5 - d, 0, 1))
    surface = mix(surface, hexa("050302"), np.exp(-((d - EDGE - 1.5) / 1.6) ** 2) * 0.8)
    # Угловые накладки с заклёпками.
    size = 96
    cy, cx = np.mgrid[0:size, 0:size].astype(np.float32)
    outline = polygon(size, size, [(0, 0), (size, 0), (size, 30), (66, 34), (50, 50), (34, 66), (30, size), (0, size)], soft=0.5)
    plate_height = np.minimum(cv2.distanceTransform((outline > 0.5).astype(np.uint8), cv2.DIST_L2, 5), 5) * 1.3
    plate_height += ridge(np.hypot(cx - 6, cy - 6), 46, 4, 1.8) * (outline > 0.5)
    for rx, ry in ((18, 18), (68, 16), (16, 68)):
        r = np.hypot(cx - rx, cy - ry)
        plate_height += 7.5 * np.sqrt(np.clip(1 - (r / 8.5) ** 2, 0, 1)) - ridge(r, 10.5, 3, 1.6)
    plate = bronze(plate_height + 6, size, size, 0.8) * 1.08
    for flip_x, flip_y in ((False, False), (True, False), (False, True), (True, True)):
        a = outline[::-1 if flip_y else 1, ::-1 if flip_x else 1]
        # Освещение остаётся сверху слева, поэтому рельеф отражается, а не готовая картинка.
        h = plate_height[::-1 if flip_y else 1, ::-1 if flip_x else 1]
        p = plate if not (flip_x or flip_y) else bronze(h + 6, size, size, 0.8) * 1.08
        x0, y0 = BW - size if flip_x else 0, BH - size if flip_y else 0
        shade = np.zeros((BH, BW), np.float32)
        shade[y0:y0 + size, x0:x0 + size] = a
        surface = mix(surface, hexa("060302"), np.roll(blur(shade, 4), (5, 3), (0, 1)) * 0.65 * (1 - shade))
        surface[y0:y0 + size, x0:x0 + size] = mix(surface[y0:y0 + size, x0:x0 + size], p, a)
    solid = np.pad(np.clip(0.5 - rounded(BW, BH, 0, 7), 0, 1), PAD)
    drop = np.roll(blur(solid, 13), 10, 0) * 0.85
    alpha = solid + drop * (1 - solid)
    colour = np.pad(surface, ((PAD, PAD), (PAD, PAD), (0, 0))) * (solid / np.maximum(alpha, 1e-3))[..., None]
    save("board", colour, alpha)


board()

# ---------- бумаги ----------
parchment = load(BAG / "sheet.png")[110:700, 110:640]


def torn(w, h, depth=3.0, inset=5):
    points = []
    corners = ((inset, inset), (w - inset, inset), (w - inset, h - inset), (inset, h - inset))
    for (ax, ay), (bx, by) in zip(corners, corners[1:] + corners[:1]):
        n = max(int(np.hypot(bx - ax, by - ay) / 6), 2)
        wander = np.cumsum(rng.normal(0, 0.65, n))
        wander -= np.linspace(wander[0], wander[-1], n)
        length = np.hypot(bx - ax, by - ay)
        for k in range(n):
            off = np.clip(wander[k] + rng.normal(0, 0.9), -depth, depth)
            points.append((ax + (bx - ax) * k / n - (by - ay) / length * off, ay + (by - ay) * k / n + (bx - ax) / length * off))
    return polygon(w, h, points, soft=0.5)


def paper(w, h, tint, depth, stains, edge=0.55):
    sx, sy = rng.integers(0, 60, 2)
    body = cv2.resize(parchment[sy:sy + 500, sx:sx + 460], (w, h), interpolation=cv2.INTER_CUBIC) * np.array(tint, np.float32)
    for _ in range(stains):
        x, y, r = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(3, 26)
        spot = np.zeros((h, w), np.float32)
        cv2.circle(spot, (int(x), int(y)), int(r), 1.0, -1 if rng.random() < 0.6 else 2)
        body = mix(body, hexa("6E4A24"), blur(spot, r / 3) * rng.uniform(0.15, 0.4))
    a = torn(w, h, depth)
    near = np.clip(1 - blur(a, max(w, h) / 30.0), 0, 1)
    body = mix(body, hexa("6B4826"), near * edge * 1.4)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    for crease in (rng.uniform(0.3, 0.7),):  # одна складка
        line = np.exp(-((yy - h * crease - (xx - w / 2) * rng.uniform(-0.05, 0.05)) / 1.6) ** 2)
        body = body + (line - np.roll(line, 3, 0))[..., None] * 11
    return body, a


body, a = paper(420, 460, (1.04, 1.02, 0.98), 4.0, 14)
save("paper", body, a)
body, a = paper(420, 460, (1.12, 1.12, 1.09), 1.4, 9, 0.42)  # фотобумага: светлее, край ровнее
save("photo", body, a)

# Газета: два листа внахлёст, бумага сероватая.
under, ua = paper(420, 380, (0.84, 0.82, 0.76), 5.0, 6)
under = mix(under, hexa("9C8C6C"), np.full((380, 420), 0.35, np.float32))
top, ta = paper(420, 380, (0.99, 0.99, 0.96), 5.0, 10, 0.45)
top = mix(top, np.dstack([lum(top)] * 3) * (1.02, 0.99, 0.92), np.full((380, 420), 0.5, np.float32))
turn = cv2.getRotationMatrix2D((210, 190), -2.6, 0.965)
under = cv2.warpAffine(under, turn, (420, 380))
ua = cv2.warpAffine(ua, turn, (420, 380))
turn = cv2.getRotationMatrix2D((210, 190), 0.8, 0.975)
top = cv2.warpAffine(top, turn, (420, 380))
ta = cv2.warpAffine(ta, turn, (420, 380))
cover = np.roll(blur(ta, 4), (5, 4), (0, 1)) * 0.5 * ua
under = mix(under, hexa("241708"), cover)
alpha = ta + ua * (1 - ta)
colour = (top * ta[..., None] + under * (ua * (1 - ta))[..., None]) / np.maximum(alpha, 1e-3)[..., None]
save("news", colour, alpha)

# Колонки мелкого набора: буквы не читаются намеренно, важный текст пишет игра.
W, H = 380, 150
print_ = Image.new("L", (W * 3, H * 3), 0)
pen = ImageDraw.Draw(print_)
for column in range(3):
    x0 = 6 + column * 127
    for row in range(H // 7):
        x, y = x0, 6 + row * 7
        end = x0 + 114 - (rng.uniform(20, 70) if rng.random() < 0.18 else 0)
        while x < end - 4:
            n = rng.uniform(3, 13)
            for k in np.arange(x, min(x + n, end), 1.5):
                top_ = y - (1.2 if rng.random() < 0.15 else 0)
                pen.rectangle([k * 3, top_ * 3, k * 3 + 2.6, (y + 2.6) * 3], fill=int(rng.uniform(120, 235)))
            x += n + 2.6
    if column:
        pen.line([((x0 - 7) * 3, 12), ((x0 - 7) * 3, (H - 4) * 3)], fill=130, width=2)
ink = np.array(print_.resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
save("columns", np.ones((H, W, 3)) * hexa("2B2118"), ink * 0.9)

# Гравюра Лондона из фона инвентаря: башня с часами в чернилах.
city = lum(load(BAG / "background.png")[20:480, 1440:1668])
city = cv2.createCLAHE(clipLimit=2.4, tileGridSize=(6, 8)).apply(city.astype(np.uint8)).astype(np.float32)
city = cv2.resize(city, (360, 250 * 2), interpolation=cv2.INTER_CUBIC)[10:260]
edges = np.abs(cv2.Laplacian(blur(city, 0.8), cv2.CV_32F, ksize=3))
tone = np.clip((city - 6) / 125.0, 0, 1) ** 0.55 + 0.08
lines_ = (np.sin(np.mgrid[0:250, 0:360][0] * 2.2) * 0.5 + 0.5) * 0.18
ink_ = np.clip(tone * 1.05 - lines_ - np.clip(edges / 190, 0, 0.4) + noise(250, 360, 2, 0.05), 0, 1)
picture = hexa("33261A") * (1 - ink_[..., None]) + hexa("CDB68E") * ink_[..., None]
frame_ = np.clip(0.5 - rounded(360, 250, 1, 2), 0, 1)
picture = mix(picture, hexa("2B2015"), np.exp(-((rounded(360, 250, 1, 2) + 2) / 1.2) ** 2))
save("engraving", picture, frame_ * 0.96)


# ---------- чертёж механизма ----------
def drawing():
    S = 3
    w, h = 400, 400
    image = Image.new("L", (w * S, h * S), 0)
    pen = ImageDraw.Draw(image)

    def line(points, width=1.5, shade=220):
        pen.line([(x * S, y * S) for x, y in points], fill=shade, width=max(1, int(width * S)), joint="curve")

    def circle(x, y, r, width=1.5, shade=220):
        pen.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], outline=shade, width=max(1, int(width * S)))

    for x in range(20, w, 40):  # разметочная сетка
        line([(x, 8), (x, h - 8)], 0.5, 45)
    for y in range(20, h, 40):
        line([(8, y), (w - 8, y)], 0.5, 45)
    for cx, cy, r, teeth in ((150, 168, 96, 30), (286, 262, 56, 18), (292, 112, 36, 12)):
        outline_ = []
        for k in range(teeth * 4):
            a = k / (teeth * 4) * 2 * np.pi
            rr = r + (8 if k % 4 < 2 else -2)
            outline_.append((cx + np.cos(a) * rr, cy + np.sin(a) * rr))
        line(outline_ + outline_[:2], 1.8)
        circle(cx, cy, r * 0.76, 1.1)
        circle(cx, cy, r * 0.22, 1.8)
        circle(cx, cy, r * 0.08, 2.2)
        for a in np.linspace(0, 2 * np.pi, 6, endpoint=False):
            line([(cx + np.cos(a) * r * 0.22, cy + np.sin(a) * r * 0.22), (cx + np.cos(a) * r * 0.76, cy + np.sin(a) * r * 0.76)], 1.3)
        line([(cx - r - 20, cy), (cx + r + 20, cy)], 0.6, 140)
        line([(cx, cy - r - 20), (cx, cy + r + 20)], 0.6, 140)
    for x0, y0, x1, y1 in ((46, 306, 254, 306), (352, 56, 352, 318), (46, 40, 254, 40)):  # размерные линии
        line([(x0, y0), (x1, y1)], 0.9, 180)
        for ex, ey in ((x0, y0), (x1, y1)):
            line([(ex - 7, ey + 7), (ex + 7, ey - 7)], 1.4, 200)
    for row in range(3):  # пометки неразборчивым почерком
        x = 40.0
        while x < 250 - row * 40:
            n = rng.uniform(12, 34)
            xs = np.linspace(x, x + n, int(n / 2))
            line(list(zip(xs, 340 + row * 18 + rng.normal(0, 2.4, len(xs)))), 1.1, 190)
            x += n + 8
    a = np.array(image.resize((w, h), Image.LANCZOS)).astype(np.float32) / 255
    save("blueprint", np.ones((h, w, 3)) * hexa("4A2F17"), np.clip(a + noise(h, w, 3, 0.05) * (a > 0.05), 0, 1))


drawing()


# ---------- временные портреты: объёмные силуэты в сепии ----------
class Portrait:
    W, H = 400, 440

    def __init__(self, backdrop=0.52):
        yy, xx = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        glow = np.exp(-(((xx - 150) / 210) ** 2 + ((yy - 150) / 230) ** 2))
        self.v = backdrop * 0.55 + glow * 0.34 + noise(self.H, self.W, 46, 0.035) + noise(self.H, self.W, 9, 0.014)

    def solid(self, points, tone, round_=22.0, soft=1.0, alpha=1.0):
        """Объёмная деталь: высота растёт от края внутрь, свет сверху слева."""
        a = polygon(self.W, self.H, points, soft=soft)
        dist = cv2.distanceTransform((a > 0.5).astype(np.uint8), cv2.DIST_L2, 5)
        t = np.clip(dist / round_, 0, 1)
        height = blur((np.sqrt(np.clip(t * (2 - t), 0, 1)) * round_).astype(np.float32), 3.0)
        gy, gx = np.gradient(height)
        n = np.dstack([-gx, -gy, np.ones_like(height)])
        n /= np.linalg.norm(n, axis=2, keepdims=True)
        lit = np.clip((n * np.array((-0.62, -0.5, 0.6), np.float32)).sum(2), 0, 1)
        value = tone * (0.34 + 1.02 * lit)
        shadow_ = np.roll(blur(a, 7), (8, 7), (0, 1)) * 0.3 * (1 - a)
        self.v = self.v * (1 - shadow_)
        self.v = self.v * (1 - a * alpha) + value * a * alpha

    def oval(self, cx, cy, rx, ry, tone, **kw):
        t = np.linspace(0, 2 * np.pi, 60, endpoint=False)
        self.solid(list(zip(cx + rx * np.cos(t), cy + ry * np.sin(t))), tone, **kw)

    def stroke(self, points, tone, width, soft=1.4, alpha=1.0):
        image = Image.new("L", (self.W * 3, self.H * 3), 0)
        ImageDraw.Draw(image).line([(x * 3, y * 3) for x, y in points], fill=255, width=int(width * 3), joint="curve")
        a = blur(np.array(image.resize((self.W, self.H), Image.LANCZOS)).astype(np.float32) / 255, soft) * alpha
        self.v = self.v * (1 - a) + tone * a

    def dab(self, cx, cy, rx, ry, tone, alpha, soft=5.0):
        a = np.zeros((self.H, self.W), np.float32)
        cv2.ellipse(a, (int(cx), int(cy)), (int(rx), int(ry)), 0, 0, 360, 1.0, -1, cv2.LINE_AA)
        a = blur(a, soft) * alpha
        self.v = self.v * (1 - a) + tone * a

    def face(self, cx, cy, rx, ry):
        self.solid([(cx - rx * 0.46, cy + ry * 0.5), (cx + rx * 0.46, cy + ry * 0.5), (cx + rx * 0.52, cy + ry * 1.5), (cx - rx * 0.52, cy + ry * 1.5)], 0.6, round_=20)
        self.dab(cx, cy + ry * 0.98, rx * 0.5, ry * 0.2, 0.18, 0.7)
        t = np.linspace(0, 2 * np.pi, 70, endpoint=False)
        jaw = 1 - 0.2 * np.clip(np.sin(t), 0, 1) ** 2
        self.solid(list(zip(cx + rx * np.cos(t) * jaw, cy + ry * np.sin(t))), 0.72, round_=rx * 0.9)
        for side in (-1, 1):
            ex = cx + side * rx * 0.4
            self.dab(ex, cy - ry * 0.08, rx * 0.25, ry * 0.12, 0.24, 0.7, 4.0)
            self.dab(ex, cy - ry * 0.05, rx * 0.085, ry * 0.045, 0.07, 0.95, 1.0)
            self.stroke([(ex - rx * 0.2, cy - ry * 0.22), (ex + rx * 0.02, cy - ry * 0.27), (ex + rx * 0.2, cy - ry * 0.22)], 0.17, 4.5, 1.2, 0.85)
        self.stroke([(cx + rx * 0.03, cy - ry * 0.04), (cx + rx * 0.1, cy + ry * 0.25), (cx - rx * 0.04, cy + ry * 0.29)], 0.31, 4.0, 2.0, 0.8)
        self.stroke([(cx - rx * 0.24, cy + ry * 0.51), (cx - rx * 0.07, cy + ry * 0.49), (cx + rx * 0.01, cy + ry * 0.51), (cx + rx * 0.09, cy + ry * 0.49), (cx + rx * 0.25, cy + ry * 0.51)], 0.2, 4.0, 1.2, 0.85)
        self.dab(cx + rx * 0.62, cy + ry * 0.2, rx * 0.32, ry * 0.5, 0.22, 0.42, 12)

    def save(self, name, blurred=0.0, ghost=False):
        v = self.v
        if ghost:  # человек из петли: снимок двоится
            v = v * 0.62 + np.roll(v, 17, 1) * 0.38
        if blurred:
            v = blur(v, blurred)
        v = blur(v, 0.7) + noise(self.H, self.W, 2, 0.026)
        yy, xx = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        v = v * (1 - 0.5 * np.clip(np.hypot((xx - 200) / 245, (yy - 220) / 275) - 0.55, 0, 1))
        v = np.clip((v - 0.45) * 1.08 + 0.46, 0, 1)
        stops = [0.0, 0.35, 0.7, 1.0]
        colours = np.array([(22, 15, 9), (92, 68, 44), (178, 150, 108), (232, 210, 168)], np.float32)
        rgb = np.dstack([np.interp(v, stops, colours[:, c]) for c in range(3)]).astype(np.float32)
        scratch = np.zeros((self.H, self.W), np.float32)
        for _ in range(16):
            x, y = rng.uniform(0, self.W), rng.uniform(0, self.H)
            cv2.line(scratch, (int(x), int(y)), (int(x + rng.normal(0, 14)), int(y + rng.uniform(8, 80))), float(rng.uniform(0.3, 1)), 1, cv2.LINE_AA)
        rgb = mix(rgb, hexa("EBDDBE"), scratch * 0.42)
        for _ in range(130):
            cv2.circle(rgb, (int(rng.uniform(0, self.W)), int(rng.uniform(0, self.H))), 1, (60.0, 42.0, 24.0), -1, cv2.LINE_AA)
        save(name, rgb)


def constable():
    p = Portrait(0.62)
    p.solid([(30, 440), (50, 370), (96, 330), (160, 304), (240, 304), (306, 330), (352, 372), (372, 440)], 0.17, round_=46)
    p.solid([(158, 288), (242, 288), (252, 322), (200, 336), (148, 322)], 0.13, round_=14)
    p.face(200, 218, 62, 84)
    p.stroke([(166, 262), (184, 253), (200, 257), (216, 253), (236, 263)], 0.13, 11, 1.6)  # усы
    # Каска бобби: купол, поле и бляха.
    p.solid([(126, 178), (130, 130), (143, 92), (164, 66), (186, 55), (200, 52), (214, 55), (236, 66), (257, 92), (270, 130), (274, 178), (236, 167), (200, 163), (164, 167)], 0.15, round_=54)
    p.solid([(112, 180), (130, 168), (200, 156), (270, 168), (288, 180), (270, 188), (200, 176), (130, 188)], 0.1, round_=9)
    p.oval(200, 122, 21, 25, 0.62, round_=9)
    p.oval(200, 122, 8, 9, 0.25, round_=4)
    p.oval(200, 52, 7, 9, 0.5, round_=4)
    p.stroke([(140, 218), (150, 272), (176, 300), (200, 306)], 0.25, 3, 1.0, 0.7)  # ремешок
    for y in (352, 384, 416):
        p.oval(200, y, 7, 7, 0.78, round_=5)
    for x in (172, 228):
        p.oval(x, 312, 5, 5, 0.7, round_=3)
    p.save("portrait_constable")


def eleanor():
    p = Portrait(0.5)
    p.oval(206, 150, 84, 90, 0.21, round_=60)
    p.oval(232, 82, 48, 38, 0.2, round_=30)
    p.solid([(52, 440), (70, 382), (116, 338), (166, 316), (234, 316), (286, 340), (330, 384), (350, 440)], 0.2, round_=46)
    p.face(198, 210, 56, 78)
    p.solid([(138, 214), (136, 160), (154, 122), (196, 110), (246, 122), (266, 166), (262, 212), (248, 170), (222, 144), (196, 140), (176, 152), (150, 170)], 0.2, round_=20)
    for x, y in ((154, 132), (182, 118), (224, 118), (250, 138)):
        p.stroke([(x, y + 22), (x + 6, y + 6), (x + 24, y - 2)], 0.36, 3, 1.6, 0.55)
    p.solid([(170, 286), (230, 286), (236, 316), (200, 330), (164, 316)], 0.82, round_=12)  # кружевной воротник
    for x in range(168, 236, 9):
        p.oval(x, 318 + 9 * (1 - abs(x - 200) / 36), 5, 5, 0.86, round_=4)
    p.oval(200, 332, 12, 15, 0.42, round_=8)
    p.oval(200, 332, 6, 8, 0.86, round_=4)
    for side in (-1, 1):
        p.oval(198 + side * 60, 236, 4, 9, 0.88, round_=3)
        p.stroke([(200 + side * 34, 326), (200 + side * 62, 440)], 0.1, 4, 2.0, 0.7)
    p.save("portrait_eleanor")


def witness():
    p = Portrait(0.4)
    p.solid([(40, 440), (62, 368), (112, 328), (166, 308), (236, 308), (298, 334), (342, 376), (360, 440)], 0.18, round_=46)
    p.solid([(166, 300), (200, 360), (234, 300), (222, 292), (178, 292)], 0.7, round_=12)
    p.face(200, 216, 60, 82)
    p.stroke([(146, 232), (156, 282), (200, 306), (244, 282), (254, 232)], 0.2, 20, 5.0, 0.8)  # борода
    p.solid([(146, 158), (150, 74), (162, 62), (238, 62), (250, 74), (254, 158)], 0.13, round_=40)  # цилиндр
    p.solid([(114, 168), (140, 152), (260, 152), (286, 168), (260, 176), (140, 176)], 0.1, round_=9)
    p.stroke([(152, 140), (248, 140)], 0.3, 9, 1.0, 0.8)
    p.save("portrait_witness", blurred=1.4, ghost=True)


def emily():
    p = Portrait(0.7)
    p.oval(200, 196, 92, 104, 0.27, round_=66)
    for side in (-1, 1):
        p.oval(200 + side * 86, 280, 24, 52, 0.26, round_=20)
        p.solid([(200 + side * 76, 130), (200 + side * 116, 110), (200 + side * 108, 140), (200 + side * 120, 164), (200 + side * 80, 148)], 0.82, round_=10)
    p.solid([(92, 440), (110, 386), (152, 340), (248, 340), (290, 386), (308, 440)], 0.72, round_=46)
    p.face(200, 232, 56, 70)
    p.solid([(140, 214), (142, 160), (170, 136), (200, 130), (232, 136), (260, 162), (262, 216), (240, 178), (218, 186), (196, 172), (174, 186), (158, 180)], 0.27, round_=17)
    p.solid([(152, 336), (200, 318), (248, 336), (226, 366), (200, 350), (174, 366)], 0.86, round_=10)
    p.save("portrait_emily")


constable()
eleanor()
witness()
emily()

# ---------- бронзовая канцелярская кнопка с тенью ----------
yy, xx = np.mgrid[0:64, 0:64].astype(np.float32)
r = np.hypot(xx - 30, yy - 28)
dome = 15 * np.sqrt(np.clip(1 - (r / 19.0) ** 2, 0, 1)) + ridge(r, 20, 7, 4) + 5 * np.sqrt(np.clip(1 - (r / 6.0) ** 2, 0, 1))
metal = bronze(dome, 64, 64, 0.25) * 1.12
metal += (np.exp(-(np.hypot(xx - 24, yy - 21) / 4.2) ** 2) * 120)[..., None]
head = np.clip(23.5 - r, 0, 1)
shade = blur(np.clip(23.5 - np.hypot(xx - 36, yy - 37), 0, 1).astype(np.float32), 3.6) * 0.7
alpha = head + shade * (1 - head)
save("pin", metal * (head / np.maximum(alpha, 1e-3))[..., None], alpha)

# ---------- красный шнур: повторяется по длине ----------
W, H = 64, 16
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
across = (yy + 0.5 - H / 2) / (H / 2 - 2.2)
core = np.clip((1 - np.abs(across)) * 4.2, 0, 1)
side = np.clip(0.5 - across * 0.62, 0, 1)[..., None]
cord = hexa("5E130D") * (1 - side) + hexa("D35A3D") * side
twist = np.sin(2 * np.pi * (xx / 8.0 + yy / 9.0))
cord = cord * (1 + twist * 0.17)[..., None] + rng.normal(0, 6, (H, W, 1))
fuzz = np.clip(rng.normal(0, 1, (H, W)) - 1.6, 0, 1) * np.clip(1.6 - np.abs(across), 0, 1) * 0.5
save("thread", cord, np.clip(core + fuzz * (1 - core), 0, 1))

# ---------- тень карточки (9 частей) и линия с ромбом под заголовком ----------
d = rounded(96, 96, 22, 4)
save("shadow", np.zeros((96, 96, 3)) + hexa("080402"), np.where(d < 0, 1.0, np.exp(-(d / 11.0) ** 2)) * 0.9)

S = 4
rule = Image.new("RGBA", (620 * S, 20 * S), (0, 0, 0, 0))
pen = ImageDraw.Draw(rule)
for k in range(300 * S):
    fade = int(235 * min(1.0, k / (150.0 * S)))
    for x in (k, 620 * S - 1 - k):
        pen.line([(x, 9.3 * S), (x, 10.7 * S)], fill=(182, 138, 80, fade))
pen.polygon([(310 * S, 2 * S), (318 * S, 10 * S), (310 * S, 18 * S), (302 * S, 10 * S)], fill=(28, 20, 12, 255), outline=(214, 172, 108, 255), width=2 * S)
pen.polygon([(310 * S, 7 * S), (313 * S, 10 * S), (310 * S, 13 * S), (307 * S, 10 * S)], fill=(230, 190, 124, 255))
rule.resize((620, 20), Image.LANCZOS).save(OUT / "title_rule.png")

print("готово:", len(list(OUT.glob("*.png"))), "картинок в", OUT)
