using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterPartyCodexBindingTests
    {
        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity")]
        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity")]
        public void SavedCodexHasAuthoredPartyTabsToggleAndElementBadges(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                Assert.That(data.FindProperty("_monsterElementIcon").objectReferenceValue,Is.Not.Null,path);
                foreach(string name in new[]{"_partyLibraryTabs","_allMonstersTab","_ownedMonstersTab","_partyToggle","_partyToggleLabel","_partyNotice"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,path+" "+name);
                foreach(string name in new[]{"_collectionRemoveButton","_removeConfirmButton","_removeCancelButton","_partyToggleIcon",
                    "_partyEquipIcon","_partyUnequipIcon","_removeConfirmRoot","_removeConfirmText","_libraryPartyNotice","_releaseArtwork","_releaseName","_detailActions","_wakeDetail","_leadDetail"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,path+" "+name);
                var remove=(Button)data.FindProperty("_collectionRemoveButton").objectReferenceValue;
                var toggle=(Button)data.FindProperty("_partyToggle").objectReferenceValue;
                var icon=(Image)data.FindProperty("_partyToggleIcon").objectReferenceValue;
                var overlay=(GameObject)data.FindProperty("_removeConfirmRoot").objectReferenceValue;
                var confirm=(Button)data.FindProperty("_removeConfirmButton").objectReferenceValue;
                var cancel=(Button)data.FindProperty("_removeCancelButton").objectReferenceValue;
                Assert.That(remove,Is.Not.SameAs(toggle));
                Assert.That(remove.GetComponentInChildren<Text>(true).text, Is.EqualTo("Release"));
                Assert.That(remove.transform.IsChildOf((RectTransform)data.FindProperty("_detailActions").objectReferenceValue), Is.True);
                Assert.That(((Image)data.FindProperty("_releaseArtwork").objectReferenceValue).transform.IsChildOf(overlay.transform), Is.True);
                Assert.That(icon.transform.IsChildOf(toggle.transform),Is.True);
                Assert.That(data.FindProperty("_partyEquipIcon").objectReferenceValue,Is.Not.SameAs(data.FindProperty("_partyUnequipIcon").objectReferenceValue));
                Assert.That(confirm.GetComponentInChildren<Text>(true).text, Is.EqualTo("Release"));
                Assert.That(overlay.activeSelf,Is.False);
                Assert.That(confirm.transform.IsChildOf(overlay.transform) && cancel.transform.IsChildOf(overlay.transform),Is.True);
                var all=(Button)data.FindProperty("_allMonstersTab").objectReferenceValue;
                var owned=(Button)data.FindProperty("_ownedMonstersTab").objectReferenceValue;
                Assert.That(all.GetComponentInChildren<Text>(true).text,Is.EqualTo("Wild"));
                Assert.That(owned.GetComponentInChildren<Text>(true).text,Is.EqualTo("My Monsters"));
                Assert.That(data.FindProperty("_partySlots").arraySize,Is.EqualTo(WorldSession.PartyCapacity));
                foreach (string reference in new[] { "_partyOverview", "_partyCapacity", "_exchangeRoot", "_exchangeCancel", "_exchangeConfirm" })
                    Assert.That(data.FindProperty(reference).objectReferenceValue, Is.Not.Null, reference);
                for(int slot=0;slot<WorldSession.PartyCapacity;slot++)
                {
                    var fields=data.FindProperty("_partySlots").GetArrayElementAtIndex(slot);
                    foreach(string part in new[]{"Inspect","Lead","Unequip","Candidate","Plate","CandidatePlate","Art","Element","Marker","Recovery",
                            "CandidateArt","ArtBounds","Health","Name","Level","CandidateName","Empty"})
                        Assert.That(fields.FindPropertyRelative(part).objectReferenceValue,Is.Not.Null,"Party slot "+(slot+1)+" "+part);
                }
                var cards=data.FindProperty("_cards");Assert.That(cards.arraySize,Is.GreaterThan(0));
                for(int i=0;i<cards.arraySize;i++)
                {
                    var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                    var fields=new SerializedObject(card);
                    var panel=(MonsterCardPanel)fields.FindProperty("_panel").objectReferenceValue;
                    Assert.That(new SerializedObject(panel).FindProperty("_elementGlyph").objectReferenceValue,Is.Not.Null,card.name);
                    Assert.That(fields.FindProperty("_recovery").objectReferenceValue,Is.Not.Null,card.name);
                    var actions=(RectTransform)fields.FindProperty("_actions").objectReferenceValue;
                    var wakeAction=(Button)fields.FindProperty("_wakeButton").objectReferenceValue;
                    var partyAction=(Button)fields.FindProperty("_partyButton").objectReferenceValue;
                    var partyLabel=(Text)fields.FindProperty("_partyButtonLabel").objectReferenceValue;
                    Assert.That(actions,Is.Not.Null,card.name+" has an authored action row");
                    Assert.That(actions.transform.IsChildOf(card.transform),Is.True,card.name);
                    Assert.That(actions.gameObject.activeSelf,Is.False,card.name+" hides actions until bound to an owned monster");
                    Assert.That(wakeAction,Is.Not.Null,card.name);Assert.That(partyAction,Is.Not.Null,card.name);
                    Assert.That(wakeAction,Is.Not.SameAs(partyAction),card.name);
                    Assert.That(wakeAction.transform.IsChildOf(actions.transform)&&partyAction.transform.IsChildOf(actions.transform),Is.True,card.name);
                    Assert.That(partyLabel,Is.Not.Null,card.name);
                    Assert.That(partyLabel.transform.IsChildOf(partyAction.transform),Is.True,card.name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity")]
        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity")]
        public void SavedCodexDivineTabSharesTheLibraryAndBindsTheCompleteRoster(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                var tabs=(RectTransform)data.FindProperty("_partyLibraryTabs").objectReferenceValue;
                var divine=data.FindProperty("_divineMonstersTab").objectReferenceValue as Button;
                Assert.That(divine,Is.Not.Null,path);
                Assert.That(divine.transform.parent,Is.SameAs(tabs));
                Assert.That(divine.GetComponentInChildren<Text>(true).text,Is.EqualTo("Divine"));
                var owned=(Button)data.FindProperty("_ownedMonstersTab").objectReferenceValue;
                Assert.That(((RectTransform)divine.transform).anchorMin.x,Is.GreaterThanOrEqualTo(((RectTransform)owned.transform).anchorMax.x),"The tabs sit side by side.");
                var catalog=data.FindProperty("_catalog");
                var divineIds=Enumerable.Range(0,catalog.arraySize)
                    .Select(i=>catalog.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition)
                    .Where(monster=>monster!=null&&monster.Kind==MonsterKind.Divine).Select(monster=>monster.Id);
                Assert.That(divineIds.Distinct().Count(),Is.EqualTo(52));
                Assert.That(divineIds,Is.Unique);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
