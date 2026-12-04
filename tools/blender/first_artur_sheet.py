"""Превью Первого Артура как на эскизе: спереди, сбоку, сзади, в 3/4 и крупно голова.

Запуск:
  blender -b --factory-startup --python first_artur_sheet.py -- <папка превью> [--fast]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import location_kit as kit  # noqa: E402
from location_kit import *  # noqa: E402,F403
import characters as ch  # noqa: E402
import collect_materials as cm  # noqa: E402

TEXTURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Game", "Assets", "Art", "Textures")


def textured(top):
    """Текстуры поверхностей как в Unity: развёртка «кубом» в метрах (box_uv), оттенок T_<вид> умножается на цвет,
    T_<вид>_N даёт рельеф. Вид и размер плитки берутся из collect_materials.TEXTURES по имени материала."""
    done = set()
    for o in [top, *top.children_recursive]:
        if o.type == "MESH" and o.data not in done:
            box_uv(o.data, o.matrix_world)
            done.add(o.data)
    for m in {mt for me in done for mt in me.materials}:
        b = m.node_tree.nodes["Principled BSDF"]
        info = {"name": m.name, "glow": b.inputs["Emission Strength"].default_value > 0, "alpha": b.inputs["Alpha"].default_value}
        kind, tile = cm.texture(info)
        if not kind:
            continue
        nt = m.node_tree
        uv = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1)
        nt.links.new(uv.outputs["UV"], mp.inputs["Vector"])
        img = nt.nodes.new("ShaderNodeTexImage")
        img.image = bpy.data.images.load(os.path.join(TEXTURES, "T_%s.png" % kind), check_existing=True)
        nrm_img = nt.nodes.new("ShaderNodeTexImage")
        nrm_img.image = bpy.data.images.load(os.path.join(TEXTURES, "T_%s_N.png" % kind), check_existing=True)
        nrm_img.image.colorspace_settings.name = "Non-Color"
        for n in (img, nrm_img):
            nt.links.new(mp.outputs["Vector"], n.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[6].default_value = b.inputs["Base Color"].default_value
        nt.links.new(img.outputs["Color"], mix.inputs[7])
        nt.links.new(mix.outputs[2], b.inputs["Base Color"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nrm_img.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])


def main():
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")]
    out = os.path.abspath(args[0])
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.COLL = bpy.context.scene.collection
    K = make_materials()
    ch.extra_materials(K)
    top = root("Sheet")
    boss = ch.first_artur(K)
    boss.parent = top
    boss.scale = (1.07, 1.07, 1.07)
    bpy.context.view_layer.update()
    print("MODEL FirstArtur", count_tris(boss))
    # Четыре копии в ряд, повёрнутые как на эскизе.
    for i, yaw in enumerate((0, 90, 180, 40)):
        o = boss if i == 0 else instance(boss, top, (0, 0, 0), name="FirstArtur_%d" % i)
        o.location = V(2.7 - i * 1.8, 0, 0)
        o.rotation_euler = (0, 0, rad(-yaw))
        o.scale = (1.07, 1.07, 1.07)
    # kit.material, чтобы collect_materials.py не тянул пол превью в Unity.
    floor = kit.material("PV_FloorStone", "1A1418", rough=0.35)
    Fl = Part("Floor")
    Fl.box((0, -0.05, 0), (16, 0.1, 10), floor)
    Fl.box((0, 4, -2.5), (16, 8, 0.2), kit.material("PV_Backdrop", "141016", rough=0.9))
    Fl.obj(parent=top)
    cfg = {
        "world": (0.006, 0.004, 0.007),
        "fog": ((0, 1.5, 0), (14, 4, 8), 0.006),
        "fog_color": (0.9, 0.75, 0.7),
        "areas": [((-3.0, 4.0, 5), (0, 1.2, 0), 600, (1.0, 0.8, 0.6), 4.0),
                  ((4.0, 3.0, 4), (0, 1.2, 0), 220, (0.7, 0.62, 0.9), 4.0),
                  ((0, 4.0, -4), (0, 1.5, 0), 700, (1.0, 0.72, 0.5), 3.0)],
        "magic": 4, "exposure": 0.3, "samples": 96,
        "shots": [("first_artur_sheet", (0, 1.25, 9.5), (0, 1.1, 0), 30),
                  ("first_artur_front", (2.7, 1.35, 3.6), (2.7, 1.2, 0), 40),
                  ("first_artur_face", (2.75, 1.95, 1.4), (2.7, 1.85, 0), 50),
                  ("first_artur_34", (-2.7, 1.35, 3.6), (-2.7, 1.2, 0), 40),
                  ("first_artur_back", (-0.9, 1.35, 3.6), (-0.9, 1.2, 0), 40)],
    }
    textured(top)
    render(out, top, {}, cfg, fast="--fast" in sys.argv)


if __name__ == "__main__":
    main()
