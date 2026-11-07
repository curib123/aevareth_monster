using System;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterStageUiSizingTests
    {
        private const string MonsterPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset";

        [Test]
        public void UnregisteredArtworkInheritsBattleWorldFillWithScreenOverrides()
        {
            var sizing = ScriptableObject.CreateInstance<MonsterStageSizing>();
            var texture = new Texture2D(16, 16);
            Sprite sprite = null;
            try
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f));
                sizing.Contexts = new[]
                {
                    new MonsterStageSizing.ContextSetting { Context = MonsterSizeContext.Battle, Fill = .7f },
                    new MonsterStageSizing.ContextSetting { Context = MonsterSizeContext.World, Fill = .8f }
                };
                Vector2 slot = new Vector2(200f, 120f);
                Vector2 battle = sizing.FitSpriteSize(sprite, new Rect(0, 0, 1, 1), slot, MonsterSizeContext.Battle);
                foreach (MonsterSizeContext context in new[] { MonsterSizeContext.Home, MonsterSizeContext.Detail,
                    MonsterSizeContext.Card, MonsterSizeContext.Shop, MonsterSizeContext.Sanctuary,
                    MonsterSizeContext.Progression, MonsterSizeContext.SkillCutIn })
                {
                    Vector2 actual = sizing.FitSpriteSize(sprite, new Rect(0, 0, 1, 1), slot, context);
                    Assert.That(Vector2.Distance(actual, battle), Is.LessThan(.001f), context.ToString());
                }
                sizing.Contexts = new[]
                {
                    new MonsterStageSizing.ContextSetting { Context = MonsterSizeContext.Battle, Fill = .7f },
                    new MonsterStageSizing.ContextSetting { Context = MonsterSizeContext.Home, Fill = .6f },
                    new MonsterStageSizing.ContextSetting { Context = MonsterSizeContext.World, Fill = .8f }
                };
                Assert.That(sizing.FitSpriteSize(sprite, new Rect(0, 0, 1, 1), slot, MonsterSizeContext.Home).y,
                    Is.LessThan(battle.y), "Explicit screen tuning must be preserved.");
            }
            finally
            {
                if (sprite != null) Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(sizing);
            }
        }

        [TestCase(1080f, 1920f)]
        [TestCase(941f, 1672f)]
        public void HomeAndMonsterViewFitTheSameLargeBattleInspiredSilhouette(float width, float height)
        {
            var screen = new Vector2(width, height);
            float monsterViewHeroHeight = Mathf.Min(height * .53f, 1000f);
            Vector2 home = MonsterStageSizing.BattleReferencePortraitMaximum(
                screen, new Vector2(width * .90f, height * .42f));
            Vector2 detail = MonsterStageSizing.BattleReferencePortraitMaximum(
                screen, new Vector2(width * .90f, monsterViewHeroHeight * .86f));
            Assert.That(Vector2.Distance(home, detail), Is.LessThan(.01f),
                "Home and Monster View should reserve identical full portrait silhouette space.");
            Assert.That(home.x, Is.EqualTo(width * .86f).Within(.01f));
            Assert.That(home.y, Is.EqualTo(height * .40f).Within(.01f));

            var sizing = MonsterStageSizing.Load();
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            Assert.That(sizing, Is.Not.Null);
            Assert.That(monster, Is.Not.Null);
            float earlierHeight = 0f;
            foreach (int level in new[] { 1, 80 })
            {
                Sprite sprite = monster.GetFrontForLevel(level);
                Assert.That(sprite, Is.Not.Null);
                Rect visible = sizing.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f));
                Vector2 homeArt = sizing.FitHeroSpriteSize(sprite, visible, home, MonsterSizeContext.Home);
                Vector2 detailArt = sizing.FitHeroSpriteSize(sprite, visible, detail, MonsterSizeContext.Detail);
                Assert.That(Vector2.Distance(homeArt, detailArt), Is.LessThan(.01f),
                    "The same form must have matching actual image dimensions across full screens.");
                Vector2 standard = sizing.FitSpriteSize(sprite, visible, home, MonsterSizeContext.Home);
                Assert.That(homeArt.magnitude, Is.GreaterThanOrEqualTo(standard.magnitude - .01f));
                Assert.That(homeArt.x * visible.width, Is.LessThanOrEqualTo(home.x + .01f));
                Assert.That(homeArt.y * visible.height, Is.LessThanOrEqualTo(home.y + .01f));
                float visibleHeight = homeArt.y * visible.height;
                if (level == 1)
                    Assert.That(homeArt.magnitude, Is.GreaterThan(standard.magnitude * 1.3f),
                        "Stage 1 must no longer be tiny after reserving a full portrait band.");
                else
                    Assert.That(visibleHeight, Is.GreaterThan(earlierHeight),
                        "An evolved form should still appear larger than the starting form.");
                earlierHeight = visibleHeight;
            }

            Vector2 compact = MonsterStageSizing.BattleReferencePortraitMaximum(
                screen, new Vector2(300f, 220f));
            Assert.That(compact.x, Is.LessThanOrEqualTo(300f));
            Assert.That(compact.y, Is.LessThanOrEqualTo(220f));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void ResponsiveCardFittingDoesNotToggleBoundGraphics(bool compact, bool grid)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethGildedMonsterCard.prefab");
            var root = Object.Instantiate(prefab);
            try
            {
                var panel = root.GetComponent<MonsterCardPanel>();
                var fields = new SerializedObject(panel);
                fields.FindProperty("_compactGilded").boolValue = compact;
                fields.FindProperty("_commerceCodexGrid").boolValue = grid;
                fields.ApplyModifiedPropertiesWithoutUndo();
                panel.Show(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath), 80, true, false, "Ready");
                var glyph = (Image)fields.FindProperty("_elementGlyph").objectReferenceValue;
                var label = (Text)fields.FindProperty("_elementLabel").objectReferenceValue;
                var glyphEvents = glyph.gameObject.AddComponent<PresentationRefreshTests.HealthLifecycleCounter>();
                var labelEvents = label.gameObject.AddComponent<PresentationRefreshTests.HealthLifecycleCounter>();
                glyphEvents.EnableCount = glyphEvents.DisableCount = labelEvents.EnableCount = labelEvents.DisableCount = 0;
                for (int i = 0; i < 4; i++) panel.FitPortrait();
                Assert.That(glyphEvents.EnableCount + glyphEvents.DisableCount + labelEvents.EnableCount + labelEvents.DisableCount, Is.Zero,
                    "Size-only layout must not disable and re-enable graphics inside Unity's rebuild loop.");
                Assert.That(glyph.gameObject.activeSelf, Is.True);
                Assert.That(label.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void RestCardRefreshAndRebindingKeepTheAuthoredMotionBase()
        {
            var root = new GameObject("Rest sizing", typeof(RectTransform), typeof(Canvas));
            try
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
                var builder = Type.GetType("Aevareth.Editor.MonsterRestSceneBuilder, Aevareth.Editor");
                var factory = builder.GetMethod("BuildCard", BindingFlags.Static | BindingFlags.NonPublic);
                var card = (MonsterRestCard)factory.Invoke(null, new object[] { root.transform, new[] { monster } });
                var portrait = card.GetComponent<MonsterCardPanel>().Portrait.rectTransform;
                var scale = new Vector3(1.08f, 1.08f, 1f);
                var rotation = Quaternion.Euler(0f, 0f, 3f);
                portrait.localScale = scale; portrait.localRotation = rotation;
                var session = new WorldSession();
                card.Bind(session, monster);
                for (int i = 0; i < 8; i++)
                {
                    portrait.localScale = Vector3.Scale(scale, new Vector3(.99f, 1.025f, 1f));
                    card.Refresh();
                    Assert.That(portrait.localScale, Is.EqualTo(scale));
                }
                portrait.localRotation = rotation * Quaternion.Euler(0f, 0f, -9f);
                card.Bind(session, monster);
                Assert.That(portrait.localScale, Is.EqualTo(scale));
                Assert.That(Quaternion.Angle(portrait.localRotation, rotation), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EvolutionPreviewsKeepStageSizeThroughMotionResizeAndReplay()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            Assert.That(monster, Is.Not.Null);
            Assert.That(MonsterStageSizing.Load(), Is.Not.Null);
            var root = new GameObject("Progression sizing", typeof(RectTransform));
            try
            {
                var parent = (RectTransform)root.transform;
                parent.sizeDelta = new Vector2(800, 600);
                var controller = root.AddComponent<ProgressionSequenceController>();
                Image before = Portrait(root.transform, "Before"), after = Portrait(root.transform, "After");
                var fields = new SerializedObject(controller);
                fields.FindProperty("_portrait").objectReferenceValue = before;
                fields.FindProperty("_afterPortrait").objectReferenceValue = after;
                fields.ApplyModifiedPropertiesWithoutUndo();
                var receipt = MonsterProgressionRecord.Preview(monster, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10));
                controller.Preview(receipt, ProgressionPhase.Evolution, .55f);
                Vector2 oldSize = before.rectTransform.sizeDelta, newSize = after.rectTransform.sizeDelta;
                Assert.That(VisibleHeight(after), Is.GreaterThan(VisibleHeight(before)), "The new form must remain visibly larger during its reveal.");
                Vector3 oldMotion = before.rectTransform.localScale, newMotion = after.rectTransform.localScale;
                Color oldTint = before.color, newTint = after.color;

                parent.sizeDelta *= 2f;
                parent.ForceUpdateRectTransforms();
                // This runtime controller is not ExecuteAlways; exercise its resize boundary explicitly in EditMode.
                var resize = typeof(ProgressionSequenceController).GetMethod("OnRectTransformDimensionsChange", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(resize, Is.Not.Null);
                resize.Invoke(controller, null);
                Assert.That(before.rectTransform.localScale, Is.EqualTo(oldMotion));
                Assert.That(after.rectTransform.localScale, Is.EqualTo(newMotion));
                Assert.That(before.color, Is.EqualTo(oldTint));
                Assert.That(after.color, Is.EqualTo(newTint));
                Assert.That(Vector2.Distance(before.rectTransform.sizeDelta, oldSize * 2), Is.LessThan(.01f));
                Assert.That(Vector2.Distance(after.rectTransform.sizeDelta, newSize * 2), Is.LessThan(.01f));

                controller.SkipAnimation();
                Assert.That(before.rectTransform.localScale, Is.EqualTo(Vector3.one));
                controller.Hide();
                controller.Preview(receipt, ProgressionPhase.Evolution, .55f);
                Assert.That(Vector2.Distance(before.rectTransform.sizeDelta, oldSize * 2), Is.LessThan(.01f), "Reopening must not capture the previous fitted sprite as its socket.");
                Assert.That(Vector2.Distance(after.rectTransform.sizeDelta, newSize * 2), Is.LessThan(.01f));
                Assert.That(receipt.AfterExperience, Is.EqualTo(MonsterGrowth.ExperienceForLevel(10)));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SkillCutInKeepsStageGrowthAcrossRepeatedSamplesAndCasterChanges()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            var root = new GameObject("Cut-in sizing", typeof(RectTransform), typeof(CanvasRenderer));
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
                var cutIn = root.AddComponent<SkillCinematicCutIn>();
                Image portrait = Portrait(root.transform, "Cut-in portrait"), source = Portrait(root.transform, "Caster");
                cutIn.Configure(null, portrait, null, null, null);
                source.sprite = monster.GetFrontForLevel(1);
                cutIn.BeginCast(source, false); cutIn.Sample(0f, true, true);
                Vector2 firstSize = portrait.rectTransform.sizeDelta;
                float firstHeight = VisibleHeight(portrait);
                cutIn.Sample(1f, true, true);
                Assert.That(portrait.rectTransform.sizeDelta, Is.EqualTo(firstSize));
                source.sprite = monster.GetFrontForLevel(80);
                cutIn.BeginCast(source, true); cutIn.Sample(0f, true, true);
                Assert.That(VisibleHeight(portrait), Is.GreaterThan(firstHeight));
                source.sprite = monster.GetFrontForLevel(1);
                cutIn.BeginCast(source, false); cutIn.Sample(0f, true, true);
                Assert.That(portrait.rectTransform.sizeDelta, Is.EqualTo(firstSize));
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Image Portrait(Transform parent, string name)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = Vector2.one * .1f;
            image.rectTransform.anchorMax = Vector2.one * .9f;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            return image;
        }

        private static float VisibleHeight(Image image) => image.rectTransform.rect.height *
            MonsterStageSizing.Load().VisibleBounds(image.sprite, new Rect(0, 0, 1, 1)).height;
    }
}
