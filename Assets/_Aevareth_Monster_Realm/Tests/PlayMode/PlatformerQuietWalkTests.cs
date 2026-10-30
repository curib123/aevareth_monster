#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerQuietWalkTests
    {
        [UnityTest]
        public IEnumerator CrossingAPlainPathDoesNotPlayTheInteractionAnimation()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Owner");
            ownerObject.SetActive(false);
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab"), new Vector3(-3f, 0f, 0f), Quaternion.identity);
            var pointObject = new GameObject("Path trigger");
            pointObject.SetActive(false);
            try
            {
                map.Id = "quiet-play-test";
                map.Nodes = new[] {
                    new MapNodeDefinition { Id = "entry", Trigger = NodeTrigger.None, AllowReplay = false },
                    new MapNodeDefinition { Id = "path", Trigger = NodeTrigger.None, AllowReplay = false }
                };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, "entry", 0), Is.EqualTo(NodeVisitResult.Empty));
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                var body = player.GetComponent<Rigidbody2D>(); body.gravityScale = 0f;
                pointObject.AddComponent<BoxCollider2D>().isTrigger = true;
                var point = pointObject.AddComponent<PlatformerStoryPoint>();
                Set(point, "_owner", owner); Set(point, "_player", body);
                Set(point, "_worldId", map.Id); Set(point, "_locationId", "path");
                pointObject.SetActive(true);
                body.position = Vector2.zero;
                Physics2D.SyncTransforms();
                var animator = player.GetComponentInChildren<Animator>(true);
                float until = Time.realtimeSinceStartup + .5f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Interact"), Is.False);
                }
                Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo("path"));
                Assert.That(session.Progress.HasCompleted(map.Id, "path"), Is.True);
            }
            finally { Object.Destroy(pointObject); Object.Destroy(player); Object.Destroy(ownerObject); Object.Destroy(map); }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
