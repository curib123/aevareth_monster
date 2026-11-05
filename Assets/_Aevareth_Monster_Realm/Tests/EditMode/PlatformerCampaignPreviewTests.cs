using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerCampaignPreviewTests
    {
        [Test]
        public void DefaultSelectionRetainsEveryWorldAndBothOriginalViews()
        {
            Assert.That(Invoke<string[]>("SelectWorlds", new object[] { null }), Is.EqualTo(RealmAdventureContent.WorldIds));
            Assert.That(Invoke<string[]>("SelectLabels", new object[] { null }), Is.EqualTo(new[] { "arrival", "main" }));
        }

        [Test]
        public void SelectedWorldCannotAccidentallyCaptureAnotherWorld()
        {
            Assert.That(Invoke<string[]>("SelectWorlds", " tideglass-coast "), Is.EqualTo(new[] { "tideglass-coast" }));
            Assert.Throws<InvalidOperationException>(() => Invoke<string[]>("SelectWorlds", "unknown-world"));
        }

        [Test]
        public void RequestedLocationsSupportAliasesAndExactCheckpointsWithoutDuplicateImages()
        {
            Assert.That(Invoke<string[]>("SelectLabels", "arrival, main;secret\nguardian\tkeeper arrival"),
                Is.EqualTo(new[] { "arrival", "main", "secret", "guardian", "keeper" }));
            Assert.Throws<InvalidOperationException>(() => Invoke<string[]>("SelectLabels", "../guardian"));
            Assert.Throws<InvalidOperationException>(() => Invoke<string[]>("SelectLabels", ",,;;"));
        }

        [Test]
        public void SecretAndGuardianAliasesChooseTheWorldsActualEncounterRatherThanTheOrdinaryHabitat()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            var ordinary = ScriptableObject.CreateInstance<MonsterDefinition>();
            var legendary = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                map.Id = "preview-world";
                legendary.Type = MonsterType.Legendary;
                map.Nodes = new[]
                {
                    new MapNodeDefinition { Id = "arrival" },
                    new MapNodeDefinition { Id = "ordinary-native", Trigger = NodeTrigger.Wild, Legendary = true, WildPool = new[] { ordinary } },
                    new MapNodeDefinition { Id = "hidden-ledge", Trigger = NodeTrigger.Wild, Legendary = true, WildPool = new[] { legendary } },
                    new MapNodeDefinition { Id = "final-sanctum", Trigger = NodeTrigger.Boss },
                    new MapNodeDefinition { Id = "middle-evidence" }
                };
                catalog.Chapters = new[] { new RealmChapter { MapId = map.Id, MainActivityIds = new[] { "first", "middle", "last" } } };
                catalog.Activities = new[] { new AdventureActivity { Id = "middle", MapId = map.Id, NodeId = "middle-evidence" } };
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, "secret"), Is.EqualTo("hidden-ledge"));
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, "guardian"), Is.EqualTo("final-sanctum"));
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, "main"), Is.EqualTo("middle-evidence"));
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, "arrival"), Is.EqualTo("arrival"));
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, "hidden-ledge"), Is.EqualTo("hidden-ledge"));
                Assert.Throws<InvalidOperationException>(() => Invoke<string>("ResolveLocation", map, catalog, "unbuilt-ledge"));
                map.Nodes = map.Nodes.Where(node => node.Id != "hidden-ledge").ToArray();
                Assert.Throws<InvalidOperationException>(() => Invoke<string>("ResolveLocation", map, catalog, "secret"));
            }
            finally
            {
                Object.DestroyImmediate(map);Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(ordinary);Object.DestroyImmediate(legendary);
            }
        }

        [TestCase("scholar")][TestCase("witness")][TestCase("sentinel")][TestCase("secondary-trainer")]
        public void CharacterAliasesUseRegionalIdentityInsteadOfAssumingACommonNodeId(string role)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            try
            {
                map.Id = "stormforge-reach"; map.Element = MapElement.Electric;
                map.Nodes = new[] { new MapNodeDefinition { Id = "shared-guide", Speaker = "Lira" },
                    new MapNodeDefinition { Id = "circuit-note", AdventureId = "regional-note" } };
                catalog.Activities = new[] { new AdventureActivity { Id = "regional-note", MapId = map.Id,
                    NodeId = "circuit-note", Speaker = PlatformerWorldEncounterAuthoring.CharacterName(map, role) } };
                Assert.That(Invoke<string>("ResolveLocation", map, catalog, role), Is.EqualTo("circuit-note"));
                Assert.Throws<InvalidOperationException>(() => Invoke<string>("ResolveLocation", map, catalog, "villager"));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(catalog); }
        }

        private static T Invoke<T>(string method, params object[] arguments)
        {
            try
            {
                return (T)typeof(PlatformerCampaignPreview).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, arguments);
            }
            catch (TargetInvocationException error) { throw error.InnerException; }
        }
    }
}
