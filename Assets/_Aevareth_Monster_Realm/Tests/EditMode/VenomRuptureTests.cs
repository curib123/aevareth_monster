using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class VenomRuptureTests
    {
        private const string Id = "poison-venom-rupture";
        private const string PoisonSetupId = "poison-venomglass-dart";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private MonsterDefinition _player, _enemy;

        [TearDown] public void TearDown()
        {
            if (_player != null) Object.DestroyImmediate(_player);
            if (_enemy != null) Object.DestroyImmediate(_enemy);
        }

        private BattleState Battle()
        {
            _player = ScriptableObject.CreateInstance<MonsterDefinition>();
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            _player.Id = _player.DisplayName = "rupture-player";
            _enemy.Id = _enemy.DisplayName = "rupture-enemy";
            _player.Element = _enemy.Element = MapElement.Poison;
            _player.MaxHp = _enemy.MaxHp = 10000;
            _player.SkillProgression = new[] { PoisonSetupId, Id, "grass-leaf-dart", "grass-root-aegis" };
            _enemy.SkillProgression = new[] { "grass-leaf-dart" };
            return new BattleState(_player, _enemy, false, 1, 100, 100, null,
                new MonsterStats(10000, 100, 0, 0), _player.SkillProgression.Select(BattleSkills.Find).ToArray(),
                enemyStats: new MonsterStats(10000, 1, 0, 0), enemyEquipment: new[] { BattleSkills.Find("grass-leaf-dart") });
        }

        private BattleState Restore(BattleSnapshot snapshot) =>
            (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot)), _player, _enemy, new MonsterStats(10000, 100, 0, 0) });

        private static BattleSnapshot Save(BattleState battle) =>
            (BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot", Private).Invoke(battle, null);

        private static void OpponentUses(BattleState battle, string id) =>
            typeof(BattleState).GetMethod("ResolveMove", Private).Invoke(battle, new[]
            {
                typeof(BattleState).GetField("_enemy", Private).GetValue(battle),
                typeof(BattleState).GetField("_player", Private).GetValue(battle), BattleSkills.Find(id), (object)false
            });

        [Test]
        public void PromotesTheOriginalDirectPoisonFinisherWithItsSupportedRules()
        {
            var skill = BattleSkills.Find(Id);
            Assert.That(skill, Is.Not.Null, "Venom Rupture must be promoted from its unimplemented prototype.");
            Assert.That(skill.DisplayName, Is.EqualTo("Venom Rupture"));
            Assert.That(skill.Element, Is.EqualTo(MapElement.Poison));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Direct));
            Assert.That(skill.PowerPercent, Is.EqualTo(130));
            Assert.That(skill.MaxUses, Is.EqualTo(8));
            Assert.That(skill.UnlockLevel, Is.EqualTo(100));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Effects, Is.Not.Null);
            Assert.That(skill.Effects.Hits, Is.EqualTo(1));
            Assert.That(skill.Effects.ConsumesPoison, Is.True);
            Assert.That(skill.Effects.FinisherThresholdPercent, Is.EqualTo(35));
            Assert.That(skill.Effects.FinisherBonusPercent, Is.EqualTo(30));
        }

        [TestCase(0, 10000, 130)]
        [TestCase(1, 10000, 145)]
        [TestCase(2, 10000, 161)]
        [TestCase(3, 10000, 176)]
        [TestCase(0, 3500, 169)]
        [TestCase(3, 3500, 208)]
        [TestCase(0, 3501, 130)]
        public void ExactBonusesAndNonMutatingPreviewMatchTheSingleConfirmedHit(int charges, int hp, int expected)
        {
            var battle = Battle();
            var snapshot = Save(battle);
            snapshot.enemy.hp = hp;
            snapshot.enemy.statuses[(int)StatusKind.Poison] = charges > 0 ? 1 : 0;
            snapshot.enemy.statusHits[(int)StatusKind.Poison] = charges;
            battle = Restore(snapshot);
            Assert.That(battle, Is.Not.Null);
            int usesBefore = battle.GetSkillUses(1);
            for (int query = 0; query < 3; query++)
                Assert.That(battle.PreviewSkillDamage(1), Is.EqualTo(expected), "The card must preview the same noncritical bonus that the resolver will apply.");
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(charges), "Preview never consumes Poison.");
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(usesBefore));
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(expected));
            Assert.That(battle.LastPlayerHits, Is.EqualTo(1));
            Assert.That(battle.LastPlayerCombo, Is.EqualTo(charges > 0));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "Consumed charges cannot produce an extra Poison tick.");
            Assert.That(battle.EnemyHp, Is.EqualTo(hp - expected));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(usesBefore - 1));
        }

        [Test]
        public void VenomglassDartSetsUpTheRealProductionComboAndItSurvivesSaving()
        {
            var battle = Battle();
            int dartUses = battle.GetSkillUses(0), ruptureUses = battle.GetSkillUses(1);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            battle = Restore(Save(battle));
            int hp = battle.EnemyHp;
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.LastPlayerCombo, Is.True);
            Assert.That(battle.LastPlayerDamage, Is.EqualTo(176));
            Assert.That(hp - battle.EnemyHp, Is.EqualTo(176));
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(dartUses - 1));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(ruptureUses - 1));
        }

        [Test]
        public void ThePublishedLiveBattleCarriesEveryEffectResultTheScreenAndAudioRead()
        {
            // The live screen resolves a move on a transactional copy and publishes it; a field that is not carried over
            // would silently keep its old value, so the combo cue could never play outside direct resolver tests.
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            var preview = (BattleState)typeof(BattleState).GetMethod("CopyForTransaction", Private).Invoke(battle, null);
            Assert.That(preview.TryUseSkill(1), Is.True);
            Assert.That(preview.LastPlayerCombo, Is.True);
            Assert.That(battle.LastPlayerCombo, Is.False, "Nothing is visible on the live battle before the commit.");
            typeof(BattleState).GetMethod("PublishTransaction", Private).Invoke(battle, new object[] { preview });
            foreach (string name in new[] { "LastPlayerHits", "LastEnemyHits", "LastPlayerCombo", "LastEnemyCombo", "LastPlayerReflected",
                "LastEnemyReflected", "LastPlayerBurnDamage", "LastEnemyBurnDamage", "LastPlayerDisrupted", "LastEnemyDisrupted" })
            {
                var property = typeof(BattleState).GetProperty(name);
                Assert.That(property, Is.Not.Null, name);
                Assert.That(property.GetValue(battle), Is.EqualTo(property.GetValue(preview)), name + " must survive publication.");
            }
            Assert.That(battle.LastPlayerCombo, Is.True);
            Assert.That(battle.LastPlayerHits, Is.EqualTo(1));
        }

        [Test]
        public void AShieldAbsorbsTheLungeAndAnUnpoisonedTargetDoesNotFakeACombo()
        {
            var battle = Battle();
            OpponentUses(battle, "grass-root-aegis");
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.LastPlayerShieldAbsorbed, Is.EqualTo(130));
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerCombo, Is.False);
            Assert.That(battle.EnemyShield, Is.EqualTo(3870));
            Assert.That(battle.LastPlayerHits, Is.EqualTo(1));
        }

        [Test]
        public void ConfirmedConsumptionEndsThePoisonIndicatorAtTheContactBoundary()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            var root = new GameObject("Venom consumption", typeof(RectTransform), typeof(SkillStatusController));
            try
            {
                var player = new GameObject("Caster", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var enemy = new GameObject("Target", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                player.transform.SetParent(root.transform, false);
                enemy.transform.SetParent(root.transform, false);
                var controller = root.GetComponent<SkillStatusController>();
                controller.Configure(AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(Root + "Data/Adventure/Skills/ElementalSkillPresentations.asset"), player, enemy);
                controller.Synchronize(battle);
                Assert.That(controller.Find(true, StatusKind.Poison).RemainingHits, Is.EqualTo(3));
                controller.PresentActivation(battle, BattleSkills.Find(Id), false);
                Assert.That(controller.Find(true, StatusKind.Poison).RemainingHits, Is.EqualTo(3), "An unconfirmed windup cannot spend the indicator.");
                Assert.That(battle.TryUseSkill(1), Is.True);
                controller.PresentActivation(battle, BattleSkills.Find(Id), false);
                Assert.That(controller.Find(true, StatusKind.Poison), Is.Null, "The consumed Poison must end at contact, before the enemy reply.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SavedPresentationBindsTheCatalogRuneAndThemeArtwork()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VenomRuptureAuthoring.Prefab);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.SkillId, Is.EqualTo(Id));
            Assert.That(AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath).Find(Id), Is.SameAs(prefab));
            Assert.That(AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset").Find(Id), Is.SameAs(prefab.Artwork));
            Assert.That(AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset").FindSprite("rune_" + Id), Is.SameAs(prefab.Artwork));
            Assert.That(prefab.Artwork, Is.Not.Null);
        }

        [Test]
        public void AssignedMonsterFamiliesLearnVenomRuptureAtTheirFinalMilestone()
        {
            var rupture = BattleSkills.Find(Id);
            var dart = BattleSkills.Find(PoisonSetupId);
            var learners = Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset")
                .Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>)
                .Where(monster => monster != null && !monster.IsRetired && monster.SkillProgression.Contains(Id)).ToArray();
            Assert.That(learners.Any(monster => monster.Element == MapElement.Poison &&
                SkillLearning.UnlockLevel(monster, dart) > 0), Is.True,
                "At least one native family must be able to prepare and use the combo with its own authored moves.");
            Assert.That(learners.Any(monster => monster.Id == "pyrekit" && monster.Element == MapElement.Fire), Is.True,
                "Pyrekit's authored cross-element capstone remains learnable.");
            foreach (var monster in learners)
            {
                ElementalLearnsetTests.AssertFollowsRule(monster, rupture);
                int unlock = SkillLearning.UnlockLevel(monster, rupture);
                Assert.That(unlock, Is.EqualTo(rupture.UnlockLevel), monster.Id);
                Assert.That(monster.SkillProgression.Last(), Is.EqualTo(Id), monster.Id);
                Assert.That(SkillLearning.Eligible(rupture, monster, unlock - 1, default), Is.False, monster.Id);
                Assert.That(SkillLearning.Eligible(rupture, monster, unlock, default), Is.True, monster.Id);
                int dartUnlock = SkillLearning.UnlockLevel(monster, dart);
                if (dartUnlock > 0)
                    Assert.That(dartUnlock, Is.LessThan(unlock), monster.Id + " learns its own Poison setup first.");
            }
        }

        [Test]
        public void SixOriginalCuesAndTwelveCastFramesBackTheSavedPresentation()
        {
            var cast = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VenomRuptureAuthoring.Prefab);
            var cues = new[] { cast.Cue(0), cast.Cue(1), cast.Cue(2), cast.Cue(3), cast.RecoveryCue, cast.ComboImpactCue };
            Assert.That(cues.All(cue => cue != null), Is.True);
            Assert.That(cues.Distinct().Count(), Is.EqualTo(6), "Five cast phases and the optional combo impact are all distinct clips.");
            Assert.That(cues.Select(cue => AssetDatabase.GetAssetPath(cue)).All(path => path.Contains("poison-venom-rupture-")), Is.True,
                "No other skill's sound is reused.");
            var frames = AssetDatabase.LoadAllAssetsAtPath(VenomRuptureAuthoring.Sheet).OfType<Sprite>().ToArray();
            Assert.That(frames.Length, Is.EqualTo(12));
            Assert.That(frames.All(f => f.rect.size == new Vector2(512, 512)), Is.True);
            Assert.That(cast.AuthoredSequence.Sprites.SelectMany(t => t.Frames).Distinct(), Is.EquivalentTo(frames));
        }

        [Test]
        public void AuthoredLungeReachesContactAtOneTargetReactionAndReturnsExactlyHome()
        {
            var cast = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VenomRuptureAuthoring.Prefab);
            var score = cast.AuthoredSequence;
            Assert.That(cast.Duration, Is.EqualTo(VenomRuptureAuthoring.Duration));
            Assert.That(cast.PreparationTime, Is.EqualTo(.08f).Within(1e-5f));
            Assert.That(cast.ReleaseTime, Is.EqualTo(VenomRuptureAuthoring.Release).Within(1e-5f));
            Assert.That(cast.ContactTime, Is.EqualTo(VenomRuptureAuthoring.Contact).Within(1e-5f));
            Assert.That(cast.RecoveryTime, Is.EqualTo(VenomRuptureAuthoring.Recovery).Within(1e-5f));
            Assert.That(score.CasterAnimatesAfterContact, Is.True, "The caster returns after contact instead of freezing at the target.");
            string[] names = { "Toxin spines gather", "Venom shoulder rush", "Spent spines dissolve" };
            float[] starts = { .03f, .26f, .82f }, ends = { .26f, .56f, .98f };
            var anchors = new[] { SkillAuthoredSequence.Anchor.Caster, SkillAuthoredSequence.Anchor.Caster, SkillAuthoredSequence.Anchor.Caster };
            Assert.That(score.Sprites.Length, Is.EqualTo(names.Length));
            for (int i = 0; i < names.Length; i++)
            {
                Assert.That(score.Sprites[i].Image.name, Is.EqualTo(names[i]));
                Assert.That(score.Sprites[i].Start, Is.EqualTo(starts[i]).Within(1e-5f), names[i]);
                Assert.That(score.Sprites[i].End, Is.EqualTo(ends[i]).Within(1e-5f), names[i]);
                Assert.That(score.Sprites[i].Anchor, Is.EqualTo(anchors[i]), names[i]);
            }
            Assert.That(score.ImpactParticles.Where(t => t.Anchor == SkillAuthoredSequence.Anchor.Target).Min(t => t.Start), Is.EqualTo(cast.ContactTime).Within(1e-5f),
                "Nothing reaches the target before the contact marker.");
            Assert.That(score.CasterAdvance.Evaluate(0), Is.Zero.Within(1e-4f));
            Assert.That(score.CasterAdvance.Evaluate(cast.ContactTime), Is.EqualTo(1).Within(.02f), "The shoulder reaches the target's visible body.");
            Assert.That(score.CasterAdvance.Evaluate(cast.RecoveryTime), Is.GreaterThan(.5f).And.LessThan(1f), "The return starts after the recovery marker.");
            for (float t = 0; t <= 1.001f; t += .01f)
            {
                Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(1e-4f), "The real monster stays visible throughout.");
                Assert.That(score.CasterAdvance.Evaluate(t), Is.InRange(-.001f, 1.001f));
                Assert.That(score.CameraZoom.Evaluate(t), Is.InRange(.999f, 1.046f));
                Assert.That(score.CameraShake.Evaluate(t), Is.InRange(-.001f, 5.001f));
            }
            Assert.That(score.CameraShake.Evaluate(cast.ContactTime - .002f), Is.Zero.Within(1e-3f), "No shake before contact.");
            foreach (var curve in new[] { score.CasterAdvance, score.CasterLift, score.CasterLean, score.CameraShake })
                Assert.That(curve.Evaluate(1), Is.Zero.Within(1e-4f), "Every offset ends at zero.");
            foreach (var curve in new[] { score.CasterScaleX, score.CasterScaleY, score.CameraZoom })
                Assert.That(curve.Evaluate(1), Is.EqualTo(1).Within(1e-4f), "Every scale ends at one.");
            Assert.That(score.AuthoredTargetReaction, Is.True);
            Assert.That(score.ImpactParticles.Length, Is.GreaterThan(0), "Venom and spine fragments scatter from the contact point.");
        }

        [Test]
        public void ThePromotedPrototypeKeepsItsIdAndRecordsTheProductionSkill()
        {
            var prototype = SkillPrototypeCatalog.Load().Single(p => p.Record.id == "proto-" + Id);
            var skill = BattleSkills.Find(Id);
            Assert.That(prototype.Readiness, Is.EqualTo(SkillReadiness.Tested));
            StringAssert.Contains(Id, prototype.Record.placeholder, "The record names the production skill it was promoted to.");
            Assert.That(prototype.Record.power, Is.EqualTo(skill.PowerPercent));
            Assert.That(prototype.Record.uses, Is.EqualTo(skill.MaxUses));
            Assert.That(prototype.Record.category, Is.EqualTo(skill.Kind.ToString()));
            Assert.That(prototype.Record.hits, Is.EqualTo(skill.Effects.Hits));
            Assert.That(prototype.Record.finisherThreshold, Is.EqualTo(skill.Effects.FinisherThresholdPercent));
            Assert.That(prototype.Record.finisherBonus, Is.EqualTo(skill.Effects.FinisherBonusPercent));
            Assert.That(prototype.Record.consumesPoison, Is.EqualTo(skill.Effects.ConsumesPoison));
            Assert.That(prototype.Record.unlockLevel, Is.EqualTo(skill.UnlockLevel));
        }
    }
}
