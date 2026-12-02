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
    public sealed class VenomglassDartTests
    {
        private const string Id = "poison-venomglass-dart";
        private const int MaxUses = 5;
        private MonsterDefinition _player, _enemy;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TearDown]
        public void TearDown()
        {
            if (_player != null) Object.DestroyImmediate(_player);
            if (_enemy != null) Object.DestroyImmediate(_enemy);
        }

        private BattleState Battle(string enemyMove = "grass-leaf-dart")
        {
            _player = ScriptableObject.CreateInstance<MonsterDefinition>();
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            _player.Id = _player.DisplayName = "venomglass-player";
            _enemy.Id = _enemy.DisplayName = "venomglass-enemy";
            _player.Element = _enemy.Element = MapElement.Grass;
            _player.MaxHp = _enemy.MaxHp = 10000;
            _player.SkillProgression = new[] { Id, "grass-leaf-dart", "grass-grove-focus", "grass-root-aegis" };
            _enemy.SkillProgression = new[] { enemyMove };
            return new BattleState(_player, _enemy, false, 0, 100, 100, null,
                new MonsterStats(10000, 100, 0, 0), _player.SkillProgression.Select(BattleSkills.Find).ToArray(),
                enemyStats: new MonsterStats(10000, 1, 0, 0), enemyEquipment: new[] { BattleSkills.Find(enemyMove) });
        }

        [Test]
        public void IsAPoisonDebuffWithOneHitThreePoisonChargesAndFiveUses()
        {
            var skill = BattleSkills.Find(Id);
            Assert.That(skill, Is.Not.Null, "Venomglass Dart must be a playable production skill.");
            Assert.That(skill.DisplayName, Is.EqualTo("Venomglass Dart"));
            Assert.That(skill.Element, Is.EqualTo(MapElement.Poison));
            Assert.That(skill.Kind, Is.EqualTo(SkillKind.Debuff));
            Assert.That(skill.PowerPercent, Is.EqualTo(75));
            Assert.That(skill.Status, Is.EqualTo(StatusKind.Poison));
            Assert.That(skill.DurationHits, Is.EqualTo(3));
            Assert.That(skill.MaxUses, Is.EqualTo(MaxUses));
            Assert.That(skill.ApplicationChancePercent, Is.EqualTo(90));
            Assert.That(skill.EnergyCost, Is.Zero);
            Assert.That(skill.Effects, Is.Null, "The existing standard resolver owns the single hit and Poison.");
        }

        [Test]
        public void ApplicationSpendsOneUseAndPoisonTicksOnlyOnThreeLaterIncomingHits()
        {
            var battle = Battle();
            int expected = battle.PreviewSkillDamage(0);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(10000 - expected));
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "The installing hit cannot trigger its new Poison.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(MaxUses - 1));
            for (int remaining = 2; remaining >= 0; remaining--)
            {
                int hp = battle.EnemyHp;
                Assert.That(battle.TryUseSkill(1), Is.True);
                Assert.That(battle.LastPlayerPoisonDamage, Is.EqualTo(500), "Each charge deals 5% of 10,000 maximum HP.");
                Assert.That(hp - battle.EnemyHp, Is.EqualTo(battle.LastPlayerDamage + 500));
                Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(remaining));
            }
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "No damage after the third charge is consumed.");
        }

        [Test]
        public void AShieldThatAbsorbsTheHitBlocksPoisonAndKeepsItsProtection()
        {
            var battle = Battle();
            OpponentUses(battle, "grass-root-aegis");
            int protection = battle.EnemyShield;
            Assert.That(protection, Is.EqualTo(4000));
            Assert.That(battle.EnemyShieldHits, Is.EqualTo(4));
            int incomingDamage = battle.PreviewSkillDamage(0);
            Assert.That(incomingDamage, Is.InRange(1, protection - 1));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(10000));
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.LastPlayerShieldAbsorbed, Is.EqualTo(incomingDamage));
            Assert.That(battle.EnemyShield, Is.EqualTo(protection - incomingDamage));
            Assert.That(battle.EnemyShieldHits, Is.EqualTo(3));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(MaxUses - 1));
        }

        [Test]
        public void RecastingRefreshesTheBudgetAndAConfirmedBuffReplacesPoison()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(2));
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            var replacement = BattleSkills.Find("fire-kiln-heart");
            OpponentUses(battle, replacement.Id);
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(battle.GetStatusHits(true, StatusKind.Empower), Is.EqualTo(replacement.DurationHits));
        }

        private static void OpponentUses(BattleState battle, string id)
        {
            var fighter = typeof(BattleState).GetField("_enemy", Private).GetValue(battle);
            var player = typeof(BattleState).GetField("_player", Private).GetValue(battle);
            typeof(BattleState).GetMethod("ResolveMove", Private).Invoke(battle,
                new[] { fighter, player, BattleSkills.Find(id), (object)false });
        }

        [Test]
        public void SavingAndResumingRetainsPoisonUsesAndTheNextTick()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            var resumed = Resume(battle);
            Assert.That(resumed, Is.Not.Null);
            Assert.That(resumed.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3));
            Assert.That(resumed.GetSkillUses(0), Is.EqualTo(MaxUses - 1));
            Assert.That(resumed.TryUseSkill(1), Is.True);
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(resumed.EnemyHp, Is.EqualTo(battle.EnemyHp));
            Assert.That(resumed.LastPlayerPoisonDamage, Is.EqualTo(500));
            Assert.That(resumed.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(2));
        }

        private BattleState Resume(BattleState battle)
        {
            var snapshot = (BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot", Private).Invoke(battle, null);
            var saved = JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot));
            return (BattleState)typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { saved, _player, _enemy, new MonsterStats(10000, 100, 0, 0) });
        }

        [Test]
        public void ARealCheckpointReloadRestoresTheOriginalPoisonArtworkAndCuesInAFreshController()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(0), Is.True);
            var resumed = Resume(battle);
            Assert.That(resumed.LastPlayerSkill, Is.Null, "This must exercise a real reload without remembered cast history.");
            var root = new GameObject("Restored Poison presentation", typeof(RectTransform), typeof(SkillStatusController));
            try
            {
                var player = new GameObject("Caster", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var enemy = new GameObject("Target", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                player.transform.SetParent(root.transform, false);
                enemy.transform.SetParent(root.transform, false);
                var controller = root.GetComponent<SkillStatusController>();
                controller.Configure(AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath), player, enemy);
                controller.Synchronize(resumed);
                var view = controller.Find(true, StatusKind.Poison);
                Assert.That(view, Is.Not.Null);
                Assert.That(view.SourceSkillId, Is.EqualTo(Id));
                Assert.That(view.Artwork, Is.Not.Null, "The reload must use the saved original template, not generic fallback art.");
                Assert.That(view.Artwork.HitCue, Is.Not.Null);
                Assert.That(view.Artwork.ExitCue, Is.Not.Null);
                Assert.That(view.RemainingHits, Is.EqualTo(3));
                controller.Sample(0, true, true);
                Assert.That(view.Artwork.VisibleLoops, Is.EqualTo(1), "Reduced motion and flash keep the original Poison readable.");
                Assert.That(view.Artwork.Loops[0].Image.color.a, Is.InRange(.1f, .5f));
                Assert.That(resumed.TryUseSkill(1), Is.True);
                controller.Synchronize(resumed);
                Assert.That(view.RemainingHits, Is.EqualTo(2));
                Assert.That(resumed.LastPlayerPoisonDamage, Is.EqualTo(500));
                OpponentUses(resumed, "fire-kiln-heart");
                controller.Synchronize(resumed);
                Assert.That(controller.Find(true, StatusKind.Poison), Is.Null, "A confirmed replacement removes the original Poison view.");
                Assert.That(controller.Find(true, StatusKind.Empower), Is.Not.Null);
                Assert.That(view.gameObject.activeSelf, Is.False);
                Assert.That(view.Artwork.Voice.isPlaying, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SavedPresentationAndEveryMonsterRegisterTheNewSkillExactlyOnce()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VenomglassDartAuthoring.Prefab);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.SkillId, Is.EqualTo(Id));
            Assert.That(AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath).Find(Id), Is.SameAs(prefab));
            Assert.That(AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset").Find(Id), Is.SameAs(prefab.Artwork));
            Assert.That(AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset").FindSprite("rune_" + Id), Is.SameAs(prefab.Artwork));
            foreach (string path in Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset"))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                ElementalLearnsetTests.AssertFollowsRule(monster, BattleSkills.Find(Id));
            }
        }

        [Test]
        public void AuthoredFlightArrivesAtContactAndTheAnchoredCasterAndCameraRecover()
        {
            var cast = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(VenomglassDartAuthoring.Prefab);
            var score = cast.AuthoredSequence;
            var flight = score.Sprites.Single(t => t.Anchor == SkillAuthoredSequence.Anchor.Projectile);
            Assert.That(flight.Aim, Is.True);
            Assert.That(flight.Start, Is.EqualTo(cast.ReleaseTime));
            Assert.That(flight.End, Is.EqualTo(cast.ContactTime));
            Assert.That(score.ImpactParticles.Where(t => t.Anchor == SkillAuthoredSequence.Anchor.Target).Min(t => t.Start), Is.EqualTo(cast.ContactTime));
            for (float t = 0; t <= 1.001f; t += .01f)
            {
                Assert.That(score.CasterAdvance.Evaluate(t), Is.Zero.Within(.0001f));
                Assert.That(score.CasterOpacity.Evaluate(t), Is.EqualTo(1).Within(.0001f));
                Assert.That(score.CameraZoom.Evaluate(t), Is.InRange(.999f, 1.036f));
            }
            Assert.That(score.CasterLean.Evaluate(1), Is.Zero);
            Assert.That(score.CameraShake.Evaluate(1), Is.Zero);
            Assert.That(score.CameraZoom.Evaluate(1), Is.EqualTo(1));
            var status = cast.GetComponentInChildren<SkillStatusPresentation>(true);
            Assert.That(status.Status, Is.EqualTo(StatusKind.Poison));
            Assert.That(status.gameObject.activeSelf, Is.False);
            Assert.That(status.Artwork.FollowMonsterHead, Is.True);
            Assert.That(status.Artwork.HitCue, Is.Not.Null);
            Assert.That(status.Artwork.ExitCue, Is.Not.Null);
            var frames = AssetDatabase.LoadAllAssetsAtPath(VenomglassDartAuthoring.Sheet).OfType<Sprite>().ToArray();
            Assert.That(frames.Length, Is.EqualTo(14));
            Assert.That(frames.All(f => f.rect.size == new Vector2(512, 512)), Is.True);
            Assert.That(score.Sprites.SelectMany(t => t.Frames).Concat(status.Artwork.Loops.SelectMany(t => t.Frames)).Distinct(), Is.EquivalentTo(frames.Where(f => !status.Artwork.ReactionFrames.Contains(f))));
        }
    }
}
