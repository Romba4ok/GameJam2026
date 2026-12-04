"""Картинки экрана «Время истекло» из макета image/time_expired.png (1672x941).

    python -E tools/menu/prepare_time_expired.py [макет.png]

Часы режутся на слои: целые кольцо, поле и цифры; разбитый циферблат без стрелок; осколки; стрелки; центр; трещины.
Координаты привязаны к этому макету и повторены в UI/TimeExpired/ExpiredLayout.cs.
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Game", "Assets", "UI", "TimeExpired", "Resources", "TimeExpired")
SOURCE = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "image", "time_expired.png")

CLOCK = (540, 150, 1140, 690)
CENTRE, RADII = (821.0, 416.0), (255.0, 246.0)  # эллипс обода
PIVOT = (831.0, 421.0)                          # ось стрелок
FRAGMENTS = [  # прямоугольники осколков; тот же порядок в ExpiredLayout.Fragments
    (1016, 200, 1104, 296), (1090, 308, 1126, 352), (556, 540, 614, 604), (622, 602, 642, 624), (950, 646, 974, 668),
]
HANDS = {"bright": (60.4, 252), "first": (19.7, 217), "second": (37.8, 212)}  # угол по часовой от XII, длина
LINE = (472, 132, 1192, 154)
BUTTON = (534, 798, 1139, 911)
# Трещины по макету, в увеличенных втрое координатах от угла CLOCK_VIEW: так их удобно обводить.
CLOCK_VIEW = (540, 160)
CRACKS = [  # (точки, ширина просвета)
    ([(380, 285), (440, 360), (520, 450), (600, 545), (645, 625), (720, 692), (800, 738)], 34),
    ([(150, 1070), (250, 1010), (330, 945), (420, 915), (535, 915), (640, 862), (720, 830), (805, 812)], 44),
    ([(815, 878), (765, 945), (700, 1040), (645, 1135), (605, 1215)], 22),
    ([(940, 875), (1000, 962), (1062, 1062), (1115, 1152), (1160, 1235), (1235, 1295), (1260, 1395)], 38),
    ([(465, 505), (530, 570), (598, 602)], 12),
]


WEDGES = [  # широкие выломы у обода, там же
    [(150, 995), (325, 900), (480, 900), (545, 940), (455, 975), (370, 1020), (300, 1085), (250, 1140), (170, 1095)],
    [(1135, 1190), (1235, 1265), (1300, 1370), (1215, 1420), (1180, 1320)],
]


def smooth(value, low, high):
    t = np.clip((value - low) / float(high - low), 0, 1)
    return t * t * (3 - 2 * t)


def rgba(rgb, alpha):
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), np.clip(alpha * 255, 0, 255)]).astype(np.uint8), "RGBA")


def save(image, name):
    image.save(os.path.join(OUT, name + ".png"))


def crop(array, box):
    return array[box[1]:box[3], box[0]:box[2]]


def polygon(shape, points, width=0, scale=4):
    """Сглаженная маска 0..1 многоугольника или ломаной заданной ширины."""
    mask = Image.new("L", (shape[1] * scale, shape[0] * scale), 0)
    draw = ImageDraw.Draw(mask)
    scaled = [(x * scale, y * scale) for x, y in points]
    if width:
        draw.line(scaled, fill=255, width=int(width * scale), joint="curve")
    else:
        draw.polygon(scaled, fill=255)
    return np.asarray(mask.resize((shape[1], shape[0]), Image.LANCZOS), np.float32) / 255


def hand_outline(angle, length, spread=0.0):
    """Контур стрелки на макете: узкое древко, наконечник с плечиками и остриё."""
    radians = np.radians(angle)
    along, across = np.array([np.sin(radians), -np.cos(radians)]), np.array([np.cos(radians), np.sin(radians)])
    k = length / 252.0
    profile = [(0, 6), (150 * k, 4.5), (165 * k, 9), (178 * k, 9.5), (200 * k, 5.5), (length, 0.6)]
    side = lambda sign: [tuple(np.array(PIVOT) + along * r + across * sign * (w + spread)) for r, w in profile]
    return side(1) + side(-1)[::-1]


def around_pivot(image, degrees):
    matrix = cv2.getRotationMatrix2D(PIVOT, degrees, 1.0)
    return cv2.warpAffine(image, matrix, (image.shape[1], image.shape[0]), flags=cv2.INTER_LINEAR)


def patch(image, holes, bad):
    """Закрывает holes той же поверхностью циферблата, повёрнутой вокруг оси: фактура остаётся настоящей."""
    result, left = image.astype(np.float32).copy(), holes.copy()
    for degrees in (24, -24, 47, -47, 71, -71, 103, -103, 140):
        source = around_pivot(image, degrees)
        usable = left & (around_pivot(bad.astype(np.float32), degrees) < 0.05)
        result[usable] = source[usable]
        left &= ~usable
    if left.any():
        result = cv2.inpaint(result.astype(np.uint8), left.astype(np.uint8) * 255, 5, cv2.INPAINT_TELEA).astype(np.float32)
    soft = cv2.GaussianBlur(holes.astype(np.float32), (0, 0), 1.2)[..., None]
    blurred = cv2.GaussianBlur(result, (0, 0), 0.6)
    return result * (1 - soft) + blurred * soft


def clock(source):
    height, width = source.shape[:2]
    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)
    lum = source.max(axis=2).astype(np.float32)
    nx, ny = (xx - CENTRE[0]) / RADII[0], (yy - CENTRE[1]) / RADII[1]
    rho = np.hypot(nx, ny)
    theta = np.degrees(np.arctan2(nx, -ny)) % 360

    # Стрелки и центр убираются из циферблата: они живут отдельными слоями.
    hands = polygon(source.shape, hand_outline(*HANDS["bright"], spread=3.5)) > 0.05
    for name in ("first", "second"):
        hands |= (polygon(source.shape, hand_outline(*HANDS[name], spread=2.0)) > 0.05) & (lum < 105)
    pin = np.hypot(xx - PIVOT[0], yy - PIVOT[1]) < 30
    hands |= pin
    hands &= rho < 1.04
    bare = patch(source, hands, hands | (lum > 105) | ((lum < 7) & (rho < 0.97)))

    # Осколки: всё яркое внутри их прямоугольников.
    loose = np.zeros(lum.shape, bool)
    for index, box in enumerate(FRAGMENTS):
        inside = np.zeros(lum.shape, bool)
        inside[box[1]:box[3], box[0]:box[2]] = True
        piece = inside & (rho > 1.035) & (lum > 9)
        count, labels, stats, _ = cv2.connectedComponentsWithStats(piece.astype(np.uint8), connectivity=8)
        assert count > 1, "осколок %d не найден: макет изменился?" % index
        piece = labels == 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        piece = cv2.dilate(piece.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        loose |= piece
        save(rgba(crop(source, box), crop(smooth(lum, 3, 16) * piece, box)), "fragment%d" % index)

    # Разбитый циферблат: как на макете, без стрелок и без отлетевших кусков.
    inner = smooth(1.0 - rho, 0.005, 0.03)
    alpha = np.maximum(inner, smooth(lum, 2, 14)) * (rho < 1.12)
    alpha[cv2.dilate(loose.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0] = 0
    alpha[yy > 674] = 0  # ниже начинается надпись о цикле: её кратка над «й» не должна остаться в циферблате
    save(rgba(crop(bare, CLOCK), crop(alpha, CLOCK)), "broken")

    # Целый циферблат: трещины закрыты соседней поверхностью.
    gaps = np.zeros(lum.shape, np.float32)
    for points, spread in CRACKS:
        line = [(CLOCK_VIEW[0] + x / 3.0, CLOCK_VIEW[1] + y / 3.0) for x, y in points]
        gaps = np.maximum(gaps, polygon(source.shape, line, spread / 3.0 + 5))
    for wedge in WEDGES:
        gaps = np.maximum(gaps, polygon(source.shape, [(CLOCK_VIEW[0] + x / 3.0, CLOCK_VIEW[1] + y / 3.0) for x, y in wedge]))
    gaps = (gaps > 0.2) & (rho < 0.9)
    whole = patch(bare.astype(np.uint8), gaps, gaps | hands | (lum > 105) | ((lum < 7) & (rho < 0.97)))
    figures = (whole.max(axis=2) > 88) & (rho > 0.58) & (rho < 0.862)
    figures = cv2.morphologyEx(figures.astype(np.uint8), cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))
    around = cv2.dilate(figures, np.ones((5, 5), np.uint8))
    face = cv2.inpaint(whole.astype(np.uint8), around, 4, cv2.INPAINT_TELEA)
    disc = smooth(0.9 - rho, 0.0, 0.012)
    save(rgba(crop(face, CLOCK), crop(disc, CLOCK)), "face")
    save(rgba(crop(whole, CLOCK), crop(smooth(whole.max(axis=2), 55, 120) * (around > 0), CLOCK)), "numerals")

    # Целый обод: весь собран из уцелевшей верхней левой дуги, отражённой по кругу. Куски разных сторон давали бы ступени.
    turn = ((theta - 288) % 360) % 120  # 360 кратно периоду, поэтому шва на XII нет
    radians = np.radians(288 + np.minimum(turn, 120 - turn))
    map_x = (CENTRE[0] + RADII[0] * rho * np.sin(radians)).astype(np.float32)
    map_y = (CENTRE[1] - RADII[1] * rho * np.cos(radians)).astype(np.float32)
    ring = cv2.remap(bare.astype(np.uint8), map_x, map_y, cv2.INTER_CUBIC)
    band = smooth(rho, 0.868, 0.888) * smooth(1.012 - rho, 0.0, 0.014)
    save(rgba(crop(ring, CLOCK), crop(band, CLOCK)), "ring")

    # Свечение трещин: проступает, когда время ломается, и тихо пульсирует.
    glow = Image.new("L", (width * 2, height * 2), 0)
    draw = ImageDraw.Draw(glow)
    for points, spread in CRACKS:
        line = [((CLOCK_VIEW[0] + x / 3.0) * 2, (CLOCK_VIEW[1] + y / 3.0) * 2) for x, y in points]
        draw.line(line, fill=255, width=3 if spread > 20 else 2, joint="curve")
    core = np.asarray(glow.filter(ImageFilter.GaussianBlur(1.0)).resize((width, height), Image.LANCZOS), np.float32) / 255
    halo = np.asarray(glow.filter(ImageFilter.GaussianBlur(7)).resize((width, height), Image.LANCZOS), np.float32) / 255
    strength = np.clip(core * 1.1 + halo * 2.2, 0, 1) * (rho < 1.0)
    colour = np.zeros_like(source, np.float32)
    colour[:] = (255, 176, 84)
    colour += core[..., None] * np.array((0, 45, 70), np.float32)
    save(rgba(crop(colour, CLOCK), crop(strength, CLOCK)), "cracks")


def hands_and_pin(source):
    angle, length = HANDS["bright"]
    scale, half_width, reach = 2, 20, 270
    radians = np.radians(angle)
    along, across = np.array([np.sin(radians), -np.cos(radians)]), np.array([np.cos(radians), np.sin(radians)])

    def straighten(stretch):
        u = (np.arange(half_width * 2 * scale) + 0.5) / scale - half_width
        v = reach - (np.arange(reach * 2 * scale) + 0.5) / scale  # вверх от оси
        uu, vv = np.meshgrid(u, v)
        r = vv / stretch
        map_x = (PIVOT[0] + along[0] * r + across[0] * uu).astype(np.float32)
        map_y = (PIVOT[1] + along[1] * r + across[1] * uu).astype(np.float32)
        rgb = cv2.remap(source, map_x, map_y, cv2.INTER_CUBIC).astype(np.float32)
        k = length / 252.0
        profile = [(8, 5.5), (150 * k, 4.2), (165 * k, 8.5), (178 * k, 9.0), (200 * k, 5.0), (length + 1, 0.7)]
        edge = np.interp(r, [p[0] for p in profile], [p[1] for p in profile])
        shape = smooth(edge + 0.8 - np.abs(uu), 0, 1.4) * (r > 8) * (r < length + 1)
        return rgba(rgb, shape * smooth(rgb.max(axis=2), 30, 85))

    save(straighten(1.0), "hand_minute")
    save(straighten(0.84), "hand_hour")
    box = (int(PIVOT[0]) - 30, int(PIVOT[1]) - 30, int(PIVOT[0]) + 30, int(PIVOT[1]) + 30)
    yy, xx = np.mgrid[box[1]:box[3], box[0]:box[2]].astype(np.float32)
    save(rgba(crop(source, box), smooth(28.5 - np.hypot(xx + 0.5 - PIVOT[0], yy + 0.5 - PIVOT[1]), 0, 2.5)), "pin")


def interface(source):
    lum = source.max(axis=2).astype(np.float32)
    yy, xx = np.mgrid[0:lum.shape[0], 0:lum.shape[1]]
    only = (np.abs(yy - 142.5) < 3.5) | (np.abs(xx - 830) + np.abs(yy - 142.5) < 12)  # без хвоста буквы «р» над линией
    save(rgba(crop(source, LINE), crop(smooth(lum, 3, 40) * only, LINE)), "line")
    letters = np.zeros(lum.shape, np.uint8)
    letters[828:882, 632:1044] = ((source[828:882, 632:1044].astype(int).sum(axis=2) > 330) * 255).astype(np.uint8)
    letters = cv2.dilate(letters, np.ones((7, 7), np.uint8))
    clean = cv2.inpaint(source, letters, 6, cv2.INPAINT_NS)
    smoothed = cv2.GaussianBlur(clean, (0, 0), 3)
    soft = cv2.GaussianBlur(letters.astype(np.float32) / 255, (0, 0), 2)[..., None]
    grain = np.random.default_rng(13).normal(0, 1.6, lum.shape)[..., None]
    clean = clean * (1 - soft) + (smoothed + grain) * soft
    save(rgba(crop(clean, BUTTON), crop(smooth(clean.max(axis=2).astype(np.float32), 2, 22), BUTTON)), "button")


def main():
    os.makedirs(OUT, exist_ok=True)
    source = np.asarray(Image.open(SOURCE).convert("RGB"))
    assert source.shape[:2] == (941, 1672), "ожидался макет 1672x941"
    clock(source)
    hands_and_pin(source)
    interface(source)
    print("Готово:", len([n for n in os.listdir(OUT) if n.endswith(".png")]), "картинок в", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
