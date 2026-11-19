using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Applies the selected saved courses in campaign order, preserving each tool's own guards.</summary>
    public static class CampaignWorldAuthoring
    {
        [MenuItem("Tools/Aevareth/Platformer/Apply Selected Campaign Worlds")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            const string selector = "AEVARETH_AUTHOR_WORLD";
            string input = Environment.GetEnvironmentVariable(selector) ?? "";
            string[] ids = input == "all" ? RealmAdventureContent.WorldIds : input.Split(',');
            if (ids.Any(id => FallingStarStory.Find(id) == null))
                throw new InvalidOperationException("AEVARETH_AUTHOR_WORLD must list existing world IDs.");
            try
            {
                foreach (var world in FallingStarStory.Worlds.Where(w => ids.Contains(w.Id)))
                {
                    Environment.SetEnvironmentVariable(selector, world.Id);
                    PlatformerCoursePacing.Apply();
                    if (world.Index == 0)
                    {
                        PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    }
                    PlatformerWorldSceneAuthoring.AuthorWildlifeAndResidents();
                    LocalAdventureAuthoring.Apply();
                    FallingStarAuthoring.BalanceSelectedCourse();
                    using var saved = ExplorationWorldAudit.OpenCourse.Open(world.Id);
                    var view = saved.Root.GetComponent<Aevareth.UI.PlatformerAdventureView>();
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world.Id + ".asset");
                    if (view == null || map.Nodes.Any(n => !view.SupportsLocation(world.Id, n.Id)))
                        throw new InvalidOperationException("Saved course is missing a checkpoint in " + world.Id);
                    Debug.Log("CAMPAIGN_WORLD_APPLIED " + world.Id + " checkpoints=" + map.Nodes.Length);
                }
            }
            finally { Environment.SetEnvironmentVariable(selector, input); }
        }
    }
}
