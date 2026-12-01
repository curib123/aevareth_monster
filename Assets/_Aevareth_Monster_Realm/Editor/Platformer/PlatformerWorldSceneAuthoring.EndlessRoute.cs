using System;
using System.Collections.Generic;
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
        [MenuItem("Tools/Aevareth/Platformer/Plan Endless Route")]
        public static void PlanEndlessRoute() => VisitEndlessRoute(false);

        [MenuItem("Tools/Aevareth/Platformer/Author Endless Route")]
        public static void AuthorEndlessRoute() => VisitEndlessRoute(true);

        /// <summary>
        /// Orders the Origin Realm's Guide, wild sites and trainers into the route every convergence walks (the runtime keeps the
        /// first sites that the depth offers). Same planner as the campaign: due evenly along the road, with turns back.
        /// </summary>
        private static void VisitEndlessRoute(bool save)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            var catalog = RealmAdventureCatalog.Load();
            var origin = catalog?.Worlds.SingleOrDefault(map => map != null && map.IsEndless);
            if (origin == null || EditorUtility.IsDirty(origin)) throw new InvalidOperationException("The saved Origin Realm map is required.");

            var course = ReadPopulationCourses(new[] { origin.Id }).Single();
            var preview = EditorSceneManager.OpenPreviewScene(course.ScenePath);
            string[] route;
            try
            {
                var view = FindPopulationCourseView(preview, course);
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                float X(string id)
                {
                    var point = points.FirstOrDefault(item => item.Matches(origin.Id, id));
                    return point == null ? float.NaN : view.transform.InverseTransformPoint(point.GuidePosition).x;
                }
                float hub = X("arrival"), boss = X(origin.GuardianChallengeNodeId);
                if (float.IsNaN(hub) || float.IsNaN(boss)) throw new InvalidOperationException("Origin needs its arrival and convergence boss points.");

                var sites = new List<StepSite>();
                foreach (var node in origin.Nodes.Where(node => node != null && !node.IsRetired))
                {
                    ObjectiveStepKind? kind = node.Trigger == NodeTrigger.Npc && node.Id.StartsWith("origin-guide-", StringComparison.Ordinal) ? ObjectiveStepKind.Npc :
                        node.EndlessGameplay && node.Trigger == NodeTrigger.Wild && !node.RequiresCapture ? ObjectiveStepKind.Wild :
                        node.EndlessGameplay && node.Trigger == NodeTrigger.Trainer ? ObjectiveStepKind.Trainer : (ObjectiveStepKind?)null;
                    float x = kind == null ? float.NaN : X(node.Id);
                    if (kind != null && !float.IsNaN(x) && x <= boss) sites.Add(new StepSite(node.Id, kind.Value, x));
                }

                // The Guide, then wild and trainer sites alternating, long enough for the deepest route.
                var balance = GameBalance.Current;
                var kinds = new[] { ObjectiveStepKind.Npc }.Concat(Enumerable.Range(0, Math.Max(1, balance.EndlessMaxObjectiveSteps - 1))
                    .Select(index => index % 2 == 0 ? ObjectiveStepKind.Wild : ObjectiveStepKind.Trainer)).ToArray();
                var back = ObjectiveStepPlanner.Backward(kinds.Length, balance.BackwardStepPercent);
                // Some sites only appear at depth or by a seeded roll, so the first convergence's sites are always-offered ones.
                var always = new HashSet<string>(origin.Nodes.Where(node => node != null && node.EndlessGameplay &&
                    node.EndlessMinimumDepth == 0 && node.EndlessSpawnChancePercent == 100).Select(node => node.Id), StringComparer.Ordinal);
                int firstConvergence = balance.EndlessStartObjectiveSteps;
                var plan = ObjectiveStepPlanner.Plan(kinds, back, sites, hub, false, balance.MaxStepLegUnits, boss,
                    (index, site) => index >= firstConvergence || site.Kind == ObjectiveStepKind.Npc || always.Contains(site.Id));
                route = plan.Select(step => step.Site.Id).ToArray();
                for (int index = 0; index < plan.Length; index++)
                    Debug.Log("ENDLESS_ROUTE_STEP step=" + (index + 1) + " kind=" + plan[index].Site.Kind + " site=" + plan[index].Site.Id +
                        " x=" + plan[index].Site.X.ToString("F1") + " direction=" + (plan[index].Backward ? "back" : "on") +
                        " leg=" + plan[index].Leg.ToString("F0") + (plan[index].Leg > balance.MaxStepLegUnits ? " LONG" : string.Empty));
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            if (!save) return;

            if (!route.SequenceEqual(origin.EndlessRoute ?? Array.Empty<string>()))
            {
                origin.EndlessRoute = route;
                EditorUtility.SetDirty(origin);
                AssetDatabase.SaveAssetIfDirty(origin);
            }
            Debug.Log("ENDLESS_ROUTE_AUTHORED " + origin.Id + " steps=" + route.Length);
        }
    }
}
