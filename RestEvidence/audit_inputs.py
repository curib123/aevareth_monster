from pathlib import Path
import hashlib,json
source=Path('C:/Users/studi/aevareth_monster')
def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for block in iter(lambda:f.read(1024*1024),b''):h.update(block)
 return h.hexdigest()
records={str(p.relative_to(source)).replace('\\','/'):sha(p) for tree in ['Assets','Packages','ProjectSettings'] for p in (source/tree).rglob('*') if p.is_file()}
target=Path(__file__).parent/'production-baseline.json'
target.write_text(json.dumps(records,indent=2))
print('Recorded',len(records),'production inputs;',sum('/Art/Monsters/' in k for k in records),'canonical monster files')
