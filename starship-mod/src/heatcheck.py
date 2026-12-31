"""How hot does Starship's skin get in KSP? Same formulas as KSP 1.12.4's FlightIntegrator and Physics.cfg:
shock temperature and heat flow depend on speed and air density, the skin sheds eps*sigma*T^4 and soaks into the part behind it."""
import re, sys
from math import *
SIG=5.670373e-11 # kW
def air(v,rho,mach):
    L=max(0,min(1,(mach-2)/3))**3; ts=v+(21*v**.75-v)*L; r=rho**.5 if rho<=1 else rho
    n=r*(8.14+v)*4; m=7e-7*r*v**3; return ts,(n+(m-n)*L)*.001
def lerp(rho,mach):
    if mach>1: rho*=2.4*mach**2/(2+.4*mach**2)
    return 1-rho**.25 if rho<.0625 else (.75-rho**.5 if rho<.25 else .0625/rho)
def fly(track,conv=1.,eps=.4,soak=1.,mass=27.5,area=64.,smpa=1.):
    """track of (seconds, speed, density, sound speed) -> hottest skin and inside temperature.
    conv heatConvectiveConstant, eps emissiveConstant, soak skinInternalConductionMult, smpa skinMassPerArea; conductivity .12"""
    T=Ti=300.; top=(0,0,0); C=.8*smpa; K=.36*soak; out=[]
    for dt,v,rho,a in track:
        ts,h=air(v,rho,v/a); h=min(h*conv,C); tb=max(4,ts+(4-ts)*lerp(rho,v/a)); n=max(1,int(dt/.02))
        for _ in range(n):
            q=K*(T-Ti); T+=.63*(h*(ts-T)-q)*dt/n/C-eps*SIG*(T**4-tb**4)*dt/n/C; Ti+=.63*q*area/(mass*800)*dt/n
        out.append((v,T,Ti)); top=max(top,(T,v,Ti))
    return top,Ti,out
def replay(path):
    rows=[]
    for m in re.finditer(r"LOG (\d+):(\d+):([\d.]+)\] \[StarshipV3\] \w[\w ]*: alt (\d+) m, speed (\d+) m/s, falling (-?\d+).*?nose to motion (\d+) deg, heat shield to motion (\d+) deg, air ([\d.]+) kPa",open(path).read()):
        rows.append((int(m[1])*3600+int(m[2])*60+float(m[3]),*map(float,m.groups()[3:])))
    end=rows[-1][0]; rows=[r for r in rows if r[0]>end-420 and r[2]>0]; i=max(range(len(rows)),key=lambda i:rows[i][1]); rows=rows[i:]
    return [(b[0]-a[0],b[2],2000*b[6]/b[2]**2,300.) for a,b in zip(rows,rows[1:])]
def entry(world,v,gamma,cda,ld,m,dt=.5):
    """point falling into the air; cda in m2, ld lift over drag, surface-relative speed"""
    R,mu,rho0,H,top,a=((600e3,3.5316e12,1.225,5600,70e3,300.) if world=="kerbin" else (6371e3,3.986e14,1.225,7200,120e3,290.))
    h=top; g=radians(gamma); tr=[]; t=0; gmax=0
    while h>8000 and t<6000 and v>400 and h<=top+1:
        rho=rho0*exp(-h/H); D=.5*rho*v*v*cda/m; gr=mu/(R+h)**2; L=D*ld; gmax=max(gmax,hypot(D,L)/9.81)
        v+=(-D-gr*sin(g))*dt; g+=((L-gr*cos(g))/v+v*cos(g)/(R+h))*dt; h+=v*sin(g)*dt; t+=dt; tr.append((dt,v,rho,a))
    return tr,gmax,h
if __name__=="__main__":
    tr=replay(sys.argv[1]); print("the project owner's flight, parts as they were (steel, limit 2400 K):")
    for n,mass,area in (("nose",27.5,64),("flap side-on",8.1,26),("aft flap edge",8.1,2.5),("cabin",19.4,20)): t,Ti,_=fly(tr,mass=mass,area=area); print("  %-14s hottest %d K at %d m/s, inside %d K"%(n,t[0],t[1],Ti))
