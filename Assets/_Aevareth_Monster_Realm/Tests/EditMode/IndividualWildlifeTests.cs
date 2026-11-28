using System;
using System.IO;
using System.Linq;
using System.Reflection;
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



        [TestCase(NodeTrigger.Wild, WildRespawnPolicy.Once)]
        [TestCase(NodeTrigger.Wild, WildRespawnPolicy.Revisit)]
        [TestCase(NodeTrigger.Wild, WildRespawnPolicy.Cooldown)]
        [TestCase(NodeTrigger.Trainer, WildRespawnPolicy.Cooldown)]
        [TestCase(NodeTrigger.Trainer, WildRespawnPolicy.RepeatableTraining)]
        public void StandaloneEncounterRespawnsOnlyAtItsConfiguredBoundary(NodeTrigger trigger, WildRespawnPolicy policy)
        {
            string directory = Path.Combine(Path.GetTempPath(), "AevarethRespawn", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var other = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("Respawn test course");
            ownerObject.SetActive(false);
            DateTime now = new DateTime(2030, 2, 1, 0, 0, 0, DateTimeKind.Utc);
            try
            {
                monster.Id = "respawn-monster"; monster.MaxHp = 20; monster.Attack = 5;
                map.Id = "respawn-test"; other.Id = "other-respawn-test";
                var encounter = new MapNodeDefinition
                {
                    Id = "encounter", Trigger = trigger, FixedMonster = monster, TrainerMonster = monster,
                    StandaloneGameplay = true, RespawnPolicy = policy, RespawnCooldownSeconds = 30,
                    RewardCoins = 7
                };
                var road = new MapNodeDefinition { Id = "road" };
                map.Nodes = new[] { encounter, road };
                other.Nodes = new[] { new MapNodeDefinition { Id = "entry" } };
                WorldSession Open() => new WorldSession(path, () => now) { ExplorationContent = false };
                var session = Open();
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                Assert.That(session.VisitNode(map, encounter.Id, 1), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                session.CancelEncounter();
                Assert.That(session.VisitNode(map, encounter.Id, 2), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                Assert.That(session.ResolveEncounter(false, false), Is.True, session.LastError);
                Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, encounter.Id), Is.Zero);
                Assert.That(session.VisitNode(map, encounter.Id, 3), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                Assert.That(session.ResolveEncounter(true, false), Is.True, session.LastError);
                Assert.That(session.Progress.GetWildEncounterGeneration(map.Id, encounter.Id), Is.EqualTo(1));
                Assert.That(session.Progress.Coins, Is.EqualTo(7));

                Assert.That(session.TryBeginPlatformerTravel(map, road.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                Assert.That(session.TryBeginPlatformerTravel(map, encounter.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                session = Open();
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                bool repeatable = policy == WildRespawnPolicy.RepeatableTraining;
                Assert.That(session.HasNodeEvent(map, encounter), Is.EqualTo(repeatable),
                    "Local movement and reopening the saved course must preserve the encounter policy.");
                if (policy == WildRespawnPolicy.Cooldown)
                {
                    var actorObject = new GameObject("Cooldown actor");
                    actorObject.transform.SetParent(ownerObject.transform);
                    var collider = actorObject.AddComponent<BoxCollider2D>();
                    var owner = ownerObject.AddComponent<WorldMapScreen>();
                    var presenter = ownerObject.AddComponent<PlatformerStoryPresentation>();
                    const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(WorldMapScreen).GetField("_session", fields).SetValue(owner, session);
                    typeof(WorldMapScreen).GetField("_currentMap", fields).SetValue(owner, map);
                    typeof(PlatformerStoryPresentation).GetField("_owner", fields).SetValue(presenter, owner);
                    typeof(PlatformerStoryPresentation).GetField("_actors", fields).SetValue(presenter,
                        new[] { new PlatformerStoryPresentation.Actor { WorldId = map.Id, LocationId = encounter.Id,
                            Visual = actorObject, Trigger = collider } });
                    var refresh = typeof(PlatformerStoryPresentation).GetMethod("Refresh", fields);
                    Assert.That(session.TryEnterWorld(other) && session.TryEnterWorld(map), Is.True, session.LastError);
                    now = now.AddSeconds(29);
                    refresh.Invoke(presenter, null);
                    Assert.That(actorObject.activeSelf || collider.enabled, Is.False);
                    now = now.AddSeconds(1);
                    refresh.Invoke(presenter, null);
                    Assert.That(actorObject.activeSelf && collider.enabled, Is.True);
                }
                Assert.That(session.TryEnterWorld(other) && session.TryEnterWorld(map), Is.True, session.LastError);
                Assert.That(session.HasNodeEvent(map, encounter), Is.EqualTo(policy != WildRespawnPolicy.Once));
                Assert.That(session.Progress.Coins, Is.EqualTo(7));
            }
            finally
            {
                Object.DestroyImmediate(ownerObject); Object.DestroyImmediate(monster);
                Object.DestroyImmediate(other); Object.DestroyImmediate(map);
                foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
}
