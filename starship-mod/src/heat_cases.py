"""Hottest skin for the return cases, in KSP's own sums (heatcheck.py). Worst case: the sums run hotter than the project owner's real flight did."""
from heatcheck import *
def capture(w,v,m,ld,want):
    best=None
    for i in range(5,140):
        g=-i*.1; tr,gm,h=entry(w,v,g,420*1.4,ld,m)
        if h<=8000 or tr[-1][1]<=400:
            if best is None: best=(g,tr,gm)
    return best
def burn(track,conv,eps,limit,mass,area,units):
    """tiles plus the backup layer: units of Ablator burnt per part"""
    T=Ti=300.;C=.8;K=.36;top=0;used=0
    for dt,v,rho,a in track:
        ts,h=air(v,rho,v/a);h=min(h*conv,C);tb=max(4,ts+(4-ts)*lerp(rho,v/a));n=max(1,int(dt/.02))
        for _ in range(n):
            over=T-.8*limit; ab=0
            if over>0 and used<units: ab=over*C*2; used+=ab*area*dt/n/1e4
            q=K*(T-Ti);T+=.63*(h*(ts-T)-q)*dt/n/C-eps*SIG*(T**4-tb**4)*dt/n/C-ab*dt/n/C;Ti+=.63*q*area/(mass*800)*dt/n
        top=max(top,T)
    return top,Ti,used
for w,v,name in (("kerbin",2150,"Kerbin, low orbit"),("kerbin",3050,"Kerbin, from the Mun"),("earth",7500,"Earth, low orbit"),("earth",10800,"Earth, from the Moon")):
    g,tr,gm=capture(w,v,230e3,.3,None); c,e=(.1,.05) if w=="kerbin" else (.02,.01)
    print(f"{name}: angle {g:.1f}, {len(tr)*.5:.0f} s, {gm:.1f} g")
    for part,mass,area,u in (("tank",61,190,700),("nose",27,70,300),("aft flap",8,45,120)):
        t=burn(tr,c,e,3000,mass,area,u); s,_,_=fly(tr,1,.4,1,mass,area); print(f"   {part:9s} belly first {t[0]:.0f} of 3000 K, inside {t[1]:.0f}, backup used {t[2]:.0f}/{u};  steel first {s[0]:.0f} of 1800 K")
