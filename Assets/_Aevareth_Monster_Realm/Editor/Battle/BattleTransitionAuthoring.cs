using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicitly adds the battle transition to the existing loading prefab.</summary>
    public static class BattleTransitionAuthoring
    {
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/GildedLoading.prefab";

        [MenuItem("Tools/Aevareth/Project/Author Battle Iris")]
        public static void AuthorBattleIris()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("The existing loading prefab is missing.");
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null) throw new InvalidOperationException("The existing loading prefab could not be opened.");
            try
            {
                Configure(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved || AssetDatabase.AssetPathToGUID(PrefabPath) != guid)
                    throw new InvalidOperationException("The loading prefab could not be saved with its original GUID.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static void Configure(GameObject root)
        {
            var owner = root != null ? root.GetComponent<GildedLoadingScreen>() : null;
            var backdrop = root != null ? root.transform.Find("Loading Backdrop") : null;
            var portrait = root != null ? root.transform.Find("Loading Portrait") : null;
            if (owner == null || backdrop == null || portrait == null || backdrop.GetSiblingIndex() >= portrait.GetSiblingIndex())
                throw new InvalidOperationException("The existing loading owner, backdrop or portrait is missing or reordered.");
            if (root.transform.Find("Battle Iris") != null)
                throw new InvalidOperationException("The battle iris already exists; edit the authored prefab instead.");
            var data = new SerializedObject(owner);
            foreach (string field in new[] { "_irisGraphic", "_irisFade", "_irisLoadingGroup", "_irisBackdrop" })
                if (data.FindProperty(field) == null) throw new InvalidOperationException("The loading presenter is missing " + field + ".");
            var loadingGroup = portrait.GetComponent<CanvasGroup>();
            if (loadingGroup == null) loadingGroup = portrait.gameObject.AddComponent<CanvasGroup>();
            var iris = new GameObject("Battle Iris", typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasGroup), typeof(BattleIrisGraphic));
            iris.layer = root.layer;
            var rect = (RectTransform)iris.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            rect.SetSiblingIndex(backdrop.GetSiblingIndex() + 1);
            var graphic = iris.GetComponent<BattleIrisGraphic>();
            graphic.raycastTarget = true;
            var fade = iris.GetComponent<CanvasGroup>();
            iris.SetActive(false);
            data.FindProperty("_irisGraphic").objectReferenceValue = graphic;
            data.FindProperty("_irisFade").objectReferenceValue = fade;
            data.FindProperty("_irisLoadingGroup").objectReferenceValue = loadingGroup;
            data.FindProperty("_irisBackdrop").objectReferenceValue = backdrop.gameObject;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
