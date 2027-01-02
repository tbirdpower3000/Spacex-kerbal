"""Average, spread and ends of every series, into stats.json. python3 stats.py <folder of the results>"""
import glob, json, os, sys, numpy as np
os.chdir(sys.argv[1])
out={}
def row(x): x=np.array(x,float); return dict(mean=round(float(x.mean()),3),sd=round(float(x.std(ddof=1)),3),lo=round(float(np.percentile(x,2.5)),3),hi=round(float(np.percentile(x,97.5)),3),worst=round(float(np.abs(x).max()),3))
for n in ['eagle-apollo','eagle-ours','starship-apollo','starship-apollo-tuned','starship-ours']:
    d=np.array(json.load(open(f'out/{n}-many.json'))); k=d[d[:,0]==1]
    out[n]=dict(flights=len(d),landed=len(k),**{f:row(k[:,i]) for f,i in dict(fuel=1,dv=2,miss=3,hit=4,slide=5,lean=6,time=7).items()})
for n in ['climb-ours','climb-shuttle','climb-shuttle-direct']:
    f=sorted(glob.glob(f'many/{n}-many*.json')); d=np.array(sum((json.load(open(x)) for x in f),[])); k=d[d[:,0]==1]
    out[n]=dict(flights=len(d),landed=len(k),fuel=row(k[:,1]),low=row(k[:,2]/1e3-203),high=row(k[:,3]/1e3-203),off=row(np.maximum(abs(k[:,2]/1e3-203),abs(k[:,3]/1e3-203))),tilt=row(k[:,4]),time=row(k[:,6]),g=row(k[:,7]),stop=row(k[:,8]/1e3))
def pair(a,b,i,src):
    A,B=[np.array(json.load(open(f'out/{x}-many.json')) if src else sum((json.load(open(g)) for g in sorted(glob.glob(f'many/{x}-many*.json'))),[])) for x in (a,b)]
    d=A[:,i]-B[:,i]; return dict(mean=round(float(d.mean()),3),sd=round(float(d.std(ddof=1)),3),se=round(float(d.std(ddof=1)/len(d)**.5),3))
out['pairs']={'starship fuel, apollo less ours':pair('starship-apollo','starship-ours',1,1),'starship fuel, tuned less ours':pair('starship-apollo-tuned','starship-ours',1,1),'eagle fuel, apollo less ours':pair('eagle-apollo','eagle-ours',1,1),'climb fuel left, ours less shuttle':pair('climb-ours','climb-shuttle',1,0),'climb fuel left, ours less shuttle straight up':pair('climb-ours','climb-shuttle-direct',1,0)}
json.dump(out,open('stats.json','w'),indent=1)
for k,v in out.items(): print(k,json.dumps(v))
