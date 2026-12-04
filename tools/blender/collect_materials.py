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


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1]
    mats = {}
    for fn in sorted(os.listdir(here)):
        if not fn.endswith(".py") or fn == os.path.basename(__file__):
            continue
        for m in collect(os.path.join(here, fn)):
            old = mats.get(m["name"])
            if old and {k: v for k, v in old.items() if k != "source"} != m:
                print("CONFLICT", m["name"], old["source"], fn)
            m["source"] = fn
            mats.setdefault(m["name"], m)
    data = sorted(mats.values(), key=lambda m: m["name"])
    json.dump({"materials": data}, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("MATERIALS", len(data))


main()
