"""Рисует тайловые текстуры поверхностей для материалов URP: оттенок (серый, умножается на цвет материала) и карту нормалей.

Запуск (обычный Python с numpy и Pillow, Blender не нужен):
  python tools/blender/make_textures.py Game/Assets/Art/Textures [Skin ...]

Текстуры бесшовные: шум строится через БПФ, поэтому края сходятся сами. Какой материал какую текстуру получает,
решает collect_materials.py (по словам в имени), размер плитки в метрах — там же.
"""
import os
import sys

import numpy as np
from PIL import Image

N = 512
rng = np.random.default_rng(13)


def noise(scale, aniso=(1.0, 1.0), power=2.0):
    """Бесшовный шум: белый шум, отфильтрованный по частоте. scale — примерный размер пятен в долях текстуры."""
    fy = np.fft.fftfreq(N)[:, None] * aniso[1]
    fx = np.fft.fftfreq(N)[None, :] * aniso[0]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    amp = 1 / (1 + (f * N * scale) ** power)
    amp[0, 0] = 0
    w = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * amp).real
    return (w - w.mean()) / (w.std() + 1e-9)


def save(out, name, shade, height, bump):
    shade = np.clip(shade, 0, 1)
    Image.fromarray((shade * 255).astype(np.uint8), "L").convert("RGB").save(os.path.join(out, f"T_{name}.png"))
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * bump
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * bump
    n = np.stack([-gx, gy, np.ones_like(gx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8), "RGB").save(os.path.join(out, f"T_{name}_N.png"))


def wood():
    # Волокна вдоль V: шум, сильно вытянутый по одной оси, плюс полосы годичных колец, изогнутые шумом.
    fib = noise(0.01, aniso=(1.0, 0.03))
    warp = noise(0.15, aniso=(1.0, 0.2))
    y, x = np.mgrid[0:N, 0:N] / N
    rings = np.sin((x * 6 + warp * 0.35) * 2 * np.pi)
    rings = np.sign(rings) * np.abs(rings) ** 0.5
    shade = 0.86 + 0.06 * fib + 0.07 * rings + 0.03 * noise(0.2)
    return shade, fib * 0.5 + rings * 0.5, 0.35


def stone():
    big, mid, fine = noise(0.15), noise(0.03), noise(0.004)
    pits = (noise(0.01) > 2.6).astype(float)
    shade = 0.88 + 0.06 * big + 0.04 * mid + 0.025 * fine - 0.12 * pits
    return shade, big * 2 + mid - pits * 1.5, 0.35


def plaster():
    big, mid, fine = noise(0.25), noise(0.04), noise(0.003)
    stains = np.clip(noise(0.12) - 1.0, 0, None)
    shade = 0.9 + 0.04 * big + 0.03 * mid + 0.02 * fine - 0.08 * stains
    return shade, big + mid * 0.6 + fine * 0.15, 0.25


def metal():
    # Царапины-штрихи по одной оси и пятна потемнения.
    brush = noise(0.001, aniso=(1.0, 0.02))
    smudge = noise(0.12)
    shade = 0.93 + 0.025 * brush + 0.05 * smudge
    return shade, brush, 0.12


def fabric():
    y, x = np.mgrid[0:N, 0:N]
    weave = np.sin(x * 2 * np.pi / 8) * np.sin(y * 2 * np.pi / 8)
    shade = 0.92 + 0.04 * weave + 0.03 * noise(0.06) + 0.015 * noise(0.002)
    return shade, weave * 0.8 + noise(0.05) * 0.5, 0.3


def leather():
    grain = noise(0.006)
    cracks = -np.abs(noise(0.02)) * 0.5
    shade = 0.92 + 0.03 * grain + 0.04 * noise(0.1) + 0.03 * cracks
    return shade, noise(0.015) + cracks * 2, 0.3


def water():
    # Круги от капель дождя: затухающие волны вокруг случайных точек (расстояние с переносом через край, чтобы без швов).
    y, x = np.mgrid[0:N, 0:N] / N
    h = 0.15 * noise(0.05)
    for _ in range(26):
        cx, cy, R = rng.random(), rng.random(), rng.uniform(0.04, 0.16)
        dx = np.abs(x - cx); dx = np.minimum(dx, 1 - dx)
        dy = np.abs(y - cy); dy = np.minimum(dy, 1 - dy)
        d = np.sqrt(dx * dx + dy * dy)
        h += np.cos((d - R) * 2 * np.pi / 0.018) * np.exp(-((d - R) / 0.025) ** 2) * rng.uniform(0.4, 1.0)
    return np.ones((N, N)), h, 0.6


def cells(count, jitter_seed):
    """Бесшовная сетка Вороного: разница расстояний до двух ближайших точек (мала на границах ячеек)."""
    r = np.random.default_rng(jitter_seed)
    y, x = np.mgrid[0:N, 0:N] / N
    d1 = np.full((N, N), 9.0)
    d2 = np.full((N, N), 9.0)
    for cx, cy in r.random((count, 2)):
        dx = np.abs(x - cx); dx = np.minimum(dx, 1 - dx)
        dy = np.abs(y - cy); dy = np.minimum(dy, 1 - dy)
        d = np.sqrt(dx * dx + dy * dy)
        d2 = np.minimum(d2, np.maximum(d1, d))
        d1 = np.minimum(d1, d)
    return d2 - d1


def porcelain():
    # Старый фарфор манекена: мелкое кракелюре, редкие крупные трещины, грязь в пятнах и потёртости.
    warp = noise(0.05) * 0.004
    fine = cells(90, 7) + warp
    big = cells(14, 8) + warp * 2
    craze = np.exp(-(fine / 0.0025) ** 2) * np.clip(0.6 + 0.6 * noise(0.1), 0, 1)
    crack = np.exp(-(big / 0.0035) ** 2) * np.clip(0.3 + 0.8 * noise(0.15), 0, 1)
    grime = np.clip(noise(0.12) * 0.6 + noise(0.03) * 0.3, -1, 2)
    wear = np.clip(noise(0.02) - 1.4, 0, None)
    drips = np.clip(noise(0.006, aniso=(1.0, 0.06)) - 1.2, 0, None)  # потёки грязи сверху вниз
    shade = 0.86 + 0.09 * grime - 0.38 * craze - 0.65 * crack + 0.06 * wear - 0.22 * drips + 0.015 * noise(0.002)
    return shade, -craze * 0.8 - crack * 2.0 + 0.1 * noise(0.03), 0.4


def rag():
    # Грубая рваная ткань: толстое плетение, вертикальные потёки грязи, протёртости.
    y, x = np.mgrid[0:N, 0:N]
    weave = np.sin(x * 2 * np.pi / 5) * np.sin(y * 2 * np.pi / 5)
    streak = noise(0.004, aniso=(1.0, 0.05))
    stains = np.clip(noise(0.1) - 0.6, 0, None)
    worn = np.clip(noise(0.03) - 1.5, 0, None)
    shade = 0.82 + 0.06 * weave + 0.05 * streak - 0.12 * stains + 0.15 * worn + 0.03 * noise(0.002)
    return shade, weave * 0.8 + streak * 0.4 - worn, 0.35


def page():
    # Старая бумага: рукописные строки, жёлтые пятна по краям и сгибы.
    r = np.random.default_rng(21)
    y, x = np.mgrid[0:N, 0:N] / N
    ink = np.zeros((N, N))
    for row in np.arange(0.1, 0.92, 0.075):
        start, end = r.uniform(0.06, 0.14), r.uniform(0.6, 0.92)
        # Буквы: петли синусоидой с разной высотой, промежутки между словами.
        loops = np.sin(x * 2 * np.pi * 70 + r.uniform(0, 6)) * (0.008 + 0.004 * np.sin(x * 2 * np.pi * 23))
        base = row + 0.004 * np.sin(x * 2 * np.pi * r.uniform(1, 3)) + loops
        words = np.sin(x * 2 * np.pi * r.uniform(5, 8) + r.uniform(0, 6)) > -0.6
        stroke = np.exp(-((y - base) / 0.0028) ** 2)
        ink = np.maximum(ink, stroke * words * ((x > start) & (x < end)))
    stains = np.clip(noise(0.08) - 0.5, 0, None)
    fold = np.exp(-((x - 0.5) / 0.004) ** 2) * 0.5
    shade = 0.95 + 0.02 * noise(0.01) - 0.12 * stains - 0.6 * ink - 0.08 * fold
    return shade, noise(0.01) * 0.3 - fold, 0.2


KINDS = {"Water": water, "Wood": wood, "Stone": stone, "Plaster": plaster, "Metal": metal, "Fabric": fabric, "Leather": leather}
# Новые виды идут после тумана: так шум старых текстур не меняется.
def worn_leather():
    """Потёртая кожа пальто Первого Артура: пятна, зерно, поперечные складки и светлые затёртые места."""
    grain = noise(0.004)
    mottle = noise(0.12)
    folds = -np.exp(-(noise(0.25, aniso=(1.0, 0.22), power=4.0) / 0.5) ** 2)  # тёмные заломы поперёк
    creases = -np.abs(noise(0.01))
    scuff = np.clip(noise(0.06) - 1.1, 0, None)
    shade = 0.88 + 0.05 * mottle + 0.015 * grain + 0.07 * folds + 0.015 * creases + 0.14 * scuff
    return shade, grain * 0.3 + folds * 2 + creases * 0.4, 0.12


def aged_brass():
    """Старая латунь: штрихи, тёмная патина в углублениях, светлые натёртые места."""
    brush = noise(0.001, aniso=(1.0, 0.02))
    patina = np.clip(noise(0.06) - 0.5, 0, None)
    pits = (noise(0.006) > 2.4).astype(float)
    shade = 0.93 + 0.03 * brush - 0.08 * patina - 0.08 * pits + 0.03 * noise(0.2)
    return shade, brush * 0.5 - patina * 0.5 - pits, 0.06


def felt():
    fuzz = noise(0.0015)
    shade = 0.9 + 0.04 * fuzz + 0.05 * noise(0.1)
    return shade, fuzz, 0.15


def skin():
    # Звериная кожа (подушки лап, кожа под шерстью): сетка глубоких складок, мелкие морщинки поперёк и поры.
    crease = np.exp(-(noise(0.05) / 0.12) ** 2)
    fine = np.exp(-(noise(0.015, aniso=(1.0, 0.35)) / 0.16) ** 2)
    bumps = noise(0.012)  # бугорки, как на подушках лап
    pores = np.clip(noise(0.002) - 1.9, 0, None)
    blotch = noise(0.2)
    shade = 0.85 + 0.08 * blotch + 0.05 * bumps - 0.35 * crease - 0.14 * fine - 0.2 * pores
    return shade, bumps * 0.5 - crease * 2.0 - fine * 0.8 - pores * 1.2, 0.9


LATE = {"Porcelain": porcelain, "TornCloth": rag, "Page": page, "WornLeather": worn_leather, "AgedBrass": aged_brass, "Felt": felt,
        "Skin": skin}


def fog_wall(out):
    """Туман для карточек: белый, прозрачность густая внизу и тает к верху, по ширине клочьями."""
    y = np.linspace(0, 1, N)[:, None]                # строки PIL идут сверху вниз: 0 вверху, 1 внизу
    fade = y ** 2.2                                  # густо внизу, тает к верху
    wisps = np.clip(0.75 + 0.35 * noise(0.08, aniso=(1.0, 0.25)) + 0.2 * noise(0.03, aniso=(1.0, 0.5)), 0, 1)
    top = np.clip(y / 0.05, 0, 1)                    # ровно ноль у верхнего края, чтобы при повторе не было шва
    a = fade * wisps * top
    rgba = np.dstack([np.ones((N, N, 3)) * 255, np.clip(a, 0, 1) * 255]).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(out, "T_FogWall.png"))
    flat = np.zeros((N, N, 3), np.uint8); flat[..., 0] = 128; flat[..., 1] = 128; flat[..., 2] = 255
    Image.fromarray(flat, "RGB").save(os.path.join(out, "T_FogWall_N.png"))
    print("TEXTURE FogWall")


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    only = sys.argv[2:]  # можно перерисовать только нужные: make_textures.py <папка> Skin
    for name, fn in KINDS.items():
        if only and name not in only:
            continue
        shade, height, bump = fn()
        save(out, name, shade, height, bump)
        print("TEXTURE", name)
    fog_wall(out)
    for name, fn in LATE.items():
        shade, height, bump = fn()
        save(out, name, shade, height, bump)
        print("TEXTURE", name)


main()
