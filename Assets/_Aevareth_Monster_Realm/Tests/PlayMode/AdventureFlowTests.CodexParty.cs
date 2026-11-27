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
        public IEnumerator CollectionCardActionsTogglePartyAndConfirmRemovalWithoutOpeningDetails()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\"],\"equippedMonsterIds\":[\"flampio\",\"leafkit\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;
            var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(m=>m!=null&&!string.IsNullOrEmpty(m.Id)).GroupBy(m=>m.Id).Select(g=>g.First()).ToArray();
            string starter=root.Profile.StarterId;
            yield return Click(FindButton("MonsterCodexButton"));
            var view=(MonsterCodexView)CodexView();
            var firstCard=FindButton("CodexEntry_leafkit");
            Assert.That(firstCard.transform.Find("Collection Card Actions").gameObject.activeSelf,Is.False,"The all-monsters library has no collection actions.");
            yield return Click(FindButton("Captured Equipped Monsters"));
            var party=CollectionCardAction("leafkit","Collection Party Toggle");
            Assert.That(party.GetComponentInChildren<Text>(true).text,Is.EqualTo("Unequip"));
            yield return ClickVisibleCollectionAction(party);
            Assert.That(view.IsDetailOpen,Is.False,"The card action must not also open monster details.");
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(root.World.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.True);
            party=CollectionCardAction("leafkit","Collection Party Toggle");
            Assert.That(party.GetComponentInChildren<Text>(true).text,Is.EqualTo("Equip"));
            Assert.That(new WorldSession(WorldPath).GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            yield return ClickVisibleCollectionAction(party);
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.True);
            Assert.That(CollectionCardAction("leafkit","Collection Party Toggle").GetComponentInChildren<Text>(true).text,Is.EqualTo("Unequip"));

            var remove=CollectionCardAction("leafkit","Collection Remove");
            string before=File.ReadAllText(WorldPath);
            yield return ClickVisibleCollectionAction(remove);
            var overlay=FindObject("Monster Remove Confirmation");
            var cancel=FindButton("Cancel Monster Removal");
            Assert.That(overlay.activeInHierarchy,Is.True);
            Assert.That(FindText("Confirmation Prompt").text,Does.Contain(catalog.Single(monster=>monster.Id=="leafkit").DisplayName));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(cancel.gameObject));
            yield return Click(cancel);
            Assert.That(overlay.activeSelf,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(remove.gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"Cancel must not remove or unequip the monster.");
            yield return ClickVisibleCollectionAction(remove);
            yield return Click(FindButton("Confirm Monster Removal"));
            Assert.That(view.IsDetailOpen,Is.False);
            Assert.That(root.World.GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(new WorldSession(WorldPath).GetOwnedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.False);
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(2));
            yield return Click(FindButton("All Monster Codex"));
            Assert.That(FindButton("CodexEntry_leafkit").transform.Find("Collection Card Actions").gameObject.activeSelf,Is.False,
                "Reused cards hide actions after returning to the all-monsters library.");
        }

        [UnityTest]
        public IEnumerator CollectionCardActionsRespectStarterAndLastPartyRestrictions()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\"],\"equippedMonsterIds\":[\"flampio\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;string before=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            yield return ClickVisibleCollectionAction(CollectionCardAction("flampio","Collection Party Toggle"));
            Assert.That(root.World.LastError,Is.Not.Empty);
            Assert.That(FindText("Collection Party Notice").text,Is.EqualTo(root.World.LastError));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"The last equipped monster cannot be unequipped.");
            yield return ClickVisibleCollectionAction(CollectionCardAction("flampio","Collection Remove"));
            yield return Click(FindButton("Confirm Monster Removal"));
            Assert.That(root.World.LastError,Is.Not.Empty);
            Assert.That(FindText("Collection Party Notice").text,Is.EqualTo(root.World.LastError));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(before),"The starter cannot be removed from the collection.");
            Assert.That(((MonsterCodexView)CodexView()).IsDetailOpen,Is.False);
        }

        private string[] CapturedTabOrder()=>
            ((MonsterCodexView)CodexView()).GetComponentsInChildren<MonsterCodexCard>(false).Select(card=>card.name.Substring("CodexEntry_".Length)).ToArray();

        /// <summary>The Captured / Equipped tab lists the saved party first in slot order, then the rest, and re-orders at once on every party change.</summary>
        [UnityTest]
        public IEnumerator CapturedTabListsTheEquippedPartyFirstAndReordersWhenThePartyChanges()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"leafkit\",\"bramblekin\",\"aquafin\",\"sparkit\"],\"equippedMonsterIds\":[\"sparkit\",\"flampio\",\"leafkit\"]}");
            yield return LoadScene(HomePath);
            var root=AppRoot.Instance;
            var catalog=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(m=>m!=null&&!string.IsNullOrEmpty(m.Id)).GroupBy(m=>m.Id).Select(g=>g.First()).ToArray();
            string starter=root.Profile.StarterId;
            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(CapturedTabOrder(),Is.EqualTo(new[]{"sparkit","flampio","leafkit","aquafin","bramblekin"}),
                "Equipped monsters first in slots 1 to 3, then the other captured monsters in their usual order.");
            AssertPartyLabelsMatchTheSavedParty();

            yield return ClickVisibleCollectionAction(CollectionCardAction("sparkit","Collection Party Toggle"));
            Assert.That(CapturedTabOrder(),Is.EqualTo(new[]{"flampio","leafkit","aquafin","bramblekin","sparkit"}),"An unequipped monster drops behind the party at once.");
            AssertPartyLabelsMatchTheSavedParty();

            yield return ClickVisibleCollectionAction(CollectionCardAction("bramblekin","Collection Party Toggle"));
            Assert.That(CapturedTabOrder(),Is.EqualTo(new[]{"flampio","leafkit","bramblekin","aquafin","sparkit"}),"A newly equipped monster joins the end of the party.");
            yield return ClickVisibleCollectionAction(CollectionCardAction("aquafin","Collection Party Toggle"));
            Assert.That(CapturedTabOrder(),Is.EqualTo(new[]{"flampio","leafkit","bramblekin","aquafin","sparkit"}),"A full party of four leads the list.");
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Select(m=>m.Id),Is.EqualTo(new[]{"flampio","leafkit","bramblekin","aquafin"}));
            Assert.That(new WorldSession(WorldPath).GetEquippedMonsters(starter,catalog).Select(m=>m.Id),Is.EqualTo(new[]{"flampio","leafkit","bramblekin","aquafin"}),"The saved party is what the list shows.");
            Assert.That(CapturedTabOrder().Distinct().Count(),Is.EqualTo(CapturedTabOrder().Length),"No duplicate entries.");
            AssertPartyLabelsMatchTheSavedParty();

            void AssertPartyLabelsMatchTheSavedParty()
            {
                var party=root.World.GetEquippedMonsters(starter,catalog).Select(m=>m.Id).ToArray();
                foreach(var card in ((MonsterCodexView)CodexView()).GetComponentsInChildren<MonsterCodexCard>(false))
                {
                    string id=card.name.Substring("CodexEntry_".Length);
                    var state=card.GetComponentsInChildren<Text>(true).First(text=>text.text.StartsWith("EQUIPPED")||text.text.StartsWith("RESERVE"));
                    Assert.That(state.text.StartsWith("EQUIPPED"),Is.EqualTo(party.Contains(id)),id+" shows its real saved status.");
                }
            }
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
            yield return Click(FindButton("CodexEntry_leafkit"));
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
            Assert.That(root.World.TrySetActiveMonster("leafkit",starter,catalog),Is.True,root.World.LastError);
            before=File.ReadAllText(WorldPath);

            yield return Click(remove);
            var overlay=FindObject("Monster Remove Confirmation");
            var cancel=FindButton("Cancel Monster Removal");
            Assert.That(overlay.activeInHierarchy,Is.True);
            Assert.That(FindText("Confirmation Prompt").text,Does.Contain(catalog.Single(monster=>monster.Id=="leafkit").DisplayName));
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
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(3));
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-captured-equipped");
            var card=FindButton("CodexEntry_leafkit");
            bool before=root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit");
            Assert.That(card.transform.Find("Party State").GetComponent<Text>().text,Is.EqualTo(before?"EQUIPPED":"RESERVE"));
            yield return Click(card);
            yield return CapturePartyUiPortrait((MonsterCodexView)CodexView(),"codex-monster-party-control");
            yield return Click(FindButton("Codex Party Toggle"));
            Assert.That(root.World.GetEquippedMonsters(starter,catalog).Any(m=>m.Id=="leafkit"),Is.EqualTo(!before));
            yield return Click(FindButton("CodexDetailBack"));
            card=FindButton("CodexEntry_leafkit");
            Assert.That(card.transform.Find("Party State").GetComponent<Text>().text,Is.EqualTo(before?"RESERVE":"EQUIPPED"));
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
