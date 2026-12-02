using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Real Verdant data regression: reaching a far-away trigger is not equivalent
    /// to earning its prerequisites. Guides may suggest paths but never advance saves.
    /// </summary>
    public sealed class PlatformerStoryOrderGuardTests
    {

        [Test]
        public void NavigationIsReadOnlyAndCannotUnlockFarStoryMilestones()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(map, Is.Not.Null);
            var session = new WorldSession();
            int coinsBefore = session.Progress.Coins;
            string currentBefore = session.Progress.GetCurrentNodeId(map.Id);
            var next = ExplorationGuidance.NextStep(session, map);
            var destination = ExplorationGuidance.Destination(session, map);
            Assert.That(session.Progress.Coins, Is.EqualTo(coinsBefore));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(currentBefore));
            Assert.That(session.Progress.HasCompleted(map.Id, "guardian"), Is.False);
            Assert.That(session.Progress.HasCompleted(map.Id, "sentinel"), Is.False);
        }

        [Test]
        public void BossObjectiveGuidesToTheGuardianNotItsRetiredShrinePrerequisite()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            string path = Path.Combine(Path.GetTempPath(), "aevareth-boss-guidance-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var session = new WorldSession(path);
                session.SelectMap(map);
                var record = typeof(WorldProgress).GetMethod("RecordGameplayObjective", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (string id in new[] { "trail-guide", "verdant-hunt" }) record.Invoke(session.Progress, new object[] { map.Id, id });
                Assert.That(session.GetQuestObjective(), Is.EqualTo("Defeat the world boss."));
                Assert.That(map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId).PrerequisiteNodeIds, Is.Not.Empty,
                    "The guardian keeps its legacy prerequisite; guidance must not follow it.");
                Assert.That(ExplorationGuidance.Destination(session, map)?.Id, Is.EqualTo(map.GuardianChallengeNodeId));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
