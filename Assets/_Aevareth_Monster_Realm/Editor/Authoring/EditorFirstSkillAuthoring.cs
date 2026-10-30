using System;
using System.IO;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static class EditorFirstSkillAuthoring
    {
        private const string DirectoryPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/";
        public static void Author()
        {
            RequireValidationProject();
            var host = new GameObject("Skill authoring host", typeof(RectTransform));
            try
            {
                string artworkPath = DirectoryPath + "SkillArtwork.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(artworkPath) == null)
                {
                    var artwork = SkillArtworkView.Create(host.transform);
                    PrefabUtility.SaveAsPrefabAsset(artwork.gameObject, artworkPath);
                }
                string statusPath = DirectoryPath + "SkillStatusFallback.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(statusPath) == null)
                {
                    var status = SkillStatusPresentation.Create(host.transform, null, Color.white);
                    PrefabUtility.SaveAsPrefabAsset(status.gameObject, statusPath);
                }
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        /// <summary>Call during the additive UI prefab/scene bake, before saving that specific asset.</summary>
        public static void AuthorSkillHierarchy(GameObject root)
        {
            RequireValidationProject();
            foreach (var panel in root.GetComponentsInChildren<SkillCardPanel>(true)) panel.EnsureVisuals();
            foreach (var codex in root.GetComponentsInChildren<MonsterCodexView>(true)) codex.AuthorStats();
        }

        private static void RequireValidationProject()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                !string.Equals(project, Path.GetFullPath("C:/AevarethCleanupValidation-20261029"), StringComparison.OrdinalIgnoreCase) ||
                PlayerSettings.companyName != "CodexValidation" || PlayerSettings.productName != "AevarethExplorationValidated")
                throw new InvalidOperationException("Author only in the prescribed disposable validation project and save identity.");
        }
    }
}
