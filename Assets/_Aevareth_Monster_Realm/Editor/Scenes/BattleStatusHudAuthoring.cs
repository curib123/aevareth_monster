using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static class BattleStatusHudAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string RowName = "Battle Status Indicators";
        private const float StatusMarkSize = 84f;
        private const float StatusRowHeight = 92f;

        [MenuItem("Tools/Aevareth/Battle/Author Health Effect Indicators")]
        public static void ApplyBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");

            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var screen = FindScreen(scene);
                var panels = Panels(screen);
                bool changed = AuthorRow(panels[0], false) | AuthorRow(panels[1], true);
                var content = screen.transform.Find("Portrait Content");
                foreach (string name in new[] { "PlayerBattleStatus", "EnemyBattleStatus", "PlayerConditionIndicator", "EnemyConditionIndicator" })
                {
                    var label = content.Find(name);
                    if (label == null) continue;
                    Object.DestroyImmediate(label.gameObject);
                    changed = true;
                }
                if (!changed) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Battle status indicators.");
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }
        }

        public static bool HasSavedBindings()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var panels = Panels(FindScreen(scene));
                return panels.All(panel => panel != null && panel.StatusIndicators != null &&
                    panel.StatusIndicators.transform.parent == panel.transform &&
                    panel.StatusIndicators.Buff?.UnitSprite != null && panel.StatusIndicators.Debuff?.UnitSprite != null &&
                    panel.StatusIndicators.Shield?.UnitSprite != null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static BattleScreen FindScreen(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();

        private static MonsterHealthPanel[] Panels(BattleScreen screen)
        {
            var fields = new SerializedObject(screen);
            return new[] { "_playerHealthPanel", "_enemyHealthPanel" }
                .Select(side => fields.FindProperty(side).objectReferenceValue as MonsterHealthPanel).ToArray();
        }

        private static bool AuthorRow(MonsterHealthPanel panel, bool enemy)
        {
            if (panel == null || panel.NameLabel == null || panel.HealthLabel == null)
                throw new InvalidOperationException("Both authored battle health panels are required.");
            if (panel.StatusIndicators != null) return ApplyRowSize(panel.StatusIndicators, enemy);
            if (panel.transform.Find(RowName) != null)
                throw new InvalidOperationException("An unbound status row already exists.");

            var theme = CommerceUiTheme.Load();
            if (theme?.SkillRoles == null || theme.SkillRoles.Length <= (int)SkillRole.Debuff)
                throw new InvalidOperationException("The authored role artwork is required.");
            var old = panel.transform.Find("Battle Effect Icon");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var name = panel.NameLabel.rectTransform;
            name.anchorMax = new Vector2(.955f, name.anchorMax.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(name);

            var row = new GameObject(RowName, typeof(RectTransform), typeof(BattleStatusIndicatorRow));
            row.layer = panel.gameObject.layer;
            var rect = (RectTransform)row.transform;
            rect.SetParent(panel.transform, false);
            rect.anchorMin = new Vector2(.04f, enemy ? 0f : 1f);
            rect.anchorMax = new Vector2(.96f, rect.anchorMin.y);
            rect.pivot = Vector2.one * .5f;
            ApplyRowSize(row.GetComponent<BattleStatusIndicatorRow>(), enemy);
            var groupFields = new SerializedObject(row.GetComponent<BattleStatusIndicatorRow>());
            Group("_buff", "Buff", SkillRole.Buff, new Color(.72f, .96f, .63f));
            Group("_debuff", "Debuff", SkillRole.Debuff, new Color(.98f, .64f, .69f));
            Group("_shield", "Shield", SkillRole.Shield, new Color(.60f, .86f, 1f));
            groupFields.ApplyModifiedPropertiesWithoutUndo();

            var panelFields = new SerializedObject(panel);
            panelFields.FindProperty("_statusIndicators").objectReferenceValue = row.GetComponent<BattleStatusIndicatorRow>();
            panelFields.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            return true;

            void Group(string field, string label, SkillRole role, Color accent)
            {
                var group = new GameObject(label, typeof(RectTransform), typeof(SkillBuffHitIndicators));
                group.layer = row.layer;
                group.transform.SetParent(rect, false);
                var groupRect = (RectTransform)group.transform;
                groupRect.anchorMin = groupRect.anchorMax = groupRect.pivot = Vector2.one * .5f;
                groupRect.sizeDelta = Vector2.zero;

                var unit = new GameObject(label + " Status Mark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow));
                unit.layer = row.layer;
                unit.transform.SetParent(group.transform, false);
                var image = unit.GetComponent<Image>();
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = Vector2.one * .5f;
                image.sprite = theme.SkillRoles[(int)role];
                if (image.sprite == null) throw new InvalidOperationException("Missing status marker art for " + role);
                image.preserveAspect = true;
                image.raycastTarget = false;
                var shadow = unit.GetComponent<Shadow>();
                shadow.effectColor = new Color(.025f, .035f, .06f, .85f);
                shadow.effectDistance = new Vector2(2f, -2f);
                shadow.useGraphicAlpha = true;
                unit.SetActive(false);

                var groupView = group.GetComponent<SkillBuffHitIndicators>();
                groupView.Configure(image, new[] { image.sprite }, accent, 0f, 0f);
                groupFields.FindProperty(field).objectReferenceValue = groupView;
            }
        }

        private static bool ApplyRowSize(BattleStatusIndicatorRow row, bool enemy)
        {
            var fields = new SerializedObject(row);
            fields.FindProperty("_markSize").floatValue = StatusMarkSize;
            bool changed = fields.ApplyModifiedPropertiesWithoutUndo();
            var rect = (RectTransform)row.transform;
            var size = new Vector2(rect.sizeDelta.x, StatusRowHeight);
            var position = new Vector2(rect.anchoredPosition.x, (enemy ? -1f : 1f) * (StatusRowHeight * .5f + 10f));
            if (rect.sizeDelta == size && rect.anchoredPosition == position) return changed;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return true;
        }
    }
}
