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
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private const string PostgameDivineSiteId = "postgame-divine-001";
        private static readonly Dictionary<string, MapElement[]> RegionalConvergences = new Dictionary<string, MapElement[]>(StringComparer.Ordinal)
        {
            { "emberfrost-rift", new[] { MapElement.Fire, MapElement.Ice } },
            { "prismtide-lagoon", new[] { MapElement.Crystal, MapElement.Water } },
            { "stormroot-wilds", new[] { MapElement.Electric, MapElement.Wood } },
            { "twinfold-confluence", new[] { MapElement.Water, MapElement.Fire } }
        };

        private static readonly HashSet<string> RegionalDivineWorlds = new HashSet<string>(
            RegionalConvergences.Keys.Concat(new[] { "stormforge-reach", "venomfen-marsh", "steelcrest-citadel",
                "clearpane-terraces", "neonvault-sanctum" }), StringComparer.Ordinal);

        private static MapElement[] PostgameElements(MapDefinition map) =>
            RegionalConvergences.TryGetValue(map.Id, out var pair) ? pair : map.ConvergingElements ?? Array.Empty<MapElement>();

        [MenuItem("Tools/Aevareth/Platformer/Plan Interconnected Postgame Content")]
        public static void PlanInterconnectedPostgameContent() => VisitInterconnectedPostgameContent(false);

        [MenuItem("Tools/Aevareth/Platformer/Author Interconnected Postgame Content")]
        public static void AuthorInterconnectedPostgameContent() => VisitInterconnectedPostgameContent(true);

        [MenuItem("Tools/Aevareth/Platformer/Plan Regional Divine Coverage")]
        public static void PlanRegionalDivineCoverage() => VisitInterconnectedPostgameContent(false, regionalCoverageOnly: true);

        [MenuItem("Tools/Aevareth/Platformer/Author Regional Divine Coverage")]
        public static void AuthorRegionalDivineCoverage() => VisitInterconnectedPostgameContent(true, regionalCoverageOnly: true);

        private static void VisitInterconnectedPostgameContent(bool save, bool regionalCoverageOnly = false)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");

            var maps = RealmAdventureCatalog.Load().Worlds;
            var courses = ReadPopulationCourses(maps.Select(map => map.Id).ToArray());
            if (courses.Length < 2 || !courses[courses.Length - 1].Map.IsEndless ||
                courses.Take(courses.Length - 1).Any(course => course.Map.IsEndless))
                throw new InvalidOperationException("Preserve the complete campaign order and its Origin hub.");

            var active = CampaignAuthoringRoster();
            var divine = active.Where(monster => monster.Kind == MonsterKind.Divine).ToArray();
            if (divine.Length == 0 || divine.Any(monster => Enumerable.Range(1, MonsterGrowth.MaxEvolutionStage)
                .Any(stage => !monster.HasEvolutionStage(stage) || stage > monster.GetEvolutionStage(monster.ResolveEncounterLevel(MonsterGrowth.MaxLevel)))))
                throw new InvalidOperationException("The active Divine roster needs each of its three playable forms.");

            var campaign = maps.Where(map => !map.IsEndless).ToArray();
            var divinePools = AllocatePostgameDivine(campaign, divine);
            var reused = new Dictionary<string, MapNodeDefinition[]>(StringComparer.Ordinal);
            var targetLocations = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var course in courses)
            {
                var map = course.Map;
                var scene = EditorSceneManager.OpenPreviewScene(course.ScenePath);
                try
                {
                    var view = FindPopulationCourseView(scene, course);
                    var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    var presenter = view.GetComponent<PlatformerStoryPresentation>();
                    var controls = new SerializedObject(view).FindProperty("_controls").objectReferenceValue as PlatformerTouchControls;
                    if (presenter == null || controls == null)
                        throw new InvalidOperationException("Preserve the saved exploration bindings in " + map.Id);
                    targetLocations.Add(map.Id, map.Nodes.Where(node => node != null && !node.IsRetired &&
                        view.SupportsLocation(map.Id, node.Id)).Select(node => node.Id).ToHashSet(StringComparer.Ordinal));
                    bool revise = !regionalCoverageOnly || RegionalDivineWorlds.Contains(map.Id);
                    var slots = map.Nodes.Where(node => IsPostgamePopulationSlot(map, node) &&
                        targetLocations[map.Id].Contains(node.Id) && (!regionalCoverageOnly ||
                            node.PostgameGameplay || node.EndlessGameplay)).ToArray();
                    foreach (var node in slots) VerifyPopulationActor(view, presenter, controls, map, node, points);
                    if (!slots.Any(node => node.Trigger == NodeTrigger.Boss) || !slots.Any(node => node.Trigger == NodeTrigger.Trainer) ||
                        !slots.Any(node => node.Trigger == NodeTrigger.Treasure) || !slots.Any(node => IsOrdinaryWildSite(node)))
                        throw new InvalidOperationException("Add the missing saved Wild, trainer, chest, or boss actor to " + map.Id);
                    reused.Add(map.Id, slots);

                    course.Plan = Array.Empty<(MapNodeDefinition, Vector2)>();
                    if (revise && !map.IsEndless && divinePools[map.Id].Length > 0 && !slots.Any(IsPostgameDivineSite))
                    {
                        if (map.Nodes.Any(node => node.Id == PostgameDivineSiteId))
                            throw new InvalidOperationException("Preserve the existing Divine location in " + map.Id);
                        const float preferred = .86f;
                        var site = FindPopulationSites(view, map, points, new[] { preferred }, GuideClearance).Single();
                        var location = new MapNodeDefinition
                        {
                            Id = PostgameDivineSiteId, Title = "Divine Discovery", Trigger = NodeTrigger.Wild,
                            Level = 75, RequiresCapture = true, StandaloneGameplay = true, EndlessGameplay = true,
                            WildPool = divinePools[map.Id], Strategy = EnemyStrategy.Adaptive,
                            Position = new Vector2(preferred, .5f), FieldPosition = new Vector2(preferred, .5f),
                            EventId = map.Id + "/" + PostgameDivineSiteId, RespawnCooldownSeconds = 120,
                            PostgameRegeneration = PostgameRegenerationPolicy.Cooldown | PostgameRegenerationPolicy.Convergence
                        };
                        course.Plan = new[] { (location, site) };
                    }
                    VerifyPostgamePassages(courses, course, controls, points);
                    Debug.Log("POSTGAME_CONTENT_PLAN world=" + map.Id + " reused=" + slots.Length + " new=" + course.Plan.Length +
                        " Divine=" + string.Join(",", (map.IsEndless ? slots.Where(IsPostgameDivineSite).SelectMany(node => node.WildPool).Distinct() :
                            divinePools[map.Id]).Select(monster => monster.Id)));
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }

            foreach (var course in courses)
                foreach (var link in AdjacentPostgamePassages(courses, course))
                    if (!targetLocations[link.TargetWorldId].Contains(link.TargetNodeId))
                        throw new InvalidOperationException("Missing saved postgame landing: " + link.TargetWorldId + "/" + link.TargetNodeId);
            if (!save) return;

            var backups = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            try
            {
                foreach (var course in courses)
                {
                    var map = course.Map;
                    bool changed = course.Plan.Length > 0;
                    bool revise = !regionalCoverageOnly || RegionalDivineWorlds.Contains(map.Id);
                    if (!map.IsEndless && revise)
                    {
                        var pool = divinePools[map.Id];
                        if (!(map.PostgameDivineRoster ?? Array.Empty<MonsterDefinition>()).SequenceEqual(pool))
                        { map.PostgameDivineRoster = pool; changed = true; }
                        var elements = PostgameElements(map);
                        if (!(map.ConvergingElements ?? Array.Empty<MapElement>()).SequenceEqual(elements))
                        { map.ConvergingElements = elements; changed = true; }
                        if (elements.Length > 0 && (RegionalConvergences.ContainsKey(map.Id) || !(map.PostgameRoster?.Length > 0)))
                        {
                            var compatible = active.Where(monster => monster.Kind == MonsterKind.Wild &&
                                (monster.Element == map.Element || elements.Contains(monster.Element)));
                            var expanded = map.EncounterPool.Concat(map.PostgameRoster ?? Array.Empty<MonsterDefinition>())
                                .Concat(compatible).Distinct().ToArray();
                            if (!(map.PostgameRoster ?? Array.Empty<MonsterDefinition>()).SequenceEqual(expanded))
                            { map.PostgameRoster = expanded; changed = true; }
                        }
                        changed |= ConfigureRetainedPostgameSlots(map, reused[map.Id], pool.Length > 0);
                    }
                    if (changed) SavePopulationCourse(course, backups);
                    var scene = EditorSceneManager.OpenPreviewScene(course.ScenePath);
                    try { course.SceneOnlyLocations = ReadPopulationLocations(scene, course); }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                    if (revise && !course.Map.IsEndless && (!course.Map.PostgameDivineRoster.SequenceEqual(divinePools[course.Map.Id]) ||
                        reused[course.Map.Id].Any(saved => !course.Map.Nodes.Any(node => node.Id == saved.Id &&
                            (node.PostgameGameplay || node.EndlessGameplay)))))
                        throw new InvalidOperationException("Could not reopen the saved postgame configuration for " + course.Map.Id);
                }
                SavePopulationRegistry(courses, backups);
                Debug.Log("POSTGAME_CONTENT_AUTHORED worlds=" + courses.Length + " DivineFamilies=" + divine.Length +
                    " campaignDivineSites=" + campaign.Count(map => divinePools[map.Id].Length > 0) +
                    " newSites=" + courses.Sum(course => course.Plan.Length));
            }
            catch
            {
                foreach (var backup in backups)
                {
                    var scene = SceneManager.GetSceneByPath(backup.Key);
                    if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    File.WriteAllBytes(backup.Key, backup.Value);
                    AssetDatabase.ImportAsset(backup.Key, PopulationReloadOptions);
                }
                throw;
            }
        }

        private static bool IsPostgamePopulationSlot(MapDefinition map, MapNodeDefinition node) =>
            node != null && !node.IsRetired && !node.PracticeReserve && string.IsNullOrEmpty(node.ScenarioEncounterId) &&
            node.Id != "gameplay-divine-001" &&
            (node.Trigger == NodeTrigger.Boss ? node.Id == map.GuardianChallengeNodeId :
                (node.StandaloneGameplay || node.StandaloneWildEncounter) &&
                (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Treasure));

        private static bool IsPostgameDivineSite(MapNodeDefinition node) => node.Trigger == NodeTrigger.Wild && node.RequiresCapture &&
            (node.EndlessGameplay || node.FixedMonster?.Kind == MonsterKind.Divine);

        private static Dictionary<string, MonsterDefinition[]> AllocatePostgameDivine(MapDefinition[] campaign, MonsterDefinition[] roster)
        {
            MonsterDefinition Grove(MapDefinition map) => map.Nodes.FirstOrDefault(node =>
                node != null && !node.IsRetired && node.Id == "gameplay-divine-001")?.FixedMonster;
            bool Compatible(MapDefinition map, MonsterDefinition monster) => map.Element == monster.Element ||
                PostgameElements(map).Contains(monster.Element) ||
                RegionalDivineWorlds.Contains(map.Id) && Grove(map) == monster;
            var allocations = campaign.ToDictionary(map => map.Id, map => (map.PostgameDivineRoster ?? Array.Empty<MonsterDefinition>())
                .Concat(map.Nodes.Where(node => node != null && !node.IsRetired &&
                    (node.PostgameGameplay || node.EndlessGameplay) && IsPostgameDivineSite(node))
                    .Select(node => node.FixedMonster).Where(monster => monster != null)).Distinct().ToList(), StringComparer.Ordinal);
            foreach (var map in campaign)
                if (allocations[map.Id].Any(monster => !roster.Contains(monster) || !Compatible(map, monster)))
                    throw new InvalidOperationException("Use compatible active Divine families in " + map.Id);

            var placed = allocations.Values.SelectMany(pool => pool).ToHashSet();
            foreach (var monster in roster.Where(monster => !placed.Contains(monster)))
            {
                var destination = campaign.Where(map => Compatible(map, monster))
                    .OrderBy(map => map.Element != monster.Element).ThenBy(map => allocations[map.Id].Count).FirstOrDefault();
                if (destination == null) throw new InvalidOperationException("Author a compatible Divine discovery for " + monster.Id);
                allocations[destination.Id].Add(monster);
            }
            foreach (var map in campaign.Where(map => RegionalDivineWorlds.Contains(map.Id)))
            {
                var pool = allocations[map.Id];
                var grove = Grove(map);
                if (roster.Contains(grove) && !pool.Contains(grove))
                    pool.Add(grove);
                foreach (var element in PostgameElements(map))
                {
                    if (pool.Any(monster => monster.Element == element)) continue;
                    var guest = roster.Where(monster => monster.Element == element)
                        .OrderBy(monster => monster.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (guest != null) pool.Add(guest);
                }
                if (pool.Count == 0) throw new InvalidOperationException("No regional Divine families for " + map.Id);
            }
            return allocations.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray(), StringComparer.Ordinal);
        }

        private static bool ConfigureRetainedPostgameSlots(MapDefinition map, MapNodeDefinition[] slots, bool hasDivine)
        {
            var trainers = slots.Where(node => node.Trigger == NodeTrigger.Trainer).OrderBy(node => node.Id, StringComparer.Ordinal).ToArray();
            int firstTierLevel = GameBalance.Current.PostgameLevelsForTier(1).MinimumLevel;
            int coverageSlots = map.EncounterPool.Where(monster => monster != null && !monster.IsRetired && monster.Kind == MonsterKind.Wild)
                .Sum(monster => monster.GetEvolutionStage(monster.ResolveEncounterLevel(firstTierLevel)));
            int wildIndex = 0;
            bool changed = false;
            foreach (var node in slots)
            {
                int ordinaryIndex = IsOrdinaryWildSite(node) ? wildIndex++ : -1;
                if (node.PostgameGameplay || node.EndlessGameplay) continue;
                node.PostgameGameplay = true;
                changed = true;
                if (node.Trigger == NodeTrigger.Wild && !node.RequiresCapture)
                {
                    node.PostgameRegeneration = node.RespawnPolicy == WildRespawnPolicy.Cooldown
                        ? PostgameRegenerationPolicy.Cooldown : PostgameRegenerationPolicy.WorldRevisit;
                    if (ordinaryIndex >= coverageSlots)
                    {
                        node.EndlessMinimumDepth = (ordinaryIndex - coverageSlots) % 5;
                        node.EndlessSpawnChancePercent = 80;
                    }
                }
                else if (node.Trigger == NodeTrigger.Trainer)
                {
                    int index = Array.IndexOf(trainers, node);
                    if (hasDivine && trainers.Length >= 3 && index == trainers.Length - 1)
                        node.PostgameRole = PostgameTrainerRole.DivineChallenger;
                    else if (trainers.Length >= 3 && index % 3 == 0) node.PostgameRole = PostgameTrainerRole.Elite;
                    else if (index % 3 == 1) node.PostgameRole = PostgameTrainerRole.ElementalSpecialist;
                    node.PostgameRegeneration = (node.PostgameRole == PostgameTrainerRole.Regular
                        ? PostgameRegenerationPolicy.WorldRevisit : PostgameRegenerationPolicy.WorldBoss) | PostgameRegenerationPolicy.Convergence;
                }
                else if (IsPostgameDivineSite(node))
                    node.PostgameRegeneration = PostgameRegenerationPolicy.Cooldown | PostgameRegenerationPolicy.Convergence;
                else if (node.Trigger == NodeTrigger.Treasure)
                    node.PostgameRegeneration = PostgameRegenerationPolicy.WorldObjective | PostgameRegenerationPolicy.Convergence;
                else node.PostgameRegeneration = PostgameRegenerationPolicy.Convergence;
            }
            return changed;
        }

        private static IEnumerable<MapNodeDefinition> AdjacentPostgamePassages(PopulationCourse[] courses, PopulationCourse course)
        {
            int index = course.Chapter - 1;
            if (index > 0) yield return PostgamePassageTo(course.Map, courses[index - 1].Map.Id);
            if (index + 1 < courses.Length) yield return PostgamePassageTo(course.Map, courses[index + 1].Map.Id);
        }

        private static MapNodeDefinition PostgamePassageTo(MapDefinition map, string target) =>
            map.Nodes.Single(node => node != null && !node.IsRetired && node.Trigger == NodeTrigger.Portal && node.TargetWorldId == target);

        private static void VerifyPostgamePassages(PopulationCourse[] courses, PopulationCourse course,
            PlatformerTouchControls controls, PlatformerStoryPoint[] points)
        {
            var targets = new SerializedObject(controls).FindProperty("_tapTargets");
            foreach (var link in AdjacentPostgamePassages(courses, course))
            {
                var point = points.Single(candidate => candidate.Matches(course.Map.Id, link.Id));
                var fields = new SerializedObject(point);
                if (string.IsNullOrEmpty(link.TargetNodeId) || !fields.FindProperty("_passage").boolValue ||
                    fields.FindProperty("_tapArtwork").objectReferenceValue == null ||
                    !Enumerable.Range(0, targets.arraySize).Any(index => targets.GetArrayElementAtIndex(index).objectReferenceValue == point))
                    throw new InvalidOperationException("A postgame passage needs its saved interaction and target: " + course.Map.Id + "/" + link.Id);
            }
        }
    }
}
