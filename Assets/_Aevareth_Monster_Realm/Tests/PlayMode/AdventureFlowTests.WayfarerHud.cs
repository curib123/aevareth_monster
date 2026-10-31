using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator CoursePauseButtonsReceivePointerInputAndCodexReturnsToCourse()
        {
            float initialScale = Time.timeScale;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return OpenMap();
                var screen = CurrentMapScreen();
                var pause = CoursePauseButton("Pause Button");
                AssertReceivesPointer(pause);
                yield return Click(pause);
                Assert.That(screen.IsModalOpen, Is.True);
                Assert.That(Time.timeScale, Is.Zero);

                var home = CoursePauseButton("Home");
                var atlas = CoursePauseButton("Adventure");
                var codexButton = CoursePauseButton("Codex");
                yield return WaitForRaycastDepth(home);
                foreach (Button button in new[] { home, atlas, codexButton })
                {
                    Assert.That(button.GetComponentsInChildren<Text>(true), Is.Empty, "Pause destinations use icons only.");
                    AssertReceivesPointer(button);
                }

                yield return Click(codexButton);
                var codex = SceneComponent<MonsterCodexView>();
                Assert.That(codex.IsOpen, Is.True, "The pointer route must open the existing Codex.");
                Assert.That(Time.timeScale, Is.EqualTo(initialScale));
                yield return PressCollectionKey(Key.Escape);
                yield return WaitFor(() => !codex.IsOpen && !screen.IsModalOpen, "Closing Codex returns control to the course.");
                Assert.That(screen.IsPlatformerOpen, Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(pause.gameObject));
                AssertReceivesPointer(pause);

                yield return Click(pause);
                yield return WaitForRaycastDepth(CoursePauseButton("Adventure"));
                AssertReceivesPointer(CoursePauseButton("Adventure"));
                yield return Click(CoursePauseButton("Adventure"));
                Assert.That(screen.IsWorldSelectionOpen, Is.True, "Adventure opens the Atlas.");
                Assert.That(screen.IsPlatformerOpen, Is.False);
            }
            finally { Time.timeScale = initialScale; }
        }

        private static Button CoursePauseButton(string name) => SceneComponent<PlatformerAdventureView>()
            .GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        private static IEnumerator WaitForRaycastDepth(Button button)
        {
            // Newly enabled graphics receive raycast depth after a canvas render frame.
            float deadline = Time.realtimeSinceStartup + 2f;
            while (button.GetComponent<Image>().depth < 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        private static void AssertReceivesPointer(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            var image = button.GetComponent<Image>();
            string diagnostic = " point=" + position + " screen=" + Screen.width + "x" + Screen.height +
                " rect=" + rect.rect + " lossyScale=" + rect.lossyScale + " canvas=" + canvas.name +
                " mode=" + canvas.renderMode + " rootMode=" + canvas.rootCanvas.renderMode +
                " camera=" + (canvas.worldCamera != null ? canvas.worldCamera.name : "null") +
                " active=" + button.gameObject.activeInHierarchy + " image=" + image.isActiveAndEnabled +
                " raycast=" + image.raycastTarget + " culled=" + image.canvasRenderer.cull +
                " depth=" + image.depth + " graphicCanvas=" + (image.canvas != null ? image.canvas.name : "null") +
                " contains=" + RectTransformUtility.RectangleContainsScreenPoint(rect, position, null) +
                " imageRaycast=" + image.Raycast(position, null) +
                " groups=" + string.Join(",", button.GetComponentsInParent<CanvasGroup>(true)
                    .Select(group => group.name + ":" + group.blocksRaycasts + ":" + group.alpha)) +
                " raycasters=" + string.Join(",", UnityEngine.Object.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None)
                    .Select(raycaster => raycaster.name + ":" + raycaster.isActiveAndEnabled)) +
                " canvasRect=" + ((RectTransform)canvas.transform).rect;
            TestContext.WriteLine(button.name + diagnostic);
            Assert.That(hits, Is.Not.Empty, button.name + " must receive a UI raycast." + diagnostic);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button),
                button.name + " must be above the active scene controls; top hit: " + hits[0].gameObject.name);
        }
    }
}
