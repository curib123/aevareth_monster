using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Adds an optional elevated walk and bridges to the existing Verdant course.</summary>
    public static class VerdantWalkableCourseAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string CoursePath = Root + "Prefabs/VerdantCourse.prefab";
        private const string PlatformPath = Root + "Prefabs/VerdantPlatform.prefab";
        private const float ElevatedSurfaceArc = 30f;

        [MenuItem("Tools/Aevareth/Refine Verdant Elevated Platform Collision")]
        public static void RefineElevatedCollision()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the course.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the course.");
            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                var optional = course.transform.Find("Optional Elevated Walks");
                if (optional == null) throw new InvalidOperationException("The optional elevated platforms are missing.");
                var effectors = optional.GetComponentsInChildren<PlatformEffector2D>(true);
                if (effectors.Length != 3) throw new InvalidOperationException("Unexpected optional platform count; inspect the course first.");
                foreach (var effector in effectors)
                {
                    var collider = effector.GetComponent<BoxCollider2D>();
                    if (collider == null || !collider.usedByEffector || !effector.useOneWay)
                        throw new InvalidOperationException("An optional platform is missing its one-way collider.");
                    effector.surfaceArc = ElevatedSurfaceArc;
                }
                if (PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null)
                    throw new InvalidOperationException("The optional platform collision could not be saved.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Add Verdant Walkable Route")]
        public static void AddWalkableRoute()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the course.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the course.");

            var platformAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlatformPath);
            if (platformAsset == null) throw new InvalidOperationException("The Verdant platform prefab is missing.");
            var sourceCollider = platformAsset.GetComponent<BoxCollider2D>();
            if (sourceCollider == null || platformAsset.GetComponent<SpriteRenderer>() == null)
                throw new InvalidOperationException("The Verdant platform artwork or collider is missing.");

            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                if (course.transform.Find("Ground Bridges") != null || course.transform.Find("Optional Elevated Walks") != null ||
                    course.transform.Find("Western Exploration") != null || course.transform.Find("Course Boundaries") != null)
                    throw new InvalidOperationException("The walkable route already exists; edit it in the Inspector.");
                var platforms = new BoxCollider2D[31];
                for (int i = 0; i < platforms.Length; i++)
                {
                    var child = course.transform.Find("Platform " + (i + 1));
                    platforms[i] = child != null ? child.GetComponent<BoxCollider2D>() : null;
                    if (platforms[i] == null || platforms[i].isTrigger)
                        throw new InvalidOperationException("Missing solid Verdant platform " + (i + 1));
                }

                float ground = LocalTop(course.transform, platforms[0]);
                for (int i = 0; i < platforms.Length; i++)
                    if (Mathf.Abs(LocalTop(course.transform, platforms[i]) - ground) > .01f)
                        throw new InvalidOperationException("The existing main route is no longer level; inspect it before adding bridges.");

                var bridges = new GameObject("Ground Bridges").transform;
                bridges.SetParent(course.transform, false);
                for (int i = 0; i < platforms.Length - 1; i++)
                {
                    float left = LocalEdge(course.transform, platforms[i], 1f);
                    float right = LocalEdge(course.transform, platforms[i + 1], -1f);
                    if (right <= left || right - left > 1.8f)
                        throw new InvalidOperationException("Unexpected platform gap " + (i + 1) + "; inspect the course before authoring.");
                    AddPlatform(course, bridges, platformAsset, sourceCollider, "Ground Bridge " + (i + 1),
                        (left + right) * .5f, ground, .1f, false);
                }

                var western = new GameObject("Western Exploration").transform;
                western.SetParent(course.transform, false);
                var previous = platforms[0];
                for (int i = 1; i <= 3; i++)
                {
                    var section = AddPlatform(course, western, platformAsset, sourceCollider, "West Platform " + i,
                        -9.5f * i, ground, .4f, false);
                    float left = LocalEdge(course.transform, section, 1f);
                    float right = LocalEdge(course.transform, previous, -1f);
                    if (right <= left || right - left > 1.8f)
                        throw new InvalidOperationException("Unexpected western platform gap " + i);
                    AddPlatform(course, bridges, platformAsset, sourceCollider, "West Bridge " + i,
                        (left + right) * .5f, ground, .1f, false);
                    previous = section;
                }

                var optional = new GameObject("Optional Elevated Walks").transform;
                optional.SetParent(course.transform, false);
                AddPlatform(course, optional, platformAsset, sourceCollider, "Lower Rise", -23.5f, ground + .35f, .05f, true);
                AddPlatform(course, optional, platformAsset, sourceCollider, "Upper Rise", -22.4f, ground + .7f, .05f, true);
                AddPlatform(course, optional, platformAsset, sourceCollider, "Lower Descent", -21.3f, ground + .35f, .05f, true);

                float westEdge = LocalEdge(course.transform, previous, -1f);
                float eastEdge = LocalEdge(course.transform, platforms[platforms.Length - 1], 1f);
                var boundaries = new GameObject("Course Boundaries").transform;
                boundaries.SetParent(course.transform, false);
                AddBoundary(boundaries, "West Boundary", westEdge + .3f, ground);
                AddBoundary(boundaries, "East Boundary", eastEdge - .3f, ground);
                var follow = course.GetComponentInChildren<PlatformerCamera>(true);
                if (follow == null) throw new InvalidOperationException("The course camera is missing.");
                var cameraFields = new SerializedObject(follow);
                var boundsProperty = cameraFields.FindProperty("_bounds");
                var bounds = boundsProperty.rectValue;
                bounds.xMin = Mathf.Min(bounds.xMin, westEdge);
                boundsProperty.rectValue = bounds;
                cameraFields.ApplyModifiedPropertiesWithoutUndo();

                if (PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null)
                    throw new InvalidOperationException("The walkable Verdant course could not be saved.");
                AssetDatabase.SaveAssets();
                Debug.Log("Added walkable bridges and optional elevated platforms to " + CoursePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static BoxCollider2D AddPlatform(GameObject course, Transform parent, GameObject source, BoxCollider2D sourceCollider,
            string name, float x, float top, float scale, bool oneWay)
        {
            var platform = (GameObject)PrefabUtility.InstantiatePrefab(source, course.scene);
            platform.name = name;
            platform.transform.SetParent(parent, false);
            platform.transform.localScale = Vector3.one * scale;
            float colliderTop = (sourceCollider.offset.y + sourceCollider.size.y * .5f) * scale;
            platform.transform.localPosition = new Vector3(x, top - colliderTop, 0f);
            platform.GetComponent<SpriteRenderer>().sortingOrder = oneWay ? 2 : 0;
            var collider = platform.GetComponent<BoxCollider2D>();
            if (oneWay)
            {
                collider.usedByEffector = true;
                var effector = platform.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = ElevatedSurfaceArc;
            }
            return collider;
        }

        private static void AddBoundary(Transform parent, string name, float x, float ground)
        {
            var boundary = new GameObject(name, typeof(BoxCollider2D));
            boundary.transform.SetParent(parent, false);
            boundary.transform.localPosition = new Vector3(x, ground + 2f, 0f);
            boundary.GetComponent<BoxCollider2D>().size = new Vector2(.2f, 4f);
        }

        private static float LocalTop(Transform root, BoxCollider2D collider) => root.InverseTransformPoint(
            collider.transform.TransformPoint(collider.offset + Vector2.up * (collider.size.y * .5f))).y;

        private static float LocalEdge(Transform root, BoxCollider2D collider, float direction) => root.InverseTransformPoint(
            collider.transform.TransformPoint(collider.offset + Vector2.right * (collider.size.x * .5f * direction))).x;
    }
}
