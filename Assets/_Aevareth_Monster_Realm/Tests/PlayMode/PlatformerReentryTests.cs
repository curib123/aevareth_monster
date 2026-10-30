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
    public sealed class PlatformerReentryTests
    {
        [UnityTest]
        public IEnumerator DirectBattleReturnKeepsTheCreatureGoneButChoosingWalkAgainStartsAFreshVisit()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("In-memory world", typeof(Canvas));
            ownerObject.SetActive(false);
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab"));
            course.SetActive(false);
            try
            {
                monster.Id = "return-test-wild";
                map.Id = "verdant-reach";
                var wild = new MapNodeDefinition { Id = "wild-meadow", Trigger = NodeTrigger.Wild, WildPool = new[] { monster } };
                map.Nodes = new[] { wild };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, wild.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(session.ResolveEncounter(true, false), Is.True);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                Set(owner, "_verdantCourse", course.GetComponent<PlatformerAdventureView>());
                ownerObject.SetActive(true);
                var returnMethod = typeof(WorldMapScreen).GetMethod("OpenPlatformerCourse",
                    BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
                returnMethod.Invoke(owner, new object[] { true });
                Assert.That(course.activeSelf, Is.True);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.True);
                typeof(WorldMapScreen).GetMethod("ClosePlatformerCourse", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);
                owner.OpenPlatformerCourse();
                Assert.That(course.activeSelf, Is.True);
                Assert.That(session.Progress.IsWildDepleted(map.Id, wild.Id), Is.False);
                ownerObject.SetActive(false);
            }
            finally
            {
                ownerObject.SetActive(false);
                Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(monster); Object.Destroy(map);
            }
            yield return null;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
