"""Строит револьвер Vanderbilt M.1879 по концепт-листу и экспортирует FBX.

Запуск:
  blender -b --factory-startup --python vanderbilt_revolver.py -- <папка FBX> [<папка превью и .blend>]

Контуры заданы в пикселях концепт-листа (вид сбоку). Дуло смотрит в -Y Blender,
в Unity это +Z. Начало координат там, где рука держит рукоять.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

PX = 0.273 / 1067.0          # метров в пикселе: общая длина 273 мм
ORIGIN = (215.0, 420.0)      # хват
CYL_PY, BARREL_PY = 250.0, 180.0
MM = 0.001


def P(px, py, x=0.0):
    """Пиксель концепта + смещение вбок (м) -> точка Blender."""
    return Vector((x, -(px - ORIGIN[0]) * PX, (ORIGIN[1] - py) * PX))


# ---------- материалы ----------
def material(name, color, metal=0.0, rough=0.5, glow=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if glow:
        b.inputs["Emission Color"].default_value = (*glow, 1)
        b.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*color, 1)
    m.metallic, m.roughness = metal, rough
    return m


# ---------- геометрия ----------
def new_object(name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.materials.append(mat)
    return o


def apply_modifiers(o):
    bpy.context.view_layer.objects.active = o
    for mod in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)


def bevel(o, width, segments=2):
    mod = o.modifiers.new("bevel", "BEVEL")
    mod.width, mod.segments = width, segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(35)
    apply_modifiers(o)


def cut(o, cutter):
    mod = o.modifiers.new("cut", "BOOLEAN")
    mod.operation, mod.object, mod.solver = "DIFFERENCE", cutter, "EXACT"
    apply_modifiers(o)
    bpy.data.objects.remove(cutter)


def smooth_outline(points, steps=5):
    """Catmull-Rom по замкнутому контуру; точка с третьим элементом 1 остаётся острой."""
    n, out = len(points), []
    for i in range(n):
        p0, p1, p2, p3 = (points[(i + k - 1) % n] for k in range(4))
        a, b = Vector(p1[:2]), Vector(p2[:2])
        before = a if len(p1) > 2 else Vector(p0[:2])
        after = b if len(p2) > 2 else Vector(p3[:2])
        m1, m2 = (b - before) * 0.5, (after - a) * 0.5
        count = 1 if len(p1) > 2 and len(p2) > 2 else steps
        for s in range(count):
            t = s / count
            t2, t3 = t * t, t * t * t
            v = (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * m1 + (-2 * t3 + 3 * t2) * b + (t3 - t2) * m2
            out.append((v.x, v.y))
    return out


def plate(name, outline, thickness, mat, edge=0.8 * MM, segments=2):
    """Контур вида сбоку, выдавленный на толщину."""
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new(P(px, py, -thickness / 2)) for px, py in outline])
    ext = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(thickness, 0, 0),
                        verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
    o = new_object(name, bm, mat)
    if edge:
        bevel(o, edge, segments)
    return o


def rod(name, start, end, radius, mat, sides=32, edge=0.0):
    d = end - start
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius, radius2=radius, depth=d.length)
    rot = d.to_track_quat("Z", "Y")
    for v in bm.verts:
        v.co = rot @ v.co + (start + end) / 2
    o = new_object(name, bm, mat)
    if edge:
        bevel(o, edge)
    return o


def along(name, px0, px1, py, radius, mat, sides=32, edge=0.0):
    return rod(name, P(px0, py), P(px1, py), radius, mat, sides, edge)


def disc(name, px, py, radius, half, mat, edge=0.5 * MM):
    return rod(name, P(px, py, -half), P(px, py, half), radius, mat, 28, edge)


def tube(name, points, radius, mat, cyclic=False):
    """Тонкий валик по 3D-точкам: гравировка, кольца, насечка."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = "3D", radius, 0, True
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for p, co in zip(sp.points, points):
        p.co = (*co, 1)
    sp.use_cyclic_u = cyclic
    o = bpy.data.objects.new(name, cu)
    bpy.context.collection.objects.link(o)
    cu.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH")
    return bpy.context.view_layer.objects.active


def ribbon(points, width):
    """Замкнутый контур полосы заданной ширины вдоль ломаной."""
    pts = [Vector(p) for p in points]
    left, right = [], []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector((-t.y, t.x)) * width / 2
        left.append(tuple(p + n))
        right.append(tuple(p - n))
    return left + right[::-1]


def open_curve(points, steps=6):
    pts = [Vector(p) for p in points]
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for s in range(steps):
            t = s / steps
            v = 0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                       + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t)
            out.append((v.x, v.y))
    out.append(tuple(pts[-1]))
    return out


def scroll(cx, cy, r, turn=1, start=0.0, length=1.6):
    """Завиток гравировки в пикселях."""
    out = []
    for i in range(22):
        t = i / 21
        a = start + turn * t * length * 2 * math.pi
        rr = r * (1 - 0.75 * t)
        out.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    return out


def join(name, objects, pivot):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    return o


def parent(child, to):
    # без parent inverse и поворотов: иначе экспорт FBX смещает вложенные объекты
    bpy.context.view_layer.update()
    local = child.matrix_world.translation - to.matrix_world.translation
    child.parent = to
    child.location = local


def empty(name, location):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.01
    e.location = location
    bpy.context.collection.objects.link(e)
    return e


# ---------- патроны ----------
def cartridge(name, tip, band, brass):
    """Патрон .45 вдоль +Z, донце в начале координат."""
    def lathe(n, profile, mat, sides=24):
        bm = bmesh.new()
        rings = [[bm.verts.new((r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides), z))
                  for i in range(sides)] for r, z in profile]
        for a, b in zip(rings, rings[1:]):
            for i in range(sides):
                bm.faces.new((a[i], a[(i + 1) % sides], b[(i + 1) % sides], b[i]))
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
        return new_object(n, bm, mat)

    case = lathe("case", [(6.5 * MM, 0), (6.5 * MM, 1.4 * MM), (5.6 * MM, 1.6 * MM), (5.9 * MM, 3 * MM),
                          (5.9 * MM, 23 * MM)], brass)
    bullet = lathe("bullet", [(5.7 * MM, 23 * MM), (5.7 * MM, 26 * MM), (5.3 * MM, 29 * MM), (4.4 * MM, 32 * MM),
                              (2.9 * MM, 34.2 * MM), (1.0 * MM, 35.3 * MM)], tip)
    parts = [case, bullet]
    if band:  # знак песочных часов на гильзе
        for turn in range(4):
            pts = [(-2.4, 17), (2.4, 17), (-2.4, 7), (2.4, 7)]
            dense = [(a[0] + (b[0] - a[0]) * k / 8, a[1] + (b[1] - a[1]) * k / 8)
                     for a, b in zip(pts, pts[1:] + pts[:1]) for k in range(8)]
            path = [Matrix.Rotation(turn * math.pi / 2, 3, "Z") @ Vector((x * MM, -math.sqrt(6.0 ** 2 - x ** 2) * MM, z * MM))
                    for x, z in dense]
            parts.append(tube("mark", path, 0.35 * MM, band, cyclic=True))
    return join(name, parts, Vector((0, 0, 0)))


# ---------- револьвер ----------
def build():
    steel = material("Vanderbilt_Steel", (0.045, 0.05, 0.062), 0.9, 0.32)
    dark = material("Vanderbilt_DarkSteel", (0.012, 0.012, 0.014), 0.8, 0.5)
    worn = material("Vanderbilt_WornSteel", (0.24, 0.21, 0.17), 1.0, 0.34)
    gold = material("Vanderbilt_Gold", (0.62, 0.40, 0.13), 1.0, 0.34)
    brass = material("Vanderbilt_Brass", (0.55, 0.34, 0.09), 1.0, 0.28)
    wood = material("Vanderbilt_Wood", (0.060, 0.022, 0.010), 0.0, 0.42)
    checker = material("Vanderbilt_Checkering", (0.095, 0.040, 0.019), 0.0, 0.6)

    # рамка с окном под барабан
    frame_outline = smooth_outline([
        (380, 157, 1), (412, 149, 1), (690, 149, 1), (704, 160, 1), (702, 232, 1), (697, 285), (668, 322),
        (615, 340), (565, 372), (520, 386), (440, 386), (390, 396), (352, 422), (318, 432, 1), (292, 385),
        (240, 343), (188, 306, 1), (190, 292, 1), (240, 291), (278, 270), (298, 232), (330, 196), (358, 170)])
    frame = plate("frame_body", frame_outline, 16 * MM, steel, 0)
    cut(frame, plate("window", [(409, 171), (588, 171), (588, 329), (409, 329)], 40 * MM, steel, 0))
    # прорезь под курок
    cut(frame, plate("slot", [(250, 120), (392, 120), (392, 200), (330, 235), (270, 285)], 8.6 * MM, steel, 0))
    bevel(frame, 1.1 * MM)
    body = [frame]

    # ствол с дульным срезом
    barrel = along("barrel", 696, 1137, BARREL_PY, 7.4 * MM, steel, 40, 0.5 * MM)
    cut(barrel, along("bore", 1040, 1160, BARREL_PY, 4.9 * MM, dark, 32))
    body.append(barrel)
    body.append(along("bore_end", 1040, 1043, BARREL_PY, 5.0 * MM, dark))
    body.append(along("barrel_collar", 696, 716, BARREL_PY, 8.1 * MM, steel, 40, 0.5 * MM))
    body.append(along("muzzle_band", 1118, 1132, BARREL_PY, 7.75 * MM, worn, 40, 0.25 * MM))
    body.append(plate("lug", [(696, 196), (852, 196), (852, 214), (838, 256), (696, 256)], 9 * MM, steel))
    body.append(plate("rib", [(696, 149), (860, 149), (872, 158), (696, 158)], 7 * MM, steel, 0.5 * MM))
    body.append(plate("front_sight", smooth_outline(
        [(1060, 158, 1), (1066, 118), (1076, 106), (1096, 106, 1), (1122, 158, 1)]), 3.2 * MM, worn, 0.5 * MM))
    body.append(plate("rear_sight", [(378, 160), (381, 139), (394, 139), (408, 152), (408, 158)], 7 * MM, worn, 0.4 * MM))
    body.append(along("axis_pin", 586, 705, CYL_PY, 3.2 * MM, worn))

    # спусковая скоба
    guard = open_curve([(374, 394), (373, 432), (394, 470), (438, 491), (494, 489), (535, 462), (551, 420), (546, 376)])
    body.append(plate("guard", ribbon(guard, 12), 8.5 * MM, steel))
    body.append(tube("guard_edge", [P(x, y, -4.4 * MM) for x, y in guard], 0.35 * MM, worn))

    # винты и ось переламывания
    for px, py, r in ((640, 277, 5.4), (470, 352, 2.6), (356, 398, 2.2), (668, 190, 1.7)):
        body.append(disc("screw", px, py, r * MM, 9.0 * MM, worn))
        body.append(disc("screw_cap", px, py, r * 0.55 * MM, 9.5 * MM, steel, 0.3 * MM))
        for side in (-1, 1):
            body.append(tube("notch", [P(px - r * 2, py + r * 2, side * 9.55 * MM),
                                       P(px + r * 2, py - r * 2, side * 9.55 * MM)], 0.28 * MM, dark))

    # гравировка на обеих щеках
    for side in (-1, 1):
        def line(pts, x=8.05, r=0.38, cyclic=False, mat=gold):
            body.append(tube("engraving", [P(px, py, side * x * MM) for px, py in pts], r * MM, mat, cyclic))

        # песочные часы
        line([(326, 292), (366, 292)], r=0.75)
        line([(326, 362), (366, 362)], r=0.75)
        line(open_curve([(331, 294), (333, 312), (344, 327), (333, 342), (331, 360)]), r=0.55)
        line(open_curve([(361, 294), (359, 312), (348, 327), (359, 342), (361, 360)]), r=0.55)
        line([(337, 312), (355, 312), (346, 323)], r=0.4, cyclic=True)
        line([(335, 357), (346, 341), (357, 357)], r=0.55, cyclic=True)
        # картуш вокруг
        line(open_curve([(346, 276), (318, 288), (310, 312), (320, 330), (306, 352), (316, 374), (346, 378),
                         (376, 372), (386, 350), (374, 330), (386, 306), (372, 284), (346, 276)]))
        for args in ((300, 318, 12, 1, 0), (396, 362, 13, -1, 3), (352, 262, 10, 1, 2), (300, 370, 11, -1, 1),
                     (392, 300, 8, 1, 4), (372, 398, 9, 1, 5)):
            line(scroll(*args), r=0.3)
        # узор на передней части и снизу рамки
        for args in ((612, 202, 11, 1, 0), (668, 212, 9, -1, 3), (610, 306, 12, -1, 1), (432, 358, 8, 1, 2),
                     (528, 356, 9, -1, 0), (575, 346, 8, 1, 3)):
            line(scroll(*args), r=0.28)
        line(open_curve([(420, 372), (455, 366), (485, 358), (515, 368), (550, 358), (590, 330), (620, 322)]), r=0.28)
        line(open_curve([(450, 160), (500, 165), (540, 157), (590, 164), (640, 156), (690, 164)]), r=0.25)
        line(open_curve([(600, 215), (630, 228), (660, 222), (692, 235)]), r=0.28)
        # подствольный прилив
        line([(702, 202), (846, 202), (842, 214), (832, 249), (702, 249)], 4.55, 0.3, True)
        line(open_curve([(712, 236), (735, 218), (758, 238), (782, 220), (806, 236), (826, 220)]), 4.55, 0.3)
        # лоза по стволу (повторяет его круглую поверхность)
        for phase, amp in ((0.0, 9.0), (math.pi, 6.0)):
            pts = []
            for i in range(90):
                px = 745 + i * 3.0
                dy = amp * math.sin(i * 0.33 + phase) * math.sin(math.pi * i / 89)
                x = math.sqrt(max(7.4 ** 2 - (dy * PX / MM) ** 2, 0)) + 0.02
                pts.append(P(px, BARREL_PY + 4 + dy, side * x * MM))
            body.append(tube("vine", pts, 0.24 * MM, gold))

    # накладка рукояти
    grip_outline = smooth_outline([
        (186, 303, 1), (240, 331), (292, 374), (324, 420, 1), (298, 446), (265, 492), (240, 548), (224, 606),
        (222, 647, 1), (203, 664), (140, 661), (88, 646), (68, 622, 1), (78, 566), (106, 498), (130, 430),
        (134, 372), (150, 328)])
    grip = [plate("wood", grip_outline, 29 * MM, wood, 7 * MM, 4)]
    core = ribbon(open_curve([(188, 298), (157, 324), (138, 372), (134, 432), (110, 498), (82, 568), (72, 622),
                              (92, 647), (140, 662), (204, 665), (224, 646)]), 9)
    body.append(plate("backstrap", core, 17 * MM, steel, 1.2 * MM))

    zones = [[(160, 360), (222, 354), (292, 412), (254, 462), (222, 455), (150, 458), (148, 410)],
             [(140, 548), (180, 556), (232, 540), (212, 610), (208, 645), (140, 646), (92, 632), (98, 585)]]
    for side in (-1, 1):
        def gline(pts, x=14.55, r=0.3, cyclic=False, mat=checker):
            grip.append(tube("grip_line", [P(px, py, side * x * MM) for px, py in pts], r * MM, mat, cyclic))

        for zone in zones:
            gline(zone, r=0.45, cyclic=True)
            for angle in (math.radians(38), math.radians(-38)):
                d, n = Vector((math.cos(angle), math.sin(angle))), Vector((-math.sin(angle), math.cos(angle)))
                values = [n.dot(Vector(p)) for p in zone]
                offset = min(values) + 6
                while offset < max(values):
                    hits = []
                    for a, b in zip(zone, zone[1:] + zone[:1]):
                        va, vb = n.dot(Vector(a)) - offset, n.dot(Vector(b)) - offset
                        if va * vb < 0:
                            hits.append(Vector(a).lerp(Vector(b), va / (va - vb)))
                    hits.sort(key=d.dot)
                    for a, b in zip(hits[::2], hits[1::2]):
                        gline([tuple(a), tuple(b)], r=0.27)
                    offset += 8.5
        # медальон с монограммой
        grip.append(rod("medal", P(168, 503, side * 13.8 * MM), P(168, 503, side * 15.1 * MM), 8.4 * MM, gold, 32, 0.4 * MM))
        grip.append(rod("medal_in", P(168, 503, side * 14.5 * MM), P(168, 503, side * 15.3 * MM), 6.8 * MM, dark, 32))
        letter = [(154, 520), (158, 486), (168, 506), (178, 486), (182, 520)]
        if side > 0:
            letter = [(336 - x, y) for x, y in letter]
        gline(letter, 15.45, 0.65, mat=gold)
        for dx, dy in ((0, -39), (39, 0), (0, 39), (-39, 0)):
            gline([(168 + dx * 0.82, 503 + dy * 0.82), (168 + dx, 503 + dy)], 14.7, 0.9, mat=gold)
        # винт щеки
        grip.append(rod("grip_screw", P(213, 405, side * 13.6 * MM), P(213, 405, side * 15.2 * MM), 3.6 * MM, gold, 24, 0.4 * MM))
        gline([(204, 396), (222, 414)], 15.25, 0.4, mat=dark)

    # антабка
    body.append(disc("stud", 156, 668, 3.4 * MM, 3.4 * MM, brass))
    ring = [P(158 + 27 * math.cos(i / 36 * 2 * math.pi), 698 + 27 * math.sin(i / 36 * 2 * math.pi)) for i in range(36)]
    lanyard = tube("ring", ring, 1.9 * MM, brass, cyclic=True)

    # барабан: 6 камор, долы, латунный пояс
    axis = P(498, CYL_PY)
    drum = along("drum", 412, 585, CYL_PY, 19.8 * MM, steel, 60, 0.9 * MM)
    chambers = []
    for i in range(6):
        a = math.radians(90 + 60 * i)
        offset = Vector((math.cos(a), 0, math.sin(a))) * 12.6 * MM
        chambers.append(offset)
        cut(drum, rod("hole", P(395, CYL_PY) + offset, P(600, CYL_PY) + offset, 5.5 * MM, dark, 24))
        b = a + math.radians(30)
        out = Vector((math.cos(b), 0, math.sin(b))) * 23.4 * MM
        cut(drum, rod("flute", P(472, CYL_PY) + out, P(620, CYL_PY) + out, 5.8 * MM, steel, 24, 5 * MM))
    drum_parts = [drum]
    for px0, px1, r, mat in ((414, 424, 20.15, brass), (438, 442, 20.05, worn)):
        band = along("band", px0, px1, CYL_PY, r * MM, mat, 60)
        cut(band, along("band_hole", px0 - 5, px1 + 5, CYL_PY, 18.9 * MM, mat, 60))
        drum_parts.append(band)
    drum_parts.append(along("star", 406, 413, CYL_PY, 5.5 * MM, worn, 12, 0.4 * MM))
    cylinder = join("Cylinder", drum_parts, axis)

    normal = material("Ammo_Lead", (0.09, 0.09, 0.1), 0.9, 0.4)
    blue = material("Ammo_Temporal", (0.20, 0.55, 0.75), 0.3, 0.2, (0.15, 0.65, 1.0), 0.8)
    violet = material("Ammo_Echo", (0.30, 0.08, 0.55), 0.3, 0.2, (0.55, 0.10, 1.0), 0.8)
    blue_mark = material("Ammo_TemporalMark", (0.2, 0.6, 0.8), 0.0, 0.4, (0.2, 0.75, 1.0), 4.0)
    violet_mark = material("Ammo_EchoMark", (0.4, 0.1, 0.7), 0.0, 0.4, (0.6, 0.15, 1.0), 4.0)
    ammo = [cartridge("Ammo_Normal", normal, None, brass),
            cartridge("Ammo_Temporal", blue, blue_mark, brass),
            cartridge("Ammo_Echo", violet, violet_mark, brass)]

    rounds = []
    for i, offset in enumerate(chambers):
        r = ammo[0].copy()
        r.data = ammo[0].data.copy()
        r.name = r.data.name = "Round_%d" % (i + 1)
        bpy.context.collection.objects.link(r)
        r.data.transform(Matrix.Rotation(math.radians(90), 4, "X"))   # +Z патрона -> -Y (к дулу)
        r.location = P(409, CYL_PY) + offset
        rounds.append(r)

    hammer = join("Hammer", [
        plate("hammer_body", smooth_outline([
            (372, 168, 1), (352, 150), (325, 142), (300, 130), (268, 128, 1), (266, 142, 1), (292, 146),
            (316, 164), (322, 188), (305, 222), (278, 262, 1), (305, 278, 1), (350, 236), (384, 200, 1)]),
            7.6 * MM, worn, 0.9 * MM),
        tube("spur", [P(272, 128, -3.4 * MM), P(272, 128, 3.4 * MM)], 0.7 * MM, worn),
    ], P(335, 228))
    trigger = join("Trigger", [plate("trigger_body", smooth_outline([
        (437, 372, 1), (474, 372, 1), (463, 405), (462, 432), (470, 452), (485, 465, 1), (470, 470), (450, 455),
        (437, 428), (435, 400)]), 6.5 * MM, worn, 1.2 * MM)], P(455, 382))

    gun = empty("Vanderbilt_M1879", Vector((0, 0, 0)))
    main = join("Frame", body, Vector((0, 0, 0)))
    grips = join("Grip", grip, Vector((0, 0, 0)))
    ring_obj = join("LanyardRing", [lanyard], P(158, 671))
    for o in (main, grips, ring_obj, cylinder, hammer, trigger):
        parent(o, gun)
    for r in rounds:
        parent(r, cylinder)
    muzzle = empty("Muzzle", P(1140, BARREL_PY))
    parent(muzzle, gun)
    return gun, ammo


# ---------- экспорт и превью ----------
def reorient(objects, matrix):
    """Поворачивает геометрию и позиции. Годится, пока у объектов нет своих поворотов."""
    for o in objects:
        if o.type == "MESH":
            o.data.transform(matrix)
        o.location = matrix @ o.location
        o.matrix_parent_inverse.identity()
    bpy.context.view_layer.update()


def export(path, objects):
    # Оси переводим в Unity сами: встроенный bake_space_transform смещает вложенные объекты.
    to_unity = Matrix.Rotation(math.radians(-90), 4, "X")
    reorient(objects, to_unity)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False)
    reorient(objects, to_unity.inverted())

def look(camera, position, target):
    camera.location = position
    camera.rotation_euler = (target - position).to_track_quat("-Z", "Y").to_euler()


def previews(folder, ammo):
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.16, 0.14, 0.13, 1)
    for pos, energy, color, size in (((-0.5, -0.25, 0.45), 5.0, (1.0, 0.9, 0.75), 0.35),
                                     ((-0.35, 0.45, -0.05), 1.6, (0.7, 0.8, 1.0), 0.4),
                                     ((0.45, -0.1, 0.3), 4.0, (1.0, 0.8, 0.55), 0.25),
                                     ((-0.05, -0.1, 0.5), 2.0, (1.0, 0.95, 0.9), 0.5)):
        light = bpy.data.lights.new("l", "AREA")
        light.energy, light.color, light.size = energy, color, size
        o = bpy.data.objects.new("l", light)
        scene.collection.objects.link(o)
        look(o, Vector(pos), Vector((0, -0.07, 0)))
    cam = bpy.data.cameras.new("cam")
    camera = bpy.data.objects.new("cam", cam)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 64
    scene.cycles.use_denoising = True

    def shot(name, position, target, scale, size, lens=None):
        cam.type = "PERSP" if lens else "ORTHO"
        if lens:
            cam.lens = lens
        else:
            cam.ortho_scale = scale
        look(camera, position, target)
        scene.render.resolution_x, scene.render.resolution_y = size
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)

    for o in ammo:
        o.hide_render = True
    center = P(603, 420)
    shot("side", center + Vector((-1, 0, 0)), center, 0.31, (1400, 900))
    shot("angle", center + Vector((-0.42, -0.36, 0.17)), center, 0, (1400, 900), 60)
    for i, o in enumerate(ammo):
        o.hide_render = False
        o.location = Vector((0, (1 - i) * 0.032, -0.4))
    target = Vector((0, 0, -0.382))
    shot("ammo", target + Vector((-1, 0, 0.12)), target, 0.11, (900, 520))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    fbx = os.path.abspath(args[0])
    os.makedirs(fbx, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gun, ammo = build()
    bpy.context.view_layer.update()
    gun_objects = [gun, *gun.children_recursive]
    export(os.path.join(fbx, "Vanderbilt_M1879.fbx"), gun_objects)
    for o in ammo:
        export(os.path.join(fbx, o.name + ".fbx"), [o])
    graph = bpy.context.evaluated_depsgraph_get()
    tris = 0
    for o in gun_objects:
        if o.type == "MESH":
            me = o.evaluated_get(graph).data
            me.calc_loop_triangles()
            tris += len(me.loop_triangles)
            print("PART", o.name, len(me.loop_triangles))
    print("TRIANGLES", tris)
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        previews(out, ammo)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "vanderbilt.blend"))


main()
