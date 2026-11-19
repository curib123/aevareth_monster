using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerCoursePacingTests
    {
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [Test]
        public void FirstClearOffersUsableStopsAndRegionalEncountersBetweenMandatoryObjectives()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = new Dictionary<string, MapDefinition>();
            var positions = new Dictionary<string, Dictionary<string, Vector2>>();
            var trainers = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var firstClearTrainers = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var habitats = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var families = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var wildPools = Worlds.ToDictionary(id => id, _ => new Dictionary<string, string>());
            var profiles = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var speakers = Worlds.ToDictionary(id => id, _ => new HashSet<string>());
            var longest = Worlds.ToDictionary(id => id, _ => 0f);
            var gaps = Worlds.ToDictionary(id => id, _ => "");
            foreach (var id in Worlds)
            {
                using var course = ExplorationWorldAudit.OpenCourse.Open(id);
                var points = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
                maps[id] = map;
                positions[id] = map.Nodes.ToDictionary(n => n.Id, n => points.Single(p => p.Matches(id, n.Id)).GuidePosition);
            }

            GuidedCampaignWalk.Play("route-a", null, (session, map, _, _) =>
            {
                if (map.Id != session.Progress.CurrentMapId) return;
                if (!session.Progress.HasCompleted(map.Id, "guardian"))
                {
                    foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer))
                    {
                        var eventActivity = session.GetAdventureActivity(map, node);
                        if (eventActivity != null && eventActivity.Kind != AdventureKind.Challenge) continue;
                        if (session.IsNodeVisible(map, node) && session.CanReachPlatformerLocation(map, node, out _) &&
                            ExplorationGuidance.HasUnfinishedInteraction(session, map, node))
                            firstClearTrainers[map.Id].Add(node.Id);
                    }
                }
                var from = session.GetCurrentNode(map);
                var target = ExplorationGuidance.Destination(session, map) ?? ExplorationGuidance.NextStep(session, map);
                if (from == null || target == null || from == target) return;
                var stops = positions[map.Id];
                var a = stops[from.Id];
                var b = stops[target.Id];
                float lo = Mathf.Min(a.x, b.x), hi = Mathf.Max(a.x, b.x);
                var encounters = new List<float> { lo, hi };
                foreach (var node in map.Nodes)
                {
                    var p = stops[node.Id];
                    if (p.x < lo || p.x > hi || !session.IsNodeVisible(map, node) || !session.IsUnlocked(map, node) ||
                        !session.HasNodeEvent(map, node)) continue;
                    var activity = session.GetAdventureActivity(map, node);
                    // Empty roads, expired jobs, hidden secrets and unoffered objectives earn no density credit.
                    if (activity != null && (session.IsAdventureComplete(activity.Id) || activity.Postgame && !session.PostgameUnlocked ||
                        !PostgameRules.HasFlags(session.Progress, activity.RequiredFlags))) continue;
                    if (node.Legendary || activity == null && (node.Trigger == NodeTrigger.None || node.Trigger == NodeTrigger.Portal)) continue;
                    bool fight = activity == null || activity.Kind == AdventureKind.Challenge;
                    if (fight && (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Boss))
                        profiles[map.Id].Add(node.Trigger + ":" + node.Strategy + "/T" + node.DifficultyTier);
                    if (fight && node.Trigger == NodeTrigger.Trainer) trainers[map.Id].Add(node.Id);
                    if (fight && node.IsFiniteWild)
                    {
                        var pool = node.WildPool;
                        wildPools[map.Id][node.Id] = (pool.Length == 0 ? "map fallback" :
                            string.Join("/", pool.Where(m => m.Type == MonsterType.Common).Select(m => m.Id))) +
                            " -> " + session.GetWildPreview(map, node, 1).Id;
                        foreach (var monster in pool.Where(m => m.Type == MonsterType.Common))
                        {
                            habitats[map.Id].Add(node.Id);
                            families[map.Id].Add(monster.Id);
                        }
                    }
                    string speaker = activity?.Speaker ?? node.Speaker;
                    if (!string.IsNullOrWhiteSpace(speaker) && speaker != FallingStarStory.HeroSpeaker)
                        speakers[map.Id].Add(speaker.Split(',')[0].Trim());
                    encounters.Add(p.x);
                }
                encounters.Sort();
                for (int i = 1; i < encounters.Count; i++)
                {
                    float gap = encounters[i] - encounters[i - 1];
                    if (gap <= longest[map.Id]) continue;
                    longest[map.Id] = gap;
                    gaps[map.Id] = $"{from.Id} to {target.Id}, x={encounters[i - 1]:F1}..{encounters[i]:F1}";
                }
            });
            var shortfalls = new List<string>();
            foreach (var world in FallingStarStory.Worlds)
            {
                string id = world.Id;
                var trainerNodes = maps[id].Nodes.Where(node => node.Trigger == NodeTrigger.Trainer).ToArray();
                var mainActivities = catalog.Chapters.Single(chapter => chapter.MapId == id).MainActivityIds
                    .Select(catalog.FindActivity).ToArray();
                var requiredTrainers = mainActivities.Where(activity => activity.Kind == AdventureKind.Challenge &&
                    trainerNodes.Any(node => node.Id == activity.NodeId)).Select(activity => activity.NodeId).ToArray();
                var dialogueSites = mainActivities.Where(activity => activity.Kind != AdventureKind.Challenge &&
                    trainerNodes.Any(node => node.Id == activity.NodeId)).Select(activity => activity.NodeId).ToArray();
                var replayable = trainerNodes.Where(node => node.AllowReplay && catalog.Challenges.Any(challenge =>
                    challenge.MapId == id && challenge.NodeId == node.Id)).ToArray();
                var optionalFirstClear = firstClearTrainers[id].Except(requiredTrainers).OrderBy(node => node).ToArray();
                var deferred = trainerNodes.Select(node => node.Id).Except(firstClearTrainers[id]).Except(dialogueSites)
                    .Except(replayable.Select(node => node.Id)).OrderBy(node => node).ToArray();
                Assert.That(requiredTrainers, Has.Length.EqualTo(world.Index == 0 ? 0 : 1), id + " mandatory trainer battles.");
                Assert.That(firstClearTrainers[id], Is.SupersetOf(requiredTrainers), id);
                Assert.That(replayable, Has.Length.EqualTo(trainerNodes.Count(node => node.AllowReplay)),
                    id + " replayable trainers have a postgame challenge entry.");
                TestContext.WriteLine($"{id} trainer inventory: {trainerNodes.Length} saved trainer nodes, " +
                    $"{requiredTrainers.Length} mandatory, {optionalFirstClear.Length} optional before Guardian " +
                    $"[{string.Join(", ", optionalFirstClear)}], {replayable.Length} repeatable postgame, " +
                    $"{dialogueSites.Length} story conversation sockets, {deferred.Length} other finite " +
                    $"[{string.Join(", ", deferred)}].");
                string evidence = $"{id}: longest first-clear frontage gap {longest[id]:F1} ({gaps[id]}), " +
                    $"{trainers[id].Count} trainers [{string.Join(", ", trainers[id])}], {habitats[id].Count} finite habitats, " +
                    $"{families[id].Count} Common families [{string.Join(", ", families[id])}], {speakers[id].Count} speaking roles [{string.Join(", ", speakers[id])}]";
                TestContext.WriteLine(evidence);
                TestContext.WriteLine(id + " roadside pools and seeded individuals: " +
                    string.Join(", ", wildPools[id].Select(slot => slot.Key + "=" + slot.Value)) +
                    "; available combat profiles: " + string.Join(", ", profiles[id]));
                if (longest[id] > 30 - world.Index + .05f || trainers[id].Count < 1 + world.Index / 3 ||
                    habitats[id].Count != 3 + world.Index || families[id].Count < (world.Index >= 4 ? 5 : 2) ||
                    speakers[id].Count < 3 + (world.Index + 1) / 2) shortfalls.Add(evidence);
            }
            Assert.That(shortfalls, Is.Empty, string.Join("\n", shortfalls));
        }

        [TestCaseSource(nameof(Worlds))]
        public void SavedCourseKeepsEveryCheckpointAndFitsTheStoryWalk(string id)
        {
            var world = FallingStarStory.Find(id);
            using var course = ExplorationWorldAudit.OpenCourse.Open(id);
            var view = course.Root.GetComponent<PlatformerAdventureView>();
            var follow = course.Root.GetComponentInChildren<PlatformerCamera>(true);
            var bounds = new SerializedObject(follow).FindProperty("_bounds").rectValue;
            Assert.That(view.CourseWidth, Is.EqualTo(PlatformerCoursePacing.DefaultWidth(world.Index)).Within(.05f));
            Assert.That(bounds.width, Is.EqualTo(view.CourseWidth).Within(.01f));
            var waymarks = course.Root.transform.Find("District Waymarks");
            Assert.That(waymarks, Is.Not.Null);
            var names = waymarks.GetComponentsInChildren<TextMesh>(true).Select(text => text.text).ToArray();
            Assert.That(names.Length, Is.EqualTo(3 + world.Index / 3));
            Assert.That(names, Is.Unique);
            var points = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
            var supports = course.Root.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(c => c.enabled && !c.isTrigger && c.GetComponentInParent<PlatformerMotor>() == null)
                .Select(c => (left: c.transform.TransformPoint(c.offset - Vector2.right * c.size.x * .5f).x,
                    right: c.transform.TransformPoint(c.offset + Vector2.right * c.size.x * .5f).x,
                    top: c.transform.TransformPoint(c.offset + Vector2.up * c.size.y * .5f).y)).ToArray();
            foreach (var node in map.Nodes)
            {
                var p = points.Single(x => x.Matches(id, node.Id));
                var checkpoint = (Transform)new SerializedObject(p).FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(checkpoint.position.x, Is.InRange(bounds.xMin, bounds.xMax), node.Id);
                Assert.That(supports.Any(s => checkpoint.position.x >= Mathf.Min(s.left, s.right) - .02f &&
                    checkpoint.position.x <= Mathf.Max(s.left, s.right) + .02f && Mathf.Abs(s.top - checkpoint.position.y) < .12f),
                    Is.True, "No supporting surface at " + id + "/" + node.Id + " " + checkpoint.position);
            }

            var route = new List<string> { "arrival" };
            foreach (var beat in world.Beats)
            {
                if (beat.Number == 5) route.AddRange(LocalAdventure.Investigations(world.Index).Select(t => t.SiteNode));
                if (beat.Number == 6) route.Add("shrine");
                route.Add(beat.NodeId);
            }
            route.Add(id == "tideglass-coast" ? "sigil-passage" : "world-passage");
            var positions = route.Select(n => points.Single(p => p.Matches(id, n)).GuidePosition).ToArray();
            float walk = 0;
            for (int i = 1; i < positions.Length; i++)
                walk += Mathf.Abs(positions[i].x - positions[i - 1].x) + Mathf.Abs(positions[i].y - positions[i - 1].y);
            Assert.That(walk, Is.LessThanOrEqualTo(view.StoryWalkBudget), id);
            if (world.Index == 0) Assert.That(walk, Is.InRange(160f, 180f));
            Assert.That(view.StoryWalkBudget, Is.EqualTo(PlatformerCoursePacing.DefaultWalk(world.Index)).Within(.01f));
            Debug.Log("SAVED_COURSE_DISTANCE " + id + " " + walk + " units, " + map.Nodes.Length + " checkpoints");
        }
    }
}
