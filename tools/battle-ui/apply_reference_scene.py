#!/usr/bin/env python3
"""Apply the approved battle layout without regenerating scene IDs or game bindings.

The Unity builder remains the native authoring path. This bounded migration updates
the delivered scene when the Editor is unavailable and is safe to run repeatedly.
"""
from pathlib import Path
import copy
import json
import re
import uuid
import yaml
from build_reference_assets import ROOT, DEST, NAMESPACE, guid

SCENE = ROOT / 'Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity'


class Scene:
    def __init__(self):
        text = SCENE.read_text()
        self.header = text[:text.index('--- !u!')]
        self.blocks = {}; self.original = {}; self.types = {}; self.order = []
        for kind, identity, body in re.findall(r'--- !u!(\d+) &(-?\d+)\n(.*?)(?=--- !u!|\Z)', text, re.S):
            identity = int(identity); self.order.append(identity); self.types[identity] = int(kind)
            self.original[identity] = body
            self.blocks[identity] = yaml.safe_load(body)
        self.snapshot = copy.deepcopy(self.blocks)

    def body(self, identity):
        return next(iter(self.blocks[identity].values()))

    def go(self, name, parent=None):
        matches = [identity for identity in self.order if self.types[identity] == 1 and self.body(identity).get('m_Name') == name]
        if parent is not None:
            matches = [identity for identity in matches if self.body(self.rect(identity))['m_Father']['fileID'] == parent]
        assert len(matches) == 1, (name, parent, matches)
        return matches[0]

    def rect(self, go):
        return next(entry['component']['fileID'] for entry in self.body(go)['m_Component']
                    if self.types[entry['component']['fileID']] == 224)

    def component(self, go, key):
        return next(entry['component']['fileID'] for entry in self.body(go)['m_Component']
                    if key in self.body(entry['component']['fileID']))

    def identity(self, name):
        value = 2000000000 + int(uuid.uuid5(NAMESPACE, name).hex[:7], 16)
        return value

    def add(self, kind, identity, data):
        if identity not in self.blocks:
            self.types[identity] = kind; self.order.append(identity); self.blocks[identity] = data
        return identity

    def place(self, go, x, y, width, height):
        rect = self.body(self.rect(go))
        rect.update(m_AnchorMin={'x': 0, 'y': 0}, m_AnchorMax={'x': 0, 'y': 0},
            m_Pivot={'x': .5, 'y': .5}, m_AnchoredPosition={'x': x, 'y': y}, m_SizeDelta={'x': width, 'y': height})

    def image(self, go, asset, enabled=1):
        image = self.body(self.component(go, 'm_Sprite'))
        image.update(m_Sprite={'fileID': 21300000, 'guid': guid(DEST / (asset + '.png')), 'type': 3},
                     m_Enabled=enabled, m_Color={'r': 1, 'g': 1, 'b': 1, 'a': 1},
                     m_Type=1, m_PixelsPerUnitMultiplier=1)

    def new_rect(self, name, parent, image_asset=None):
        go_id, rect_id = self.identity(name + '/go'), self.identity(name + '/rect')
        go = copy.deepcopy(self.body(self.go('Portrait Content')))
        go.update(m_Name=name.split('/')[-1], m_Component=[{'component': {'fileID': rect_id}}], m_IsActive=1)
        rect = copy.deepcopy(self.body(self.rect(self.go('Portrait Content'))))
        rect.update(m_GameObject={'fileID': go_id}, m_Father={'fileID': parent}, m_Children=[],
            m_LocalRotation={'x': 0, 'y': 0, 'z': 0, 'w': 1}, m_LocalScale={'x': 1, 'y': 1, 'z': 1},
            m_AnchorMin={'x': 0, 'y': 0}, m_AnchorMax={'x': 1, 'y': 1},
            m_AnchoredPosition={'x': 0, 'y': 0}, m_SizeDelta={'x': 0, 'y': 0}, m_Pivot={'x': .5, 'y': .5})
        self.add(1, go_id, {'GameObject': go}); self.add(224, rect_id, {'RectTransform': rect})
        if {'fileID': rect_id} not in self.body(parent)['m_Children']:
            self.body(parent)['m_Children'].append({'fileID': rect_id})
        if image_asset is not None:
            template = self.go('Enemy HP Track')
            for key, kind, label in [('m_Sprite', 114, 'MonoBehaviour'), ('m_CullTransparentMesh', 222, 'CanvasRenderer')]:
                original_id = self.component(template, key)
                identity = self.identity(name + '/' + label)
                data = copy.deepcopy(self.body(original_id)); data['m_GameObject'] = {'fileID': go_id}
                self.add(kind, identity, {label: data})
                if {'component': {'fileID': identity}} not in self.body(go_id)['m_Component']:
                    self.body(go_id)['m_Component'].append({'component': {'fileID': identity}})
            self.image(go_id, image_asset)
            image = self.body(self.component(go_id, 'm_Sprite'))
            image.update(m_Type=0, m_PreserveAspect=1, m_RaycastTarget=0)
        return go_id, rect_id

    def write(self):
        chunks = [self.header]
        for identity in self.order:
            chunks.append(f'--- !u!{self.types[identity]} &{identity}\n')
            if self.blocks[identity] == self.snapshot.get(identity): chunks.append(self.original[identity])
            else: chunks.append(yaml.safe_dump(self.blocks[identity], sort_keys=False, allow_unicode=True, width=200))
        SCENE.write_text(''.join(chunks))


def main():
    scene = Scene(); content = scene.rect(scene.go('Portrait Content'))
    hidden = ['Enemy Status Panel', 'Player Status Panel', 'Battle Control Shade', 'Battle Atmosphere',
        'BattleLocation', 'EncounterType', 'BattleSoundButton', 'BattleMotionButton', 'EnemyBattleStatus',
        'PlayerBattleStatus', 'Battle Message Panel', 'BattleMessage', 'BattleSkillTitle', 'BattleSkillEnergy', 'BattleSkillHint']
    for name in hidden: scene.body(scene.go(name))['m_IsActive'] = 0
    for name in ['Battle Environment', 'Battle Stage Environment']:
        scene.body(scene.component(scene.go(name), 'm_Sprite'))['m_Color'] = {'r': 1, 'g': 1, 'b': 1, 'a': 1}
    arena = scene.go('Battle Arena'); scene.place(arena, 540, 960, 1080, 1920)
    scene.body(scene.rect(arena))['m_LocalScale'] = {'x': 1, 'y': 1, 'z': 1}
    for name, x, y, w, h in [('EnemyName',540,1618,760,54), ('Enemy HP Track',540,1567,680,44),
        ('EnemyHp',810,1521,150,40), ('PlayerName',540,610,760,54),
        ('Player HP Track',473,557,550,44), ('PlayerHp',810,557,150,40),
        ('BattleCaptureButton',288,140,474,132), ('BattleRetreatButton',792,140,474,132),
        ('Battle Skill Panel',540,376,984,232)]:
        scene.place(scene.go(name),x,y,w,h)
    panel = scene.go('Battle Skill Panel')
    face = scene.body(scene.component(panel,'m_Sprite')); face['m_Enabled'] = 0; face['m_RaycastTarget'] = 0
    manifest = json.loads((ROOT / 'tools/battle-ui/skill-artwork-manifest.json').read_text())
    by_name = {entry['displayName']: entry['skillId'] for entry in manifest['assets']}
    for i in range(4):
        card = scene.go('BattleMoveButton'+str(i)); rect = scene.rect(card)
        scene.place(card,116.25+i*250.5,116,232.5,232)
        scene.image(card,'card_land')
        button = scene.body(scene.component(card,'m_OnClick'))
        button['m_TargetGraphic'] = {'fileID':scene.component(card,'m_Sprite')}; button['m_Transition'] = 1
        for state in button['m_SpriteState']: button['m_SpriteState'][state] = {'fileID':0}
        rune = scene.go('Skill Rune',rect)
        label = scene.go('BattleMoveLabel'+str(i),rect)
        label_text = scene.body(scene.component(label,'m_FontData'))['m_Text']
        skill = by_name.get(label_text,'grass-leaf-dart')
        scene.image(rune,'Skills/'+skill)
        img = scene.body(scene.component(rune,'m_Sprite')); img['m_Type']=0; img['m_PreserveAspect']=1; img['m_RaycastTarget']=0
        for name,x,y,w,h in [('Skill Rune',116.25,147,178,154), ('BattleMoveLabel'+str(i),116.25,62,218.5,40),
                             ('SkillCost',116.25,29,212.5,33), ('SkillAvailability',116.25,204,208.5,26)]:
            scene.place(scene.go(name,rect),x,y,w,h)
        for name in ['SkillMetadata','SkillEffect','SkillAffinity','Element Accent','SkillAvailability']:
            scene.body(scene.go(name,rect))['m_IsActive'] = 0
        for candidate in scene.body(rect)['m_Children']:
            child = scene.body(candidate['fileID'])['m_GameObject']['fileID']
            if child in (rune,label): continue
            try:
                image = scene.body(scene.component(child,'m_Sprite')); image['m_Enabled']=0
            except StopIteration: pass
        nav=button['m_Navigation']; nav.update(m_Mode=4, m_SelectOnUp={'fileID':0},
            m_SelectOnLeft={'fileID':scene.component(scene.go('BattleMoveButton'+str((i+3)%4)),'m_OnClick')},
            m_SelectOnRight={'fileID':scene.component(scene.go('BattleMoveButton'+str((i+1)%4)),'m_OnClick')},
            m_SelectOnDown={'fileID':scene.component(scene.go('BattleCaptureButton' if i<2 else 'BattleRetreatButton'),'m_OnClick')})
    for prefix in ['Enemy','Player']:
        track=scene.go(prefix+' HP Track'); track_rect=scene.rect(track); scene.image(track,'hp_track')
        fill=scene.go(prefix+' HP Fill'); fill_rect=scene.rect(fill)
        interior,inner_rect=scene.new_rect(prefix+'/HP Interior',track_rect)
        scene.body(inner_rect)['m_SizeDelta']={'x':-52,'y':-20}
        children=scene.body(track_rect)['m_Children']; children[:]=[entry for entry in children if entry['fileID']!=fill_rect]
        scene.body(inner_rect)['m_Children']=[{'fileID':fill_rect}]
        props=scene.body(fill_rect); props['m_Father']={'fileID':inner_rect}
        props['m_AnchorMin']={'x':0,'y':0}; props['m_AnchoredPosition']={'x':0,'y':0}; props['m_SizeDelta']={'x':0,'y':0}
        scene.image(fill,'hp_fill')
    for action in ['capture','retreat']:
        go=scene.go('Battle'+action.title()+'Button'); parent=scene.rect(go); scene.image(go,'button_'+action)
        button=scene.body(scene.component(go,'m_OnClick')); button['m_TargetGraphic']={'fileID':scene.component(go,'m_Sprite')}; button['m_Transition']=1
        for state in button['m_SpriteState']: button['m_SpriteState'][state]={'fileID':0}
        icon,icon_rect=scene.new_rect(action+'/Reference Action Icon',parent,'icon_'+action)
        scene.body(icon_rect).update(m_AnchorMin={'x':.145,'y':.5},m_AnchorMax={'x':.145,'y':.5},m_SizeDelta={'x':58,'y':58})
        for candidate in scene.body(parent)['m_Children']:
            child=scene.body(candidate['fileID'])['m_GameObject']['fileID']
            try:
                image=scene.body(scene.component(child,'m_Sprite'))
                if child!=icon: image['m_Enabled']=0
            except StopIteration: pass
            try:
                scene.component(child,'m_FontData')
                scene.body(scene.rect(child)).update(m_AnchorMin={'x':.24,'y':.12},m_AnchorMax={'x':.96,'y':.88},
                    m_AnchoredPosition={'x':0,'y':0},m_SizeDelta={'x':0,'y':0})
            except StopIteration: pass
    for identity in scene.order:
        if scene.types[identity]!=114: continue
        data=scene.body(identity)
        if 'm_FontData' not in data: continue
        name=scene.body(data['m_GameObject']['fileID'])['m_Name']
        size=36 if name in ('EnemyName','PlayerName') else 31 if name in ('EnemyHp','PlayerHp') else 28 if name.startswith('BattleMoveLabel') else 26 if name=='SkillCost' else None
        parent=scene.body(scene.rect(data['m_GameObject']['fileID']))['m_Father']['fileID']
        if parent in (scene.rect(scene.go('BattleCaptureButton')),scene.rect(scene.go('BattleRetreatButton'))): size=38
        if size is None: continue
        font=data['m_FontData']; font.update(m_Font={'fileID':12800000,'guid':guid(DEST/'BattleSerif.ttf'),'type':3},
            m_FontSize=size,m_FontStyle=1 if size in (36,38) else 0,m_BestFit=1,m_MinSize=max(20,size-5),m_MaxSize=size,m_Alignment=4)
        data['m_Color']={'r':1,'g':1,'b':1,'a':1}; data['m_RaycastTarget']=0
    scene.write()
    print(json.dumps({'scene':'Battle','singleRowCards':4,'preservedExistingObjectIds':len(scene.snapshot),'addedPresentationObjects':len(scene.blocks)-len(scene.snapshot)}))


if __name__=='__main__': main()
