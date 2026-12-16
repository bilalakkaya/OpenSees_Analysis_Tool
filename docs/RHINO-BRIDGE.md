# Rhino bridge pilot

Open `rhino/export_wall.py` using Rhino 9's Python 3 script editor. Select a
closed, rectangular, six-face solid. Its smallest unambiguous opposite-face
spacing is the thickness. Choose a shell normal and mesh size in metres. The
command writes a JSON fragment (nodes and conforming four-node shells, not a
complete analysis model). Merge the fragment only after assigning compatible
material, supports and load cases, reindexing if IDs collide. CLT orthotropy
and openings are outside this pilot. The geometry tests verify successful
mesh refinement and exact area, shared edges and orientation; mechanical
convergence is a separate solver validation.

For the frame preview, tag each Rhino line with object user text
`OpenSeesMemberId`, matching the frame member ID in the existing JSON source
model. Orient the drawn line from its i-node to its j-node. The command
`rhino/refresh_preview.py` refreshes the coordinates of those members,
runs the repository's batch solver in a separate configured Python
environment, and draws displaced chords and an Mz diagram in the model view.
It preserves existing material, section, loads and fixity assignments. It
rejects disagreement at a shared node instead of silently snapping. Edited
or removed tagged lines invalidate the old preview. Re-run the script to
solve again; no background solve is triggered. Diagram and displacement
scales are for visualization, and the drawn displaced chords are not
interpolated beam deflection curves.

### Assemble and solve without editing node numbers by hand

For a validated base JSON model, save an assignment JSON such as
`{"joints":{"1":17},"supports":{"4":[true,true,true,true,true,true]}}`.
The first mapping means fragment node 1 shares existing model joint 17;
coordinates must coincide. The second sets fixities (UX, UY, UZ, RX, RY, RZ)
on a new node. Generate a new model, open it in the desktop tool, select its
shells, assign loads, and solve:

    python rhino/assemble_wall.py base.json wall.json assignments.json combined.json

Only explicitly identified coincident nodes are shared. This command does not
infer connections or imprint frame-shell intersections. Check the support
layout before solving.

Verified in Rhino 9 with a 4 m by 2.5 m rectangular solid, 100 mm thickness, 0.5 m maximum spacing (40 quads), and a tagged 3 m frame. The display conduit was enabled and redrawn; changing the tagged line invalidated the previous result.
