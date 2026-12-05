using System;
using System.Collections;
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
        public IEnumerator RootAegisRefreshesWithoutClearingAttackGuard()
        {
            const string guard = "grass-thornspire-barrage";
            int spent = BattleSkills.Find("grass-root-aegis").MaxUses - 2;
            yield return OpenAuthoredSkillBattle("mosshellet", "grass-root-aegis", 40, spent, false, new[] { guard }, battleSeed: 1);
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-root-aegis");
            var shield = battle.Skills[slot];
            int hp=battle.PlayerHp,enemyHp=battle.EnemyHp,turn=battle.TurnNumber;
            var casterImage = FindImage("Player Back Art");
            var caster = casterImage.rectTransform;
            Vector2 origin=caster.anchoredPosition; Vector3 scale=caster.localScale;
            var arena=NativeField<RectTransform>(cinematic,"_arena"); Vector2 cameraOrigin=arena.anchoredPosition;
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return new WaitForSecondsRealtime(.6f);
            Assert.That(battle.PlayerShield,Is.Zero); Assert.That(battle.GetSkillUses(slot),Is.EqualTo(2));
            Assert.That(caster.localScale.y,Is.LessThan(scale.y),"The authored guarded pose compresses the caster.");
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin)); Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin));
            Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            yield return Click(FindButton("BattleMoveButton"+slot));
            foreach(var phase in new[]{("roots",.34f),("interlock",.61f),("seal",.75f)})
            {
                yield return WaitFor(()=>cinematic.NormalizedTime>=phase.Item2,"Root Aegis must reach "+phase.Item1);
                if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"root-aegis",phase.Item1);
            }
            var view=statuses.Find(false,StatusKind.None);
            var orbit = AssertElementalShieldLayers(view, casterImage, shield.Id);
            Assert.That(view.RemainingHits, Is.EqualTo(shield.DurationHits));
            Assert.That(view.ShieldHp, Is.EqualTo(battle.PlayerMaxHp * shield.ShieldHpPercent / 100));
            yield return WaitForBattleAction();
            int absorbedHits = battle.LastEnemyShieldAbsorbed > 0 ? Mathf.Max(1, battle.LastEnemyHits) : 0;
            int remaining = shield.DurationHits - absorbedHits;
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(remaining));
            Assert.That(view.RemainingHits, Is.EqualTo(remaining));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(1));
            Assert.That(battle.PlayerHp,Is.EqualTo(hp)); Assert.That(battle.EnemyHp,Is.EqualTo(enemyHp));
            Assert.That(battle.LastEnemyShieldAbsorbed,Is.GreaterThan(0));
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(CaptureRenderedGraphic(orbit.FrontRibbon).Triangles, Is.Not.Empty);
            Assert.That(CaptureRenderedGraphic(orbit.RearRibbon).Triangles, Is.Not.Empty);
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(remaining));
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"root-aegis","persistent");
            int guardSlot = Enumerable.Range(0, battle.Skills.Count).Single(index => battle.Skills[index].Id == guard);
            int shieldHp = battle.PlayerShield;
            SetShieldFixtureEnemyMove(battle, shield);
            yield return Click(FindButton("BattleMoveButton"+guardSlot));
            yield return WaitForBattleAction();
            Assert.That(battle.PlayerShieldHits, Is.EqualTo(remaining));
            Assert.That(battle.PlayerShield, Is.EqualTo(shieldHp));
            Assert.That(statuses.Find(false, StatusKind.None), Is.SameAs(view));
            var groveView=statuses.Find(false,StatusKind.Guard);
            Assert.That(groveView,Is.Not.Null);
            int groveHits = groveView.RemainingHits;
            Assert.That(statuses.Find(true, StatusKind.None), Is.Not.Null);
            if(!string.IsNullOrEmpty(directory))
                CaptureSkillFrame(cinematic,directory,"root-aegis","with-attack-guard");

            SetShieldFixtureEnemyMove(battle, shield);
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.EqualTo(groveHits));
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.SameAs(groveView));
            Assert.That(statuses.Find(false, StatusKind.None), Is.SameAs(view));
            Assert.That(view.RemainingHits, Is.EqualTo(shield.DurationHits));
            Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(statuses.Find(true, StatusKind.None), Is.Not.Null);
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin));
            Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin));
        }

        [UnityTest]
        public IEnumerator RootAegisCanBreakFromShieldHpBeforeItsHitCap()
        {
            yield return OpenAuthoredSkillBattle("barkskip","grass-root-aegis",15,0,false,null,"habitat-dawnfen");
            var screen=CurrentBattleScreen(); var battle=screen.State; var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-root-aegis");
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return WaitForBattleAction();
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.GreaterThan(0));
            Assert.That(battle.PlayerShieldHits, Is.GreaterThan(1));
            // Start the second exchange with one shield HP so the real damage resolver breaks
            // the artwork before the hit budget expires, independently of the habitat's damage tuning.
            var fighter = NativeField<object>(battle, "_player");
            fighter.GetType().GetField("Shield", HitTimingMembers).SetValue(fighter, 1);
            screen.Fight();
            yield return WaitForBattleAction();
            Assert.That(battle.LastEnemyShieldAbsorbed, Is.EqualTo(1));
            Assert.That(battle.PlayerShield,Is.Zero); Assert.That(battle.PlayerShieldHits,Is.Zero);
            Assert.That(statuses.Find(false,StatusKind.None),Is.Null);
            yield return new WaitForSecondsRealtime(.8f);
            var arena=NativeField<RectTransform>(SceneComponent<BattleCinematicPlayer>(),"_arena");
            var roots=arena.GetComponentsInChildren<SkillStatusPresentation>(true).Where(v=>v.SourceSkillId=="grass-root-aegis").ToArray();
            Assert.That(roots,Is.Not.Empty);
            foreach (var view in roots)
            {
                Assert.That(view.gameObject.activeSelf, Is.False);
                Assert.That(view.Aura, Is.Not.Null);
                Assert.That(view.Aura.FrontRibbon.isActiveAndEnabled || view.Aura.RearRibbon.isActiveAndEnabled, Is.False);
                Assert.That(view.Aura.Voice.isPlaying, Is.False);
            }
        }
    }
}
