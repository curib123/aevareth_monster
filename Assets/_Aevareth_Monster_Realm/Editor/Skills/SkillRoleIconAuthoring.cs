using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Adds the shared skill-role graphic to existing authored cards without rebuilding screens.</summary>
    public static class SkillRoleIconAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] ScenePaths =
        {
            Root + "Scenes/Home/Home.unity",
            Root + "Scenes/World Map/World Map.unity",
            Root + "Scenes/Battle/Battle.unity"
        };
        private const string CardPrefab = Root + "Prefabs/UI/Components/AevarethCelestialSkillCard.prefab";

        [MenuItem("Tools/Aevareth/Project/Author Skill Role Icons")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scenes = new Scene[ScenePaths.Length];
            var opened = new bool[ScenePaths.Length];
            GameObject prefab = null;
            try
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(ScenePaths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(ScenePaths[i], OpenSceneMode.Additive);
                }
                prefab = PrefabUtility.LoadPrefabContents(CardPrefab);
                var panels = scenes.Select(scene => scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<SkillCardPanel>(true)).ToArray()).ToArray();
                var prefabPanels = prefab.GetComponentsInChildren<SkillCardPanel>(true);
                if (panels[0].Length == 0 || panels[1].Length == 0 || panels[2].Length != 4 || prefabPanels.Length != 1)
                    throw new InvalidOperationException("The saved Home, Atlas, Battle or shared skill cards are missing.");
                foreach (var panel in panels.SelectMany(group => group).Concat(prefabPanels)) Validate(panel);

                for (int i = 0; i < scenes.Length; i++)
                {
                    bool changed = false;
                    foreach (var panel in panels[i]) changed |= AuthorPanel(panel);
                    if (!changed) continue;
                    EditorSceneManager.MarkSceneDirty(scenes[i]);
                    if (!EditorSceneManager.SaveScene(scenes[i])) throw new InvalidOperationException("Could not save " + scenes[i].path);
                }
                if (AuthorPanel(prefabPanels[0])) PrefabUtility.SaveAsPrefabAsset(prefab, CardPrefab);
            }
            finally
            {
                if (prefab != null) PrefabUtility.UnloadPrefabContents(prefab);
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        private static void Validate(SkillCardPanel panel)
        {
            var field = new SerializedObject(panel).FindProperty("_roleIcon");
            if (field == null) throw new InvalidOperationException("Skill role icon binding is missing from " + panel.name);
            var existing = panel.transform.Find("Skill Role Icon");
            var bound = field.objectReferenceValue as SkillRoleIcon;
            if (existing != null && existing.GetComponent<SkillRoleIcon>() == null ||
                bound != null && (existing == null || bound.transform != existing))
                throw new InvalidOperationException("Unexpected skill role icon hierarchy on " + panel.name);
        }

        private static bool AuthorPanel(SkillCardPanel panel)
        {
            var field = new SerializedObject(panel).FindProperty("_roleIcon");
            if (field.objectReferenceValue != null) return false;
            panel.AuthorRoleIcon();
            if (new SerializedObject(panel).FindProperty("_roleIcon").objectReferenceValue == null)
                throw new InvalidOperationException("Could not bind the skill role icon on " + panel.name);
            return true;
        }
    }
}
