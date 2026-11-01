#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerFootstepEffectsTests
    {
        [UnityTest]
        public IEnumerator CapturePortraitDustDuringMovementAndLanding()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var effects = course.GetComponentInChildren<PlatformerFootstepEffects>();
                var dust = effects.GetComponentInChildren<ParticleSystem>();
                var camera = course.GetComponentInChildren<PlatformerCamera>().GetComponent<Camera>();
                var follow = camera.GetComponent<PlatformerCamera>();
                camera.aspect = 540f / 960f;
                var canvas = course.GetComponentsInChildren<Canvas>().Single(c => c.name == "Platformer HUD");
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.GetComponent<CanvasScaler>().enabled = false;
                canvas.scaleFactor = .5f;
                course.GetComponentInChildren<PlatformerTouchControls>().enabled = false;
                motor.SetInputEnabled(true);
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>()) point.enabled = false;
                var motion = motor.GetComponent<Rigidbody2D>();
                float ground = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>().bounds.max.y;
                motion.position = new Vector2(-18f, ground + .02f);
                motion.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                motor.SetMove(1f);
                var samples = new List<string>();
                float deadline = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    samples.Add("t=" + Time.time + " position=" + motion.position + " velocity=" + motion.linearVelocity +
                        " grounded=" + motor.Grounded + " enabled=" + effects.isActiveAndEnabled +
                        " playing=" + dust.isPlaying + " particleCount=" + dust.particleCount);
                    if (motor.Grounded && motion.linearVelocity.x > .1f && dust.particleCount > 0) break;
                }
                File.WriteAllLines(Path.Combine(Application.dataPath, "../Logs/PlatformerDust-movement-diagnostic.txt"), samples);
                Assert.That(motor.Grounded, Is.True, "The preview must reach the authored ground.");
                Assert.That(motion.linearVelocity.x, Is.GreaterThan(.1f), "The preview must move.");
                Assert.That(dust.particleCount, Is.GreaterThan(0), "Grounded movement must produce live dust; see motion diagnostic.");
                follow.SnapToTarget();
                Capture(camera, "walk");
                motor.SetRunning(true);
                yield return new WaitForSeconds(.25f);
                follow.SnapToTarget();
                Capture(camera, "run");
                motor.RequestSlide(1f);
                yield return new WaitForSeconds(.08f);
                Assert.That(motor.IsSliding, Is.True);
                follow.SnapToTarget();
                Assert.That(dust.particleCount, Is.GreaterThan(0));
                Capture(camera, "slide", dust);
                motor.ClearInput();
                yield return new WaitForFixedUpdate();
                bool landed = false;
                effects.Cue += OnCue;
                motor.RequestJump();
                for (int i = 0; i < 100 && !landed; i++) yield return new WaitForFixedUpdate();
                yield return null;
                Assert.That(landed, Is.True);
                follow.SnapToTarget();
                Capture(camera, "landing");
                effects.Cue -= OnCue;
                void OnCue(PlatformerMotionCue cue) { if (cue == PlatformerMotionCue.Land) landed = true; }
            }
            finally { Object.Destroy(course); }
        }

        private static void Capture(Camera camera, string name, ParticleSystem dust = null)
        {
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            var target = new RenderTexture(540, 960, 24);
            Texture2D image = null;
            Texture2D baseline = null;
            var renderer = dust != null ? dust.GetComponent<ParticleSystemRenderer>() : null;
            bool rendererEnabled = renderer != null && renderer.enabled;
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target;
                camera.aspect = 540f / 960f;
                Canvas.ForceUpdateCanvases();
                if (renderer != null)
                {
                    renderer.enabled = false;
                    Render(camera, target);
                    RenderTexture.active = target;
                    baseline = new Texture2D(540, 960, TextureFormat.RGBA32, false);
                    baseline.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
                    baseline.Apply();
                    renderer.enabled = true;
                }
                Render(camera, target);
                RenderTexture.active = target;
                image = new Texture2D(540, 960, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/PlatformerDust-" + name + ".png"), image.EncodeToPNG());
                if (baseline != null)
                {
                    var a = baseline.GetPixels32(); var b = image.GetPixels32(); int changed = 0;
                    for (int i = 0; i < a.Length; i++)
                        if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) >= 6) changed++;
                    var particleData = new ParticleSystem.Particle[dust.particleCount];
                    int count = dust.GetParticles(particleData);
                    string positions = string.Join("; ", particleData.Take(count).Select(p =>
                        "world=" + p.position + " screen=" + camera.WorldToScreenPoint(p.position) + " size=" + p.GetCurrentSize(dust)));
                    File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/PlatformerDust-" + name + "-baseline.png"), baseline.EncodeToPNG());
                    File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/PlatformerDust-" + name + "-diagnostic.txt"),
                        "changedPixels=" + changed + "; particles=" + count + "; rendererBounds=" + renderer.bounds + "; " + positions);
                    Assert.That(changed, Is.GreaterThan(10), "The active dust must visibly alter the portrait render.");
                }
            }
            finally
            {
                if (renderer != null) renderer.enabled = rendererEnabled;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                if (image != null) Object.Destroy(image);
                if (baseline != null) Object.Destroy(baseline);
                target.Release();
                Object.Destroy(target);
            }
        }

        private static void Render(Camera camera, RenderTexture target)
        {
            if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
            else
            {
                var type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline+SingleCameraRequest, Unity.RenderPipelines.Universal.Runtime", true);
                var request = System.Activator.CreateInstance(type);
                type.GetField("destination").SetValue(request, target);
                var submit = typeof(RenderPipeline).GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Single(method => method.Name == "SubmitRenderRequest" && method.IsGenericMethodDefinition && method.GetParameters().Length == 2);
                submit.MakeGenericMethod(type).Invoke(null, new[] { (object)camera, request });
            }
        }

        [UnityTest]
        public IEnumerator AuthoredPlayerEmitsDustAndMatchingMotionCuesOnlyForMovementAndLanding()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab, Is.Not.Null);
            var floor = new GameObject("Floor");
            floor.transform.position = new Vector3(0f, -.5f, 0f);
            floor.AddComponent<BoxCollider2D>().size = new Vector2(100f, 1f);
            var player = Object.Instantiate(prefab);
            try
            {
                var motor = player.GetComponent<PlatformerMotor>();
                var effects = player.GetComponent<PlatformerFootstepEffects>();
                var particles = player.GetComponentInChildren<ParticleSystem>();
                Assert.That(effects, Is.Not.Null, "The saved player must own its footstep effects.");
                Assert.That(particles, Is.Not.Null);
                Assert.That(particles.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
                Assert.That(particles.main.maxParticles, Is.LessThanOrEqualTo(24));
                var cues = new List<PlatformerMotionCue>();
                effects.Cue += cues.Add;
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                cues.Clear();
                motor.SetMove(1f);
                yield return new WaitForSeconds(.2f);
                Assert.That(cues, Does.Contain(PlatformerMotionCue.Walk));
                Assert.That(particles.particleCount, Is.GreaterThan(0), "Walking must emit visible dust particles.");
                cues.Clear();
                motor.SetRunning(true);
                yield return new WaitForSeconds(.4f);
                Assert.That(cues, Does.Contain(PlatformerMotionCue.Run));
                cues.Clear();
                motor.RequestSlide(1f);
                yield return new WaitForSeconds(.12f);
                Assert.That(cues, Does.Contain(PlatformerMotionCue.Slide));
                motor.ClearInput();
                yield return new WaitForSeconds(.7f);
                cues.Clear();
                yield return new WaitForSeconds(.25f);
                Assert.That(cues, Is.Empty, "A stationary character must not produce movement cues.");
                motor.RequestJump();
                for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
                Assert.That(motor.Grounded, Is.False);
                cues.Clear();
                for (int i = 0; i < 100 && !cues.Contains(PlatformerMotionCue.Land); i++) yield return new WaitForFixedUpdate();
                yield return null;
                Assert.That(motor.Grounded, Is.True, "The player must return to the floor.");
                Assert.That(cues, Does.Contain(PlatformerMotionCue.Land));
                Assert.That(cues.Contains(PlatformerMotionCue.Walk), Is.False);
                Assert.That(cues.Contains(PlatformerMotionCue.Run), Is.False);
                effects.Cue -= cues.Add;
            }
            finally { Object.Destroy(player); Object.Destroy(floor); }
        }
    }
}
#endif
