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
        public IEnumerator GroveFocusFollowsItsMonsterAcrossSwitchesAndSupportsReducedMotion()
        {
            yield return OpenAuthoredSkillBattle("mosshellet","grass-grove-focus",15,0,true);
            var screen=CurrentBattleScreen(); var battle=screen.State;
            var statuses=screen.GetComponent<SkillStatusController>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-grove-focus");
            yield return Click(FindButton("BattleMoveButton"+slot)); yield return WaitForBattleAction();
            var original=statuses.Find(false,StatusKind.Empower);
            Assert.That(original.Artwork,Is.Not.Null);
            yield return Click(FindButton("BattleSwitchButton")); yield return Click(FindButton("Party Slot 2"));
            yield return WaitForBattleAction();
            Assert.That(statuses.Find(false,StatusKind.Empower),Is.Null);
            Assert.That(original.gameObject.activeSelf,Is.False,"Do not attach the previous monster's aura to its replacement.");
            yield return Click(FindButton("BattleSwitchButton")); yield return Click(FindButton("Party Slot 1"));
            yield return WaitForBattleAction();
            var restored=statuses.Find(false,StatusKind.Empower);
            Assert.That(restored,Is.SameAs(original)); Assert.That(restored.SourceSkillId,Is.EqualTo("grass-grove-focus"));
            Assert.That(restored.RemainingHits,Is.EqualTo(3));
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(9));
            SceneComponent<BattleCinematicPlayer>().ReducedMotion=true;
            yield return null; yield return null;
            var image=restored.Artwork.Loops[0].Image;
            Vector2 position=image.rectTransform.anchoredPosition; var sprite=image.sprite;
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(image.rectTransform.anchoredPosition,Is.EqualTo(position)); Assert.That(image.sprite,Is.SameAs(sprite));
            Assert.That(image.enabled,Is.True,"Reduced motion preserves the active-effect indicator.");
            var cinematic=SceneComponent<BattleCinematicPlayer>(); bool wasMuted=cinematic.Muted;
            try
            {
                cinematic.Muted=true; restored.ReactToHit();
                Assert.That(restored.Artwork.Voice.isPlaying,Is.False,"Persistent hit cues respect the battle mute control.");
            }
            finally { cinematic.Muted=wasMuted; }
            yield return ConfirmBattleRetreat(); yield return WaitForBattleAction();
            Assert.That(statuses.ActiveCount,Is.Zero); Assert.That(restored.Artwork.Voice.isPlaying,Is.False);
        }

        [UnityTest]
        public IEnumerator GroveFocusLastUsePersistsAnimatesAndExpiresOnThreeRealOutgoingHits()
        {
            yield return OpenAuthoredSkillBattle("mosshellet","grass-grove-focus",15,9);
            var screen=CurrentBattleScreen(); var battle=screen.State;
            var statuses=screen.GetComponent<SkillStatusController>();
            var cinematic=SceneComponent<BattleCinematicPlayer>();
            int slot=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="grass-grove-focus");
            int hp=battle.EnemyHp,turn=battle.TurnNumber;
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(1));
            yield return Click(FindButton("BattleMoveButton"+slot));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(battle.GetStatusHits(false,StatusKind.Empower),Is.Zero);
            Assert.That(statuses.Find(false,StatusKind.Empower),Is.Null);
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(battle.GetSkillUses(slot),Is.EqualTo(1)); Assert.That(battle.TurnNumber,Is.EqualTo(turn));

            string directory=Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            yield return Click(FindButton("BattleMoveButton"+slot));
            foreach(var phase in new[]{("canopy",.42f),("descent",.63f),("activation",.78f)})
            {
                yield return WaitFor(()=>cinematic.NormalizedTime>=phase.Item2,"Grove Focus must reach "+phase.Item1);
                if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"grove-focus",phase.Item1);
            }
            Assert.That(statuses.Find(false,StatusKind.Empower),Is.Not.Null,"The confirmed activation reveals its loop at the marker.");
            yield return WaitForBattleAction();
            Assert.That(battle.EnemyHp,Is.EqualTo(hp),"A self buff must not damage the opponent.");
            Assert.That(battle.GetSkillUses(slot),Is.Zero);
            Assert.That(battle.GetStatusHits(false,StatusKind.Empower),Is.EqualTo(3));
            var view=statuses.Find(false,StatusKind.Empower); var art=view.Artwork;
            Assert.That(art,Is.Not.Null);
            yield return null;
            Assert.That(art.Loops.Count(t=>t.MinimumHits>0 && t.Image.enabled),Is.EqualTo(3));
            Vector2 first=art.Loops[0].Image.rectTransform.anchoredPosition;
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(art.Loops[0].Image.rectTransform.anchoredPosition,Is.Not.EqualTo(first));
            Assert.That(battle.GetStatusHits(false,StatusKind.Empower),Is.EqualTo(3));
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"grove-focus","persistent-three");
            string saved=File.ReadAllText(WorldPath);
            screen.enabled=false; yield return null;
            Assert.That(statuses.ActiveCount,Is.Zero); Assert.That(art.Voice.isPlaying,Is.False);
            screen.enabled=true; yield return null;
            Assert.That(statuses.Find(false,StatusKind.Empower),Is.SameAs(view));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));

            // A non-attacking skill and elapsed idle time cannot consume an outgoing-hit buff.
            int support=Enumerable.Range(0,battle.Skills.Count).Single(i=>battle.Skills[i].Id=="water-purifying-tide");
            yield return Click(FindButton("BattleMoveButton"+support)); yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(false,StatusKind.Empower),Is.EqualTo(3));
            for(int remaining=2;remaining>=0;remaining--)
            {
                screen.Fight();
                yield return WaitFor(()=>art.Reaction.enabled,"A confirmed outgoing hit must trigger the leaf comet.");
                if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"grove-focus","hit-"+(3-remaining));
                yield return WaitForBattleAction();
                Assert.That(battle.IsOver,Is.False,"Observe genuine counter expiry before battle completion.");
                Assert.That(battle.GetStatusHits(false,StatusKind.Empower),Is.EqualTo(remaining));
                Assert.That(battle.GetSkillUses(slot),Is.Zero);
                if(remaining>0)
                {
                    Assert.That(view.RemainingHits,Is.EqualTo(remaining));
                    yield return new WaitForSecondsRealtime(.65f);
                    Assert.That(art.Loops.Count(t=>t.MinimumHits>0 && t.Image.enabled),Is.EqualTo(remaining));
                }
            }
            Assert.That(statuses.Find(false,StatusKind.Empower),Is.Null);
            Assert.That(art.IsExiting,Is.True);
            if(!string.IsNullOrEmpty(directory))CaptureSkillFrame(cinematic,directory,"grove-focus","final-pollen");
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.gameObject.activeSelf,Is.False); Assert.That(art.Voice.isPlaying,Is.False);
            Assert.That(statuses.PooledCount,Is.LessThanOrEqualTo(14));
        }
    }
}
