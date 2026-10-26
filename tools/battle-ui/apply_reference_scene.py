#!/usr/bin/env python3
"""Read-only compatibility guard for the retired Python Battle scene migration.

The approved native UI has since gained shared 2x2 skill cards, persistent turn
feedback and item actions. Reapplying the former single-row migration would undo
those features. Compatible scenes are explicitly left untouched; every other
input is rejected. Use explicit Unity builders in an isolated validation project
for authoring. This module intentionally has no scene-writing API.
"""
from pathlib import Path
import json
import re

import yaml

ROOT = Path(__file__).resolve().parents[2]
SCENE = ROOT / 'Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity'
CONTRACT = Path(__file__).with_name('reference-scene-contract.json')


class Scene:
    def __init__(self, path=None):
        text = (path or SCENE).read_text(encoding='utf-8-sig')
        self.header = text[:text.index('--- !u!')]
        self.blocks = {}
        self.types = {}
        self.order = []
        for kind, identity, body in re.findall(r'--- !u!(\d+) &(-?\d+)\n(.*?)(?=--- !u!|\Z)', text, re.S):
            identity = int(identity)
            if identity in self.blocks:
                raise ValueError(f'duplicate Unity document ID {identity}')
            data = yaml.safe_load(body)
            if not isinstance(data, dict) or len(data) != 1:
                raise ValueError(f'invalid Unity document {identity}')
            self.order.append(identity)
            self.types[identity] = int(kind)
            self.blocks[identity] = data
        if not self.blocks:
            raise ValueError('no Unity documents')

    def body(self, identity):
        return next(iter(self.blocks[identity].values()))

    def go(self, name, parent=None):
        matches = [identity for identity in self.order if self.types[identity] == 1
                   and self.body(identity).get('m_Name') == name]
        if parent is not None:
            matches = [identity for identity in matches
                       if self.body(self.rect(identity))['m_Father']['fileID'] == parent]
        if len(matches) != 1:
            raise ValueError(f'expected one {name!r}, found {len(matches)}')
        return matches[0]

    def rect(self, go):
        return self._one_component(go, lambda identity: self.types[identity] == 224, 'RectTransform')

    def component(self, go, key):
        return self._one_component(go, lambda identity: key in self.body(identity), key)

    def class_component(self, class_name, go=None):
        identities = self.order if go is None else [entry['component']['fileID']
                                                    for entry in self.body(go)['m_Component']]
        matches = [identity for identity in identities
                   if self.body(identity).get('m_EditorClassIdentifier', '').split('::')[-1] == class_name]
        if len(matches) != 1:
            raise ValueError(f'expected one {class_name}, found {len(matches)}')
        return matches[0]

    def _one_component(self, go, predicate, description):
        matches = [entry['component']['fileID'] for entry in self.body(go)['m_Component']
                   if predicate(entry['component']['fileID'])]
        if len(matches) != 1:
            raise ValueError(f'expected one {description} on {self.body(go)["m_Name"]}')
        return matches[0]

    def active_in_hierarchy(self, go):
        visited = set()
        while go:
            if go in visited:
                raise ValueError('cyclic UI hierarchy')
            visited.add(go)
            if not self.body(go)['m_IsActive']:
                return False
            parent = self.body(self.rect(go))['m_Father']['fileID']
            go = self.body(parent)['m_GameObject']['fileID'] if parent else 0
        return True


def validate_current(scene):
    """Validate semantic bindings and supported presentation without mutating input."""
    contract = json.loads(CONTRACT.read_text(encoding='utf-8-sig'))

    def require(condition, message):
        if not condition:
            raise ValueError(message)

    def target(specification):
        name, component = specification
        go = scene.go(name)
        if component == 'GameObject':
            return go
        if component == 'RectTransform':
            return scene.rect(go)
        return scene.class_component(component, go)

    def check_references(value):
        if isinstance(value, dict):
            if 'fileID' in value and 'guid' not in value:
                identity = value['fileID']
                require(identity == 0 or identity in scene.blocks, f'broken internal reference {identity}')
            for child in value.values():
                check_references(child)
        elif isinstance(value, list):
            for child in value:
                check_references(child)

    check_references(scene.blocks)
    runtime = ROOT / 'Assets/_Aevareth_Monster_Realm/Runtime'
    native_classes = set(contract['bindings']) | {
        'Aevareth.UI.BattleSkillCardView', 'Aevareth.UI.SkillCardPanel', 'Aevareth.UI.SkillArtworkView'}
    for class_name in native_classes:
        sources = list(runtime.rglob(class_name.split('.')[-1] + '.cs.meta'))
        require(len(sources) == 1, f'{class_name} source metadata is missing or ambiguous')
        expected_guid = re.search(r'^guid: ([0-9a-f]{32})$', sources[0].read_text(), re.M)
        require(expected_guid is not None, f'{class_name} source GUID is invalid')
        for identity in scene.order:
            component = scene.body(identity)
            if component.get('m_EditorClassIdentifier', '').split('::')[-1] == class_name:
                require(component['m_Script']['guid'] == expected_guid[1], f'{class_name} script identity')
                require(component['m_Enabled'] == 1, f'{class_name} behavior is disabled')
                host = component['m_GameObject']['fileID']
                require(host != 0 and scene.types[host] == 1 and scene.active_in_hierarchy(host),
                        f'{class_name} behavior host is missing or inactive')
    for class_name, fields in contract['bindings'].items():
        component = scene.body(scene.class_component(class_name))
        for field, specification in fields.items():
            require(component[field] == {'fileID': target(specification)}, f'{class_name}.{field} binding')

    panel = scene.body(scene.class_component('Aevareth.UI.BattleSkillPanel'))
    require(panel['_inline'] == 1, 'equipped skills must remain inline')
    for field, specifications in contract['slotBindings'].items():
        require(panel[field] == [{'fileID': target(specification)} for specification in specifications],
                f'ordered unique skill slots: {field}')

    names = contract['skillSlots']
    parent = scene.rect(scene.go('Battle Skill Panel'))
    bounds = scene.body(parent)['m_SizeDelta']
    rects = [scene.body(scene.rect(scene.go(name))) for name in names]
    sizes = {(rect['m_SizeDelta']['x'], rect['m_SizeDelta']['y']) for rect in rects}
    require(len(sizes) == 1, 'skill cards need equal sizes')
    width, height = next(iter(sizes))
    require(width > 0 and height > 0, 'skill cards need positive sizes')
    points = [(rect['m_AnchoredPosition']['x'], rect['m_AnchoredPosition']['y']) for rect in rects]
    xs, ys = sorted({point[0] for point in points}), sorted({point[1] for point in points}, reverse=True)
    require(len(xs) == 2 and len(ys) == 2 and points == [(x, y) for y in ys for x in xs],
            'skill cards need the approved row-major 2x2 layout')
    require(xs[1] - xs[0] > width and ys[0] - ys[1] > height, 'skill cards overlap')
    for rect, (x, y) in zip(rects, points):
        require(rect['m_Father'] == {'fileID': parent}, 'skill card parent')
        require(rect['m_AnchorMin'] == rect['m_AnchorMax'] == {'x': 0, 'y': 0}
                and rect['m_Pivot'] == {'x': .5, 'y': .5}
                and rect['m_LocalScale'] == {'x': 1, 'y': 1, 'z': 1}, 'unsupported skill card transform')
        require(0 <= x - width / 2 and x + width / 2 <= bounds['x']
                and 0 <= y - height / 2 and y + height / 2 <= bounds['y'], 'skill card outside panel')

    for name in contract['visibleObjects'] + names:
        require(scene.active_in_hierarchy(scene.go(name)), f'{name} must be visible')
    for name in contract['hiddenObjects']:
        require(not scene.body(scene.go(name))['m_IsActive'], f'{name} must remain retired')

    for name in names + contract['actionButtons']:
        go = scene.go(name)
        button = scene.body(scene.class_component('UnityEngine.UI.Button', go))
        graphic = scene.body(button['m_TargetGraphic']['fileID'])
        require(button['m_Enabled'] and button['m_Interactable'], f'{name} cannot receive input')
        require(graphic['m_GameObject'] == {'fileID': go} and graphic['m_Enabled']
                and graphic['m_RaycastTarget'], f'{name} lacks a pointer target')
        require(not button['m_OnClick']['m_PersistentCalls']['m_Calls'],
                f'{name} must use the authoritative runtime listener')

    for name in names:
        go = scene.go(name)
        card = scene.body(scene.class_component('Aevareth.UI.SkillCardPanel', go))
        for field in ['_title', '_uses', '_icon', '_artwork']:
            child = scene.body(card[field]['fileID'])
            child_go = child['m_GameObject']['fileID']
            # Empty authored rune Images are enabled by SkillArtworkView.Show
            # after an actual equipped move supplies its sprite.
            require(scene.active_in_hierarchy(child_go) and (field == '_icon' or child['m_Enabled']),
                    f'{name}{field} is hidden')
            if 'm_RaycastTarget' in child:
                require(not child['m_RaycastTarget'], f'{name}{field} blocks card input')
        artwork = scene.body(card['_artwork']['fileID'])
        require(artwork['_icon'] == card['_icon'], f'{name} artwork icon binding')

    event_system = scene.body(scene.class_component('UnityEngine.EventSystems.EventSystem'))
    raycaster = scene.body(scene.class_component('UnityEngine.UI.GraphicRaycaster'))
    require(event_system['m_Enabled'] and event_system['m_sendNavigationEvents'] and raycaster['m_Enabled'],
            'pointer/controller event dispatch is disabled')
    require(event_system['m_FirstSelected']['fileID'] in [scene.go(name) for name in names],
            'initial selection is not an equipped skill')


def main():
    try:
        scene = Scene()
        validate_current(scene)
    except (KeyError, IndexError, TypeError, ValueError, yaml.YAMLError) as error:
        raise ValueError(f'Unsupported Battle scene: {error}. Use the explicit isolated Unity builder '
                         'workflow; this retired Python migration will not write scene files.') from error
    print(json.dumps({'scene': 'Battle', 'status': 'already-current', 'modified': False,
                      'skillCards': 4, 'layout': '2x2'}))


if __name__ == '__main__':
    main()
