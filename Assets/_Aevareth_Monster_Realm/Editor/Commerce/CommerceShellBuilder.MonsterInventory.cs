using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class CommerceShellBuilder
    {
        [MenuItem("Tools/Aevareth/Commerce/Author Companion Item Artwork")]
        public static void AuthorCompanionItemArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                bool changed = false;
                foreach (var view in root.GetComponentsInChildren<InventoryShopView>(true)) changed |= AuthorItemTargetRow(view);
                if (changed && PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save companion item artwork.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity", Root + "/Scenes/Battle/Battle.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    bool changed = false;
                    foreach (var view in scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<InventoryShopView>(true)))
                        changed |= AuthorItemTargetRow(view);
                    if (changed && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                }
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
        }

        private static bool AuthorItemTargetRow(InventoryShopView view)
        {
            var data = new SerializedObject(view);
            var target = data.FindProperty("_targetTemplate").objectReferenceValue as Button;
            if (target == null) throw new InvalidOperationException("Keep the authored companion target template.");
            if (target.transform.Find("Target Artwork") != null) return false;
            var label = target.GetComponentInChildren<Text>(true);
            CommerceUi.Art("Target Artwork", target.transform, null, .025f, .06f, .26f, .94f);
            CommerceUi.Region(label.rectTransform, .29f, .06f, .97f, .94f);
            label.alignment = TextAnchor.MiddleLeft; label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.fontSize = label.resizeTextMaxSize = 30; label.resizeTextMinSize = 24;
            data.FindProperty("_monsterItemRowHeight").floatValue = 180f;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        [MenuItem("Tools/Aevareth/Commerce/Author Companion Item Inventory")]
        public static void AuthorMonsterItemInventory()
        {
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The existing Commerce theme is required.");

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory = root.GetComponentsInChildren<InventoryShopView>(true).Single(view => view.UsesCleanInventory);
                var fields = new SerializedObject(inventory);
                if (fields.FindProperty("_monsterItemPanel").objectReferenceValue != null) return;
                var sheet = fields.FindProperty("_detailTemplate").objectReferenceValue as RectTransform;
                var open = sheet?.Find("Choose Item Target")?.GetComponent<Button>();
                var close = sheet?.Find("Close Inventory Item")?.GetComponent<Button>();
                var fullBounds = sheet?.Find("Inventory Close Bounds") as RectTransform;
                if (open == null || close == null || fullBounds == null || fields.FindProperty("_targetTemplate").objectReferenceValue == null)
                    throw new InvalidOperationException("The saved Inventory must have its existing target controls and row template.");

                var splitBounds = CommerceUi.Rect("Inventory Companion Item Close Bounds", sheet, .06f, .04f, .48f, .135f);
                var panel = CommerceUi.Surface("Inventory Companion Item Use", sheet, theme).transform;
                var title = CommerceUi.Text("Inventory Companion Item Title", panel, string.Empty, theme, .07f, .86f, .93f, .97f, 54, true);
                var targets = CommerceUi.Scroll("Inventory Companion Item Targets", panel, .075f, .226f, .925f, .843f, out _);
                var summary = CommerceUi.Text("Inventory Companion Item Summary", panel, string.Empty, theme, .065f, .135f, .935f, .216f, 31);
                var back = CommerceUi.Button("Back from Companion Item", panel, "Back", theme, .06f, .039f, .475f, .126f, null, false, 38);
                var confirm = CommerceUi.Button("Confirm Companion Item Use", panel, "Confirm use", theme, .525f, .039f, .94f, .126f, null, true, 38);
                open.GetComponentInChildren<Text>(true).text = "Use";
                panel.gameObject.SetActive(false);

                Set(fields, "_monsterItemPanel", panel.gameObject);
                Set(fields, "_monsterItemTargets", targets);
                Set(fields, "_monsterItemOpen", open);
                Set(fields, "_monsterItemBack", back);
                Set(fields, "_monsterItemConfirm", confirm);
                Set(fields, "_inventoryItemClose", close);
                Set(fields, "_inventoryItemFullCloseBounds", fullBounds);
                Set(fields, "_inventoryItemSplitCloseBounds", splitBounds);
                Set(fields, "_monsterItemTitle", title);
                Set(fields, "_monsterItemSummary", summary);
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("The shared Inventory companion item controls could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
