using System;
using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator LightningDashCancelsThenCommitsAtContactAndRestoresProductionBattle()
        {
            yield return OpenAuthoredSkillBattle("sparkit", "electric-lightning-dash", 85,
                encounterNodeId: "gameplay-wild-001", encounterWorldId: "dawnspire-sanctuary");
            var screen = CurrentBattleScreen(); var battle = screen.State;
            int slot = Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="electric-lightning-dash");
            var player = SceneComponent<BattleCinematicPlayer>();
            float contact = player.Catalog.Find("electric-lightning-dash").ContactTime;
            var arena = NativeField<RectTransform>(player,"_arena");
            var caster = FindImage("Player Back Art").rectTransform;
            var target = FindImage("Enemy Front Art").rectTransform;
            Vector2 origin = caster.anchoredPosition, targetOrigin = target.anchoredPosition, cameraOrigin = arena.anchoredPosition;
            Vector3 cameraScale = arena.localScale;
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot), hp = battle.EnemyHp;
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(player.IsPlaying,Is.True);
            Assert.That(battle.TurnNumber,Is.EqualTo(turn)); Assert.That(battle.GetSkillUses(slot),Is.EqualTo(uses));
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin));
            Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin));
            Assert.That(player.IsPlaying,Is.False);

            yield return Click(FindButton("BattleMoveButton"+slot));
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            string[] phases={"charge","dash","strike","impact","return"};
            float[] marks={.13f,.32f,.47f,.60f,.86f}; bool[] seen=new bool[5];
            bool advanced=false; int commits=0, previous=turn;
            double deadline=Time.realtimeSinceStartupAsDouble+10;
            while(player.IsPlaying && Time.realtimeSinceStartupAsDouble<deadline)
            {
                float t=player.NormalizedTime;
                // The same presentation clock restarts for the opponent's reply after
                // this turn commits; only the player's uncommitted cast still owns hp/uses.
                if(battle.TurnNumber==turn && t<contact) { Assert.That(battle.EnemyHp,Is.EqualTo(hp)); Assert.That(battle.GetSkillUses(slot),Is.EqualTo(uses)); }
                if(battle.TurnNumber!=previous) { commits++; previous=battle.TurnNumber; }
                advanced |= caster.anchoredPosition.x>origin.x+40;
                for(int i=0;i<5;i++) if(!seen[i] && t>=marks[i])
                {
                    seen[i]=true;
                    if(!string.IsNullOrEmpty(directory)) CaptureSkillFrame(player,directory,"lightning-dash",phases[i]);
                }
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(commits,Is.EqualTo(1)); Assert.That(advanced,Is.True,"Caster advances for the direct strike.");
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(uses-1)); Assert.That(battle.LastPlayerDamage,Is.GreaterThan(0));
            Assert.That(seen.All(x=>x),Is.True);
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin)); Assert.That(target.anchoredPosition,Is.EqualTo(targetOrigin));
            Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin)); Assert.That(arena.localScale,Is.EqualTo(cameraScale));
            foreach(var track in arena.GetComponentsInChildren<SkillAuthoredSequence>(true).SelectMany(s=>s.Particles))
                Assert.That(track.System.particleCount,Is.Zero);

            Assert.That(battle.IsOver,Is.False,"The fixture survives one direct hit for consecutive-cast coverage.");
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return WaitForBattleAction();
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(uses-2));
            Assert.That(battle.TurnNumber,Is.EqualTo(turn+2));
            for (int hit = 2; hit < uses && !battle.IsOver; hit++)
            {
                yield return Click(FindButton("BattleMoveButton"+slot));
                yield return WaitForBattleAction();
                Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - hit - 1));
            }
            Assert.That(battle.Victory, Is.True, "Only the legally equipped dash may complete this encounter.");
            Assert.That(player.IsPlaying,Is.False);
            Assert.That(caster.anchoredPosition,Is.EqualTo(origin));
            Assert.That(arena.anchoredPosition,Is.EqualTo(cameraOrigin));
            Assert.That(arena.localScale,Is.EqualTo(cameraScale));
        }
    }
}
