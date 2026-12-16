"""Headless CLI: exact same source resolver and OpenSees solver as the desktop."""
import argparse
import json
from pathlib import Path
from engine import solve_model
from modelio import resolve


def main():
    p = argparse.ArgumentParser(description="OpenSees Analysis Tool - batch linear static solver")
    p.add_argument("model", type=Path)
    p.add_argument("output", type=Path)
    ns = p.parse_args()
    try:
        if ns.model.stat().st_size > 512000:
            raise ValueError("Model file exceeds 512 kB.")
        with ns.model.open(encoding="utf-8-sig") as f:
            model = json.load(f)
        if ns.output.exists():
            raise FileExistsError("Destination exists; refusing overwrite.")
        result = solve_model(resolve(model))
        result["source"] = model
        serial = json.dumps(result, ensure_ascii=False, allow_nan=False)
        with ns.output.open("x", encoding="utf-8") as f:
            f.write(serial + "\n")
    except (OSError, ValueError, TypeError, RuntimeError, KeyError, OverflowError) as e:
        p.exit(2, "Batch solve failed: " + str(e) + "\n")


if __name__ == "__main__":
    main()
