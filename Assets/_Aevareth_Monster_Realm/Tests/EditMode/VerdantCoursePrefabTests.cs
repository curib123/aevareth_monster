using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantCoursePrefabTests
    {
        [Test]
        public void WayfarerHudKeepsAuthoredControlsAndModalBoundInSafeAreas()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var canvas = prefab.transform.Find("Platformer HUD");
            Assert.That(canvas, Is.Not.Null);
            var safe = canvas.Find("Safe Controls");
            var overlay = canvas.Find("Safe Wayfarer HUD");
            Assert.That(safe, Is.Not.Null);
            Assert.That(overlay, Is.Not.Null);
            Assert.That(safe.GetComponent<AevarethSafeArea>(), Is.Not.Null);
            Assert.That(overlay.GetComponent<AevarethSafeArea>(), Is.Not.Null);
            Assert.That(safe.GetComponent<CanvasGroup>(), Is.Not.Null);
            var surface = safe.Find("Gesture Surface");
            Assert.That(surface, Is.Not.Null);
            Assert.That(surface.GetSiblingIndex(), Is.EqualTo(0));
            Assert.That(surface.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(surface.GetComponent<Image>().color.a, Is.Zero);

            var view = new SerializedObject(prefab.GetComponent<PlatformerAdventureView>());
            var pause = view.FindProperty("_pauseButton").objectReferenceValue as Button;
            var pauseRoot = view.FindProperty("_pauseRoot").objectReferenceValue as GameObject;
            var backdrop = view.FindProperty("_pauseBackdropButton").objectReferenceValue as Button;
            var objective = view.FindProperty("_objectivePanel").objectReferenceValue as PlatformerObjectivePanel;
            Assert.That(pause, Is.Not.Null);
            Assert.That(pause.transform.IsChildOf(safe), Is.True);
            Assert.That(pauseRoot, Is.Not.Null);
            Assert.That(pauseRoot.activeSelf, Is.False);
            Assert.That(pauseRoot.transform.IsChildOf(overlay), Is.True);
            Assert.That(pauseRoot.transform.IsChildOf(safe), Is.False);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.transform.IsChildOf(pauseRoot.transform), Is.True);
            Assert.That(objective, Is.Not.Null);
            Assert.That(objective.transform.IsChildOf(safe), Is.True);
            var objectiveFields = new SerializedObject(objective);
            Assert.That(objectiveFields.FindProperty("_worldName").objectReferenceValue, Is.Not.Null);
            Assert.That(objectiveFields.FindProperty("_objective").objectReferenceValue, Is.Not.Null);
            var worldPanel = (RectTransform)objective.transform;
            Assert.That(worldPanel.GetComponent<Image>().type, Is.EqualTo(Image.Type.Simple));
            var titleRect = (RectTransform)((Text)objectiveFields.FindProperty("_worldName").objectReferenceValue).transform;
            var objectiveRect = (RectTransform)((Text)objectiveFields.FindProperty("_objective").objectReferenceValue).transform;
            Assert.That(titleRect.anchoredPosition.y - titleRect.sizeDelta.y * .5f,
                Is.GreaterThan(objectiveRect.anchoredPosition.y + objectiveRect.sizeDelta.y * .5f), "Title and objective must not overlap.");
            foreach (var textRect in new[] { titleRect, objectiveRect })
                Assert.That(Mathf.Abs(textRect.anchoredPosition.y) + textRect.sizeDelta.y * .5f,
                    Is.LessThanOrEqualTo(worldPanel.sizeDelta.y * .5f - 24f), "Text must stay within the opaque parchment face.");
            Assert.That(pauseRoot.transform.Find("Navigation Panel").GetComponent<Image>().type, Is.EqualTo(Image.Type.Simple));
            Assert.That(view.FindProperty("_journalButton").objectReferenceValue, Is.Null);

            foreach (string field in new[] { "_homeButton", "_worldsButton", "_codexButton" })
            {
                var button = view.FindProperty(field).objectReferenceValue as Button;
                Assert.That(button, Is.Not.Null, field);
                Assert.That(button.transform.IsChildOf(pauseRoot.transform), Is.True, field);
                Assert.That(button.GetComponentsInChildren<Text>(true), Is.Empty, field);
                Assert.That(button.transform.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null, field);
                Assert.That(((RectTransform)button.transform).sizeDelta.x, Is.GreaterThanOrEqualTo(160f), field);
            }
            Assert.That(pause.GetComponentsInChildren<Text>(true), Is.Empty);
            Assert.That(pause.transform.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null);
            foreach (string name in new[] { "Left", "Right", "Jump" })
            {
                var control = safe.Find(name);
                Assert.That(control, Is.Not.Null, name);
                Assert.That(control.gameObject.activeSelf, Is.False, name + " is replaced by the invisible gesture surface.");
                Assert.That(control.GetComponent<PlatformerTouchButton>(), Is.Not.Null, name);
                Assert.That(control.GetComponentsInChildren<Text>(true), Is.Empty, name);
                Assert.That(control.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null, name);
                Assert.That(((RectTransform)control).sizeDelta.x, Is.GreaterThanOrEqualTo(160f), name);
                Assert.That(((RectTransform)control).sizeDelta.y, Is.GreaterThanOrEqualTo(160f), name);
            }
        }

        [Test]
        public void EveryAuthoredCheckpointIsOnSolidGroundAndOutsideOtherStoryTriggers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var player = prefab.GetComponentInChildren<PlatformerMotor>(true).GetComponent<CapsuleCollider2D>();
            float halfWidth = player.size.x * .5f;
            var terrain = prefab.GetComponentsInChildren<BoxCollider2D>(true).Where(c => !c.isTrigger).ToArray();
            var points = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true);
            foreach (var point in points)
            {
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(checkpoint, Is.Not.Null, point.name);
                bool safe = terrain.Any(c =>
                {
                    var center = c.transform.TransformPoint(c.offset);
                    float half = Mathf.Abs(c.size.x * c.transform.lossyScale.x) * .5f;
                    float top = c.transform.TransformPoint(c.offset + Vector2.up * c.size.y * .5f).y;
                    return checkpoint.position.x >= center.x - half + halfWidth && checkpoint.position.x <= center.x + half - halfWidth &&
                        Mathf.Abs(checkpoint.position.y - top) < .1f;
                });
                Assert.That(safe, Is.True, point.name + " checkpoint needs stable ground.");
                foreach (var other in points.Where(p => p != point))
                {
                    var trigger = other.GetComponent<BoxCollider2D>();
                    Assert.That(Mathf.Abs(checkpoint.position.x - other.transform.position.x),
                        Is.GreaterThan(trigger.size.x * .5f + halfWidth), point.name + " overlaps " + other.name);
                }
            }
        }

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
            Assert.That(layers.arraySize, Is.EqualTo(13));
            for (int i = 0; i < layers.arraySize; i++)
                Assert.That(layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue, Is.Not.Null);
            var fields = new SerializedObject(controls);
            Assert.That(fields.FindProperty("_motor").objectReferenceValue, Is.EqualTo(motor));
            Assert.That(fields.FindProperty("_camera").objectReferenceValue, Is.EqualTo(follow.GetComponent<Camera>()));
            Assert.That(fields.FindProperty("_presentation").objectReferenceValue, Is.EqualTo(controls.GetComponent<CanvasGroup>()));
            Assert.That(controls.GetComponent<CanvasGroup>(), Is.Not.Null);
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
            Assert.That(points.arraySize, Is.EqualTo(61));
            var ids = new[] { "arrival", "keeper", "trail-keeper-path-brook-1",
                "adv-verdant-reach-act-ranger-network-witness", "adv-verdant-reach-act-ranger-network-record",
                "adv-verdant-reach-act-ranger-network-approach", "adv-verdant-reach-act-ranger-network-mechanism",
                "adv-verdant-reach-act-ranger-network-trial-a-camp", "adv-verdant-reach-act-ranger-network-trial-a",
                "adv-verdant-reach-act-ranger-network-dispute", "adv-verdant-reach-act-ranger-network-action",
                "adv-verdant-reach-act-ranger-network-balance", "adv-verdant-reach-act-ranger-network-trial-b-camp",
                "adv-verdant-reach-act-ranger-network-trial-b", "adv-verdant-reach-act-ranger-network-conclusion",
                "trail-keeper-path-brook-2", "adv-route-a", "treasure-hollow", "adv-verdant-reach-act-willow-refuge-witness",
                "adv-verdant-reach-act-willow-refuge-record", "adv-verdant-reach-act-willow-refuge-approach",
                "adv-verdant-reach-act-willow-refuge-mechanism", "adv-verdant-reach-act-willow-refuge-trial-a-camp",
                "adv-verdant-reach-act-willow-refuge-trial-a", "adv-verdant-reach-act-willow-refuge-dispute",
                "adv-verdant-reach-act-willow-refuge-action", "adv-verdant-reach-act-willow-refuge-balance",
                "adv-verdant-reach-act-willow-refuge-trial-b-camp", "adv-verdant-reach-act-willow-refuge-trial-b",
                "adv-verdant-reach-act-willow-refuge-conclusion", "path-brook", "trail-wild-meadow-path-brook-1",
                "wild-meadow", "trail-wild-meadow-path-bridge-1", "adv-verdant-reach-act-hollow-witness-witness",
                "adv-verdant-reach-act-hollow-witness-record", "adv-verdant-reach-act-hollow-witness-approach",
                "adv-verdant-reach-act-hollow-witness-mechanism", "adv-verdant-reach-act-hollow-witness-trial-a-camp",
                "adv-verdant-reach-act-hollow-witness-trial-a", "adv-verdant-reach-act-hollow-witness-dispute",
                "adv-verdant-reach-act-hollow-witness-action", "adv-verdant-reach-act-hollow-witness-balance",
                "adv-verdant-reach-act-hollow-witness-trial-b-camp", "adv-verdant-reach-act-hollow-witness-trial-b",
                "adv-verdant-reach-act-hollow-witness-conclusion", "path-bridge", "trail-path-bridge-wild-canopy-1",
                "wild-canopy", "trail-wild-canopy-lorekeeper-1", "lorekeeper", "trail-wild-ruins-lorekeeper-1",
                "wild-ruins", "trail-wild-ruins-path-rise-1", "path-rise", "trail-sentinel-path-rise-1", "sentinel",
                "shrine", "trail-shrine-guardian-1", "guardian", "world-passage" };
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
            var firstRoadWitness = prefab.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.name == "First Road Witness Story");
            Assert.That(firstRoadWitness.Matches("verdant-reach", "adv-route-b"), Is.True);
            var lira = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Lira");
            var waymarker = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Fernbrook Waymarker");
            Assert.That(AssetDatabase.GetAssetPath(waymarker.sprite), Does.EndWith("fernbrook-waymarker.png"));
            var evidence = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Ranger Evidence Slates");
            Assert.That(AssetDatabase.GetAssetPath(evidence.sprite), Does.EndWith("ranger-evidence-slates.png"));
            var signal = prefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name.StartsWith("Ranger Signal"));
            Assert.That(AssetDatabase.GetAssetPath(signal.sprite), Does.EndWith("ranger-signal-post.png"));
            var refuge = prefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name.StartsWith("Willow Refuge"));
            Assert.That(AssetDatabase.GetAssetPath(refuge.sprite), Does.EndWith("willow-refuge.png"));
            var hollow = prefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name.StartsWith("Hollow Witness"));
            Assert.That(AssetDatabase.GetAssetPath(hollow.sprite), Does.EndWith("hollow-witness.png"));
            var shrine = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Verdant Shrine Landmark");
            var passage = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Verdant Passage Landmark");
            Assert.That(AssetDatabase.GetAssetPath(shrine.sprite), Does.EndWith("verdant-shrine.png"));
            Assert.That(AssetDatabase.GetAssetPath(passage.sprite), Does.EndWith("verdant-passage.png"));
            foreach (string trial in new[] { "A", "B" })
            {
                var shelter = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Ranger Trial " + trial + " Shelter");
                var marker = prefab.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Ranger Trial " + trial + " Marker");
                Assert.That(AssetDatabase.GetAssetPath(shelter.sprite), Does.EndWith("ranger-camp.png"));
                Assert.That(AssetDatabase.GetAssetPath(marker.sprite), Does.EndWith("ranger-trial-marker.png"));
            }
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
