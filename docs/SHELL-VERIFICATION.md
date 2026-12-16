# Linear isotropic shell verification (issue #4)

The Windows Python 3.12 test uses installed OpenSeesPy 3.8.0 and the normal
model parser and solver, not a separate reference implementation.

- Units are kN and m. Optional `shells` rows have `id`, 4 cyclic `nodes`,
  `material`, and positive `thickness` (m). Tags must be unique across shell
  and frame elements. Only planar, convex nondegenerate quads are accepted.
  Local x follows the first edge and z follows the node orientation; reversing
  the winding reverses the local normal. Isotropic Poisson ratio is E/(2G)-1.
- Optional `shellloads` maps case names to `{"id":1,"v":[0,0,-3]}` rows.
  The vector is global force per actual square metre, never a plan-projected
  or local-pressure value. Integration uses bilinear shape functions at 2×2
  Gauss points. Global nodal loads and shell loads are added, and individual
  case multipliers and linear combinations apply normally.
- Beam and shell objects share the exact same OpenSees node when their model
  node IDs agree. Coincident geometry alone does not provide a connection.
- Reference tests: linear plane-stress axial membrane gave 0.010000000 mm
  against 0.010000000 mm theory; the transverse Poisson displacement and a
  cyclic rotation of all loads and DOFs matched. A shared-node beam developed
  4.292774 kN axial force, and global force equilibrium closed.
- The simply supported cylindrical-bending strip is independently compared
  with 5qL⁴/(384D), D = Et³/12 for ν = 0. Against 7.812500 mm the 4, 8 and
  16 division meshes yielded 7.037250, 7.623188 and 7.769672 mm respectively
  (9.92%, 2.42% and 0.55% discrepancy); total vertical reaction equals qLW.
  This benchmark is a thin strip comparison, not a universal mesh criterion.
- CLT, drilling-joint stiffness assumptions, automatic connection, nonlinear
  analyses and production design approvals are not covered by these tests.

Run from the repository root in Windows PowerShell:

    $env:PYTHONPATH='app'
    py -3.12 -m unittest discover -s tests -p test_shell.py -v

