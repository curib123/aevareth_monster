using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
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

        [Test]
        public void OptionalAstcPolicyOnlyChangesFreshSheetsWithoutArtistOverrides()
        {
            var method = typeof(SkillImpactFramesAuthoring).GetMethod("ConfigureOptionalAndroidAstc",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var settings = new TextureImporterPlatformSettings
            {
                name = "Android", overridden = false, maxTextureSize = 4096,
                format = TextureImporterFormat.ETC2_RGBA8
            };
            bool Configure(bool fresh, bool enabled) =>
                (bool)method.Invoke(null, new object[] { settings, fresh, enabled });

            Assert.That(Configure(true, false), Is.False, "Default authoring does not force ASTC.");
            Assert.That(Configure(false, true), Is.False, "Existing sheets retain their settings.");
            Assert.That(settings.overridden, Is.False);
            Assert.That(settings.maxTextureSize, Is.EqualTo(4096));
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8));
            settings.overridden = true;
            Assert.That(Configure(true, true), Is.False, "An artist's Android override is never replaced.");
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ETC2_RGBA8));
            Assert.That(settings.maxTextureSize, Is.EqualTo(4096));
            settings.overridden = false;
            Assert.That(Configure(true, true), Is.True);
            Assert.That(settings.overridden, Is.True);
            Assert.That(settings.format, Is.EqualTo(TextureImporterFormat.ASTC_8x8));
            Assert.That(settings.maxTextureSize, Is.EqualTo(2048), "Do not rescale the 1536 x 1024 source.");
            Assert.That(settings.textureCompression, Is.EqualTo(TextureImporterCompression.Compressed));
            Assert.That(settings.crunchedCompression, Is.False);
            // The sheet dimensions and each 512px frame both end on 8x8 block
            // boundaries, so compression never shares blocks between frames.
            Assert.That(1536 % 8, Is.Zero);
            Assert.That(1024 % 8, Is.Zero);
            Assert.That(512 % 8, Is.Zero);
            Assert.That(Configure(true, true), Is.False, "Reapplying leaves the new override intact.");
        }

        private static IEnumerable<string> ImpactSkills() => BattleSkills.All
            .Where(skill => File.Exists(Root + "Art/VFX/" + skill.Id + "-impact.png"))
            .Select(skill => skill.Id);

        [TestCaseSource(nameof(ImpactSkills))]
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
            if (BattleSkills.Find(id).Role == SkillRole.Ultimate)
            {
                var size = data.FindProperty("_impactFrameSize").vector2Value;
                Assert.That(size.x, Is.GreaterThan(420), "Finishers use a larger independently editable impact.");
                Assert.That(size.y, Is.GreaterThan(420), "Finishers use a larger independently editable impact.");
            }
        }

        [TestCaseSource(nameof(ImpactSkills))]
        public void AuthoredImpactStaysWithinPortraitBattleReadabilityBounds(string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + id + ".prefab");
            var parent = new GameObject("Impact bounds", typeof(RectTransform), typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta = new Vector2(1080, 1920);
                var instance = Object.Instantiate(prefab, parent.transform, false);
                var image = (Image)new SerializedObject(instance).FindProperty("_impactFrameImage").objectReferenceValue;
                var from = new Vector2(310, 1040); var to = new Vector2(800, 1330);
                foreach (bool enemy in new[] { false, true })
                {
                    instance.Sample(enemy ? to : from, enemy ? from : to, instance.LocalTime(.65f), false, false);
                    var corners = new Vector3[4]; image.rectTransform.GetWorldCorners(corners);
                    var root = (RectTransform)instance.transform;
                    var points = corners.Select(c => (Vector2)root.InverseTransformPoint(c) - root.rect.min).ToArray();
                    Assert.That(points.Min(p => p.x), Is.GreaterThanOrEqualTo(-1), id + " left edge");
                    Assert.That(points.Max(p => p.x), Is.LessThanOrEqualTo(1081), id + " right edge");
                    Assert.That(points.Min(p => p.y), Is.GreaterThanOrEqualTo(719), id + " lower HUD");
                    Assert.That(points.Max(p => p.y), Is.LessThanOrEqualTo(1681), id + " upper HUD");
                }
            }
            finally { Object.DestroyImmediate(parent); }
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
                instance.Sample(from, to, instance.LocalTime(.28f), false, false);
                Assert.That(image.color.a, Is.Zero, "No impact frame before release.");
                instance.Sample(from, to, instance.LocalTime(.31f), false, false);
                Assert.That(image.color.a, Is.GreaterThan(0));
                Assert.That(image.color.r, Is.EqualTo(.9f).Within(.001f), "Authored impact tint is retained.");
                Assert.That(image.rectTransform.sizeDelta, Is.EqualTo(Vector2.Scale(new Vector2(300, 280), ((RectTransform)instance.transform).rect.size / new Vector2(1080, 1920))), "Authored impact size is retained.");
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(0).objectReferenceValue));
                instance.Sample(from, to, instance.LocalTime(.42f), false, false);
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(1).objectReferenceValue), "The build-up plays during release.");
                var root = (RectTransform)instance.transform;
                float fromX = root.rect.xMin + from.x * root.rect.width / 1080f;
                float toX = root.rect.xMin + to.x * root.rect.width / 1080f;
                Assert.That(image.rectTransform.anchoredPosition.x, Is.InRange(fromX + 1, toX - 1), "The release travels from caster to target.");
                instance.Sample(from, to, instance.LocalTime(.529f), false, false);
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(1).objectReferenceValue), "The impact is not shown before contact.");
                instance.Sample(from, to, instance.LocalTime(.53f), false, false);
                Assert.That(image.sprite, Is.SameAs(frames.GetArrayElementAtIndex(2).objectReferenceValue), "The burst lands on contact.");
                Assert.That(image.rectTransform.anchoredPosition.x, Is.EqualTo(toX).Within(.1f), "The impact reaches the target at contact.");
                instance.Sample(from, to, instance.LocalTime(.65f), false, false);
                Assert.That(image.sprite, Is.Not.SameAs(frames.GetArrayElementAtIndex(0).objectReferenceValue));
                instance.Sample(to, from, instance.LocalTime(.65f), false, false);
                Assert.That(image.rectTransform.localScale.x, Is.LessThan(0), "An enemy cast mirrors the impact artwork.");
                PlayerPrefs.SetInt(preference, 1);
                instance.Sample(from, to, instance.LocalTime(.42f), true, false);
                Assert.That(image.color.a, Is.Zero, "Reduced motion skips the traveling frames.");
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

        [TestCase(SkillKind.Buff)]
        [TestCase(SkillKind.Shield)]
        public void SupportImpactStaysOnTheCasterDuringReleaseAndContact(SkillKind kind)
        {
            var skill = BattleSkills.All.First(item => item.Kind == kind && File.Exists(Root + "Art/VFX/" + item.Id + "-impact.png"));
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + skill.Id + ".prefab");
            var parent = new GameObject("Support impact", typeof(RectTransform), typeof(Canvas));
            try
            {
                ((RectTransform)parent.transform).sizeDelta = new Vector2(1080, 1920);
                var instance = Object.Instantiate(prefab, parent.transform, false);
                var image = (Image)new SerializedObject(instance).FindProperty("_impactFrameImage").objectReferenceValue;
                var root = (RectTransform)instance.transform;
                var from = new Vector2(310, 1040); var to = new Vector2(800, 1330);
                var expected = root.rect.min + Vector2.Scale(from / new Vector2(1080, 1920), root.rect.size);
                foreach (float time in new[] { .32f, .42f, .53f, .70f })
                {
                    instance.Sample(from, to, instance.LocalTime(time), false, false);
                    Assert.That(Vector2.Distance(image.rectTransform.anchoredPosition, expected), Is.LessThan(.1f),
                        kind + " remains centered on its caster.");
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
