using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class IndividualWildlifeTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void TerminalIndividualKeepsItsSpeciesAndSingleOutcomeAcrossReentryAndDisk(bool capture)
        {
            string directory = Path.Combine(Path.GetTempPath(), "AevarethIndividualWildlife", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var a = ScriptableObject.CreateInstance<MonsterDefinition>();
            var b = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                a.Id = "fern"; b.Id = "moss"; map.Id = "individual-test";
                var wild = new MapNodeDefinition { Id = "fern-pool", Trigger = NodeTrigger.Wild, AllowReplay = false, RewardCoins = 7 };
                var other = new MapNodeDefinition { Id = "other-pool", Trigger = NodeTrigger.Wild, AllowReplay = false };
                map.Nodes = new[] { wild, other }; map.EncounterPool = new[] { a, b };
                var session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                var original = session.GetWildPreview(map, wild, 10);
                Assert.That(session.VisitNode(map, wild.Id, 20), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.Encounter.Enemy, Is.SameAs(original));
                session.CancelEncounter();
                session = new WorldSession(path);
                Assert.That(session.VisitNode(map, wild.Id, 321), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.Encounter.Enemy, Is.SameAs(original));
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                Assert.That(session.ResolveEncounter(true, capture), Is.False);
                session = new WorldSession(path);
                Assert.That(session.TryEnterWorld(map), Is.True);
                Assert.That(session.Progress.GetIndividualOutcome(map.Id, wild.Id), Is.EqualTo(capture ? WildOutcome.Captured : WildOutcome.Defeated));
                Assert.That(session.HasNodeEvent(map, wild), Is.False);
                Assert.That(session.VisitNode(map, wild.Id, 234), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(session.HasNodeEvent(map, other), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(7));
                Assert.That(session.CompleteNode(map, other), Is.True, session.LastError);
                session = new WorldSession(path);
                Assert.That(session.Progress.GetIndividualOutcome(map.Id, other.Id), Is.EqualTo(WildOutcome.PreviouslyResolved),
                    "A legacy completed checkpoint can record an unknown historical outcome.");
                Assert.That(session.HasNodeEvent(map, other), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(map);
                if (File.Exists(path)) File.Delete(path);
                foreach (var backup in Directory.GetFiles(directory)) File.Delete(backup);
                Directory.Delete(directory);
            }
        }



        private static string[] Worlds => RealmAdventureContent.WorldIds;
    }
}
