from pathlib import Path
import shutil,sys,json
runner=Path('C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc').resolve()
production=Path('C:/Users/studi/aevareth_monster').resolve()
backup=Path(__file__).parent/(sys.argv[2] if len(sys.argv)>2 else 'BaselineHold')
assert backup.resolve().is_relative_to(Path(__file__).parent.resolve())
sections=['Assets/_Aevareth_Monster_Realm/'+v for v in ['Runtime','Editor','Tests']]
home='Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity'
def files(root):
 result={str(p.relative_to(root)).replace('\\','/') for section in sections for p in (root/section).rglob('*') if p.is_file()}
 result.add(home);return result
if sys.argv[1]=='baseline':
 assert not backup.exists()
 candidate=files(runner);original=files(production)
 backup.mkdir(parents=True)
 (backup/'candidate.json').write_text(json.dumps(sorted(candidate)))
 for rel in candidate:
  p=runner/rel;t=backup/rel;t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,t)
  if rel not in original:
   assert p.resolve().is_relative_to(runner/'Assets/_Aevareth_Monster_Realm')
   p.unlink()
 for rel in original:
  p=production/rel;t=runner/rel;t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,t)
 p=runner/'Assets/_Aevareth_Monster_Realm/Tests/EditMode/InlineBattleLayoutTests.cs'
 s=p.read_text().replace('new object[] { BattleAction.Capture }','new object[] { System.Enum.Parse(typeof(BattleScreen).GetNestedType("BattleAction", BindingFlags.NonPublic), "Capture") }');p.write_text(s)
 print('Baseline ready; only pre-existing private-enum test compile defect repaired')
else:
 candidate=set(json.loads((backup/'candidate.json').read_text()))
 for rel in candidate:
  p=backup/rel;t=runner/rel;t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,t)
 print('Candidate source and authored Home restored')
