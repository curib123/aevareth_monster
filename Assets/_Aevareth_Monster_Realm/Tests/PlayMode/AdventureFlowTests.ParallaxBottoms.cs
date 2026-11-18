using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator CourseCameraKeepsPaintedSceneryThroughPortraitMotion(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            ValidationSession.RequireSafeStorage();
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"" + worldId +
                "\",\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"arrival\"}]}");
            yield return OpenMap();
            var course = ActiveCampaignCourse();
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(worldId));
            var camera = course.CourseCamera;
            var follow = camera.GetComponent<PlatformerCamera>();
            var bounds = (Rect)typeof(PlatformerCamera).GetField("_bounds", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(follow);
            var parallax = course.GetComponentsInChildren<PlatformerParallax>(true);
            var initial = camera.transform.position;
            var originalTarget = camera.targetTexture;
            var originalAspect = camera.aspect;
            var originalClear = camera.clearFlags;
            var originalColor = camera.backgroundColor;
            var prior = RenderTexture.active;
            string output = System.Environment.GetEnvironmentVariable("AEVARETH_CAMERA_EVIDENCE");
            if (!string.IsNullOrEmpty(output))
            {
                Assert.That(Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), System.StringComparison.OrdinalIgnoreCase), Is.False);
                Directory.CreateDirectory(output);
            }
            try
            {
                foreach (int height in new[] { 192, 240, 270, 288 })
                {
                    // 9:16, 9:20, 9:22.5, 9:24. The landmarks stay in their real saved world positions.
                    const int width = 108, poses = 8;
                    var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                    var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
                    var strip = new Texture2D(width * poses, height, TextureFormat.RGB24, false);
                    try
                    {
                        camera.targetTexture = target;
                        camera.aspect = (float)width / height;
                        follow.enabled = true;
                        follow.SnapToTarget();
                        follow.enabled = false;
                        camera.clearFlags = CameraClearFlags.SolidColor;
                        float halfY = camera.orthographicSize, halfX = halfY * camera.aspect;
                        float low = Mathf.Min(bounds.yMin + halfY, bounds.center.y);
                        float high = Mathf.Max(bounds.yMax - halfY, bounds.center.y);
                        var xs = new[] { 0f, .015f, .025f, .035f, .025f, .5f, 1f, 0f };
                        var ys = new[] { 0f, .35f, 1f, .35f, 0f, .5f, 1f, 0f };
                        for (int i = 0; i < poses; i++)
                        {
                            camera.transform.position = new Vector3(Mathf.Lerp(bounds.xMin + halfX, bounds.xMax - halfX, xs[i]),
                                Mathf.Lerp(low, high, ys[i]), initial.z);
                            foreach (var layer in parallax) layer.SendMessage("LateUpdate");
                            // Rendering twice with opposite clears distinguishes an exposed background from legitimate pink or green paint.
                            camera.backgroundColor = Color.magenta;
                            camera.Render();
                            RenderTexture.active = target;
                            frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                            var before = frame.GetPixels32();
                            camera.backgroundColor = Color.green;
                            camera.Render();
                            RenderTexture.active = target;
                            frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                            var after = frame.GetPixels32();
                            int exposed = 0;
                            for (int pix = 0; pix < before.Length; pix++)
                                if (before[pix].r - after[pix].r > 90 && after[pix].g - before[pix].g > 90) exposed++;
                            if (exposed > 0 && !string.IsNullOrEmpty(output))
                                File.WriteAllBytes(Path.Combine(output, worldId + "-exposed-" + height + "-" + i + ".png"), frame.EncodeToPNG());
                            Assert.That(exposed, Is.Zero, worldId + " height=" + height + " pose=" + i + " clear-color pixels");
                            strip.SetPixels32(i * width, 0, width, height, after);
                        }
                        if (!string.IsNullOrEmpty(output))
                        {
                            strip.Apply(false);
                            File.WriteAllBytes(Path.Combine(output, worldId + "-108x" + height + ".png"), strip.EncodeToPNG());
                        }
                    }
                    finally
                    {
                        camera.targetTexture = originalTarget;
                        RenderTexture.active = prior;
                        RenderTexture.ReleaseTemporary(target);
                        Object.Destroy(frame);
                        Object.Destroy(strip);
                    }
                }
            }
            finally
            {
                camera.aspect = originalAspect;
                camera.clearFlags = originalClear;
                camera.backgroundColor = originalColor;
                camera.transform.position = initial;
                follow.enabled = true;
                follow.SnapToTarget();
            }
        }

        /// <summary>
        /// Tall Android phones and a lowered camera show more of the scenery below its authored art. In every world after Verdant Reach
        /// the Middle layer, with its bottom blend, must still reach the bottom of the view, so no hard edge shows above empty space.
        /// </summary>
        [UnityTest, Timeout(1500000)]
        public IEnumerator ParallaxBottomsAreFinishedOnEveryAndroidPortraitAspectAndCameraHeight()
        {
            ValidationSession.RequireSafeStorage();
            string positions = string.Join(",", RealmAdventureContent.WorldIds.Select(id => "{\"mapId\":\"" + id + "\",\"nodeId\":\"arrival\",\"facing\":0}"));
            string completed = string.Join(",", RealmAdventureContent.WorldIds.Select(id => "\"" + id + "/arrival\""));
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[" + positions + "],\"completedNodes\":[" + completed + "]}");
            yield return LoadScene(MapPath);
            int checkedViews = 0, blendedMiddles = 0;
            foreach (string worldId in RealmAdventureContent.WorldIds.Skip(1))
            {
                yield return EnterWorld(worldId);
                var course = ActiveCampaignCourse();
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                yield return WaitFor(() => motor.Grounded && CurrentMapScreen().CanProcessPlatformerStory, worldId + " settles.");
                for (int i = 0; i < 10; i++) yield return null;
                var camera = course.CourseCamera;
                var follow = camera.GetComponent<PlatformerCamera>();
                var bounds = (Rect)typeof(PlatformerCamera).GetField("_bounds", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(follow);
                var layers = (PlatformerParallax.Layer[])typeof(PlatformerParallax).GetField("_layers", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(course.GetComponent<PlatformerParallax>());
                float aspect = camera.aspect;
                // 9:16, 9:19.5, 9:21 and 9:22.5 portrait screens.
                foreach (int height in new[] { 960, 1170, 1260, 1350 })
                {
                    camera.aspect = 540f / height;
                    follow.SnapToTarget();
                    for (int i = 0; i < 3; i++) yield return null;
                    foreach (string pose in new[] { "arrival", "lowest" })
                    {
                        if (pose == "lowest")
                        {
                            float lowest = bounds.yMin + camera.orthographicSize;
                            if (lowest >= camera.transform.position.y - .05f) continue;
                            follow.enabled = false;
                            camera.transform.position = new Vector3(camera.transform.position.x, lowest, camera.transform.position.z);
                            yield return null; yield return null;
                        }
                        foreach (var group in layers.GroupBy(layer => layer.Factor.x))
                        {
                            var tile = group.Select(layer => layer.Transform.GetComponent<SpriteRenderer>()).Where(r => r != null && r.sprite != null)
                                .OrderBy(r => r.bounds.min.x).First();
                            Vector3 low = camera.ViewportToWorldPoint(new Vector3(0, 0, tile.transform.position.z - camera.transform.position.z));
                            string where = worldId + " 540x" + height + " " + pose + " " + tile.sprite.name;
                            if (tile.sprite.name == "Far") Assert.That(tile.bounds.min.y, Is.LessThanOrEqualTo(low.y + .02f), where + " covers the lower edge.");
                            var blend = tile.transform.Cast<Transform>().Where(child => child.name == PlatformerParallax.BottomBlendName)
                                .Select(child => child.GetComponent<SpriteRenderer>()).FirstOrDefault();
                            if (tile.sprite.name == "Middle" && blend != null)
                            {
                                Assert.That(blend.bounds.min.y, Is.LessThanOrEqualTo(low.y + .02f), where + " reaches the bottom of the view with its blend.");
                                blendedMiddles++;
                            }
                            checkedViews++;
                        }
                        if (pose == "lowest") { follow.enabled = true; follow.SnapToTarget(); yield return null; }
                    }
                }
                camera.aspect = aspect; follow.SnapToTarget();
                yield return ChooseCampaignDestination(course, "Adventure");
            }
            Assert.That(checkedViews, Is.GreaterThan(100));
            Assert.That(blendedMiddles, Is.GreaterThan(50), "Seven worlds carry a Middle blend; each was checked at several aspects and heights.");
        }
    }
}
