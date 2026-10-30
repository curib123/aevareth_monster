using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AuditFixesPresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";

        [Test]
        public void LegacyBattlePreviewRestoresOneOpaqueFullscreenBackdropAndKeepsItBehindTheItemDrawer()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/flampio.asset");
                var enemy = map.EncounterPool[0];
                for (int repeat = 0; repeat < 3; repeat++) screen.PreviewBattle(map, enemy, player, true);
                Assert.That(screen.GetComponentsInChildren<Image>().Count(image=>image.enabled&&image.sprite==map.BattleArt),Is.EqualTo(1),"Render the arena painting once.");
                var images = screen.GetComponentsInChildren<Image>(true).Where(image => image.name == "Battle Environment").ToArray();
                Assert.That(images, Has.Length.EqualTo(1), "A saved scene missing its outer painting must recover once at the presentation boundary.");
                var backdrop = images[0];
                Assert.That(backdrop.sprite, Is.SameAs(map.BattleArt));
                Assert.That(backdrop.enabled && backdrop.gameObject.activeInHierarchy, Is.True);
                Assert.That(backdrop.color.a, Is.EqualTo(1));
                Assert.That(backdrop.raycastTarget, Is.False);
                Assert.That(backdrop.transform.GetSiblingIndex(), Is.LessThan(screen.transform.Find("Portrait Content").GetSiblingIndex()));
                var frame = new SerializedObject(screen.GetComponent<PortraitFrame>());
                Assert.That(frame.FindProperty("_background").objectReferenceValue, Is.SameAs(backdrop.rectTransform));
                var drawer = screen.GetComponent<BattleItemView>();
                drawer.Preview(new WorldSession(), new BattleState(player, enemy, false, 0));
                screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                Assert.That(drawer.IsOpen, Is.True);
                Assert.That(backdrop.enabled && backdrop.color.a > .99f, Is.True,
                    "Item targeting must retain the outer terrain when its foreground painting is hidden.");
                drawer.Close();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
