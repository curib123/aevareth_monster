using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, NUnit.Framework.Timeout(600000)]
        public IEnumerator HomeInventoryConfirmsCompanionItemsAndPresentsSavedGrowth()
        {
            const string berry = "growth-berry", reset = "training-reset-seed", recipient = "flampio";
            int initialLevel = GameBalance.Current.EvolutionTwo - 1;
            int initialExperience = MonsterGrowth.ExperienceForLevel(initialLevel + 1) - 1;
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"inventory\":[{\"itemId\":\"" + berry + "\",\"count\":2}," +
                "{\"itemId\":\"" + reset + "\",\"count\":1}],\"capturedMonsterIds\":[\"aquafin\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + initialExperience + "}," +
                "{\"monsterId\":\"aquafin\",\"experience\":" + MonsterGrowth.MaxExperience + "}]," +
                "\"statAllocations\":[{\"monsterId\":\"flampio\",\"offence\":2,\"hp\":1}]}");
            yield return LoadScene(HomePath);
            var host = SceneComponent<CommerceHost>();
            var session = AppRoot.Instance.World;
            var monster = ActiveDefinition();
            Assert.That(monster.Id, Is.EqualTo(recipient));
            host.OpenInventory();
            yield return null;

            var resetTile = ActiveCommerceButton("CommerceItem_" + reset);
            yield return Click(resetTile);
            string before = File.ReadAllText(WorldPath);
            yield return Click(ActiveCommerceButton("Choose Item Target"));
            Assert.That(FindButton("Confirm Companion Item Use", false).interactable, Is.False);
            yield return Click(ActiveCommerceButton("Inventory Item Target " + recipient));
            Assert.That(FindText("Inventory Companion Item Summary").text, Does.Contain("3 stat points returned"));
            yield return Click(ActiveCommerceButton("Back from Companion Item"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(before), "Choosing a target and canceling must not spend the seed.");
            Assert.That(host.InventoryView.ActiveModal, Is.Not.Null, "Back returns to the item detail.");
            int beforePoints = session.Progress.GetFreeStatPoints(monster);
            yield return Click(ActiveCommerceButton("Choose Item Target"));
            yield return Click(ActiveCommerceButton("Inventory Item Target " + recipient));
            yield return Click(ActiveCommerceButton("Confirm Companion Item Use"));
            Assert.That(host.IsOpen, Is.True);
            Assert.That(session.Progress.GetFreeStatPoints(monster), Is.EqualTo(beforePoints + 3));
            Assert.That(session.Progress.GetItemCount(reset), Is.Zero);

            yield return WaitFor(() => host.InventoryView.ActiveModal == null, "The consumed seed's sheet dismisses.");
            yield return Click(ActiveCommerceButton("CommerceItem_" + berry));
            yield return Click(ActiveCommerceButton("Choose Item Target"));
            var capped = FindButton("Inventory Item Target aquafin", false);
            Assert.That(capped.interactable, Is.False);
            Assert.That(capped.GetComponentsInChildren<Text>().Any(text => text.text.Contains("level 100")), Is.True);
            var form = FindButton("Inventory Item Target " + recipient, false).transform.Find("Target Artwork").GetComponent<Image>();
            Assert.That(form.sprite, Is.SameAs(monster.GetFrontForStage(session.Progress.GetMonsterStage(monster))), "The row shows the companion's current form.");
            int gain = session.GetMonsterItemExperience(CommerceCatalog.Load().FindItem(berry), monster);
            Assert.That(gain, Is.Positive);
            yield return Click(ActiveCommerceButton("Inventory Item Target " + recipient));
            int resultLevel = MonsterGrowth.LevelFromExperience(initialExperience + gain);
            Assert.That(FindText("Inventory Companion Item Summary").text, Does.Contain($"+{gain} EXP · Lv. {initialLevel} → {resultLevel}"));
            Assert.That(session.Progress.GetItemCount(berry), Is.EqualTo(2));
            yield return Click(ActiveCommerceButton("Confirm Companion Item Use"));

            Assert.That(host.IsOpen, Is.False, "The inventory closes so Home can present the committed growth.");
            var reopened = new WorldSession(WorldPath);
            Assert.That(reopened.Progress.GetItemCount(berry), Is.EqualTo(1));
            Assert.That(reopened.Progress.GetMonsterExperience(recipient), Is.EqualTo(initialExperience + gain));
            Assert.That(reopened.Progress.GetMonsterLevel(recipient), Is.EqualTo(resultLevel));
            Assert.That(reopened.Progress.GetMonsterExperience("aquafin"), Is.EqualTo(MonsterGrowth.MaxExperience));
            Assert.That(reopened.HasPendingProgressionFor(recipient), Is.True, "The presentation receipt must already be in the same save as the item debit.");

            var progression = SceneComponent<ProgressionSequenceController>();
            yield return WaitFor(() => progression.Phase == ProgressionPhase.Evolution, "Home presents the form earned from inventory food.");
            yield return WaitFor(() => progression.Phase == ProgressionPhase.SkillUnlocked || !progression.IsPlaying,
                "The committed evolution must finish before its new skill opens.");
            if (progression.IsPlaying)
            {
                yield return WaitFor(() => progression.IsAwaitingSkillContinue, "The unlock card settles and waits.");
                yield return new UnityEngine.WaitForSecondsRealtime(.5f);
                Assert.That(progression.IsAwaitingSkillContinue, Is.True, "The skill card never closes on its own.");
            }
            yield return SettleProgression();
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(berry), Is.EqualTo(1));
        }
    }
}
