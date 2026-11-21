using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit presentation edits for the existing Home Sleep and Rewards controls.</summary>
    public static class HomeIconOnlyControlsAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        public const string RewardsIconPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Commerce/Items/home-rewards.png";
        /// <summary>20% smaller than the full-rect icon, centered in its button.</summary>
        private static readonly Vector2 IconInsetMin = new Vector2(.1f, .1f);
        private static readonly Vector2 IconInsetMax = new Vector2(.9f, .9f);
        /// <summary>Same right-edge anchor and X offset the Sleep control already used; only Y moves, down to just above the companion health panel.</summary>
        private static readonly Vector2 SleepPosition = new Vector2(-144f, -158.8f);
        /// <summary>Shares the Sleep control's right-edge anchor and X offset so Rewards stacks directly above it.</summary>
        private static readonly Vector2 RewardsPosition = new Vector2(-144f, 113.2f);

        [MenuItem("Tools/Aevareth/Project/Make Home Sleep And Rewards Icon Only")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var sleep = fields.FindProperty("_sleepButton").objectReferenceValue as Button;
                var rewards = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == "Home Rewards Button");
                if (sleep == null || rewards == null) throw new InvalidOperationException("The Home sleep or rewards control is missing.");
                Strip(sleep, "Sleep Icon", "Sleep Action", "Sleep Glyph");
                Strip(rewards, "Rewards Icon", "Rewards Label");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeIconOnlyControlsAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        /// <summary>Assigns only the dedicated Home reward icon; wallets, reward currency and control geometry stay authored.</summary>
        [MenuItem("Tools/Aevareth/Project/Apply Home Rewards Artwork")]
        public static void ApplyRewardsArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RewardsIconPath);
            if (sprite == null) throw new InvalidOperationException("The imported Home Rewards icon is required.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).Single();
                var icon = view.Launcher != null ? view.Launcher.transform.Find("Rewards Icon")?.GetComponent<Image>() : null;
                if (icon == null) throw new InvalidOperationException("The existing Home Rewards launcher icon is missing.");
                if (icon.sprite == sprite) return;
                icon.sprite = sprite;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home Rewards artwork.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Removes the leftover gilded border behind the icon-only Sleep and Rewards buttons, shrinks both
        /// icons by 20%, and stacks them (Rewards above Sleep) directly above the companion health panel
        /// (additive, idempotent, bindings untouched).</summary>
        [MenuItem("Tools/Aevareth/Project/Fit Home Sleep And Rewards Icons Above Health Panel")]
        public static void FitAboveHealthPanel()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var sleep = fields.FindProperty("_sleepButton").objectReferenceValue as Button;
                var rewards = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == "Home Rewards Button");
                if (sleep == null || rewards == null) throw new InvalidOperationException("The Home sleep or rewards control is missing.");
                // The icons now live in the Home quick-action stack, which owns their size and position.
                if (sleep.transform.parent.name == HomeQuickActionStackAuthoring.StackName) return;
                var sleepRect = (RectTransform)sleep.transform;
                var rewardsRect = (RectTransform)rewards.transform;
                var sleepIcon = sleep.transform.Find("Sleep Icon") as RectTransform;
                var rewardsIcon = rewards.transform.Find("Rewards Icon") as RectTransform;
                var sleepOrnament = sleep.transform.Find("Gilded Ornament");
                var rewardsOrnament = rewards.transform.Find("Gilded Ornament");
                if (sleepIcon == null || rewardsIcon == null || sleepOrnament == null || rewardsOrnament == null)
                    throw new InvalidOperationException("The Home sleep or rewards icon presentation is incomplete.");

                bool applied = !sleepOrnament.gameObject.activeSelf && !rewardsOrnament.gameObject.activeSelf &&
                    sleepIcon.anchorMin == IconInsetMin && sleepIcon.anchorMax == IconInsetMax &&
                    rewardsIcon.anchorMin == IconInsetMin && rewardsIcon.anchorMax == IconInsetMax &&
                    sleepRect.anchoredPosition == SleepPosition &&
                    rewardsRect.anchorMin.x == 1f && rewardsRect.anchoredPosition == RewardsPosition;
                if (applied) return;

                sleepOrnament.gameObject.SetActive(false);
                rewardsOrnament.gameObject.SetActive(false);
                sleepIcon.anchorMin = IconInsetMin; sleepIcon.anchorMax = IconInsetMax;
                rewardsIcon.anchorMin = IconInsetMin; rewardsIcon.anchorMax = IconInsetMax;
                sleepRect.anchoredPosition = SleepPosition;
                rewardsRect.anchorMin = new Vector2(1f, rewardsRect.anchorMin.y);
                rewardsRect.anchorMax = new Vector2(1f, rewardsRect.anchorMax.y);
                rewardsRect.anchoredPosition = RewardsPosition;

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeIconOnlyControlsAuthoring.FitAboveHealthPanelBatch</summary>
        public static void FitAboveHealthPanelBatch() => FitAboveHealthPanel();

        private static void Strip(Button button, string iconName, params string[] labelNames)
        {
            var icon = button.transform.Find(iconName)?.GetComponent<Image>();
            if (icon == null) throw new InvalidOperationException(button.name + " has no " + iconName + ".");
            var plate = button.GetComponent<Image>();
            if (plate != null)
            {
                plate.enabled = false;   // no panel; the button taps through the icon
                plate.raycastTarget = false;
            }
            icon.raycastTarget = true;
            button.targetGraphic = icon;
            CommerceUi.Region(icon.rectTransform, 0f, 0f, 1f, 1f);
            foreach (var name in labelNames)
            {
                var label = button.transform.Find(name)?.GetComponent<Text>();
                if (label != null) label.enabled = false;
            }
        }
    }
}
