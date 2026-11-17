#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerElevationRouteTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator SavedRouteCanBeWalkedEndToEndAndBackWithoutManualJumps()
        {
            string world = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") ?? "verdant-reach";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world + ".asset");
            string path = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/" + map.DisplayName + ".unity";
            var operation = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return operation;
            var scene = SceneManager.GetSceneByPath(path);
            var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
            course.gameObject.SetActive(false);
            var authored = course.transform.Find("Linear Elevation Route");
            Assert.That(authored, Is.Not.Null, world);
            // Exercise the saved terrain and the course's actual player independently of story gates and encounter pauses.
            var terrain = Object.Instantiate(authored.gameObject); terrain.SetActive(true);
            var player = Object.Instantiate(course.GetComponentInChildren<PlatformerMotor>(true).gameObject);
            player.SetActive(true);
            var motor = player.GetComponent<PlatformerMotor>(); var body = player.GetComponent<Rigidbody2D>();
            var terraces = terrain.GetComponentsInChildren<BoxCollider2D>().Where(b => !b.isTrigger).OrderBy(b => b.transform.position.x).ToArray();
            float oldScale = Time.timeScale;
            try
            {
                Time.timeScale = 12;
                var first = terraces.First(); var last = terraces.Last();
                float left = first.transform.position.x + .8f, right = last.transform.position.x - .8f;
                body.position = new Vector2(left, first.transform.position.y + first.size.y * .5f + .06f);
                Physics2D.SyncTransforms(); motor.SetInputEnabled(true);
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                float peak = body.position.y, lowest = body.position.y;
                foreach (float destination in new[] { right, left })
                {
                    float direction = Mathf.Sign(destination - body.position.x), lastX = body.position.x;
                    float deadline = Time.realtimeSinceStartup + 90, movingAt = Time.realtimeSinceStartup;
                    motor.SetMove(direction);
                    while (direction * (destination - body.position.x) > .2f && Time.realtimeSinceStartup < deadline)
                    {
                        yield return new WaitForFixedUpdate();
                        peak = Mathf.Max(peak, body.position.y); lowest = Mathf.Min(lowest, body.position.y);
                        Assert.That(body.position.y, Is.GreaterThan(-1f), world + " fell below the route at " + body.position);
                        if (Mathf.Abs(body.position.x - lastX) > .2f) { movingAt = Time.realtimeSinceStartup; lastX = body.position.x; }
                        Assert.That(Time.realtimeSinceStartup - movingAt, Is.LessThan(3f), world + " stopped at " + body.position);
                    }
                    Assert.That(direction * (destination - body.position.x), Is.LessThanOrEqualTo(.2f), world + " must reach " + destination);
                    motor.SetMove(0);
                }
                Assert.That(peak - lowest, Is.GreaterThan(1.5f), "The route must actually change elevation.");
            }
            finally
            {
                Time.timeScale = oldScale; Object.Destroy(player); Object.Destroy(terrain);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
