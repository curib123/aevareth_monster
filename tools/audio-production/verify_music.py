"""Read-only acoustic/file checks; no claim of human or Unity audition."""
from pathlib import Path
import hashlib, json, sys
import numpy as np
import soundfile as sf

ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio'
reports=[];failures=[]
catalog=json.loads((BASE/'MusicCatalog.json').read_text())['cues']
if len(catalog)!=31 or sum(c['loop'] for c in catalog)!=26:failures.append('31 assets / 26 loops required')
if len({c['id'] for c in catalog})!=len(catalog):failures.append('duplicate cue IDs')
realm_leads=[]
for cue in catalog:
    cid=cue['id']; path=BASE/'Music'/(cid+'.ogg')
    if not path.exists():failures.append(cid+': missing OGG');continue
    audio,rate=sf.read(path,dtype='float32',always_2d=True)
    measure_path=ROOT/'tools/audio-production/measurements'/(cid+'.json')
    if not measure_path.exists():failures.append(cid+': missing loudness measurement');continue
    measure=json.loads(measure_path.read_text())
    actualhash=hashlib.sha256(path.read_bytes()).hexdigest()
    if actualhash!=measure['oggSha256']:failures.append(cid+': measurement checksum stale')
    if rate!=48000 or audio.shape[1]!=2:failures.append(cid+': expected 48kHz stereo')
    if abs(len(audio)/rate-cue['durationSeconds'])>1/rate:failures.append(cid+': decoded duration mismatch')
    if not np.isfinite(audio).all() or np.max(np.abs(audio))>=1:failures.append(cid+': invalid/clipped samples')
    if measure['encodedTruePeakDbtp']>-3:failures.append(cid+': exceeds -3 dBTP')
    if abs(measure['encodedLufsI']-(-23 if cue['loop'] else -20))>.35:failures.append(cid+': loudness outside delivery target')
    source=json.loads((ROOT/'tools/audio-production/sessions'/(cid+'.json')).read_text())
    if cid.startswith('bgm_world_'):realm_leads.append(source['tracks'][0]['program'])
    for extension in ['json','mid']:
        if not (ROOT/'tools/audio-production/sessions'/(cid+'.'+extension)).exists():failures.append(cid+': missing '+extension)
    master=ROOT/measure['master'];info=sf.info(master)
    if info.samplerate!=48000 or info.subtype!='PCM_24':failures.append(cid+': master format wrong')
    for stem in measure['stems']:
        if not (ROOT/stem).exists():failures.append(cid+': missing stem')
    jump=float(np.max(np.abs(audio[-1]-audio[0])))
    natural=float(np.percentile(np.abs(np.diff(audio,axis=0)),99.9))
    if cue['loop'] and jump>max(.003,natural):failures.append(cid+': encoded sample wrap needs review')
    # RMS in 50-ms windows detects accidental inserted digital silence inside a bed.
    count=len(audio)//2400
    rms=np.sqrt(np.mean(audio[:count*2400].reshape(count,2400,2)**2,axis=(1,2)))
    if cue['loop'] and np.min(rms)<1e-6:failures.append(cid+': digital-silence gap')
    reports.append({'id':cid,'loop':cue['loop'],'seconds':len(audio)/rate,
        'lufsI':measure['encodedLufsI'],'truePeakDbtp':measure['encodedTruePeakDbtp'],
        'decodedBoundaryJump':jump,'decodedAdjacentJumpP999':natural,
        'minimum50msRms':float(np.min(rms)),'bytes':path.stat().st_size,
        'sha256':actualhash,'masterSha256':hashlib.sha256(master.read_bytes()).hexdigest(),'stemCount':len(measure['stems']),
        'reservedSoundtrackOnly':cid in ['bgm_concord_tower_hall','bgm_credits_lanterns_return']})
if len(realm_leads)!=10 or len(set(realm_leads))!=10:failures.append('ten realm foreground presets must be distinct')
summary={'assetCount':len(reports),'loops':sum(r['loop'] for r in reports),
    'totalSeconds':sum(r['seconds'] for r in reports),'totalOggBytes':sum(r['bytes'] for r in reports),
    'masterStemBytes':sum(p.stat().st_size for s in ['masters','stems'] for p in (ROOT/'AudioProduction'/s).glob('*.wav')),
    'failureCount':len(failures),'failures':failures,'cues':reports,
    'limits':['Human artistic/listening acceptance pending','Unity-imported loop and player audition separate','Physical Android audio/CPU/memory not measured']}
out=ROOT/'tools/audio-production/music-verification.json';out.write_text(json.dumps(summary,indent=2)+'\n')
print(json.dumps({k:v for k,v in summary.items() if k!='cues'},indent=2))
sys.exit(bool(failures))
