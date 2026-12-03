"""Строит персонажа Reginald Vanderbilt со скелетом по концепт-листу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python reginald_character.py -- <папка FBX> [<папка превью и .blend>]

Blender: персонаж смотрит в -Y, левая рука в +X. В Unity: вперёд +Z, начало координат между ступнями.
Поза T, кости названы по схеме Unity Humanoid.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

V = Vector


def clamp(v, a=0.0, b=1.0):
    return max(a, min(b, v))


def lerp_table(table, key):
    """table: строки (ключ, значения...) по возрастанию ключа; линейная интерполяция."""
    if key <= table[0][0]:
        return table[0][1:]
    for a, b in zip(table, table[1:]):
        if key <= b[0]:
            t = (key - a[0]) / (b[0] - a[0])
            return tuple(x + (y - x) * t for x, y in zip(a[1:], b[1:]))
    return table[-1][1:]


# ---------- материалы ----------
MATS = {}


def material(name, color, metal=0.0, rough=0.6):
    m = bpy.data.materials.new("Reginald_" + name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if name in ("Hat", "Coat", "Trousers"):
        b.inputs["Specular IOR Level"].default_value = 0.2
    m.diffuse_color = (*color, 1)
    m.metallic, m.roughness = metal, rough
    MATS[name] = m
    return m


def materials():
    for args in (("Skin", (0.50, 0.29, 0.19), 0, 0.55), ("Lips", (0.30, 0.12, 0.095), 0, 0.5),
                 ("Hair", (0.022, 0.011, 0.006), 0, 0.5), ("Coat", (0.011, 0.013, 0.012), 0, 0.72),
                 ("Velvet", (0.038, 0.006, 0.012), 0, 0.9), ("Vest", (0.030, 0.019, 0.016), 0, 0.6),
                 ("Brocade", (0.115, 0.072, 0.032), 0.35, 0.5), ("Trousers", (0.019, 0.014, 0.011), 0, 0.75),
                 ("Shirt", (0.72, 0.70, 0.66), 0, 0.65), ("Cravat", (0.038, 0.016, 0.050), 0.15, 0.42),
                 ("Gold", (0.62, 0.40, 0.12), 1, 0.32), ("Silver", (0.55, 0.54, 0.52), 1, 0.28),
                 ("Glove", (0.006, 0.006, 0.007), 0.1, 0.34), ("Shoe", (0.004, 0.004, 0.005), 0.2, 0.16),
                 ("Spat", (0.15, 0.14, 0.135), 0, 0.6), ("Hat", (0.007, 0.007, 0.008), 0.0, 0.58),
                 ("HatBand", (0.030, 0.014, 0.028), 0, 0.5), ("EyeWhite", (0.55, 0.52, 0.49), 0, 0.3),
                 ("Iris", (0.055, 0.075, 0.060), 0, 0.2), ("Wood", (0.040, 0.009, 0.006), 0, 0.25)):
        material(*args)


# ---------- веса костей ----------
def ramp(table, v):
    """table: (позиция, кость) по возрастанию; между соседями веса смешиваются."""
    if v <= table[0][0]:
        return {table[0][1]: 1.0}
    for (a, bone_a), (b, bone_b) in zip(table, table[1:]):
        if v <= b:
            t = (v - a) / (b - a)
            if bone_a == bone_b:
                return {bone_a: 1.0}
            return {bone_a: 1 - t, bone_b: t}
    return {table[-1][1]: 1.0}


def side_name(x):
    return "Left" if x >= 0 else "Right"


def torso_w(co):
    w = ramp([(1.04, "Hips"), (1.15, "Spine"), (1.22, "Spine"), (1.31, "Chest"), (1.37, "Chest"),
              (1.46, "UpperChest")], co.z)
    arm = clamp((abs(co.x) - 0.12) / 0.09, 0, 0.7) * clamp((co.z - 1.36) / 0.1)
    if arm > 0:
        w = {k: v * (1 - arm) for k, v in w.items()}
        w[side_name(co.x) + "Shoulder"] = arm
    return w


def arm_w(co):
    s = side_name(co.x)
    return ramp([(0.13, "UpperChest"), (0.17, s + "Shoulder"), (0.25, s + "UpperArm"), (0.43, s + "UpperArm"),
                 (0.51, s + "LowerArm"), (0.70, s + "LowerArm"), (0.755, s + "Hand")], abs(co.x))


def leg_w(co):
    s = side_name(co.x)
    return ramp([(0.065, s + "Foot"), (0.13, s + "LowerLeg"), (0.47, s + "LowerLeg"), (0.59, s + "UpperLeg"),
                 (0.86, s + "UpperLeg"), (1.02, "Hips")], co.z)


def pelvis_w(co):
    leg = clamp((1.00 - co.z) / 0.12, 0, 0.6) * clamp(abs(co.x) / 0.07)
    return {"Hips": 1 - leg, side_name(co.x) + "UpperLeg": leg}


def tail_w(co):
    leg = clamp((1.02 - co.z) / 0.35, 0, 0.55)
    both = clamp(0.5 + co.x / 0.16)
    return {"Hips": 1 - leg, "LeftUpperLeg": leg * both, "RightUpperLeg": leg * (1 - both)}


def shoe_w(co):
    s = side_name(co.x)
    return ramp([(-0.115, s + "Toes"), (-0.075, s + "Foot")], co.y)


def rigid(bone):
    return lambda co: {bone: 1.0}


HEAD = rigid("Head")


# ---------- геометрия ----------
PARTS, HAT = [], []


def make(name, verts, faces, mat, weights, target=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(MATS[mat])
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    groups = {}
    for v in me.vertices:
        for bone, w in weights(v.co).items():
            if w > 0.001:
                if bone not in groups:
                    groups[bone] = o.vertex_groups.new(name=bone)
                groups[bone].add([v.index], w, "REPLACE")
    for p in me.polygons:
        p.use_smooth = True
    (PARTS if target is None else target).append(o)
    return o


def loft(name, rings, mat, weights, caps=True, closed=True, target=None):
    n = len(rings[0])
    verts = [v for ring in rings for v in ring]
    faces = []
    for r in range(len(rings) - 1):
        for i in range(n if closed else n - 1):
            a, b = r * n + i, r * n + (i + 1) % n
            faces.append((a, b, b + n, a + n))
    if caps and closed:
        faces.append(tuple(range(n))[::-1])
        faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    return make(name, verts, faces, mat, weights, target)


def ellipse(center, u, v, n=24, power=2.0):
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        out.append(center + u * math.copysign(abs(c) ** (2 / power), c) + v * math.copysign(abs(s) ** (2 / power), s))
    return out


def spline(points, steps=5):
    pts = [V(p) for p in points]
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for s in range(steps):
            t = s / steps
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-1])
    return out


def tube(name, points, radii, mat, weights, sides=8, flat=1.0, smooth=5, target=None):
    """Валик переменной толщины вдоль сплайна."""
    path = spline(points, smooth) if smooth else [V(p) for p in points]
    table = [(i / (len(radii) - 1), r) for i, r in enumerate(radii)] if len(radii) > 1 else [(0, radii[0])]
    rings, normal = [], None
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if normal is None:
            normal = t.orthogonal().normalized()
        normal = (normal - t * normal.dot(t)).normalized()
        r = lerp_table(table, i / (len(path) - 1))[0]
        rings.append(ellipse(p, normal * r, t.cross(normal) * r * flat, sides))
    return loft(name, rings, mat, weights, target=target)


def ball(name, center, radii, mat, weights, n=16, m=10, target=None):
    rings = []
    for j in range(m + 1):
        a = -math.pi / 2 + math.pi * (0.03 + 0.94 * j / m)
        rings.append(ellipse(center + V((0, 0, radii[2] * math.sin(a))), V((radii[0] * math.cos(a), 0, 0)),
                             V((0, radii[1] * math.cos(a), 0)), n))
    return loft(name, rings, mat, weights, target=target)


# ---------- торс и одежда ----------
#        z      полуширина  вперёд  назад
TORSO = [(1.025, 0.140, 0.097, 0.108), (1.08, 0.133, 0.093, 0.098), (1.14, 0.126, 0.089, 0.089),
         (1.22, 0.137, 0.097, 0.095), (1.32, 0.161, 0.112, 0.108), (1.42, 0.181, 0.117, 0.112),
         (1.49, 0.190, 0.103, 0.106), (1.535, 0.172, 0.084, 0.093), (1.57, 0.112, 0.068, 0.078),
         (1.595, 0.062, 0.052, 0.058)]
POWER = 2.4


def torso_point(x, z, off, back=False):
    w, front, rear = lerp_table(TORSO, z)
    k = clamp(abs(x) / (w * 0.995))
    y = (1 - k ** POWER) ** (1 / POWER)
    return V((x, (rear * y + off) if back else -(front * y + off), z))


def patch(name, z0, z1, left, right, off, mat, rows=28, cols=8, weights=torso_w):
    """Накладка на перед торса между границами left(z) и right(z)."""
    rings = []
    for r in range(rows + 1):
        z = z0 + (z1 - z0) * r / rows
        a, b = left(z), right(z)
        rings.append([torso_point(a + (b - a) * c / cols, z, off) for c in range(cols + 1)])
    return loft(name, rings, mat, weights, closed=False)


def line_on_torso(name, xz, off, radius, mat, back=False, flat=1.0):
    pts = [torso_point(p.x, p.y, off, back) for p in spline([V((x, z, 0)) for x, z in xz], 4 if len(xz) > 8 else 6)]
    return tube(name, pts, [radius], mat, torso_w, 5, flat, 0)


def torso():
    rings = []
    zs = [1.025 + (1.595 - 1.025) * i / 34 for i in range(35)]
    for z in zs:
        w, front, rear = lerp_table(TORSO, z)
        ring = ellipse(V((0, 0, z)), V((w, 0, 0)), V((0, 1, 0)), 48, POWER)
        for p in ring:
            p.y *= rear if p.y > 0 else front
        rings.append(ring)
    loft("coat_body", rings, "Coat", torso_w)

    opening = [(1.03, 0.082), (1.15, 0.062), (1.24, 0.058), (1.36, 0.075), (1.47, 0.076), (1.55, 0.056),
               (1.592, 0.044)]
    edge = lambda z: lerp_table(opening, z)[0]
    patch("shirt", 1.36, 1.593, lambda z: -edge(z), edge, 0.0035, "Shirt")
    for s in (1, -1):
        v_line = lambda z: max(0.0005, (z - 1.385) * 0.30)
        a = lambda z, s=s: s * v_line(z)
        b = lambda z, s=s: s * max(edge(z), v_line(z) + 0.004)
        patch("vest", 1.035, 1.56, a, b, 0.0065, "Vest")
        line_on_torso("vest_edge", [(s * v_line(z), z) for z in (1.39, 1.45, 1.50, 1.555)], 0.0085, 0.0022, "Brocade")
        # лацканы и бархатный воротник
        lapel = [(1.20, 0.002), (1.30, 0.026), (1.40, 0.052), (1.465, 0.062), (1.478, 0.030), (1.49, 0.034)]
        patch("lapel", 1.20, 1.49, lambda z, s=s: s * (edge(z) - 0.003),
              lambda z, s=s: s * (edge(z) + lerp_table(lapel, z)[0]), 0.013, "Coat", 40, 6)
        line_on_torso("lapel_edge", [(s * (edge(z) + lerp_table(lapel, z)[0]), z)
                                     for z in (1.20, 1.27, 1.34, 1.40, 1.463)], 0.0135, 0.0022, "Coat")
        collar = [(1.488, 0.056), (1.52, 0.052), (1.56, 0.036), (1.595, 0.016)]
        patch("collar", 1.488, 1.595, lambda z, s=s: s * (edge(z) - 0.002),
              lambda z, s=s: s * (edge(z) + lerp_table(collar, z)[0]), 0.015, "Velvet", 16, 5)
        line_on_torso("coat_edge", [(s * edge(z), z) for z in (1.028, 1.09, 1.15, 1.20)], 0.011, 0.003, "Coat")
    # ворот сзади
    rings = []
    for z, r in ((1.565, 0.080), (1.61, 0.067), (1.640, 0.064)):
        rings.append([V((r * math.sin(a), 0.004 - r * math.cos(a), z + 0.012 * math.cos(a)))
                      for a in [math.radians(75 + 210 * i / 24) for i in range(25)]])
    loft("collar_back", rings, "Velvet", torso_w, closed=False)

    # узор жилета, пуговицы, цепочка часов
    random.seed(7)
    for z in [1.07 + 0.043 * i for i in range(8)]:
        for s in (1, -1):
            cx = s * (0.025 + random.uniform(0, 0.022))
            if abs(cx) < (z - 1.385) * 0.30 + 0.012:
                continue
            curl = []
            for i in range(10):
                t = i / 9
                a = t * 3.6 * math.pi * s + random.uniform(-0.1, 0.1)
                r = 0.014 * (1 - 0.8 * t)
                curl.append((cx + r * math.cos(a), z + r * math.sin(a)))
            line_on_torso("brocade", curl, 0.0068, 0.0011, "Brocade", flat=0.6)
    for z in (1.075, 1.13, 1.185, 1.24, 1.295, 1.35):
        p = torso_point(0.006, z, 0.010)
        ball("button", p, (0.0065, 0.004, 0.0065), "Gold", torso_w, 10, 6)
    for xz in ([(0.006, 1.24), (-0.022, 1.19), (-0.052, 1.178), (-0.074, 1.20)],
               [(0.006, 1.24), (0.024, 1.185), (0.050, 1.176), (0.070, 1.205)],
               [(0.006, 1.24), (-0.012, 1.158), (-0.046, 1.135), (-0.070, 1.15)]):
        line_on_torso("chain", xz, 0.016, 0.0019, "Gold")
    # платок в нагрудном кармане
    for x, h in ((0.122, 0.026), (0.137, 0.034), (0.150, 0.022)):
        base = torso_point(x, 1.405, 0.012)
        tube("pocket_square", [base, torso_point(x + 0.004, 1.405 + h, 0.016)], [0.011, 0.001], "Shirt",
             torso_w, 6, 0.3)
    line_on_torso("pocket", [(0.108, 1.403), (0.162, 1.409)], 0.012, 0.0028, "Coat")
    for x in (-0.045, 0.045):
        ball("back_button", torso_point(x, 1.10, 0.004, True), (0.011, 0.006, 0.011), "Coat", torso_w, 10, 6)


def pelvis():
    table = [(0.875, 0.075, 0.062, 0.070), (0.92, 0.135, 0.082, 0.100), (0.98, 0.143, 0.090, 0.108),
             (1.04, 0.134, 0.091, 0.100)]
    rings = []
    for i in range(13):
        z = 0.875 + 0.165 * i / 12
        w, front, rear = lerp_table(table, z)
        ring = ellipse(V((0, 0, z)), V((w, 0, 0)), V((0, 1, 0)), 40, 2.3)
        for p in ring:
            p.y *= rear if p.y > 0 else front
        rings.append(ring)
    loft("pelvis", rings, "Trousers", pelvis_w)


def tails():
    """Фалды фрака: сзади и по бокам, с разрезом по центру спины."""
    table = [(0.60, 0.150, 0.150), (0.75, 0.166, 0.146), (0.90, 0.168, 0.132), (1.00, 0.157, 0.119),
             (1.075, 0.139, 0.104)]
    for s in (1, -1):
        rows, cols = 24, 18
        rings = []
        for r in range(rows + 1):
            t = r / rows
            z = 1.075 - 0.475 * t
            w, d = lerp_table(table, z)
            start = 50 + 85 * t ** 1.25
            end = 181.5 - 7 * t
            ring = []
            for c in range(cols + 1):
                a = math.radians(start + (end - start) * c / cols)
                fold = 1 + 0.035 * t * math.sin(c / cols * math.pi * 4)
                cs, sn = math.cos(a), math.sin(a)
                ring.append(V((s * w * fold * abs(sn) ** (2 / 2.3), -d * fold * math.copysign(abs(cs) ** (2 / 2.3), cs), z)))
            rings.append(ring)
        o = loft("tail", rings, "Coat", tail_w, closed=False)
        mod = o.modifiers.new("thick", "SOLIDIFY")
        mod.thickness, mod.offset = 0.007, 0
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=mod.name)


def legs():
    #       z     x центра  ширина  глубина  y
    table = [(0.108, 0.096, 0.054, 0.065, 0.000), (0.16, 0.095, 0.049, 0.055, 0.004),
             (0.30, 0.094, 0.052, 0.055, 0.004), (0.50, 0.093, 0.054, 0.058, -0.006),
             (0.56, 0.092, 0.056, 0.060, -0.006), (0.75, 0.087, 0.069, 0.075, 0.0),
             (0.90, 0.080, 0.080, 0.090, 0.004), (0.99, 0.068, 0.070, 0.092, 0.004)]
    for s in (1, -1):
        rings = []
        for i in range(33):
            z = 0.108 + 0.882 * i / 32
            x, w, d, y = lerp_table(table, z)
            ring = ellipse(V((s * x, y, z)), V((w, 0, 0)), V((0, d, 0)), 22)
            rings.append(ring)
        loft("leg", rings, "Trousers", leg_w)
        # стрелка на брюках
        crease = []
        for z in (0.14, 0.30, 0.50, 0.56, 0.75, 0.88):
            x, w, d, y = lerp_table(table, z)
            crease.append((s * x, y - d - 0.0005, z))
        tube("crease", crease, [0.0016], "Trousers", leg_w, 6)
        # туфля
        shoe = [(-0.192, 0.010, 0.022), (-0.178, 0.028, 0.036), (-0.145, 0.043, 0.047), (-0.10, 0.048, 0.057),
                (-0.05, 0.045, 0.074), (0.0, 0.045, 0.100), (0.045, 0.043, 0.092), (0.068, 0.030, 0.070)]
        rings, sole = [], []
        for i in range(31):
            y = -0.192 + 0.26 * i / 30
            w, h = lerp_table(shoe, y)
            rings.append(ellipse(V((s * 0.097, y, h / 2 + 0.004)), V((w, 0, 0)), V((0, 0, h / 2)), 24, 2.4))
            sole.append(ellipse(V((s * 0.097, y, 0.007)), V((w * 1.05, 0, 0)), V((0, 0, 0.007)), 24, 4))
        loft("shoe", rings, "Shoe", shoe_w)
        loft("sole", sole, "Shoe", shoe_w)
        rings = [ellipse(V((s * 0.097, y, z)), V((w, 0, 0)), V((0, d, 0)), 24) for z, w, d, y in
                 ((0.052, 0.049, 0.062, -0.012), (0.085, 0.0485, 0.056, -0.002), (0.120, 0.0475, 0.0525, 0.006))]
        loft("spat", rings, "Spat", rigid(side_name(s) + "Foot"), caps=False)
        for z in (0.064, 0.080, 0.096):
            ball("spat_button", V((s * 0.143, 0.0, z)), (0.004, 0.005, 0.005), "Shoe", rigid(side_name(s) + "Foot"), 8, 5)


def arms():
    #       |x|    по высоте  по глубине  центр z
    table = [(0.115, 0.066, 0.058, 1.462), (0.17, 0.058, 0.062, 1.475), (0.23, 0.052, 0.055, 1.495),
             (0.34, 0.047, 0.049, 1.500), (0.47, 0.041, 0.042, 1.500), (0.56, 0.042, 0.043, 1.500),
             (0.715, 0.033, 0.035, 1.500)]
    for s in (1, -1):
        hand = side_name(s) + "Hand"
        rings = []
        for i in range(31):
            x = 0.115 + 0.60 * i / 30
            rz, ry, z = lerp_table(table, x)
            y = 0.008 * math.exp(-((x - 0.47) / 0.1) ** 2)
            rings.append(ellipse(V((s * x, y, z)), V((0, ry, 0)), V((0, 0, rz)), 20))
        loft("sleeve", rings, "Coat", arm_w)

        def band(name, x0, x1, r0, r1, mat):
            loft(name, [ellipse(V((s * x, 0, 1.5)), V((0, r, 0)), V((0, 0, r * 0.92)), 24)
                        for x, r in ((x0, r0), (x1, r1))], mat, arm_w)

        band("cuff", 0.69, 0.718, 0.037, 0.037, "Coat")
        band("shirt_cuff", 0.712, 0.732, 0.030, 0.030, "Shirt")
        band("glove_cuff", 0.728, 0.752, 0.029, 0.027, "Glove")
        for x, y in ((0.675, -0.035), (0.694, -0.036)):
            ball("cuff_button", V((s * x, y, 1.50)), (0.005, 0.004, 0.005), "Gold", arm_w, 8, 5)
        palm = [(0.745, 0.026, 0.020), (0.775, 0.040, 0.019), (0.815, 0.043, 0.015), (0.832, 0.040, 0.012)]
        loft("palm", [ellipse(V((s * x, -0.002, 1.498)), V((0, w, 0)), V((0, 0, h)), 20, 2.6) for x, w, h in palm],
             "Glove", rigid(hand))
        for y, length in ((-0.031, 0.078), (-0.0105, 0.090), (0.0105, 0.084), (0.030, 0.064)):
            tube("finger", [(s * 0.820, y, 1.499), (s * (0.825 + length * 0.5), y * 1.04, 1.495),
                            (s * (0.825 + length), y * 1.08, 1.482)], [0.0112, 0.0102, 0.0085], "Glove", rigid(hand), 10)
            ball("tip", V((s * (0.825 + length), y * 1.08, 1.482)), (0.0086, 0.0086, 0.0086), "Glove", rigid(hand), 10, 6)
        tube("thumb", [(s * 0.762, -0.026, 1.494), (s * 0.795, -0.052, 1.488), (s * 0.832, -0.064, 1.482)],
             [0.017, 0.0125, 0.009], "Glove", rigid(hand), 10)
        ball("thumb_tip", V((s * 0.832, -0.064, 1.482)), (0.009, 0.009, 0.009), "Glove", rigid(hand), 10, 6)


# ---------- голова ----------
#       z     полуширина   перед     зад
SKULL = [(1.662, 0.017, -0.072, -0.040), (1.668, 0.030, -0.083, -0.022), (1.682, 0.046, -0.086, 0.012),
         (1.700, 0.055, -0.084, 0.040), (1.718, 0.061, -0.083, 0.056), (1.740, 0.067, -0.086, 0.072),
         (1.765, 0.071, -0.083, 0.083), (1.788, 0.073, -0.090, 0.089), (1.812, 0.073, -0.087, 0.091),
         (1.840, 0.070, -0.080, 0.088), (1.864, 0.061, -0.065, 0.075), (1.883, 0.044, -0.043, 0.054),
         (1.895, 0.016, -0.012, 0.022)]


def skull_point(a, z, grow=0.0):
    """a = 0 лицо, 90 градусов левый бок (+X), 180 затылок."""
    w, front, back = lerp_table(SKULL, z)
    mid, half = (front + back) / 2, (back - front) / 2
    c, s = math.cos(a), math.sin(a)
    w *= 1.04
    x = (w + grow) * math.copysign(abs(s) ** (2 / 2.3), s)
    y = mid - (half + grow) * math.copysign(abs(c) ** (2 / 2.3), c)
    if c > 0:  # глазницы и щёки
        eye = math.exp(-((abs(x) - 0.029) / 0.015) ** 2 - ((z - 1.766) / 0.010) ** 2)
        cheek = math.exp(-((abs(x) - 0.040) / 0.016) ** 2 - ((z - 1.712) / 0.016) ** 2)
        y += 0.011 * eye + 0.004 * cheek
    return V((x, y, z))


def face_y(x, z):
    w = lerp_table(SKULL, z)[0]
    k = clamp(abs(x) / w, 0, 0.999)
    a = math.asin(k ** (2.3 / 2))
    return skull_point(math.copysign(a, x), z).y


def head():
    zs = [1.662 + (1.895 - 1.662) * i / 40 for i in range(41)]
    loft("skull", [[skull_point(2 * math.pi * i / 48, z) for i in range(48)] for z in zs], "Skin", HEAD)
    neck = [(1.555, 0.056), (1.60, 0.051), (1.65, 0.050), (1.70, 0.050)]
    loft("neck", [ellipse(V((0, 0.008, z)), V((r, 0, 0)), V((0, r, 0)), 28) for z, r in neck], "Skin",
         lambda co: ramp([(1.575, "UpperChest"), (1.61, "Neck"), (1.65, "Neck"), (1.69, "Head")], co.z))
    # нос
    nose = [(1.7235, 0.0070, 0.004), (1.7285, 0.0135, 0.0155), (1.736, 0.0120, 0.0190), (1.748, 0.0078, 0.0135),
            (1.764, 0.0058, 0.0085), (1.780, 0.0065, 0.0040), (1.792, 0.0050, 0.0005)]
    rings = []
    for z, w, out in nose:
        base = face_y(0, z)
        rings.append([V((x, y, z)) for x, y in ((-w * 1.25, base + 0.006), (-w, base - out * 0.45),
                                                 (-w * 0.45, base - out), (w * 0.45, base - out),
                                                 (w, base - out * 0.45), (w * 1.25, base + 0.006))])
    loft("nose", rings, "Skin", HEAD)
    for s in (1, -1):
        ball("nostril", V((s * 0.0095, face_y(0, 1.73) - 0.0075, 1.7295)), (0.0062, 0.0068, 0.0050), "Skin", HEAD, 10, 6)
        ex, ez = s * 0.029, 1.766
        ey = face_y(ex, ez) + 0.0035
        ball("eye", V((ex, ey, ez)), (0.0118, 0.0075, 0.0056), "EyeWhite", HEAD, 20, 10)
        ball("iris", V((ex - s * 0.0008, ey - 0.0064, ez - 0.0002)), (0.0043, 0.0018, 0.0047), "Iris", HEAD, 14, 8)
        ball("pupil", V((ex - s * 0.0008, ey - 0.0079, ez - 0.0002)), (0.0019, 0.0008, 0.0021), "Shoe", HEAD, 10, 6)
        lid = [(ex - s * 0.0135, ey - 0.001, ez - 0.0008), (ex - s * 0.004, ey - 0.0085, ez + 0.0046),
               (ex + s * 0.006, ey - 0.0080, ez + 0.0043), (ex + s * 0.0138, ey - 0.001, ez + 0.0012)]
        tube("lid_up", lid, [0.0009, 0.0024, 0.0023, 0.0011], "Skin", HEAD)
        tube("lash", [(x, y - 0.0012, z - 0.0016) for x, y, z in lid], [0.0003, 0.0010, 0.0010, 0.0004], "Hair", HEAD, 6)
        tube("lid_low", [(ex - s * 0.012, ey - 0.002, ez - 0.001), (ex, ey - 0.0072, ez - 0.0054),
                         (ex + s * 0.012, ey - 0.002, ez)], [0.0006, 0.0014, 0.0006], "Skin", HEAD, 6)
        brow = [(s * 0.0115, 1.7765), (s * 0.026, 1.7825), (s * 0.042, 1.7835), (s * 0.055, 1.7785)]
        tube("brow", [(x, face_y(x, z) - 0.0042, z) for x, z in brow], [0.0030, 0.0036, 0.0028, 0.0007], "Hair",
             HEAD, 8, 0.6)
        # усы с подкрученными кончиками
        for dz, r in ((0.0, 0.0056), (-0.0022, 0.0040)):
            tube("mustache", [(s * 0.001, face_y(0, 1.715) - 0.0075, 1.7165 + dz),
                              (s * 0.016, face_y(0.016, 1.711) - 0.0072, 1.7105 + dz),
                              (s * 0.032, face_y(0.032, 1.708) - 0.0058, 1.7075 + dz * 0.5),
                              (s * 0.047, face_y(0.047, 1.710) - 0.0062, 1.7095),
                              (s * 0.057, face_y(0.050, 1.716) - 0.0082, 1.7175),
                              (s * 0.056, face_y(0.050, 1.722) - 0.0085, 1.7230)],
                 [r * 0.8, r, r * 0.75, r * 0.42, r * 0.2, 0.0004], "Hair", HEAD, 8, 0.75)
        # бакенбарды
        for angle, z0, z1 in ((83, 1.796, 1.722), (77, 1.790, 1.714), (71, 1.770, 1.708), (66, 1.748, 1.704)):
            pts = [skull_point(s * math.radians(angle - 5 * t), z0 + (z1 - z0) * t, 0.0016)
                   for t in (0, 0.33, 0.66, 1)]
            tube("sideburn", pts, [0.0075, 0.0078, 0.0064, 0.0010], "Hair", HEAD, 8, 0.28)
        # уши
        ear = [(s * 0.0715, 0.016, 1.772), (s * 0.0815, 0.024, 1.776), (s * 0.0845, 0.030, 1.760),
               (s * 0.0790, 0.020, 1.738), (s * 0.0710, 0.008, 1.734)]
        tube("ear", ear, [0.004, 0.006, 0.006, 0.005, 0.003], "Skin", HEAD, 8, 0.7)
        ball("ear_in", V((s * 0.0730, 0.016, 1.755)), (0.0055, 0.012, 0.018), "Skin", HEAD, 12, 8)
    # губы и эспаньолка
    for z, r, drop in ((1.7005, 0.0030, 0.0), (1.6948, 0.0036, 0.0008)):
        xs = (-0.022, -0.011, 0.0, 0.011, 0.022)
        tube("lip", [(x, face_y(x, z) - 0.0008 + abs(x) * 0.02, z - (0.001 if x == 0 else 0) + drop) for x in xs],
             [0.0007, r, r * 0.85, r, 0.0007], "Lips", HEAD, 8, 0.8)
    tube("mouth", [(x, face_y(x, 1.698) - 0.0030, 1.6978) for x in (-0.021, 0.0, 0.021)], [0.0003, 0.0007, 0.0003],
         "Hair", HEAD, 6)
    for x, z1 in ((-0.005, 1.668), (0.0, 1.662), (0.005, 1.668)):
        tube("goatee", [(x * 0.5, face_y(0, 1.689) - 0.0012, 1.689), (x, face_y(x, 1.678) - 0.0028, 1.678),
                        (x, face_y(x, z1 + 0.004) - 0.0015, z1)], [0.0030, 0.0042, 0.0006], "Hair", HEAD, 6, 0.6)


def hair():
    # основа: затылок, виски и макушка
    def lowest(a):
        deg = abs(math.degrees(a))
        return lerp_table([(0, 1.842), (40, 1.838), (62, 1.806), (80, 1.790), (100, 1.768), (115, 1.700),
                           (180, 1.682)], deg)[0]

    n, rows = 48, 16
    rings = []
    for r in range(rows + 1):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            a = a - 2 * math.pi if a > math.pi else a
            z = lowest(a) + (1.8955 - lowest(a)) * r / rows
            grow = 0.0075 * clamp(r / 3 + 0.25) + 0.0016 * math.sin(a * 23 + z * 90)
            ring.append(skull_point(a, z, grow))
        rings.append(ring)
    loft("hair_cap", rings, "Hair", HEAD, caps=False)
    ball("hair_top", V((0, 0.005, 1.897)), (0.024, 0.026, 0.008), "Hair", HEAD)
    random.seed(11)
    for _ in range(150):  # пряди
        a = math.radians(random.uniform(66, 180)) * random.choice((1, -1))
        top = random.uniform(1.80, 1.875)
        end = max(lowest(a) - random.uniform(0.004, 0.026), top - random.uniform(0.07, 0.12))
        sweep = math.copysign(random.uniform(0.10, 0.38), a)
        pts = [skull_point(a, top, 0.006),
               skull_point(a + sweep * 0.45, top + (end - top) * 0.4, 0.0165),
               skull_point(a + sweep * 0.85, top + (end - top) * 0.75, 0.0150 + 0.004 * math.sin(a * 5)),
               skull_point(a + sweep * 0.75, max(end, 1.664), 0.0230 + random.uniform(-0.004, 0.007))]
        r = random.uniform(0.0048, 0.0078)
        tube("lock", pts, [r * 0.6, r, r * 0.8, 0.0004], "Hair", HEAD, 5, 0.55, 3)
    for s, count in ((1, 7), (-1, 6)):  # чёлка на пробор
        for i in range(count):
            t = i / count
            pts = [skull_point(s * math.radians(3 + 6 * t), 1.872 - 0.004 * t, 0.006),
                   skull_point(s * math.radians(22 + 16 * t), 1.856 - 0.006 * t, 0.014),
                   skull_point(s * math.radians(46 + 22 * t), 1.832 - 0.014 * t, 0.013),
                   skull_point(s * math.radians(58 + 28 * t), 1.798 - 0.020 * t, 0.016)]
            tube("fringe", pts, [0.0040, 0.0068, 0.0052, 0.0005], "Hair", HEAD, 8, 0.5, 5)


def hat():
    def oval(z, a, b, lift=0.0, y=0.006):
        return [V((a * math.sin(t), y - b * math.cos(t), z + lift * math.sin(t) ** 4))
                for t in [2 * math.pi * i / 56 for i in range(56)]]

    brim = [oval(1.853, 0.086, 0.104), oval(1.851, 0.112, 0.130, 0.006), oval(1.850, 0.133, 0.149, 0.020),
            oval(1.854, 0.137, 0.153, 0.021), oval(1.858, 0.132, 0.148, 0.020), oval(1.859, 0.110, 0.128, 0.006),
            oval(1.860, 0.086, 0.104)]
    loft("brim", brim, "Hat", HEAD, caps=False, target=HAT)
    loft("brim_edge", [oval(z, a, b, 0.021) for z, a, b in ((1.8505, 0.136, 0.152), (1.854, 0.1395, 0.1555),
                                                             (1.8575, 0.136, 0.152))], "Hat", HEAD, False, target=HAT)
    crown = [oval(1.852, 0.087, 0.105), oval(1.895, 0.0835, 0.101), oval(1.945, 0.0825, 0.100),
             oval(2.000, 0.087, 0.105), oval(2.030, 0.092, 0.110), oval(2.037, 0.088, 0.106),
             oval(2.040, 0.060, 0.076), oval(2.039, 0.010, 0.012)]
    loft("crown", crown, "Hat", HEAD, target=HAT)
    loft("band", [oval(z, a, b) for z, a, b in ((1.858, 0.0885, 0.1065), (1.888, 0.0862, 0.1038))], "HatBand",
         HEAD, False, target=HAT)


def neckwear():
    w = torso_w
    for s in (1, -1):  # уголки воротничка и концы платка
        tube("collar_point", [(s * 0.052, -0.024, 1.646), (s * 0.034, -0.057, 1.638), (s * 0.014, -0.066, 1.608)],
             [0.013, 0.012, 0.001], "Shirt", rigid("UpperChest"), 8, 0.22)
        line_on_torso("cravat_wrap", [(s * 0.050, 1.575), (s * 0.028, 1.553), (s * 0.006, 1.535)], 0.016, 0.0145,
                      "Cravat", flat=0.45)
    rings = [ellipse(V((0, 0.008, z)), V((r, 0, 0)), V((0, r, 0)), 32) for z, r in
             ((1.575, 0.062), (1.610, 0.0565), (1.652, 0.0560))]
    loft("collar_stand", rings, "Shirt", rigid("UpperChest"), caps=False)
    band = [ellipse(V((0, 0.008, z)), V((r, 0, 0)), V((0, r, 0)), 32) for z, r in ((1.585, 0.0640), (1.624, 0.0595))]
    loft("cravat_band", band, "Cravat", rigid("UpperChest"), caps=False)
    for x, z0, z1, off in ((0.0, 1.535, 1.405, 0.020), (-0.022, 1.532, 1.428, 0.016), (0.022, 1.532, 1.432, 0.016)):
        pts = [torso_point(x * k, z0 + (z1 - z0) * t, off) for t, k in ((0, 0.2), (0.4, 1.0), (0.75, 1.2), (1, 0.4))]
        tube("cravat_fold", pts, [0.016, 0.030, 0.025, 0.001], "Cravat", w, 12, 0.34)
    ball("knot", torso_point(0, 1.545, 0.020), (0.036, 0.022, 0.027), "Cravat", w)
    pin = torso_point(0, 1.500, 0.031)
    ball("pin", pin, (0.0085, 0.0055, 0.0095), "Gold", w, 12, 8)
    ball("pin_gem", pin + V((0, -0.005, 0)), (0.0038, 0.0025, 0.0045), "Velvet", w, 10, 6)


# ---------- скелет ----------
def skeleton():
    arm = bpy.data.armatures.new("Reginald_Rig")
    rig = bpy.data.objects.new("Reginald_Rig", arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = arm.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = arm.edit_bones[parent]

    bone("Hips", (0, 0, 0.99), (0, 0, 1.10))
    bone("Spine", (0, 0, 1.10), (0, 0, 1.24), "Hips")
    bone("Chest", (0, 0, 1.24), (0, 0, 1.38), "Spine")
    bone("UpperChest", (0, 0, 1.38), (0, 0, 1.55), "Chest")
    bone("Neck", (0, 0.008, 1.585), (0, 0.008, 1.675), "UpperChest")
    bone("Head", (0, 0.008, 1.675), (0, 0.008, 1.89), "Neck")
    for s, n in ((1, "Left"), (-1, "Right")):
        bone(n + "Shoulder", (s * 0.035, 0, 1.49), (s * 0.18, 0, 1.50), "UpperChest")
        bone(n + "UpperArm", (s * 0.18, 0, 1.50), (s * 0.47, 0.008, 1.50), n + "Shoulder")
        bone(n + "LowerArm", (s * 0.47, 0.008, 1.50), (s * 0.737, 0, 1.50), n + "UpperArm")
        bone(n + "Hand", (s * 0.737, 0, 1.50), (s * 0.83, 0, 1.50), n + "LowerArm")
        bone(n + "UpperLeg", (s * 0.085, 0, 0.96), (s * 0.093, -0.008, 0.53), "Hips")
        bone(n + "LowerLeg", (s * 0.093, -0.008, 0.53), (s * 0.096, 0.008, 0.095), n + "UpperLeg")
        bone(n + "Foot", (s * 0.096, 0.008, 0.095), (s * 0.097, -0.095, 0.03), n + "LowerLeg")
        bone(n + "Toes", (s * 0.097, -0.095, 0.03), (s * 0.097, -0.175, 0.025), n + "Foot")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def join(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50))
    return o


def skin(o, rig):
    o.parent = rig
    mod = o.modifiers.new("rig", "ARMATURE")
    mod.object = rig


def cane():
    parts = []
    tube("shaft", [(0, 0, 0.0), (0, 0, -0.93)], [0.0115, 0.0085], "Wood", rigid("x"), 16, 1, 0, parts)
    tube("tip", [(0, 0, -0.93), (0, 0, -0.975)], [0.0095, 0.0065], "Gold", rigid("x"), 16, 1, 0, parts)
    tube("collar", [(0, 0, -0.035), (0, 0, 0.012)], [0.0150, 0.0145], "Gold", rigid("x"), 16, 1, 0, parts)
    tube("handle", [(0, 0, 0.008), (0, -0.002, 0.030), (0, -0.024, 0.040), (0, -0.062, 0.036), (0, -0.088, 0.026)],
         [0.0125, 0.0140, 0.0128, 0.0115, 0.0135], "Silver", rigid("x"), 16, 0.9, 6, parts)
    ball("knob", V((0, -0.092, 0.024)), (0.0165, 0.0165, 0.0165), "Silver", rigid("x"), 16, 10, parts)
    ball("heel", V((0, 0.006, 0.030)), (0.0130, 0.0160, 0.0120), "Silver", rigid("x"), 16, 10, parts)
    o = join("Reginald_Cane", parts)
    o.vertex_groups.clear()
    return o


def build():
    materials()
    torso()
    pelvis()
    tails()
    legs()
    arms()
    head()
    hair()
    neckwear()
    hat()
    rig = skeleton()
    body = join("Body", PARTS)
    top_hat = join("TopHat", HAT)
    skin(body, rig)
    skin(top_hat, rig)
    return rig, body, top_hat, cane()


# ---------- экспорт ----------
TO_UNITY = Matrix.Rotation(math.radians(-90), 4, "X")


def export(path, objects, matrix=TO_UNITY):
    # Оси переводим в Unity сами, чтобы у объектов и костей не появлялись повороты.
    for o in objects:
        o.data.transform(matrix)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_armature_deform_only=True, bake_anim=False)
    for o in objects:
        o.data.transform(matrix.inverted())
    bpy.context.view_layer.update()


# ---------- превью ----------
def turn(rig, bone, axis, degrees):
    """Поворот кости вокруг мировой оси (в осях позы покоя)."""
    pb = rig.pose.bones[bone]
    rest = pb.bone.matrix_local.to_3x3()
    local = rest.inverted() @ Matrix.Rotation(math.radians(degrees), 3, axis) @ rest
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = local.to_quaternion() @ pb.rotation_quaternion
    bpy.context.view_layer.update()

def look(o, position, target):
    o.location = position
    o.rotation_euler = (target - position).to_track_quat("-Z", "Y").to_euler()


def previews(folder, rig, stick):
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.23, 0.21, 0.19, 1)
    for pos, energy, color, size in (((-1.6, -1.9, 2.8), 85, (1.0, 0.92, 0.82), 1.2),
                                     ((2.0, -1.2, 1.4), 30, (0.78, 0.85, 1.0), 1.5),
                                     ((1.0, 1.8, 2.5), 90, (1.0, 0.78, 0.55), 0.8),
                                     ((-1.8, 1.2, 1.6), 40, (0.65, 0.75, 1.0), 1.0)):
        light = bpy.data.lights.new("l", "AREA")
        light.energy, light.color, light.size = energy, color, size
        o = bpy.data.objects.new("l", light)
        scene.collection.objects.link(o)
        look(o, V(pos), V((0, 0, 1.3)))
    cam = bpy.data.cameras.new("cam")
    camera = bpy.data.objects.new("cam", cam)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True

    def shot(name, direction, target, scale, size):
        cam.type, cam.ortho_scale = "ORTHO", scale
        look(camera, target + V(direction).normalized() * 4, target)
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)

    stick.hide_render = True
    shot("tpose", (0, -1, 0), V((0, 0, 1.04)), 2.2, (1000, 1000))
    shot("face", (-0.35, -1, 0.02), V((0, 0, 1.79)), 0.55, (900, 900))
    # поза с листа: руки вниз, в правой трость
    for s, n in ((1, "Left"), (-1, "Right")):
        turn(rig, n + "UpperArm", "Y", s * 77)
        turn(rig, n + "LowerArm", "Y", -s * 2)
    turn(rig, "RightLowerArm", "X", -18)
    stick.hide_render = False
    hand = rig.pose.bones["RightHand"]
    grip = hand.head.lerp(hand.tail, 0.75) + V((0, -0.005, -0.012))
    stick.location = grip
    stick.scale = (1, 1, (grip.z - 0.002) / 0.975)
    bpy.context.view_layer.update()
    target = V((0, 0, 1.03))
    shot("front", (0, -1, 0.02), target, 2.2, (800, 1300))
    shot("angle", (-0.65, -1, 0.12), target, 2.2, (800, 1300))
    shot("side", (-1, 0, 0), target, 2.2, (800, 1300))
    shot("back", (0, 1, 0.02), target, 2.2, (800, 1300))
    shot("bust", (-0.3, -1, 0.05), V((0, 0, 1.62)), 0.95, (900, 900))
    # проверка сгибов
    stick.hide_render = True
    turn(rig, "LeftUpperLeg", "X", -42)
    turn(rig, "LeftLowerLeg", "X", 55)
    turn(rig, "RightUpperLeg", "X", 22)
    turn(rig, "RightLowerArm", "X", -70)
    turn(rig, "Spine", "X", 8)
    shot("walk", (-1, -0.45, 0.08), target, 2.2, (800, 1300))
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    fbx = os.path.abspath(args[0])
    os.makedirs(fbx, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rig, body, top_hat, stick = build()
    export(os.path.join(fbx, "Reginald.fbx"), [rig, body, top_hat])
    export(os.path.join(fbx, "Reginald_Cane.fbx"), [stick])
    for o in (body, top_hat, stick):
        o.data.calc_loop_triangles()
        print("TRIANGLES", o.name, len(o.data.loop_triangles))
    loose = sum(1 for v in body.data.vertices if not v.groups)
    print("UNWEIGHTED", loose)
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        previews(out, rig, stick)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "reginald.blend"))


main()
