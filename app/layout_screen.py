"""Pilot: screen independent steel canopy strips; not a general layout optimizer."""
import argparse
import itertools
import json
import math
from collections import Counter
from pathlib import Path
from engine import solve_model
from modelio import resolve


def intersects(a, b, box):
    lo, hi = 0.0, 1.0
    for x, y, mn, mx in zip(a, b, box[:2], box[2:]):
        if x == y:
            if not mn <= x <= mx:
                return False
        else:
            t1, t2 = sorted(((mn-x)/(y-x), (mx-x)/(y-x)))
            lo, hi = max(lo, t1), min(hi, t2)
    return lo <= hi


def screen(plan):
    e, g = plan["E_kPa"], plan["G_kPa"]
    variants = sorted(plan["variants"], key=lambda v: v["name"])
    profiles = sorted(plan["profiles"], key=lambda s: s["name"])
    def positive(x):
        return isinstance(x, (int, float)) and math.isfinite(x) and x > 0
    def box_valid(b):
        return len(b) == 4 and all(math.isfinite(x) for x in b) and b[0] <= b[2] and b[1] <= b[3]
    if not all(positive(x) for x in (e,g,plan["total_tip_kN"],plan["limit_tip_m"],plan["limit_stress_kPa"])):
        raise ValueError("Invalid load, stiffness or screening limit.")
    if not (1 <= len(variants) <= 24 and 1 <= len(profiles) <= 8) or len({v["name"] for v in variants}) != len(variants) or len({s["name"] for s in profiles}) != len(profiles):
        raise ValueError("Use 1-24 distinct layouts and 1-8 distinct profiles.")
    if not plan["support_zones"] or not all(box_valid(b) for b in plan["support_zones"] + plan["no_build"]):
        raise ValueError("Use ordered rectangular zones and at least one permitted support zone.")
    for s in profiles:
        if not all(positive(s[k]) for k in ("width_m","depth_m","cost_per_m","J_m4")):
            raise ValueError("Invalid profile.")
    rejected, finalists = Counter(), []
    for v in variants:
        arms = v["arms"]
        if not 1 <= len(arms) <= 3:
            raise ValueError("Each layout needs one to three independent strips.")
        axes = [(tuple(a),tuple(b)) for a,b in arms]
        if any(len(a)!=2 or len(b)!=2 or not all(math.isfinite(x) for x in a+b) or a==b for a,b in axes):
            raise ValueError("Invalid plan axis.")
        if len({p for axis in axes for p in axis}) != 2*len(axes):
            raise ValueError("Pilot layouts must have independent arms.")
        for (a,b),(c,d) in itertools.combinations(axes,2):
            # Authorized synthetic domain: parallel straight strips with disjoint axes.
            ax,ay=b[0]-a[0],b[1]-a[1]
            cx,cy=d[0]-c[0],d[1]-c[1]
            if abs(ax*cy-ay*cx)>1e-9 or abs(ax*(c[1]-a[1])-ay*(c[0]-a[0]))<=1e-9:
                raise ValueError("Pilot strips must be parallel and non-collinear.")
        if any(not any(intersects(a,a,z) for z in plan["support_zones"]) for a,b in axes):
            rejected["support_zone"] += 1
            continue
        if any(intersects(a,b,z) for a,b in axes for z in plan["no_build"]):
            rejected["no_build"] += 1
            continue
        lengths = [math.dist(a,b) for a,b in axes]
        tip = plan["total_tip_kN"]/len(arms)
        for picks in itertools.product(profiles, repeat=len(arms)):
            model = dict(version=1,nodes=[],members=[],materials={"Steel":{"E":e,"G":g}},
                         sections={},cases={"G":{}},combos={},memberloads={})
            displacements, stress = [], []
            for i,((a,b),length,s) in enumerate(zip(axes,lengths,picks),1):
                w,h = s["width_m"],s["depth_m"]
                iy, iz = w*h**3/12, h*w**3/12
                name=s["name"]
                model["sections"][name] = dict(A=w*h,Iy=iy,Iz=iz,J=s["J_m4"])
                for j,point in ((2*i-1,a),(2*i,b)):
                    model["nodes"].append(dict(id=j,xyz=[*point,0],fixity=[j%2==1]*6))
                model["members"].append(dict(id=i,i=2*i-1,j=2*i,kind="Kiri\u015f",material="Steel",section=name,vecxz=[0,0,1]))
                model["cases"]["G"][str(2*i)]=[0,0,-tip,0,0,0]
                displacements.append(tip*length**3/(3*e*iy))
                stress.append(tip*length*h/(2*iy))
            ratio = max(max(displacements)/plan["limit_tip_m"], max(stress)/plan["limit_stress_kPa"])
            if ratio > 1:
                rejected["performance"] += 1
                continue
            names = [s["name"] for s in picks]
            finalists.append(dict(layout=v["name"],profiles=names,profile_types=len(set(names)),
                                  cost=sum(s["cost_per_m"]*l for s,l in zip(picks,lengths)),
                                  utilization=ratio,tip_deflection_m=displacements,stress_kPa=stress,
                                  lengths_m=lengths,tip_per_arm_kN=tip,model=model))
    finalists.sort(key=lambda x:(x["cost"],x["profile_types"],x["utilization"],x["layout"],x["profiles"]))
    shortlisted = finalists[:3]
    for f in shortlisted:
        result=solve_model(resolve(f["model"]))["results"]["G"]
        for i,(d,length) in enumerate(zip(f["tip_deflection_m"],f["lengths_m"]),1):
            tip=f["tip_per_arm_kN"]
            got=(abs(result["u"][str(2*i)][2]),result["r"][str(2*i-1)][2],
                 abs(result["sections"][str(i)][0]["v"][4]))
            if not all(math.isclose(a,b,rel_tol=1e-7,abs_tol=1e-9) for a,b in zip(got,(d,tip,tip*length))):
                raise RuntimeError("Analytical/OpenSees mismatch: " + f["layout"])
        f["verification"]="Closed-form displacement, support reaction and fixed-end moment match OpenSees."
    return dict(feasible=len(finalists),rejected=dict(rejected),ranking=["cost","profile_types","utilization"],finalists=shortlisted)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("plan",type=Path)
    p.add_argument("report",type=Path)
    a=p.parse_args()
    try:
        if a.plan.stat().st_size > 512000:
            raise ValueError("Plan exceeds 512 kB.")
        result=screen(json.loads(a.plan.read_text(encoding="utf-8-sig")))
        payload=json.dumps(result,indent=2,allow_nan=False)
        with a.report.open("x",encoding="utf-8") as f:
            f.write(payload+"\n")
    except (OSError,ValueError,TypeError,RuntimeError,KeyError,OverflowError) as exc:
        p.exit(2,f"Layout screening failed: {exc}\n")


if __name__=="__main__":
    main()
