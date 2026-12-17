"""Versioned user model input. Analysis uses kN–m; positive local station I→J."""
import math
import re
from engine import sample

def default():
    src=sample(); sections={};members=[]
    for m in src['members']:
        key='COL' if m['kind']=='Kolon' else 'BEAM'
        sections[key]={k:m[k] for k in ('A','Iy','Iz','J')}
        members.append({k:m[k] for k in ('id','i','j','kind')}|{'material':'STEEL','section':key})
    return {'version':1,'nodes':[n|{'fixity':[n['fixed']]*6} for n in src['nodes']],
      'members':members,'materials':{'STEEL':{'E':src['E'],'G':src['G']}},
      'sections':sections,'cases':src['cases'],'combos':src['combos'],'memberloads':{}}

def name(x):
    if not isinstance(x,str) or not re.fullmatch(r'[A-Za-z][A-Za-z0-9 ._()+-]{0,35}',x): raise ValueError('Adlar harfle başlamalı (en çok 36 ASCII karakter).')
    return x

def obj(x,kind,maxlen):
    if not isinstance(x,kind) or len(x)>maxlen: raise ValueError('Geçersiz veri veya model boyutu sınırı aşıldı.')
    return x

def real(v):
    if isinstance(v,bool) or not isinstance(v,(int,float)) or not math.isfinite(v) or abs(v)>1e12: raise ValueError('Sonlu sayısal değer gerekli.')
    return float(v)

def pos(v):
    x=real(v)
    if x<=1e-14: raise ValueError('Pozitif kesit veya malzeme değeri gerekli.')
    return x

def idn(x):
    if isinstance(x,bool) or not isinstance(x,int) or not 0<x<=100000000: raise ValueError('Düğüm/eleman numarası pozitif bir tam sayı olmalı.')
    return x

def vect(x,k):
    if not isinstance(x,list) or len(x)!=k: raise ValueError(f'{k} bileşen gerekli.')
    return [real(v) for v in x]

def resolve(raw):
    from engine import basis,cross,unit,resolve_shells,resolve_loads
    r=obj(raw,dict,10)
    if r.get('version') not in (1,2): raise ValueError('Desteklenen model şema sürümleri 1 ve 2.')
    if set(r)-{'version','nodes','members','materials','sections','cases','combos','memberloads','shells','shellloads'}:
       raise ValueError('Modelde desteklenmeyen bir alan var. ')
    nd={};ms={}; secs={}; mats={}
    for k,v in obj(r['materials'],dict,250).items():
        mats[name(k)]={f:pos(v[f]) for f in ('E','G')}
    for k,v in obj(r['sections'],dict,250).items():
        s={f:pos(v[f]) for f in ('A','Iy','Iz','J')}
        if 'corners' in v and v['corners'] is not None:
            s['corners']=[vect(c,2) for c in obj(v['corners'],list,16)]
            if len(s['corners'])<2: raise ValueError('Gerilme için en az iki lif koordinatı girin.')
        secs[name(k)]=s
    for n in obj(r['nodes'],list,1000):
        i=idn(n['id']);xyz=vect(n['xyz'],3)
        if i in nd: raise ValueError(f'Tekrarlı düğüm: {i}')
        fs=n.get('fixity',[n.get('fixed',False)]*6)
        if not isinstance(fs,list) or len(fs)!=6 or not all(type(q) is bool for q in fs): raise ValueError('Mesnet altı true/false değeriyle tanımlanır.')
        nd[i]=dict(id=i,xyz=xyz,fixity=fs,fixed=any(fs))
    used=set()
    for m in obj(r['members'],list,1500):
        k=idn(m['id']);i=idn(m['i']);j=idn(m['j'])
        if k in ms: raise ValueError(f'Tekrarlı eleman: {k}')
        if i not in nd or j not in nd: raise ValueError(f'Eleman {k}: düğüm bulunamadı.')
        d=[b-a for a,b in zip(nd[i]['xyz'],nd[j]['xyz'])]
        if math.hypot(*d)<1e-8: raise ValueError(f'Eleman {k}: sıfır uzunluk.')
        if m['material'] not in mats or m['section'] not in secs: raise ValueError(f'Eleman {k}: malzeme/kesit bulunamadı.')
        v=m.get('vecxz')
        if v is not None:
            v=vect(v,3)
            if math.hypot(*v)<1e-12 or math.hypot(*cross(unit(v),unit(d)))<1e-7: raise ValueError(f'Eleman {k}: referans vektörü eksenle paralel.')
        kind=m.get('kind','Çubuk')
        if kind not in ('Kiriş','Kolon','Çubuk'): raise ValueError(f'Eleman {k}: bilinmeyen eleman türü.')
        ms[k]=dict(id=k,i=i,j=j,kind=kind,vecxz=v,section=m['section'],material=m['material'],**mats[m['material']],**secs[m['section']]); used|={i,j}
    shells=resolve_shells(r.get('shells',[]),nd,mats,ms,idn,pos,obj)
    used.update(n for sh in shells.values() for n in sh['nodes'])
    if not (ms or shells) or not any(n['fixed'] for n in nd.values()) or used!=set(nd): raise ValueError('Bağlantısız düğüm var veya eleman/mesnet eksik.')
    cases={}
    for key,ls in obj(r['cases'],dict,25).items():
        cc={}
        for k,v in obj(ls,dict,1000).items():
            if not isinstance(k,str) or not k.isdigit() or str(int(k))!=k or int(k) not in nd: raise ValueError(f'{key}: yük düğümü geçersiz.')
            cc[k]=vect(v,6)
        cases[name(key)]=cc
    if not cases: raise ValueError('En az bir yük durumu gerekli.')
    cmb={}
    for k,comb in obj(r.get('combos',{}),dict,35).items():
        c=name(k)
        if c in cases: raise ValueError(f'{c}: durum ve birleşim adı çakışıyor.')
        cc={}
        for s,v in obj(comb,dict,25).items():
            if s not in cases: raise ValueError(f'{c}: {s} yük durumu bulunamadı.')
            a=real(v)
            if abs(a)>100: raise ValueError('Birleşim katsayısı −100…100 olmalı.')
            cc[s]=a
        if not cc: raise ValueError('Boş birleşim.')
        cmb[c]=cc
    ml={}
    for k,rows in obj(r.get('memberloads',{}),dict,25).items():
        if k not in cases: raise ValueError(f'{k}: eleman yükü durumu bulunamadı.')
        ll=[]
        for a in obj(rows,list,1500):
            ii=idn(a['id']);tt=a['type']
            if ii not in ms or tt not in ('uniform','point'): raise ValueError('Eleman yükü veya eleman numarası geçersiz.')
            v=vect(a['v'],3)
            load_basis=a.get('basis','local')
            if load_basis not in ('local','global'):
                raise ValueError('Yük eksen sistemi local veya global olmalı.')
            if load_basis=='global':
                if r['version']!=2:
                    raise ValueError('Global çubuk yükü için model şema sürümü 2 gerekir.')
                _,axes=basis(ms[ii],nd)
                v=[sum(x*y for x,y in zip(v,d)) for d in axes]
            row=dict(id=ii,type=tt,v=v)
            if tt=='point':
                at=real(a['at'])
                if not 0<at<1: raise ValueError('Eleman içi tekil yük konumu 0 ile 1 arası (uçta düğüm yükü).')
                row['at']=at
            ll.append(row)
        ml[k]=ll
    sl=resolve_loads(r.get('shellloads',{}),cases,shells,idn,obj,vect)
    return dict(nodes=list(nd.values()),members=list(ms.values()),E=1,G=1,cases=cases,combos=cmb,memberloads=ml,shells=list(shells.values()),shellloads=sl)
