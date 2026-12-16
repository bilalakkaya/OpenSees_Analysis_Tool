# Synthetic carrier layout screening pilot

Run from the repository root: `python app/layout_screen.py samples/layout_canopy.json layout-report.json`. The result contains up to three ranked finalists with their complete standalone application models. The destination may not already exist.

The supplied synthetic canopy evaluates independent parallel fixed-end strips under equal-share tip point loads, with allowed support rectangles and forbidden member-centerline rectangles. Profile grades, dimensions, torsional constants and per-metre costs are input assumptions. Length-based material cost excludes connection, installation and fabrication economics. Eligible candidates are sorted by cost, distinct profile count, and worst displacement/stress limit utilization, in that order; ties are deterministic. No-build rectangles are closed, so even touching them is rejected.

Every reported finalist is solved by the same OpenSees engine and checked against independent closed-form cantilever displacement, reaction and moment. The JSON reports the models so the finalists remain reproducible in another solver. This pilot does not model shared load paths, trade-off weighting, clearances from a member's full section, code checks, or connection design. No independent SAP2000 run is included.
