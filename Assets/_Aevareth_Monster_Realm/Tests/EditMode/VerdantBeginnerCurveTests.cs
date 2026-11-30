using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Verdant Reach is the first world: every starter at its starting level can beat each encounter placed on the course.</summary>
    public sealed class VerdantBeginnerCurveTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private const int Seeds = 24;

        // A starter knows only its opening skill at this level. The seeded bot always uses its best damaging skill.
        [TestCase("leafkit", "grass-leaf-dart")] [TestCase("aquafin", "water-pressure-needle")] [TestCase("flampio", "fire-cinder-brand")]
        public void AStartingLevelStarterBeatsEveryPlacedEncounterWithRoomToSpare(string starterId, string openingSkill)
        {
            var catalog = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Maps/verdant-reach.asset");
            int level = GameBalance.Current.StarterLevel;
            foreach (string id in new[] { "gameplay-wild-001", "gameplay-wild-002", "gameplay-trainer-001", "gameplay-wild-003", "gameplay-wild-004", "gameplay-wild-005" })
            {
                bool trainer = id.Contains("trainer");
                int wins = 0; float hpLeft = 0;
                for (int seed = 0; seed < Seeds; seed++)
                {
                    string path = Path.Combine(Path.GetTempPath(), "aevareth-curve-" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"activeMonsterId\":\"" + starterId + "\"," +
                            "\"capturedMonsterIds\":[\"" + starterId + "\"],\"equippedMonsterIds\":[\"" + starterId + "\"]," +
                            "\"monsterExperience\":[{\"monsterId\":\"" + starterId + "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(level) + "}]," +
                            "\"equippedSkills\":[{\"monsterId\":\"" + starterId + "\",\"skillIds\":[\"" + openingSkill + "\",\"\",\"\",\"\"]}]}");
                        var session = new WorldSession(path);
                        session.SelectMap(map);
                        typeof(WorldProgress).GetMethod("SetCurrentNode", BindingFlags.Instance | BindingFlags.NonPublic)
                            .Invoke(session.Progress, new object[] { map.Id, id });
                        Assert.That(session.VisitNode(map, id, seed), Is.EqualTo(NodeVisitResult.Battle), id + " " + session.LastError);
                        var battle = session.CreateBattle(starterId, catalog, seed);
                        int maxHp = battle.PlayerMaxHp, guard = 0;
                        while (!battle.IsOver && guard++ < 80)
                        {
                            int pick = Enumerable.Range(0, battle.Skills.Count).FirstOrDefault(i => battle.CanUseSkill(i) && battle.PreviewSkillDamage(i) > 0);
                            if (!battle.CanUseSkill(pick) || !battle.TryUseSkill(pick)) break;
                        }
                        if (battle.Victory) wins++;
                        hpLeft += (float)battle.PlayerHp / Math.Max(1, maxHp);
                    }
                    finally { if (File.Exists(path)) File.Delete(path); }
                }
                Assert.That(wins, Is.GreaterThanOrEqualTo(Seeds - 1), starterId + " vs " + id);
                // Measured at 2026-11-30: wilds leave 82 to 99% HP, the trail trainer 58 to 85%.
                Assert.That(hpLeft / Seeds, Is.GreaterThan(trainer ? .45f : .75f), starterId + " vs " + id + " should not be a close fight.");
            }
        }
    }
}
