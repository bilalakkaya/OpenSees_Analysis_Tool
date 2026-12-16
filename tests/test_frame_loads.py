"""Synthetic equilibrium checks, separate from any practice/code-design limit."""
import math
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'app'))
from engine import solve_model
from modelio import resolve

def fixture():
    XYZ=[(0,0,0),(3,0,0),(0,3,0),(3,7,12)]
    return dict(version=2,nodes=[dict(id=i+1,xyz=list(v),fixity=[i%2==0]*6) for i,v in enumerate(XYZ)],
        members=[dict(id=1,i=1,j=2,kind='Çubuk',material='Steel',section='Bar'),
                 dict(id=2,i=3,j=4,kind='Çubuk',material='Steel',section='Bar')],
        materials={'Steel':dict(E=200e6,G=76.923e6)},sections={'Bar':dict(A=.01,Iy=.0001,Iz=.0001,J=.00025)},
        cases={'G':{},'Q':{},'T':{}},combos={},memberloads={})
def compare(values,want):
    assert all(math.isclose(g,e,abs_tol=1e-8) for g,e in zip(values,want)),(values,want)
def main():
    model=fixture()
    loads=model['memberloads'];loads['G']=[
       dict(id=i,type='uniform',basis='global',v=[0,0,-4]) for i in [1,2]]
    loads['Q']=[dict(id=2,type='point',basis='global',at=.25,v=[0,0,-5])]
    loads['T']=[dict(id=2,type='point',at=.4,v=[2,0,0]),dict(id=1,type='point',at=.25,v=[0,5,0])]
    resolved=resolve(model)
    compare(resolved['memberloads']['G'][0]['v'],[0,0,-4])
    compare(resolved['memberloads']['G'][1]['v'],[-48/13,0,-20/13])
    rows=solve_model(resolved)['results']
    compare(rows['G']['r']['1'],[0,0,12,0,-18,0])
    compare(rows['G']['r']['3'],[0,0,52,104,-78,0])
    compare(rows['Q']['r']['3'],[0,0,5,5,-3.75,0])
    compare(rows['T']['r']['3'],[-6/13,-8/13,-24/13,0,0,0])
    compare(rows['T']['r']['1'],[0,-5,0,0,0,-3.75])
    for x in rows.values():compare(x['balance'],[0,0,0])
    model['version']=1
    try:resolve(model)
    except ValueError as e:assert 'şema sürümü 2' in str(e)
    else:raise AssertionError('New global data not rejected under v1')
    model['memberloads']={'T':loads['T']};resolve(model)
    print('PASS: local/global force vectors and independent 6-DOF horizontal/skew equilibrium; 13 m true length, point at x/L; v1 local accepted/global rejected.')
if __name__=='__main__':main()
