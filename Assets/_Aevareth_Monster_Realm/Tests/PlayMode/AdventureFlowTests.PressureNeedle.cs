using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private IEnumerator OpenPressureBattle() => OpenAuthoredSkillBattle("aquafin", "water-pressure-needle", 8);

        [UnityTest]
        public IEnumerator PressureNeedleCommitsAtContactCancelsAndReplaysInProductionBattle()
        {
            yield return OpenPressureBattle();
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "water-pressure-needle");
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            float contactTime = cinematic.Catalog.Find("water-pressure-needle").ContactTime;
            var caster = FindImage("Player Back Art");
            var receiver = FindImage("Enemy Front Art");
            var arena = NativeField<RectTransform>(cinematic, "_arena");
            Vector2 casterHome = caster.rectTransform.anchoredPosition, targetHome = receiver.rectTransform.anchoredPosition;
            Vector2 arenaHome = arena.anchoredPosition; Vector3 arenaScale = arena.localScale;
            Vector3 receiverWorldHome = receiver.rectTransform.position;
            var stage = SceneComponent<BattleStageLayout>();
            var shadow = NativeField<RectTransform>(stage, "_playerShadow");
            var offset = typeof(BattleStageLayout).GetMethod("ShadowOffset",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            float ShadowGroundY() => shadow.anchoredPosition.y - ((Vector2)offset.Invoke(stage, new object[] { caster })).y;
            float shadowGroundY = ShadowGroundY();
            Vector3 shadowHomeScale = shadow.localScale;
            int uses = battle.GetSkillUses(slot), turn = battle.TurnNumber, hp = battle.EnemyHp;

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(cinematic.IsPlaying, Is.True);
            Assert.That(caster.rectTransform.anchoredPosition.y, Is.GreaterThan(casterHome.y + 80));
            Assert.That(Vector3.Distance(receiver.rectTransform.position, receiverWorldHome), Is.LessThan(.001f),
                "The enemy stays in place while the player jumps before contact.");
            Assert.That(ShadowGroundY(), Is.EqualTo(shadowGroundY).Within(.01f),
                "The jump shadow stays on its ground plane as the current sprite's silhouette changes.");
            Assert.That(shadow.localScale.x, Is.LessThan(shadowHomeScale.x), "The airborne shadow shrinks while its ground contact stays fixed.");
            Assert.That(battle.EnemyHp, Is.EqualTo(hp)); Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
            screen.enabled = false; yield return null;
            Assert.That(cinematic.IsPlaying, Is.False);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
            screen.enabled = true; yield return null;
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));

            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            string[] phases = { "jump", "charge", "flight", "impact", "recovery" };
            float[] thresholds = { .10f, .50f, .66f, .725f, .9f };
            bool[] captured = new bool[phases.Length];
            int observedChanges = 0, previousTurn = turn;
            var health = NativeField<MonsterHealthPanel>(screen, "_enemyHealthPanel");
            bool sawHealthInterpolation = false;
            yield return Click(FindButton("BattleMoveButton" + slot));
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (cinematic.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
            {
                float time = cinematic.NormalizedTime;
                // The opponent's reply starts a new presentation clock after this turn has committed.
                if (battle.TurnNumber == turn && time < contactTime)
                {
                    Assert.That(Vector3.Distance(receiver.rectTransform.position, receiverWorldHome), Is.LessThan(.001f),
                        "Player windup and flight must not move the enemy through the shared arena.");
                    Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses), "No accepted use before the scheduled impact.");
                    Assert.That(battle.EnemyHp, Is.EqualTo(hp), "No speculative damage during the two-second charge.");
                }
                if (battle.TurnNumber != previousTurn) { observedChanges++; previousTurn = battle.TurnNumber; }
                if (cinematic.HasImpacted && health.HealthFill.fillAmount < hp / (float)battle.EnemyMaxHp &&
                    health.HealthFill.fillAmount > battle.EnemyHpAfterPlayerAction / (float)battle.EnemyMaxHp)
                    sawHealthInterpolation = true;
                for (int i = 0; i < phases.Length; i++)
                {
                    if (captured[i] || time < thresholds[i]) continue;
                    captured[i] = true;
                    if (!string.IsNullOrEmpty(directory)) CapturePressureFrame(cinematic, directory, phases[i]);
                }
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(observedChanges, Is.EqualTo(1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(sawHealthInterpolation, Is.True, "Health must interpolate through intermediate values after contact.");
            Assert.That(captured.All(value => value), Is.True);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome)); Assert.That(arena.localScale, Is.EqualTo(arenaScale));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
            Assert.That(receiver.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
            foreach (var particles in arena.GetComponentsInChildren<SkillAuthoredSequence>(true).SelectMany(score => score.Particles))
                Assert.That(particles.System.particleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PressureNeedlePostImpactInterruptionKeepsTheSavedResultExactlyOnce()
        {
            yield return OpenPressureBattle();
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "water-pressure-needle");
            var arena = NativeField<RectTransform>(cinematic, "_arena");
            var caster = FindImage("Player Back Art");
            Vector2 arenaHome = arena.anchoredPosition, casterHome = caster.rectTransform.anchoredPosition;
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.HasImpacted, "Pressure Needle must reach its scheduled contact.");
            int savedUses = battle.GetSkillUses(slot), savedTurn = battle.TurnNumber;
            string saved = File.ReadAllText(WorldPath);
            screen.enabled = false; yield return null;
            screen.enabled = true; yield return null;
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(savedUses));
            Assert.That(battle.TurnNumber, Is.EqualTo(savedTurn));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(cinematic.IsPlaying, Is.False);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
        }

        private static void CapturePressureFrame(BattleCinematicPlayer player, string directory, string phase) =>
            CaptureSkillFrame(player, directory, "pressure-needle", phase);
    }
}
