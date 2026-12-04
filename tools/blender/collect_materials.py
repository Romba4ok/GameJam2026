"""Собирает все материалы из скриптов tools/blender/*.py в один JSON для Unity.

Запуск (обычный Python, Blender не нужен):
  python tools/blender/collect_materials.py tools/blender/materials.json

Ищет вызовы material("ИМЯ", "ЦВЕТ", metal=..., rough=..., glow=..., strength=..., alpha=...).
Списки вида [material("X%d" % i, c) for i, c in enumerate((...))] разворачиваются.
По этому файлу редакторный скрипт Unity создаёт материалы URP и назначает их моделям.
"""
import ast
import json
import os
import sys

DEFAULTS = {"metal": 0.0, "rough": 0.5, "glow": None, "strength": 0.0, "alpha": 1.0}
ORDER = ["color", "metal", "rough", "glow", "strength", "alpha"]


def literal(node):
    try:
        return ast.literal_eval(node)
    except ValueError:
        return None


def entry(call, name=None, color=None):
    args = [literal(a) for a in call.args]
    d = dict(DEFAULTS)
    d["name"] = name if name is not None else args[0]
    d["color"] = color if color is not None else args[1]
    for i, a in enumerate(args[2:]):
        d[ORDER[i + 1]] = a
    for kw in call.keywords:
        d[kw.arg] = literal(kw.value)
    return d


def collect(path):
    tree = ast.parse(open(path, encoding="utf-8").read())
    found = []
    expanded = set()
    for node in ast.walk(tree):
        if isinstance(node, ast.ListComp) and isinstance(node.elt, ast.Call) and getattr(node.elt.func, "id", "") == "material":
            gen = node.generators[0]
            it = gen.iter
            if getattr(it.func, "id", "") != "enumerate":
                continue
            fmt = node.elt.args[0]
            for i, c in enumerate(literal(it.args[0])):
                found.append(entry(node.elt, literal(fmt.left) % i, c))
            expanded.add(id(node.elt))
    for node in ast.walk(tree):
        if isinstance(node, ast.Call) and getattr(node.func, "id", "") == "material" and id(node) not in expanded:
            if isinstance(node.args[0], ast.Constant):
                found.append(entry(node))
    return found


# Текстура поверхности по словам в имени материала (первое совпадение) и размер одной плитки текстуры в метрах.
# Светящимся и прозрачным текстура не нужна; волосы, бумага, книги и мелкие детали остаются гладкими.
# Skin — звериная кожа Пожирателя (лапы, кожа под шерстью, дёсны).
TEXTURES = [
    ("WornLeather", ("BS_LeatherCoat", "BS_GloveLeather", "BS_Boots", "BS_Strap"), 0.9),
    ("AgedBrass", ("BS_Brass",), 0.3),
    ("Felt", ("BS_HatFelt",), 0.3),
    ("Porcelain", ("FacelessSkin", "Porcelain"), 0.45),
    ("TornCloth", ("FacelessRag",), 0.4),
    ("Water", ("Puddle",), 1.5),
    ("Skin", ("TE_FurDark", "TE_Gum"), 0.5),
    ("Leather", ("Leather", "Hide", "Boots", "Strap"), 0.6),
    ("Wood", ("Wood", "Plank", "Mahogany", "Trim", "Box", "Cork"), 1.2),
    ("Metal", ("Iron", "Brass", "Bronze", "Gold", "Silver", "Enamel", "BlackPaint"), 0.8),
    ("Stone", ("Stone", "Slab", "Marble", "Statue", "Cobble", "Brick", "Bone"), 2.0),
    ("Fabric", ("Cloth", "Velvet", "Carpet", "Rug", "Curtain", "Coat", "Dress", "Gown", "Cape", "Trousers", "Vest",
                "Linen", "Sheet", "Banner", "Awning", "Police", "Rag", "Shirt", "Lace"), 0.5),
    ("Plaster", ("Plaster", "Wall", "Facade", "Building", "Tile", "Soot", "Stain"), 3.0),
]


def texture(m):
    if "FogWall" in m["name"]:
        return "FogWall", 14.0  # высота карточек тумана FOG_H в london_street.py
    if m["name"] == "EN_Page":
        return "Page", 0.11  # один лист с рукописью на каждый листок вокруг Безликого
    if m.get("glow") or m["alpha"] < 1:
        return None, 0
    for kind, words, tile in TEXTURES:
        if any(w in m["name"] for w in words):
            return kind, tile
    return None, 0


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1]
    mats = {}
    for fn in sorted(os.listdir(here)):
        if not fn.endswith(".py") or fn == os.path.basename(__file__):
            continue
        if fn == "reginald_character.py":  # у Реджинальда свои материалы в Art/Characters/Reginald
            continue
        for m in collect(os.path.join(here, fn)):
            old = mats.get(m["name"])
            if old and {k: v for k, v in old.items() if k != "source"} != m:
                print("CONFLICT", m["name"], old["source"], fn)
            m["source"] = fn
            mats.setdefault(m["name"], m)
    data = sorted(mats.values(), key=lambda m: m["name"])
    for m in data:
        m["texture"], m["tile"] = texture(m)
    json.dump({"materials": data}, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("MATERIALS", len(data))


if __name__ == "__main__":
    main()
