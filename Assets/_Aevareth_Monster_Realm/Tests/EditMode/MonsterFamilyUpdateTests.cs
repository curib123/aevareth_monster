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
        [TestCase("terra-crown-badlands", MapElement.Land, "set", "Egyptian Sphinx",
            "shalecrest", "siltwhisk", "dunelarva", "relicub", "dawnfen")]
        [TestCase("tideglass-coast", MapElement.Water, "selendra", "Aegistide",
            "aquafin", "mantarill", "rillkit", "ringcoil", "tideclaw")]
        [TestCase("emberfall-peaks", MapElement.Fire, "fengyra", "Forgehorn",
            "flampio", "broncalf", "emberlyn", "glovik", "pyrekit")]
        public void RegionalRosterHasAuthoredEncountersForEverySuppliedFamily(string worldId, MapElement element,
            string legendaryId, string guardianName, params string[] speciesIds)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            string sceneName = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == worldId).DisplayName;
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Platformer/" + sceneName + ".unity");
            string save = Path.GetTempFileName();
            try
            {
                var worlds = RealmAdventureCatalog.Load().Worlds;
                var map = worlds.Single(world => world.Id == worldId);
                string completed = string.Join(",", worlds.TakeWhile(world => world != map)
                    .Select(world => "\"" + world.Id + "/" + world.CampaignCompletionNodeId + "\""));
                Assert.That(map.Element, Is.EqualTo(element));
                Assert.That(map.EncounterPool.Select(monster => monster.Id), Is.EquivalentTo(speciesIds));
                var wild = map.Nodes.Where(node => node.Trigger == NodeTrigger.Wild && node.StandaloneWildEncounter).ToArray();
                Assert.That(wild.SelectMany(node => node.WildPool).Select(monster => monster.Id),
                    Is.EquivalentTo(speciesIds.Append(legendaryId)));
                var legendary = wild.Single(node => node.Legendary);
                Assert.That(WorldSession.HiddenLegendary(legendary)?.Id, Is.EqualTo(legendaryId));
                var verdant = worlds.Single(world => world.Id == "verdant-reach");
                var legacyWild = verdant.Nodes.Single(node => node.Id == "wild-meadow");
                var guardian = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
                Assert.That(guardian.TrainerMonster.DisplayName, Is.EqualTo(guardianName));
                var view = scene.GetRootGameObjects().SelectMany(gameObject => gameObject.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
                var taps = new SerializedObject(controls).FindProperty("_tapTargets");
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                foreach (var node in wild.Append(guardian))
                {
                    var monster = node == guardian ? node.TrainerMonster : node.WildPool.Single();
                    Assert.That(monster.Element, Is.EqualTo(element), monster.Id);
                    Assert.That(monster.EvolutionFront.Length, Is.EqualTo(3), monster.Id);
                    Assert.That(monster.EvolutionFront.All(sprite => sprite != null), Is.True, monster.Id);
                    Assert.That(view.SupportsLocation(map.Id, node.Id), Is.True, node.Id);
                    var point = points.Single(value => value.Matches(map.Id, node.Id));
                    Assert.That(point.RequiresTap, Is.True, node.Id);
                    Assert.That(Enumerable.Range(0, taps.arraySize).Any(index => taps.GetArrayElementAtIndex(index).objectReferenceValue == point), Is.True, node.Id);
                    var renderer = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
                    Assert.That(renderer.sprite, Is.SameAs(monster.GetFrontForLevel(node.Level)), node.Id);
                    if (node == guardian) continue;

                    File.WriteAllText(save, "{\"version\":17,\"completedNodes\":[" + completed + "]}");
                    var session = new WorldSession(save) { ExplorationContent = false };
                    Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(verdant, legacyWild), Is.False);
                    Assert.That(session.HasNodeEvent(map, node), Is.True, node.Id);
                    Assert.That(session.TryBeginPlatformerTravel(map, node.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(map, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), node.Id);
                    Assert.That(session.Encounter.Enemy, Is.SameAs(monster), node.Id);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                File.Delete(save);
                File.Delete(save + ".bak");
            }
        }

        [Test] public void AllCampaignWorldsOpenOneDistinctGuardianChallengeFromThePlatformer()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var entries = ElementalWorldContent.ReadProductionMonsters().Where(item => !string.IsNullOrEmpty(item.guardianWorldId)).ToArray();
            Assert.That(entries.Select(item => item.guardianWorldId), Is.EquivalentTo(worlds.Where(world => !world.IsEndless).Select(world => world.Id)));
            Assert.That(entries, Has.Length.EqualTo(24));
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
                    var entry = entries.Single(item => item.guardianWorldId == world.Id);
                    var guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(root + "Data/Adventure/Monsters/" + entry.id + ".asset");
                    var node = world.Nodes.Single(value => value.Id == world.GuardianChallengeNodeId);
                    Assert.That(node.TrainerMonster, Is.SameAs(guardian), world.Id);
                    Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Boss));
                    Assert.That(guardian.Element, Is.EqualTo(world.Element));
                    Assert.That(guardian.Type, Is.EqualTo(MonsterType.AncientGuardian));
                    Assert.That(guardian.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.GuardianVictory));
                    Assert.That(guardian.EvolutionFront, Has.Length.EqualTo(3));
                    Assert.That(guardian.EvolutionFront.All(sprite => sprite != null), Is.True, entry.id);
                    Assert.That(guardian.EvolutionBack, Is.EqualTo(guardian.EvolutionFront));
                    Assert.That(guardian.ResolveEvolutionStage(node.Level), Is.EqualTo(3));
                    int courseIndex = Array.IndexOf(PlatformerCourseAudit.WorldIds, world.Id);
                    var course = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[courseIndex])
                        .GetComponent<PlatformerAdventureView>();
                    Assert.That(course.SupportsLocation(world.Id, node.Id), Is.True, world.Id);
                    var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(value => value.Matches(world.Id, node.Id));
                    Assert.That(point.RequiresTap, Is.True, world.Id);
                    var visual = (SpriteRenderer)new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue;
                    Assert.That(visual.sprite, Is.SameAs(guardian.EvolutionFront[2]), world.Id);

                    File.WriteAllText(save, "{\"version\":17,\"completedNodes\":[" + completion + "]}");
                    var session = new WorldSession(save) { ExplorationContent = false };
                    Assert.That(session.TryEnterWorld(world), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(world, node), Is.True, world.Id);
                    Assert.That(session.TryBeginPlatformerTravel(world, node.Id) && session.ArriveAtNode(), Is.True, session.LastError);
                    Assert.That(session.VisitNode(world, node.Id, 1), Is.EqualTo(NodeVisitResult.Battle), world.Id);
                    Assert.That(session.Encounter.Enemy, Is.SameAs(guardian), world.Id);
                }
            }
            finally
            {
                File.Delete(save);
                File.Delete(save + ".bak");
            }
        }

        [Test] public void EveryNewCommonFamilyIsBoundToItsWorldAndSharedCatalogs()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var production = ElementalWorldContent.ReadProductionMonsters();
            var expansion = production.Where(entry => !string.IsNullOrEmpty(entry.worldId) &&
                ElementalWorldContent.ProductionType(entry) == MonsterType.Common).ToArray();
            Assert.That(expansion.Select(entry => entry.worldId).Distinct().Count(), Is.GreaterThanOrEqualTo(15));
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds.All(map => map.EncounterPool.Length > 0), Is.True);
            var packables = AssetDatabase.FindAssets("t:SpriteAtlas", new[] { root + "Art/Atlases/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>)
                .SelectMany(atlas => atlas.GetPackables()).OfType<Sprite>().ToLookup(sprite => sprite);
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
                Assert.That(monster.Type, Is.EqualTo(MonsterType.Common));
                Assert.That(monster.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.Legacy).Or.EqualTo(MonsterAcquisitionMethods.WildEncounter));
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(entry.finalStage));
                Assert.That(monster.EvolutionBack, Is.EqualTo(monster.EvolutionFront));
                Assert.That(monster.EvolutionFront.All(sprite => sprite != null), Is.True, entry.id);
                Assert.That(monster.SkillProgression.All(BattleSkills.IsAvailable), Is.True, entry.id);
                Assert.That(dependencies.All(paths => paths.Contains(definition)), Is.True, entry.id);
                return monster.EvolutionFront;
            }).ToArray();
            Assert.That(sprites.Distinct().Count(), Is.EqualTo(expansion.Sum(entry => entry.finalStage)));
            foreach (var sprite in sprites) Assert.That(packables[sprite].Count(), Is.EqualTo(1), AssetDatabase.GetAssetPath(sprite));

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
                    .Odds.Single(row => row.Kind == DrawRewardKind.Common).EligibleMonsters.ToArray();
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
                    element = element, type = "Common", finalStage = 3, ready = true }).ToArray();
            var expanded = original.Concat(additions).ToArray();
            Assert.DoesNotThrow(() => ElementalWorldContent.ValidateProductionMonsters(expanded));
            var before = ElementalWorldContent.SpeciesByElement(original);
            var after = ElementalWorldContent.SpeciesByElement(expanded);
            for (int index = 0; index < before.Length; index++) Assert.That(after[index], Is.EqualTo(before[index]));
            var unknown = new ElementalWorldContent.ProductionMonster { element = "unknown" };
            Assert.Throws<InvalidOperationException>(() => ElementalWorldContent.ProductionElement(unknown));
        }

        [TestCase("psionic-crystal-nexus")]
        [TestCase("twinfold-confluence")]
        public void CreatorExportPreflightChecksTheRegionalFamilyAndReviewedReferenceWithoutWritingAssets(string world)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            const string id = "creator-admission-test-fixture";
            string sourceManifest = root + "Art/Monsters/manifest.json";
            string mapPath = root + "Data/Adventure/Maps/" + world + ".asset";
            string definition = root + "Data/Adventure/Monsters/" + id + ".asset";
            string spriteTarget = root + "Art/Monsters/" + id + "/stage_1/front.png";
            string manifestHash = Hash(sourceManifest), mapHash = Hash(mapPath);
            string output = "tools/artwork/monster-batches/updates/test-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(output);
            var texture = new Texture2D(1024, 1024, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[1024 * 1024];
                for (int y = 128; y < 896; y++)
                    for (int x = 128; x < 896; x++) pixels[y * 1024 + x] = new Color32(40, 80, 120, 255);
                texture.SetPixels32(pixels); texture.Apply();
                string candidate = output + "/candidate.png", review = output + "/review.json", reference = output + "/reference.fixture";
                string lineupPath = output + "/lineup.json";
                File.WriteAllBytes(candidate, texture.EncodeToPNG());
                File.WriteAllText(reference, "Synthetic preflight checksum fixture. No production approval.");
                var lineup = new CreatorLineupFixture { referenceSha256 = Hash(reference), comparisonSha256 = Hash(candidate) };
                File.WriteAllText(lineupPath, JsonUtility.ToJson(lineup));
                var receipt = new CreatorReviewFixture { sha256 = Hash(candidate), referenceSha256 = Hash(reference),
                    comparisonSha256 = Hash(candidate), familyReviewSha256 = Hash(lineupPath) };
                File.WriteAllText(review, JsonUtility.ToJson(receipt));
                string prepared = output + "/canonical.json";
                File.WriteAllText(prepared, JsonUtility.ToJson(new ElementalWorldContent.ProductionManifest
                {
                    monsters = ElementalWorldContent.ReadProductionMonsters().Append(new ElementalWorldContent.ProductionMonster
                    {
                        id = id, name = "Creator Test Fixture", element = "hybrid", type = "Legendary", worldId = world, finalStage = 1, ready = true
                    }).ToArray()
                }));
                var plan = new MonsterCanonicalSpriteAuthoring.ReplacementPlan
                {
                    schemaVersion = 2, reviewPolicyVersion = 2, canonicalManifestSha256 = manifestHash,
                    referencePath = reference, referenceSha256 = receipt.referenceSha256,
                    preparedCanonicalManifestPath = prepared, preparedCanonicalManifestSha256 = Hash(prepared),
                    protectedDefinitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { root + "Data/Adventure/Monsters" })
                        .Select(AssetDatabase.GUIDToAssetPath).Select(path => new MonsterCanonicalSpriteAuthoring.ProtectedFile { path = path, sha256 = Hash(path) }).ToArray(),
                    families = new[] { new MonsterCanonicalSpriteAuthoring.ReplacementFamily
                    {
                        id = id, name = "Creator Test Fixture", description = "Synthetic native admission fixture.", isNew = true,
                        definitionPath = definition, worldId = world, element = (int)MapElement.Hybrid, type = (int)MonsterType.Legendary,
                        archetypeId = lineup.archetypeId, lineupReviewPath = lineupPath, lineupReviewSha256 = Hash(lineupPath), lineupPreviewPath = candidate,
                        stages = new[] { new MonsterCanonicalSpriteAuthoring.ReplacementStage
                        {
                            stage = 1, pivot = new[] { .5f, .06f }, acceptedWidth = 1024, acceptedHeight = 1024, acceptedPath = candidate,
                            acceptedSha256 = receipt.sha256, reviewPath = review, reviewSha256 = Hash(review),
                            front = new MonsterCanonicalSpriteAuthoring.Source { path = spriteTarget }
                        } }
                    } }
                };
                string planPath = output + "/plan.json";
                File.WriteAllText(planPath, JsonUtility.ToJson(plan));
                Assert.That(MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(planPath).families.Single().id, Is.EqualTo(id));
                plan.reviewPolicyVersion = 0;
                File.WriteAllText(planPath, JsonUtility.ToJson(plan));
                Assert.That(Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(planPath)).Message,
                    Does.Contain("current visual review policy"));
                plan.reviewPolicyVersion = 2;
                var family = plan.families.Single();
                lineup.aestheticallyCoherent = false;
                File.WriteAllText(lineupPath, JsonUtility.ToJson(lineup));
                family.lineupReviewSha256 = Hash(lineupPath);
                File.WriteAllText(planPath, JsonUtility.ToJson(plan));
                Assert.That(Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(planPath)).Message,
                    Does.Contain("whole-family lineup review"));
                lineup.aestheticallyCoherent = true;
                lineup.notes = "Changed synthetic notes after approval.";
                File.WriteAllText(lineupPath, JsonUtility.ToJson(lineup));
                family.lineupReviewSha256 = Hash(lineupPath);
                File.WriteAllText(planPath, JsonUtility.ToJson(plan));
                Assert.That(Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(planPath)).Message,
                    Does.Contain("Exact-pixel"));
                File.AppendAllText(reference, " changed");
                Assert.That(Assert.Throws<InvalidOperationException>(() => MonsterCanonicalSpriteAuthoring.ReadReplacementPlan(planPath)).Message,
                    Does.Contain("Missing or changed production input"));
                Assert.That(Hash(sourceManifest), Is.EqualTo(manifestHash));
                Assert.That(Hash(mapPath), Is.EqualTo(mapHash));
                Assert.That(File.Exists(definition) || File.Exists(spriteTarget), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
                string intended = Path.GetFullPath("tools/artwork/monster-batches/updates") + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(output).StartsWith(intended, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unsafe fixture cleanup path.");
                Directory.Delete(output, true);
            }
        }

        [Serializable] private sealed class CreatorReviewFixture
        {
            public bool approved = true, identityReviewed = true, anatomyReviewed = true, facingReviewed = true, progressionReviewed = true;
            public bool lightBackgroundReviewed = true, darkBackgroundReviewed = true, textureReviewed = true, styleReviewed = true;
            public bool elementReviewed = true, fullSilhouetteReviewed = true, noTextReviewed = true, originalityReviewed = true;
            public bool passed = true, archetypeReviewed = true, aestheticsReviewed = true, transparencyReviewed = true;
            public int stage = 1, width = 1024, height = 1024, reviewPolicyVersion = 2;
            public float score = 9;
            public string reviewer = "synthetic fixture", visualReviewer = "synthetic fixture", authorization = "fixture only",
                notes = "Synthetic test use only. No production artwork was generated or approved.", sha256, referenceSha256,
                familyReviewSha256, comparisonSha256;
        }

        [Serializable] private sealed class CreatorLineupFixture
        {
            public bool passed = true, archetypeCoherent = true, elementIntegrated = true, aestheticallyCoherent = true;
            public int reviewPolicyVersion = 2;
            public int[] revisionStages = Array.Empty<int>();
            public float score = 9;
            public string referenceSha256, comparisonSha256, archetypeId = "manta_ray", reviewer = "synthetic fixture",
                notes = "Synthetic lineup evidence only.", reviewed = "synthetic fixture";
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
                        element = (int)monster.Element, type = (int)monster.Type,
                        stages = Enumerable.Range(1, 3).Select(stage => new MonsterCanonicalSpriteAuthoring.ReplacementStage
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
