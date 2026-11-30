using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The tutorial's "skip?" confirmation must draw over everything it can appear on, including the Battle monsters' sprites.</summary>
    public sealed class TutorialSkipDialogSortingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/";
        private const int StoryDialogueOrder = 31500; // The guide's own dialogue is hidden while the skip dialog is asked.

        [TestCase("Battle/Battle.unity")]
        [TestCase("Home/Home.unity")]
        public void SkipDialogOverridesSortingAndDrawsAboveEveryOtherCanvasAndSprite(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + path);
            try
            {
                var roots = scene.GetRootGameObjects();
                var dialog = roots.SelectMany(root => root.GetComponentsInChildren<SaveDialog>(true)).Single(item => item.name == "Tutorial Skip Dialog");
                var canvas = dialog.GetComponent<Canvas>();
                var fields = new SerializedObject(canvas);
                Assert.That(fields.FindProperty("m_OverrideSorting").boolValue, Is.True,
                    "Without Override Sorting the authored order is ignored and the Battle monsters' sprites draw over the dialog.");
                int others = roots.SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).Where(item => item != canvas)
                    .Select(item => item.sortingOrder)
                    .Concat(roots.SelectMany(root => root.GetComponentsInChildren<Renderer>(true)).Select(item => item.sortingOrder))
                    .Where(order => order < StoryDialogueOrder).DefaultIfEmpty(0).Max();
                Assert.That(canvas.sortingOrder, Is.GreaterThan(others), path);
                Assert.That(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>(), Is.Not.Null, "A nested override canvas needs its own raycaster.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
