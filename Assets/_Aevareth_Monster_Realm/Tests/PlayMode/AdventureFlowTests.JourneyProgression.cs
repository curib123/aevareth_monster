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
        public IEnumerator HomeRestPreservesExperienceAndFoodPresentsSkillAndEvolutionOnce()
        {
            int milestone = GameBalance.Current.EvolutionTwo;
            int experience = MonsterGrowth.ExperienceForLevel(milestone) - 1;
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"completedNodes\":[\"verdant-reach/guardian\"]," +
                "\"inventory\":[{\"itemId\":\"" + ItemIds.GrowthBerry + "\",\"count\":1}]," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + experience + "}]}");
            yield return LoadScene(HomePath);

            var home = SceneComponent<HomeScreen>();
            var session = AppRoot.Instance.World;
            var monster = home.MonsterCatalog.Single(candidate => candidate.Id == "flampio");
            var slots = session.Progress.GetEquippedSkills(monster).Select(move => move?.Id).ToArray();
            Assert.That(session.TryRecoverCompanions(monster.Id, home.MonsterCatalog), Is.True, session.LastError);
            Assert.That(session.Progress.GetMonsterExperience(monster.Id), Is.EqualTo(experience));
            Assert.That(session.HasPendingProgression, Is.False);
            var commerce = CommerceCatalog.Load();
            int earned = MonsterGrowth.LevelFromExperience(experience +
                session.GetMonsterItemExperience(commerce.FindItem(ItemIds.GrowthBerry), monster));
            Assert.That(earned, Is.EqualTo(milestone));
            var unlocks = SkillLearning.Progression(monster)
                .Where(move => SkillLearning.UnlockLevel(monster, move) >= milestone && SkillLearning.UnlockLevel(monster, move) <= earned)
                .OrderBy(move => SkillLearning.UnlockLevel(monster, move)).ToArray();
            Assert.That(unlocks, Is.Not.Empty);
            Assert.That(unlocks.Length, Is.LessThanOrEqualTo(slots.Count(id => id == null)),
                "This fixture covers vacant-slot unlocks; full-loadout choices have their own tests.");
            foreach (var move in unlocks) slots[System.Array.IndexOf(slots, null)] = move.Id;
            Assert.That(session.TryUseMonsterItem(commerce, ItemIds.GrowthBerry, monster.Id,
                monster.Id, home.MonsterCatalog, "progression-berry"), Is.True, session.LastError);

            var controller = SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(() => controller.Phase == ProgressionPhase.Evolution, "Food must play the earned evolution.");
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(milestone - 1)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.EvolutionComplete, "The cinematic must reveal the produced form.");
            int evolvedAt = Enumerable.Range(milestone, earned - milestone + 1)
                .First(level => monster.GetEvolutionStage(level) > monster.GetEvolutionStage(level - 1));
            Assert.That(controller.DisplayedPortrait, Is.SameAs(monster.GetFrontForLevel(evolvedAt)));
            yield return WaitFor(() => controller.Phase == ProgressionPhase.SkillUnlocked, "Home must show the unlock earned through food.");
            Assert.That(controller.IsModalVisible && home.IsCollectionOpen, Is.True);
            Assert.That(FindObject("Progression Skill Card").activeInHierarchy, Is.True);
            Assert.That(session.Progress.GetEquippedSkills(monster).Select(move => move?.Id), Is.EqualTo(slots));
            for (int i = 0; i < unlocks.Length; i++)
            {
                yield return WaitFor(() => controller.IsAwaitingSkillContinue, "Each unlock card settles and waits for Continue.");
                Assert.That(FindButton("Progression Skill Continue").interactable, Is.True);
                yield return Click(FindButton("Progression Skill Continue"));
            }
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
