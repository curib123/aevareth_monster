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
                    "_partyEquipIcon","_partyUnequipIcon","_removeConfirmRoot","_removeConfirmText","_libraryPartyNotice"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,path+" "+name);
                var remove=(Button)data.FindProperty("_collectionRemoveButton").objectReferenceValue;
                var toggle=(Button)data.FindProperty("_partyToggle").objectReferenceValue;
                var icon=(Image)data.FindProperty("_partyToggleIcon").objectReferenceValue;
                var overlay=(GameObject)data.FindProperty("_removeConfirmRoot").objectReferenceValue;
                var confirm=(Button)data.FindProperty("_removeConfirmButton").objectReferenceValue;
                var cancel=(Button)data.FindProperty("_removeCancelButton").objectReferenceValue;
                Assert.That(remove,Is.Not.SameAs(toggle));
                Assert.That(remove.image.sprite,Is.Not.Null);
                Assert.That(remove.image.sprite,Is.SameAs(toggle.image.sprite),"Header actions share the authored round button artwork.");
                Assert.That(remove.image.preserveAspect && toggle.image.preserveAspect,Is.True);
                Assert.That(icon.transform.IsChildOf(toggle.transform),Is.True);
                Assert.That(data.FindProperty("_partyEquipIcon").objectReferenceValue,Is.Not.SameAs(data.FindProperty("_partyUnequipIcon").objectReferenceValue));
                Assert.That(remove.GetComponentsInChildren<Image>(true).Any(image=>image!=remove.image&&image.sprite!=null),Is.True);
                Assert.That(overlay.activeSelf,Is.False);
                Assert.That(confirm.transform.IsChildOf(overlay.transform) && cancel.transform.IsChildOf(overlay.transform),Is.True);
                var all=(Button)data.FindProperty("_allMonstersTab").objectReferenceValue;
                var owned=(Button)data.FindProperty("_ownedMonstersTab").objectReferenceValue;
                Assert.That(all.GetComponentInChildren<Text>(true).text,Is.EqualTo("Wild"));
                Assert.That(owned.GetComponentInChildren<Text>(true).text,Is.EqualTo("Captured / Equipped"));
                var cards=data.FindProperty("_cards");Assert.That(cards.arraySize,Is.GreaterThan(0));
                for(int i=0;i<cards.arraySize;i++)
                {
                    var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                    var fields=new SerializedObject(card);
                    var panel=(MonsterCardPanel)fields.FindProperty("_panel").objectReferenceValue;
                    Assert.That(new SerializedObject(panel).FindProperty("_elementGlyph").objectReferenceValue,Is.Not.Null,card.name);
                    Assert.That(fields.FindProperty("_partyState").objectReferenceValue,Is.Not.Null,card.name);
                    var actions=(RectTransform)fields.FindProperty("_actions").objectReferenceValue;
                    var removeAction=(Button)fields.FindProperty("_removeButton").objectReferenceValue;
                    var partyAction=(Button)fields.FindProperty("_partyButton").objectReferenceValue;
                    var partyLabel=(Text)fields.FindProperty("_partyButtonLabel").objectReferenceValue;
                    Assert.That(actions,Is.Not.Null,card.name+" has an authored action row");
                    Assert.That(actions.transform.IsChildOf(card.transform),Is.True,card.name);
                    Assert.That(actions.gameObject.activeSelf,Is.False,card.name+" hides actions until bound to an owned monster");
                    Assert.That(removeAction,Is.Not.Null,card.name);Assert.That(partyAction,Is.Not.Null,card.name);
                    Assert.That(removeAction,Is.Not.SameAs(partyAction),card.name);
                    Assert.That(removeAction.transform.IsChildOf(actions.transform)&&partyAction.transform.IsChildOf(actions.transform),Is.True,card.name);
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
                Assert.That(((RectTransform)divine.transform).anchorMin.x,Is.GreaterThan(((RectTransform)owned.transform).anchorMax.x));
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
