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
