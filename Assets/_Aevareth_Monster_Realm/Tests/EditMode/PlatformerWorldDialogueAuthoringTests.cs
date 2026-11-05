using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldDialogueAuthoringTests
    {
        [TestCase("tideglass-coast", 1)]
        [TestCase("emberfall-peaks", 2)]
        [TestCase("zephyr-heights", 3)]
        [TestCase("stormforge-reach", 4)]
        [TestCase("frostveil-expanse", 5)]
        [TestCase("dawnspire-sanctuary", 6)]
        [TestCase("umbral-hollow", 7)]
        [TestCase("venomfen-marsh", 8)]
        [TestCase("astral-reverie", 9)]
        public void EachWorldOwnsSixMatchingDialogueIdentitiesWhileSharedLiraAndVerdantStayUnchanged(string worldId, int element)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var story = ScriptableObject.CreateInstance<RealmWorldStory>();
            var catalog = ScriptableObject.CreateInstance<StoryDialogueCatalog>();
            var texture = new Texture2D(2, 2);
            var portraits = Enumerable.Range(0, 6).Select(i => Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f)).ToArray();
            try
            {
                map.Id = worldId; map.Element = (MapElement)element; map.DisplayName = worldId;
                string[] roles = { "guide", "trainer", "scholar", "witness", "sentinel", "secondary-trainer" };
                string guide = PlatformerWorldEncounterAuthoring.CharacterName(map, "guide");
                string guideFirst = guide.Split(',')[0];
                map.Nodes = new[]
                {
                    new MapNodeDefinition { Id = "keeper", Speaker = guide, Trigger = NodeTrigger.Npc, GrantedStoryFlag = "keep-promise" },
                    new MapNodeDefinition { Id = "sparring", Speaker = "A Fellow Sigil Seeker", Trigger = NodeTrigger.Trainer },
                    new MapNodeDefinition { Id = "traveler", Speaker = "A Wayfarer of " + worldId, Trigger = NodeTrigger.Npc,
                        Dialogue = "Rowan, Traveling Scholar carries the record." },
                    new MapNodeDefinition { Id = "villager", Speaker = "The Neighbor's Witness", Trigger = NodeTrigger.Npc },
                    new MapNodeDefinition { Id = "sentinel", Speaker = "The Shrine Sentinel", Trigger = NodeTrigger.Trainer },
                    new MapNodeDefinition { Id = "rival", Speaker = "Finn, Trail Trainer", Trigger = NodeTrigger.Trainer },
                    new MapNodeDefinition { Id = "lira-visit", Speaker = "Lira", Portrait = portraits[3], Trigger = NodeTrigger.Npc }
                };
                story.WorldId = worldId;
                story.Activities = new[]
                {
                    new AdventureActivity { Id = worldId + "-main-1", MapId = worldId, NodeId = "adv-main-1", Speaker = guideFirst,
                        Prompt = "The Practical Keeper offers the witness a record.", RequiredFlags = new[] { "unchanged-gate" },
                        Choices = new[] { new AdventureChoice { Id = "record", Caption = "Hear The Neighbor's Witness", Response = "The Practical Keeper agrees.",
                            GrantedFlags = new[] { "unchanged-outcome" } } } },
                    new AdventureActivity { Id = worldId + "-shared-lira", MapId = worldId, NodeId = "adv-shared-lira", Speaker = "Lira", Prompt = "The forest remembers." }
                };
                var verdantLine = new DialogueLine { Speaker = "Rowan, Traveling Scholar", Text = "Rowan, Traveling Scholar carries the Verdant record.", Portrait = portraits[4] };
                var liraLine = new DialogueLine { Speaker = "Lira", Text = "The forest remembers.", Portrait = portraits[3] };
                catalog.Conversations = new[]
                {
                    new StoryConversation { Key = "node/" + worldId + "/traveler/base", Lines = new[] {
                        new DialogueLine { Speaker = "Rowan, Traveling Scholar", Text = "Rowan, Traveling Scholar carries the record." } } },
                    new StoryConversation { Key = "activity/" + worldId + "-main-1/prompt", Lines = new[] { new DialogueLine { Speaker = guideFirst, Text = "Read the record." } } },
                    new StoryConversation { Key = "node/verdant-reach/traveler/base", Lines = new[] { verdantLine } },
                    new StoryConversation { Key = "activity/" + worldId + "-shared-lira/prompt", Lines = new[] { liraLine } }
                };
                string verdantBefore = JsonUtility.ToJson(catalog.Conversations[2]);
                string liraBefore = JsonUtility.ToJson(liraLine);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureDialogue(map, story, catalog, portraits[0], portraits[1], portraits.Skip(2).ToArray()), Is.True);
                Assert.That(map.Nodes.Take(6).Select(node => node.Speaker).Distinct().Count(), Is.EqualTo(6));
                for (int i = 0; i < roles.Length; i++)
                {
                    Assert.That(map.Nodes[i].Speaker, Is.EqualTo(PlatformerWorldEncounterAuthoring.CharacterName(map, roles[i])));
                    Assert.That(map.Nodes[i].Portrait, Is.SameAs(portraits[i]));
                    Assert.That(PlatformerWorldEncounterAuthoring.CharacterRole(map, map.Nodes[i].Speaker, map.Nodes[i].Id), Is.EqualTo(roles[i]));
                    Assert.That(catalog.PortraitFor(new DialogueLine { Speaker = map.Nodes[i].Speaker }), Is.SameAs(portraits[i]));
                }
                Assert.That(map.Nodes[0].GrantedStoryFlag, Is.EqualTo("keep-promise"));
                Assert.That(story.Activities[0].Speaker, Is.EqualTo(guide));
                Assert.That(story.Activities[0].RequiredFlags, Is.EqualTo(new[] { "unchanged-gate" }));
                Assert.That(story.Activities[0].Choices[0].Id, Is.EqualTo("record"));
                Assert.That(story.Activities[0].Choices[0].GrantedFlags, Is.EqualTo(new[] { "unchanged-outcome" }));
                Assert.That(story.Activities[0].Prompt, Does.Contain(PlatformerWorldEncounterAuthoring.CharacterName(map, "trainer")));
                Assert.That(map.Nodes[2].Dialogue, Does.Contain(PlatformerWorldEncounterAuthoring.CharacterName(map, "scholar")));
                Assert.That(catalog.Conversations[0].Lines[0].Portrait, Is.SameAs(portraits[2]));
                Assert.That(catalog.Conversations[1].Lines[0].Portrait, Is.SameAs(portraits[0]));
                Assert.That(JsonUtility.ToJson(catalog.Conversations[2]), Is.EqualTo(verdantBefore));
                Assert.That(JsonUtility.ToJson(liraLine), Is.EqualTo(liraBefore));
                Assert.That(map.Nodes[6].Speaker, Is.EqualTo("Lira"));
                Assert.That(map.Nodes[6].Portrait, Is.SameAs(portraits[3]));
                string mapBefore = EditorJsonUtility.ToJson(map), storyBefore = EditorJsonUtility.ToJson(story), catalogBefore = EditorJsonUtility.ToJson(catalog);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureDialogue(map, story, catalog, portraits[0], portraits[1], portraits.Skip(2).ToArray()), Is.False);
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(mapBefore));
                Assert.That(EditorJsonUtility.ToJson(story), Is.EqualTo(storyBefore));
                Assert.That(EditorJsonUtility.ToJson(catalog), Is.EqualTo(catalogBefore));
            }
            finally
            {
                Object.DestroyImmediate(map); Object.DestroyImmediate(story); Object.DestroyImmediate(catalog);
                foreach (var sprite in portraits) Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
