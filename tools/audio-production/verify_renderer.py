"""Bounded reproducibility probe for the authored eight-second score."""
import hashlib, json
from compose_music import ROOT, WORK, DEST, sessions, render

session=next(s for s in sessions() if s['id']=='score_first_journey_8s')
paths=[WORK/'masters'/(session['id']+'.wav'),DEST/(session['id']+'.ogg')]
hashes=[]
for _ in range(2):
    render(session)
    hashes.append([hashlib.sha256(p.read_bytes()).hexdigest() for p in paths])
result={'cue':session['id'],'independentRenders':2,
        'masterIdentical':hashes[0][0]==hashes[1][0],
        'oggIdentical':hashes[0][1]==hashes[1][1],
        'masterSha256':hashes[1][0],'oggSha256':hashes[1][1],
        'scope':'This score, pinned bank, renderer/dependencies and installed FFmpeg on this host; not cross-platform determinism certification.'}
(ROOT/'tools/audio-production/renderer-verification.json').write_text(json.dumps(result,indent=2)+'\n')
print(json.dumps(result,indent=2))
raise SystemExit(not (result['masterIdentical'] and result['oggIdentical']))
