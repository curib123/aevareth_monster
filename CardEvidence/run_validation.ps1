$ErrorActionPreference='Stop'
$cardWork='C:/Users/studi/AppData/Local/Temp/am-rest-20261023'
$cardUnity='C:/Program Files/Unity/Hub/Editor/6000.5.6f1/Editor/Unity.exe'
Wait-Process -Id 5648 -ErrorAction SilentlyContinue
if((Get-Content -LiteralPath "$cardWork/CardEvidence/build-scenes-verified.log" -Raw) -notmatch 'Sigil Gallery: Home, starter selection, existing Codex modal and shared prefab authored') { throw 'Scoped authoring did not complete.' }
$cardCommon=@('-batchmode','--burst-disable-compilation','-projectPath','C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc','-runTests')
$cardEdit=Start-Process -FilePath $cardUnity -ArgumentList ($cardCommon+@('-testPlatform','EditMode','-testResults',"$cardWork/CardEvidence/editmode-final.xml",'-logFile',"$cardWork/CardEvidence/editmode-final.log")) -WindowStyle Hidden -Wait -PassThru
Write-Output "EditMode runner exit: $($cardEdit.ExitCode)"
@'
from pathlib import Path
import xml.etree.ElementTree as E
c=Path('C:/Users/studi/AppData/Local/Temp/am-rest-20261023')
r=E.parse(c/'CardEvidence/editmode-final.xml').getroot();b=E.parse(c/'RestEvidence/editmode-delivery.xml').getroot()
bad=lambda r:{t.get('fullname') for t in r.iter('test-case') if t.get('result')=='Failed'}
new=bad(r)-bad(b)
print('EditMode:',r.get('passed'),'/',r.get('total'),'passed; new failures:',len(new))
for name in sorted(new): print(name)
assert not new,'New EditMode regression'
'@ | python -
if($LASTEXITCODE -ne 0){throw 'EditMode regression blocks full PlayMode run.'}
$env:AEVARETH_REST_CAPTURE_DIR="$cardWork/CardEvidence/NativeFrames"
$cardPlay=Start-Process -FilePath $cardUnity -ArgumentList ($cardCommon+@('-testPlatform','PlayMode','-testResults',"$cardWork/CardEvidence/playmode-full.xml",'-logFile',"$cardWork/CardEvidence/playmode-full.log")) -WindowStyle Hidden -Wait -PassThru
Write-Output "PlayMode runner exit: $($cardPlay.ExitCode)"
@'
import xml.etree.ElementTree as E
r=E.parse('C:/Users/studi/AppData/Local/Temp/am-rest-20261023/CardEvidence/playmode-full.xml').getroot()
print('Full PlayMode:',r.get('passed'),'/',r.get('total'),'passed; failures:',r.get('failed'))
for t in r.iter('test-case'):
 if t.get('result')=='Failed':print(t.get('fullname'),t.findtext('failure/message'))
'@ | python -
