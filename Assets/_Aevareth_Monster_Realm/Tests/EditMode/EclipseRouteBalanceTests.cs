using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Seeded domain simulation of the last campaign world's route with the project's tactical policy and a four-companion
    /// native party. It guards the order of difficulty, not a player's experience.
    /// </summary>
    public sealed class EclipseRouteBalanceTests
    {
        private const string MapPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/eclipse-eternum.asset";
        private const int Seeds = 64;
        private static readonly string[] MandatoryTrainers = { "gameplay-trainer-003", "gameplay-trainer-004", "gameplay-trainer-005" };

        [Test]
        public void FinalGuardianIsTheHardestFightOnItsRouteAndEveryMandatoryFightIsWinnable()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            Assert.That(map, Is.Not.Null);
            var choose = typeof(CommerceValidationBuild).Assembly.GetType("Aevareth.Editor.RealmBalanceAudit")
                ?.GetMethod("ChooseMove", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose, Is.Not.Null, "Use the project's existing legal tactical-move policy.");
            var party = map.EncounterPool.Where(monster => monster != null && !monster.IsRetired).Take(4).ToArray();
            Assert.That(party, Has.Length.EqualTo(4));

            int Wins(string id, int partyLevel)
            {
                var node = map.Nodes.Single(candidate => candidate.Id == id);
                Assert.That(node.TryGetTrainerTeam(out var opponents, out string error), Is.True, error);
                int wins = 0;
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var outcome = VerdantTrainerBalanceSimulationTests.Simulate(map, node, opponents, party, 4, seed, true, choose,
                        partyLevel: partyLevel);
                    Assert.That(outcome.Stalled, Is.False, id + " must resolve within the diagnostic turn limit.");
                    if (outcome.Victory) wins++;
                }
                return wins;
            }

            int guardian95 = Wins(map.GuardianChallengeNodeId, 95), guardian100 = Wins(map.GuardianChallengeNodeId, 100);
            TestContext.WriteLine($"{map.GuardianChallengeNodeId}: level 95 party {guardian95}/{Seeds}, level 100 party {guardian100}/{Seeds}");
            Assert.That(guardian95, Is.LessThanOrEqualTo(16), "A party five levels under the final Guardian rarely beats it.");
            Assert.That(guardian100, Is.InRange(16, 44), "A party at the Guardian's level beats it some of the time, not always.");
            foreach (string id in MandatoryTrainers)
            {
                int at95 = Wins(id, 95), at100 = Wins(id, 100);
                TestContext.WriteLine($"{id}: level 95 party {at95}/{Seeds}, level 100 party {at100}/{Seeds}");
                Assert.That(at95, Is.GreaterThanOrEqualTo(12), id + " must be winnable for an under-levelled party.");
                Assert.That(at100, Is.GreaterThanOrEqualTo(40), id + " must usually fall to a party at the Guardian's level.");
                Assert.That(at95, Is.GreaterThanOrEqualTo(guardian95 + 6), id + " must be easier than the final Guardian.");
                Assert.That(at100, Is.GreaterThanOrEqualTo(guardian100 + 6), id + " must be easier than the final Guardian.");
            }
        }
    }
}
