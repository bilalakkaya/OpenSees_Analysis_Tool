import json
import sys
import unittest
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
sys.path[:0]=[str(ROOT/'app'),str(ROOT/'rhino')]
from bridge import wall_mesh, update_members, preview_lines
from engine import solve_model
from modelio import resolve

class Integration(unittest.TestCase):
    def test_live_frame_update_headless(self):
        model=json.loads((ROOT/'samples'/'cantilever.json').read_text())
        model['members'][0]['kind']='Kiri\u015f'
        values=[]
        for length in (3,4):
            source=update_members(model,{1:((0,0,0),(length,0,0))})
            output=solve_model(resolve(source))
            output['source']=source
            chords,diagram=preview_lines(output,'G')
            values.append(chords[0][-1][2])
            self.assertEqual(diagram[0][-1],(length,0,0))
        self.assertAlmostEqual(values[1]/values[0],64/27,places=9)

    def test_rhino_mesh_mechanical_refinement(self):
        import engine
        if not hasattr(engine,'shell_geometry'): self.skipTest('merge shell solver first')
        a=[(0,0,-.04),(4,0,-.04),(4,1,-.04),(0,1,-.04)]
        b=[(x,y,.04) for x,y,_ in a]
        E,q=30e6,3.
        theory=5*q*4**4/(384*(E*.08**3/12))
        errs=[]
        for step in (.5,.25,.125):
            source=wall_mesh(a,b,step,(0,0,1),'M')
            source.update(version=2,members=[],materials={'M':{'E':E,'G':E/2}},sections={},cases={'G':{}},combos={},
                shellloads={'G':[{'id':f['id'],'v':[0,0,-q]} for f in source['shells']]})
            for n in source['nodes']:
                x=n['xyz'][0]
                n['fixity']=[x==0,True,x in (0,4),True,False,True]
            mid=next(str(n['id']) for n in source['nodes'] if n['xyz']==(2.,.5,0.))
            r=solve_model(resolve(json.loads(json.dumps(source))))['results']['G']
            measured=-r['u'][mid][2]
            errs.append(abs(measured-theory)/theory)
            self.assertAlmostEqual(sum(r0[2] for r0 in r['r'].values()),12.,places=7)
            print('Rhino generated mesh:',len(source['shells']),'quads, deflection',1000*measured,'mm')
        self.assertLess(errs[-1],errs[0])
        self.assertLess(errs[-1],.03)

if __name__=='__main__': unittest.main()



