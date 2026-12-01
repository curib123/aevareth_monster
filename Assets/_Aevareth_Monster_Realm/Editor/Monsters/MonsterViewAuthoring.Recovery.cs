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
    public static partial class MonsterViewAuthoring
    {
        [MenuItem("Tools/Aevareth/Project/Author HP And Skill Recovery Views")]
        public static void AuthorRecoveryViews()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            CommerceShellBuilder.AuthorCompanionItemArtwork();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in new[] { Root + "Home/Home.unity", Root + "World Map/World Map.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var views = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<MonsterCodexView>(true)).ToArray();
                    bool changed = false;
                    foreach (var view in views) changed |= AuthorRecoveryDetail(view);
                    var home = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<HomeScreen>(true)).SingleOrDefault();
                    if (home != null) changed |= AuthorRecoveryCard(home);
                    if (changed && !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                }
            }
            finally { StartupSceneBuilder.RestoreScenes(setup); }
            Debug.Log("HP_SKILL_RECOVERY_VIEWS_AUTHORED");
        }

        private static bool AuthorRecoveryDetail(MonsterCodexView view)
        {
            var data = new SerializedObject(view);
            if (data.FindProperty("_recoverySkills").objectReferenceValue != null) return false;
            var value = data.FindProperty("_monsterHpValue").objectReferenceValue as Text;
            if (value == null) throw new InvalidOperationException("Keep the authored shared detail HP bar.");
            var parent = value.transform.parent;
            foreach (RectTransform child in parent.Cast<Transform>().OfType<RectTransform>().ToArray())
            {
                var minimum = child.anchorMin; var maximum = child.anchorMax;
                minimum.y = .5f + minimum.y * .5f; maximum.y = .5f + maximum.y * .5f;
                child.anchorMin = minimum; child.anchorMax = maximum;
            }
            var theme = CommerceUiTheme.Load();
            var skills = CommerceUi.Text("Monster Skill Recovery", parent, "", theme, .02f, 0, .47f, .48f, 26);
            skills.alignment = TextAnchor.MiddleLeft;
            var time = CommerceUi.Text("Monster Recovery Time", parent, "", theme, .48f, 0, .99f, .48f, 26);
            time.alignment = TextAnchor.MiddleRight;
            Set(data, "_recoverySkills", skills); Set(data, "_recoveryTime", time);
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static bool AuthorRecoveryCard(HomeScreen home)
        {
            var collection = home.GetComponentInChildren<MonsterRestCollection>(true);
            var card = new SerializedObject(collection).FindProperty("_template").objectReferenceValue as MonsterRestCard;
            if (card == null) throw new InvalidOperationException("Keep the authored Home companion card template.");
            var data = new SerializedObject(card);
            if (data.FindProperty("_skillCharges").objectReferenceValue != null) return false;
            var panel = data.FindProperty("_panel").objectReferenceValue as MonsterCardPanel;
            if (panel == null) throw new InvalidOperationException("Keep Home's shared monster card.");
            var fields = new SerializedObject(panel);
            var condition = fields.FindProperty("_condition").objectReferenceValue as Text;
            var health = fields.FindProperty("_healthRoot").objectReferenceValue as GameObject;
            var healthLabel = fields.FindProperty("_healthLabel").objectReferenceValue as Text;
            if (condition == null || health == null || healthLabel == null) throw new InvalidOperationException("The Home recovery card is incomplete.");
            fields.FindProperty("_authoredRecoveryLayout").boolValue = true;
            fields.ApplyModifiedPropertiesWithoutUndo();
            CommerceUi.Region(condition.rectTransform, .055f, .43f, .59f, .63f);
            condition.fontSize = condition.resizeTextMaxSize = 30; condition.resizeTextMinSize = 26;
            CommerceUi.Region((RectTransform)health.transform, .045f, .055f, .955f, .25f);
            healthLabel.fontSize = healthLabel.resizeTextMaxSize = 32; healthLabel.resizeTextMinSize = 28;
            var skills = CommerceUi.Text("Rest Skill Charges", panel.transform, "", CommerceUiTheme.Load(), .055f, .27f, .59f, .42f, 28);
            skills.alignment = TextAnchor.MiddleLeft;
            Set(data, "_skillCharges", skills); data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
