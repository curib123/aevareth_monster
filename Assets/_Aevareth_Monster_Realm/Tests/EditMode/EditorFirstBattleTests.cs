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
        public void SavedBattleResultHasAnAuthoredTransitionGroup()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var result=(GameObject)data.FindProperty("_resultPanel").objectReferenceValue;
                var group=data.FindProperty("_resultCanvasGroup");
                Assert.That(group,Is.Not.Null,"The result presenter needs an authored transition group.");
                Assert.That(result.GetComponent<CanvasGroup>(),Is.Not.Null);
                Assert.That(group.objectReferenceValue,Is.SameAs(result.GetComponent<CanvasGroup>()));
                Assert.That(result.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1));
                var artwork=(Image)data.FindProperty("_resultTitleArtwork").objectReferenceValue;
                var frame=typeof(BattleScreen).GetMethod("ApplyResultEntranceFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                Assert.That(artwork,Is.Not.Null);Assert.That(frame,Is.Not.Null);
                frame.Invoke(screen,new object[]{0f,true});
                Assert.That(result.GetComponent<CanvasGroup>().alpha,Is.Zero);
                Assert.That(artwork.rectTransform.localScale.x,Is.LessThan(1));
                frame.Invoke(screen,new object[]{1f,true});
                Assert.That(result.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1));
                Assert.That(artwork.rectTransform.localScale,Is.EqualTo(Vector3.one));
                frame.Invoke(screen,new object[]{0f,false});
                Assert.That(artwork.rectTransform.localScale.x,Is.GreaterThan(.9f));
                typeof(BattleScreen).GetMethod("ResetResultEntrance",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(screen,null);
                Assert.That(result.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1));
                Assert.That(artwork.rectTransform.localScale,Is.EqualTo(Vector3.one));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test]
        public void ResultTitleUsesOutcomeArtworkAndRestoresOtherOutcomeText()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var label=(Text)data.FindProperty("_resultTitle").objectReferenceValue;
                var image=(Image)data.FindProperty("_resultTitleArtwork").objectReferenceValue;
                var victory=(Sprite)data.FindProperty("_victoryTitleSprite").objectReferenceValue;
                var defeat=(Sprite)data.FindProperty("_defeatTitleSprite").objectReferenceValue;
                Assert.NotNull(label);Assert.NotNull(image);Assert.NotNull(victory);Assert.NotNull(defeat);
                Assert.That(image.transform.parent,Is.SameAs(label.transform));
                Assert.That(image.raycastTarget,Is.False);
                var present=typeof(BattleScreen).GetMethod("SetResultTitle",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                Assert.NotNull(present);
                present.Invoke(screen,new object[]{"Victory",victory});
                Assert.That(image.enabled,Is.True);Assert.That(image.sprite,Is.SameAs(victory));Assert.That(label.enabled,Is.False);
                present.Invoke(screen,new object[]{"Defeat",defeat});
                Assert.That(image.enabled,Is.True);Assert.That(image.sprite,Is.SameAs(defeat));Assert.That(label.enabled,Is.False);
                present.Invoke(screen,new object[]{"A new bond",null});
                Assert.That(image.enabled,Is.False);Assert.That(label.enabled,Is.True);Assert.That(label.text,Is.EqualTo("A new bond"));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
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

        [Test]
        public void SavedBattleActionsAndHealthRemainBoundToTheirPresenters()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var content=screen.transform.Find("Portrait Content");var data=new SerializedObject(screen);
                foreach(var pair in new[]{("_captureButton","BattleCaptureButton"),("_itemButton","BattleItemsButton"),("_retreatButton","BattleRetreatButton")})
                    Assert.That(data.FindProperty(pair.Item1).objectReferenceValue,Is.SameAs(content.Find(pair.Item2).GetComponent<Button>()),pair.Item1);
                foreach(string prefix in new[]{"enemy","player"})
                {
                    string title=char.ToUpperInvariant(prefix[0])+prefix.Substring(1);
                    Assert.That(data.FindProperty("_"+prefix+"Hp").objectReferenceValue,Is.SameAs(content.Find(title+"Hp").GetComponent<Text>()));
                    Assert.That(data.FindProperty("_"+prefix+"HpFill").objectReferenceValue,Is.SameAs(content.Find(title+" HP Track/HP Interior/"+title+" HP Fill").GetComponent<RectTransform>()));
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void SavedBattleElementBadgesFollowEachFighterWithoutBlockingInput()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var enemyIcon=(Image)data.FindProperty("_enemyElementIcon").objectReferenceValue;
                var playerIcon=(Image)data.FindProperty("_playerElementIcon").objectReferenceValue;
                Assert.That(enemyIcon,Is.Not.Null);Assert.That(playerIcon,Is.Not.Null);
                Assert.That(enemyIcon,Is.Not.SameAs(playerIcon));
                Assert.That(enemyIcon.raycastTarget,Is.False);Assert.That(playerIcon.raycastTarget,Is.False);
                var sprites=data.FindProperty("_monsterElementIcons");
                Assert.That(sprites.arraySize,Is.EqualTo(Elements.All.Count));
                for(int i=0;i<Elements.All.Count;i++)
                {
                    string name=Elements.DisplayName(Elements.All[i]).ToLowerInvariant();
                    var expected=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/Generated/Elements/element_"+name+".png");
                    Assert.That(expected,Is.Not.Null,name);
                    Assert.That(sprites.GetArrayElementAtIndex(i).objectReferenceValue,Is.SameAs(expected),name);
                }
                var grass=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var fire=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                Assert.That(grass.Element,Is.EqualTo(MapElement.Grass));Assert.That(fire.Element,Is.EqualTo(MapElement.Fire));
                screen.PreviewBattle(map,fire,grass,false);
                Assert.That(enemyIcon.enabled,Is.True);Assert.That(playerIcon.enabled,Is.True);
                Assert.That(enemyIcon.sprite,Is.SameAs(sprites.GetArrayElementAtIndex((int)MapElement.Fire).objectReferenceValue));
                Assert.That(playerIcon.sprite,Is.SameAs(sprites.GetArrayElementAtIndex((int)MapElement.Grass).objectReferenceValue));
                screen.PreviewBattle(map,grass,fire,false);
                Assert.That(enemyIcon.sprite,Is.SameAs(sprites.GetArrayElementAtIndex((int)MapElement.Grass).objectReferenceValue));
                Assert.That(playerIcon.sprite,Is.SameAs(sprites.GetArrayElementAtIndex((int)MapElement.Fire).objectReferenceValue));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
