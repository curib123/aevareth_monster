#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
        private const string BuffIndicatorQuietSkill = "grass-dawnpetal-mend";
        private const string BuffIndicatorEmpowerSkill = "fire-kiln-heart";

        private static IEnumerable<string> BuffIndicatorAuditIds() =>
            BattleSkills.All.Where(skill => skill.Kind == SkillKind.Buff).Select(skill => skill.Id);

        [UnityTest]
        public IEnumerator BuffHitIndicatorsFollowPlayerContact([ValueSource(nameof(BuffIndicatorAuditIds))] string id) =>
            AuditBuffHitIndicatorContact(id, enemy: false);

        [UnityTest]
        public IEnumerator BuffHitIndicatorsFollowEnemyContact([ValueSource(nameof(BuffIndicatorAuditIds))] string id) =>
            AuditBuffHitIndicatorContact(id, enemy: true);

        private IEnumerator AuditBuffHitIndicatorContact(string id, bool enemy)
        {
            var skill = BattleSkills.Find(id);
            var learner = AuditLearner(skill);
            var quiet = BattleSkills.Find(BuffIndicatorQuietSkill);
            var lead = enemy ? AuditLearner(quiet) : learner;
            var opening = enemy ? quiet : skill;
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == skill.Element);
            var opponent = enemy ? learner : arena.EncounterPool.First(monster => monster != null && monster != lead && !monster.IsRetired);
            yield return OpenAuthoredSkillBattle(lead.Id, opening.Id, SkillLearning.UnlockLevel(lead, opening),
                auditArena: arena, auditOpponent: opponent, auditOpponentLevel: enemy ? 100 : 20);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var actor = FindImage(enemy ? "Enemy Front Art" : "Player Back Art");
            SetShieldFixtureEnemyMove(battle, enemy ? skill : quiet);
            int slot = BuffIndicatorSlot(battle, opening.Id);
            int uses = battle.GetSkillUses(slot);
            string evidence = Environment.GetEnvironmentVariable("AEVARETH_BUFF_INDICATOR_CAPTURE_DIR");
            using var proof = string.IsNullOrWhiteSpace(evidence) ? null :
                new ElementalShieldPortraitCapture(cinematic, Path.Combine(evidence, id, enemy ? "enemy" : "player"), id);
            if (proof != null)
            {
                proof.UsePortrait();
                yield return null;
                proof.RefreshLayout();
            }

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitForBuffIndicatorGather(cinematic, skill, actor);
            Assert.That(statuses.ActiveCount, Is.Zero, "Persistent indicators wait for the skill's confirmed contact.");
            proof?.Capture("gather");
            yield return WaitFor(() => cinematic.IsPlaying && NativeField<Image>(cinematic, "_caster") == actor &&
                cinematic.HasImpacted, id + " must reach its real self-support contact.");

            if (skill.DurationHits > 0)
            {
                int modelHits = enemy ? battle.GetStatusHits(true, skill.Status) : battle.StatusAfterPlayerAction(false).Hits(skill.Status);
                Assert.That(modelHits, Is.EqualTo(skill.DurationHits));
                AssertBuffIndicatorCount(statuses, skill, enemy, modelHits);
                statuses.Sample(Time.unscaledTime, false, false);
                AssertBuffIndicatorArtwork(statuses.Find(enemy, skill.Status), skill, modelHits);
                Assert.That(statuses.Find(!enemy, skill.Status), Is.Null, "Only the caster receives its Buff indicators.");
            }
            else
            {
                Assert.That(skill.Status, Is.EqualTo(StatusKind.None));
                Assert.That(statuses.ActiveCount, Is.Zero, "An instant recovery has no persistent indicators.");
            }
            proof?.Capture("contact");

            yield return WaitForBattleAction();
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(enemy ? battle.LastEnemySkill : battle.LastPlayerSkill, Is.SameAs(skill));
            if (skill.DurationHits > 0)
                AssertBuffIndicatorCount(statuses, skill, enemy, battle.GetStatusHits(enemy, skill.Status));
            else
                Assert.That(statuses.ActiveCount, Is.Zero);
            proof?.Capture("settled");
            if (skill.DurationHits <= 0) yield break;

            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            bool consumesWhenAttacked = skill.Status == StatusKind.Guard;
            bool enemyAttacks = enemy ? !consumesWhenAttacked : consumesWhenAttacked;
            SetShieldFixtureEnemyMove(battle, enemyAttacks ? BattleSkills.Find("grass-leaf-dart") : quiet);
            screen.Fight();
            yield return WaitForBattleAction();
            int remaining = skill.DurationHits - 1;
            Assert.That(battle.GetStatusHits(enemy, skill.Status), Is.EqualTo(remaining),
                "A real qualifying strike consumes exactly one hit for " + id);
            if (remaining > 0)
                AssertBuffIndicatorCount(statuses, skill, enemy, remaining);
            else
                Assert.That(statuses.Find(enemy, skill.Status), Is.Null, "The one-hit Buff expires in battle.");
            proof?.Capture("after-hit");
        }

        [UnityTest]
        public IEnumerator BuffHitIndicatorsSpendAtTheFinalRealStrike([Values(false, true)] bool incoming) =>
            ObserveBuffHitIndicatorStrikes(incoming, BattleSkills.Find(incoming ? "fire-emberfist-flurry" : "fire-flarecaster-salvo"));

        [UnityTest]
        public IEnumerator BuffHitIndicatorsClearWhenTheFinalStrikeReplacesTheBuffWithBurn() =>
            ObserveBuffHitIndicatorStrikes(true, BattleSkills.Find("fire-flarecaster-salvo"), replacesBuff: true);

        private IEnumerator ObserveBuffHitIndicatorStrikes(bool incoming, BattleSkill multiHit, bool replacesBuff = false)
        {
            var buff = BattleSkills.Find(incoming ? "water-restoring-current" : BuffIndicatorEmpowerSkill);
            var quiet = BattleSkills.Find(BuffIndicatorQuietSkill);
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == buff.Element);
            var opponent = AuditLearner(multiHit);
            yield return OpenAuthoredSkillBattle(incoming ? "aquafin" : "flampio", buff.Id, 20,
                additionalSkills: incoming ? null : new[] { multiHit.Id }, auditArena: arena, auditOpponent: opponent,
                auditOpponentLevel: 40);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            string evidence = Environment.GetEnvironmentVariable("AEVARETH_BUFF_INDICATOR_CAPTURE_DIR");
            string capture = replacesBuff ? "incoming-burn" : incoming ? "incoming" : "outgoing";
            using var proof = string.IsNullOrWhiteSpace(evidence) ? null :
                new ElementalShieldPortraitCapture(cinematic, Path.Combine(evidence, "multi-hit"), capture);
            if (proof != null)
            {
                proof.UsePortrait();
                yield return null;
                proof.RefreshLayout();
            }

            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, buff.Id)));
            yield return WaitForBattleAction();
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            var indicators = statuses.Find(false, buff.Status).BuffIndicators;

            // Keep both real monsters alive through the real timed cast.
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);

            var actor = FindImage(incoming ? "Enemy Front Art" : "Player Back Art");
            var markers = cinematic.Catalog.Find(multiHit.Id).AuthoredSequence.StrikeMarkers;
            if (incoming)
            {
                SetShieldFixtureEnemyMove(battle, multiHit);
                screen.Fight();
            }
            else
            {
                yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, multiHit.Id)));
            }

            yield return WaitForBuffIndicatorGather(cinematic, multiHit, actor);
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            for (int index = 0; index < multiHit.Effects.Hits; index++)
            {
                int expectedStrikes = index + 1;
                yield return WaitFor(() => (incoming ? battle.LastEnemyHits : battle.LastPlayerHits) >= expectedStrikes,
                    "The saved cinematic must publish strike " + expectedStrikes + ".");
                Assert.That(incoming ? battle.LastEnemyHits : battle.LastPlayerHits, Is.EqualTo(expectedStrikes));
                Assert.That(cinematic.IsPlaying, Is.True);
                Assert.That(cinematic.NormalizedTime, Is.EqualTo(markers[index]).Within(.0001f));
                bool final = expectedStrikes == markers.Length;
                int hits = final ? (replacesBuff ? 0 : buff.DurationHits - 1) : buff.DurationHits;
                Assert.That(battle.GetStatusHits(false, buff.Status), Is.EqualTo(hits));
                AssertBuffIndicatorCount(statuses, buff, false, hits);
                if (final && replacesBuff)
                {
                    Assert.That(battle.PlayerCondition, Is.EqualTo(ElementalCondition.Burn));
                    Assert.That(indicators.VisibleCount, Is.Zero, "The confirmed replacement starts removing all remaining units.");
                }
                proof?.Capture("strike-" + expectedStrikes);
            }
            yield return WaitForBattleAction();
            proof?.Capture("settled");
        }

        [UnityTest]
        public IEnumerator BuffHitIndicatorsRefreshAtContactAndClearOnInterruption()
        {
            var buff = BattleSkills.Find(BuffIndicatorEmpowerSkill);
            var quiet = BattleSkills.Find(BuffIndicatorQuietSkill);
            yield return OpenAuthoredSkillBattle("flampio", buff.Id, 20);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var actor = FindImage("Player Back Art");
            int slot = BuffIndicatorSlot(battle, buff.Id);
            var button = FindButton("BattleMoveButton" + slot);
            SetShieldFixtureEnemyMove(battle, quiet);
            SetBuffIndicatorFixtureDamage(battle, false);

            yield return Click(button);
            yield return WaitForBattleAction();
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            screen.Fight();
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(false, buff.Status), Is.EqualTo(buff.DurationHits - 1));
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits - 1);

            yield return Click(button);
            yield return WaitForBuffIndicatorGather(cinematic, buff, actor);
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits - 1);
            yield return WaitFor(() => cinematic.HasImpacted, "The next cast refreshes at its confirmed contact.");
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(buff.Status), Is.EqualTo(buff.DurationHits));
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            Assert.That(statuses.ActiveCount, Is.EqualTo(1), "A same-skill refresh keeps one view for the slot.");
            yield return WaitForBattleAction();

            int uses = battle.GetSkillUses(slot);
            int turn = battle.TurnNumber;
            var indicators = statuses.Find(false, buff.Status).BuffIndicators;
            yield return Click(button);
            yield return WaitForBuffIndicatorGather(cinematic, buff, actor);
            screen.enabled = false;
            yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            Assert.That(indicators == null || !indicators.gameObject.activeInHierarchy || indicators.VisibleCount == 0, Is.True);
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            screen.enabled = true;
            yield return null;
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
        }

        [UnityTest]
        public IEnumerator BuffHitIndicatorsStayWithTheSwitchedMonster()
        {
            var buff = BattleSkills.Find("electric-capacitor-hum");
            var quiet = BattleSkills.Find(BuffIndicatorQuietSkill);
            yield return OpenAuthoredSkillBattle("sparkit", buff.Id, 20, withCompanion: true);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var deployment = NativeField<BattlePrismDeployment>(screen, "_playerDeployment");
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var playerVisual = FindImage("Player Back Art").GetComponent<BattleMonsterVisual>();
            var enemyArt = FindImage("Enemy Front Art");
            SetShieldFixtureEnemyMove(battle, quiet);
            SetBuffIndicatorFixtureDamage(battle, false);
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, buff.Id)));
            yield return WaitForBattleAction();
            screen.Fight();
            yield return WaitForBattleAction();
            int remaining = buff.DurationHits - 1;
            Assert.That(battle.GetStatusHits(false, buff.Status), Is.EqualTo(remaining));
            AssertBuffIndicatorCount(statuses, buff, false, remaining);
            var oldIndicators = statuses.Find(false, buff.Status).BuffIndicators;

            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleSwitchButton"));
            yield return Click(FindButton("Party Slot 2"));
            yield return WaitFor(() => battle.PlayerMonster.Id == "flampio" && deployment.IsPlaying,
                "The new fighter must enter through its authored deployment.");
            Assert.That(playerVisual.Renderer.sprite, Is.SameAs(battle.PlayerMonster.GetCanonicalForStage(battle.PlayerStage)));
            Assert.That(statuses.Find(false, buff.Status), Is.Null, "The old fighter's indicators leave before the new sprite deploys.");
            Assert.That(oldIndicators == null || !oldIndicators.gameObject.activeInHierarchy, Is.True,
                "No consumed or remaining artwork from the old fighter can follow the new sprite.");
            yield return WaitForBattleAction();
            Assert.That(battle.PlayerMonster.Id, Is.EqualTo("flampio"));
            Assert.That(statuses.Find(false, buff.Status), Is.Null, "The incoming companion has no Buff indicators from the previous fighter.");

            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleSwitchButton"));
            yield return Click(FindButton("Party Slot 1"));
            yield return WaitFor(() => battle.PlayerMonster.Id == "sparkit" && deployment.IsPlaying,
                "The original fighter must redeploy.");
            yield return WaitFor(() => cinematic.IsPlaying && NativeField<Image>(cinematic, "_caster") == enemyArt,
                "The enemy's regular response starts after the player's redeployment.");
            Assert.That(deployment.IsPlaying, Is.False);
            Assert.That(cinematic.HasImpacted, Is.False);
            Assert.That(playerVisual.Renderer.sprite, Is.SameAs(battle.PlayerMonster.GetCanonicalForStage(battle.PlayerStage)));
            AssertBuffIndicatorCount(statuses, buff, false, remaining);
            yield return WaitForBattleAction();
            Assert.That(battle.PlayerMonster.Id, Is.EqualTo("sparkit"));
            Assert.That(battle.GetStatusHits(false, buff.Status), Is.EqualTo(remaining));
            AssertBuffIndicatorCount(statuses, buff, false, remaining);

            SetShieldFixtureEnemyMove(battle, quiet);
            var indicators = statuses.Find(false, buff.Status).BuffIndicators;
            screen.Fight();
            yield return WaitFor(() => battle.GetStatusHits(false, buff.Status) == 0 && indicators.VisibleCount == 0,
                "The final qualifying contact removes the last unspent indicator.");
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(false, buff.Status), Is.Zero);
            Assert.That(statuses.Find(false, buff.Status), Is.Null);
            Assert.That(indicators == null || !indicators.gameObject.activeInHierarchy || indicators.VisibleCount == 0, Is.True);
        }

        [UnityTest]
        public IEnumerator BuffHitIndicatorsClearWhenAShieldReplacesTheBuff()
        {
            var buff = BattleSkills.Find("grass-grovebark-bulwark");
            var shield = BattleSkills.Find("grass-root-aegis");
            var quiet = BattleSkills.Find(BuffIndicatorQuietSkill);
            yield return OpenAuthoredSkillBattle("mosshellet", buff.Id, 40, additionalSkills: new[] { shield.Id, quiet.Id });

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var actor = FindImage("Player Back Art");
            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, buff.Id)));
            yield return WaitForBattleAction();
            var previous = statuses.Find(false, buff.Status).BuffIndicators;
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);

            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, quiet.Id)));
            yield return WaitForBattleAction();
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            Assert.That(statuses.Find(false, buff.Status).BuffIndicators, Is.SameAs(previous),
                "Pure recovery leaves the unrelated active Buff and its indicator group in place.");

            SetShieldFixtureEnemyMove(battle, quiet);
            yield return Click(FindButton("BattleMoveButton" + BuffIndicatorSlot(battle, shield.Id)));
            yield return WaitForBuffIndicatorGather(cinematic, shield, actor);
            AssertBuffIndicatorCount(statuses, buff, false, buff.DurationHits);
            yield return WaitFor(() => cinematic.HasImpacted, "Only confirmed Shield contact replaces the Buff.");
            Assert.That(battle.StatusAfterPlayerAction(false).Hits(buff.Status), Is.Zero);
            Assert.That(statuses.Find(false, buff.Status), Is.Null);
            Assert.That(previous.VisibleCount, Is.Zero);
            Assert.That(statuses.Find(false, StatusKind.None), Is.Not.Null);
            yield return WaitForBattleAction();
        }

        private static IEnumerator WaitForBuffIndicatorGather(BattleCinematicPlayer cinematic, BattleSkill skill, Image actor)
        {
            var presentation = cinematic.Catalog.Find(skill.Id);
            yield return WaitFor(() => cinematic.IsPlaying && NativeField<Image>(cinematic, "_caster") == actor &&
                cinematic.NormalizedTime >= Mathf.Lerp(presentation.PreparationTime, presentation.ReleaseTime, .65f),
                skill.Id + " must gather before contact.");
            Assert.That(cinematic.HasImpacted, Is.False);
        }

        private static int BuffIndicatorSlot(BattleState battle, string id) =>
            Enumerable.Range(0, battle.Skills.Count).Single(index => battle.Skills[index]?.Id == id);

        private static void SetBuffIndicatorFixtureDamage(BattleState battle, bool enemy)
        {
            var fighter = NativeField<object>(battle, enemy ? "_enemy" : "_player");
            var statsField = fighter.GetType().GetField("Stats", HitTimingMembers);
            var stats = (MonsterStats)statsField.GetValue(fighter);
            statsField.SetValue(fighter, new MonsterStats(stats.MaxHp, 1, stats.Defence, 0f));
        }

        private static void AssertBuffIndicatorCount(SkillStatusController statuses, BattleSkill buff, bool enemy, int expected)
        {
            var view = statuses.Find(enemy, buff.Status);
            if (expected == 0)
            {
                Assert.That(view, Is.Null, buff.Id + " must stop reporting a depleted hit budget.");
                return;
            }
            Assert.That(view, Is.Not.Null, buff.Id);
            Assert.That(view.SourceSkillId, Is.EqualTo(buff.Id));
            Assert.That(view.RemainingHits, Is.EqualTo(expected));
            Assert.That(view.BuffIndicators, Is.Not.Null, "The persistent Buff owns an authored indicator group.");
            Assert.That(view.BuffIndicators.UnitSprite, Is.Not.Null, "The authored indicator art is bound.");
            Assert.That(view.BuffIndicators.VisibleCount, Is.EqualTo(expected), buff.Id + " must show its current model hit budget.");
        }

        private static void AssertBuffIndicatorArtwork(SkillStatusPresentation view, BattleSkill buff, int expected)
        {
            var indicators = view.BuffIndicators;
            var template = NativeField<Image>(indicators, "_unit");
            Assert.That(template.gameObject.activeSelf, Is.False, "The authored unit is an inactive template.");
            var marks = indicators.GetComponentsInChildren<Image>()
                .Where(image => image.isActiveAndEnabled && image.name == template.name + "(Clone)").ToArray();
            Assert.That(marks.Length, Is.EqualTo(expected), "Every unspent hit has visible artwork at confirmation.");
            Assert.That(marks.All(image => image.sprite.texture == indicators.UnitSprite.texture && !image.raycastTarget), Is.True);
            for (int index = 1; index < marks.Length; index++)
                Assert.That(marks[index].rectTransform.anchoredPosition.x, Is.GreaterThan(marks[index - 1].rectTransform.anchoredPosition.x));
            if (buff.Id == "water-restoring-current")
            {
                Assert.That(indicators.UnitSprite.texture, Is.SameAs(view.Aura.RearWaterBuff.ActivationArtwork.texture));
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(indicators.UnitSprite), Does.EndWith("/cyan-water-buff-whirlwind.png"));
            }
        }
    }
}
#endif
