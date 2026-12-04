"""Резные вывески над дверями: Game/Assets/World/Placeholder/Textures/sign_<имя>.png.
Тёмное дерево, золотая кромка, свод с эмблемой — по образцу, присланному Romba4ok.
Запуск из корня репозитория: python tools/visuals/gen_signs.py"""
import math
import random
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

OUT = "Game/Assets/World/Placeholder/Textures"
FONT = "Game/Assets/World/Placeholder/Resources/Fonts/OldStandard-Regular.ttf"
SIGNS = {"exit": ("Выход", "arrow"), "office": ("Кабинет", "key"), "workshop": ("Мастерская", "gear"),
         "asylum": ("Лечебница", "caduceus"), "archive": ("Архив", "book"), "cathedral": ("Собор", "cross"),
         "wing": ("Северное крыло", "glass")}
W, H = 1024, 368
GOLD, PALE, DARK, CREAM = (196, 152, 82), (238, 206, 134), (24, 13, 8), (240, 220, 178)


def outline():
    """Контур доски: плавный свод посередине и вогнутые углы."""
    top, crest, bottom, left, right = 150, 92, 352, 40, W - 40
    points = [(left + 34, top)]
    for i in range(0, 41):  # свод
        t = i / 40
        x = 250 + t * (W - 500)
        points.append((x, top - (top - crest) * math.sin(math.pi * t) ** 0.8))
    points += [(right - 34, top), (right - 26, top + 26), (right, top + 34), (right, bottom - 34),
               (right - 26, bottom - 26), (right - 34, bottom), (left + 34, bottom), (left + 26, bottom - 26),
               (left, bottom - 34), (left, top + 34), (left + 26, top + 26)]
    return points


def emblem(d, kind):
    cx, base = W // 2, 100
    line = lambda pts, w=9, c=PALE: d.line(pts, fill=c, width=w, joint="curve")
    disc = lambda x, y, r, c=PALE: d.ellipse([x - r, y - r, x + r, y + r], fill=c)
    for s in (-1, 1):  # завитки по сторонам эмблемы
        line([(cx + s * (46 + i * 4), base - 6 + 12 * math.sin(i / 5)) for i in range(24)], 6, GOLD)
        disc(cx + s * 142, base - 18, 7, GOLD)
    if kind == "caduceus":
        line([(cx, 8), (cx, base + 22)])
        disc(cx, 12, 11)
        for s in (-1, 1):
            line([(cx + s * 24 * math.sin(i / 8), 38 + i * 2) for i in range(38)], 6)
            for k in range(3):
                line([(cx, 30 + k * 8), (cx + s * (52 - k * 12), 14 + k * 11)], 6)
    elif kind == "gear":
        for a in range(0, 360, 36):
            x, y = math.cos(math.radians(a)), math.sin(math.radians(a))
            line([(cx + x * 30, 52 + y * 30), (cx + x * 46, 52 + y * 46)], 15)
        disc(cx, 52, 36)
        disc(cx, 52, 14, DARK)
    elif kind == "key":
        d.ellipse([cx - 66, 30, cx - 22, 74], outline=PALE, width=11)
        line([(cx - 24, 52), (cx + 62, 52)], 11)
        for x in (36, 58):
            line([(cx + x, 52), (cx + x, 78)], 10)
    elif kind == "arrow":
        d.arc([cx - 42, 8, cx + 14, 70], 180, 360, fill=PALE, width=9)
        line([(cx - 42, 38), (cx - 42, 88), (cx + 14, 88), (cx + 14, 38)])
        line([(cx - 18, 58), (cx + 52, 58)], 10)
        d.polygon([(cx + 44, 40), (cx + 74, 58), (cx + 44, 76)], fill=PALE)
    elif kind == "book":
        for s in (-1, 1):
            d.polygon([(cx, 38), (cx + s * 62, 22), (cx + s * 62, 72), (cx, 90)], outline=PALE, width=8)
            for k in range(3):
                line([(cx + s * 14, 50 + k * 11), (cx + s * 48, 40 + k * 11)], 4, GOLD)
    elif kind == "cross":
        line([(cx, 4), (cx, 100)], 14)
        line([(cx - 34, 36), (cx + 34, 36)], 14)
        for x, y in ((cx, 8), (cx - 34, 36), (cx + 34, 36)):
            disc(x, y, 11)
    else:  # песочные часы
        for y in (14, 90):
            line([(cx - 36, y), (cx + 36, y)], 11)
        d.polygon([(cx - 28, 20), (cx + 28, 20), (cx, 52)], fill=PALE)
        d.polygon([(cx - 28, 84), (cx + 28, 84), (cx, 52)], outline=PALE, width=6)


def inset(mask, size):
    return mask.filter(ImageFilter.MinFilter(size * 2 + 1))


for name, (text, kind) in SIGNS.items():
    random.seed(name)
    wood = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(wood)
    for y in range(H):
        k = 1.25 - 0.55 * (y / H)
        d.line([(0, y), (W, y)], fill=(int(66 * k), int(38 * k), int(22 * k)))
    for _ in range(1500):  # волокна
        x, y, shade = random.randrange(W), random.randrange(H), random.randrange(-13, 12)
        r, g, b = wood.getpixel((x, y))
        d.line([(x, y), (x + random.randrange(20, 110), y + random.randrange(-1, 2))], fill=(r + shade, g + shade, b + shade))
    board = Image.new("L", (W, H), 0)
    ImageDraw.Draw(board).polygon(outline(), fill=255)
    # Кромка: широкая золотая, тёмный жёлоб и тонкая золотая нить внутри.
    for width, color in ((0, GOLD), (3, PALE), (6, GOLD), (10, DARK), (19, GOLD), (22, None)):
        mask = inset(board, width) if width else board
        wood_here = wood if color is None else Image.new("RGB", (W, H), color)
        if width == 0:
            face = Image.new("RGB", (W, H), color)
        else:
            face.paste(wood_here, (0, 0), mask)
    img = face.convert("RGBA")
    img.putalpha(board)
    d = ImageDraw.Draw(img)
    emblem(d, kind)
    size = 128
    while ImageFont.truetype(FONT, size).getlength(text) > W - 190:
        size -= 4
    font = ImageFont.truetype(FONT, size)
    d.text((W / 2 + 4, 256), text, font=font, fill=DARK, anchor="mm")
    d.text((W / 2, 251), text, font=font, fill=CREAM, anchor="mm")
    for x in (92, W - 92):
        d.ellipse([x - 9, 244, x + 9, 262], fill=GOLD)
    img.save(f"{OUT}/sign_{name}.png")
    print(name)
