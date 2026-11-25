using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CanonicalMonsterPresentationTests
    {
        private MonsterDefinition _monster;
        private Texture2D _texture;
        private Sprite _canonical, _legacy;

        [SetUp] public void SetUp()
        {
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _texture = new Texture2D(8, 8);
            _canonical = Sprite.Create(_texture, new Rect(0, 0, 4, 8), new Vector2(.5f, 0));
            _legacy = Sprite.Create(_texture, new Rect(4, 0, 4, 8), new Vector2(.5f, 0));
            _monster.Front = _canonical;
            _monster.Back = _legacy;
            _monster.EvolutionFront = new[] { _canonical, _canonical, _canonical, _canonical, _canonical };
            _monster.EvolutionBack = new[] { _legacy, _legacy, _legacy, _legacy, _legacy };
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_monster);
            Object.DestroyImmediate(_canonical);
            Object.DestroyImmediate(_legacy);
            Object.DestroyImmediate(_texture);
        }

        [Test] public void CanonicalArtworkDoesNotDependOnLegacyBackReferences()
        {
            _monster.BattlePresentation = new[] { MonsterBattlePresentation.Grounded, MonsterBattlePresentation.Grounded,
                MonsterBattlePresentation.Grounded, MonsterBattlePresentation.Grounded, MonsterBattlePresentation.Grounded };
            foreach (int level in new[] { 1, 20, 40, 60, 80, 100 })
            {
                Assert.That(_monster.GetCanonicalForLevel(level), Is.SameAs(_canonical));
                Assert.That(_monster.GetBackForLevel(level), Is.SameAs(_canonical));
            }
            _monster.Back = null;
            _monster.EvolutionBack = null;
            Assert.That(_monster.GetBackForLevel(100), Is.SameAs(_canonical));
        }

        [Test] public void UnadmittedStagesRetainTheirExistingBackArtwork()
        {
            foreach (int level in new[] { 1, 20, 40, 60, 80, 100 })
                Assert.That(_monster.GetBackForLevel(level), Is.SameAs(_legacy));
            _monster.BattlePresentation = new[] { MonsterBattlePresentation.Grounded };
            Assert.That(_monster.GetBackForLevel(1), Is.SameAs(_canonical));
            Assert.That(_monster.GetBackForLevel(100), Is.SameAs(_legacy), "An incomplete import cannot replace unadmitted stages.");
            _monster.BattlePresentation[0] = default(MonsterBattlePresentation);
            Assert.That(_monster.GetBackForLevel(1), Is.SameAs(_legacy));
            _monster.EvolutionBack = null;
            Assert.That(_monster.GetBackForLevel(100), Is.SameAs(_legacy));
            _monster.Back = null;
            Assert.That(_monster.GetBackForLevel(100), Is.SameAs(_canonical));
        }

        [TestCase(MonsterFacing.Left, true, true)]
        [TestCase(MonsterFacing.Left, false, false)]
        [TestCase(MonsterFacing.Right, true, false)]
        [TestCase(MonsterFacing.Right, false, true)]
        public void OrientationUsesTheCanonicalSpritesAuthoredFacing(MonsterFacing facing, bool faceRight, bool expectedFlip)
        {
            var presentation = MonsterBattlePresentation.Grounded;
            presentation.DefaultFacing = facing;
            _monster.BattlePresentation = new[] { presentation };
            Assert.That(_monster.ShouldFlipForLevel(1, faceRight), Is.EqualTo(expectedFlip));
            Assert.That(_monster.GetCanonicalForLevel(1), Is.SameAs(_canonical));
        }

        [Test] public void StageMetadataFollowsEvolutionWithoutChangingGameplay()
        {
            _monster.MaxHp = 81; _monster.Attack = 13; _monster.Defence = 8;
            var stages = new MonsterBattlePresentation[5];
            for (int i = 0; i < stages.Length; i++)
            {
                stages[i] = MonsterBattlePresentation.Grounded;
                stages[i].CastPoint = new Vector2(.1f + i * .1f, .6f);
            }
            _monster.BattlePresentation = stages;
            foreach (int level in new[] { 1, 20, 40, 60, 80, 100 })
            {
                int index = _monster.GetEvolutionStage(level) - 1;
                Assert.That(_monster.GetBattlePresentationForLevel(level).CastPoint, Is.EqualTo(stages[index].CastPoint));
            }
            _monster.Type = MonsterType.AncientGuardian;
            Assert.That(_monster.GetBattlePresentationForLevel(1).CastPoint, Is.EqualTo(stages[4].CastPoint));
            Assert.That(_monster.MaxHp, Is.EqualTo(81));
            Assert.That(_monster.Attack, Is.EqualTo(13));
            Assert.That(_monster.Defence, Is.EqualTo(8));
        }

        [TestCase(false)] [TestCase(true)]
        public void BattleLayoutKeepsExplicitLowFormsAtHighLevelsAndLegacyPreviewDefaults(bool guardian)
        {
            if (guardian) { _monster.Type = MonsterType.AncientGuardian; _monster.LockedEvolutionStage = 5; }
            int companionStage = guardian ? 1 : 2;
            _monster.EvolutionFront[companionStage - 1] = _legacy;
            var first = MonsterBattlePresentation.Grounded;
            first.CastPoint = new Vector2(.12f, .7f);
            var second = MonsterBattlePresentation.Grounded;
            second.CastPoint = new Vector2(.72f, .3f);
            second.DefaultFacing = MonsterFacing.Right;
            _monster.BattlePresentation = new[] { first, second, MonsterBattlePresentation.Grounded,
                MonsterBattlePresentation.Grounded, MonsterBattlePresentation.Grounded };
            int originalLevelStage = _monster.GetEvolutionStage(80);
            var root = new GameObject("Explicit form layout", typeof(RectTransform), typeof(BattleStageLayout));
            try
            {
                var layout = root.GetComponent<BattleStageLayout>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var enemySprite = typeof(BattleStageLayout).GetField("_enemySprite", flags);
                var playerSprite = typeof(BattleStageLayout).GetField("_playerSprite", flags);
                var enemyPresentation = typeof(BattleStageLayout).GetField("_enemyPresentation", flags);
                var playerPresentation = typeof(BattleStageLayout).GetField("_playerPresentation", flags);
                layout.Configure(null, _monster, _monster, 80, 80, enemyStage: guardian ? 5 : 1, playerStage: companionStage);
                Assert.That(enemySprite.GetValue(layout), Is.SameAs(_canonical));
                Assert.That(playerSprite.GetValue(layout), Is.SameAs(_legacy));
                Assert.That(((MonsterBattlePresentation)enemyPresentation.GetValue(layout)).CastPoint,
                    Is.EqualTo(guardian ? MonsterBattlePresentation.Grounded.CastPoint : first.CastPoint));
                var expectedPlayerPresentation = guardian ? first : second;
                Assert.That(((MonsterBattlePresentation)playerPresentation.GetValue(layout)).CastPoint, Is.EqualTo(expectedPlayerPresentation.CastPoint));
                Assert.That(((MonsterBattlePresentation)playerPresentation.GetValue(layout)).DefaultFacing, Is.EqualTo(expectedPlayerPresentation.DefaultFacing));

                layout.Configure(null, _monster, _monster, 80, 80);
                Assert.That(playerSprite.GetValue(layout), Is.SameAs(_canonical));
                Assert.That(((MonsterBattlePresentation)enemyPresentation.GetValue(layout)).CastPoint,
                    Is.EqualTo(MonsterBattlePresentation.Grounded.CastPoint));
                Assert.That(_monster.GetEvolutionStage(80), Is.EqualTo(originalLevelStage), "Presentation must not mutate the shared definition.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void InvalidOrMissingPresentationUsesAFiniteGroundedFallback()
        {
            _monster.BattlePresentation = new[] { default(MonsterBattlePresentation) };
            Assert.That(_monster.GetBattlePresentationForLevel(1).IsValid, Is.True);
            Assert.That(_monster.GetBattlePresentationForLevel(100).HoverHeight, Is.Zero);
            _monster.BattlePresentation = null;
            Assert.That(_monster.GetBattlePresentationForLevel(1).IsValid, Is.True);
            var malformed = MonsterBattlePresentation.Grounded;
            malformed.CastPoint = new Vector2(float.NaN, .5f);
            Assert.That(malformed.IsValid, Is.False);
        }
    }
}
