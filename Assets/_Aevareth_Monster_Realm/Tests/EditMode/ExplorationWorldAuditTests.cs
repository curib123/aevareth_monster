using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Every saved exploration course is read against its map, adventure catalog and dialogue. The audit reports a character without a
    /// place to stand, a place nobody can open, a chest that cannot open or is drawn twice, a conversation with a missing speaker or
    /// placeholder, a story prop that disagrees with the story, a quest marker that is not bound, and a world transition that leads nowhere.
    /// </summary>
    public sealed class ExplorationWorldAuditTests
    {
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCase("verdant-reach", "adv-lost-cartographer-evidence")]
        [TestCase("tideglass-coast", "adv-lens-keeper-resolution")]
        public void ActiveGuideArtworkMeetsItsSavedGroundAnchor(string worldId, string archivedLocation)
        {
            const string guideId = "gameplay-guide-001";
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == worldId);
            using var course = ExplorationWorldAudit.OpenCourse.Open(worldId);
            var view = course.Root.GetComponent<PlatformerAdventureView>();
            Assert.That(map.Nodes.Any(node => node.Id == archivedLocation), Is.True, "Older saved location IDs are retained.");
            var node = map.Nodes.Single(item => item.Id == guideId);
            Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Npc));
            Assert.That(view.SupportsLocation(worldId, guideId), Is.True);
            var point = view.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(worldId, guideId));
            var visual = view.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Course Visual - " + guideId);
            var renderer = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
            Assert.That(renderer.transform.IsChildOf(visual), Is.True);
            Assert.That(renderer.sprite.name, Is.EqualTo("PracticalKeeper"));
            float feet = renderer.transform.TransformPoint(0f, renderer.sprite.bounds.min.y, 0f).y;
            Assert.That(feet, Is.EqualTo(visual.position.y).Within(.001f));
        }

        [Test]
        public void VerdantWaymarkersSitOnTheirDecorativeShelves()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var markers = course.Root.transform.Find("Exploration Adventure").Cast<Transform>()
                    .Select(branch => branch.Find("Discovery Detail")).Where(marker => marker != null).ToArray();
                Assert.That(markers.Length, Is.EqualTo(9));
                string[] walkable = { "Discovery - roaming-wild-5", "Discovery - roaming-wild-6",
                    "Discovery - roaming-wild-7", "Discovery - roaming-wild-8" };
                foreach (var marker in markers)
                {
                    var shelf = marker.parent.Find("Discovery Shelf").GetComponent<BoxCollider2D>();
                    Assert.That(shelf.enabled, Is.EqualTo(walkable.Contains(marker.parent.name)), marker.parent.name);
                    float shelfTop = shelf.transform.TransformPoint(shelf.offset + Vector2.up * shelf.size.y * .5f).y;
                    var renderer = marker.GetComponent<SpriteRenderer>();
                    float foot = marker.TransformPoint(0f, renderer.sprite.bounds.min.y, 0f).y;
                    Assert.That(foot, Is.EqualTo(shelfTop - (shelf.enabled ? 0f : .1f)).Within(.002f), marker.parent.name);
                }
            }
        }

        [Test]
        public void VerdantActiveLedgeArtworkMeetsTheColliderTread()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var treads = course.Root.transform.Find("Exploration Adventure")
                    .GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(platform => platform.enabled && platform.usedByEffector && platform.transform.Find("Platform Artwork") != null).ToArray();
                Assert.That(treads.Length, Is.EqualTo(20));
                foreach (var tread in treads)
                {
                    var art = tread.transform.Find("Platform Artwork").GetComponent<SpriteRenderer>();
                    Assert.That(art.sprite.name, Is.EqualTo("verdant-reach-platform"));
                    float support = tread.transform.TransformPoint(tread.offset + Vector2.up * tread.size.y * .5f).y;
                    float paintedTread = art.transform.TransformPoint(0f, art.sprite.bounds.min.y, 0f).y + .4f;
                    Assert.That(paintedTread, Is.EqualTo(support).Within(.002f), tread.transform.parent.name + "/" + tread.name);
                }
            }
        }

        [Test]
        public void FrostveilSnowAltarsSitOnTheSavedRoad()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Frostveil Expanse.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var road = course.transform.Find("Campaign Ground").GetComponentsInChildren<BoxCollider2D>(true).First(box => box.enabled && !box.isTrigger);
                float roadTop = road.transform.TransformPoint(road.offset + Vector2.up * road.size.y * .5f).y;
                var altars = course.transform.Find("Elemental Presentation/World Landmarks and Terrain Details").Cast<Transform>()
                    .Where(landmark => landmark.name.StartsWith("Landmark - ", System.StringComparison.Ordinal)).ToArray();
                Assert.That(altars.Length, Is.EqualTo(17));
                foreach (var altar in altars)
                {
                    var renderer = altar.GetComponent<SpriteRenderer>();
                    float foot = altar.TransformPoint(0f, renderer.sprite.bounds.min.y, 0f).y;
                    Assert.That(foot, Is.EqualTo(roadTop).Within(.002f), altar.name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void CommittedInventoryMatchesCanonicalMapAssets()
        {
            string path = Path.Combine(Application.dataPath, "..", "docs", "exploration-inventory.md");
            var committed = File.ReadAllText(path).Replace("\r\n", "\n");
            Assert.That(committed, Is.EqualTo(ExplorationWorldAudit.BuildInventory()),
                "Regenerate the inventory with the all-world Exploration World Audit after changing map locations.");
        }

        [TestCaseSource(nameof(Worlds))]
        public void SavedCourseAgreesWithItsMapStoryChestsDialogueAndTransitions(string worldId)
        {
            ExplorationWorldAudit.ConversationsChecked = 0;
            using (var course = ExplorationWorldAudit.OpenCourse.Open(worldId))
            {
                var findings = ExplorationWorldAudit.Check(worldId, course.Root);
                Assert.That(findings, Is.Empty, string.Join("\n", findings.Select(finding => finding.ToString())));
            }
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == worldId);
            int guides = map.Nodes.Count(node => node.StandaloneGameplay && !node.IsRetired && node.Trigger == NodeTrigger.Npc);
            Assert.That(guides, Is.Positive, worldId);
            Assert.That(ExplorationWorldAudit.ConversationsChecked, Is.GreaterThanOrEqualTo(guides), "The audit must read every active Guide's conversation.");
        }

        [Test]
        public void VerdantTreasureCacheIsOneChestThatTheStoryPointOpens()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                const string worldId = "verdant-reach";
                var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == worldId);
                var chests = course.Root.GetComponentsInChildren<PlatformerTreasureChest>(true);
                Assert.That(chests.Length, Is.EqualTo(map.Nodes.Count(node => !node.IsRetired && node.StandaloneGameplay &&
                    node.Trigger == NodeTrigger.Treasure)), "One chest per active treasure location.");
                Assert.That(map.Nodes.Any(node => node.Id == "treasure-hollow"), Is.True, "Keep the older Foxfire checkpoint ID.");
                var point = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(worldId, "gameplay-chest-001"));
                var opened = new SerializedObject(point).FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                Assert.That(opened, Is.Not.Null, "The active story point opens a chest.");
                var drawn = course.Root.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.enabled && r.sprite != null && r.sprite.name.StartsWith("Chest") && r.gameObject.activeSelf && r.transform.parent.gameObject.activeSelf &&
                        Vector2.Distance(r.transform.position, opened.transform.position) < 3f).ToArray();
                Assert.That(drawn.Length, Is.EqualTo(1), "The cache draws one chest.");
                Assert.That(drawn[0].transform.IsChildOf(opened.transform), Is.True, "The story point opens the same chest the player can see.");
            }
        }

        [Test]
        public void VerdantHuntCreatureUsesItsAuthoredRevisitPolicyWithoutAResidentOverride()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                const string worldId = "verdant-reach";
                var catalog = RealmAdventureCatalog.Load();
                var map = catalog.Worlds.Single(world => world.Id == worldId);
                var objective = catalog.WorldStories.Single(story => story.WorldId == worldId).GameplayObjectives.Single(item => item.Id == "verdant-hunt");
                string location = objective.Requirements.All.Single(condition => condition.Kind == ScenarioConditionKind.ResolvedEncounter).Key;
                Assert.That(location, Is.EqualTo("gameplay-wild-006"));
                var node = map.Nodes.Single(item => item.Id == location);
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Wild));
                Assert.That(node.RespawnPolicy, Is.EqualTo(WildRespawnPolicy.Revisit));
                var point = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(worldId, location));
                var actors = new SerializedObject(course.Root.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                var actor = Enumerable.Range(0, actors.arraySize).Select(actors.GetArrayElementAtIndex)
                    .Single(value => value.FindPropertyRelative("LocationId").stringValue == location);
                Assert.That(actor.FindPropertyRelative("Trigger").objectReferenceValue, Is.SameAs(point.GetComponent<BoxCollider2D>()));
                Assert.That(actor.FindPropertyRelative("StaysAfterStepId").stringValue, Is.Empty, "The actor follows its encounter's depletion and revisit policy.");
            }
        }


    }
}
