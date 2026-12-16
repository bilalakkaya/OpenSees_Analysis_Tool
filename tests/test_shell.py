import math
import unittest
from engine import solve_model, shell_geometry as geometry, shell_weights as weights
from modelio import resolve


def strip(nx,ny,L,W,E,nu,t,plate):
    nodes=[]
    for i in range(nx+1):
        for j in range(ny+1):
            bc=([i==0,True,i in (0,nx),True,False,True] if plate
                else [i==0,i==0 and j==0,True,True,True,False])
            nodes.append(dict(id=i*(ny+1)+j+1,xyz=[i*L/nx,j*W/ny,0.],fixity=bc))
    shells=[]
    for i in range(nx):
        for j in range(ny):
            n=i*(ny+1)+j+1
            shells.append(dict(id=len(shells)+1,nodes=[n,n+ny+1,n+ny+2,n+1],material='M',thickness=t))
    return dict(version=2,nodes=nodes,members=[],materials={'M':dict(E=E,G=E/(2*(1+nu)))},
                sections={},shells=shells,cases={'G':{}},combos={})


class ShellChecks(unittest.TestCase):
    def test_membrane_patch_and_shared_beam_nodes(self):
        E,nu,L,W,t,F=200e6,.25,4.,2.,.12,120.
        m=strip(4,2,L,W,E,nu,t,False)
        m['cases']['G']={str(13+j):[F*(.5 if j==1 else .25),0,0,0,0,0] for j in range(3)}
        r=solve_model(resolve(m))['results']['G']
        expect=F*L/(E*W*t)
        self.assertAlmostEqual(r['u']['15'][0],expect,places=12)
        self.assertAlmostEqual(r['u']['15'][1],-nu*expect*W/L,places=12)
        self.assertAlmostEqual(sum(x[0] for x in r['r'].values()),-F,places=7)
        # Cyclic global-axis rotation: x→y, y→z, z→x, with rotations permuted too.
        import copy
        rotated=copy.deepcopy(m)
        def cycle(v): return [v[2],v[0],v[1]]+([v[5],v[3],v[4]] if len(v)==6 else [])
        for n in rotated['nodes']:
            n['xyz']=cycle(n['xyz'])
            n['fixity']=cycle(n['fixity'])
        rotated['cases']['G']={k:cycle(v) for k,v in m['cases']['G'].items()}
        rr=solve_model(resolve(rotated))['results']['G']
        for a,b in zip(rr['u']['15'],cycle(r['u']['15'])):
            self.assertAlmostEqual(a,b,places=12)
        # Axial beam at the bottom edge shares both shell end tags.
        # Prescribe the axial membrane patch at the right edge, then read identical beam endpoint displacement.
        m['sections']['B']=dict(A=.01,Iy=.0001,Iz=.0001,J=.0001)
        m['members']=[dict(id=99,i=1,j=13,kind='Kiri\u015f',material='M',section='B')]
        coupled=solve_model(resolve(m))['results']['G']
        self.assertGreater(abs(coupled['f']['99'][0]),.01)
        self.assertLess(coupled['u']['13'][0],expect)
        for x in coupled['balance']: self.assertAlmostEqual(x,0,places=7)
        print('Membrane axial theoretical/actual mm:',expect*1000,r['u']['15'][0]*1000,
              '; beam axial force kN:',abs(coupled['f']['99'][0]))

    def test_plate_strip_convergence_and_units(self):
        E,L,W,t,q=30e6,4.,1.,.08,3.
        expected=5*q*L**4/(384*(E*t**3/12))
        errs=[]
        for nx in (4,8,16):
            m=strip(nx,2,L,W,E,0.,t,True)
            m['shellloads']={'G':[dict(id=s['id'],v=[0,0,-q]) for s in m['shells']]}
            m['combos']['Twice']={'G':2}
            r=solve_model(resolve(m))['results']
            mid=str((nx//2)*3+2)
            measured=-r['G']['u'][mid][2]
            errs.append(abs(measured-expected)/expected)
            self.assertAlmostEqual(sum(x[2] for x in r['G']['r'].values()),q*L*W,places=7)
            self.assertAlmostEqual(r['Twice']['u'][mid][2],-2*measured,places=12)
            print('Plate divisions:',nx,'deflection actual/theory mm',measured*1000,expected*1000,'error',errs[-1])
        self.assertGreater(errs[0],errs[-1])
        self.assertLess(errs[-1],.03)

    def test_axes_and_distorted_quad_load_weights(self):
        p=[[1,2,3],[1,4,3],[1,5,4],[1,2,4]]
        self.assertEqual(geometry(p),[[0.,1.,0.],[0.,0.,1.],[1.,0.,0.]])
        self.assertAlmostEqual(sum(weights(p)),2.5)
        self.assertNotAlmostEqual(weights(p)[0],weights(p)[2])
        with self.assertRaises(ValueError):
            geometry([p[i] for i in (0,2,1,3)])


if __name__=='__main__':
    unittest.main()

