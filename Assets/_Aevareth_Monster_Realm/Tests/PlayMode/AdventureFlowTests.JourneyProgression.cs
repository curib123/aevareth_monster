using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator HomeRestAutomaticallyPresentsAnEarnedSkillAndEvolutionOnce()
        {
            int experience = MonsterGrowth.ExperienceForLevel(10) - 1;
            File.WriteAllText(WorldPath, "{\"version\":15,\"completedNodes\":[\"verdant-reach/guardian\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + experience + "}]}");
            yield return LoadScene(HomePath);

            var home = SceneComponent<HomeScreen>();
            var session = AppRoot.Instance.World;
            var monster = home.MonsterCatalog.Single(candidate => candidate.Id == "flampio");
            var skill = SkillLearning.Progression(monster).Single(move => SkillLearning.UnlockLevel(monster, move) == 10);
            var slots = session.Progress.GetEquippedSkills(monster).Select(move => move?.Id).ToArray();
            int emptySlot = System.Array.IndexOf(slots, null);
            Assert.That(emptySlot, Is.GreaterThanOrEqualTo(0));
            Assert.That(session.EarnedCatchUpLevel, Is.InRange(10, 14));
            Assert.That(session.TryRecoverCompanions(monster.Id, home.MonsterCatalog), Is.True, session.LastError);

            var controller = SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(() => controller.Phase == ProgressionPhase.Evolution, "Rest must play the earned evolution.");
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(9)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.EvolutionComplete, "The cinematic must reveal the produced form.");
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(session.EarnedCatchUpLevel)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.SkillUnlocked, "Home must show the unlock earned through rest.");
            Assert.That(controller.IsModalVisible && home.IsCollectionOpen, Is.True);
            Assert.That(FindObject("Progression Skill Card").activeInHierarchy, Is.True);
            slots[emptySlot] = skill.Id;
            Assert.That(session.Progress.GetEquippedSkills(monster).Select(move => move?.Id), Is.EqualTo(slots));
            yield return WaitFor(() => !controller.gameObject.activeSelf, "Home controls must return after the cinematic.");
            Assert.That(home.IsCollectionOpen, Is.False);
            Assert.That(new WorldSession(WorldPath).HasPendingProgression, Is.False);

            string committed = File.ReadAllText(WorldPath);
            yield return LoadScene(HomePath);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(SceneComponent<ProgressionSequenceController>().IsPlaying, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(committed));
        }
    }
}
