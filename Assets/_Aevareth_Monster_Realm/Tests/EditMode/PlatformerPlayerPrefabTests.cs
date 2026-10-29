using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerPlayerPrefabTests
    {
        [Test]
        public void AuthoredPlayerContainsPhysicsAndBothExistingCharacterPresentations()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab, Is.Not.Null, "The platformer player must be saved as an editable prefab.");
            var body = prefab.GetComponent<Rigidbody2D>();
            var motor = prefab.GetComponent<PlatformerMotor>();
            var avatar = prefab.GetComponent<PlatformerAvatar>();
            var view = prefab.GetComponentInChildren<ExplorationAvatarView>(true);
            Assert.That(body, Is.Not.Null);
            Assert.That(body.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
            Assert.That(body.freezeRotation, Is.True);
            Assert.That(prefab.GetComponent<CapsuleCollider2D>(), Is.Not.Null);
            Assert.That(motor, Is.Not.Null);
            Assert.That(new SerializedObject(motor).FindProperty("_body").objectReferenceValue, Is.EqualTo(body));
            Assert.That(avatar, Is.Not.Null);
            Assert.That(new SerializedObject(avatar).FindProperty("_view").objectReferenceValue, Is.EqualTo(view));
            Assert.That(new SerializedObject(avatar).FindProperty("_body").objectReferenceValue, Is.EqualTo(body));
            Assert.That(view, Is.Not.Null);
            Assert.That(view.HasDirectionalFrames, Is.True);
            Assert.That(view.Portrait, Is.Not.Null);
            Assert.That(view.Portrait.GetComponent<ExplorationAvatarMesh>(), Is.Not.Null);
            var serialized = new SerializedObject(view);
            Assert.That(serialized.FindProperty("_wayfarerAtlas").objectReferenceValue, Is.Not.Null);
            Assert.That(serialized.FindProperty("_wayfarerFrames").arraySize, Is.EqualTo(24));
        }
    }
}
