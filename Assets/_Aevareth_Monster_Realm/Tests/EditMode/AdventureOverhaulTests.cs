using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdventureOverhaulTests
    {
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void WorldRetainsItsStoryAndHasGroundedOptionalCastAndElementalDiscovery(string world)
        {
            using (var opened = ExplorationWorldAudit.OpenCourse.Open(world))
            {
                var root = opened.Root;
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world + ".asset");
                var cast = map.Nodes.Where(n => n.Id.StartsWith("wayfarer-")).ToArray();
                Assert.That(cast.Length, Is.EqualTo(world == "verdant-reach" ? 3 : 1));
                foreach (var node in cast)
                {
                    Assert.That(node.IsStory, Is.False, "Optional characters cannot replace the main story.");
                    Assert.That(node.Portrait, Is.Not.Null);
                    var point = root.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(world, node.Id));
                    Assert.That(point.RequiresTap, Is.True, "A new optional trainer cannot interrupt mandatory travel.");
                    if (node.Trigger == NodeTrigger.Trainer)
                    {
                        Assert.That(node.TryGetTrainerTeam(out var team, out string error), Is.True, error);
                        Assert.That(team.Length, Is.InRange(1, 4));
                        Assert.That(team.All(m => map.EncounterPool.Contains(m.Monster)), Is.True);
                    }
                }
                Assert.That(root.GetComponentsInChildren<PlatformerNpcPresentation>(true).Length, Is.EqualTo(cast.Length));
                var reveal = root.GetComponentsInChildren<PlatformerLegendaryReveal>(true).Single();
                var fields = new SerializedObject(reveal);
                var sprite = (SpriteRenderer)fields.FindProperty("_hidingSprite").objectReferenceValue;
                Assert.That(sprite, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(sprite.sprite), Does.EndWith("/" + world + ".png"));
                var creature = (GameObject)fields.FindProperty("_revealedCreature").objectReferenceValue;
                Assert.That(creature.activeSelf, Is.False, "The Legendary is concealed until deliberately discovered.");
                var ambient = (ParticleSystem)fields.FindProperty("_ambient").objectReferenceValue;
                Assert.That(ambient.main.maxParticles, Is.LessThanOrEqualTo(12));
                Assert.That(map.Nodes.Count(n => n.Trigger == NodeTrigger.Treasure), Is.EqualTo(4));
                Assert.That(map.Nodes.Count(n => WorldSession.HiddenLegendary(n) != null), Is.EqualTo(1));
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void AllWorldRoutesAreConnectedAndSavedCheckpointsRemainSupported(string world)
        {
            using (var opened = ExplorationWorldAudit.OpenCourse.Open(world)) VerdantLinearCourseTests.Check(opened.Root, world);
        }

        [Test]
        public void ExactlyThreeOriginalCharacterSheetsHaveAllFramesAndMatchingPortraits()
        {
            Assert.That(AdventureArtworkImport.Characters.Length, Is.EqualTo(3));
            foreach (string character in AdventureArtworkImport.Characters)
            {
                string path = AdventureArtworkImport.Folder + character + ".png";
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                Assert.That(sprites.Select(s => s.name), Is.EquivalentTo(AdventureArtworkImport.Frames));
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.isReadable || importer.mipmapEnabled, Is.False);
                Assert.That(importer.GetPlatformTextureSettings("Android").format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
                foreach (var sprite in sprites.Where(s => !new[] { "Portrait", "Speaking", "Concerned", "Happy" }.Contains(s.name)))
                    Assert.That(sprite.pivot.y, Is.EqualTo(0), "Each animation frame is grounded at its own visible feet.");
            }
        }
    }
}
