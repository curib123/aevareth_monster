using Aevareth.UI;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerPlayerPrefabTests
    {
        [Test]
        public void PlayerAndSavedCourseUseAuthoredWorldMovementAudio()
        {
            var catalog = JsonUtility.FromJson<NonSkillSfxCatalog>(
                Resources.Load<TextAsset>(NonSkillSfxPlayer.CatalogResource).text);
            foreach (string path in new[] {
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab",
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var audio = prefab.GetComponentInChildren<PlatformerMotionAudio>(true);
                Assert.That(audio, Is.Not.Null, path);
                var fields = new SerializedObject(audio);
                Assert.That(fields.FindProperty("_effects").objectReferenceValue,
                    Is.EqualTo(audio.GetComponent<PlatformerFootstepEffects>()), path);
                foreach (string name in new[] { "_walkCue", "_runCue", "_slideCue", "_landCue" })
                {
                    string id = fields.FindProperty(name).stringValue;
                    var cue = catalog.cues.Single(c => c.id == id);
                    Assert.That(cue.ui, Is.False, id + " must follow the world-sound volume.");
                    Assert.That(Resources.Load<AudioClip>(cue.resource), Is.Not.Null, id);
                }
            }
        }

        [Test]
        public void PlayerHasAuthoredAnimationControllersForBothSelectableCharacters()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            var avatar = prefab.GetComponent<PlatformerAvatar>();
            var fields = new SerializedObject(avatar);
            var animator = fields.FindProperty("_animator")?.objectReferenceValue as Animator;
            Assert.That(animator, Is.Not.Null, "The player must have a saved animator reference.");
            Assert.That(animator.applyRootMotion, Is.False);
            var renderer = animator.GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sprite, Is.Not.Null);
            Assert.That(AssetDatabase.Contains(renderer.sprite), Is.True);
            Assert.That(renderer.sprite.vertices.Length, Is.GreaterThan(4),
                "The saved sprite mesh must retain the original atlas silhouette.");
            var wanderer = fields.FindProperty("_wandererController")?.objectReferenceValue as RuntimeAnimatorController;
            var wayfarer = fields.FindProperty("_wayfarerController")?.objectReferenceValue as RuntimeAnimatorController;
            Assert.That(wanderer, Is.Not.Null);
            Assert.That(wayfarer, Is.Not.Null.And.Not.SameAs(wanderer));
            foreach (var entry in new[] { (id: "wanderer", controller: wanderer), (id: "wayfarer", controller: wayfarer) })
            {
                var controller = entry.controller;
                var clipNames = controller.animationClips.Select(clip => clip.name).ToArray();
                foreach (string state in new[] { "Idle", "Walk", "Jump", "Fall", "Landing", "BumpWall", "BumpCeiling", "Interact" })
                    Assert.That(clipNames, Does.Contain(state), controller.name + " needs " + state);
                foreach (var clip in controller.animationClips)
                {
                    var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip)
                        .Single(curve => curve.type == typeof(SpriteRenderer) && curve.propertyName == "m_Sprite");
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                    {
                        var sprite = key.value as Sprite;
                        Assert.That(sprite, Is.Not.Null, clip.name + " has an empty frame");
                        Assert.That(sprite.name, Does.StartWith("Platformer_"));
                        Assert.That(sprite.texture, Is.Not.Null);
                        Assert.That(AssetDatabase.GetAssetPath(sprite.texture), Does.Contain("/" + entry.id + "-"));
                        Assert.That(sprite.uv.Max(v => v.x) - sprite.uv.Min(v => v.x), Is.GreaterThan(.01f));
                    }
                }
                var landing = controller.animationClips.Single(clip => clip.name == "Landing");
                var sample = new GameObject("Landing clip sample", typeof(SpriteRenderer));
                try
                {
                    landing.SampleAnimation(sample, .05f);
                    Assert.That(sample.transform.localScale.y, Is.LessThan(1f));
                    Assert.That(sample.transform.localScale.x, Is.GreaterThan(1f),
                        "A landing squash should expand slightly as the character compresses.");
                }
                finally { Object.DestroyImmediate(sample); }
            }

            var course = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var coursePlayer = course.GetComponentInChildren<PlatformerAvatar>(true);
            Assert.That(coursePlayer, Is.Not.Null);
            Assert.That(new SerializedObject(coursePlayer).FindProperty("_animator").objectReferenceValue, Is.Not.Null,
                "The walking course must inherit the authored player animation binding.");
        }

        [Test]
        public void AuthoredPlayerContainsPhysicsAndBothExistingCharacterPresentations()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab, Is.Not.Null, "The platformer player must be saved as an editable prefab.");
            var body = prefab.GetComponent<Rigidbody2D>();
            var motor = prefab.GetComponent<PlatformerMotor>();
            var avatar = prefab.GetComponent<PlatformerAvatar>();
            var view = prefab.GetComponentInChildren<ExplorationAvatarView>(true);
            Assert.That(body, Is.Not.Null);
            Assert.That(body.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
            Assert.That(body.freezeRotation, Is.True);
            Assert.That(prefab.GetComponent<CapsuleCollider2D>(), Is.Not.Null);
            Assert.That(motor, Is.Not.Null);
            Assert.That(new SerializedObject(motor).FindProperty("_body").objectReferenceValue, Is.EqualTo(body));
            Assert.That(avatar, Is.Not.Null);
            Assert.That(new SerializedObject(avatar).FindProperty("_view").objectReferenceValue, Is.EqualTo(view));
            Assert.That(new SerializedObject(avatar).FindProperty("_body").objectReferenceValue, Is.EqualTo(body));
            Assert.That(view, Is.Not.Null);
            Assert.That(view.transform.parent.gameObject.activeSelf, Is.False,
                "The platformer uses authored sprite frames instead of creating its legacy atlas sprites at runtime.");
            Assert.That(view.HasDirectionalFrames, Is.True);
            Assert.That(view.Portrait, Is.Not.Null);
            Assert.That(view.Portrait.GetComponent<ExplorationAvatarMesh>(), Is.Not.Null);
            var serialized = new SerializedObject(view);
            Assert.That(serialized.FindProperty("_wayfarerAtlas").objectReferenceValue, Is.Not.Null);
            Assert.That(serialized.FindProperty("_wayfarerFrames").arraySize, Is.EqualTo(24));
        }
    }
}
