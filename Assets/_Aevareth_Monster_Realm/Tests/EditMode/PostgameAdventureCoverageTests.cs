using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;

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
                string receipts = string.Join(",", worlds.Where(map => !map.IsEndless)
                    .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
                File.WriteAllText(path, "{\"version\":22,\"skillSeed\":317,\"completedNodes\":[" + receipts + "]}");
                var session = new WorldSession(path) { ExplorationContent = false };
                Assert.That(session.IsPostgameAdventureAvailable, Is.True, session.LastError);
                Assert.That(session.TryEnterWorld(worlds.Single(map => map.IsEndless)), Is.True, session.LastError);
                Assert.That(session.IsPostgameAdventureActive, Is.True);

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
    }
}
