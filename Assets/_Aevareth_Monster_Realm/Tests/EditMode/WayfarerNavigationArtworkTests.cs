using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class WayfarerNavigationArtworkTests
    {
        [Test]
        public void BattleItemButtonUsesTheSharedInventoryArtwork()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
            try
            {
                var button=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Button>(true))
                    .Single(item=>item.name=="BattleItemsButton");
                var icon=button.transform.Find("Action Artwork").GetComponent<Image>();
                Assert.That(icon.sprite,Is.Not.Null);
                Assert.That(icon.sprite.name,Is.EqualTo("header_inventory"));
                Assert.That(icon.raycastTarget,Is.False);
                Assert.That(button.targetGraphic,Is.Not.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void CoursePauseButtonsUseVisibleMatchingArtworkAndSeparateHitTargets()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var view=prefab.GetComponent<PlatformerAdventureView>();
            var fields=new SerializedObject(view);
            var pairs=new[]{("_homeButton","nav_art_home"),("_worldsButton","nav_art_adventure"),("_codexButton","nav_art_codex")};
            foreach(var pair in pairs)
            {
                var button=(Button)fields.FindProperty(pair.Item1).objectReferenceValue;
                var image=button.transform.Find("Icon").GetComponent<Image>();
                Assert.That(image.sprite,Is.Not.Null,pair.Item1);
                Assert.That(image.sprite.name,Is.EqualTo(pair.Item2));
                Assert.That(image.color,Is.EqualTo(Color.white));
                Assert.That(image.raycastTarget,Is.False);
                Assert.That(button.targetGraphic,Is.SameAs(button.GetComponent<Image>()));
                Assert.That(button.targetGraphic.raycastTarget,Is.True);
                Assert.That(button.GetComponent<Image>().color.a,Is.Zero);
            }
        }
    }
}
