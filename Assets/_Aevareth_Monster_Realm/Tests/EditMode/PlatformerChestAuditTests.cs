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
    /// <summary>Checks that each recorded treasure action uses the same art and animation the player sees.</summary>
    public sealed class PlatformerChestAuditTests
    {
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void EveryChestIsOnePropWithOneTreasurePointAndItsAnimation(string worldId)
        {
            const string prefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerTreasureChest.prefab";
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var closedSprite = template.GetComponent<SpriteRenderer>().sprite;
            var controller = template.GetComponent<Animator>().runtimeAnimatorController;
            Assert.That(closedSprite.name, Is.EqualTo("ChestClosed"));
            Assert.That(controller.animationClips.Select(clip => clip.name), Is.EquivalentTo(new[] { "Idle", "Opening", "Opened" }));

            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == worldId);
            using var course = ExplorationWorldAudit.OpenCourse.Open(worldId);
            var points = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var chestPoints = points.Select(point => (Point: point, Fields: new SerializedObject(point)))
                .Where(item => item.Fields.FindProperty("_chest").objectReferenceValue != null).ToArray();
            Assert.That(chestPoints, Is.Not.Empty, worldId);
            var renderers = new List<SpriteRenderer>();
            foreach (var (point, fields) in chestPoints)
            {
                string id = fields.FindProperty("_locationId").stringValue;
                string context = worldId + "/" + id;
                var node = map.Nodes.Single(item => item.Id == id);
                Assert.That(point.Matches(worldId, id) && !node.IsRetired && node.StandaloneGameplay && node.Trigger == NodeTrigger.Treasure,
                    Is.True, context);
                var chest = (PlatformerTreasureChest)fields.FindProperty("_chest").objectReferenceValue;
                var art = chest.GetComponentsInChildren<SpriteRenderer>(true).Single(renderer => renderer.sprite == closedSprite);
                var animator = (Animator)new SerializedObject(chest).FindProperty("_animator").objectReferenceValue;
                Assert.That(art.enabled && animator.enabled && animator.transform.IsChildOf(chest.transform), Is.True, context);
                Assert.That(animator.runtimeAnimatorController, Is.SameAs(controller), context);
                Assert.That(fields.FindProperty("_tapArtwork").objectReferenceValue, Is.SameAs(art), context);
                Assert.That(point.RequiresTap, Is.True, context);
                var hitbox = point.GetComponent<BoxCollider2D>();
                Assert.That(hitbox.enabled && hitbox.isTrigger, Is.True, context);
                var checkpoint = (Transform)fields.FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(Vector2.Distance(checkpoint.position, point.GuidePosition),
                    Is.LessThanOrEqualTo(fields.FindProperty("_interactionDistance").floatValue), context + " can be opened from its saved approach.");
                renderers.Add(art);
            }
            var closed = course.Root.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.sprite == closedSprite);
            Assert.That(renderers, Is.EquivalentTo(closed), worldId + " binds every closed chest drawing to exactly one treasure trigger.");
        }
    }
}
