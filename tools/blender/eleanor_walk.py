"""Ходьба Элеоноры: петля 32 кадра при 24 к/с, клип Eleanor@Walk.fbx для Unity (Humanoid) и видео-превью.

Запуск:
  blender -b --factory-startup --python eleanor_walk.py -- <папка FBX> [<папка видео и кадров>]

Модель собирается заново из eleanor_character.py (около трёх минут). Чтобы не ждать, можно взять готовую
сцену из превью: переменная окружения ELEANOR_BLEND=<путь к eleanor.blend>.
Клип на месте: корень не едет, перемещает персонажа игра. Шаг около 0,5 м, скорость около 0,75 м/с.
Таз поднимается и опускается так, чтобы опорная нога всегда стояла на полу.
"""
import math
import os
import sys
import tempfile

import bpy
from mathutils import Matrix, Vector

V = Vector
HERE = os.path.dirname(os.path.abspath(__file__))
WALK = 32

# ---------- модель: eleanor_character.py без запуска main() ----------
src = open(os.path.join(HERE, "eleanor_character.py"), encoding="utf-8").read()
src = src[:src.rindex("\nmain()")]
E = {"__name__": "eleanor_base", "__file__": os.path.join(HERE, "eleanor_character.py")}
exec(compile(src, "eleanor_character.py", "exec"), E)
turn, SCALE, TO_UNITY = E["turn"], E["SCALE"], E["TO_UNITY"]


def near(phi, center, width):
    """Колокол вокруг фазы center (по кругу)."""
    d = (phi - center + math.pi) % (2 * math.pi) - math.pi
    return math.exp(-(d / width) ** 2)


def leg(phi):
    """Углы ноги в градусах. phi = 0: пятка встаёт на пол впереди, pi: нога сзади, отрыв носка.
    Бедро: минус — вперёд. Колено: плюс — сгиб. Стопа: плюс — носок вниз."""
    pi = math.pi
    thigh = -17 * math.cos(phi) - 2 + 4 * near(phi, 1.55 * pi, 0.35 * pi) * -1
    knee = 4 + 9 * near(phi, 0.15 * pi, 0.13 * pi) + 42 * near(phi, 1.42 * pi, 0.30 * pi)
    stance = 1 - 0.55 * near(phi, 1.5 * pi, 0.45 * pi)          # в опоре стопа лежит на полу
    foot = -(thigh + knee) * stance
    foot += 20 * near(phi, 1.06 * pi, 0.12 * pi)                 # толчок носком
    foot -= 9 * near(phi, 0.0, 0.09 * pi)                         # пятка, носок приподнят
    toes = -22 * near(phi, 1.06 * pi, 0.10 * pi)                  # пальцы сгибаются на толчке
    return thigh, knee, foot, toes


def pose(rig, f):
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    phi = 2 * math.pi * f / WALK
    c, s = math.cos(phi), math.sin(phi)
    # таз: поворот за шагающей ногой, мягкое покачивание бёдрами
    turn(rig, "Hips", "Z", -5 * c)
    turn(rig, "Hips", "Y", -3.5 * s)
    turn(rig, "Spine", "Z", 3 * c)
    turn(rig, "Spine", "Y", 2 * s)
    turn(rig, "Chest", "Z", 2.5 * c)
    turn(rig, "Chest", "X", -2)
    turn(rig, "UpperChest", "Y", 1 * s)
    turn(rig, "Neck", "Z", -2 * c)
    turn(rig, "Head", "X", 1.2 * math.cos(2 * phi))
    for side, phase in (("Left", phi), ("Right", phi + math.pi)):
        thigh, knee, foot, toes = leg(phase)
        turn(rig, side + "UpperLeg", "X", thigh)
        turn(rig, side + "LowerLeg", "X", knee)
        turn(rig, side + "Foot", "X", foot)
        turn(rig, side + "Toes", "X", toes)
    # руки опущены, локти чуть согнуты, сдержанная отмашка против ног
    for side, sgn, phase in (("Left", 1, phi + math.pi), ("Right", -1, phi)):
        swing = -9 * math.cos(phase)                              # минус — рука вперёд
        turn(rig, side + "Shoulder", "Y", sgn * 4)
        turn(rig, side + "UpperArm", "Y", sgn * 75)
        turn(rig, side + "UpperArm", "X", swing - 3)
        turn(rig, side + "LowerArm", "Z", -sgn * (22 + 8 * max(0.0, -math.cos(phase))))
        turn(rig, side + "LowerArm", "X", 0)
        turn(rig, side + "Hand", "Z", -sgn * 6)
    # таз по высоте: ниже всех стоящая точка ноги (лодыжка или подушечка стопы) касается пола
    bones = rig.pose.bones
    contact = min(min(bones[s + "Foot"].head.z - 0.095, bones[s + "Toes"].head.z - 0.030) for s in ("Left", "Right"))
    shift = 0.010 * s                                              # вес переносится на опорную ногу
    bones["Hips"].location = V((shift, -contact, 0))
    bpy.context.view_layer.update()


def bake(rig, frames, start=0):
    rig.animation_data_create()
    rig.animation_data.action = bpy.data.actions.new("Eleanor_Walk")
    for i, f in enumerate(frames):
        pose(rig, f)
        for pb in rig.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.keyframe_insert("rotation_quaternion", frame=start + i)
        rig.pose.bones["Hips"].keyframe_insert("location", frame=start + i)


def export_clip(path, rig):
    """Скелет с анимацией костей и привязанные к нему меши (Body, Hair, Brows): файл можно открыть и увидеть шаг."""
    objects = [rig] + [o for o in rig.children if o.type == "MESH"]
    m = TO_UNITY @ Matrix.Scale(SCALE, 4)
    for o in objects:
        o.data.transform(m)
    bpy.context.view_layer.update()
    saved = [(node, node.image) for mat in bpy.data.materials if mat.node_tree
             for node in mat.node_tree.nodes if node.type == "TEX_IMAGE"]
    for node, _ in saved:  # как в export() Реджинальда: без полных путей к картинкам
        node.image = None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode="STRIP")
    for node, image in saved:
        node.image = image
    for o in objects:
        o.data.transform(m.inverted())
    bpy.context.view_layer.update()


def stride(rig):
    """Сколько проходит стопа за полшага: так в видео персонаж едет без проскальзывания."""
    pose(rig, 0)
    a = rig.pose.bones["LeftFoot"].head.y
    pose(rig, WALK // 2 - 2)
    b = rig.pose.bones["LeftFoot"].head.y
    return (b - a) / (WALK // 2 - 2)


def video(rig, folder):
    sc = bpy.context.scene
    os.environ["ELEANOR_SHOTS"] = "none"
    E["previews"](folder, rig)                   # тот же свет и камера, что у превью, без снимков
    speed = stride(rig)
    floor = bpy.data.meshes.new("floor")
    floor.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)])
    mat = bpy.data.materials.new("floor")
    mat.diffuse_color = (0.12, 0.11, 0.10, 1)
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.11, 0.10, 1)
    floor.materials.append(mat)
    sc.collection.objects.link(bpy.data.objects.new("floor", floor))
    cycles = 2
    n = WALK * cycles
    bake(rig, [f % WALK for f in range(n + 1)])
    sc.render.engine = "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 32
    sc.render.fps = 24
    sc.frame_start, sc.frame_end = 0, n - 1
    cam = sc.camera
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.15
    sc.render.resolution_x, sc.render.resolution_y = 720, 1000
    sc.render.image_settings.file_format = "PNG"
    # ходьба на месте, как в игре: камера стоит, пол без рисунка
    for name, direction in (("side", (-1, 0, 0.06)), ("angle", (-0.7, -1, 0.15)), ("front", (0, -1, 0.05))):
        E["look"](cam, V((0, 0, 0.98)) + V(direction).normalized() * 6, V((0, 0, 0.98)))
        sc.render.filepath = os.path.join(folder, "walk_%s_" % name)
        bpy.ops.render.render(animation=True)
    print("SPEED m/s", round(speed * SCALE * 24, 2))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    fbx = os.path.abspath(args[0])
    os.makedirs(fbx, exist_ok=True)
    blend = os.environ.get("ELEANOR_BLEND")
    if blend:
        bpy.ops.wm.open_mainfile(filepath=blend)
        rig = bpy.data.objects["Eleanor_Rig"]
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        rig = E["build"](tempfile.mkdtemp())[0]
    sc = bpy.context.scene
    sc.render.fps = 24
    sc.frame_start, sc.frame_end = 0, WALK
    bake(rig, range(WALK + 1))
    export_clip(os.path.join(fbx, "Eleanor@Walk.fbx"), rig)
    print("CLIP Walk", WALK, "stride/frame", round(stride(rig), 4))
    rig.animation_data_clear()
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    if len(args) > 1:
        out = os.path.abspath(args[1])
        os.makedirs(out, exist_ok=True)
        video(rig, out)


main()
