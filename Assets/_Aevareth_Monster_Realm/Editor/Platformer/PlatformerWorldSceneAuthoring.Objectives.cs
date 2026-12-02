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
        /// <summary>Room behind arrival that counts as a west wing, and the gap kept from the start wall and its artwork.</summary>
        private const float MinimumWing = 60f, WestMargin = 24f;

        private const string TutorialGuideText = "Walk into a wild monster to battle. Weaken it, then throw a Prism.";
        private const string StaleTapLine = "Tap a nearby Wild monster to battle or a chest for supplies.";
        internal const string ContactTapLine = "Walk into a nearby Wild monster to battle, or tap a chest for supplies.";

        [MenuItem("Tools/Aevareth/Platformer/Plan Objective Curve")]
        public static void PlanObjectiveCurve() => VisitObjectiveCurve(false);

        [MenuItem("Tools/Aevareth/Platformer/Author Objective Curve")]
        public static void AuthorObjectiveCurve() => VisitObjectiveCurve(true);

        private sealed class ObjectiveRoute
        {
            public int Steps;
            public float Hub, Guardian;
            public bool Wing;
            public PlannedStep[] Route;
        }

        /// <summary>
        /// Writes each campaign world's Main objectives from the Game Balance curve over the course's saved sites. Optional and
        /// Hidden objectives and every existing objective id are kept. Without <paramref name="save"/> it only logs the route.
        /// Set AEVARETH_AUTHOR_WORLD to a comma-separated list of world ids to limit the run.
        /// </summary>
        private static void VisitObjectiveCurve(bool save, string[] only = null)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            var catalog = RealmAdventureCatalog.Load();
            if (catalog == null || EditorUtility.IsDirty(catalog)) throw new InvalidOperationException("The saved campaign catalog is required.");
            var selected = only ?? (Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") ?? string.Empty)
                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var ids = catalog.Worlds.Where(map => map != null && !map.IsEndless && (selected.Length == 0 || selected.Contains(map.Id)))
                .Select(map => map.Id).ToArray();
            if (ids.Length == 0 || selected.Any(id => !ids.Contains(id))) throw new InvalidOperationException("Select registered campaign worlds.");

            foreach (var course in ReadPopulationCourses(ids))
            {
                var preview = EditorSceneManager.OpenPreviewScene(course.ScenePath);
                ObjectiveRoute route;
                try { route = PlanObjectiveRoute(FindPopulationCourseView(preview, course), course.Map, course.Chapter); }
                finally { EditorSceneManager.ClosePreviewScene(preview); }

                var map = course.Map;
                float maxLeg = GameBalance.Current.MaxStepLegUnits;
                Debug.Log("OBJECTIVE_CURVE_WORLD chapter=" + course.Chapter + " world=" + map.Id + " steps=" + route.Steps +
                    " hub=" + route.Hub.ToString("F1") + " wing=" + route.Wing + " guardian=" + route.Guardian.ToString("F1"));
                for (int index = 0; index < route.Route.Length; index++)
                {
                    var step = route.Route[index];
                    Debug.Log("OBJECTIVE_CURVE_STEP world=" + map.Id + " step=" + (index + 1) + " kind=" + step.Site.Kind +
                        " site=" + step.Site.Id + " x=" + step.Site.X.ToString("F1") + " direction=" + (step.Backward ? "back" : "on") +
                        " leg=" + step.Leg.ToString("F0") + (step.Leg > maxLeg ? " LONG" : string.Empty));
                }
                if (!save) continue;

                var story = catalog.WorldStories.SingleOrDefault(item => item != null && item.WorldId == map.Id);
                if (story != null && (EditorUtility.IsDirty(story) || story.GameplayProgressionVersion != 1))
                    throw new InvalidOperationException("Preserve and review the current objectives: " + map.Id);
                var objectives = BuildObjectives(map, route, story?.GameplayObjectives ?? Array.Empty<GameplayObjectiveDefinition>());
                SaveGameplayObjectives(catalog, map, story, objectives);
                if (RefreshObjectiveNodes(map, objectives.Last(objective => objective.Kind == GameplayObjectiveKind.Main).Id))
                {
                    EditorUtility.SetDirty(map);
                    AssetDatabase.SaveAssetIfDirty(map);
                }
                Debug.Log("OBJECTIVE_CURVE_AUTHORED world=" + map.Id + " main=" + objectives.Count(objective => objective.Kind == GameplayObjectiveKind.Main));
            }
        }

        [MenuItem("Tools/Aevareth/Platformer/Plan Guardian Legs")]
        public static void PlanGuardianLegs() => VisitGuardianLegs(false);

        [MenuItem("Tools/Aevareth/Platformer/Author Guardian Legs")]
        public static void AuthorGuardianLegs() => VisitGuardianLegs(true);

        /// <summary>
        /// Keeps the walk from each world's last Main objective to its Guardian within Game Balance's step budget. A site over it moves
        /// to the nearest free grounded spot that leaves both that walk and the walk to it within the budget; ids, bindings and
        /// objectives are kept. Without <paramref name="save"/> it only logs each walk. AEVARETH_AUTHOR_WORLD limits the worlds.
        /// </summary>
        private static void VisitGuardianLegs(bool save)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            var catalog = RealmAdventureCatalog.Load();
            if (catalog == null || EditorUtility.IsDirty(catalog)) throw new InvalidOperationException("The saved campaign catalog is required.");
            var selected = (Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") ?? string.Empty)
                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var ids = catalog.Worlds.Where(map => map != null && !map.IsEndless && (selected.Length == 0 || selected.Contains(map.Id)))
                .Select(map => map.Id).ToArray();
            if (ids.Length == 0 || selected.Any(id => !ids.Contains(id))) throw new InvalidOperationException("Select registered campaign worlds.");

            float budget = GameBalance.Current.MaxStepLegUnits;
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
                        var main = catalog.WorldStories.Single(item => item != null && item.WorldId == map.Id).GameplayObjectives
                            .Where(objective => objective.Kind == GameplayObjectiveKind.Main).ToArray();
                        string siteId = main.Last().Requirements.All.Single().Key;
                        float guardian = CourseSiteX(view, map, points, map.GuardianChallengeNodeId), x = CourseSiteX(view, map, points, siteId);
                        float before = main.Length > 1 ? CourseSiteX(view, map, points, main[main.Length - 2].Requirements.All.Single().Key)
                            : CourseHubX(view, map, points);
                        float leg = Math.Abs(guardian - x);
                        Debug.Log("GUARDIAN_LEG world=" + map.Id + " site=" + siteId + " x=" + x.ToString("F1") + " guardian=" + guardian.ToString("F1") +
                            " leg=" + leg.ToString("F1") + (leg > budget ? " LONG" : string.Empty));
                        if (leg <= budget || !save) continue;

                        var spots = GroundedPopulationCandidates(view, map, points, out _, out _)
                            .Where(spot => spot.x <= guardian && guardian - spot.x <= budget && Math.Abs(spot.x - before) <= budget)
                            .OrderBy(spot => Math.Abs(spot.x - x)).ToArray();
                        if (spots.Length == 0)
                            throw new InvalidOperationException("No free ground keeps " + siteId + " within the budget of the Guardian in " + map.Id + ".");
                        backups[course.ScenePath] = System.IO.File.ReadAllBytes(course.ScenePath);
                        MoveCourseLocation(view, map, points, siteId, spots[0]);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + map.Id + ".");
                        Debug.Log("GUARDIAN_LEG_MOVED world=" + map.Id + " site=" + siteId + " from=" + x.ToString("F1") + " to=" + spots[0].x.ToString("F1"));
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
                    System.IO.File.WriteAllBytes(backup.Key, backup.Value);
                    AssetDatabase.ImportAsset(backup.Key, PopulationReloadOptions);
                }
                throw;
            }
        }

        private static ObjectiveRoute PlanObjectiveRoute(PlatformerAdventureView view, MapDefinition map, int chapter)
        {
            var balance = GameBalance.Current;
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            float X(string id)
            {
                var point = points.FirstOrDefault(item => item.Matches(map.Id, id));
                return point == null ? float.NaN : view.transform.InverseTransformPoint(point.GuidePosition).x;
            }
            float hub = X("arrival"), guardian = X(map.GuardianChallengeNodeId);
            if (float.IsNaN(hub) || float.IsNaN(guardian))
                throw new InvalidOperationException("The saved course needs its arrival and Guardian points: " + map.Id);

            // Only sites before the Guardian: it is always the last step.
            var sites = new List<StepSite>();
            foreach (var node in map.Nodes.Where(node => node != null && !node.IsRetired))
            {
                var kind = StepKindOf(node);
                float x = kind == null ? float.NaN : X(node.Id);
                if (kind != null && !float.IsNaN(x) && x <= guardian) sites.Add(new StepSite(node.Id, kind.Value, x));
            }
            int steps = balance.ObjectiveStepsFor(chapter, map);
            var kinds = ObjectiveStepPlanner.Kinds(steps, balance.ObjectiveStepKinds);
            bool wing = HasWing(view, hub);
            var back = ObjectiveStepPlanner.Backward(kinds.Length, balance.BackwardStepPercent, wing);
            return new ObjectiveRoute
            {
                Steps = steps, Hub = hub, Guardian = guardian, Wing = wing,
                Route = ObjectiveStepPlanner.Plan(kinds, back, sites, hub, wing, balance.MaxStepLegUnits, guardian)
            };
        }

        private static ObjectiveStepKind? StepKindOf(MapNodeDefinition node)
        {
            if (node.Trigger == NodeTrigger.Wild && (node.StandaloneGameplay || node.StandaloneWildEncounter) && IsOrdinaryWildSite(node))
                return ObjectiveStepKind.Wild;
            if (node.Trigger == NodeTrigger.Trainer && node.StandaloneGameplay && node.Id.StartsWith("gameplay-trainer-", StringComparison.Ordinal))
                return ObjectiveStepKind.Trainer;
            if (node.Trigger == NodeTrigger.Npc && node.StandaloneGameplay && node.Id.StartsWith("gameplay-guide-", StringComparison.Ordinal))
                return ObjectiveStepKind.Npc;
            return null;
        }

        /// <summary>Course-local x of the start wall, or null when the course has none.</summary>
        private static float? CourseWestX(PlatformerAdventureView view) => view.GetComponentsInChildren<Transform>(true)
            .Where(item => item.name == "West Boundary").Select(item => (float?)view.transform.InverseTransformPoint(item.position).x).FirstOrDefault();

        private static bool HasWing(PlatformerAdventureView view, float hub)
        {
            float? west = CourseWestX(view);
            return west.HasValue && hub - west.Value >= MinimumWing;
        }

        private static GameplayObjectiveDefinition[] BuildObjectives(MapDefinition map, ObjectiveRoute route,
            GameplayObjectiveDefinition[] existing)
        {
            var result = new List<GameplayObjectiveDefinition>();
            var counts = new Dictionary<ObjectiveStepKind, int>();
            string previous = null;
            foreach (var step in route.Route)
            {
                var node = map.Nodes.Single(item => item.Id == step.Site.Id);
                counts.TryGetValue(step.Site.Kind, out int before);
                int number = counts[step.Site.Kind] = before + 1;
                string id = StepObjectiveId(map, step.Site.Kind, number);
                result.Add(new GameplayObjectiveDefinition
                {
                    Id = id, Title = StepObjectiveTitle(step.Site.Kind, node, number), Kind = GameplayObjectiveKind.Main,
                    PrerequisiteIds = previous == null ? Array.Empty<string>() : new[] { previous },
                    Requirements = new ScenarioRequirements { All = new[]
                    {
                        new ScenarioCondition { Kind = StepCondition(step.Site.Kind), Key = node.Id }
                    }}
                });
                previous = id;
            }
            foreach (var kept in existing.Where(objective => objective != null && objective.Kind != GameplayObjectiveKind.Main))
            {
                if (kept.Id == "divine-discovery") kept.PrerequisiteIds = new[] { previous };
                result.Add(kept);
            }
            // A world's Divine grove has its hidden capture objective, which opens after the route like the site does.
            var divine = map.Nodes.FirstOrDefault(node => node != null && !node.IsRetired && node.Id == DivineSiteId)?.FixedMonster;
            if (divine != null && !result.Any(objective => objective.Id == "divine-discovery"))
                result.Add(new GameplayObjectiveDefinition
                {
                    Id = "divine-discovery", Title = "Capture " + divine.DisplayName + ".", Kind = GameplayObjectiveKind.Hidden,
                    PrerequisiteIds = new[] { previous },
                    Requirements = new ScenarioRequirements { All = new[]
                    {
                        new ScenarioCondition { Kind = ScenarioConditionKind.CapturedMonster, Key = divine.Id }
                    }}
                });
            return result.ToArray();
        }

        // Existing ids keep their saved receipts: the first of each kind reuses the id earlier authoring gave it.
        private static string StepObjectiveId(MapDefinition map, ObjectiveStepKind kind, int number)
        {
            string suffix = number.ToString("000");
            switch (kind)
            {
                case ObjectiveStepKind.Npc: return number == 1 ? "trail-guide" : "trail-guide-" + suffix;
                case ObjectiveStepKind.Trainer: return number == 1 ? "trail-captain" : "trail-trainer-" + suffix;
                default: return number == 1 ? (map.Id == "verdant-reach" ? "verdant-hunt" : "trail-hunt") : "trail-hunt-" + suffix;
            }
        }

        private static string StepObjectiveTitle(ObjectiveStepKind kind, MapNodeDefinition node, int number)
        {
            switch (kind)
            {
                case ObjectiveStepKind.Npc: return "Talk to the " + (string.IsNullOrWhiteSpace(node.Title) ? "Trail Guide" : node.Title) + ".";
                case ObjectiveStepKind.Trainer: return "Defeat the " + (string.IsNullOrWhiteSpace(node.Title) ? "Trail Trainer" : node.Title) + ".";
                default: return number == 1 ? "Win a wild battle." : "Win another wild battle.";
            }
        }

        private static ScenarioConditionKind StepCondition(ObjectiveStepKind kind) =>
            kind == ObjectiveStepKind.Npc ? ScenarioConditionKind.DiscoveredLocation :
            kind == ObjectiveStepKind.Trainer ? ScenarioConditionKind.DefeatedEncounter : ScenarioConditionKind.ResolvedEncounter;

        /// <summary>
        /// Map-node text and gates that follow the curve: the first Trail Guide line, and the campaign Divine site opening only
        /// after the world's last step and its Guardian. Returns whether the map changed.
        /// </summary>
        private static bool RefreshObjectiveNodes(MapDefinition map, string lastMainStepId)
        {
            bool changed = false;
            // Wild monsters start their fight on contact, so a Guide line that says "tap" misleads the tutorial's first step.
            var guide = map.Nodes.FirstOrDefault(node => node != null && node.Id == "gameplay-guide-001");
            if (guide?.Dialogue != null && guide.Dialogue.Contains(StaleTapLine))
            { guide.Dialogue = guide.Dialogue.Replace(StaleTapLine, ContactTapLine); changed = true; }

            var divine = map.Nodes.FirstOrDefault(node => node != null && !node.IsRetired && node.Id == "gameplay-divine-001");
            if (divine == null || string.IsNullOrEmpty(map.GuardianChallengeNodeId)) return changed;
            var gate = new[]
            {
                new ScenarioCondition { Kind = ScenarioConditionKind.GameplayObjectiveCompleted, Key = lastMainStepId },
                new ScenarioCondition { Kind = ScenarioConditionKind.DefeatedEncounter, Key = map.GuardianChallengeNodeId }
            };
            var all = (divine.GameplayRequirements?.All ?? Array.Empty<ScenarioCondition>())
                .Where(condition => condition.Kind != ScenarioConditionKind.GameplayObjectiveCompleted &&
                    !(condition.Kind == ScenarioConditionKind.DefeatedEncounter && condition.Key == map.GuardianChallengeNodeId))
                .Concat(gate).ToArray();
            var wanted = new ScenarioRequirements { All = all, Any = divine.GameplayRequirements?.Any ?? Array.Empty<ScenarioCondition>(),
                None = divine.GameplayRequirements?.None ?? Array.Empty<ScenarioCondition>() };
            if (JsonUtility.ToJson(wanted) == JsonUtility.ToJson(divine.GameplayRequirements ?? new ScenarioRequirements())) return changed;
            divine.GameplayRequirements = wanted;
            return true;
        }
    }
}
