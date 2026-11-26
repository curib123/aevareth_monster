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

        [Test]
        public void BattleSelectionAndResultPortraitsUseReadableStageAwareFitting()
        {
            var sizing=MonsterStageSizing.Load();
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            Assert.That(sizing,Is.Not.Null);
            Assert.That(monster,Is.Not.Null);
            Sprite small=monster.GetFrontForLevel(1);
            Rect visible=sizing.VisibleBounds(small,new Rect(0f,0f,1f,1f));
            var card=new GameObject("Selection card well",typeof(RectTransform));
            var child=new GameObject("Monster Art",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            try
            {
                card.GetComponent<RectTransform>().sizeDelta=new Vector2(420,350);
                child.transform.SetParent(card.transform,false);
                var art=child.GetComponent<Image>();
                Rect slot=new Rect(-175,-110,350,250);
                Vector2 old=sizing.FitSpriteSize(small,visible,slot.size,MonsterSizeContext.Card);
                MonsterSilhouetteLayout.FitHeroInRect(art,small,visible,slot,MonsterSizeContext.Card);
                Vector2 fit=art.rectTransform.sizeDelta;
                Assert.That(fit.magnitude,Is.GreaterThan(old.magnitude*1.3f));
                Assert.That(fit,Is.EqualTo(sizing.FitHeroSpriteSize(small,visible,slot.size,MonsterSizeContext.Card)));
                Assert.That(fit.x*visible.width,Is.LessThanOrEqualTo(slot.width+.01f));
                Assert.That(fit.y*visible.height,Is.LessThanOrEqualTo(slot.height+.01f));

                Vector2 modal=new Vector2(630,310);
                foreach(Sprite sprite in new[]{small,monster.GetFrontForLevel(80)})
                {
                    var bounds=sizing.VisibleBounds(sprite,new Rect(0,0,1,1));
                    var boosted=sizing.FitHeroSpriteSize(sprite,bounds,modal,MonsterSizeContext.Result);
                    var previous=sizing.FitSpriteSize(sprite,bounds,modal,MonsterSizeContext.Result);
                    Assert.That(boosted.magnitude,Is.GreaterThanOrEqualTo(previous.magnitude-.01f));
                    Assert.That(boosted.x*bounds.width,Is.LessThanOrEqualTo(modal.x+.01f));
                    Assert.That(boosted.y*bounds.height,Is.LessThanOrEqualTo(modal.y+.01f));
                }
                Assert.That(sizing.FitHeroSpriteSize(small,visible,modal,MonsterSizeContext.Result).magnitude,
                    Is.GreaterThan(sizing.FitSpriteSize(small,visible,modal,MonsterSizeContext.Result).magnitude*1.25f),
                    "Victory, retreat and defeat need the same readable early-stage monster sizing.");
            }
            finally { Object.DestroyImmediate(child); Object.DestroyImmediate(card); }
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
            float earlierExtent = 0f;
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
                float visibleExtent = Mathf.Max(homeArt.x * visible.width, homeArt.y * visible.height);
                if (level == 1)
                    Assert.That(homeArt.magnitude, Is.GreaterThan(standard.magnitude * 1.3f),
                        "Stage 1 must no longer be tiny after reserving a full portrait band.");
                else
                    Assert.That(visibleExtent, Is.GreaterThan(earlierExtent),
                        "An evolved form should still appear larger than the starting form.");
                earlierExtent = visibleExtent;
            }

            Vector2 compact = MonsterStageSizing.BattleReferencePortraitMaximum(
                screen, new Vector2(300f, 220f));
            Assert.That(compact.x, Is.LessThanOrEqualTo(300f));
            Assert.That(compact.y, Is.LessThanOrEqualTo(220f));
        }

        [TestCase(150f, 128f)]
        [TestCase(175f, 170f)]
        [TestCase(400f, 380f)]
        public void CodexAndWorldSelectionCardPortraitsAreLargerWithoutClipping(float width, float height)
        {
            var sizing = MonsterStageSizing.Load();
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            Assert.That(sizing, Is.Not.Null);
            Assert.That(monster, Is.Not.Null);
            Assert.That(sizing.IsValid(out string error), Is.True, error);
            var bounds = new Rect(0f, 0f, 1f, 1f);
            var maximum = new Vector2(width * .94f, height * .88f);
            var first = monster.GetFrontForLevel(1);
            var last = monster.GetFrontForLevel(80);
            Assert.That(first, Is.Not.Null);
            Assert.That(last, Is.Not.Null);

            Vector2 oldFirst = sizing.FitSpriteSize(first, bounds, maximum, MonsterSizeContext.Card);
            Vector2 newFirst = sizing.FitHeroSpriteSize(first, bounds, maximum, MonsterSizeContext.Card);
            Assert.That(newFirst.magnitude, Is.GreaterThan(oldFirst.magnitude * 1.5f),
                "The early monster must not remain tiny in World Selection and Codex.");
            foreach (Sprite sprite in new[] { first, last })
            {
                Rect visible = sizing.VisibleBounds(sprite, bounds);
                Vector2 actual = sizing.FitHeroSpriteSize(sprite, bounds, maximum, MonsterSizeContext.Card);
                Assert.That(actual.x * visible.width, Is.LessThanOrEqualTo(maximum.x + .01f));
                Assert.That(actual.y * visible.height, Is.LessThanOrEqualTo(maximum.y + .01f));
            }

            // A shorter evolution family must still show progressive visual growth.
            foreach (var family in new[]
            {
                monster, AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/barkskip.asset")
            })
            {
                Assert.That(family, Is.Not.Null);
                float previous = 0f;
                int count = family.EvolutionFront.Length;
                for (int stage = 1; stage <= count; stage++)
                {
                    float relative = sizing.ForStage(family, stage) / sizing.MaximumScaleFor(family);
                    float boost = sizing.HeroStageBoosts[Mathf.Min(stage - 1, sizing.HeroStageBoosts.Length - 1)];
                    float fraction = Mathf.Min(relative * boost, Mathf.Lerp(.70f, 1f, relative));
                    Assert.That(fraction, Is.GreaterThan(previous + .0001f),
                        family.Id + " stage " + stage + " must remain larger than the previous form.");
                    previous = fraction;
                }
            }
        }

        [Test]
        public void EnlargedWorldSelectionSilhouettePreservesUndiscoveredTintAndPivot()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
            var sizing = MonsterStageSizing.Load();
            var root = new GameObject("Guide portrait well", typeof(RectTransform));
            var art = new GameObject("Monster silhouette", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            try
            {
                art.transform.SetParent(root.transform, false);
                var image = art.GetComponent<Image>();
                Sprite sprite = monster.GetFrontForLevel(1);
                var visible = sizing.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f));
                Vector2 maximum = new Vector2(150f, 128f);
                Vector2 ground = new Vector2(80f, 12f);
                MonsterSilhouetteLayout.FitHeroTinted(image, sprite, visible, ground,
                    maximum, Color.black, MonsterSizeContext.Card);
                Assert.That(image.enabled, Is.True);
                Assert.That(image.color, Is.EqualTo(Color.black),
                    "Undiscovered monsters must remain black silhouettes.");
                Assert.That(image.rectTransform.pivot,
                    Is.EqualTo(sizing.GroundContact(sprite, visible)));
                Assert.That(image.rectTransform.sizeDelta,
                    Is.EqualTo(sizing.FitHeroSpriteSize(sprite, visible, maximum, MonsterSizeContext.Card)));
                Assert.That(image.rectTransform.localScale, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(root); }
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
        public void StarterMonsterSelectionUsesOneElementCircleAndLargePortrait()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/AevarethGildedMonsterCard.prefab");
            var root=Object.Instantiate(prefab);
            try
            {
                var panel=root.GetComponent<MonsterCardPanel>();
                var fields=new SerializedObject(panel);
                fields.FindProperty("_starterCarouselCard").boolValue=true;
                fields.FindProperty("_compactGilded").boolValue=false;
                fields.FindProperty("_commerceCodexGrid").boolValue=false;
                fields.ApplyModifiedPropertiesWithoutUndo();
                root.GetComponent<RectTransform>().sizeDelta=new Vector2(620f,730f);
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterPath);
                panel.Show(monster,1,true,false);
                panel.FitPortrait();
                var ornamental=(CelestialPanelGraphic)fields.FindProperty("_sigil").objectReferenceValue;
                var icon=(Image)fields.FindProperty("_sigilGlyph").objectReferenceValue;
                Assert.That(ornamental.gameObject.activeSelf,Is.False,
                    "The element sprite already includes a circle; never stack an extra badge panel.");
                Assert.That(icon.gameObject.activeSelf,Is.True);
                Assert.That(icon.enabled,Is.True);
                var portrait=panel.Portrait;
                var sizing=MonsterStageSizing.Load();
                Rect visible=sizing.VisibleBounds(portrait.sprite,new Rect(0,0,1,1));
                Vector2 maximum=new Vector2(620f*.90f,730f*.62f);
                Vector2 expected=sizing.FitHeroSpriteSize(portrait.sprite,visible,maximum,MonsterSizeContext.Card);
                Assert.That(Vector2.Distance(portrait.rectTransform.sizeDelta,expected),Is.LessThan(.1f));
                Assert.That(expected.magnitude,Is.GreaterThan(
                    sizing.FitSpriteSize(portrait.sprite,visible,maximum,MonsterSizeContext.Card).magnitude*1.25f));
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
