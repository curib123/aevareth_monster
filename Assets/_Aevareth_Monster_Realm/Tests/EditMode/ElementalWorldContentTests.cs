using System;
using System.Collections.Generic;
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
        public void SelectedSavedWorldKeepsItsFinalBossAndOnlyAnAllowedHiddenLegendary()
        {
            string worldId = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (string.IsNullOrWhiteSpace(worldId))
                Assert.Ignore("Set AEVARETH_AUTHOR_WORLD to validate one completed successor world.");
            string[] worlds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach",
                "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };
            string[] guardians = { "tuskroot", "tideclaw", "pyrekit", "zephmoth", "voltalet", "snowlet",
                "prismwyr", "vesperbat", "venslug", "somni" };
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
            int guardianIndex = Array.IndexOf(mandatory, boss.AdventureId);
            Assert.That(guardianIndex, Is.InRange(1, mandatory.Length - 2), "The Guardian is a main-story battle followed by its closing story step.");
            var guardianActivity = catalog.FindActivity(boss.AdventureId);
            Assert.That(guardianActivity, Is.Not.Null);
            Assert.That(guardianActivity.MapId, Is.EqualTo(worldId));
            Assert.That(guardianActivity.NodeId, Is.EqualTo(boss.Id));
            Assert.That(guardianActivity.Kind, Is.EqualTo(AdventureKind.Challenge));
            Assert.That(boss.AdventureRequiredFlags, Is.EquivalentTo(guardianActivity.RequiredFlags),
                "The saved Guardian must use its canonical activity's pre-battle gate.");
            var mainByFlag = mandatory.ToDictionary(AdventureFlags.Done, activityId => activityId);
            var prerequisites = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>(boss.AdventureRequiredFlags);
            Assert.That(pending, Is.Not.Empty);
            while (pending.Count > 0)
            {
                string flag = pending.Pop();
                Assert.That(mainByFlag.ContainsKey(flag), Is.True, flag + " must name a canonical main-story activity.");
                string activityId = mainByFlag[flag];
                int activityIndex = Array.IndexOf(mandatory, activityId);
                Assert.That(activityIndex, Is.LessThan(guardianIndex), "The Guardian cannot require its own victory or a later celebration.");
                if (!prerequisites.Add(activityId)) continue;
                var activity = catalog.FindActivity(activityId);
                Assert.That(activity, Is.Not.Null, activityId);
                Assert.That(activity.MapId, Is.EqualTo(worldId), activityId);
                foreach (string dependency in activity.RequiredFlags ?? Array.Empty<string>())
                {
                    Assert.That(mainByFlag.ContainsKey(dependency), Is.True, dependency);
                    Assert.That(Array.IndexOf(mandatory, mainByFlag[dependency]), Is.LessThan(activityIndex), "Story prerequisites must precede their activity.");
                    pending.Push(dependency);
                }
            }
            Assert.That(prerequisites, Is.EquivalentTo(mandatory.Take(guardianIndex)),
                "The terminal pre-battle gate must retain every earlier main-story step through its dependency chain.");
            var guardian = boss.TrainerMonster;
            Assert.That(guardian, Is.Not.Null);
            Assert.That(guardian.Id, Is.EqualTo(guardians[index]));
            Assert.That(guardian.Type, Is.EqualTo(MonsterType.Common));
            Assert.That(guardian.Element, Is.EqualTo(map.Element));
            Assert.That(guardian, Is.SameAs(map.EncounterPool.Last()));
            Assert.That(guardian.EvolutionFront, Has.Length.EqualTo(5));
            Assert.That(guardian.EvolutionBack, Has.Length.EqualTo(5));
            int stage = guardian.GetEvolutionStage(boss.Level);
            Assert.That(guardian.GetFrontForLevel(boss.Level), Is.SameAs(guardian.EvolutionFront[stage - 1]));
            Assert.That(guardian.GetBackForLevel(boss.Level), Is.SameAs(guardian.EvolutionBack[stage - 1]));
            var secrets = map.Nodes.Where(node => node != null && node.Trigger == NodeTrigger.Wild &&
                (node.WildPool ?? Array.Empty<MonsterDefinition>()).Any(monster => monster != null && monster.Type == MonsterType.Legendary)).ToArray();
            if (map.Element != MapElement.Grass && map.Element != MapElement.Water && map.Element != MapElement.Dark)
            {
                Assert.That(secrets, Is.Empty);
                var removed = map.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(worldId));
                Assert.That(removed.Trigger, Is.EqualTo(NodeTrigger.None));
                Assert.That(removed.WildPool, Is.Empty);
                Assert.That(removed.Legendary, Is.False);
                return;
            }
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
