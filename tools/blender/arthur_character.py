"""Строит финального босса «Артур (II)» со скелетом по эскизу и экспортирует FBX.
Основа та же, что у Реджинальда (reginald_character.py): лицо по фото, длинный сюртук с золотой окантовкой,
бордовый жилет, светлый шейный платок с брошью, карманные часы. Без цилиндра и трости.

Запуск:
  blender -b --factory-startup --python arthur_character.py -- <папка FBX> [<папка превью и .blend>]

Blender: персонаж смотрит в -Y, левая рука в +X. В Unity: вперёд +Z, начало координат между ступнями.
Поза T, кости названы по схеме Unity Humanoid.
"""
import math
import os
import random
import time
import sys

import bmesh
import bpy
import numpy as np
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
    m = bpy.data.materials.new("Arthur_" + name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if name in ("Hat", "Coat", "Velvet", "Trousers", "Hair", "HairWarm", "Stubble"):
        b.inputs["Specular IOR Level"].default_value = 0.2
    m.diffuse_color = (*color, 1)
    m.metallic, m.roughness = metal, rough
    MATS[name] = m
    return m


def materials():
    for args in (("Skin", (0.52, 0.30, 0.20), 0, 0.58), ("Lips", (0.38, 0.165, 0.125), 0, 0.5),
                 ("Hair", (0.024, 0.013, 0.007), 0, 0.55), ("HairWarm", (0.070, 0.038, 0.019), 0, 0.55),
                 ("Teeth", (0.60, 0.55, 0.46), 0, 0.25), ("MouthDark", (0.030, 0.008, 0.007), 0, 0.8),
                 ("Frame", (0.012, 0.012, 0.014), 0.6, 0.3), ("FrameMetal", (0.45, 0.43, 0.40), 1, 0.25),
                 ("Stubble", (0.105, 0.062, 0.043), 0, 0.7), ("NostrilDark", (0.055, 0.018, 0.012), 0, 0.8),
                 ("Coat", (0.021, 0.013, 0.011), 0, 0.72), ("Velvet", (0.021, 0.013, 0.011), 0, 0.72),
                 ("Vest", (0.105, 0.012, 0.016), 0, 0.55), ("GoldTrim", (0.50, 0.32, 0.10), 1, 0.42),
                 ("Brocade", (0.50, 0.32, 0.10), 1, 0.42), ("Trousers", (0.017, 0.012, 0.010), 0, 0.75),
                 ("Shirt", (0.70, 0.62, 0.48), 0, 0.65), ("Cravat", (0.68, 0.60, 0.46), 0.05, 0.42),
                 ("Gold", (0.62, 0.40, 0.12), 1, 0.32), ("Silver", (0.55, 0.54, 0.52), 1, 0.28),
                 ("WatchFace", (0.80, 0.72, 0.56), 0, 0.3),
                 ("Glove", (0.024, 0.012, 0.008), 0.0, 0.42), ("Shoe", (0.032, 0.014, 0.008), 0.1, 0.22),
                 ("Spat", (0.15, 0.14, 0.135), 0, 0.6), ("Hat", (0.007, 0.007, 0.008), 0.0, 0.58),
                 ("HatBand", (0.030, 0.014, 0.028), 0, 0.5), ("EyeWhite", (0.50, 0.47, 0.44), 0, 0.3),
                 ("Iris", (0.085, 0.115, 0.105), 0, 0.2), ("Wood", (0.040, 0.009, 0.006), 0, 0.25)):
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


def smooth(a, b, v):
    t = clamp((v - a) / (b - a))
    return t * t * (3 - 2 * t)


def torso_base(z):
    return ramp([(1.04, "Hips"), (1.15, "Spine"), (1.22, "Spine"), (1.31, "Chest"), (1.37, "Chest"),
                 (1.46, "UpperChest")], z)


def torso_w(co):
    """Общие веса торса, плеч и начала рукавов, чтобы шов не ломался в движении."""
    ax, s = abs(co.x), side_name(co.x)
    k = smooth(0.085, 0.215, ax)
    k *= max(smooth(1.34, 1.46, co.z), smooth(0.19, 0.23, ax))
    upper = smooth(0.125, 0.245, ax)
    w = {bone: v * (1 - k) for bone, v in torso_base(co.z).items()}
    w[s + "Shoulder"] = w.get(s + "Shoulder", 0) + k * (1 - upper)
    w[s + "UpperArm"] = k * upper
    return w


def arm_w(co):
    if abs(co.x) < 0.25:
        return torso_w(co)
    s = side_name(co.x)
    return ramp([(0.415, s + "UpperArm"), (0.495, s + "LowerArm"), (0.685, s + "LowerArm"),
                 (0.74, s + "Hand")], abs(co.x))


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


def reweight(o, weights):
    o.vertex_groups.clear()
    groups = {}
    for v in o.data.vertices:
        for bone, w in weights(v.co).items():
            if w > 0.001:
                if bone not in groups:
                    groups[bone] = o.vertex_groups.new(name=bone)
                groups[bone].add([v.index], w, "REPLACE")


def apply_modifier(o, mod):
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=mod.name)


def fuse(names, new_name, voxel, passes, triangles, weights, extra=None):
    """Сплавляет пересекающиеся части в одну гладкую поверхность без стыков."""
    chosen = [o for o in PARTS if o.name.split(".")[0] in names]
    for o in chosen:
        PARTS.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in chosen:
        o.select_set(True)
    bpy.context.view_layer.objects.active = chosen[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = new_name
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    mod = o.modifiers.new("remesh", "REMESH")
    mod.mode, mod.voxel_size = "VOXEL", voxel
    apply_modifier(o, mod)
    mod = o.modifiers.new("smooth", "SMOOTH")
    mod.factor, mod.iterations = 0.5, passes
    apply_modifier(o, mod)
    if extra:  # дополнительное сглаживание только в нужной области
        region = o.vertex_groups.new(name="_soft")
        for v in o.data.vertices:
            w = extra[0](v.co)
            if w > 0:
                region.add([v.index], w, "REPLACE")
        mod = o.modifiers.new("soft", "SMOOTH")
        mod.factor, mod.iterations, mod.vertex_group = 0.5, extra[1], "_soft"
        apply_modifier(o, mod)
    o.data.calc_loop_triangles()
    mod = o.modifiers.new("less", "DECIMATE")
    mod.ratio = min(1.0, triangles / len(o.data.loop_triangles))
    apply_modifier(o, mod)
    reweight(o, weights)
    for p in o.data.polygons:
        p.use_smooth, p.material_index = True, 0
    PARTS.append(o)


def coat():
    shoulder = lambda co: smooth(0.09, 0.13, abs(co.x)) * (1 - smooth(0.25, 0.31, abs(co.x))) * smooth(1.36, 1.43, co.z)
    fuse(("coat_body", "sleeve"), "coat", 0.0036, 1, 18000,
         lambda co: torso_w(co) if abs(co.x) < 0.25 else arm_w(co), (shoulder, 14))


# ---------- торс и одежда ----------
#        z      полуширина  вперёд  назад
TORSO = [(1.025, 0.140, 0.097, 0.108), (1.08, 0.133, 0.093, 0.098), (1.14, 0.126, 0.089, 0.089),
         (1.22, 0.137, 0.097, 0.095), (1.32, 0.161, 0.112, 0.108), (1.42, 0.174, 0.117, 0.112),
         (1.49, 0.176, 0.103, 0.106), (1.535, 0.154, 0.084, 0.092), (1.57, 0.108, 0.068, 0.078),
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
        # золотая окантовка по лацкану, воротнику и борту
        line_on_torso("lapel_edge", [(s * (edge(z) + lerp_table(lapel, z)[0]), z)
                                     for z in (1.20, 1.27, 1.34, 1.40, 1.463)], 0.0145, 0.0017, "GoldTrim")
        collar = [(1.488, 0.056), (1.52, 0.052), (1.56, 0.036), (1.595, 0.016)]
        patch("collar", 1.488, 1.595, lambda z, s=s: s * (edge(z) - 0.002),
              lambda z, s=s: s * (edge(z) + lerp_table(collar, z)[0]), 0.015, "Velvet", 16, 5)
        line_on_torso("collar_edge", [(s * (edge(z) + lerp_table(collar, z)[0]), z)
                                      for z in (1.488, 1.52, 1.56, 1.594)], 0.0165, 0.0016, "GoldTrim")
        line_on_torso("coat_edge", [(s * edge(z), z) for z in (1.028, 1.09, 1.15, 1.20)], 0.011, 0.0022, "GoldTrim")
        # вышивка на лацкане: завиток с листком
        for cx, cz, turn in ((0.112, 1.43, 1.0), (0.100, 1.395, -1.0)):
            curl = []
            for i in range(12):
                t = i / 11
                a = turn * t * 3.0 * math.pi
                r = 0.011 * (1 - 0.75 * t)
                curl.append((s * (cx + r * math.cos(a)), cz + r * math.sin(a)))
            line_on_torso("embroidery", curl, 0.0150, 0.0008, "GoldTrim", flat=0.5)
    # ворот сзади: отложной, стойка у шеи переходит в отворот, к бокам опускается к лацканам
    rings = []
    for z, r in ((1.556, 0.087), (1.592, 0.081), (1.621, 0.0715), (1.611, 0.0685), (1.575, 0.0700)):
        rings.append([V((r * math.sin(a), 0.004 - r * math.cos(a), z - 0.026 * (1 + math.cos(a))))
                      for a in [math.radians(75 + 210 * i / 24) for i in range(25)]])
    loft("collar_back", rings, "Velvet", torso_w, closed=False)

    # бордовый жилет: золотые пуговицы, карманы, часы на цепочке
    for z in (1.075, 1.13, 1.185, 1.24, 1.295, 1.35):
        p = torso_point(0.006, z, 0.010)
        ball("button", p, (0.0065, 0.004, 0.0065), "Gold", torso_w, 10, 6)
    for s in (1, -1):
        line_on_torso("vest_pocket", [(s * 0.030, 1.150), (s * 0.068, 1.146)], 0.0085, 0.0016, "Vest")
    # цепочка провисает от пуговицы к правому карману, часы висят ниже
    line_on_torso("chain", [(0.006, 1.24), (-0.014, 1.196), (-0.034, 1.170), (-0.050, 1.160)], 0.016, 0.0017, "Gold")
    line_on_torso("chain", [(0.006, 1.24), (0.022, 1.200), (0.044, 1.180), (0.062, 1.152)], 0.016, 0.0017, "Gold")
    watch = torso_point(0.066, 1.126, 0.026)
    tube("watch", [watch + V((0, 0.004, 0)), watch + V((0, -0.006, 0))], [0.0215], "Gold", torso_w, 24, 1, 0)
    tube("watch_face", [watch + V((0, -0.0062, 0)), watch + V((0, -0.0068, 0))], [0.0175], "WatchFace", torso_w, 24, 1, 0)
    ball("watch_bow", watch + V((0, -0.001, 0.025)), (0.006, 0.003, 0.006), "Gold", torso_w, 10, 6)
    for a in range(12):  # отметки часов
        ang = a * math.pi / 6
        ball("watch_mark", watch + V((0.014 * math.sin(ang), -0.0071, 0.014 * math.cos(ang))),
             (0.0012, 0.0004, 0.0012), "Coat", torso_w, 6, 4)
    for ang, length in ((0.9, 0.010), (-2.4, 0.013)):
        tube("watch_hand", [watch + V((0, -0.0072, 0)),
                            watch + V((length * math.sin(ang), -0.0072, length * math.cos(ang)))],
             [0.0008, 0.0004], "Coat", torso_w, 4, 0.5, 0)
    # хлястик сзади на талии с двумя пуговицами
    belt = [torso_point(x, 1.112, 0.006, True) for x in (-0.075, -0.04, 0.0, 0.04, 0.075)]
    tube("half_belt", belt, [0.013], "Coat", torso_w, 8, 0.25, 4)
    tube("half_belt_trim", [p + V((0, 0.0015, 0.0125)) for p in belt], [0.0011], "GoldTrim", torso_w, 5, 1, 4)
    for x in (-0.060, 0.060):
        ball("back_button", torso_point(x, 1.112, 0.010, True), (0.0075, 0.005, 0.0075), "Gold", torso_w, 10, 6)


# ---------- ткань: встроенная симуляция Blender ----------
def bump_range(v, a, b, soft):
    return smooth(a - soft, a, v) * (1 - smooth(b, b + soft, v))


def folds(o, axis, bands):
    """Крупные складки ткани: смещение по нормали волной вдоль оси рукава или штанины.
    side: 1 — сзади (+Y), -1 — спереди (-Y), 0 — по кругу."""
    me = o.data
    me.update()
    ax = 2 if axis == "z" else 0
    along = lambda co: co[ax] if ax == 2 else abs(co[ax])
    bins = {}
    for v in me.vertices:
        bins.setdefault(round(along(v.co) / 0.01), []).append(v.co.copy())
    centers = {k: sum(c, Vector()) / len(c) for k, c in bins.items()}
    moves = []
    for v in me.vertices:
        s = along(v.co)
        d = v.co - centers[round(s / 0.01)]
        # угол вокруг оси: 0 — спереди (-Y)
        theta = math.atan2(d.x if ax == 2 else d.z, -d.y)
        total = 0.0
        for b in bands:
            w = smooth(b["lo"] - b["soft"], b["lo"], s) * (1 - smooth(b["hi"], b["hi"] + b["soft"], s))
            if not w:
                continue
            if b["side"]:
                w *= smooth(-0.2, 0.6, b["side"] * -math.cos(theta))
            phase = (s + b["tilt"] * math.cos(theta) + 0.006 * math.sin(3 * theta + 7 * s)) / b["step"]
            ridge = max(math.sin(2 * math.pi * phase), 0.0) ** 1.6 - 0.25
            vary = 0.65 + 0.35 * math.sin(2 * theta + 11 * s)
            total += b["depth"] * w * vary * ridge
        moves.append(v.normal * total)
    for v, m in zip(me.vertices, moves):
        v.co += m

def drape(o, pin, grow, weights, colliders=(), frames=30, gravity=0.0, bending=2.0, inset=0.005,
          levels=2, triangles=8000, extra_length=0.06, squeeze=None, post=None):
    """Ткань на объекте: pin(co) закрепляет, grow(co) задаёт, где ткань «лишняя» и собирается в складки."""
    log = time.time()
    helpers = []
    if inset:  # тело под тканью: копия, сдвинутая внутрь
        body = o.copy()
        body.data = o.data.copy()
        body.modifiers.clear()
        bpy.context.collection.objects.link(body)
        for v in body.data.vertices:
            v.co -= v.normal * inset
        helpers.append(body)
    for c in list(colliders) + helpers:
        mod = c.modifiers.new("collision", "COLLISION")
        c.collision.thickness_outer = 0.0015
        c.collision.damping = 0.9
    if levels:
        mod = o.modifiers.new("dense", "SUBSURF")
        mod.levels = mod.render_levels = levels
        apply_modifier(o, mod)
    pins = o.vertex_groups.new(name="_pin")
    extra = o.vertex_groups.new(name="_grow")
    for v in o.data.vertices:
        pins.add([v.index], clamp(pin(v.co)), "REPLACE")
        extra.add([v.index], clamp(grow(v.co)), "REPLACE")
    frames_squeeze = int(frames * 0.6)
    if squeeze:  # края постепенно подтягиваются на место, лишняя длина ложится складками
        o.shape_key_add(name="Basis")
        key = o.shape_key_add(name="squeeze")
        for v, kv in zip(o.data.vertices, key.data):
            kv.co = squeeze(v.co.copy())
        key.value = 0.0
        key.keyframe_insert("value", frame=1)
        key.value = 1.0
        key.keyframe_insert("value", frame=max(frames_squeeze, 2))
    cloth = o.modifiers.new("cloth", "CLOTH")
    cs = cloth.settings
    cs.quality, cs.mass = 10, 0.15
    cs.tension_stiffness, cs.compression_stiffness = 150, 250
    cs.shear_stiffness, cs.bending_stiffness = 8, bending
    cs.air_damping = 2.0
    cs.vertex_group_mass, cs.pin_stiffness = "_pin", 5
    cs.vertex_group_shrink, cs.shrink_min, cs.shrink_max = "_grow", 0.0, -extra_length
    cs.effector_weights.gravity = gravity
    cc = cloth.collision_settings
    cc.distance_min, cc.collision_quality = 0.0012, 3
    cloth.point_cache.frame_start, cloth.point_cache.frame_end = 1, frames
    scene = bpy.context.scene
    scene.frame_start, scene.frame_end = 1, frames
    for f in range(1, frames + 1):
        scene.frame_set(f)
    graph = bpy.context.evaluated_depsgraph_get()
    result = bpy.data.meshes.new_from_object(o.evaluated_get(graph), preserve_all_data_layers=True, depsgraph=graph)
    old = o.data
    o.modifiers.clear()
    if o.data.shape_keys:
        o.shape_key_clear()
    o.data = result
    result.name = old.name
    bpy.data.meshes.remove(old)
    scene.frame_set(1)
    for c in colliders:
        for mod in [m for m in c.modifiers if m.type == "COLLISION"]:
            c.modifiers.remove(mod)
    for c in helpers:
        bpy.data.objects.remove(c)
    if post:
        post(o)
    o.data.calc_loop_triangles()
    if len(o.data.loop_triangles) > triangles:
        mod = o.modifiers.new("less", "DECIMATE")
        mod.ratio = triangles / len(o.data.loop_triangles)
        apply_modifier(o, mod)
    reweight(o, weights)
    for p in o.data.polygons:
        p.use_smooth = True
    print("CLOTH", o.name, len(o.data.vertices), round(time.time() - log, 1), "s")


def trim_edges(o):
    """Золотая окантовка пол: грани у свободного края (борт, подол, шлица) получают второй материал."""
    o.data.materials.append(MATS["GoldTrim"])
    bm = bmesh.new()
    bm.from_mesh(o.data)
    edge = {v for e in bm.edges if e.is_boundary for v in e.verts if v.co.z < 1.05}
    for f in bm.faces:
        if any(v in edge for v in f.verts):
            f.material_index = 1
    bm.to_mesh(o.data)
    bm.free()


def clothes():
    named = lambda n: [o for o in PARTS if o.name.split(".")[0] == n]
    # брюки и рукава: ткань оседает под тяжестью, затем на неё ложатся крупные складки
    for leg in named("leg"):
        drape(leg, lambda co: max(smooth(0.93, 0.97, co.z), 1 - smooth(0.112, 0.13, co.z)),
              lambda co: 0.0, leg_w, gravity=0.6, bending=20.0, triangles=8000, extra_length=0.0, frames=25,
              post=lambda o: folds(o, "z", [
                  # залом над туфлей: косые кольца, спереди ниже, чем сзади
                  dict(lo=0.13, hi=0.33, soft=0.05, step=0.062, depth=0.0075, tilt=0.022, side=0.0),
                  # под коленом сзади
                  dict(lo=0.44, hi=0.55, soft=0.03, step=0.038, depth=0.0035, tilt=0.0, side=1.0),
                  # у бедра спереди, у паха
                  dict(lo=0.80, hi=0.88, soft=0.03, step=0.045, depth=0.0025, tilt=-0.015, side=-1.0),
              ]))
    for sleeve in named("sleeve"):
        drape(sleeve, lambda co: max(1 - smooth(0.16, 0.22, abs(co.x)), smooth(0.675, 0.70, abs(co.x))),
              lambda co: 0.0,
              lambda co: torso_w(co) if abs(co.x) < 0.25 else arm_w(co), gravity=0.5, bending=15.0, triangles=8000,
              extra_length=0.0, frames=25,
              post=lambda o: folds(o, "x", [
                  # сгиб локтя: складки с внутренней стороны
                  dict(lo=0.40, hi=0.53, soft=0.04, step=0.042, depth=0.0065, tilt=0.018, side=-1.0),
                  # манжета: ткань собирается кольцами над запястьем
                  dict(lo=0.60, hi=0.67, soft=0.02, step=0.032, depth=0.0035, tilt=0.01, side=0.0),
                  # подмышка
                  dict(lo=0.24, hi=0.31, soft=0.03, step=0.035, depth=0.0025, tilt=0.0, side=1.0),
              ]))    # фалды: висят на талии, ложатся на брюки и расходятся мягкими волнами книзу
    colliders = named("leg") + named("pelvis")
    for tail in named("tail"):
        drape(tail, lambda co: smooth(1.035, 1.06, co.z),
              lambda co: 1 - smooth(0.55, 0.92, co.z),
              tail_w, colliders, frames=45, gravity=1.0, bending=12.0, inset=0, levels=2, triangles=14000,
              extra_length=0.05, post=trim_edges)
        mod = tail.modifiers.new("thick", "SOLIDIFY")
        mod.thickness, mod.offset = 0.006, 0
        apply_modifier(tail, mod)
        reweight(tail, tail_w)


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
    """Полы длинного сюртука: до колен, по кругу, спереди расходятся, сзади шлица."""
    table = [(0.44, 0.188, 0.168), (0.60, 0.180, 0.160), (0.75, 0.176, 0.150), (0.90, 0.170, 0.135),
             (1.00, 0.157, 0.119), (1.075, 0.139, 0.104)]
    for s in (1, -1):
        rows, cols = 34, 26
        rings = []
        for r in range(rows + 1):
            t = r / rows
            z = 1.075 - 0.635 * t
            w, d = lerp_table(table, z)
            start = 30 + 8 * t
            end = 179.0
            ring = []
            for c in range(cols + 1):
                a = math.radians(start + (end - start) * c / cols)
                fold = 1.0
                cs, sn = math.cos(a), math.sin(a)
                ring.append(V((s * w * fold * abs(sn) ** (2 / 2.3), -d * fold * math.copysign(abs(cs) ** (2 / 2.3), cs), z)))
            rings.append(ring)
        loft("tail", rings, "Coat", tail_w, closed=False)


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
        # оксфорды: шнуровка на подъёме
        foot = rigid(side_name(s) + "Foot")
        for y in (-0.082, -0.068, -0.054, -0.040):
            h = lerp_table(shoe, y)[1] + 0.0045
            tube("lace", [V((s * 0.097 - 0.013, y, h - 0.003)), V((s * 0.097, y - 0.002, h + 0.0005)),
                          V((s * 0.097 + 0.013, y, h - 0.003))], [0.0018], "Trousers", foot, 5, 0.6, 3)


ARM_SHIFT = 0.015


def arms():
    first = len(PARTS)
    arm_shapes()
    for o in PARTS[first:]:
        for v in o.data.vertices:
            v.co.x -= math.copysign(ARM_SHIFT, v.co.x)
        bone = o.vertex_groups[0].name
        if not bone.endswith("Hand") or len(o.vertex_groups) > 1:
            reweight(o, arm_w)


def arm_shapes():
    #       |x|    по высоте  по глубине  центр z
    table = [(0.115, 0.056, 0.054, 1.466), (0.17, 0.054, 0.059, 1.478), (0.23, 0.049, 0.054, 1.489),
             (0.34, 0.046, 0.049, 1.497), (0.47, 0.041, 0.042, 1.500), (0.56, 0.042, 0.043, 1.500),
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

        # широкий отворот рукава с золотой окантовкой и тремя пуговицами
        band("cuff", 0.632, 0.718, 0.0425, 0.0405, "Coat")
        for x, r in ((0.633, 0.0433), (0.717, 0.0413)):
            loft("cuff_trim", [ellipse(V((s * (x + dx), 0, 1.5)), V((0, r, 0)), V((0, 0, r * 0.92)), 28)
                               for dx in (-0.0018, 0.0018)], "GoldTrim", arm_w)
        band("shirt_cuff", 0.712, 0.734, 0.031, 0.031, "Shirt")
        band("glove_cuff", 0.728, 0.752, 0.029, 0.027, "Glove")
        for x in (0.648, 0.668, 0.688):
            ball("cuff_button", V((s * x, 0.0, 1.5 + 0.0395)), (0.0046, 0.0046, 0.0032), "Gold", arm_w, 8, 5)
        # вышивка на отвороте: завиток спереди
        curl = []
        for i in range(12):
            t = i / 11
            a = t * 3.0 * math.pi
            r = 0.012 * (1 - 0.75 * t)
            ang = -1.35 + r * math.sin(a) / 0.042
            curl.append(V((s * (0.676 + r * math.cos(a)), 0.0432 * math.sin(ang), 1.5 + 0.0432 * 0.92 * math.cos(ang))))
        tube("cuff_embroidery", curl, [0.0008], "GoldTrim", arm_w, 4, 0.5, 3)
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
# лицо круглое и полное: широкая челюсть, мягкий подбородок, щёки
SKULL = [(1.655, 0.026, -0.060, -0.030), (1.661, 0.043, -0.074, -0.024), (1.668, 0.054, -0.083, -0.010),
         (1.682, 0.064, -0.087, 0.016), (1.700, 0.0700, -0.088, 0.042), (1.718, 0.0725, -0.087, 0.058),
         (1.740, 0.0720, -0.086, 0.072), (1.765, 0.0725, -0.083, 0.083), (1.788, 0.073, -0.089, 0.089), (1.812, 0.073, -0.087, 0.091),
         (1.840, 0.070, -0.080, 0.088), (1.864, 0.061, -0.065, 0.075), (1.883, 0.044, -0.043, 0.054),
         (1.895, 0.016, -0.012, 0.022)]


SOCKET = 0.0135


def skull_point(a, z, grow=0.0):
    """a = 0 лицо, 90 градусов левый бок (+X), 180 затылок."""
    w, front, back = lerp_table(SKULL, z)
    mid, half = (front + back) / 2, (back - front) / 2
    c, s = math.cos(a), math.sin(a)
    w *= 1.04
    x = (w + grow) * math.copysign(abs(s) ** (2 / 2.3), s)
    y = mid - (half + grow) * math.copysign(abs(c) ** (2 / 2.3), c)
    if c > 0:  # глазницы и щёки
        eye = math.exp(-((abs(x) - EYE_X) / 0.0185) ** 4 - ((z - EYE_Z) / 0.0115) ** 4)
        cheek = math.exp(-((abs(x) - 0.041) / 0.019) ** 2 - ((z - 1.716) / 0.019) ** 2)
        apple = math.exp(-((abs(x) - 0.036) / 0.012) ** 2 - ((z - 1.727) / 0.010) ** 2)  # щёки подняты улыбкой
        # носогубная складка: от крыла носа мимо уголка рта
        px, pz = abs(x) - 0.0125, z - 1.7290
        t = clamp((px * 0.0215 - pz * 0.032) / (0.0215 ** 2 + 0.032 ** 2), -0.1, 1.25)
        d = (px * 0.032 + pz * 0.0215) / math.hypot(0.0215, 0.032)      # >0 снаружи складки
        fade = smooth(-0.1, 0.1, t) * (1 - smooth(0.9, 1.25, t))
        fold = 0.0011 * math.exp(-(d / 0.0020) ** 2) - 0.0014 * smooth(0.0, 0.006, d) * math.exp(-(d / 0.014) ** 2)
        y += SOCKET * eye - 0.0040 * cheek - 0.0025 * apple + fold * fade
    return V((x, y, z))


def face_y(x, z):
    w = lerp_table(SKULL, z)[0]
    k = clamp(abs(x) / w, 0, 0.999)
    a = math.asin(k ** (2.3 / 2))
    return skull_point(math.copysign(a, x), z).y


def neck_w(co):
    return ramp([(1.575, "UpperChest"), (1.61, "Neck"), (1.65, "Neck"), (1.69, "Head")], co.z)


def face_skin():
    def weights(co):  # подбородок и всё выше следуют только за головой
        return {"Head": 1.0} if co.z > 1.69 or (co.z > 1.658 and co.y < -0.035) else neck_w(co)

    fuse(("skull", "neck", "nose", "nostril", "ear", "ear_in", "eyelids"), "face", 0.00115, 5, 30000, weights)


# ---------- глаза ----------
EYE_X, EYE_Z = 0.0305, 1.7655
EYE_RADII = (0.0160, 0.0122, 0.0128)
EYE_UV = 0.034  # столько метров покрывает картинка глаза


def eye_texture(folder, size=1024):
    """Склера с прожилками, радужка с волокнами, зрачок, тень от верхнего века."""
    rng = np.random.default_rng(5)
    axis = (np.arange(size) + 0.5) / size * EYE_UV - EYE_UV / 2
    x, z = np.meshgrid(axis, axis)  # строка 0 внизу, как хранит Blender
    r, a = np.hypot(x, z), np.arctan2(z, x)

    def mix(base, color, w):
        return base + (np.array(color, np.float32) / 255 - base) * np.clip(w, 0, 1)[..., None]

    def step(e0, e1, v):
        q = np.clip((v - e0) / (e1 - e0), 0, 1)
        return q * q * (3 - 2 * q)

    def noise(n_angle, n_radius):
        grid = rng.random((n_radius + 1, n_angle))
        fa = (a / (2 * np.pi) + 0.5) * n_angle
        fr = np.clip(r / 0.0062, 0, 0.999) * n_radius
        ia, ir = fa.astype(int), fr.astype(int)
        ta, tr = fa - ia, fr - ir
        top = grid[ir, ia % n_angle] * (1 - ta) + grid[ir, (ia + 1) % n_angle] * ta
        bottom = grid[ir + 1, ia % n_angle] * (1 - ta) + grid[ir + 1, (ia + 1) % n_angle] * ta
        return top * (1 - tr) + bottom * tr

    rgb = np.zeros((size, size, 3), np.float32) + np.array((214, 205, 198), np.float32) / 255
    rgb = mix(rgb, (183, 140, 130), step(0.0080, 0.0165, np.abs(x)) * 0.8)
    for _ in range(46):  # прожилки от уголков
        side = rng.choice((-1, 1))
        px, pz = side * rng.uniform(0.0125, 0.0165), rng.uniform(-0.006, 0.006)
        heading = np.arctan2(-pz, -px) + rng.uniform(-0.5, 0.5)
        strength = rng.uniform(0.2, 0.55)
        for k in range(rng.integers(30, 80)):
            heading += rng.uniform(-0.35, 0.35)
            px, pz = px + np.cos(heading) * 0.0001, pz + np.sin(heading) * 0.0001
            if np.hypot(px, pz) < 0.0068:
                break
            i, j = int((pz / EYE_UV + 0.5) * size), int((px / EYE_UV + 0.5) * size)
            if 1 <= i < size - 1 and 1 <= j < size - 1:
                fade = strength * (1 - k / 90)
                rgb[i:i + 2, j:j + 2] += (np.array((150, 62, 56)) / 255 - rgb[i:i + 2, j:j + 2]) * fade
    iris_r, pupil_r = 0.0060, 0.0021
    iris = np.zeros_like(rgb) + np.array((58, 38, 24), np.float32) / 255     # тёмно-карие
    iris = mix(iris, (92, 62, 38), step(0.45, 0.85, noise(150, 5)) * 0.85)
    iris = mix(iris, (30, 20, 14), step(0.48, 0.80, noise(95, 4)) * 0.8)
    iris = mix(iris, (118, 84, 52), step(0.62, 0.90, noise(260, 9)) * 0.5)
    ragged = pupil_r + 0.0011 + (noise(60, 1) - 0.5) * 0.0012
    iris = mix(iris, (112, 88, 55), (1 - step(ragged - 0.0004, ragged + 0.0007, r)) * 0.65)
    iris = mix(iris, (150, 128, 88), np.exp(-((r - ragged) / 0.00028) ** 2) * noise(180, 3) * 0.7)
    iris = mix(iris, (22, 28, 31), step(iris_r - 0.0013, iris_r, r) * 0.92)  # тёмный ободок
    iris = mix(iris, (6, 5, 5), 1 - step(pupil_r - 0.00018, pupil_r + 0.00022, r))
    inside = 1 - step(iris_r - 0.00022, iris_r + 0.00025, r)
    rgb = rgb + (iris - rgb) * inside[..., None]
    # свет снизу радужки и тень под верхним веком
    rgb *= (1 + 0.25 * np.exp(-(x / 0.003) ** 2 - ((z + 0.0036) / 0.0015) ** 2) * inside)[..., None]
    rgb *= (1 - 0.55 * step(0.0004, 0.0066, z - 0.0016 * (x / 0.012) ** 2))[..., None]
    rgb *= (1 - 0.18 * step(0.0025, 0.0048, -z))[..., None]
    for gx, gz, gr, power in ((0.0022, 0.0019, 0.00058, 1.0), (-0.0020, -0.0022, 0.00040, 0.35)):  # блики
        rgb = mix(rgb, (255, 253, 248), (1 - step(gr * 0.4, gr, np.hypot(x - gx, z - gz))) * power)
    image = bpy.data.images.new("Arthur_Eye", size, size, alpha=True)
    image.pixels.foreach_set(np.dstack((np.clip(rgb, 0, 1), np.ones_like(r))).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(folder, "Arthur_Eye.png")
    image.file_format = "PNG"
    image.save()
    return image


def eye_material(image):
    m = material("Eye", (0.5, 0.45, 0.42), 0, 0.2)
    nodes, links = m.node_tree.nodes, m.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    b = nodes["Principled BSDF"]
    links.new(tex.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Specular IOR Level"].default_value = 0.35


def eye(s):
    ex, ez = s * EYE_X, EYE_Z
    rx, ry, rz = EYE_RADII
    plain = face_y(ex, ez) - SOCKET          # где была бы кожа без глазницы
    cy = plain + 0.0046 + ry
    ix = ex - s * 0.0004                     # центр радужки

    def ball_y(x, z):
        k = ((x - ex) / rx) ** 2 + ((z - ez) / rz) ** 2
        bulge = 0.0009 * max(0.0, 1 - ((x - ix) ** 2 + (z - ez) ** 2) / 0.0066 ** 2) ** 2
        return cy - ry * math.sqrt(max(1 - k, 0.12)) - bulge

    # глазное яблоко
    rows, cols = 30, 40
    verts, uvs, faces = [], [], []
    for r in range(rows + 1):
        q = -1 + 2 * r / rows
        z = ez + 0.0098 * q
        half = rx * 0.99 * math.sqrt(1 - (0.0098 * q / rz) ** 2)
        for c in range(cols + 1):
            x = ex + half * (-1 + 2 * c / cols)
            verts.append(V((x, ball_y(x, z), z)))
            uvs.append((0.5 + (x - ix) / EYE_UV, 0.5 + (z - ez) / EYE_UV))
    for r in range(rows):
        for c in range(cols):
            a = r * (cols + 1) + c
            faces.append((a, a + 1, a + cols + 2, a + cols + 1))
    textured("eyeball", verts, faces, uvs, "Eye")
    PARTS.append(CARDS.pop())

    # разрез глаза: u от внутреннего уголка (-1) к наружному (+1)
    def opening(u, upper):
        shape = max(1 - u * u, 0.0)
        tilt = 0.0009 * u
        if upper:
            z = ez + tilt + 0.0050 * shape ** 0.72 * (1 - 0.12 * u)
        else:
            z = ez + tilt - 0.0031 * shape ** 0.85 * (1 + 0.10 * u)
        return ex + s * 0.0146 * u, z

    n = 32
    border = [(opening(-1 + 2 * i / n, True), True) for i in range(n)]
    border += [(opening(1 - 2 * i / n, False), False) for i in range(n)]
    rings = []
    steps = 14
    for k in range(-1, steps + 1):
        t = max(k, 0) / steps
        ring = []
        for (x0, z0), upper in border:
            angle = math.atan2((z0 - ez) / 0.0052, (x0 - ex) / 0.0146)
            x1 = ex + 0.0235 * math.cos(angle)
            z1 = ez + 0.0008 + (0.0158 if math.sin(angle) > 0 else 0.0138) * math.sin(angle)
            x, z = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
            skin_y = face_y(x, z) - 0.0005
            lid_y = ball_y(x, z) - 0.0014
            w = smooth(0.22, 0.92, t)
            y = min(lid_y, skin_y) * (1 - w) + skin_y * w
            if math.sin(angle) > 0:        # складка верхнего века
                y += 0.0017 * math.sin(angle) ** 0.5 * math.exp(-((t - 0.42) / 0.075) ** 2)
                y -= 0.0006 * math.sin(angle) * math.exp(-((t - 0.23) / 0.12) ** 2)
            else:
                y -= 0.0005 * math.exp(-((t - 0.16) / 0.10) ** 2)
            if k < 0:                      # кромка века прижата к яблоку
                y = ball_y(x, z) - 0.0001
            if k >= 0 and ((x - ex) / rx) ** 2 + ((z - ez) / rz) ** 2 < 1:
                y = min(y, ball_y(x, z) - 0.0010)   # веко всегда перед яблоком
            ring.append(V((x, y, z)))
        rings.append(ring)
    back = [[p + V((0, 0.0019, 0)) for p in ring] for ring in rings]
    loft("eyelids", rings + back[::-1] + [rings[0]], "Skin", HEAD, caps=False)

    def edge(u, upper, lift=0.0015):
        x, z = opening(u, upper)
        return V((x, ball_y(x, z) - lift, z))

    # слёзный уголок, влажная кромка, линия ресниц
    ball("caruncle", edge(-0.90, False, 0.0004) + V((0, 0, 0.0009)), (0.0021, 0.0010, 0.0015), "Lips", HEAD, 12, 8)
    us = [-0.96 + 1.92 * i / 20 for i in range(21)]
    tube("lash_line", [edge(u, True, 0.0017) for u in us], [0.00018, 0.00050, 0.00062, 0.00028], "Hair", HEAD, 5, 0.8, 2)
    tube("waterline", [edge(u, False, 0.0010) for u in us], [0.00015, 0.00030, 0.00015], "Skin", HEAD, 5, 1, 2)
    random.seed(40 + s)
    for upper, count, length, bend in ((True, 54, 0.0050, 1.0), (False, 30, 0.0024, -1.0)):
        for i in range(count):
            u = -0.78 + 1.74 * (i + random.uniform(-0.3, 0.3)) / (count - 1)
            u = clamp(u, -0.9, 0.97)
            root = edge(u, upper, 0.0017)
            size = length * (0.65 + 0.45 * smooth(-0.8, 0.5, u)) * random.uniform(0.8, 1.15)
            fan = V((s * (u * 0.55 + random.uniform(-0.12, 0.12)), 0, 0))
            mid = root + (V((0, -0.75, -0.12 * bend)) + fan * 0.5) * size * 0.55
            tip = root + (V((0, -0.85, 0.42 * bend)) + fan) * size
            tube("eyelash", [root, mid, tip], [0.00017, 0.00012, 0.00002], "Hair", HEAD, 3, 1, 3)


# ---------- губы ----------
SKIN_LINEAR = (0.52, 0.30, 0.20)
MOUTH_W = 0.0252


def lip_texture(folder, size=512):
    """Цвет губ с переходом в цвет кожи по краю, складочками и линией смыкания."""
    rng = np.random.default_rng(9)
    u = np.linspace(0, 1, size)[None, :].repeat(size, 0)
    v = np.linspace(0, 1, size)[:, None].repeat(size, 1)      # 0.5 линия смыкания
    upper = v >= 0.5
    d = np.abs(v - 0.5) * 2                                   # 0 смыкание, 1 край губы
    skin = np.array([1.055 * c ** (1 / 2.4) - 0.055 for c in SKIN_LINEAR], np.float32)
    lip = np.where(upper[..., None], np.array((160, 98, 88)) / 255, np.array((177, 112, 100)) / 255)

    def noise(nx, ny):
        grid = rng.random((ny + 2, nx + 2))
        fx, fy = u * nx, v * ny
        ix, iy = fx.astype(int), fy.astype(int)
        tx, ty = fx - ix, fy - iy
        a = grid[iy, ix] * (1 - tx) + grid[iy, ix + 1] * tx
        b = grid[iy + 1, ix] * (1 - tx) + grid[iy + 1, ix + 1] * tx
        return a * (1 - ty) + b * ty

    rgb = lip * (0.94 + 0.12 * noise(26, 20))[..., None]
    creases = np.clip((noise(85, 5) - 0.62) * 4, 0, 1) * (1 - d * 0.5)
    rgb *= (1 - 0.17 * creases)[..., None]
    rgb *= (1 + 0.10 * np.exp(-((v - 0.27) / 0.09) ** 2) * (1 - np.abs(u - 0.5) * 1.5).clip(0, 1))[..., None]
    edge = np.clip((d + (noise(60, 40) - 0.5) * 0.12 - 0.60) / 0.36, 0, 1)
    side = np.clip((np.abs(u - 0.5) * 2 - 0.82) / 0.17, 0, 1)
    fade = np.maximum(edge * edge * (3 - 2 * edge), side)
    rgb = rgb + (skin - rgb) * fade[..., None]
    seam = np.exp(-(d / 0.075) ** 2) * (1 - side * 0.85)
    rgb = rgb + (np.array((74, 38, 34)) / 255 - rgb) * seam[..., None]
    image = bpy.data.images.new("Arthur_Lips", size, size, alpha=True)
    image.pixels.foreach_set(np.dstack((np.clip(rgb, 0, 1), np.ones_like(u))).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(folder, "Arthur_Lips.png")
    image.file_format = "PNG"
    image.save()
    return image


def lip_material(image):
    m = material("LipSkin", SKIN_LINEAR, 0, 0.46)
    nodes, links = m.node_tree.nodes, m.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image, tex.extension = image, "EXTEND"
    b = nodes["Principled BSDF"]
    links.new(tex.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Specular IOR Level"].default_value = 0.35


MOUTH_GAP = 0.0040   # улыбка: насколько разомкнуты губы в центре


def mouth(k):
    """Линия рта при улыбке: уголки подняты, губы разомкнуты. Возвращает x, форму, низ верхней и верх нижней губы."""
    x = k * MOUTH_W
    shape = max(1 - k * k, 0.0)
    seam = 1.6975 + 0.0014 * k * k + 0.0050 * k ** 4 - 0.0004 * math.exp(-(x / 0.0035) ** 2)
    gap = MOUTH_GAP * shape ** 0.75
    return x, shape, seam + 0.45 * gap, seam - 0.55 * gap


def upper_lip_top(x):
    k = clamp(x / MOUTH_W, -1, 1)
    _, shape, top, _ = mouth(k)
    return top + 0.0050 * shape ** 0.75 - 0.0012 * math.exp(-(x / 0.0030) ** 2)


def lips():
    cols, rows = 56, 16
    for upper in (True, False):
        verts, uvs, faces = [], [], []
        for r in range(rows + 1):
            d = r / rows
            for c in range(cols + 1):
                k = -1 + 2 * c / cols
                x, shape, seam_u, seam_l = mouth(k)
                if upper:
                    height = 0.0050 * shape ** 0.75 - 0.0012 * math.exp(-(x / 0.0030) ** 2) \
                        + 0.0006 * math.exp(-((abs(x) - 0.0062) / 0.0036) ** 2)
                    z = seam_u + height * d
                    bulge = 0.0028 * math.sin(math.pi * (0.17 + 0.80 * d)) ** 0.8 \
                        + 0.0007 * math.exp(-(x / 0.0045) ** 2) * math.exp(-((d - 0.25) / 0.2) ** 2)
                else:
                    height = 0.0060 * shape ** 0.62
                    z = seam_l - height * d
                    bulge = 0.0040 * math.sin(math.pi * (0.13 + 0.84 * d)) ** 0.8 \
                        - 0.0004 * math.exp(-(x / 0.0018) ** 2) * math.sin(math.pi * d)
                bulge *= shape ** 0.45
                if r == 0:
                    bulge = 0.0004 * shape
                off = -0.0003 if r == rows or abs(k) == 1 else 0.0004 + bulge
                verts.append(on_face(x, z, off))
                uvs.append((c / cols, 0.5 + (0.5 if upper else -0.5) * d))
        for r in range(rows):
            for c in range(cols):
                a = r * (cols + 1) + c
                quad = (a, a + 1, a + cols + 2, a + cols + 1)
                faces.append(quad if upper else quad[::-1])
        textured("lips", verts, faces, uvs, "LipSkin")
        PARTS.append(CARDS.pop())
    # между губами: тёмная глубина рта и верхние зубы
    cols = 48
    dark, teeth = [], []
    for c in range(cols + 1):
        k = -0.98 + 1.96 * c / cols
        x, shape, seam_u, seam_l = mouth(k)
        dark.append([on_face(x, seam_l - 0.0006 + (seam_u - seam_l + 0.0012) * j / 4, 0.00005) for j in range(5)])
        if abs(x) < 0.0190:
            depth = 0.0030 * max(1 - (x / 0.0205) ** 2, 0) ** 0.5
            low = max(seam_u - depth, seam_l + 0.0003)
            tooth = (abs(x) + 0.0021) % 0.0042 / 0.0042 if abs(x) < 0.0063 else (abs(x) - 0.0063) % 0.0036 / 0.0036
            groove = math.exp(-((tooth - 0.5) / 0.09) ** 2) if abs(x) > 0.0006 else 0.0
            teeth.append([on_face(x, low + (seam_u + 0.0006 - low) * j / 4,
                                  0.00030 - 0.00022 * groove - 0.0001 * j / 4) for j in range(5)])

    def sheet(name, grid, mat):
        verts = [p for column in grid for p in column]
        faces = [(c * 5 + j, (c + 1) * 5 + j, (c + 1) * 5 + j + 1, c * 5 + j + 1)   # лицом вперёд (-Y)
                 for c in range(len(grid) - 1) for j in range(4)]
        make(name, verts, faces, mat, HEAD)

    sheet("mouth_dark", dark, "MouthDark")
    sheet("teeth", teeth, "Teeth")


# ---------- уши ----------
EAR_OUTLINE = [(0.001, -0.0295), (-0.0075, -0.022), (-0.0105, -0.009), (-0.012, 0.004), (-0.0105, 0.017),
               (-0.004, 0.0275), (0.0065, 0.0305), (0.0155, 0.0245), (0.0180, 0.012), (0.0150, -0.003),
               (0.0100, -0.0175), (0.0078, -0.027)]


def ears():
    n = 72
    loop = spline([V((p, q, 0)) for p, q in EAR_OUTLINE + EAR_OUTLINE[:1]], 6)[:-1]
    outline = [loop[i * len(loop) // n] for i in range(n)]
    centre = V((0.0015, 0.0, 0))

    def bump(p, q, cp, cq, rp, rq):
        return math.exp(-((p - cp) / rp) ** 2 - ((q - cq) / rq) ** 2)

    def relief(rho, p, q):
        upper_back = smooth(-0.016, -0.004, q + p * 0.4)
        front = smooth(-0.008, -0.002, p + max(q - 0.012, 0) * 0.9)
        h = 0.0044 * math.exp(-((rho - 0.91) / 0.085) ** 2) * upper_back * max(front, smooth(0.012, 0.022, q))
        h -= 0.0010 * math.exp(-((rho - 0.73) / 0.07) ** 2) * upper_back * front
        h += 0.0040 * math.exp(-((rho - 0.55) / 0.095) ** 2) * smooth(-0.014, -0.004, q) * smooth(-0.006, 0.002, p + q * 0.3)
        h -= 0.0063 * bump(p, q, -0.0015, -0.0035, 0.0062, 0.0082)     # чаша
        h -= 0.0016 * bump(p, q, -0.0030, 0.0135, 0.0040, 0.0040)      # ямка над чашей
        h -= 0.0034 * bump(p, q, -0.0058, -0.0045, 0.0022, 0.0028)     # слуховой проход
        h += 0.0050 * bump(p, q, -0.0100, -0.0045, 0.0030, 0.0048)     # козелок
        h += 0.0028 * bump(p, q, 0.0012, -0.0150, 0.0036, 0.0032)      # противокозелок
        h += 0.0012 * bump(p, q, 0.0000, -0.0235, 0.0060, 0.0055)      # мочка
        return h

    for s in (1, -1):
        def point(rho, i, back):
            local = centre + (outline[i] - centre) * rho
            p, q = local.x * 0.97, local.y * 0.97
            h = relief(rho, p, q)
            thick = 0.0030 + 0.0014 * rho ** 4
            out = h if not back else min(h, 0.0012) * (0.5 + 0.5 * rho) - thick
            root = smooth(-0.001, -0.012, p)                  # передний край врастает в голову
            x = 0.0770 + 0.27 * (p + 0.012) + out - (0.0045 * root if back else 0.0)
            return V((s * x, 0.0135 + p + 0.20 * q, 1.7535 + q))

        rhos = [0.03 + 0.97 * i / 26 for i in range(27)]
        rings = [[point(r, i, False) for i in range(n)] for r in rhos]
        edge = [(point(1.0, i, False) + point(1.0, i, True)) / 2 for i in range(n)]
        edge = [e + (e - point(0.9, i, False) * 0.5 - point(0.9, i, True) * 0.5).normalized() * 0.0009
                for i, e in enumerate(edge)]
        rings.append(edge)
        rings.extend([point(r, i, True) for i in range(n)] for r in rhos[::-1])
        loft("auricle", rings, "Skin", HEAD)
    fuse(("auricle",), "ears", 0.00062, 2, 7000, HEAD)


# ---------- нос ----------
def nose():
    #        z      полуширина спинки  выступ
    profile = [(1.7230, 0.0026, 0.0040), (1.7255, 0.0034, 0.0110), (1.7285, 0.0042, 0.0162),
               (1.7320, 0.0046, 0.0190), (1.7370, 0.0040, 0.0182), (1.7450, 0.0034, 0.0160),
               (1.7560, 0.0032, 0.0128), (1.7680, 0.0033, 0.0094), (1.7800, 0.0038, 0.0058), (1.7960, 0.0046, 0.0008)]
    rings = []
    for i in range(45):
        z = 1.7230 + (1.7960 - 1.7230) * i / 44
        w, out = lerp_table(profile, z)
        base = face_y(0, z)
        ring = [V((-w * 2.5, base + 0.007, z))]
        for k in range(21):
            x = w * 2.3 * (-1 + k / 10)
            bell = max(1 - (x / (w * 2.3)) ** 2, 0) ** 2.1
            ring.append(V((x, base + 0.0006 - (out + 0.0006) * bell, z)))
        ring.append(V((w * 2.5, base + 0.007, z)))
        rings.append(ring)
    loft("nose", rings, "Skin", HEAD)
    base = face_y(0, 1.7335)
    ball("nose", V((0, base - 0.0150, 1.7318)), (0.0046, 0.0050, 0.0048), "Skin", HEAD, 20, 14)      # кончик
    ball("nose", V((0, base - 0.0085, 1.7262)), (0.0022, 0.0085, 0.0025), "Skin", HEAD, 14, 10)      # перегородка
    for s in (1, -1):                                                                               # крылья
        ball("nose", V((s * 0.0072, face_y(0.0072, 1.7295) - 0.0034, 1.7295)), (0.0042, 0.0062, 0.0040),
             "Skin", HEAD, 18, 12)
        hole = V((s * 0.0045, base - 0.0078, 1.72540))
        ball("nostril_hole", hole, (0.0018, 0.0038, 0.0007), "NostrilDark", HEAD, 16, 10)


def head():
    zs = [1.655 + (1.895 - 1.655) * i / 42 for i in range(43)]
    loft("skull", [[skull_point(2 * math.pi * i / 48, z) for i in range(48)] for z in zs], "Skin", HEAD)
    neck = [(1.555, 0.056), (1.60, 0.052), (1.65, 0.052), (1.70, 0.056)]
    loft("neck", [ellipse(V((0, 0.008, z)), V((r, 0, 0)), V((0, r, 0)), 28) for z, r in neck], "Skin",
         neck_w)
    nose()
    for s in (1, -1):
        eye(s)
    lips()
    ears()


# ---------- волосы: пряди-карточки с нарисованными волосками ----------
CARDS = []
PARTING = math.radians(24)
HAIR_CENTER = V((0, 0.008, 1.775))


def hair_texture(folder, name, width, height, columns, strands, dense):
    """Рисует волоски с прозрачностью; корень сверху картинки, кончик снизу."""
    rng = np.random.default_rng(len(name) * 17)
    rgb = np.zeros((height, width, 3), np.float32)
    rgb[:] = np.array((30, 19, 12), np.float32) / 255
    alpha = np.zeros((height, width), np.float32)
    cw = width / columns
    x_all = np.arange(width)
    s = np.linspace(0, 1, height)          # 0 корень, 1 кончик
    for c in range(columns):
        for _ in range(strands):
            x0 = rng.uniform(0.06, 0.94)
            tip = 0.5 + (x0 - 0.5) * rng.uniform(0.25, 0.8)
            length = rng.uniform(0.9, 1.0) if dense else rng.uniform(0.55, 1.0)
            phase, amp = rng.uniform(0, 6.3), rng.uniform(0.005, 0.035)
            shade = rng.uniform(0.55, 1.0) if rng.random() > 0.14 else rng.uniform(1.3, 2.0)
            color = np.array((62, 39, 24), np.float32) / 255 * shade
            half = rng.uniform(0.7, 1.7)
            rows = int(length * (height - 1))
            u = s[:rows] / length
            xs = (c + x0 + (tip - x0) * u ** 2 + amp * np.sin(phase + s[:rows] * 7.5)) * cw
            shine = 1 + 0.45 * np.exp(-((s[:rows] - 0.34 - 0.05 * np.sin(phase)) / 0.09) ** 2)
            thick = half * (1 - 0.65 * u ** 3)
            fade = np.clip((1 - u) * 5, 0, 1)
            root = np.ones(rows) if dense else np.clip((s[:rows] - rng.uniform(0, 0.13)) / 0.07, 0, 1)
            for row in range(rows):
                lo, hi = max(int(xs[row] - 3), int(c * cw)), min(int(xs[row] + 4), int((c + 1) * cw))
                if hi <= lo:
                    continue
                cover = np.clip(thick[row] + 0.5 - np.abs(x_all[lo:hi] - xs[row]), 0, 1) * (0.35 + 0.65 * fade[row]) * root[row]
                line = height - 1 - row            # Blender хранит строки снизу вверх
                rgb[line, lo:hi] += (np.clip(color * shine[row], 0, 1) - rgb[line, lo:hi]) * cover[:, None]
                alpha[line, lo:hi] = np.maximum(alpha[line, lo:hi], cover)
    if dense:  # основа под прядями: сплошная, с рваным краем у линии роста
        edge = (rng.random(width // 4).repeat(4) * 0.13)[None, :]
        v = np.linspace(0, 1, height)[:, None]
        alpha = np.where(v > 0.06 + edge, 1.0, alpha * (v > 0.01)).astype(np.float32)
    image = bpy.data.images.new(name, width, height, alpha=True)
    image.pixels.foreach_set(np.dstack((rgb, alpha)).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(folder, name + ".png")
    image.file_format = "PNG"
    image.save()
    return image


def hair_material(name, image):
    m = material(name, (0.025, 0.014, 0.008), 0, 0.46)
    nodes, links = m.node_tree.nodes, m.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    b = nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.6
    links.new(tex.outputs["Color"], b.inputs["Base Color"])
    links.new(tex.outputs["Alpha"], b.inputs["Alpha"])
    b.inputs["Specular IOR Level"].default_value = 0.1


def textured(name, verts, faces, uvs, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    layer = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        poly.use_smooth = True
        for li in poly.loop_indices:
            layer.data[li].uv = uvs[me.loops[li].vertex_index]
    me.materials.append(MATS[mat])
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.vertex_groups.new(name="Head").add(range(len(verts)), 1.0, "REPLACE")
    CARDS.append(o)


def card(points, width, column, segments=9, lift=0.2, taper=0.45):
    """Изогнутая лента вдоль сплайна."""
    dense = spline(points, 12)
    pts = [dense[round(i * (len(dense) - 1) / (segments - 1))] for i in range(segments)]
    verts, uvs, faces = [], [], []
    for i, p in enumerate(pts):
        s = i / (segments - 1)
        tangent = (pts[min(i + 1, segments - 1)] - pts[max(i - 1, 0)]).normalized()
        out = (p - HAIR_CENTER).normalized()
        side = tangent.cross(out).normalized()
        half = width * 0.5 * (1 - taper * s ** 2)
        for k, f in ((-1, 0.02), (0, 0.5), (1, 0.98)):
            verts.append(p + side * (k * half) + out * (half * lift * (1 - abs(k))))
            uvs.append(((column + f) / 4, 0.995 - 0.99 * s))
    for i in range(segments - 1):
        for k in range(2):
            a = i * 3 + k
            faces.append((a, a + 1, a + 4, a + 3))
    textured("card", verts, faces, uvs, "HairCards")


def hairline(a):
    deg = abs(math.degrees(a))
    return lerp_table([(0, 1.838), (30, 1.836), (48, 1.826), (64, 1.800), (80, 1.797), (100, 1.789),
                       (118, 1.716), (180, 1.680)], deg)[0]


def wrap(a):
    return (a + math.pi) % (2 * math.pi) - math.pi


def hair():
    n, rows = 64, 18
    verts, uvs, faces = [], [], []
    for r in range(rows + 1):
        for i in range(n + 1):
            a = wrap(-math.pi + 2 * math.pi * i / n) if 0 < i < n else (-math.pi if i == 0 else math.pi)
            z = hairline(a) - 0.004 + (1.8956 - hairline(a) + 0.004) * r / rows
            grow = 0.0035 * clamp(r / 3 + 0.35) + 0.0016 * math.sin(a * 17 + z * 110) * clamp((rows - r) / 4)
            verts.append(skull_point(a, z, grow))
            uvs.append((5 * i / n, 0.995 * r / rows))
    for r in range(rows):
        for i in range(n):
            a = r * (n + 1) + i
            faces.append((a, a + 1, a + n + 2, a + n + 1))
    textured("cap", verts, faces, uvs, "HairCap")
    top = [skull_point(2 * math.pi * i / 64, 1.8956, 0.0035) for i in range(64)] + [V((0, 0.005, 1.9022))]
    textured("cap_top", top, [(i, (i + 1) % 64, 64) for i in range(64)],
             [(i / 64, 0.9) for i in range(64)] + [(0.5, 0.99)], "HairCap")

    random.seed(23)
    column = lambda: random.randrange(4)
    # боковые и затылочные пряди: три слоя, волна и зачёс назад
    for layer, count, base, long in ((0, 70, 0.0055, 1.0), (1, 80, 0.0105, 0.9), (2, 55, 0.0150, 0.75)):
        for i in range(count):
            side = 1 if i % 2 else -1
            a = side * math.radians(random.uniform(58, 180))
            z0 = random.uniform(1.835, 1.892)
            z1 = z0 - (z0 - (hairline(a) - random.uniform(0.006, 0.026))) * long * random.uniform(0.85, 1.1)
            sweep = side * random.uniform(0.12, 0.42)
            phase = random.uniform(-0.8, 0.8) + a * 2.2
            wave = random.uniform(0.11, 0.22)
            pts = []
            for k in range(6):
                s = k / 5
                aa = a + sweep * s + wave * math.sin(phase + s * 7.0) * s
                grow = base * (0.45 + 0.75 * math.sin(math.pi * min(s * 0.8 + 0.1, 1))) \
                    + 0.0055 * math.sin(phase + s * 8.5) * s + (0.006 * s ** 3 if layer == 2 else 0)
                pts.append(skull_point(aa, z0 + (z1 - z0) * s, max(grow, 0.003)))
            card(pts, random.uniform(0.017, 0.027), column())
    # волосы от пробора: надо лбом расходятся в стороны и уходят за виски
    for side, reach in ((1, 66), (-1, 100)):
        for i in range(46):
            t = random.random()
            a0 = PARTING + side * math.radians(random.uniform(0, 6))
            z0 = 1.8385 + 0.056 * t
            a1 = side * math.radians(random.uniform(74, 112))
            z1 = random.uniform(1.772, 1.815) + 0.045 * t
            lift = random.uniform(0.006, 0.017) * (1.15 if side < 0 else 0.9)
            phase = random.uniform(0, 6.3)
            pts = []
            for k in range(6):
                s = k / 5
                aa = a0 + (a1 - a0) * s ** 0.9 + 0.09 * math.sin(phase + s * 7) * s
                zz = z0 + (z1 - z0) * s ** 1.7 + 0.0065 * math.sin(phase + s * 9) * s
                pts.append(skull_point(aa, min(zz, 1.8945), 0.0045 + lift * math.sin(math.pi * (0.08 + 0.78 * s))))
            card(pts, random.uniform(0.013, 0.022), column(), 10)
    # макушка
    for i in range(80):
        a = random.uniform(-math.pi, math.pi)
        a2 = a + random.uniform(0.3, 0.9) * (1 if wrap(a - PARTING) > 0 else -1)
        pts = [skull_point(a, 1.8945, 0.0052), skull_point((a + a2) / 2, 1.884, random.uniform(0.008, 0.015)),
               skull_point(a2, random.uniform(1.842, 1.868), random.uniform(0.007, 0.014))]
        card(pts, random.uniform(0.017, 0.026), column(), 7)
    for i in range(34):  # завиток на самой макушке
        a = 2 * math.pi * i / 34 + random.uniform(-0.1, 0.1)
        pts = [V((random.uniform(-0.005, 0.005), 0.005 + random.uniform(-0.005, 0.005), 1.9040)),
               skull_point(a + 0.25, 1.8915, 0.0100), skull_point(a + 0.65, random.uniform(1.862, 1.878), 0.0120)]
        card(pts, random.uniform(0.016, 0.022), column(), 7, 0.15, 0.4)
    # мягкий край у висков и на затылке
    for i in range(70):
        a = math.radians(random.uniform(62, 180)) * random.choice((1, -1))
        z = hairline(a)
        pts = [skull_point(a, z + 0.016, 0.0042), skull_point(a * 1.01, z + 0.002, 0.0052),
               skull_point(a * 1.025, z - random.uniform(0.008, 0.018), random.uniform(0.004, 0.011))]
        card(pts, random.uniform(0.007, 0.012), column(), 5, 0.1, 0.7)
    facial_hair()


class Strands:
    """Копит тонкие плоские волоски, сужающиеся к кончику, в один меш на материал."""

    def __init__(self):
        self.data = {}

    def add(self, points, width, mat):
        verts, faces = self.data.setdefault(mat, ([], []))
        pts = spline(points, 3)
        pts = [pts[0], pts[len(pts) // 3], pts[2 * len(pts) // 3], pts[-1]]
        first = len(verts)
        for i, p in enumerate(pts):
            tangent = (pts[min(i + 1, 3)] - pts[max(i - 1, 0)]).normalized()
            out = (p - V((0, 0.012, p.z))).normalized()
            side = tangent.cross(out).normalized()
            half = width * 0.5 * (1.0, 0.85, 0.55, 0.06)[i]
            verts.extend((p - side * half, p + side * half))
        for i in range(3):
            a = first + i * 2
            quad = (a, a + 1, a + 3, a + 2)
            normal = (verts[a + 1] - verts[a]).cross(verts[a + 2] - verts[a])
            if normal.dot(verts[a] - V((0, 0.012, verts[a].z))) < 0:
                quad = quad[::-1]
            faces.append(quad)

    def build(self):
        for mat, (verts, faces) in self.data.items():
            make("fuzz", verts, faces, mat, HEAD, FUZZ)


FUZZ = []


def on_face(x, z, off):
    return V((x, face_y(x, z) - off, z))


def facial_hair():
    hairs = Strands()
    rnd = random.uniform
    tone = lambda: "Hair" if random.random() < 0.72 else "HairWarm"
    for s in (1, -1):
        # брови: у переносицы растут вверх, дальше ложатся вдоль дуги и к хвосту опускаются
        arch = [(0.0120, 1.7843), (0.027, 1.7884), (0.044, 1.7893), (0.059, 1.7838)]
        for i in range(450):
            u = random.random() ** 0.95
            x = 0.0118 + 0.047 * u + rnd(-0.0008, 0.0008)
            thick = lerp_table([(0, 0.0027), (0.35, 0.0029), (0.75, 0.0019), (1, 0.0006)], u)[0]
            z = lerp_table(arch, x)[0] + random.gauss(0, thick * 0.5)
            angle = math.radians(lerp_table([(0, 78), (0.18, 45), (0.5, 20), (0.75, 0), (1, -22)], u)[0] + rnd(-13, 13))
            length = rnd(0.0042, 0.0072) * (1 - 0.25 * u)
            dx, dz = math.cos(angle) * length, math.sin(angle) * length
            hairs.add([on_face(s * x, z, 0.0002), on_face(s * (x + dx * 0.5), z + dz * 0.55, rnd(0.0009, 0.0015)),
                       on_face(s * (x + dx), z + dz * 0.9, rnd(0.0006, 0.0014))], rnd(0.00025, 0.00040), "Hair")
        # усы лёгкие и короткие: над губой, волоски вниз и чуть в стороны
        for i in range(330):
            x = rnd(0.0, 0.0265)
            low = upper_lip_top(x) + 0.0004
            z = rnd(low, max(1.7160 - x * 0.12, low + 0.002))
            if x > 0.020 and random.random() < 0.5:
                continue
            length = rnd(0.0030, 0.0052)
            dx = s * length * rnd(0.15, 0.45)
            hairs.add([on_face(s * x, z, 0.0002), on_face(s * x + dx * 0.5, z - length * 0.55, rnd(0.0008, 0.0014)),
                       on_face(s * x + dx, z - length, rnd(0.0006, 0.0012))], rnd(0.00024, 0.00036), tone())
        # бакенбарды: короткие, переходят в бороду
        for i in range(800):
            z = rnd(1.705, 1.800)
            front = lerp_table([(1.705, 78), (1.745, 79), (1.775, 81), (1.800, 83)], z)[0]
            a = rnd(front, 93)
            if (a < front + 3 or z > 1.790) and random.random() < 0.55:
                continue
            length = rnd(0.0040, 0.0070)
            drift = rnd(-3.0, 1.0)
            hairs.add([skull_point(s * math.radians(a), z, 0.0002),
                       skull_point(s * math.radians(a + drift * 0.5), z - length * 0.55, rnd(0.0010, 0.0020)),
                       skull_point(s * math.radians(a + drift), z - length, rnd(0.0008, 0.0020))],
                      rnd(0.00030, 0.00048), tone())
    # короткая борода по челюсти и подбородку
    top = [(0, 1.6870), (14, 1.6885), (20, 1.6940), (28, 1.7020), (40, 1.7100), (55, 1.7190), (70, 1.7310),
           (88, 1.7450), (96, 1.7200), (102, 1.6950)]
    beard_tone = lambda: "Hair" if random.random() < 0.5 else "HairWarm"
    placed = 0
    while placed < 6800:
        a = rnd(-102, 102)
        z = rnd(1.656, 1.745)
        edge = lerp_table(top, abs(a))[0]
        if z > edge or (z > edge - 0.005 and random.random() < 0.5):
            continue
        placed += 1
        length = rnd(0.0035, 0.0065)
        drift = rnd(-2.0, 2.0) - 3.0 * math.copysign(1, a) * (abs(a) > 30)
        end = max(z - length, 1.6555)
        out = 0.0011 + max(1.6555 - (z - length), 0) * 0.6   # под подбородком волос отходит от кожи
        hairs.add([skull_point(math.radians(a), z, 0.0002),
                   skull_point(math.radians(a + drift * 0.5), (z + end) / 2, out + rnd(0.0002, 0.0010)),
                   skull_point(math.radians(a + drift), end, out + rnd(0.0004, 0.0014))],
                  rnd(0.00028, 0.00046), beard_tone())
    # лёгкая щетина на подбородке, челюсти и над губой
    placed = 0
    while placed < 1100:
        x, z = rnd(-0.050, 0.050), rnd(1.664, 1.723)
        lips = abs(x) < 0.027 and 1.687 < z < upper_lip_top(x) + 0.0005
        upper = abs(x) < 0.034 and 1.707 <= z < 1.723 - abs(x) * 0.2
        jaw = z < 1.689 + max(abs(x) - 0.028, 0) * 0.7
        if lips or not (upper or jaw) or abs(x) > lerp_table(SKULL, z)[0] * 0.9:
            continue
        placed += 1
        hairs.add([on_face(x, z, 0.0001), on_face(x * 1.01, z - 0.0007, 0.0006), on_face(x * 1.02, z - 0.0013, 0.0007)],
                  0.00020, "Stubble")
    hairs.build()


def hair_object():
    o = join("Hair", CARDS)
    # нормали наружу от головы: свет ложится на причёску цельно, а не по отдельным лентам
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.normals_split_custom_set_from_vertices(
        [((v.co - HAIR_CENTER).normalized() + V((0, 0, 0.05))).normalized() for v in o.data.vertices])
    return o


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


GLASSES = []


def glasses():
    """Прямоугольные очки: тонкая металлическая оправа, тёмная верхняя дужка, стёкла."""
    glass = material("Glass", (0.80, 0.84, 0.86), 0, 0.04)
    glass.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.10
    cz, hw, hh = 1.7665, 0.0255, 0.0168
    bridge_y = face_y(0, 1.776) - 0.0105
    for s in (1, -1):
        cx = s * 0.0328
        yc = min(face_y(cx, 1.786) - 0.0095, bridge_y + 0.0015)

        def at(x, z, off=0.0):
            return V((x, yc + 0.09 * max(s * (x - cx), 0) + 0.03 * max(-s * (x - cx), 0) - off, z))

        ring = [at(p.x, p.z) for p in ellipse(V((cx, 0, cz)), V((hw, 0, 0)), V((0, 0, hh)), 48, 5)]
        tube("rim", ring + ring[:1], [0.00085], "FrameMetal", HEAD, 6, 1, 0, GLASSES)
        upper = [p for p in ring if p.z > cz + hh * 0.45]
        upper.sort(key=lambda p: p.x)
        tube("brow_bar", [p + V((0, -0.0006, 0.0006)) for p in upper], [0.0011, 0.0019, 0.0019, 0.0016],
             "Frame", HEAD, 8, 0.65, 2, GLASSES)
        centre = at(cx, cz)
        make("lens", ring + [centre], [(i, (i + 1) % 48, 48) for i in range(48)], "Glass", HEAD, GLASSES)
        # дужка: от петли вдоль виска поверх уха и вниз за ухо
        hinge = at(cx + s * hw, cz + 0.0085)
        temple = [hinge, hinge + V((s * 0.004, 0.006, 0.0)), skull_point(s * math.radians(64), 1.7785, 0.0030),
                  skull_point(s * math.radians(82), 1.7790, 0.0028), skull_point(s * math.radians(102), 1.7790, 0.0026),
                  skull_point(s * math.radians(114), 1.7720, 0.0024), skull_point(s * math.radians(121), 1.7590, 0.0022)]
        tube("temple", temple, [0.0011, 0.0010, 0.0009, 0.0009, 0.0012], "Frame", HEAD, 8, 0.6, 5, GLASSES)
        ball("hinge", hinge + V((s * 0.0015, 0.0015, 0)), (0.0024, 0.0030, 0.0022), "Frame", HEAD, 10, 6, GLASSES)
    tube("bridge", [V((-0.0079, bridge_y + 0.0004, 1.7765)), V((0, bridge_y - 0.0004, 1.7790)),
                    V((0.0079, bridge_y + 0.0004, 1.7765))], [0.0010], "FrameMetal", HEAD, 6, 1, 4, GLASSES)


def collar_ring(z_front, z_back, r, n=40):
    """Кольцо вокруг шеи: спереди ниже, сзади выше, как у стоячего воротничка."""
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n  # 0 — спереди
        z = z_front + (z_back - z_front) * (0.5 - 0.5 * math.cos(a))
        pts.append(V((r * math.sin(a), 0.008 - r * math.cos(a), z)))
    return pts


def thicken(o, thickness, weights):
    mod = o.modifiers.new("thick", "SOLIDIFY")
    mod.thickness, mod.offset = thickness, 0
    apply_modifier(o, mod)
    reweight(o, weights)


def neckwear():
    w, neck = torso_w, rigid("UpperChest")
    # стойка воротничка: сзади почти до затылка, спереди ниже подбородка
    stand = [collar_ring(*v) for v in ((1.575, 1.575, 0.0620), (1.610, 1.622, 0.0578), (1.640, 1.664, 0.0563),
                                       (1.646, 1.672, 0.0570))]
    loft("collar_stand", stand, "Shirt", neck, caps=False)
    top_front, top_back, top_r = 1.646, 1.672, 0.0570

    def top(a, out):
        z = top_front + (top_back - top_front) * (0.5 - 0.5 * math.cos(a))
        r = top_r + out
        return V((r * math.sin(a), 0.008 - r * math.cos(a), z))

    for s in (1, -1):  # уголки воротничка: отогнуты от линии сгиба вниз и наружу
        rows = []
        for j in range(7):
            v = j / 6
            row = []
            for i in range(9):
                u = i / 8
                fold = top(s * (0.12 + 0.62 * u), 0.0018)
                edge = V((s * (0.011 + 0.026 * u), -0.0585 - 0.011 * u, 1.629 - 0.006 * u))
                p = fold.lerp(edge, v ** 0.85)
                p.y -= 0.0035 * math.sin(math.pi * v) * (1 - 0.5 * u)  # отгиб чуть пухлый
                row.append(p)
            rows.append(row)
        thicken(loft("collar_wing", rows, "Shirt", neck, closed=False), 0.0014, neck)
    # платок: лента вокруг стойки, мягко выпуклая
    band = [collar_ring(*v) for v in ((1.584, 1.598, 0.0636), (1.601, 1.615, 0.0651), (1.618, 1.632, 0.0602))]
    loft("cravat_band", band, "Cravat", neck, caps=False)
    ball("knot", torso_point(0, 1.580, 0.011), (0.023, 0.015, 0.019), "Cravat", w, 20, 12)
    # широкое полотно платка: от узла расширяется, пышное в середине, складки сходятся к узлу
    width = [(0.0, 0.018), (0.22, 0.034), (0.55, 0.041), (0.85, 0.036), (1.0, 0.021)]
    rows = []
    for r in range(25):
        t = r / 24
        z = 1.566 - 0.154 * t
        half = lerp_table(width, t)[0]
        row = []
        for c in range(17):
            k = -1 + 2 * c / 16
            x = half * k + 0.004 * math.sin(2.5 * t)
            puff = 0.016 * math.sin(math.pi * min(t * 1.15, 1.0)) ** 0.7 * (1 - k * k) ** 0.5
            pleat = 0.0032 * math.sin(k * 3.2 * math.pi + 1.3) * smooth(0.05, 0.35, t) * (1 - 0.4 * t)
            row.append(torso_point(x, z, 0.012 + puff + pleat))
        rows.append(row)
    thicken(loft("cravat", rows, "Cravat", w, closed=False), 0.003, w)
    # круглая золотая брошь на узле платка
    brooch = torso_point(0, 1.578, 0.026)
    tube("brooch", [brooch + V((0, 0.003, 0)), brooch + V((0, -0.002, 0))], [0.0145], "Gold", w, 24, 1, 0)
    ball("brooch_dome", brooch + V((0, -0.002, 0)), (0.0105, 0.0035, 0.0105), "Gold", w, 18, 8)
    for i in range(10):
        a = 2 * math.pi * i / 10
        ball("brooch_bead", brooch + V((0.0128 * math.cos(a), -0.0022, 0.0128 * math.sin(a))),
             (0.0018, 0.0014, 0.0018), "Gold", w, 6, 4)

# ---------- скелет ----------
def skeleton():
    arm = bpy.data.armatures.new("Arthur_Rig")
    rig = bpy.data.objects.new("Arthur_Rig", arm)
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
        bone(n + "Shoulder", (s * 0.030, 0, 1.485), (s * 0.160, 0, 1.488), "UpperChest")
        bone(n + "UpperArm", (s * 0.160, 0, 1.488), (s * 0.455, 0.008, 1.50), n + "Shoulder")
        bone(n + "LowerArm", (s * 0.455, 0.008, 1.50), (s * 0.722, 0, 1.50), n + "UpperArm")
        bone(n + "Hand", (s * 0.722, 0, 1.50), (s * 0.815, 0, 1.50), n + "LowerArm")
        bone(n + "UpperLeg", (s * 0.085, 0, 0.96), (s * 0.093, -0.008, 0.53), "Hips")
        bone(n + "LowerLeg", (s * 0.093, -0.008, 0.53), (s * 0.096, 0.008, 0.095), n + "UpperLeg")
        bone(n + "Foot", (s * 0.096, 0.008, 0.095), (s * 0.097, -0.095, 0.03), n + "LowerLeg")
        bone(n + "Toes", (s * 0.097, -0.095, 0.03), (s * 0.097, -0.175, 0.025), n + "Foot")
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def join(name, objects):
    if any(o.data.uv_layers for o in objects):
        for o in objects:
            if not o.data.uv_layers:
                o.data.uv_layers.new(name="UVMap")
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
    o = join("Arthur_Cane", parts)
    o.vertex_groups.clear()
    return o


def build(folder):
    materials()
    eye_material(eye_texture(folder))
    lip_material(lip_texture(folder))
    hair_material("HairCards", hair_texture(folder, "Arthur_HairStrands", 1024, 1024, 4, 105, False))
    hair_material("HairCap", hair_texture(folder, "Arthur_HairBase", 512, 512, 1, 620, True))
    torso()
    pelvis()
    tails()
    legs()
    arms()
    clothes()
    coat()
    head()
    face_skin()
    hair()
    neckwear()
    glasses()          # цилиндра и трости у босса нет
    rig = skeleton()
    body = join("Body", PARTS)
    specs = join("Glasses", GLASSES)
    skin(specs, rig)
    locks = hair_object()
    skin(locks, rig)
    fuzz = join("FacialHair", FUZZ)
    skin(fuzz, rig)
    skin(body, rig)
    return rig, body, locks, fuzz, specs


# ---------- экспорт ----------
TO_UNITY = Matrix.Rotation(math.radians(-90), 4, "X")


def export(path, objects, matrix=TO_UNITY):
    # Оси переводим в Unity сами, чтобы у объектов и костей не появлялись повороты.
    for o in objects:
        o.data.transform(matrix)
    bpy.context.view_layer.update()
    # картинки в FBX не кладём: экспортёр пишет в него полный путь на диске.
    # В Unity текстуры и материалы лежат отдельно и назначены в настройках импорта.
    saved = [(node, node.image) for m in bpy.data.materials if m.node_tree
             for node in m.node_tree.nodes if node.type == "TEX_IMAGE"]
    for node, _ in saved:
        node.image = None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_armature_deform_only=True, bake_anim=False, path_mode="STRIP")
    for node, image in saved:
        node.image = image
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


def previews(folder, rig):
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.23, 0.21, 0.19, 1)
    for pos, energy, color, size in (((-1.6, -1.9, 2.8), 85, (1.0, 0.92, 0.82), 1.2),
                                     ((2.0, -1.2, 1.4), 30, (0.78, 0.85, 1.0), 1.5),
                                     ((1.0, 1.8, 2.5), 90, (1.0, 0.78, 0.55), 0.8),
                                     ((-1.8, 1.2, 1.6), 40, (0.65, 0.75, 1.0), 1.0),
                                     ((0.2, -2.2, 1.75), 18, (1.0, 0.94, 0.88), 1.2)):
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
    scene.cycles.samples = 64
    scene.cycles.transparent_max_bounces = 96
    scene.cycles.use_denoising = True

    def shot(name, direction, target, scale, size):
        cam.type, cam.ortho_scale = "ORTHO", scale
        look(camera, target + V(direction).normalized() * 4, target)
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)

    shot("face", (-0.35, -1, 0.02), V((0, 0, 1.76)), 0.40, (900, 900))
    shot("face_front", (0, -1, 0.0), V((0, 0, 1.76)), 0.34, (900, 900))
    shot("profile", (-1, -0.02, 0.0), V((0, -0.03, 1.745)), 0.20, (900, 900))
    shot("lips", (-0.28, -1, -0.05), V((0, -0.08, 1.703)), 0.095, (1000, 700))
    # поза с эскиза: руки опущены вдоль тела
    for s, n in ((1, "Left"), (-1, "Right")):
        turn(rig, n + "Shoulder", "Y", s * 5)
        turn(rig, n + "UpperArm", "Y", s * 75)
        turn(rig, n + "LowerArm", "Y", -s * 2)
    target = V((0, 0, 1.0))
    shot("front", (0, -1, 0.02), target, 2.15, (800, 1300))
    shot("angle", (-0.65, -1, 0.12), target, 2.15, (800, 1300))
    shot("side", (-1, 0, 0), target, 2.15, (800, 1300))
    shot("back", (0, 1, 0.02), target, 2.15, (800, 1300))
    shot("bust", (-0.3, -1, 0.05), V((0, 0, 1.50)), 0.75, (900, 900))
    shot("detail_watch", (-0.2, -1, 0.1), V((0.03, 0, 1.18)), 0.25, (800, 800))
    shot("detail_shoe", (-0.7, -1, 0.35), V((0.097, -0.06, 0.08)), 0.30, (800, 600))
    # проверка сгибов
    turn(rig, "LeftUpperLeg", "X", -42)
    turn(rig, "LeftLowerLeg", "X", 55)
    turn(rig, "RightUpperLeg", "X", 22)
    turn(rig, "Spine", "X", 8)
    shot("walk", (-1, -0.45, 0.08), target, 2.15, (800, 1300))
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    fbx = os.path.abspath(args[0])
    os.makedirs(fbx, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rig, body, locks, fuzz, specs = build(fbx)
    export(os.path.join(fbx, "Arthur.fbx"), [rig, body, locks, fuzz, specs])
    for o in (body, locks, fuzz, specs):
        o.data.calc_loop_triangles()
        print("TRIANGLES", o.name, len(o.data.loop_triangles))
    loose = sum(1 for v in body.data.vertices if not v.groups)
    print("UNWEIGHTED", loose)
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        previews(out, rig)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "arthur.blend"))


main()