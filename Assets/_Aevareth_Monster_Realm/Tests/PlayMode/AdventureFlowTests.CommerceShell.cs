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
        public IEnumerator SharedMonsterTabsAllocateAndEquipTheSelectedCompanion()
        {
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(45) + "}],\"inventory\":[{\"itemId\":\"" + ItemIds.LearnSkillItem + "\",\"count\":1}]}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("Companion Nameplate"));
            var view=SceneComponent<MonsterCodexView>();var session=AppRoot.Instance.World;
            var monster=UnityEngine.Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(m=>m.Id=="flampio");
            int points=session.Progress.GetFreeStatPoints(monster);Assert.That(points,Is.GreaterThan(0));
            yield return Click(FindButton("Monster Growth Tab"));
            yield return Click(FindButton("Monster Allocate Offence"));
            Assert.That(session.Progress.GetFreeStatPoints(monster),Is.EqualTo(points-1));
            Assert.That(new WorldSession(WorldPath).Progress.GetAllocation(monster.Id).Offence,Is.EqualTo(1));
            yield return Click(FindButton("Monster Skills Tab"));
            var known=session.Progress.GetKnownSkillIds(monster);
            var equipped=session.Progress.GetEquippedSkills(monster);
            var skill=SkillLearning.Progression(monster).Where(s=>known.Contains(s.Id)&&!equipped.Any(item=>item!=null&&item.Id==s.Id))
                .OrderBy(s=>s.Type==SkillType.Attack?0:1).First();
            var move=view.GetComponentsInChildren<SkillCardPanel>().Single(panel=>panel.name.StartsWith("CodexSkill_")&&panel.Skill?.Id==skill.Id).GetComponent<Button>();
            var roleIcon=move.GetComponentInChildren<SkillRoleIcon>(true);
            Assert.That(roleIcon,Is.Not.Null);Assert.That(roleIcon.isActiveAndEnabled,Is.True);
            Assert.That(roleIcon.Role,Is.EqualTo(skill.Role));
            // The icon carries an attack's Ranged or Direct role; Buff, Shield and Debuff moves name their type, which matches their role.
            if(skill.Type==SkillType.Attack)
                Assert.That(move.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role").text,Does.Not.Contain(skill.Role.ToString()));
            string before = File.ReadAllText(WorldPath);
            yield return ClickCodexSkillAndSlot(skill.Id, 1);
            Assert.That(session.Progress.GetKnownSkillIds(monster),Does.Contain(skill.Id));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(before));
            yield return ConfirmCodexSkill();
            var slot=FindButton("Codex Equipped Slot 1", false);
            Assert.That(new WorldSession(WorldPath).Progress.GetEquippedSkills(monster)[0].Id,Is.EqualTo(skill.Id));
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
            var slotRole=slot.GetComponentInChildren<SkillRoleIcon>(true);
            Assert.That(slotRole,Is.Not.Null);Assert.That(slotRole.isActiveAndEnabled,Is.True);
            Assert.That(slotRole.Role,Is.EqualTo(skill.Role));
            if(skill.Type==SkillType.Attack)
                Assert.That(slot.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role").text,Does.Not.Contain(skill.Role.ToString()));
            Assert.That(SceneComponent<MonsterCodexView>(),Is.SameAs(view));
        }

        [UnityTest, NUnit.Framework.Timeout(600000)]
        public IEnumerator WorldMapCodexUsesTheSameAuthoredTabsAndReturnsToAtlas()
        {
            yield return LoadScene(HomePath);yield return Click(FindButton("AdventureDockButton"));yield return WaitForScene(MapPath);
            var map=CurrentMapScreen();Assert.That(map.IsWorldSelectionOpen,Is.True);
            map.OpenCodex();yield return null;var view=SceneComponent<MonsterCodexView>();
            yield return RevealCodexEntry("flampio");yield return Click(FindButton("CodexEntry_flampio"));
            var detail=view.DetailRoot;yield return Click(FindButton("Monster Growth Tab"));
            Assert.That(view.IsDetailOpen,Is.True);Assert.That(view.DetailRoot,Is.SameAs(detail));
            Assert.That(FindButton("Monster Allocate Offence",false).gameObject.activeInHierarchy,Is.True);
            view.Close();yield return null;Assert.That(map.IsWorldSelectionOpen,Is.True);
        }
        [UnityTest, NUnit.Framework.Timeout(600000)]
        public IEnumerator DisablingWorldMapClosesNestedMonsterViewAndAllowsReopen()
        {
            yield return LoadScene(MapPath);
            var map = CurrentMapScreen();
            Assert.That(map.IsWorldSelectionOpen, Is.True);
            map.OpenCompanions();
            yield return null;
            var collection = SceneComponent<CompanionCollectionView>();
            Assert.That(collection.IsOpen, Is.True);
            Assert.That(collection.TryOpenDetails("flampio"), Is.True);
            yield return null;
            var codex = SceneComponent<MonsterCodexView>();
            Assert.That(codex.IsDetailOpen, Is.True);
            Assert.That(collection.IsOpen, Is.True);

            map.enabled = false;
            yield return null;
            Assert.That(collection.IsOpen, Is.False, "Disabling the owner closes the underlying collection.");
            Assert.That(codex.IsOpen, Is.False, "The shared monster view must not remain orphaned on the canvas.");
            map.enabled = true;
            yield return null;
            Assert.That(map.IsModalOpen, Is.False);
            map.OpenCompanions();
            yield return null;
            Assert.That(collection.IsOpen, Is.True, "The collection can reopen after its owner is re-enabled.");
            Assert.That(collection.TryOpenDetails("flampio"), Is.True);
            yield return null;
            Assert.That(codex.IsDetailOpen, Is.True);
            codex.Close();
            yield return null;
            Assert.That(collection.IsOpen, Is.True, "Normal detail close still returns to the collection.");
            collection.Close();
        }

        [UnityTest]
        public IEnumerator HomeMonsterDetailsUsesTheSameCodexViewAndKeepsLockedFormsBlack()
        {
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();string saved=System.IO.File.ReadAllText(WorldPath);
            home.OpenActiveMonsterDetails();yield return null;
            var codex=SceneComponent<MonsterCodexView>();
            Assert.That(codex.IsDetailOpen,Is.True);Assert.That(home.CollectionView.TrainingView,Is.Null);
            codex.SelectForm(1);yield return null;
            Assert.That(codex.GetComponentsInChildren<UnityEngine.UI.Image>().Single(image=>image.name=="CodexMonsterArt").color,Is.EqualTo(UnityEngine.Color.black));
            Assert.That(codex.GetComponentsInChildren<Button>().Any(button=>button.name=="CodexBackArtButton"),Is.False);
            codex.Close();yield return null;
            Assert.That(home.IsCollectionOpen,Is.False);Assert.That(System.IO.File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator HomeAndCodexTapsReuseOneMonsterDetailAndReturnToTheirOwnScreen()
        {
            yield return LoadScene(HomePath);
            var view=SceneComponent<MonsterCodexView>();
            string world=System.IO.File.ReadAllText(WorldPath),profile=System.IO.File.ReadAllText(ProfilePath);
            var homeTap=CurrentVisibleUi<Button>("Companion Nameplate");
            yield return Click(homeTap);
            Assert.That(view.IsDetailOpen,Is.True);
            string name=FindText("CodexDetailTitle").text;
            var portrait=FindComponent<UnityEngine.UI.Image>("CodexMonsterArt").sprite;
            var detail=view.DetailRoot;
            var backToggle=view.GetComponentsInChildren<Button>(true).Single(button=>button.name=="CodexBackArtButton");
            Assert.That(backToggle.gameObject.activeInHierarchy,Is.False,"Shared canonical details hide the back-art toggle.");
            Assert.That(FindComponent<UnityEngine.UI.Image>("CodexMonsterArt").sprite,Is.SameAs(portrait));
            yield return Click(FindButton("CodexDetailBack"));
            yield return WaitFor(() => !view.IsOpen, "The direct Home detail must close before opening the Codex.");
            Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject,Is.SameAs(homeTap.gameObject));
            yield return Click(FindButton("MonsterCodexButton"));
            yield return RevealCodexEntry("flampio");
            yield return Click(FindButton("CodexEntry_flampio"));
            Assert.That(SceneComponent<MonsterCodexView>(),Is.SameAs(view));
            Assert.That(view.DetailRoot,Is.SameAs(detail));
            Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo(name));
            Assert.That(FindComponent<UnityEngine.UI.Image>("CodexMonsterArt").sprite,Is.SameAs(portrait));
            yield return Click(FindButton("CodexDetailBack"));
            Assert.That(view.IsOpen,Is.True);Assert.That(view.IsDetailOpen,Is.False);
            Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("CodexEntry_flampio").gameObject));
            view.Close();
            Assert.That(System.IO.File.ReadAllText(WorldPath),Is.EqualTo(world));
            Assert.That(System.IO.File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator HomeHasNoManualRestControls()
        {
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();var realm=SceneComponent<RealmAdventureHost>();
            Assert.That(home.GetComponentsInChildren<Button>().Any(button=>button.name=="Realm Rest Button"),Is.False);
            realm.OpenRest();Assert.That(realm.IsOpen,Is.False);
        }

        [UnityTest]
        public IEnumerator HomeContinueResumesTheSavedField()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();
            var map=UnityEngine.Resources.FindObjectsOfTypeAll<Aevareth.Adventure.MapDefinition>().First(m=>m.Id=="verdant-reach");
            var world=Aevareth.Core.AppRoot.Instance.World;world.SelectMap(map);Assert.That(world.LastError,Is.Empty);
            string node=world.GetCurrentNode(map).Id;home.Explore();
            yield return WaitForScene(MapPath);yield return null;
            Assert.That(CurrentMapScreen().IsPlatformerOpen,Is.True);Assert.That(CurrentMapScreen().IsWorldSelectionOpen,Is.False);
            Assert.That(world.GetCurrentNode(map).Id,Is.EqualTo(node));
        }

        [UnityTest]
        public IEnumerator SavedCommerceShellSurvivesReopenAndHostEnableCycles()
        {
            yield return LoadScene(HomePath);
            var host = SceneComponent<CommerceHost>();
            var shell = host.transform.Find("Commerce Overlay");
            Assert.That(shell, Is.Not.Null);
            Assert.That(shell.gameObject.activeSelf, Is.False);
            var controls = shell.GetComponentsInChildren<Button>(true);
            var preferences = shell.GetComponentsInChildren<Slider>(true);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                host.OpenInventory(); yield return null;
                Assert.That(host.IsOpen, Is.True);
                foreach (var control in controls)
                    Assert.That(shell.GetComponentsInChildren<Button>(true), Does.Contain(control));
                host.Close(); host.enabled = false; yield return null; host.enabled = true;
                Assert.That(host.IsOpen, Is.False);
            }
            host.OpenInventory(); yield return null;
            yield return Click(ActiveCommerceButton("Commerce Gear"));
            Assert.That(host.IsOpen, Is.True);
            Assert.That(host.GetComponentsInChildren<Text>().Single(text=>text.name=="Settings Title").text, Is.EqualTo("Settings"));
            Assert.That(shell.GetComponentsInChildren<Slider>(true), Is.EqualTo(preferences));
            yield return Click(ActiveCommerceButton("How to Play"));
            Assert.That(host.GetComponentsInChildren<Text>().Single(text=>text.name=="Settings Title").text, Is.EqualTo("How to Play"));
            yield return Click(ActiveCommerceButton("Back to Settings"));
            Assert.That(shell.GetComponentsInChildren<Slider>(true), Is.EqualTo(preferences));
            yield return Click(ActiveCommerceButton("Close Settings"));
            Assert.That(host.IsOpen, Is.False);
            Assert.That(host.transform.Cast<UnityEngine.Transform>().Count(child => child.name == "Commerce Overlay"), Is.EqualTo(1));
        }
    }
}
