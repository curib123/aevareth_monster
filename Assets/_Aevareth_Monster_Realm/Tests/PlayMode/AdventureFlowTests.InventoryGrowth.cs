using System.Collections;
using System.IO;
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
        [UnityTest, NUnit.Framework.Timeout(300000)]
        public IEnumerator InventoryRecoveryItemsShowMonsterArtworkAndUseTheExistingTransactions()
        {
            SeedHomeTutorial(HomeTutorialStatus.Completed);
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"inventory\":[{\"itemId\":\"vital-draught\",\"count\":1},{\"itemId\":\"revival-potion\",\"count\":1}," +
                "{\"itemId\":\"field-recovery-kit\",\"count\":1}]," +
                "\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":0},{\"monsterId\":\"aquafin\",\"hp\":1}]}");
            yield return LoadScene(HomePath);
            var home = SceneComponent<HomeScreen>(); var host = SceneComponent<CommerceHost>(); var world = AppRoot.Instance.World;
            host.OpenInventory(); yield return null;
            foreach (var pair in new[] { (item: "vital-draught", id: "aquafin"), (item: "revival-potion", id: "leafkit"),
                (item: ItemIds.FieldRecoveryKit, id: "aquafin") })
            {
                yield return Click(ActiveCommerceButton("CommerceItem_" + pair.item));
                if (pair.item == ItemIds.FieldRecoveryKit)
                    yield return CaptureHome("Logs/GodMonQuality/RecoveryKit", "field-recovery-kit-detail");
                yield return Click(ActiveCommerceButton("Choose Item Target"));
                var row = FindButton("Inventory Item Target " + pair.id, false);
                var monster = System.Array.Find(home.MonsterCatalog, item => item.Id == pair.id);
                var image = row.transform.Find("Target Artwork").GetComponent<Image>();
                Assert.That(image.enabled, Is.True);
                Assert.That(image.sprite, Is.SameAs(monster.GetFrontForStage(world.Progress.GetMonsterStage(monster))));
                int hp = world.Progress.GetMonsterHp(monster);
                yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", pair.item + "-targets");
                yield return Click(row); yield return Click(ActiveCommerceButton("Confirm Companion Item Use"));
                Assert.That(world.Progress.GetMonsterHp(monster), Is.GreaterThan(hp));
                Assert.That(world.Progress.GetItemCount(pair.item), Is.Zero);
                yield return WaitFor(() => host.InventoryView.ActiveModal == null, "The saved item use dismisses its sheet.");
            }
        }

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
            Assert.That(capped.GetComponentInChildren<Text>().text, Does.Contain("level 100"));
            foreach (string id in new[] { recipient, "aquafin" })
            {
                var target = FindButton("Inventory Item Target " + id, false);
                var definition = System.Array.Find(SceneComponent<HomeScreen>().MonsterCatalog, item => item.Id == id);
                int stage = session.Progress.GetMonsterStage(definition);
                var artwork = target.transform.Find("Target Artwork").GetComponent<Image>();
                Assert.That(artwork.enabled, Is.True);
                Assert.That(artwork.sprite, Is.SameAs(definition.GetFrontForStage(stage)));
                Assert.That(target.GetComponentInChildren<Text>().text, Does.Contain("Stage " + stage).And.Contain("HP ").And.Contain("Skills "));
            }
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "growth-item-monster-artwork");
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
