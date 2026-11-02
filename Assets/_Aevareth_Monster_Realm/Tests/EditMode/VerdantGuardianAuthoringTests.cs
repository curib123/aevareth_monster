using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
            _guardian.Id = "oakwarden"; _guardian.Type = MonsterType.AncientGuardian;
            _guardian.AcquisitionMethods = MonsterAcquisitionMethods.GuardianVictory;
            _guardian.LockedEvolutionStage = 5; _guardian.EncounterLevelOverride = 0; _guardian.AcquiredLevelOverride = 1;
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
            Assert.That(_guardian.GetFrontForLevel(level), Is.SameAs(_guardian.EvolutionFront[4]));
            Assert.That(_guardian.GetBackForLevel(level), Is.SameAs(_guardian.EvolutionBack[4]));
            Assert.That((bool)_assign.Invoke(null, new object[] { _map, updated, _guardian }), Is.False, "Reauthoring is idempotent.");
            updated.TrainerMonster = previousMonster;
            Assert.That(EditorJsonUtility.ToJson(_map), Is.EqualTo(before), "No other map or storyline settings are modified.");
        }

        [Test]
        public void IncompleteGuardianAndMissingStoryGateAreRejectedBeforeAnyMapWrite()
        {
            string before = EditorJsonUtility.ToJson(_map);
            _guardian.EvolutionBack[4] = null;
            var failure = Assert.Throws<TargetInvocationException>(() => _validate.Invoke(null, new object[] { _map, _guardian }));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(EditorJsonUtility.ToJson(_map), Is.EqualTo(before));

            _guardian.EvolutionBack[4] = _guardian.EvolutionBack[0];
            _map.Nodes.Single(node => node.Id == "guardian").RequiredStoryFlag = string.Empty;
            failure = Assert.Throws<TargetInvocationException>(() => _validate.Invoke(null, new object[] { _map, _guardian }));
            Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
        }
    }
}
