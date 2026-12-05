"""Анимация Реджинальда: стойка с тростью и прогулочный шаг джентльмена.

Запуск (нужен reginald.blend, его сохраняет reginald_character.py вторым аргументом):
  blender -b reginald.blend --python reginald_anim.py -- <папка для кадров> [первый кадр] [последний кадр] [проба]
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

V = Vector
FPS = 24
IDLE = 60            # кадров стойки
BLEND = 14           # переход в шаг
CYCLE = 32           # кадров на два шага
CYCLES = 4
FRAMES = IDLE + BLEND + CYCLE * CYCLES
STRIDE = 1.16        # метров за цикл

# порядок поворотов у каждой кости: сначала опустить руку (Y), потом развернуть (Z), потом махнуть (X)
ORDER = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"]
for side in ("Left", "Right"):
    ORDER += [side + n for n in ("Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "Toes")]


def gauss(phase, center, width):
    d = (phase - center + 0.5) % 1.0 - 0.5
    return math.exp(-(d / width) ** 2)


def smooth(a, b, v):
    t = min(max((v - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def arms_down(p, s, side):
    p[(side + "Shoulder", "Y")] = s * 5
    p[(side + "UpperArm", "Y")] = s * 73


def idle_pose(t):
    """Стойка: дыхание, вес на правой ноге, взгляд по сторонам, трость упирается в пол."""
    p = {}
    breath = math.sin(2 * math.pi * t / 3.2)
    for s, side in ((1, "Left"), (-1, "Right")):
        arms_down(p, s, side)
        p[(side + "LowerArm", "Y")] = -s * 2
    p[("Chest", "X")] = -1.2 * breath
    p[("UpperChest", "X")] = -0.8 * breath
    p[("LeftShoulder", "Y")] += 0.8 * breath
    p[("RightShoulder", "Y")] -= 0.8 * breath
    # вес на правой ноге: таз смещён и чуть наклонён
    p[("Hips", "Y")] = 2.0
    p[("Spine", "Y")] = -2.5
    p[("LeftUpperLeg", "Y")] = -3.0
    p[("LeftUpperLeg", "X")] = -4.0
    p[("LeftLowerLeg", "X")] = 6.0
    p[("LeftFoot", "Z")] = 8.0
    p[("RightUpperLeg", "Y")] = -1.0
    # правая рука на трости, левая слегка согнута
    p[("RightUpperLeg", "X")] = 0.0
    p[("RightLowerArm", "X")] = -18
    p[("LeftLowerArm", "X")] = -10
    p[("LeftHand", "X")] = -6
    # голова: медленно оглядывается
    look = math.sin(2 * math.pi * t / 4.6)
    p[("Neck", "Z")] = 9 * look
    p[("Head", "Z")] = 7 * look
    p[("Head", "X")] = 2 * math.sin(2 * math.pi * t / 2.3) - 2
    p[("Hips", "_z")] = -0.004 * breath
    p[("Hips", "_x")] = -0.018
    return p


def leg(p, side, phase):
    """phase 0 — пятка впереди касается пола, 0.5 — нога сзади отрывается."""
    p[(side + "UpperLeg", "X")] = -6 - 19 * math.cos(2 * math.pi * phase) - 6 * gauss(phase, 0.85, 0.12)
    p[(side + "LowerLeg", "X")] = 4 + 12 * gauss(phase, 0.1, 0.07) + 18 * gauss(phase, 0.52, 0.08) \
        + 50 * gauss(phase, 0.72, 0.11)
    p[(side + "Foot", "X")] = -14 * gauss(phase, 0.98, 0.07) + 22 * gauss(phase, 0.56, 0.07) \
        - 8 * gauss(phase, 0.8, 0.08) + 6 * gauss(phase, 0.12, 0.05)
    p[(side + "Toes", "X")] = -30 * gauss(phase, 0.5, 0.06)


def walk_pose(phase):
    p = {}
    for s, side in ((1, "Left"), (-1, "Right")):
        arms_down(p, s, side)
        p[(side + "LowerArm", "Y")] = -s * 2
    leg(p, "Left", phase)
    leg(p, "Right", (phase + 0.5) % 1)
    w = 2 * math.pi * phase
    # таз: ниже всего в момент касания пятки, качается к опорной ноге и поворачивается за шагающей
    p[("Hips", "_z")] = -0.016 * math.cos(2 * w) - 0.012
    p[("Hips", "_x")] = -0.016 * math.sin(w)
    p[("Hips", "Z")] = -5 * math.cos(w)
    p[("Hips", "Y")] = 2.5 * math.sin(w)
    p[("Spine", "Z")] = 3 * math.cos(w)
    p[("Spine", "Y")] = -2 * math.sin(w)
    p[("Spine", "X")] = 3.5
    p[("Chest", "Z")] = 3 * math.cos(w)
    p[("Chest", "X")] = -1.5 + 0.8 * math.cos(2 * w)
    p[("Neck", "Z")] = -1.5 * math.cos(w)
    p[("Head", "X")] = -2.5 - 1.2 * math.cos(2 * w)
    # левая рука свободно маятником, напротив левой ноги
    p[("LeftUpperArm", "X")] = 14 * math.cos(w) + 2
    p[("LeftLowerArm", "X")] = -14 - 8 * (0.5 - 0.5 * math.cos(w))
    p[("LeftHand", "X")] = -6
    # правая с тростью: выносит её вперёд вместе с левой ногой, трость касается пола
    p[("RightUpperArm", "X")] = -9 * math.cos(w) - 4
    p[("RightLowerArm", "X")] = -22 - 6 * math.cos(w)
    p[("RightHand", "X")] = 6 * math.cos(w) + 4
    return p


def mix(a, b, k):
    keys = set(a) | set(b)
    return {key: a.get(key, 0.0) * (1 - k) + b.get(key, 0.0) * k for key in keys}


def pose_at(frame):
    t = (frame - 1) / FPS
    if frame <= IDLE:
        return idle_pose(t), 0.0
    phase_frames = frame - IDLE
    k = smooth(0, BLEND, phase_frames)
    phase = ((phase_frames - BLEND / 2) / CYCLE) % 1.0
    return mix(idle_pose(t), walk_pose(phase), k), k


def apply(rig, p):
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis.identity()
    for name in ORDER:
        pb = rig.pose.bones[name]
        rest = pb.bone.matrix_local.to_3x3()
        for axis in ("R", "Y", "Z", "X"):  # R — поворот вокруг X до всех остальных (вращение руки вдоль оси)
            deg = p.get((name, axis))
            if deg:
                real = "X" if axis == "R" else axis
                if axis == "X" and name.endswith(("LowerArm", "Hand")):
                    # локоть и кисть в T-позе сгибаются вокруг Z; минус по X — сгиб вперёд, как у ног
                    real, deg = "Z", deg * (1 if name.startswith("Left") else -1)
                local = rest.inverted() @ Matrix.Rotation(math.radians(deg), 3, real) @ rest
                pb.rotation_quaternion = local.to_quaternion() @ pb.rotation_quaternion
    hips = rig.pose.bones["Hips"]
    rest = hips.bone.matrix_local.to_3x3()
    hips.location = rest.inverted() @ V((p.get(("Hips", "_x"), 0.0), 0.0, p.get(("Hips", "_z"), 0.0)))


def animate(rig):
    travel = 0.0
    for f in range(1, FRAMES + 1):
        p, k = pose_at(f)
        apply(rig, p)
        if f > 1:
            travel += k * STRIDE / CYCLE
        rig.location = (0, -travel, 0)
        rig.keyframe_insert("location", frame=f)
        for pb in rig.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f)
        rig.pose.bones["Hips"].keyframe_insert("location", frame=f)
    return travel


def walk_phase(frame):
    """Фаза шага или None, пока персонаж стоит."""
    if frame <= IDLE + 2:
        return None
    return ((frame - IDLE - BLEND / 2) / CYCLE) % 1.0


def cane_matrix(tip, top, length):
    """Трость от наконечника к рукояти; крюк рукояти смотрит вперёд."""
    up = (top - tip).normalized()
    fwd = V((0, -1, 0))
    y = -(fwd - up * fwd.dot(up)).normalized()
    x = y.cross(up)
    rot = Matrix((x, y, up)).transposed().to_4x4()
    return Matrix.Translation(tip + up * length) @ rot @ Matrix.Diagonal((1, 1, length / 0.975, 1))


def plant_cane(rig):
    """Трость как у джентльмена: упирается в пол на шаг левой ногой, потом переносится вперёд.
    Пока наконечник стоит на полу, рука тянется к рукояти через IK."""
    scene = bpy.context.scene
    cane = bpy.data.objects["Reginald_Cane"]
    cane.hide_render = False
    cane.parent = None
    hand = rig.pose.bones["RightHand"]
    arm = rig.pose.bones["RightLowerArm"]
    grips, wrists = {}, {}
    for f in range(1, FRAMES + 1):
        scene.frame_set(f)
        m = rig.matrix_world
        grips[f] = m @ hand.head.lerp(hand.tail, 0.75) + V((0, -0.005, -0.012))
        wrists[f] = m @ arm.tail
    length = grips[1].z - 0.004
    # кадры, когда наконечник стоит на полу: стойка и первая половина шага левой ногой
    planted = {f: (walk_phase(f) is None or walk_phase(f) < 0.42) for f in range(1, FRAMES + 1)}
    # первый кадр каждой опоры
    starts = [f for f in range(1, FRAMES + 1) if planted[f] and (f == 1 or not planted[f - 1])]

    def tip_for(f):
        g = grips[f]
        if f == 1:  # в стойке трость стоит чуть впереди и сбоку
            direction, ahead = V((-0.35, -1, 0)).normalized(), 0.20
        else:
            direction, ahead = V((-0.06, -1, 0)).normalized(), 0.24
        return V((g.x, g.y, 0)) + direction * ahead

    tips = {s: tip_for(s) for s in starts}
    target = bpy.data.objects.new("cane_ik", None)
    scene.collection.objects.link(target)
    current, swing_from, swing_start = tips[1], None, None
    for f in range(1, FRAMES + 1):
        if planted[f]:
            if f in tips:
                current = tips[f]
            tip = current
            top = tip + (grips[f] - tip).normalized() * length
        else:
            if swing_from is None or planted[f - 1]:
                swing_from, swing_start = current, f
            nxt = next((s for s in starts if s > f), None)
            goal = tips[nxt] if nxt else current + V((0, -0.6, 0))
            span = (nxt or FRAMES) - swing_start
            k = smooth(0, 1, (f - swing_start) / max(span, 1))
            aim = swing_from.lerp(goal, k) + V((0, 0, 0.09 * math.sin(math.pi * k)))
            top = grips[f]
            tip = top - (top - aim).normalized() * length
        cane.matrix_world = cane_matrix(tip, top, length)
        cane.keyframe_insert("location", frame=f)
        cane.keyframe_insert("rotation_euler", frame=f)
        cane.keyframe_insert("scale", frame=f)
        target.location = top + (wrists[f] - grips[f])
        target.keyframe_insert("location", frame=f)
    pole = bpy.data.objects.new("cane_pole", None)
    scene.collection.objects.link(pole)
    pole.parent = rig
    pole.location = (-0.55, 0.55, 1.15)
    ik = arm.constraints.new("IK")
    ik.target, ik.pole_target, ik.chain_count = target, pole, 2
    ik.pole_angle = math.radians(-90)
    scene.frame_set(1)

def stage(rig, travel):
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 1, FRAMES
    plant_cane(rig)
    # пол
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, -6, 0))
    floor = bpy.context.active_object
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    tex = mat.node_tree.nodes.new("ShaderNodeTexChecker")
    tex.inputs["Scale"].default_value = 40
    tex.inputs["Color1"].default_value = (0.16, 0.14, 0.12, 1)
    tex.inputs["Color2"].default_value = (0.11, 0.10, 0.09, 1)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.55
    floor.data.materials.append(mat)
    # свет и камера едут за персонажем
    follow = bpy.data.objects.new("follow", None)
    scene.collection.objects.link(follow)
    follow.location = (0, 0, 0)
    follow.keyframe_insert("location", frame=1)
    for f in range(1, FRAMES + 1):
        scene.frame_set(f)
        follow.location = (0, rig.location.y, 0)
        follow.keyframe_insert("location", frame=f)
    for o in scene.objects:
        if o.type == "LIGHT":
            o.parent = follow
    camera = scene.camera
    camera.parent = follow
    camera.data.type = "PERSP"
    camera.data.lens = 40
    target = V((0, -0.3, 0.98))
    position = V((-2.7, -3.9, 1.3))
    camera.location = position
    camera.rotation_euler = (target - position).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.resolution_percentage = 100
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 6
    scene.cycles.transparent_max_bounces = 48
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                if any(d.type == kind for d in prefs.devices):
                    for d in prefs.devices:
                        d.use = d.type == kind
                    scene.cycles.device = "GPU"
                    print("DEVICE", kind)
                    break
            except TypeError:
                continue
    except KeyError:
        pass
    scene.render.image_settings.file_format = "PNG"


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = os.path.abspath(args[0])
    os.makedirs(out, exist_ok=True)
    first = int(args[1]) if len(args) > 1 else 1
    last = int(args[2]) if len(args) > 2 else FRAMES
    rig = bpy.data.objects["Armature"] if "Armature" in bpy.data.objects else \
        next(o for o in bpy.data.objects if o.type == "ARMATURE")
    travel = animate(rig)
    stage(rig, travel)
    print("FRAMES", FRAMES, "TRAVEL", round(travel, 2))
    scene = bpy.context.scene
    if len(args) > 3:  # проба: отдельные кадры
        for f in range(first, last + 1, int(args[3])):
            scene.frame_set(f)
            scene.render.filepath = os.path.join(out, "probe_%04d.png" % f)
            bpy.ops.render.render(write_still=True)
        return
    scene.frame_start, scene.frame_end = first, last
    scene.render.filepath = os.path.join(out, "f_")
    bpy.ops.render.render(animation=True)


if __name__ == "__main__":
    main()
