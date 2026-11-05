"""Original Thornbind sound design: crumbling soil, strained fibers and thorn snaps.
Deterministic offline production without recorded samples.
"""
from pathlib import Path
import math,random,struct,wave
from skill_cue_polish import polish

RATE=44100
ROOT=Path(__file__).resolve().parents[2]/'Assets/_Aevareth_Monster_Realm/Audio/Skills/Thornbind'


def render(phase,duration,seed):
    rng=random.Random(seed); low=mid=angle=0; samples=[]
    chips=[(rng.uniform(0,duration),rng.uniform(350,1800),rng.uniform(.006,.025)) for _ in range(30)]
    for i in range(round(RATE*duration)):
        t=i/RATE; u=t/duration; n=rng.uniform(-1,1)
        low+=.012*(n-low);mid+=.2*(n-mid)
        if phase=='charge':
            angle+=math.tau*(58+42*u)/RATE
            rasp=(mid-low)*(.16+.13*math.sin(math.tau*(14*t+8*t*t)))
            v=rasp+.04*math.sin(angle)*(.2+.8*u)
        elif phase=='release':
            angle+=math.tau*(135-65*u)/RATE
            v=(.1*math.sin(angle)+.24*(mid-low))*math.sin(math.pi*u)**.5
        elif phase in ('impact','block','status-hit'):
            v=(n-mid)*.6*math.exp(-t*70)
            v+=.18*math.sin(math.tau*173*t)*math.exp(-t*24)
            v+=.09*math.sin(math.tau*477*t)*math.exp(-t*42)
            if phase=='block':v+=.1*math.sin(math.tau*680*t)*math.exp(-t*17)
        else:
            v=(mid-low)*.18*math.exp(-t*5)+(n-mid)*.025*math.exp(-t*3)
        for start,freq,length in chips:
            a=t-start
            if 0<=a<length*3:
                v+=.045*math.sin(math.tau*freq*a)*math.exp(-a/length)*(1-u)
        samples.append(v*min(1,t/.002,(duration-t)/.025))
    samples = polish(samples, RATE, 'thornbind', phase)
    ceiling={'charge':.25,'release':.38,'impact':.52,'block':.4,'recovery':.18,'status-hit':.28,'status-exit':.2}[phase]
    gain=ceiling/max(abs(v) for v in samples);ROOT.mkdir(parents=True,exist_ok=True)
    with wave.open(str(ROOT/(phase+'.wav')),'wb') as out:
        out.setparams((1,2,RATE,len(samples),'NONE','not compressed'))
        out.writeframes(b''.join(struct.pack('<h',round(v*gain*32767)) for v in samples))
    print(f'{phase}: {duration}s, peak {20*math.log10(ceiling):.1f} dBFS')


if __name__=='__main__':
    for i,(p,d) in enumerate([('charge',1.34),('release',.62),('impact',.4),('block',.4),('recovery',.45),('status-hit',.35),('status-exit',.6)]):render(p,d,500+i)
