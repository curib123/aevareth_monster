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
        [Test]
        public void StarterCardsShowTheTypeBesideTheElementAndHideItForUnknownMonsters()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity");
            var source=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var monster=Object.Instantiate(source);
            try
            {
                var cards=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCardPanel>(true)).ToArray();
                Assert.That(cards.Length,Is.EqualTo(3));
                foreach(var card in cards)
                {
                    var data=new SerializedObject(card);
                    var type=(Image)data.FindProperty("_typeSigilGlyph").objectReferenceValue;
                    var element=(Image)data.FindProperty("_sigilGlyph").objectReferenceValue;
                    var icons=data.FindProperty("_typeIcons");
                    Assert.That(type,Is.Not.Null);Assert.That(type.transform.parent,Is.SameAs(element.transform));
                    Assert.That(type.raycastTarget,Is.False);Assert.That(icons.arraySize,Is.EqualTo(4));
                    monster.Type=MonsterType.Rare;card.Show(monster,1,true,false);
                    Assert.That(type.enabled,Is.True);Assert.That(type.sprite,Is.SameAs(icons.GetArrayElementAtIndex((int)MonsterType.Rare).objectReferenceValue));
                    card.Show(monster,1,false,false);Assert.That(type.enabled,Is.False);Assert.That(type.sprite,Is.Null);
                }
            }
            finally { Object.DestroyImmediate(monster); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity")]
        [TestCase("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity")]
        public void SavedCodexHasAuthoredPartyTabsToggleAndCardBadges(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                Assert.That(data.FindProperty("_monsterTypeIcon").objectReferenceValue,Is.Not.Null,path+" type icon");
                Assert.That(data.FindProperty("_monsterTypeIcons").arraySize,Is.EqualTo(4),path+" type sprites");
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
                Assert.That(all.GetComponentInChildren<Text>(true).text,Is.EqualTo("All Monster Codex"));
                Assert.That(owned.GetComponentInChildren<Text>(true).text,Is.EqualTo("Captured / Equipped"));
                var cards=data.FindProperty("_cards");Assert.That(cards.arraySize,Is.GreaterThan(0));
                for(int i=0;i<cards.arraySize;i++)
                {
                    var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                    var fields=new SerializedObject(card);
                    var panel=(MonsterCardPanel)fields.FindProperty("_panel").objectReferenceValue;
                    var panelData=new SerializedObject(panel);
                    Assert.That(panelData.FindProperty("_typeGlyph").objectReferenceValue,Is.Not.Null,card.name+" type icon");
                    Assert.That(panelData.FindProperty("_typeSigilGlyph").objectReferenceValue,Is.Not.Null,card.name+" sigil type icon");
                    Assert.That(panelData.FindProperty("_typeIcons").arraySize,Is.EqualTo(4),card.name);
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
    }
}
