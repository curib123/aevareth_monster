from pathlib import Path
import hashlib,json,re,shutil,subprocess,xml.etree.ElementTree as ET

candidate=Path('C:/Users/studi/AppData/Local/Temp/am-rest-20261023').resolve()
runner=Path('C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc').resolve()
production=Path('C:/Users/studi/aevareth_monster').resolve()
evidence=production/'Logs/MonsterRest/2026-10-24'
baseline=json.loads((candidate/'RestEvidence/production-baseline.json').read_text())
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def cases(name):return ET.parse(candidate/'RestEvidence'/name).getroot()
def failures(root):return {t.get('fullname') for t in root.iter('test-case') if t.get('result')=='Failed'}
edit=cases('editmode-delivery.xml');edit_base=cases('editmode-baseline.xml');play=cases('playmode-delivery-final.xml')
assert not (failures(edit)-failures(edit_base)), 'New EditMode regression'
assert int(play.get('failed'))==0 and int(play.get('passed'))==14, 'Final native feature checks must all pass'

def git(*args):return subprocess.check_output(['git',*args],cwd=candidate,text=True).splitlines()
paths=set(git('diff','--name-only'))|set(git('ls-files','--others','--exclude-standard'))
paths={p for p in paths if p.startswith('Assets/') or p in ['docs/automatic-monster-rest.md','docs/superpowers/plans/2026-10-23-automatic-monster-rest.md']}
assert all(p.startswith(('Assets/_Aevareth_Monster_Realm/Runtime/','Assets/_Aevareth_Monster_Realm/Editor/','Assets/_Aevareth_Monster_Realm/Tests/')) or
 p in ['Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity','Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md'] or p.startswith('docs/') for p in paths)
assert not any('/Art/' in p or '/Data/' in p or '/Prefabs/' in p for p in paths)

# Ensure each game input is the exact isolated candidate exercised by the final runs.
for rel in paths:
 p=candidate/rel
 if rel.startswith('Assets/') and '/Docs/' not in rel:
  assert (runner/rel).is_file() and sha(p)==sha(runner/rel), 'Unvalidated candidate input: '+rel
 target=production/rel
 if rel in baseline:assert sha(target)==baseline[rel], 'Concurrent target edit: '+rel
 elif target.exists():assert sha(target)==sha(p), 'New target already exists: '+rel

protected={p:sha(production/p) for p in baseline if p not in paths}
assert all(value==baseline[rel] for rel,value in protected.items()), 'Unrelated production inputs changed; inspect before applying'
scene_meta='Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity.meta'
before_setup=(production/'Library/LastSceneManagerSetup.txt').read_bytes()
evidence.mkdir(parents=True,exist_ok=True)
for rel in sorted(paths):
 p=production/rel
 if p.exists():
  backup=evidence/'Before'/rel;backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,backup)
 p.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(candidate/rel,p)

assert all(sha(production/rel)==value for rel,value in protected.items()), 'Protected input changed during application'
assert sha(production/scene_meta)==baseline[scene_meta]
assert (production/'Library/LastSceneManagerSetup.txt').read_bytes()==before_setup, 'Saved Editor scene setup changed'
assert all(sha(production/p)==sha(candidate/p) for p in paths)

feature_edit=[t for t in edit.iter('test-case') if '.MonsterRecoveryTests.' in t.get('fullname','') or '.MonsterRestHomeTests.' in t.get('fullname','')]
feature_names=['HomeCardsWakeAutomaticallyAndSaveTheirRecoveredHp','RestCardsBlockInputDuringCollectionAndRestoreItImmediately','RestCardDirectionalNavigationCanReachUpperAndLowerHomeControls']
feature_play=[t for t in play.iter('test-case') if any(n in t.get('fullname','') for n in feature_names)]
assert len(feature_edit)==116 and len(feature_play)==3 and all(t.get('result')=='Passed' for t in feature_edit+feature_play)
def summary(r):return {k:r.get(k) for k in ['total','passed','failed','skipped','duration']}
receipt={'deliveredOn':'2026-10-24','appliedFiles':{p:sha(production/p) for p in sorted(paths)},'canonicalMonsterFilesPreserved':sum('/Art/Monsters/' in p for p in protected),
 'protectedOriginalInputs':len(protected),'HomeSceneMetaPreserved':True,'savedEditorSetupUnchanged':True,
 'EditMode':summary(edit),'EditModeBaseline':summary(edit_base),'EditModeExistingFailures':sorted(failures(edit)),
 'finalFocusedPlayMode':summary(play),'initialFullPlayMode':summary(cases('playmode-full.xml')),
 'playModeBaseline':summary(cases('playmode-baseline.xml')),'playModeExistingFailures':sorted(failures(cases('playmode-baseline.xml'))),
 'newFeatureChecksPassed':len(feature_edit)+len(feature_play),'playerSaves':'not used for testing',
 'unverified':['physical devices','updated APK/release build','live main-Editor post-copy compilation','device performance'],
 'notes':['Full PlayMode first run: 129 cases. Final targeted run rechecks all affected recovery, training, rewards, input and story journeys.',
 '12 remaining gameplay failures reproduced on unchanged baseline; 19 EditMode failures match independent baseline.',
 'Unity-generated scene YAML has conventional trailing whitespace in empty m_Name values; code/docs whitespace checks pass.',
 'Automatic approval review rejected temporary validation-cache cleanup with blocked by policy. Cache retained; deletion was not retried.']}
(evidence/'verification.json').write_text(json.dumps(receipt,indent=2))
for p in (candidate/'RestEvidence').iterdir():
 if p.is_file() and p.suffix in ['.xml','.log','.json','.py','.txt']:shutil.copy2(p,evidence/p.name)
for name in ['Previews','PlayModeFrames']:
 shutil.copytree(candidate/'RestEvidence'/name,evidence/name,dirs_exist_ok=True)
print(json.dumps({'appliedFiles':len(paths),'canonicalMonsterFilesPreserved':receipt['canonicalMonsterFilesPreserved'],
 'protectedOriginalInputs':len(protected),'featureChecks':receipt['newFeatureChecksPassed'],'verification':str(evidence/'verification.json')}))
