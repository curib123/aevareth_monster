using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalWorldContentTests
    {
        [TestCaseSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))]
        public void SavedWorldRetainsItsRosterBossAndFormerRefugeCheckpoint(string worldId)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worldId + ".asset");
            Assert.That(map, Is.Not.Null, worldId);
            Assert.That(map.EncounterPool.Length, Is.EqualTo(5), worldId);
            Assert.That(map.EncounterPool.Select(monster => monster.Id).Distinct().Count(), Is.EqualTo(5), worldId);
            Assert.That(map.EncounterPool.All(monster => !monster.IsRemovedFromRoster && monster.Element == map.Element), Is.True, worldId);
            var boss = map.Nodes.Single(node => node.Id == map.CampaignGuardianNodeId);
            Assert.That(boss.Trigger, Is.EqualTo(NodeTrigger.Boss), worldId);
            Assert.That(map.EncounterPool, Does.Contain(boss.TrainerMonster), worldId);
            Assert.That(boss.TrainerMonster.GetEvolutionStage(boss.Level), Is.InRange(1, MonsterGrowth.MaxEvolutionStage), worldId);
            var refuge = map.Nodes.Single(node => node.IsRetired);
            Assert.That(refuge.Id, Does.StartWith("secret-"), worldId);
            Assert.That(refuge.Trigger, Is.EqualTo(NodeTrigger.None), worldId);
            Assert.That(refuge.WildPool, Is.Empty, worldId);
        }
    }
}
