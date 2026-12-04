# Вырезает из макетов окон документов (image/*.png, присланы Romba4ok) пустые листы, рамки и картинки:
# надписи стираются, чтобы игра печатала свой текст. Оригиналы только читаются.
# Запуск из корня репозитория: python -E tools/menu/prepare_papers.py
from pathlib import Path
import numpy as np
import cv2
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Game/Assets/UI/Documents/Resources/Papers"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(13)


def load(name, size):
    a = np.array(Image.open(ROOT / "image" / name).convert("RGB"))
    assert (a.shape[1], a.shape[0]) == size, f"макет {name} изменился: проверь координаты"
    return a


def lum(a):
    return cv2.cvtColor(np.clip(a, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY).astype(np.float32)


def strip(a, boxes, bright, level=16, grow=3):
    """Стирает штрихи букв (светлые или тёмные относительно фона) внутри прямоугольников."""
    gray = lum(a)
    mask = np.zeros(gray.shape, np.uint8)
    for x0, y0, x1, y1 in boxes:
        part = gray[y0:y1, x0:x1]
        ground = cv2.medianBlur(part.astype(np.uint8), 31).astype(np.float32)
        ink = (part - ground if bright else ground - part) > level
        mask[y0:y1, x0:x1] |= ink.astype(np.uint8) * 255
    mask = cv2.dilate(mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (grow * 2 + 1,) * 2))
    return cv2.inpaint(a, mask, 6, cv2.INPAINT_TELEA)


def save(name, rgb, alpha=None):
    rgb = np.clip(rgb, 0, 255).astype(np.uint8)
    if alpha is not None:
        rgb = np.dstack([rgb, np.clip(alpha * 255, 0, 255).astype(np.uint8)])
    Image.fromarray(rgb).save(OUT / f"{name}.png")
    print(name, rgb.shape[1], rgb.shape[0])


def crop(a, box):
    x0, y0, x1, y1 = box
    return a[y0:y1, x0:x1].copy()


def feather(part, width=18):
    h, w = part.shape[:2]
    y, x = np.mgrid[0:h, 0:w]
    return np.clip(np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y)) / width, 0, 1)


def glow(a, box, low=10, span=45):
    """Золотой орнамент на тёмном: прозрачность по яркости."""
    part = crop(a, box).astype(np.float32)
    gray = lum(part)
    return part, np.clip((gray - np.percentile(gray, 40) - low) / span, 0, 1) * feather(part, 8)


def sheet(a, box, threshold=45):
    """Бумага на чёрном: всё внутри внешнего контура непрозрачно."""
    part = crop(a, box)
    mask = cv2.morphologyEx((lum(part) > threshold).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    solid = np.zeros(mask.shape, np.uint8)
    cv2.drawContours(solid, [max(contours, key=cv2.contourArea)], -1, 255, -1)
    return part, cv2.GaussianBlur(solid, (0, 0), 1.0).astype(np.float32) / 255


def framed(part, rect, gears, soft=1.0):
    """Прозрачность тёмного окна: прямоугольник рамки и шестерни на углах."""
    h, w = part.shape[:2]
    mask = np.zeros((h, w), np.uint8)
    x0, y0, x1, y1 = rect
    cv2.rectangle(mask, (x0, y0), (x1, y1), 255, -1)
    for cx, cy, r in gears:
        cv2.circle(mask, (cx, cy), r, 255, -1)
    return cv2.GaussianBlur(mask, (0, 0), soft).astype(np.float32) / 255


# ---------- пустая тёмная рамка с шестернями (из pismo.png), координаты окна 1536x1024 ----------
photo = load("pismo.png", (1536, 1024))
clean = crop(photo, (700, 600, 940, 800)).astype(np.float32)
base = np.median(clean.reshape(-1, 3), axis=0)
grain = clean - cv2.GaussianBlur(clean, (0, 0), 5)
tile = np.tile(grain, (6, 8, 1))[:1024, :1536]
frame = photo.astype(np.float32).copy()
inside = np.zeros(frame.shape[:2], np.float32)
cv2.rectangle(inside, (99, 134), (1433, 928), 1, -1)
for cx, cy, r in ((108, 130, 56), (1431, 912, 56)):
    cv2.circle(inside, (cx, cy), r, 0, -1)
inside = cv2.GaussianBlur(inside, (0, 0), 1.2)[..., None]
frame = frame * (1 - inside) + (base + tile) * inside
alpha = framed(photo, (84, 118, 1454, 946), [(108, 130, 56), (1431, 912, 56)])
save("window", frame, alpha)

# кнопка «Закрыть» без надписи
button = strip(photo, [(690, 845, 860, 895)], True, 14)
part = crop(button, (172, 832, 1366, 908))
save("button", part, framed(part, (6, 6, 1188, 70), []))

save("photo_girl", crop(photo, (148, 214, 628, 822)), feather(crop(photo, (148, 214, 628, 822))))
save("ornament", *glow(photo, (750, 488, 1300, 548), 8, 40))
line = photo.copy()
line[220:252, 225:330] = line[220:252, 530:635]  # под скрепкой фотографии: чистый участок той же черты
save("rule_title", *glow(line, (130, 220, 1410, 252), 8, 40))
part, alpha = glow(photo, (975, 480, 1405, 830), 3, 25)
alpha[:76, :340] = 0  # сюда заезжает соседний орнамент
save("flower", part, alpha)

# ---------- медицинская карта ----------
medical = load("med_karta.png", (1536, 1024))
part = crop(medical, (128, 246, 548, 730))
save("portrait_arthur", part, feather(part))
save("caduceus", *glow(medical, (1180, 296, 1420, 532), 3, 25))

# ---------- история болезни: окно целиком, стёрты только строки, которые пишет игра ----------
case = load("history_bol.png", (1536, 1024))
case = strip(case, [(325, 128, 1240, 166), (843, 305, 1228, 331), (146, 513, 548, 534), (482, 353, 748, 381)], True, 18)
part = crop(case, (22, 12, 1522, 1012))
save("case", part, framed(part, (34, 22, 1458, 978), [(48, 40, 50), (1456, 970, 50), (1428, 90, 48)]))

# ---------- журнал опытов ----------
lab = load("op_sh.png", (1536, 1024))
lab = strip(lab, [(540, 292, 604, 470)], True, 14, 4)  # начало цитаты из макета
for name, box in (("lab_book", (72, 240, 604, 828)), ("lab_brain", (1136, 462, 1462, 820))):
    part = crop(lab, box)
    save(name, part, feather(part, 26))

# ---------- досье свидетеля: пергамент без цитаты ----------
witness = load("svid.png", (1672, 941))
witness = strip(witness, [(512, 246, 1175, 362)], False, 20)
save("dossier", *sheet(witness, (96, 136, 1230, 788), 40))

# ---------- газета, записка, заказ ----------
news = load("gazeta.png", (1672, 941))
news = strip(news, [(625, 193, 1050, 220), (518, 262, 828, 432), (505, 474, 833, 648), (905, 322, 1420, 446)], False, 17)
save("news", *sheet(news, (52, 24, 1622, 868), 34))

note = load("zapiska.png", (1671, 941))
note = strip(note, [(515, 168, 1175, 250), (478, 322, 1255, 582)], False, 18)
save("note", *sheet(note, (108, 20, 1532, 856), 34))

order = load("mechanizm.png", (1671, 941))
order = strip(order, [(470, 166, 1215, 250), (505, 372, 1405, 512), (1055, 488, 1400, 600)], False, 18)
save("order", *sheet(order, (108, 20, 1552, 856), 34))
