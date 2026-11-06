using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

namespace Aevareth.Editor
{
    /// <summary>Explicit, opt-in installation of the cinematic authoring dependencies.</summary>
    public static class CinematicVfxPackageSetup
    {
        private static AddAndRemoveRequest _request;

        public static void Install()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")))
                throw new InvalidOperationException("A scoped native authoring session is required.");
            var packages = new[] {
                "com.unity.ai.assistant@2.21.0-pre.2",
                "com.unity.cinemachine@3.1.7",
                "com.unity.timeline@1.8.13"
            };
            string archives = Environment.GetEnvironmentVariable("AEVARETH_VFX_PACKAGE_ARCHIVES");
            if (!string.IsNullOrEmpty(archives))
                packages = packages.Select(p => "file:" + Path.GetFullPath(Path.Combine(archives, p.Replace('@', '-') + ".tgz")).Replace('\\', '/')).ToArray();
            _request = Client.AddAndRemove(packages);
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (!_request.IsCompleted) return;
            EditorApplication.update -= Poll;
            bool success = _request.Status == StatusCode.Success;
            if (!success) UnityEngine.Debug.LogError(_request.Error.message);
            else UnityEngine.Debug.Log("Cinematic VFX authoring packages installed.");
            EditorApplication.Exit(success ? 0 : 1);
        }
    }
}
