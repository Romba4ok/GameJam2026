"""Анимации Часового: ходьба (петля) и удар сверху. Экспорт клипов в FBX и видео-превью.

Запуск:
  blender -b --factory-startup --python clockwork_anim.py -- <папка FBX> [<папка кадров видео>]

Клипы: Clockwork@Walk.fbx (32 кадра, 24 к/с, петля) и Clockwork@Attack.fbx (40 кадров, удар на 20-м кадре).
Двигаются только части модели (Body, Arm_L/R, Leg_L/R, Gear, Core, Shutter), корень Clockwork стоит на месте:
перемещает врага игра. Модель та же, что в enemies.py.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import enemies  # noqa: E402
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403

WALK, ATTACK = 32, 40
HIP = (0, 0.9, 0)  # вокруг этой точки наклоняется и поворачивается корпус
UPPER = ("Body", "Gear", "Core", "Shutter", "Arm_L", "Arm_R")


def axis_rot(a, deg):
    return Matrix.Rotation(rad(deg), 3, V(*a))


# Знак так, чтобы положительный угол уводил висящую руку вперёд (+f).
_S = 1.0 if (axis_rot((1, 0, 0), 10) @ V(0, -1, 0)).dot(V(0, 0, 1)) > 0 else -1.0


def pitch(deg):
    return axis_rot((1, 0, 0), _S * deg)


def ease(t):
    return t * t * (3 - 2 * t)


def keys(track, f):
    """track: [(кадр, значения...)], плавный переход между ключами."""
    for (f0, *a), (f1, *b) in zip(track, track[1:]):
        if f0 <= f <= f1:
            t = ease((f - f0) / (f1 - f0)) if f1 > f0 else 1.0
            return [x + (y - x) * t for x, y in zip(a, b)]
    return list(track[-1][1:])


def walk_pose(f):
    t = 2 * math.pi * f / WALK
    s = math.sin(t)
    return dict(legL=24 * s, legR=-24 * s, armL=-16 * s, armR=16 * s, lean=2.0, roll=2.5 * s, yaw=-4 * s,
                bob=-0.05 * s * s, gear=180 * f / WALK)


# кадр, правая рука, левая рука, наклон вперёд, поворот корпуса, присед, левая нога, правая нога
ATTACK_KEYS = [(0, 0, 0, 0, 0, 0, 0, 0),
               (12, 160, -15, -8, -12, 0.02, 0, 0),
               (16, 168, -18, -9, -14, 0.02, 0, 0),
               (20, 75, 24, 17, 12, -0.05, 18, -14),
               (28, 72, 20, 15, 10, -0.05, 18, -14),
               (40, 0, 0, 0, 0, 0, 0, 0)]


def attack_pose(f):
    armR, armL, lean, yaw, bob, legL, legR = keys(ATTACK_KEYS, f)
    return dict(legL=legL, legR=legR, armL=armL, armR=armR, lean=lean, roll=0.0, yaw=yaw, bob=bob, gear=90 * f / ATTACK)


def part_deltas(parts, pose):
    """Поворот и сдвиг каждой части в осях Blender: корпус вокруг HIP, руки, ноги и шестерня вокруг своих точек."""
    R = axis_rot((0, 1, 0), pose["yaw"]) @ pitch(pose["lean"]) @ axis_rot((0, 0, 1), pose["roll"])
    off = V(0, pose["bob"], 0)
    h = V(*HIP)
    own = {"Arm_L": pitch(pose["armL"]), "Arm_R": pitch(pose["armR"]), "Leg_L": pitch(pose["legL"]),
           "Leg_R": pitch(pose["legR"]), "Gear": axis_rot((0, 0, 1), pose["gear"])}
    out = {}
    for name, o in parts.items():
        p = o.matrix_world.translation.copy()
        D = own.get(name, Matrix.Identity(3))
        if name in UPPER:
            out[name] = (R @ D, R @ (p - h) + h + off - p)
        else:
            out[name] = (D, off.copy())
    return out


def bake(parts, poses, unity, start=0):
    """Ключ на каждый кадр. unity=True: значения сразу в осях Unity (export() переводит оси через matrix_world)."""
    C = C_UNITY.to_3x3()
    Ci = C.inverted()
    prev = {}
    for i, pose in enumerate(poses):
        for name, (D, loc) in part_deltas(parts, pose).items():
            o = parts[name]
            if unity:
                D, loc = C @ D @ Ci, C @ loc
            e = D.to_euler("XYZ", prev[name]) if name in prev else D.to_euler("XYZ")
            prev[name] = e
            o.delta_rotation_euler, o.delta_location = e, loc
            o.keyframe_insert("delta_rotation_euler", frame=start + i)
            o.keyframe_insert("delta_location", frame=start + i)


def clear(parts):
    for o in parts.values():
        o.animation_data_clear()
        o.delta_rotation_euler, o.delta_location = (0, 0, 0), (0, 0, 0)
    bpy.context.scene.frame_set(0)


def video(K, rt, parts, folder):
    """Кадры видео: Часовой идёт к камере три шага-цикла, затем дважды бьёт."""
    sc = bpy.context.scene
    walk = [walk_pose(f % WALK) for f in range(WALK * 3)]
    stand = [attack_pose(0)] * 8
    hit = [attack_pose(f) for f in range(ATTACK + 1)]
    poses = walk + stand + hit + stand + hit + [attack_pose(0)] * 12
    bake(parts, poses, unity=False)
    z0, speed = -2.8, 1.33 / WALK
    for f in range(len(poses)):
        rt.location = V(0, 0, z0 + speed * min(f, len(walk)))
        rt.keyframe_insert("location", frame=f)
    top = root("Top")
    rt.parent = top
    Fl = Part("Floor")
    Fl.box((0, -0.05, 0), (16, 0.1, 16), K.stone_dark)
    Fl.box((0, 4, -6), (16, 8, 0.2), K.stone_dark)
    Fl.obj(parent=top)
    cfg = {
        "world": (0.03, 0.035, 0.045),
        "fog": ((0, 1.5, 0), (12, 4, 12), 0.004),
        "areas": [((-2.5, 3.5, 4), (0, 1.2, 0), 700, (1.0, 0.85, 0.7), 3.0),
                  ((3.0, 2.5, -3.5), (0, 1.2, 0), 400, (1.0, 0.85, 0.7), 3.0),
                  ((4.0, 2.5, 2.0), (0, 1.2, 0), 300, (0.6, 0.75, 1.0), 3.0)],
        "magic": 15, "exposure": 0.2, "shots": [],
    }
    render(folder, top, {}, cfg)
    core = parts["Core"]
    for o in list(sc.objects):
        if o.type == "LIGHT" and o.data.type == "POINT":
            mw = o.matrix_world.copy()
            o.parent = core
            o.matrix_world = mw
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.eevee.taa_render_samples = 32
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.render.fps = 24
    sc.frame_start, sc.frame_end = 0, len(poses) - 1
    cam = sc.camera
    cam.data.lens = 30
    look(cam, V(4.6, 2.0, 6.0), V(0, 1.25, -0.6))
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = os.path.join(folder, "f_")
    bpy.ops.render.render(animation=True)


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    fbx = os.path.abspath(args[0])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    enemies.extra_materials(K)
    rt = enemies.clockwork(K)
    bpy.context.view_layer.update()
    parts = {o.name: o for o in rt.children if o.type == "MESH"}
    sc = bpy.context.scene
    sc.render.fps = 24
    os.makedirs(fbx, exist_ok=True)
    opts = dict(bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                bake_anim_simplify_factor=0.0)
    for name, n, pose in (("Walk", WALK, walk_pose), ("Attack", ATTACK, attack_pose)):
        sc.frame_start, sc.frame_end = 0, n
        bake(parts, [pose(f) for f in range(n + 1)], unity=True)
        export(os.path.join(fbx, "Clockwork@%s.fbx" % name), rt, **opts)
        clear(parts)
        print("CLIP", name, n)
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        video(K, rt, parts, out)


if __name__ == "__main__":
    main()
