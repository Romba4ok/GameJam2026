"""Латунные таблички на двери: Game/Assets/World/Placeholder/Textures/sign_<имя>.png.
Запуск из корня репозитория: python tools/visuals/gen_signs.py"""
import random
from PIL import Image, ImageDraw, ImageFont

OUT = "Game/Assets/World/Placeholder/Textures"
FONT = "Game/Assets/World/Placeholder/Resources/Fonts/OldStandard-Bold.ttf"
SIGNS = {"exit": "ВЫХОД", "office": "КАБИНЕТ", "workshop": "МАСТЕРСКАЯ", "asylum": "ЛЕЧЕБНИЦА",
         "archive": "АРХИВ", "cathedral": "СОБОР", "wing": "СЕВЕРНОЕ КРЫЛО"}
W, H = 1024, 260

for name, text in SIGNS.items():
    random.seed(name)
    img = Image.new("RGB", (W, H))
    draw = ImageDraw.Draw(img)
    for y in range(H):  # латунь: светлее сверху
        k = 1.12 - 0.34 * y / H
        draw.line([(0, y), (W, y)], fill=(int(176 * k), int(138 * k), int(74 * k)))
    for _ in range(2600):  # потёртости
        x, y, d = random.randrange(W), random.randrange(H), random.randrange(-26, 20)
        r, g, b = img.getpixel((x, y))
        draw.line([(x, y), (x + random.randrange(3, 26), y)], fill=(r + d, g + d, b + d))
    draw.rectangle([0, 0, W - 1, H - 1], outline=(52, 36, 16), width=14)
    draw.rectangle([30, 30, W - 31, H - 31], outline=(82, 58, 26), width=5)
    for x in (52, W - 52):
        for y in (52, H - 52):
            draw.ellipse([x - 11, y - 11, x + 11, y + 11], fill=(92, 68, 32), outline=(222, 190, 120), width=3)
    size = 150
    while ImageFont.truetype(FONT, size).getlength(text) > W - 170:
        size -= 4
    font = ImageFont.truetype(FONT, size)
    draw.text((W / 2 + 3, H / 2 + 4), text, font=font, fill=(232, 205, 140), anchor="mm")
    draw.text((W / 2, H / 2), text, font=font, fill=(38, 24, 8), anchor="mm")
    img.save(f"{OUT}/sign_{name}.png")
    print(name, text)
