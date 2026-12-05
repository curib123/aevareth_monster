#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator AttackPassivesDrawStaticStatMarksAtTheFinalStrikeAndConsumeThemAtContact() =>
            ObserveAttackPassiveIndicators(Environment.GetEnvironmentVariable("AEVARETH_ATTACK_PASSIVE_CAPTURE_DIR"));

        private IEnumerator ObserveAttackPassiveIndicators(string output)
        {
            const string barrageId = "grass-thornspire-barrage";
            const string shieldId = "grass-root-aegis";
            var buff = BattleSkills.Find(barrageId);
            yield return OpenAuthoredSkillBattle("mosshellet", barrageId, 25,
                additionalSkills: new[] { shieldId, "grass-leaf-dart" }, battleSeed: 1);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var statuses = screen.GetComponent<SkillStatusController>();
            var player = screen.GetComponentsInChildren<MonsterHealthPanel>(true).Single(panel => panel.name == "Player Health Panel");
            var enemy = screen.GetComponentsInChildren<MonsterHealthPanel>(true).Single(panel => panel.name == "Enemy Health Panel");
            var row = player.StatusIndicators;
            var foeRow = enemy.StatusIndicators;
            Assert.That(((RectTransform)row.transform).anchorMin.y, Is.EqualTo(1));
            Assert.That(((RectTransform)foeRow.transform).anchorMax.y, Is.Zero);
            using var proof = string.IsNullOrEmpty(output) ? null : new ElementalShieldPortraitCapture(cinematic, output, "attack-passives");
            if (proof != null)
            {
                proof.UsePortrait();
                yield return null;
                proof.RefreshLayout();
            }
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-thornbind"));
            int slot = BuffIndicatorSlot(battle, barrageId);
            var card = FindButton("BattleMoveButton" + slot);
            Assert.That(card.GetComponentsInChildren<SkillStatIcon>().Any(), Is.True, "The equipped attack shows its passive.");
            yield return Click(card);
            for (int strike = 1; strike <= 3; strike++)
            {
                int capturedStrike = strike;
                yield return WaitFor(() => battle.LastPlayerHits == capturedStrike, "Publish the real strike.");
                Assert.That(row.Buff.VisibleCount, Is.EqualTo(strike == 3 ? buff.DurationHits : 0));
            }
            Assert.That(card.GetComponentsInChildren<SkillStatIcon>(), Is.Empty,
                "The resolving label owns the card's lower line during playback.");
            var guard = statuses.Find(false, StatusKind.Guard);
            Assert.That(guard.Aura, Is.Null);
            Assert.That(guard.Energy, Is.Null);
            Assert.That(row.Buff.UnitSprite.name, Does.Contain("stat_defense"));
            proof?.Capture("buff-at-contact");

            yield return WaitForBattleAction();
            Assert.That(row.Buff.VisibleCount, Is.EqualTo(1));
            Assert.That(row.Debuff.VisibleCount, Is.EqualTo(2));
            Assert.That(row.Debuff.UnitSprite.name, Does.Contain("stat_attack"));
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find(shieldId));
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, shieldId)));
            yield return WaitForBattleAction();
            Assert.That(row.Buff.VisibleCount, Is.EqualTo(1));
            Assert.That(row.Shield.VisibleCount, Is.Positive);
            Assert.That(foeRow.Shield.VisibleCount, Is.Positive);
            proof?.Capture("coexisting-statuses");

            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            screen.Fight();
            yield return WaitForBattleAction();
            Assert.That(row.Buff.VisibleCount, Is.Zero);
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Null);
            proof?.Capture("buff-expired");
        }
    }
}
#endif
