import json
import math
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/"app"))
from engine import solve_model
from modelio import resolve

raw=json.loads((ROOT/"samples"/"cantilever.json").read_text(encoding="utf-8"))
row=solve_model(resolve(raw))["results"]["G"]
assert math.isclose(row["u"]["2"][2],-.0045,abs_tol=1e-10)
assert math.isclose(row["r"]["1"][2],10,abs_tol=1e-8)
assert math.isclose(row["sections"]["1"][0]["v"][4],30,abs_tol=1e-8)
assert math.isclose(row["sections"]["1"][-1]["v"][4],0,abs_tol=1e-8)
print("PASS: synthetic 3 m cantilever.")
