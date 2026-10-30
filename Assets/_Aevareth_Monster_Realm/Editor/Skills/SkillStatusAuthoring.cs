using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Appends dormant reusable status designs without touching cast objects or rule metadata.</summary>
    public static class SkillStatusAuthoring
    {
        public static void UpgradeExistingPrefabs()
        {
            NativeSkillVfxSceneBuilder.RequireIsolation();
            foreach (BattleSkill skill in BattleSkills.All)
            {
                if (!SkillStatusPresentation.Supports(skill)) continue;
                string path = ElementalSkillAssetBuilder.PrefabRoot + "/" + skill.Id + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ConfigurePrefab(root, skill);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Cannot author persistent status for " + skill.Id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        public static SkillStatusPresentation ConfigurePrefab(GameObject root, BattleSkill skill)
        {
            if (root == null || skill == null) throw new ArgumentNullException(nameof(root));
            if (!SkillStatusPresentation.Supports(skill)) return null;
            var previous = root.GetComponentInChildren<SkillStatusPresentation>(true);
            if (previous == null)
                previous = SkillStatusPresentation.Create(root.transform, skill, SkillVfxRecipes.For(skill).Primary);
            else
                // Existing prefab-owned accents, label styling and layout are artist tuning.
                // A rerun only removes transient preview state; it does not reset the design.
                previous.ClearStatus();
            previous.gameObject.SetActive(false);
            return previous;
        }
    }
}
