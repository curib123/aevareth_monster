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
        public void KeeperFitsInsideATallPortraitViewWhenHerEncounterStarts()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var camera = prefab.GetComponentInChildren<PlatformerCamera>(true).GetComponent<Camera>();
            var player = prefab.GetComponentInChildren<PlatformerMotor>(true).GetComponent<CapsuleCollider2D>();
            var keeper = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.name == "Keeper Story");
            var lira = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Lira");
            float firstContact = keeper.transform.localPosition.x - keeper.GetComponent<BoxCollider2D>().size.x * .5f - player.size.x * .5f;
            float portraitRightEdge = firstContact + camera.orthographicSize * (540f / 1200f);
            float liraRightEdge = lira.transform.localPosition.x + lira.sprite.bounds.extents.x * lira.transform.localScale.x;
            Assert.That(liraRightEdge, Is.LessThanOrEqualTo(portraitRightEdge));
        }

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
            Assert.That(respawnFields.FindProperty("_controls").objectReferenceValue, Is.EqualTo(controls));
            Assert.That(respawnFields.FindProperty("_spawn").objectReferenceValue, Is.Not.Null);
            Assert.That(prefab.GetComponentInChildren<AevarethSafeArea>(true), Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<BoxCollider2D>(true).Count(), Is.GreaterThanOrEqualTo(3));
            var adventure = prefab.GetComponent<PlatformerAdventureView>();
            Assert.That(adventure, Is.Not.Null);
            var storyFields = new SerializedObject(adventure);
            var notice = storyFields.FindProperty("_feedbackRoot").objectReferenceValue as GameObject;
            var noticeLabel = storyFields.FindProperty("_feedbackLabel").objectReferenceValue as UnityEngine.UI.Text;
            Assert.That(notice, Is.Not.Null);
            Assert.That(notice.activeSelf, Is.False);
            Assert.That(noticeLabel, Is.Not.Null);
            Assert.That(noticeLabel.transform.IsChildOf(notice.transform), Is.True);
            Assert.That(storyFields.FindProperty("_controls").objectReferenceValue, Is.EqualTo(controls));
            Assert.That(storyFields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow));
            var points = storyFields.FindProperty("_storyPoints");
            Assert.That(points.arraySize, Is.EqualTo(4));
            var ids = new[] { "arrival", "keeper", "trail-keeper-path-brook-1", "path-brook" };
            for (int i = 0; i < ids.Length; i++)
            {
                var point = points.GetArrayElementAtIndex(i).objectReferenceValue as PlatformerStoryPoint;
                Assert.That(point, Is.Not.Null);
                Assert.That(point.GetComponent<BoxCollider2D>().isTrigger, Is.True);
                var pointFields = new SerializedObject(point);
                Assert.That(pointFields.FindProperty("_worldId").stringValue, Is.EqualTo("verdant-reach"));
                Assert.That(pointFields.FindProperty("_locationId").stringValue, Is.EqualTo(ids[i]));
                Assert.That(pointFields.FindProperty("_player").objectReferenceValue, Is.EqualTo(motor.GetComponent<Rigidbody2D>()));
                Assert.That(pointFields.FindProperty("_checkpoint").objectReferenceValue, Is.Not.Null);
                Assert.That(pointFields.FindProperty("_respawn").objectReferenceValue, Is.EqualTo(respawn));
            }
            var lira = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Lira");
            var waymarker = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Fernbrook Waymarker");
            Assert.That(AssetDatabase.GetAssetPath(waymarker.sprite), Does.EndWith("fernbrook-waymarker.png"));
            var evidence = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Ranger Evidence Slates");
            Assert.That(AssetDatabase.GetAssetPath(evidence.sprite), Does.EndWith("ranger-evidence-slates.png"));
            var evidencePoint = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.name == "Ranger Evidence Story");
            var evidenceTrigger = evidencePoint.GetComponent<BoxCollider2D>();
            float playerHalfWidth = motor.GetComponent<CapsuleCollider2D>().size.x * .5f;
            var evidenceCheckpoint = prefab.transform.Find("Ranger Evidence Checkpoint");
            var keeperCheckpoint = prefab.transform.Find("Keeper Checkpoint");
            Assert.That(keeperCheckpoint.localPosition.x, Is.LessThan(evidencePoint.transform.localPosition.x - evidenceTrigger.size.x * .5f - playerHalfWidth));
            Assert.That(evidenceCheckpoint.localPosition.x, Is.LessThan(evidencePoint.transform.localPosition.x - evidenceTrigger.size.x * .5f - playerHalfWidth),
                "An unfinished interaction must remain ahead of its restored checkpoint.");
            var liraPath = AssetDatabase.GetAssetPath(lira.sprite);
            Assert.That(liraPath, Does.EndWith("lira-platformer.png"));
            var liraImporter = (TextureImporter)AssetImporter.GetAtPath(liraPath);
            Assert.That(liraImporter.mipmapEnabled, Is.True, "The large character texture is minified during portrait gameplay.");
            Assert.That(liraImporter.filterMode, Is.EqualTo(FilterMode.Trilinear));
        }
    }
}
