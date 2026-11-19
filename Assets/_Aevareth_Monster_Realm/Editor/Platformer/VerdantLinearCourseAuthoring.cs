using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, idempotent authoring that returns Verdant Reach to one linear, horizontal road.
    /// Floating platforms, vines and raised ledges stay in the saved assets as scenery only: their
    /// colliders and climb volumes are disabled. Every reward, hidden monster and shelter that used to
    /// sit on a raised ledge is placed on the ground road. Never runs on import, startup or Play Mode entry.
    /// </summary>
    public static class VerdantLinearCourseAuthoring
    {
        public const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        public const float GroundCheckpointY = 0.34871557f, GroundStoryY = 1.3187156f, GroundVisualY = 0.31871557f;

        // Raised ledges and vines in the base course: scenery only.
        public static readonly string[] PrefabScenery = { "Branching Vertical Exploration", "Optional Elevated Walks" };
        // Scene-owned raised discoveries and route crossings: scenery only.
        public static readonly string[] SceneScenery = { "Exploration Adventure" };

        /// <summary>Story slot (x) on the ground road for each former raised discovery; free of every other trigger.</summary>
        public static readonly (string Location, float StoryX)[] SceneSlots =
        {
            ("roaming-wild-4", 32.6f), ("exploration-cache-4", 51.6f), ("roaming-wild-2", 127.6f),
            ("roaming-wild-3", 175.1f), ("exploration-cache-3", 203.6f)
        };

        public const float KodoreiTriggerHeight = 2.2f;
        public const float KodoreiStoryX = 232.6f, KodoreiCheckpointX = 231.2f, KodoreiVisualX = 233.1f;

        [MenuItem("Tools/Aevareth/Platformer/Make Verdant Reach Linear")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            using (var course = ExplorationWorldAudit.OpenCourse.Open("verdant-reach"))
            {
                if (course.Root.GetComponent<PlatformerAdventureView>().CourseWidth > 0)
                {
                    Debug.Log("Verdant already has its compact authored road. Tune its current course layout in the Inspector.");
                    return;
                }
            }
            AuthorPrefab();
            AuthorScene();
            Debug.Log("Verdant Reach is one linear horizontal course; raised platforms are scenery only.");
        }

        private static void AuthorPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                foreach (string name in PrefabScenery)
                {
                    var group = root.transform.Find(name);
                    if (group != null) MakeScenery(group);
                }
                foreach (Transform child in root.transform)
                {
                    string n = child.name;
                    bool kodorei = n == "Hidden Kodorei Canopy" || n == "Hidden Kodorei Checkpoint";
                    bool story = n.EndsWith(" Story", StringComparison.Ordinal) || n == "Hidden Kodorei Canopy";
                    bool checkpoint = n.EndsWith(" Checkpoint", StringComparison.Ordinal);
                    if (!story && !checkpoint) continue;
                    var p = child.position;
                    if (kodorei) p.x = n == "Hidden Kodorei Canopy" ? KodoreiStoryX : KodoreiCheckpointX;
                    p.y = story ? GroundStoryY : GroundCheckpointY;
                    child.position = p;
                    // The hidden Kodorei trigger is found by walking the road: full body height, like every story stop.
                    if (n == "Hidden Kodorei Canopy" && child.TryGetComponent(out BoxCollider2D hidden))
                    { hidden.offset = Vector2.zero; hidden.size = new Vector2(hidden.size.x, KodoreiTriggerHeight); }
                }
                var guide = root.GetComponentInChildren<PlatformerQuestGuide>(true);
                if (guide != null)
                {
                    // Linear road: the medallion points straight at the next location, not along a ledge chain.
                    var fields = new SerializedObject(guide);
                    var routes = fields.FindProperty("_routes");
                    if (routes != null) { routes.arraySize = 0; fields.ApplyModifiedPropertiesWithoutUndo(); }
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, CoursePath) == null)
                    throw new InvalidOperationException("The Verdant course prefab could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => all.FirstOrDefault(t => t.name == name);
            foreach (string name in SceneScenery)
            {
                var group = Find(name);
                if (group != null) MakeScenery(group);
            }
            foreach (var (location, storyX) in SceneSlots)
            {
                Place(Find("Story - " + location), storyX, GroundStoryY);
                Place(Find("Checkpoint - " + location), storyX - 1.4f, GroundCheckpointY);
                Place(Find("Course Visual - " + location), storyX + .5f, GroundVisualY);
            }
            Place(Find("Course Visual - secret-kodorei-canopy"), KodoreiVisualX, GroundVisualY);
            var motes = Find("Discovery Motes");
            if (motes != null) Place(motes, KodoreiStoryX, motes.position.y);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Verdant scene could not be saved.");
        }

        private static void Place(Transform target, float x, float y)
        {
            if (target == null) return;
            target.position = new Vector3(x, y, target.position.z);
        }

        /// <summary>Keeps the artwork but removes every way to stand on, climb or collide with it.</summary>
        public static void MakeScenery(Transform group)
        {
            foreach (var collider in group.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var effector in group.GetComponentsInChildren<PlatformEffector2D>(true)) effector.enabled = false;
            foreach (var ladder in group.GetComponentsInChildren<PlatformerLadder>(true)) ladder.enabled = false;
        }
    }
}
