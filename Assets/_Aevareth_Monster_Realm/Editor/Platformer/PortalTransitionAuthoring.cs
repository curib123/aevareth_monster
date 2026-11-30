using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicitly authors the passage transition overlay prefab. An existing prefab keeps its Inspector tuning.</summary>
    public static class PortalTransitionAuthoring
    {
        public const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/PortalTransition.prefab";
        // Above the arrival card (31000), the tutorial arrow and the skip dialog; below the loading screen (32000).
        private const int SortingOrder = 31500;

        [MenuItem("Tools/Aevareth/Platformer/Author Portal Transition")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            var root = new GameObject("Portal Transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(PortalTransitionPresenter));
            try
            {
                root.layer = LayerMask.NameToLayer("UI");
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = SortingOrder;
                // The same scaling as the loading overlay, so sizes read alike on every phone.
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = .5f;

                var vortex = new GameObject("Portal Vortex", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortalVortexGraphic));
                vortex.layer = root.layer;
                var rect = (RectTransform)vortex.transform;
                rect.SetParent(root.transform, false);
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                var graphic = vortex.GetComponent<PortalVortexGraphic>();
                graphic.raycastTarget = true;

                var presenter = new SerializedObject(root.GetComponent<PortalTransitionPresenter>());
                presenter.FindProperty("_vortex").objectReferenceValue = graphic;
                presenter.FindProperty("_fade").objectReferenceValue = root.GetComponent<CanvasGroup>();
                presenter.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new InvalidOperationException("The portal transition prefab could not be saved.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
