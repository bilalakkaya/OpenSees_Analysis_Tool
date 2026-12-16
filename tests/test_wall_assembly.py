import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "rhino"))
from bridge import wall_mesh
from assemble_wall import assemble
from engine import solve_model
from modelio import resolve


class WallAssembly(unittest.TestCase):
    def test_explicit_shared_joint_and_equilibrium(self):
        model = json.loads((ROOT / "samples" / "cantilever.json").read_text(encoding="utf-8"))
        material = next(iter(model["materials"]))
        a = [(0, 0, -.05), (3, 0, -.05), (3, 1, -.05), (0, 1, -.05)]
        b = [(x, y, .05) for x, y, _ in a]
        fragment = wall_mesh(a, b, 3, (0, 0, 1), material)
        with self.assertRaisesRegex(ValueError, "explicit joint"):
            assemble(model, fragment, {"supports": {"3": [True]*6}})
        with self.assertRaisesRegex(ValueError, "does not coincide"):
            assemble(model, fragment, {"joints": {"1": 2}})
        merged = assemble(model, fragment, {"joints": {"1": 1, "2": 2},
                          "supports": {"3": [True]*6}})
        self.assertEqual(merged["shells"][0]["nodes"][:2], [1, 2])
        self.assertNotIn("shells", model)
        merged["shellloads"] = {"G": [{"id": merged["shells"][0]["id"], "v": [0, 0, -3]}]}
        result = solve_model(resolve(merged))["results"]["G"]
        self.assertAlmostEqual(sum(r[2] for r in result["r"].values()), 19., places=6)
