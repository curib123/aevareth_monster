using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class CommerceShellBuilder
    {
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

        /// <summary>Gives the saved Inventory's companion row its artwork, identity and experience track. Additive and idempotent.</summary>
        [MenuItem("Tools/Aevareth/Commerce/Author Companion Item Target Rows")]
        public static void AuthorCompanionItemTargetRows()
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
                var template = fields.FindProperty("_targetTemplate").objectReferenceValue as Button;
                if (template == null || fields.FindProperty("_monsterItemPanel").objectReferenceValue == null)
                    throw new InvalidOperationException("Run Author Companion Item Inventory first: the saved Inventory needs its companion item panel and row template.");
                if (template.GetComponent<MonsterItemTargetRow>() != null) return;
                MonsterItemTargetRow.Author(template, theme);
                fields.FindProperty("_monsterItemRowHeight").floatValue = 150f;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("The companion item rows could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
