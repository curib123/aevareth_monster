"""Original Grove Focus score: forest air, hollow wood chimes, leafy consonants.
Seven offline synthesized cues; no recordings and no runtime synthesis.
"""
from pathlib import Path
import math, random, struct, wave
from skill_cue_polish import polish

RATE=44100
ROOT=Path(__file__).resolve().parents[2]/'Assets/_Aevareth_Monster_Realm/Audio/Skills/GroveFocus'


def render(phase,duration,seed):
    rng=random.Random(seed); low=mid=0; samples=[]
    notes={'charge':[(.12,392),(.45,523.25),(.8,659.25)],
           'release':[(0,523.25),(.13,659.25),(.26,784)],
           'impact':[(0,261.63),(.012,523.25),(.028,784)],
           'block':[(0,392),(.08,523.25)],
           'recovery':[(0,784),(.12,659.25)],
           'status-hit':[(0,1046.5),(.06,784)],
           'status-exit':[(0,659.25),(.15,523.25),(.3,392)]}[phase]
    for i in range(round(duration*RATE)):
        t=i/RATE; n=rng.uniform(-1,1); low+=.018*(n-low); mid+=.11*(n-mid)
        v=(mid-low)*.15*(.4+.6*math.sin(math.pi*t/duration))
        v+=(n-mid)*.014*(1+.5*math.sin(math.tau*11*t))
        for start,f in notes:
            a=t-start
            if a>=0:
                # Slightly inharmonic short wooden resonators, with a round sustained fundamental.
                v+=(.17*math.sin(math.tau*f*a)*math.exp(-a*7)+.06*math.sin(math.tau*f*2.71*a)*math.exp(-a*24))*min(1,a/.003)
        samples.append(v*min(1,t/.004,(duration-t)/.035))
    samples = polish(samples, RATE, 'grove-focus', phase)
    peak={'charge':.23,'release':.3,'impact':.4,'block':.3,'recovery':.16,'status-hit':.22,'status-exit':.18}[phase]
    gain=peak/max(abs(x) for x in samples)
    ROOT.mkdir(parents=True,exist_ok=True)
    with wave.open(str(ROOT/(phase+'.wav')),'wb') as out:
        out.setparams((1,2,RATE,len(samples),'NONE','not compressed'))
        out.writeframes(b''.join(struct.pack('<h',round(x*gain*32767)) for x in samples))
    print(f'{phase}: {duration}s, peak {20*math.log10(peak):.1f} dBFS')


if __name__=='__main__':
    for i,(p,d) in enumerate([('charge',1.2),('release',.52),('impact',.45),('block',.4),('recovery',.37),('status-hit',.45),('status-exit',.6)]):
        render(p,d,300+i)
