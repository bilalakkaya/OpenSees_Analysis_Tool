#! python 3
"""Rhino Python 3 command: explicit refresh of tagged linear members."""
import json
import os
import sys
import subprocess
import tempfile
import System.Drawing
import Rhino
import rhinoscriptsyntax as rs
import scriptcontext as sc
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bridge import preview_lines, update_members, signature

KEY='OpenSeesAnalysisToolPreview'
TAG='OpenSeesMemberId'

def get_endpoints(ids, metres):
    out={}
    for guid in ids:
        tag=rs.GetUserText(guid,TAG)
        if not tag or not rs.IsLine(guid): raise ValueError("Every selected object must be a tagged straight line")
        member=int(tag)
        if member in out: raise ValueError("Duplicate OpenSeesMemberId %s" % tag)
        out[member]=[tuple(v*metres for v in (p.X,p.Y,p.Z)) for p in (rs.CurveStartPoint(guid),rs.CurveEndPoint(guid))]
    return out

class ResultPreview(Rhino.Display.DisplayConduit):
    def __init__(self, ids, metres, expected, template, displaced, diagrams):
        super().__init__()
        self.ids,self.metres,self.expected,self.template=ids,metres,expected,template
        self.lines=[Rhino.Geometry.Line(*[Rhino.Geometry.Point3d(*(x/metres for x in p)) for p in line]) for line in displaced]
        self.diagrams=[Rhino.Geometry.Polyline([Rhino.Geometry.Point3d(*(x/metres for x in p)) for p in line]) for line in diagrams]
    def DrawForeground(self,e):
        try:
            fresh=signature(update_members(self.template,get_endpoints(self.ids,self.metres)))==self.expected
        except Exception:
            fresh=False
        if not fresh:
            e.Display.Draw2dText("OpenSees results stale; run refresh again.",System.Drawing.Color.OrangeRed,Rhino.Geometry.Point2d(20,40),False,15)
            return
        for line in self.lines: e.Display.DrawLine(line,System.Drawing.Color.DeepSkyBlue,3)
        for curve in self.diagrams: e.Display.DrawPolyline(curve,System.Drawing.Color.Orange,2)

def main():
    ids=rs.GetObjects("Select the exact OpenSees-tagged frame lines",rs.filter.curve,preselect=True)
    if not ids: return
    template_path=rs.OpenFileName("OpenSees source analysis model","JSON (*.json)|*.json||")
    if not template_path: return
    engine=rs.OpenFileName("Select the configured OpenSeesPy python.exe","Python (python.exe)|python.exe||")
    if not engine: return
    root=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    metres=Rhino.RhinoMath.UnitScale(sc.doc.ModelUnitSystem,Rhino.UnitSystem.Meters)
    with open(template_path,encoding='utf-8-sig') as stream: template=json.load(stream)
    source=update_members(template,get_endpoints(ids,metres))
    if source.get('shells'): raise ValueError("This refresh pilot previews frame-only models")
    revision=signature(source)
    with tempfile.TemporaryDirectory(prefix='OpenSeesRhino-') as stage:
        inp,out=[os.path.join(stage,name) for name in ('input.json','output.json')]
        with open(inp,'x',encoding='utf-8') as stream: json.dump(source,stream,allow_nan=False)
        done=subprocess.run([engine,os.path.join(root,'app','batch.py'),inp,out],capture_output=True,text=True,timeout=120,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        if done.returncode: raise RuntimeError(done.stderr.strip() or "Batch solve failed")
        with open(out,encoding='utf-8') as stream: result=json.load(stream)
    if signature(result['source'])!=revision: raise RuntimeError("Result snapshot does not match input")
    case=rs.ListBox(list(result['results']),"Choose a result case or combination","OpenSees")
    if not case: return
    ds=rs.GetReal("Displacement display factor",20,.000001)
    if ds is None: return
    ms=rs.GetReal("Moment diagram display scale in m per kNm",.01,.000001)
    if ms is None: return
    displaced,diagram=preview_lines(result,case,ds,ms)
    key=(KEY,sc.doc.RuntimeSerialNumber)
    old=sc.sticky.get(key)
    if old: old.Enabled=False
    preview=ResultPreview(ids,metres,revision,template,displaced,diagram)
    sc.sticky[key]=preview
    preview.Enabled=True
    sc.doc.Views.Redraw()
    print("%s maximum displacement: %.6g mm; cyan displaced chords, orange Mz" % (case,result['results'][case]['maxmm']))

if __name__=='__main__': main()
