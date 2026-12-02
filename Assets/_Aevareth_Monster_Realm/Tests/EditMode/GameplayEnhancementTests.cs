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
                Assert.That(content.Find("Gilded Battle Feedback").GetSiblingIndex(),Is.LessThan(content.Find("Battle Result Content").GetSiblingIndex()),"Turn feedback must never draw over result/progression controls.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void BattleEvolutionPreviewsStayInTheVictoryCardWithoutAnEvolutionModal()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                int evolutionLevel = GameBalance.Current.EvolutionTwo;
                int before = MonsterGrowth.ExperienceForLevel(evolutionLevel - 1);
                int after = MonsterGrowth.ExperienceForLevel(evolutionLevel);
                Assert.That(monster.GetEvolutionStage(evolutionLevel - 1), Is.EqualTo(1));
                Assert.That(monster.GetEvolutionStage(evolutionLevel), Is.EqualTo(2));

                screen.PreviewBattleGrowth(monster, before, after, after - before);

                var controller = screen.GetComponentInChildren<ProgressionSequenceController>();
                var result = screen.transform.Find("Portrait Content/Battle Result Content");
                Assert.That(result.gameObject.activeSelf, Is.True);
                Assert.That(controller.transform.IsChildOf(result), Is.True);
                Assert.That(controller.PresentsInline, Is.True);
                Assert.That(controller.Phase, Is.EqualTo(ProgressionPhase.EvolutionComplete));
                Assert.That(controller.DisplayedStage, Is.EqualTo(2));
                Assert.That(new SerializedObject(screen).FindProperty("_evolutionCelebration"),Is.Null,"The legacy battle evolution layer is retired.");
                var overlay=(GameObject)new SerializedObject(controller).FindProperty("_modalRoot").objectReferenceValue;
                Assert.That(overlay.activeSelf,Is.False,"Battle evolution never opens a separate modal.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void BattleUsesTheSharedGildedSurfaces()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var theme = AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset");
                var items = screen.GetComponentsInChildren<Button>(true).Single(b => b.name == "BattleItemsButton");
                var icon = items.transform.Find("Action Artwork").GetComponent<Image>();
                var sharedBag = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Generated/Icons/Navigation/header_inventory.png");
                Assert.That(icon.sprite, Is.SameAs(sharedBag), "The saved battle button uses the shared inventory artwork.");

                var back = screen.GetComponentsInChildren<Button>(true).Single(b => b.name == "BattleReturnButton");
                var label = back.transform.Find("Label").GetComponent<Text>();
                Assert.That(back.image.sprite.name, Is.EqualTo("Paper"));
                Assert.That(label.color.r, Is.LessThan(.2f), "The saved paper action has a dark label.");

                AevarethUiSkin.Apply(screen.transform, theme);

                Assert.That(icon.sprite, Is.SameAs(sharedBag), "Shared styling preserves authored action artwork.");
                Assert.That(back.image.sprite, Is.SameAs(CommerceUiTheme.Load().Primary));
                Assert.That(label.color, Is.EqualTo(new Color(.91f, .82f, .60f)), "The styled Victory action has gold text on its dark teal face.");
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
                var locked = new Color(.61f, .68f, .74f);
                var available = MapElementGraphic.ElementColor(node.Map.Element);
                node.Configure(null, node.Map, "LOCKED", true);
                Assert.That(glyph.color, Is.EqualTo(locked));
                node.SetUnlockProgress(.5f);
                Assert.That(glyph.color, Is.EqualTo(Color.Lerp(locked, available, .5f)));
                node.RestoreAppearance();
                Assert.That(glyph.color, Is.EqualTo(locked));
                node.Configure(null, node.Map, "AVAILABLE", false);
                node.RestoreAppearance();
                Assert.That(glyph.color, Is.EqualTo(available));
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
