using System.Collections;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerCameraTests
    {
        [UnityTest]
        public IEnumerator FollowClampsTheEntirePortraitViewportInsideLevelBounds()
        {
            var target = new GameObject("Player");
            var cameraObject = new GameObject("Camera");
            cameraObject.SetActive(false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3f;
            camera.aspect = 1f;
            var follow = cameraObject.AddComponent<PlatformerCamera>();
            Set(follow, "_target", target.transform);
            Set(follow, "_bounds", new Rect(-10f, -5f, 20f, 10f));
            target.transform.position = new Vector3(30f, 20f, 0f);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.SetActive(true);
            try
            {
                follow.SnapToTarget();
                Assert.That(cameraObject.transform.position.x, Is.EqualTo(7f).Within(.01f));
                Assert.That(cameraObject.transform.position.y, Is.EqualTo(2f).Within(.01f));
                target.transform.position = Vector3.zero;
                yield return new WaitForSeconds(.4f);
                Assert.That(cameraObject.transform.position.x, Is.LessThan(7f));
                Assert.That(cameraObject.transform.position.x, Is.GreaterThan(0f));
                Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f).Within(.01f));
            }
            finally { Object.Destroy(cameraObject); Object.Destroy(target); }
        }

        [UnityTest]
        public IEnumerator ViewportResizeImmediatelyKeepsTheCameraWithinBounds()
        {
            var target = new GameObject("Player");
            var cameraObject = new GameObject("Camera");
            cameraObject.SetActive(false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 3f;
            camera.aspect = 1f;
            var follow = cameraObject.AddComponent<PlatformerCamera>();
            Set(follow, "_target", target.transform);
            Set(follow, "_bounds", new Rect(-10f, -5f, 20f, 10f));
            target.transform.position = new Vector3(30f, 0f, 0f);
            cameraObject.SetActive(true);
            try
            {
                follow.SnapToTarget();
                Assert.That(cameraObject.transform.position.x, Is.EqualTo(7f).Within(.01f));
                camera.aspect = 2f;
                yield return null;
                yield return null;
                Assert.That(cameraObject.transform.position.x, Is.LessThanOrEqualTo(4.01f));
            }
            finally { Object.Destroy(cameraObject); Object.Destroy(target); }
        }

        [UnityTest]
        public IEnumerator NarrowViewportKeepsEncounterWidthAndRestoresAuthoredLensWithoutResizeDrift()
        {
            var target = new GameObject("Player");
            var cameraObject = new GameObject("Camera");
            cameraObject.SetActive(false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5.5f; camera.aspect = 9f / 16f;
            var follow = cameraObject.AddComponent<PlatformerCamera>();
            Set(follow, "_target", target.transform);
            Set(follow, "_bounds", new Rect(-20f, -12f, 40f, 24f));
            Set(follow, "_offset", new Vector2(.5f, 2f));
            Set(follow, "_minimumHorizontalHalfSpan", 3.1f);
            target.transform.position = new Vector3(100f, 100f, 0f);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.SetActive(true);
            try
            {
                foreach (float aspect in new[] { 9f / 16f, 9f / 20f, 3f / 4f })
                {
                    camera.aspect = aspect;
                    foreach (float checkpointX in new[] { -1.4f, 1.4f })
                    {
                        target.transform.position = new Vector3(checkpointX, 0f, 0f);
                        follow.SnapToTarget();
                        Assert.That(camera.WorldToViewportPoint(new Vector3(-.75f, 1f, 0f)).x, Is.GreaterThanOrEqualTo(.02f));
                        Assert.That(camera.WorldToViewportPoint(new Vector3(.75f, 1f, 0f)).x, Is.LessThanOrEqualTo(.98f));
                    }
                    target.transform.position = new Vector3(100f, 100f, 0f);
                    follow.SnapToTarget();
                    AssertEncounterViewport(camera);
                }
                // Exercise the normal frame path repeatedly; an expanded lens must never become its own baseline.
                for (int repeat = 0; repeat < 3; repeat++)
                    foreach (float aspect in new[] { 9f / 20f, 3f / 4f })
                    {
                        camera.aspect = aspect;
                        yield return null; yield return null;
                        AssertEncounterViewport(camera);
                    }
                Assert.That(camera.orthographicSize, Is.EqualTo(5.5f).Within(.0001f));
                Assert.That(target.transform.position, Is.EqualTo(new Vector3(100f, 100f, 0f)), "Only camera framing changes.");
                Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f));
            }
            finally { Object.Destroy(cameraObject); Object.Destroy(target); }
        }

        private static void AssertEncounterViewport(Camera camera)
        {
            Assert.That(camera.orthographicSize, Is.EqualTo(Mathf.Max(5.5f, 3.1f / camera.aspect)).Within(.0001f));
            float halfWidth = camera.orthographicSize * camera.aspect;
            Assert.That(halfWidth, Is.GreaterThanOrEqualTo(3.0999f));
            Assert.That(camera.transform.position.x - halfWidth, Is.GreaterThanOrEqualTo(-20.001f));
            Assert.That(camera.transform.position.x + halfWidth, Is.LessThanOrEqualTo(20.001f));
            Assert.That(camera.transform.position.y - camera.orthographicSize, Is.GreaterThanOrEqualTo(-12.001f));
            Assert.That(camera.transform.position.y + camera.orthographicSize, Is.LessThanOrEqualTo(12.001f));
        }

        [UnityTest]
        public IEnumerator ParallaxMovesEachLayerAtItsAuthoredFractionOfCameraTravel()
        {
            var root = new GameObject("Parallax");
            root.SetActive(false);
            var camera = new GameObject("Camera");
            var far = new GameObject("Far");
            var mid = new GameObject("Mid");
            var near = new GameObject("Near");
            var parallax = root.AddComponent<PlatformerParallax>();
            Set(parallax, "_camera", camera.transform);
            Set(parallax, "_layers", new[] {
                new PlatformerParallax.Layer { Transform = far.transform, Factor = new Vector2(.75f, .5f) },
                new PlatformerParallax.Layer { Transform = mid.transform, Factor = new Vector2(.5f, .25f) },
                new PlatformerParallax.Layer { Transform = near.transform, Factor = new Vector2(.25f, 0f) }
            });
            root.SetActive(true);
            try
            {
                camera.transform.position = new Vector3(8f, 4f, -10f);
                yield return null;
                yield return null;
                Assert.That(far.transform.position.x, Is.EqualTo(6f).Within(.01f));
                Assert.That(far.transform.position.y, Is.EqualTo(2f).Within(.01f));
                Assert.That(mid.transform.position.x, Is.EqualTo(4f).Within(.01f));
                Assert.That(mid.transform.position.y, Is.EqualTo(1f).Within(.01f));
                Assert.That(near.transform.position.x, Is.EqualTo(2f).Within(.01f));
                Assert.That(near.transform.position.y, Is.EqualTo(0f).Within(.01f));
            }
            finally { Object.Destroy(root); Object.Destroy(camera); Object.Destroy(far); Object.Destroy(mid); Object.Destroy(near); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
