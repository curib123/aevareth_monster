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
        private static readonly string[] FlightSpecies = { "Swallow", "Butterfly", "Gull", "Dragonfly" };
        private static readonly int[] RegionalFlight = { 0, 2, 0, 1, 3, 2, 1, 1, 3, 1 };

        [MenuItem("Tools/Aevareth/Platformer/Apply Wildlife And Residents")]
        public static void AuthorWildlifeAndResidents()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Run in a closed clean batch Editor with AEVARETH_TEST_SESSION.");
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            var worlds = FallingStarStory.Worlds.Where(w => selected == "all" || w.Id == selected).ToArray();
            if (worlds.Length == 0) throw new InvalidOperationException("Select a world or all using AEVARETH_AUTHOR_WORLD.");
            string[] frames = FlightSpecies.SelectMany(kind => Enumerable.Range(0, 4).Select(i => kind + i)).ToArray();
            var wildlife = ImportDiscoverySprites(WildlifeSheet, 4, 4, frames, false, true);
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
            if (course.GetComponentInChildren<PlatformerAmbientFlights>(true) != null) return false;
            var group = new GameObject("Ambient Wildlife Flights"); group.transform.SetParent(course.transform, false);
            var flights = group.AddComponent<PlatformerAmbientFlights>();
            var view = course.GetComponent<PlatformerAdventureView>();
            var fields = new SerializedObject(flights); fields.FindProperty("_camera").objectReferenceValue = view.CourseCamera;
            fields.FindProperty("_course").objectReferenceValue = view;
            var regions = LoadElementalFlightColors(world.Index);
            var slots = fields.FindProperty("_flights"); slots.arraySize = world.Index == 0 ? 3 : 2;
            for (int i = 0; i < slots.arraySize; i++)
            {
                int species = world.Index == 0 ? new[] { 0, 1, 3 }[i] : RegionalFlight[world.Index];
                string name = FlightSpecies[species];
                var renderer = new GameObject(name + " " + (i + 1), typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                renderer.transform.SetParent(group.transform, false); renderer.sprite = sprites[species * 4];
                renderer.sortingOrder = i == 0 ? -8 : 2; renderer.color = regions;
                renderer.transform.localScale = Vector3.one * ((species == 0 || species == 2 ? .95f : .42f) / sprites[species * 4].bounds.size.x);
                renderer.enabled = false;
                var slot = slots.GetArrayElementAtIndex(i); slot.FindPropertyRelative("Body").objectReferenceValue = renderer;
                var frames = slot.FindPropertyRelative("Frames"); frames.arraySize = 4;
                for (int j = 0; j < 4; j++) frames.GetArrayElementAtIndex(j).objectReferenceValue = sprites[species * 4 + j];
                slot.FindPropertyRelative("Height").floatValue = i == 0 ? .58f : i == 1 ? -.12f : -.36f;
                slot.FindPropertyRelative("Depth").floatValue = i == 0 ? .75f : .38f;
                slot.FindPropertyRelative("Seconds").floatValue = 5f + i * 1.6f + world.Index * .12f;
                slot.FindPropertyRelative("Interval").floatValue = 6f + i * 2.2f;
                slot.FindPropertyRelative("WingBeat").floatValue = species == 1 || species == 3 ? 10f : 5f;
                slot.FindPropertyRelative("BeginsAfterStep").stringValue = i == 0 ? world.Beats[5].Id :
                    world.Index == 0 && i == 1 ? world.Beats[1].Id : "";
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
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
