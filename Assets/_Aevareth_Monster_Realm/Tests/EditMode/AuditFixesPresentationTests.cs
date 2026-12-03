using System;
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
        public void BattleMessagesNeverReopenTheCaptionBelowTheMonster()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var gilded = screen.GetComponent<GildedBattleView>();
                Assert.That(gilded, Is.Not.Null);
                var serialized = new SerializedObject(gilded);
                var caption = serialized.FindProperty("_message").objectReferenceValue as Text;
                var plate = serialized.FindProperty("_feedbackPlate").objectReferenceValue as Image;
                Assert.That(caption, Is.Not.Null);
                if (plate != null) plate.gameObject.SetActive(true);
                caption.gameObject.SetActive(true);
                caption.text = "Root Aegis";
                gilded.Apply();
                Assert.That(caption.gameObject.activeSelf, Is.False,
                    "A new skill name must not show an extra caption beneath the monster.");
                if (plate != null)
                    Assert.That(plate.gameObject.activeSelf, Is.False,
                        "The abandoned caption panel must remain hidden.");
                var setText = typeof(BattleScreen).GetMethod("SetText",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(setText, Is.Not.Null);
                setText.Invoke(screen, new object[] { caption, "Root Aegis absorbed a hit" });
                gilded.Apply();
                Assert.That(caption.gameObject.activeSelf, Is.False,
                    "Further battle guidance cannot reactivate the caption.");
                if (plate != null) Assert.That(plate.gameObject.activeSelf, Is.False);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void BattlePreviewKeepsOnePaintingPerDepthPlaneAndAnOpaqueBackdropBehindTheItemDrawer()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/flampio.asset");
                var enemy = map.EncounterPool[0];
                for (int repeat = 0; repeat < 3; repeat++) screen.PreviewBattle(map, enemy, player, true);
                var paintings = screen.GetComponentsInChildren<Image>()
                    .Where(image => image.enabled && image.sprite == map.BattleArt).ToArray();
                Assert.That(paintings.All(image => image.GetComponent<BattleBackdropMesh>() != null && !image.raycastTarget), Is.True);
                var planes = paintings.Select(image => image.GetComponent<BattleBackdropMesh>()).ToArray();
                Assert.That(planes.Select(plane => plane.Depth), Is.EquivalentTo(Enum.GetValues(typeof(BattleBackdropMesh.Plane))));
                Assert.That(planes.All(plane => plane.Painting == map.BattleArt), Is.True);
                var images = screen.GetComponentsInChildren<Image>(true).Where(image => image.name == "Battle Environment").ToArray();
                Assert.That(images, Has.Length.EqualTo(1), "Repeated previews must keep one fullscreen painting.");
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
