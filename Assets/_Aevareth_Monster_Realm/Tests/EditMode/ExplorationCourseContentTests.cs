using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationCourseContentTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds.Where(id =>
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD")) || Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") == id);

        [TestCaseSource(nameof(Worlds))]
        public void SavedWorldUsesItsRegionalRewardTableAndAllNativeWildFamilies(string id)
        {
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == id);
            var active = map.Nodes.Where(node => !node.IsRetired && (node.StandaloneGameplay || node.StandaloneWildEncounter)).ToArray();
            var treasures = active.Where(node => node.Trigger == NodeTrigger.Treasure).ToArray();
            Assert.That(treasures, Is.Not.Empty, id);
            var catalog = CommerceCatalog.Load();
            var regionalRewards = AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(Root + "Data/Adventure/Treasure/" + id + "-treasure.asset");
            Assert.That(regionalRewards, Is.Not.Null, id);
            foreach (var node in treasures)
            {
                string context = id + "/" + node.Id;
                Assert.That(node.AllowReplay, Is.False, context);
                Assert.That(node.RandomTreasureRewards, Is.SameAs(regionalRewards), context);
                Assert.That(node.HasValidTreasureRewards(catalog), Is.True, context);
            }

            var native = new HashSet<MonsterDefinition>(map.EncounterPool);
            var present = new HashSet<MonsterDefinition>();
            foreach (var node in active.Where(node => node.Trigger == NodeTrigger.Wild && !node.RequiresCapture))
            {
                var pool = node.WildPool != null && node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool;
                var candidates = node.FixedMonster != null ? new[] { node.FixedMonster } : pool;
                present.UnionWith(candidates);
                foreach (var monster in pool.Concat(candidates).Distinct())
                {
                    string context = id + "/" + node.Id;
                    Assert.That(monster, Is.Not.Null, context);
                    Assert.That(native.Contains(monster), Is.True, context + "/" + monster.Id);
                    Assert.That(monster.Kind, Is.EqualTo(MonsterKind.Wild), context + "/" + monster.Id);
                    Assert.That(monster.Element, Is.EqualTo(map.Element), context + "/" + monster.Id);
                    Assert.That(monster.IsRetired || monster.IsRemovedFromRoster, Is.False, context + "/" + monster.Id);
                }
            }
            Assert.That(present, Is.EquivalentTo(map.EncounterPool), id + " has a live site for every native Wild family.");
        }

        [TestCaseSource(nameof(Worlds))]
        public void RetiredRefugeRetainsItsSavedMapLocation(string id)
        {
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == id);
            var retired = map.Nodes.Single(node => node.IsRetired);
            Assert.That(retired.Id, Does.StartWith("secret-"));
            Assert.That(retired.Trigger, Is.EqualTo(NodeTrigger.None));
            Assert.That(retired.WildPool, Is.Empty);
            Assert.That(new WorldSession().HasNodeEvent(map, retired), Is.False);
        }
    }
}
