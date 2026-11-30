using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterFamilyUpdateTests
    {
        [Test] public void TerraWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("terra-crown-badlands", MapElement.Land, "shalecrest",
                new[] { "shalecrest", "siltwhisk", "dunelarva", "relicub", "dawnfen" },
                new[] { "Dunebloom", "Siltwhisk", "Duskjackal", "Ambercrest", "Sandcoil" });

        [Test] public void ClearpaneWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("clearpane-terraces", MapElement.Glass, "prismotter",
                new[] { "glasswing", "sharddrake", "prismotter", "gleamgecko", "coilglass" },
                new[] { "Glasswing", "Sharddrake", "Prismtail", "Gleamgecko", "Coilglass" });

        [Test] public void CedarheartWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("cedarheart-grove", MapElement.Wood, "cedarhare",
                new[] { "barkhart", "boughowl", "grovetort", "mossleap", "cedarhare" },
                new[] { "Barkhart", "Boughowl", "Grovetort", "Mossleap", "Cedarfox" });

        [Test] public void SapphireWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("sapphire-spires", MapElement.Crystal, "sapphirlynx",
                new[] { "sapphirlynx", "geodepaw", "facetwing", "quartzdrake", "opalume" },
                new[] { "Sapphirhare", "Geodepaw", "Facetwing", "Quartzdrake", "Opalume" });

        [Test] public void NeonvaultWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("neonvault-sanctum", MapElement.Tech, "voltsable",
                new[] { "circuitbun", "voltsable", "neonraptor", "pulsefin", "bytebell" },
                new[] { "Circuitbun", "Voltsable", "Neonraptor", "Pulsefin", "Bytebell" });

        [Test] public void DragonspireWildRosterUsesFiveSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("dragonspire-aerie", MapElement.Dragonic, "garnetdrake",
                new[] { "garnetdrake", "cloudcoil", "verdantwing", "jadeplate", "veildrake" },
                new[] { "Emeraldrake", "Cloudcoil", "Verdantwing", "Jadeplate", "Veildrake" });

        [Test] public void MythveilWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("mythveil-gardens", MapElement.Mythic, "bloomhart",
                new[] { "petalpixie", "auroracorn", "halogryph", "blossomvixen", "bloomhart" },
                new[] { "Petalpixie", "Auroracorn", "Halogryph", "Blossomvixen", "Bloomhart" });

        [Test] public void SteelcrestWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("steelcrest-citadel", MapElement.Metal, "rivetsnout",
                new[] { "cogwyrm", "bronzetalon", "hammerclad", "rivetsnout", "anviljack" },
                new[] { "Cogwyrm", "Bronzetalon", "Hammerclad", "Rivetsnout", "Anviljack" });

        [Test] public void EmberfrostWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("emberfrost-rift", MapElement.Hybrid, "rimeflare",
                new[] { "rimeflare", "frostmane", "torchfrost", "rimecoil", "snowbrand" },
                new[] { "Rimeflare", "Frostmane", "Torchfrost", "Rimecoil", "Snowbrand" });

        [Test] public void PrismtideWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("prismtide-lagoon", MapElement.Hybrid, "finflare",
                new[] { "prismwyrm", "shrineback", "coralaria", "tidepelt", "finflare", "inkspire" },
                new[] { "Prismwyrm", "Shrineback", "Coralaria", "Tidepelt", "Finflare", "Inkspire" });

        [Test] public void StormrootWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("stormroot-wilds", MapElement.Hybrid, "thunderbough",
                new[] { "thunderbough", "voltgrove", "sparkbloom", "flashplume", "rootshock" },
                new[] { "Thunderbough", "Voltgrove", "Sparkbloom", "Flashplume", "Rootshock" });

        [Test] public void TwinfoldWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("twinfold-confluence", MapElement.Hybrid, "steamwhisk",
                new[] { "dualtalon", "equinohart", "steamwhisk", "duodawn", "tidegem" },
                new[] { "Dualtalon", "Equinohart", "Steamwhisk", "Duodawn", "Tidegem" });

        [Test] public void NexusWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("psionic-crystal-nexus", MapElement.Hybrid, "nexusfennec",
                new[] { "psionhart", "nexusfennec", "mindstone", "prismcrest", "thoughtcoil" },
                new[] { "Psionhart", "Nexusfennec", "Mindstone", "Prismcrest", "Thoughtcoil" });

        [Test] public void EclipseWildRosterUsesSavedHabitatActorsAndStartsBattles() =>
            CheckWildRoster("eclipse-eternum", MapElement.Hybrid, "umbrahale",
                new[] { "eclipsedrake", "umbrahale", "duskphinx", "novarook", "mooncoil" },
                new[] { "Eclipsedrake", "Umbrahale", "Duskphinx", "Novarook", "Mooncoil" });

        private static void CheckWildRoster(string worldId, MapElement element, string challenger, string[] ids, string[] names)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var map = worlds.Single(world => world.Id == worldId);
            var verdant = worlds.Single(world => world.Id == "verdant-reach");
            var legacyWild = verdant.Nodes.Single(node => node.Id == "wild-meadow");
            Assert.That(map.Element, Is.EqualTo(element));
            Assert.That(map.EncounterPool.Select(monster => monster.Id), Is.EqualTo(ids));
            Assert.That(map.EncounterPool.Select(monster => monster.DisplayName), Is.EqualTo(names));
            var habitats = map.Nodes.Where(node => node.Trigger == NodeTrigger.Wild).ToArray();
            Assert.That(habitats.Select(node => node.Id), Is.EqualTo(ids.Select(id => "habitat-" + id)));
            Assert.That(habitats.Select(node => node.WildPool.Single()), Is.EqualTo(map.EncounterPool));
            Assert.That(map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId).TrainerMonster,
                Is.SameAs(map.EncounterPool.Single(monster => monster.Id == challenger)));

            string save = Path.GetTempFileName();
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(gameObject => gameObject.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
                var taps = new SerializedObject(controls).FindProperty("_tapTargets");
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                foreach (var habitat in habitats)
                {
                    var monster = habitat.WildPool.Single();
                    Assert.That(monster.Element, Is.EqualTo(element), monster.Id);
                    Assert.That(monster.GetEvolutionStage(MonsterGrowth.MaxLevel), Is.EqualTo(MonsterGrowth.MaxEvolutionStage), monster.Id);
                    Assert.That(habitat.AllowReplay && habitat.StandaloneWildEncounter, Is.True, habitat.Id);
                    Assert.That(view.SupportsLocation(map.Id, habitat.Id), Is.True, habitat.Id);
                    var point = points.Single(value => value.Matches(map.Id, habitat.Id));
                    Assert.That(point.RequiresTap, Is.False, habitat.Id + " triggers on contact.");
                    Assert.That(Enumerable.Range(0, taps.arraySize).Any(index => taps.GetArrayElementAtIndex(index).objectReferenceValue == point), Is.True, habitat.Id);
                    var renderer = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
                    Assert.That(renderer.sprite, Is.SameAs(monster.GetFrontForLevel(habitat.Level)), habitat.Id);

                    File.WriteAllText(save, "{\"version\":17,\"completedNodes\":[\"" + map.RequiredWorldId + "/" + map.RequiredWorldNodeId + "\"]}");
                    var session = new WorldSession(save) { ExplorationContent = false };
                    Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(verdant, legacyWild), Is.False);
                    Assert.That(session.HasNodeEvent(map, habitat), Is.True, habitat.Id);
                    Assert.That(session.TryBeginPlatformerTravel(map, habitat.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(map, habitat.Id, 1), Is.EqualTo(NodeVisitResult.Battle), habitat.Id);
                    Assert.That(session.Encounter.Enemy, Is.SameAs(monster), habitat.Id);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                File.Delete(save);
                File.Delete(save + ".bak");
            }
        }

        [Test] public void CampaignBossBattlesUseActiveSpeciesAndMatchSavedPlatformerArtwork()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var worlds = RealmAdventureCatalog.Load().Worlds;
            string completion = string.Join(",", worlds.Where(map => !map.IsEndless)
                .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            string save = Path.GetTempFileName();
            try
            {
                foreach (var world in worlds)
                {
                    if (world.IsEndless)
                    {
                        Assert.That(world.GuardianChallengeNodeId, Is.Null.Or.Empty);
                        continue;
                    }
                    var node = world.Nodes.Single(value => value.Id == world.GuardianChallengeNodeId);
                    var boss = node.TrainerMonster;
                    Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Boss));
                    Assert.That(boss, Is.Not.Null, world.Id);
                    Assert.That(boss.IsRetired, Is.False, world.Id);
                    Assert.That(boss.Element, Is.EqualTo(world.Element), world.Id);
                    Assert.That(world.EncounterPool, Does.Contain(boss), world.Id);
                    int courseIndex = Array.IndexOf(PlatformerCourseAudit.WorldIds, world.Id);
                    var course = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[courseIndex])
                        .GetComponent<PlatformerAdventureView>();
                    Assert.That(course.SupportsLocation(world.Id, node.Id), Is.True, world.Id);
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(value => value.Matches(world.Id, node.Id));
                    Assert.That(point.RequiresTap, Is.False, world.Id + " guardian triggers on contact.");
                    var visual = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
                    Assert.That(visual.sprite, Is.SameAs(boss.GetFrontForLevel(boss.ResolveEncounterLevel(node.Level))), world.Id);

                    File.WriteAllText(save, "{\"version\":17,\"completedNodes\":[" + completion + "]}");
                    var session = new WorldSession(save) { ExplorationContent = false };
                    Assert.That(session.TryEnterWorld(world), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(world, node), Is.True, world.Id);
                    Assert.That(session.TryBeginPlatformerTravel(world, node.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(world, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), world.Id);
                    Assert.That(session.Encounter.Enemy, Is.SameAs(boss), world.Id);
                }
            }
            finally
            {
                File.Delete(save);
                File.Delete(save + ".bak");
            }
        }

        [Test] public void EachExpansionSpeciesIsBoundToItsWorldAndSharedCatalogs()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var production = ElementalWorldContent.ReadProductionMonsters();
            var expansion = production.Where(entry => !string.IsNullOrEmpty(entry.worldId)).ToArray();
            Assert.That(expansion, Has.Length.EqualTo(72));
            Assert.That(expansion.Select(entry => entry.worldId).Distinct().Count(), Is.EqualTo(15));
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds.All(map => map.EncounterPool.Length > 0), Is.True);
            const string atlasFolder = root + "Art/Atlases/Monsters";
            var atlasPaths = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { atlasFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.StartsWith(atlasFolder + "/element-expansion-", StringComparison.Ordinal)).ToArray();
            Assert.That(atlasPaths, Is.Not.Empty);
            var packables = atlasPaths.SelectMany(path => AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path).GetPackables()).ToArray();
            string[] scenes = { "Home/Home.unity", "World Map/World Map.unity", "Battle/Battle.unity" };
            var dependencies = scenes.Select(path => AssetDatabase.GetDependencies(root + "Scenes/" + path, false)).ToArray();
            var sprites = expansion.SelectMany(entry =>
            {
                var map = worlds.Single(world => world.Id == entry.worldId);
                string definition = root + "Data/Adventure/Monsters/" + entry.id + ".asset";
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definition);
                Assert.That(monster, Is.Not.Null, entry.id);
                Assert.That(map.EncounterPool, Does.Contain(monster), map.Id);
                Assert.That(monster.Element, Is.EqualTo(map.Element), entry.id);
                Assert.That(monster.IsRetired, Is.False);
                Assert.That(monster.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.Legacy));
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(entry.finalStage));
                Assert.That(monster.EvolutionBack, Is.EqualTo(monster.EvolutionFront));
                Assert.That(monster.EvolutionFront.All(sprite => sprite != null), Is.True, entry.id);
                Assert.That(monster.SkillProgression.All(BattleSkills.IsAvailable), Is.True, entry.id);
                Assert.That(dependencies.All(paths => paths.Contains(definition)), Is.True, entry.id);
                return monster.EvolutionFront;
            }).ToArray();
            var divineSprites = production.Where(entry => entry.kind == MonsterKind.Divine)
                .SelectMany(entry => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    root + "Data/Adventure/Monsters/" + entry.id + ".asset").EvolutionFront);
            Assert.That(packables, Is.Unique);
            Assert.That(packables, Is.EquivalentTo(sprites.Concat(divineSprites)));
            Assert.That(sprites.Distinct().Count(), Is.EqualTo(expansion.Sum(entry => entry.finalStage)));

            var available = worlds.Where(map => expansion.Any(entry => entry.worldId == map.Id))
                .SelectMany(map => map.EncounterPool).ToArray();
            string save = Path.GetTempFileName();
            try
            {
                File.WriteAllText(save, "{\"version\":17,\"crystals\":24}");
                Assert.That(DrawCandidates(new WorldSession(save)), Is.Empty);
                string completion = string.Join(",", worlds.Where(map => !map.IsEndless)
                    .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
                File.WriteAllText(save, "{\"version\":17,\"crystals\":24,\"completedNodes\":[" + completion + "]}");
                Assert.That(DrawCandidates(new WorldSession(save)), Is.EquivalentTo(available));
            }
            finally { File.Delete(save); }

            MonsterDefinition[] DrawCandidates(WorldSession session) =>
                session.GetDrawQuote(DrawMode.Monster, DrawPayment.Crystals, "leafkit", worlds, available)
                    .Odds.Single(row => row.Kind == DrawRewardKind.Companion).EligibleMonsters.ToArray();
        }

        [Test] public void MaterialFamiliesCanDraftTheirAuthoredCompatibleSkillsWithoutChangingTheirElement()
        {
            var template = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/stormkid.asset");
            var monster = UnityEngine.Object.Instantiate(template);
            try
            {
                monster.Id = "metal-update-fixture"; monster.Element = MapElement.Metal;
                string[] before = (string[])monster.SkillProgression.Clone();
                Assert.That(ElementalLearnsets.PrimaryLearnsetElement(monster), Is.EqualTo(MapElement.Electric));
                var draft = ElementalLearnsets.Randomize(monster, 20261124);
                Assert.That(draft, Is.EqualTo(ElementalLearnsets.Randomize(monster, 20261124)));
                Assert.That(draft.All(BattleSkills.IsAvailable), Is.True);
                Assert.That(draft.Select(BattleSkills.Find).Count(skill => skill.Element == MapElement.Electric), Is.GreaterThanOrEqualTo(draft.Length * .7f));
                Assert.That(monster.Element, Is.EqualTo(MapElement.Metal));
                Assert.That(monster.SkillProgression, Is.EqualTo(before));
            }
            finally { UnityEngine.Object.DestroyImmediate(monster); }
        }

        [Test] public void AdditionalElementFamiliesRetainTheOriginalWorldPoolsAndDistinguishLandFromGrass()
        {
            var original = ElementalWorldContent.ReadProductionMonsters();
            var grass = new ElementalWorldContent.ProductionMonster { element = "land" };
            var earth = new ElementalWorldContent.ProductionMonster { element = "terra" };
            Assert.That(ElementalWorldContent.ProductionElement(grass), Is.EqualTo(MapElement.Grass));
            Assert.That(ElementalWorldContent.ProductionElement(earth), Is.EqualTo(MapElement.Land));
            var additions = new[] { "terra", "wood", "metal", "crystal", "glass" }.Select((element, index) =>
                new ElementalWorldContent.ProductionMonster { id = "update-fixture-" + index, name = "Fixture " + index,
                    element = element, finalStage = 5, ready = true }).ToArray();
            var expanded = original.Concat(additions).ToArray();
            Assert.DoesNotThrow(() => ElementalWorldContent.ValidateProductionMonsters(expanded));
            var before = ElementalWorldContent.SpeciesByElement(original);
            var after = ElementalWorldContent.SpeciesByElement(expanded);
            for (int index = 0; index < before.Length; index++) Assert.That(after[index], Is.EqualTo(before[index]));
            var unknown = new ElementalWorldContent.ProductionMonster { element = "unknown" };
            Assert.Throws<InvalidOperationException>(() => ElementalWorldContent.ProductionElement(unknown));
        }

        [Test] public void UnreviewedNativeArtworkIsRejectedBeforeAnyOriginalAssetChanges()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            string output = "tools/artwork/monster-batches/updates/test-" + Guid.NewGuid().ToString("N");
            string sourceManifest = root + "Art/Monsters/manifest.json";
            string definition = root + "Data/Adventure/Monsters/leafkit.asset";
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definition);
            string spritePath = AssetDatabase.GetAssetPath(monster.Front);
            string imageHash = Hash(spritePath), definitionHash = Hash(definition), manifestHash = Hash(sourceManifest);
            Directory.CreateDirectory(output);
            var texture = new Texture2D(1024, 1024, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[1024 * 1024];
                for (int y = 128; y < 896; y++) for (int x = 128; x < 896; x++) pixels[y * 1024 + x] = new Color32(40, 80, 120, 255);
                texture.SetPixels32(pixels); texture.Apply();
                string accepted = output + "/fixture.png", review = output + "/review.json";
                File.WriteAllBytes(accepted, texture.EncodeToPNG());
                File.WriteAllText(review, "{\"approved\":false}");
                File.Copy(sourceManifest, output + "/canonical.json");
                var plan = new MonsterCanonicalSpriteAuthoring.ReplacementPlan
                {
                    schemaVersion = 1, canonicalManifestSha256 = manifestHash,
                    preparedCanonicalManifestPath = output + "/canonical.json", preparedCanonicalManifestSha256 = manifestHash,
                    protectedDefinitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { root + "Data/Adventure/Monsters" })
                        .Select(AssetDatabase.GUIDToAssetPath).Select(path => new MonsterCanonicalSpriteAuthoring.ProtectedFile { path = path, sha256 = Hash(path) }).ToArray(),
                    families = new[] { new MonsterCanonicalSpriteAuthoring.ReplacementFamily
                    {
                        id = monster.Id, name = "Reviewed fixture", description = "Synthetic native admission safety test.",
                        definitionPath = definition, definitionGuid = AssetDatabase.AssetPathToGUID(definition), definitionSha256 = definitionHash,
                        element = (int)monster.Element,
                        stages = Enumerable.Range(1, 5).Select(stage => new MonsterCanonicalSpriteAuthoring.ReplacementStage
                        {
                            stage = stage, acceptedWidth = 1024, acceptedHeight = 1024, acceptedPath = accepted, acceptedSha256 = Hash(accepted),
                            reviewPath = review, reviewSha256 = Hash(review),
                            front = new MonsterCanonicalSpriteAuthoring.Source { path = root + "Art/Monsters/leafkit/stage_" + stage + "/front.png" }
                        }).ToArray()
                    } }
                };
                File.WriteAllText(output + "/plan.json", JsonUtility.ToJson(plan));
                var error = Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(output + "/plan.json"));
                Assert.That(error.Message, Does.Contain("Exact-pixel"));
                Assert.That(Hash(spritePath), Is.EqualTo(imageHash));
                Assert.That(Hash(definition), Is.EqualTo(definitionHash));
                Assert.That(Hash(sourceManifest), Is.EqualTo(manifestHash));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
                string intended = Path.GetFullPath("tools/artwork/monster-batches/updates") + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(output).StartsWith(intended, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe fixture cleanup path.");
                Directory.Delete(output, true);
            }
        }

        private static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
