using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterFamilyUpdateTests
    {
        [Test] public void EveryNewCommonFamilyIsBoundToItsWorldAndSharedCatalogs()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var production = ElementalWorldContent.ReadProductionMonsters();
            var expansion = production.Where(entry => !string.IsNullOrEmpty(entry.worldId)).ToArray();
            Assert.That(expansion, Has.Length.EqualTo(15));
            Assert.That(expansion.Select(entry => entry.worldId).Distinct().Count(), Is.EqualTo(expansion.Length));
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds.All(map => map.EncounterPool.Length > 0), Is.True);
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(root + "Art/Atlases/Monsters/element-expansion-01.spriteatlas");
            Assert.That(atlas, Is.Not.Null);
            string[] scenes = { "Home/Home.unity", "World Map/World Map.unity", "Battle/Battle.unity" };
            var dependencies = scenes.Select(path => AssetDatabase.GetDependencies(root + "Scenes/" + path, false)).ToArray();
            var sprites = expansion.SelectMany(entry =>
            {
                var map = worlds.Single(world => world.Id == entry.worldId);
                string definition = root + "Data/Adventure/Monsters/" + entry.id + ".asset";
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(definition);
                Assert.That(monster, Is.Not.Null, entry.id);
                Assert.That(map.EncounterPool, Is.EqualTo(new[] { monster }), map.Id);
                Assert.That(monster.Element, Is.EqualTo(map.Element), entry.id);
                Assert.That(monster.Type, Is.EqualTo(MonsterType.Common));
                Assert.That(monster.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.Legacy));
                Assert.That(ItemIds.EvolutionRelicFor(monster), Is.Not.Null, entry.id);
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(5));
                Assert.That(monster.EvolutionBack, Is.EqualTo(monster.EvolutionFront));
                Assert.That(monster.EvolutionFront.All(sprite => sprite != null), Is.True, entry.id);
                Assert.That(monster.SkillProgression.All(BattleSkills.IsAvailable), Is.True, entry.id);
                Assert.That(dependencies.All(paths => paths.Contains(definition)), Is.True, entry.id);
                return monster.EvolutionFront;
            }).ToArray();
            Assert.That(atlas.GetPackables(), Is.EquivalentTo(sprites));
            Assert.That(sprites.Distinct().Count(), Is.EqualTo(75));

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
                    element = element, type = "Common", finalStage = 5, ready = true }).ToArray();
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
                        element = (int)monster.Element, type = (int)monster.Type,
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
