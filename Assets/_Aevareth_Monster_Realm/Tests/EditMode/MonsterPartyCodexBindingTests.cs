using System.Linq;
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
        public void SavedCodexHasAuthoredPartyTabsToggleAndCardBadges(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                foreach(string name in new[]{"_partyLibraryTabs","_allMonstersTab","_ownedMonstersTab","_partyToggle","_partyToggleLabel","_partyNotice"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,path+" "+name);
                var all=(Button)data.FindProperty("_allMonstersTab").objectReferenceValue;
                var owned=(Button)data.FindProperty("_ownedMonstersTab").objectReferenceValue;
                Assert.That(all.GetComponentInChildren<Text>(true).text,Is.EqualTo("All Monster Codex"));
                Assert.That(owned.GetComponentInChildren<Text>(true).text,Is.EqualTo("Captured / Equipped"));
                var cards=data.FindProperty("_cards");Assert.That(cards.arraySize,Is.GreaterThan(0));
                for(int i=0;i<cards.arraySize;i++)
                {
                    var card=(MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(new SerializedObject(card).FindProperty("_partyState").objectReferenceValue,Is.Not.Null,card.name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
