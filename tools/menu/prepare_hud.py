"""Картинки игрового HUD по image/hud.png: бронзовые рамки, гравированные значки, кольцо остановки времени и барабан.

    python -E tools/menu/prepare_hud.py

Всё рисуется здесь же формулами (из макета взяты только формы и цвета), поэтому чёткое на любом разрешении.
Размеры рамок — вдвое больше пикселей макета 1600x900. Замена картинки: файл с тем же именем.
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = "Game/Assets/UI/Hud/Resources/Hud"
LIGHT, MID, DARK = (240, 208, 160), (190, 146, 98), (112, 80, 50)
COAL = (21, 19, 17)
RNG = np.random.default_rng(13)


def noise(w, h, grain=2.0):
    small = RNG.random((max(2, int(h / grain)), max(2, int(w / grain)))).astype(np.float32)
    return np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255 - 0.5


def scratches(w, h, count):
    image = Image.new("L", (w * 2, h * 2), 128)
    draw = ImageDraw.Draw(image)
    for _ in range(count):
        x, y = RNG.random() * w * 2, RNG.random() * h * 2
        a, length = RNG.random() * np.pi, 6 + RNG.random() * w * 0.4
        draw.line((x, y, x + np.cos(a) * length, y + np.sin(a) * length), fill=int(60 + RNG.random() * 150), width=1)
    return np.asarray(image.resize((w, h), Image.LANCZOS), np.float32) / 255 - 0.5


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return np.asarray(a, np.float32) * (1 - t) + np.asarray(b, np.float32) * t


def bronze(w, h, shine=0.0):
    """Латунь: свет сверху слева, косой блик, потёртости и царапины."""
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    t = (x / w * 0.45 + y / h * 0.75)
    colour = np.where(t[..., None] < 0.6, mix(LIGHT, MID, t / 0.6), mix(MID, DARK, (t - 0.6) / 0.6))
    colour += (np.exp(-((t - 0.78) / 0.07) ** 2) * (55 + shine))[..., None]
    colour += (noise(w, h, 3) * 34 + noise(w, h, 14) * 26 + scratches(w, h, w // 6) * 60)[..., None]
    return np.clip(colour, 0, 255)


def rgba(colour, alpha):
    return Image.fromarray(np.dstack([np.clip(colour, 0, 255), np.clip(alpha, 0, 1) * 255]).astype(np.uint8), "RGBA")


def over(*layers):
    result = layers[0]
    for layer in layers[1:]:
        result = Image.alpha_composite(result, layer)
    return result


def cover(distance):
    return np.clip(0.5 - distance, 0, 1)


def save(image, name):
    path = os.path.join(OUT, name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    image.save(path, optimize=True)


# ---------- значки ----------

S = 4  # сглаживание: рисуем вчетверо крупнее


class Shape:
    def __init__(self):
        self.image = Image.new("L", (256 * S, 256 * S), 0)
        self.draw = ImageDraw.Draw(self.image)

    def poly(self, points, value=255):
        self.draw.polygon([(x * S, y * S) for x, y in points], fill=value)

    def line(self, points, width, value=255, closed=False):
        p = [(x * S, y * S) for x, y in points]
        if closed:
            p += p[:2]
        self.draw.line(p, fill=value, width=int(width * S), joint="curve")
        if not closed:
            r = width * S / 2
            for x, y in (p[0], p[-1]):
                self.draw.ellipse((x - r, y - r, x + r, y + r), fill=value)

    def box(self, x0, y0, x1, y1, radius=0, value=255):
        self.draw.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), radius * S, fill=value)

    def disc(self, x, y, r, value=255):
        self.draw.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), fill=value)

    def ring(self, x, y, r, width, value=255):
        self.draw.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), outline=value, width=int(width * S))

    def arc(self, x, y, r, start, end, width, value=255):
        self.draw.arc(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), start, end, fill=value, width=int(width * S))

    def mask(self):
        return self.image.resize((256, 256), Image.LANCZOS)


def shifted(mask, dx, dy):
    moved = Image.new("L", mask.size, 0)  # без переноса через край, как у ImageChops.offset
    moved.paste(mask, (dx, dy))
    return moved


def engraved(mask):
    """Литой металлический символ: объёмные кромки и тень под ним."""
    m = np.asarray(mask, np.float32) / 255

    def moved(dx, dy):
        return np.asarray(shifted(mask, dx, dy), np.float32) / 255

    colour = mix(bronze(256, 256, 20), (245, 222, 186), np.full((256, 256), 0.35))
    soft = np.asarray(mask.filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
    colour -= ((1 - soft) * m * 70)[..., None]
    colour += (np.clip(m - moved(3, 4), 0, 1) * 55)[..., None]
    colour -= (np.clip(m - moved(-3, -4), 0, 1) * 85)[..., None]
    shadow = np.asarray(shifted(mask, 3, 6).filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
    return over(rgba(np.zeros((256, 256, 3)), shadow * 0.75), rgba(colour, m))


def heart_points(cx, cy, width):
    t = np.linspace(0, 2 * np.pi, 160)
    x = 16 * np.sin(t) ** 3
    y = -(13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t))
    k = width / 32
    return list(zip(cx + x * k, cy + (y - (y.max() + y.min()) / 2) * k))


def hourglass(s, k=1.0, cx=128, cy=128):
    def p(points):
        return [(cx + (x - 128) * k, cy + (y - 128) * k) for x, y in points]

    for top in (14, 218):
        a, b = p([(48, top), (208, top + 24)])
        s.box(*a, *b, 4 * k)
    s.line(p([(68, 38), (68, 66), (118, 128), (68, 190), (68, 218)]), 15 * k)
    s.line(p([(188, 38), (188, 66), (138, 128), (188, 190), (188, 218)]), 15 * k)
    s.poly(p([(90, 74), (166, 74), (128, 116)]))
    s.poly(p([(86, 208), (170, 208), (128, 160)]))


def icon_health(s):
    s.poly(heart_points(128, 130, 232))


def icon_time_energy(s):
    hourglass(s)


def icon_rewind(s):
    s.poly([(10, 128), (122, 52), (122, 204)])
    s.poly([(130, 128), (242, 52), (242, 204)])


def icon_time_stop(s):
    s.box(52, 18, 104, 238, 3)
    s.box(152, 18, 204, 238, 3)


def icon_time_vision(s):
    x = np.linspace(10, 246, 60)
    lift = 70 * np.clip(1 - ((x - 128) / 118) ** 2, 0, 1) ** 0.92
    s.line(list(zip(x, 128 - lift)) + list(zip(x[::-1], 128 + lift[::-1])), 14, closed=True)
    s.ring(128, 128, 55, 13)
    s.disc(128, 128, 31)
    s.disc(128, 128, 8, 0)


def icon_time_slow(s):
    hourglass(s, 0.6)
    s.arc(128, 128, 112, 118, 242, 14)
    s.arc(128, 128, 112, -62, 62, 14)
    for x, y in ((128, 14), (128, 242)):
        s.disc(x, y, 10)


def icon_restore(s):
    s.arc(128, 128, 114, -50, 260, 20)
    s.poly([(88, 4), (150, 20), (101, 62)])
    s.poly(heart_points(128, 136, 112))


def icon_sacrifice(s):
    s.poly(heart_points(128, 130, 232))
    s.line([(136, 30), (106, 88), (148, 122), (108, 168), (132, 236)], 15, 0)


def cartridge(s, dx, dy, value=255):
    s.poly([(x + dx, y + dy) for x, y in ((92, 96), (96, 62), (108, 34), (128, 18), (148, 34), (160, 62), (164, 96))], value)
    s.box(92 + dx, 104 + dy, 164 + dx, 220 + dy, 4, value)
    s.box(82 + dx, 222 + dy, 174 + dx, 240 + dy, 4, value)


def icon_echo_shot(s):
    cartridge(s, -38, -6)
    cartridge(s, 38, 6, 255)
    s.box(124, 22, 136, 252, 0, 0)  # разрыв между пулей и её эхом
    s.box(144, 116, 188, 214, 2, 0)


def icon_locked(s):
    s.arc(128, 100, 62, 180, 360, 26)
    s.box(66, 96, 92, 130)
    s.box(164, 96, 190, 130)
    s.box(44, 120, 212, 240, 16)
    s.disc(128, 164, 19, 0)
    s.poly([(118, 170), (138, 170), (146, 212), (110, 212)], 0)


def icon_quest_tower(s):
    s.poly([(128, 2), (136, 30), (158, 74), (98, 74), (120, 30)])
    s.box(94, 76, 162, 92)
    s.box(104, 94, 152, 122)
    for x in (115, 135):
        s.box(x, 100, x + 7, 120, 3, 0)
    s.box(88, 124, 168, 138)
    s.box(94, 140, 162, 210)
    s.disc(128, 175, 28, 0)
    s.disc(128, 175, 20)
    s.line([(128, 175), (128, 161)], 6, 0)
    s.line([(128, 175), (139, 180)], 6, 0)
    s.box(86, 212, 170, 224)
    s.box(92, 226, 164, 254)
    for x in (108, 128, 148):
        s.box(x - 4, 230, x + 4, 254, 3, 0)


def icon_quest_document(s):
    s.box(62, 34, 196, 222, 4)
    s.box(40, 18, 196, 54, 18)
    s.box(62, 204, 218, 240, 18)
    for y, end in ((82, 172), (110, 172), (138, 150), (166, 172)):
        s.line([(86, y), (end, y)], 11, 0)


def icon_quest_key(s):
    s.ring(70, 128, 56, 24)
    s.box(120, 116, 240, 140, 6)
    s.box(190, 136, 210, 182, 3)
    s.box(222, 136, 240, 170, 3)


def icon_quest_search(s):
    s.ring(104, 104, 82, 24)
    s.line([(168, 168), (228, 228)], 34)
    s.arc(104, 104, 48, 190, 265, 9)


def icon_quest_talk(s):
    s.box(10, 30, 180, 150, 40)
    s.poly([(40, 130), (36, 196), (96, 146)])
    s.box(104, 94, 252, 204, 40, 0)
    s.box(114, 104, 242, 194, 32)
    s.poly([(220, 180), (222, 238), (168, 190)])
    for x in (58, 96, 134):
        s.disc(x, 76, 10, 0)


def icon_quest_person(s):
    s.box(86, 6, 170, 70, 6)
    s.box(62, 66, 194, 82, 6)
    s.disc(128, 112, 40)
    s.poly([(30, 250), (40, 196), (86, 164), (128, 196), (170, 164), (216, 196), (226, 250)])


def icon_quest_arch(s):
    s.disc(128, 112, 104)
    s.box(24, 112, 232, 238)
    s.disc(128, 124, 62, 0)
    s.box(66, 124, 190, 240, 0, 0)
    s.box(12, 236, 244, 252, 4)
    for x, y in ((40, 42), (128, 8), (216, 42)):
        s.line([(x, y), (128 + (x - 128) * 0.4, 124 + (y - 124) * 0.4)], 8, 0)
    s.line([(106, 100), (106, 232)], 10)
    s.line([(150, 100), (150, 232)], 10)


def icon_quest_clock(s):
    s.ring(128, 128, 114, 20)
    s.line([(128, 128), (128, 56)], 16)
    s.line([(128, 128), (178, 152)], 16)
    s.disc(128, 128, 16)
    s.line([(196, 6), (160, 84), (186, 112), (142, 176), (158, 196), (124, 252)], 13, 0)


# ---------- цветные значки ----------

def crystal():
    big = 256 * S
    outline = [(176, 14), (196, 62), (188, 116), (112, 224), (72, 242), (62, 200), (76, 130), (142, 36)]
    tip, tail, spine, belly = (176, 14), (72, 242), (132, 112), (118, 150)
    facets = [
        ([tip, (142, 36), spine], (255, 232, 180)), ([tip, spine, (196, 62)], (232, 168, 94)),
        ([(142, 36), (76, 130), belly, spine], (250, 205, 135)), ([spine, belly, (188, 116), (196, 62)], (186, 116, 58)),
        ([(76, 130), (62, 200), belly], (222, 154, 86)), ([belly, (62, 200), tail], (255, 224, 168)),
        ([belly, tail, (112, 224)], (160, 94, 46)), ([belly, (112, 224), (188, 116)], (212, 140, 74)),
    ]
    paint = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    draw = ImageDraw.Draw(paint)
    for points, colour in facets:
        draw.polygon([(x * S, y * S) for x, y in points], fill=colour + (255,))
        draw.line([(x * S, y * S) for x, y in points + points[:1]], fill=(255, 238, 205, 150), width=2 * S)
    draw.line([(x * S, y * S) for x, y in outline + outline[:1]], fill=(255, 226, 170, 255), width=3 * S, joint="curve")
    paint = paint.resize((256, 256), Image.LANCZOS)
    a = np.asarray(paint, np.float32)
    a[..., :3] = np.clip(a[..., :3] + (noise(256, 256, 5) * 30)[..., None], 0, 255)
    paint = Image.fromarray(a.astype(np.uint8), "RGBA")
    halo = np.asarray(paint.split()[3].filter(ImageFilter.GaussianBlur(11)), np.float32) / 255
    return over(rgba(np.broadcast_to(np.float32((255, 170, 70)), (256, 256, 3)), halo * 0.55), paint)


def ammo():
    s = Shape()
    cartridge(s, 0, 0)
    brass = np.asarray(engraved(s.mask()), np.float32)
    y, x = np.mgrid[0:256, 0:256]
    lead = (y < 100) & (brass[..., 3] > 0)
    brass[lead, :3] *= np.float32((0.66, 0.66, 0.7))
    brass[..., :3] += (np.exp(-((x - 112) / 9.0) ** 2) * 55)[..., None]
    return Image.fromarray(np.clip(brass, 0, 255).astype(np.uint8), "RGBA")


# ---------- рамки ----------

def notched(w, h, notch, inset=0.0):
    """Расстояние до края прямоугольника с вогнутыми уголками (отрицательное внутри)."""
    y, x = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    box = np.maximum(np.abs(x - w / 2) - (w / 2 - inset), np.abs(y - h / 2) - (h / 2 - inset))
    corner = np.hypot(np.minimum(x, w - x), np.minimum(y, h - y))
    return np.maximum(box, notch + inset - corner)


def plate(w, h, notch, border=4.0, alpha=0.9, inner=True, margin=2):
    full_w, full_h = w + margin * 2, h + margin * 2
    d = notched(w, h, notch, 0)
    d = np.pad(d, margin, constant_values=margin)
    surface = np.float32(COAL) + (noise(full_w, full_h, 2) * 9 + noise(full_w, full_h, 17) * 11)[..., None]
    depth = np.clip(-d / 22.0, 0, 1)
    surface *= (0.55 + 0.45 * depth)[..., None]  # внутренняя тень у краёв
    layers = [rgba(surface, cover(d) * alpha)]
    metal = bronze(full_w, full_h)
    layers.append(rgba(metal, cover(d) * (1 - cover(d + border))))
    if inner:
        layers.append(rgba(metal * 0.8, cover(d + border + 4) * (1 - cover(d + border + 5.5)) * 0.55))
    return over(*layers)


def square_glow():
    w, h, pad = 204, 188, 30
    d = np.pad(notched(w, h, 14), pad, constant_values=pad)
    y, x = np.mgrid[0:h + pad * 2, 0:w + pad * 2]
    d = np.where((x < pad) | (x >= w + pad) | (y < pad) | (y >= h + pad),
                 np.hypot(np.maximum(np.maximum(pad - x, x - w - pad + 1), 0), np.maximum(np.maximum(pad - y, y - h - pad + 1), 0)), d)
    glow = np.where(d > 0, np.exp(-(d / 11.0) ** 2) * 0.85, np.exp(-(d / 17.0) ** 2) * 0.7)
    edge = np.exp(-((d + 2) / 2.5) ** 2)
    colour = mix((255, 176, 70), (255, 226, 160), edge)
    return rgba(colour, np.maximum(glow, edge))


def polar(size):
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5 - size / 2
    return np.hypot(x, y), np.mod(np.arctan2(x, -y), 2 * np.pi)  # угол от двенадцати часов по часовой


def band(r, inner, outer):
    return cover(r - outer) * cover(inner - r)


def disc_surface(size, r, radius):
    surface = np.float32(COAL) + (noise(size, size, 2) * 10 + noise(size, size, 13) * 12)[..., None]
    return surface * (1.18 - 0.62 * np.clip(r / radius, 0, 1) ** 3)[..., None]


def medallion():
    size = 192
    r, angle = polar(size)
    metal = mix((92, 64, 40), (246, 214, 164), 0.5 + 0.5 * np.cos(angle + 0.75)) + (noise(size, size, 3) * 40 + scratches(size, size, 60) * 70)[..., None]
    shadow = np.exp(-(np.maximum(r - 92, 0) / 3.0) ** 2) * (r > 90)
    return over(
        rgba(np.zeros((size, size, 3)), shadow * 0.55),
        rgba(disc_surface(size, r, 80), cover(r - 92)),
        rgba(metal, band(r, 82, 93)),
        rgba(metal * 0.5, band(r, 79, 82)),
        rgba(metal * 0.95, band(r, 73, 75.5) * 0.8),
        rgba(metal + 50, band(r, 87.5, 89) * np.clip(np.cos(angle + 0.75), 0, 1)),
    )


def stop_dial():
    size = 224
    r, angle = polar(size)
    metal = mix((86, 60, 38), (206, 170, 122), 0.5 + 0.5 * np.cos(angle - 2.4)) + (noise(size, size, 3) * 36)[..., None]
    return over(
        rgba(np.zeros((size, size, 3)), np.exp(-(np.maximum(r - 108, 0) / 3.0) ** 2) * (r > 106) * 0.6),
        rgba(disc_surface(size, r, 100), cover(r - 108) * 0.92),
        rgba(metal, band(r, 104, 108.5) * 0.9),
        rgba(metal, band(r, 96, 98.5) * 0.55),
    )


def ring_frame(fill):
    size = 160
    r, angle = polar(size)
    if fill <= 0:
        return Image.new("RGBA", (size, size), (0, 0, 0, 0))
    end = 2 * np.pi * fill
    arc = np.clip((end - angle) * r + 0.5, 0, 1) * np.clip(angle * r + 0.5, 0, 1) if fill < 1 else np.ones_like(r)
    core = band(r, 63.2, 68.8) * arc
    # свечение вокруг дуги и яркая головка на её конце
    glow = np.asarray(Image.fromarray((core * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4)), np.float32) / 255
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5 - size / 2
    head = np.exp(-(np.hypot(x - 66 * np.sin(end), y + 66 * np.cos(end)) / 6.0) ** 2) if fill < 1 else 0
    colour = mix((255, 168, 62), (255, 236, 190), core * (0.55 + 0.45 * head))
    return rgba(colour, np.clip(core + glow * 0.95 + head * 0.8, 0, 1))


def ring_atlas():
    sheet = Image.new("RGBA", (1280, 1280), (0, 0, 0, 0))
    for i in range(64):
        sheet.paste(ring_frame(i / 63), ((i % 8) * 160, (i // 8) * 160))
    return sheet


def bar_fill(top, bottom):
    w, h = 384, 34
    y = np.linspace(0, 1, h)[:, None].repeat(w, 1)
    colour = mix(top, bottom, y) + (noise(w, h, 3) * 20 + noise(w, h, 21) * 18)[..., None]
    colour += (np.exp(-((y - 0.1) / 0.07) ** 2) * 62)[..., None]
    colour -= (np.exp(-((y - 1.0) / 0.12) ** 2) * 40)[..., None]
    return rgba(colour, np.ones((h, w)))


def line():
    w, h = 512, 10
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    fade = np.clip(np.minimum(x, w - 1 - x) / (w * 0.28), 0, 1)
    core = np.exp(-((y - 4.5) / 1.3) ** 2)
    halo = np.exp(-((y - 4.5) / 3.2) ** 2) * 0.28
    return rgba(mix((205, 160, 105), (255, 224, 170), core * fade), np.clip(core + halo, 0, 1) * fade ** 1.2)


def diamond():
    size = 40
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5 - size / 2
    d = np.abs(x) + np.abs(y)
    return over(rgba(disc_surface(size, np.hypot(x, y), 20), cover((d - 18) * 0.7)),
                rgba(bronze(size, size, 30) + 12, cover((d - 18) * 0.7) * cover((11.5 - d) * 0.7)))


def soft(w, h, colour, strength, power):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    r = np.hypot((x - w / 2 + 0.5) / (w / 2), (y - h / 2 + 0.5) / (h / 2))
    return rgba(np.broadcast_to(np.float32(colour), (h, w, 3)), np.clip(1 - r, 0, 1) ** power * strength)


def drum():
    size = 192
    r, angle = polar(size)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) + 0.5 - size / 2
    flute = np.zeros_like(r)
    for k in range(6):  # выемки между каморами
        a = np.radians(k * 60 + 30)
        flute = np.maximum(flute, cover(np.hypot(x - 98 * np.sin(a), y + 98 * np.cos(a)) - 19))
    body = cover(r - 91) * (1 - flute)
    steel = mix((46, 36, 27), (138, 108, 74), 0.5 + 0.5 * np.cos(angle * 1 + 0.75)) * (1.05 - 0.35 * np.clip(r / 91, 0, 1))[..., None]
    steel += (noise(size, size, 3) * 28 + scratches(size, size, 70) * 55)[..., None]
    metal = bronze(size, size)
    layers = [rgba(steel, body), rgba(metal, body * (1 - cover(r - 86) * (1 - cover(5 - np.abs(r - 91)))) * (r > 85))]
    for k in range(6):
        a = np.radians(k * 60)
        d = np.hypot(x - 56 * np.sin(a), y + 56 * np.cos(a))
        layers += [rgba(np.full((size, size, 3), 8.0), cover(d - 20)), rgba(metal * 0.85, band(d, 19, 22.5))]
    layers += [rgba(metal, cover(r - 15)), rgba(np.full((size, size, 3), 20.0), cover(r - 6))]
    return over(*layers)


def drum_round():
    size = 64
    r, angle = polar(size)
    brass = mix((122, 88, 46), (250, 218, 150), 0.5 + 0.5 * np.cos(angle + 0.75)) + (noise(size, size, 3) * 30)[..., None]
    return over(rgba(brass * 0.9, cover(r - 29)), rgba(brass * 0.55, band(r, 20, 23)), rgba(brass + 18, cover(r - 12)),
                rgba(brass * 0.6, band(r, 10, 12)))


def main():
    os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
    icons = [icon_health, icon_time_energy, icon_rewind, icon_time_stop, icon_time_vision, icon_time_slow, icon_restore, icon_sacrifice,
             icon_echo_shot, icon_locked, icon_quest_tower, icon_quest_document, icon_quest_key, icon_quest_search, icon_quest_talk,
             icon_quest_person, icon_quest_arch, icon_quest_clock]
    for draw in icons:
        shape = Shape()
        draw(shape)
        save(engraved(shape.mask()), "Icons/" + draw.__name__)
    save(crystal(), "Icons/icon_time_fragment")
    save(ammo(), "Icons/icon_revolver_ammo")

    save(medallion(), "frame_circle_bronze")
    save(plate(204, 188, 14, 4.5, 0.9, True, 0), "frame_square_bronze")
    save(square_glow(), "frame_square_glow")
    save(plate(94, 72, 9, 3.5, 0.94, False, 0), "frame_keycap")
    save(plate(120, 50, 9, 3.2, 0.9, False, 0), "frame_bar")
    save(plate(120, 96, 12, 3.6, 0.86, True, 0), "frame_interaction")
    save(stop_dial(), "dial_stop")
    save(ring_atlas(), "ring")
    save(bar_fill((172, 74, 74), (104, 40, 42)), "fill_health")
    save(bar_fill((92, 158, 170), (36, 84, 98)), "fill_energy")
    save(line(), "ornament_line")
    save(diamond(), "ornament_diamond")
    save(soft(128, 128, (255, 190, 90), 0.95, 1.7), "glow_gold")
    save(soft(256, 128, (6, 6, 7), 0.78, 0.8), "backdrop")
    save(drum(), "drum")
    save(drum_round(), "drum_round")
    print("готово:", sum(len(f) for _, _, f in os.walk(OUT)), "файлов в", OUT)


if __name__ == "__main__":
    main()
