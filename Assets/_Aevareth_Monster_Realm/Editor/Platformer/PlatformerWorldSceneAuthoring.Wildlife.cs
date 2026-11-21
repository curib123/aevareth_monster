using System;
using System.Linq;
using System.Collections.Generic;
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
        private const string WildlifeSheet = CampaignRoot + "Art/Worlds/Platformer/Adventure/wildlife-flight.png";
        private const string ElementalFlightSheet = CampaignRoot + "Art/Worlds/Platformer/Adventure/elemental-flight.png";
        private static readonly string[] FlightSpecies = { "Swallow", "Butterfly", "Gull", "Dragonfly",
            "Spark Moth", "Seedwing", "Lantern Moth", "Crystal Mote" };
        private static readonly int[] RegionalFlight = { 0, 2, 0, 5, 4, 2, 0, 6, 3, 7 };

        [MenuItem("Tools/Aevareth/Platformer/Apply Wildlife And Residents")]
        public static void AuthorWildlifeAndResidents() => AuthorWildlife(false);

        [MenuItem("Tools/Aevareth/Platformer/Update Regional Flight Paths")]
        public static void AuthorRegionalFlights() => AuthorWildlife(true);

        [MenuItem("Tools/Aevareth/Platformer/Refresh Arrival Habitat Artwork")]
        public static void RefreshArrivalHabitatArtwork()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Run in a closed clean batch Editor with AEVARETH_TEST_SESSION.");
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + world.Id + ".asset");
                RefreshArrivalHabitatArtwork(map, world.Index);
            }
        }

        internal static void RefreshArrivalHabitatArtwork(MapDefinition map, int worldIndex)
        {
            const string location = "roaming-wild-1";
            var node = map.Nodes.Single(n => n.Id == location && n.Trigger == NodeTrigger.Wild);
            var monster = node.WildPool.Single();
            var expected = monster.GetFrontForLevel(monster.ResolveEncounterLevel(node.Level));
            var policy = MonsterStageSizing.Load();
            bool Refresh(GameObject course)
            {
                var presentation = course.GetComponent<PlatformerStoryPresentation>();
                var actors = new SerializedObject(presentation).FindProperty("_actors");
                var actor = Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i))
                    .Single(item => item.FindPropertyRelative("WorldId").stringValue == map.Id &&
                        item.FindPropertyRelative("LocationId").stringValue == location);
                var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
                return MonsterStageSizingAuthoring.UpdateWorldEncounterSprite(visual, expected, policy);
            }

            // Fit the scene's own ground placement before changing the inherited sprite.
            string scenePath = CampaignRoot + "Scenes/Platformer/" + map.DisplayName + ".unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                bool spriteChanged = Refresh(view.gameObject);
                int labelsAdjusted = MonsterStageSizingAuthoring.EnsureWorldLabelClearance(view.gameObject, policy);
                if (spriteChanged || labelsAdjusted > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scenePath);
                    Debug.Log("ARRIVAL_HABITAT_ARTWORK " + scenePath + " " + monster.Id + " level=" + node.Level + " labels=" + labelsAdjusted);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }

            if (worldIndex == 0) return;
            string prefabPath = CampaignRoot + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[worldIndex];
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (Refresh(prefab)) SaveExplorationCourse(prefab, prefabPath, default, worldIndex);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static void AuthorWildlife(bool flightsOnly)
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Run in a closed clean batch Editor with AEVARETH_TEST_SESSION.");
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            var worlds = FallingStarStory.Worlds.Where(w => selected == "all" || w.Id == selected).ToArray();
            if (worlds.Length == 0) throw new InvalidOperationException("Select a world or all using AEVARETH_AUTHOR_WORLD.");
            string[] frames = FlightSpecies.SelectMany(kind => Enumerable.Range(0, 4).Select(i => kind + i)).ToArray();
            var wildlife = ImportDiscoverySprites(WildlifeSheet, 4, 4, frames.Take(16).ToArray(), false, true)
                .Concat(ImportDiscoverySprites(ElementalFlightSheet, 4, 4, frames.Skip(16).ToArray(), false, true)).ToArray();
            foreach (var world in worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + world.Id + ".asset");
                string path = CampaignRoot + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                Scene scene = default;
                GameObject course = null;
                try
                {
                    if (map == null || EditorUtility.IsDirty(map)) throw new InvalidOperationException("Preserve dirty or missing map " + world.Id);
                    if (world.Index == 0)
                    {
                        scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
                        course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    }
                    else course = PrefabUtility.LoadPrefabContents(path);
                    bool changed = false;
                    if (flightsOnly)
                    {
                        if (AddRegionalFlights(course, world, wildlife)) SaveExplorationCourse(course, path, scene, world.Index);
                        continue;
                    }
                    var reserve = map.Nodes.Single(n => n.Id == "roaming-wild-8");
                    foreach (var node in map.Nodes.Where(n => n.Trigger == NodeTrigger.Wild && !n.Legendary))
                    {
                        bool practice = node == reserve;
                        if (node.PracticeReserve == practice && node.AllowReplay == practice) continue;
                        node.PracticeReserve = node.AllowReplay = practice;
                        EditorUtility.SetDirty(map);
                    }
                    if (world.Id == "venomfen-marsh") changed |= AddMedicineWildlife(course, map);
                    changed |= AddReserveSign(course, map, reserve);
                    changed |= AddRegionalFlights(course, world, wildlife);
                    changed |= AddResidentPatrols(course, world);
                    if (changed) SaveExplorationCourse(course, path, scene, world.Index);
                    AssetDatabase.SaveAssetIfDirty(map);
                    Debug.Log("WILDLIFE " + world.Id + " authored=" + changed);
                }
                finally
                {
                    if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    else if (course != null) PrefabUtility.UnloadPrefabContents(course);
                }
            }
        }

        private static bool AddMedicineWildlife(GameObject course, MapDefinition map)
        {
            bool changed = false;
            var hub = map.Nodes.Single(n => n.Id == LocalAdventure.Jobs(8).Single(j => j.Key == "medicine-landing").GiverNode);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            float center = points.Single(p => p.Matches(map.Id, hub.Id)).transform.localPosition.x;
            float floor = points.Single(p => p.Matches(map.Id, "arrival")).GuidePosition.y - .03f;
            for (int i = 0; i < LocalAdventure.MarshEncounters.Length; i++)
            {
                string id = LocalAdventure.MarshEncounters[i];
                var node = map.Nodes.SingleOrDefault(n => n.Id == id);
                if (node == null)
                {
                    node = new MapNodeDefinition { Id = id, Title = i == 0 ? "Reed-bank visitor" : "Landing visitor", Trigger = NodeTrigger.Wild,
                        WildPool = new[] { map.EncounterPool[i] }, Level = map.Nodes.Single(n => n.Id == "wild-meadow").Level,
                        NeighborNodeIds = new[] { hub.Id }, RequiredStoryFlag = WorldSession.LocalJobActiveFlag("venomfen-marsh-local-medicine-landing"),
                        GrantedStoryFlag = id + "-cleared", AllowReplay = false, HideUntilUnlocked = true };
                    AddExplorationNode(map, node); EditorUtility.SetDirty(map); changed = true;
                }
                if (course.GetComponent<PlatformerAdventureView>().SupportsLocation(map.Id, id)) continue;
                float x = ClearExplorationX(course.GetComponentsInChildren<PlatformerStoryPoint>(true), center + (i == 0 ? -8f : 8f));
                AppendCourseLocations(course, map, new[] { node }, x, 4f, floor);
                changed = true;
            }
            if (PlatformerCoursePacing.LinkMedicineCamp(map)) EditorUtility.SetDirty(map);
            if (changed) AppendActorBindings(course.GetComponent<PlatformerAdventureView>(), map);
            return changed;
        }

        private static SerializedProperty WildlifeActor(GameObject course, string id)
        {
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("LocationId").stringValue == id) return actor;
            }
            throw new InvalidOperationException("Missing authored actor " + id);
        }

        private static bool AddReserveSign(GameObject course, MapDefinition map, MapNodeDefinition node)
        {
            var actor = WildlifeActor(course, node.Id);
            if (actor.FindPropertyRelative("PracticeSign").objectReferenceValue != null) return false;
            var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
            var point = ((Collider2D)actor.FindPropertyRelative("Trigger").objectReferenceValue).GetComponent<PlatformerStoryPoint>();
            var group = new GameObject("Wildlife Reserve Sign");
            group.transform.SetParent(point.transform, false);
            group.transform.position = new Vector3(point.transform.position.x, point.GuidePosition.y + .6f, 0f);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CampaignRoot + "Art/Worlds/Platformer/Verdant Reach/fernbrook-waymarker.png");
            if (sprite == null) throw new InvalidOperationException("Reserve sign artwork is unavailable.");
            var art = new GameObject("Trail marker", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            art.transform.SetParent(group.transform, false);
            art.sprite = sprite; art.sortingOrder = 4;
            art.transform.localScale = Vector3.one * (1.25f / sprite.bounds.size.y);
            var template = visual.GetComponentInChildren<TextMesh>(true);
            if (template != null)
            {
                var label = UnityEngine.Object.Instantiate(template, group.transform);
                label.name = "Reserve Label"; label.text = "Wildlife reserve\nTap to track";
                label.transform.localPosition = new Vector3(0, .9f, 0);
                label.anchor = TextAnchor.LowerCenter; label.alignment = TextAlignment.Center;
            }
            group.SetActive(false);
            actor.FindPropertyRelative("PracticeSign").objectReferenceValue = group;
            actor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            CampaignReference(point, "_practiceSign", group); CampaignReference(point, "_tapArtwork", art);
            foreach (var controls in course.GetComponentsInChildren<PlatformerTouchControls>(true))
            {
                var fields = new SerializedObject(controls); var taps = fields.FindProperty("_tapTargets");
                int i = taps.arraySize++; taps.GetArrayElementAtIndex(i).objectReferenceValue = point;
                fields.ApplyModifiedPropertiesWithoutUndo();
            }
            return true;
        }

        private static bool AddRegionalFlights(GameObject course, StoryWorld world, Sprite[] sprites)
        {
            var flights = course.GetComponentInChildren<PlatformerAmbientFlights>(true);
            bool created = flights == null;
            if (created)
            {
                var group = new GameObject("Ambient Wildlife Flights");
                group.transform.SetParent(course.transform, false);
                flights = group.AddComponent<PlatformerAmbientFlights>();
            }
            var view = course.GetComponent<PlatformerAdventureView>();
            var fields = new SerializedObject(flights); fields.FindProperty("_camera").objectReferenceValue = view.CourseCamera;
            fields.FindProperty("_course").objectReferenceValue = view;
            var regions = LoadElementalFlightColors(world.Index);
            var slots = fields.FindProperty("_flights"); slots.arraySize = world.Index == 0 ? 3 : 2;
            bool changed = created;
            for (int i = 0; i < slots.arraySize; i++)
            {
                int species = world.Index == 0 ? new[] { 0, 1, 3 }[i] : RegionalFlight[world.Index];
                if (world.Index == 6 && i == 1) species = 1;
                var slot = slots.GetArrayElementAtIndex(i);
                var socket = slot.FindPropertyRelative("Body");
                var renderer = socket.objectReferenceValue as SpriteRenderer;
                bool newSocket = renderer == null;
                if (newSocket)
                {
                    renderer = new GameObject(FlightSpecies[species], typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    renderer.transform.SetParent(flights.transform, false);
                    socket.objectReferenceValue = renderer;
                    renderer.sortingOrder = i == 0 ? -8 : 2;
                    renderer.color = regions;
                    renderer.enabled = false;
                }
                if (newSocket || renderer.sprite != sprites[species * 4])
                {
                    renderer.gameObject.name = FlightSpecies[species] + " " + (i + 1);
                    renderer.sprite = sprites[species * 4];
                    renderer.color = species >= 4 ? Color.white : regions;
                    renderer.transform.localScale = Vector3.one * ((species == 0 || species == 2 ? .95f : .48f) / renderer.sprite.bounds.size.x);
                    changed = true;
                }
                var frames = slot.FindPropertyRelative("Frames"); frames.arraySize = 4;
                for (int j = 0; j < 4; j++) frames.GetArrayElementAtIndex(j).objectReferenceValue = sprites[species * 4 + j];
                if (world.Index == 9 || world.Index == 8 && i == 0)
                {
                    string node = world.Index == 9 ? (i == 0 ? world.Beats[5].NodeId : LocalAdventure.Investigations(9)[1].SiteNode)
                        : LocalAdventure.Jobs(8).Single(job => job.Key == "clinic-tap").SiteNode;
                    var anchor = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(world.Id, node));
                    slot.FindPropertyRelative("Anchor").objectReferenceValue = anchor.transform;
                    slot.FindPropertyRelative("Motion").enumValueIndex = (int)(world.Index == 9 ?
                        PlatformerAmbientFlights.Path.Orbit : PlatformerAmbientFlights.Path.Land);
                    slot.FindPropertyRelative("Radius").vector2Value = world.Index == 9 ? new Vector2(1.35f, .7f) : new Vector2(2.1f, .95f);
                }
                if (!newSocket) continue;
                slot.FindPropertyRelative("Height").floatValue = i == 0 ? .58f : i == 1 ? -.12f : -.36f;
                slot.FindPropertyRelative("Depth").floatValue = i == 0 ? .75f : .38f;
                slot.FindPropertyRelative("Seconds").floatValue = 5f + i * 1.6f + world.Index * .12f;
                slot.FindPropertyRelative("Interval").floatValue = 6f + i * 2.2f;
                slot.FindPropertyRelative("WingBeat").floatValue = species == 1 || species == 3 ? 10f : 5f;
                slot.FindPropertyRelative("BeginsAfterStep").stringValue = i == 0 ? world.Beats[5].Id :
                    world.Index == 0 && i == 1 ? world.Beats[1].Id : "";
            }
            return fields.ApplyModifiedPropertiesWithoutUndo() || changed;
        }

        // Flyers read clearly on a portrait screen: a swallow or gull is about 1.5 units wide, a smaller flyer about .8, and each world
        // always has an unlocked third flyer, so something crosses the sky every few seconds before the story restores the rest.
        [MenuItem("Tools/Aevareth/Platformer/Brighten Ambient Flights")]
        public static void BrightenAmbientFlights()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Run in a closed clean batch Editor with AEVARETH_TEST_SESSION.");
            foreach (var world in FallingStarStory.Worlds)
            {
                string path = CampaignRoot + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                Scene scene = default;
                GameObject course = null;
                try
                {
                    if (world.Index == 0)
                    {
                        scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Additive);
                        course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                    }
                    else course = PrefabUtility.LoadPrefabContents(path);
                    BrightenFlights(course);
                    SaveExplorationCourse(course, path, scene, world.Index);
                }
                finally
                {
                    if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    else if (course != null) PrefabUtility.UnloadPrefabContents(course);
                }
            }
        }

        private static void BrightenFlights(GameObject course)
        {
            var flights = course.GetComponentInChildren<PlatformerAmbientFlights>(true);
            if (flights == null) throw new InvalidOperationException("The course has no ambient flights.");
            var fields = new SerializedObject(flights);
            var slots = fields.FindProperty("_flights");
            if (slots.arraySize == 2)
            {
                var source = (SpriteRenderer)slots.GetArrayElementAtIndex(1).FindPropertyRelative("Body").objectReferenceValue;
                var copy = UnityEngine.Object.Instantiate(source.gameObject, flights.transform);
                copy.name = source.name.Substring(0, source.name.LastIndexOf(' ')) + " 3";
                copy.GetComponent<SpriteRenderer>().enabled = false;
                slots.arraySize = 3;
                var added = slots.GetArrayElementAtIndex(2);
                added.FindPropertyRelative("Body").objectReferenceValue = copy.GetComponent<SpriteRenderer>();
                added.FindPropertyRelative("Height").floatValue = .3f;
                added.FindPropertyRelative("Depth").floatValue = .6f;
                added.FindPropertyRelative("Seconds").floatValue = 6.5f;
                added.FindPropertyRelative("BeginsAfterStep").stringValue = "";
            }
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i);
                var body = (SpriteRenderer)slot.FindPropertyRelative("Body").objectReferenceValue;
                var first = (Sprite)slot.FindPropertyRelative("Frames").GetArrayElementAtIndex(0).objectReferenceValue;
                bool large = first.name.StartsWith("Swallow", StringComparison.Ordinal) || first.name.StartsWith("Gull", StringComparison.Ordinal);
                body.transform.localScale = Vector3.one * ((large ? 1.5f : .8f) / first.bounds.size.x);
                slot.FindPropertyRelative("Interval").floatValue = 3.5f + i * 1.2f;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Color LoadElementalFlightColors(int index)
        {
            var colors = new[] { Color.white, Color.white, new Color(1,.58f,.36f), new Color(.76f,1,.84f), new Color(.8f,.82f,1),
                new Color(.84f,.95f,1), new Color(1,.92f,.67f), new Color(.77f,.7f,1), Color.white, new Color(.77f,.82f,1) };
            return colors[index];
        }

        private static bool AddResidentPatrols(GameObject course, StoryWorld world)
        {
            bool changed = false;
            var view = course.GetComponent<PlatformerAdventureView>();
            var supports = course.GetComponentsInChildren<BoxCollider2D>(true).Where(b => b.enabled && !b.isTrigger).ToArray();
            var ids = LocalAdventure.Jobs(world.Index).Select(job => (job.GiverNode, job.Id(world.Id)))
                .Concat(new[] { (world.Beats[3].NodeId, world.Beats[5].Id) });
            int index = 0;
            foreach (var (id, restored) in ids)
            {
                var actor = WildlifeActor(course, id);
                if (actor.FindPropertyRelative("StaysAfterStepId").stringValue == "" && id != world.Beats[3].NodeId)
                {
                    actor.FindPropertyRelative("StaysAfterStepId").stringValue = restored;
                    actor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
                if (visual.GetComponent<PlatformerResidentPatrol>() != null) continue;
                var point = ((Collider2D)actor.FindPropertyRelative("Trigger").objectReferenceValue).GetComponent<PlatformerStoryPoint>();
                Vector2 feet = point.GuidePosition;
                float x = visual.transform.position.x;
                var support = supports.Where(b =>
                {
                    Vector3 c = b.transform.TransformPoint(b.offset);
                    float half = Mathf.Abs(b.transform.lossyScale.x * b.size.x) * .5f;
                    float top = c.y + Mathf.Abs(b.transform.lossyScale.y * b.size.y) * .5f;
                    return Mathf.Abs(top - feet.y) < .18f && x > c.x - half + .34f && x < c.x + half - .34f;
                }).OrderByDescending(b => b.size.x * Mathf.Abs(b.transform.lossyScale.x)).FirstOrDefault();
                if (support == null) continue;
                var patrol = visual.AddComponent<PlatformerResidentPatrol>();
                var fields = new SerializedObject(patrol);
                fields.FindProperty("_visual").objectReferenceValue = visual.transform;
                fields.FindProperty("_body").objectReferenceValue = visual.GetComponentInChildren<SpriteRenderer>(true);
                fields.FindProperty("_player").objectReferenceValue = CampaignPlayerBody(course).transform;
                fields.FindProperty("_point").objectReferenceValue = point;
                fields.FindProperty("_course").objectReferenceValue = view;
                fields.FindProperty("_support").objectReferenceValue = support;
                fields.FindProperty("_restoredStep").stringValue = restored;
                fields.FindProperty("_pause").floatValue = 1.45f + .28f * (index++ % 4);
                fields.ApplyModifiedPropertiesWithoutUndo(); changed = true;
            }
            return changed;
        }
    }
}
