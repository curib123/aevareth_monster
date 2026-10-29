using System;
using System.IO;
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
    public sealed class EditorFirstBattleTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test]
        public void BattleDrawerReusesAuthoredControlsAndRowsAcrossRepeatedOpenWithoutSaving()
        {
            string path=Path.Combine(Path.GetTempPath(),"hybrid-items-"+Guid.NewGuid().ToString("N")+".json");
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var drawer=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleItemView>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                var battle=new BattleState(map.EncounterPool[0],map.EncounterPool[0],false,0);var session=new WorldSession(path);
                var data=new SerializedObject(drawer);var saved=data.FindProperty("_drawer").objectReferenceValue as RectTransform;Assert.NotNull(saved,"The drawer must already exist in the saved scene.");
                drawer.Preview(session,battle);int count=saved.GetComponentsInChildren<Transform>(true).Length;
                var first=saved.GetComponentsInChildren<Button>(true).First(b=>b.name.StartsWith("BattleItem_"));
                first.onClick.Invoke();var scroll=(ScrollRect)new SerializedObject(drawer).FindProperty("_scroll").objectReferenceValue;scroll.verticalNormalizedPosition=0;
                drawer.Close();drawer.Preview(session,battle);Assert.AreEqual(1,scroll.verticalNormalizedPosition,.001f);
                Assert.AreSame(saved,new SerializedObject(drawer).FindProperty("_drawer").objectReferenceValue);
                Assert.AreEqual(count,saved.GetComponentsInChildren<Transform>(true).Length,"Repeated opening must pool data rows, not reconstruct the drawer.");
                Assert.IsTrue(first.gameObject.activeInHierarchy);Assert.IsFalse(File.Exists(path),"Browsing must not save.");drawer.Close();
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);if(File.Exists(path))File.Delete(path);}
        }
        [Test]
        public void BattleSavesItsReusableEffectImageStatusControllerAndThreeDistinctVoices()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();var data=new SerializedObject(screen);
                Assert.NotNull(data.FindProperty("_itemPulse").objectReferenceValue);Assert.NotNull(data.FindProperty("_statusPresentation").objectReferenceValue);
                var cinematic=screen.GetComponentInChildren<BattleCinematicPlayer>(true);var voices=new SerializedObject(cinematic).FindProperty("_voices");Assert.AreEqual(3,voices.arraySize);
                Assert.AreEqual(3,Enumerable.Range(0,3).Select(i=>voices.GetArrayElementAtIndex(i).objectReferenceValue).Where(v=>v!=null).Distinct().Count());
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
