// The actual catalog and scoped save-path code need only these application directory properties.
// This project has no Unity Editor, asset import, rendering, audio or native serialization.
namespace UnityEngine
{
    public static class Application
    {
        public static bool isPlaying => false;
        public static string dataPath;
        public static string persistentDataPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AevarethPrototypeDomain");
    }
}
