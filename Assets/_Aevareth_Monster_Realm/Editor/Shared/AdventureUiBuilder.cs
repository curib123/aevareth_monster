using System;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Shared native UI authoring for the reusable adventure scenes.</summary>
    internal static class AdventureUiBuilder
    {
        internal const string Root = "Assets/_Aevareth_Monster_Realm";
        internal static readonly Color Cyan = new Color(0.24f, 0.8f, 1f);
        internal static readonly Color Gold = new Color(1f, 0.83f, 0.49f);
        internal static readonly Color Navy = new Color(0.015f, 0.075f, 0.15f, 0.95f);
        private static Sprite _circle;
        internal static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                _circle = FantasyUiStyle.Sprite("Icons/States/state_node.png");
                return _circle;
            }
        }

        internal static Scene CreateScene(string name, out Canvas canvas, out RectTransform content, out Image background)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Navy;
            camera.cullingMask = 1 << 5;
            camera.allowHDR = camera.allowMSAA = false;
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = data.renderShadows = false;
            var go = new GameObject(name + " Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(PortraitFrame));
            go.layer = 5;
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            background = CreateImage(name + " Environment", go.transform, null);
            background.preserveAspect = true;
            Image shade = CreateImage("Atmospheric Shade", go.transform, null);
            Stretch(shade.rectTransform);
            shade.color = new Color(0.015f, 0.04f, 0.09f, 0.20f);
            content = CreateRect("Portrait Content", go.transform);
            Place(content, 540, 960, 1080, 1920);
            var frame = new SerializedObject(go.GetComponent<PortraitFrame>());
            frame.FindProperty("_background").objectReferenceValue = background.rectTransform;
            frame.FindProperty("_content").objectReferenceValue = content;
            frame.ApplyModifiedPropertiesWithoutUndo();
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(JourneyInputModule));
            ConfigureInput(events.GetComponent<JourneyInputModule>());
            return scene;
        }

        internal static Text Label(string name, Transform parent, string text, float x, float y,
            float width, float height, int size, bool heading = false)
        {
            Text label = CreateText(name, parent, text, size, FontStyle.Normal);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(14, size - 7);
            label.resizeTextMaxSize = size;
            label.color = new Color(0.93f, 0.97f, 1f);
            if (heading)
                label.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
            Place(label.rectTransform, x, y, width, height);
            return label;
        }

        internal static Image Panel(string name, Transform parent, float x, float y, float width, float height)
        {
            Image panel = CreateImage(name, parent, null);
            FantasyUiStyle.Panel(panel);
            Place(panel.rectTransform, x, y, width, height);
            return panel;
        }

        internal static Button Button(string name, Transform parent, string text, float x, float y, float width, float height)
        {
            Image panel = Panel(name, parent, x, y, width, height);
            panel.sprite = FantasyUiStyle.Sprite("Buttons/button_secondary.png");
            panel.raycastTarget = true;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, .96f, .86f);
            colors.pressedColor = new Color(1f, 0.83f, 0.49f);
            colors.selectedColor = new Color(1f, .96f, .86f);
            colors.disabledColor = new Color(0.3f, 0.38f, 0.45f, 0.65f);
            button.colors = colors;
            Label("Label", panel.transform, text, width * 0.5f, height * 0.5f, width - 20, height - 16, 30);
            return button;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
