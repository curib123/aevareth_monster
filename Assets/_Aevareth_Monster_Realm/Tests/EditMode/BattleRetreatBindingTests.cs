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
                Assert.That(modal.transform.GetSiblingIndex(), Is.EqualTo(screen.transform.childCount - 1));
                Assert.That(modal.GetComponent<Image>().raycastTarget, Is.True);
                Assert.That(modal.GetComponent<Image>().color.a, Is.GreaterThan(0f));
                Assert.That(yes, Is.Not.Null);
                Assert.That(no, Is.Not.Null);
                Assert.That(yes.transform.IsChildOf(modal.transform) && no.transform.IsChildOf(modal.transform), Is.True);
                Assert.That(modal.GetComponentsInChildren<Text>(true).Any(text => text.text == "Are you sure you want to retreat?"), Is.True);
                var result = (GameObject)fields.FindProperty("_resultPanel").objectReferenceValue;
                Assert.That(screen.GetComponentsInChildren<Canvas>(true).Where(canvas => canvas != screen.GetComponent<Canvas>() && canvas.overrideSorting),
                    Is.EquivalentTo(new[] { result.GetComponent<Canvas>() }));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
