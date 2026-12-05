using System;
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
        public IEnumerator ThornbindShowsStatMarksThenConsumesOnlyRealEnemyAttacks()
        {
            int spent = BattleSkills.Find("grass-thornbind").MaxUses - 1;
            yield return OpenAuthoredSkillBattle("leafkit", "grass-thornbind", 20, spent,
                battleSeed: 1);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-thornbind");
            int hp=battle.EnemyHp,turn=battle.TurnNumber;
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return new WaitForSecondsRealtime(.65f);
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.Zero); Assert.That(battle.EnemyHp,Is.EqualTo(hp));
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(1)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            yield return Click(FindButton("BattleMoveButton"+slot));
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            foreach(var phase in new[]{("creep",.34f),("clasp",.62f),("impact",.72f)})
            {
                yield return WaitFor(()=>cinematic.NormalizedTime>=phase.Item2,"Thornbind must reach "+phase.Item1);
                if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"thornbind",phase.Item1);
            }
            yield return WaitFor(() => statuses.Find(true, StatusKind.Weaken) != null,
                "The seeded Thornbind must apply before the reply. " + battle.LastMessage);
            var view=statuses.Find(true,StatusKind.Weaken);
            var marks = screen.GetComponentsInChildren<MonsterHealthPanel>(true)
                .Single(panel => panel.name == "Enemy Health Panel").StatusIndicators.Debuff;
            int applied = battle.Skills[slot].DurationHits;
            Assert.That(marks.VisibleCount, Is.EqualTo(applied));
            Assert.That(marks.UnitSprite.name, Does.Contain("stat_attack"));
            Assert.That(view.RemainingHits,Is.EqualTo(applied),"Show application before the scheduled enemy response.");
            Assert.That(battle.EnemyHpAfterPlayerAction,Is.EqualTo(hp-battle.LastPlayerDamage));
            Assert.That(battle.LastPlayerDamage,Is.GreaterThan(0));
            yield return WaitForBattleAction();
            int remaining = applied - ConfirmedEnemyHits(battle);
            Assert.That(remaining, Is.GreaterThan(0));
            Assert.That(view.RemainingHits,Is.EqualTo(remaining)); Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(view.SourceSkillId,Is.EqualTo("grass-thornbind"));
            Assert.That(statuses.Find(false,StatusKind.Weaken),Is.Null);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.Artwork, Is.Null);
            Assert.That(view.Aura, Is.Null);
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.EqualTo(remaining), "Idle time does not spend an attack.");
            Assert.That(marks.VisibleCount, Is.EqualTo(remaining));
            if (!string.IsNullOrEmpty(directory)) CaptureSkillFrame(cinematic, directory, "thornbind", "enemy-offence");
            screen.Fight();
            yield return WaitForBattleAction();
            Assert.That(ConfirmedEnemyHits(battle), Is.GreaterThan(0), "The enemy must perform a qualifying attack.");
            Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.Zero);
            Assert.That(statuses.Find(true, StatusKind.Weaken), Is.Null);
            Assert.That(marks.VisibleCount, Is.Zero);
            Assert.That(view.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator ThornbindPostImpactInterruptionReconcilesTheSavedCounterWithoutAnotherHit()
        {
            yield return OpenAuthoredSkillBattle("leafkit", "grass-thornbind", 20, battleSeed: 1);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-thornbind");
            int charges = battle.GetSkillUses(slot);
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return WaitFor(() => cinematic.HasImpacted && statuses.Find(true, StatusKind.Weaken) != null,
                "The seeded Thornbind must apply at its confirmed contact. " + battle.LastMessage);
            Assert.That(statuses.Find(true,StatusKind.Weaken).RemainingHits,Is.EqualTo(battle.Skills[slot].DurationHits));
            string saved=File.ReadAllText(WorldPath); int hp=battle.EnemyHp,turn=battle.TurnNumber;
            int remaining = battle.GetStatusHits(true, StatusKind.Weaken);
            Assert.That(remaining, Is.InRange(1, battle.Skills[slot].DurationHits));
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(statuses.Find(true,StatusKind.Weaken).RemainingHits, Is.EqualTo(remaining));
            Assert.That(battle.EnemyHp,Is.EqualTo(hp)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(charges - 1)); Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(cinematic.IsPlaying,Is.False);
        }

        private static int ConfirmedEnemyHits(BattleState battle) =>
            battle.LastEnemyDamage > 0 || battle.LastEnemyShieldAbsorbed > 0 ? Mathf.Max(1, battle.LastEnemyHits) : 0;
    }
}
