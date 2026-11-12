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
