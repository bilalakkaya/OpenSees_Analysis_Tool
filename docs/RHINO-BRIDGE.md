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

