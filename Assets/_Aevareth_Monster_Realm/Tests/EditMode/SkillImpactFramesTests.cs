using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillImpactFramesTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Id = "fire-ember-shot";

        [SetUp] public void IsolatedSession() => ValidationSession.RequireSafeStorage();

        [TestCase("fire-ember-shot")]
        [TestCase("grass-leaf-dart")]
        [TestCase("water-bubble-shot")]
        [TestCase("electric-spark-bolt")]
        [TestCase("air-gale-dart")]
        [TestCase("ice-frost-shard")]
        [TestCase("light-radiant-ray")]
        [TestCase("dark-dark-sphere")]
        [TestCase("poison-venom-dart")]
        [TestCase("psychic-mind-bolt")]
        public void SavedImpactUsesSixOrderedSpriteFramesAndItsOwnAnimator(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + id + ".prefab");
            Assert.That(prefab, Is.Not.Null);
            var data = new SerializedObject(prefab);
            var image = (Image)data.FindProperty("_impactFrameImage").objectReferenceValue;
            var animator = (Animator)data.FindProperty("_impactFrameAnimator").objectReferenceValue;
            var frames = data.FindProperty("_impactFrames");
            Assert.That(image, Is.Not.Null); Assert.That(animator, Is.Not.Null);
            Assert.That(image.transform.IsChildOf(prefab.transform), Is.True);
            Assert.That(animator.gameObject, Is.SameAs(image.gameObject));
            Assert.That(image.raycastTarget, Is.False);
            Assert.That(frames.arraySize, Is.EqualTo(6));
            var sprites = Enumerable.Range(0, 6).Select(i => (Sprite)frames.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            for (int i = 0; i < sprites.Length; i++)
            {
                Assert.That(sprites[i], Is.Not.Null);
                Assert.That(sprites[i].name, Is.EqualTo(id + "-impact-" + i.ToString("00")));
                Assert.That(sprites[i].rect, Is.EqualTo(new Rect((i % 3) * 512, (1 - i / 3) * 512, 512, 512)));
                Assert.That(AssetDatabase.GetAssetPath(sprites[i]), Is.EqualTo(Root + "Art/VFX/" + id + "-impact.png"));
            }
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "Animations/Skills/" + id + "-impact.anim");
            var controller = animator.runtimeAnimatorController as AnimatorController;
            Assert.That(clip, Is.Not.Null); Assert.That(controller, Is.Not.Null);
            Assert.That(controller.layers.Any(layer => layer.stateMachine.states.Any(state => state.state.name == "Impact" && state.state.motion == clip)), Is.True);
            var binding = EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite");
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            Assert.That(keys.Length, Is.EqualTo(7));
            for (int i = 0; i < 6; i++) { Assert.That(keys[i].value, Is.SameAs(sprites[i])); Assert.That(keys[i].time, Is.EqualTo(i / 6f).Within(.0001f)); }
            Assert.That(keys[6].value, Is.SameAs(sprites[5]));
            Assert.That(AnimationUtility.GetAnimationClipSettings(clip).loopTime, Is.False);
        }

        [Test]
        public void ImpactSamplesAtContactMirrorsForEnemyAndResetsWithoutMotionOrFlash()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab");
            var parent = new GameObject("Impact test canvas", typeof(RectTransform), typeof(Canvas));
            string preference = AevarethUiPreferences.ReducedFlashKey;
            bool hadPreference = PlayerPrefs.HasKey(preference); int original = PlayerPrefs.GetInt(preference);
            try
            {
                ((RectTransform)parent.transform).sizeDelta = new Vector2(1080, 1920);
                var instance = Object.Instantiate(prefab, parent.transform, false);
                var fields = new SerializedObject(instance);
                var image = (Image)fields.FindProperty("_impactFrameImage").objectReferenceValue;
                var frames = fields.FindProperty("_impactFrames");
                fields.FindProperty("_impactFrameSize").vector2Value = new Vector2(300, 280);
                fields.FindProperty("_impactFrameTint").colorValue = new Color(.9f, .7f, .5f, .8f);
                fields.ApplyModifiedPropertiesWithoutUndo();
                var from = new Vector2(300, 1050); var to = new Vector2(800, 1350);
                PlayerPrefs.SetInt(preference, 0);
                instance.Sample(from, to, instance.LocalTime(.529f), false, false);
                Assert.That(image.color.a, Is.Zero, "No impact frame before contact.");
                instance.Sample(from, to, instance.LocalTime(.53f), false, false);
                Assert.That(image.color.a, Is.GreaterThan(0));
                Assert.That(image.color.r, Is.EqualTo(.9f).Within(.001f), "Authored impact tint is retained.");
                Assert.That(image.rectTransform.sizeDelta, Is.EqualTo(Vector2.Scale(new Vector2(300, 280), ((RectTransform)instance.transform).rect.size / new Vector2(1080, 1920))), "Authored impact size is retained.");
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(0).objectReferenceValue));
                instance.Sample(from, to, instance.LocalTime(.65f), false, false);
                Assert.That(image.sprite, Is.Not.SameAs(frames.GetArrayElementAtIndex(0).objectReferenceValue));
                instance.Sample(to, from, instance.LocalTime(.65f), false, false);
                Assert.That(image.rectTransform.localScale.x, Is.LessThan(0), "An enemy cast mirrors the impact artwork.");
                PlayerPrefs.SetInt(preference, 1);
                instance.Sample(from, to, instance.LocalTime(.55f), true, false);
                Assert.That(image.color.a, Is.LessThanOrEqualTo(.22f));
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(2).objectReferenceValue), "Reduced motion holds one frame.");
                instance.Sample(from, to, instance.LocalTime(.9f), true, false);
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(2).objectReferenceValue));
                instance.ResetEffect(); Assert.That(image.color.a, Is.Zero);
                Assert.That(image.rectTransform.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                Object.DestroyImmediate(parent);
                if (hadPreference) PlayerPrefs.SetInt(preference, original); else PlayerPrefs.DeleteKey(preference);
            }
        }
    }
}
