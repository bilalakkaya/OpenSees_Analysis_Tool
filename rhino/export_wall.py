#! python 3
"""Rhino Python 3 command: extract a rectangular solid's opposing faces."""
import itertools
import json
import os
import sys
import Rhino
import rhinoscriptsyntax as rs
import scriptcontext as sc
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bridge import wall_mesh, cross, sub

def walls_from_brep(brep, metres):
    if not brep or not brep.IsSolid or brep.Faces.Count!=6:
        raise ValueError("Expected a closed six-face rectangular solid")
    corners=[]
    for face in brep.Faces:
        good,poly=face.OuterLoop.To3dCurve().TryGetPolyline()
        if not good or poly.Count!=5: raise ValueError("All faces need rectangular boundaries")
        corners.append([tuple(x*metres for x in (p.X,p.Y,p.Z)) for p in list(poly)[:4]])
    candidates=[]
    for a,b in itertools.combinations(corners,2):
        normal=cross(sub(a[1],a[0]),sub(a[3],a[0]))
        try:
            trial=wall_mesh(a,b,1e9,normal,'trial')
        except ValueError:
            continue
        candidates.append((trial['shells'][0]['thickness'],a,b,normal))
    candidates.sort(key=lambda c:c[0])
    if len(candidates)!=3 or abs(candidates[1][0]-candidates[0][0])<1e-7:
        raise ValueError("Cannot identify an unambiguous constant-thickness wall")
    return candidates[0]

def main():
    obj=rs.GetObject("Select one rectangular, solid wall",rs.filter.polysurface)
    if not obj: return
    brep=rs.coercebrep(obj)
    metres=Rhino.RhinoMath.UnitScale(sc.doc.ModelUnitSystem,Rhino.UnitSystem.Meters)
    _h,a,b,n=walls_from_brep(brep,metres)
    flip=rs.GetString("Shell normal relative to first face order","As found",["As found","Flip"])
    if flip is None: return
    if flip=="Flip": n=tuple(-u for u in n)
    step=rs.GetReal("Maximum mesh spacing (m)",.25,.001)
    if step is None: return
    name=rs.GetString("Existing OpenSees material name","Steel")
    if not name: return
    model=wall_mesh(a,b,step,n,name)
    path=rs.SaveFileName("Save wall nodes and shells (model fragment)","JSON (*.json)|*.json||")
    if path:
        with open(path,'x',encoding='utf-8') as f: json.dump(model,f,allow_nan=False,indent=2)
        print("Wall exported: %d nodes, %d shells, thickness %.6g m" %
              (len(model['nodes']),len(model['shells']),model['shells'][0]['thickness']))

if __name__=='__main__': main()
