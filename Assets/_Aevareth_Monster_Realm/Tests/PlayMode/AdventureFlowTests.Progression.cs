using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private void SeedEvolutionBattle() => File.WriteAllText(WorldPath,
            "{\"version\":10,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":"+
            (MonsterGrowth.ExperienceForLevel(10)-1)+"}]}");

        [UnityTest]
        public IEnumerator CommittedProgressionAnimatesEvolutionAndNewSkillsWithoutChangingSavedRewards()
        {
            SeedEvolutionBattle();
            yield return OpenWildBattle(MapElement.Grass);
            WorldSession session=AppRoot.Instance.World;
            int before=session.Progress.GetMonsterExperience("flampio");
            int reward=MonsterGrowth.RewardExperience(session.Encounter.Level,false,false,session.Progress.GetMonsterLevel("flampio"));
            yield return WinCurrentBattle();
            var view=SceneComponent<ProgressionSequenceController>();
            Assert.That(session.LastBattleProgression,Has.Count.EqualTo(1));
            var record=session.LastBattleProgression[0];
            Assert.That(record.MonsterId,Is.EqualTo("flampio"));
            Assert.That(record.NewSkills.Count,Is.GreaterThan(0));
            Assert.That(record.EarnedExperience,Is.EqualTo(reward));
            Assert.That(record.AfterExperience,Is.EqualTo(before+reward));
            string saved=File.ReadAllText(WorldPath);
            Assert.That(view.Phase,Is.EqualTo(ProgressionPhase.Experience));
            var floating=FindText("ProgressionFloatingExp");
            Assert.That(floating.text,Does.Contain("+"+reward+" EXP"));
            Assert.That(floating.rectTransform.anchoredPosition.x,Is.EqualTo(754).Within(1));
            Assert.That(floating.rectTransform.anchoredPosition.y,Is.InRange(1190f,1256f));
            yield return CaptureProgression("progression-experience-native.png");
            yield return WaitFor(()=>view.Phase==ProgressionPhase.Evolution,"Produced-form evolution must follow the level/skill notices.");
            yield return new WaitForSecondsRealtime(.95f);
            yield return CaptureProgression("progression-transform-native.png");
            yield return WaitFor(()=>view.Phase==ProgressionPhase.EvolutionComplete,"Evolution must reveal the final produced sprite and offer Continue.");
            Assert.That(view.DisplayedStage,Is.EqualTo(2));
            Assert.That(FindText("ProgressionSkills").text,Does.Contain("Form bonus"));
            Assert.That(session.Progress.GetAllocation("flampio").Total,Is.Zero);
            yield return CaptureProgression("progression-evolved-native.png");
            yield return Click(FindButton("ProgressionAdvance"));
            yield return WaitFor(()=>view.Phase==ProgressionPhase.Summary,"Continue must return to the saved progression summary.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(view.DisplayedExperience,Is.EqualTo(before+reward));
            int committedExperience=session.Progress.GetMonsterExperience("flampio"),committedCoins=session.Progress.Coins;
            Assert.That(session.ResolveBattle(CurrentBattleScreen().State),Is.True,"Acknowledging an existing committed receipt is idempotent success.");
            Assert.That(session.Progress.GetMonsterExperience("flampio"),Is.EqualTo(committedExperience),"Replayed acknowledgement must not grant another EXP reward.");
            Assert.That(session.Progress.Coins,Is.EqualTo(committedCoins),"Replayed acknowledgement must not grant coins again.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterExperience("flampio"),Is.EqualTo(committedExperience));
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            Assert.That(AppRoot.Instance.World.Progress.GetMonsterExperience("flampio"),Is.EqualTo(before+reward));
        }

        [UnityTest]
        public IEnumerator DisablingTheBattleOwnerStopsProgressionAndReopensItsFinalSummary()
        {
            SeedEvolutionBattle();
            yield return OpenWildBattle(MapElement.Grass);
            yield return WinCurrentBattle();
            var view=SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(()=>view.Phase==ProgressionPhase.Evolution,"Evolution should be interruptible.");
            string saved=File.ReadAllText(WorldPath);
            BattleScreen owner=CurrentBattleScreen();owner.enabled=false;
            yield return null;
            Assert.That(view.IsPlaying,Is.False,"Disabling its owner must stop the presentation.");
            owner.enabled=true;
            yield return null;
            Assert.That(view.Phase,Is.EqualTo(ProgressionPhase.Summary));
            Assert.That(view.DisplayedStage,Is.EqualTo(2));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator SkippingCompletedEvolutionRestoresReturnFocusWithoutAnotherReward()
        {
            SeedEvolutionBattle();
            yield return OpenWildBattle(MapElement.Grass);
            yield return WinCurrentBattle();
            var view=SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(()=>view.Phase==ProgressionPhase.EvolutionComplete,"The evolved form needs a Continue action.");
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("ProgressionAdvance").gameObject));
            string saved=File.ReadAllText(WorldPath);
            view.SkipAnimation();view.SkipAnimation();
            yield return null;
            Assert.That(view.Phase,Is.EqualTo(ProgressionPhase.Summary));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleReturnButton").gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator AProgressionQueueProcessesTwoEvolutionsSequentiallyWithoutAwardingPreviewExp()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var view=SceneComponent<ProgressionSequenceController>();
            view.transform.parent.gameObject.SetActive(true);
            var first=ActiveDefinition();
            var second=Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(monster=>monster.Id=="aquafin");
            var records=new[]{MonsterProgressionRecord.Preview(first,0,MonsterGrowth.ExperienceForLevel(21)+17),MonsterProgressionRecord.Preview(second,880,1080)};
            string saved=File.ReadAllText(WorldPath);
            view.Present(records,true);
            for(int i=0;i<2;i++)
            {
                foreach (ProgressionEvolutionStep evolution in records[i].Evolutions)
                {
                    int index=i,stage=evolution.Stage;
                    yield return WaitFor(()=>view.CurrentIndex==index&&view.Phase==ProgressionPhase.EvolutionComplete&&view.DisplayedStage==stage,"Every earned produced form must evolve in participant order.");
                    Assert.That(view.ParticipantCount,Is.EqualTo(2));
                    yield return Click(FindButton("ProgressionAdvance"));
                }
            }
            yield return WaitFor(()=>view.Phase==ProgressionPhase.Summary,"The complete participant queue should finish.");
            Assert.That(view.CurrentIndex,Is.EqualTo(1));
            Assert.That(FindText("ProgressionParticipants").text,Does.Contain(first.DisplayName));
            Assert.That(FindText("ProgressionParticipants").text,Does.Contain(second.DisplayName));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved),"A presentation queue must never grant EXP.");
        }
        private static IEnumerator CaptureProgression(string name)
        {
            string directory=Environment.GetEnvironmentVariable("AEVARETH_PROGRESSION_CAPTURE_DIR");
            if(string.IsNullOrEmpty(directory)) yield break;
            Directory.CreateDirectory(directory);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));
            yield return null;
        }
    }
}
