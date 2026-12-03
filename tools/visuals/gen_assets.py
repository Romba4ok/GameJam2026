"""Временные визуальные ресурсы: CC0-материалы ambientCG, шрифт OFL и нарисованные кодом картинки.

Запуск из корня репозитория:  python tools/visuals/gen_assets.py
Нужны Python и Pillow. Скачанное кешируется во временной папке; распаковка идёт в память.
"""
import io, math, os, random, tempfile, urllib.request, zipfile
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join('Game', 'Assets', 'World', 'Placeholder')
TEX = os.path.join(ROOT, 'Textures')
UI = os.path.join(ROOT, 'Resources', 'UI')
FONTS = os.path.join(ROOT, 'Resources', 'Fonts')
CACHE = os.path.join(tempfile.gettempdir(), 'thirteenth_visuals')

SETS = {  # имя в игре: (набор ambientCG, размер)
    'brick': ('Bricks097', 1024), 'stone': ('Bricks075A', 1024), 'cobble': ('PavingStones070', 1024),
    'floor': ('WoodFloor043', 1024), 'parquet': ('WoodFloor051', 1024), 'wood': ('Wood049', 512),
    'darkwood': ('Wood067', 512), 'plaster': ('Plaster001', 1024), 'paint': ('PaintedPlaster017', 512),
    'tiles': ('Tiles107', 1024), 'marble': ('Tiles074', 1024), 'rock': ('Rock030', 1024),
    'metal': ('Metal038', 512), 'leather': ('Leather026', 512), 'fabric': ('Fabric045', 512),
    'wallpaper': ('Wallpaper001A', 1024),
}
FONT_URL = 'https://raw.githubusercontent.com/google/fonts/main/ofl/oldstandardtt/'


def fetch(url, name):
    os.makedirs(CACHE, exist_ok=True)
    path = os.path.join(CACHE, name)
    if not os.path.exists(path):
        request = urllib.request.Request(url, headers={'User-Agent': 'asset-fetch/1.0'})
        with urllib.request.urlopen(request, timeout=120) as response:
            data = response.read()
        with open(path, 'wb') as f:
            f.write(data)
    return path


def noise(size, scale, seed):
    """Мягкий шум 0..255."""
    rnd = random.Random(seed)
    w, h = size
    small = Image.new('L', (max(2, w // scale), max(2, h // scale)))
    small.putdata([rnd.randrange(256) for _ in range(small.width * small.height)])
    return small.resize(size, Image.BICUBIC)


def grime(image, strength, seed):
    """Затемняет пятнами разного размера."""
    mix = ImageChops.add(noise(image.size, 96, seed), noise(image.size, 24, seed + 1), 2)
    mix = ImageChops.add(mix, noise(image.size, 4, seed + 2), 2)
    shade = mix.point(lambda v: int(255 - max(0, 150 - v) * strength))
    return ImageChops.multiply(image.convert('RGB'), Image.merge('RGB', (shade, shade, shade)))


def damask(base):
    """Викторианский узор поверх гладких обоев: полосы и ромбы с завитками."""
    size = base.width
    pattern = Image.new('L', (size, size), 255)
    d = ImageDraw.Draw(pattern)
    cell = size // 4
    for x in range(0, size, cell):
        d.rectangle([x - 5, 0, x + 5, size], fill=196)
        d.rectangle([x + 14, 0, x + 17, size], fill=214)
        d.rectangle([x - 17, 0, x - 14, size], fill=214)
    for row in range(-1, 9):
        for col in range(5):
            cx = col * cell + cell // 2
            cy = row * (cell // 2) + (cell // 4 if col % 2 else 0)
            for r, tone in ((52, 205), (34, 255), (18, 188)):
                d.polygon([(cx, cy - r - 14), (cx + r * 0.62, cy), (cx, cy + r + 14), (cx - r * 0.62, cy)], fill=tone)
            for side in (-1, 1):
                d.arc([cx + side * 62 - 26, cy - 26, cx + side * 62 + 26, cy + 26], 90 - side * 90, 340 - side * 90, fill=196, width=6)
    pattern = pattern.filter(ImageFilter.GaussianBlur(1))
    return ImageChops.multiply(base.convert('RGB'), Image.merge('RGB', (pattern,) * 3))


def materials():
    os.makedirs(TEX, exist_ok=True)
    for name, (set_id, size) in SETS.items():
        archive = fetch(f'https://ambientcg.com/get?file={set_id}_1K-JPG.zip', set_id + '.zip')
        with zipfile.ZipFile(archive) as z:
            def part(kind):
                member = f'{set_id}_1K-JPG_{kind}.jpg'
                if member not in z.namelist():
                    return None
                return Image.open(io.BytesIO(z.read(member))).resize((size, size), Image.LANCZOS)
            color = part('Color').convert('RGB')
            if name == 'wallpaper':
                color = grime(damask(color), 0.55, 11)
            elif name == 'tiles':
                color = grime(color, 0.9, 23)
            elif name == 'plaster':
                color = grime(color, 0.65, 31)
            color.save(os.path.join(TEX, name + '_c.jpg'), quality=88)
            part('NormalGL').convert('RGB').save(os.path.join(TEX, name + '_n.jpg'), quality=90)
            half = (size // 2, size // 2)
            rough = (part('Roughness') or Image.new('L', (size, size), 200)).convert('L').resize(half)
            ao = (part('AmbientOcclusion') or Image.new('L', (size, size), 255)).convert('L').resize(half)
            metal = (part('Metalness') or Image.new('L', (size, size), 0)).convert('L').resize(half)
            # URP: R металличность, G затенение, A гладкость.
            Image.merge('RGBA', (metal, ao, Image.new('L', half, 0), ImageChops.invert(rough))).save(os.path.join(TEX, name + '_m.png'))
        print('материал', name, set_id)


# ---------- нарисованные картинки ----------

def canvas(w, h, color=(0, 0, 0, 0), k=3):
    image = Image.new('RGBA', (w * k, h * k), color)
    return image, ImageDraw.Draw(image), k


def save(image, folder, name, size=None):
    os.makedirs(folder, exist_ok=True)
    if size:
        image = image.resize(size, Image.LANCZOS)
    image.save(os.path.join(folder, name + '.png'))


def gradient(w, h, top, bottom):
    column = Image.new('RGB', (1, h))
    column.putdata([tuple(int(top[i] + (bottom[i] - top[i]) * y / max(1, h - 1)) for i in range(3)) for y in range(h)])
    return column.resize((w, h))


def glow(image, x, y, r, color, alpha):
    layer = Image.new('RGBA', image.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse([x - r, y - r, x + r, y + r], fill=color + (alpha,))
    image.alpha_composite(layer.filter(ImageFilter.GaussianBlur(r * 0.55)))


def roofs(image, base, shade, seed, lit, step=(50, 120), height=(60, 260)):
    rnd = random.Random(seed)
    d = ImageDraw.Draw(image)
    x = -20
    while x < image.width:
        w = rnd.randrange(*step)
        top = base - rnd.randrange(*height)
        d.rectangle([x, top, x + w, image.height], fill=shade + (255,))
        if rnd.random() < 0.6:
            d.polygon([(x - 4, top), (x + w / 2, top - w * rnd.uniform(0.2, 0.55)), (x + w + 4, top)], fill=shade + (255,))
        for c in range(rnd.randrange(0, 3)):
            cx = x + rnd.randrange(4, max(5, w - 12))
            d.rectangle([cx, top - rnd.randrange(20, 46), cx + 9, top + 6], fill=shade + (255,))
        for wy in range(top + 14, image.height - 20, 30):
            for wx in range(x + 8, x + w - 12, 19):
                if rnd.random() < lit:
                    warm = rnd.choice([(240, 190, 105), (214, 156, 82), (170, 196, 214)])
                    d.rectangle([wx, wy, wx + 7, wy + 13], fill=warm + (255,))
        x += w + rnd.randrange(-6, 10)


def scenery():
    view = gradient(512, 768, (16, 26, 46), (62, 78, 98)).convert('RGBA')
    glow(view, 370, 130, 90, (170, 196, 230), 120)
    ImageDraw.Draw(view).ellipse([348, 108, 392, 152], fill=(214, 226, 240, 255))
    for x, y, r in ((90, 180, 110), (260, 260, 150), (430, 320, 100)):
        glow(view, x, y, r, (110, 126, 148), 85)
    roofs(view, 560, (40, 52, 70), 5, 0.05)
    d = ImageDraw.Draw(view)
    d.rectangle([232, 250, 284, 600], fill=(33, 43, 60, 255))
    d.polygon([(226, 250), (258, 180), (290, 250)], fill=(33, 43, 60, 255))
    d.ellipse([240, 268, 276, 304], fill=(226, 205, 150, 255))
    d.line([258, 286, 258, 273], fill=(30, 30, 30, 255), width=3)
    d.line([258, 286, 266, 292], fill=(30, 30, 30, 255), width=3)
    roofs(view, 660, (20, 27, 40), 9, 0.14)
    for x in (70, 205, 390, 480):
        glow(view, x, 690, 45, (255, 190, 100), 150)
    glow(view, 256, 760, 300, (128, 146, 166), 110)
    save(view, TEX, 'window_view')

    sky = Image.new('RGBA', (2048, 512), (0, 0, 0, 0))
    roofs(sky, 400, (24, 32, 46), 21, 0.04, (60, 150), (40, 260))
    d = ImageDraw.Draw(sky)
    d.rectangle([990, 60, 1068, 512], fill=(20, 27, 40, 255))
    d.polygon([(980, 62), (1029, 0), (1078, 62)], fill=(20, 27, 40, 255))
    d.ellipse([1000, 86, 1058, 144], fill=(228, 206, 148, 255))
    d.line([1029, 115, 1029, 94], fill=(20, 20, 20, 255), width=4)
    d.line([1029, 115, 1043, 124], fill=(20, 20, 20, 255), width=4)
    save(sky, TEX, 'skyline')

    rnd = random.Random(4)
    rain = Image.new('RGBA', (256, 512), (0, 0, 0, 0))
    d = ImageDraw.Draw(rain)
    for _ in range(150):
        x, y, length = rnd.randrange(256), rnd.randrange(512), rnd.randrange(14, 48)
        for dy in (0, -512):
            d.line([x, y + dy, x - 3, y + dy + length], fill=(200, 218, 240, rnd.randrange(40, 120)), width=1)
    for _ in range(90):
        x, y = rnd.randrange(256), rnd.randrange(512)
        d.ellipse([x, y, x + 3, y + 4], fill=(205, 222, 244, rnd.randrange(50, 130)))
    save(rain, TEX, 'rain')

    soft = Image.new('L', (128, 128), 0)
    soft.putdata([int(255 * max(0, 1 - math.hypot(x - 63.5, y - 63.5) / 63.5) ** 1.8) for y in range(128) for x in range(128)])
    white = Image.new('L', (128, 128), 255)
    save(Image.merge('RGBA', (white, white, white, soft)), TEX, 'soft')

    for name, seed, color, spread in (('stain', 7, (22, 16, 10), 1.0), ('damp', 19, (14, 20, 16), 1.2)):
        a = ImageChops.multiply(noise((256, 256), 22, seed), noise((256, 256), 6, seed + 1))
        mask = soft.resize((256, 256))
        a = ImageChops.multiply(a.point(lambda v: min(255, int(v * 2.6 * spread))), mask.point(lambda v: min(255, v * 2)))
        layer = Image.new('RGBA', (256, 256), color + (0,))
        layer.putalpha(a.point(lambda v: int(v * 0.8)))
        save(layer, TEX, name)

    crack = Image.new('RGBA', (256, 256), (0, 0, 0, 0))
    d = ImageDraw.Draw(crack)
    rnd = random.Random(2)

    def branch(x, y, angle, length, width):
        for _ in range(length):
            nx = x + math.cos(angle) * 6
            ny = y + math.sin(angle) * 6
            d.line([x, y, nx, ny], fill=(10, 8, 6, 190), width=width)
            x, y, angle = nx, ny, angle + rnd.uniform(-0.5, 0.5)
            if width > 1 and rnd.random() < 0.12:
                branch(x, y, angle + rnd.choice([-1, 1]), length // 3, width - 1)

    branch(128, 10, math.pi / 2, 36, 3)
    save(crack, TEX, 'crack')


def paper(w, h, seed, base=(214, 196, 158)):
    image = Image.new('RGB', (w, h), base)
    return grime(image, 0.5, seed).convert('RGBA')


def documents():
    serif = fetch(FONT_URL + 'OldStandard-Bold.ttf', 'OldStandard-Bold.ttf')
    rnd = random.Random(8)

    def scribble(d, x0, x1, y0, y1, step):
        for y in range(y0, y1, step):
            x = x0
            while x < x1 - 12:
                w = rnd.randrange(8, 34)
                d.line([x, y, min(x1, x + w), y + rnd.randrange(-1, 2)], fill=(54, 40, 30, 200), width=2)
                x += w + rnd.randrange(5, 10)

    letter = paper(256, 352, 40)
    d = ImageDraw.Draw(letter)
    scribble(d, 26, 232, 44, 300, 17)
    d.ellipse([160, 296, 206, 340], fill=(112, 38, 40, 235))
    save(letter, TEX, 'letter')

    news = paper(384, 512, 41, (200, 188, 162))
    d = ImageDraw.Draw(news)
    d.text((192, 34), 'THE LONDON HOUR', font=ImageFont.truetype(serif, 34), fill=(30, 24, 20), anchor='mm')
    d.line([16, 62, 368, 62], fill=(30, 24, 20), width=3)
    d.text((192, 92), 'THREE MORE VANISHED', font=ImageFont.truetype(serif, 25), fill=(30, 24, 20), anchor='mm')
    for column in (18, 139, 260):
        scribble(d, column, column + 108, 126, 494, 9)
    d.rectangle([139, 130, 247, 250], fill=(70, 62, 54))
    save(news, TEX, 'newspaper')

    def portrait(seed, back, coat, skin, w=384, h=512, child=False):
        image = gradient(w, h, back, tuple(v // 3 for v in back)).convert('RGBA')
        glow(image, w // 3, h // 4, w // 2, tuple(min(255, v + 50) for v in back), 120)
        d = ImageDraw.Draw(image)
        s = 0.8 if child else 1.0
        cx = w // 2
        d.ellipse([cx - 150 * s, h * 0.62, cx + 150 * s, h * 1.35], fill=coat + (255,))
        d.polygon([(cx - 26, h * 0.6), (cx + 26, h * 0.6), (cx, h * 0.8)], fill=(196, 184, 160, 255))
        d.ellipse([cx - 64 * s, h * 0.28, cx + 64 * s, h * 0.64], fill=skin + (255,))
        d.chord([cx - 74 * s, h * 0.24, cx + 74 * s, h * 0.5], 180, 360, fill=(34, 24, 18, 255))
        for side in (-1, 1):
            d.ellipse([cx + side * 24 - 8, h * 0.43, cx + side * 24 + 8, h * 0.455], fill=(40, 26, 20, 200))
        d.line([cx - 16, h * 0.56, cx + 16, h * 0.56], fill=(110, 60, 50, 200), width=3)
        image = image.filter(ImageFilter.GaussianBlur(2.2))
        return grime(image, 0.75, seed).convert('RGBA')

    save(portrait(50, (84, 66, 46), (22, 20, 24), (176, 138, 110)), TEX, 'portrait_a')
    save(portrait(51, (52, 66, 62), (58, 22, 28), (190, 156, 128)), TEX, 'portrait_b')
    girl = portrait(52, (120, 104, 82), (150, 132, 108), (188, 160, 130), child=True).convert('L')
    save(Image.merge('RGB', (girl, girl.point(lambda v: int(v * 0.9)), girl.point(lambda v: int(v * 0.72)))).convert('RGBA'), TEX, 'photo')

    land = gradient(512, 352, (46, 58, 74), (112, 96, 70)).convert('RGBA')
    glow(land, 380, 90, 60, (220, 210, 170), 150)
    roofs(land, 280, (30, 30, 34), 33, 0.06, (30, 70), (20, 120))
    save(grime(land.filter(ImageFilter.GaussianBlur(1.5)), 0.6, 53).convert('RGBA'), TEX, 'landscape')

    # Ковёр: бордовое поле, двойная кайма, медальон.
    rug, d, k = canvas(384, 640, (86, 30, 34, 255), 2)
    W, H = rug.size
    for inset, color, width in ((14, (176, 140, 82), 8), (34, (40, 28, 40), 22), (68, (176, 140, 82), 4)):
        d.rectangle([inset, inset, W - inset, H - inset], outline=color + (255,), width=width)
    for x in range(52, W - 40, 46):
        for y in (45, H - 45):
            d.regular_polygon((x, y, 13), 4, rotation=45, fill=(190, 160, 108, 255))
    for y in range(90, H - 80, 46):
        for x in (45, W - 45):
            d.regular_polygon((x, y, 13), 4, rotation=45, fill=(190, 160, 108, 255))
    for r, color in ((190, (54, 34, 48)), (150, (150, 112, 70)), (132, (96, 34, 38)), (70, (44, 40, 60)), (34, (176, 140, 82))):
        d.polygon([(W / 2, H / 2 - r * 1.5), (W / 2 + r, H / 2), (W / 2, H / 2 + r * 1.5), (W / 2 - r, H / 2)], fill=color + (255,))
    rug = rug.resize((384, 640), Image.LANCZOS)
    save(grime(rug, 0.8, 60).convert('RGBA'), TEX, 'rug')

    face, d, k = canvas(256, 256, (0, 0, 0, 0), 4)
    c = 512
    d.ellipse([8, 8, 1016, 1016], fill=(120, 96, 54, 255))
    d.ellipse([54, 54, 970, 970], fill=(219, 205, 170, 255))
    font = ImageFont.truetype(serif, 92)
    for i, numeral in enumerate(['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']):
        a = math.radians(i * 30 - 90)
        d.text((c + math.cos(a) * 350, c + math.sin(a) * 350), numeral, font=font, fill=(38, 28, 20, 255), anchor='mm')
    for i in range(60):
        a = math.radians(i * 6)
        d.line([c + math.cos(a) * 418, c + math.sin(a) * 418, c + math.cos(a) * 446, c + math.sin(a) * 446], fill=(38, 28, 20, 255), width=6)
    face = face.resize((256, 256), Image.LANCZOS)
    save(face, TEX, 'clockface')


# ---------- интерфейс ----------

GOLD = (190, 160, 105, 255)
GOLD_DIM = (126, 104, 68, 255)


def frame(w, h, top, bottom, line, inner, radius=7, studs=True):
    k = 4
    image = gradient(w * k, h * k, top[:3], bottom[:3]).convert('RGBA')
    alpha = Image.new('L', image.size, 0)
    ImageDraw.Draw(alpha).rounded_rectangle([0, 0, w * k - 1, h * k - 1], radius * k, fill=top[3])
    image.putalpha(alpha)
    d = ImageDraw.Draw(image)
    d.rounded_rectangle([k, k, w * k - k - 1, h * k - k - 1], radius * k, outline=line, width=int(1.4 * k))
    d.rounded_rectangle([4 * k, 4 * k, w * k - 4 * k - 1, h * k - 4 * k - 1], (radius - 3) * k, outline=inner, width=k // 2 + 1)
    for x in (7, w - 7) if studs else ():
        for y in (7, h - 7):
            d.regular_polygon((x * k, y * k, 2.6 * k), 4, rotation=0, fill=line)
    return image.resize((w, h), Image.LANCZOS)


def gear(size, teeth, color, hole=0.28):
    k = 4
    image = Image.new('RGBA', (size * k, size * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(image)
    c = size * k / 2
    points = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4)
        r = c * (0.97 if i % 4 in (1, 2) else 0.8)
        points.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(points, fill=color)
    d.ellipse([c - c * 0.6, c - c * 0.6, c + c * 0.6, c + c * 0.6], fill=(0, 0, 0, 0))
    for i in range(5):
        a = 2 * math.pi * i / 5
        d.line([c, c, c + math.cos(a) * c * 0.66, c + math.sin(a) * c * 0.66], fill=color, width=int(size * k * 0.055))
    d.ellipse([c - c * hole, c - c * hole, c + c * hole, c + c * hole], fill=color)
    d.ellipse([c - c * 0.1, c - c * 0.1, c + c * 0.1, c + c * 0.1], fill=(0, 0, 0, 0))
    return image.resize((size, size), Image.LANCZOS)


def icon(draw):
    k = 4
    image = Image.new('RGBA', (64 * k, 64 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(image)
    white = (255, 255, 255, 255)

    def line(*p, w=5):
        d.line([v * k for v in p], fill=white, width=w * k, joint='curve')

    def ring(x, y, r, w=5, a=0, b=360):
        d.arc([(x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k], a, b, fill=white, width=w * k)

    def poly(*p):
        d.polygon([v * k for v in p], fill=white)

    draw(line, ring, poly)
    return image.resize((64, 64), Image.LANCZOS)


def interface():
    os.makedirs(UI, exist_ok=True)
    save(frame(96, 96, (20, 24, 32, 214), (10, 12, 17, 232), GOLD_DIM, (126, 104, 68, 90)), UI, 'panel')
    save(frame(96, 96, (28, 30, 40, 250), (13, 14, 20, 252), GOLD, (126, 104, 68, 150), 9), UI, 'window')
    save(frame(96, 44, (66, 52, 34, 245), (34, 26, 18, 245), GOLD_DIM, (126, 104, 68, 80)), UI, 'button')
    save(frame(96, 44, (116, 90, 52, 255), (60, 44, 26, 255), (244, 214, 146, 255), (244, 214, 146, 150)), UI, 'button_hover')
    save(frame(96, 44, (38, 38, 42, 200), (24, 24, 28, 200), (86, 86, 90, 255), (86, 86, 90, 80)), UI, 'button_off')
    save(frame(40, 40, (222, 206, 166, 255), (168, 148, 108, 255), (86, 68, 40, 255), (110, 90, 54, 120), 6, False), UI, 'key')
    save(gear(128, 14, GOLD), UI, 'gear')

    k = 4
    dial = Image.new('RGBA', (256 * k, 256 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(dial)
    d.ellipse([4, 4, 1019, 1019], fill=(150, 122, 74, 255))
    d.ellipse([30, 30, 993, 993], fill=(58, 46, 30, 255))
    d.ellipse([46, 46, 977, 977], fill=(12, 17, 26, 242))
    d.ellipse([300, 300, 723, 723], outline=(126, 104, 68, 130), width=8)
    for i in range(12):
        a = math.radians(i * 30)
        d.line([512 + math.cos(a) * 268, 512 + math.sin(a) * 268, 512 + math.cos(a) * 300, 512 + math.sin(a) * 300], fill=GOLD, width=14)
    save(dial, UI, 'dial', (256, 256))

    drum = Image.new('RGBA', (160 * k, 160 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(drum)
    d.ellipse([4, 4, 635, 635], fill=(44, 47, 54, 245), outline=(150, 122, 74, 255), width=14)
    for i in range(6):
        a = math.radians(i * 60 - 90)
        x, y = 320 + math.cos(a) * 188, 320 + math.sin(a) * 188
        d.ellipse([x - 80, y - 80, x + 80, y + 80], fill=(8, 9, 12, 255), outline=(96, 100, 108, 255), width=8)
        b = math.radians(i * 60 - 60)
        x, y = 320 + math.cos(b) * 318, 320 + math.sin(b) * 318
        d.ellipse([x - 40, y - 40, x + 40, y + 40], fill=(0, 0, 0, 0))
    d.ellipse([282, 282, 358, 358], fill=(150, 122, 74, 255))
    save(drum, UI, 'drum', (160, 160))

    shell = Image.new('RGBA', (48 * k, 48 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(shell)
    d.ellipse([6, 6, 185, 185], fill=(196, 160, 90, 255))
    d.ellipse([26, 26, 165, 165], fill=(222, 190, 120, 255), outline=(120, 92, 46, 255), width=6)
    d.ellipse([68, 68, 123, 123], fill=(160, 128, 74, 255), outline=(110, 84, 42, 255), width=5)
    save(shell, UI, 'round', (48, 48))

    save(icon(lambda l, r, p: (r(32, 32, 7, 7), r(32, 32, 17, 4), r(32, 32, 27, 3, -60, 60), r(32, 32, 27, 3, 120, 240))), UI, 'ico_echo')
    save(icon(lambda l, r, p: (r(32, 32, 27, 4), l(24, 20, 24, 44, w=7), l(40, 20, 40, 44, w=7))), UI, 'ico_stop')
    save(icon(lambda l, r, p: (r(34, 33, 22, 6, 210, 520), p(2, 26, 22, 14, 22, 40), l(34, 20, 34, 34), l(34, 34, 44, 40))), UI, 'ico_rewind')
    save(icon(lambda l, r, p: (l(16, 8, 48, 8), l(16, 56, 48, 56), l(19, 10, 45, 54, w=4), l(45, 10, 19, 54, w=4), p(24, 52, 40, 52, 32, 40))), UI, 'ico_slow')
    save(gear(64, 10, (255, 255, 255, 255), 0.3), UI, 'ico_restore')
    save(icon(lambda l, r, p: (p(32, 4, 51, 38, 13, 38), r(32, 39, 18, 20, 0, 360), l(25, 40, 39, 40, w=3))), UI, 'ico_sacrifice')
    save(icon(lambda l, r, p: (p(34, 18, 48, 18, 60, 32, 48, 46, 34, 46), l(24, 20, 24, 44), l(14, 24, 14, 40, w=4), l(5, 27, 5, 37, w=3))), UI, 'ico_shot')

    vignette = Image.new('L', (256, 256), 0)
    vignette.putdata([int(255 * min(1, max(0, math.hypot((x - 127.5) / 127.5, (y - 127.5) / 127.5) - 0.55) / 0.75) ** 1.3) for y in range(256) for x in range(256)])
    white = Image.new('L', (256, 256), 255)
    save(Image.merge('RGBA', (white, white, white, vignette)), UI, 'vignette')
    wave = Image.new('L', (256, 256), 0)
    wave.putdata([int(255 * max(0, 1 - abs(math.hypot(x - 127.5, y - 127.5) - 112) / 14) ** 2) for y in range(256) for x in range(256)])
    save(Image.merge('RGBA', (white, white, white, wave)), UI, 'wave')

    rule = Image.new('RGBA', (512, 12), (0, 0, 0, 0))
    d = ImageDraw.Draw(rule)
    for x in range(512):
        a = int(255 * max(0, 1 - abs(x - 256) / 256) ** 0.8)
        d.point([(x, 5), (x, 6)], fill=GOLD[:3] + (a,))
    d.regular_polygon((256, 6, 5), 4, fill=GOLD)
    save(rule, UI, 'rule')


def fonts():
    os.makedirs(FONTS, exist_ok=True)
    for name in ('OldStandard-Regular.ttf', 'OldStandard-Bold.ttf', 'OFL.txt'):
        with open(fetch(FONT_URL + name, name), 'rb') as source, open(os.path.join(FONTS, name), 'wb') as target:
            target.write(source.read())


def licenses():
    lines = ['# Временные визуальные ресурсы', '',
             'Всё в этой папке временное: заменяется готовыми моделями и текстурами без изменения игровой логики.',
             'Пересоздаётся скриптом `tools/visuals/gen_assets.py`.', '',
             '## Материалы: ambientCG, лицензия CC0 1.0 (https://docs.ambientcg.com/license/)', '',
             '| Имя в игре | Набор |', '|---|---|']
    lines += [f'| {name} | https://ambientcg.com/a/{set_id} |' for name, (set_id, _) in SETS.items()]
    lines += ['', 'Обои дополнены нарисованным узором, на штукатурку и плитку наложена грязь.', '',
              '## Шрифт', 'Old Standard TT, SIL Open Font License 1.1 (текст в `Resources/Fonts/OFL.txt`), источник: https://github.com/google/fonts/tree/main/ofl/oldstandardtt', '',
              '## Нарисовано кодом', 'Виды из окон, силуэты города, дождь, пятна и трещины, письма, газета, картины, фотография, ковёр, циферблат и все элементы интерфейса.', '']
    with open(os.path.join(ROOT, 'LICENSES.md'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines))


if __name__ == '__main__':
    materials()
    scenery()
    documents()
    interface()
    fonts()
    licenses()
    print('готово')
