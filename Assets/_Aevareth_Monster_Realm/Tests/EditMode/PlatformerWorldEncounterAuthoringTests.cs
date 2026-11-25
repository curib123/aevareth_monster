using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldEncounterAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("tideglass-coast", "abysswarden", "selendra", "tideclaw")]
        [TestCase("emberfall-peaks", "emberwarden", "fengyra", "pyrekit")]
        [TestCase("zephyr-heights", "galewarden", "garuvia", "zephmoth")]
        [TestCase("stormforge-reach", "stormwarden", "raijun", "voltalet")]
        [TestCase("frostveil-expanse", "glacierwarden", "skadyr", "snowlet")]
        [TestCase("dawnspire-sanctuary", "dawnwarden", "simuriel", "prismwyr")]
        [TestCase("umbral-hollow", "duskwarden", "sphyris", "vesperbat")]
        [TestCase("venomfen-marsh", "thornwarden", "naginara", "venslug")]
        [TestCase("astral-reverie", "mindwarden", "quetzelle", "somni")]
        public void MapUpgradeRestoresCommonBossAndOnlyAddsRetainedLegendaries(string worldId, string guardianId, string legendaryId, string oldGuardianId)
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset"));
            try
            {
                string secretId = PlatformerWorldEncounterAuthoring.SecretLocationId(worldId);
                map.Nodes = map.Nodes.Where(node => node.Id != secretId).ToArray();
                var boss = map.Nodes.Single(node => node.Id == "guardian");
                var original = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + oldGuardianId + ".asset");
                var retired = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + guardianId + ".asset");
                boss.TrainerMonster = retired;
                string before = EditorJsonUtility.ToJson(map);
                int count = map.Nodes.Length;
                string postgame = JsonUtility.ToJson(map.Nodes.Single(node => node.Id == "adv-legendary"));
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.True);
                Assert.That(boss.TrainerMonster, Is.SameAs(original));
                Assert.That(boss.TrainerMonster.Type, Is.EqualTo(MonsterType.Common));
                bool retainedLegendary = legendaryId == "selendra" || legendaryId == "sphyris";
                Assert.That(map.Nodes.Length, Is.EqualTo(count + (retainedLegendary ? 1 : 0)));
                var hidden = map.Nodes.SingleOrDefault(node => node.Id == secretId);
                if (retainedLegendary)
                {
                    Assert.That(hidden.WildPool.Single().Id, Is.EqualTo(legendaryId));
                    Assert.That(hidden.WildPool[0].Type, Is.EqualTo(MonsterType.Legendary));
                    Assert.That(hidden.Level, Is.EqualTo(1));
                    Assert.That(hidden.HideUntilUnlocked && hidden.Legendary && hidden.AllowReplay, Is.True);
                    Assert.That(hidden.IsStory, Is.False);
                    Assert.That(hidden.PrerequisiteNodeIds, Is.EqualTo(new[] { "wild-ruins" }));
                }
                else Assert.That(hidden, Is.Null, "Removed Legendary encounters must not be reintroduced.");
                Assert.That(JsonUtility.ToJson(map.Nodes.Single(node => node.Id == "adv-legendary")), Is.EqualTo(postgame), "Existing postgame investigations retain their species, flags and rewards.");
                string upgraded = EditorJsonUtility.ToJson(map);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.False);
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(upgraded));
                map.Nodes = map.Nodes.Where(node => node != hidden).ToArray(); boss.TrainerMonster = retired;
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before), "Every existing node and map field is retained.");
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void RetiredSecretKeepsItsNodeAndAuthoredFieldsWithoutAnEncounter()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/emberfall-peaks.asset"));
            try
            {
                var secret = map.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id));
                var legendary = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/fengyra.asset");
                secret.Trigger = NodeTrigger.Wild; secret.Legendary = true; secret.WildPool = new[] { legendary };
                string before = JsonUtility.ToJson(secret);
                int count = map.Nodes.Length;
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.True);
                Assert.That(map.Nodes.Length, Is.EqualTo(count));
                Assert.That(map.Nodes.Single(node => node.Id == secret.Id), Is.SameAs(secret));
                Assert.That(secret.Trigger, Is.EqualTo(NodeTrigger.None));
                Assert.That(secret.WildPool, Is.Empty);
                Assert.That(secret.Legendary, Is.False);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.False);
                secret.Trigger = NodeTrigger.Wild; secret.Legendary = true; secret.WildPool = new[] { legendary };
                Assert.That(JsonUtility.ToJson(secret), Is.EqualTo(before), "Checkpoint identity, location and other authored fields are preserved.");
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void DisabledPoseidonSecretIsRestoredWithoutChangingOtherAuthoredFields()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            try
            {
                var secret = map.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id));
                secret.Trigger = NodeTrigger.None; secret.Legendary = false; secret.WildPool = Array.Empty<MonsterDefinition>();
                string before = JsonUtility.ToJson(secret);
                int count = map.Nodes.Length;
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.True);
                Assert.That(map.Nodes.Length, Is.EqualTo(count));
                Assert.That(map.Nodes.Single(node => node.Id == secret.Id), Is.SameAs(secret));
                Assert.That(secret.Trigger, Is.EqualTo(NodeTrigger.Wild));
                Assert.That(secret.WildPool.Single().Id, Is.EqualTo("selendra"));
                Assert.That(secret.Legendary, Is.True);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.False);
                secret.Trigger = NodeTrigger.None; secret.Legendary = false; secret.WildPool = Array.Empty<MonsterDefinition>();
                Assert.That(JsonUtility.ToJson(secret), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void BrokenGuardianStoryGateIsRejectedBeforeEitherMapChange()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            try
            {
                map.Nodes.Single(node => node.Id == "guardian").RequiredStoryFlag = string.Empty;
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void VerdantCannotBeMutatedBySuccessorAuthoring()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset"));
            try
            {
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
                Assert.That(PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id), Is.EqualTo("secret-kodorei-canopy"));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void SecretRequiresExplorationMilestoneAndStartsCanonicalLegendaryAtLevelOne()
        {
            var selected = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/umbral-hollow.asset"));
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                PlatformerWorldEncounterAuthoring.ConfigureMap(selected);
                var hidden = selected.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(selected.Id));
                var milestone = new MapNodeDefinition { Id = "wild-ruins", Trigger = NodeTrigger.None };
                map.Id = "secret-test"; map.Nodes = new[] { milestone, hidden };
                var world = new WorldSession(); world.SelectMap(map);
                Assert.That(world.CanReachPlatformerLocation(map, hidden, out _), Is.False);
                Assert.That(world.CompleteNode(map, milestone), Is.True);
                Assert.That(world.CanReachPlatformerLocation(map, hidden, out _), Is.True);
                Assert.That(world.TryBeginPlatformerTravel(map, hidden.Id), Is.True);
                Assert.That(world.ArriveAtNode(), Is.True);
                Assert.That(world.VisitNode(map, hidden.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(world.Encounter.Enemy.Id, Is.EqualTo("sphyris"));
                Assert.That(world.Encounter.Level, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(selected); Object.DestroyImmediate(map); }
        }

        [Test]
        public void CourseUpgradePreservesClearedStorySockets()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/TideglassPlaceholder.prefab"));
            try
            {
                PlatformerWorldEncounterAuthoring.ConfigureMap(map);
                string before = EditorJsonUtility.ToJson(course);
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                string hiddenId = PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id);
                Assert.That(points.Any(point => point.Matches(map.Id, "guardian") || point.Matches(map.Id, hiddenId)), Is.False);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureCourse(course, map, -800f, 0f));
                Assert.That(course.GetComponentsInChildren<PlatformerStoryPoint>(true), Is.EqualTo(points));
                Assert.That(EditorJsonUtility.ToJson(course), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(course); Object.DestroyImmediate(map); }
        }
    }
}
