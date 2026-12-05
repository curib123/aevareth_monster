using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// What every exploration world must hold. The 24 campaign worlds each have Trail Guides, a route of steps, and one Divine site: a
    /// gated grove from chapter 6 (hidden behind arrival where the course has room, otherwise after the Guardian), a postgame site before.
    /// The Origin Realm has its Convergence Guide and a route that grows with depth.
    /// </summary>
    public sealed class ExplorationCompletenessTests
    {
        private const string Scenes = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        private static RealmAdventureCatalog Catalog => RealmAdventureCatalog.Load();

        private static IEnumerable<(MapDefinition Map, int Chapter)> CampaignWorlds() =>
            Catalog.Worlds.Select((map, index) => (map, index + 1)).Where(item => !item.map.IsEndless);

        [Test]
        public void EveryCampaignWorldHasTrailGuidesAndTheExpectedCampaignGrove()
        {
            foreach (var (map, chapter) in CampaignWorlds())
            {
                var live = map.Nodes.Where(node => node != null && !node.IsRetired).ToArray();
                Assert.That(live.Count(node => node.Trigger == NodeTrigger.Npc && node.StandaloneGameplay &&
                    node.Id.StartsWith("gameplay-guide-", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(node.Dialogue)),
                    Is.GreaterThanOrEqualTo(1), map.Id + " needs a Trail Guide with something to say.");
                Assert.That(live.Count(node => node.Id == "gameplay-divine-001"), Is.EqualTo(chapter >= 6 ? 1 : 0), map.Id);
                Assert.That(live.Count(node => node.Trigger == NodeTrigger.Wild && node.RequiresCapture &&
                    (node.PostgameGameplay || node.EndlessGameplay)), Is.EqualTo(1), map.Id + " has a single postgame Divine discovery.");
            }
        }

        [Test]
        public void EveryCampaignDivineSiteIsAGatedGroveWithItsHiddenCaptureAndNoFamilyRepeats()
        {
            var catalog = Catalog;
            var families = new List<string>();
            foreach (var (map, chapter) in CampaignWorlds().Where(item => item.Chapter >= 6))
            {
                var site = map.Nodes.Single(node => node.Id == "gameplay-divine-001");
                Assert.That(site.Trigger, Is.EqualTo(NodeTrigger.Wild), map.Id);
                Assert.That(site.RequiresCapture, Is.True, map.Id);
                Assert.That(site.FixedMonster, Is.Not.Null, map.Id);
                Assert.That(site.FixedMonster.Kind, Is.EqualTo(MonsterKind.Divine), map.Id);
                Assert.That(site.FixedMonster.IsRetired, Is.False, map.Id);
                families.Add(site.FixedMonster.Id);

                var story = catalog.WorldStories.Single(item => item.WorldId == map.Id);
                string last = story.GameplayObjectives.Last(objective => objective.Kind == GameplayObjectiveKind.Main).Id;
                var gate = site.GameplayRequirements.All;
                Assert.That(gate.Any(condition => condition.Kind == ScenarioConditionKind.GameplayObjectiveCompleted && condition.Key == last), Is.True,
                    map.Id + " opens its grove only after the last route step.");
                Assert.That(gate.Any(condition => condition.Kind == ScenarioConditionKind.DefeatedEncounter && condition.Key == map.GuardianChallengeNodeId),
                    Is.True, map.Id + " opens its grove only after its Guardian.");

                var hidden = story.GameplayObjectives.Single(objective => objective.Id == "divine-discovery");
                Assert.That(hidden.Kind, Is.EqualTo(GameplayObjectiveKind.Hidden), map.Id);
                Assert.That(hidden.PrerequisiteIds, Is.EqualTo(new[] { last }), map.Id);
                var capture = hidden.Requirements.All.Single();
                Assert.That((capture.Kind, capture.Key), Is.EqualTo((ScenarioConditionKind.CapturedMonster, site.FixedMonster.Id)), map.Id);
                Assert.That(ScenarioValidation.ValidateGameplayObjectives(catalog, map.Id), Is.Empty, map.Id);
            }
            Assert.That(families, Has.Count.EqualTo(19), "Chapters 6 to 24.");
            Assert.That(families, Is.Unique, "No Divine family stands in two campaign worlds.");
        }

        [Test]
        public void EachGroveLiesFarBehindArrivalOrBeyondTheGuardian()
        {
            foreach (var (map, _) in CampaignWorlds().Where(item => item.Chapter >= 6))
            {
                var scene = EditorSceneManager.OpenPreviewScene(Scenes + map.DisplayName + ".unity");
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    float X(string id) => view.transform.InverseTransformPoint(points.Single(point => point.Matches(map.Id, id)).GuidePosition).x;
                    float hub = X("arrival"), guardian = X(map.GuardianChallengeNodeId), grove = X("gameplay-divine-001");
                    float west = view.GetComponentsInChildren<Transform>(true).Where(item => item.name == "West Boundary")
                        .Select(item => view.transform.InverseTransformPoint(item.position).x).DefaultIfEmpty(hub).First();
                    if (hub - west >= 60f)
                        Assert.That(grove, Is.LessThan(hub - 60f), map.Id + " has a west wing: its grove lies far behind arrival.");
                    else Assert.That(grove, Is.GreaterThan(guardian), map.Id + " is a strip: its grove lies after the Guardian.");
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        [Test]
        public void OriginRealmHasItsConvergenceGuideAndAFullRoute()
        {
            var origin = Catalog.Worlds.Single(map => map.IsEndless);
            var guide = origin.Nodes.Single(node => node.Id == "origin-guide-001");
            Assert.That(guide.Trigger, Is.EqualTo(NodeTrigger.Npc));
            Assert.That(guide.StandaloneGameplay && !guide.EndlessGameplay && !guide.IsRetired, Is.True, "A tapped Guide, not an endless slot.");
            Assert.That(guide.Dialogue, Is.Not.Empty);

            var route = origin.EndlessRoute;
            Assert.That(route, Has.Length.EqualTo(GameBalance.Current.EndlessMaxObjectiveSteps));
            Assert.That(route, Is.Unique);
            Assert.That(route[0], Is.EqualTo(guide.Id), "The Guide comes first.");
            foreach (string id in route.Skip(1))
            {
                var node = origin.Nodes.Single(item => item.Id == id);
                Assert.That(node.EndlessGameplay && !node.IsRetired && !node.RequiresCapture, Is.True, id);
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Wild).Or.EqualTo(NodeTrigger.Trainer), id);
            }
            // The first convergence's sites are always offered, so its route never comes up short.
            foreach (string id in route.Skip(1).Take(GameBalance.Current.EndlessStartObjectiveSteps - 1))
            {
                var node = origin.Nodes.Single(item => item.Id == id);
                Assert.That((node.EndlessMinimumDepth, node.EndlessSpawnChancePercent), Is.EqualTo((0, 100)), id);
            }
        }

        [TestCase(0, 3)]
        [TestCase(9, 6)]
        [TestCase(40, 10)]
        public void TheConvergenceRouteGrowsWithDepthAndOnlyGuides(int depth, int steps)
        {
            var origin = Catalog.Worlds.Single(map => map.IsEndless);
            Assert.That(GameBalance.Current.EndlessObjectiveStepsFor(depth), Is.EqualTo(steps));
            var session = new WorldSession { ExplorationContent = false };
            Command(session.Progress, "SetCurrentMap", origin.Id);
            SetEndless(session.Progress, Endless(7, depth, "arrival"));
            var guide = origin.Nodes.Single(node => node.Id == "origin-guide-001");
            if (depth > 0) Command(session.Progress, "RecordGameplayDiscovery", origin.Id, guide.Id);
            var offered = (Func<MapNodeDefinition, bool>)(node => (bool)typeof(WorldSession).GetMethod("EndlessSiteOffered", Flags)
                .Invoke(session, new object[] { origin, node }));

            var visited = new List<MapNodeDefinition>();
            while (session.GetQuestObjective() != "Defeat the convergence boss." && visited.Count < 20)
            {
                var step = (MapNodeDefinition)typeof(WorldSession).GetMethod("EndlessObjectiveDestination", Flags).Invoke(session, new object[] { origin });
                Assert.That(origin.EndlessRoute, Does.Contain(step.Id), "The arrow follows the route.");
                Assert.That(session.GetQuestObjective(), Is.Not.Empty);
                visited.Add(step);
                if (step.Trigger == NodeTrigger.Npc) Command(session.Progress, "RecordGameplayDiscovery", origin.Id, step.Id);
                else Resolve(session.Progress, step.Id);
            }
            int routeSites = origin.EndlessRoute.Skip(1).Select(id => origin.Nodes.Single(node => node.Id == id)).Count(offered.Invoke);
            int expected = Math.Min(steps - 1, routeSites) + (depth == 0 ? 1 : 0);
            Assert.That(visited, Has.Count.EqualTo(expected), "A step per offered route site up to the depth's count, plus the Guide the first time.");
            if (depth == 0) Assert.That(visited[0].Id, Is.EqualTo(guide.Id));
            Assert.That(session.GetQuestObjective(), Is.EqualTo("Defeat the convergence boss."));

            Resolve(session.Progress, origin.GuardianChallengeNodeId);
            Assert.That(session.GetQuestObjective(), Is.EqualTo("Enter the convergence gate."));
        }

        private static void Resolve(WorldProgress progress, string slot) => SetEndless(progress,
            (EndlessProgress)typeof(EndlessProgress).GetMethod("ResolveSlot", Flags).Invoke(progress.Endless, new object[] { slot }));

        private static void SetEndless(WorldProgress progress, EndlessProgress value) =>
            typeof(WorldProgress).GetProperty("Endless").SetValue(progress, value);

        private static EndlessProgress Endless(int seed, int depth, string checkpoint) => (EndlessProgress)Activator.CreateInstance(
            typeof(EndlessProgress), Flags, null, new object[] { seed, depth, depth, checkpoint }, null);

        private static void Command(WorldProgress progress, string method, params object[] args) =>
            typeof(WorldProgress).GetMethod(method, Flags).Invoke(progress, args);
    }
}
