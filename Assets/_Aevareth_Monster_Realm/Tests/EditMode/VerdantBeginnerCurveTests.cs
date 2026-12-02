using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Exercise the saved guide → first wild → Guardian route, including its battle-earned preparation budget.</summary>
    public sealed class VerdantBeginnerCurveTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private const int Seeds = 12;

        [TestCase("leafkit")] [TestCase("aquafin")] [TestCase("flampio")]
        public void CurrentGameplayRouteAwardsItsBattlePreparationBudgetForEveryStarter(string starterId)
        {
            var catalog = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var starter = catalog.Single(monster => monster.Id == starterId);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Maps/verdant-reach.asset");
            var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "WorldStories/verdant-reach.asset");
            Assert.That(story.GameplayObjectives.Count(objective => objective.Kind == GameplayObjectiveKind.Main), Is.EqualTo(2));
            var firstWild = map.Nodes.Single(node => node.Id == "gameplay-wild-006");
            Assert.That(firstWild.Level, Is.EqualTo(GameBalance.Current.StarterLevel), "The tutorial displays its truthful starting level.");
            var milestone = GameBalance.Current.FirstClearExperienceMilestones.Single(item => item.MapId == map.Id && item.NodeId == firstWild.Id);
            Assert.That(milestone.TargetLevel, Is.EqualTo(GameBalance.Current.GuardianReadyLevel(0)));
            int startingExperience = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-opening-route-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    string path = Path.Combine(directory, seed + ".json");
                    File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"activeMonsterId\":\"" + starterId + "\"," +
                        "\"capturedMonsterIds\":[\"" + starterId + "\"],\"equippedMonsterIds\":[\"" + starterId + "\"]," +
                        "\"monsterExperience\":[{\"monsterId\":\"" + starterId + "\",\"experience\":" + startingExperience + "}]," +
                        "\"equippedSkills\":[{\"monsterId\":\"" + starterId + "\",\"skillIds\":[\"" + starter.SkillProgression[0] + "\",\"\",\"\",\"\"]}]}");
                    var session = new WorldSession(path) { ExplorationContent = false };
                    session.SelectMap(map);
                    Assert.That(NextObjective(session, map), Is.EqualTo("gameplay-guide-001"));
                    Arrive(session, map, "gameplay-guide-001");
                    Assert.That(session.Progress.GetMonsterExperience(starterId), Is.EqualTo(startingExperience), "Discovering the guide grants no EXP.");
                    Assert.That(NextObjective(session, map), Is.EqualTo(firstWild.Id));
                    Arrive(session, map, firstWild.Id);
                    Assert.That(session.VisitNode(map, firstWild.Id, seed), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                    var battle = session.CreateBattle(starterId, catalog, seed);
                    if (seed == 1)
                    {
                        Assert.That(session.TryBattleRetreat(battle), Is.True, session.LastError);
                        Assert.That(session.Progress.GetMonsterExperience(starterId), Is.EqualTo(startingExperience));
                        session = new WorldSession(path) { ExplorationContent = false };
                        session.SelectMap(map);
                        Assert.That(session.VisitNode(map, firstWild.Id, seed), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                        battle = session.CreateBattle(starterId, catalog, seed);
                    }
                    FinishOpening(session, battle);
                    Assert.That(battle.Victory, Is.True, starterId + " seed " + seed);
                    Assert.That(battle.PlayerHp, Is.Positive);
                    int experience = session.Progress.GetMonsterExperience(starterId);
                    Assert.That(session.Progress.GetMonsterLevel(starterId), Is.EqualTo(milestone.TargetLevel));
                    Assert.That(session.Progress.GetFreeStatPoints(starter), Is.Positive, "The battle unlocks free training before the Guardian.");
                    Assert.That(NextObjective(session, map), Is.EqualTo(map.GuardianChallengeNodeId));
                    Assert.That(session.ResolveBattle(battle), Is.True, session.LastError);
                    Assert.That(session.Progress.GetMonsterExperience(starterId), Is.EqualTo(experience), "Retrying a committed win cannot duplicate EXP.");
                    var reopened = new WorldSession(path) { ExplorationContent = false };
                    reopened.SelectMap(map);
                    Assert.That(reopened.Progress.GetMonsterExperience(starterId), Is.EqualTo(experience));
                    Assert.That(NextObjective(reopened, map), Is.EqualTo(map.GuardianChallengeNodeId));
                }
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void PreparedGuardianRouteOnlyUsesResourcesBeforeItsAutomaticTrigger()
        {
            const string path = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var points = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerStoryPoint>(true)).ToArray();
                var guardian = points.Single(point => point.Matches("verdant-reach", "guardian"));
                foreach (string id in new[] { "gameplay-wild-001", "gameplay-wild-002", "gameplay-wild-003", "gameplay-chest-001" })
                {
                    var point = points.Single(candidate => candidate.Matches("verdant-reach", id));
                    Assert.That(point.GuidePosition.x, Is.LessThan(guardian.GuidePosition.x),
                        id + " must lie before the automatic Guardian trigger on the saved course; post-boss resources cannot fund preparation.");
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static string NextObjective(WorldSession session, MapDefinition map) =>
            session.GetGameplayObjectives(map).First(objective => !objective.Optional && !objective.Completed && objective.Available).LocationId;

        private static void Arrive(WorldSession session, MapDefinition map, string nodeId)
        {
            Assert.That(session.TryBeginPlatformerTravel(map, nodeId), Is.True, session.LastError);
            Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
        }

        private static void FinishOpening(WorldSession session, BattleState battle)
        {
            while (!battle.IsOver && battle.TurnNumber < 40)
            {
                int choice = -1, damage = Math.Max(1, battle.PlayerAttack - battle.EnemyDefence / 2);
                for (int index = 0; index < battle.Skills.Count; index++)
                    if (battle.CanUseSkill(index) && battle.PreviewSkillDamage(index) > damage)
                    { choice = index; damage = battle.PreviewSkillDamage(index); }
                Assert.That(choice < 0 ? session.TryBattleAttack(battle) : session.TryUseBattleSkill(battle, choice), Is.True, session.LastError);
            }
        }
    }
}
