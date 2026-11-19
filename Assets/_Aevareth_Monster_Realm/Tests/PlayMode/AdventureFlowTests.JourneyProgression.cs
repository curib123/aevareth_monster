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
            var slots = session.Progress.GetEquippedSkills(monster).Select(move => move?.Id).ToArray();
            int earned = session.EarnedCatchUpLevel;
            Assert.That(earned, Is.GreaterThanOrEqualTo(10), "The completed guardian must earn rest growth across the level 10 form.");
            // Every move unlocked between level 9 and the earned level fills a vacant slot in unlock order.
            var unlocks = SkillLearning.Progression(monster)
                .Where(move => SkillLearning.UnlockLevel(monster, move) > 9 && SkillLearning.UnlockLevel(monster, move) <= earned)
                .OrderBy(move => SkillLearning.UnlockLevel(monster, move)).ToArray();
            Assert.That(unlocks, Is.Not.Empty);
            Assert.That(unlocks.Length, Is.LessThanOrEqualTo(slots.Count(id => id == null)),
                "This fixture covers vacant-slot unlocks; full-loadout choices have their own tests.");
            foreach (var move in unlocks) slots[System.Array.IndexOf(slots, null)] = move.Id;
            Assert.That(session.TryRecoverCompanions(monster.Id, home.MonsterCatalog), Is.True, session.LastError);

            var controller = SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(() => controller.Phase == ProgressionPhase.Evolution, "Rest must play the earned evolution.");
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(9)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.EvolutionComplete, "The cinematic must reveal the produced form.");
            int evolvedAt = Enumerable.Range(10, earned - 9)
                .First(level => monster.GetEvolutionStage(level) > monster.GetEvolutionStage(level - 1));
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(evolvedAt)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.SkillUnlocked, "Home must show the unlock earned through rest.");
            Assert.That(controller.IsModalVisible && home.IsCollectionOpen, Is.True);
            Assert.That(FindObject("Progression Skill Card").activeInHierarchy, Is.True);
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
