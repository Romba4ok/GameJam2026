"""Анимации Забытого: ходьба (парение, петля 48 кадров) и удар когтями (36 кадров). Видео и .blend.

Запуск:
  blender -b --factory-startup --python forgotten_anim.py -- <папка видео> [--fast]

Двигаются части модели из enemies.py: корень Forgotten (наклон, подъём, выпад), Arm_L/R (плечо),
Cloak (балахон: поворот у кольца и формы Trail, WaveA, WaveB, Lift), Memories (кружение).
Кадры пишутся в <папка>/frames_*, видео собирает ffmpeg: forgotten_walk.mp4, forgotten_attack.mp4.
"""
import os
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403
import enemies  # noqa: E402

FPS = 24
WALK = 48
ATTACK = 36
LIFT = 0.25  # парение над полом, как в Forgotten.cs


def cloak_shapes(cloak):
    """Формы балахона: Trail (подол тянется назад), WaveA/WaveB (волна по подолу), Lift (подол взлетает при ударе)."""
    cloak.shape_key_add(name="Basis")
    keys = {n: cloak.shape_key_add(name=n, from_mix=False) for n in ("Trail", "WaveA", "WaveB", "Lift")}
    for k in ("WaveA", "WaveB"):
        keys[k].slider_min = -1.0
    for i, v in enumerate(cloak.data.vertices):
        x, y, z = v.co
        w = max(0.0, -z / 1.78) ** 1.4
        a = math.atan2(y, x)
        cx, cy = math.cos(a), math.sin(a)
        keys["Trail"].data[i].co = (x, y + 0.32 * w, z + 0.08 * w)
        for k, f in (("WaveA", math.sin), ("WaveB", math.cos)):
            d = 0.05 * w * f(a * 3 + z * 6)
            keys[k].data[i].co = (x + d * cx, y + d * cy, z)
        keys["Lift"].data[i].co = (x * (1 + 0.45 * w), y * (1 + 0.45 * w) + 0.1 * w, z + 0.22 * w)
    return {n: cloak.data.shape_keys.key_blocks[n] for n in keys}


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    if isinstance(a, dict):
        return {k: lerp(a[k], b[k], t) for k in a}
    if isinstance(a, tuple):
        return tuple(x + (y - x) * t for x, y in zip(a, b))
    return a + (b - a) * t


# Поза: наклоны в градусах вокруг осей Blender (X: + клонит верх вперёд / руку назад), смещения в игровых (r, u, f).
def walk_pose(f):
    t = 2 * math.pi * f / WALK
    return {
        "root_loc": (0.0, LIFT + 0.06 * math.sin(2 * t), 0.0),
        "root_rot": (7 + 1.5 * math.sin(2 * t), 3 * math.sin(t), 0.0),
        "arm_l": (-8 - 16 * math.sin(t), -4 - 2 * math.cos(t), 0.0),
        "arm_r": (-8 + 16 * math.sin(t), 4 + 2 * math.cos(t), 0.0),
        "cloak": (8 + 3 * math.sin(2 * t + 1), -2 * math.sin(t), 0.0),
        "trail": 0.6 + 0.15 * math.sin(2 * t + 1),
        "wave_a": math.sin(2 * t), "wave_b": math.cos(2 * t), "lift": 0.0,
        "eye": 12.0, "soul": 8.0,
    }


WIND = {
    "root_loc": (0.0, LIFT + 0.14, -0.1), "root_rot": (-12, 0.0, 0.0),
    "arm_l": (-145, -28, 0.0), "arm_r": (-145, 28, 0.0),
    "cloak": (-6, 0.0, 0.0), "trail": 0.2, "wave_a": 0.6, "wave_b": -0.4, "lift": 0.7,
    "eye": 30.0, "soul": 16.0,
}
STRIKE = {
    "root_loc": (0.0, LIFT + 0.05, 0.4), "root_rot": (24, 0.0, 0.0),
    "arm_l": (-55, 12, 0.0), "arm_r": (-55, -12, 0.0),
    "cloak": (18, 0.0, 0.0), "trail": 1.0, "wave_a": -0.5, "wave_b": 0.8, "lift": 0.2,
    "eye": 45.0, "soul": 22.0,
}


def attack_pose(f):
    rest = walk_pose(0)
    if f < 14:
        return lerp(rest, WIND, smooth(f / 14))
    if f < 19:
        return lerp(WIND, STRIKE, smooth((f - 14) / 5))
    return lerp(STRIKE, rest, smooth((f - 19) / 17))


def apply(frame, pose, rig):
    rt, arms, cloak, memories, keys, mats = rig
    rt.location = V(*pose["root_loc"])
    rt.rotation_euler = tuple(rad(a) for a in pose["root_rot"])
    for o, k in ((arms[0], "arm_l"), (arms[1], "arm_r"), (cloak, "cloak")):
        o.rotation_euler = tuple(rad(a) for a in pose[k])
        o.keyframe_insert("rotation_euler", frame=frame)
    rt.keyframe_insert("location", frame=frame)
    rt.keyframe_insert("rotation_euler", frame=frame)
    for k, name in (("trail", "Trail"), ("wave_a", "WaveA"), ("wave_b", "WaveB"), ("lift", "Lift")):
        keys[name].value = pose[k]
        keys[name].keyframe_insert("value", frame=frame)
    for name, k in (("EN_GhostEye", "eye"), ("EN_SoulGlow", "soul")):
        s = mats[name].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"]
        s.default_value = pose[k]
        s.keyframe_insert("default_value", frame=frame)
    memories.rotation_euler = (0, 0, -rad(memories["spin"]))
    memories.keyframe_insert("rotation_euler", frame=frame)


def stage(K):
    Fl = Part("Floor")
    Fl.box((0, -0.05, 0), (14, 0.1, 14), K.stone_dark)
    Fl.box((0, 4, -4.0), (14, 8, 0.2), K.stone_dark)
    Fl.obj()
    scene = bpy.context.scene
    world = bpy.data.worlds.new("night")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.012, 0.008, 0.01, 1)

    def light(kind, p, target, energy, color, size):
        Lt = bpy.data.lights.new("l", kind)
        Lt.energy, Lt.color = energy, color
        if kind == "AREA":
            Lt.size = size
        else:
            Lt.shadow_soft_size = size
        o = bpy.data.objects.new("l", Lt)
        kit.COLL.objects.link(o)
        if target:
            look(o, V(*p), V(*target))
        else:
            o.location = V(*p)

    light("AREA", (-2.5, 3.2, 3.5), (0, 1.4, 0), 320, (1.0, 0.85, 0.7), 2.5)
    light("AREA", (2.8, 2.2, 2.5), (0, 1.3, 0), 140, (0.75, 0.65, 1.0), 2.5)
    light("AREA", (0, 3.0, -3.0), (0, 1.6, 0), 450, (0.7, 0.6, 1.0), 3.0)
    light("POINT", (0, 2.0, 0.3), None, 15, (0.75, 0.6, 1.0), 0.1)
    light("POINT", (0, 0.6, 0.3), None, 25, (0.75, 0.6, 1.0), 0.3)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    kit.COLL.objects.link(cam)
    scene.camera = cam
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    try:
        scene.eevee.taa_render_samples = 32
    except AttributeError:
        pass
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.fps = FPS
    scene.render.image_settings.file_format = "PNG"
    return cam


def shoot(scene, cam, folder, name, frames, pos, target, lens, fast):
    cam.data.lens = lens
    look(cam, V(*pos), V(*target))
    out = os.path.join(folder, "frames_" + name)
    shutil.rmtree(out, ignore_errors=True)
    os.makedirs(out)
    scene.frame_start, scene.frame_end = frames
    if fast:
        scene.frame_end = scene.frame_start
    scene.render.filepath = os.path.join(out, "f_")
    bpy.ops.render.render(animation=True)
    ff = shutil.which("ffmpeg")
    if ff and not fast:
        mp4 = os.path.join(folder, "forgotten_%s.mp4" % name)
        subprocess.run([ff, "-y", "-loglevel", "error", "-framerate", str(FPS), "-start_number", str(frames[0]),
                        "-i", os.path.join(out, "f_%04d.png"), "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "18", mp4],
                       check=True)
        print("VIDEO", mp4)


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    folder = os.path.abspath(args[0])
    os.makedirs(folder, exist_ok=True)
    fast = "--fast" in sys.argv
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    enemies.extra_materials(K)
    rt = enemies.forgotten(K)
    find = {o.name: o for o in rt.children_recursive}
    arms = (find["Arm_L"], find["Arm_R"])
    cloak, memories = find["Cloak"], find["Memories"]
    keys = cloak_shapes(cloak)
    mats = {m.name: m for m in bpy.data.materials}
    rig = (rt, arms, cloak, memories, keys, mats)
    scene = bpy.context.scene
    # Ходьба: две петли (кадры 1–96), затем два удара (97–168). Воспоминания кружат всё время.
    spin = 0.0
    for f in range(2 * WALK + 1):
        memories["spin"] = spin
        apply(1 + f, walk_pose(f % WALK), rig)
        spin += 90.0 / FPS
    for f in range(2 * ATTACK):
        g = f % ATTACK
        spin += 90.0 / FPS * (3.0 if 12 <= g < 22 else 1.0)
        memories["spin"] = spin
        apply(2 * WALK + 2 + f, attack_pose(g), rig)
    cam = stage(K)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "forgotten_anim.blend"))
    shoot(scene, cam, folder, "walk", (1, 2 * WALK), (-3.4, 1.8, 4.4), (0, 1.35, 0), 35, fast)
    shoot(scene, cam, folder, "attack", (2 * WALK + 2, 2 * WALK + 1 + 2 * ATTACK), (4.6, 1.7, 2.4), (0, 1.4, 0.2), 33, fast)


main()
