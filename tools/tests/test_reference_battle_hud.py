"""Checks the shipped scene and real resources without claiming Unity execution."""
import contextlib
import hashlib
import io
import json
from pathlib import Path
import re
import sys
import tempfile
import unittest
from unittest.mock import patch

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/battle-ui'))
import apply_reference_scene as migration
from build_reference_assets import DEST


class ReferenceBattleHudTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.scene = migration.Scene()
        cls.manifest = json.loads((ROOT / 'tools/battle-ui/skill-artwork-manifest.json').read_text())
        cls.contract = json.loads((ROOT / 'tools/battle-ui/reference-scene-contract.json').read_text())

    def test_four_equipped_cards_form_two_rows_with_equal_sizes_and_clear_gaps(self):
        scene = self.scene
        rects = [scene.body(scene.rect(scene.go('BattleMoveButton' + str(i)))) for i in range(4)]
        self.assertEqual(len({r['m_AnchoredPosition']['y'] for r in rects}), 2)
        self.assertEqual(len({r['m_AnchoredPosition']['x'] for r in rects}), 2)
        self.assertEqual(len({tuple(r['m_SizeDelta'].values()) for r in rects}), 1)
        for left, right in [(rects[0], rects[1]), (rects[2], rects[3])]:
            self.assertEqual(left['m_AnchoredPosition']['y'], right['m_AnchoredPosition']['y'])
            self.assertLess(left['m_AnchoredPosition']['x'] + left['m_SizeDelta']['x'] / 2,
                            right['m_AnchoredPosition']['x'] - right['m_SizeDelta']['x'] / 2)
        for upper, lower in [(rects[0], rects[2]), (rects[1], rects[3])]:
            self.assertEqual(upper['m_AnchoredPosition']['x'], lower['m_AnchoredPosition']['x'])
            self.assertGreater(upper['m_AnchoredPosition']['y'] - upper['m_SizeDelta']['y'] / 2,
                               lower['m_AnchoredPosition']['y'] + lower['m_SizeDelta']['y'] / 2)
        self.assertFalse(scene.body(scene.component(scene.go('Battle Skill Panel'), 'm_Sprite'))['m_Enabled'])

    def test_retired_chrome_is_hidden_and_live_turn_feedback_is_visible(self):
        for name in ['Enemy Status Panel','Player Status Panel','Battle Control Shade','BattleSoundButton',
                     'BattleMotionButton','Battle Atmosphere','BattleLocation','EncounterType','Battle Message Panel']:
            self.assertFalse(self.scene.body(self.scene.go(name))['m_IsActive'], name)
        for name in ['BattleMessage', 'Gilded Battle Feedback']:
            self.assertTrue(self.scene.active_in_hierarchy(self.scene.go(name)), name)
        message = self.scene.body(self.scene.component(self.scene.go('BattleMessage'), 'm_FontData'))
        self.assertTrue(message['m_Enabled'])
        self.assertFalse(message['m_RaycastTarget'])

    def test_hp_names_and_the_bar_count_group_are_centered(self):
        scene = self.scene
        for name in ['EnemyName','PlayerName','Enemy HP Track']:
            self.assertEqual(scene.body(scene.rect(scene.go(name)))['m_AnchoredPosition']['x'], 540)
        bar = scene.body(scene.rect(scene.go('Player HP Track')))
        count = scene.body(scene.rect(scene.go('PlayerHp')))
        left = bar['m_AnchoredPosition']['x'] - bar['m_SizeDelta']['x'] / 2
        right = count['m_AnchoredPosition']['x'] + count['m_SizeDelta']['x'] / 2
        self.assertLess(abs((left + right) / 2 - 540), 2)
        self.assertEqual(bar['m_AnchoredPosition']['y'], count['m_AnchoredPosition']['y'])

    def test_hp_fills_have_separate_interiors_and_keep_live_bindings(self):
        scene=self.scene
        for prefix in ['Enemy','Player']:
            track=scene.rect(scene.go(prefix+' HP Track'))
            interior=scene.go('HP Interior',track)
            fill=scene.rect(scene.go(prefix+' HP Fill'))
            self.assertEqual(scene.body(fill)['m_Father']['fileID'],scene.rect(interior))
            self.assertEqual(scene.body(scene.rect(interior))['m_SizeDelta'],{'x':-52,'y':-20})

    def test_all_120_catalog_skills_have_distinct_real_painted_sprites(self):
        original=json.loads((ROOT/'tools/ui-art/skill_runes_manifest.json').read_text())
        expected={entry['skill']['skillId'] for entry in original['assets']}
        self.assertEqual(len(expected),120)
        self.assertEqual(expected,{entry['skillId'] for entry in self.manifest['assets']})
        self.assertEqual(len({entry['sha256'] for entry in self.manifest['assets']}),120)
        for entry in self.manifest['assets']:
            path=ROOT/entry['path']
            self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(),entry['sha256'])
            with Image.open(path) as image:
                self.assertEqual(image.mode,'RGBA')
                self.assertGreaterEqual(min(image.size),110)
                self.assertIsNotNone(image.getchannel('A').getbbox())

    def test_all_reference_resources_have_unique_guids_and_font_license(self):
        guids=[]
        for path in DEST.rglob('*'):
            if not path.is_file() or path.name.startswith('.') or path.suffix=='.meta': continue
            metadata=Path(str(path)+'.meta')
            match=re.search(r'^guid: ([0-9a-f]{32})$',metadata.read_text(),re.M)
            self.assertIsNotNone(match,path)
            guids.append(match[1])
        self.assertEqual(len(guids),len(set(guids)))
        self.assertTrue((DEST/'BattleSerif.ttf').is_file())
        self.assertTrue((ROOT/'docs/ui/DejaVu-Fonts-LICENSE.txt').is_file())

    def test_scene_has_no_broken_internal_object_references(self):
        scene=self.scene
        def walk(value):
            if isinstance(value,dict):
                if 'fileID' in value and 'guid' not in value:
                    identity=value['fileID']
                    self.assertTrue(identity==0 or identity in scene.blocks,identity)
                for item in value.values(): walk(item)
            elif isinstance(value,list):
                for item in value: walk(item)
        for value in scene.blocks.values(): walk(value)

    def test_scene_migration_is_idempotent(self):
        with tempfile.TemporaryDirectory() as temporary:
            path=Path(temporary)/'Battle.unity'; path.write_bytes(migration.SCENE.read_bytes())
            before=path.read_bytes()
            with patch.object(migration,'SCENE',path),contextlib.redirect_stdout(io.StringIO()):
                migration.main()
            self.assertEqual(before,path.read_bytes())

    def test_live_gameplay_bindings_target_their_actual_native_components(self):
        scene = self.scene
        for class_name, fields in self.contract['bindings'].items():
            component = scene.body(scene.class_component(class_name))
            for field, (name, target_class) in fields.items():
                go = scene.go(name)
                expected = go if target_class == 'GameObject' else scene.rect(go) if target_class == 'RectTransform' else scene.class_component(target_class, go)
                self.assertEqual(component[field], {'fileID': expected}, f'{class_name}.{field}')
            source = next((ROOT / 'Assets/_Aevareth_Monster_Realm/Runtime').rglob(class_name.split('.')[-1] + '.cs.meta'))
            script_guid = re.search(r'^guid: ([0-9a-f]{32})$', source.read_text(), re.M)[1]
            self.assertEqual(component['m_Script']['guid'], script_guid, class_name)
        panel = scene.body(scene.class_component('Aevareth.UI.BattleSkillPanel'))
        self.assertTrue(panel['_inline'])
        for field, specifications in self.contract['slotBindings'].items():
            self.assertEqual(panel[field], [{'fileID': scene.class_component(kind, scene.go(name))}
                                             for name, kind in specifications], field)

    def test_arena_references_all_canonical_monsters_and_their_produced_sprites(self):
        scene = self.scene
        screen = scene.body(scene.class_component('Aevareth.UI.BattleScreen'))
        stage = scene.body(scene.class_component('Aevareth.UI.BattleStageLayout'))
        definitions = ROOT / 'Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters'
        expected_monsters, expected_sprites = set(), set()
        for path in definitions.glob('*.asset'):
            metadata = Path(str(path) + '.meta').read_text()
            expected_monsters.add(re.search(r'^guid: ([0-9a-f]{32})$', metadata, re.M)[1])
            definition = migration.Scene(path).body(11400000)
            for field in ['Front', 'Back']:
                expected_sprites.add((definition[field]['guid'], definition[field]['fileID']))
            for field in ['EvolutionFront', 'EvolutionBack']:
                expected_sprites.update((entry['guid'], entry['fileID']) for entry in definition[field])
        self.assertEqual(len(expected_monsters), 50)
        self.assertEqual({entry['guid'] for entry in screen['_monsters']}, expected_monsters)
        actual_sprites = {(entry['guid'], entry['fileID']) for entry in stage['_sprites']}
        self.assertEqual(actual_sprites, expected_sprites)
        canonical_art = ROOT / 'Assets/_Aevareth_Monster_Realm/Art/Monsters'
        sprite_metadata = {re.search(r'^guid: ([0-9a-f]{32})$', path.read_text(), re.M)[1]: path
                           for path in canonical_art.rglob('*.png.meta')}
        for sprite_guid, _ in expected_sprites:
            self.assertIn(sprite_guid, sprite_metadata)
            self.assertTrue(Path(str(sprite_metadata[sprite_guid])[:-5]).is_file(), sprite_guid)
        self.assertEqual(len(stage['_visibleRects']), len(stage['_sprites']))
        for name in ['Enemy Front Art', 'Player Back Art']:
            sprite = scene.body(scene.component(scene.go(name), 'm_Sprite'))['m_Sprite']
            self.assertIn((sprite['guid'], sprite['fileID']), actual_sprites)
        background = scene.body(stage['_stageBackground']['fileID'])
        self.assertFalse(background['m_Enabled'])
        self.assertTrue(background['m_Sprite']['guid'])
        self.assertEqual(background['m_Color']['a'], 1)
        painting = scene.body(screen['_background']['fileID'])
        self.assertTrue(painting['m_Enabled'])
        self.assertEqual(painting['m_Sprite']['guid'], background['m_Sprite']['guid'])



if __name__=='__main__': unittest.main()
