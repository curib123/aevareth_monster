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

        [Test]
        public void AllWorldTrainerTeamsAdvanceFromSingleBeginnersToFourMemberVeterans()
        {
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps";
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { folder })
                .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
            Assert.That(maps, Has.Length.EqualTo(10));
            var sizes = new HashSet<int>();
            int trainers = 0;
            foreach (var map in maps)
            foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer))
            {
                Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.True, error);
                string context = map.Id + "/" + node.Id;
                int count = node.Level <= 5 ? 1 : node.Level <= 24 ? 2 : node.Level <= 59 ? 3 : 4;
                // Retain the earlier individually balanced route teams.
                bool original = map.Id == "verdant-reach" && new[] { "sentinel", "rival", "root-warden" }.Contains(node.Id);
                if (!original) Assert.That(team, Has.Length.EqualTo(count), context);
                Assert.That(team.Select(member => member.Monster.Id).Distinct().Count(), Is.EqualTo(team.Length), context);
                Assert.That(team[0].Monster, Is.SameAs(node.TrainerMonster), context);
                Assert.That(team[0].Level, Is.EqualTo(node.Level), context);
                foreach (var reserve in team.Skip(1))
                {
                    Assert.That(reserve.Monster.IsRetired, Is.False, context);
                    Assert.That(map.EncounterPool, Does.Contain(reserve.Monster), context);
                    Assert.That(reserve.Monster.Element, Is.EqualTo(map.Element), context);
                    Assert.That(reserve.Level, Is.InRange(1, node.Level), context);
                    if (!original)
                    {
                        int percent = count == 2 ? 75 : count == 3 ? 65 : 60;
                        Assert.That(reserve.Level, Is.EqualTo(System.Math.Max(1, node.Level * percent / 100)), context);
                    }
                }
                sizes.Add(team.Length); trainers++;
            }
            Assert.That(trainers, Is.EqualTo(124));
            Assert.That(sizes, Is.EquivalentTo(new[] { 1, 2, 3, 4 }));
        }

        [TestCase("verdant-reach")] [TestCase("tideglass-coast")] [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")] [TestCase("stormforge-reach")] [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")] [TestCase("umbral-hollow")] [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void CampaignAuthoringChangesOnlyMissingTrainerTeamsAndPreservesDesignerOverrides(string worldId)
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worldId + ".asset"));
            try
            {
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer))
                    node.TrainerTeam = System.Array.Empty<TrainerTeamMember>();
                var custom = map.Nodes.Single(node => node.Id == "adv-elite");
                custom.TrainerTeam = new[] { new TrainerTeamMember { Monster = custom.TrainerMonster, Level = custom.Level } };
                var originalTeams = map.Nodes.Select(node => node.TrainerTeam).ToArray();
                string before = EditorJsonUtility.ToJson(map);
                Assert.That(Aevareth.Editor.VerdantTrainerTeamAuthoring.ConfigureCampaignMap(map), Is.GreaterThan(0));
                Assert.That(custom.TrainerTeam, Is.SameAs(originalTeams[System.Array.IndexOf(map.Nodes, custom)]),
                    "An explicitly authored single-member team remains a designer override.");
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer))
                {
                    Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.True, error);
                    Assert.That(team, Has.Length.InRange(1, 4));
                    Assert.That(team[0].Monster, Is.SameAs(node.TrainerMonster));
                    Assert.That(team[0].Level, Is.EqualTo(node.Level));
                }
                string authored = EditorJsonUtility.ToJson(map);
                Assert.That(Aevareth.Editor.VerdantTrainerTeamAuthoring.ConfigureCampaignMap(map), Is.Zero);
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(authored), "Repeat authoring must make no changes.");
                for (int index = 0; index < map.Nodes.Length; index++) map.Nodes[index].TrainerTeam = originalTeams[index];
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before),
                    "Node identifiers, leads, levels, rewards, story gates, map fields and guardian encounters must remain unchanged.");
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void InsufficientCommonReservesRejectsTheWholeMapBeforeChangingAnyTeam()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset"));
            try
            {
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer))
                    node.TrainerTeam = System.Array.Empty<TrainerTeamMember>();
                var rare = Monster("rare-reserve"); rare.IsRetired = true;
                var legendary = Monster("legendary-reserve"); legendary.IsRetired = true; legendary.AcquisitionMethods = MonsterAcquisitionMethods.SecretEncounter;
                var guardian = Monster("guardian-reserve"); guardian.IsRetired = true; guardian.AcquisitionMethods = MonsterAcquisitionMethods.GuardianVictory;
                map.EncounterPool = new[] { map.EncounterPool[0], rare, legendary, guardian };
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<System.InvalidOperationException>(() => Aevareth.Editor.VerdantTrainerTeamAuthoring.ConfigureCampaignMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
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
