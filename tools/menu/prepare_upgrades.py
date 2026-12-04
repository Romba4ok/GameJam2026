"""Картинки экрана «Улучшения» из макета: фон без интерфейса и циферблат.

Запуск из корня репозитория:  python -E tools/menu/prepare_upgrades.py <макет 1672x941>
"""
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = Path("Game/Assets/UI/Upgrades/Resources/Upgrades")
CLOCK = (672, 166, 992, 486)
# Где на макете нарисованы надписи, узлы, тяги, циферблат и панель: всё это игра рисует сама.
INTERFACE = [(470, 0, 1210, 155), (100, 150, 700, 448), (640, 140, 1025, 520), (975, 150, 1556, 448),
             (580, 460, 1085, 815), (1108, 505, 1672, 856)]

shot = Image.open(sys.argv[1]).convert("RGB").resize((1672, 941), Image.LANCZOS)
OUT.mkdir(parents=True, exist_ok=True)

keep = Image.new("L", shot.size, 255)
draw = ImageDraw.Draw(keep)
for box in INTERFACE:
    draw.rectangle(box, fill=0)
# Дыры заполняются размытым окружением: нормированное размытие только по сохранённым пикселям.
known = Image.composite(shot, Image.new("RGB", shot.size), keep)
filled = Image.new("RGB", shot.size, (13, 14, 15))
for radius in (160, 70, 28):
    blur = known.filter(ImageFilter.GaussianBlur(radius))
    weight = keep.filter(ImageFilter.GaussianBlur(radius))
    out, src, w, base = filled.load(), blur.load(), weight.load(), filled.copy().load()
    for y in range(shot.height):
        for x in range(shot.width):
            a = w[x, y]
            if a > 6:
                mix = min(1.0, a / 90)
                out[x, y] = tuple(int(min(255, src[x, y][c] * 255 / a) * mix * 0.8 + base[x, y][c] * (1 - mix * 0.8)) for c in range(3))
soft = keep.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(14))
Image.composite(shot, filled, soft).save(OUT / "background.png")

side = CLOCK[2] - CLOCK[0]
face = shot.crop(CLOCK).convert("RGBA")
mask = Image.new("L", (side * 4, side * 4), 0)
ImageDraw.Draw(mask).ellipse((10, 10, side * 4 - 10, side * 4 - 10), fill=255)
face.putalpha(ImageChops.multiply(face.getchannel("A"), mask.resize((side, side), Image.LANCZOS)))
face.save(OUT / "clock.png")
print("готово:", OUT)
