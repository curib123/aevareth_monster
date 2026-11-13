using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerObjectivePanelTests
    {
        [Test]
        public void PanelUsesCurrentWorldAndRefreshesFromSavedStoryProgress()
        {
            var root = new GameObject("Objective test");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.DisplayName = "Verdant Reach";
                var session = new WorldSession();
                var owner = root.AddComponent<WorldMapScreen>();
                SetField(owner, "_currentMap", map);
                SetField(owner, "_session", session);
                var panel = root.AddComponent<PlatformerObjectivePanel>();
                var worldName = new GameObject("World name").AddComponent<Text>();
                var objective = new GameObject("Objective").AddComponent<Text>();
                worldName.transform.SetParent(root.transform);
                objective.transform.SetParent(root.transform);
                SetField(panel, "_worldName", worldName);
                SetField(panel, "_objective", objective);

                panel.Bind(owner);
                Assert.That(worldName.text, Is.EqualTo("Verdant Reach"));
                Assert.That(objective.text, Is.EqualTo("Meet Lira at the village edge."));

                var grant = typeof(WorldProgress).GetMethod("GrantStoryFlag", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (var beat in FallingStarStory.Find("verdant-reach").Beats.Take(5))
                    grant.Invoke(session.Progress, new object[] { AdventureFlags.Done(beat.Id) });
                panel.Refresh();
                Assert.That(objective.text, Does.Contain("Crown Guardian"));
                Assert.That(objective.text, Does.Not.Contain("Lira"));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(map);
            }
        }

        [Test]
        public void ObjectiveCompactsGenericJournalClueWithoutDroppingOtherDirections()
        {
            var format = typeof(PlatformerObjectivePanel).GetMethod("ActionText", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(format.Invoke(null, new object[]
            {
                "A woodland chapter · The Evidence. Follow its clue in the Journey Journal."
            }), Is.EqualTo("The Evidence · check the Journal."));
            Assert.That(format.Invoke(null, new object[]
            {
                "Concord Homecoming — all ten guardians have answered. Follow the passage back to Verdant Reach."
            }), Is.EqualTo("all ten guardians have answered. Follow the passage back to Verdant Reach."));
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
