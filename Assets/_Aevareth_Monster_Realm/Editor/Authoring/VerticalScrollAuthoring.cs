using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Repairs the default wheel setting on existing authored vertical lists.</summary>
    public static class VerticalScrollAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string BattlePath = Root + "Scenes/Battle/Battle.unity";
        private const float WheelSensitivity = 55f;

        private static readonly (string Path, string[] Names)[] Prefabs =
        {
            (Root + "Prefabs/UI/AdventureJournalSheet.prefab", new[] { "Journal Entries" }),
            (Root + "Prefabs/UI/AdventureCampSheet.prefab", new[] { "Free Prism Resupply" }),
            (Root + "Prefabs/UI/CommerceShell.prefab", new[] { "Commerce Products", "Item Effect Scroll", "Owned Item Targets" })
        };

        [MenuItem("Tools/Aevareth/UI/Tune Existing Vertical Wheel Scrolling")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(BattlePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            var loaded = new List<GameObject>();
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Additive);
                var battle = Find(scene.GetRootGameObjects(), "Battle Item Products");
                var scrolls = new List<ScrollRect[]>();
                foreach (var target in Prefabs)
                {
                    var root = PrefabUtility.LoadPrefabContents(target.Path);
                    loaded.Add(root);
                    scrolls.Add(target.Names.Select(name => Find(new[] { root }, name)).ToArray());
                }

                for (int i = 0; i < loaded.Count; i++)
                    if (scrolls[i].Aggregate(false, (changed, scroll) => Tune(scroll) || changed))
                    {
                        PrefabUtility.SaveAsPrefabAsset(loaded[i], Prefabs[i].Path, out bool saved);
                        if (!saved) throw new InvalidOperationException("Could not save " + Prefabs[i].Path);
                    }
                if (Tune(battle))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + BattlePath);
                }
            }
            finally
            {
                foreach (var prefab in loaded) PrefabUtility.UnloadPrefabContents(prefab);
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static ScrollRect Find(IEnumerable<GameObject> roots, string name)
        {
            var scroll = roots.SelectMany(root => root.GetComponentsInChildren<ScrollRect>(true))
                .Single(item => item.name == name);
            if (!scroll.vertical || scroll.horizontal || scroll.viewport == null || scroll.content == null)
                throw new InvalidOperationException(name + " is missing its authored vertical viewport or content.");
            return scroll;
        }

        private static bool Tune(ScrollRect scroll)
        {
            // Retain any deliberate designer tuning instead of overwriting it on later runs.
            if (scroll.scrollSensitivity > 1f) return false;
            scroll.scrollSensitivity = WheelSensitivity;
            EditorUtility.SetDirty(scroll);
            return true;
        }
    }
}
