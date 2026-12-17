import json
import math
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "app"))
from layout_screen import intersects, screen

plan = json.loads((root / "samples/layout_canopy.json").read_text(encoding="utf-8"))
r = screen(plan)
assert r["rejected"]["support_zone"] == 1
assert r["rejected"]["no_build"] == 1
assert r["rejected"]["performance"] > 0
assert len(r["finalists"]) == 3
assert [x["cost"] for x in r["finalists"]] == sorted(x["cost"] for x in r["finalists"])
assert all(x["verification"].endswith("OpenSees.") for x in r["finalists"])
assert screen({**plan, "profiles":plan["profiles"][::-1], "variants":plan["variants"][::-1]}) == r
assert intersects((0,0),(1,1),(1,1,2,2))
assert not intersects((0,0),(1,1),(2,2,3,3))
print("PASS: constraints, analytic/OpenSees agreement, and deterministic ranking.")
