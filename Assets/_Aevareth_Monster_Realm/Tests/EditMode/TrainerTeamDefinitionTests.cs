using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class TrainerTeamDefinitionTests
    {
        private readonly List<MonsterDefinition> _created = new List<MonsterDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (var monster in _created) Object.DestroyImmediate(monster);
            _created.Clear();
        }

        [Test]
        public void LegacyTrainerUsesItsExistingMonsterAndClampedLevel()
        {
            var monster = Monster("legacy");
            var node = new MapNodeDefinition { TrainerMonster = monster, Level = 105, TrainerTeam = null };
            Assert.That(node.TryGetTrainerTeam(out var team, out var error), Is.True, error);
            Assert.That(team, Has.Length.EqualTo(1));
            Assert.That(team[0].Monster, Is.SameAs(monster));
            Assert.That(team[0].Level, Is.EqualTo(MonsterGrowth.MaxLevel));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void AuthoredTeamPreservesOrderAndMemberLevels(int count)
        {
            var members = Enumerable.Range(1, count).Select(i => new TrainerTeamMember
                { Monster = Monster("trainer-" + i), Level = i * 5 }).ToArray();
            var node = new MapNodeDefinition { TrainerTeam = members, TrainerMonster = Monster("legacy") };
            Assert.That(node.TryGetTrainerTeam(out var team, out var error), Is.True, error);
            Assert.That(team.Select(entry => entry.Monster), Is.EqualTo(members.Select(entry => entry.Monster)));
            Assert.That(team.Select(entry => entry.Level), Is.EqualTo(members.Select(entry => entry.Level)));
            team[0].Level = 99;
            Assert.That(members[0].Level, Is.EqualTo(5), "A battle must not mutate authored trainer data.");
        }

        [Test]
        public void InvalidAuthoredTeamsFailClosedInsteadOfFallingBack()
        {
            var valid = Monster("valid");
            var node = new MapNodeDefinition { TrainerMonster = valid, Level = 4 };
            node.TrainerTeam = Enumerable.Range(0, 5).Select(_ => new TrainerTeamMember { Monster = valid, Level = 1 }).ToArray();
            Assert.That(node.TryGetTrainerTeam(out var team, out var error), Is.False);
            Assert.That(team, Is.Empty); Assert.That(error, Is.Not.Empty);
            foreach (var invalid in new[] { null, new TrainerTeamMember(),
                new TrainerTeamMember { Monster = valid, Level = 0 },
                new TrainerTeamMember { Monster = valid, Level = MonsterGrowth.MaxLevel + 1 } })
            {
                node.TrainerTeam = new[] { invalid };
                Assert.That(node.TryGetTrainerTeam(out team, out error), Is.False);
                Assert.That(team, Is.Empty); Assert.That(error, Is.Not.Empty);
            }
            valid.Id = "invalid\nidentifier";
            node.TrainerTeam = new[] { new TrainerTeamMember { Monster = valid, Level = 1 } };
            Assert.That(node.TryGetTrainerTeam(out team, out error), Is.False);
        }

        [Test]
        public void ExistingTrainerAndGuardianAssetsRetainTheirOriginalLead()
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps";
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { folder })
                .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
            Assert.That(maps, Is.Not.Empty);
            foreach (var map in maps)
            foreach (var node in map.Nodes.Where(n => n.Trigger == NodeTrigger.Trainer || n.Trigger == NodeTrigger.Boss))
            {
                Assert.That(node.TryGetTrainerTeam(out var team, out var error), Is.True, map.Id + "/" + node.Id + ": " + error);
                Assert.That(team.Length, Is.InRange(1,4), map.Id + "/" + node.Id);
                Assert.That(team[0].Monster, Is.SameAs(node.TrainerMonster));
                Assert.That(team[0].Level, Is.EqualTo(MonsterGrowth.ClampLevel(node.Level)));
            }
        }

        [Test]
        public void VerdantTrainerTeamsFollowExistingRouteAndKeepOriginalLeads()
        {
            var map=AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(map,Is.Not.Null);
            AssertTrainer(map,"sparring",new[]{"barkskip"},new[]{5});
            AssertTrainer(map,"sentinel",new[]{"tuskroot","barkskip"},new[]{10,8});
            AssertTrainer(map,"rival",new[]{"bramblekin","barkskip","leafkit"},new[]{8,4,4});
            AssertTrainer(map,"root-warden",new[]{"mosshellet","bramblekin","tuskroot","barkskip"},new[]{18,6,6,6});
            Assert.That(map.Nodes.Single(n=>n.Id=="rival").PrerequisiteNodeIds,Does.Contain("sentinel"));
        }

        private static void AssertTrainer(MapDefinition map,string nodeId,string[] ids,int[] levels)
        {
            var node=map.Nodes.Single(n=>n.Id==nodeId);
            Assert.That(node.TryGetTrainerTeam(out var team,out var error),Is.True,error);
            Assert.That(team.Select(m=>m.Monster.Id),Is.EqualTo(ids),nodeId);
            Assert.That(team.Select(m=>m.Level),Is.EqualTo(levels),nodeId);
            Assert.That(team[0].Monster,Is.SameAs(node.TrainerMonster));
            Assert.That(team[0].Level,Is.EqualTo(node.Level));
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = id;
            _created.Add(monster);
            return monster;
        }
    }
}
