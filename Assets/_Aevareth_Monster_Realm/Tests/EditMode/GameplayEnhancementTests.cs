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
    public sealed class GameplayEnhancementTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test] public void TheResultOverlayCoversTheIdleBattleFeedback()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var content=screen.transform.Find("Portrait Content");
                Assert.That(content.Find("Gilded Battle Feedback").GetSiblingIndex(),Is.LessThan(content.Find("Battle Result Overlay").GetSiblingIndex()),"Turn feedback must never draw over result/progression controls.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void ReceiptEvolutionPreviewsDoNotAlsoShowTheLegacyEvolutionLayer()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                screen.PreviewBattleGrowth(monster,MonsterGrowth.ExperienceForLevel(9),MonsterGrowth.ExperienceForLevel(10),200);
                Assert.That(screen.GetComponentInChildren<ProgressionSequenceController>().Phase,Is.EqualTo(ProgressionPhase.EvolutionComplete));
                var legacy=(GameObject)new SerializedObject(screen).FindProperty("_evolutionCelebration").objectReferenceValue;
                Assert.That(legacy.activeSelf,Is.False,"The receipt presenter owns evolution; the legacy preview must remain hidden.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void BattleUsesTheSharedGildedSurfaces()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();AevarethUiSkin.Apply(screen.transform,AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root+"Resources/Aevareth/UI/AevarethUiTheme.asset"));
                var capture=screen.GetComponentsInChildren<Button>(true).Single(b=>b.name=="BattleCaptureButton");
                Assert.That(capture.image.sprite,Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/Battle/battle_action_prism.png")),
                    "The shared skin must preserve the authored prism action artwork.");
                var back=screen.GetComponentsInChildren<Button>(true).Single(b=>b.name=="BattleReturnButton");Assert.That(back.image.sprite.name,Is.EqualTo("CleanButton"));
                Assert.That(back.GetComponentInChildren<Text>(true).color.r,Is.GreaterThan(.7f),"A primary result action needs a light label over its dark teal face, including while its overlay is inactive.");
                Assert.That(screen.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Battle Result Card").sprite.name,Is.EqualTo("Paper"));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void UnknownCardsKeepABlackBaseSilhouetteAndReuseRestoresSeenArtwork()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/UI/Components/AevarethGildedMonsterCard.prefab");
            var go=Object.Instantiate(prefab);
            try
            {
                var panel=go.GetComponent<MonsterCardPanel>();var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                panel.Show(monster,100,false,false);
                Assert.That(panel.Portrait.enabled,Is.True);Assert.That(panel.Portrait.sprite,Is.SameAs(monster.Front));Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));
                Assert.That(panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(monster.DisplayName)),Is.False);
                panel.Show(monster,100,true,false);Assert.That(panel.Portrait.color,Is.EqualTo(Color.white));Assert.That(panel.Portrait.sprite,Is.SameAs(monster.GetFrontForLevel(100)));
                panel.Show(monster,1,false,false);Assert.That(panel.Portrait.color,Is.EqualTo(Color.black));
                panel.Show(null,1,false,false);Assert.That(panel.Portrait.enabled,Is.False);
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test] public void LockedRealmTintsItsVisibleGlyphAndRestoresItsStateAfterReveal()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var node=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldSelectionNodeView>(true)).First(n=>n.Map.Id=="tideglass-coast");
                var glyph=node.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Gilded Realm Element");
                node.Configure(null,node.Map,"LOCKED",true);Assert.That(glyph.color,Is.EqualTo(Color.black));
                node.SetUnlockProgress(.5f);Assert.That(glyph.color,Is.Not.EqualTo(Color.black));node.RestoreAppearance();Assert.That(glyph.color,Is.EqualTo(Color.black));
                node.Configure(null,node.Map,"AVAILABLE",false);node.RestoreAppearance();Assert.That(glyph.color,Is.EqualTo(MapElementGraphic.ElementColor(node.Map.Element)));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void AdventureGuideRetainsBlackUnknownSilhouettesDuringReadOnlyInspection()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var owner=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");owner.PreviewWorldSelection(map);
                var selector=owner.GetComponentInChildren<WorldSelectionView>(true);var array=new SerializedObject(selector).FindProperty("_portraits");
                foreach(int i in Enumerable.Range(0,array.arraySize))
                {var portrait=(Image)array.GetArrayElementAtIndex(i).objectReferenceValue;Assert.That(portrait.sprite,Is.Not.Null);Assert.That(portrait.color,Is.EqualTo(Color.black));}
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
