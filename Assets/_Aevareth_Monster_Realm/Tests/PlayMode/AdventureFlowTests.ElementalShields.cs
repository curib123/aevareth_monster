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
        private static IEnumerable<string> ElementalShieldAuditIds()
        {
            string[] selection = (Environment.GetEnvironmentVariable("AEVARETH_ELEMENTAL_SHIELD_ELEMENT") ?? string.Empty)
                .Split(',').Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();
            var shields = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield).ToArray();
            foreach (string value in selection)
                if (!shields.Any(skill => MatchesShieldSelection(skill, value)))
                    throw new ArgumentException("Unknown Shield element or skill ID: " + value);
            return shields.Where(skill => selection.Length == 0 || selection.Any(value => MatchesShieldSelection(skill, value)))
                .Select(skill => skill.Id);
        }

        private static bool MatchesShieldSelection(BattleSkill skill, string value) =>
            string.Equals(skill.Element.ToString(), value, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(skill.Id, value, StringComparison.OrdinalIgnoreCase);

        [UnityTest]
        public IEnumerator ElementalShieldOpensOnThePlayerAndHandlesRealAbsorption([ValueSource(nameof(ElementalShieldAuditIds))] string id)
            => AuditElementalShieldBattle(id, enemyCaster: false);

        [UnityTest]
        public IEnumerator ElementalShieldUsesTheEnemyRenderLayersAndCleansUp([ValueSource(nameof(ElementalShieldAuditIds))] string id)
            => AuditElementalShieldBattle(id, enemyCaster: true);

        private IEnumerator AuditElementalShieldBattle(string id, bool enemyCaster)
        {
            var skill = BattleSkills.Find(id);
            var learner = AuditLearner(skill);
            var harmless = BattleSkills.Find("fire-kiln-heart");
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == skill.Element);
            int unlock = SkillLearning.UnlockLevel(learner, skill);
            var lead = enemyCaster ? AuditLearner(harmless) : learner;
            var opponent = enemyCaster ? learner : arena.EncounterPool.First(monster => monster != null && monster != lead && !monster.IsRetired);
            // Use the first legal player form and the fully evolved opposing caster to exercise both projection scales.
            yield return OpenAuthoredSkillBattle(lead.Id, enemyCaster ? harmless.Id : id, enemyCaster ? 100 : unlock,
                auditArena: arena, auditOpponent: opponent, auditOpponentLevel: enemyCaster ? 100 : 20);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var presentation = cinematic.Catalog.Find(id);
            var statuses = screen.GetComponent<SkillStatusController>();
            var actor = FindImage(enemyCaster ? "Enemy Front Art" : "Player Back Art");
            SetShieldFixtureEnemyMove(battle, enemyCaster ? skill : harmless);
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == (enemyCaster ? harmless.Id : id));
            int uses = battle.GetSkillUses(slot);
            int maxHp = enemyCaster ? battle.EnemyMaxHp : battle.PlayerMaxHp;
            int shieldHp = maxHp * skill.ShieldHpPercent / 100;
            string evidence = Environment.GetEnvironmentVariable("AEVARETH_ELEMENTAL_SHIELD_CAPTURE_DIR");
            string side = enemyCaster ? "enemy" : "player";
            string relative = Path.Combine(id, side);
            string evidenceFolder = string.IsNullOrWhiteSpace(evidence) ? null : Path.Combine(evidence, relative);

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.IsPlaying && NativeField<Image>(cinematic, "_caster") == actor &&
                    cinematic.NormalizedTime >= Mathf.Lerp(presentation.PreparationTime, presentation.ReleaseTime, .65f),
                id + " must gather from its shield owner before contact.");
            Assert.That(cinematic.HasImpacted, Is.False);
            Assert.That(statuses.Find(enemyCaster, StatusKind.None), Is.Null,
                "The persistent orbit must wait for the confirmed activation marker.");
            if (evidenceFolder != null) CaptureSkillFrame(cinematic, evidenceFolder, id, "gather");

            yield return WaitFor(() => cinematic.HasImpacted && statuses.Find(enemyCaster, StatusKind.None) != null,
                id + " must install its shield at contact.");
            statuses.Sample(Time.unscaledTime, false, false);
            var view = statuses.Find(enemyCaster, StatusKind.None);
            var aura = AssertElementalShieldLayers(view, actor, id);
            var style = aura.FrontRibbon.Style;
            Assert.That(style.Element, Is.EqualTo(skill.Element));
            Assert.That(view.ShieldHp, Is.EqualTo(shieldHp));
            Assert.That(view.RemainingHits, Is.EqualTo(skill.DurationHits));
            Assert.That(statuses.Find(!enemyCaster, StatusKind.None), Is.Null);
            if (evidenceFolder != null) CaptureSkillFrame(cinematic, evidenceFolder, id, "activation");

            yield return WaitForBattleAction();
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(enemyCaster ? battle.LastEnemySkill : battle.LastPlayerSkill, Is.SameAs(skill));
            Assert.That(enemyCaster ? battle.LastEnemyDamage : battle.LastPlayerDamage, Is.Zero);
            Assert.That(statuses.HudRole(enemyCaster), Is.EqualTo(SkillRole.Shield));
            yield return new WaitForSecondsRealtime(style.GatherSeconds + .05f);
            AssertShieldArcMotion(statuses, aura, reduced: false);
            AssertShieldArcMotion(statuses, aura, reduced: true);
            statuses.Sample(Time.unscaledTime, false, false);
            yield return CaptureElementalShieldOrbit(cinematic, statuses, aura, evidence, relative, 16, style.Period / 16f, reduced: false);

            // Keep the authored matchup and form. Low offence makes the incoming hit harmless enough to isolate the shield rules.
            var attackingFighter = NativeField<object>(battle, enemyCaster ? "_player" : "_enemy");
            int attackerMaxHp = enemyCaster ? battle.PlayerMaxHp : battle.EnemyMaxHp;
            int attackerDefence = enemyCaster ? battle.PlayerDefence : battle.EnemyDefence;
            attackingFighter.GetType().GetField("Stats", HitTimingMembers).SetValue(attackingFighter,
                new MonsterStats(attackerMaxHp, 1, attackerDefence, 0f));
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            int reflectionPercent = skill.Effects?.ReflectPercent ?? 0;
            float beforeHit = NativeField<float>(aura, "_hitAt");
            screen.Fight();
            yield return WaitFor(() => NativeField<float>(aura, "_hitAt") > beforeHit, id + " must react at the real shield contact.");
            Assert.That(NativeField<bool>(aura, "_shieldReflected"), Is.EqualTo(reflectionPercent != 0));
            if (evidenceFolder != null)
            {
                statuses.Sample(Time.unscaledTime, false, false);
                CaptureSkillFrame(cinematic, evidenceFolder, id, reflectionPercent == 0 ? "absorption" : "reflection");
            }
            if (skill.DurationHits == 1)
                yield return CaptureElementalShieldExit(cinematic, statuses, view, evidenceFolder, id);
            yield return WaitForBattleAction();
            int absorbed = enemyCaster ? battle.LastPlayerShieldAbsorbed : battle.LastEnemyShieldAbsorbed;
            int reflected = enemyCaster ? battle.LastPlayerReflected : battle.LastEnemyReflected;
            Assert.That(absorbed, Is.InRange(1, shieldHp));
            Assert.That(reflected, Is.EqualTo(reflectionPercent == 0 ? 0 : Mathf.Max(1, absorbed * reflectionPercent / 100)));

            if (shieldHp > absorbed && skill.DurationHits > 1)
            {
                Assert.That(statuses.Find(enemyCaster, StatusKind.None), Is.SameAs(view));
                Assert.That(view.ShieldHp, Is.EqualTo(shieldHp - absorbed));
                Assert.That(view.RemainingHits, Is.EqualTo(skill.DurationHits - 1));
                if (!enemyCaster)
                {
                    // Leave one point of capacity so the next actual hit breaks the shell without staging extra turns.
                    var defender = NativeField<object>(battle, "_player");
                    defender.GetType().GetField("Shield", HitTimingMembers).SetValue(defender, 1);
                    screen.Fight();
                    yield return CaptureElementalShieldExit(cinematic, statuses, view, evidenceFolder, id);
                    yield return WaitForBattleAction();
                    Assert.That(battle.LastEnemyShieldAbsorbed, Is.EqualTo(1));
                    Assert.That(battle.PlayerShield, Is.Zero);
                    Assert.That(statuses.Find(false, StatusKind.None), Is.Null);
                    yield return WaitFor(() => !view.gameObject.activeSelf, id + " must release the broken shield view.");
                }
            }
            else
            {
                Assert.That(statuses.Find(enemyCaster, StatusKind.None), Is.Null);
                yield return WaitFor(() => !view.gameObject.activeSelf, id + " must release the exhausted shield view.");
            }

            TestContext.WriteLine($"ELEMENTAL_SHIELD {id} {side} stage={(enemyCaster ? battle.EnemyStage : battle.PlayerStage)} " +
                $"capacity={shieldHp} hits={skill.DurationHits} absorbed={absorbed} reflected={reflected}");
            screen.enabled = false;
            yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            AssertWaterShieldHidden(aura);
        }

        private static IEnumerator CaptureElementalShieldExit(BattleCinematicPlayer cinematic, SkillStatusController statuses,
            SkillStatusPresentation view, string folder, string id)
        {
            if (folder == null) yield break;
            yield return WaitFor(() => view.Aura.IsExiting || !view.gameObject.activeSelf, id + " must end its shield.");
            if (!view.gameObject.activeSelf) yield break;
            statuses.Sample(Time.unscaledTime, false, false);
            CaptureSkillFrame(cinematic, folder, id, "expiration");
        }
    }
}
#endif
