import math
from collections.abc import Mapping

def sample():
    nodes=[]
    for level,z in enumerate((0,3,6)):
        for i,(x,y) in enumerate(((0,0),(6,0),(6,4),(0,4))):
            nodes.append(dict(id=level*4+i+1,xyz=[x,y,z],fixed=level==0))
    members=[]
    def add(i,j,kind,A,Iy,Iz,J):
        members.append(dict(id=len(members)+1,i=i,j=j,kind=kind,A=A,Iy=Iy,Iz=Iz,J=J))
    for level in range(2):
        for i in range(1+4*level,5+4*level): add(i,i+4,'Kolon',.018,.00022,.00022,.00016)
    for offset in (4,8):
        for i,j in ((1,2),(2,3),(3,4),(4,1)): add(i+offset,j+offset,'Kiriş',.015,.00010,.00026,.00009)
    return dict(nodes=nodes,members=members,E=200e6,G=76.923e6,cases={
        'G':{str(k):[0,0,-30,0,0,0] for k in range(5,13)},
        'Q':{str(k):[0,0,-12,0,0,0] for k in range(5,13)},
        'HX':{str(k):[5 if k<9 else 10,0,0,0,0,0] for k in range(5,13)},
    },combos={'G+Q':{'G':1,'Q':1}, 'G+0.5Q+HX':{'G':1,'Q':.5,'HX':1}})

def solve_model(model, multipliers=None):
    import openseespy.opensees as ops
    if multipliers is None: multipliers={}
    if not isinstance(multipliers, Mapping) or any(k not in model['cases'] or isinstance(v,bool) or not isinstance(v,(int,float)) or not math.isfinite(v) or abs(v)>100 for k,v in multipliers.items()):
        raise ValueError('Yük çarpanları −100 ile 100 arasında olmalı.')
    nodes={x['id']:x for x in model['nodes']}
    tags=sorted(nodes)
    shells={x['id']:x for x in model.get('shells',[])}
    fixed=[tag for tag in tags if any(nodes[tag].get('fixity',[nodes[tag]['fixed']]*6))]
    rows={}
    def run(loads, memberloads, shellloads):
        loads=nodal_loads(loads,shellloads,shells,nodes)
        ops.wipe()
        ops.model('basic','-ndm',3,'-ndf',6)
        for tag in tags:
            node=nodes[tag]
            ops.node(tag,*node['xyz'])
            fixity=node.get('fixity',[node['fixed']]*6)
            if any(fixity): ops.fix(tag,*map(int,fixity))
        for m in model['members']:
            a,b=[nodes[m[k]]['xyz'] for k in ('i','j')]
            d=[b[k]-a[k] for k in range(3)]
            if math.hypot(d[0],d[1],d[2])<1e-9: raise ValueError('Sıfır uzunluklu eleman')
            ref=m.get('vecxz') or ([0,1,0] if math.hypot(*d[:2])<.05*math.hypot(*d) else [0,0,1])
            ops.geomTransf('Linear',m['id'],*ref)
            ops.element('elasticBeamColumn',m['id'],m['i'],m['j'],m['A'],m.get('E',model['E']),m.get('G',model['G']),m['J'],m['Iy'],m['Iz'],m['id'])
        add_elements(ops,shells)
        ops.timeSeries('Linear',1)
        ops.pattern('Plain',1,1)
        for tag,load in loads.items(): ops.load(int(tag),*load)
        for ml in memberloads:
            x,y,z=ml['v']
            if ml['type']=='uniform': ops.eleLoad('-ele',ml['id'],'-type','-beamUniform',y,z,x)
            else: ops.eleLoad('-ele',ml['id'],'-type','-beamPoint',y,z,ml['at'],x)
        ops.constraints('Plain')
        ops.numberer('RCM')
        ops.system('BandGeneral')
        ops.algorithm('Linear')
        ops.integrator('LoadControl',1)
        ops.analysis('Static')
        if ops.analyze(1)!=0: raise RuntimeError('Çözüm başarısız. Mesnet ve mekanizma kontrolü gerekli.')
        ops.reactions()
        ds={str(tag):list(ops.nodeDisp(tag)) for tag in tags}
        rs={str(tag):list(ops.nodeReaction(tag)) for tag in fixed}
        ef={str(m['id']):list(ops.eleResponse(m['id'],'localForce')) for m in model['members']}
        return {'u':ds,'r':rs,'f':ef,'loads':loads,'memberloads':memberloads}
    def scaled(loads, factor):
        return {tag:[factor*x for x in vec] for tag,vec in loads.items()}
    try:
        for name,loads in model['cases'].items():
            a=multipliers.get(name,1)
            rows[name]=run(scaled(loads,a),scale_member(model.get('memberloads',{}).get(name,[]),a),scale_member(model.get('shellloads',{}).get(name,[]),a))
        for name,cf in model['combos'].items():
            rows[name]={'memberloads':[v for k,a in cf.items() for v in scale_member(rows[k]['memberloads'],a)]}
            for part in ('u','r','f','loads'):
                keyset=sorted(set().union(*(rows[k][part].keys() for k in cf)),key=int)
                components=12 if part=='f' else 6
                rows[name][part]={tag:[sum(cf[k]*rows[k][part].get(tag,[0]*components)[i] for k in cf) for i in range(components)] for tag in keyset}
        for name,row in rows.items():
            row['nmax'],row['maxmm']=max(((int(k),1000*math.hypot(*v[:3])) for k,v in row['u'].items()),key=lambda x:x[1])
            row['balance']=balance(model,row,nodes)
            row['sections']=sections(model,row,nodes)
        return {'model':model,'results':rows}
    finally: ops.wipe()

def scale_member(loads,a):
    return [{**l,'v':[x*a for x in l['v']]} for l in loads]

def sub(a,b): return [x-y for x,y in zip(a,b)]
def cross(a,b): return [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
def unit(v):
    n=math.hypot(*v)
    return [x/n for x in v]

def basis(m,nodes):
    d=sub(nodes[m['j']]['xyz'],nodes[m['i']]['xyz'])
    L=math.hypot(*d); e=unit(d)
    ref=m.get('vecxz') or ([0,1,0] if math.hypot(*d[:2])<.05*L else [0,0,1])
    e2=unit(cross(ref,e)); e3=cross(e,e2)
    return L,(e,e2,e3)

def balance(model,row,nodes):
    sums=[sum(x[i] for x in row['r'].values())+sum(x[i] for x in row['loads'].values()) for i in range(3)]
    members={m['id']:m for m in model['members']}
    for l in row['memberloads']:
        L,axis=basis(members[l['id']],nodes)
        al=L if l['type']=='uniform' else 1
        for i in range(3): sums[i]+=al*sum(l['v'][j]*axis[j][i] for j in range(3))
    return sums

def sections(model,row,nodes):
    out={}
    for m in model['members']:
        n=str(m['id']); L,axis=basis(m,nodes); f=row['f'][n]
        loads=[l for l in row['memberloads'] if l['id']==m['id']]
        sample=[(L*i/20,'') for i in range(21)]
        breaks={l['at']*L for l in loads if l['type']=='point'}
        sample=[(x,side) for x,side in sample if not any(abs(x-b)<=1e-10*L for b in breaks)]
        sample+= [(x,side) for x in breaks for side in ('−','+')]
        records=[]
        for x,side in sorted(sample,key=lambda t:(t[0],t[1]!='−')):
            N,Vy,Vz,T,My,Mz=[-v for v in f[:6]]
            My-=x*f[2]; Mz+=x*f[1]
            for l in loads:
                px,py,pz=l['v']
                if l['type']=='uniform':
                    length=x; arm=x*x/2
                else:
                    a=l['at']*L
                    if a>x or (a==x and side=='−'): continue
                    length=1; arm=x-a
                N-=px*length; Vy-=py*length; Vz-=pz*length; My-=pz*arm; Mz+=py*arm
            corners=m.get('corners') or []
            pts=[(N/m['A']+My*z/m['Iy']-Mz*y/m['Iz'])/1000 for y,z in corners]
            records.append({'x':x,'side':side,'v':[N,Vy,Vz,T,My,Mz],'sigma':pts})
        out[n]=records
    return out

# Planar isotropic MITC4 shells and global loads in kN per actual m².
def dot(a,b):
    return sum(x*y for x,y in zip(a,b))


def shell_geometry(p):
    u=sub(p[1],p[0])
    norm=cross(u,sub(p[2],p[0]))
    scale=max(math.hypot(*sub(a,b)) for a in p for b in p)
    mag=math.hypot(*norm)
    if scale<1e-8 or mag<1e-10*scale**2:
        raise ValueError('Kabuk: gecersiz veya sifir alanli dortgen.')
    z=[a/mag for a in norm]
    if abs(dot(sub(p[3],p[0]),z))>1e-7*scale:
        raise ValueError('Kabuk: dugumler ayni duzlemde olmali.')
    for i in range(4):
        if dot(cross(sub(p[(i+1)%4],p[i]),sub(p[(i+2)%4],p[(i+1)%4])),z)<=1e-10*scale**2:
            raise ValueError('Kabuk: dugumler disbukey kenar sirasinda olmali.')
    x=[a/math.hypot(*u) for a in u]
    return [x,cross(z,x),z]


def resolve_shells(raw,nodes,mats,members,idn,pos,obj):
    shells={}
    for row in obj(raw,list,2000):
        if not isinstance(row,dict) or set(row)!={'id','nodes','material','thickness'}:
            raise ValueError('Kabuk: id, nodes, material ve thickness gerekli.')
        tag=idn(row['id'])
        ns=[idn(x) for x in obj(row['nodes'],list,4)]
        if tag in shells or tag in members or len(ns)!=4 or len(set(ns))!=4 or any(n not in nodes for n in ns):
            raise ValueError('Kabuk: tekrarli eleman veya dort gecerli dugum yok.')
        m=mats.get(row['material'])
        if m is None:
            raise ValueError('Kabuk: malzeme bulunamadi.')
        nu=m['E']/(2*m['G'])-1
        if not -1<nu<.5:
            raise ValueError('Kabuk: E ve G izotrop malzemede -1 < nu < 0.5 saglamali.')
        xyz=[nodes[n]['xyz'] for n in ns]
        shells[tag]=dict(id=tag,nodes=ns,material=row['material'],thickness=pos(row['thickness']),
                         E=m['E'],nu=nu,axes=shell_geometry(xyz))
    return shells


def resolve_loads(raw,cases,shells,idn,obj,vect):
    loads={}
    for case,rows in obj(raw,dict,25).items():
        if case not in cases:
            raise ValueError('Kabuk yuku: durum bulunamadi.')
        loads[case]=[]
        for row in obj(rows,list,3000):
            if not isinstance(row,dict) or set(row)!={'id','v'} or idn(row['id']) not in shells:
                raise ValueError('Kabuk yuku: gecersiz eleman.')
            loads[case].append(dict(id=row['id'],v=vect(row['v'],3)))
    return loads


def shell_weights(p):
    """Exact integral of each bilinear shape function over a planar quad."""
    signs=((-1,-1),(1,-1),(1,1),(-1,1))
    result=[0.]*4
    g=1/math.sqrt(3)
    for r in (-g,g):
        for s in (-g,g):
            dr=[sum(a*(1+b*s)*q[k]/4 for (a,b),q in zip(signs,p)) for k in range(3)]
            ds=[sum(b*(1+a*r)*q[k]/4 for (a,b),q in zip(signs,p)) for k in range(3)]
            jac=math.hypot(*cross(dr,ds))
            for i,(a,b) in enumerate(signs):
                result[i]+=jac*(1+a*r)*(1+b*s)/4
    return result


def add_elements(ops,shells):
    for s in shells.values():
        tag=s['id']
        ops.section('ElasticMembranePlateSection',tag,s['E'],s['nu'],s['thickness'],0.)
        ops.element('ShellMITC4',tag,*s['nodes'],tag)


def nodal_loads(existing,surface,shells,nodes):
    out={str(k):list(v) for k,v in existing.items()}
    for row in surface:
        ns=shells[row['id']]['nodes']
        for n,w in zip(ns,shell_weights([nodes[n]['xyz'] for n in ns])):
            vec=out.setdefault(str(n),[0.]*6)
            for i,q in enumerate(row['v']):
                vec[i]+=w*q
    return out


def verify():
    E,I,F,L=200e6,.0001,10,3
    m=dict(nodes=[dict(id=1,xyz=[0,0,0],fixed=True),dict(id=2,xyz=[L,0,0],fixed=False)],
        members=[dict(id=1,i=1,j=2,kind='Kiriş',A=.01,Iy=I,Iz=I,J=.00025)], E=E,G=76.923e6,
        cases={'A':{'2':[0,0,-F,0,0,0]},'B':{'2':[0,0,-F/2,0,0,0]},'Direct':{'2':[0,0,-F*1.75,0,0,0]}},
        combos={'C':{'A':1.5,'B':.5}})
    res=solve_model(m)['results']
    expected=-F*L**3/(3*E*I)
    assert math.isclose(res['A']['u']['2'][2],expected,rel_tol=1e-11)
    assert math.isclose(res['A']['r']['1'][2],F,rel_tol=1e-11)
    assert math.isclose(res['A']['r']['1'][4],-F*L,rel_tol=1e-11)
    for part in ('u','r','f'):
        for tag,v in res['C'][part].items():
            assert all(math.isclose(x,y,rel_tol=1e-10,abs_tol=1e-11) for x,y in zip(v,res['Direct'][part][tag]))
    tip=m['members'][0];tip['corners']=[[-.1,-.1],[-.1,.1],[.1,-.1],[.1,.1]]
    p={"id":1,"type":"point","v":[0,0,-8],"at":.5}
    u={"id":1,"type":"uniform","v":[0,0,-4]}
    m['cases'].update({'P':{},'W':{}})
    m['memberloads']={'P':[p],'W':[u]}
    rv=solve_model(m)['results']
    psec=rv['P']['sections']['1']
    pdis=[q for q in psec if abs(q['x']-1.5)<1e-9]
    assert len(pdis)==2 and abs(pdis[0]['v'][2]-pdis[1]['v'][2])==8
    assert abs(rv['P']['r']['1'][2]-8)<1e-9
    assert abs(rv['P']['r']['1'][4]+12)<1e-9
    assert abs(rv['W']['r']['1'][2]-12)<1e-9
    assert abs(rv['W']['r']['1'][4]+18)<1e-9
    assert math.isclose(rv['W']['u']['2'][2],-4*L**4/(8*E*I),rel_tol=1e-11)
    for name in ['P','W']:
        sec=rv[name]['sections']['1']
        assert max(map(abs,sec[-1]['v']))<1e-8
        assert max(map(abs,rv[name]['balance']))<1e-8
    assert math.isclose(max(map(abs,rv['A']['sections']['1'][0]['sigma'])),30,rel_tol=1e-11)
    print('PASS: cantilever UDL exact deflection/reactions; interior point jumps 8 kN; elastic bending stress 30 MPa.')
    sample_rows=solve_model(sample())['results']
    for row in sample_rows.values():
        assert max(map(abs,row['balance'])) < 1e-8
        assert row['maxmm']>0 and all(len(v)==12 for v in row['f'].values())
    print('PASS: cantilever tip %.9f mm (theory %.9f mm); reaction %.6f kN; base moment %.6f kNm' %(res['A']['u']['2'][2]*1000,expected*1000,res['A']['r']['1'][2],res['A']['r']['1'][4]))
    print('PASS: direct solution vs combination; all 5 sample cases balance (1e-8 kN).')

if __name__=='__main__': verify()
