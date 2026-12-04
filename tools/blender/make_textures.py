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


def skin():
    # Звериная кожа (подушки лап, кожа под шерстью): сетка глубоких складок, мелкие морщинки поперёк и поры.
    crease = np.exp(-(noise(0.05) / 0.12) ** 2)
    fine = np.exp(-(noise(0.015, aniso=(1.0, 0.35)) / 0.16) ** 2)
    bumps = noise(0.012)  # бугорки, как на подушках лап
    pores = np.clip(noise(0.002) - 1.9, 0, None)
    blotch = noise(0.2)
    shade = 0.85 + 0.08 * blotch + 0.05 * bumps - 0.35 * crease - 0.14 * fine - 0.2 * pores
    return shade, bumps * 0.5 - crease * 2.0 - fine * 0.8 - pores * 1.2, 0.9


KINDS = {"Wood": wood, "Stone": stone, "Plaster": plaster, "Metal": metal, "Fabric": fabric, "Leather": leather,
         "Skin": skin}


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


main()
