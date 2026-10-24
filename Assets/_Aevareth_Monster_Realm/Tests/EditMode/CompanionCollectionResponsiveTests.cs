using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionCollectionResponsiveTests
    {
        private SceneSetup[] _previous;
        private Canvas _canvas;

        [SetUp]
        public void OpenHome()
        {
            _previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(
                "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity", OpenSceneMode.Single);
            _canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
        }

        [TearDown]
        public void RestoreScenes()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TestCase(1080, 1920, 540f, 960f, 1016f, 1856f)]
        [TestCase(1920, 1080, 960f, 540f, 571.5f, 1044f)]
        public void HomeCompanionModalUsesTheSafePortraitInsteadOfTheSavedEditorTransform(
            int width, int height, float centerX, float centerY, float panelWidth, float panelHeight)
        {
            CompanionCollectionView collection = _canvas.GetComponent<HomeScreen>().CollectionView;
            var panel = (RectTransform)collection.transform.Find("CompanionCollectionPanel");
            string baseline = "Saved panel scale " + panel.localScale + ", position " + panel.anchoredPosition + ".";
            Camera camera = _canvas.worldCamera;
            var target = new RenderTexture(width, height, 24);
            try
            {
                // Drive the owning layout in explicit canvas coordinates; a disabled
                // preview camera's native screen-space projection is not this contract.
                _canvas.renderMode = RenderMode.WorldSpace;
                var canvasRect = (RectTransform)_canvas.transform;
                canvasRect.sizeDelta = new Vector2(width, height);
                camera.targetTexture = target;
                collection.Open(null, string.Empty, Array.Empty<MonsterDefinition>(), null, null);
                _canvas.GetComponent<HomeHubScreen>().ApplyLayout();
                Canvas.ForceUpdateCanvases();

                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                Vector2 min = (Vector2)canvasRect.InverseTransformPoint(corners[0]) - canvasRect.rect.min;
                Vector2 max = (Vector2)canvasRect.InverseTransformPoint(corners[2]) - canvasRect.rect.min;
                Rect bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Assert.That(bounds.width, Is.EqualTo(panelWidth).Within(.05f), baseline);
                Assert.That(bounds.height, Is.EqualTo(panelHeight).Within(.05f), baseline);
                Assert.That(bounds.center.x, Is.EqualTo(centerX).Within(.05f), baseline);
                Assert.That(bounds.center.y, Is.EqualTo(centerY).Within(.05f), baseline);
            }
            finally
            {
                collection.Close();
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
            }
        }
    }
}
