using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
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
    }
}
