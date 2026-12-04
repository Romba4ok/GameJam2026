# Отпечаток узкой ладони на запотевшем стекле у двери кабинета.
# Запуск из корня репозитория: python -E tools/visuals/gen_palm.py
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[2] / "Game/Assets/World/Placeholder/Textures/palm.png"
W, H = 384, 512
mask = Image.new("L", (W, H), 0)
draw = ImageDraw.Draw(mask)
draw.ellipse((112, 244, 282, 380), fill=255)          # основание ладони
draw.ellipse((126, 318, 262, 462), fill=235)          # запястье
for x0, y0, x1, y1, w in ((132, 268, 96, 108, 36), (172, 258, 166, 62, 38), (216, 260, 232, 76, 37), (254, 280, 300, 142, 32), (128, 348, 54, 262, 40)):
    draw.line((x0, y0, x1, y1), fill=255, width=w)    # пальцы и большой палец
    for x, y in ((x0, y0), (x1, y1)):
        draw.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=255)
soft = np.array(mask.filter(ImageFilter.GaussianBlur(3)), np.float32) / 255
rng = np.random.default_rng(13)
grain = np.array(Image.fromarray((rng.random((64, 48)) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255
alpha = np.clip(soft * (0.62 + 0.55 * grain), 0, 1)
rgba = np.dstack([np.full((H, W, 3), 255, np.uint8), (alpha * 255).astype(np.uint8)])
Image.fromarray(rgba).save(OUT)
print(OUT.name, W, H)
