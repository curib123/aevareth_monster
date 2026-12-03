using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerAmbientFlightTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, Fields).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Fields).SetValue(target, value);

        [UnityTest, Timeout(300000)]
        public IEnumerator SavedFlightsStayVisibleDuringLongWalksReversalsAndJumps()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a closed batch Editor with scoped test saves.");
            bool oldMotion = AevarethUiPreferences.ReducedMotion;
            float oldTimeScale = Time.timeScale;
            var ownerObject = new GameObject("Inactive wildlife test authority");
            ownerObject.SetActive(false);
            var owner = ownerObject.AddComponent<WorldMapScreen>();
            Set(owner, "_session", new WorldSession(Path.Combine(JourneySavePaths.DirectoryPath, "ambient-flights.json")));
            AevarethUiPreferences.ReducedMotion = false;
            Time.timeScale = 1f;
            try
            {
                var courses = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToHashSet();
                var maps = RealmAdventureCatalog.Load().Worlds
                    .Where(map => courses.Contains(Root + "Scenes/Platformer/" + map.DisplayName + ".unity")).ToArray();
                Assert.That(maps.Length, Is.EqualTo(24), "The full authored campaign is included in this flight audit.");
                foreach (var map in maps)
                {
                    string path = Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
                    yield return SceneManager.LoadSceneAsync(path, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
                    var scene = SceneManager.GetSceneByPath(path);
                    AsyncOperation unload;
                    try
                    {
                        var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                        view.enabled = false;
                        foreach (var motor in view.GetComponentsInChildren<PlatformerMotor>(true)) motor.enabled = false;
                        foreach (var body in view.GetComponentsInChildren<Rigidbody2D>(true)) body.simulated = false;
                        foreach (var respawn in view.GetComponentsInChildren<PlatformerRespawn>(true)) respawn.enabled = false;
                        foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true)) point.enabled = false;
                        foreach (var presentation in view.GetComponentsInChildren<PlatformerStoryPresentation>(true)) presentation.enabled = false;
                        foreach (var listener in view.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                        Set(owner, "_currentMap", map);
                        view.Bind(owner);
                        view.gameObject.SetActive(true);
                        var camera = view.CourseCamera;
                        camera.GetComponent<PlatformerCamera>().enabled = false;
                        var flock = view.GetComponentsInChildren<PlatformerAmbientFlights>(true).Single();
                        flock.enabled = false;
                        var flights = Read<PlatformerAmbientFlights.Flight[]>(flock, "_flights");
                        Assert.That(flights.Length, Is.InRange(1, 3), map.Id);
                        yield return null;
                        foreach (float aspect in new[] { 9f / 16f, 9f / 24f })
                        foreach (bool left in new[] { false, true })
                        {
                            camera.aspect = aspect;
                            // Sample the middle of a pass while traversing, reversing, and moving vertically.
                            foreach (var travel in new[] { new Vector2(80f, 5f), new Vector2(-65f, -4f), new Vector2(180f, 8f) })
                            {
                                camera.transform.position = new Vector3(travel.x, travel.y, -10f);
                                foreach (var flight in flights)
                                {
                                    Set(flight, "Time", 50f); Set(flight, "Duration", 100f);
                                    Set(flight, "OriginX", 0f); Set(flight, "OriginY", 0f); Set(flight, "Left", left);
                                }
                                flock.SendMessage("LateUpdate");
                                foreach (var flight in flights)
                                {
                                    Assert.That(flight.Body.enabled, Is.True, map.Id);
                                    Vector3 position = camera.WorldToViewportPoint(flight.Body.bounds.center);
                                    Assert.That(position.x, Is.InRange(.1f, .9f), map.Id + " must not leave its flock behind during camera travel.");
                                    Assert.That(position.y, Is.InRange(.05f, .95f), map.Id + " must keep flights visible during jumps.");
                                    Assert.That(flight.Body.flipX, Is.EqualTo(left));
                                }
                            }
                            foreach (var flight in flights) Set(flight, "Time", 99f);
                            flock.SendMessage("LateUpdate");
                            foreach (var flight in flights)
                            {
                                float min = camera.WorldToViewportPoint(flight.Body.bounds.min).x;
                                float max = camera.WorldToViewportPoint(flight.Body.bounds.max).x;
                                Assert.That(max < 0f || min > 1f, Is.True, map.Id + " exits the view before its renderer is hidden.");
                                Set(flight, "Time", 100f);
                            }
                            flock.SendMessage("LateUpdate");
                            Assert.That(flights.All(flight => !flight.Body.enabled), Is.True, map.Id);
                        }
                        camera.aspect = 9f / 16f;
                        camera.transform.position = new Vector3(180f, 4f, -10f);
                        foreach (var flight in flights)
                        {
                            Set(flight, "Time", 50f); Set(flight, "Duration", 100f);
                        }
                        flock.SendMessage("LateUpdate");
                        var frames = flights.Select(flight => flight.Body.sprite).ToArray();
                        for (int i = 0; i < flights.Length; i++) Set(flights[i], "Time", 50f + 1f / flights[i].WingBeat);
                        flock.SendMessage("LateUpdate");
                        for (int i = 0; i < flights.Length; i++) Assert.That(flights[i].Body.sprite, Is.Not.SameAs(frames[i]), map.Id + " animates its wing strip.");
                        Capture(view, flights, map.Id);

                        AevarethUiPreferences.ReducedMotion = true;
                        flock.SendMessage("LateUpdate");
                        Assert.That(flights.All(flight => !flight.Body.enabled), Is.True, map.Id);
                        AevarethUiPreferences.ReducedMotion = false;
                        flock.SendMessage("LateUpdate");
                        Assert.That(flights.All(flight => flight.Body.enabled), Is.True, map.Id + " resumes after reduced motion is switched off.");
                        Set(view, "_paused", true);
                        var times = flights.Select(flight => Read<float>(flight, "Time")).ToArray();
                        flock.SendMessage("LateUpdate");
                        Assert.That(flights.Select(flight => Read<float>(flight, "Time")), Is.EqualTo(times), map.Id + " pauses flight time.");
                        Set(view, "_paused", false);
                    }
                    finally { unload = SceneManager.UnloadSceneAsync(scene); }
                    yield return unload;
                }
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = oldMotion;
                Time.timeScale = oldTimeScale;
                Object.Destroy(ownerObject);
            }
        }

        private static void Capture(PlatformerAdventureView view, PlatformerAmbientFlights.Flight[] flights, string worldId)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_FLIGHT_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory)) return;
            Directory.CreateDirectory(directory);
            var camera = view.CourseCamera;
            var canvas = view.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
            foreach (var parallax in view.GetComponentsInChildren<PlatformerParallax>(true)) parallax.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            var target = RenderTexture.GetTemporary(540, 960, 24);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            var image = new Texture2D(540, 960, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Render();
                var visible = image.GetPixels32();
                File.WriteAllBytes(Path.Combine(directory, worldId + ".png"), image.EncodeToPNG());
                foreach (var flight in flights) flight.Body.enabled = false;
                Render();
                var hidden = image.GetPixels32();
                int changed = 0;
                for (int i = 0; i < visible.Length; i++) if (!visible[i].Equals(hidden[i])) changed++;
                Assert.That(changed, Is.GreaterThan(15), worldId + " wildlife must contribute visible camera pixels.");
            }
            finally
            {
                foreach (var flight in flights) flight.Body.enabled = true;
                camera.targetTexture = previousTarget; RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target); Object.Destroy(image);
            }

            void Render()
            {
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); image.Apply();
            }
        }
    }
}
