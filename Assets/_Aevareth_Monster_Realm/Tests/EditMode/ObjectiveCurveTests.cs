using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The objective curve, the route planner, and the saved objectives and sites that follow them.</summary>
    public sealed class ObjectiveCurveTests
    {
        private static readonly int[] DefaultSteps = { 3, 4, 4, 5, 5, 5, 6, 6, 7, 7, 7, 7, 8, 8, 8, 8, 8, 9, 9, 9, 9, 10, 10, 10 };
        private static readonly ObjectiveStepKind[] Pattern = { ObjectiveStepKind.Npc, ObjectiveStepKind.Wild, ObjectiveStepKind.Trainer };

        private static StepSite Site(string id, ObjectiveStepKind kind, float x) => new StepSite(id, kind, x);

        [Test]
        public void TheDefaultCurveStartsAtThreeStepsAndNeverShrinks()
        {
            var balance = ScriptableObject.CreateInstance<GameBalance>();
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var steps = Enumerable.Range(1, GameBalance.CampaignChapterCount).Select(chapter => balance.ObjectiveStepsFor(chapter, map)).ToArray();
                Assert.That(steps, Is.EqualTo(DefaultSteps));
                Assert.That(steps, Is.Ordered);
                map.ObjectiveStepsOverride = 6;
                Assert.That(balance.ObjectiveStepsFor(1, map), Is.EqualTo(6), "A world override replaces the curve.");
                balance.CampaignObjectiveTargets = new[] { new CampaignObjectiveTarget(2, 3) };
                Assert.Throws<InvalidOperationException>(() => balance.ObjectiveStepsFor(1, ScriptableObject.CreateInstance<MapDefinition>()));
            }
            finally { UnityEngine.Object.DestroyImmediate(balance); UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void KindsRepeatThePatternAndTheBackwardShareIsSpreadEvenly()
        {
            Assert.That(ObjectiveStepPlanner.Kinds(3, Pattern), Is.EqualTo(new[] { ObjectiveStepKind.Npc, ObjectiveStepKind.Wild }));
            Assert.That(ObjectiveStepPlanner.Kinds(8, Pattern).Skip(3).Take(3), Is.EqualTo(Pattern));
            Assert.That(ObjectiveStepPlanner.Backward(2, 35), Is.EqualTo(new[] { false, true }));
            Assert.That(ObjectiveStepPlanner.Backward(5, 35), Is.EqualTo(new[] { false, true, false, true, false }));
            Assert.That(ObjectiveStepPlanner.Backward(7, 35), Is.EqualTo(new[] { false, true, false, false, false, true, false }));
            Assert.That(ObjectiveStepPlanner.Backward(7, 35, true), Is.EqualTo(new[] { false, false, true, false, true, false, false }),
                "A course with a wing takes its trips early.");
            Assert.That(ObjectiveStepPlanner.Backward(4, 0), Is.All.False);
            Assert.That(ObjectiveStepPlanner.Backward(3, 100), Is.All.True);
        }

        [Test]
        public void TheFirstWorldWalksToTheGuideThenBackIntoTheWestWing()
        {
            var sites = new[]
            {
                Site("guide", ObjectiveStepKind.Npc, 17.5f), Site("wild-east", ObjectiveStepKind.Wild, 5.5f),
                Site("wild-west", ObjectiveStepKind.Wild, -40f)
            };
            var route = ObjectiveStepPlanner.Plan(ObjectiveStepPlanner.Kinds(3, Pattern), ObjectiveStepPlanner.Backward(2, 35, true),
                sites, -2.5f, true, 140f, 92.9f);
            Assert.That(route.Select(step => step.Site.Id), Is.EqualTo(new[] { "guide", "wild-west" }));
            Assert.That(route.Select(step => step.Backward), Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public void AStripCourseDoublesBackToASiteBehindThePlayer()
        {
            var sites = new[]
            {
                Site("guide", ObjectiveStepKind.Npc, 30f), Site("wild-a", ObjectiveStepKind.Wild, 60f), Site("wild-b", ObjectiveStepKind.Wild, 92f),
                Site("wild-c", ObjectiveStepKind.Wild, 136f), Site("trainer", ObjectiveStepKind.Trainer, 97.5f)
            };
            var route = ObjectiveStepPlanner.Plan(ObjectiveStepPlanner.Kinds(4, Pattern), new[] { false, false, true }, sites, 8f, false, 140f, 242f);
            Assert.That(route.Select(step => step.Site.Id), Is.EqualTo(new[] { "guide", "wild-c", "trainer" }),
                "Steps are due evenly along the road; doubling back takes a site behind the player.");
            Assert.That(route[2].Backward, Is.True);
            Assert.That(route.Select(step => step.Leg), Has.All.LessThanOrEqualTo(140f));
        }

        [Test]
        public void TheLastStepLeavesAWalkableLegToTheGuardian()
        {
            var sites = new[]
            {
                Site("guide", ObjectiveStepKind.Npc, 30f), Site("wild", ObjectiveStepKind.Wild, 136f),
                Site("trainer-behind", ObjectiveStepKind.Trainer, 97.5f), Site("trainer-ahead", ObjectiveStepKind.Trainer, 200f)
            };
            var route = ObjectiveStepPlanner.Plan(ObjectiveStepPlanner.Kinds(4, Pattern), new[] { false, false, true }, sites, 8f, false, 140f, 242f);
            Assert.That(route.Last().Site.Id, Is.EqualTo("trainer-ahead"),
                "Doubling back to 97.5 would leave 144.5 units to the Guardian; the other trainer leaves 42.");
            Assert.That(Math.Abs(242f - route.Last().Site.X), Is.LessThanOrEqualTo(140f));

            var only = ObjectiveStepPlanner.Plan(new[] { ObjectiveStepKind.Trainer }, new[] { false },
                new[] { Site("far", ObjectiveStepKind.Trainer, 90f) }, 8f, false, 140f, 242f);
            Assert.That(only[0].Site.Id, Is.EqualTo("far"), "With no site inside the budget the step still takes the best one.");
        }

        [Test]
        public void ASiteJustBehindThePlayerIsNotATurnAndALongTripIsAvoided()
        {
            var kinds = new[] { ObjectiveStepKind.Npc, ObjectiveStepKind.Wild };
            var strip = ObjectiveStepPlanner.Plan(kinds, new[] { false, true },
                new[] { Site("guide", ObjectiveStepKind.Npc, 30f), Site("near", ObjectiveStepKind.Wild, 28f), Site("far", ObjectiveStepKind.Wild, 100f) },
                8f, false, 140f, 242f);
            Assert.That(strip[1].Site.Id, Is.EqualTo("far"), "Two units behind is not doubling back.");

            var wing = ObjectiveStepPlanner.Plan(kinds, new[] { false, true },
                new[] { Site("guide", ObjectiveStepKind.Npc, 130f), Site("east", ObjectiveStepKind.Wild, 90f), Site("west", ObjectiveStepKind.Wild, -60f) },
                0f, true, 140f, 200f);
            Assert.That(wing[1].Site.Id, Is.EqualTo("east"), "A trip over the whole road to the wing loses to a short step back.");
        }

        [Test]
        public void AStepCanBeReservedForChosenSites()
        {
            var sites = new[] { Site("near", ObjectiveStepKind.Wild, 20f), Site("far", ObjectiveStepKind.Wild, 60f) };
            var route = ObjectiveStepPlanner.Plan(new[] { ObjectiveStepKind.Wild }, new[] { false }, sites, 0f, false, 140f, 100f,
                (step, site) => site.Id == "far");
            Assert.That(route[0].Site.Id, Is.EqualTo("far"), "Only an allowed site can take the step.");
        }

        [Test]
        public void AMissingSiteKindFailsInsteadOfPlanningAnImpossibleRoute()
        {
            Assert.Throws<InvalidOperationException>(() => ObjectiveStepPlanner.Plan(new[] { ObjectiveStepKind.Trainer }, new[] { false },
                new[] { Site("wild", ObjectiveStepKind.Wild, 20f) }, 0f, false, 140f, 100f));
        }

        [Test]
        public void SitesBehindArrivalAreOnlyNeededWhereTheCourseHasAWing()
        {
            var kinds = new[] { ObjectiveStepKind.Npc, ObjectiveStepKind.Wild };
            Assert.That(ObjectiveStepPlanner.Needs(kinds, new[] { false, true }, true), Does.Contain((ObjectiveStepKind.Wild, true, 1)));
            Assert.That(ObjectiveStepPlanner.Needs(kinds, new[] { false, true }, false), Does.Contain((ObjectiveStepKind.Wild, false, 1)));
        }

        [Test]
        public void EverySavedWorldFollowsTheCurveAsOneOrderedChain()
        {
            var catalog = RealmAdventureCatalog.Load();
            var balance = GameBalance.Current;
            var worlds = catalog.Worlds.Where(map => !map.IsEndless).ToArray();
            for (int index = 0; index < worlds.Length; index++)
            {
                var map = worlds[index];
                var story = catalog.WorldStories.Single(item => item.WorldId == map.Id);
                var main = story.GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main).ToArray();
                Assert.That(main.Length + 1, Is.EqualTo(balance.ObjectiveStepsFor(index + 1, map)), map.Id + ": steps include the Guardian.");
                Assert.That(ScenarioValidation.ValidateGameplayObjectives(catalog, map.Id), Is.Empty, map.Id);
                for (int step = 0; step < main.Length; step++)
                {
                    Assert.That(main[step].PrerequisiteIds, step == 0 ? (IResolveConstraint)Is.Empty : Is.EqualTo(new[] { main[step - 1].Id }),
                        map.Id + "/" + main[step].Id);
                    var condition = main[step].PrimaryRequirement;
                    var node = map.Nodes.Single(item => item.Id == condition.Key);
                    var expected = balance.ObjectiveStepKinds[step % balance.ObjectiveStepKinds.Length];
                    Assert.That((condition.Kind, node.Trigger), Is.EqualTo(expected == ObjectiveStepKind.Npc
                        ? (ScenarioConditionKind.DiscoveredLocation, NodeTrigger.Npc) : expected == ObjectiveStepKind.Wild
                        ? (ScenarioConditionKind.ResolvedEncounter, NodeTrigger.Wild) : (ScenarioConditionKind.DefeatedEncounter, NodeTrigger.Trainer)),
                        map.Id + "/" + main[step].Id);
                }
            }
        }

        [Test]
        public void VerdantStartsWithTheWelcomeGateAndThenTheLevelThreeWild()
        {
            var catalog = RealmAdventureCatalog.Load();
            var map = catalog.Worlds[0];
            Assert.That(map.Id, Is.EqualTo("verdant-reach"));
            var main = catalog.WorldStories.Single(item => item.WorldId == map.Id).GameplayObjectives
                .Where(objective => objective.Kind == GameplayObjectiveKind.Main).ToArray();
            Assert.That(main.Select(objective => objective.Id), Is.EqualTo(new[] { "trail-guide", "verdant-hunt" }));
            Assert.That(map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId).Trigger, Is.EqualTo(NodeTrigger.Boss));

            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                PlatformerStoryPoint Point(string id) => points.Single(point => point.Matches(map.Id, id));
                var guide = Point(main[0].PrimaryRequirement.Key);
                var wild = Point(main[1].PrimaryRequirement.Key);
                var gate = view.GetComponentsInChildren<PlatformerStoryProp>(true).Single(prop => prop.name == "Verdant Welcome Gate");
                Assert.That(guide.RequiresTap, Is.False);
                Assert.That(guide.GuidePosition.x, Is.GreaterThan(Point("arrival").GuidePosition.x));
                Assert.That(gate.GetComponent<BoxCollider2D>().isTrigger, Is.False);
                Assert.That(gate.transform.position.x, Is.GreaterThan(guide.GuidePosition.x));
                Assert.That(wild.GuidePosition.x, Is.GreaterThan(gate.transform.position.x));
                Assert.That(Point("gameplay-wild-001").GuidePosition.x, Is.GreaterThan(wild.GuidePosition.x));
                Assert.That(map.Nodes.Single(node => node.Id == main[1].PrimaryRequirement.Key).Level, Is.EqualTo(3));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void EveryObjectiveSiteIsASavedPointBeforeItsGuardianAndTheLegsStayWalkable()
        {
            var catalog = RealmAdventureCatalog.Load();
            var balance = GameBalance.Current;
            var maxLeg = balance.MaxStepLegUnits;
            var worlds = catalog.Worlds.Where(item => !item.IsEndless).ToArray();
            var curveMap = ScriptableObject.CreateInstance<MapDefinition>();
            (GameplayPopulation Population, int Steps)[] targets;
            try
            {
                targets = worlds.Select((_, index) => (balance.CampaignPopulationFor(index + 1, curveMap),
                    balance.ObjectiveStepsFor(index + 1, curveMap))).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(curveMap); }

            TestContext.WriteLine("COURSE_PACING chapter,world,width,walk_speed,route_units,last_leg_units,max_leg_units,leg_budget_units," +
                "wild,trainer,treasure,wild_target,trainer_target,treasure_target,steps,steps_target,guide_steps,optional_near_units,optional_far_units");
            for (int index = 0; index < worlds.Length; index++)
            {
                var map = worlds[index];
                string scenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/" + map.DisplayName + ".unity";
                Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(scenePath), Is.Not.Null, scenePath);
                var scene = EditorSceneManager.OpenPreviewScene(scenePath);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    float X(string id) => view.transform.InverseTransformPoint(points.Single(point => point.Matches(map.Id, id)).GuidePosition).x;
                    float guardian = X(map.GuardianChallengeNodeId), arrival = X("arrival"), position = arrival;
                    var story = catalog.WorldStories.Single(item => item.WorldId == map.Id);
                    int tooLong = 0;
                    float routeLength = 0f, longestLeg = 0f;
                    var main = story.GameplayObjectives.Where(item => item.Kind == GameplayObjectiveKind.Main).ToArray();
                    for (int step = 0; step < main.Length; step++)
                    {
                        var objective = main[step];
                        float x = X(objective.PrimaryRequirement.Key);
                        var cacheProof = objective.Requirements.Any.FirstOrDefault(condition =>
                            condition.Kind == ScenarioConditionKind.OpenedTreasure);
                        if (cacheProof != null)
                        {
                            float cache = X(cacheProof.Key);
                            float next = step + 1 < main.Length ? X(main[step + 1].PrimaryRequirement.Key) : guardian;
                            float approach = Math.Abs(cache - position), onward = Math.Abs(next - cache);
                            string choice = map.Id + "/" + objective.Id;
                            Assert.That(view.SupportsLocation(map.Id, cacheProof.Key), Is.True, choice);
                            Assert.That(cache, Is.LessThanOrEqualTo(guardian), choice);
                            Assert.That(new[] { approach, onward }, Is.All.LessThanOrEqualTo(maxLeg), choice);
                            Assert.That(Math.Abs(cache - x), Is.GreaterThanOrEqualTo(12f), choice);
                            float huntLegs = Math.Abs(x - position) + Math.Abs(next - x);
                            TestContext.WriteLine(FormattableString.Invariant($"TRAIL_CHOICE {index + 1},{map.Id},{objective.Id},{huntLegs:F2},{approach + onward:F2}"));
                        }
                        Assert.That(x, Is.LessThanOrEqualTo(guardian), map.Id + "/" + objective.Id + " lies past the Guardian.");
                        float distance = Math.Abs(x - position);
                        if (distance > maxLeg) tooLong++;
                        routeLength += distance;
                        longestLeg = Math.Max(longestLeg, distance);
                        position = x;
                    }
                    Assert.That(tooLong, Is.LessThanOrEqualTo(1), map.Id + ": at most one leg may pass the budget.");
                    float finalLeg = Math.Abs(guardian - position);
                    Assert.That(finalLeg, Is.LessThanOrEqualTo(maxLeg), map.Id + ": the last objective stays within the budget of its Guardian.");

                    float InnerEdge(string name, float halfWidthSign)
                    {
                        var wall = view.transform.Find("Course Boundaries/" + name).GetComponent<BoxCollider2D>();
                        var edge = wall.offset + Vector2.right * (halfWidthSign * wall.size.x * .5f);
                        return view.transform.InverseTransformPoint(wall.transform.TransformPoint(edge)).x;
                    }
                    float width = InnerEdge("East Boundary", -1f) - InnerEdge("West Boundary", 1f);
                    float speed = view.GetComponentInChildren<PlatformerMotor>(true).MoveSpeed;
                    var occupied = map.Nodes.Where(node => !node.IsRetired && (node.StandaloneGameplay || node.StandaloneWildEncounter) &&
                        view.SupportsLocation(map.Id, node.Id)).ToArray();
                    int wild = occupied.Count(node => node.Trigger == NodeTrigger.Wild && !node.RequiresCapture);
                    int trainer = occupied.Count(node => node.Trigger == NodeTrigger.Trainer);
                    int treasure = occupied.Count(node => node.Trigger == NodeTrigger.Treasure);
                    var mainSites = main.Select(objective => objective.PrimaryRequirement.Key).ToHashSet();
                    var optionalWalks = occupied.Where(node => !node.EndlessGameplay && !mainSites.Contains(node.Id) &&
                            (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Treasure ||
                             node.Trigger == NodeTrigger.Wild && !node.RequiresCapture))
                        .Select(node => X(node.Id)).Where(x => x < guardian).Select(x => Math.Abs(x - arrival)).ToArray();
                    Assert.That(optionalWalks, Is.Not.Empty, map.Id + " has a pre-Guardian optional stop.");
                    var goal = targets[index];
                    int guides = main.Count(objective => objective.PrimaryRequirement.Kind == ScenarioConditionKind.DiscoveredLocation);
                    TestContext.WriteLine(FormattableString.Invariant($"COURSE_PACING {index + 1},{map.Id},{width:F2},{speed:F2},{routeLength + finalLeg:F2},{finalLeg:F2},{Math.Max(longestLeg, finalLeg):F2},{maxLeg:F2},{wild},{trainer},{treasure},{goal.Population.WildCount},{goal.Population.TrainerCount},{goal.Population.ChestCount},{main.Length + 1},{goal.Steps},{guides},{optionalWalks.Min():F2},{optionalWalks.Max():F2}"));
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }
    }
}
