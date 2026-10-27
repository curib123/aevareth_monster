"""Decode and verify final OST replacements; no Unity or game-state access."""
from pathlib import Path
import hashlib,json,math,sys
import numpy as np
import soundfile as sf

ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'tools/ost-integration'
BASE=ROOT/'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio';DEST=BASE/'Music'
catalog=json.loads((BASE/'MusicCatalog.json').read_text())['cues']
before=json.loads((OUT/'before-user-ost.json').read_text())['cues'];old={r['id']:r for r in before}
failures=[];rows=[]
if len(catalog)!=31 or len({c['id'] for c in catalog})!=31:failures.append('31 unique music IDs required')
if {c['id'] for c in catalog}!=set(old):failures.append('cue identities changed')
for cue in catalog:
    cid=cue['id'];path=DEST/(cid+'.ogg');meta=path.with_suffix('.ogg.meta')
    if cue['resource']!='Aevareth/Audio/Music/'+cid:failures.append(cid+': resource path changed')
    if hashlib.sha256(meta.read_bytes()).hexdigest()!=old[cid]['metaSha256']:failures.append(cid+': metadata changed')
    measurement=json.loads((OUT/'measurements'/(cid+'.json')).read_text())
    currenthash=hashlib.sha256(path.read_bytes()).hexdigest()
    if currenthash!=measurement['oggSha256']:failures.append(cid+': measurement checksum stale')
    audio,rate=sf.read(path,dtype='float32',always_2d=True);duration=len(audio)/rate
    if audio.shape[1]!=2 or rate not in [44100,48000]:failures.append(cid+': unexpected source format')
    if not np.isfinite(audio).all() or np.max(np.abs(audio))>=1:failures.append(cid+': clipped/nonfinite PCM')
    if abs(cue['durationSeconds']-duration)>1/rate:failures.append(cid+': duration metadata mismatch')
    if cue['bpm']<=0 or cue['beatsPerBar'] not in [4,6] or cue['beatUnit'] not in [4,8]:failures.append(cid+': musical timing metadata invalid')
    gain=cue['gain'];gain_db=20*math.log10(gain) if gain>0 else -999
    effective_lufs=measurement['lufsI']+gain_db;effective_peak=measurement['truePeakDbtp']+gain_db
    if abs(effective_lufs-(-23 if cue['loop'] else -21))>.35:failures.append(cid+': matched loudness outside target')
    if effective_peak>-4:failures.append(cid+': insufficient true-peak headroom')
    jump=float(np.max(np.abs(audio[0]-audio[-1])));adjacent=float(np.percentile(np.abs(np.diff(audio,axis=0)),99.9))
    if cue['loop'] and jump>max(.002,adjacent*.25):failures.append(cid+': loop boundary exceeds ordinary transient threshold')
    win=round(rate*.25);n=len(audio)//win
    rms=np.sqrt(np.mean(audio[:n*win].reshape(n,win,2)**2,axis=(1,2)))
    if cue['loop'] and np.min(rms)<1e-6:failures.append(cid+': inserted digital-silence gap')
    if measurement['sourceKind']=='adapted-supplied-midi':
        for ext in ['mid','json']:
            if not (OUT/'sessions'/(cid+'.'+ext)).exists():failures.append(cid+': missing editable '+ext)
        info=sf.info(ROOT/measurement['master'])
        if info.samplerate!=48000 or info.subtype!='PCM_24':failures.append(cid+': derived master format mismatch')
        for stem in measurement['stems']:
            if not (ROOT/stem).exists():failures.append(cid+': missing derived stem')
    else:
        original=ROOT/json.loads((OUT/'supplied-audit.json').read_text())['extraction']/'Unity_OGG'/measurement['sourceFile']
        if path.read_bytes()!=original.read_bytes():failures.append(cid+': supplied OGG bytes altered')
    rows.append({'id':cid,'sourceKind':measurement['sourceKind'],'sha256':currenthash,'metaSha256':old[cid]['metaSha256'],
      'seconds':duration,'sourceSampleRate':rate,'loop':cue['loop'],'catalogGain':gain,'effectiveLufsI':effective_lufs,
      'effectiveTruePeakDbtp':effective_peak,'boundaryJump':jump,'adjacentJumpP999':adjacent,
      'minimumQuarterSecondRms':float(np.min(rms)),'bytes':path.stat().st_size,'bpm':cue['bpm'],
      'beatsPerBar':cue['beatsPerBar'],'beatUnit':cue['beatUnit'],'transitionSeconds':cue['transitionSeconds']})
summary={'musicCount':len(rows),'loopCount':sum(c['loop'] for c in rows),'suppliedByteIdenticalCount':sum(c['sourceKind']=='supplied-ogg-byte-identical' for c in rows),
 'adaptedCount':sum(c['sourceKind']=='adapted-supplied-midi' for c in rows),'totalSeconds':sum(c['seconds'] for c in rows),
 'totalOggBytes':sum(c['bytes'] for c in rows),'metadataPreservedCount':len(rows)-sum('metadata changed' in f for f in failures),
 'failureCount':len(failures),'failures':failures,'cues':rows,
 'limits':['Human listening acceptance not claimed','Imported-player and physical-device playback require separate runtime verification','Supplied TimGM6mb provenance is a user assertion with GPL-2 package evidence, not independent commercial clearance']}
(OUT/'integrated-verification.json').write_text(json.dumps(summary,indent=2)+'\n')
print(json.dumps({k:v for k,v in summary.items() if k!='cues'},indent=2));sys.exit(bool(failures))
