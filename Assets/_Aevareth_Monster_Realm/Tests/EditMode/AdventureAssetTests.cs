using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdventureAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };

        [Test]
        public void WorldCatalogMonsterTexturesHaveBoundedAndroidMemory()
        {
            ValidationSession.RequireSafeStorage();
            var textures = AssetDatabase.GetDependencies(Root + "/Scenes/World Map/World Map.unity", true)
                .Where(path => path.StartsWith(Root + "/Art/Monsters/", System.StringComparison.Ordinal) && path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                .ToArray();
            int canonicalForms = ElementalWorldContent.ReadProductionMonsters().Sum(monster => monster.finalStage);
            Assert.That(textures.Length, Is.GreaterThanOrEqualTo(canonicalForms),
                "The world catalog must retain at least one canonical texture per produced form.");
            foreach (string path in textures)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null, path);
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.That(android.overridden, Is.True, path);
                Assert.That(android.maxTextureSize, Is.LessThanOrEqualTo(1024), path);
                Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8), path);
            }
        }

        [Test]
        public void PublicRosterKeepsCommonLegendaryAndGuardiansWhileRetainingAllRareFormsForOldSaves()
        {
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
            var retired = definitions.Where(monster => monster.IsRetired).ToArray();
            Assert.That(retired.Length, Is.EqualTo(10));
            Assert.That(retired, Is.EquivalentTo(definitions.Where(monster => monster.Type == MonsterType.Rare)));
            Assert.That(retired.All(monster => monster.EvolutionFront.Length == 3 &&
                monster.EvolutionFront.All(sprite => sprite != null)), Is.True);
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MapDefinition>).ToArray();
            foreach (var map in maps)
            {
                var monsters = map.EncounterPool.Concat(map.Nodes.Where(node => node != null)
                    .SelectMany(node => node.WildPool.Concat(new[] { node.FixedMonster, node.TrainerMonster })));
                Assert.That(monsters.Any(monster => monster != null && monster.IsRetired), Is.False, map.Id);
            }
            var codex = new MonsterCodexIndex(definitions, maps, new WorldProgress(), "leafkit");
            Assert.That(codex.Entries.Select(entry => entry.Monster), Is.EquivalentTo(definitions.Except(retired)));
            Assert.That(codex.Entries.GroupBy(entry => entry.Monster.Type).Select(group => (group.Key, group.Count())),
                Is.EquivalentTo(new[] { (MonsterType.Common, 69), (MonsterType.Legendary, 11), (MonsterType.AncientGuardian, 24) }));
        }

        private readonly List<string> _legacyRouteFolders = new List<string>();
        private WorldSession LegacyRouteSession()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aevareth-legacy-route-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);_legacyRouteFolders.Add(folder);
            string path = System.IO.Path.Combine(folder,"world.json");
            System.IO.File.WriteAllText(path,"{\"version\":12,\"coins\":0,\"completedNodes\":[],\"storyFlags\":[]}");
            var session = new WorldSession(path);
            Assert.That(session.Progress.HasStoryFlag("realm-expansion-legacy-cohort"), Is.True);
            return session;
        }
        [TearDown] public void RemoveLegacyRouteFixtures()
        {
            string temporaryRoot=System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd(System.IO.Path.DirectorySeparatorChar)+System.IO.Path.DirectorySeparatorChar;
            foreach(string folder in _legacyRouteFolders)
            {
                string resolved=System.IO.Path.GetFullPath(folder);
                Assert.That(resolved.StartsWith(temporaryRoot,System.StringComparison.OrdinalIgnoreCase),Is.True);
                Assert.That(System.IO.Path.GetFileName(resolved).StartsWith("aevareth-legacy-route-",System.StringComparison.Ordinal),Is.True);
                if(System.IO.Directory.Exists(resolved))System.IO.Directory.Delete(resolved,true);
            }
            _legacyRouteFolders.Clear();
        }

        [Test]
        public void SampleRegionsHaveFiveDistinctMatchingSpeciesAndBothEnvironments()
        {
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
            Assert.That(maps.Select(map => map.Id), Is.EquivalentTo(WorldIds));
            Assert.That(maps.Select(map => map.Element), Is.EquivalentTo(Elements.All));
            foreach (MapDefinition map in maps)
            {
                var fieldNodes = map.Nodes.Where(node => node.Id != VerdantSecretEncounterAuthoring.LocationId).ToArray();
                Assert.That(map.MapArt, Is.Not.Null, map.Id);
                Assert.That(map.BattleArt, Is.Not.Null, map.Id);
                Assert.That(map.EncounterPool, Has.Length.EqualTo(5), map.Id);
                Assert.That(map.Description, Is.Not.Empty, map.Id);
                Assert.That(map.Nodes, Has.Length.GreaterThan(22), map.Id);
                Assert.That(map.ExplorationArt, Is.Not.Null, map.Id);
                Assert.That(AssetDatabase.GetAssetPath(map.ExplorationArt), Is.EqualTo(ElementalWorldContent.ExplorationArtPath(map.Id)),
                    "Every realm must retain its own exploration painting.");
                Assert.That(AssetDatabase.GetAssetPath(map.BattleArt), Is.EqualTo(ElementalWorldContent.BattleArtPath(map.Id)),
                    "Every realm must retain its own arena painting.");
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.None), Is.GreaterThanOrEqualTo(6));
                var ordinaryHabitats = map.Nodes.Where(node => node.Trigger == NodeTrigger.Wild && !node.Legendary &&
                    new[] { "wild-meadow", "wild-canopy", "wild-ruins" }.Contains(node.Id)).ToArray();
                Assert.That(ordinaryHabitats, Has.Length.EqualTo(3), "Retain the three ordinary native habitats.");
                var legendary = fieldNodes.Where(node => node.Trigger == NodeTrigger.Wild && node.Legendary &&
                    node.AdventureRequiredFlags.Contains(AdventureFlags.EpilogueDone)).ToArray();
                Assert.That(legendary, Has.Length.EqualTo(1), "Each realm adds one separate postgame capture investigation.");
                Assert.That(legendary[0].WildPool, Has.Length.EqualTo(1));
                Assert.That(map.EncounterPool, Does.Contain(legendary[0].WildPool[0]));
                Assert.That(legendary[0].CaptureResistance, Is.GreaterThan(1f));
                Assert.That(legendary[0].AdventureRequiredFlags, Does.Contain(AdventureFlags.EpilogueDone));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && node.IsStory), Is.EqualTo(2));
                bool lanternRealm = map.Element == MapElement.Grass || map.Element == MapElement.Water;
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && !node.IsStory), Is.GreaterThanOrEqualTo(lanternRealm ? 2 : 1));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Trainer && !node.IsStory), Is.GreaterThanOrEqualTo(lanternRealm ? 2 : 1));
                Assert.That(map.FieldSize.x, Is.GreaterThanOrEqualTo(3200f));
                Assert.That(map.FieldSize.y, Is.GreaterThan(map.FieldSize.x));
                Assert.That(map.FieldRoutes.Length, Is.GreaterThanOrEqualTo(fieldNodes.Length), "Loops must reconnect the branched field.");
                var permanentFieldNodes = fieldNodes.Where(node =>
                    !node.Id.StartsWith("roaming-wild-", System.StringComparison.Ordinal) &&
                    !node.Id.StartsWith("exploration-cache-", System.StringComparison.Ordinal) &&
                    !node.Id.StartsWith("secret-", System.StringComparison.Ordinal)).ToArray();
                Assert.That(permanentFieldNodes.Select(node => node.FieldPosition).Distinct().Count(), Is.EqualTo(permanentFieldNodes.Length),
                    "Overlay habitats, caches and hidden refuges must anchor to authored permanent field stops.");
                string requiredWorld = (int)map.Element > 0 ? WorldIds[(int)map.Element - 1] : string.Empty;
                Assert.That(map.RequiredWorldId, Is.EqualTo(requiredWorld));
                Assert.That(map.RequiredWorldNodeId, Is.EqualTo(string.IsNullOrEmpty(requiredWorld) ? string.Empty : "guardian"));
                Assert.That(map.EncounterPool.Select(monster => monster.Id).Distinct().Count(), Is.EqualTo(5));
                foreach (MonsterDefinition monster in map.EncounterPool)
                {
                    Assert.That(monster.Element, Is.EqualTo(map.Element));
                    Assert.That(monster.Front, Is.Not.Null, monster.Id);
                    Assert.That(monster.Back, Is.Not.Null, monster.Id);
                    Assert.That(monster.Front.rect.width * monster.Front.rect.height,
                        Is.GreaterThan(600000), "Use the creature sprite, not tiny automatically sliced particles: " + monster.Id);
                    Assert.That(monster.Back.rect.width * monster.Back.rect.height,
                        Is.GreaterThan(600000), "Use the creature sprite, not tiny automatically sliced particles: " + monster.Id);
                    Assert.That(monster.MaxHp, Is.GreaterThan(0));
                    Assert.That(monster.Attack, Is.GreaterThan(0));
                }
                Assert.That(map.Nodes.Select(node => node.Id).Distinct().Count(), Is.EqualTo(map.Nodes.Length));
                foreach (MapNodeDefinition node in map.Nodes)
                {
                    Assert.That(node.Position.x, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.Position.y, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.FieldPosition.x, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.FieldPosition.y, Is.InRange(0f, 1f), node.Id);
                    bool authoredEvent = !node.Id.StartsWith("roaming-wild-", System.StringComparison.Ordinal) &&
                        !node.Id.StartsWith("exploration-cache-", System.StringComparison.Ordinal);
                    if (authoredEvent)
                        Assert.That(node.EventId, Is.EqualTo(map.Id + "/" + node.Id));
                    Assert.That(node.RewardCoins, Is.GreaterThanOrEqualTo(0));
                    if (!node.Id.StartsWith("secret-", System.StringComparison.Ordinal))
                        Assert.That(node.NeighborNodeIds, Is.Not.Empty, node.Id);
                    foreach (string neighbor in node.NeighborNodeIds)
                    {
                        MapNodeDefinition linked = map.Nodes.SingleOrDefault(candidate => candidate.Id == neighbor);
                        Assert.That(linked, Is.Not.Null, "Missing neighbor: " + node.Id);
                        Assert.That(linked.NeighborNodeIds, Does.Contain(node.Id), "Travel links must be reciprocal.");
                        bool overlayEdge = node.Id.StartsWith("roaming-wild-", System.StringComparison.Ordinal) ||
                            node.Id.StartsWith("exploration-cache-", System.StringComparison.Ordinal) ||
                            node.Id.StartsWith("secret-", System.StringComparison.Ordinal) ||
                            neighbor.StartsWith("roaming-wild-", System.StringComparison.Ordinal) ||
                            neighbor.StartsWith("exploration-cache-", System.StringComparison.Ordinal) ||
                            neighbor.StartsWith("secret-", System.StringComparison.Ordinal);
                        if (!overlayEdge)
                            Assert.That(map.FieldRoutes.Any(route =>
                                (route.FromNodeId == node.Id && route.ToNodeId == neighbor) ||
                                (route.FromNodeId == neighbor && route.ToNodeId == node.Id)), Is.True,
                                "Every permanent exploration edge needs an authored terrain trace: " + node.Id + " / " + neighbor);
                    }
                    foreach (string prerequisite in node.PrerequisiteNodeIds)
                        Assert.That(map.Nodes.Any(candidate => candidate.Id == prerequisite), Is.True, node.Id);
                    if (!string.IsNullOrEmpty(node.RequiredStoryFlag))
                        Assert.That(maps.SelectMany(region => region.Nodes).Any(candidate => candidate.GrantedStoryFlag == node.RequiredStoryFlag ||
                            candidate.StoryPhases.Any(phase => phase.GrantedStoryFlag == node.RequiredStoryFlag)), Is.True, node.Id);
                    if (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss)
                        Assert.That(node.TrainerMonster, Is.Not.Null);
                }
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Npc && node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Npc && !node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Trainer && node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Trainer && !node.IsStory), Is.True);
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Boss), Is.EqualTo(1));
                foreach (MapNodeDefinition ambient in map.Nodes.Where(node => node.Trigger == NodeTrigger.Npc && !node.IsStory))
                    Assert.That(ambient.AllowReplay, Is.True, "Ambient greetings remain available after the first visit.");
                foreach (MapRouteDefinition route in map.FieldRoutes)
                {
                    Assert.That(route.Waypoints, Has.Length.GreaterThanOrEqualTo(2));
                    Assert.That(Vector2.Distance(route.Waypoints[0], map.Nodes.Single(node => node.Id == route.FromNodeId).FieldPosition),
                        Is.LessThanOrEqualTo(1e-6f), map.Id + "/" + route.FromNodeId + " route start");
                    Assert.That(Vector2.Distance(route.Waypoints.Last(), map.Nodes.Single(node => node.Id == route.ToNodeId).FieldPosition),
                        Is.LessThanOrEqualTo(1e-6f), map.Id + "/" + route.ToNodeId + " route end");
                }
            }
        }

        [Test]
        public void RuntimeCatalogReferencesAllProductionFamiliesAndEveryProducedEvolutionView()
        {
            MonsterDefinition[] definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            ElementalWorldContent.ProductionMonster[] production = ElementalWorldContent.ReadProductionMonsters();
            Assert.That(definitions.Select(monster => monster.Id), Is.EquivalentTo(production.Select(monster => monster.id)));
            Assert.That(production.Count(family => ElementalWorldContent.ProductionType(family) == MonsterType.Common), Is.EqualTo(50));
            Assert.That(definitions.Select(monster => monster.FamilyDescription).Distinct().Count(), Is.EqualTo(production.Length),
                "Each monster family should have its own story.");
            int forms = 0;
            foreach (ElementalWorldContent.ProductionMonster family in production)
            {
                MonsterDefinition definition = definitions.Single(monster => monster.Id == family.id);
                Assert.That(definition.Type, Is.EqualTo(ElementalWorldContent.ProductionType(family)), family.id + " classification");
                Assert.That(definition.FamilyDescription, Is.Not.Null.And.Not.Empty, family.id + " family story");
                Assert.That(definition.FamilyDescription.Trim().Length, Is.InRange(40, 240), family.id + " family story length");
                Assert.That(definition.EvolutionFront.Length, Is.EqualTo(family.finalStage), family.id);
                Assert.That(definition.EvolutionBack.Length, Is.EqualTo(family.finalStage), family.id);
                for (int stage = 1; stage <= family.finalStage; stage++)
                {
                    string folder = Root + "/Art/Monsters/" + family.id + "/stage_" + stage;
                    Assert.That(AssetDatabase.GetAssetPath(definition.EvolutionFront[stage - 1]), Is.EqualTo(folder + "/front.png"));
                    Assert.That(definition.EvolutionBack[stage - 1], Is.SameAs(definition.EvolutionFront[stage - 1]), family.id + " canonical facing");
                    Assert.That(AssetDatabase.GetAssetPath(definition.EvolutionBack[stage - 1]), Is.EqualTo(folder + "/front.png"));
                    forms++;
                }
                Assert.That(definition.Front, Is.SameAs(definition.EvolutionFront[0]));
                Assert.That(definition.Back, Is.SameAs(definition.EvolutionBack[0]));
                Assert.That(definition.Defence, Is.GreaterThanOrEqualTo(0));
                Assert.That(definition.CritPercent, Is.InRange(0, 50));
                string expectedElement = family.element == "land" ? "Grass" : char.ToUpperInvariant(family.element[0]) + family.element.Substring(1);
                Assert.That(Elements.DisplayName(definition.Element), Is.EqualTo(expectedElement));
            }
            Assert.That(forms, Is.EqualTo(production.Sum(family => family.finalStage)));
        }

        [Test]
        public void ExpandedManifestKeepsOnlyTheFiveCommonFamiliesInEachWorldPool()
        {
            var common = ElementalWorldContent.ReadProductionMonsters()
                .Where(item => ElementalWorldContent.ProductionType(item) == MonsterType.Common).ToArray();
            var before = ElementalWorldContent.SpeciesByElement(common);
            string[] elements = common.Select(item => item.element).Distinct().ToArray();
            var additions = elements.SelectMany(element => new[] { "Rare", "Legendary", "Ancient/Guardian" }
                .Select(type => new ElementalWorldContent.ProductionMonster
                {
                    id = "test-" + type.Replace("/", "-") + "-" + element,
                    name = type, element = element, type = type, finalStage = 3, ready = true
                })).ToArray();
            var expanded = common.Concat(additions).ToArray();
            Assert.That(expanded.Length, Is.EqualTo(80));
            Assert.DoesNotThrow(() => ElementalWorldContent.ValidateProductionMonsters(expanded));
            var after = ElementalWorldContent.SpeciesByElement(expanded);
            Assert.That(after.Length, Is.EqualTo(before.Length));
            for (int i = 0; i < before.Length; i++) Assert.That(after[i], Is.EqualTo(before[i]));
            Assert.That(additions.Count(item => ElementalWorldContent.ProductionType(item) == MonsterType.AncientGuardian), Is.EqualTo(10));
            var invalid = expanded.Concat(new[] { new ElementalWorldContent.ProductionMonster
            { id = "duplicate-rare-land", element = "land", type = "Rare", finalStage = 3, ready = true } }).ToArray();
            Assert.Throws<System.InvalidOperationException>(() => ElementalWorldContent.ValidateProductionMonsters(invalid));
        }

        [Test]
        public void ExpandedManifestWriterRetainsEveryOriginalFamilyAndItsMetadata()
        {
            var baseline=new ElementalWorldContent.ProductionManifest { monsters=ElementalWorldContent.ReadProductionMonsters()
                .Where(item=>ElementalWorldContent.ProductionType(item)==MonsterType.Common).ToArray() };
            string entries=JsonUtility.ToJson(baseline);
            entries=entries.Substring(entries.IndexOf('['),entries.LastIndexOf(']')-entries.IndexOf('[')+1);
            entries=entries.Replace("{\"id\":", "{\"inspection\":{\"note\":\"preserve metadata\"},\"id\":");
            string source="{\"production\":{\"familyCount\":50,\"targetStageCount\":250,\"targetSpriteCount\":500,"+
                "\"readySpriteCount\":500,\"readyFamilyCount\":50,\"readyComparisonCount\": 50,\"1254x1254\":500,\"complete\": true},\"monsters\":"+entries+"}";
            var owner=typeof(ExpandedMonsterContentAuthoring);
            var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            var familyType=owner.GetNestedType("Family",System.Reflection.BindingFlags.NonPublic);
            var families=System.Array.CreateInstance(familyType,30);
            string[] elements={"land","water","fire","air","electric","ice","light","dark","poison","psychic"};
            var types=new[]{MonsterType.Rare,MonsterType.Legendary,MonsterType.AncientGuardian};
            for(int i=0;i<families.Length;i++)
            {
                var family=System.Activator.CreateInstance(familyType,true);
                familyType.GetField("Id").SetValue(family,"test-"+i);
                familyType.GetField("Name").SetValue(family,"Test "+i);
                familyType.GetField("ElementName").SetValue(family,elements[i/3]);
                familyType.GetField("Type").SetValue(family,types[i%3]);
                families.SetValue(family,i);
            }
            var endMethod=owner.GetMethod("FindMatchingArrayEnd",flags);
            int start=source.IndexOf('[',source.IndexOf("\"monsters\"",System.StringComparison.Ordinal));
            int end=(int)endMethod.Invoke(null,new object[]{source,start});
            string originalEntries=source.Substring(start,end-start).TrimEnd();
            string expanded=(string)owner.GetMethod("AppendManifest",flags).Invoke(null,new object[]{source,families});
            Assert.That(expanded,Does.Contain(originalEntries),"Original family metadata must remain byte-for-byte intact.");
            var decoded=JsonUtility.FromJson<ElementalWorldContent.ProductionManifest>(expanded);
            Assert.That(decoded.monsters.Length,Is.EqualTo(80));
            Assert.DoesNotThrow(()=>ElementalWorldContent.ValidateProductionMonsters(decoded.monsters));
            Assert.That(expanded,Does.Contain("\"readyComparisonCount\": 50"));
            Assert.That(expanded,Does.Contain("\"complete\": false"));
        }

        [Test]
        public void ExpandedMonsterPreflightRejectsMissingSpritesWithoutChangingTheManifest()
        {
            string manifestPath=Root+"/Art/Monsters/manifest.json";
            string before=System.IO.File.ReadAllText(manifestPath);
            var owner=typeof(ExpandedMonsterContentAuthoring);
            var familyType=owner.GetNestedType("Family",System.Reflection.BindingFlags.NonPublic);
            var family=System.Activator.CreateInstance(familyType,true);
            familyType.GetField("Id").SetValue(family,"missing-test-"+System.Guid.NewGuid().ToString("N"));
            var families=System.Array.CreateInstance(familyType,1);families.SetValue(family,0);
            var error=Assert.Throws<System.Reflection.TargetInvocationException>(()=>
                owner.GetMethod("ValidatePngs",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null,new object[]{families}));
            Assert.That(error.InnerException,Is.TypeOf<System.InvalidOperationException>());
            Assert.That(error.InnerException.Message,Does.Contain("Missing produced sprite"));
            Assert.That(System.IO.File.ReadAllText(manifestPath),Is.EqualTo(before));
        }

        [Test]
        public void ExpandedProgressionAssignmentRejectsDirtyTargets()
        {
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id="dirty-target";EditorUtility.SetDirty(monster);
                var method=typeof(ExpandedMonsterContentAuthoring).GetMethod("RequireCleanProgressionTarget",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                var error=Assert.Throws<System.Reflection.TargetInvocationException>(()=>method.Invoke(null,new object[]{monster}));
                Assert.That(error.InnerException,Is.TypeOf<System.InvalidOperationException>());
                Assert.That(monster.Id,Is.EqualTo("dirty-target"));
            }
            finally { UnityEngine.Object.DestroyImmediate(monster); }
        }

        [Test]
        public void ExpandedProgressionsPreserveSkillSetsOpeningWithoutDuplicates()
        {
            var reference=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/leafkit.asset");
            var baseline=reference.SkillProgression;
            var used=new System.Collections.Generic.HashSet<string> { string.Join(",",baseline) };
            var method=typeof(ExpandedMonsterContentAuthoring).GetMethod("CreateUniqueProgression",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            Assert.That(method,Is.Not.Null);
            for(int family=0;family<3;family++)
            {
                var result=(string[])method.Invoke(null,new object[]{baseline,used});
                Assert.That(result,Is.EquivalentTo(baseline));
                Assert.That(result[0],Is.EqualTo(baseline[0]));
                Assert.That(used.Contains(string.Join(",",result)),Is.True);
            }
            Assert.That(used.Count,Is.EqualTo(1),
                "Eight completed abilities are intentionally shared until more are authored.");
        }

        [TestCase(TextureImporterType.Sprite, SpriteImportMode.Single, false)]
        [TestCase(TextureImporterType.Sprite, SpriteImportMode.Multiple, true)]
        [TestCase(TextureImporterType.Default, SpriteImportMode.Single, true)]
        public void ExpandedSpritePreflightDetectsImportIdentityChanges(TextureImporterType type, SpriteImportMode mode, bool expected)
        {
            var method=typeof(ExpandedMonsterContentAuthoring).GetMethod("RequiresIdentityChange",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            Assert.That((bool)method.Invoke(null,new object[]{type,mode}),Is.EqualTo(expected));
        }

        [Test]
        public void ExpandedSpritePreflightRejectsAnySerializedConsumerBeforeChangingIdentity()
        {
            string folderName="ExpandedSpritePreflight-"+System.Guid.NewGuid().ToString("N");
            string folder="Assets/"+folderName;
            var method=typeof(ExpandedMonsterContentAuthoring).GetMethod("ValidateImportDependencies",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            try
            {
                AssetDatabase.CreateFolder("Assets",folderName);
                string texturePath=folder+"/texture.asset";
                var texture=new Texture2D(2,2);
                AssetDatabase.CreateAsset(texture,texturePath);
                AssetDatabase.SaveAssets();
                Assert.DoesNotThrow(() => method.Invoke(null, new object[] { new[] { texturePath }, new[] { texturePath } }));

                var shader=Shader.Find("Sprites/Default");
                Assert.That(shader,Is.Not.Null);
                var material=new Material(shader) { mainTexture=texture };
                string materialPath=folder+"/consumer.mat";
                AssetDatabase.CreateAsset(material,materialPath);
                AssetDatabase.SaveAssets();
                var error = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                    method.Invoke(null, new object[] { new[] { texturePath }, new[] { texturePath, materialPath } }));
                Assert.That(error.InnerException,Is.TypeOf<System.InvalidOperationException>());
                Assert.That(error.InnerException.Message,Does.Contain(texturePath).And.Contain(materialPath));
                Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath),Is.Not.Null);
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void LegacyStoryRouteReachesTheGuardianWithoutRetrospectiveAdventureRequirements(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
            var session = LegacyRouteSession();
            string[] worldIds = WorldIds;
            string[] mainIds = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            foreach (string previous in worldIds.TakeWhile(worldId => worldId != id))
            {
                MapDefinition earlier = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + previous + ".asset");
                foreach (MapNodeDefinition step in mainIds.Select(nodeId => earlier.Nodes.Single(node => node.Id == nodeId)))
                    Assert.That(session.CompleteNode(earlier, step), Is.True, session.LastError);
            }
            int initialCoins = session.Progress.Coins;
            session.SelectMap(map);
            var routeList = new List<MapNodeDefinition> { map.Nodes.Single(node => node.Id == mainIds[0]) };
            for (int i = 1; i < mainIds.Length; i++)
                routeList.AddRange(QuietPath(map, routeList.Last(), map.Nodes.Single(node => node.Id == mainIds[i])));
            MapNodeDefinition[] route = routeList.ToArray();
            Assert.That(session.GetCurrentNode(map), Is.SameAs(route[0]));
            foreach (MapNodeDefinition node in route)
            {
                Assert.That(session.TryBeginTravel(map, node.Id), Is.True, node.Id + ": " + session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True);
                NodeVisitResult result = session.VisitNode(map, node.Id, 17);
                Assert.That(result, Is.Not.EqualTo(NodeVisitResult.Locked), node.Id);
                if (result == NodeVisitResult.Dialogue) Assert.That(session.CompleteNode(map, node), Is.True);
                if (result == NodeVisitResult.Battle) Assert.That(session.ResolveEncounter(true, false), Is.True);
                Assert.That(session.Progress.HasCompleted(map.Id, node.Id), Is.True);
            }
            Assert.That(route.Last().Trigger, Is.EqualTo(NodeTrigger.Boss));
            Assert.That(session.Progress.Coins - initialCoins, Is.EqualTo(route.Where(node=>node.Trigger!=NodeTrigger.None).Sum(node => node.RewardCoins)));
            foreach (MapNodeDefinition optional in map.Nodes.Where(node => !node.IsStory && !node.Id.StartsWith("trail-")))
                Assert.That(session.Progress.HasCompleted(map.Id, optional.Id), Is.False);
        }

        private static IEnumerable<MapNodeDefinition> QuietPath(MapDefinition map, MapNodeDefinition start, MapNodeDefinition end)
        {
            var queue = new Queue<MapNodeDefinition>();
            var previous = new Dictionary<string, MapNodeDefinition> { [start.Id] = null };
            queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(end.Id))
            {
                MapNodeDefinition current = queue.Dequeue();
                foreach (string id in current.NeighborNodeIds)
                {
                    MapNodeDefinition next = map.Nodes.Single(node => node.Id == id);
                    if (previous.ContainsKey(id) || next.Id.StartsWith("adv-", System.StringComparison.Ordinal) || (next.Trigger != NodeTrigger.None && next != end)) continue;
                    previous.Add(id, current);
                    queue.Enqueue(next);
                }
            }
            Assert.That(previous.ContainsKey(end.Id), Is.True);
            var path = new Stack<MapNodeDefinition>();
            for (MapNodeDefinition node = end; node != start; node = previous[node.Id]) path.Push(node);
            return path;
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void WildHabitatsCoverEveryNativeSpeciesAndRiseInDifficulty(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
            var habitats = map.Nodes.Where(n=>n.Trigger == NodeTrigger.Wild && !n.Legendary).ToArray();
            var ordinary = habitats.Where(n => new[]{"wild-meadow","wild-canopy","wild-ruins"}.Contains(n.Id)).ToArray();
            Assert.That(ordinary.Select(n=>n.Id), Is.EquivalentTo(new[]{"wild-meadow","wild-canopy","wild-ruins"}));
            Assert.That(habitats.Length, Is.GreaterThanOrEqualTo(ordinary.Length));
            Assert.That(habitats.SelectMany(n=>n.WildPool).Distinct(), Is.EquivalentTo(map.EncounterPool));
            Assert.That(ordinary.All(n=>n.WildPool.Length >= 2), Is.True);
            int first = map.Nodes.Single(n=>n.Id == "wild-meadow").Level;
            Assert.That(map.Nodes.Single(n=>n.Id == "wild-ruins").Level, Is.GreaterThan(first));
            Assert.That(map.Nodes.Single(n=>n.Id == "guardian").Level, Is.GreaterThan(first));
            var production = ElementalWorldContent.ReadProductionMonsters();
            foreach(var monster in map.EncounterPool)
            {
                int stages = production.Single(family => family.id == monster.Id).finalStage;
                Assert.That(monster.EvolutionFront.Length, Is.EqualTo(stages),monster.Id);
                Assert.That(monster.EvolutionBack.Length, Is.EqualTo(monster.EvolutionFront.Length),monster.Id);
                Assert.That(monster.GetFrontForLevel(20), Is.Not.SameAs(monster.Front),monster.Id);
            }
        }

        [TestCase("World Map", "World Map", typeof(WorldMapScreen), "_maps", 10)]
        [TestCase("Battle", "Battle", typeof(BattleScreen), "_monsters", -1)]
        public void SharedScenesRetainPersistentDefinitionsAndOwnedInput(string directory, string file,
            System.Type screenType, string field, int expected)
        {
            string path = Root + "/Scenes/" + directory + "/" + file + ".unity";
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path), Is.True);
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Component screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(screenType, true)).Single();
                var serialized = new SerializedObject(screen);
                SerializedProperty definitions = serialized.FindProperty(field);
                Assert.That(definitions.arraySize, Is.EqualTo(expected < 0 ? ElementalWorldContent.ReadProductionMonsters().Length : expected));
                for (int i = 0; i < definitions.arraySize; i++)
                    Assert.That(definitions.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null,
                        "Scene definitions must survive saving and reopening, including assets unloaded during authoring.");
                if (screenType == typeof(WorldMapScreen))
                {
                    WorldSelectionView selector = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                    Assert.That(selector.Scroll, Is.Not.Null);
                    Assert.That(selector.Scroll.vertical, Is.True);
                    Assert.That(selector.Scroll.content.rect.height, Is.GreaterThan(selector.Scroll.viewport.rect.height));
                    WorldSelectionNodeView[] cards = selector.GetComponentsInChildren<WorldSelectionNodeView>(true);
                    Assert.That(cards.Select(card => card.Map.Id), Is.EquivalentTo(WorldIds));
                    foreach (WorldSelectionNodeView card in cards)
                    {
                        Assert.That(card.transform.parent, Is.SameAs(selector.Scroll.content));
                        var rect = (RectTransform)card.transform;
                        Rect bounds = new Rect(card.Position - rect.rect.size * .5f, rect.rect.size);
                        foreach (WorldSelectionNodeView other in cards.Where(other => other != card))
                        {
                            var otherRect = (RectTransform)other.transform;
                            Assert.That(bounds.Overlaps(new Rect(other.Position - otherRect.rect.size * .5f, otherRect.rect.size)), Is.False,
                                "World controls must never overlap: " + card.Map.Id + " / " + other.Map.Id);
                        }
                    }
                }
                var inputs = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<InputSystemUIInputModule>()).ToArray();
                Assert.That(inputs, Has.Length.EqualTo(1));
                Assert.That(inputs[0], Is.TypeOf<JourneyInputModule>());
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
