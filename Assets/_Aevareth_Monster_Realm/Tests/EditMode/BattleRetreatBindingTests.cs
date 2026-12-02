using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleRetreatBindingTests
    {
        [Test]
        public void SavedRetreatConfirmationCoversBattleAndBindsItsOwnControls()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var fields = new SerializedObject(screen);
                var modal = (GameObject)fields.FindProperty("_retreatConfirmation").objectReferenceValue;
                var yes = (Button)fields.FindProperty("_retreatYes").objectReferenceValue;
                var no = (Button)fields.FindProperty("_retreatNo").objectReferenceValue;
                Assert.That(modal, Is.Not.Null);
                Assert.That(modal.activeSelf, Is.False);
                Assert.That(modal.transform.parent, Is.SameAs(screen.transform));
                var coverage = (RectTransform)modal.transform;
                Assert.That(coverage.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(coverage.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(coverage.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(coverage.offsetMax, Is.EqualTo(Vector2.zero));
                var rootCanvas = screen.GetComponent<Canvas>();
                var modalCanvas = modal.GetComponent<Canvas>();
                Assert.That(modalCanvas, Is.Not.Null);
                Assert.That(modalCanvas.overrideSorting, Is.True);
                Assert.That(modalCanvas.sortingOrder, Is.GreaterThan(rootCanvas.sortingOrder));
                Assert.That(modal.GetComponent<GraphicRaycaster>(), Is.Not.Null);
                Assert.That(modal.GetComponent<Image>().raycastTarget, Is.True);
                Assert.That(modal.GetComponent<Image>().color.a, Is.GreaterThan(0f));
                Assert.That(yes, Is.Not.Null);
                Assert.That(no, Is.Not.Null);
                Assert.That(yes.transform.IsChildOf(modal.transform) && no.transform.IsChildOf(modal.transform), Is.True);
                Assert.That(modal.GetComponentsInChildren<Text>(true).Any(text => text.text == "Are you sure you want to retreat?"), Is.True);
                foreach (string name in new[] { "Battle Party Sheet", "Battle Items Drawer" })
                {
                    var lower = screen.GetComponentsInChildren<Canvas>(true).Single(canvas => canvas.name == name);
                    Assert.That(modalCanvas.sortingLayerID, Is.EqualTo(lower.sortingLayerID), name);
                    Assert.That(modalCanvas.sortingOrder, Is.GreaterThan(lower.sortingOrder), name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
