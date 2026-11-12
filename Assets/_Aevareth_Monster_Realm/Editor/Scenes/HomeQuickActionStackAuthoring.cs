using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Home layout pass: the Inventory icon leaves the header and stands directly above Rewards and Sleep in one vertical stack of
    /// identical icon-only buttons, the Coin and Crystal wallets get shorter (and wider, with the bag's old space), and the
    /// collection heading reads "Party Companion". Explicit, additive and idempotent: bindings, names and artwork are untouched.
    /// </summary>
    public static class HomeQuickActionStackAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        public const string StackName = "Home Quick Actions";
        public const string BagName = "Celestial Inventory Bag";
        public const string CollectionTitle = "Party Companion";
        /// <summary>One size for all three icons; Rewards and Sleep were 220x236 and 240x252.</summary>
        public static readonly Vector2 ButtonSize = new Vector2(188f, 200f);
        public const float Spacing = 8f, RightMargin = 44f;
        /// <summary>Share of the Home height the stack is centred in: above the companion plaque, below the header.</summary>
        public static readonly Vector2 StackBand = new Vector2(.545f, .895f);
        /// <summary>Share of the header height the wallets fill; they were .105 to .945.</summary>
        public static readonly Vector2 WalletBand = CelestialHeader.SharedWalletBand;

        [MenuItem("Tools/Aevareth/Project/Author Home Quick Action Stack")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var buttons = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Button>(true)).ToArray();
                var sleep = new SerializedObject(hub).FindProperty("_sleepButton").objectReferenceValue as Button;
                var rewards = buttons.FirstOrDefault(button => button.name == "Home Rewards Button");
                var header = hub.transform.GetComponentsInChildren<CelestialHeader>(true).FirstOrDefault(h => h.name == "Hub Header");
                if (sleep == null || rewards == null || header == null) throw new InvalidOperationException("The Home sleep, rewards or header is missing.");
                var bag = new SerializedObject(header).FindProperty("_bagButton").objectReferenceValue as Button;
                if (bag == null) throw new InvalidOperationException("The Home header has no inventory button.");

                var stack = BuildStack(sleep.transform.parent.name == StackName ? sleep.transform.parent.parent : sleep.transform.parent, sleep.transform);
                bag.transform.SetParent(stack, false);
                rewards.transform.SetParent(stack, false);
                sleep.transform.SetParent(stack, false);
                bag.transform.SetSiblingIndex(0); rewards.transform.SetSiblingIndex(1); sleep.transform.SetSiblingIndex(2);
                foreach (var button in new[] { bag, rewards, sleep }) Size(button);
                IconOnly(bag, "Celestial Action Icon");

                // Compact wallets on every header Home owns, so the Codex header matches the Home header.
                foreach (var each in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var data = new SerializedObject(each);
                    data.FindProperty("_walletBand").vector2Value = WalletBand;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    each.RefreshAvatar();
                }

                var heading = hub.transform.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.name == "Rest Collection Heading");
                if (heading == null) throw new InvalidOperationException("The Home collection heading is missing.");
                heading.text = CollectionTitle;

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeQuickActionStackAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        private static RectTransform BuildStack(Transform hub, Transform beside)
        {
            var existing = hub.Find(StackName) as RectTransform;
            if (existing == null)
            {
                var go = new GameObject(StackName, typeof(RectTransform), typeof(VerticalLayoutGroup));
                go.layer = hub.gameObject.layer;
                go.transform.SetParent(hub, false);
                go.transform.SetSiblingIndex(beside.GetSiblingIndex());
                existing = (RectTransform)go.transform;
            }
            existing.anchorMin = new Vector2(1f, StackBand.x); existing.anchorMax = new Vector2(1f, StackBand.y);
            existing.pivot = new Vector2(1f, .5f);
            existing.anchoredPosition = new Vector2(-RightMargin, 0f);
            existing.sizeDelta = new Vector2(ButtonSize.x, 0f);
            var layout = existing.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = Spacing;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childScaleWidth = layout.childScaleHeight = false;
            return existing;
        }

        private static void Size(Button button)
        {
            var element = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = ButtonSize.x;
            element.minHeight = element.preferredHeight = ButtonSize.y;
        }

        /// <summary>The same icon-only treatment Rewards and Sleep use: no plate, the icon is the tap target.</summary>
        private static void IconOnly(Button button, string iconName)
        {
            var icon = button.transform.Find(iconName)?.GetComponent<Image>();
            if (icon == null) throw new InvalidOperationException(button.name + " has no " + iconName + ".");
            var plate = button.GetComponent<Image>();
            if (plate != null) { plate.enabled = false; plate.raycastTarget = false; }
            icon.raycastTarget = true;
            button.targetGraphic = icon;
            icon.rectTransform.anchorMin = new Vector2(.1f, .1f); icon.rectTransform.anchorMax = new Vector2(.9f, .9f);
            icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
        }
    }
}
