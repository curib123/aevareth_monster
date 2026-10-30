using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerInteractionReplayTests
    {
        [Test]
        public void OrdinaryWaypointsSaveArrivalWithoutStartingAnInteraction()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                map.Id = "quiet-path-test";
                var entry = new MapNodeDefinition { Id = "entry", Trigger = NodeTrigger.None, AllowReplay = false };
                var path = new MapNodeDefinition { Id = "path", Trigger = NodeTrigger.None, AllowReplay = false };
                map.Nodes = new[] { entry, path };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, entry.Id, 1), Is.EqualTo(NodeVisitResult.Empty));
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var method = typeof(WorldMapScreen).GetMethod("TryEnterPlatformerLocation", new[] {
                    typeof(string), typeof(string), typeof(bool).MakeByRefType() });
                Assert.That(method, Is.Not.Null, "The trigger must know whether arrival opened an interaction.");
                var args = new object[] { path.Id, null, false };
                Assert.That(method.Invoke(owner, args), Is.True);
                Assert.That(args[2], Is.False, "A plain path must not interrupt walking.");
                Assert.That(session.Progress.HasCompleted(map.Id, path.Id), Is.True);
                Assert.That(session.GetCurrentNode(map), Is.SameAs(path));
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [Test]
        public void FinishedNpcDoesNotReopenUntilAnotherStoryPhaseIsReady()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                map.Id = "platformer-replay-test";
                var keeper = new MapNodeDefinition { Id = "keeper", Trigger = NodeTrigger.Npc, AllowReplay = true };
                map.Nodes = new[] { keeper };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.CompleteNode(map, keeper), Is.True);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session);
                Set(owner, "_currentMap", map);

                Assert.That(owner.TryEnterPlatformerLocation("keeper", null, out bool completedInteraction), Is.True);
                Assert.That(completedInteraction, Is.False);
                Assert.That(owner.PendingNode, Is.Null, "Walking past a completed NPC must not reopen dialogue.");

                keeper.StoryPhases = new[] { new NodeStoryPhase { Id = "new-event", GrantedStoryFlag = "new-event-done" } };
                Assert.That(owner.TryEnterPlatformerLocation("keeper", null, out bool newInteraction), Is.True);
                Assert.That(newInteraction, Is.True);
                Assert.That(owner.PendingNode, Is.SameAs(keeper), "A newly available story phase must remain accessible.");
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(map); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ResolvedWildEncounterReturnsOnlyAfterLeavingTheLocation(bool capture)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                monster.Id = "test-wild";
                monster.DisplayName = "Test wild";
                map.Id = "platformer-wild-test";
                var entry = new MapNodeDefinition { Id = "entry", Trigger = NodeTrigger.None, AllowReplay = false };
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster }, AllowReplay = true };
                map.Nodes = new[] { entry, wild };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, "entry", 1), Is.EqualTo(NodeVisitResult.Empty));
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session);
                Set(owner, "_currentMap", map);

                Assert.That(owner.TryEnterPlatformerLocation("wild"), Is.True);
                Assert.That(session.Encounter, Is.Not.Null);
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.True);
                Assert.That(owner.TryEnterPlatformerLocation("wild", null, out bool immediateInteraction), Is.True);
                Assert.That(immediateInteraction, Is.False);
                Assert.That(session.Encounter, Is.Null, "The resolved encounter must not restart immediately.");

                Assert.That(owner.TryEnterPlatformerLocation("entry"), Is.True);
                Assert.That(owner.TryEnterPlatformerLocation("wild", null, out bool newInteraction), Is.True);
                Assert.That(newInteraction, Is.True);
                Assert.That(session.Encounter, Is.Not.Null, "Returning to the habitat must allow a new encounter.");
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReturningToAWorldPermitsANewEncounterAtItsSavedHabitat(bool capture)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var other = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                monster.Id = "test-wild-return";
                map.Id = "platformer-world-return";
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster }, AllowReplay = true };
                map.Nodes = new[] { wild };
                other.Id = "platformer-other-world";
                other.Nodes = new[] { new MapNodeDefinition { Id = "entry" } };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, wild.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                session.SelectMap(other);
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                Assert.That(owner.TryEnterPlatformerLocation(wild.Id), Is.True);
                Assert.That(session.Encounter, Is.Not.Null);
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(other); Object.DestroyImmediate(map); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FreshSameWorldEntryResetsWildlifeButDirectBattleReturnDoesNot(bool capture)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                monster.Id = "same-world-wild";
                map.Id = "same-world-return";
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster }, AllowReplay = true };
                map.Nodes = new[] { wild };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, wild.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                int coins = session.Progress.Coins;
                session.SelectMap(map);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.True, "An ordinary same-map selection is not a fresh visit.");
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var prepare = typeof(WorldMapScreen).GetMethod("PrepareExplorationEntry", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(prepare, Is.Not.Null, "Fresh world entry must be distinguishable from a direct battle return.");
                Assert.That(prepare.Invoke(owner, new object[] { true }), Is.True);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.True);
                Assert.That(owner.TryEnterPlatformerLocation(wild.Id), Is.True);
                Assert.That(session.Encounter, Is.Null);

                Assert.That(prepare.Invoke(owner, new object[] { false }), Is.True);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.False);
                Assert.That(session.Progress.HasCompleted(map.Id, wild.Id), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(coins));
                if (capture) Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(monster.Id));
                Assert.That(owner.TryEnterPlatformerLocation(wild.Id), Is.True);
                Assert.That(session.Encounter, Is.Not.Null);
                Assert.That(prepare.Invoke(owner, new object[] { false }), Is.False, "A pending encounter cannot be reset.");
                Assert.That(session.Encounter, Is.Not.Null);
            }
            finally { Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster); Object.DestroyImmediate(map); }
        }

        [Test]
        public void FailedWorldEntryKeepsThePreviousEncounterState()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id = "failed-entry-wild";
                map.Id = "failed-world-entry";
                var wild = new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { monster } };
                map.Nodes = new[] { wild };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, wild.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, false), Is.True);
                var before = session.Progress;
                Set(session, "_loadError", "Simulated save failure");
                Assert.That(session.TryEnterWorld(map), Is.False);
                Assert.That(session.Progress, Is.SameAs(before));
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.True);
                Assert.That(session.LastError, Is.EqualTo("Simulated save failure"));
            }
            finally { Object.DestroyImmediate(monster); Object.DestroyImmediate(map); }
        }

        [Test]
        public void MissingWorldCannotBeginAVisit()
        {
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            try
            {
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", new WorldSession());
                var prepare = typeof(WorldMapScreen).GetMethod("PrepareExplorationEntry", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(prepare.Invoke(owner, new object[] { false }), Is.False);
                Assert.That(prepare.Invoke(owner, new object[] { true }), Is.False);
            }
            finally { Object.DestroyImmediate(ownerObject); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
