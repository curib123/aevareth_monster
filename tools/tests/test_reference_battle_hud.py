"""Checks the shipped scene and real resources without claiming Unity execution."""
import contextlib
import copy
import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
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

    def test_four_cards_share_one_row_with_equal_sizes_and_clear_gaps(self):
        scene = self.scene
        rects = [scene.body(scene.rect(scene.go('BattleMoveButton' + str(i)))) for i in range(4)]
        self.assertEqual(len({r['m_AnchoredPosition']['y'] for r in rects}), 1)
        self.assertEqual(len({tuple(r['m_SizeDelta'].values()) for r in rects}), 1)
        for left, right in zip(rects, rects[1:]):
            self.assertLess(left['m_AnchoredPosition']['x'] + left['m_SizeDelta']['x'] / 2,
                            right['m_AnchoredPosition']['x'] - right['m_SizeDelta']['x'] / 2)
        self.assertFalse(scene.body(scene.component(scene.go('Battle Skill Panel'), 'm_Sprite'))['m_Enabled'])

    def test_old_containers_and_settings_are_not_visible(self):
        for name in ['Enemy Status Panel','Player Status Panel','Battle Control Shade','BattleSoundButton',
                     'BattleMotionButton','Battle Atmosphere','BattleLocation','EncounterType','Battle Message Panel','BattleMessage']:
            self.assertFalse(self.scene.body(self.scene.go(name))['m_IsActive'], name)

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

    def test_all_original_game_objects_and_gameplay_bindings_survive(self):
        self.assertTrue(set(self.contract['originalObjectIds']).issubset(self.scene.blocks))
        self.assertGreaterEqual(len(self.contract['protectedComponents']),8)
        for identity,expected in self.contract['protectedComponents'].items():
            actual=hashlib.sha256(json.dumps(self.scene.blocks[int(identity)],sort_keys=True).encode()).hexdigest()
            self.assertEqual(actual,expected,identity)

    def test_arena_monster_and_combat_sources_are_unchanged(self):
        for relative,expected in self.contract['protectedFiles'].items():
            self.assertEqual(hashlib.sha256((ROOT/relative).read_bytes()).hexdigest(),expected,relative)



if __name__=='__main__': unittest.main()
