using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Aevareth.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantGuardianAuthoringTests
    {
        private MapDefinition _map;
        private MonsterDefinition _guardian;
        private MethodInfo _validate, _assign;

        [SetUp]
        public void SetUp()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var source = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            Assert.That(map, Is.Not.Null); Assert.That(source, Is.Not.Null);
            _map = Object.Instantiate(map); _guardian = Object.Instantiate(source);
            _map.Nodes.Single(node => node.Id == "guardian").TrainerMonster = source;
            _guardian.Id = "oakwarden"; _guardian.Type = MonsterType.AncientGuardian;
            _guardian.AcquisitionMethods = MonsterAcquisitionMethods.GuardianVictory;
            _guardian.LockedEvolutionStage = 3; _guardian.EncounterLevelOverride = 0; _guardian.AcquiredLevelOverride = 1;
            _guardian.EvolutionFront = (Sprite[])source.EvolutionFront.Clone();
            _guardian.EvolutionBack = (Sprite[])source.EvolutionBack.Clone();
            _validate = typeof(VerdantGuardianAuthoring).GetMethod("Validate", BindingFlags.Static | BindingFlags.NonPublic);
            _assign = typeof(VerdantGuardianAuthoring).GetMethod("Assign", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(_validate, Is.Not.Null); Assert.That(_assign, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_map != null) Object.DestroyImmediate(_map);
            if (_guardian != null) Object.DestroyImmediate(_guardian);
        }

        [Test]
        public void SavedVerdantBossUsesTheStageThreeAncientGuardian()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/oakwarden.asset");
            Assert.That(guardian, Is.Not.Null);
            var boss = map.Nodes.Single(node => node.Id == "guardian");
            Assert.That(boss.TrainerMonster, Is.SameAs(guardian));
            Assert.That(boss.Level, Is.EqualTo(12));
            Assert.That(guardian.GetFrontForLevel(boss.Level), Is.SameAs(guardian.EvolutionFront[2]));
            Assert.That(guardian.GetBackForLevel(boss.Level), Is.SameAs(guardian.EvolutionBack[2]));
            Assert.That(guardian.GetFrontForLevel(1), Is.SameAs(guardian.EvolutionFront[2]));
        }

        [Test]
        public void SavedGuardianCourseVisualMatchesTheBossAndSceneBinding()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/verdant-reach.asset");
            var boss = map.Nodes.Single(node => node.Id == "guardian");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/VerdantCourse.prefab");
            var point = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(t => t.Matches(map.Id, boss.Id));
            var renderer = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
            Assert.That(point.RequiresTap, Is.True);
            Assert.That(renderer.sprite, Is.SameAs(boss.TrainerMonster.GetFrontForLevel(boss.Level)));
            Assert.That(AssetDatabase.GetAssetPath(renderer.sprite), Is.EqualTo(root + "Art/Monsters/oakwarden/stage_3/front.png"));
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var presenters = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlatformerStoryPresentation>(true));
                var entries = presenters.SelectMany(p => {
                    var actors = new SerializedObject(p).FindProperty("_actors");
                    return Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i).Copy()).ToArray();
                }).Where(a => a.FindPropertyRelative("WorldId").stringValue == "verdant-reach" &&
                    a.FindPropertyRelative("LocationId").stringValue == "guardian").ToArray();
                Assert.That(entries, Has.Length.EqualTo(1));
                var instance = (GameObject)entries[0].FindPropertyRelative("Visual").objectReferenceValue;
                var trigger = (Collider2D)entries[0].FindPropertyRelative("Trigger").objectReferenceValue;
                Assert.That(instance, Is.Not.Null); Assert.That(trigger, Is.Not.Null);
                var scenePoint = trigger.GetComponent<PlatformerStoryPoint>();
                var sourcePoint = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/VerdantCourse.prefab")
                    .GetComponentsInChildren<PlatformerStoryPoint>(true).Single(value => value.Matches("verdant-reach", "guardian"));
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(scenePoint), Is.SameAs(sourcePoint));
                var sceneRenderer = (SpriteRenderer)new SerializedObject(scenePoint).FindProperty("_tapArtwork").objectReferenceValue;
                Assert.That(sceneRenderer.transform.IsChildOf(instance.transform), Is.True);
                var sourceRenderer = (SpriteRenderer)new SerializedObject(sourcePoint).FindProperty("_tapArtwork").objectReferenceValue;
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(sceneRenderer), Is.SameAs(sourceRenderer));

                var policy = MonsterStageSizing.Load();
                Rect visible = policy.VisibleBounds(sceneRenderer.sprite, new Rect(0, 0, 1, 1));
                Vector2 expected = policy.FitSpriteSize(sceneRenderer.sprite, visible, policy.WorldReferenceSize * policy.MaximumScale, MonsterSizeContext.World);
                Assert.That(sceneRenderer.bounds.size.x, Is.EqualTo(expected.x).Within(.002f));
                Assert.That(sceneRenderer.bounds.size.y, Is.EqualTo(expected.y).Within(.002f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void GuardianVisualAuthoringRejectsUnexpectedHierarchyAndSprite()
        {
            var find = typeof(VerdantGuardianAuthoring).GetMethod("FindGuardianRenderer", BindingFlags.Static | BindingFlags.NonPublic);
            var assign = typeof(VerdantGuardianAuthoring).GetMethod("AssignGuardianVisual", BindingFlags.Static | BindingFlags.NonPublic);
            var course = new GameObject("course");
            try
            {
                Assert.Throws<TargetInvocationException>(() => find.Invoke(null, new object[] { course }));
                var visual = new GameObject("Verdant Guardian Companion"); visual.transform.SetParent(course.transform);
                var renderer = visual.AddComponent<SpriteRenderer>();
                var original = _guardian.EvolutionFront[0]; var desired = _guardian.EvolutionFront[2];
                renderer.sprite = original;
                Assert.That(find.Invoke(null, new object[] { course }), Is.SameAs(renderer));
                Assert.That((bool)assign.Invoke(null, new object[] { renderer, original, desired }), Is.True);
                Assert.That(renderer.sprite, Is.SameAs(desired));
                Assert.That((bool)assign.Invoke(null, new object[] { renderer, original, desired }), Is.False);
                renderer.sprite = _guardian.EvolutionFront[1];
                Assert.Throws<TargetInvocationException>(() => assign.Invoke(null, new object[] { renderer, original, desired }));
                Assert.That(renderer.sprite, Is.SameAs(_guardian.EvolutionFront[1]));
                var duplicate = new GameObject("Verdant Guardian Companion"); duplicate.transform.SetParent(course.transform);
                Assert.Throws<TargetInvocationException>(() => find.Invoke(null, new object[] { course }));
            }
            finally { Object.DestroyImmediate(course); }
        }

        [Test]
        public void GuardianCourseByteGuardChangesOnlyTheExpectedRendererSprite()
        {
            const string old = "  m_Sprite: {fileID: 9207541054723020084, guid: 673be07dcf7860245967cc49aafac7d5, type: 3}";
            const string desired = "  m_Sprite: {fileID: 21300000, guid: fe5fe4e114887a34b9b09c449c144483, type: 3}";
            string original = "--- !u!212 &2535586645031612564\r\nSpriteRenderer:\r\n" + old + "\r\n  m_Enabled: 1\r\n" +
                "--- !u!212 &42\r\nSpriteRenderer:\r\n" + old + "\r\n";
            var method = typeof(VerdantGuardianAuthoring).GetMethod("ExpectedCourseVisual", BindingFlags.Static | BindingFlags.NonPublic);
            var result = (byte[])method.Invoke(null, new object[] { System.Text.Encoding.UTF8.GetBytes(original),
                "fe5fe4e114887a34b9b09c449c144483", 21300000L });
            Assert.That(System.Text.Encoding.UTF8.GetString(result), Is.EqualTo(original.Remove(original.IndexOf(old, StringComparison.Ordinal), old.Length)
                .Insert(original.IndexOf(old, StringComparison.Ordinal), desired)));
            var error = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, new object[] {
                System.Text.Encoding.UTF8.GetBytes(original.Replace(old, desired)), "fe5fe4e114887a34b9b09c449c144483", 21300000L }));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GuardianReplacementKeepsTheAuthoredLevelStoryAndAllOtherMapSettings()
        {
            string before = EditorJsonUtility.ToJson(_map);
            var original = _map.Nodes.Single(node => node.Id == "guardian");
            var previousMonster = original.TrainerMonster; int level = original.Level;
            Assert.That(level, Is.EqualTo(12));
            var node = (MapNodeDefinition)_validate.Invoke(null, new object[] { _map, _guardian });
            Assert.That((bool)_assign.Invoke(null, new object[] { _map, node, _guardian }), Is.True);
            var updated = _map.Nodes.Single(item => item.Id == "guardian");
            Assert.That(updated.TrainerMonster, Is.SameAs(_guardian)); Assert.That(updated.Level, Is.EqualTo(level));
            Assert.That(updated.Trigger, Is.EqualTo(NodeTrigger.Boss));
            Assert.That(_guardian.GetFrontForLevel(level), Is.SameAs(_guardian.EvolutionFront[2]));
            Assert.That(_guardian.GetBackForLevel(level), Is.SameAs(_guardian.EvolutionBack[2]));
            Assert.That((bool)_assign.Invoke(null, new object[] { _map, updated, _guardian }), Is.False, "Reauthoring is idempotent.");
            updated.TrainerMonster = previousMonster;
            Assert.That(EditorJsonUtility.ToJson(_map), Is.EqualTo(before), "No other map or storyline settings are modified.");
        }

        [Test]
        public void IncompleteGuardianAndMissingStoryGateAreRejectedBeforeAnyMapWrite()
        {
            string before = EditorJsonUtility.ToJson(_map);
            _guardian.EvolutionBack[2] = null;
            var failure = Assert.Throws<TargetInvocationException>(() => _validate.Invoke(null, new object[] { _map, _guardian }));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(EditorJsonUtility.ToJson(_map), Is.EqualTo(before));

            _guardian.EvolutionBack[2] = _guardian.EvolutionBack[0];
            _map.Nodes.Single(node => node.Id == "guardian").RequiredStoryFlag = string.Empty;
            failure = Assert.Throws<TargetInvocationException>(() => _validate.Invoke(null, new object[] { _map, _guardian }));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
        }
    }
}
