using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantCoursePrefabTests
    {
        [Test]
        public void AuthoredCourseBindsPlayerCameraSceneryAndTouchControls()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var motor = prefab.GetComponentInChildren<PlatformerMotor>(true);
            var follow = prefab.GetComponentInChildren<PlatformerCamera>(true);
            var parallax = prefab.GetComponentInChildren<PlatformerParallax>(true);
            var controls = prefab.GetComponentInChildren<PlatformerTouchControls>(true);
            Assert.That(motor, Is.Not.Null);
            Assert.That(follow, Is.Not.Null);
            Assert.That(parallax, Is.Not.Null);
            Assert.That(controls, Is.Not.Null);
            Assert.That(new SerializedObject(follow).FindProperty("_target").objectReferenceValue, Is.EqualTo(motor.transform));
            var parallaxFields = new SerializedObject(parallax);
            Assert.That(parallaxFields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow.transform));
            var layers = parallaxFields.FindProperty("_layers");
            Assert.That(layers.arraySize, Is.EqualTo(2));
            for (int i = 0; i < layers.arraySize; i++)
                Assert.That(layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue, Is.Not.Null);
            var fields = new SerializedObject(controls);
            Assert.That(fields.FindProperty("_motor").objectReferenceValue, Is.EqualTo(motor));
            foreach (string field in new[] { "_left", "_right", "_jump" })
                Assert.That(fields.FindProperty(field).objectReferenceValue, Is.Not.Null);
            var respawn = prefab.GetComponentInChildren<PlatformerRespawn>(true);
            Assert.That(respawn, Is.Not.Null);
            var respawnFields = new SerializedObject(respawn);
            Assert.That(respawnFields.FindProperty("_player").objectReferenceValue, Is.EqualTo(motor.GetComponent<Rigidbody2D>()));
            Assert.That(respawnFields.FindProperty("_spawn").objectReferenceValue, Is.Not.Null);
            Assert.That(prefab.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<BoxCollider2D>(true).Count(), Is.GreaterThanOrEqualTo(3));
        }
    }
}
