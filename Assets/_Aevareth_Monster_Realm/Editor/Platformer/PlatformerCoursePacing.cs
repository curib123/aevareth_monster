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
    /// <summary>Moves existing course sockets and intact discovery alcoves. Terrain sizes, sprite scales and IDs are preserved.</summary>
    public static class PlatformerCoursePacing
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const float Spacing = 2.7f;
        private static readonly string[][] Districts =
        {
            new[] { "Mossmere Village", "Emerald Falls", "Ancient Grove" },
            new[] { "Harbor Landing", "Wreck Shoals", "Pearl Shrine" },
            new[] { "Hearth Village", "Ash Vents", "Old Kiln" },
            new[] { "Wind Organ", "Courier Post", "Lower Gardens", "Crown Aerie" },
            new[] { "Station Yard", "Relay Platforms", "Tram Depot", "Crown Dynamo" },
            new[] { "Shelter Road", "Flag Trail", "Frozen Crossing", "Glacier Crown" },
            new[] { "Sun Tower", "Garden Rill", "Mirror Terrace", "Council Hall", "Crown Shrine" },
            new[] { "Lantern Lane", "Watch Post", "Choir Steps", "Hollow Crypt", "Final Vigil" },
            new[] { "Fen Clinic", "Medicine Landing", "Reed Nursery", "Old Drain", "Warden Spring" },
            new[] { "Memory Landing", "Quiet Rooms", "Star Dial", "Orrery", "Star Bridge", "Astral Crown" }
        };

        public static float DefaultWidth(int world) => 360f + 132f * world - 4f * world * world;
        public static float DefaultWalk(int world) => 180f + 20f * world;

        [MenuItem("Tools/Aevareth/Platformer/Author First Clear Encounter Gates")]
        public static void AuthorFirstClearEncounters()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an isolated test session.");
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
                bool changed = false;
                foreach (var node in map.Nodes) changed |= SetFirstClearGate(world, node);
                if (!changed) continue;
                Debug.Log("FIRST_CLEAR_GATES " + world.Id);
                EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssetIfDirty(map);
            }
        }

        internal static bool SetFirstClearGate(StoryWorld world, MapNodeDefinition node)
        {
            bool changed = false;
            bool Assign(ref string[] current, string[] required)
            {
                if ((current ?? Array.Empty<string>()).SequenceEqual(required)) return false;
                current = required;
                return true;
            }
            const string prefix = "roaming-wild-";
            if (node.Trigger == NodeTrigger.Wild && node.Id.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(node.Id.Substring(prefix.Length), out int number) && number != 8)
            {
                // Finite roadside wildlife should open as the chapter unfolds, even if a player leaves
                // the optional ruins individual alone. Extra off-route families still reward a ruins expedition.
                bool ruinsDiscovery = world.Index == 0 && (number == 3 || number == 4 || number == 7) ||
                    (world.Index == 1 || world.Index == 2) && number == 7 || world.Index == 4 && number == 9;
                changed |= Assign(ref node.PrerequisiteNodeIds, ruinsDiscovery ? new[] { "wild-ruins" } : Array.Empty<string>());
                changed |= Assign(ref node.AdventureRequiredFlags, number <= 2 ? Array.Empty<string>() :
                    new[] { AdventureFlags.Done(world.Beats[number <= 5 ? 0 : 1].Id) });
            }
            if (node.Id == "adv-umbral-hollow-act-civilian-names-trial-a" || node.Id == "adv-venomfen-marsh-act-clinic-samples-trial-a")
            {
                changed |= Assign(ref node.AdventureRequiredFlags, new[] { AdventureFlags.Done(world.Beats[4].Id) });
                string title = world.Id == "umbral-hollow" ? "Corvin's Vigil Match" : "Vela's Clinic Field Drill";
                if (node.Title != title) { node.Title = title; changed = true; }
            }
            if (world.Index >= 6 && node.Id == "sentinel")
                changed |= Assign(ref node.AdventureRequiredFlags, new[] { AdventureFlags.Done(world.Beats[2].Id) });
            if (world.Id == "astral-reverie" && node.Id == "adv-astral-reverie-act-vow-provenance-trial-a")
                changed |= Assign(ref node.AdventureRequiredFlags, new[] { AdventureFlags.Done(world.Beats[4].Id) });
            return changed;
        }

        [MenuItem("Tools/Aevareth/Platformer/Place First Clear Road Habitats")]
        public static void AuthorRoadHabitats()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an isolated test session.");
            foreach (var world in FallingStarStory.Worlds.Where(w => w.Index >= 5))
            {
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = root.GetComponent<PlatformerAdventureView>();
                    bool moved = PlaceHabitat(view, world, "wild-meadow", 16f * view.StoryWalkBudget / 180f);
                    if (world.Id == "astral-reverie")
                    {
                        moved |= PlaceHabitat(view, world, "wild-canopy", 102.5f * view.StoryWalkBudget / 180f);
                        moved |= PlaceHabitat(view, world, "wild-ruins", 72.5f * view.StoryWalkBudget / 180f);
                    }
                    if (moved && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save roadside habitat in " + world.Name);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        [MenuItem("Tools/Aevareth/Platformer/Restore Medicine Landing Camp")]
        public static void AuthorMedicineLandingCamp()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use an isolated batch Editor.");
            var world = FallingStarStory.Find("venomfen-marsh");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
            var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world.Id + ".asset");
            var camp = story.Activities.Single(a => a.NodeId == LocalAdventure.MarshLandingCamp && a.Kind == AdventureKind.Camp);
            string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponent<PlatformerAdventureView>();
                bool moved = PlaceHabitat(view, world, LocalAdventure.MarshLandingCamp, 122.5f);
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var campPosition = points.Single(p => p.Matches(world.Id, LocalAdventure.MarshLandingCamp)).GuidePosition;
                foreach (string id in LocalAdventure.MarshEncounters)
                {
                    var slot = points.Single(p => p.Matches(world.Id, id)).GuidePosition;
                    if (Mathf.Abs(slot.y - campPosition.y) > .15f || Vector2.Distance(slot, campPosition) > 22f)
                        throw new InvalidOperationException("The Medicine Landing camp must share the road with " + id);
                }
                // Keep the raised crossing as a jump between activities. A camp interaction must have a clear approach on the same floor as its art.
                var crossing = view.transform.Find("Exploration Adventure/Raised Route Crossings/Crossing 3");
                if (!crossing || !crossing.TryGetComponent<BoxCollider2D>(out var beam) || beam.isTrigger)
                    throw new InvalidOperationException("Missing Medicine Landing raised crossing.");
                float crossingX = points.Single(p => p.Matches(world.Id, "arrival")).GuidePosition.x + 127.75f;
                foreach (var point in points)
                {
                    var foot = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                    if (foot == null || Mathf.Abs(foot.position.y - campPosition.y) > .15f) continue;
                    if (Mathf.Min(Mathf.Abs(point.GuidePosition.x - crossingX), Mathf.Abs(foot.position.x - crossingX)) < 1.35f)
                        throw new InvalidOperationException("Medicine Landing crossing would obstruct " + point.name);
                }
                if (Mathf.Abs(crossing.position.x - crossingX) > .01f)
                {
                    crossing.position += Vector3.right * (crossingX - crossing.position.x);
                    Record(crossing);
                    moved = true;
                }
                if (moved && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save the Medicine Landing camp.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            if (camp.Title != "Medicine Landing Camp" || camp.RequiredFlags.Length > 0)
            {
                camp.Title = "Medicine Landing Camp";
                camp.RequiredFlags = Array.Empty<string>();
                EditorUtility.SetDirty(story);
                AssetDatabase.SaveAssetIfDirty(story);
            }
            if (LinkMedicineCamp(map))
            {
                EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssetIfDirty(map);
            }
        }

        internal static bool LinkMedicineCamp(MapDefinition map)
        {
            var camp = map.Nodes.Single(n => n.Id == LocalAdventure.MarshLandingCamp);
            bool changed = camp.Title != "Medicine Landing Camp" || camp.AdventureRequiredFlags.Length > 0;
            camp.Title = "Medicine Landing Camp";
            camp.AdventureRequiredFlags = Array.Empty<string>();
            foreach (string id in LocalAdventure.MarshEncounters)
            {
                var slot = map.Nodes.Single(n => n.Id == id);
                if (!slot.NeighborNodeIds.Contains(camp.Id)) { slot.NeighborNodeIds = slot.NeighborNodeIds.Append(camp.Id).ToArray(); changed = true; }
                if (!camp.NeighborNodeIds.Contains(id)) { camp.NeighborNodeIds = camp.NeighborNodeIds.Append(id).ToArray(); changed = true; }
            }
            return changed;
        }

        [MenuItem("Tools/Aevareth/Platformer/Place First Clear Roadside Crossings")]
        public static void AuthorRoadsideCrossings()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use an isolated batch Editor.");
            // Trade two already supported ground positions. The archived puzzle keeps its original checkpoint and artwork.
            var crossings = new[]
            {
                (worldId: "tideglass-coast", archive: "adv-tideglass-coast-act-harbor-ledger-balance", wildlifeX: 49.42f, archiveX: 33.22f),
                (worldId: "emberfall-peaks", archive: "adv-emberfall-peaks-act-mine-breath-dispute", wildlifeX: 77.32f, archiveX: 36.82f)
            };
            foreach (var crossing in crossings)
            {
                var world = FallingStarStory.Find(crossing.worldId);
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = root.GetComponent<PlatformerAdventureView>();
                    bool moved = PlaceHabitat(view, world, "roaming-wild-1", crossing.wildlifeX, crossing.archive);
                    moved |= PlaceHabitat(view, world, crossing.archive, crossing.archiveX);
                    if (moved && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save the roadside crossing in " + world.Name);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        [MenuItem("Tools/Aevareth/Platformer/Open Late District Road Stops")]
        public static void OpenLateDistrictStops()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use an isolated batch Editor.");
            var rests = new[]
            {
                (world: "dawnspire-sanctuary", camp: LocalAdventure.SunTerraceCamp, archive: "adv-dawnspire-sanctuary-act-founders-gate-action", x: 89.32f, oldX: -267.08f),
                (world: "venomfen-marsh", camp: LocalAdventure.ReedbedCamp, archive: "adv-venomfen-marsh-act-clinic-samples-dispute", x: 73.90f, oldX: -339.20f),
                (world: "venomfen-marsh", camp: LocalAdventure.SpringCamp, archive: "adv-venomfen-marsh-act-research-drain-balance", x: 233.20f, oldX: -323.00f)
            };
            foreach (var group in rests.GroupBy(r => r.world))
            {
                var world = FallingStarStory.Find(group.Key);
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world.Id + ".asset");
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = root.GetComponent<PlatformerAdventureView>();
                    bool moved = false;
                    foreach (var r in group)
                    {
                        moved |= PlaceHabitat(view, world, r.camp, r.x, r.archive);
                        moved |= PlaceHabitat(view, world, r.archive, r.oldX);
                        var camp = story.Activities.Single(a => a.NodeId == r.camp && a.Kind == AdventureKind.Camp);
                        if (LocalAdventure.ConfigureDistrictRest(camp)) EditorUtility.SetDirty(story);
                        var node = map.Nodes.Single(n => n.Id == r.camp);
                        if (node.Title != camp.Title || node.AdventureRequiredFlags.Length > 0)
                        {
                            node.Title = camp.Title;
                            node.AdventureRequiredFlags = Array.Empty<string>();
                            EditorUtility.SetDirty(map);
                        }
                    }
                    if (moved && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save rest sites in " + world.Name);
                    AssetDatabase.SaveAssetIfDirty(story);
                    AssetDatabase.SaveAssetIfDirty(map);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AuthorFirstClearEncounters();
        }

        private static bool PlaceHabitat(PlatformerAdventureView view, StoryWorld world, string id, float fromArrival, string exchangedNode = null)
        {
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var point = points.Single(p => p.Matches(world.Id, id));
            var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
            float preferred = points.Single(p => p.Matches(world.Id, "arrival")).GuidePosition.x + fromArrival;
            var surfaces = view.GetComponentsInChildren<BoxCollider2D>(true).Where(c => c.enabled && !c.isTrigger &&
                !c.usedByEffector && c.GetComponentInParent<PlatformerMotor>() == null).Select(c => (
                    left: c.transform.TransformPoint(c.offset - Vector2.right * c.size.x * .5f).x,
                    right: c.transform.TransformPoint(c.offset + Vector2.right * c.size.x * .5f).x,
                    top: c.transform.TransformPoint(c.offset + Vector2.up * c.size.y * .5f).y))
                .Where(floor => Mathf.Abs(floor.top - checkpoint.position.y) < .12f).ToArray();
            float offset = checkpoint.position.x - point.GuidePosition.x;
            var candidates = Enumerable.Range(-64, 129).Select(n => preferred + n * .125f)
                .Where(x => points.All(other => other == point || (exchangedNode != null && other.Matches(world.Id, exchangedNode)) || Mathf.Abs(other.GuidePosition.x - x) >= Spacing - .025f) &&
                    surfaces.Any(floor => Mathf.Min(floor.left, floor.right) + .6f < x + offset &&
                        Mathf.Max(floor.left, floor.right) - .6f > x + offset))
                .OrderBy(x => Mathf.Abs(x - preferred)).ToArray();
            if (candidates.Length == 0) throw new InvalidOperationException("No clear ground for " + world.Id + "/" + id + " near " + preferred);
            float shift = candidates[0] - point.GuidePosition.x;
            if (Mathf.Abs(shift) < .01f) return false;
            var transforms = new HashSet<Transform> { point.transform, checkpoint };
            var actors = new SerializedObject(view.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            var actor = Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i))
                .Single(entry => entry.FindPropertyRelative("LocationId").stringValue == id);
            transforms.Add(((GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue).transform);
            transforms.Add(((Collider2D)actor.FindPropertyRelative("Trigger").objectReferenceValue).transform);
            foreach (var art in view.GetComponentsInChildren<Transform>(true))
                if (art.name == "Terrain Detail - " + id || art.name == "Landmark - " + id || art.name == "Blight At Landmark - " + id)
                    transforms.Add(art);
            foreach (var item in transforms)
            {
                if (transforms.Any(parent => item != parent && item.IsChildOf(parent))) continue;
                item.position += Vector3.right * shift;
                Record(item);
            }
            Debug.Log($"FIRST_CLEAR_HABITAT {world.Id}/{id} at x={point.GuidePosition.x:F2}");
            return true;
        }

        [MenuItem("Tools/Aevareth/Platformer/Register Verdant Scene Checkpoints")]
        public static void AuthorVerdantCheckpointRegistry()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an isolated AEVARETH_TEST_SESSION.");
            var atlas = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Single);
            var owner = atlas.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            var fields = new SerializedObject(owner);
            var entries = fields.FindProperty("_courseScenes");
            var entry = Enumerable.Range(0, entries.arraySize).Select(i => entries.GetArrayElementAtIndex(i))
                .Single(e => ((MapDefinition)e.FindPropertyRelative("Map").objectReferenceValue)?.Id == "verdant-reach");
            var map = (MapDefinition)entry.FindPropertyRelative("Map").objectReferenceValue;
            var template = (PlatformerAdventureView)entry.FindPropertyRelative("Template").objectReferenceValue;
            var scene = EditorSceneManager.OpenPreviewScene(entry.FindPropertyRelative("ScenePath").stringValue);
            string[] supplemental;
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (map.Nodes.Any(n => !course.SupportsLocation(map.Id, n.Id)))
                    throw new InvalidOperationException("A saved Verdant checkpoint is unbound.");
                supplemental = map.Nodes.Where(n => !template.SupportsLocation(map.Id, n.Id)).Select(n => n.Id).ToArray();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            var registered = entry.FindPropertyRelative("SceneOnlyLocations");
            if (!supplemental.SequenceEqual(Enumerable.Range(0, registered.arraySize).Select(i => registered.GetArrayElementAtIndex(i).stringValue)))
            {
                registered.arraySize = supplemental.Length;
                for (int i = 0; i < supplemental.Length; i++) registered.GetArrayElementAtIndex(i).stringValue = supplemental[i];
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(atlas);
                if (!EditorSceneManager.SaveScene(atlas)) throw new InvalidOperationException("Could not save " + atlas.path);
            }
            Debug.Log("COURSE_SCENE_CHECKPOINTS " + map.Id + " " + string.Join(", ", supplemental));
        }

        [MenuItem("Tools/Aevareth/Platformer/Apply Selected World Pacing")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an isolated AEVARETH_TEST_SESSION.");
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (selected == "all")
            {
                foreach (var world in FallingStarStory.Worlds) ApplyWorld(world);
                return;
            }
            ApplyWorld(FallingStarStory.Find(selected) ?? throw new InvalidOperationException("Select a course with AEVARETH_AUTHOR_WORLD."));
        }

        private static void ApplyWorld(StoryWorld world)
        {
            if (world.Index == 0)
            {
                var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (!Arrange(world, view)) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
                return;
            }
            string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
            var course = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (Arrange(world, course.GetComponent<PlatformerAdventureView>()) && PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                    throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private sealed class Stop
        {
            public PlatformerStoryPoint Point;
            public Transform Checkpoint;
            public string Id;
            public float Original, Target;
            public bool Raised, Placed;
            public float Shift => Target - Original;
        }

        private static bool Arrange(StoryWorld world, PlatformerAdventureView view)
        {
            var camera = view.GetComponentInChildren<PlatformerCamera>(true);
            var cameraFields = new SerializedObject(camera);
            var bounds = cameraFields.FindProperty("_bounds").rectValue;
            float width = view.CourseWidth > 0 ? view.CourseWidth : DefaultWidth(world.Index);
            float walk = view.StoryWalkBudget > 0 ? view.StoryWalkBudget : DefaultWalk(world.Index);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
            var stops = new Dictionary<string, Stop>(StringComparer.Ordinal);
            foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                var fields = new SerializedObject(point);
                string id = fields.FindProperty("_locationId").stringValue;
                var checkpoint = (Transform)fields.FindProperty("_checkpoint").objectReferenceValue;
                if (fields.FindProperty("_worldId").stringValue != world.Id || checkpoint == null)
                    throw new InvalidOperationException("Invalid course binding at " + point.name);
                var stop = new Stop { Id = id, Point = point, Checkpoint = checkpoint, Original = point.transform.position.x };
                stops.Add(id, stop);
                string alternative = fields.FindProperty("_alternativeLocationId").stringValue;
                if (!string.IsNullOrEmpty(alternative)) stops.Add(alternative, stop);
            }
            if (map == null || map.Nodes.Any(n => !stops.ContainsKey(n.Id))) throw new InvalidOperationException("Incomplete course " + world.Id);
            var unique = stops.Values.Distinct().OrderBy(s => s.Original).ThenBy(s => s.Id, StringComparer.Ordinal).ToArray();
            var arrival = stops["arrival"];
            foreach (var s in unique) s.Raised = s.Checkpoint.position.y - arrival.Checkpoint.position.y > .5f;
            float factor = walk / 180f;
            float Offset(float units) => arrival.Original + factor * units;
            float min = bounds.xMin, max = bounds.xMax;
            if (width > bounds.width + .1f)
            {
                // Compaction leaves the original ground intact, so a designer can expand back onto it.
                var ground = view.GetComponentsInChildren<BoxCollider2D>(true).Where(c => c.enabled && !c.isTrigger &&
                    !c.usedByEffector && Mathf.Abs(c.transform.TransformPoint(c.offset + Vector2.up * (c.size.y * .5f)).y -
                    arrival.Checkpoint.position.y) < .12f).ToArray();
                min = ground.Min(c => c.transform.TransformPoint(c.offset - Vector2.right * (c.size.x * .5f)).x);
                max = ground.Max(c => c.transform.TransformPoint(c.offset + Vector2.right * (c.size.x * .5f)).x);
                if (width > max - min) throw new InvalidOperationException("Extend the authored ground before widening " + world.Id);
            }
            float east = Mathf.Clamp(arrival.Original + width * .49f, min + width, max);
            float west = east - width;
            var placed = new List<Stop>();
            void Place(Stop s, float x)
            {
                if (s.Placed) return;
                if (x < west + 1 || x > east - 1) throw new InvalidOperationException(s.Id + " exceeds the course bounds.");
                s.Target = x; s.Placed = true; placed.Add(s);
            }
            Place(arrival, arrival.Original);
            float[] beats = { 9, 34, 59, 51, 94, 128, 135 };
            for (int i = 0; i < beats.Length; i++) Place(stops[world.Beats[i].NodeId], Offset(beats[i]));
            Place(stops["shrine"], Offset(115));
            Place(stops["world-passage"], Offset(145));
            if (stops.TryGetValue("sigil-passage", out var sigil)) Place(sigil, Offset(149));
            var investigations = LocalAdventure.Investigations(world.Index);
            for (int i = 0; i < investigations.Length; i++)
                Place(stops[investigations[i].SiteNode], Offset(69 + i * 12));

            // A matched saved width and all required sockets mean the operation was applied already.
            if (Mathf.Abs(bounds.width - width) < .01f && placed.All(s => Mathf.Abs(s.Shift) < .01f))
            {
                Debug.Log("COURSE_PACING_ALREADY_APPLIED " + world.Id);
                bool added = AddDistrictSigns(view, world, arrival.Original, factor);
                return FitPortraitSky(view, cameraFields, bounds) || added;
            }
            var grid = new List<float>();
            for (float x = west + 4; x <= east - 4; x += Spacing) grid.Add(x);
            void Near(Stop s, float preferred)
            {
                if (s.Placed) return;
                var candidates = grid.Where(x => placed.All(p => Mathf.Abs(p.Target - x) >= Spacing - .01f &&
                    (!p.Raised || !s.Raised || Mathf.Abs(p.Target - x) >= 12f)) &&
                    (!s.Raised || (x >= west + 8 && x <= east - 8))).ToArray();
                if (candidates.Length == 0) throw new InvalidOperationException("No supported space for " + world.Id + "/" + s.Id);
                Place(s, candidates.OrderBy(x => Mathf.Abs(x - preferred)).First());
            }
            var jobs = LocalAdventure.Jobs(world.Index);
            for (int i = 0; i < jobs.Length; i++)
            {
                float x = Offset(i == 0 ? 21f : 74f + 22f * (i - 1));
                Near(stops[jobs[i].GiverNode], x);
                Near(stops[jobs[i].SiteNode], i == 0 ? Offset(27) : x + 8f);
            }
            var habitats = map.Nodes.Where(n => n.IsFiniteWild && string.IsNullOrEmpty(n.RequiredStoryFlag) && !stops[n.Id].Placed)
                .OrderBy(n => n.Id == "roaming-wild-1" ? 0 : n.Id.StartsWith("roaming-wild-", StringComparison.Ordinal) ? 1 : 2)
                .Take(3 + world.Index).ToArray();
            for (int i = 0; i < habitats.Length; i++) Near(stops[habitats[i].Id], Offset(Mathf.Lerp(19, 123, (i + .5f) / habitats.Length)));
            var chapterFlags = new HashSet<string>(world.Beats.Select(b => AdventureFlags.Done(b.Id)));
            var catalog = RealmAdventureCatalog.Load();
            bool IsActiveTrainer(MapNodeDefinition node)
            {
                var activity = !string.IsNullOrWhiteSpace(node.AdventureId)
                    ? catalog.FindActivity(node.AdventureId) : catalog.FindAt(world.Id, node.Id);
                return activity == null || !catalog.IsRetired(activity) && activity.Kind == AdventureKind.Challenge;
            }
            var trainers = map.Nodes.Where(n => n.Trigger == NodeTrigger.Trainer && !stops[n.Id].Placed &&
                    n.AdventureRequiredFlags.All(chapterFlags.Contains) && IsActiveTrainer(n))
                .OrderBy(n => n.Id == "sparring" ? 0 : 1).Take(1 + world.Index / 3).ToArray();
            for (int i = 0; i < trainers.Length; i++) Near(stops[trainers[i].Id], Offset(78 + 15 * i));
            foreach (var s in unique.OrderByDescending(s => s.Raised))
                Near(s, Mathf.Lerp(west + 6, east - 6, Mathf.InverseLerp(bounds.xMin, bounds.xMax, s.Original)));

            MoveBindings(view, world, stops, unique, west, east);
            bounds.x = west; bounds.width = width;
            cameraFields.FindProperty("_bounds").rectValue = bounds;
            cameraFields.ApplyModifiedPropertiesWithoutUndo();
            view.CourseWidth = width;
            view.StoryWalkBudget = walk;
            Record(view);
            AddDistrictSigns(view, world, arrival.Original, factor, true);
            FitPortraitSky(view, cameraFields, bounds);
            Debug.Log("COURSE_PACING_APPLIED " + world.Id + " width=" + width + " stops=" + stops.Count);
            return true;
        }

        private static bool FitPortraitSky(PlatformerAdventureView view, SerializedObject follow, Rect bounds)
        {
            var camera = ((Component)follow.targetObject).GetComponent<Camera>();
            var layers = new SerializedObject(view.GetComponent<PlatformerParallax>()).FindProperty("_layers");
            var tiles = new List<(SpriteRenderer renderer, Vector2 factor)>();
            for (int i = 0; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                var t = (Transform)layer.FindPropertyRelative("Transform").objectReferenceValue;
                if (t != null && t.TryGetComponent<SpriteRenderer>(out var renderer) && renderer.sprite != null)
                    tiles.Add((renderer, layer.FindPropertyRelative("Factor").vector2Value));
            }
            var far = tiles.GroupBy(tile => (tile.renderer.sprite, tile.factor, tile.renderer.sortingOrder))
                .Where(row => row.Count() > 1).OrderByDescending(row => row.Key.factor.x).ThenBy(row => row.Key.sortingOrder).First();
            float half = Mathf.Max(camera.orthographicSize, follow.FindProperty("_minimumHorizontalHalfSpan").floatValue * 24f / 9f);
            float low = bounds.yMin + half, high = bounds.yMax - half;
            if (high < low) high = low = bounds.center.y;
            var reference = far.First().renderer.bounds;
            // The parallax owner can enable after the camera has snapped to a saved position at any supported aspect.
            float baseHalf = camera.orthographicSize;
            float startLow = Mathf.Min(camera.transform.position.y, Mathf.Min(bounds.center.y, bounds.yMin + baseHalf));
            float startHigh = Mathf.Max(camera.transform.position.y, Mathf.Max(bounds.center.y, bounds.yMax - baseHalf));
            float response = far.Key.factor.y;
            float bottom = low - half + Mathf.Min((startLow - low) * response, (startHigh - low) * response);
            float top = high + half + Mathf.Max((startLow - high) * response, (startHigh - high) * response);
            if (reference.min.y <= bottom && reference.max.y >= top) return false;
            float zoom = Mathf.Max(1f, (top - bottom + .12f) / reference.size.y);
            float middle = (top + bottom) * .5f;
            foreach (var tile in far)
            {
                var renderer = tile.renderer;
                var center = renderer.bounds.center;
                float x = camera.transform.position.x + (center.x - camera.transform.position.x) * zoom;
                renderer.transform.localScale *= zoom;
                var resized = renderer.bounds.center;
                renderer.transform.position += new Vector3(x - resized.x, middle - resized.y, 0);
                Record(renderer.transform);
            }
            return true;
        }

        private static bool AddDistrictSigns(PlatformerAdventureView view, StoryWorld world, float start, float scale, bool reposition = false)
        {
            var group = view.transform.Find("District Waymarks");
            if (group != null && !reposition) return false;
            var clue = view.GetComponentsInChildren<TextMesh>(true).First(t => t.name == "Refuge Clue");
            if (group == null)
            {
                group = new GameObject("District Waymarks").transform;
                group.SetParent(view.transform, false);
            }
            var arrival = view.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(world.Id, "arrival"));
            float ground = arrival.GuidePosition.y;
            var names = Districts[world.Index];
            for (int i = 0; i < names.Length; i++)
            {
                // Each sign uses the course's own legible clue lettering above the road and below high landmarks.
                var sign = group.Find(names[i])?.GetComponent<TextMesh>();
                if (sign == null)
                {
                    sign = UnityEngine.Object.Instantiate(clue.gameObject, group).GetComponent<TextMesh>();
                    sign.name = names[i];
                    sign.text = names[i];
                    sign.anchor = TextAnchor.UpperCenter;
                    sign.alignment = TextAlignment.Center;
                    sign.gameObject.SetActive(true);
                }
                sign.transform.position = new Vector3(start + scale * Mathf.Lerp(3, 111, i / (float)(names.Length - 1)), ground + 4.3f, 0);
                Record(sign.transform);
            }
            return true;
        }

        private static void Record(UnityEngine.Object obj)
        {
            EditorUtility.SetDirty(obj);
            if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        }

        private static void MoveBindings(PlatformerAdventureView view, StoryWorld world, Dictionary<string, Stop> stops, Stop[] unique, float west, float east)
        {
            var shifts = new Dictionary<Transform, float>();
            void Shift(Transform t, float amount)
            {
                if (t != null) shifts[t] = amount;
            }
            foreach (var stop in unique)
            {
                Shift(stop.Point.transform, stop.Shift);
                Shift(stop.Checkpoint, stop.Shift);
            }
            var fields = new SerializedObject(view.GetComponent<PlatformerStoryPresentation>());
            var actors = fields.FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var entry = actors.GetArrayElementAtIndex(i);
                if (!stops.TryGetValue(entry.FindPropertyRelative("LocationId").stringValue, out var stop)) continue;
                if (entry.FindPropertyRelative("Visual").objectReferenceValue is GameObject visual) Shift(visual.transform, stop.Shift);
                if (entry.FindPropertyRelative("Trigger").objectReferenceValue is Collider2D trigger) Shift(trigger.transform, stop.Shift);
            }
            var all = view.GetComponentsInChildren<Transform>(true);
            foreach (var t in all)
            {
                int split = t.name.IndexOf(" - ", StringComparison.Ordinal);
                if (split < 0 || !stops.TryGetValue(t.name.Substring(split + 3), out var stop)) continue;
                switch (t.name.Substring(0, split))
                {
                    case "Discovery": case "Hidden Refuge": case "Legendary Clues":
                    case "Terrain Detail": case "Landmark": case "Blight At Landmark":
                        Shift(t, stop.Shift); break;
                }
            }
            // Verdant also has individually authored landmarks beside its triggers.
            if (world.Index == 0)
            {
                var parallax = new HashSet<Transform>();
                foreach (var component in view.GetComponentsInChildren<PlatformerParallax>(true))
                {
                    var layers = new SerializedObject(component).FindProperty("_layers");
                    for (int i = 0; i < layers.arraySize; i++) parallax.Add((Transform)layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue);
                }
                foreach (Transform t in view.transform)
                {
                    if (shifts.ContainsKey(t) || parallax.Contains(t) || t.GetComponent<Collider2D>() != null || t.GetComponent<SpriteRenderer>() == null) continue;
                    var nearest = unique.OrderBy(s => Mathf.Abs(s.Original - t.position.x)).First();
                    if (Mathf.Abs(nearest.Original - t.position.x) <= 1.2f) Shift(t, nearest.Shift);
                }
            }
            var story = view.transform.Find("Falling Star Story");
            var first = stops[world.Beats[0].NodeId];
            var boss = stops[world.Beats[5].NodeId];
            foreach (Transform t in story)
            {
                if (shifts.ContainsKey(t) || t.GetComponent<PlatformerStoryProp>() != null || t.GetComponent<PlatformerQuestMarker>() != null) continue;
                int beat = 0;
                if (t.name.StartsWith("Guest ", StringComparison.Ordinal) || t.name == "Celebration Burst") beat = 7;
                else if (t.name.Contains("Fragment") || t.name.Contains("Star Core")) beat = 5;
                else if (t.name.Contains("Neighbor") || t.name.Contains("Traveler") || t.name == "Freed Burst") beat = 4;
                else if (t.name == "Recovery Burst") beat = 6;
                else if (t.name.Contains("Barrier") || t.name.Contains(" Ice Wall") || t.name == "Cleared Burst" || t.name == "Lit Burst" || t.name == "Blight Thorns") beat = 2;
                if (beat != 0) Shift(t, stops[world.Beats[beat-1].NodeId].Shift);
                else
                {
                    float u = Mathf.InverseLerp(first.Original, boss.Original, t.position.x);
                    Shift(t, Mathf.Lerp(first.Shift, boss.Shift, u));
                    if (t.name == "Recovered Air" && t.TryGetComponent<ParticleSystem>(out var particles))
                    {
                        var shape = particles.shape; var scale = shape.scale;
                        scale.x *= (boss.Target - first.Target) / (boss.Original - first.Original);
                        shape.scale = scale; Record(particles);
                    }
                }
            }
            foreach (var wall in all.Where(t => t.name == "East Boundary" || t.name == "West Boundary"))
                Shift(wall, (wall.name == "East Boundary" ? east + .4f : west - .4f) - wall.position.x);
            var crossings = view.transform.Find("Exploration Adventure/Raised Route Crossings");
            if (crossings != null)
            {
                var street = unique.OrderBy(s => s.Target).ToArray();
                var gaps = new List<float>();
                for (int i = 1; i < street.Length; i++)
                {
                    float left = street[i - 1].Target, right = street[i].Target;
                    for (float x = left + 2.5f; x <= right - 2.5f; x += 4f)
                        if (street.All(s => Mathf.Abs(s.Checkpoint.position.x + s.Shift - x) > 1.1f))
                            gaps.Add(x);
                }
                foreach (Transform crossing in crossings)
                {
                    if (crossing.GetComponent<BoxCollider2D>() is not { enabled: true }) continue;
                    if (gaps.Count == 0) throw new InvalidOperationException("No clear route crossing at " + crossing.name);
                    float x = gaps.OrderBy(p => Mathf.Abs(p - crossing.position.x)).First();
                    Shift(crossing, x - crossing.position.x);
                    gaps.RemoveAll(p => Mathf.Abs(p - x) < 4f);
                }
            }
            // Child sockets already travel with their parent. Apply each world-space translation once.
            foreach (var pair in shifts)
            {
                if (Mathf.Abs(pair.Value) < .0001f) continue;
                var ancestor = pair.Key.parent;
                while (ancestor != null && !shifts.ContainsKey(ancestor)) ancestor = ancestor.parent;
                float inherited = ancestor == null ? 0f : shifts[ancestor];
                if (Mathf.Abs(pair.Value - inherited) < .0001f) continue;
                pair.Key.position += Vector3.right * (pair.Value - inherited);
                Record(pair.Key);
            }
        }
    }
}
