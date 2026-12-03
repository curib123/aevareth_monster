using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerStoryPresentationRuntimeTests
    {
        [UnityTest]
        public IEnumerator CompletingAnNpcUpdatesItsAuthoredVisualAndTriggerDuringPlay()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            try
            {
                map.Id = "runtime-actor-test";
                var node = new MapNodeDefinition { Id = "keeper", Trigger = NodeTrigger.Npc, AllowReplay = false };
                map.Nodes = new[] { node };
                var session = new WorldSession();
                session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var visual = new GameObject("Keeper"); visual.transform.SetParent(course.transform);
                var trigger = new GameObject("Keeper trigger").AddComponent<BoxCollider2D>(); trigger.transform.SetParent(course.transform);
                var presenter = course.AddComponent<PlatformerStoryPresentation>();
                Set(presenter, "_owner", owner);
                Set(presenter, "_actors", new[] { new PlatformerStoryPresentation.Actor {
                    Visual = visual, Trigger = trigger, WorldId = map.Id, LocationId = node.Id } });
                course.SetActive(true);
                yield return null;
                Assert.That(visual.activeSelf, Is.True);
                Assert.That(session.CompleteNode(map, node), Is.True);
                yield return null;
                yield return null;
                Assert.That(visual.activeSelf, Is.False);
                Assert.That(trigger.enabled, Is.False);
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        [UnityTest]
        public IEnumerator LocalRestorationCrossfadeShowsOnlyOneResidentDuringPlay()
        {
            const string jobId = "emberfall-peaks-local-shelter-flue";
            const string resident = "Shelter Cook";
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Inactive story owner");
            var course = new GameObject("Course");
            ownerObject.SetActive(false);
            course.SetActive(false);
            var texture = Texture2D.whiteTexture;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
            string motionKey = AevarethUiPreferences.ReducedMotionKey;
            int previousMotion = PlayerPrefs.GetInt(motionKey, 0);
            if (previousMotion != 0) PlayerPrefs.SetInt(motionKey, 0);
            try
            {
                map.Id = "worksite-crossfade-fixture";
                var start = new MapNodeDefinition { Id = "start", GrantedStoryFlag = WorldSession.LocalJobActiveFlag(jobId) };
                var finish = new MapNodeDefinition { Id = "finish", GrantedStoryFlag = AdventureFlags.Done(jobId) };
                map.Nodes = new[] { start, finish };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.CompleteNode(map, start), Is.True, session.LastError);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session);
                Set(owner, "_currentMap", map);

                var view = course.AddComponent<PlatformerAdventureView>();
                Set(view, "_owner", owner);
                var presentation = course.AddComponent<PlatformerStoryPresentation>();
                var follow = new GameObject("Course camera").AddComponent<PlatformerCamera>();
                follow.transform.SetParent(course.transform);
                follow.transform.position = Vector3.back * 10f;
                var camera = follow.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.aspect = 1f;
                Set(view, "_camera", follow);
                presentation.BindOwner(owner);

                var site = new GameObject("Shelter flue");
                site.transform.SetParent(course.transform);
                SpriteRenderer AddResident(string name, float x)
                {
                    var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
                    renderer.transform.SetParent(site.transform);
                    renderer.transform.localPosition = Vector3.right * x;
                    renderer.sprite = sprite;
                    return renderer;
                }
                var working = AddResident("Working resident", -1f);
                var restored = AddResident("Cook by the stove", 1f);
                var prop = site.AddComponent<PlatformerStoryProp>();
                Set(prop, "_worldId", map.Id);
                Set(prop, "_localJob", jobId);
                Set(prop, "_steps", new[] { jobId + "-offer", jobId });
                Set(prop, "_stages", new[]
                {
                    new PlatformerStoryProp.Stage(),
                    new PlatformerStoryProp.Stage { Show = new[] { working.gameObject } },
                    new PlatformerStoryProp.Stage { Show = new[] { restored.gameObject } }
                });
                Set(prop, "_cue", string.Empty);
                var motion = site.AddComponent<PlatformerRestorationMotion>();
                Set(motion, "_stage", prop);
                Set(motion, "_course", view);
                Set(motion, "_tracks", new[]
                {
                    new PlatformerRestorationMotion.Track { Part = working.transform, Artwork = working, Resident = resident },
                    new PlatformerRestorationMotion.Track { Part = restored.transform, Artwork = restored, Resident = resident }
                });

                course.SetActive(true);
                yield return null;
                Assert.That(prop.ShownStage, Is.EqualTo(1));
                Assert.That(working.gameObject.activeInHierarchy && !working.forceRenderingOff, Is.True);
                Assert.That(restored.gameObject.activeInHierarchy, Is.False);

                Assert.That(session.CompleteNode(map, finish), Is.True, session.LastError);
                var pending = (HashSet<string>)typeof(WorldSession).GetField("_pendingStoryChanges",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
                pending.Add(jobId);

                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!prop.IsTransitioning || prop.RestorationProgress < .25f) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(prop.IsTransitioning, Is.True, "The restoration should play a live stage crossfade.");
                Assert.That(working.gameObject.activeInHierarchy && restored.gameObject.activeInHierarchy, Is.True);
                Assert.That(working.color.a, Is.GreaterThan(.01f));
                Assert.That(restored.color.a, Is.GreaterThan(.01f));
                Assert.That(working.forceRenderingOff, Is.Not.EqualTo(restored.forceRenderingOff));

                while (prop.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(prop.IsTransitioning, Is.False);
                Assert.That(prop.ShownStage, Is.EqualTo(2));
                Assert.That(working.gameObject.activeInHierarchy, Is.False);
                Assert.That(restored.gameObject.activeInHierarchy && !restored.forceRenderingOff, Is.True);
            }
            finally
            {
                if (previousMotion != 0) PlayerPrefs.SetInt(motionKey, previousMotion);
                Object.Destroy(course);
                Object.Destroy(ownerObject);
                Object.Destroy(map);
                Object.Destroy(sprite);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
