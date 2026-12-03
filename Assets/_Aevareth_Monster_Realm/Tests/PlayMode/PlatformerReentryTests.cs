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
        public IEnumerator CourseHidesTheSharedAtlasBackdropAndRestoresItsAuthoredState()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Backdrop world", typeof(Canvas)); ownerObject.SetActive(false);
            var backdrop = new GameObject("Authored Atlas backdrop", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            backdrop.transform.SetParent(ownerObject.transform);
            var frame = ownerObject.AddComponent<PortraitFrame>();
            var binding = new SerializedObject(frame);
            binding.FindProperty("_background").objectReferenceValue = backdrop.transform;
            binding.ApplyModifiedPropertiesWithoutUndo();
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab")); course.SetActive(false);
            try
            {
                map.Id = "verdant-reach"; map.Nodes = new[] { new MapNodeDefinition { Id = "arrival" } };
                var session = new WorldSession(); session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map); Set(owner, "_verdantCourse", course.GetComponent<PlatformerAdventureView>());
                ownerObject.SetActive(true);
                foreach (bool authoredVisible in new[] { true, false })
                {
                    backdrop.SetActive(authoredVisible);
                    owner.OpenPlatformerCourse();
                    Assert.That(course.activeSelf, Is.True);
                    Assert.That(backdrop.activeSelf, Is.False, "The Atlas backdrop must not cover the platformer camera.");
                    typeof(WorldMapScreen).GetMethod("ClosePlatformerCourse", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);
                    Assert.That(backdrop.activeSelf, Is.EqualTo(authoredVisible), "Return must preserve the authored background state.");
                }
                ownerObject.SetActive(false);
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TemporarilyDisablingTheOwnerPreservesCameraPlayerAndParallax()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var ownerObject = new GameObject("Suspended world", typeof(Canvas));
            ownerObject.SetActive(false);
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab"));
            course.SetActive(false);
            try
            {
                map.Id = "verdant-reach";
                map.Nodes = new[] { new MapNodeDefinition { Id = "arrival" } };
                var session = new WorldSession(); session.SelectMap(map);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                var view = course.GetComponent<PlatformerAdventureView>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map); Set(owner, "_verdantCourse", view);
                ownerObject.SetActive(true); owner.OpenPlatformerCourse();
                var parallax = course.GetComponentInChildren<PlatformerParallax>();
                var layer = new GameObject("Suspended scenery"); layer.transform.SetParent(course.transform);
                Set(parallax, "_layers", new[] { new PlatformerParallax.Layer { Transform = layer.transform, Factor = Vector2.one * .5f } });
                var camera = view.CourseCamera;
                camera.transform.position -= Vector3.right * 2f;
                parallax.RebaseCamera();
                Vector3 cameraBefore = camera.transform.position, sceneryBefore = layer.transform.position;
                Vector2 playerBefore = course.GetComponentInChildren<Rigidbody2D>().position;
                var progress = session.Progress;
                owner.enabled = false;
                Assert.That(course.activeSelf, Is.False);
                owner.enabled = true;
                Assert.That(course.activeSelf, Is.True);
                Assert.That(camera.transform.position, Is.EqualTo(cameraBefore));
                Assert.That(course.GetComponentInChildren<Rigidbody2D>().position, Is.EqualTo(playerBefore));
                typeof(PlatformerParallax).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(parallax, null);
                Assert.That(layer.transform.position, Is.EqualTo(sceneryBefore), "Resuming must not shift scenery by a stale camera snap.");
                Assert.That(session.Progress, Is.SameAs(progress), "Suspension must not start a new visit or write progress.");
                ownerObject.SetActive(false);
            }
            finally { Object.Destroy(course); Object.Destroy(ownerObject); Object.Destroy(map); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DirectBattleReturnKeepsTheCreatureGoneButChoosingWalkAgainStartsAFreshVisit()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var starter = ScriptableObject.CreateInstance<MonsterDefinition>();
            var ownerObject = new GameObject("In-memory world", typeof(Canvas));
            ownerObject.SetActive(false);
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab"));
            course.SetActive(false);
            try
            {
                monster.Id = "return-test-wild";
                monster.MaxHp = 1;
                monster.Element = MapElement.Grass;
                monster.SkillProgression = new[] { "grass-leaf-dart" };
                starter.Id = "return-test-starter";
                starter.MaxHp = 100;
                starter.Attack = 100;
                starter.Element = MapElement.Grass;
                starter.SkillProgression = new[] { "grass-leaf-dart" };
                map.Id = "verdant-reach";
                var wild = new MapNodeDefinition { Id = "arrival", Trigger = NodeTrigger.Wild, WildPool = new[] { monster } };
                map.Nodes = new[] { wild };
                var session = new WorldSession();
                session.SelectMap(map);
                Assert.That(session.VisitNode(map, wild.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                var battle = session.CreateBattle(starter.Id, new[] { starter, monster }, 1);
                Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
                Assert.That(battle.Victory, Is.True);
                Assert.That(session.ResolveBattle(battle), Is.True, session.LastError);
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                Set(owner, "_session", session); Set(owner, "_currentMap", map);
                Set(owner, "_verdantCourse", course.GetComponent<PlatformerAdventureView>());
                ownerObject.SetActive(true);
                var returnMethod = typeof(WorldMapScreen).GetMethod("OpenExploration",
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
                Object.Destroy(starter);
            }
            yield return null;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
