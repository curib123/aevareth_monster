using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class MonsterViewAuthoring
    {
        [MenuItem("Tools/Aevareth/Project/Author Skill Learning Confirmation")]
        public static void AuthorSkillLearningConfirmation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The monster skill learning theme is missing.");
            string[] paths = { Root + "Home/Home.unity", Root + "World Map/World Map.unity" };
            var scenes = new Scene[paths.Length];
            var opened = new bool[paths.Length];
            var views = new MonsterCodexView[paths.Length];
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
                    views[i] = scenes[i].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var data = new SerializedObject(views[i]);
                    var detail = data.FindProperty("_detail").objectReferenceValue as GameObject;
                    var scroll = data.FindProperty("_detailScroll").objectReferenceValue as ScrollRect;
                    var modal = data.FindProperty("_skillLearningConfirmation").objectReferenceValue as SkillLearningConfirmation;
                    var count = data.FindProperty("_monsterSkillItemCount").objectReferenceValue as Text;
                    if (detail == null || scroll == null || scroll.content == null ||
                        detail.transform.Find("Skill Learning Confirmation") != (modal != null ? modal.transform : null) ||
                        scroll.content.Find("Learn Skill Item Count") != (count != null ? count.transform : null) ||
                        (modal == null) != (count == null))
                        throw new InvalidOperationException("The existing skill learning bindings are incomplete in " + paths[i]);
                }

                for (int i = 0; i < paths.Length; i++)
                {
                    var data = new SerializedObject(views[i]);
                    var modal = data.FindProperty("_skillLearningConfirmation");
                    if (modal.objectReferenceValue != null) continue;
                    var detail = (GameObject)data.FindProperty("_detail").objectReferenceValue;
                    var scroll = (ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                    var count = CommerceUi.Text("Learn Skill Item Count", scroll.content,
                        "Learn Skill Item \u00d7 0 \u00b7 1 per skill change", theme, 0f, 0f, 1f, 1f, 26);
                    count.alignment = TextAnchor.MiddleLeft;
                    count.resizeTextForBestFit = false;
                    count.gameObject.SetActive(false);
                    var confirmation = BuildSkillLearningConfirmation(detail.transform, theme);
                    Undo.RecordObject(views[i], "Bind skill learning");
                    Undo.RegisterCreatedObjectUndo(count.gameObject, "Author skill item count");
                    Undo.RegisterCreatedObjectUndo(confirmation.gameObject, "Author skill learning confirmation");
                    modal.objectReferenceValue = confirmation;
                    data.FindProperty("_monsterSkillItemCount").objectReferenceValue = count;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i]))
                        throw new InvalidOperationException("Could not save " + paths[i]);
                }
            }
            finally
            {
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        internal static SkillLearningConfirmation BuildSkillLearningConfirmation(Transform parent, CommerceUiTheme theme)
        {
            var overlay = CommerceUi.Rect("Skill Learning Confirmation", parent);
            var shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(.025f, .06f, .07f, .82f);
            shade.raycastTarget = true;
            var confirmation = overlay.gameObject.AddComponent<SkillLearningConfirmation>();
            var card = CommerceUi.Surface("Skill Learning Card", overlay, theme, .08f, .32f, .92f, .68f);
            var title = CommerceUi.Text("Skill Learning Title", card.transform, "Learn skill", theme, .08f, .76f, .92f, .94f, 48, true);
            var prompt = CommerceUi.Text("Skill Learning Prompt", card.transform, "", theme, .08f, .38f, .92f, .74f, 37);
            var itemIcon = CommerceCatalog.Load()?.FindItem(ItemIds.LearnSkillItem)?.Icon;
            if (itemIcon != null) CommerceUi.Art("Learn Skill Item Icon", card.transform, itemIcon, .11f, .27f, .20f, .38f);
            var cost = CommerceUi.Text("Skill Learning Cost", card.transform, "1 Learn Skill Item required", theme,
                itemIcon != null ? .21f : .08f, .27f, .92f, .38f, 28, true);
            var cancel = CommerceUi.Button("Cancel Skill Learning", card.transform, "Cancel", theme, .08f, .08f, .46f, .25f, null, false);
            var confirm = CommerceUi.Button("Confirm Skill Learning", card.transform, "Use Item", theme, .54f, .08f, .92f, .25f, null);
            cancel.navigation = ModalNavigation(confirm);
            confirm.navigation = ModalNavigation(cancel);
            UnityEventTools.AddPersistentListener(cancel.onClick, confirmation.Cancel);
            UnityEventTools.AddPersistentListener(confirm.onClick, confirmation.Confirm);
            var data = new SerializedObject(confirmation);
            data.FindProperty("_title").objectReferenceValue = title;
            data.FindProperty("_prompt").objectReferenceValue = prompt;
            data.FindProperty("_cost").objectReferenceValue = cost;
            data.FindProperty("_cancel").objectReferenceValue = cancel;
            data.FindProperty("_confirm").objectReferenceValue = confirm;
            data.ApplyModifiedPropertiesWithoutUndo();
            overlay.gameObject.SetActive(false);
            return confirmation;
        }

        private static Navigation ModalNavigation(Button next) => new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = next,
            selectOnDown = next,
            selectOnLeft = next,
            selectOnRight = next
        };
    }
}
