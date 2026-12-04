"""Анимации финального босса «Артур (II)»: стойка, шаг, насмешка, стрельба, получение удара, поражение.

Запуск (arthur.blend сохраняет arthur_character.py, vanderbilt.blend — vanderbilt_revolver.py):
  blender -b arthur.blend --python arthur_boss_anim.py -- <клип> <папка кадров> <vanderbilt.blend> [шаг пробы]
Клипы: idle, walk, taunt, shoot, hit, death.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import reginald_anim as A  # noqa: E402  общие кости, порядок поворотов и apply()

V = Vector
gauss, smooth, mix, apply = A.gauss, A.smooth, A.mix, A.apply


def add(p, key, deg):
    p[key] = p.get(key, 0.0) + deg
    return p


def keyed(keys, f):
    """keys: (кадр, поза, смещение по Y); плавный переход между ключами."""
    for (f0, p0, m0), (f1, p1, m1) in zip(keys, keys[1:]):
        if f <= f1:
            k = smooth(f0, f1, f)
            return mix(p0, p1, k), m0 + (m1 - m0) * k
    return keys[-1][1], keys[-1][2]


# ---------- позы ----------
def boss_idle(t, periods=(3.6, 5.5, 2.7)):
    """Стойка хозяина положения: спина прямая, подбородок приподнят, руки свободно, медленное дыхание.
    periods: дыхание, взгляд по сторонам, кивок (секунды)."""
    p = {}
    breath = math.sin(2 * math.pi * t / periods[0])
    for s, side in ((1, "Left"), (-1, "Right")):
        A.arms_down(p, s, side)
        p[(side + "LowerArm", "Y")] = -s * 2
        p[(side + "LowerArm", "X")] = -9
        p[(side + "Hand", "X")] = -5
    p[("Chest", "X")] = -1.0 * breath - 1.5
    p[("UpperChest", "X")] = -0.8 * breath - 1.5
    p[("LeftShoulder", "Y")] += 0.7 * breath
    p[("RightShoulder", "Y")] -= 0.7 * breath
    p[("Hips", "Y")] = 1.5
    p[("Spine", "Y")] = -2.0
    p[("LeftUpperLeg", "Y")] = -3.0
    p[("LeftUpperLeg", "X")] = -3.0
    p[("LeftLowerLeg", "X")] = 4.0
    p[("LeftFoot", "Z")] = 10.0
    p[("RightUpperLeg", "Y")] = -1.0
    look = math.sin(2 * math.pi * t / periods[1])
    p[("Neck", "Z")] = 6 * look
    p[("Head", "Z")] = 5 * look
    p[("Head", "X")] = -4 + 1.5 * math.sin(2 * math.pi * t / periods[2])
    p[("Head", "Y")] = 3.0
    p[("Hips", "_z")] = -0.003 * breath
    p[("Hips", "_x")] = -0.014
    return p


def boss_walk(phase):
    """Неторопливый уверенный шаг: обе руки качаются свободно, корпус прямой."""
    p = {}
    for s, side in ((1, "Left"), (-1, "Right")):
        A.arms_down(p, s, side)
        p[(side + "LowerArm", "Y")] = -s * 2
    A.leg(p, "Left", phase)
    A.leg(p, "Right", (phase + 0.5) % 1)
    w = 2 * math.pi * phase
    p[("Hips", "_z")] = -0.014 * math.cos(2 * w) - 0.010
    p[("Hips", "_x")] = -0.014 * math.sin(w)
    p[("Hips", "Z")] = -5 * math.cos(w)
    p[("Hips", "Y")] = 2.0 * math.sin(w)
    p[("Spine", "Z")] = 3 * math.cos(w)
    p[("Spine", "Y")] = -1.5 * math.sin(w)
    p[("Spine", "X")] = 1.0
    p[("Chest", "Z")] = 3 * math.cos(w)
    p[("Chest", "X")] = -2.5 + 0.6 * math.cos(2 * w)
    p[("Neck", "Z")] = -1.5 * math.cos(w)
    p[("Head", "X")] = -4.5 - 1.0 * math.cos(2 * w)
    p[("LeftUpperArm", "X")] = 13 * math.cos(w) + 2
    p[("LeftLowerArm", "X")] = -12 - 8 * (0.5 - 0.5 * math.cos(w))
    p[("LeftHand", "X")] = -6
    p[("RightUpperArm", "X")] = -13 * math.cos(w) + 2
    p[("RightLowerArm", "X")] = -12 - 8 * (0.5 + 0.5 * math.cos(w))
    p[("RightHand", "X")] = -6
    return p


def stance(p, twist=15.0):
    """Боевая стойка: ноги шире, правое плечо вперёд."""
    p[("Hips", "Z")] = twist
    p[("Spine", "Z")] = -0.3 * twist
    p[("LeftUpperLeg", "Y")] = -5
    p[("LeftUpperLeg", "X")] = -10
    p[("LeftLowerLeg", "X")] = 12
    p[("LeftFoot", "X")] = -2
    p[("RightUpperLeg", "Y")] = 5
    p[("RightUpperLeg", "X")] = 9
    p[("RightLowerLeg", "X")] = 10
    p[("RightFoot", "X")] = -6
    p[("Hips", "_z")] = -0.02
    return p


def free_left(p):
    A.arms_down(p, 1, "Left")
    p[("LeftLowerArm", "X")] = -16
    p[("LeftHand", "X")] = -6
    return p


def low_ready(p):
    A.arms_down(p, -1, "Right")
    p[("RightUpperArm", "X")] = -14
    p[("RightLowerArm", "X")] = -42
    p[("RightHand", "X")] = -10
    return p


def aim_arm(p, rel_yaw, pitch, twist):
    body = rel_yaw - twist * 0.7
    p[("Spine", "Z")] = p.get(("Spine", "Z"), 0.0) + 0.18 * body
    p[("Chest", "Z")] = 0.22 * body
    p[("UpperChest", "Z")] = 0.2 * body
    p[("Chest", "X")] = -0.25 * pitch
    p[("RightShoulder", "Y")] = 4
    p[("RightUpperArm", "R")] = -90
    p[("RightUpperArm", "Z")] = 90 + 0.4 * body - 0.3 * twist
    p[("RightUpperArm", "X")] = -0.75 * pitch
    p[("RightLowerArm", "X")] = -2
    p[("RightHand", "X")] = 0
    p[("Neck", "Z")] = 0.2 * body - 0.3 * twist
    p[("Head", "Z")] = 0.15 * body - 0.2 * twist
    p[("Head", "X")] = -0.5 * pitch - 3
    return p


def recoil(p, frame, shots):
    k = sum(math.exp(-(frame - s) / 3.0) * (1 - math.exp(-(frame - s + 1) * 2)) for s in shots if frame >= s)
    add(p, ("RightUpperArm", "X"), -16 * k)
    add(p, ("UpperChest", "X"), -2.5 * k)
    add(p, ("Head", "X"), -1.5 * k)
    return p


# ---------- клипы: (кадров, поза(f), корень(f) -> (смещение, поворот), настройки) ----------
def clip_idle():
    frames = 72
    return frames, lambda f: boss_idle((f - 1) / A.FPS), lambda f: (V((0, 0, 0)), 0.0), \
        dict(gun=False, cam=(V((-2.2, -3.4, 1.35)), V((0, 0, 1.0)), 40))


def clip_walk():
    start, blend, cycle, cycles, stride = 6, 14, 38, 2, 1.20
    frames = start + blend + cycle * cycles

    def pose(f):
        t = (f - 1) / A.FPS
        if f <= start:
            return boss_idle(t)
        k = smooth(0, blend, f - start)
        phase = ((f - start - blend / 2) / cycle) % 1.0
        return mix(boss_idle(t), boss_walk(phase), k)

    travel = {1: 0.0}
    for f in range(2, frames + 1):
        travel[f] = travel[f - 1] + smooth(0, blend, f - start) * stride / cycle * (f > start)

    return frames, pose, lambda f: (V((0, -travel[f], 0)), 0.0), \
        dict(gun=False, cam=(V((-2.7, -3.9, 1.3)), V((0, -0.3, 0.98)), 40))


def clip_taunt():
    """Насмешка: разводит руки, откидывается и смеётся."""
    base = boss_idle(0.0)
    wide = dict(base)
    for s, side in ((1, "Left"), (-1, "Right")):
        wide[(side + "UpperArm", "Y")] = s * 46
        wide[(side + "UpperArm", "X")] = -32
        wide[(side + "LowerArm", "X")] = -30
        wide[(side + "Hand", "X")] = 14
        wide[(side + "LowerArm", "Y")] = -s * 10
    wide.update({("Spine", "X"): -5, ("Chest", "X"): -5, ("UpperChest", "X"): -3, ("Head", "X"): -12,
                 ("Neck", "Z"): 0, ("Head", "Z"): 0, ("Head", "Y"): 6})
    keys = [(1, base, 0.0), (10, base, 0.0), (24, wide, 0.0), (64, wide, 0.0), (82, base, 0.0), (90, base, 0.0)]
    frames = 90

    def pose(f):
        p = keyed(keys, f)[0]
        laugh = smooth(22, 28, f) * (1 - smooth(60, 70, f))
        bob = math.sin(2 * math.pi * f / 7.0) * laugh
        add(p, ("UpperChest", "X"), 3.5 * bob)
        add(p, ("Chest", "X"), 2.0 * bob)
        add(p, ("Head", "X"), -3.0 * bob)
        add(p, ("LeftShoulder", "Y"), 2.0 * bob)
        add(p, ("RightShoulder", "Y"), -2.0 * bob)
        return p

    return frames, pose, lambda f: (V((0, 0, 0)), 0.0), \
        dict(gun=False, cam=(V((-1.5, -3.0, 1.45)), V((0, 0, 1.2)), 40))


SHOTS = (28, 44, 60)


def clip_shoot():
    frames, twist = 90, 16.0

    def pose(f):
        p = free_left(stance({}, twist))
        p[("LeftLowerArm", "X")] = -40   # левая рука у пояса
        low = low_ready(dict(p))
        aimed = recoil(aim_arm(dict(p), 0.0, 0.0, twist), f, SHOTS)
        out = mix(low, aimed, smooth(8, 20, f) * (1 - smooth(76, 88, f)))
        add(out, ("UpperChest", "X"), -0.8 * math.sin(2 * math.pi * f / 70))
        return out

    return frames, pose, lambda f: (V((0, 0, 0)), 0.0), \
        dict(gun=True, shots=SHOTS, cam=(V((-2.6, -2.2, 1.55)), V((0, -0.75, 1.25)), 35))


def hit_pose(strength):
    p = boss_idle(0.0)
    add(p, ("Spine", "X"), -9 * strength)
    add(p, ("Chest", "X"), -7 * strength)
    add(p, ("Head", "X"), -14 * strength)
    add(p, ("Head", "Z"), 10 * strength)
    add(p, ("Hips", "Z"), -8 * strength)
    for s, side in ((1, "Left"), (-1, "Right")):
        add(p, (side + "UpperArm", "X"), 16 * strength)
        add(p, (side + "UpperArm", "Y"), -s * 12 * strength)
        add(p, (side + "LowerArm", "X"), -20 * strength)
    add(p, ("RightUpperLeg", "X"), 14 * strength)
    add(p, ("LeftLowerLeg", "X"), 10 * strength)
    return p


def clip_hit():
    """Получает удар: отшатывается назад на полшага и выпрямляется."""
    keys = [(1, boss_idle(0.0), 0.0), (4, hit_pose(1.4), 0.06), (11, hit_pose(0.8), 0.14),
            (24, hit_pose(0.1), 0.16), (32, boss_idle(0.0), 0.16)]
    frames = 32
    return frames, lambda f: keyed(keys, f)[0], lambda f: (V((0, keyed(keys, f)[1], 0)), 0.0), \
        dict(gun=False, cam=(V((-2.4, -3.0, 1.3)), V((0, 0, 1.0)), 40))


def clip_death():
    """Поражение: отшатывается, сгибается, падает на колени и оседает на пятки, голова опущена."""
    hunch = hit_pose(0.2)
    hunch.update({("Spine", "X"): 14, ("Chest", "X"): 8, ("Head", "X"): 16, ("LeftLowerLeg", "X"): 22,
                  ("RightLowerLeg", "X"): 18, ("LeftUpperLeg", "X"): -8, ("Hips", "_z"): -0.05})
    for s, side in ((1, "Left"), (-1, "Right")):
        hunch[(side + "UpperArm", "X")] = -18
        hunch[(side + "LowerArm", "X")] = -40
    kneel = {}
    for s, side in ((1, "Left"), (-1, "Right")):
        A.arms_down(kneel, s, side)
        kneel[(side + "UpperArm", "X")] = -14
        kneel[(side + "LowerArm", "X")] = -22
        kneel[(side + "UpperLeg", "X")] = -10
        kneel[(side + "LowerLeg", "X")] = 95
        kneel[(side + "Foot", "X")] = 55
        kneel[(side + "UpperLeg", "Y")] = -s * 3
    kneel.update({("Hips", "_z"): -0.47, ("Spine", "X"): 10, ("Chest", "X"): 6, ("Head", "X"): 14})
    slump = {}
    for s, side in ((1, "Left"), (-1, "Right")):
        A.arms_down(slump, s, side)
        slump[(side + "UpperArm", "X")] = -22
        slump[(side + "UpperArm", "Y")] = s * 80
        slump[(side + "LowerArm", "X")] = -8
        slump[(side + "UpperLeg", "X")] = -55
        slump[(side + "LowerLeg", "X")] = 140
        slump[(side + "Foot", "X")] = 65
        slump[(side + "UpperLeg", "Y")] = -s * 5
    slump.update({("Hips", "_z"): -0.69, ("Spine", "X"): 32, ("Chest", "X"): 18, ("UpperChest", "X"): 10,
                  ("Neck", "X"): 16, ("Head", "X"): 20, ("Head", "Z"): -6})
    keys = [(1, boss_idle(0.0), 0.0), (5, hit_pose(1.0), 0.06), (16, hunch, 0.02), (32, kneel, -0.22),
            (38, kneel, -0.22), (60, slump, 0.06), (96, slump, 0.06)]
    frames = 96

    def pose(f):
        p = keyed(keys, f)[0]
        fade = smooth(60, 90, f)
        add(p, ("UpperChest", "X"), 1.2 * math.sin(2 * math.pi * f / 40) * (1 - fade))
        return p

    return frames, pose, lambda f: (V((0, keyed(keys, f)[1], 0)), 0.0), \
        dict(gun=False, cam=(V((-2.5, -3.2, 1.25)), V((0, -0.1, 0.85)), 36))


CLIPS = {"idle": clip_idle, "walk": clip_walk, "taunt": clip_taunt, "shoot": clip_shoot, "hit": clip_hit,
         "death": clip_death}


# ---------- сцена ----------
def load_gun(path):
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = list(src.objects)
    gun = next(o for o in dst.objects if o and o.name == "Vanderbilt_M1879")
    keep = []

    def walk(o):
        keep.append(o)
        for c in o.children:
            walk(c)

    walk(gun)
    for o in keep:
        bpy.context.scene.collection.objects.link(o)
    gun.parent = None
    gun.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.update()
    return gun


def attach(rig, obj, bone, world):
    obj.parent = rig
    obj.parent_type = "BONE"
    obj.parent_bone = bone
    bpy.context.view_layer.update()
    obj.matrix_world = world


def emissive(name, color, strength):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    em = nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*color, 1)
    em.inputs["Strength"].default_value = strength
    out = nodes.new("ShaderNodeOutputMaterial")
    mat.node_tree.links.new(em.outputs[0], out.inputs[0])
    return mat


def setup(rig, info, frames, roots):
    scene = bpy.context.scene
    scene.render.fps = A.FPS
    scene.frame_start, scene.frame_end = 1, frames
    if info["gun"]:
        gun = load_gun(info["blend"])
        apply(rig, aim_arm({}, 0.0, 0.0, 0.0))
        rig.location, rig.rotation_euler = (0, 0, 0), (0, 0, 0)
        bpy.context.view_layer.update()
        hand = rig.pose.bones["RightHand"]
        fwd = (hand.tail - hand.head).normalized()
        up = (V((0, 0, 1)) - fwd * fwd.z).normalized()
        y = -fwd
        x = y.cross(up)
        rot = Matrix((x, y, up)).transposed().to_4x4()
        grip = hand.head.lerp(hand.tail, 0.2) + up * -0.022
        attach(rig, gun, "RightHand", Matrix.Translation(grip) @ rot)
        muzzle = bpy.data.objects["Muzzle"]
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.035)
        flash = bpy.context.active_object
        flash.data.materials.append(emissive("Flash", (1.0, 0.62, 0.25), 60))
        flash.parent = muzzle
        flash.location = (0, -0.07, 0)
        light = bpy.data.lights.new("flash", "POINT")
        light.color, light.shadow_soft_size = (1.0, 0.65, 0.3), 0.05
        lamp = bpy.data.objects.new("flash_light", light)
        scene.collection.objects.link(lamp)
        lamp.parent = muzzle
        lamp.location = (0, -0.1, 0)
        for f in range(1, frames + 1):
            on = any(0 <= f - s < 2 for s in info["shots"])
            first = any(f == s for s in info["shots"])
            sc = (1.0 if first else 0.6) if on else 0.0001
            flash.scale = (sc * 0.9, sc * 2.4, sc * 0.9)
            flash.keyframe_insert("scale", frame=f)
            light.energy = (900 if first else 250) if on else 0.0
            light.keyframe_insert("energy", frame=f)
    # пол
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, 0))
    floor = bpy.context.active_object
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    tex = mat.node_tree.nodes.new("ShaderNodeTexChecker")
    tex.inputs["Scale"].default_value = 200
    tex.inputs["Color1"].default_value = (0.13, 0.11, 0.10, 1)
    tex.inputs["Color2"].default_value = (0.09, 0.08, 0.07, 1)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.55
    floor.data.materials.append(mat)
    # свет и камера едут за персонажем
    follow = bpy.data.objects.new("follow", None)
    scene.collection.objects.link(follow)
    for f in range(1, frames + 1):
        follow.location = roots[f][0]
        follow.keyframe_insert("location", frame=f)
    for o in scene.objects:
        if o.type == "LIGHT" and o.name != "flash_light":
            o.parent = follow
    camera = scene.camera
    camera.data.type = "PERSP"
    position, look_at, lens = info["cam"]
    camera.parent = follow
    camera.data.lens = lens
    camera.location = position
    camera.rotation_euler = (look_at - position).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.resolution_percentage = 100
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 6
    scene.cycles.transparent_max_bounces = 48
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
        except TypeError:
            continue
        if any(d.type == kind for d in prefs.devices):
            for d in prefs.devices:
                d.use = d.type == kind
            scene.cycles.device = "GPU"
            break
    scene.render.image_settings.file_format = "PNG"


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    name, out, blend = args[0], os.path.abspath(args[1]), os.path.abspath(args[2])
    probe = int(args[3]) if len(args) > 3 else 0
    os.makedirs(out, exist_ok=True)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    frames, pose, root, info = CLIPS[name]()
    info["blend"] = blend
    roots = {f: root(f) for f in range(1, frames + 1)}
    setup(rig, info, frames, roots)
    rig.rotation_mode = "XYZ"
    action = bpy.data.actions.new("Arthur_" + name)
    rig.animation_data_create().action = action
    for f in range(1, frames + 1):
        apply(rig, pose(f))
        loc, yaw = roots[f]
        rig.location = loc
        rig.rotation_euler = (0, 0, math.radians(yaw))
        rig.keyframe_insert("location", frame=f)
        rig.keyframe_insert("rotation_euler", frame=f)
        for pb in rig.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f)
        rig.pose.bones["Hips"].keyframe_insert("location", frame=f)
    print("CLIP", name, "FRAMES", frames)
    scene = bpy.context.scene
    if probe:
        for f in range(1, frames + 1, probe):
            scene.frame_set(f)
            scene.render.filepath = os.path.join(out, "probe_%04d.png" % f)
            bpy.ops.render.render(write_still=True)
        return
    scene.render.filepath = os.path.join(out, "f_")
    bpy.ops.render.render(animation=True)


if __name__ == "__main__":
    main()
