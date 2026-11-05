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
        public IEnumerator RootAegisLastUseProtectsThroughThreeAbsorbedHitsThenRetracts()
        {
            yield return OpenAuthoredSkillBattle("bramblekin","grass-root-aegis",40,9,false,new[]{"grass-grove-focus","grass-earthguard"});
            var screen=CurrentBattleScreen(); var battle=screen.State; var cinematic=SceneComponent<BattleCinematicPlayer>();
            var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-root-aegis");
            int hp=battle.PlayerHp,enemyHp=battle.EnemyHp,turn=battle.TurnNumber;
            var caster=FindImage("Player Back Art").rectTransform;
            Vector2 origin=caster.anchoredPosition; Vector3 scale=caster.localScale;
            var arena=NativeField<RectTransform>(cinematic,"_arena"); Vector2 cameraOrigin=arena.anchoredPosition;
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return new WaitForSecondsRealtime(.6f);
            Assert.That(battle.PlayerShield,Is.Zero); Assert.That(battle.GetSkillUses(slot),Is.EqualTo(1));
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
            Assert.That(view.RemainingHits,Is.EqualTo(3));
            Assert.That(view.ShieldHp,Is.EqualTo(battle.PlayerMaxHp*30/100));
            Assert.That(battle.PlayerShieldHits,Is.EqualTo(2));
            yield return WaitForBattleAction();
            Assert.That(view.RemainingHits,Is.EqualTo(2)); Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(battle.PlayerHp,Is.EqualTo(hp)); Assert.That(battle.EnemyHp,Is.EqualTo(enemyHp));
            Assert.That(battle.LastEnemyShieldAbsorbed,Is.GreaterThan(0));
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(view.Artwork.Loops[0].Image.enabled,Is.True); Assert.That(battle.PlayerShieldHits,Is.EqualTo(2));
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"root-aegis","persistent");
            foreach(string supportId in new[]{"grass-grove-focus","grass-earthguard"})
            {
                int before=battle.PlayerShield;
                int support=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id==supportId);
                yield return Click(FindButton("BattleMoveButton"+support));
                yield return WaitFor(()=>view.Artwork.Reaction.enabled,"An absorbed hit must splinter the bark.");
                var buff=statuses.Find(false,StatusKind.Empower);
                if(buff!=null)
                {
                    float shieldX=NativeField<UnityEngine.UI.Text>(view,"_counter").rectTransform.anchoredPosition.x;
                    float buffX=NativeField<UnityEngine.UI.Text>(buff,"_counter").rectTransform.anchoredPosition.x;
                    Assert.That(Mathf.Abs(shieldX-buffX),Is.GreaterThanOrEqualTo(98),"Newly activated effects must reflow existing badges before the next impact.");
                }
                if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"root-aegis","absorb-"+supportId);
                yield return WaitForBattleAction();
                Assert.That(battle.PlayerHp,Is.EqualTo(hp)); Assert.That(battle.LastEnemyShieldAbsorbed,Is.GreaterThan(0));
                Assert.That(before,Is.GreaterThan(battle.LastEnemyShieldAbsorbed),"This fixture expires by hit cap before shield HP can run out.");
            }
            Assert.That(battle.PlayerShieldHits,Is.Zero); Assert.That(battle.PlayerShield,Is.Zero);
            Assert.That(statuses.Find(false,StatusKind.None),Is.Null); Assert.That(view.Artwork.IsExiting,Is.True);
            yield return new WaitForSecondsRealtime(.2f);
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"root-aegis","retract");
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.gameObject.activeSelf,Is.False); Assert.That(view.Artwork.Voice.isPlaying,Is.False);
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin)); Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin));
        }

        [UnityTest]
        public IEnumerator RootAegisCanBreakFromShieldHpBeforeItsThreeHitCap()
        {
            yield return OpenAuthoredSkillBattle("barkskip","grass-root-aegis",10,0,false,null,"wild-ruins");
            var screen=CurrentBattleScreen(); var battle=screen.State; var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-root-aegis");
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return WaitForBattleAction();
            int initial=battle.StatusAfterPlayerAction(false).Shield, absorbed=battle.LastEnemyShieldAbsorbed, hits=1;
            Debug.Log("ROOT_EARLY_QA: initial shield="+initial+", first absorbed="+absorbed+", remaining="+battle.PlayerShield);
            if(battle.PlayerShield>0)
            {
                screen.Fight(); yield return WaitForBattleAction();
                absorbed+=battle.LastEnemyShieldAbsorbed; hits++;
            }
            Assert.That(absorbed,Is.EqualTo(initial),"All shield HP must be consumed in fewer than three hits.");
            Assert.That(hits,Is.LessThan(3)); Assert.That(battle.PlayerShield,Is.Zero); Assert.That(battle.PlayerShieldHits,Is.Zero);
            Assert.That(statuses.Find(false,StatusKind.None),Is.Null);
            yield return new WaitForSecondsRealtime(.8f);
            var arena=NativeField<RectTransform>(SceneComponent<BattleCinematicPlayer>(),"_arena");
            var roots=arena.GetComponentsInChildren<SkillStatusPresentation>(true).Where(v=>v.SourceSkillId=="grass-root-aegis").ToArray();
            Assert.That(roots,Is.Not.Empty);
            Assert.That(roots.All(v=>!v.gameObject.activeSelf && !v.Artwork.Voice.isPlaying),Is.True);
        }
    }
}
