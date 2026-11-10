using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillStatusPresentationTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private SkillStatusController _view;
        private Image _player, _enemy;

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Status fixture", typeof(RectTransform), typeof(SkillStatusController));
            _owned.Add(root); _view = root.GetComponent<SkillStatusController>();
            _player = Art(root.transform, "Player"); _enemy = Art(root.transform, "Enemy");
            _view.Configure(null, _player, _enemy);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _owned) if (item != null) Object.DestroyImmediate(item);
            _owned.Clear();
        }

        [Test]
        public void BuffReflectsOutgoingHitsAndExpiresWithoutPresentationAdvancingCombat()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2);
            int hp = battle.PlayerHp, turn = battle.TurnNumber, uses = battle.GetSkillUses(2);
            _view.Synchronize(battle);
            var marker = _view.Find(false, StatusKind.Empower);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.RemainingHits, Is.EqualTo(battle.Skills[2].DurationHits),
                "Casting support does not spend an outgoing attack hit.");
            Assert.That(marker.RemainingHits, Is.EqualTo(battle.GetStatusHits(false, StatusKind.Empower)));
            Assert.That(marker.SourceSkillId, Is.EqualTo(battle.LastPlayerSkill.Id));
            _view.Synchronize(battle); _view.Sample(1000f, true, true);
            Assert.That(battle.PlayerHp, Is.EqualTo(hp)); Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.GetSkillUses(2), Is.EqualTo(uses));
            int remaining = marker.RemainingHits;
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                battle.Attack(false); _view.Synchronize(battle);
                Assert.That(battle.IsOver, Is.False);
                Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(expected));
                if (expected > 0)
                    Assert.That(_view.Find(false, StatusKind.Empower).RemainingHits, Is.EqualTo(expected));
            }
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Null);
        }

        [Test]
        public void BuffShieldAndDebuffCountersUseHudTextNotMonsterOverlays()
        {
            var buff=Battle();
            Assert.That(buff.TryUseSkill(2),Is.True);
            _view.Synchronize(buff);
            var marker=_view.Find(false,StatusKind.Empower);
            Assert.That(marker,Is.Not.Null);
            var label=marker.GetComponentInChildren<Text>(true);
            Assert.That(label,Is.Not.Null);
            Assert.That(label.enabled,Is.False,
                "Do not draw status text under or over the monster's buff VFX.");
            Assert.That(_view.HudSummary(false),Does.Contain(marker.CounterText));
            Assert.That(_view.HudSummary(true),Is.Empty);

            var shield=Battle();
            Assert.That(shield.TryUseSkill(3),Is.True);
            _view.Synchronize(shield);
            var shieldView=_view.Find(false,StatusKind.None);
            Assert.That(shieldView,Is.Not.Null);
            Assert.That(shieldView.GetComponentInChildren<Text>(true).enabled,Is.False);
            Assert.That(_view.HudSummary(false),Does.Contain("HP"));

            var corrosion=BattleSkills.Find("electric-ion-corrosion");
            var debuff=Battle(playerSkill:corrosion);
            Assert.That(debuff.TryUseSkill(0),Is.True);
            _view.Synchronize(debuff);
            var affected=_view.Find(true,StatusKind.Sunder);
            Assert.That(affected,Is.Not.Null);
            Assert.That(affected.GetComponentInChildren<Text>(true).enabled,Is.False);
            Assert.That(_view.HudSummary(true),Does.Contain("Defense Down"));
        }

        [Test]
        public void StatusHudTextIsPlainLanguageColourCodedAndCapped()
        {
            var buff = Battle();
            Assert.That(buff.TryUseSkill(2), Is.True);
            _view.Synchronize(buff);
            int hits = buff.GetStatusHits(false, StatusKind.Empower);
            Assert.That(_view.Find(false, StatusKind.Empower).CounterText, Is.EqualTo("Attack Up · " + hits + " hits left"));
            Assert.That(_view.HudSummary(false), Is.EqualTo("YOU  Attack Up · " + hits + " hits left"), "Plain text carries no markup.");
            Assert.That(_view.HudSummary(false, true), Is.EqualTo("YOU  <color=#A4EDA0>Attack Up · " + hits + " hits left</color>"),
                "A helpful effect is green.");

            var thornbind = BattleSkills.Find("grass-thornbind");
            var debuff = Battle(playerSkill: thornbind);
            Assert.That(debuff.TryUseSkill(0), Is.True);
            _view.Synchronize(debuff);
            int debuffHits = debuff.GetStatusHits(true, StatusKind.Weaken);
            Assert.That(_view.HudSummary(true, true), Is.EqualTo("FOE  <color=#FF9C8C>Attack Down · " + debuffHits + " hits left</color>"),
                "A harmful effect is coral.");
            Assert.That(_view.HudSummary(true, true).Split((char)10).Length, Is.LessThanOrEqualTo(2), "At most two lines per side.");
        }

        [Test]
        public void BuffDebuffAndShieldMarkersStayCloseAboveTheVisibleHead()
        {
            void Check(SkillStatusPresentation marker, Image art)
            {
                Assert.That(marker, Is.Not.Null);
                var label=marker.GetComponentInChildren<Text>(true);
                Assert.That(label, Is.Not.Null);
                float top=art.rectTransform.rect.height*(1f-art.rectTransform.pivot.y);
                float bottom=label.rectTransform.anchoredPosition.y-15f;
                Assert.That(bottom-top, Is.InRange(10f,14f),
                    "Every status marker should sit just above, not under or far from, the monster.");
            }

            var buff=Battle();
            Assert.That(buff.TryUseSkill(2),Is.True);
            _view.Synchronize(buff);
            Check(_view.Find(false,StatusKind.Empower),_player);

            // Changing silhouette height repositions an already-active status on refresh.
            _player.rectTransform.sizeDelta=new Vector2(350f,480f);
            _view.Sample(1f,false,false);
            Check(_view.Find(false,StatusKind.Empower),_player);

            var shield=Battle();
            Assert.That(shield.TryUseSkill(3),Is.True);
            _view.Synchronize(shield);
            Check(_view.Find(false,StatusKind.None),_player);

            var corrosion=BattleSkills.Find("electric-ion-corrosion");
            var debuff=Battle(playerSkill:corrosion);
            Assert.That(debuff.TryUseSkill(0),Is.True);
            _view.Synchronize(debuff);
            Check(_view.Find(true,StatusKind.Sunder),_enemy);
        }

        [Test]
        public void SupportRecastHidesPreviousShieldOrBuffAtTheActivationMarker()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));

            Assert.That(battle.TryUseSkill(3), Is.True);
            _view.PresentActivation(battle, battle.Skills[3], false);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Null,
                "Do not leave the old aura visible while the replacement shield forms.");
            Assert.That(_view.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
            _view.Synchronize(battle);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));

            // The reverse direction must immediately remove the shield art too.
            var reverse = Battle();
            Assert.That(reverse.TryUseSkill(3), Is.True);
            _view.Synchronize(reverse);
            Assert.That(_view.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(reverse.TryUseSkill(2), Is.True);
            _view.PresentActivation(reverse, reverse.Skills[2], false);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null,
                "The former shield must disappear when a buff replaces it.");
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Not.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
            _view.Synchronize(reverse);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ReplacementFadeTouchesOnlyTheCastersOtherSupportAndNeverChangesCombat()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Empower);
            int hits = battle.GetStatusHits(false, StatusKind.Empower), turn = battle.TurnNumber, uses = battle.GetSkillUses(2);
            var shield = battle.Skills[3];

            _view.BeginReplacementFade(shield, true, .15f, false);
            Assert.That(buff.IsReplacing, Is.False, "The opponent's cast never fades this monster's effect.");
            _view.BeginReplacementFade(shield, false, .15f, true);
            Assert.That(buff.IsReplacing, Is.False, "Reduced motion keeps the immediate removal.");
            _view.BeginReplacementFade(battle.Skills[2], false, .15f, false);
            Assert.That(buff.IsReplacing, Is.False, "Recasting the same buff refreshes it in place rather than fading it.");
            _view.BeginReplacementFade(BattleSkills.Find("grass-thornbind"), false, .15f, false);
            Assert.That(buff.IsReplacing, Is.False, "A debuff never replaces a protective support.");

            _view.BeginReplacementFade(shield, false, .15f, false);
            Assert.That(buff.IsReplacing, Is.True);
            Assert.That(buff.HasStatus, Is.True, "The fade is presentation only; counters stay until the activation marker.");
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(buff));
            Assert.That(battle.GetStatusHits(false, StatusKind.Empower), Is.EqualTo(hits));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn)); Assert.That(battle.GetSkillUses(2), Is.EqualTo(uses));
        }

        [Test]
        public void FadedReplacementIsRemovedWhenItFinishesAndAtTheActivationMarkerAndLeavesNothingBehind()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Empower);
            _view.BeginReplacementFade(battle.Skills[3], false, .15f, false);
            Assert.That(buff.ReplaceFadeFinished, Is.False);
            // Move the fade's start into the past instead of waiting in real time.
            typeof(SkillStatusPresentation).GetField("_replaceFadeAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(buff, Time.unscaledTime - 1f);
            Assert.That(buff.ReplaceFadeFinished, Is.True);
            _view.Sample(1f, false, false);
            Assert.That(buff.gameObject.activeSelf, Is.False, "A fully faded effect is removed.");
            Assert.That(buff.IsReplacing, Is.False, "The pooled view is clean for its next use.");
            Assert.That(_view.ActiveCount, Is.Zero);

            Assert.That(battle.TryUseSkill(3), Is.True);
            _view.PresentActivation(battle, battle.Skills[3], false);
            Assert.That(_view.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.Null);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));

            // A fade that has only just begun is cut by the marker, never left half-visible.
            var again = Battle();
            Assert.That(again.TryUseSkill(2), Is.True);
            _view.Synchronize(again);
            var started = _view.Find(false, StatusKind.Empower);
            _view.BeginReplacementFade(again.Skills[3], false, .15f, false);
            Assert.That(again.TryUseSkill(3), Is.True);
            _view.PresentActivation(again, again.Skills[3], false);
            Assert.That(started.gameObject.activeSelf, Is.False);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void RejectedReplacementRestoresTheFadingEffect()
        {
            var battle = Battle();
            Assert.That(battle.TryUseSkill(2), Is.True);
            _view.Synchronize(battle);
            var buff = _view.Find(false, StatusKind.Empower);
            _view.BeginReplacementFade(battle.Skills[3], false, .15f, false);
            typeof(SkillStatusPresentation).GetField("_replaceFadeAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(buff, Time.unscaledTime - 1f);
            _view.Sample(1f, false, false);
            Assert.That(_view.ActiveCount, Is.Zero, "The fade finished before the replacing cast was rejected.");

            _view.CancelReplacementFade();
            _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(buff), "Combat still holds the buff, so it returns.");
            Assert.That(buff.IsReplacing, Is.False);
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ShieldShowsAbsorbableHpAndHitsThenClearsOnBreakOrExpiry()
        {
            BattleState battle = Battle(); battle.TryUseSkill(3); _view.Synchronize(battle);
            var shield = _view.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);
            Assert.That(shield.ShieldHp, Is.EqualTo(battle.PlayerShield));
            Assert.That(shield.RemainingHits, Is.EqualTo(battle.PlayerShieldHits));
            Assert.That(shield.RemainingHits, Is.EqualTo(battle.Skills[3].DurationHits - 1));
            Assert.That(shield.CounterText, Does.Contain("HP"));
            int remaining = shield.RemainingHits;
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                battle.Attack(false); _view.Synchronize(battle);
                Assert.That(battle.IsOver, Is.False);
                Assert.That(battle.PlayerShieldHits, Is.EqualTo(expected));
                if (expected > 0)
                {
                    Assert.That(_view.Find(false, StatusKind.None).RemainingHits, Is.EqualTo(expected));
                    Assert.That(_view.Find(false, StatusKind.None).ShieldHp, Is.EqualTo(battle.PlayerShield));
                    Assert.That(battle.PlayerShield, Is.GreaterThan(0), "This fixture verifies expiry rather than shield consumption.");
                }
            }
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null);
        }

        [Test]
        public void OpposingCasterDebuffUsesReceiverSlotAndOriginalSkillIdentity()
        {
            BattleSkill debuff = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            BattleState battle = Battle(enemySkill: debuff);
            battle.Attack(false); battle.Attack(false); battle.Attack(false); _view.Synchronize(battle);
            Assert.That(battle.LastEnemySkill, Is.SameAs(debuff));
            var marker = _view.Find(false, StatusKind.Poison);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.SourceSkillId, Is.EqualTo(debuff.Id));
            Assert.That(marker.RemainingHits, Is.EqualTo(battle.GetStatusHits(false, StatusKind.Poison)));
            Assert.That(_view.Find(true, StatusKind.Poison), Is.Null);
        }

        [Test]
        public void InstantDrainHealingDoesNotInventAStatusAndBattleReplacementClearsOldViews()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            Assert.That(_view.ActiveCount, Is.GreaterThan(0));
            BattleSkill drain = BattleSkills.NativeLearnset(MapElement.Grass)[7];
            BattleState replacement = Battle(playerSkill: drain, currentHp: 500); replacement.TryUseSkill(0);
            _view.Synchronize(replacement);
            Assert.That(replacement.LastPlayerHealing, Is.GreaterThan(0));
            Assert.That(_view.ActiveCount, Is.Zero);
            Assert.That(SkillStatusPresentation.Supports(drain), Is.False);
        }

        [Test]
        public void CleanseRemovesDebuffMarkerAndRetainsOnlyItsActualShield()
        {
            BattleSkill cleanse = BattleSkills.NativeLearnset(MapElement.Grass)[9];
            BattleSkill poison = BattleSkills.NativeLearnset(MapElement.Poison)[4];
            BattleState battle = Battle(playerSkill: cleanse, enemySkill: poison);
            battle.Attack(false); battle.Attack(false); battle.Attack(false); _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Poison), Is.Not.Null);
            battle.TryUseSkill(0); _view.Synchronize(battle);
            Assert.That(battle.GetStatusHits(false, StatusKind.Poison), Is.Zero);
            Assert.That(_view.Find(false, StatusKind.Poison), Is.Null);
            Assert.That(_view.Find(false, StatusKind.None).ShieldHp, Is.EqualTo(battle.PlayerShield));
            Assert.That(_view.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ShieldConsumedWithinTheResolvedTurnCannotLeaveAFakeAura()
        {
            BattleState battle = Battle(enemyOffence: 1000);
            battle.TryUseSkill(3); _view.Synchronize(battle);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.PlayerShield, Is.Zero);
            Assert.That(_view.Find(false, StatusKind.None), Is.Null);
        }

        [Test]
        public void SimultaneousPlayerAndEnemyBuffsKeepSeparateSourceAndHitValues()
        {
            BattleSkill enemyBuff = BattleSkills.ForElement(MapElement.Water)[2];
            BattleState battle = Battle(enemySkill: enemyBuff);
            battle.Attack(false);
            battle.TryUseSkill(2); _view.Synchronize(battle);
            Assert.That(battle.LastEnemySkill, Is.SameAs(enemyBuff));
            Assert.That(_view.Find(false, StatusKind.Empower).SourceSkillId, Is.EqualTo(battle.LastPlayerSkill.Id));
            Assert.That(_view.Find(true, StatusKind.Focus).SourceSkillId, Is.EqualTo(enemyBuff.Id));
            Assert.That(_view.Find(true, StatusKind.Focus).RemainingHits, Is.EqualTo(battle.GetStatusHits(true, StatusKind.Focus)));
        }

        [Test]
        public void ReducedPresentationKeepsCountersAndBattleEndClearsEveryMarker()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            var marker = _view.Find(false, StatusKind.Empower); string before = marker.CounterText;
            _view.Sample(100, true, true); Assert.That(marker.CounterText, Is.EqualTo(before));
            battle.Retreat(); _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test]
        public void HitBasedBuffCountsAttacksAndShowsTheRemainingHits()
        {
            var skill=BattleSkills.Find("grass-earthguard");
            Assert.That(skill.DurationHits,Is.EqualTo(2));Assert.That(skill.Description,Does.Contain("attacks"));
            BattleState battle=Battle(playerSkill:skill);Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            var marker=_view.Find(false,skill.Status);
            Assert.That(marker,Is.Not.Null);Assert.That(marker.CounterText,Does.Contain("2 hits left"));
            Assert.That(marker.RemainingHits,Is.EqualTo(2));Assert.That(battle.GetStatusTurns(false,skill.Status),Is.Zero);
            battle.Attack(false);_view.Synchronize(battle);
            Assert.That(battle.GetStatusHits(false,skill.Status),Is.EqualTo(1));Assert.That(marker.CounterText,Does.Contain("1 hit left"));
            battle.Attack(false);_view.Synchronize(battle);
            Assert.That(battle.GetStatusHits(false,skill.Status),Is.Zero);Assert.That(_view.Find(false,skill.Status),Is.Null);
        }

        [Test]
        public void HitMarkersRemainStillWithoutRevealingFutureCounters()
        {
            var skill=BattleSkills.Find("grass-earthguard");var battle=Battle(playerSkill:skill);
            Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            var marker=_view.Find(false,skill.Status);string before=marker.CounterText;
            marker.Sample(1f,false,false);var original=StatusVertices(marker);
            _view.ReactToHit(true,1,0);marker.Sample(1f,false,false);
            Assert.That(StatusVertices(marker),Is.EqualTo(original),"An enemy attack does not spend the player's offensive buff.");
            _view.ReactToHit(false,1,0);marker.Sample(1f,false,false);
            Assert.That(StatusVertices(marker),Is.EqualTo(original),"The status marker stays still when the caster hits.");
            Assert.That(marker.CounterText,Is.EqualTo(before),"The future atomic snapshot stays hidden until the action boundary.");
            marker.Sample(1f,true,true);var quiet=StatusVertices(marker);
            _view.ReactToHit(false,1,0);marker.Sample(1f,true,true);
            Assert.That(StatusVertices(marker),Is.EqualTo(quiet),"Reduced motion and flash keep the marker still.");
        }

        [Test]
        public void ShieldMarkerRemainsStillAfterAnAbsorbedHit()
        {
            var skill=BattleSkills.Find("fire-ash-renewal");var battle=Battle(playerSkill:skill);
            Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            var marker=_view.Find(false,StatusKind.None);string before=marker.CounterText;
            marker.Sample(1f,false,false);var original=StatusVertices(marker);
            _view.ReactToHit(true,1,0);marker.Sample(1f,false,false);
            Assert.That(StatusVertices(marker),Is.EqualTo(original));
            _view.ReactToHit(true,0,1);marker.Sample(1f,false,false);
            Assert.That(StatusVertices(marker),Is.EqualTo(original));
            Assert.That(marker.CounterText,Is.EqualTo(before));
        }

        [Test]
        public void HitBasedDebuffStartsAfterTheApplyingHitAndExpiresOnThreeFurtherHits()
        {
            var skill=BattleSkills.Find("electric-ion-corrosion");
            Assert.That(skill.DurationHits,Is.EqualTo(3));Assert.That(skill.Description,Does.Contain("hits received"));
            BattleState battle=Battle(playerSkill:skill);Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            Assert.That(battle.GetStatusHits(true,StatusKind.Sunder),Is.EqualTo(3));
            Assert.That(_view.Find(true,StatusKind.Sunder).CounterText,Does.Contain("3 hits left"));
            for(int hits=2;hits>=0;hits--)
            {
                battle.Attack(false);_view.Synchronize(battle);
                Assert.That(battle.GetStatusHits(true,StatusKind.Sunder),Is.EqualTo(hits));
            }
            Assert.That(_view.Find(true,StatusKind.Sunder),Is.Null);
        }

        [Test]
        public void HitBasedShieldCountsOnlyAbsorbedAttacksAndClearsItsMarker()
        {
            var skill=BattleSkills.Find("fire-ash-renewal");
            Assert.That(skill.DurationHits,Is.EqualTo(6));Assert.That(skill.Description,Does.Contain("absorbed hits"));
            BattleState battle=Battle(playerSkill:skill);Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            Assert.That(battle.LastEnemyShieldAbsorbed,Is.GreaterThan(0));
            Assert.That(battle.PlayerShieldHits,Is.EqualTo(5),"The first enemy hit is already resolved in this turn.");
            Assert.That(_view.Find(false,StatusKind.None).CounterText,Does.Contain("5 hits left"));
            for(int hits=4;hits>=0;hits--)
            {
                battle.Attack(false);_view.Synchronize(battle);
                Assert.That(battle.PlayerShieldHits,Is.EqualTo(hits));
            }
            Assert.That(battle.PlayerShield,Is.Zero);Assert.That(_view.Find(false,StatusKind.None),Is.Null);
        }

        [Test]
        public void HitDurationsRoundTripAndLegacyTurnSnapshotsRemainValid()
        {
            var skill=BattleSkills.Find("grass-earthguard");BattleState battle=Battle(playerSkill:skill);
            Assert.That(battle.TryUseSkill(0),Is.True);battle.Attack(false);
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var snapshot=(BattleSnapshot)capture.Invoke(battle,null);
            var roundTrip=JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot));
            Assert.That(roundTrip.IsValid,Is.True);Assert.That(roundTrip.player.statusHits[(int)skill.Status],Is.EqualTo(1));
            var definition=typeof(BattleState).GetField("_playerDefinition",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var opponent=typeof(BattleState).GetField("_enemyDefinition",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{roundTrip,definition.GetValue(battle),opponent.GetValue(battle),new MonsterStats(1000,10,10,0)});
            Assert.That(restored.GetStatusHits(false,skill.Status),Is.EqualTo(1));
            var copy=(BattleState)typeof(BattleState).GetMethod("CopyForTransaction",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(restored,null);
            copy.Attack(false);Assert.That(copy.GetStatusHits(false,skill.Status),Is.Zero);
            Assert.That(restored.GetStatusHits(false,skill.Status),Is.EqualTo(1),"A speculative transaction cannot spend the live counter.");
            restored.Attack(false);Assert.That(restored.GetStatusHits(false,skill.Status),Is.Zero);
            var reapplied=(BattleState)restore.Invoke(null,new object[]{roundTrip,definition.GetValue(battle),opponent.GetValue(battle),new MonsterStats(1000,10,10,0)});
            Assert.That(reapplied.TryUseSkill(0),Is.True);
            Assert.That(reapplied.GetStatusHits(false,skill.Status),Is.EqualTo(2),"Reapplying a hit-based effect refreshes its budget.");
            var legacy=snapshot.Copy();legacy.player.statusHits=null;legacy.enemy.statusHits=null;
            Assert.That(legacy.IsValid,Is.True,"Missing optional counters in older saves remain valid.");
            var invalid=snapshot.Copy();invalid.player.statusHits[(int)skill.Status]=101;
            Assert.That(invalid.IsValid,Is.False,"Corrupt hit counts cannot enter combat.");
        }

        [Test]
        public void HitBasedWeakenStillBlocksASecondWeakenItem()
        {
            BattleState battle=Battle();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var snapshot=(BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot",flags).Invoke(battle,null);
            snapshot.enemy.statuses[(int)StatusKind.Weaken]=1;snapshot.enemy.statusHits[(int)StatusKind.Weaken]=3;
            var definition=typeof(BattleState).GetField("_playerDefinition",flags).GetValue(battle);
            var opponent=typeof(BattleState).GetField("_enemyDefinition",flags).GetValue(battle);
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{snapshot,definition,opponent,new MonsterStats(1000,10,10,0)});
            var catalog=CommerceCatalog.CreateDefaults();
            try
            {
                Assert.That(restored.ItemUseError(catalog.FindItem("weakening-flask"),0),Does.Contain("already active"));
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test]
        public void PoisonTickCanDamageAHitBasedShieldWithoutSpendingAHit()
        {
            var skill=BattleSkills.Find("fire-ash-renewal");BattleState battle=Battle(playerSkill:skill);
            Assert.That(battle.TryUseSkill(0),Is.True);int before=battle.PlayerShieldHits;
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",flags);
            var snapshot=(BattleSnapshot)capture.Invoke(battle,null);snapshot.player.statuses[(int)StatusKind.Poison]=2;
            var definition=typeof(BattleState).GetField("_playerDefinition",flags).GetValue(battle);
            var opponent=typeof(BattleState).GetField("_enemyDefinition",flags).GetValue(battle);
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{snapshot,definition,opponent,new MonsterStats(1000,10,10,0)});
            int shield=restored.PlayerShield;
            var fighter=typeof(BattleState).GetField("_player",flags).GetValue(restored);
            typeof(BattleState).GetMethod("ApplyPoison",flags).Invoke(restored,new[]{fighter});
            Assert.That(restored.PlayerShield,Is.LessThan(shield));
            Assert.That(restored.PlayerShieldHits,Is.EqualTo(before),"Damage over time is not an attack hit.");
            while(restored.PlayerShield>0)typeof(BattleState).GetMethod("ApplyPoison",flags).Invoke(restored,new[]{fighter});
            Assert.That(restored.PlayerShieldHits,Is.Zero,"Damage-over-time shield break clears the counter.");

            var shattered=(BattleState)restore.Invoke(null,new object[]{snapshot,definition,opponent,new MonsterStats(1000,10,10,0)});
            var attacker=typeof(BattleState).GetField("_enemy",flags).GetValue(shattered);
            var target=typeof(BattleState).GetField("_player",flags).GetValue(shattered);
            typeof(BattleState).GetMethod("ResolveMove",flags).Invoke(shattered,new object[]{attacker,target,BattleSkills.Find("grass-worldroot-rupture"),false});
            Assert.That(shattered.PlayerShield,Is.Zero);Assert.That(shattered.PlayerShieldHits,Is.Zero,"Shield shatter clears the hit counter.");
        }

        [Test]
        public void ReapplyingHitShieldRefreshesItsBudget()
        {
            var skill=BattleSkills.Find("fire-ash-renewal");BattleState battle=Battle(playerSkill:skill);
            Assert.That(battle.TryUseSkill(0),Is.True);battle.Attack(false);Assert.That(battle.PlayerShieldHits,Is.EqualTo(4));
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var snapshot=(BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot",flags).Invoke(battle,null);
            var definition=typeof(BattleState).GetField("_playerDefinition",flags).GetValue(battle);
            var opponent=typeof(BattleState).GetField("_enemyDefinition",flags).GetValue(battle);
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{snapshot,definition,opponent,new MonsterStats(1000,10,10,0)});
            Assert.That(restored.TryUseSkill(0),Is.True);
            Assert.That(restored.PlayerShieldHits,Is.EqualTo(5),"Six refreshed hits minus the enemy attack resolved in the same turn.");
        }

        [Test]
        public void SwitchingFightersPreservesTheirHitCountersAndTheirOriginalSkillSources()
        {
            var hitSkill=BattleSkills.Find("grass-earthguard");var turnSkill=BattleSkills.Find("water-tide-focus");
            var lead=Monster(MapElement.Grass,"lead");var reserve=Monster(MapElement.Water,"reserve");var enemy=Monster(MapElement.Water,"enemy");
            lead.SkillProgression=new[]{hitSkill.Id};reserve.SkillProgression=new[]{turnSkill.Id};
            var enemySkill=BattleSkills.Find("water-bubble-shot");enemy.SkillProgression=new[]{enemySkill.Id};
            var stats=new MonsterStats(1000,10,10,0);
            var battle=new BattleState(lead,enemy,false,0,100,100,null,stats,new[]{hitSkill},
                enemyStats:new MonsterStats(10000,1,0,0),enemyEquipment:new[]{enemySkill});
            battle.ConfigurePlayerParty(new[]{new BattlePartyMember(lead,100,1000,stats,new[]{hitSkill}),
                new BattlePartyMember(reserve,100,1000,stats,new[]{turnSkill})});
            Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            Assert.That(_view.Find(false,StatusKind.Focus).SourceSkillId,Is.EqualTo(hitSkill.Id));
            Assert.That(battle.TrySwitchPlayer(1),Is.True);_view.Synchronize(battle);
            Assert.That(battle.TryUseSkill(0),Is.True);_view.Synchronize(battle);
            Assert.That(_view.Find(false,StatusKind.Focus).SourceSkillId,Is.EqualTo(turnSkill.Id));
            Assert.That(battle.TrySwitchPlayer(0),Is.True);_view.Synchronize(battle);
            var marker=_view.Find(false,StatusKind.Focus);
            Assert.That(marker.RemainingHits,Is.EqualTo(2),"Benched hit durations are preserved.");
            Assert.That(marker.SourceSkillId,Is.EqualTo(hitSkill.Id),"Returning restores this fighter's original skill artwork.");
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var saved=(BattleSnapshot)capture.Invoke(battle,null);Assert.That(saved.IsValid,Is.True);
            Assert.That(saved.playerParty[0].fighter.statusHits[(int)StatusKind.Focus],Is.EqualTo(2));
            battle.Retreat();Assert.That(battle.GetPartyMember(0).Status,Is.Empty);
            Assert.That(battle.GetPartyMember(1).Status,Is.Empty,"Battle end clears statuses on benched fighters as well.");
        }

        [Test]
        public void DisabledSynchronizationAndRepeatedRefreshReuseTheBoundedPool()
        {
            BattleState battle = Battle(); battle.TryUseSkill(2); _view.Synchronize(battle);
            var first = _view.Find(false, StatusKind.Empower);
            for (int i = 0; i < 20; i++) _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(first));
            Assert.That(_view.PooledCount, Is.LessThanOrEqualTo(14));
            // Non-ExecuteAlways lifecycle events require PlayMode; the native Battle tests
            // verify actual OnDisable. Here verify the disabled synchronization boundary.
            _view.enabled = false; _view.Synchronize(battle); Assert.That(_view.ActiveCount, Is.Zero);
            _view.enabled = true; _view.Synchronize(battle);
            Assert.That(_view.Find(false, StatusKind.Empower), Is.SameAs(first));
            _view.Synchronize(null); Assert.That(_view.ActiveCount, Is.Zero);
        }

        [Test]
        public void ReauthoringPreservesArtistAccentCounterAndLayoutAndKeepsCastTemplateDormant()
        {
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[2];
            var marker = SkillStatusAuthoring.ConfigurePrefab(_player.gameObject, skill);
            var counter = marker.GetComponentInChildren<Text>(true);
            marker.ConfigureDesign(skill, new Color(.33f, .22f, .77f), counter);
            counter.fontSize = 26; counter.color = Color.cyan; counter.rectTransform.sizeDelta = new Vector2(140, 40);
            marker.rectTransform.sizeDelta = new Vector2(420, 340);
            marker.rectTransform.anchoredPosition = new Vector2(17, 23);
            string serialized = EditorJsonUtility.ToJson(marker);
            var repeated = SkillStatusAuthoring.ConfigurePrefab(_player.gameObject, skill);
            Assert.That(repeated, Is.SameAs(marker));
            Assert.That(EditorJsonUtility.ToJson(marker), Is.EqualTo(serialized));
            Assert.That(counter.fontSize, Is.EqualTo(26)); Assert.That(counter.color, Is.EqualTo(Color.cyan));
            Assert.That(counter.rectTransform.sizeDelta, Is.EqualTo(new Vector2(140, 40)));
            Assert.That(marker.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(17, 23)));
            Assert.That(marker.gameObject.activeSelf, Is.False);
            Assert.That(_player.GetComponentsInChildren<SkillStatusPresentation>(true).Length, Is.EqualTo(1));
            Assert.That(SkillStatusAuthoring.ConfigurePrefab(_enemy.gameObject, BattleSkills.ForElement(MapElement.Grass)[0]), Is.Null);
        }

        private BattleState Battle(BattleSkill playerSkill = null, BattleSkill enemySkill = null, int? currentHp = null, int enemyOffence = 1)
        {
            var player = Monster(MapElement.Grass, "player");
            var enemy = Monster(enemySkill != null ? enemySkill.Element : MapElement.Water, "enemy");
            player.SkillProgression = playerSkill == null ? BattleSkills.ForElement(MapElement.Grass).Select(skill => skill.Id).ToArray() : new[] { playerSkill.Id };
            enemy.SkillProgression = new[] { (enemySkill ?? BattleSkills.ForElement(enemy.Element)[0]).Id };
            return new BattleState(player, enemy, false, 0, 100, 100, currentHp,
                new MonsterStats(1000, 10, 10, 0), playerSkill == null ? BattleSkills.ForElement(MapElement.Grass) : new[] { playerSkill },
                enemyStats: new MonsterStats(10000, enemyOffence, 0, 0),
                enemyEquipment: new[] { enemySkill ?? BattleSkills.ForElement(enemy.Element)[0] });
        }

        private MonsterDefinition Monster(MapElement element, string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _owned.Add(monster);
            monster.Id = monster.DisplayName = id; monster.Element = element;
            monster.MaxHp = 1000; monster.Attack = 10; monster.Defence = 10; monster.Passive = PassiveKind.None;
            return monster;
        }

        private static Image Art(Transform parent, string name)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(parent, false); root.GetComponent<RectTransform>().sizeDelta = new Vector2(350, 300);
            return root.GetComponent<Image>();
        }

        private static Vector3[] StatusVertices(SkillStatusPresentation marker)
        {
            var populate=typeof(SkillStatusPresentation).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
                null,new[]{typeof(VertexHelper)},null);
            var mesh=new Mesh();
            try
            {
                using(var helper=new VertexHelper()){populate.Invoke(marker,new object[]{helper});helper.FillMesh(mesh);}
                return mesh.vertices;
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
