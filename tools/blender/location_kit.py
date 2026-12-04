"""Общие детали для скриптов локаций: координаты, материалы, примитивы, предметы, экспорт и превью.

Координаты в коде игровые: r вправо, u вверх, f вперёд (в Unity это X, Y, Z).
Предметы смотрят лицом к игроку, то есть в -f.
Скрипт локации импортирует этот модуль и вызывает run(build, "Имя").
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

rad = math.radians
random.seed(1897)

def V(r, u, f):
    """Игровые координаты -> Blender."""
    return Vector((-r, -f, u))


def M(p=(0, 0, 0), yaw=0.0, tilt=0.0, spin=0.0, s=(1, 1, 1)):
    """yaw: поворот вправо вокруг вертикали; tilt: наклон передом вниз;
    spin: поворот по часовой стрелке, если смотреть спереди. s: размеры (r, u, f)."""
    return (Matrix.Translation(V(*p)) @ Matrix.Rotation(rad(-yaw), 4, "Z") @ Matrix.Rotation(rad(tilt), 4, "X")
            @ Matrix.Rotation(rad(-spin), 4, "Y") @ Matrix.Diagonal((s[0], s[2], s[1], 1.0)))


AXIS = {"u": Matrix(), "f": Matrix.Rotation(rad(90), 4, "X"), "r": Matrix.Rotation(rad(-90), 4, "Y")}
FACE_FRONT = Matrix.Rotation(rad(180), 4, "Z") @ Matrix.Rotation(rad(90), 4, "X")  # плоскость XY лицом к игроку


# ---------- материалы ----------
def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(name, color, metal=0.0, rough=0.5, glow=None, strength=0.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    col = lin(color)
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if glow:
        b.inputs["Emission Color"].default_value = (*lin(glow), 1)
        b.inputs["Emission Strength"].default_value = strength
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
        m.surface_render_method = "BLENDED"
    m.diffuse_color = (*col, alpha)
    m.metallic, m.roughness = metal, rough
    return m


class Mats:
    pass


def make_materials():
    k = Mats()
    k.stone = material("WS_Stone", "2A292B", rough=0.85)
    k.stone_dark = material("WS_StoneDark", "1C1C20", rough=0.9)
    k.plank = material("WS_Plank", "3A291C", rough=0.45)
    k.plank2 = material("WS_PlankDark", "2A1D15", rough=0.5)
    k.wood = material("WS_Wood", "4A3322", rough=0.6)
    k.wood_dark = material("WS_WoodDark", "2C1B12", rough=0.4)
    k.mahogany = material("WS_Mahogany", "4B2418", rough=0.35)
    k.leather = material("WS_Leather", "3A2418", rough=0.6)
    k.brass = material("WS_Brass", "B89758", metal=1.0, rough=0.3)
    k.bronze = material("WS_Bronze", "6B5434", metal=1.0, rough=0.45)
    k.iron = material("WS_Iron", "2A2D31", metal=0.85, rough=0.55)
    k.rust = material("WS_IronOld", "3A2E28", metal=0.5, rough=0.75)
    k.dial = material("WS_Dial", "E2D6BC", rough=0.4)
    k.paper = material("WS_Paper", "D7C5A1", rough=0.85)
    k.ink = material("WS_Ink", "16161A", rough=0.5)
    k.glass = material("WS_Glass", "C8D8E0", metal=0.3, rough=0.02, alpha=0.25)
    k.glass_night = material("WS_GlassNight", "2A3E58", metal=0.5, rough=0.02, glow="1C2C40", strength=0.4, alpha=0.35)
    k.bottle = material("WS_Bottle", "35503C", rough=0.1, alpha=0.6)
    k.bottle2 = material("WS_BottleAmber", "6A3E1C", rough=0.1, alpha=0.6)
    k.flame = material("WS_Flame", "FFB45E", glow="FFB45E", strength=25.0)
    k.lamp_glass = material("WS_LampGlass", "FFC27A", rough=0.1, glow="FFC27A", strength=2.5, alpha=0.5)
    k.wax = material("WS_Wax", "E8DCC0", rough=0.5)
    k.cloth = material("WS_Cloth", "7E786C", rough=0.95)
    k.cloth_dark = material("WS_ClothDark", "4A4640", rough=0.95)
    k.velvet = material("WS_Velvet", "752E35", rough=0.9)
    k.puddle = material("WS_Puddle", "05070A", rough=0.04)
    k.wet = material("WS_WetEdge", "06080B", rough=0.15, alpha=0.5)
    k.ripple = material("WS_Ripple", "C4D6E8", rough=0.05, alpha=0.35)
    k.building = material("WS_Building", "121A24", rough=0.9)
    k.window_lit = material("WS_WindowLit", "FFB066", metal=0.2, rough=0.03, glow="FFB066", strength=6.0)
    k.tower_face = material("WS_TowerFace", "F2E6C0", glow="F2E6C0", strength=4.0)
    k.rain = material("WS_Rain", "9FB8D0", glow="9FB8D0", strength=0.8, alpha=0.35)
    k.sky = material("WS_SkyGlow", "1E2A3A", glow="2A3A50", strength=1.2)
    k.magic = material("WS_Magic", "5CAFCF", glow="5CAFCF", strength=6.0)
    return k


# ---------- сборка геометрии ----------
COLL = None


class Part:
    """Одна сетка с несколькими материалами; примитивы добавляются в игровых координатах."""

    def __init__(self, name):
        self.name, self.bm, self.mats = name, bmesh.new(), []

    def add(self, src, mat, matrix=Matrix()):
        if mat not in self.mats:
            self.mats.append(mat)
        idx = self.mats.index(mat)
        src.verts.index_update()
        vs = [self.bm.verts.new(matrix @ v.co) for v in src.verts]
        for f in src.faces:
            try:
                nf = self.bm.faces.new([vs[v.index] for v in f.verts])
            except ValueError:
                continue
            nf.material_index, nf.smooth = idx, True
        src.free()

    def box(self, p, s, m, **k):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        self.add(bm, m, M(p, s=s, **k))

    def cyl(self, p, r, h, m, axis="u", n=16, r2=None, **k):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=n, radius1=r,
                              radius2=r if r2 is None else r2, depth=h)
        self.add(bm, m, M(p, **k) @ AXIS[axis])

    def puddle(self, p, r, K, stretch=1.0, yaw=0.0, ripples=0):
        """Лужа: неровный контур, вода-зеркало, вокруг тёмная мокрая кромка, на воде круги ряби от капель.
        p — точка на высоте поверхности воды (она должна быть выше камней под ней)."""
        ph = [random.uniform(0, 2 * math.pi) for _ in range(3)]

        def blob(scale):
            bm = bmesh.new()
            vs = []
            for i in range(32):
                a = 2 * math.pi * i / 32
                k = 1 + 0.16 * math.sin(2 * a + ph[0]) + 0.1 * math.sin(3 * a + ph[1]) + 0.05 * math.sin(5 * a + ph[2])
                vs.append(bm.verts.new((math.cos(a) * r * k * scale, math.sin(a) * r * k * scale * stretch, 0)))
            bm.faces.new(vs)
            return bm

        x, u, f = p
        self.add(blob(1.18), K.wet, M((x, u - 0.0015, f), yaw=yaw))
        self.add(blob(1.0), K.puddle, M(p, yaw=yaw))
        for _ in range(ripples):
            a = random.uniform(0, 2 * math.pi)
            d = random.uniform(0, 0.5) * r
            c = (x + math.cos(a) * d, u + 0.002, f + math.sin(a) * d * stretch)
            for R in (random.uniform(0.05, 0.1), random.uniform(0.14, 0.22)):
                self.torus(c, R, 0.003, K.ripple, axis="u", n=24, k=3)

    def sphere(self, p, r, m, n=12, s=(1, 1, 1)):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=n, v_segments=max(6, n // 2), radius=r)
        self.add(bm, m, M(p, s=s))

    def torus(self, p, R, r, m, axis="f", n=32, k=8, **kw):
        bm = bmesh.new()
        rings = []
        for i in range(n):
            a = 2 * math.pi * i / n
            rings.append([bm.verts.new(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a),
                                        r * math.sin(b))) for b in (2 * math.pi * j / k for j in range(k))])
        for i in range(n):
            a, b = rings[i], rings[(i + 1) % n]
            for j in range(k):
                bm.faces.new((a[j], b[j], b[(j + 1) % k], a[(j + 1) % k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, m, M(p, **kw) @ AXIS[axis])

    def lathe(self, p, prof, m, n=24, axis="u", **kw):
        """prof: [(радиус, высота)], от низа к верху; радиус 0 закрывает конец."""
        bm = bmesh.new()
        rings = []
        for rr, h in prof:
            if rr < 1e-5:
                rings.append([bm.verts.new((0, 0, h))])
            else:
                rings.append([bm.verts.new((rr * math.cos(2 * math.pi * j / n), rr * math.sin(2 * math.pi * j / n), h))
                              for j in range(n)])
        for a, b in zip(rings, rings[1:]):
            for j in range(n):
                if len(a) == 1 and len(b) == 1:
                    break
                if len(a) == 1:
                    bm.faces.new((a[0], b[(j + 1) % n], b[j]))
                elif len(b) == 1:
                    bm.faces.new((a[j], a[(j + 1) % n], b[0]))
                else:
                    bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
        if len(rings[0]) > 1:
            bm.faces.new(list(reversed(rings[0])))
        if len(rings[-1]) > 1:
            bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, m, M(p, **kw) @ AXIS[axis])

    def tube(self, pts, r, m, k=8, w=None):
        """Труба вдоль ломаной в игровых координатах; k=4 даёт брус r x w."""
        P = [V(*q) for q in pts]
        bm = bmesh.new()
        rings, nrm = [], None
        for i in range(len(P)):
            t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            if nrm is None:
                up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
                nrm = t.cross(up).normalized()
            else:
                nrm = (nrm - t * nrm.dot(t)).normalized()
            bi = t.cross(nrm)
            ww = w or r
            if k == 4:
                corners = ((1, 1), (-1, 1), (-1, -1), (1, -1))
            else:
                corners = [(math.cos(2 * math.pi * j / k), math.sin(2 * math.pi * j / k)) for j in range(k)]
            rings.append([bm.verts.new(P[i] + nrm * a * r + bi * b * ww) for a, b in corners])
        for a, b in zip(rings, rings[1:]):
            for j in range(k):
                bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, m)

    def rod(self, a, b, r, m, n=8):
        self.tube([a, b], r, m, k=n)

    def gear(self, p, R, teeth, t, m, axis="f", rim=0.78, hub=0.15, spokes=6, **kw):
        bm = bmesh.new()
        d = min(R * 0.1, 0.18)
        N = teeth * 4
        ri = R * rim
        front, back, ifront, iback = [], [], [], []
        for i in range(N):
            a = 2 * math.pi * (i + (0.25 if i % 4 in (1, 2) else 0) * (1 if i % 4 == 1 else -1)) / N
            rr = R if i % 4 in (1, 2) else R - d
            for z, lst in ((t / 2, front), (-t / 2, back)):
                lst.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z)))
            a2 = 2 * math.pi * i / N
            for z, lst in ((t / 2, ifront), (-t / 2, iback)):
                lst.append(bm.verts.new((ri * math.cos(a2), ri * math.sin(a2), z)))
        for i in range(N):
            j = (i + 1) % N
            bm.faces.new((front[i], front[j], ifront[j], ifront[i]))
            bm.faces.new((back[j], back[i], iback[i], iback[j]))
            bm.faces.new((back[i], back[j], front[j], front[i]))
            bm.faces.new((ifront[i], ifront[j], iback[j], iback[i]))
        bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=R * hub, radius2=R * hub, depth=t * 1.6)
        bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=R * hub * 0.45, radius2=R * hub * 0.45,
                              depth=t * 2.4)
        for s in range(spokes):
            a = 2 * math.pi * s / spokes
            mid = (ri + R * hub) / 2
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((mid * math.cos(a), mid * math.sin(a), 0))
                                  @ Matrix.Rotation(a, 4, "Z") @ Matrix.Diagonal((ri - R * hub + 0.04, R * 0.09, t * 0.8, 1)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, m, M(p, **kw) @ AXIS[axis])

    def text(self, s, p, size, m, depth=0.03, spin=0.0):
        cu = bpy.data.curves.new("txt", "FONT")
        cu.body, cu.size, cu.extrude = s, size, depth
        cu.align_x, cu.align_y = "CENTER", "CENTER"
        ob = bpy.data.objects.new("txt", cu)
        COLL.objects.link(ob)
        bpy.context.view_layer.update()
        ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
        bm = bmesh.new()
        bm.from_mesh(ev.to_mesh())
        ev.to_mesh_clear()
        bpy.data.objects.remove(ob)
        bpy.data.curves.remove(cu)
        self.add(bm, m, M(p, spin=spin) @ FACE_FRONT)

    def drape(self, p, s, m, seed=0.0):
        """Ткань, наброшенная на ящик: расширяется книзу, мнётся складками."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=9, use_grid_fill=True)
        for v in bm.verts:
            x, y, z = v.co
            t = 0.5 - z
            n = noise.noise(Vector((x * 3 + seed, y * 3 - seed, z * 2.5)))
            fold = math.sin(math.atan2(y, x) * 9 + seed) * 0.04 * t
            k = (1 + 0.22 * t + 0.07 * n + fold)
            if z > 0.42:
                k *= 0.93
                v.co.z += 0.03 * n
            v.co.x *= k
            v.co.y *= k
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.add(bm, m, M(p, s=s))

    def sheet(self, p, w, h, m, seed=0.0, wave=0.05, notch=0.0, tatter=0.0, nx=10, ny=14, **kw):
        """Висящая ткань (флаг, штора): верхний край по центру в p, ширина w, свисает на h, лицом в -f.
        notch: вырез «ласточкин хвост» снизу (доля h), tatter: рваный низ. Двусторонняя."""
        bm = bmesh.new()
        rnd = random.Random(int(seed * 1000))
        lengths = [h * (1 - notch * (1 - abs(2 * i / nx - 1)) - rnd.random() * tatter) for i in range(nx + 1)]
        front, back = [], []
        for j in range(ny + 1):
            t = j / ny
            fr, bk = [], []
            for i in range(nx + 1):
                x = -w / 2 + w * i / nx
                y = -lengths[i] * t
                z = (wave * math.sin(x * 9 + seed) + 0.6 * wave * noise.noise(Vector((x * 3, y * 2, seed)))) * min(1, t * 3)
                fr.append(bm.verts.new((x, y, z + 0.003)))
                bk.append(bm.verts.new((x, y, z - 0.003)))
            front.append(fr)
            back.append(bk)
        for j in range(ny):
            for i in range(nx):
                bm.faces.new((front[j][i], front[j + 1][i], front[j + 1][i + 1], front[j][i + 1]))
                bm.faces.new((back[j][i + 1], back[j + 1][i + 1], back[j + 1][i], back[j][i]))
        self.add(bm, m, M(p, **kw) @ FACE_FRONT)

    def obj(self, pivot=(0, 0, 0), parent=None, name=None):
        name = name or self.name
        off = V(*pivot)
        bmesh.ops.translate(self.bm, vec=-off, verts=self.bm.verts)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        me.set_sharp_from_angle(angle=rad(50))
        o = bpy.data.objects.new(name, me)
        COLL.objects.link(o)
        o.location = off
        if parent:
            o.parent = parent
            o.location = off - parent.matrix_world.translation
        return o


def root(name, p=(0, 0, 0), parent=None):
    o = bpy.data.objects.new(name, None)
    o.empty_display_size = 0.3
    COLL.objects.link(o)
    o.location = V(*p)
    if parent:
        o.parent = parent
        o.location = V(*p) - parent.matrix_world.translation
    return o


def light_mark(parent, p, kind="Warm"):
    """Пустышка, где в Unity поставить источник света."""
    return root("Light_" + kind, p, parent)


# ---------- детали часов ----------
def dial(part, c, R, K, ticks=12, bezel=True, numerals=False):
    """Циферблат лицом к игроку, центр c (передняя плоскость)."""
    part.cyl((c[0], c[1], c[2] + 0.012), R, 0.02, K.dial, axis="f", n=32)
    if bezel:
        part.torus((c[0], c[1], c[2]), R + R * 0.06, R * 0.06, K.brass, n=32, k=8)
    for i in range(ticks):
        a = 360 * i / ticks
        big = i % 3 == 0
        rr = R * 0.84
        x, y = math.sin(rad(a)) * rr, math.cos(rad(a)) * rr
        part.box((c[0] + x, c[1] + y, c[2] - 0.002), (R * (0.05 if big else 0.03), R * (0.16 if big else 0.1), 0.006),
                 K.ink, spin=a)
    part.cyl((c[0], c[1], c[2] - 0.004), R * 0.06, 0.01, K.brass, axis="f", n=12)


def hands(parent, c, R, K, hour=305.0, minute=62.0, mat=None):
    """Стрелки отдельными объектами: точка вращения в центре циферблата, крутить вокруг локальной Z."""
    mat = mat or K.ink
    out = []
    for name, length, width, ang, dz in (("Hand_Hour", 0.55, 0.075, hour, 0.006), ("Hand_Minute", 0.85, 0.045, minute, 0.012)):
        h = Part(name)
        L = length * R
        h.box((c[0], c[1] + L / 2 - 0.1 * R, c[2] - dz), (width * R, L, 0.006 * max(1, R)), mat)
        h.box((c[0], c[1] + L * 0.78, c[2] - dz), (width * R * 1.6, width * R * 1.6, 0.006 * max(1, R)), mat, spin=45)
        o = h.obj(pivot=c, parent=parent)
        o.rotation_euler = (0, rad(-ang), 0)
        out.append(o)
    return out


# ---------- предметы ----------
def grandfather_clock(K, name="GrandfatherClock"):
    rt = root(name)
    P = Part(name + "_Case")
    P.box((0, 0.06, 0), (1.0, 0.12, 0.66), K.wood_dark)
    P.box((0, 0.3, 0), (0.94, 0.4, 0.6), K.mahogany)
    P.box((0, 0.53, 0), (1.0, 0.06, 0.66), K.wood_dark)
    P.box((0, 1.33, 0), (0.72, 1.54, 0.48), K.mahogany)
    P.box((0, 1.33, -0.245), (0.5, 1.22, 0.012), K.glass)
    for x in (-0.27, 0.27):
        P.box((x, 1.33, -0.25), (0.04, 1.28, 0.03), K.brass)
    for y in (0.7, 1.96):
        P.box((0, y, -0.25), (0.58, 0.04, 0.03), K.brass)
    P.box((0, 2.13, 0), (0.88, 0.08, 0.6), K.wood_dark)
    P.box((0, 2.64, 0), (0.86, 0.94, 0.56), K.mahogany)
    for x in (-0.39, 0.39):
        P.cyl((x, 2.64, -0.27), 0.035, 0.9, K.brass, n=10)
    P.box((0, 3.13, 0), (0.94, 0.06, 0.62), K.wood_dark)
    P.cyl((0, 3.13, 0.0), 0.47, 0.58, K.mahogany, axis="f", n=24)
    P.torus((0, 3.13, -0.3), 0.47, 0.025, K.brass, n=24, k=6)
    for x, y in ((0, 3.68), (-0.42, 3.2), (0.42, 3.2)):
        P.sphere((x, y, 0), 0.07, K.brass, n=10)
        P.cyl((x, y + 0.11, 0), 0.03, 0.16, K.brass, r2=0.0, n=8)
    c = (0, 2.66, -0.295)
    dial(P, c, 0.3, K)
    P.obj(parent=rt)
    hands(rt, (c[0], c[1], c[2] - 0.02), 0.3, K)
    pend = Part("Pendulum")
    pend.box((0, 1.55, -0.05), (0.02, 1.1, 0.01), K.brass)
    pend.cyl((0, 0.98, -0.05), 0.13, 0.025, K.brass, axis="f", n=24)
    pend.obj(pivot=(0, 2.1, -0.05), parent=rt)
    W = Part("Weights")
    for x, y in ((-0.17, 1.5), (0.17, 1.75)):
        W.rod((x, y + 0.2, 0.08), (x, 2.12, 0.08), 0.006, K.iron, n=6)
        W.cyl((x, y, 0.08), 0.045, 0.38, K.brass, n=14)
    W.obj(parent=rt)
    return rt


def wall_clock(K, name="WallClock", R=0.34):
    """Точка опоры на стене (сзади по центру), лицом в -f."""
    rt = root(name)
    P = Part(name + "_Case")
    P.cyl((0, 0, -0.06), R + 0.06, 0.12, K.wood_dark, axis="f", n=32)
    P.box((0, -R - 0.32, -0.04), (0.28, 0.5, 0.08), K.wood_dark)
    P.box((0, -R - 0.32, -0.085), (0.18, 0.36, 0.01), K.glass)
    c = (0, 0, -0.125)
    dial(P, c, R, K)
    P.obj(parent=rt)
    hands(rt, (0, 0, -0.14), R, K, hour=random.uniform(0, 360), minute=random.uniform(0, 360))
    pend = Part("Pendulum")
    pend.box((0, -R - 0.25, -0.05), (0.012, 0.3, 0.008), K.brass)
    pend.cyl((0, -R - 0.42, -0.05), 0.05, 0.012, K.brass, axis="f", n=16)
    pend.obj(pivot=(0, -R - 0.08, -0.05), parent=rt)
    return rt


def workbench(K, name="Workbench", L=3.4, D=0.9, H=0.95):
    rt = root(name)
    P = Part(name)
    P.box((0, H - 0.04, 0), (L, 0.08, D), K.wood)
    for x in (-L / 2 + 0.08, L / 2 - 0.08):
        for z in (-D / 2 + 0.08, D / 2 - 0.08):
            P.box((x, (H - 0.08) / 2, z), (0.1, H - 0.08, 0.1), K.wood_dark)
    P.box((0, 0.2, 0), (L - 0.15, 0.04, D - 0.15), K.wood_dark)
    n = 4
    for i in range(n):
        x = -L / 2 + L * (i + 0.5) / n
        P.box((x, H - 0.2, -D / 2 + 0.01), (L / n - 0.06, 0.2, 0.03), K.wood_dark)
        P.sphere((x, H - 0.2, -D / 2 - 0.02), 0.025, K.brass, n=8)
    P.box((0, H + 0.22, D / 2 - 0.12), (L, 0.44, 0.24), K.wood_dark)
    for i in range(8):
        for j in range(2):
            x = -L / 2 + L * (i + 0.5) / 8
            y = H + 0.1 + j * 0.22
            P.box((x, y, D / 2 - 0.245), (L / 8 - 0.04, 0.17, 0.02), K.mahogany)
            P.sphere((x, y, D / 2 - 0.26), 0.012, K.brass, n=6)
    P.box((L / 2 - 0.25, H + 0.06, -D / 2 + 0.12), (0.18, 0.1, 0.16), K.iron)
    P.rod((L / 2 - 0.25, H + 0.06, -D / 2 - 0.05), (L / 2 - 0.25, H + 0.06, -D / 2 - 0.25), 0.012, K.iron)
    P.obj(parent=rt)
    return rt


def desk(K, name="Desk", W=1.9, D=0.85):
    rt = root(name)
    P = Part(name)
    P.box((0, 0.76, 0), (W, 0.05, D), K.mahogany)
    P.box((0, 0.787, 0), (W - 0.2, 0.006, D - 0.16), K.leather)
    for s in (-1, 1):
        x = s * (W / 2 - 0.28)
        P.box((x, 0.37, 0), (0.52, 0.74, D - 0.06), K.wood_dark)
        for k in range(3):
            y = 0.15 + k * 0.22
            P.box((x, y, -D / 2 + 0.02), (0.46, 0.19, 0.02), K.mahogany)
            P.sphere((x, y, -D / 2), 0.018, K.brass, n=8)
    P.box((0, 0.66, -D / 2 + 0.04), (W - 1.1, 0.14, 0.02), K.mahogany)
    P.box((0, 1.0, D / 2 - 0.08), (W, 0.45, 0.14), K.wood_dark)
    for i in range(6):
        P.box((-W / 2 + W * (i + 0.5) / 6, 0.95, D / 2 - 0.16), (W / 6 - 0.04, 0.12, 0.02), K.mahogany)
    P.obj(parent=rt)
    return rt


def stool(K, name="Stool"):
    rt = root(name)
    P = Part(name)
    P.cyl((0, 0.64, 0), 0.2, 0.05, K.wood_dark, n=20)
    for i in range(3):
        a = rad(120 * i + 30)
        P.rod((math.sin(a) * 0.12, 0.62, math.cos(a) * 0.12), (math.sin(a) * 0.24, 0, math.cos(a) * 0.24), 0.018, K.wood_dark)
    P.torus((0, 0.25, 0), 0.2, 0.01, K.iron, axis="u", n=20, k=6)
    P.obj(parent=rt)
    return rt


def table(K, name="Table", W=2.2, D=1.0, H=0.92):
    rt = root(name)
    P = Part(name)
    P.box((0, H - 0.03, 0), (W, 0.06, D), K.wood_dark)
    P.box((0, H - 0.12, 0), (W - 0.2, 0.12, D - 0.2), K.wood)
    leg = [(0.05, 0), (0.05, 0.06), (0.035, 0.12), (0.045, 0.3), (0.03, 0.5), (0.045, 0.62), (0.04, H - 0.06), (0.0, H - 0.06)]
    for x in (-W / 2 + 0.12, W / 2 - 0.12):
        for z in (-D / 2 + 0.12, D / 2 - 0.12):
            P.lathe((x, 0, z), leg, K.wood_dark, n=10)
    P.box((0, 0.2, 0), (W - 0.24, 0.05, 0.05), K.wood_dark)
    P.obj(parent=rt)
    return rt


def chest(K, name="Chest", W=1.1, D=0.62, H=0.58):
    rt = root(name)
    P = Part(name)
    P.box((0, H / 2, 0), (W, H, D), K.wood)
    P.box((0, H + 0.06, 0), (W + 0.03, 0.12, D + 0.03), K.wood_dark)
    for x in (-W / 2 + 0.12, -0.15, 0.15, W / 2 - 0.12):
        P.box((x, (H + 0.12) / 2, 0), (0.05, H + 0.14, D + 0.04), K.iron)
    for x in (-W / 2, W / 2):
        for z in (-D / 2, D / 2):
            P.box((x, 0.05, z), (0.08, 0.1, 0.08), K.iron)
    P.box((0, H - 0.05, -D / 2 - 0.02), (0.12, 0.16, 0.02), K.brass)
    P.box((-W / 2 - 0.02, H * 0.6, 0), (0.03, 0.04, 0.2), K.iron)
    P.box((W / 2 + 0.02, H * 0.6, 0), (0.03, 0.04, 0.2), K.iron)
    P.obj(parent=rt)
    return rt


def cabinet(K, name="DrawerCabinet", W=2.4, H=2.3, D=0.55):
    """Аптекарский шкаф: внизу ящички, вверху открытые полки с бутылками."""
    rt = root(name)
    P = Part(name)
    t = 0.04
    P.box((0, H / 2, D / 2 - t / 2), (W, H, t), K.wood_dark)
    for x in (-W / 2 + t / 2, W / 2 - t / 2):
        P.box((x, H / 2, 0), (t, H, D), K.wood_dark)
    P.box((0, H - t / 2, 0), (W + 0.1, t * 2, D + 0.06), K.wood_dark)
    P.box((0, 0.05, 0), (W + 0.04, 0.1, D + 0.02), K.wood_dark)
    low = 1.25
    P.box((0, (low + 0.1) / 2, 0.01), (W - 2 * t, low - 0.1, D - 0.04), K.wood_dark)
    cols, rows = 7, 5
    for i in range(cols):
        for j in range(rows):
            x = -W / 2 + t + (W - 2 * t) * (i + 0.5) / cols
            y = 0.1 + (low - 0.1) * (j + 0.5) / rows
            P.box((x, y, -D / 2 + 0.03), ((W - 2 * t) / cols - 0.03, (low - 0.1) / rows - 0.03, 0.02), K.mahogany)
            P.sphere((x, y, -D / 2 + 0.01), 0.016, K.brass, n=6)
    shelves = [low, low + 0.36, low + 0.7]
    for y in shelves:
        P.box((0, y, 0), (W - 2 * t, t, D - 0.04), K.wood_dark)
    for i in range(1, 5):
        P.box((-W / 2 + W * i / 5, (low + H) / 2, 0), (t * 0.7, H - low, D - 0.04), K.wood_dark)
    random.seed(7)
    for y in shelves:
        for c in range(5):
            for b in range(random.randint(1, 3)):
                x = -W / 2 + W * (c + 0.2 + 0.3 * b) / 5
                h = random.uniform(0.14, 0.26)
                if y + h > H - 0.1:
                    continue
                prof = [(0.0, 0), (0.045, 0), (0.045, h * 0.6), (0.018, h * 0.8), (0.016, h), (0.0, h)]
                P.lathe((x, y + t / 2, random.uniform(-0.1, 0.1)), prof, random.choice((K.bottle, K.bottle2, K.brass)), n=10)
    P.obj(parent=rt)
    return rt


def gear_prop(K, name, R, teeth, mat=None):
    """Шестерня лицом в -f, точка вращения в центре, крутить вокруг локальной Z."""
    rt = root(name)
    P = Part(name)
    P.gear((0, 0, 0), R, teeth, max(0.08, R * 0.07), mat or K.brass)
    o = P.obj(parent=rt)
    o.name = name + "_Wheel"
    return rt


def lantern(K, name="Lantern", chain=1.6):
    """Подвесной фонарь: точка опоры наверху цепи (для покачивания)."""
    rt = root(name)
    P = Part(name)
    y0 = -chain
    for i in range(int(chain / 0.09)):
        y = -i * 0.09 - 0.045
        P.torus((0, y, 0), 0.03, 0.007, K.iron, axis="f" if i % 2 else "r", n=10, k=5)
    P.torus((0, y0 - 0.02, 0), 0.05, 0.01, K.iron, axis="f", n=12, k=6)
    P.lathe((0, y0 - 0.38, 0), [(0.0, 0.3), (0.06, 0.29), (0.2, 0.18), (0.22, 0.14), (0.16, 0.12), (0.0, 0.12)], K.iron, n=8)
    P.cyl((0, y0 - 0.48, 0), 0.15, 0.4, K.lamp_glass, n=8)
    for j in range(8):
        a = 2 * math.pi * j / 8
        P.box((math.cos(a) * 0.155, y0 - 0.48, math.sin(a) * 0.155), (0.02, 0.42, 0.02), K.iron, yaw=-math.degrees(a))
    P.lathe((0, y0 - 0.74, 0), [(0.0, 0.0), (0.04, 0.0), (0.18, 0.06), (0.18, 0.08), (0.0, 0.08)], K.iron, n=8)
    P.sphere((0, y0 - 0.52, 0), 0.035, K.flame, n=8, s=(1, 1.8, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, y0 - 0.5, 0))
    return rt


def armillary(K, name="Armillary", chain=2.0):
    rt = root(name)
    P = Part(name)
    P.rod((0, 0, 0), (0, -chain, 0), 0.012, K.iron)
    c = (0, -chain - 0.8, 0)
    P.torus(c, 0.78, 0.03, K.brass, axis="r", n=40, k=8)
    P.torus(c, 0.78, 0.025, K.bronze, axis="u", n=40, k=8)
    P.rod((0, c[1] - 1.0, 0), (0, c[1] + 0.8, 0), 0.014, K.brass)
    P.lathe((0, c[1] - 1.05, 0), [(0.0, 0), (0.06, 0.02), (0.03, 0.1), (0.0, 0.14)], K.brass, n=12)
    P.sphere(c, 0.13, K.magic, n=16)
    P.obj(parent=rt)
    for i, (tilt, spin) in enumerate(((0, 0), (23, 0), (0, 60))):
        ring = Part("Ring_%d" % (i + 1))
        ring.torus(c, 0.6 - i * 0.12, 0.018, (K.brass, K.bronze, K.brass)[i], axis="f", n=36, k=6, tilt=tilt + 90 * (i == 1), spin=spin)
        for a in range(0, 360, 90):
            rr = 0.6 - i * 0.12
            ring.sphere((c[0] + math.sin(rad(a)) * rr, c[1] + math.cos(rad(a)) * rr, c[2]), 0.03, K.brass, n=8)
        ring.obj(pivot=c, parent=rt)
    light_mark(rt, c, "Magic")
    return rt


def bell_jar(K, name="BellJarClock"):
    """Тумба с часами под стеклянным колпаком."""
    rt = root(name)
    P = Part(name)
    P.box((0, 0.05, 0), (0.7, 0.1, 0.7), K.wood_dark)
    P.box((0, 0.55, 0), (0.6, 0.9, 0.6), K.mahogany)
    for x, z, yaw in ((0, -0.305, 0), (0, 0.305, 0), (-0.305, 0, 90), (0.305, 0, 90)):
        P.box((x, 0.55, z), (0.42, 0.7, 0.01), K.wood_dark, yaw=yaw)
    P.box((0, 1.04, 0), (0.7, 0.08, 0.7), K.wood_dark)
    P.cyl((0, 1.11, 0), 0.3, 0.06, K.wood_dark, n=32)
    P.torus((0, 1.14, 0), 0.3, 0.015, K.brass, axis="u", n=32, k=6)
    dome = [(0.0, 0.0), (0.26, 0.0), (0.26, 0.42)]
    for i in range(1, 8):
        a = rad(90 * i / 8)
        dome.append((0.26 * math.cos(a), 0.42 + 0.26 * math.sin(a)))
    dome.append((0.0, 0.68))
    P.lathe((0, 1.14, 0), dome, K.glass, n=32)
    P.sphere((0, 1.85, 0), 0.03, K.brass, n=8)
    P.lathe((0, 1.14, 0), [(0.0, 0), (0.12, 0), (0.12, 0.03), (0.04, 0.06), (0.03, 0.25), (0.0, 0.25)], K.brass, n=16)
    c = (0, 1.52, -0.02)
    P.cyl((0, 1.52, 0.02), 0.15, 0.08, K.brass, axis="f", n=32)
    dial(P, c, 0.12, K)
    P.obj(parent=rt)
    hands(rt, (0, 1.52, -0.035), 0.12, K, hour=40, minute=330)
    return rt


def oil_lamp(K, name="OilLamp"):
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0), (0.09, 0), (0.1, 0.02), (0.05, 0.05), (0.03, 0.12), (0.03, 0.18), (0.08, 0.22), (0.09, 0.27),
                        (0.06, 0.31), (0.04, 0.33), (0.0, 0.33)], K.brass, n=20)
    P.lathe((0, 0.33, 0), [(0.0, 0.0), (0.04, 0.0), (0.06, 0.06), (0.065, 0.11), (0.035, 0.2), (0.03, 0.3), (0.0, 0.3)],
            K.glass, n=20)
    P.sphere((0, 0.42, 0), 0.014, K.flame, n=8, s=(1, 2.2, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, 0.43, 0))
    return rt


def candle(K, name="Candle", h=0.2):
    rt = root(name)
    P = Part(name)
    P.lathe((0, 0, 0), [(0.0, 0), (0.07, 0), (0.07, 0.01), (0.02, 0.03), (0.018, 0.08), (0.035, 0.1), (0.0, 0.1)], K.brass, n=16)
    P.cyl((0, 0.1 + h / 2, 0), 0.02, h, K.wax, n=12)
    P.sphere((0, 0.1 + h + 0.025, 0), 0.01, K.flame, n=8, s=(1, 2.4, 1))
    P.obj(parent=rt)
    light_mark(rt, (0, 0.1 + h + 0.03, 0))
    return rt


def pocket_watch(K, name="PocketWatch"):
    """Лежит циферблатом вверх, крышка откинута назад."""
    rt = root(name)
    P = Part(name)
    P.cyl((0, 0.008, 0), 0.026, 0.016, K.brass, n=24)
    P.cyl((0, 0.0165, 0), 0.023, 0.002, K.dial, n=24)
    for i in range(12):
        a = rad(30 * i)
        P.box((math.sin(a) * 0.019, 0.018, -math.cos(a) * 0.019), (0.0015, 0.001, 0.004), K.ink, yaw=-30 * i)
    P.box((0.004, 0.019, -0.006), (0.0015, 0.001, 0.012), K.ink, yaw=-35)
    P.torus((0, 0.008, -0.034), 0.008, 0.0025, K.brass, axis="u", n=12, k=6)
    P.cyl((0, 0.03, 0.045), 0.026, 0.004, K.brass, axis="f", n=24, tilt=-15)
    P.obj(parent=rt)
    return rt


def tools_set(K, name="Tools"):
    rt = root(name)
    P = Part(name)
    P.rod((-0.15, 0.012, 0), (0.05, 0.012, 0.02), 0.012, K.wood_dark)
    P.rod((0.05, 0.012, 0.02), (0.2, 0.012, 0.035), 0.004, K.iron)
    P.rod((-0.1, 0.012, 0.12), (0.12, 0.012, 0.1), 0.01, K.wood)
    P.box((0.15, 0.02, 0.1), (0.1, 0.035, 0.035), K.iron, yaw=-5)
    P.rod((-0.05, 0.006, -0.1), (0.1, 0.006, -0.14), 0.004, K.brass)
    P.obj(parent=rt)
    return rt


def papers(K, name="Papers", n=5, spread=0.4):
    rt = root(name)
    P = Part(name)
    for i in range(n):
        P.box((random.uniform(-spread, spread), 0.002 + i * 0.0015, random.uniform(-spread, spread) * 0.6),
              (random.uniform(0.21, 0.32), 0.002, random.uniform(0.28, 0.4)), K.paper, yaw=random.uniform(-40, 40))
    P.obj(parent=rt)
    return rt


def drape_prop(K, name="ClothDrape", s=(1.2, 1.0, 0.8), mat=None, seed=1.0):
    rt = root(name)
    P = Part(name)
    P.drape((0, s[1] / 2, 0), s, mat or K.cloth, seed)
    P.obj(parent=rt)
    return rt




def boolean_cut(target, cutters):
    for c in cutters:
        mod = target.modifiers.new("cut", "BOOLEAN")
        mod.operation, mod.object, mod.solver = "DIFFERENCE", c, "EXACT"
        mod.use_self, mod.use_hole_tolerant = True, True
        bpy.context.view_layer.objects.active = target
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(c)



# ---------- расстановка ----------
def instance(tpl, parent, p, yaw=0.0, name=None):
    def dup(o, par):
        c = o.copy()
        COLL.objects.link(c)
        c.parent = par
        for ch in o.children:
            dup(ch, c)
        return c

    o = dup(tpl, None)
    o.name = name or tpl.name
    o.parent = parent
    o.location = V(*p) - parent.matrix_world.translation
    o.rotation_euler = (0, 0, rad(-yaw))
    return o



# ---------- экспорт и превью ----------
C_UNITY = Matrix.Rotation(rad(-90), 4, "X")


def depth(o):
    d = 0
    while o.parent:
        d, o = d + 1, o.parent
    return d


def box_uv(me, mw):
    """Развёртка «кубом» в мировых метрах: грань берёт две оси, поперёк которых смотрит. Так текстуры поверхностей
    (дерево, камень, ткань) ложатся одним масштабом на всё и без швов между соседними деталями."""
    rot = mw.to_3x3()
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = rot @ f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in f.loops:
            p = mw @ loop.vert.co
            if ax == 2:
                loop[uv].uv = (p.x, p.y)
            elif ax == 0:
                loop[uv].uv = (p.y, p.z)
            else:
                loop[uv].uv = (p.x, p.z)
    bm.to_mesh(me)
    bm.free()


def export(path, top, **fbx):
    """Переводит оси в Unity (Y вверх, вперёд +Z) прямо в данных и возвращает обратно после экспорта.
    fbx: дополнительные настройки экспортёра (например, для запечённой анимации)."""
    objs = sorted([top, *top.children_recursive], key=depth)
    # Blender не даёт одинаковых имён: у второй фигуры части зовутся Body.001, Arm_L.002. В FBX им нужны чистые
    # имена (Body, Arm_L), поэтому на время экспорта меняемся именами с тёзкой из другой модели.
    renamed = []
    for o in objs:
        base, dot, num = o.name.rpartition(".")
        if dot and num.isdigit() and len(num) == 3:
            other = bpy.data.objects.get(base)
            if other is not None:
                other.name = base + "__away"
                renamed.append((other, base))
            renamed.append((o, o.name))
            o.name = base
    saved = {o: o.matrix_world.copy() for o in objs}
    meshes = {o.data for o in objs if o.type == "MESH"}
    arms = {o.data for o in objs if o.type == "ARMATURE"}  # скелет (Пожиратель): кости переводятся вместе с сетками
    owner = {}
    for o in objs:
        if o.type == "MESH":
            owner.setdefault(o.data, o)
    for me, o in owner.items():
        if me.get("keep_uv"):  # своя развёртка (пряди шерсти с картинкой волосков)
            continue
        box_uv(me, o.matrix_world)
    inv = C_UNITY.inverted()
    for me in meshes:
        # Многоугольники после вырезов (окна, двери) Unity бьёт на треугольники сам и иногда выбрасывает
        # как «самопересекающиеся» — получаются дыры. Делим их здесь.
        if any(len(p.vertices) > 4 for p in me.polygons):
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method="BEAUTY", ngon_method="EAR_CLIP")
            bm.to_mesh(me)
            bm.free()
        me.transform(C_UNITY)
    for a in arms:
        a.transform(C_UNITY)
    for o in objs:
        o.matrix_world = C_UNITY @ saved[o] @ inv
        bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY", "ARMATURE"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False, **fbx)
    for me in meshes:
        me.transform(inv)
    for a in arms:
        a.transform(inv)
    for o in objs:
        o.matrix_world = saved[o]
        bpy.context.view_layer.update()
    for o, name in reversed(renamed):
        o.name = name + "__tmp"
    for o, name in reversed(renamed):
        o.name = name


def count_tris(top):
    graph = bpy.context.evaluated_depsgraph_get()
    tris = 0
    for o in [top, *top.children_recursive]:
        if o.type == "MESH":
            me = o.evaluated_get(graph).data
            me.calc_loop_triangles()
            tris += len(me.loop_triangles)
    return tris


def look(o, position, target):
    o.location = position
    o.rotation_euler = (target - position).to_track_quat("-Z", "Y").to_euler()




def render(folder, top, templates, cfg, fast=False):
    """Превью в Cycles: туман-коробка, прожекторы из cfg, точечные огни на пустышках Light_*."""
    scene = bpy.context.scene
    for t in templates.values():
        for o in [t, *t.children_recursive]:
            o.hide_render = True
    world = bpy.data.worlds.new("night")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (*cfg.get("world", (0.012, 0.018, 0.03)), 1)
    fc, fs, density = cfg["fog"]
    fog = bpy.data.materials.new("fog")
    fog.use_nodes = True
    nt = fog.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = density
    vol.inputs["Anisotropy"].default_value = 0.45
    vol.inputs["Color"].default_value = (*cfg.get("fog_color", (0.8, 0.85, 0.95)), 1)
    nt.links.new(vol.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    me = bpy.data.meshes.new("fog")
    bm.to_mesh(me)
    me.materials.append(fog)
    box = bpy.data.objects.new("fog", me)
    COLL.objects.link(box)
    box.location = V(*fc)
    box.scale = (fs[0], fs[2], fs[1])

    def add_light(kind, p, energy, color, size=0.05, target=None, spot=None):
        Lt = bpy.data.lights.new("l", kind)
        Lt.energy, Lt.color = energy, color
        if kind == "SPOT":
            Lt.spot_size, Lt.spot_blend = rad(spot), 0.4
        if kind == "AREA":
            Lt.size = size
        else:
            Lt.shadow_soft_size = size
        o = bpy.data.objects.new("l", Lt)
        COLL.objects.link(o)
        if target is not None:
            look(o, p, target)
        else:
            o.location = p
        return o

    for pos, target, energy, color, angle, size in cfg.get("spots", []):
        add_light("SPOT", V(*pos), energy, color, size, V(*target), angle)
    for pos, target, energy, color, size in cfg.get("areas", []):
        add_light("AREA", V(*pos), energy, color, size, V(*target))
    for pos, energy, color, size in cfg.get("points", []):
        add_light("POINT", V(*pos), energy, color, size)
    for o in top.children_recursive:
        if o.type != "EMPTY" or not o.name.startswith("Light_"):
            continue
        p = o.matrix_world.translation
        parent = o.parent.name if o.parent else ""
        if o.name.startswith("Light_Warm"):
            big = any(k in parent for k in cfg.get("big_lamps", ("Lantern",)))
            add_light("POINT", p, cfg.get("lamp", 150) if big else cfg.get("warm", 40), (1.0, 0.62, 0.28), 0.04)
        elif o.name.startswith("Light_Magic"):
            add_light("POINT", p, cfg.get("magic", 25), (0.4, 0.75, 0.9), 0.1)
        elif o.name.startswith("Light_Cold"):
            add_light("POINT", p, cfg.get("cold", 30), (0.55, 0.7, 1.0), 0.1)

    cam = bpy.data.cameras.new("cam")
    camera = bpy.data.objects.new("cam", cam)
    COLL.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for dev in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = dev
                prefs.get_devices()
                if any(d.type == dev for d in prefs.devices):
                    for d in prefs.devices:
                        d.use = d.type == dev
                    scene.cycles.device = "GPU"
                    break
            except TypeError:
                continue
    except KeyError:
        pass
    scene.cycles.samples = cfg.get("samples", 160)
    scene.cycles.use_denoising = True
    scene.cycles.volume_bounces = 1
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = cfg.get("exposure", 0.9)
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    for i, (name, pos, target, lens) in enumerate(cfg["shots"]):
        if fast and i:
            break
        cam.lens = lens
        look(camera, V(*pos), V(*target))
        scene.render.filepath = os.path.join(folder, name + ".png")
        bpy.ops.render.render(write_still=True)


def run(build, name):
    """build(K) -> (корень сцены, {имя: шаблон}, [какие шаблоны выгрузить в Props], настройки превью)."""
    global COLL
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    COLL = bpy.context.scene.collection
    K = make_materials()
    top, templates, own, cfg = build(K)
    bpy.context.view_layer.update()
    os.makedirs(fbx, exist_ok=True)
    export(os.path.join(fbx, name + ".fbx"), top)
    if own:
        props = os.path.join(fbx, "Props")
        os.makedirs(props, exist_ok=True)
        for key in own:
            export(os.path.join(props, key + ".fbx"), templates[key])
            print("PROP", key, count_tris(templates[key]))
    print("TRIANGLES", count_tris(top))
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, name.lower() + ".blend"))
        render(out, top, templates, cfg, fast="--fast" in sys.argv)
