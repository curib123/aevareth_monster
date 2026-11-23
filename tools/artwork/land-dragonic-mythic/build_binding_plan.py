"""Prepare the explicit Editor's additive patch data. This script never writes Assets.

Run once against the original phase-2 saved owners. The resulting reviewed plan is
the input, baseline and idempotency receipt for ApplyBatch and its native tests.
"""
import hashlib
import json
from functools import lru_cache
from pathlib import Path
import re
import sys
import uuid

# Optional batch folder (with batch.json) lets a later element batch reuse this exact procedure.
HERE = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parent
REPO = Path(__file__).resolve().parents[3]
ROOT = 'Assets/_Aevareth_Monster_Realm/'
BATCH = json.loads((HERE / 'batch.json').read_text()) if (HERE / 'batch.json').exists() else dict(
    keys=['terra', 'dragonic', 'mythic'], names=['Land', 'Dragonic', 'Mythic'], first=10,
    colors=[[.76, .53, .27], [.24, .67, .49], [.92, .69, .78]], campTemplates=['poison', 'psychic'], campHeight=1300)
KEYS, NAMES, FIRST = tuple(BATCH['keys']), tuple(BATCH['names']), BATCH['first']
OWNERS = [
    'Scenes/Home/Home.unity', 'Scenes/World Map/World Map.unity', 'Scenes/Battle/Battle.unity',
    'Scenes/Starter Selection/Starter Selection.unity', 'Prefabs/Skills/ElectricPassiveIndicator.prefab',
    'Prefabs/UI/CommerceShell.prefab', 'Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab',
    'Prefabs/UI/Components/AevarethCelestialSkillCard.prefab', 'Prefabs/UI/Components/AevarethGildedMonsterCard.prefab',
    'Prefabs/UI/Components/AevarethProgressionSequence.prefab', 'Prefabs/UI/Skills/AevarethElementalSkillCard.prefab',
    'Prefabs/UI/Shared/MonsterHealthPanel.prefab', 'Prefabs/UI/AdventureCampSheet.prefab',
    'Resources/Aevareth/UI/AevarethUiTheme.asset', 'Resources/Aevareth/UI/CommerceUiTheme.asset',
    'Resources/Aevareth/Commerce/CommerceCatalog.asset',
]


@lru_cache(maxsize=None)
def read(path):
    return (REPO / path).read_text(encoding='utf-8-sig')


def guid(path):
    return re.search(r'^guid: ([0-9a-f]{32})$', read(path + '.meta'), re.M)[1]


@lru_cache(maxsize=None)
def docs(text):
    return {m[1]: m[0] for m in re.finditer(r'^--- !u!\d+ &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- |\Z)', text, re.M)}


def field(document, name):
    match = re.search(r'^  ' + re.escape(name) + r':[^\n]*\n(?:(?:    |  -)[^\n]*\n)*', document, re.M)
    assert match, name
    return match[0]


def reference(path, identifier=21300000):
    return '{fileID: %s, guid: %s, type: %s}' % (identifier, guid(ROOT + path), 2 if identifier == 11400000 else 3)


def patch(target, document_id, name, after):
    document = docs(read(target['path']))[document_id]
    before = field(document, name)
    assert before != after, (target['path'], document_id, name)
    assert not any(p['documentId'] == document_id and p['field'] == name for p in target['patches'])
    script = re.search(r'^  m_Script: \{fileID: 11500000, guid: ([a-f0-9]{32}), type: 3\}', document, re.M)
    target['patches'].append(dict(documentId=document_id, scriptGuid=script[1] if script else '', field=name, before=before, after=after))


def append_refs(target, identifier, name, paths, local_id=21300000):
    before = field(docs(read(target['path']))[identifier], name)
    assert len(re.findall(r'^  - \{fileID:', before, re.M)) == FIRST, (target['path'], identifier, name)
    patch(target, identifier, name, before + ''.join('  - ' + reference(p, local_id) + '\n' for p in paths))


def new_id(used):
    while True:
        value = str(uuid.uuid4().int & ((1 << 62) - 1))
        if value not in used:
            used.add(value)
            return value


def item_rows():
    return ''.join('  - Id: prism-%s\n    DisplayName: %s Prism\n    Description: Attempt to capture a wild monster, with a higher chance against\n      %s monsters.\n    Price: 30\n    PriceCurrency: 0\n    Effect: 1\n    Percent: 1\n    DurationTurns: 0\n    Icon: %s\n    IsPrism: 1\n    PrismElement: %d\n' %
                   (key, name, name, reference('Art/UI/Commerce/Items/prism-' + key + '.png'), FIRST + i)
                   for i, (key, name) in enumerate(zip(KEYS, NAMES)))


def camp_rows(target):
    original = docs(read(target['path']))
    used = set(original)
    gameobjects = {i: d for i, d in original.items() if d.startswith('--- !u!1 ')}
    transforms = {i: d for i, d in original.items() if d.startswith('--- !u!224 ')}
    go_transforms = {re.search(r'  m_GameObject: \{fileID: (\d+)\}', d)[1]: i for i, d in transforms.items()}
    by_name = {re.search(r'^  m_Name: (.*)$', d, re.M)[1]: i for i, d in gameobjects.items()}
    appended, new_buttons, new_transforms = [], [], []
    parent_id = None
    for index, (key, name) in enumerate(zip(KEYS, NAMES), FIRST):
        # Reuse the last authored row in the matching column; all styling and child sockets survive.
        old_key = BATCH['campTemplates'][index % 2]
        row_go = by_name['Resupply_prism-' + old_key]
        row_transform = go_transforms[row_go]
        parent = re.search(r'  m_Father: \{fileID: (\d+)\}', transforms[row_transform])[1]
        assert parent_id is None or parent_id == parent
        parent_id = parent
        children, pending = [], [row_transform]
        while pending:
            tid = pending.pop()
            children.append(tid)
            pending.extend(re.findall(r'^  - \{fileID: (\d+)\}', field(transforms[tid], 'm_Children'), re.M))
        gos = {re.search(r'  m_GameObject: \{fileID: (\d+)\}', transforms[t])[1] for t in children}
        selected = {i: d for i, d in original.items() if i in gos or re.search(r'  m_GameObject: \{fileID: (' + '|'.join(gos) + r')\}', d)}
        mapping = {i: new_id(used) for i in selected}
        button = next(i for i, d in selected.items() if 'UnityEngine.UI::UnityEngine.UI.Button' in d)
        new_buttons.append(mapping[button])
        new_transforms.append(mapping[row_transform])
        for identifier, document in selected.items():
            document = re.sub(r'(?m)^(--- !u!\d+ &)(\d+)', lambda m: m[1] + mapping[m[2]], document)
            document = re.sub(r'fileID: (\d+)', lambda m: 'fileID: ' + mapping.get(m[1], m[1]), document)
            if identifier == row_go:
                document = document.replace('m_Name: Resupply_prism-' + old_key, 'm_Name: Resupply_prism-' + key)
            if identifier == row_transform:
                document = re.sub(r'(m_AnchoredPosition: \{x: [^,]+, y: )[^}]+', r'\g<1>' + str(-188 * (index // 2)), document)
            document = re.sub(r'^  _element: \d+$', '  _element: ' + str(index), document, flags=re.M)
            document = document.replace('m_Text: ' + BATCH.get('templateNames', {}).get(old_key, old_key.capitalize()) + ' Prism', 'm_Text: ' + name + ' Prism')
            document = document.replace(guid(ROOT + 'Art/UI/Commerce/Items/prism-' + old_key + '.png'), guid(ROOT + 'Art/UI/Commerce/Items/prism-' + key + '.png'))
            appended.append(document.rstrip('\n') + '\n')
    patch(target, parent_id, 'm_Children', field(original[parent_id], 'm_Children') + ''.join('  - {fileID: ' + t + '}\n' for t in new_transforms))
    old_size = field(original[parent_id], 'm_SizeDelta')
    patch(target, parent_id, 'm_SizeDelta', re.sub(r'y: [^}]+', 'y: ' + str(BATCH['campHeight']), old_size))
    target['appendDocuments'] = ''.join(appended)
    return new_buttons


def main():
    output = HERE / 'element-authoring-plan.json'
    assert not output.exists(), 'Keep the reviewed plan. Do not regenerate random template object IDs.'
    targets = [dict(path=ROOT + p, guid=guid(ROOT + p), patches=[], appendDocuments='') for p in OWNERS]
    indexed = {t['path'][len(ROOT):]: t for t in targets}
    fields = {
        '_elementSprites': 'badge', '_elementFrames': 'frame', '_elementFaces': 'card',
        '_monsterElementIcons': 'badge', '_elementIcons': 'badge', '_gildedElements': 'badge',
        '_elementTerraces': 'terrace', '_familyStorySkins': 'card', '_monsterHeroBackgrounds': 'background',
        '_elements': 'badge', 'ElementPresets': 'preset', '_evolutionSounds': 'sound',
    }
    paths = {
        'badge': ['Art/UI/Generated/Elements/element_' + k + '.png' for k in KEYS],
        'frame': ['Art/UI/Generated/Frames/skill_frame_' + k + '.png' for k in KEYS],
        'card': ['Art/UI/Skills/ElementalSkillCard_' + k + '.png' for k in KEYS],
        'terrace': ['Art/UI/Home/ElementTerraces/terrace-' + k + '.png' for k in KEYS],
        'background': ['Art/UI/Commerce/ElementBackgrounds/' + str(FIRST + 1 + i) + '-' + k + '.png' for i, k in enumerate(KEYS)],
        'preset': ['Art/VFX/Cinematic/Presets/' + n + '.asset' for n in NAMES],
        'sound': ['Audio/Skills/' + k + '-release.wav' for k in KEYS],
    }
    # Only explicit serialized arrays of the audited saved owners, never enum state fields or story/map lists.
    for target in targets[:12]:
        for identifier, document in docs(read(target['path'])).items():
            if not document.startswith('--- !u!114 '):
                continue
            for name, kind in fields.items():
                if re.search(r'^  ' + name + r':', document, re.M):
                    append_refs(target, identifier, name, paths[kind], 11400000 if kind == 'preset' else 8300000 if kind == 'sound' else 21300000)
        if target['path'].endswith(('Scenes/Home/Home.unity', 'Scenes/World Map/World Map.unity')):
            records = docs(read(target['path']))
            codex = [d for d in records.values() if 'Aevareth.UI.MonsterCodexView\n' in d]
            assert len(codex) == 1
            dropdown = re.search(r'^  _element: \{fileID: (\d+)\}', codex[0], re.M)[1]
            options = field(records[dropdown], 'm_Options')
            assert len(re.findall(r'^    - m_Text:', options, re.M)) == FIRST + 1
            patch(target, dropdown, 'm_Options', options + ''.join('    - m_Text: ' + n + '\n      m_Image: {fileID: 0}\n' for n in NAMES))

    theme = indexed['Resources/Aevareth/UI/AevarethUiTheme.asset']
    record = docs(read(theme['path']))['11400000']
    sprites = ''.join('  - Id: element_' + k + '\n    Sprite: ' + reference(paths['badge'][i]) + '\n  - Id: skill_frame_' + k + '\n    Sprite: ' + reference(paths['frame'][i]) + '\n' for i, k in enumerate(KEYS))
    patch(theme, '11400000', '_sprites', field(record, '_sprites') + sprites)
    colors = [tuple(c) for c in BATCH['colors']]
    patch(theme, '11400000', '_elements', field(record, '_elements') + ''.join('  - Id: %s\n    Color: {r: %s, g: %s, b: %s, a: 1}\n' % (k, *clr) for k, clr in zip(KEYS, colors)))
    append_refs(indexed['Resources/Aevareth/UI/CommerceUiTheme.asset'], '11400000', 'Elements', paths['background'])
    catalog = indexed['Resources/Aevareth/Commerce/CommerceCatalog.asset']
    patch(catalog, '11400000', '_items', field(docs(read(catalog['path']))['11400000'], '_items') + item_rows())

    buttons = camp_rows(indexed['Prefabs/UI/AdventureCampSheet.prefab'])
    atlas = indexed['Scenes/World Map/World Map.unity']
    records = docs(read(atlas['path']))
    host_id = next(i for i, d in records.items() if re.search(r'^  _resupplyButtons:\n', d, re.M))
    button_field = field(records[host_id], '_resupplyButtons')
    old_button_id = re.search(r'^  - \{fileID: (\d+)\}', button_field, re.M)[1]
    source = records[old_button_id]
    old_prefab_button = re.search(r'm_CorrespondingSourceObject: \{fileID: (\d+)', source)[1]
    used = set(records)
    scene_buttons = []
    for prefab_button in buttons:
        identifier = new_id(used)
        scene_buttons.append(identifier)
        document = source.replace('&' + old_button_id, '&' + identifier).replace('fileID: ' + old_prefab_button + ',', 'fileID: ' + prefab_button + ',')
        atlas['appendDocuments'] += document.rstrip('\n') + '\n'
    patch(atlas, host_id, '_resupplyButtons', button_field + ''.join('  - {fileID: ' + b + '}\n' for b in scene_buttons))
    patch(atlas, host_id, '_resupplyItems', field(records[host_id], '_resupplyItems') + item_rows())

    art = json.loads((HERE / 'art-provenance.json').read_text())
    artifacts = [dict(path=a['asset'], guid=guid(a['asset']), sha256=a['sha256'], kind='sprite', width=a['dimensions'][0], height=a['dimensions'][1]) for a in art]
    for kind, entries in [('preset', paths['preset']), ('material', ['Art/VFX/Cinematic/Materials/' + n + '.mat' for n in NAMES]),
                          ('audio', paths['sound'] + ['Resources/Aevareth/Audio/Sfx/sfx_prism_element_' + k + '.wav' for k in KEYS])]:
        for relative in entries:
            path = ROOT + relative
            artifacts.append(dict(path=path, guid=guid(path), sha256=hashlib.sha256((REPO / path).read_bytes()).hexdigest(), kind=kind, width=0, height=0))
    assert len(targets) == 16 and len(artifacts) == 10 * len(KEYS)
    plan = dict(version=1, artifacts=artifacts, targets=targets)
    output.write_text(json.dumps(plan, indent=2) + '\n', encoding='utf-8')
    print('Prepared %d exact field additions across %d saved owners; %d preflighted artifacts. No Assets writes.' % (sum(len(t['patches']) for t in targets), len(targets), len(artifacts)))


if __name__ == '__main__':
    main()
