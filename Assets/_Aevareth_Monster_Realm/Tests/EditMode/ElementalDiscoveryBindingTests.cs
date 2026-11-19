using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalDiscoveryBindingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SavedWorldOwnsTapOnlyLegendaryAndEveryElementalTreasure(string worldId)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
            Assert.That(map, Is.Not.Null, worldId);
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var secrets = map.Nodes.Where(node => WorldSession.HiddenLegendary(node) != null).ToArray();
                Assert.That(secrets, Has.Length.EqualTo(1), worldId + " keeps one canonical Legendary refuge.");
                var treasure = map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure).ToArray();
                Assert.That(treasure, Is.Not.Empty, worldId);
                var elements = new List<Component>();
                foreach (var node in secrets.Concat(treasure))
                {
                    string context = worldId + "/" + node.Id;
                    var point = points.Single(item => item.Matches(worldId, node.Id));
                    Assert.That(point.RequiresTap, Is.True, context + " must never activate from proximity.");
                    var fields = new SerializedObject(point);
                    var artwork = fields.FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
                    Assert.That(artwork, Is.Not.Null, context + " binds a saved tap target.");
                    Assert.That(artwork.sprite, Is.Not.Null, context);
                    Assert.That(artwork.enabled, Is.True, context);
                    Assert.That(artwork.drawMode, Is.EqualTo(SpriteDrawMode.Simple), context + " preserves the artwork's proportions.");
                    Assert.That(fields.FindProperty("_interactionDistance").floatValue, Is.InRange(1.2f, 3f), context);
                    Assert.That(artwork.gameObject.scene, Is.EqualTo(scene), context);
                    var trigger = point.GetComponent<BoxCollider2D>();
                    Assert.That(trigger.enabled && trigger.isTrigger, Is.True, context);
                    Vector3 center = trigger.transform.TransformPoint(trigger.offset);
                    Vector3 half = Vector3.Scale(trigger.transform.lossyScale, trigger.size) * .5f;
                    Assert.That(Mathf.Abs(artwork.bounds.center.x - center.x), Is.LessThanOrEqualTo(Mathf.Abs(half.x) + .05f), context);
                    Assert.That(Mathf.Abs(artwork.bounds.center.y - center.y), Is.LessThanOrEqualTo(Mathf.Abs(half.y) + .05f), context);
                    bool legendary = WorldSession.HiddenLegendary(node) != null;
                    var presentation = fields.FindProperty(legendary ? "_legendaryReveal" : "_chest").objectReferenceValue as Component;
                    Assert.That(presentation, Is.Not.Null, context);
                    var motion = new SerializedObject(presentation).FindProperty("_motion").objectReferenceValue as Component;
                    Assert.That(motion, Is.Not.Null, context + " binds the authored elemental presentation.");
                    elements.Add(motion);
                    AssertMotion(motion, artwork, legendary, context);
                    AssertWorldPresentation(motion, artwork, legendary, worldId, context);
                    AssertGrounded(view, motion.transform, context);
                    AssertPortraitFraming(view, point, artwork, context);
                    if (!legendary)
                    {
                        var animator = new SerializedObject(presentation).FindProperty("_animator").objectReferenceValue as Animator;
                        Assert.That(animator, Is.Not.Null, context);
                        Assert.That(animator.runtimeAnimatorController, Is.Not.Null, context);
                        var names = animator.runtimeAnimatorController.animationClips.Select(clip => clip.name).ToArray();
                        Assert.That(names.Any(name => name.EndsWith("Idle", StringComparison.Ordinal)), Is.True, context);
                        Assert.That(names.Any(name => name.EndsWith("Opening", StringComparison.Ordinal)), Is.True, context);
                        Assert.That(names.Any(name => name.EndsWith("Opened", StringComparison.Ordinal)), Is.True, context);
                        Assert.That(animator.runtimeAnimatorController.animationClips.All(clip => clip.length > 0f), Is.True, context);
                    }
                }
                Assert.That(elements.Distinct().Count(), Is.EqualTo(secrets.Length + treasure.Length),
                    worldId + " does not share mutable animation state between discoveries.");
                foreach (var transform in view.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject), Is.Zero, transform.name);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertMotion(Component motion, SpriteRenderer artwork, bool legendary, string context)
        {
            var fields = new SerializedObject(motion);
            Assert.That(fields.FindProperty("_artwork").objectReferenceValue, Is.SameAs(artwork.transform), context);
            var glow = fields.FindProperty("_glow").objectReferenceValue as SpriteRenderer;
            Assert.That(glow, Is.Not.Null, context);
            Assert.That(glow.sprite, Is.Not.Null, context);
            Assert.That(glow.transform.IsChildOf(motion.transform), Is.True, context);
            var eyes = fields.FindProperty("_eyes");
            Assert.That(eyes.arraySize, Is.EqualTo(legendary ? 2 : 0), context);
            for (int i = 0; i < eyes.arraySize; i++)
            {
                var eye = eyes.GetArrayElementAtIndex(i).objectReferenceValue as SpriteRenderer;
                Assert.That(eye, Is.Not.Null, context);
                Assert.That(eye.sprite, Is.Not.Null, context);
                Assert.That(eye.color.a, Is.LessThanOrEqualTo(.05f), context + " starts with the hidden eyes concealed.");
                Assert.That(eye.sortingOrder, Is.GreaterThan(artwork.sortingOrder), context);
                Assert.That(artwork.bounds.Contains(new Vector3(eye.bounds.center.x, eye.bounds.center.y, artwork.bounds.center.z)), Is.True,
                    context + " eyes stay inside the hiding object.");
            }
            var idle = fields.FindProperty("_idleParticles").objectReferenceValue as ParticleSystem;
            var burst = fields.FindProperty("_revealParticles").objectReferenceValue as ParticleSystem;
            Assert.That(idle, Is.Not.Null, context);
            Assert.That(burst, Is.Not.Null, context);
            Assert.That(idle.main.loop, Is.True, context);
            Assert.That(burst.main.loop, Is.False, context);
            Assert.That(burst.main.playOnAwake, Is.False, context);
            Assert.That(idle.main.maxParticles, Is.InRange(1, 64), context + " limits idle overdraw on Android.");
            Assert.That(burst.main.maxParticles, Is.InRange(1, 96), context + " limits reveal overdraw on Android.");
            Assert.That(idle.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.Not.Null, context);
            Assert.That(burst.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.Not.Null, context);
            var audio = fields.FindProperty("_audio").objectReferenceValue as AudioSource;
            Assert.That(audio, Is.Not.Null, context);
            Assert.That(audio.playOnAwake, Is.False, context);
            foreach (string field in new[] { "_idleSound", "_reactionSound", "_revealSound" })
            {
                var clip = fields.FindProperty(field).objectReferenceValue as AudioClip;
                Assert.That(clip, Is.Not.Null, context + "/" + field);
                Assert.That(clip.length, Is.GreaterThan(.05f), context + "/" + field);
            }
            Assert.That(fields.FindProperty("_shakeSeconds").floatValue, Is.GreaterThan(.1f), context);
            Assert.That(fields.FindProperty("_eyesSeconds").floatValue, Is.GreaterThan(.1f), context);
            Assert.That(fields.FindProperty("_revealSeconds").floatValue, Is.GreaterThan(.1f), context);
        }

        private static void AssertGrounded(PlatformerAdventureView view, Transform presentation, string context)
        {
            var contact = presentation.Find("Ground Contact");
            Assert.That(contact, Is.Not.Null, context + " records the authored terrain contact.");
            bool supported = view.GetComponentsInChildren<BoxCollider2D>(true).Any(box =>
            {
                if (!box.enabled || box.isTrigger || !box.gameObject.activeSelf) return false;
                Vector3 center = box.transform.TransformPoint(box.offset);
                Vector3 half = Vector3.Scale(box.transform.lossyScale, box.size) * .5f;
                return contact.position.x >= center.x - Mathf.Abs(half.x) - .03f &&
                    contact.position.x <= center.x + Mathf.Abs(half.x) + .03f &&
                    Mathf.Abs(contact.position.y - center.y - Mathf.Abs(half.y)) < .08f;
            });
            Assert.That(supported, Is.True, context + " rests on retained enabled terrain.");
        }

        private static void AssertWorldPresentation(Component motion, SpriteRenderer artwork, bool legendary, string worldId, string context)
        {
            var contact = motion.transform.Find("Ground Contact");
            Assert.That(contact.parent, Is.SameAs(motion.transform), context + " terrain contact stays outside presentation offsets.");
            var tread = motion.transform.Find("Painted Tread Presentation");
            if (worldId == "tideglass-coast" || worldId == "stormforge-reach")
            {
                Assert.That(tread, Is.Not.Null, context);
                float offset = legendary ? worldId == "tideglass-coast" ? -.045f : -.1f : -.13f;
                Assert.That(tread.localPosition.y, Is.EqualTo(offset).Within(.001f), context + " aligns with the painted stone tread.");
                Assert.That(artwork.transform.parent, Is.SameAs(tread), context);
                foreach (string field in new[] { "_glow", "_idleParticles", "_revealParticles" })
                {
                    var item = new SerializedObject(motion).FindProperty(field).objectReferenceValue as Component;
                    Assert.That(item.transform.parent, Is.SameAs(tread), context + " keeps effects aligned with the painting.");
                }
            }
            else Assert.That(tread, Is.Null, context + " preserves worlds that already meet their terrain.");
            if (!legendary || worldId != "verdant-reach" && worldId != "umbral-hollow") return;
            var eyes = new SerializedObject(motion).FindProperty("_eyes");
            for (int i = 0; i < 2; i++)
            {
                var occluder = artwork.transform.Find(i == 0 ? "Left Baked Eye Occluder" : "Right Baked Eye Occluder")?.GetComponent<SpriteRenderer>();
                var eye = eyes.GetArrayElementAtIndex(i).objectReferenceValue as SpriteRenderer;
                Assert.That(occluder != null && occluder.enabled && occluder.sprite != null, Is.True, context + " conceals the original painted eye while idle.");
                Assert.That(Vector3.Distance(eye.transform.position, occluder.transform.position), Is.LessThan(.001f), context + " animates the painted eye positions rather than adding another pair.");
                Assert.That(occluder.sortingOrder, Is.LessThan(eye.sortingOrder), context);
            }
            Assert.That(artwork.transform.Find("Concealment").GetComponent<SpriteRenderer>().enabled, Is.False, context);
        }

        private static void AssertPortraitFraming(PlatformerAdventureView view, PlatformerStoryPoint point, SpriteRenderer artwork, string context)
        {
            var camera = view.CourseCamera;
            var follow = camera.GetComponent<PlatformerCamera>();
            typeof(PlatformerCamera).GetField("_camera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(follow, camera);
            Assert.That(point.RestoreCheckpoint(), Is.True, context);
            foreach (float aspect in new[] { 9f / 16f, 9f / 20f, 3f / 4f })
            {
                camera.aspect = aspect;
                follow.SnapToTarget();
                var bounds = artwork.bounds;
                foreach (var corner in new[] { bounds.min, bounds.max })
                {
                    var viewport = camera.WorldToViewportPoint(corner);
                    Assert.That(viewport.x, Is.InRange(0f, 1f), context + " horizontal portrait clearance at " + aspect);
                    Assert.That(viewport.y, Is.InRange(0f, 1f), context + " vertical portrait clearance at " + aspect);
                }
            }
        }
    }
}
