using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class NavigationArtworkPointerTests
    {
        [UnityTest]
        public IEnumerator CourseDestinationIconsKeepFullPointerTargets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var fields = new SerializedObject(prefab.GetComponent<PlatformerAdventureView>());
            var root = new GameObject("Navigation pointer test", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var existing = EventSystem.current;
            var eventRoot = existing == null ? new GameObject("Navigation event system", typeof(EventSystem)) : null;
            var eventSystem = existing != null ? existing : eventRoot.GetComponent<EventSystem>();
            try
            {
                string[] names = { "_homeButton", "_worldsButton", "_codexButton" };
                var buttons = new List<Button>();
                for (int i = 0; i < names.Length; i++)
                {
                    var template = (Button)fields.FindProperty(names[i]).objectReferenceValue;
                    var button = Object.Instantiate(template, root.transform);
                    button.gameObject.SetActive(true);
                    var rect = (RectTransform)button.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                    rect.anchoredPosition = new Vector2((i - 1) * 160f, 0f);
                    rect.sizeDelta = new Vector2(120f, 120f);
                    buttons.Add(button);
                }
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    Vector2 point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                    var pointer = new PointerEventData(eventSystem) { position = point, button = PointerEventData.InputButton.Left };
                    var hits = new List<RaycastResult>();
                    eventSystem.RaycastAll(pointer, hits);
                    Assert.That(hits.Any(hit => hit.gameObject == button.gameObject), Is.True, button.name + " must retain its pointer target.");
                    bool clicked = false;
                    button.onClick.AddListener(() => clicked = true);
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    Assert.That(clicked, Is.True, button.name + " must still invoke its action.");
                }
            }
            finally
            {
                Object.Destroy(root);
                if (eventRoot != null) Object.Destroy(eventRoot);
            }
        }
    }
}
