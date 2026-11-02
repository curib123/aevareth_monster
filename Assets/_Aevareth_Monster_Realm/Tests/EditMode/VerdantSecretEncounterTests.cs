using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantSecretEncounterTests
    {
        [Test]
        public void HiddenCanopyRequiresAJumpAndFitsTheExistingCourse()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(course, Is.Not.Null);
            var motor = course.GetComponentInChildren<PlatformerMotor>(true);
            var body = motor.GetComponent<Rigidbody2D>();var player = motor.GetComponent<CapsuleCollider2D>();
            float jump = new SerializedObject(motor).FindProperty("_jumpSpeed").floatValue;
            float gravity = Mathf.Abs(Physics2D.gravity.y * body.gravityScale);
            float standingTop = player.offset.y + player.size.y * .5f + .03f;
            float triggerBottom = VerdantSecretEncounterAuthoring.TriggerHeight - VerdantSecretEncounterAuthoring.TriggerSizeY * .5f;
            Assert.That(gravity, Is.GreaterThan(0f));
            Assert.That(triggerBottom, Is.GreaterThan(standingTop), "Ground movement must not trigger the secret.");
            Assert.That(triggerBottom, Is.LessThan(standingTop + jump * jump / (2f * gravity)), "A normal jump must reach the secret.");
            float x = VerdantSecretEncounterAuthoring.PositionX, half = player.size.x * .5f;
            var terrain = course.GetComponentsInChildren<BoxCollider2D>(true).Where(c => !c.isTrigger && c.name.StartsWith("Platform "));
            Assert.That(terrain.Any(c =>
            {
                float center = c.transform.TransformPoint(c.offset).x;
                float extent = Mathf.Abs(c.size.x * c.transform.lossyScale.x) * .5f;
                float support = VerdantSecretEncounterAuthoring.TriggerWidth * .5f + 2f * half;
                return x >= center - extent + support && x <= center + extent - support;
            }), Is.True, "Every possible battle-return position must be above existing solid ground.");
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            foreach (var point in points.Where(p => p.name != "Hidden Kodorei Canopy"))
            {
                var collider = point.GetComponent<BoxCollider2D>();
                Assert.That(Mathf.Abs(point.transform.position.x - x), Is.GreaterThan(collider.size.x * .5f + half + .15f), point.name);
                var checkpoint = new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue as Transform;
                Assert.That(checkpoint, Is.Not.Null, point.name);
                Assert.That(Mathf.Abs(checkpoint.position.x - x), Is.GreaterThan(VerdantSecretEncounterAuthoring.TriggerWidth * .5f + half), point.name);
            }
            var authored = points.SingleOrDefault(p => p.name == "Hidden Kodorei Canopy");
            Assert.That(authored, Is.Not.Null, "The saved course must contain the hidden encounter.");
            {
                var collider = authored.GetComponent<BoxCollider2D>();var data = new SerializedObject(authored);
                Assert.That(authored.transform.localPosition.x, Is.EqualTo(x).Within(.001f));
                Assert.That(collider.isTrigger, Is.True);Assert.That(collider.size.x, Is.EqualTo(VerdantSecretEncounterAuthoring.TriggerWidth).Within(.001f));
                Assert.That(collider.size.y, Is.EqualTo(VerdantSecretEncounterAuthoring.TriggerSizeY).Within(.001f));
                Assert.That(data.FindProperty("_onlyWhenAvailable").boolValue, Is.True);
                Assert.That(data.FindProperty("_locationId").stringValue, Is.EqualTo(VerdantSecretEncounterAuthoring.LocationId));
                Assert.That(data.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null);
                Assert.That(course.GetComponent<PlatformerAdventureView>().SupportsLocation("verdant-reach", VerdantSecretEncounterAuthoring.LocationId), Is.True);
            }
        }

        [Test]
        public void SavedHiddenEncounterReferencesKodoreiAtLevelOne()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var legendary = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/kodorei.asset");
            Assert.That(legendary, Is.Not.Null);
            var node = map.Nodes.Single(item => item.Id == VerdantSecretEncounterAuthoring.LocationId);
            Assert.That(node.Legendary, Is.True);
            Assert.That(node.Level, Is.EqualTo(1));
            Assert.That(node.WildPool, Is.EqualTo(new[] { legendary }));
            Assert.That(node.PrerequisiteNodeIds, Does.Contain("wild-ruins"));
        }

        [Test]
        public void HiddenLegendaryNodeRequiresTheExistingMilestoneAndStartsAtLevelOne()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                monster.Id = "kodorei";monster.DisplayName = "Kodorei";monster.Type = MonsterType.Legendary;
                var milestone = new MapNodeDefinition { Id = "wild-ruins", Trigger = NodeTrigger.None };
                var factory = typeof(VerdantSecretEncounterAuthoring).GetMethod("CreateHiddenNode", BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(factory, Is.Not.Null);
                var secret = (MapNodeDefinition)factory.Invoke(null, new object[] { milestone, monster });
                map.Id = "secret-test";map.Nodes = new[] { milestone, secret };
                var world = new WorldSession();world.SelectMap(map);
                Assert.That(secret.HideUntilUnlocked, Is.True);Assert.That(secret.WildPool.Single(), Is.SameAs(monster));
                Assert.That(world.CanReachPlatformerLocation(map, secret, out _), Is.False);
                Assert.That(world.CompleteNode(map, milestone), Is.True);
                Assert.That(world.CanReachPlatformerLocation(map, secret, out _), Is.True);
                Assert.That(world.TryBeginPlatformerTravel(map, secret.Id), Is.True);
                Assert.That(world.ArriveAtNode(), Is.True);
                Assert.That(world.VisitNode(map, secret.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(world.Encounter.Enemy, Is.SameAs(monster));Assert.That(world.Encounter.Level, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(monster);Object.DestroyImmediate(map); }
        }
    }
}
