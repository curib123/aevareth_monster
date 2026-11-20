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

        [TestCase("Verdant Reach", "adv-lost-cartographer-evidence", "NeighborWitness")]
        [TestCase("Tideglass Coast", "adv-lens-keeper-resolution", "PracticalKeeper")]
        public void ReplacedResidentArtworkMeetsItsSavedGroundAnchor(string world, string location, string spriteName)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/" + world + ".unity");
            try
            {
                var visual = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Single(item => item.name == "Course Visual - " + location);
                var render = visual.Find("Artwork/Sprite").GetComponent<SpriteRenderer>();
                Assert.That(render.sprite.name, Is.EqualTo(spriteName));
                float feet = render.transform.TransformPoint(0f, render.sprite.bounds.min.y, 0f).y;
                Assert.That(feet, Is.EqualTo(visual.position.y).Within(.001f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void VerdantWaymarkersSitOnTheirDecorativeShelves()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var markers = course.Root.transform.Find("Exploration Adventure").Cast<Transform>()
                    .Select(branch => branch.Find("Discovery Detail")).Where(marker => marker != null).ToArray();
                Assert.That(markers.Length, Is.EqualTo(5)); // The rest lay beyond the resized course.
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
                Assert.That(treads.Length, Is.EqualTo(16)); // The rest lay beyond the resized course.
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
                Assert.That(altars.Length, Is.EqualTo(8)); // The rest lay beyond the resized course.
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
            Assert.That(ExplorationWorldAudit.ConversationsChecked, Is.GreaterThan(20), "The dialogue checks must really read this world's conversations.");
        }

        [Test]
        public void VerdantFoxfireCacheIsOneChestThatTheStoryPointOpens()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
                var chests = course.Root.GetComponentsInChildren<PlatformerTreasureChest>(true);
                Assert.That(chests.Length, Is.EqualTo(map.Nodes.Count(node => node.Trigger == NodeTrigger.Treasure)), "One chest per treasure location.");
                var point = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches("verdant-reach", "treasure-hollow"));
                var opened = new SerializedObject(point).FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                Assert.That(opened, Is.Not.Null, "The Foxfire story point opens a chest.");
                var drawn = course.Root.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.sprite != null && r.sprite.name.StartsWith("Chest") && r.gameObject.activeSelf && r.transform.parent.gameObject.activeSelf &&
                        Vector2.Distance(r.transform.position, opened.transform.position) < 3f).ToArray();
                Assert.That(drawn.Length, Is.EqualTo(1), "Only the chest the point opens is drawn at the Foxfire cache, not a second one beside it.");
            }
        }

        [Test]
        public void VerdantCreatureAtEmeraldFallsDoesNotStayAfterItsStep()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var actors = new SerializedObject(course.Root.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                bool found = false;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (actor.FindPropertyRelative("LocationId").stringValue != "wild-meadow") continue;
                    found = true;
                    Assert.That(actor.FindPropertyRelative("StaysAfterStepId").stringValue, Is.Empty, "A defeated creature is gone, it does not stay standing.");
                }
                Assert.That(found, Is.True);
            }
        }

        [Test]
        public void VerdantGroundskeeperRetainsReadableGroundedArtworkDuringIdle()
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                var job = LocalAdventure.Jobs(0).Single(task => task.Key == "boardwalk");
                var actor = course.Root.transform.Find("Course Visual - " + job.GiverNode);
                Assert.That(actor, Is.Not.Null, "The boardwalk job giver has an authored visual.");
                var label = actor.Find("Location Label").GetComponent<TextMesh>();
                Assert.That(label.text, Is.EqualTo(job.Speaker));
                var body = actor.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(body.sprite, Is.Not.Null);
                var idle = body.GetComponent<Animator>().runtimeAnimatorController.animationClips.Single(clip => clip.name.Contains("Idle"));

                foreach (float time in new[] { 0f, idle.length * .5f })
                {
                    idle.SampleAnimation(body.gameObject, time);
                    Assert.That(body.bounds.size.y, Is.InRange(1.75f, 1.9f), "Idle preserves the saved character's height.");
                    Assert.That(body.bounds.min.y, Is.EqualTo(actor.position.y).Within(.05f), "The sprite stands at the resident's ground anchor.");
                    Assert.That(label.transform.position.y - body.bounds.max.y, Is.InRange(.1f, .4f), "The name sits just above the head.");
                }
            }
        }

        [TestCase("stormforge-reach", "station-lamp", "Waiting passenger", "trail-path-brook-wild-meadow-1", 3)]
        [TestCase("frostveil-expanse", "supply-sled", "Shelter cook receiving the sled", "trail-path-brook-wild-meadow-1", 3)]
        [TestCase("venomfen-marsh", "medicine-landing", "Ferrier receiving medicine", "adv-research-station-resolution", 4)]
        public void WorksiteResidentIsDistinctFromNeighborAndMatchesItsDialogue(string worldId,
            string jobKey, string restoredName, string neighborNode, int variant)
        {
            using (var course = ExplorationWorldAudit.OpenCourse.Open(worldId))
            {
                var chapter = FallingStarStory.Find(worldId);
                var job = LocalAdventure.Jobs(chapter.Index).Single(task => task.Key == jobKey);
                var actors = new SerializedObject(course.Root.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                Sprite ActorBody(string location)
                {
                    var actor = Enumerable.Range(0, actors.arraySize).Select(index => actors.GetArrayElementAtIndex(index))
                        .Single(entry => entry.FindPropertyRelative("LocationId").stringValue == location);
                    var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
                    return visual.GetComponentInChildren<SpriteRenderer>(true).sprite;
                }

                var body = ActorBody(job.GiverNode);
                var neighbor = ActorBody(neighborNode);
                Assert.That(body.name, Is.EqualTo("SupportChibi" + variant));
                Assert.That(neighbor, Is.Not.Null);
                Assert.That(body, Is.Not.EqualTo(neighbor));
                var site = course.Root.transform.Find("Local restorations/" + jobKey);
                Assert.That(site.Find("Working resident").GetComponentInChildren<SpriteRenderer>(true).sprite, Is.EqualTo(body));
                Assert.That(site.Find("Restored/" + restoredName).GetComponentInChildren<SpriteRenderer>(true).sprite, Is.EqualTo(body));

                var catalog = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
                var key = "activity/" + job.Id(worldId);
                foreach (var suffix in new[] { "-offer/prompt", "-offer/response/accept", "/prompt", "/response/restore" })
                {
                    var line = catalog.Resolve(key + suffix, null, null, null).Single();
                    Assert.That(line.Speaker, Is.EqualTo(job.Speaker));
                    var portrait = catalog.PortraitFor(line);
                    Assert.That(portrait.name, Is.EqualTo("SupportPortrait" + variant));
                    Assert.That(portrait.texture, Is.SameAs(body.texture));
                }
                if (jobKey == "supply-sled")
                {
                    var emberfallCook = catalog.Characters.Single(character => character.Name == job.Speaker);
                    var emberfallLine = catalog.Resolve("activity/emberfall-peaks-local-shelter-flue-offer/prompt", null, null, null).Single();
                    Assert.That(emberfallCook.Portrait, Is.EqualTo(catalog.PortraitFor(emberfallLine)));
                    Assert.That(emberfallCook.Portrait.texture, Is.Not.SameAs(body.texture));
                }
            }
        }
    }
}
