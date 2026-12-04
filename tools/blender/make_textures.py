"""Рисует тайловые текстуры поверхностей для материалов URP: оттенок (серый, умножается на цвет материала) и карту нормалей.

Запуск (обычный Python с numpy и Pillow, Blender не нужен):
  python tools/blender/make_textures.py Game/Assets/Art/Textures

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


KINDS = {"Water": water, "Wood": wood, "Stone": stone, "Plaster": plaster, "Metal": metal, "Fabric": fabric, "Leather": leather}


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
    for name, fn in KINDS.items():
        shade, height, bump = fn()
        save(out, name, shade, height, bump)
        print("TEXTURE", name)
    fog_wall(out)


main()
