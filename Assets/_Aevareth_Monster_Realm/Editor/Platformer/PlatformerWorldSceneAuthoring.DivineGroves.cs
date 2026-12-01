using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private const string DivineSiteId = "gameplay-divine-001";

        [MenuItem("Tools/Aevareth/Platformer/Plan Divine Groves")]
        public static void PlanDivineGroves() => VisitDivineGroves(false);

        [MenuItem("Tools/Aevareth/Platformer/Author Divine Groves")]
        public static void AuthorDivineGroves() => VisitDivineGroves(true);

        /// <summary>
        /// A Divine grove lies far behind arrival where the course has a west wing, and in the lane after the Guardian where it is a
        /// strip. New sites are placed there by the population tool; this moves a campaign Divine site that was authored earlier in the
        /// east lane of a world with a wing. Existing ids, bindings and gates are kept. AEVARETH_AUTHOR_WORLD limits the worlds.
        /// </summary>
        private static void VisitDivineGroves(bool save)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            var catalog = RealmAdventureCatalog.Load();
            if (catalog == null || EditorUtility.IsDirty(catalog)) throw new InvalidOperationException("The saved campaign catalog is required.");
            var selected = (Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") ?? string.Empty)
                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var ids = catalog.Worlds.Where(map => map != null && !map.IsEndless && (selected.Length == 0 || selected.Contains(map.Id)) &&
                map.Nodes.Any(node => node != null && !node.IsRetired && node.Id == DivineSiteId)).Select(map => map.Id).ToArray();
            if (ids.Length == 0) throw new InvalidOperationException("No selected world has a campaign Divine site.");

            var backups = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            try
            {
                foreach (var course in ReadPopulationCourses(ids))
                {
                    var map = course.Map;
                    bool opened = false;
                    var scene = save ? OpenPopulationScene(course.ScenePath, out opened) : EditorSceneManager.OpenPreviewScene(course.ScenePath);
                    try
                    {
                        var view = FindPopulationCourseView(scene, course);
                        var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                        float hub = CourseHubX(view, map, points), guardian = CourseSiteX(view, map, points, map.GuardianChallengeNodeId);
                        float x = CourseSiteX(view, map, points, DivineSiteId);
                        bool wing = HasWing(view, hub);
                        string place = wing ? (x < hub - 40f ? "grove" : "east lane, to move") : (x > guardian ? "grove" : "before the Guardian");
                        Debug.Log("DIVINE_GROVE world=" + map.Id + " wing=" + wing + " x=" + x.ToString("F1") + " hub=" + hub.ToString("F1") +
                            " guardian=" + guardian.ToString("F1") + " place=" + place);
                        if (!wing || x < hub - 40f || !save) continue;

                        // The nearest free ground at the grove's reach; every other site keeps its place.
                        float west = CourseWestX(view).Value, reach = Math.Min(hub - west - WestMargin, GameBalance.Current.MaxStepLegUnits * GroveReachLegs);
                        var spot = GroundedPopulationCandidates(view, map, points, out _, out _).OrderBy(candidate => Mathf.Abs(candidate.x - (hub - reach))).First();
                        backups[course.ScenePath] = File.ReadAllBytes(course.ScenePath);
                        MoveCourseLocation(view, map, points, DivineSiteId, spot);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the grove for " + map.Id);
                        Debug.Log("DIVINE_GROVE_MOVED world=" + map.Id + " from=" + x.ToString("F1") + " to=" + spot.x.ToString("F1"));
                    }
                    finally
                    {
                        if (!save) EditorSceneManager.ClosePreviewScene(scene);
                        else if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            catch
            {
                foreach (var backup in backups)
                {
                    var loaded = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(backup.Key);
                    if (loaded.IsValid() && loaded.isLoaded) EditorSceneManager.CloseScene(loaded, true);
                    File.WriteAllBytes(backup.Key, backup.Value);
                    AssetDatabase.ImportAsset(backup.Key, PopulationReloadOptions);
                }
                throw;
            }
        }

        /// <summary>
        /// Moves one scene-owned location (its trigger, return checkpoint and artwork, all children of the course) to a grounded spot,
        /// keeping their offsets, then re-verifies the binding.
        /// </summary>
        private static void MoveCourseLocation(PlatformerAdventureView view, MapDefinition map, PlatformerStoryPoint[] points, string id, Vector2 ground)
        {
            var point = points.Single(item => item.Matches(map.Id, id));
            var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
            var visual = ExplorationVisual(view.gameObject, map, id).transform;
            if (point.transform.parent != view.transform || checkpoint.parent != view.transform || visual.parent != view.transform)
                throw new InvalidOperationException("Only a location authored directly under the course can be moved: " + map.Id + "/" + id);
            float dx = ground.x - point.transform.localPosition.x;
            point.transform.localPosition = new Vector3(point.transform.localPosition.x + dx, ground.y + 1f, 0f);
            checkpoint.localPosition = new Vector3(checkpoint.localPosition.x + dx, ground.y + .03f, 0f);
            visual.localPosition = new Vector3(visual.localPosition.x + dx, ground.y, 0f);
            var presenter = view.GetComponent<PlatformerStoryPresentation>();
            var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
            VerifyPopulationActor(view, presenter, controls, map, map.Nodes.Single(node => node.Id == id), points);
        }
    }
}
