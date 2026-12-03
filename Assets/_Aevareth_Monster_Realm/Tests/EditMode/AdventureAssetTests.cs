using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdventureAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly string[] WorldIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "stormforge-reach", "frostveil-expanse", "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie" };

        [Test]
        public void VerdantEncounterAtlasBindsTheSavedSpriteFrames()
        {
            const string art = Root + "/Art/";
            const string verdant = art + "Worlds/Platformer/Verdant Reach/";
            var paths = new[] { "ranger-evidence-slates", "fernbrook-waymarker", "ranger-signal-post", "hollow-witness",
                "ranger-trial-marker", "willow-refuge", "ranger-camp", "verdant-passage" }
                .Select(name => verdant + name + ".png").Append(art + "UI/Adventure/V2/verdant-platformer-chest.png");
            var sprites = paths.SelectMany(path => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()).ToArray();
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(verdant + "VerdantEncounterSprites.spriteatlas");
            Assert.That(atlas, Is.Not.Null);
            Assert.That(atlas.GetPackables(), Is.EquivalentTo(sprites));
            Assert.That(sprites.All(atlas.CanBindTo), Is.True, "The packer must retain every frame's saved source reference.");
            Assert.That(atlas.GetTextureSettings().generateMipMaps, Is.True);
            Assert.That(atlas.GetPlatformSettings("Android").format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            var packing = atlas.GetPackingSettings();
            Assert.That(packing.enableRotation || packing.enableTightPacking, Is.False);
        }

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
            var packed = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { Root + "/Art/Atlases/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>)
                .SelectMany(atlas => atlas.GetPackables().Select(packable => (Atlas: atlas, Path: AssetDatabase.GetAssetPath(packable))))
                .ToLookup(item => item.Path, item => item.Atlas, StringComparer.Ordinal);
            foreach (string path in textures)
            {
                var atlases = packed[path].Distinct().ToArray();
                if (atlases.Length > 0)
                {
                    Assert.That(atlases, Has.Length.EqualTo(1), path);
                    var atlas = atlases[0];
                    Assert.That(File.ReadAllText(AssetDatabase.GetAssetPath(atlas)), Does.Contain("bindAsDefault: 1"), path);
                    var android = atlas.GetPlatformSettings("Android");
                    Assert.That(android.overridden, Is.True, path);
                    Assert.That(android.maxTextureSize, Is.LessThanOrEqualTo(4096), path);
                    Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_6x6), path);
                    continue;
                }

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null, path);
                var standalone = importer.GetPlatformTextureSettings("Android");
                Assert.That(standalone.overridden, Is.True, path);
                Assert.That(standalone.maxTextureSize, Is.LessThanOrEqualTo(1024), path);
                Assert.That(standalone.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8), path);
            }
        }

        [Test]
        public void PublicRosterUsesOnlyTheExistingWorldPools()
        {
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
            var retired = definitions.Where(monster => monster.IsRetired).ToArray();
            var removed = definitions.Where(monster => monster.IsRemovedFromRoster).ToArray();
            Assert.That(removed.Length, Is.EqualTo(34));
            Assert.That(retired.Except(removed).Count(), Is.EqualTo(10));
            Assert.That(removed.All(monster => monster.Front == null && monster.Back == null &&
                monster.EvolutionFront.Length == 0 && monster.EvolutionBack.Length == 0), Is.True);
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MapDefinition>).ToArray();
            Assert.That(maps, Is.EquivalentTo(RealmAdventureCatalog.Load().Worlds));
            foreach (var map in maps)
            {
                if (map.IsEndless)
                    Assert.That(map.EncounterPool, Is.EquivalentTo(definitions.Where(monster =>
                        !monster.IsRetired && monster.Kind == MonsterKind.Wild)), map.Id);
                else
                    Assert.That(map.EncounterPool, Has.Length.EqualTo(map.Id == "prismtide-lagoon" ? 6 : 5), map.Id);
                Assert.That(map.EncounterPool.Distinct().Count(), Is.EqualTo(map.EncounterPool.Length), map.Id);
                var monsters = map.EncounterPool.Concat(map.Nodes.Where(node => node != null && !node.IsRetired)
                    .SelectMany(node => node.WildPool.Concat(new[] { node.FixedMonster, node.TrainerMonster })
                        .Concat(node.TrainerTeam.Select(member => member.Monster))));
                Assert.That(monsters.Any(monster => monster != null && monster.IsRetired), Is.False, map.Id);
            }
            var codex = new MonsterCodexIndex(definitions, maps, new WorldProgress(), "leafkit");
            Assert.That(codex.Entries.Select(entry => entry.Monster), Is.EquivalentTo(definitions.Except(retired)));
            Assert.That(codex.Entries.Count(entry => entry.Monster.Kind == MonsterKind.Wild), Is.EqualTo(122));
        }

        private readonly List<string> _legacyRouteFolders = new List<string>();
        private WorldSession LegacyRouteSession(MapDefinition[] worlds, MapDefinition map)
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-legacy-route-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            _legacyRouteFolders.Add(folder);
            string path = Path.Combine(folder, "world.json");
            string completed = string.Join(",", WorldIds.TakeWhile(id => id != map.Id).Select(id =>
            {
                var previous = worlds.Single(world => world.Id == id);
                return "\"" + previous.Id + "/" + previous.CampaignGuardianNodeId + "\"";
            }));
            File.WriteAllText(path, "{\"version\":12,\"coins\":47,\"currentMapId\":\"" + map.Id +
                "\",\"currentNodes\":[{\"mapId\":\"" + map.Id + "\",\"nodeId\":\"arrival\"}],\"completedNodes\":[" + completed + "]}");
            var session = new WorldSession(path) { ExplorationContent = false };
            Assert.That(session.LastError, Is.Empty);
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
        public void CampaignMapsRetainNativeRostersArtworkAndAuthoredPassages()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var campaign = worlds.Where(map => !map.IsEndless).ToArray();
            Assert.That(campaign, Has.Length.EqualTo(24));
            Assert.That(campaign.Select(map => map.MapArt), Is.Unique);
            Assert.That(campaign.Select(map => map.BattleArt), Is.Unique);
            for (int i = 0; i < campaign.Length; i++)
            {
                var map = campaign[i];
                var next = worlds[i + 1];
                Assert.That(map.MapArt, Is.Not.Null, map.Id);
                Assert.That(map.ExplorationArt, Is.Not.Null, map.Id);
                Assert.That(map.BattleArt, Is.Not.Null, map.Id);
                Assert.That(string.IsNullOrWhiteSpace(map.DisplayName), Is.False, map.Id);
                Assert.That(map.EncounterPool, Has.Length.EqualTo(map.Id == "prismtide-lagoon" ? 6 : 5), map.Id);
                Assert.That(map.EncounterPool.Select(monster => monster.Id), Is.Unique, map.Id);
                foreach (var monster in map.EncounterPool)
                {
                    Assert.That(monster.Element, Is.EqualTo(map.Element), monster.Id);
                    Assert.That(monster.Kind, Is.EqualTo(MonsterKind.Wild), monster.Id);
                    Assert.That(monster.Front, Is.Not.Null, monster.Id);
                    Assert.That(monster.Back, Is.Not.Null, monster.Id);
                    Assert.That(monster.MaxHp, Is.GreaterThan(0), monster.Id);
                    Assert.That(monster.Attack, Is.GreaterThan(0), monster.Id);
                }
                Assert.That(map.Nodes.Select(node => node.Id), Is.Unique, map.Id);
                Assert.That(map.Nodes.Count(node => !node.IsRetired && node.Id == map.GuardianChallengeNodeId &&
                    node.Trigger == NodeTrigger.Boss && node.TryGetTrainerTeam(out _, out _)), Is.EqualTo(1), map.Id);
                CheckPassage(map, next);
                CheckPassage(next, map);
            }

            static void CheckPassage(MapDefinition source, MapDefinition destination)
            {
                Assert.That(source.Nodes.Any(node => !node.IsRetired && node.Trigger == NodeTrigger.Portal &&
                    node.TargetWorldId == destination.Id && destination.Nodes.Any(site => site.Id == node.TargetNodeId)),
                    Is.True, source.Id + " to " + destination.Id);
            }
        }

        [Test]
        public void MonsterDefinitionsRetainEveryRemainingProductionForm()
        {
            MonsterDefinition[] definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            ElementalWorldContent.ProductionMonster[] production = ElementalWorldContent.ReadProductionMonsters();
            Assert.That(definitions.Where(monster => !monster.IsRemovedFromRoster).Select(monster => monster.Id),
                Is.EquivalentTo(production.Select(monster => monster.id)));
            Assert.That(production.Count(family => !family.retired && family.kind == MonsterKind.Wild), Is.EqualTo(122));
            Assert.That(definitions.Select(monster => monster.FamilyDescription).Distinct().Count(), Is.EqualTo(definitions.Length),
                "Each monster family should have its own story.");
            int forms = 0;
            foreach (ElementalWorldContent.ProductionMonster family in production)
            {
                MonsterDefinition definition = definitions.Single(monster => monster.Id == family.id);
                Assert.That(definition.IsRemovedFromRoster, Is.False, family.id);
                Assert.That(definition.IsRetired, Is.EqualTo(family.retired), family.id);
                Assert.That(definition.Kind, Is.EqualTo(family.kind), family.id);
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
                Assert.That(definition.Element, Is.EqualTo(ElementalWorldContent.ProductionElement(family)));
            }
            Assert.That(forms, Is.EqualTo(production.Sum(family => family.finalStage)));
        }

        [Test]
        public void ManifestKeepsRetainedArtworkOutOfExistingWorldPools()
        {
            var production = ElementalWorldContent.ReadProductionMonsters();
            var pools = ElementalWorldContent.SpeciesByElement(production);
            var retired = production.Where(family => family.retired).Select(family => family.id).ToArray();
            Assert.That(retired, Has.Length.EqualTo(10));
            Assert.That(pools, Has.Length.EqualTo(10));
            Assert.That(pools.All(pool => pool.Length == 5), Is.True);
            Assert.That(pools.SelectMany(pool => pool).Intersect(retired), Is.Empty);
        }

        [TestCase("verdant-reach", false)]
        [TestCase("tideglass-coast", false)]
        [TestCase("emberfall-peaks", false)]
        [TestCase("zephyr-heights", false)]
        [TestCase("stormforge-reach", false)]
        [TestCase("frostveil-expanse", false)]
        [TestCase("dawnspire-sanctuary", false)]
        [TestCase("umbral-hollow", false)]
        [TestCase("venomfen-marsh", false)]
        [TestCase("astral-reverie", false)]
        [TestCase("stormforge-reach", true)]
        public void LegacyStoryRouteReachesTheGuardianWithoutRetrospectiveAdventureRequirements(string id, bool takeCache)
        {
            var catalog = RealmAdventureCatalog.Load();
            var worlds = catalog.Worlds;
            var map = worlds.Single(world => world.Id == id);
            var session = LegacyRouteSession(worlds, map);
            Assert.That(session.Progress.Coins, Is.EqualTo(47));
            Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
            Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("arrival"));
            var main = catalog.WorldStories.Single(story => story.WorldId == id).GameplayObjectives
                .Where(objective => objective.Kind == GameplayObjectiveKind.Main).ToArray();
            Assert.That(main, Is.Not.Empty);
            if (takeCache) Assert.That(main.Count(objective => objective.Requirements.Any.Length == 2), Is.EqualTo(1));
            var guardian = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            int coins = session.Progress.Coins;
            var starter = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                Root + "/Data/Adventure/Monsters/leafkit.asset"));
            try
            {
                // This traverses the actual battle and save commands. Overpower the fixture companion
                // so the test measures unlock prerequisites and rewards independently of balance.
                starter.MaxHp = 100000;
                starter.Attack = 100000;
                var party = new[] { starter };
                Assert.That(session.EnsureStarterLevel(starter.Id, party), Is.True, session.LastError);
                foreach (var objective in main)
                {
                    var requirement = takeCache && objective.Requirements.Any.Length > 0
                        ? objective.Requirements.Any.Single(condition => condition.Kind == ScenarioConditionKind.OpenedTreasure)
                        : objective.PrimaryRequirement;
                    var step = map.Nodes.Single(node => node.Id == requirement.Key);
                    if (objective.Requirements.Any.Length > 0)
                        Assert.That(ExplorationGuidance.Destination(session, map)?.Id, Is.EqualTo(objective.PrimaryRequirement.Key),
                            "The course guide points to the authored hunt before either choice has been completed.");
                    CompleteStep(step);
                    Assert.That(session.Progress.HasGameplayObjective(map.Id, objective.Id), Is.True, objective.Id);
                }
                Assert.That(session.IsWorldCompleted(map), Is.False, "The objectives alone cannot complete a chapter.");
                CompleteStep(guardian);
                Assert.That(session.Progress.HasGameplayEncounterVictory(map.Id, guardian.Id), Is.True);
                Assert.That(session.IsWorldCompleted(map), Is.True);
                Assert.That(session.IsWorldUnlocked(worlds[Array.IndexOf(worlds, map) + 1]), Is.True);
                if (!takeCache)
                    Assert.That(session.Progress.Coins - coins, Is.EqualTo(map.Nodes.Where(node => visited.Contains(node.Id)).Sum(node => node.RewardCoins)));
                foreach (var node in map.Nodes.Where(node => !visited.Contains(node.Id) && !node.IsRetired))
                    Assert.That(session.Progress.HasCompleted(map.Id, node.Id), Is.False, node.Id);

                void CompleteStep(MapNodeDefinition node)
                {
                    Assert.That(session.TryBeginPlatformerTravel(map, node.Id) && session.ArriveAtNode(), Is.True, node.Id + ": " + session.LastError);
                    var result = session.VisitNode(map, node.Id, 17);
                    if (node.Trigger == NodeTrigger.Npc)
                    {
                        Assert.That(result, Is.EqualTo(NodeVisitResult.Dialogue), node.Id);
                        Assert.That(session.CompleteNode(map, node), Is.True, session.LastError);
                    }
                    else if (node.Trigger == NodeTrigger.Treasure)
                        Assert.That(result, Is.EqualTo(NodeVisitResult.Empty), session.LastError);
                    else
                    {
                        Assert.That(result, Is.EqualTo(NodeVisitResult.Battle), node.Id);
                        Assert.That(session.TryBindEncounterCompanion(starter.Id, starter.Id, party), Is.True, session.LastError);
                        var battle = session.CreateBattle(starter.Id, party, 17);
                        for (int turn = 0; !battle.IsOver && turn < 24; turn++)
                            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
                        Assert.That(battle.Victory, Is.True, node.Id);
                        Assert.That(session.ResolveBattle(battle), Is.True, session.LastError);
                    }
                    Assert.That(session.Progress.HasCompleted(map.Id, node.Id), Is.True, node.Id);
                    visited.Add(node.Id);
                }
            }
            finally { Object.DestroyImmediate(starter); }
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
            var habitats = map.Nodes.Where(n=>n.Trigger == NodeTrigger.Wild && !n.RequiresCapture).ToArray();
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

        [TestCase("World Map", "World Map", typeof(WorldMapScreen), "_maps")]
        [TestCase("Battle", "Battle", typeof(BattleScreen), "_monsters")]
        public void SharedScenesRetainPersistentDefinitionsAndOwnedInput(string directory, string file,
            Type screenType, string field)
        {
            string path = Root + "/Scenes/" + directory + "/" + file + ".unity";
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path), Is.True);
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Component screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(screenType, true)).Single();
                var serialized = new SerializedObject(screen);
                SerializedProperty definitions = serialized.FindProperty(field);
                var saved = Enumerable.Range(0, definitions.arraySize)
                    .Select(index => definitions.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
                if (screenType == typeof(WorldMapScreen))
                    Assert.That(saved, Is.EqualTo(RealmAdventureCatalog.Load().Worlds));
                else
                {
                    var allDefinitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                        .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>);
                    Assert.That(saved, Is.EquivalentTo(allDefinitions), "Battle must still resolve archived companion IDs.");
                }
                if (screenType == typeof(WorldMapScreen))
                {
                    WorldSelectionView selector = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                    Assert.That(selector.Scroll, Is.Not.Null);
                    Assert.That(selector.Scroll.vertical, Is.True);
                    Assert.That(selector.Scroll.content.rect.height, Is.GreaterThan(selector.Scroll.viewport.rect.height));
                    WorldSelectionNodeView[] cards = selector.GetComponentsInChildren<WorldSelectionNodeView>(true);
                    Assert.That(cards.Select(card => card.Map), Is.EquivalentTo(RealmAdventureCatalog.Load().Worlds));
                    foreach (WorldSelectionNodeView card in cards)
                    {
                        Assert.That(card.transform.IsChildOf(selector.Scroll.content), Is.True, card.Map.Id);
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
