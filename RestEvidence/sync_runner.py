from pathlib import Path
import hashlib,json,shutil
candidate=Path('C:/Users/studi/AppData/Local/Temp/am-rest-20261023')
production=Path('C:/Users/studi/aevareth_monster')
runner=Path('C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc')
baseline=json.loads((candidate/'RestEvidence/production-baseline.json').read_text())
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
changed=[]
for rel,want in baseline.items():
 if not rel.startswith(('Assets/','Packages/')):continue
 if any('/'+section+'/' in rel for section in ['Runtime','Editor','Tests','Docs']):continue
 if rel.endswith('/Scenes/Home/Home.unity'):continue
 target=runner/rel
 if target.exists() and sha(target)==want:continue
 source=production/rel
 assert sha(source)==want, 'Concurrent production change: '+rel
 target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target);changed.append(rel)
for section in ['Runtime','Editor','Tests']:
 for source in (candidate/'Assets/_Aevareth_Monster_Realm'/section).rglob('*'):
  if not source.is_file():continue
  rel=source.relative_to(candidate);target=runner/rel
  if not target.exists() or sha(source)!=sha(target):
   target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target);changed.append(str(rel))
print('Synchronized',len(changed),'inputs; protected assets match production baseline')
