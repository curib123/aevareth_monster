"""Original Vine Lash Foley: tensioned fibers, whip snap, hollow wood, falling leaves.
Offline deterministic production, no sampled recordings or runtime synthesis.
"""
from pathlib import Path
import math
import random
import struct
import wave
from skill_cue_polish import polish

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Aevareth_Monster_Realm/Audio/Skills/VineLash'


def render(phase, duration, seed):
    rng = random.Random(seed)
    samples = []
    low = mid = angle = 0.0
    ticks = [(rng.uniform(0, duration), rng.uniform(650, 1800)) for _ in range(22)]
    for i in range(round(RATE * duration)):
        t = i / RATE
        n = rng.uniform(-1, 1)
        low += .015 * (n-low)
        mid += .14 * (n-mid)
        grit = n-mid
        if phase == 'charge':
            tension = max(0, (t-.43)/.65)
            angle += math.tau * (95 + 120*tension) / RATE
            v = ((mid-low)*.45 + math.sin(angle)*.07) * (.2+.8*tension)
            for start, freq in ticks:
                age = t-start
                if 0 <= age < .06:
                    v += .11*math.sin(math.tau*freq*age)*math.exp(-age*90)
        elif phase == 'release':
            envelope = math.exp(-((t-.15)/.1)**2)
            v = ((mid-low)*.7+grit*.18)*envelope
            v += grit*.9*math.exp(-abs(t-.19)*240)
            v += .18*math.sin(math.tau*(420*t+1100*t*t))*envelope
        elif phase in ('impact','block'):
            v = grit*.5*math.exp(-t*85)
            for freq, gain, decay in [(135,.4,22),(237,.2,35),(411,.11,50),(870,.06,65)]:
                v += gain*math.sin(math.tau*freq*t)*math.exp(-t*decay)
            if phase == 'block':
                v += .24*math.sin(math.tau*590*t)*math.exp(-t*18)
            v += (mid-low)*.25*math.exp(-t*10)
        else:
            v = grit*.08*math.exp(-t*4)*(1+.6*math.sin(math.tau*17*t))
            v += (mid-low)*.2*math.exp(-t*5)
        samples.append(v*min(1,t/.002,(duration-t)/.02))
    samples = polish(samples, RATE, 'vine-lash', phase)
    ceiling = {'charge':.28,'release':.55,'impact':.62,'block':.5,'recovery':.18}[phase]
    gain = ceiling/max(abs(x) for x in samples)
    ROOT.mkdir(parents=True,exist_ok=True)
    with wave.open(str(ROOT/(phase+'.wav')),'wb') as out:
        out.setparams((1,2,RATE,len(samples),'NONE','not compressed'))
        out.writeframes(b''.join(struct.pack('<h',round(x*gain*32767)) for x in samples))
    print(f'{phase}: {duration}s, peak {20*math.log10(ceiling):.1f} dBFS')


if __name__ == '__main__':
    for i,(phase,duration) in enumerate([('charge',1.08),('release',.5),('impact',.4),('block',.4),('recovery',.54)]):
        render(phase,duration,200+i)
