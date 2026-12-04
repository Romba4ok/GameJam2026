"""Выгружает босса «Артур (II)» для Unity: модель со скелетом и все анимации одним FBX.

Запуск (arthur.blend сохраняет arthur_character.py):
  blender -b --factory-startup --python arthur_export_unity.py -- <arthur.blend> <путь к Arthur.fbx>

Клипы в FBX называются Arthur_idle, Arthur_walk, Arthur_taunt, Arthur_shoot, Arthur_hit, Arthur_death.
Перемещение (шаг, отшатывание) записано в движение таза: в Unity его забирает Root Motion.
Револьвер в клип не входит: в стрельбе его держит правая рука, оружие крепится в Unity к RightHand.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import arthur_boss_anim as B  # noqa: E402
import reginald_anim as A  # noqa: E402

TO_UNITY = Matrix.Rotation(math.radians(-90), 4, "X")
LOOPS = ("idle", "walk")


def loop_idle():
    """Стойка ровно на 5 секунд: все колебания укладываются целиком, клип зацикливается без рывка."""
    return 121, lambda f: B.boss_idle((f - 1) / A.FPS, (2.5, 5.0, 2.5)), lambda f: (Vector((0, 0, 0)), 0.0), {}


def loop_walk():
    """Один цикл шага (два шага) без разгона: для зацикливания."""
    cycle, stride = 38, 1.20
    return cycle + 1, lambda f: B.boss_walk(((f - 1) / cycle) % 1.0), \
        lambda f: (Vector((0, -stride * (f - 1) / cycle, 0)), 0.0), {}


CLIPS = dict(B.CLIPS, idle=loop_idle, walk=loop_walk)


def bake(rig, name):
    frames, pose, root, _ = CLIPS[name]()
    action = bpy.data.actions.new("Arthur_" + name)
    action.use_fake_user = True
    rig.animation_data.action = action
    hips = rig.pose.bones["Hips"]
    rest = hips.bone.matrix_local.to_3x3()
    for f in range(1, frames + 1):
        p = pose(f)
        A.apply(rig, p)
        loc, _ = root(f)
        hips.location = rest.inverted() @ Vector((p.get(("Hips", "_x"), 0.0), loc.y, p.get(("Hips", "_z"), 0.0)))
        for pb in rig.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f)
        hips.keyframe_insert("location", frame=f)
    action.frame_range = (1, frames)
    action.use_frame_range = True
    if name in LOOPS:
        action.use_cyclic = True
    print("BAKED", action.name, frames)
    return action


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    blend, path = os.path.abspath(args[0]), os.path.abspath(args[1])
    # объекты переносятся в пустой несохранённый файл: иначе FBX запомнит полный путь к .blend на диске
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(blend, link=False) as (src, dst):
        dst.objects = [n for n in src.objects]
    for o in dst.objects:
        if o and o.type in ("ARMATURE", "MESH"):
            bpy.context.scene.collection.objects.link(o)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    rig.animation_data_create()
    rig.location, rig.rotation_euler = (0, 0, 0), (0, 0, 0)
    actions = [bake(rig, name) for name in B.CLIPS]
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    # NLA-дорожки: каждая анимация уходит в FBX отдельным клипом
    for action in actions:
        track = rig.animation_data.nla_tracks.new()
        track.name = action.name
        track.strips.new(action.name, int(action.frame_range[0]), action)
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]
    objects = [rig] + meshes
    for o in objects:
        o.data.transform(TO_UNITY)
    bpy.context.view_layer.update()
    for m in bpy.data.materials:
        if m.node_tree:
            for node in m.node_tree.nodes:
                if node.type == "TEX_IMAGE":
                    node.image = None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_space_transform=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_armature_deform_only=True, path_mode="STRIP",
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0)
    print("EXPORTED", path, [o.name for o in objects])


main()
