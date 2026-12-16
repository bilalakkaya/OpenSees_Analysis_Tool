import sys
from pathlib import Path
import unittest
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'rhino'))
from bridge import cross, dot, sub, wall_mesh, update_members, signature, preview_lines

class Bridge(unittest.TestCase):
    def test_conforming_and_reversed(self):
        a=[(0,0,0),(2,0,0),(2,0,1),(0,0,1)]
        b=[(x,.2,z) for x,_,z in reversed(a)]
        for spacing,size in ((.5,8),(.25,32),(.125,128)):
            for n in ((0,-1,0),(0,1,0)):
                r=wall_mesh(a,b,spacing,n,'Steel',20,20)
                p={n['id']:n['xyz'] for n in r['nodes']}
                self.assertEqual(len(r['shells']),size)
                edges={}; area=0
                for f in r['shells']:
                    self.assertAlmostEqual(f['thickness'],.2)
                    self.assertTrue(all(abs(p[i][1]-.1)<1e-12 for i in f['nodes']))
                    Q=f['nodes']; i,j,k,l=map(p.get,Q)
                    signed=dot(cross(sub(j,i),sub(l,i)),n)
                    self.assertGreater(signed,0); area+=signed
                    for i,j in zip(Q,Q[1:]+Q[:1]):
                        k=tuple(sorted((i,j))); edges[k]=edges.get(k,0)+1
                self.assertAlmostEqual(area,2)
                self.assertEqual(set(edges.values()),{1,2})
        with self.assertRaises(ValueError):
            wall_mesh(a,[(x,y,z+.1) for x,y,z in b],.5,(0,1,0),'Steel')
    def test_revision_and_preview(self):
        model={'members':[{'id':1,'i':1,'j':2},{'id':2,'i':2,'j':3}],
               'nodes':[{'id':1,'xyz':[0,0,0]},{'id':2,'xyz':[1,0,0]},{'id':3,'xyz':[2,0,0]}]}
        old=signature(model)
        with self.assertRaises(ValueError): update_members(model,{1:((0,0,0),(1.1,0,0)),2:((1,0,0),(2,0,0))})
        new=update_members(model,{1:((0,0,0),(1,0,0)),2:((1,0,0),(3,0,0))})
        self.assertNotEqual(signature(new),old)
        self.assertEqual(signature(model),old)
        sections={str(i):[{'x':0,'v':[0,0,0,0,0,2]},{'x':i,'v':[0,0,0,0,0,0]}] for i in (1,2)}
        r={'source':new,'results':{'G':{'u':{'1':[0,0,0],'2':[0,0,-.1],'3':[0,0,-.2]},'sections':sections}}}
        lines,diag=preview_lines(r,'G',10,.5)
        self.assertEqual(lines[1][1],(3,0,-2))
        self.assertEqual(diag[0][1],(0,1,0))
        self.assertEqual(diag[1][-1],(3,0,0))
if __name__=='__main__': unittest.main()

