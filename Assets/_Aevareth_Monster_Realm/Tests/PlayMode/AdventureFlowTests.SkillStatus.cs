using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator SkillStatusAurasFollowCompletedTurnsSurviveViewResumeAndExpire()
        {
            SeedTurnBasedStatusSkills();
            yield return OpenWildBattle(MapElement.Grass);
            var screen = CurrentBattleScreen(); BattleState state = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            Assert.That(statuses, Is.Not.Null); Assert.That(statuses.ActiveCount, Is.Zero);
            int buffIndex = Enumerable.Range(0, state.Skills.Count).Single(i => state.Skills[i].Id == "ice-rime-guard");
            BattleSkill skill = state.Skills[buffIndex];
            Assert.That(skill.DurationHits, Is.Zero, "This fixture exercises the original turn clock.");
            yield return Click(FindButton("BattleMoveButton" + buffIndex));
            Assert.That(state.GetStatusTurns(false, skill.Status), Is.GreaterThan(0));
            Assert.That(statuses.Find(false, skill.Status), Is.Null,
                "Atomic combat already resolved; persistent effects must await the completed presentation boundary.");
            yield return WaitForBattleAction();
            var marker = statuses.Find(false, skill.Status);
            Assert.That(marker, Is.Not.Null);
            Assert.That(marker.RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, skill.Status)));
            Assert.That(marker.SourceSkillId, Is.EqualTo(skill.Id));
            Assert.That(marker.raycastTarget, Is.False);
            Assert.That(CaptureRenderedGraphic(marker).Vertices.Length, Is.InRange(1, 128));
            yield return UiAuditRecorder.Capture("skill-status-actual-buff-turns");
            string saved = File.ReadAllText(WorldPath); int uses = state.GetSkillUses(buffIndex), turn = state.TurnNumber;
            // Verify the controller's actual Unity lifecycle, separately from BattleScreen.Clear.
            statuses.enabled = false; Assert.That(statuses.ActiveCount, Is.Zero);
            statuses.enabled = true; statuses.Synchronize(state);
            Assert.That(statuses.Find(false, skill.Status), Is.SameAs(marker));
            screen.enabled = false; yield return null; Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true; yield return null;
            Assert.That(statuses.Find(false, skill.Status), Is.SameAs(marker));
            Assert.That(state.GetSkillUses(buffIndex), Is.EqualTo(uses)); Assert.That(state.TurnNumber, Is.EqualTo(turn));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            int shieldIndex = Enumerable.Range(0, state.Skills.Count).Single(i => state.Skills[i].Kind == SkillKind.Shield);
            int remaining = state.GetStatusTurns(false, skill.Status);
            for (int expected = remaining - 1; expected >= 0; expected--)
            {
                int next = expected == remaining - 1 ? shieldIndex : Enumerable.Range(0, state.Skills.Count)
                    .Single(i => state.Skills[i].Id == "ice-crystal-focus");
                yield return Click(FindButton("BattleMoveButton" + next)); yield return WaitForBattleAction();
                Assert.That(state.IsOver, Is.False, "Expiry must be observed during the live battle, separately from result cleanup.");
                Assert.That(state.GetStatusTurns(false, skill.Status), Is.EqualTo(expected));
                if (expected > 0) Assert.That(statuses.Find(false, skill.Status).RemainingTurns, Is.EqualTo(expected));
            }
            Assert.That(state.GetStatusTurns(false, skill.Status), Is.Zero);
            Assert.That(statuses.Find(false, skill.Status), Is.Null);
            yield return UiAuditRecorder.Capture("skill-status-after-real-buff-expiry");
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SkillStatusInterruptionRestoresActualSnapshotWithoutDuplicatingAUse()
        {
            SeedTurnBasedStatusSkills();
            yield return OpenWildBattle(MapElement.Grass);
            var screen = CurrentBattleScreen(); BattleState state = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            int index = Enumerable.Range(0, state.Skills.Count).Single(i => state.Skills[i].Id == "ice-rime-guard");
            var skill = state.Skills[index];
            yield return Click(FindButton("BattleMoveButton" + index));
            Assert.That(statuses.Find(false, skill.Status), Is.Null);
            int turn = state.TurnNumber, uses = state.GetSkillUses(index); string saved = File.ReadAllText(WorldPath);
            screen.enabled = false; yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            screen.enabled = true; yield return null;
            Assert.That(statuses.Find(false, skill.Status).RemainingTurns, Is.EqualTo(state.GetStatusTurns(false, skill.Status)));
            Assert.That(state.TurnNumber, Is.EqualTo(turn)); Assert.That(state.GetSkillUses(index), Is.EqualTo(uses));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(statuses.PooledCount, Is.LessThanOrEqualTo(14));
        }

        [UnityTest]
        public IEnumerator ReplacedSupportFadesOutBeforeTheReplacementIsRevealed()
        {
            yield return OpenAuthoredSkillBattle("mosshellet", "grass-root-aegis", 40, 0, false, new[] { "grass-grovebark-bulwark" });
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            Assert.That(cinematic.ReducedMotion, Is.False, "This check covers the full-motion fade.");
            int buffSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-grovebark-bulwark");
            int shieldSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-root-aegis");
            yield return Click(FindButton("BattleMoveButton" + buffSlot)); yield return WaitForBattleAction();
            var buff = statuses.Find(false, StatusKind.Guard);
            Assert.That(buff, Is.Not.Null);
            var playerPanel = screen.GetComponentsInChildren<MonsterHealthPanel>(true).Single(panel => panel.name == "Player Health Panel");
            Assert.That(playerPanel.EffectIcon.gameObject.activeSelf, Is.True);
            Assert.That(playerPanel.EffectIcon.Role, Is.EqualTo(SkillRole.Buff));
            int hits = battle.GetStatusHits(false, StatusKind.Guard);

            yield return Click(FindButton("BattleMoveButton" + shieldSlot));
            bool fadeBeganBeforeImpact = false, overlapped = false, buffGoneAtReveal = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && !FindButton("BattleRetreatButton", false).interactable)
            {
                if (buff.IsReplacing && !cinematic.HasImpacted) fadeBeganBeforeImpact = true;
                bool shieldShown = statuses.Find(false, StatusKind.None) != null;
                if (shieldShown)
                {
                    Assert.That(playerPanel.EffectIcon.gameObject.activeSelf, Is.True);
                    Assert.That(playerPanel.EffectIcon.Role, Is.EqualTo(SkillRole.Shield), "The indicator changes at the same confirmed marker as the effect.");
                }
                if (shieldShown && buff.gameObject.activeSelf) overlapped = true;
                if (shieldShown && !buff.gameObject.activeSelf) buffGoneAtReveal = true;
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(fadeBeganBeforeImpact, Is.True, "The old buff fades during the cast, ahead of the impact marker.");
            Assert.That(overlapped, Is.False, "The old effect is gone before the shield is revealed; the two are never drawn together.");
            Assert.That(buffGoneAtReveal, Is.True);
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Null);
            Assert.That(statuses.Find(false, StatusKind.None), Is.Not.Null);
            Assert.That(statuses.ActiveCount, Is.EqualTo(1));
            Assert.That(buff.IsReplacing, Is.False, "The pooled view is clean after the replacement.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.Zero, "Combat already replaced the buff; presentation only followed.");
            Assert.That(hits, Is.GreaterThan(0));
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount, Is.Zero);
            Assert.That(playerPanel.EffectIcon.gameObject.activeSelf, Is.False);
        }

        /// <summary>One active effect per monster, live: a buff replaces the active shield and the two are never drawn together.</summary>
        [UnityTest]
        public IEnumerator ABuffReplacesTheActiveShieldOnScreenWithoutOverlap()
        {
            yield return OpenAuthoredSkillBattle("mosshellet", "grass-root-aegis", 40, 0, false, new[] { "grass-grovebark-bulwark" });
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            int buffSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-grovebark-bulwark");
            int shieldSlot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "grass-root-aegis");
            yield return Click(FindButton("BattleMoveButton" + shieldSlot)); yield return WaitForBattleAction();
            Assume.That(battle.PlayerShield, Is.GreaterThan(0), "The opponent's attack must leave the shield standing for this check.");
            var shield = statuses.Find(false, StatusKind.None);
            Assert.That(shield, Is.Not.Null);

            yield return Click(FindButton("BattleMoveButton" + buffSlot));
            bool overlapped = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && !FindButton("BattleRetreatButton", false).interactable)
            {
                if (statuses.Find(false, StatusKind.Guard) != null && shield.gameObject.activeSelf) overlapped = true;
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(overlapped, Is.False, "The shield is gone before the buff is revealed.");
            Assert.That(battle.PlayerShield, Is.Zero, "Combat replaced the shield: its protection ends with it.");
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.GreaterThan(0));
            Assert.That(statuses.Find(false, StatusKind.None), Is.Null);
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Not.Null);
            Assert.That(statuses.ActiveCount, Is.EqualTo(1));
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount, Is.Zero);
        }

        private static void SeedTurnBasedStatusSkills()
        {
            // The starter now begins with a single level-1 move. Give this fixture an
            // owned, legitimately levelled companion with the two support types it tests.
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"activeMonsterId\":\"snowlet\"," +
                "\"capturedMonsterIds\":[\"snowlet\"],\"equippedMonsterIds\":[\"snowlet\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"snowlet\",\"experience\":" + MonsterGrowth.ExperienceForLevel(35) + "}]," +
                "\"equippedSkills\":[{\"monsterId\":\"snowlet\",\"skillIds\":[\"ice-rime-guard\",\"ice-ice-shield\",\"ice-crystal-focus\",\"ice-glacier-fang\"]}]}");
        }
    }
}
