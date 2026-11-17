using System;
using UnityEditor;

namespace Aevareth.Editor
{
    /// <summary>Retains the existing explicit menu entry while authoring a connected multi-elevation route.</summary>
    public static class VerdantLinearCourseAuthoring
    {
        public const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        public const float GroundCheckpointY = .34871557f, GroundStoryY = 1.3187156f, GroundVisualY = .31871557f;

        [MenuItem("Tools/Aevareth/Platformer/Make Verdant Reach Linear")]
        public static void Author()
        {
            string previous = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            try
            {
                Environment.SetEnvironmentVariable("AEVARETH_AUTHOR_WORLD", "verdant-reach");
                PlatformerWorldSceneAuthoring.AuthorMultiElevationRoutes();
            }
            finally { Environment.SetEnvironmentVariable("AEVARETH_AUTHOR_WORLD", previous); }
        }
    }
}
