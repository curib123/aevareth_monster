using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterFamilyUpdateTests
    {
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
