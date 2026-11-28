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
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator MyMonstersReturnsACompanionToReservesAndReequipsIt()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\"],\"equippedMonsterIds\":[\"flampio\",\"leafkit\"]}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var view=(MonsterCodexView)CodexView();
            Assert.That(FindButton("CodexEntry_leafkit").transform.Find("Collection Card Actions").gameObject.activeSelf, Is.False);
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(ReserveIds(view),Is.EqualTo(new[]{"bramblekin"}));
            yield return Click(FindPartySlot(view,"leafkit").transform.Find("Unequip").GetComponent<Button>());
            Assert.That(view.IsDetailOpen, Is.False);
            Assert.That(ReserveIds(view),Is.EqualTo(new[]{"bramblekin","leafkit"}));
            var saved=new WorldSession(WorldPath);
            Assert.That(saved.Progress.CapturedMonsterIds,Does.Contain("leafkit"));
            Assert.That(saved.Progress.EquippedMonsterIds,Does.Not.Contain("leafkit"));
            yield return ClickVisibleCollectionAction(CollectionCardAction("leafkit","Collection Party Toggle"));
            Assert.That(FindPartySlot(view,"leafkit").name, Is.EqualTo("Party Slot 2"));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindPartySlot(view,"leafkit").gameObject));
            Assert.That(FindText("Party Capacity").text, Is.EqualTo("2 / 4"));
            Assert.That(new WorldSession(WorldPath).Progress.EquippedMonsterIds,Does.Contain("leafkit"));
            Assert.That(ReserveIds(view),Is.EqualTo(new[]{"bramblekin"}));
            yield return Click(FindButton("All Monster Codex"));
            Assert.That(FindButton("CodexEntry_leafkit").transform.Find("Collection Card Actions").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator MyMonstersProtectsTheLastSlotAndKeepsWakeSeparateFromEquip()
        {
            File.WriteAllText(WorldPath,"{\"version\":15,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"],"+
                "\"equippedMonsterIds\":[\"flampio\"],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":10},{\"monsterId\":\"aquafin\",\"hp\":0}],"+
                "\"monsterRecovery\":[{\"monsterId\":\"leafkit\",\"utcTicks\":"+System.DateTime.UtcNow.Ticks+"},{\"monsterId\":\"aquafin\",\"utcTicks\":"+System.DateTime.UtcNow.Ticks+",\"requiresFullRecovery\":true}]}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            var view=(MonsterCodexView)CodexView();
            var world=AppRoot.Instance.World;
            Assert.That(FindPartySlot(view,"flampio").transform.Find("Unequip").GetComponent<Button>().IsInteractable(), Is.False);
            Assert.That(FindButton("Party Slot 2").transform.Find("Empty Party Slot").gameObject.activeInHierarchy, Is.True);
            var asleep=view.GetComponentsInChildren<MonsterCodexCard>().Single(card=>card.name=="CodexEntry_leafkit");
            var fainted=view.GetComponentsInChildren<MonsterCodexCard>().Single(card=>card.name=="CodexEntry_aquafin");
            Assert.That(fainted.WakeButton.gameObject.activeInHierarchy,Is.False);
            Assert.That(fainted.PartyButton.IsInteractable(),Is.True);
            Assert.That(asleep.PartyButton.GetComponentInChildren<Text>().text,Is.EqualTo("Equip"));
            yield return ClickVisibleCollectionAction(asleep.WakeButton);
            Assert.That(asleep.WakeButton.gameObject.activeInHierarchy,Is.False);
            Assert.That(world.Progress.EquippedMonsterIds,Is.EqualTo(new[]{"flampio"}));
            Assert.That(world.Progress.CapturedMonsterIds,Does.Contain("leafkit"));
        }

        private static Button FindPartySlot(MonsterCodexView view, string id)
        {
            var monster=Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(entry=>entry.Id==id);
            return view.LibraryRoot.GetComponentsInChildren<Button>().SingleOrDefault(button=>button.name.StartsWith("Party Slot ") &&
                button.transform.Find("Party Name").GetComponent<Text>().text==monster.DisplayName);
        }

        private static string[] ReserveIds(MonsterCodexView view) => view.GetComponentsInChildren<MonsterCodexCard>()
            .Select(card=>card.name.Substring("CodexEntry_".Length)).ToArray();

        [UnityTest]
        public IEnumerator MyMonstersFiltersReservesAndReplacesOneFullPartySlot()
        {
            File.WriteAllText(WorldPath,"{\"version\":15,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\",\"aquafin\",\"sparkit\"],\"equippedMonsterIds\":[\"sparkit\",\"flampio\",\"leafkit\",\"bramblekin\"]}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            var view=(MonsterCodexView)CodexView();
            var world=AppRoot.Instance.World;
            string[] original={"sparkit","flampio","leafkit","bramblekin"};
            for(int i=0;i<original.Length;i++) Assert.That(FindPartySlot(view,original[i]).name,Is.EqualTo("Party Slot "+(i+1)));
            Assert.That(ReserveIds(view),Is.EqualTo(new[]{"aquafin"}));
            view.SetFilter("xyz", -1, CodexDiscovery.All);
            Assert.That(ReserveIds(view),Is.Empty);
            Assert.That(FindPartySlot(view,"leafkit").gameObject.activeInHierarchy,Is.True);
            view.SetFilter("", -1, CodexDiscovery.All);
            var lead=FindPartySlot(view,"leafkit").transform.Find("Make Lead").GetComponent<Button>();
            yield return Click(lead);
            Assert.That(world.Progress.ActiveMonsterId,Is.EqualTo("leafkit"));
            var crown=FindPartySlot(view,"leafkit").transform.Find("Make Lead");
            Assert.That(crown.Find("Lead Marker").GetComponent<Image>().color,Is.EqualTo(Color.white),"The crown marks the new lead.");
            Assert.That(crown.GetComponent<Button>().IsInteractable(),Is.False,"The lead has no further Make Lead action.");
            Assert.That(FindPartySlot(view,"flampio").transform.Find("Make Lead").GetComponent<Button>().IsInteractable(),Is.True,"The former lead is ready to lead again.");
            var equip=CollectionCardAction("aquafin","Collection Party Toggle");
            string before=File.ReadAllText(WorldPath);
            yield return ClickVisibleCollectionAction(equip);
            Assert.That(view.GetComponentsInChildren<Button>().Any(button=>button.name=="Cancel Party Replacement"),Is.True);
            yield return Click(FindButton("Replace Party Slot 3"));
            yield return Click(FindButton("Cancel Party Replacement"));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(equip.gameObject));
            yield return ClickVisibleCollectionAction(equip);
            yield return Click(FindButton("Replace Party Slot 3"));
            yield return Click(FindButton("Confirm Party Replacement"));
            Assert.That(view.GetComponentsInChildren<Button>().Any(button=>button.name=="Cancel Party Replacement"),Is.False);
            Assert.That(ReserveIds(view),Is.EqualTo(new[]{"leafkit"}));
            var saved=new WorldSession(WorldPath);
            Assert.That(saved.Progress.EquippedMonsterIds,Is.EqualTo(new[]{"sparkit","flampio","aquafin","bramblekin"}));
            Assert.That(saved.Progress.ActiveMonsterId,Is.EqualTo("sparkit"));
            Assert.That(saved.Progress.CapturedMonsterIds,Does.Contain("leafkit"));
            Assert.That(FindPartySlot(view,"aquafin").name,Is.EqualTo("Party Slot 3"));
        }

        private static Button CollectionCardAction(string id,string action)
        {
            var card=FindButton("CodexEntry_"+id);
            var target=card.transform.Find("Collection Card Actions/"+action);
            Assert.That(target,Is.Not.Null,action+" must be authored on "+id);
            return target.GetComponent<Button>();
        }

        private IEnumerator ClickVisibleCollectionAction(Button action)
        {
            EventSystem.current.SetSelectedGameObject(action.gameObject);
            yield return null;yield return null;
            yield return Click(action);
        }

        [UnityTest]
        public IEnumerator MonsterHeaderSeparatesPartyToggleFromConfirmedCollectionRemoval()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"leafkit\",\"capturedMonsterIds\":[\"leafkit\"],\"equippedMonsterIds\":[\"flampio\",\"leafkit\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;
            var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(m=>m!=null&&!string.IsNullOrEmpty(m.Id)).GroupBy(m=>m.Id).Select(g=>g.First()).ToArray();
            string starter=root.Profile.StarterId;
            string before=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            yield return Click(FindButton("Party Slot 2"));
            var view=(MonsterCodexView)CodexView();
            var party=FindButton("Codex Party Toggle");
            var remove=FindButton("Monster Collection Remove");
            var icon=party.transform.Find("Monster Party Icon").GetComponent<Image>();
            var equippedIcon=icon.sprite;
            Assert.That(root.World.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.True);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"Opening the view must not change progress.");

            yield return Click(party);
            Assert.That(root.World.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.True);
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(icon.sprite,Is.Not.SameAs(equippedIcon));
            yield return Click(party);
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.True);
            Assert.That(icon.sprite,Is.SameAs(equippedIcon));
            yield return Click(FindButton("Make Lead Companion"));
            Assert.That(root.World.Progress.ActiveMonsterId, Is.EqualTo("leafkit"));
            before=File.ReadAllText(WorldPath);

            yield return Click(remove);
            var overlay=FindObject("Monster Remove Confirmation");
            var cancel=FindButton("Cancel Monster Removal");
            Assert.That(overlay.activeInHierarchy,Is.True);
            var released = catalog.Single(monster=>monster.Id=="leafkit");
            Assert.That(FindText("Release Name").text, Is.EqualTo(released.GetFormName(root.World.Progress.GetMonsterStage(released))));
            Assert.That(FindComponent<Image>("Release Portrait").sprite, Is.SameAs(released.GetFrontForStage(root.World.Progress.GetMonsterStage(released))));
            Assert.That(FindText("Confirmation Prompt").text,Does.Contain("collection").And.Contain("battle party"));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(cancel.gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"Opening confirmation must not mutate the save.");
            yield return Click(cancel);
            Assert.That(overlay.activeSelf,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(remove.gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"Cancel must leave ownership and party untouched.");

            yield return Click(remove);
            yield return Click(FindButton("Confirm Monster Removal"));
            Assert.That(overlay.activeSelf,Is.False);
            Assert.That(view.IsDetailOpen,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.Not.Null);
            Assert.That(root.World.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Select(m=>m.Id),Is.EqualTo(new[]{"flampio"}));
            Assert.That(root.World.Progress.ActiveMonsterId,Is.EqualTo("flampio"));
            var loaded=new WorldSession(WorldPath);
            Assert.That(loaded.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(loaded.GetEquippedMonsters(starter,catalog).Select(m=>m.Id),Is.EqualTo(new[]{"flampio"}));
        }

        [UnityTest]
        public IEnumerator CodexPartyTabManagesOwnedCompanionsAndHomeShowsOnlyEquipped()
        {
            File.WriteAllText(WorldPath,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;
            var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(m=>m!=null&&!string.IsNullOrEmpty(m.Id)).GroupBy(m=>m.Id).Select(g=>g.First()).ToArray();
            string starter=root.Profile.StarterId;
            yield return Click(FindButton("MonsterCodexButton"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-all-monsters");
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(2));
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-captured-equipped");
            var card=FindButton("CodexEntry_leafkit");
            bool before=root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit");
            Assert.That(before, Is.False);
            yield return Click(card);
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-monster-party-control");
            yield return Click(FindButton("Codex Party Toggle"));
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.EqualTo(!before));
            yield return Click(FindButton("CodexDetailBack"));
            Assert.That(FindPartySlot((MonsterCodexView)CodexView(),"leafkit"),Is.Not.Null);
            yield return Click(FindButton("All Monster Codex"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));
            ((MonsterCodexView)CodexView()).Close();
            yield return null;
            var equipped=root.World.GetEquippedMonsters(starter,catalog).Select(m=>m.Id).ToArray();
            var gallery=SceneComponent<MonsterRestCollection>();
            var shown=gallery.GetComponentsInChildren<MonsterRestCard>(false).Select(c=>c.Monster.Id).ToArray();
            Assert.That(shown,Is.EqualTo(equipped));
        }
    }
}
