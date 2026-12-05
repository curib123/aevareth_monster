using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PostgameAdventureCoverageTests
    {
        [Test]
        public void PublishedPostgameReusesEveryRegionalRosterAndDistributesAllDivineFamilies()
        {
            var catalog = RealmAdventureCatalog.Load();
            var worlds = catalog.Worlds;
            Assert.That(worlds, Has.Length.EqualTo(25));
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-postgame-coverage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "world.json");
                var session = StartPostgame(path, worlds, () => DateTime.UtcNow);

                foreach (var map in worlds.Where(map => !map.IsEndless))
                {
                    Assert.That(session.TryEnterWorld(map), Is.True, map.Id + ": " + session.LastError);
                    var sites = map.Nodes.Where(node => node.PostgameGameplay && node.Trigger == NodeTrigger.Wild && !node.RequiresCapture &&
                        session.HasNodeEvent(map, node)).ToArray();
                    Assert.That(sites, Is.Not.Empty, map.Id);
                    int nativePairs = map.EncounterPool.Where(family => family != null && !family.IsRetired && family.Kind == MonsterKind.Wild)
                        .Sum(family => family.GetEvolutionStage(family.ResolveEncounterLevel(75)));
                    var available = sites.Select(site =>
                    {
                        Assert.That(session.TryGetWildEncounterPreview(map, site, out var family, out int level, out int stage), Is.True, site.Id);
                        Assert.That(level, Is.InRange(75, 90), map.Id + "/" + family.Id);
                        Assert.That(family.HasEvolutionStage(stage) && stage <= family.GetEvolutionStage(level), Is.True, map.Id + "/" + family.Id);
                        return (family.Id, stage);
                    }).ToArray();
                    Assert.That(available.Distinct().Count(), Is.GreaterThanOrEqualTo(Math.Min(nativePairs, sites.Length)), map.Id);
                    Assert.That(map.Nodes.Any(node => node.PostgameGameplay && node.Trigger == NodeTrigger.Trainer && session.HasNodeEvent(map, node)), Is.True, map.Id);
                    Assert.That(map.Nodes.Any(node => node.PostgameGameplay && node.Trigger == NodeTrigger.Treasure && session.HasNodeEvent(map, node)), Is.True, map.Id);
                    Assert.That(map.Nodes.Any(node => node.Id == map.GuardianChallengeNodeId && session.HasNodeEvent(map, node)), Is.True, map.Id);
                    Assert.That(map.PostgameDivineRoster, Is.Not.Empty, map.Id);
                    Assert.That(map.Nodes.Any(node => node.RequiresCapture && (node.PostgameGameplay || node.EndlessGameplay) &&
                        session.HasNodeEvent(map, node)), Is.True, map.Id + " has an available Divine discovery");
                }

                var divine = worlds.Where(map => !map.IsEndless && map.Nodes.Any(node => node.RequiresCapture &&
                    (node.PostgameGameplay || node.EndlessGameplay))).SelectMany(map => map.PostgameDivineRoster).Distinct().ToArray();
                Assert.That(divine.Select(family => family.Id), Is.Unique);
                Assert.That(divine, Has.Length.EqualTo(52));
                Assert.That(divine.All(family => family.Kind == MonsterKind.Divine && !family.IsRetired &&
                    Enumerable.Range(1, MonsterGrowth.MaxEvolutionStage).All(family.HasEvolutionStage)), Is.True);
            }
            finally { Directory.Delete(directory, true); }
        }

        [TestCase("emberfrost-rift", MapElement.Fire, MapElement.Ice)]
        [TestCase("prismtide-lagoon", MapElement.Crystal, MapElement.Water)]
        [TestCase("stormroot-wilds", MapElement.Electric, MapElement.Wood)]
        [TestCase("twinfold-confluence", MapElement.Water, MapElement.Fire)]
        public void HybridSpecialistUsesAConstituentAtTheStartOfPostgame(string id, MapElement first, MapElement second)
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var map = worlds.Single(world => world.Id == id);
            Assert.That(map.Element, Is.EqualTo(MapElement.Hybrid));
            Assert.That(map.ConvergingElements, Is.EqualTo(new[] { first, second }));
            Assert.That(map.PostgameRoster.Where(monster => monster.Kind == MonsterKind.Wild).Select(monster => monster.Element),
                Is.SupersetOf(map.ConvergingElements));
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-hybrid-specialist-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var session = StartPostgame(Path.Combine(directory, "world.json"), worlds, () => DateTime.UtcNow);
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                var trainer = map.Nodes.First(node => node.PostgameGameplay && node.PostgameRole == PostgameTrainerRole.ElementalSpecialist);
                Assert.That(session.TryBeginPlatformerTravel(map, trainer.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                Assert.That(session.VisitNode(map, trainer.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                Assert.That(map.ConvergingElements, Does.Contain(session.Encounter.Enemy.Element));
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test, Timeout(180000)]
        public void RegionalDivineCooldownsCycleThroughAllAuthoredFormsUsingActualBattleResults()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-divine-rotation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var lead = ScriptableObject.CreateInstance<MonsterDefinition>();
            lead.Id = "postgame-rotation-lead";
            lead.DisplayName = "Rotation Lead";
            lead.MaxHp = 25000;
            lead.Attack = 5000;
            lead.Defence = 100;
            lead.SkillProgression = new[] { "grass-leaf-dart" };
            try
            {
                string path = Path.Combine(directory, "world.json");
                DateTime now = new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
                var alreadyOwned = worlds.Single(map => map.Id == "stormforge-reach").PostgameDivineRoster
                    .Select(monster => monster.Id).ToArray();
                var session = StartPostgame(path, worlds, () => now, alreadyOwned);
                var commerce = CommerceCatalog.Load();
                var all = new System.Collections.Generic.HashSet<(string Family, int Stage)>();
                foreach (var map in worlds.Where(map => !map.IsEndless && map.PostgameDivineRoster.Length > 0))
                {
                    Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                    var site = map.Nodes.First(node => node.RequiresCapture && (node.PostgameGameplay || node.EndlessGameplay));
                    Assert.That(site.RespawnCooldownSeconds, Is.GreaterThan(0), map.Id);
                    var expected = map.PostgameDivineRoster.SelectMany(family =>
                        Enumerable.Range(1, MonsterGrowth.MaxEvolutionStage).Select(stage => (family.Id, stage))).ToArray();
                    var observed = new System.Collections.Generic.HashSet<(string Family, int Stage)>();
                    for (int round = 0; round < expected.Length; round++)
                    {
                        Assert.That(session.TryGetWildEncounterPreview(map, site, out var family, out int level, out int stage), Is.True, map.Id);
                        Assert.That(observed.Add((family.Id, stage)), Is.True, map.Id + "/" + family.Id + "/" + stage);
                        Assert.That(session.TryBeginPlatformerTravel(map, site.Id), Is.True, session.LastError);
                        Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                        Assert.That(session.VisitNode(map, site.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                        Assert.That((session.Encounter.Enemy.Id, session.Encounter.Level, session.Encounter.Stage), Is.EqualTo((family.Id, level, stage)));
                        var battle = session.CreateBattle(lead.Id, new[] { lead }, 1);
                        if (alreadyOwned.Contains(family.Id))
                            Assert.That(session.BattleItemUseError(battle, commerce.PrismFor(family.Element)),
                                Is.EqualTo(WorldSession.AlreadyOwnedError), family.Id);
                        for (int turn = 0; turn < 10 && !battle.IsOver; turn++)
                            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
                        Assert.That(battle.IsOver && battle.Victory, Is.True, family.Id);
                        Assert.That(session.HasNodeEvent(map, site), Is.False, "A completed Divine waits for its cooldown.");
                        if (round % 7 == 0) session = new WorldSession(path, () => now) { ExplorationContent = false };
                        now = now.AddSeconds(site.RespawnCooldownSeconds + 1);
                    }
                    Assert.That(observed, Is.EquivalentTo(expected), map.Id);
                    all.UnionWith(observed);
                }
                Assert.That(all, Has.Count.EqualTo(156));
            }
            finally
            {
                Object.DestroyImmediate(lead);
                Directory.Delete(directory, true);
            }
        }

        private static WorldSession StartPostgame(string path, MapDefinition[] worlds, Func<DateTime> clock, string[] captured = null)
        {
            string receipts = string.Join(",", worlds.Where(map => !map.IsEndless)
                .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            string owned = string.Join(",", (captured ?? Array.Empty<string>()).Select(id => "\"" + id + "\""));
            File.WriteAllText(path, "{\"version\":22,\"skillSeed\":317,\"completedNodes\":[" + receipts +
                "],\"capturedMonsterIds\":[" + owned + "]}");
            var session = new WorldSession(path, clock) { ExplorationContent = false };
            Assert.That(session.IsPostgameAdventureAvailable, Is.True, session.LastError);
            Assert.That(session.TryEnterWorld(worlds.Single(map => map.IsEndless)), Is.True, session.LastError);
            Assert.That(session.IsPostgameAdventureActive, Is.True);
            return session;
        }
    }
}
