"""Original Root Aegis Foley: resonant trunk creak, four wood locks, sap hum, dry clack.
Offline synthesized assets only, no recorded samples.
"""
from pathlib import Path
import math,random,struct,wave
from skill_cue_polish import polish

RATE=44100
ROOT=Path(__file__).resolve().parents[2]/'Assets/_Aevareth_Monster_Realm/Audio/Skills/RootAegis'


def render(phase,duration,seed):
    rng=random.Random(seed); low=mid=angle=0; samples=[]
    for i in range(round(RATE*duration)):
        t=i/RATE; u=t/duration; n=rng.uniform(-1,1)
        low+=.025*(n-low);mid+=.12*(n-mid)
        if phase=='charge':
            angle+=math.tau*(56+20*u)/RATE
            v=(.08*math.sin(angle)+.03*math.sin(angle*2.02)+.23*(mid-low))*(.4+.6*u)
            v*=.8+.2*math.sin(math.tau*(9*t+3*t*t))
        elif phase=='release':
            v=0
            for start,freq in [(0,95),(.12,126),(.27,151),(.45,190)]:
                a=t-start
                if a>=0:v+=(.28*math.sin(math.tau*freq*a)+.09*math.sin(math.tau*freq*2.47*a)+n*.16)*math.exp(-a*28)
        elif phase=='impact':
            v=(.2*math.sin(math.tau*63*t)+.08*math.sin(math.tau*126*t)+low*.2)*math.exp(-t*7)
        elif phase in ('block','status-hit'):
            v=(.3*math.sin(math.tau*140*t)+.16*math.sin(math.tau*263*t))*math.exp(-t*20)
            v+=n*.25*math.exp(-t*95)
        elif phase=='status-exit':
            angle+=math.tau*(90-60*u)/RATE
            v=(.1*math.sin(angle)+(mid-low)*.3)*math.exp(-t*5)
            v+=n*.22*math.exp(-abs(t-.12)*100)
        else:
            v=(low*.3+.04*math.sin(math.tau*126*t))*math.exp(-t*8)
        samples.append(v*min(1,t/.003,(duration-t)/.025))
    samples = polish(samples, RATE, 'root-aegis', phase)
    ceiling={'charge':.27,'release':.45,'impact':.4,'block':.45,'recovery':.17,'status-hit':.3,'status-exit':.25}[phase]
    gain=ceiling/max(abs(v) for v in samples);ROOT.mkdir(parents=True,exist_ok=True)
    with wave.open(str(ROOT/(phase+'.wav')),'wb') as out:
        out.setparams((1,2,RATE,len(samples),'NONE','not compressed'))
        out.writeframes(b''.join(struct.pack('<h',round(v*gain*32767)) for v in samples))
    print(f'{phase}: {duration}s, peak {20*math.log10(ceiling):.1f} dBFS')


if __name__=='__main__':
    for i,(p,d) in enumerate([('charge',1.17),('release',.63),('impact',.35),('block',.35),('recovery',.35),('status-hit',.35),('status-exit',.65)]):render(p,d,400+i)
