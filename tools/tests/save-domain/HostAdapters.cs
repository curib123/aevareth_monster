using System;
using System.IO;
namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class DisallowMultipleComponent : Attribute { }
    public class MonoBehaviour : Object
    {
        public Object gameObject = new Object();
        protected static void Destroy(Object value) { }
        protected static void DontDestroyOnLoad(Object value) { }
    }
    public static class Time { public static float unscaledTime; }
    public static class Application
    {
        public static string version => "save-domain-checks";
        public static string identifier => "com.aevareth.savechecks";
    }
    public static class Debug
    {
        public static void LogWarning(object value, Object context = null) => Console.Error.WriteLine(value);
        public static void LogError(object value, Object context = null) => Console.Error.WriteLine(value);
    }
}
namespace Aevareth.Core
{
    // A lifecycle fixture must explicitly scope its default path to a private temporary directory.
    // There is no production-location fallback, and all document I/O still uses the real filesystem.
    public static class JourneySavePaths
    {
        internal static string TestDirectory;
        public static string DirectoryPath => TestDirectory ?? throw new InvalidOperationException("Unscoped default paths are forbidden during save-domain checks");
        public static string ProfilePath => Path.Combine(DirectoryPath, "journey-profile.json");
        public static string WorldPath => Path.Combine(DirectoryPath, "world-progress.json");
    }
}

namespace NUnit.Framework
{
    // Marks the shared fixture methods for this data-only runner; native NUnit runs them in Unity.
    [System.AttributeUsage(System.AttributeTargets.Method)] public sealed class TestAttribute : System.Attribute { }
}
