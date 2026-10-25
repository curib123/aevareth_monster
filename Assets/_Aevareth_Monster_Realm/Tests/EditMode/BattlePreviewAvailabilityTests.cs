using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattlePreviewAvailabilityTests
    {
        [Test]
        public void BuilderPreviewKeepsPrismsReachableThroughTwoSkillRowsWithoutASession()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var scene = EditorSceneManager.OpenPreviewScene(root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = map.EncounterPool[0];
                screen.PreviewBattle(map, monster, monster, true);
                var buttons = screen.GetComponentsInChildren<Button>(true);
                var capture = buttons.Single(button => button.name == "BattleCaptureButton");
                var retreat = buttons.Single(button => button.name == "BattleRetreatButton");
                var first = buttons.Single(button => button.name == "BattleMoveButton0");
                Assert.That(capture.interactable, Is.True);
                Assert.That(retreat.interactable, Is.True);
                var lowerLeft=buttons.Single(button=>button.name=="BattleMoveButton2");
                Assert.That(first.navigation.selectOnDown, Is.SameAs(lowerLeft));
                Assert.That(lowerLeft.navigation.selectOnUp,Is.SameAs(first));
                Assert.That(lowerLeft.navigation.selectOnDown,Is.SameAs(capture));
                Assert.That(capture.navigation.selectOnUp,Is.SameAs(lowerLeft));
                var items=buttons.Single(button=>button.name=="BattleItemsButton");
                Assert.That(retreat.navigation.selectOnLeft, Is.SameAs(items));
                Assert.That(items.navigation.selectOnLeft, Is.SameAs(capture));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
