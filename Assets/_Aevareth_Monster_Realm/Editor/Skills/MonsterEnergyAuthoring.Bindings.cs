using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class MonsterEnergyAuthoring
    {
        [MenuItem("Tools/Aevareth/Skills/Bind Monster Item and Status Energy")]
        public static void AuthorBindings()
        {
            RequireCleanBatch(); AuthorFoundation();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var paths = BattleSkills.All.Where(SkillStatusPresentation.Supports).Select(s => Root + "Prefabs/Skills/" + s.Id + ".prefab")
                .Append(Root + "Resources/Aevareth/UI/SkillStatusFallback.prefab");
            foreach (string path in paths)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                    if (status == null) throw new InvalidOperationException("Missing existing status owner: " + path);
                    if (status.Energy != null) continue;
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, status.transform);
                    status.ConfigureEnergy(instance.GetComponent<MonsterEnergyVfx>());
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Cannot save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var statusData = new SerializedObject(screen.GetComponent<SkillStatusController>());
                var parent = (Transform)statusData.FindProperty("_statusRoot").objectReferenceValue;
                if (parent == null) throw new InvalidOperationException("The authored status overlay is required.");
                bool changed = false;
                foreach (string side in new[] { "player", "enemy" })
                {
                    var binding = data.FindProperty("_" + side + "ItemEnergy");
                    if (binding.objectReferenceValue != null) continue;
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    instance.name = side + " temporary item energy pool";
                    binding.objectReferenceValue = instance.GetComponent<MonsterEnergyVfx>(); changed = true;
                }
                if (changed)
                {
                    data.ApplyModifiedPropertiesWithoutUndo(); EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save battle energy bindings.");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            AssetDatabase.SaveAssets();
            Debug.Log("MONSTER_ENERGY_BINDINGS_AUTHORED: three existing support templates, fallback, two temporary item pool instances.");
        }
    }
}
