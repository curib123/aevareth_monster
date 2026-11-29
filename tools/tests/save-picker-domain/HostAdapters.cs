using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class MonoBehaviour { protected static void DontDestroyOnLoad(object value) { } }
    public sealed class GameObject
    {
        public GameObject(string name) { }
        public T AddComponent<T>() where T : new() => new T();
    }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { } }
    public static class Application { public static string temporaryCachePath; }
    public sealed class AndroidJavaClass : IDisposable
    {
        public static readonly List<object[]> Calls = new List<object[]>();
        public static bool FailLaunch;
        public AndroidJavaClass(string name) { }
        public void CallStatic(string name, params object[] args)
        {
            if (FailLaunch) throw new InvalidOperationException("JNI launch unavailable");
            Calls.Add(args);
        }
        public void Dispose() { }
    }
}
