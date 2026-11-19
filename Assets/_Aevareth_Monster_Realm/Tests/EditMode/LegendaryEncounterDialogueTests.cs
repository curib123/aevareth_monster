using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class LegendaryEncounterDialogueTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void EncounterUsesItsAuthoredDiscoveryAndCaptureHintOnlyForHiddenLegendary(bool legendary)
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Encounter dialogue owner"); ownerObject.SetActive(false);
            var dialogueObject = Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"));
            try
            {
                enemy.Id = "dialogue-enemy"; enemy.DisplayName = "Ember Witness"; enemy.Element = MapElement.Fire;
                enemy.MaxHp = 80; enemy.Attack = 12; enemy.Front = CommerceCatalog.Load().FindItem("prism-fire").Icon;
                enemy.Type = legendary ? MonsterType.Legendary : MonsterType.Common;
                enemy.AcquisitionMethods = legendary ? MonsterAcquisitionMethods.SecretEncounter : MonsterAcquisitionMethods.WildEncounter;
                map.Id = "discovery-dialogue"; map.EncounterPool = new[] { enemy };
                map.Nodes = new[] { new MapNodeDefinition { Id = "secret", Trigger = NodeTrigger.Wild, WildPool = new[] { enemy },
                    Dialogue = "The sleeping embers gather beneath the broken arch.", Level = 12 } };
                var session = new WorldSession(); session.SelectMap(map);
                Assert.That(session.VisitNode(map, "secret", 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                var dialogue = dialogueObject.GetComponent<StoryDialogueView>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map); Set(owner, "_pendingNode", map.Nodes[0]);
                Set(owner, "_storyDialogue", dialogue);
                typeof(WorldMapScreen).GetMethod("ShowEncounter", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);
                Assert.That(dialogue.IsOpen, Is.True);
                if (legendary)
                {
                    Assert.That(dialogue.CurrentText, Does.StartWith(map.Nodes[0].Dialogue));
                    Assert.That(dialogue.CurrentText, Does.Contain("1% of its maximum HP or less")
                        .And.Contain("round up").And.Contain("Fire Prism").And.Contain("revisit this world"));
                }
                else Assert.That(dialogue.CurrentText, Does.StartWith("A wild Ember Witness appeared!").And.Not.Contain("maximum HP"));
                var portrait = typeof(StoryDialogueView).GetField("_portrait", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialogue) as Image;
                Assert.That(portrait.sprite, Is.SameAs(enemy.Front));
                Assert.That(session.Encounter, Is.Not.Null, "The existing battle acknowledgement must remain pending.");
            }
            finally
            {
                Object.DestroyImmediate(dialogueObject); Object.DestroyImmediate(ownerObject);
                Object.DestroyImmediate(map); Object.DestroyImmediate(enemy);
            }
        }
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
