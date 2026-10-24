from pathlib import Path
import shutil
c=Path('C:/Users/studi/AppData/Local/Temp/am-rest-20261023')
r=Path('C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc')
for part in ['Runtime','Editor','Tests','Art/UI/MonsterCards']:
    rel='Assets/_Aevareth_Monster_Realm/'+part
    shutil.copytree(c/rel,r/rel,dirs_exist_ok=True)
print('Candidate source and new UI art synchronized to isolated cached runner.')
