"""Assemble a Rhino shell fragment using explicit joints and support assignments.

Never matches a point merely because it is nearby. All coordinates are metres.
"""
import argparse
import copy
import json
import math
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "app"))
from modelio import resolve


def assemble(base, fragment, assignments, tol=1e-7):
    model = copy.deepcopy(base)
    model["version"] = 2
    nodes, shells = model["nodes"], model.setdefault("shells", [])
    ids = {n["id"]: n for n in nodes}
    if set(assignments) - {"joints", "supports"}:
        raise ValueError("Unknown assignment field")
    maps = {int(k): v for k, v in assignments.get("joints", {}).items()}
    supports = {int(k): v for k, v in assignments.get("supports", {}).items()}
    incoming = {n["id"]: n for n in fragment["nodes"]}
    if len(incoming) != len(fragment["nodes"]):
        raise ValueError("Duplicate fragment node")
    if (set(maps) | set(supports)) - incoming.keys() or set(maps) & set(supports):
        raise ValueError("Missing or doubly assigned fragment node")
    next_node, next_shell = max(ids, default=0) + 1, max((e["id"] for e in shells + model["members"]), default=0) + 1
    translated = {}
    for key, data in sorted(incoming.items()):
        xyz = data["xyz"]
        if len(xyz) != 3 or not all(map(math.isfinite, xyz)):
            raise ValueError("Invalid fragment coordinates")
        if key in maps:
            target = ids[maps[key]]
            if math.dist(xyz, target["xyz"]) > tol or target["id"] in translated.values():
                raise ValueError(f"Fragment node {key}: target does not coincide or is reused")
            translated[key] = target["id"]
        else:
            if any(math.dist(xyz, n["xyz"]) <= tol for n in ids.values()):
                raise ValueError(f"Fragment node {key}: explicit joint mapping required")
            translated[key] = next_node
            nodes.append({"id": next_node, "xyz": list(xyz), "fixity": supports.get(key, [False] * 6)})
            next_node += 1
    if not maps and not supports:
        raise ValueError("Declare a shared joint or explicit supports for the shell fragment")
    for shell in fragment["shells"]:
        shells.append({"id": next_shell, "nodes": [translated[k] for k in shell["nodes"]],
                       "material": shell["material"], "thickness": shell["thickness"]})
        next_shell += 1
    resolve(model)
    return model


def main():
    p = argparse.ArgumentParser(description=__doc__)
    for name in ("base", "fragment", "assignments", "output"):
        p.add_argument(name, type=Path)
    args = p.parse_args()
    try:
        model = assemble(*(json.loads(path.read_text(encoding="utf-8-sig"))
                           for path in (args.base, args.fragment, args.assignments)))
        payload = json.dumps(model, ensure_ascii=False, allow_nan=False, indent=2)
        with args.output.open("x", encoding="utf-8") as f:
            f.write(payload + "\n")
    except (OSError, ValueError, TypeError, KeyError) as exc:
        p.exit(2, f"Assembly failed: {exc}\n")


if __name__ == "__main__":
    main()
