using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterSizingPolicyTests
    {
        private const string MonsterRoot = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        [Test]
        public void SavedPolicyIndexesEveryRetainedFormWithoutChangingLockedGameplayStages()
        {
            var policy = SavedPolicy();
            var monsters = Catalog();
            var expected = new HashSet<Sprite>();
            var production = Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters().ToDictionary(family => family.id);
            Assert.That(monsters, Has.Length.EqualTo(production.Count));
            foreach (var monster in monsters)
            {
                int stages = production[monster.Id].finalStage;
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(stages), monster.Id);
                Assert.That(monster.EvolutionBack, Has.Length.EqualTo(stages), monster.Id);
                for (int stage = 1; stage <= stages; stage++)
                {
                    var sprite = monster.EvolutionFront[stage - 1];
                    Assert.That(sprite, Is.Not.Null, monster.Id + " stage " + stage);
                    Assert.That(monster.EvolutionBack[stage - 1], Is.SameAs(sprite), "Both sides share the canonical form.");
                    Assert.That(expected.Add(sprite), Is.True, "Each family stage keeps its own canonical identity.");
                    Assert.That(policy.TryGetForm(sprite, out MonsterStageSizing.SpriteForm form), Is.True, monster.Id);
                    Assert.That(form.Monster, Is.SameAs(monster));
                    Assert.That(form.Stage, Is.EqualTo(stage), "Authored form metadata must retain locked families' earlier artwork.");
                }
                for (int level = 1; level <= 100; level++)
                {
                    int stage = monster.GetEvolutionStage(level);
                    Assert.That(stage, Is.InRange(1, MonsterGrowth.MaxEvolutionStage), monster.Id);
                    if (monster.LockedEvolutionStage > 0)
                        Assert.That(stage, Is.EqualTo(Mathf.Min(monster.LockedEvolutionStage, MonsterGrowth.MaxEvolutionStage)), monster.Id);
                    Assert.That(policy.TryGetForm(monster.GetFrontForLevel(level), out MonsterStageSizing.SpriteForm front), Is.True);
                    Assert.That(policy.TryGetForm(monster.GetBackForLevel(level), out MonsterStageSizing.SpriteForm back), Is.True);
                    Assert.That(front.Stage, Is.EqualTo(stage), monster.Id + " gameplay front");
                    Assert.That(back.Stage, Is.EqualTo(stage), monster.Id + " gameplay back");
                }
            }
            Assert.That(expected, Has.Count.EqualTo(production.Values.Sum(family => family.finalStage)));
            Assert.That(policy.Forms.Select(form => form.Sprite), Is.EquivalentTo(expected));
        }

        [TestCase(220f, 220f)]
        [TestCase(140f, 260f)]
        [TestCase(320f, 120f)]
        public void EveryCanonicalViewGrowsAtItsStageRatioWithoutStretchOrOverflow(float width, float height)
        {
            var policy = SavedPolicy();
            var theme = CommerceUiTheme.Load();
            var maximum = new Vector2(width, height);
            foreach (MonsterSizeContext context in Enum.GetValues(typeof(MonsterSizeContext)))
                foreach (var monster in Catalog())
                    foreach (var frames in new[] { monster.EvolutionFront, monster.EvolutionBack })
                    {
                        float previousExtent = 0f, previousArea = 0f;
                        for (int stage = 1; stage <= 5; stage++)
                        {
                            var sprite = frames[stage - 1];
                            Rect fallback = theme.VisibleBounds(sprite);
                            Rect visible = policy.VisibleBounds(sprite, fallback);
                            Vector2 size = policy.FitSpriteSize(sprite, fallback, maximum, context);
                            string reason = monster.Id + "/" + AssetDatabase.GetAssetPath(sprite) + "/" + context;
                            AssertFit(sprite, visible, size, maximum, reason);
                            Vector2 body = Vector2.Scale(size, visible.size);
                            float extent = Mathf.Max(body.x, body.y), area = body.x * body.y;
                            if (stage > 1)
                            {
                                Assert.That(extent / previousExtent,
                                    Is.EqualTo(policy.ForStage(stage) / policy.ForStage(stage - 1)).Within(.0003f), reason);
                                Assert.That(area, Is.GreaterThan(previousArea * 1.0001f), reason + " visible footprint");
                            }
                            previousExtent = extent;
                            previousArea = area;
                        }
                    }
        }

        [Test]
        public void CanonicalVisibleAlphaFootprintsGrowAcrossEveryRetainedStageAndFacing()
        {
            var policy = SavedPolicy();
            var theme = CommerceUiTheme.Load();
            foreach (var monster in Catalog())
                foreach (var frames in new[] { monster.EvolutionFront, monster.EvolutionBack })
                {
                    double previous = 0;
                    for (int stage = 1; stage <= 5; stage++)
                    {
                        var sprite = frames[stage - 1];
                        Rect fallback = theme.VisibleBounds(sprite);
                        Rect visible = policy.VisibleBounds(sprite, fallback);
                        Vector2 size = policy.FitSpriteSize(sprite, fallback, new Vector2(280, 280), MonsterSizeContext.Detail);
                        double footprint = VisibleAlphaFraction(sprite, visible) * size.x * size.y;
                        Assert.That(footprint, Is.GreaterThan(previous * 1.0001),
                            monster.Id + "/stage " + stage + "/" + AssetDatabase.GetAssetPath(sprite));
                        previous = footprint;
                    }
                }
        }

        [Test]
        public void AsymmetricPaddingAndPixelDensityDoNotChangeTheVisibleBodySize()
        {
            var monster = NewMonster();
            var sprites = new[] { Sprite(100, 150, 100), Sprite(240, 360, 250) };
            // Both painted bodies occupy forty by ninety source pixels; only padding and PPU differ.
            var bounds = new[] { new Rect(.2f, .1f, .4f, .6f), new Rect(.5f, .2f, 1f / 6f, .25f) };
            var policy = Policy(monster, sprites, bounds, new[] { 1, 1 });
            var maximum = new Vector2(180, 240);
            Vector2 a = policy.FitSpriteSize(sprites[0], bounds[0], maximum, MonsterSizeContext.Detail);
            Vector2 b = policy.FitSpriteSize(sprites[1], bounds[1], maximum, MonsterSizeContext.Detail);
            AssertVector(Vector2.Scale(a, bounds[0].size), Vector2.Scale(b, bounds[1].size));
            Assert.That(b.x / a.x, Is.EqualTo(2.4f).Within(.0001f));
            Assert.That(b.y / a.y, Is.EqualTo(2.4f).Within(.0001f));
            AssertFit(sprites[0], bounds[0], a, maximum, "first padding");
            AssertFit(sprites[1], bounds[1], b, maximum, "second padding");
        }

        [TestCase(.6f)]
        [TestCase(1.8f)]
        public void FamilyTuningReservesOneEnvelopeBeforeApplyingEveryStageRatio(float scale)
        {
            var policy = MixedAspectPolicy();
            policy.FamilyAdjustments[0].Scale = scale;
            var maximum = new Vector2(180, 110);
            float previous = 0;
            for (int stage = 1; stage <= 5; stage++)
            {
                var sprite = policy.Forms[stage - 1].Sprite;
                Rect visible = policy.VisibleBounds(sprite, new Rect(0, 0, 1, 1));
                Vector2 size = policy.FitSpriteSize(sprite, visible, maximum, MonsterSizeContext.Card);
                AssertFit(sprite, visible, size, maximum, "stage " + stage);
                Vector2 body = Vector2.Scale(size, visible.size);
                float extent = Mathf.Max(body.x, body.y);
                if (stage > 1)
                    Assert.That(extent / previous,
                        Is.EqualTo(policy.ForStage(stage) / policy.ForStage(stage - 1)).Within(.0001f),
                        "Clamping individual late stages would erase the intended growth ratio.");
                previous = extent;
            }
        }

        [Test]
        public void ContextFillChangesTheWholeFamilyWithoutChangingProgressionRatios()
        {
            var policy = MixedAspectPolicy();
            foreach (var index in Enumerable.Range(0, policy.Contexts.Length))
            {
                if (policy.Contexts[index].Context == MonsterSizeContext.Interface) policy.Contexts[index].Fill = .8f;
                if (policy.Contexts[index].Context == MonsterSizeContext.Card) policy.Contexts[index].Fill = .4f;
            }
            foreach (var form in policy.Forms)
            {
                Rect visible = policy.VisibleBounds(form.Sprite, new Rect(0, 0, 1, 1));
                Vector2 large = policy.FitSpriteSize(form.Sprite, visible, new Vector2(300, 200), MonsterSizeContext.Interface);
                Vector2 small = policy.FitSpriteSize(form.Sprite, visible, new Vector2(300, 200), MonsterSizeContext.Card);
                AssertVector(small, large * .5f);
            }
        }

        [Test]
        public void BodyAndFootOverridesRemainStableAcrossRepeatedAndDifferentFits()
        {
            var policy = MixedAspectPolicy();
            var sprite = policy.Forms[0].Sprite;
            Rect body = new Rect(.2f, .15f, .6f, .7f);
            Vector2 foot = new Vector2(.43f, .19f);
            policy.SpriteAdjustments[0].VisibleBounds = body;
            policy.SpriteAdjustments[0].OverrideGroundContact = true;
            policy.SpriteAdjustments[0].GroundContact = foot;
            policy.InvalidateCache();
            var maximum = new Vector2(230, 170);
            Rect fallback = new Rect(.1f, .1f, .8f, .8f);
            Vector2 first = policy.FitSpriteSize(sprite, fallback, maximum, MonsterSizeContext.Home);
            for (int repeat = 0; repeat < 20; repeat++)
            {
                policy.FitSpriteSize(sprite, fallback, new Vector2(110, 300), MonsterSizeContext.Card);
                var other = policy.Forms[4].Sprite;
                policy.FitSpriteSize(other, fallback, maximum, MonsterSizeContext.Home);
                AssertVector(policy.FitSpriteSize(sprite, fallback, maximum, MonsterSizeContext.Home), first);
                Assert.That(policy.VisibleBounds(sprite, fallback), Is.EqualTo(body));
                Assert.That(policy.GroundContact(sprite, body), Is.EqualTo(foot));
            }
            var unadjustedFoot = policy.Forms[1].Sprite;
            Rect second = policy.VisibleBounds(unadjustedFoot, fallback);
            Assert.That(policy.GroundContact(unadjustedFoot, second), Is.EqualTo(new Vector2(second.center.x, second.yMin)));
            Assert.That(policy.SpriteAdjustments[0].VisibleBounds, Is.EqualTo(body));
            Assert.That(policy.SpriteAdjustments[0].GroundContact, Is.EqualTo(foot));
        }

        [Test]
        public void UnknownSpriteUsesItsFallbackWithoutFabricatingMonsterIdentity()
        {
            var policy = MixedAspectPolicy();
            var unknown = Sprite(180, 300, 160);
            Rect fallback = new Rect(.2f, .13f, .5f, .7f);
            Assert.That(policy.TryGetForm(unknown, out MonsterStageSizing.SpriteForm _), Is.False);
            Assert.That(policy.VisibleBounds(unknown, fallback), Is.EqualTo(fallback));
            Assert.That(policy.GroundContact(unknown, fallback), Is.EqualTo(new Vector2(fallback.center.x, fallback.yMin)));
            var maximum = new Vector2(110, 230);
            Vector2 fit = policy.FitSpriteSize(unknown, fallback, maximum, MonsterSizeContext.Interface);
            AssertFit(unknown, fallback, fit, maximum, "future sprite fallback");
            AssertVector(policy.FitSpriteSize(unknown, fallback, maximum, MonsterSizeContext.Interface), fit);
        }

        [Test]
        public void NewlyRegisteredSpriteWithoutCachedBoundsRespectsItsCallerBodyFallback()
        {
            var sprite = Sprite(300, 100);
            Rect uprightBody = new Rect(.4f, 0f, .1f, 1f);
            var policy = Policy(NewMonster(), new[] { sprite }, new[] { uprightBody }, new[] { 5 });
            policy.SpriteAdjustments = Array.Empty<MonsterStageSizing.SpriteAdjustment>();
            policy.InvalidateCache();
            Assert.That(policy.TryGetForm(sprite, out MonsterStageSizing.SpriteForm _), Is.True);
            Assert.That(policy.VisibleBounds(sprite, uprightBody), Is.EqualTo(uprightBody));
            var maximum = new Vector2(200, 100);
            Vector2 first = policy.FitSpriteSize(sprite, uprightBody, maximum, MonsterSizeContext.Detail);
            AssertFit(sprite, uprightBody, first, maximum, "Registered future sprite with upright body inside a wide canvas");
            Rect wideBody = new Rect(.1f, .3f, .8f, .1f);
            Vector2 alternate = policy.FitSpriteSize(sprite, wideBody, maximum, MonsterSizeContext.Detail);
            AssertFit(sprite, wideBody, alternate, maximum, "Different supplied bounds must remain safe under the cached envelope");
            AssertVector(policy.FitSpriteSize(sprite, uprightBody, maximum, MonsterSizeContext.Detail), first);
        }

        [Test]
        public void MixedThemedAndOverriddenFormsKeepTheSameEnvelopeInEitherFirstRenderOrder()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterRoot + "/tideclaw.asset");
            var theme = CommerceUiTheme.Load();
            Assert.That(monster, Is.Not.Null);
            Assert.That(theme, Is.Not.Null);
            float normalizedHeight = monster.EvolutionFront.Concat(monster.EvolutionBack).Max(sprite =>
            {
                Vector2 body = Vector2.Scale(sprite.rect.size, theme.VisibleBounds(sprite).size);
                return body.y / Mathf.Max(body.x, body.y);
            });
            Assert.That(normalizedHeight, Is.LessThan(.95f), "This real family must distinguish its wide envelope from a conservative square.");
            var policy = Track(Object.Instantiate(SavedPolicy()));
            var overridden = monster.EvolutionFront[4];
            var ordinary = monster.EvolutionFront[0];
            Rect overrideBounds = theme.VisibleBounds(overridden);
            Rect ordinaryBounds = theme.VisibleBounds(ordinary);
            var maximum = new Vector2(320, 120);
            var originalAdjustments = policy.SpriteAdjustments;
            policy.SpriteAdjustments = originalAdjustments.Where(adjustment => adjustment.Sprite != overridden).ToArray();
            policy.InvalidateCache();
            Vector2 baseline = policy.FitSpriteSize(overridden, overrideBounds, maximum, MonsterSizeContext.Detail);

            // An override equal to the authored bounds must not change any geometry.
            policy.SpriteAdjustments = policy.SpriteAdjustments.Concat(new[] { new MonsterStageSizing.SpriteAdjustment
            { Sprite = overridden, OverrideVisibleBounds = true, VisibleBounds = overrideBounds } }).ToArray();
            policy.InvalidateCache();
            Vector2 overrideFirst = policy.FitSpriteSize(overridden, overrideBounds, maximum, MonsterSizeContext.Detail);
            Vector2 ordinarySecond = policy.FitSpriteSize(ordinary, ordinaryBounds, maximum, MonsterSizeContext.Detail);
            policy.InvalidateCache();
            Vector2 ordinaryFirst = policy.FitSpriteSize(ordinary, ordinaryBounds, maximum, MonsterSizeContext.Detail);
            Vector2 overrideSecond = policy.FitSpriteSize(overridden, overrideBounds, maximum, MonsterSizeContext.Detail);
            Assert.That(overrideFirst, Is.EqualTo(baseline), "First rendering an overridden form must still load its siblings' authored bounds.");
            Assert.That(overrideSecond, Is.EqualTo(baseline));
            Assert.That(ordinarySecond, Is.EqualTo(ordinaryFirst), "InvalidateCache must not make family size depend on first-render order.");
            AssertFit(overridden, overrideBounds, overrideFirst, maximum, "mixed override family");
            AssertFit(ordinary, ordinaryBounds, ordinaryFirst, maximum, "themed sibling");
        }

        [TestCase("missing stages")]
        [TestCase("short stages")]
        [TestCase("equal stages")]
        [TestCase("descending stages")]
        [TestCase("nan stage")]
        [TestCase("infinite stage")]
        [TestCase("zero stage")]
        [TestCase("zero world size")]
        [TestCase("nan world size")]
        [TestCase("duplicate form")]
        [TestCase("null sprite")]
        [TestCase("null monster")]
        [TestCase("stage zero")]
        [TestCase("stage six")]
        [TestCase("duplicate family")]
        [TestCase("zero family scale")]
        [TestCase("nan family scale")]
        [TestCase("duplicate sprite adjustment")]
        [TestCase("empty body")]
        [TestCase("body outside sprite")]
        [TestCase("nan body")]
        [TestCase("foot outside sprite")]
        [TestCase("nan foot")]
        [TestCase("duplicate context")]
        [TestCase("invalid context")]
        [TestCase("zero context fill")]
        [TestCase("nan context fill")]
        public void InvalidInspectorConfigurationIsRejectedWithAnExplanation(string problem)
        {
            var policy = MixedAspectPolicy();
            Assert.That(policy.IsValid(out string initial), Is.True, initial);
            switch (problem)
            {
                case "missing stages": policy.StageScales = null; break;
                case "short stages": policy.StageScales = new[] { .5f, .7f, 1f, 1.4f }; break;
                case "equal stages": policy.StageScales[2] = policy.StageScales[1]; break;
                case "descending stages": policy.StageScales[2] = .4f; break;
                case "nan stage": policy.StageScales[2] = float.NaN; break;
                case "infinite stage": policy.StageScales[2] = float.PositiveInfinity; break;
                case "zero stage": policy.StageScales[0] = 0; break;
                case "zero world size": policy.WorldReferenceSize = new Vector2(0, 2); break;
                case "nan world size": policy.WorldReferenceSize = new Vector2(2, float.NaN); break;
                case "duplicate form": policy.Forms = policy.Forms.Concat(new[] { policy.Forms[0] }).ToArray(); break;
                case "null sprite": policy.Forms[0].Sprite = null; break;
                case "null monster": policy.Forms[0].Monster = null; break;
                case "stage zero": policy.Forms[0].Stage = 0; break;
                case "stage six": policy.Forms[0].Stage = 6; break;
                case "duplicate family": policy.FamilyAdjustments = new[] { policy.FamilyAdjustments[0], policy.FamilyAdjustments[0] }; break;
                case "zero family scale": policy.FamilyAdjustments[0].Scale = 0; break;
                case "nan family scale": policy.FamilyAdjustments[0].Scale = float.NaN; break;
                case "duplicate sprite adjustment": policy.SpriteAdjustments = policy.SpriteAdjustments.Concat(new[] { policy.SpriteAdjustments[0] }).ToArray(); break;
                case "empty body": policy.SpriteAdjustments[0].VisibleBounds = new Rect(.1f, .1f, 0, .5f); break;
                case "body outside sprite": policy.SpriteAdjustments[0].VisibleBounds = new Rect(.8f, .1f, .4f, .5f); break;
                case "nan body": policy.SpriteAdjustments[0].VisibleBounds = new Rect(float.NaN, .1f, .4f, .5f); break;
                case "foot outside sprite":
                    policy.SpriteAdjustments[0].OverrideGroundContact = true;
                    policy.SpriteAdjustments[0].GroundContact = new Vector2(1.2f, .1f); break;
                case "nan foot":
                    policy.SpriteAdjustments[0].OverrideGroundContact = true;
                    policy.SpriteAdjustments[0].GroundContact = new Vector2(.5f, float.NaN); break;
                case "duplicate context": policy.Contexts = policy.Contexts.Concat(new[] { policy.Contexts[0] }).ToArray(); break;
                case "invalid context": policy.Contexts[0].Context = (MonsterSizeContext)999; break;
                case "zero context fill": policy.Contexts[0].Fill = 0; break;
                case "nan context fill": policy.Contexts[0].Fill = float.NaN; break;
                default: Assert.Fail("Unimplemented invalid configuration: " + problem); break;
            }
            Assert.That(policy.IsValid(out string reason), Is.False, problem);
            Assert.That(reason, Is.Not.Null.And.Not.Empty, problem);
        }

        private static MonsterStageSizing SavedPolicy()
        {
            var policy = MonsterStageSizing.Load();
            Assert.That(policy, Is.Not.Null, "The shared authored sizing policy is required.");
            Assert.That(policy.IsValid(out string reason), Is.True, reason);
            return policy;
        }

        private static MonsterDefinition[] Catalog() => AssetDatabase.FindAssets("t:MonsterDefinition", new[] { MonsterRoot })
            .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(monster => !monster.IsRemovedFromRoster)
            .OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();

        private MonsterStageSizing MixedAspectPolicy()
        {
            var sprites = new[] { Sprite(300, 100), Sprite(100, 300), Sprite(240, 240), Sprite(120, 240), Sprite(240, 120) };
            var bounds = new[] { new Rect(.1f, .15f, .8f, .65f), new Rect(.1f, .2f, .6f, .7f),
                new Rect(.1f, .1f, .7f, .7f), new Rect(.2f, .1f, .6f, .8f), new Rect(.05f, .2f, .9f, .6f) };
            return Policy(NewMonster(), sprites, bounds, new[] { 1, 2, 3, 4, 5 });
        }

        private MonsterStageSizing Policy(MonsterDefinition monster, Sprite[] sprites, Rect[] bounds, int[] stages)
        {
            // Production sizing derives its final-stage envelope from the retained evolution arrays.
            monster.EvolutionFront = new Sprite[stages.Max()];
            monster.EvolutionBack = new Sprite[stages.Max()];
            for (int i = 0; i < sprites.Length; i++)
                monster.EvolutionFront[stages[i] - 1] = monster.EvolutionBack[stages[i] - 1] = sprites[i];
            var policy = Track(ScriptableObject.CreateInstance<MonsterStageSizing>());
            policy.StageScales = new[] { .5f, .67f, .85f, 1.1f, 1.4f };
            policy.WorldReferenceSize = new Vector2(2, 2);
            policy.Contexts = Enum.GetValues(typeof(MonsterSizeContext)).Cast<MonsterSizeContext>()
                .Select(context => new MonsterStageSizing.ContextSetting { Context = context, Fill = .85f }).ToArray();
            policy.Forms = sprites.Select((sprite, i) => new MonsterStageSizing.SpriteForm { Sprite = sprite, Monster = monster, Stage = stages[i] }).ToArray();
            policy.FamilyAdjustments = new[] { new MonsterStageSizing.FamilyAdjustment { Monster = monster, Scale = 1 } };
            policy.SpriteAdjustments = sprites.Select((sprite, i) => new MonsterStageSizing.SpriteAdjustment
            { Sprite = sprite, OverrideVisibleBounds = true, VisibleBounds = bounds[i] }).ToArray();
            policy.InvalidateCache();
            return policy;
        }

        private MonsterDefinition NewMonster()
        {
            var monster = Track(ScriptableObject.CreateInstance<MonsterDefinition>());
            monster.Id = "sizing-policy-fixture";
            return monster;
        }

        private Sprite Sprite(int width, int height, float pixelsPerUnit = 100)
        {
            var texture = Track(new Texture2D(width, height, TextureFormat.RGBA32, false));
            return Track(UnityEngine.Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.37f, .2f), pixelsPerUnit));
        }

        private T Track<T>(T value) where T : Object { _created.Add(value); return value; }

        private static void AssertFit(Sprite sprite, Rect visible, Vector2 imageSize, Vector2 maximum, string context)
        {
            Assert.That(float.IsNaN(imageSize.x) || float.IsInfinity(imageSize.x) ||
                float.IsNaN(imageSize.y) || float.IsInfinity(imageSize.y), Is.False, context);
            Assert.That(imageSize.x, Is.GreaterThan(0), context);
            Assert.That(imageSize.y, Is.GreaterThan(0), context);
            Assert.That(imageSize.x / imageSize.y, Is.EqualTo(sprite.rect.width / sprite.rect.height).Within(.0001f), context);
            Vector2 body = Vector2.Scale(imageSize, visible.size);
            Assert.That(body.x, Is.LessThanOrEqualTo(maximum.x + .002f), context);
            Assert.That(body.y, Is.LessThanOrEqualTo(maximum.y + .002f), context);
        }

        private static void AssertVector(Vector2 actual, Vector2 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(.0002f));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(.0002f));
        }

        private static double VisibleAlphaFraction(Sprite sprite, Rect visible)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)), false), Is.True);
                Rect source = MonsterSourcePixels.SourceRect(sprite, texture);
                int left = Mathf.Clamp(Mathf.FloorToInt(source.xMin + source.width * visible.xMin), 0, texture.width);
                int right = Mathf.Clamp(Mathf.CeilToInt(source.xMin + source.width * visible.xMax), 0, texture.width);
                int bottom = Mathf.Clamp(Mathf.FloorToInt(source.yMin + source.height * visible.yMin), 0, texture.height);
                int top = Mathf.Clamp(Mathf.CeilToInt(source.yMin + source.height * visible.yMax), 0, texture.height);
                Color32[] pixels = texture.GetPixels32();
                long covered = 0;
                for (int y = bottom; y < top; y++)
                    for (int x = left; x < right; x++)
                        if (pixels[y * texture.width + x].a >= 32) covered++;
                return covered / ((double)source.width * source.height);
            }
            finally { Object.DestroyImmediate(texture); }
        }
    }
}
