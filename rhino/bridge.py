"""Dependency-free Rhino/OpenSees bridge geometry, all coordinates in metres."""
import copy
import hashlib
import json
import math

def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def add(a,b): return tuple(x+y for x,y in zip(a,b))
def mul(a,s): return tuple(x*s for x in a)
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(v):
    l=math.hypot(*v)
    if l<1e-12: raise ValueError("Degenerate direction")
    return mul(v,1/l)

def wall_mesh(face_a, face_b, step, normal, material, node_start=1, shell_start=1, tol=1e-7):
    """Two opposing outer rectangular faces, cyclic A; B may use any vertex order."""
    if len(face_a)!=4 or len(face_b)!=4 or not math.isfinite(step) or step<=0:
        raise ValueError("Four corners per outer face and a positive mesh size required")
    if any(len(p)!=3 or not all(map(math.isfinite,p)) for p in (*face_a,*face_b)):
        raise ValueError("Finite 3D points required")
    a,b,c,d=map(tuple,face_a)
    u,v=sub(b,a),sub(d,a)
    if math.dist(c,add(a,add(u,v)))>tol or abs(dot(unit(u),unit(v)))>1e-8:
        raise ValueError("Expected rectangular outer face with cyclic vertices")
    n=unit(cross(u,v))
    direction=dot(n,unit(normal))
    if abs(direction)<1-1e-8: raise ValueError("Requested normal must be perpendicular to face")
    ds=[dot(sub(p,a),n) for p in face_b]; h=sum(ds)/4
    if abs(h)<=tol or any(abs(x-h)>tol for x in ds):
        raise ValueError("Expected two parallel faces with nonzero thickness")
    if any(sum(math.dist(add(p,mul(n,h)),q)<=tol for q in face_b)!=1 for p in face_a):
        raise ValueError("Expected matching outer faces with normal translation only")
    base=add(a,mul(n,h/2))
    if direction<0: u,v=v,u
    nx,ny=[math.ceil(math.hypot(*x)/step) for x in (u,v)]
    if nx*ny>20000: raise ValueError("Mesh exceeds 20000 cells")
    def index(i,j): return node_start+j*(nx+1)+i
    nodes=[{'id':index(i,j),'xyz':add(base,add(mul(u,i/nx),mul(v,j/ny)))}
           for j in range(ny+1) for i in range(nx+1)]
    shells=[{'id':shell_start+j*nx+i,'nodes':[index(i,j),index(i+1,j),index(i+1,j+1),index(i,j+1)],
             'material':material,'thickness':abs(h)} for j in range(ny) for i in range(nx)]
    return {'nodes':nodes,'shells':shells}

def update_members(template, endpoints, tol=1e-7):
    """Apply tagged line endpoints; reject disagreement at a shared source node."""
    model=copy.deepcopy(template)
    members={m['id']:m for m in model['members']}
    if set(members)!=set(endpoints): raise ValueError("Select exactly the tagged members in the source model")
    proposed={}
    for m_id,(a,b) in sorted(endpoints.items()):
        if math.dist(a,b)<=tol: raise ValueError("Zero length member %s" % m_id)
        for k,v in zip(('i','j'), (a,b)):
            n=members[m_id][k]
            if n in proposed and math.dist(proposed[n],v)>tol: raise ValueError("Shared node %s was split" % n)
            proposed.setdefault(n,v)
    for n in model['nodes']:
        if n['id'] in proposed: n['xyz']=list(proposed[n['id']])
    return model

def signature(model):
    return hashlib.sha256(json.dumps(model,sort_keys=True,allow_nan=False,separators=(',',':')).encode()).hexdigest()

def preview_lines(result, case, disp_scale=1, diagram_scale=0.01, component=5):
    """Return displaced chords and local My/Mz diagram polylines (metres)."""
    if component not in (4,5): raise ValueError("Choose My or Mz")
    nodes={n['id']:tuple(n['xyz']) for n in result['source']['nodes']}
    row=result['results'][case]
    displaced=[]; diagrams=[]
    for m in result['source']['members']:
        a,b=nodes[m['i']],nodes[m['j']]
        displaced.append(tuple(add(p,mul(row['u'][str(i)][:3],disp_scale)) for p,i in ((a,m['i']),(b,m['j']))))
        axis=sub(b,a); e=unit(axis)
        ref=m.get('vecxz') or ((0,1,0) if math.hypot(*axis[:2])<.05*math.hypot(*axis) else (0,0,1))
        e2=unit(cross(ref,e)); e3=cross(e,e2)
        normal=e2 if component==5 else e3
        records=row['sections'][str(m['id'])]
        diagrams.append([a]+[add(add(a,mul(e,r['x'])),mul(normal,r['v'][component]*diagram_scale)) for r in records]+[b])
    return displaced,diagrams


