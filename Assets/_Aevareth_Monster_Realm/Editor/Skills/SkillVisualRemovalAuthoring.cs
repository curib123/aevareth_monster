using System;
using System.IO;
using System.Linq;
using System.Text;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicitly removes the retired skill cast visuals while retaining their status templates and IDs.</summary>
    public static class SkillVisualRemovalAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";

        [MenuItem("Tools/Aevareth/Skills/Remove Skill Cast Visuals")]
        public static void RemoveSkillCastVisuals()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var skills = BattleSkills.All;
            if (skills.Count != 120) throw new InvalidOperationException("Expected 120 skill definitions.");
            foreach (var skill in skills)
            {
                string path = Root + "/Prefabs/Skills/" + skill.Id + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                if (prefab == null || prefab.SkillId != skill.Id || SkillArtworkView.Resolve(skill) == null)
                    throw new InvalidOperationException("Missing skill prefab or icon: " + skill.Id);
            }
            foreach (var skill in skills)
            {
                string path = Root + "/Prefabs/Skills/" + skill.Id + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    var fields = new SerializedObject(owner);
                    foreach (string name in new[] { "_graphic", "_sigil", "_nativeVfx", "_cinematicCutIn", "_impactFrameImage", "_impactFrameAnimator", "_anticipation" })
                        fields.FindProperty(name).objectReferenceValue = null;
                    fields.FindProperty("_impactFrames").ClearArray();
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var layer in root.GetComponents<SkillVfxLayer>()) Object.DestroyImmediate(layer);
                    foreach (var animator in root.GetComponents<Animator>()) Object.DestroyImmediate(animator);
                    for (int i = root.transform.childCount - 1; i >= 0; i--)
                    {
                        var child = root.transform.GetChild(i);
                        if (child.GetComponentInChildren<SkillStatusPresentation>(true) == null)
                            Object.DestroyImmediate(child.gameObject);
                    }
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            foreach (var skill in skills)
            {
                Delete(Root + "/Art/VFX/" + skill.Id + "-impact.png");
                Delete(Root + "/Animations/Skills/" + skill.Id + "-impact.anim");
                Delete(Root + "/Animations/Skills/" + skill.Id + "-impact.controller");
            }
            Delete(Root + "/Animations/Skills/ElementalCastAccent.anim");
            Delete(Root + "/Animations/Skills/ElementalCastAccent.controller");
            var report = new StringBuilder("# Battle skills\n\nThe 120 skills retain their original rules and icons. Cast animations and visual effects have been removed. Energy, cooldown and maximum uses are per skill; level and other requirements control learning.\n\n");
            foreach (var element in Elements.All)
            {
                report.Append("## ").Append(Elements.DisplayName(element)).Append("\n\n| Skill | Effect | Energy | Cooldown | Uses | Requirements |\n| --- | --- | ---: | ---: | ---: | --- |\n");
                foreach (var skill in BattleSkills.NativeLearnset(element))
                    report.Append("| ").Append(skill.DisplayName).Append(" | ").Append(skill.Description).Append(" | ").Append(skill.EnergyCost).Append(" | ").Append(skill.CooldownTurns).Append(" | ").Append(skill.MaxUses).Append(" | ").Append(skill.Requirements).Append(" |\n");
                report.Append('\n');
            }
            File.WriteAllText("docs/battle-skills.md", report.ToString(), new UTF8Encoding(false));
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Skills/Remove Unused Cast Textures")]
        public static void RemoveUnusedCastTextures()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            Delete(Root + "/Art/VFX/elemental-glow.mat");
            Delete(Root + "/Art/VFX/elemental-ribbon.mat");
            Delete(Root + "/Art/VFX/elemental-ribbon.png");
            AssetDatabase.SaveAssets();
        }

        private static void Delete(string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null && !AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException("Could not remove skill visual asset: " + path);
        }
    }
}
