"""The retired Python authoring entry point must never rewrite a Unity scene."""
import contextlib
import copy
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

import yaml

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/battle-ui'))
import apply_reference_scene as migration


class ReferenceSceneGuardTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.scene = migration.Scene()

    def fixture(self, mutate=None):
        scene = copy.deepcopy(self.scene)
        if mutate:
            mutate(scene)
        return scene.header + ''.join(
            f'--- !u!{scene.types[identity]} &{identity}\n' +
            yaml.safe_dump(scene.blocks[identity], sort_keys=False, allow_unicode=True)
            for identity in scene.order)

    def assert_rejected_without_writes(self, content):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / 'Battle.unity'
            path.write_text(content, encoding='utf-8')
            before = path.read_bytes(), path.stat().st_mtime_ns
            error = None
            with patch.object(migration, 'SCENE', path), contextlib.redirect_stdout(io.StringIO()):
                try:
                    migration.main()
                except Exception as caught:
                    error = caught
            self.assertIsInstance(error, ValueError, 'Unsupported scenes need an explicit validation error')
            self.assertRegex(str(error), r'Unsupported Battle scene.*isolated.*builder')
            self.assertEqual(before, (path.read_bytes(), path.stat().st_mtime_ns))

    def test_supported_current_scene_is_an_explicit_no_op_on_every_run(self):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / 'Battle.unity'
            path.write_bytes(migration.SCENE.read_bytes())
            before = path.read_bytes(), path.stat().st_mtime_ns
            output = io.StringIO()
            with patch.object(migration, 'SCENE', path), contextlib.redirect_stdout(output):
                migration.main()
                migration.main()
            self.assertEqual(before, (path.read_bytes(), path.stat().st_mtime_ns))
            self.assertEqual(output.getvalue().count('already-current'), 2)

    def test_rejects_the_retired_single_row_layout_without_writing(self):
        def mutate(scene):
            for index in range(4):
                rect = scene.body(scene.rect(scene.go(f'BattleMoveButton{index}')))
                rect['m_AnchoredPosition'] = {'x': 116 + 250 * index, 'y': 116}
                rect['m_SizeDelta'] = {'x': 232, 'y': 232}
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_overlapping_cards_without_writing(self):
        def mutate(scene):
            scene.body(scene.rect(scene.go('BattleMoveButton1')))['m_AnchoredPosition']['x'] = 241.5
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_duplicate_skill_slot_bindings_without_writing(self):
        def mutate(scene):
            panel = scene.body(scene.component(scene.go('Battle Skill Panel'), '_moveButtons'))
            panel['_moveButtons'][3] = panel['_moveButtons'][0].copy()
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_mismatched_runtime_script_identity_without_writing(self):
        def mutate(scene):
            owner = scene.body(scene.class_component('Aevareth.UI.BattleScreen'))
            owner['m_Script']['guid'] = '0' * 32
        self.assert_rejected_without_writes(self.fixture(mutate))

    def assert_disabled_behavior_rejected(self, class_name):
        def mutate(scene):
            for identity in scene.order:
                behavior = scene.body(identity)
                if behavior.get('m_EditorClassIdentifier', '').split('::')[-1] == class_name:
                    behavior['m_Enabled'] = 0
                    return
            self.fail(f'No real scene component for {class_name}')
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_disabled_battle_authority_without_writing(self):
        self.assert_disabled_behavior_rejected('Aevareth.UI.BattleScreen')

    def test_rejects_disabled_equipped_skill_input_without_writing(self):
        self.assert_disabled_behavior_rejected('Aevareth.UI.BattleSkillPanel')

    def test_rejects_disabled_stage_layout_without_writing(self):
        self.assert_disabled_behavior_rejected('Aevareth.UI.BattleStageLayout')

    def test_rejects_disabled_normal_battle_presenters_without_writing(self):
        for class_name in ['Aevareth.UI.GildedBattleView', 'Aevareth.UI.BattleItemView',
                           'Aevareth.UI.BattleSkillCardView', 'Aevareth.UI.SkillCardPanel',
                           'Aevareth.UI.SkillArtworkView']:
            with self.subTest(behavior=class_name):
                self.assert_disabled_behavior_rejected(class_name)

    def test_rejects_inactive_essential_behavior_hosts_without_writing(self):
        for class_name in ['Aevareth.UI.BattleScreen', 'Aevareth.UI.BattleSkillPanel',
                           'Aevareth.UI.BattleStageLayout']:
            with self.subTest(behavior=class_name):
                def mutate(scene):
                    behavior = scene.body(scene.class_component(class_name))
                    scene.body(behavior['m_GameObject']['fileID'])['m_IsActive'] = 0
                self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_missing_battle_authority_host_without_writing(self):
        def mutate(scene):
            behavior = scene.body(scene.class_component('Aevareth.UI.BattleScreen'))
            behavior['m_GameObject'] = {'fileID': 0}
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_hidden_live_feedback_without_writing(self):
        def mutate(scene):
            scene.body(scene.go('BattleMessage'))['m_IsActive'] = 0
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_missing_stage_art_binding_without_writing(self):
        def mutate(scene):
            stage = scene.body(scene.component(scene.go('Battle Canvas'), '_stageBackground'))
            stage['_stageBackground'] = {'fileID': 0}
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_inactive_pointer_input_without_writing(self):
        def mutate(scene):
            target = scene.body(scene.component(scene.go('BattleItemsButton'), 'm_OnClick'))['m_TargetGraphic']['fileID']
            scene.body(target)['m_RaycastTarget'] = 0
        self.assert_rejected_without_writes(self.fixture(mutate))

    def test_rejects_unknown_scene_before_any_write(self):
        self.assert_rejected_without_writes('%YAML 1.1\n--- !u!1 &1\nGameObject:\n  m_Name: Unrelated\n')

    def test_rejects_duplicate_unity_document_ids_before_any_write(self):
        self.assert_rejected_without_writes(self.fixture() + '--- !u!1 &1\nGameObject:\n  m_Name: Duplicate\n')


if __name__ == '__main__':
    unittest.main()
