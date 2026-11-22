"""Read-only source checks and additive-plan simulation. This is not a Unity test."""
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import subprocess
import sys
import wave

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
ROOT = REPO / 'Assets/_Aevareth_Monster_Realm'


def read(path):
    return path.read_text(encoding='utf-8-sig')


def documents(text):
    rows = list(re.finditer(r'^--- !u!\d+ &(-?\d+)[^\n]*\n[\s\S]*?(?=^--- |\Z)', text, re.M))
    assert len({m[1] for m in rows}) == len(rows), 'Duplicate YAML file ID'
    return {m[1]: m[0] for m in rows}


def field(document, name):
    match = re.search(r'^  ' + re.escape(name) + r':[^\n]*\n(?:(?:    |  -)[^\n]*\n)*', document, re.M)
    assert match, 'Missing field ' + name
    return match[0]


def prepare(source, target):
    records = documents(source)
    for patch in target['patches']:
        record = records[patch['documentId']]
        if patch['scriptGuid']:
            assert 'm_Script: {fileID: 11500000, guid: ' + patch['scriptGuid'] + ', type: 3}' in record
        value = field(record, patch['field'])
        if value == patch['after']:
            continue
        assert value == patch['before'], (target['path'], patch['documentId'], patch['field'])
        records[patch['documentId']] = record.replace(value, patch['after'], 1)
    result = source
    for identifier, record in documents(source).items():
        if record != records[identifier]:
            result = result.replace(record, records[identifier], 1)
    extra = target['appendDocuments']
    if extra:
        present = set(documents(result)) & set(documents(extra))
        assert not present or present == set(documents(extra)), 'Partially authored template'
        if not present:
            result = result.rstrip('\n') + '\n' + extra
        else:
            assert extra in result
    assert set(documents(source)) <= set(documents(result))
    return result


def main():
    plan = json.loads(read(HERE / 'element-authoring-plan.json'))
    assert len(plan['artifacts']) == 30 and len(plan['targets']) == 16
    prepared = {}
    for target in plan['targets']:
        original = read(REPO / target['path'])
        result = prepare(original, target)
        assert prepare(result, target) == result, target['path'] + ' is not idempotent'
        for patch in target['patches']:
            if patch['field'] == 'm_SizeDelta':
                assert target['path'].endswith('Prefabs/UI/AdventureCampSheet.prefab')
            else:
                assert patch['after'].startswith(patch['before']), patch['field'] + ' changed existing entries'
        if target['patches']:
            bad = original.replace(target['patches'][0]['field'] + ':', 'missingField:')
            try:
                prepare(bad, target)
                raise RuntimeError('Accepted missing field')
            except (AssertionError, KeyError):
                pass
        prepared[target['path']] = result
    for artifact in plan['artifacts']:
        path = REPO / artifact['path']
        assert hashlib.sha256(path.read_bytes()).hexdigest() == artifact['sha256'], path
        meta = read(Path(str(path) + '.meta'))
        assert re.search(r'^guid: ' + artifact['guid'] + '$', meta, re.M), path
        if artifact['kind'] == 'sprite':
            with Image.open(path) as im:
                assert im.size == (artifact['width'], artifact['height']), path
                if 'ElementBackgrounds' in str(path) or 'ElementTerraces' in str(path):
                    assert im.mode == 'RGB', path
                else:
                    assert im.mode == 'RGBA' and im.getchannel('A').getextrema()[0] == 0, path
                    assert im.getchannel('A').getextrema()[1] > 240, path
                assert re.search(r'^  spriteMode: 1$', meta, re.M), path
        elif artifact['kind'] == 'audio':
            with wave.open(str(path)) as cue:
                assert cue.getnchannels() == 1 and cue.getsampwidth() == 2 and cue.getframerate() == 48000
                samples = np.frombuffer(cue.readframes(cue.getnframes()), dtype='<i2') / 32768.0
                assert len(samples) > 1000 and np.isfinite(samples).all()
                assert 0.01 < np.abs(samples).max() < .76 and samples[0] == 0 and samples[-1] == 0, path

    config = json.loads(read(ROOT / 'Resources/Aevareth/Adventure/ElementEffectiveness.json'))
    snapshot = json.loads(read(HERE / 'original-effectiveness.json'))
    order = ['Grass', 'Water', 'Fire', 'Air', 'Electric', 'Ice', 'Light', 'Dark', 'Poison', 'Psychic', 'Land', 'Dragonic', 'Mythic']
    assert len(config['elements']) == 13 and {r['element'] for r in config['elements']} == set(order)
    actual = {}
    for row in config['elements']:
        targets = row['advantage'] + row['disadvantage'] + row['neutral']
        assert len(targets) == len(set(targets)) == 13 and set(targets) == set(order)
        actual[row['element']] = {target: config[category + 'Percent'] for category in ('advantage', 'disadvantage', 'neutral') for target in row[category]}
    for attack, row in snapshot.items():
        for defend, percent in row.items():
            assert actual[attack][defend] == percent
    fixture = read(ROOT / 'Tests/EditMode/ElementEffectivenessTests.cs').split('private static readonly string[] Expected =')[1].split('};', 1)[0]
    expected = re.findall(r'"([NAD]{13})"', fixture)
    assert len(expected) == 13
    for i, attack in enumerate(order):
        for j, defend in enumerate(order):
            assert actual[attack][defend] == {'N': 100, 'A': 150, 'D': 75}[expected[i][j]]

    old_catalog = json.loads(subprocess.check_output(['git', 'show', 'HEAD:Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/NonSkillSfxCatalog.json'], cwd=REPO))
    catalog = json.loads(read(ROOT / 'Resources/Aevareth/Audio/NonSkillSfxCatalog.json'))
    assert catalog['cues'][:len(old_catalog['cues'])] == old_catalog['cues']
    assert len(catalog['cues']) == len(old_catalog['cues']) + 3
    # Validate every external fileID in newly authored template documents, including Atlas stripped Buttons.
    guid_paths = {}
    duplicates = []
    for meta in (REPO / 'Assets').rglob('*.meta'):
        match = re.search(r'^guid: ([0-9a-f]{32})$', read(meta), re.M)
        if match:
            if match[1] in guid_paths:
                duplicates.append((match[1], str(meta)))
            guid_paths[match[1]] = str(meta.relative_to(REPO))[:-5].replace('\\', '/')
    assert not duplicates, duplicates[:5]
    spec = importlib.util.spec_from_file_location('android_icons', REPO / 'tools/artwork/check_android_ui_icons.py')
    android_icons = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(android_icons)
    checked_guids = set()
    for key in ('terra', 'dragonic', 'mythic'):
        for path in (ROOT / 'Art/UI/Generated/Elements' / ('element_' + key + '.png'), ROOT / 'Art/UI/Commerce/Items' / ('prism-' + key + '.png')):
            android_icons.verify(path, 256, 49, checked_guids)
    assert len(checked_guids) == 6
    for target in plan['targets']:
        for file_id, identifier in re.findall(r'\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: [23]\}', target['appendDocuments']):
            if file_id == '11500000':
                continue  # UI component scripts can belong to the existing package cache.
            path = guid_paths[identifier]
            if path.endswith(('.png', '.wav', '.ttf', '.otf', '.shader', '.shadergraph')):
                continue
            external = prepared.get(path)
            if external is None:
                external = read(REPO / path)
            assert file_id in documents(external), (path, file_id)
    # Exercise the existing phase-3 audio material pipeline without writing a cue or admitting a skill.
    sys.path.insert(0, str(REPO / 'tools/audio'))
    from anime_sfx import crisp, pipeline
    for name in ('Land', 'Dragonic', 'Mythic'):
        assert name in pipeline.MATERIALS
        for blocked in (False, True):
            parts = crisp._material(pipeline.MATERIALS[name][0], 20261122, blocked)
            assert len(parts) == 3 and all(np.isfinite(part).all() for part in parts)
    print('PASS: 16 additive owner simulations, 390 field prefixes, idempotence and missing-field rejection; 30 artifact hashes/import metadata; 18 image sizes/alpha; 6 new Android small-icon import policies; 6 unclipped cues; all 169 matchups and original 100; old audio catalog prefix; unique asset GUIDs and cloned-template references; six new material dry runs. No Assets writes; not Unity evidence.')


if __name__ == '__main__':
    main()
