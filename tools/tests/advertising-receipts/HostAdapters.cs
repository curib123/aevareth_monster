using System;

namespace UnityEngine
{
    public static class Application { public static string identifier => "com.aevareth.receiptchecks.adstest"; }

    // Receipt checks do not exercise Android JNI. The production trusted clock gets a deterministic
    // device start and monotonic time if a valid reward includes a supplementary daily item.
    public class AndroidJavaObject : IDisposable
    {
        public T GetStatic<T>(string name) => (T)(object)new AndroidJavaObject();
        public T Call<T>(string name, params object[] args) => (T)(object)new AndroidJavaObject();
        public void Dispose() { }
    }
    public sealed class AndroidJavaClass : AndroidJavaObject
    {
        public AndroidJavaClass(string name) { }
        public T CallStatic<T>(string name, params object[] args) =>
            (T)(name == "elapsedRealtime" ? (object)1000L : (object)1);
    }
}
