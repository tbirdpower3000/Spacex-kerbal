"""Checks the Shuttle guidance: the steering that reaches the same orbit with the most fuel (linear tangent), found by trial.
python3 shoot.py <folder of the results>. Needs numpy and scipy."""
import json, math, sys
from scipy.optimize import fsolve
import numpy as np
mu=3.98600435e14; R=6371000; TOP=R+203000
d1,d2=3*2451.7/333,3*2697/380; F=(d1*350+d2*380)*1e3; mdot=(d1+d2)/9.80665*1e3; ve=F/mdot
def best(name, height, limit):
    """Fuel left, t: one burn that ends level at the height, held to the limit in g, then a short one that makes the path round at 203 km."""
    s=next(r for r in json.load(open(f'{sys.argv[1]}/many/{name}.json')) if r[9]==2); h,vh,vz,fuel=s[2],s[3],s[4],s[8]
    m0=(200+fuel)*1e3; end=R+height; want=math.sqrt(mu*(2/end-2/(end+TOP))); lim=limit*9.80665; full=max(0,(m0-F/lim)/mdot)
    def mass(t): return m0-mdot*t if t<full else (m0-mdot*full)*math.exp(-lim*(t-full)/ve)
    def fly(a,b,T):
        y=np.array([0,R+h,vh,vz])
        def f(t,y):
            r=math.hypot(y[0],y[1]); th=math.atan(a-b*t); p=min(F/mass(t),lim)
            return np.array([y[2],y[3],p*math.cos(th)-mu*y[0]/r**3,p*math.sin(th)-mu*y[1]/r**3])
        parts=[(0,min(T,full)),(min(T,full),T)]
        for t0,t1 in parts:
            n=500; dt=(t1-t0)/n
            for i in range(n):
                t=t0+i*dt;k1=f(t,y);k2=f(t+dt/2,y+dt/2*k1);k3=f(t+dt/2,y+dt/2*k2);k4=f(t+dt,y+dt*k3);y=y+dt/6*(k1+2*k2+2*k3+k4)
        return y
    def err(p):
        y=fly(p[0],p[1]/300,p[2]*100); r=math.hypot(y[0],y[1]); u=y[:2]/r; v=y[2:]
        return [(r-end)/1e4, v@u/100, (math.hypot(*v)-want)/100]
    p=fsolve(err,[.5,.5,3.4]); last=math.sqrt(mu/TOP)-math.sqrt(mu*(2/TOP-2/(end+TOP)))
    print(name,'best steering leaves',round(mass(p[2]*100)*math.exp(-last/ve)/1e3-200,2),'t; burn',round(p[2]*100,1),'s; short burn',round(last,1),'m/s; misses',[float(f'{x:.1e}') for x in err(p)])
best('climb-shuttle-direct',203000,1e6)
best('climb-shuttle',160000,4)
