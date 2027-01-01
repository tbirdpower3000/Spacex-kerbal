"""Checks the Shuttle guidance: the steering that reaches the same orbit with the most fuel (linear tangent), found by trial.
python3 shoot.py <folder of the results>. Needs numpy and scipy."""
import json, math, sys
from scipy.optimize import fsolve
import numpy as np
mu=3.98600435e14; R=6371000
d=json.load(open(sys.argv[1] + '/many/climb-shuttle.json')); s=next(r for r in d if r[9]==2)
t0,x,h,vh,vz,_,_,_,fuel,_=s
d1,d2=3*2451.7/333,3*2697/380; F=(d1*350+d2*380)*1e3; mdot=(d1+d2)/9.80665*1e3
m0=(100+100+fuel)*1e3
def fly(a,b,T):
    y=np.array([0,R+h,vh,vz]); n=800; dt=T/n
    def f(t,y):
        r=math.hypot(y[0],y[1]); th=math.atan(a-b*t); m=m0-mdot*t
        return np.array([y[2],y[3],F/m*math.cos(th)-mu*y[0]/r**3, F/m*math.sin(th)-mu*y[1]/r**3])
    for i in range(n):
        t=i*dt;k1=f(t,y);k2=f(t+dt/2,y+dt/2*k1);k3=f(t+dt/2,y+dt/2*k2);k4=f(t+dt,y+dt*k3);y=y+dt/6*(k1+2*k2+2*k3+k4)
    return y
def err(p):
    y=fly(p[0],p[1]/300,p[2]*100); r=math.hypot(y[0],y[1]); u=y[:2]/r; v=y[2:]
    return [(r-R-203000)/1e4, v@u/100, (math.hypot(*v)-math.sqrt(mu/(R+203000)))/100]
p=fsolve(err,[.5,.5,3.4]); print(p,err(p),'fuel left',fuel-mdot*p[2]*100/1e3,'burn',p[2]*100, 'start',s)
