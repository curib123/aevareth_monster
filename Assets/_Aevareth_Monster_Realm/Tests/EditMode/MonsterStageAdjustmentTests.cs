using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterStageAdjustmentTests
    {
        [Test] public void SpriteOverrideCachePreservesAuthoringAndInvalidation()
        {
            var policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            var initial = new Rect(.1f, .2f, .6f, .5f);
            var changed = new Rect(.2f, .1f, .5f, .6f);
            try
            {
                policy.SpriteAdjustments = new[] {
                    new MonsterStageSizing.SpriteAdjustment {
                        Sprite = sprite, OverrideVisibleBounds = true, VisibleBounds = initial,
                        OverrideGroundContact = true, GroundContact = new Vector2(.4f, .3f)
                    }
                };
                Assert.That(policy.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f)), Is.EqualTo(initial));
                Assert.That(policy.GroundContact(sprite, initial), Is.EqualTo(new Vector2(.4f, .3f)));
                Assert.That(policy.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f)), Is.EqualTo(initial));

                policy.SpriteAdjustments[0] = new MonsterStageSizing.SpriteAdjustment {
                    Sprite = sprite, OverrideVisibleBounds = true, VisibleBounds = changed,
                    OverrideGroundContact = true, GroundContact = new Vector2(.6f, .2f)
                };
                policy.InvalidateCache();
                Assert.That(policy.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f)), Is.EqualTo(changed));
                Assert.That(policy.GroundContact(sprite, changed), Is.EqualTo(new Vector2(.6f, .2f)));
            }
            finally
            {
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(policy);
            }
        }

        [Test] public void SpriteOverrideCachePreservesFirstValidEntryForDuplicateLegacySettings()
        {
            var policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            var chosen = new Rect(.1f, .2f, .6f, .5f);
            try
            {
                policy.SpriteAdjustments = new[] {
                    new MonsterStageSizing.SpriteAdjustment { Sprite = sprite, OverrideVisibleBounds = false,
                        OverrideGroundContact = false },
                    new MonsterStageSizing.SpriteAdjustment { Sprite = sprite, OverrideVisibleBounds = true,
                        VisibleBounds = chosen, OverrideGroundContact = true, GroundContact = new Vector2(.7f, .2f) },
                    new MonsterStageSizing.SpriteAdjustment { Sprite = sprite, OverrideVisibleBounds = true,
                        VisibleBounds = new Rect(0f, 0f, 1f, 1f), OverrideGroundContact = true,
                        GroundContact = new Vector2(.8f, .1f) }
                };
                Assert.That(policy.VisibleBounds(sprite, new Rect(0f, 0f, 1f, 1f)), Is.EqualTo(chosen));
                Assert.That(policy.GroundContact(sprite, chosen), Is.EqualTo(new Vector2(.7f, .2f)));
            }
            finally
            {
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(policy);
            }
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void EachFamilyUsesOnlyItsExistingStagesForVisualGrowth(int count)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
            var texture = new Texture2D(8, 8);
            monster.EvolutionFront = new Sprite[count];
            policy.Forms = new MonsterStageSizing.SpriteForm[count];
            policy.StageAdjustments = new MonsterStageSizing.StageAdjustment[count];
            monster.MaxHp = 83; monster.Attack = 17; monster.Defence = 11;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    monster.EvolutionFront[i] = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
                    policy.Forms[i] = new MonsterStageSizing.SpriteForm { Sprite = monster.EvolutionFront[i], Monster = monster, Stage = i + 1 };
                    policy.StageAdjustments[i] = new MonsterStageSizing.StageAdjustment { Monster = monster, Stage = i + 1, Scale = .4f + .2f * i };
                }
                Assert.That(policy.IsValid(out string error), Is.True, error);
                Assert.That(policy.MaximumScaleFor(monster), Is.EqualTo(.4f + .2f * (count - 1)).Within(.0001f));
                float previous = 0;
                for (int i = 0; i < count; i++)
                {
                    Vector2 size = policy.FitSpriteSize(monster.EvolutionFront[i], new Rect(0, 0, 1, 1), new Vector2(400, 300), MonsterSizeContext.Battle);
                    Assert.That(size.x, Is.GreaterThan(previous));
                    Assert.That(size.x, Is.LessThanOrEqualTo(300));
                    previous = size.x;
                }
                Assert.That(monster.EvolutionFront, Has.Length.EqualTo(count));
                Assert.That(monster.GetEvolutionStage(100), Is.EqualTo(Mathf.Min(count, MonsterGrowth.MaxEvolutionStage)));
                Assert.That(new[] { monster.MaxHp, monster.Attack, monster.Defence }, Is.EqualTo(new[] { 83, 17, 11 }));
            }
            finally
            {
                foreach (var sprite in monster.EvolutionFront) if (sprite != null) Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture); Object.DestroyImmediate(policy); Object.DestroyImmediate(monster);
            }
        }

        [TestCase(4, .9f)]
        [TestCase(2, float.NaN)]
        [TestCase(2, .4f)]
        [TestCase(2, 2.1f)]
        public void RejectsNonexistentInvalidOrShrinkingStageOverrides(int stage, float scale)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
            try
            {
                monster.EvolutionFront = new Sprite[3];
                policy.StageAdjustments = new[] { new MonsterStageSizing.StageAdjustment { Monster = monster, Stage = stage, Scale = scale } };
                Assert.That(policy.IsValid(out _), Is.False);
            }
            finally { Object.DestroyImmediate(policy); Object.DestroyImmediate(monster); }
        }

        [Test] public void RejectsDuplicateStageOverrides()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var policy = ScriptableObject.CreateInstance<MonsterStageSizing>();
            try
            {
                monster.EvolutionFront = new Sprite[3];
                var setting = new MonsterStageSizing.StageAdjustment { Monster = monster, Stage = 2, Scale = .7f };
                policy.StageAdjustments = new[] { setting, setting };
                Assert.That(policy.IsValid(out _), Is.False);
            }
            finally { Object.DestroyImmediate(policy); Object.DestroyImmediate(monster); }
        }
    }
}
