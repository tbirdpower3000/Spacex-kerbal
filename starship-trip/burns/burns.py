"""How much speed a real (not instant) burn costs, by when it starts, how it is steered and how often it is split.
One world's pull, like KSP. Every burn must end on the same path: same highest point, same direction. SI units."""
import numpy as np
from scipy.optimize import minimize, fsolve, brentq
G0=9.80665
class C:
    def __init__(s,name,mu,r,ra,m,F,ve,cap=25):
        s.name,s.mu,s.r,s.ra,s.m,s.F,s.ve,s.cap=name,mu,r,ra,m,F,ve,cap
        s.v=np.sqrt(mu/r); s.dv=np.sqrt(mu*(2/r-2/(r+ra)))-s.v; s.w=s.v/r
    def long(s,dv,m=None):
        """s for this much speed, with the throttle cap"""
        m=m or s.m; mc=s.F/s.cap; md=s.F/s.ve
        m1=m*np.exp(-dv/s.ve)
        if m1>=mc: return (m-m1)/md
        if m<=mc: return dv/s.cap
        return (m-mc)/md+(dv-s.ve*np.log(m/mc))/s.cap
    def fly(s,t0,T,al,m=None,y=None,n=240,pro=False):
        """node is straight 'up' the y axis at x=r, moving +y. returns state, mass, dv"""
        m=m or s.m
        if y is None:
            a=s.w*t0; y=np.array([s.r*np.cos(a),s.r*np.sin(a),-s.v*np.sin(a),s.v*np.cos(a),m])
        else: y=np.append(y,m)
        h=T/n
        def f(t,y):
            a=min(s.F/y[4],s.cap); r3=(y[0]**2+y[1]**2)**1.5
            if pro: q=np.hypot(y[2],y[3]); ux,uy=y[2]/q,y[3]/q
            else: b=al(t/T); ux,uy=-np.sin(b),np.cos(b)
            return np.array([y[2],y[3],-s.mu*y[0]/r3+a*ux,-s.mu*y[1]/r3+a*uy,-a*y[4]/s.ve])
        t=0
        for i in range(n):
            k1=f(t,y);k2=f(t+h/2,y+h/2*k1);k3=f(t+h/2,y+h/2*k2);k4=f(t+h,y+h*k3);y=y+h/6*(k1+2*k2+2*k3+k4);t+=h
        return y[:4],y[4],s.ve*np.log(m/y[4])
    def orb(s,y):
        r=y[:2];v=y[2:];R=np.hypot(*r);e=((v@v-s.mu/R)*r-(r@v)*v)/s.mu;E=v@v/2-s.mu/R;ec=np.hypot(*e);a=-s.mu/2/E
        return a*(1+ec),a*(1-ec),np.arctan2(e[1],e[0]),E
    def miss(s,y):
        # 1/ra is smooth through escape: e-vector and energy
        ra,rp,om,E=s.orb(y); return np.array([(s.ra/ra-1),om])
    def solve(s,t0,a0=0.,T=None):
        """fixed direction"""
        T=T or s.long(s.dv*1.02)
        f=lambda x:s.miss(s.fly(t0,x[1]*T,lambda u:x[0])[0])*[.05,1]
        x,i,ok,_=fsolve(f,[a0,1.],full_output=1); 
        if ok!=1: return None
        y,m,d=s.fly(t0,x[1]*T,lambda u:x[0]); return d,x[0],x[1]*T,s.orb(y)[1]
    def best(s):
        T=s.long(s.dv*1.01)
        def al(x): return lambda u:x[2]+x[3]*(u-.5)+x[4]*(u-.5)**2
        g=lambda x:s.miss(s.fly(x[0]*T,x[1]*T,al(x),n=100)[0])*[1,10]
        r=minimize(lambda x:x[1]*10,[-.55,1.02,0,s.w*T*.5,0],constraints=dict(type='eq',fun=g),method='SLSQP',options=dict(maxiter=200,ftol=1e-9))
        y,m,d=s.fly(r.x[0]*T,r.x[1]*T,al(r.x),n=100); return d,-r.x[0]/r.x[1],r.x,r.success,np.abs(g(r.x)).max()
    def split(s,n):
        """n passes, equal speed, each centred on half its speed, nose along the flight. returns extra % and waiting time.
        Each pass is flown from the low point of the orbit before."""
        m=s.m; ra=s.r; rp=s.r; tot=0; wait=0
        a=lambda ra,rp:(ra+rp)/2
        for k in range(n):
            left=np.sqrt(s.mu*(2/rp-2/(rp+s.ra)))-np.sqrt(s.mu*(2/rp-2/(rp+ra)))
            want=left/(n-k); lead=s.long(want/2,m)
            vp=np.sqrt(s.mu*(2/rp-2/(rp+ra)))
            # back from the low point by lead seconds: integrate backwards without thrust
            y0=np.array([rp,0,0,vp]); h=-lead/200; y=y0
            g=lambda y:np.array([y[2],y[3],*(-s.mu*y[:2]/(y[0]**2+y[1]**2)**1.5)])
            for i in range(200):
                k1=g(y);k2=g(y+h/2*k1);k3=g(y+h/2*k2);k4=g(y+h*k3);y=y+h/6*(k1+2*k2+2*k3+k4)
            if k==n-1:
                T=brentq(lambda T:s.ra/s.orb(s.fly(0,T,None,m,y,pro=True)[0])[0]-1,s.long(want*.8,m),s.long(want*1.6,m))
            else: T=s.long(want,m)
            y,m,d=s.fly(0,T,None,m,y,pro=True); tot+=d; ra,rp,_,_=s.orb(y)
            if k<n-1: wait+=2*np.pi*np.sqrt(a(ra,rp)**3/s.mu)
        return tot,wait
E=dict(mu=3.986004418e14,r=6.371e6+2.4e5,ra=3.844e8); K=dict(mu=3.5316e12,r=7e5,ra=1.2e7)
ve=365*G0;vk=343*G0
L=[C('Earth, V3 ship full',**E,m=1707.4,F=15820,ve=ve),C('Earth, half engines',**E,m=1707.4,F=7910,ve=ve),C('Earth, one vacuum engine',**E,m=1707.4,F=2697,ve=380*G0),
   C('Mun, V3 ship full',**K,m=626,F=8790,ve=vk),C('Mun, half engines',**K,m=626,F=4395,ve=vk),C('Mun, one vacuum engine',**K,m=626,F=1500,ve=355*G0),
   C('Mun, nuclear-class 0.1 g',**K,m=100,F=100,ve=800*G0)]
if __name__=="__main__":
  for s in L:
    T=s.long(s.dv); hv=s.long(s.dv/2)
    print(f"\n{s.name}: instant {s.dv:.1f} m/s, push {s.F/s.m:.2f} m/s2, {T:.0f} s, {np.degrees(s.w*T):.0f} deg of orbit, half speed after {hv:.0f} s, robbins {s.dv*(s.w*T)**2/24:.1f}")
    b=s.best(); print("  best steering+start: +%.2f m/s, start %.3f of burn before, ok %s %.0e"%(b[0]-s.dv,b[1],b[3],b[4]))
    for n,t in (("start at node",0),("half time",-T/2),("half speed",-hv),("end at node",-T)):
        r=s.solve(t); y,_,_=s.fly(t,T,lambda u:0); o=s.orb(y); 
        print(f"  {n:14s} fixed nose: "+("no answer" if r is None else f"+{r[0]-s.dv:7.1f} m/s, nose {np.degrees(r[1]):6.1f} deg, low pt {(r[3]-s.r)/1e3:.0f} km")+f"   | untouched: top {o[0]/1e3:.0f} km of {s.ra/1e3:.0f}, turned {np.degrees(o[2]):.1f} deg")
    xs=[(s.solve(-f*T),f) for f in np.arange(.3,.8,.02)]; xs=[(r[0]-s.dv,f) for r,f in xs if r]; print("  best fixed start:",min(xs))
    for n in (1,2,3,4):
        try: d,w=s.split(n); print(f"  {n} passes along flight: +{d-s.dv:.1f} m/s, waits {w/3600:.1f} h")
        except Exception as e: print("  ",n,"passes: none",e)
