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
        public void SavedBattleResultHasAuthoredOutcomeArtAndFourBoundStatControls()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var result=(GameObject)data.FindProperty("_resultPanel").objectReferenceValue;
                Assert.That(result,Is.Not.Null);
                Assert.That(result.GetComponent<Image>(),Is.Not.Null,"The modal must block input behind it.");
                var card=result.transform.Find("Battle Result Card");
                Assert.That(card,Is.Not.Null,"Proposal 1 needs its authored parchment card.");
                Assert.That(card.gameObject.activeSelf,Is.False,"The card opens only for a result, not a progression preview.");
                foreach(string field in new[]{"_resultTitleArtwork","_victoryTitleSprite","_defeatTitleSprite","_resultMonsterArt","_resultEvolutionArt","_resultMonsterName","_resultCurrentLevel","_resultNextLevel","_resultExperienceFill","_resultProgressionGroup","_resultCelebration","_resultPoints"})
                {
                    var property=data.FindProperty(field);
                    Assert.That(property,Is.Not.Null,field); Assert.That(property.objectReferenceValue,Is.Not.Null,field);
                }
                var values=data.FindProperty("_resultStatValues");var buttons=data.FindProperty("_resultStatButtons");
                Assert.That(values,Is.Not.Null);Assert.That(buttons,Is.Not.Null);
                Assert.That(values.arraySize,Is.EqualTo(4));Assert.That(buttons.arraySize,Is.EqualTo(4));
                for(int i=0;i<4;i++) { Assert.That(values.GetArrayElementAtIndex(i).objectReferenceValue,Is.Not.Null);Assert.That(buttons.GetArrayElementAtIndex(i).objectReferenceValue,Is.Not.Null); }
                Assert.That(data.FindProperty("_returnButton").objectReferenceValue,Is.Not.Null);
                Assert.That(data.FindProperty("_progressionController").objectReferenceValue,Is.Not.Null);
                var backdrop=(GameObject)data.FindProperty("_resultProgressionBackdrop").objectReferenceValue;
                Assert.That(backdrop,Is.Not.Null);
                Assert.That(((RectTransform)backdrop.transform).sizeDelta,Is.EqualTo(((RectTransform)card).sizeDelta));
                Assert.That(((RectTransform)backdrop.transform).anchoredPosition,Is.EqualTo(((RectTransform)card).anchoredPosition));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test]
        public void CaptureResultIsAuthoredAndUsesTheMonsterAndSelectedPrism()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                foreach(string field in new[]{"_captureResultCard","_captureResultBackground","_captureResultMonster","_captureResultPrism","_captureResultArtViewport","_captureReturnFill","_captureResultMonsterName","_captureResultPrismName"})
                { var property=data.FindProperty(field);Assert.That(property,Is.Not.Null,field);Assert.That(property.objectReferenceValue,Is.Not.Null,field); }
                var card=(GameObject)data.FindProperty("_captureResultCard").objectReferenceValue;
                Assert.That(card.activeSelf,Is.False);
                Assert.That(card.GetComponentsInChildren<Button>(true),Is.Empty);
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var prism=CommerceCatalog.Load().PrismFor(MapElement.Water);
                var background=(Image)data.FindProperty("_captureResultBackground").objectReferenceValue;
                var art=(Image)data.FindProperty("_captureResultMonster").objectReferenceValue;
                var icon=(Image)data.FindProperty("_captureResultPrism").objectReferenceValue;
                var tint=new Color(.7f,.8f,.9f,.9f);art.color=tint;
                screen.PreviewCaptureResult(monster,2,prism);
                Assert.That(card.activeSelf,Is.True);
                Assert.That(background.sprite,Is.SameAs(((CommerceUiTheme)data.FindProperty("_resultArtTheme").objectReferenceValue).Background((int)monster.Element)));
                Assert.That(art.sprite,Is.SameAs(monster.GetFrontForLevel(2)));
                Assert.That(icon.sprite,Is.SameAs(prism.Icon));
                Assert.That(((Text)data.FindProperty("_captureResultPrismName").objectReferenceValue).text,Is.EqualTo("WATER PRISM USED"));
                Assert.That(((RectTransform)data.FindProperty("_captureReturnFill").objectReferenceValue).anchorMax.x,Is.EqualTo(.7f).Within(.001f));
                Assert.That(art.color,Is.EqualTo(tint),"Binding must preserve authored styling.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void ResultHeaderUsesEachMonstersElementBehindSmallerOutcomeArt()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            MonsterDefinition monster=null;
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var property=data.FindProperty("_resultElementBackground");
                Assert.That(property,Is.Not.Null,"The saved card needs an authored elemental header.");
                var background=property.objectReferenceValue as Image;
                Assert.That(background,Is.Not.Null);
                var title=(Image)data.FindProperty("_resultTitleArtwork").objectReferenceValue;
                var viewport=(RectTransform)data.FindProperty("_resultArtViewport").objectReferenceValue;
                Assert.That(background.transform.parent,Is.SameAs(title.transform.parent));
                Assert.That(background.transform.GetSiblingIndex(),Is.LessThan(title.transform.GetSiblingIndex()));
                Assert.That(background.transform.GetSiblingIndex(),Is.LessThan(viewport.GetSiblingIndex()));
                Assert.That(title.rectTransform.anchorMax.x-title.rectTransform.anchorMin.x,Is.LessThan(.8f),"The title should be smaller than the previous design.");
                var fallback=(Text)data.FindProperty("_resultFallbackTitle").objectReferenceValue;
                Assert.That(fallback.color.r,Is.GreaterThan(.8f),"Retreat text must stay readable over the shaded header.");
                var theme=(CommerceUiTheme)data.FindProperty("_resultArtTheme").objectReferenceValue;
                var original=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                monster=UnityEngine.Object.Instantiate(original);
                for(int i=0;i<10;i++)
                {
                    monster.Element=(MapElement)i;
                    screen.PreviewResultModal(monster,2,true);
                    Assert.That(background.sprite,Is.SameAs(theme.Background(i)),"Victory element "+monster.Element);
                    screen.PreviewResultModal(monster,2,false);
                    Assert.That(background.sprite,Is.SameAs(theme.Background(i)),"Defeat element "+monster.Element);
                }
            }
            finally{if(monster!=null)UnityEngine.Object.DestroyImmediate(monster);EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void ResultPreviewSwitchesOriginalOutcomeArtWithoutChangingAuthoredStyling()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                var art=(Image)data.FindProperty("_resultMonsterArt").objectReferenceValue;
                var title=(Image)data.FindProperty("_resultTitleArtwork").objectReferenceValue;
                var name=(Text)data.FindProperty("_resultMonsterName").objectReferenceValue;
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                var artTint=new Color(.7f,.8f,.9f,.9f);var nameTint=new Color(.2f,.3f,.4f,1f);
                art.color=artTint;name.color=nameTint;
                screen.PreviewResultModal(monster,2,true);
                Assert.That(name.text,Is.EqualTo(monster.DisplayName));
                Assert.That(((Text)data.FindProperty("_resultCurrentLevel").objectReferenceValue).text,Is.EqualTo("2"));
                Assert.That(((Text)data.FindProperty("_resultNextLevel").objectReferenceValue).text,Is.EqualTo("3"));
                Assert.That(art.sprite,Is.SameAs(monster.GetFrontForLevel(2)));
                Assert.That(title.sprite,Is.SameAs(data.FindProperty("_victoryTitleSprite").objectReferenceValue));
                Assert.That(((Text)data.FindProperty("_resultPoints").objectReferenceValue).text,Is.EqualTo("1"));
                screen.PreviewResultModal(monster,2,false);
                Assert.That(art.sprite,Is.SameAs(monster.GetBackForLevel(2)));
                Assert.That(title.sprite,Is.SameAs(data.FindProperty("_defeatTitleSprite").objectReferenceValue));
                Assert.That(art.color,Is.EqualTo(artTint));Assert.That(name.color,Is.EqualTo(nameTint));
                Assert.That(((Button)data.FindProperty("_returnButton").objectReferenceValue).GetComponentInChildren<Text>(true).text,Is.EqualTo("BACK TO HOME"));
                screen.PreviewResultModal(monster,MonsterGrowth.MaxLevel,true);
                Assert.That(((Text)data.FindProperty("_resultCurrentLevel").objectReferenceValue).text,Is.EqualTo("100"));
                Assert.That(((Text)data.FindProperty("_resultNextLevel").objectReferenceValue).text,Is.EqualTo("MAX"));
                Assert.That(((RectTransform)data.FindProperty("_resultExperienceFill").objectReferenceValue).anchorMax.x,Is.EqualTo(1f));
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
                foreach(var pair in new[]{("_itemButton","BattleItemsButton"),("_retreatButton","BattleRetreatButton"),("_switchButton","BattleSwitchButton")})
                    Assert.That(data.FindProperty(pair.Item1).objectReferenceValue,Is.SameAs(content.Find(pair.Item2).GetComponent<Button>()),pair.Item1);
                foreach(string prefix in new[]{"enemy","player"})
                {
                    string title=char.ToUpperInvariant(prefix[0])+prefix.Substring(1);
                    var panel=content.Find(title+" Health Panel").GetComponent<MonsterHealthPanel>();
                    Assert.That(data.FindProperty("_"+prefix+"HealthPanel").objectReferenceValue,Is.SameAs(panel));
                    Assert.That(panel.HealthLabel,Is.Not.Null,title);
                    Assert.That(panel.HealthFill,Is.Not.Null,title);
                    Assert.That(panel.HealthLabel.transform.IsChildOf(panel.transform),Is.True,title);
                    Assert.That(panel.HealthFill.transform.IsChildOf(panel.transform),Is.True,title);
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
                var enemyPanel=(MonsterHealthPanel)data.FindProperty("_enemyHealthPanel").objectReferenceValue;
                var playerPanel=(MonsterHealthPanel)data.FindProperty("_playerHealthPanel").objectReferenceValue;
                Assert.That(enemyPanel,Is.Not.Null);Assert.That(playerPanel,Is.Not.Null);
                var enemyIcon=enemyPanel.ElementIcon;var playerIcon=playerPanel.ElementIcon;
                Assert.That(enemyIcon,Is.Not.Null);Assert.That(playerIcon,Is.Not.Null);
                Assert.That(enemyIcon,Is.Not.SameAs(playerIcon));
                Assert.That(enemyIcon.raycastTarget,Is.False);Assert.That(playerIcon.raycastTarget,Is.False);
                var enemySprites=new SerializedObject(enemyPanel).FindProperty("_elements");
                var playerSprites=new SerializedObject(playerPanel).FindProperty("_elements");
                Assert.That(enemySprites.arraySize,Is.EqualTo(Elements.All.Count));
                Assert.That(playerSprites.arraySize,Is.EqualTo(Elements.All.Count));
                for(int i=0;i<Elements.All.Count;i++)
                {
                    string name=Elements.DisplayName(Elements.All[i]).ToLowerInvariant();
                    var expected=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/Generated/Elements/element_"+name+".png");
                    Assert.That(expected,Is.Not.Null,name);
                    Assert.That(enemySprites.GetArrayElementAtIndex(i).objectReferenceValue,Is.SameAs(expected),name);
                    Assert.That(playerSprites.GetArrayElementAtIndex(i).objectReferenceValue,Is.SameAs(expected),name);
                }
                var grass=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var fire=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                Assert.That(grass.Element,Is.EqualTo(MapElement.Grass));Assert.That(fire.Element,Is.EqualTo(MapElement.Fire));
                screen.PreviewBattle(map,fire,grass,false);
                Assert.That(enemyIcon.enabled,Is.True);Assert.That(playerIcon.enabled,Is.True);
                Assert.That(enemyIcon.sprite,Is.SameAs(enemySprites.GetArrayElementAtIndex((int)MapElement.Fire).objectReferenceValue));
                Assert.That(playerIcon.sprite,Is.SameAs(playerSprites.GetArrayElementAtIndex((int)MapElement.Grass).objectReferenceValue));
                screen.PreviewBattle(map,grass,fire,false);
                Assert.That(enemyIcon.sprite,Is.SameAs(enemySprites.GetArrayElementAtIndex((int)MapElement.Grass).objectReferenceValue));
                Assert.That(playerIcon.sprite,Is.SameAs(playerSprites.GetArrayElementAtIndex((int)MapElement.Fire).objectReferenceValue));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
