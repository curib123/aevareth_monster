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
        [Test] public void FieldUnknownCreaturesRemainBlackBeforeDiscovery()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var owner=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");owner.PreviewMap(map);
                var session=new WorldSession();session.SelectMap(map);var field=owner.GetComponentInChildren<AdventureFieldView>(true);
                var wild=map.Nodes.First(n=>n.Trigger==NodeTrigger.Wild);
                typeof(WorldProgress).GetMethod("SetCurrentNode",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(session.Progress,new object[]{map.Id,wild.Id});
                field.ConfigureSession(session);field.Open(map,wild,null,map.EncounterPool[0]);
                var portrait=field.GetStopButton(wild.Id).transform.parent.GetComponentsInChildren<Image>(true).Single(i=>i.name=="Field Location Character");
                Assert.That(portrait.sprite,Is.Not.Null);Assert.That(portrait.color,Is.EqualTo(Color.black));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void EndingTravelPlacesTheAvatarAtTheCommittedArrivalBeforeARefresh()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var owner=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");owner.PreviewMap(map);
                var session=new WorldSession();session.SelectMap(map);var current=session.GetCurrentNode(map);
                Assert.That(session.CompleteNode(map,current),Is.True,session.LastError);
                var destination=map.Nodes.First(n=>n.Id!=current.Id&&session.CanTravelTo(map,n,out _));
                var field=owner.GetComponentInChildren<AdventureFieldView>(true);field.ConfigureSession(session);field.Open(map,current,null,map.EncounterPool[0]);
                Assert.That(session.TryBeginTravel(map,destination.Id),Is.True);field.BeginTravel(destination.Id);field.SetTravelProgress(1);
                Assert.That(session.ArriveAtNode(),Is.True);field.EndTravel();
                Assert.That(field.HeroMapPosition,Is.EqualTo(field.GetNodePosition(destination.Id)),"The view must reconcile the committed arrival before rebuilding markers or camera framing.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void ExplorationKeepsItsJournalIconAndBattleUsesTheSharedGildedSurfaces()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/World Map/World Map.unity");
            try
            {
                var field=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                var journal=field.GetComponentsInChildren<Button>(true).Single(b=>b.name=="FieldJournalButton");
                var icon=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/Generated/Icons/Navigation/nav_journal.png");
                Assert.That(icon,Is.Not.Null);Assert.That(journal.image.sprite,Is.SameAs(icon));
                Assert.That(journal.image.type,Is.EqualTo(Image.Type.Simple));Assert.That(journal.image.preserveAspect,Is.True);
                Assert.That(journal.GetComponentsInChildren<Text>(),Is.Empty,"The authored Journal icon replaces the retired objective text strip.");
                Assert.That(field.GetComponentsInChildren<CelestialNavigation>(true).Single().GetComponentsInChildren<Button>(true).Length,Is.EqualTo(3));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();AevarethUiSkin.Apply(screen.transform,AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root+"Resources/Aevareth/UI/AevarethUiTheme.asset"));
                var capture=screen.GetComponentsInChildren<Button>(true).Single(b=>b.name=="BattleCaptureButton");Assert.That(capture.image.sprite.name,Is.EqualTo("CleanButton"));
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
