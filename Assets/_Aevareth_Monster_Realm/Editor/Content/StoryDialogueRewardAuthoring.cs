using System;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds reward icon sockets to the existing shared dialogue, preserving its authored hierarchy.</summary>
    public static class StoryDialogueRewardAuthoring
    {
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogue.prefab";

        [MenuItem("Tools/Aevareth/Story/Author Treasure Reward Icons")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("The shared dialogue prefab is missing.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponent<StoryDialogueView>();
                if (view == null) throw new InvalidOperationException("Preserve the existing shared dialogue owner.");
                var fields = new SerializedObject(view);
                var existing = fields.FindProperty("_rewardRoot").objectReferenceValue as GameObject;
                if (existing != null)
                {
                    if (fields.FindProperty("_rewardIcons").arraySize != 3 || fields.FindProperty("_rewardLabels").arraySize != 3)
                        throw new InvalidOperationException("Preserve the customized reward sockets for review.");
                    return;
                }
                var panel = fields.FindProperty("_panel").objectReferenceValue as RectTransform;
                var source = fields.FindProperty("_indicator").objectReferenceValue as Text;
                var theme = CommerceUiTheme.Load();
                if (panel == null || source == null || theme == null || theme.Coin == null || panel.Find("Treasure Reward Icons") != null)
                    throw new InvalidOperationException("The existing dialogue needs its panel, typography and coin artwork bindings.");
                var rewards = Rect("Treasure Reward Icons", panel, new Vector2(.04f, .19f), new Vector2(.96f, .78f));
                var layout = rewards.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 18; layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = true; layout.childControlHeight = true;
                layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;
                var icons = fields.FindProperty("_rewardIcons"); var labels = fields.FindProperty("_rewardLabels");
                icons.arraySize = labels.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    var slot = Rect("Reward " + (i + 1), rewards, Vector2.zero, Vector2.one);
                    var element = slot.gameObject.AddComponent<LayoutElement>(); element.flexibleWidth = 1; element.minWidth = 0;
                    var iconRect = Rect("Item Icon", slot, new Vector2(.25f, .46f), new Vector2(.75f, 1));
                    var icon = iconRect.gameObject.AddComponent<Image>(); icon.preserveAspect = true; icon.raycastTarget = false;
                    icon.sprite = theme.Coin;
                    var labelRect = Rect("Quantity and Item", slot, Vector2.zero, new Vector2(1, .46f));
                    var label = labelRect.gameObject.AddComponent<Text>();
                    label.font = source.font; label.fontSize = 23; label.fontStyle = FontStyle.Bold;
                    label.color = source.color; label.alignment = TextAnchor.UpperCenter;
                    label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Overflow;
                    label.raycastTarget = false;
                    icons.GetArrayElementAtIndex(i).objectReferenceValue = icon;
                    labels.GetArrayElementAtIndex(i).objectReferenceValue = label;
                }
                rewards.gameObject.SetActive(false);
                fields.FindProperty("_rewardRoot").objectReferenceValue = rewards.gameObject;
                fields.FindProperty("_rewardPanelSize").vector2Value = new Vector2(780, 310);
                fields.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved || AssetDatabase.AssetPathToGUID(PrefabPath) != guid)
                    throw new InvalidOperationException("The existing dialogue GUID must survive reward authoring.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
