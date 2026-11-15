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
            yield return OpenAuthoredSkillBattle("lumink","grass-thornbind",55,9,true,new[]{"light-sanctum-aegis"});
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
            var view=statuses.Find(true,StatusKind.Weaken);
            Assert.That(view,Is.Not.Null); Assert.That(view.RemainingHits,Is.EqualTo(3),"Show application before the scheduled enemy response.");
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(2),"The atomic combat result already includes that response.");
            Assert.That(battle.EnemyHpAfterPlayerAction,Is.EqualTo(hp-battle.LastPlayerDamage));
            Assert.That(battle.LastPlayerDamage,Is.GreaterThan(0));
            yield return WaitForBattleAction();
            Assert.That(view.RemainingHits,Is.EqualTo(2)); Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(view.SourceSkillId,Is.EqualTo("grass-thornbind"));
            Assert.That(statuses.Find(false,StatusKind.Weaken),Is.Null);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.Artwork.Loops[0].Image.enabled,Is.True);
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(2),"Idle time does not expire the curse.");
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"thornbind","enemy-loop");

            int support=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="light-sanctum-aegis");
            yield return Click(FindButton("BattleMoveButton"+support));
            yield return WaitFor(()=>view.Artwork.Reaction.enabled,"An enemy hit must snap a thorn knot.");
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"thornbind","knot-snap");
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(true,StatusKind.Weaken),Is.EqualTo(1));
            Assert.That(view.RemainingHits,Is.EqualTo(1));
            yield return Click(FindButton("BattleSwitchButton")); yield return Click(FindButton("Party Slot 2"));
            yield return WaitForBattleAction();
            Assert.That(battle.IsOver,Is.False);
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
            yield return OpenAuthoredSkillBattle("lumink","grass-thornbind",55);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-thornbind");
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return WaitFor(()=>cinematic.HasImpacted,"Thornbind must commit once at contact.");
            Assert.That(statuses.Find(true,StatusKind.Weaken).RemainingHits,Is.EqualTo(3));
            string saved=File.ReadAllText(WorldPath); int hp=battle.EnemyHp,turn=battle.TurnNumber;
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(statuses.Find(true,StatusKind.Weaken).RemainingHits,Is.EqualTo(2));
            Assert.That(battle.EnemyHp,Is.EqualTo(hp)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(9)); Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(cinematic.IsPlaying,Is.False);
        }
    }
}
