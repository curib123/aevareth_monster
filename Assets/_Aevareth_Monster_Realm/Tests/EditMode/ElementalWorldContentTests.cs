using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalWorldContentTests
    {
        [Test]
        public void SelectedSavedWorldHasItsCanonicalFinalGuardianAndOneExplorableHiddenLegendary()
        {
            string worldId = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (string.IsNullOrWhiteSpace(worldId))
                Assert.Ignore("Set AEVARETH_AUTHOR_WORLD to validate one completed successor world.");
            string[] worlds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach",
                "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
            string[] guardians = { "oakwarden", "abysswarden", "emberwarden", "galewarden", "stormwarden", "glacierwarden",
                "dawnwarden", "duskwarden", "thornwarden", "mindwarden" };
            string[] legendaries = { "kodorei", "selendra", "fengyra", "garuvia", "raijun", "skadyr", "simuriel", "sphyris", "naginara", "quetzelle" };
            int index = Array.IndexOf(worlds, worldId);
            Assert.That(index, Is.GreaterThan(0), "Successor validation preserves Verdant Reach's existing dedicated fixtures.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worldId + ".asset");
            Assert.That(map, Is.Not.Null);
            Assert.That(map.Id, Is.EqualTo(worldId));
            Assert.That(map.Element, Is.EqualTo((MapElement)index));
            Assert.That(map.RequiredWorldId, Is.EqualTo(worlds[index - 1]));
            Assert.That(map.RequiredWorldNodeId, Is.EqualTo("guardian"));
            var catalog = RealmAdventureCatalog.Load();
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.IsWorldStoryValid(worldId), Is.True);
            var bosses = map.Nodes.Where(node => node != null && node.Trigger == NodeTrigger.Boss).ToArray();
            Assert.That(bosses, Has.Length.EqualTo(1));
            var boss = bosses[0];
            Assert.That(boss.Id, Is.EqualTo("guardian"));
            Assert.That(boss.IsStory, Is.True);
            Assert.That(boss.Level, Is.EqualTo(Math.Min(99, 12 + index * 10)));
            Assert.That(boss.RewardCoins, Is.EqualTo(250));
            Assert.That(boss.PrerequisiteNodeIds, Does.Contain("shrine"));
            Assert.That(boss.RequiredStoryFlag, Is.EqualTo(worldId + "-shrine"));
            var mandatory = catalog.Chapters.Where(chapter => chapter.MapId == worldId)
                .SelectMany(chapter => chapter.MainActivityIds ?? Array.Empty<string>()).Distinct().ToArray();
            Assert.That(mandatory, Is.Not.Empty);
            foreach (string activityId in mandatory)
                Assert.That(boss.AdventureRequiredFlags, Does.Contain(AdventureFlags.Done(activityId)), activityId);
            var guardian = boss.TrainerMonster;
            Assert.That(guardian, Is.Not.Null);
            Assert.That(guardian.Id, Is.EqualTo(guardians[index]));
            Assert.That(guardian.Type, Is.EqualTo(MonsterType.AncientGuardian));
            Assert.That(guardian.Element, Is.EqualTo(map.Element));
            Assert.That(guardian.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.GuardianVictory));
            Assert.That(guardian.LockedEvolutionStage, Is.EqualTo(5));
            Assert.That(guardian.AcquiredLevelOverride, Is.EqualTo(1));
            Assert.That(guardian.EncounterLevelOverride, Is.EqualTo(0));
            Assert.That(guardian.EvolutionFront, Has.Length.EqualTo(5));
            Assert.That(guardian.EvolutionBack, Has.Length.EqualTo(5));
            Assert.That(guardian.GetFrontForLevel(boss.Level), Is.SameAs(guardian.EvolutionFront[4]));
            Assert.That(guardian.GetBackForLevel(boss.Level), Is.SameAs(guardian.EvolutionBack[4]));
            var secrets = map.Nodes.Where(node => node != null && node.Trigger == NodeTrigger.Wild &&
                (node.WildPool ?? Array.Empty<MonsterDefinition>()).Any(monster => monster != null && monster.Type == MonsterType.Legendary)).ToArray();
            Assert.That(secrets, Has.Length.EqualTo(1), "Existing postgame native-species investigations remain separate from the canonical hidden Legendary.");
            var hidden = secrets[0];
            Assert.That(hidden.Id, Is.EqualTo(PlatformerWorldEncounterAuthoring.SecretLocationId(worldId)));
            Assert.That(hidden.HideUntilUnlocked && hidden.Legendary && hidden.AllowReplay, Is.True);
            Assert.That(hidden.IsStory, Is.False);
            Assert.That(hidden.PrerequisiteNodeIds, Is.EqualTo(new[] { "wild-ruins" }));
            Assert.That(hidden.Level, Is.EqualTo(1));
            Assert.That(hidden.WildPool, Has.Length.EqualTo(1));
            var legendary = hidden.WildPool[0];
            Assert.That(legendary.Id, Is.EqualTo(legendaries[index]));
            Assert.That(legendary.Element, Is.EqualTo(map.Element));
            Assert.That(legendary.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.SecretEncounter));
            Assert.That(legendary.EncounterLevelOverride, Is.EqualTo(1));
            Assert.That(legendary.AcquiredLevelOverride, Is.EqualTo(1));
            var isolated = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var milestone = new MapNodeDefinition { Id = "wild-ruins", Trigger = NodeTrigger.None };
                isolated.Id = "elemental-secret-validation"; isolated.Nodes = new[] { milestone, hidden };
                var world = new WorldSession(); world.SelectMap(isolated);
                Assert.That(world.CanReachPlatformerLocation(isolated, hidden, out _), Is.False);
                Assert.That(world.CompleteNode(isolated, milestone), Is.True);
                Assert.That(world.CanReachPlatformerLocation(isolated, hidden, out _), Is.True);
                Assert.That(world.TryBeginPlatformerTravel(isolated, hidden.Id), Is.True);
                Assert.That(world.ArriveAtNode(), Is.True);
                Assert.That(world.VisitNode(isolated, hidden.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(world.Encounter.Enemy, Is.SameAs(legendary));
                Assert.That(world.Encounter.Level, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(isolated); }
        }
    }
}
