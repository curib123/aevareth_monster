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
        public IEnumerator ThornbindShowsApplicationThenConsumesOnlyRealEnemyHitsAndWithers()
        {
            int spent = BattleSkills.Find("grass-thornbind").MaxUses - 1;
            yield return OpenAuthoredSkillBattle("leafkit", "grass-thornbind", 20, spent,
                additionalSkills: new[] { "grass-grovebark-bulwark" }, battleSeed: 7);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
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
            Assert.That(view.RemainingHits,Is.EqualTo(3),"Show application before the scheduled enemy response.");
            Assert.That(battle.EnemyHpAfterPlayerAction,Is.EqualTo(hp-battle.LastPlayerDamage));
            Assert.That(battle.LastPlayerDamage,Is.GreaterThan(0));
            yield return WaitForBattleAction();
            int remaining = 3 - ConfirmedEnemyHits(battle);
            Assert.That(remaining, Is.GreaterThan(0));
            Assert.That(view.RemainingHits,Is.EqualTo(remaining)); Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(view.SourceSkillId,Is.EqualTo("grass-thornbind"));
            Assert.That(statuses.Find(false,StatusKind.Weaken),Is.Null);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.Artwork.Loops[0].Image.enabled,Is.True);
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(remaining),"Idle time does not expire the curse.");
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"thornbind","enemy-loop");

            int support=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-grovebark-bulwark");
            bool sawKnotSnap = false;
            for (int attempt = 0; attempt < battle.Skills[support].MaxUses && remaining > 0; attempt++)
            {
                yield return Click(FindButton("BattleMoveButton" + support));
                float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                while (!FindButton("BattleRetreatButton", false).interactable && !battle.IsOver &&
                       Time.realtimeSinceStartup < deadline)
                {
                    if (view.Artwork.Reaction.enabled && !sawKnotSnap)
                    {
                        sawKnotSnap = true;
                        if (!string.IsNullOrEmpty(directory)) CaptureSkillFrame(cinematic, directory, "thornbind", "knot-snap");
                    }
                    yield return null;
                }
                yield return WaitForBattleAction();
                Assert.That(battle.IsOver, Is.False);
                remaining = Mathf.Max(0, remaining - ConfirmedEnemyHits(battle));
                Assert.That(battle.GetStatusHits(true, StatusKind.Weaken), Is.EqualTo(remaining),
                    "Only actual enemy hits consume knots.");
                if (remaining > 0) Assert.That(view.RemainingHits, Is.EqualTo(remaining));
            }
            Assert.That(sawKnotSnap, Is.True, "Show the snapped knot on a confirmed hostile hit.");
            Assert.That(ConfirmedEnemyHits(battle), Is.GreaterThan(0), "An actual enemy hit must consume the final knot.");
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.Zero);
            Assert.That(statuses.Find(true,StatusKind.Weaken),Is.Null);
            Assert.That(view.Artwork.IsExiting,Is.True);
            yield return new WaitForSecondsRealtime(.2f);
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"thornbind","wither");
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(view.gameObject.activeSelf,Is.False); Assert.That(view.Artwork.Voice.isPlaying,Is.False);
        }

        [UnityTest]
        public IEnumerator ThornbindPostImpactInterruptionReconcilesTheSavedCounterWithoutAnotherHit()
        {
            yield return OpenAuthoredSkillBattle("leafkit", "grass-thornbind", 20, battleSeed: 7);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-thornbind");
            int charges = battle.GetSkillUses(slot);
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return WaitFor(() => cinematic.HasImpacted && statuses.Find(true, StatusKind.Weaken) != null,
                "The seeded Thornbind must apply at its confirmed contact. " + battle.LastMessage);
            Assert.That(statuses.Find(true,StatusKind.Weaken).RemainingHits,Is.EqualTo(3));
            string saved=File.ReadAllText(WorldPath); int hp=battle.EnemyHp,turn=battle.TurnNumber;
            int remaining = battle.GetStatusHits(true, StatusKind.Weaken);
            Assert.That(remaining, Is.InRange(1, 3));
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
