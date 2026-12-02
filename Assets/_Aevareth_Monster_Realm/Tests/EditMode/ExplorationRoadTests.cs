using System;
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
    public sealed class ExplorationRoadTests
    {
        private const float GroundTolerance = .11f;
        private const float SeamTolerance = .01f;

        [TestCaseSource(nameof(Worlds))]
        public void ReauthoringDoesNotMoveSavedRoadLandings(string id)
        {
            using var saved = ExplorationWorldAudit.OpenCourse.Open(id);
            var points = saved.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Assert.That(points, Is.Not.Empty, id);
            var retained = points.SelectMany(point => new Object[] { point, point.transform, point.GetComponent<BoxCollider2D>(),
                Read<Transform>(point, "_checkpoint"), Read<Transform>(point, "_entry") })
                .Where(item => item != null).Distinct().ToDictionary(item => item, item => EditorJsonUtility.ToJson(item));
            var author = typeof(PlatformerWorldSceneAuthoring).GetMethod("AuthorCourseBoundaries", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(author, Is.Not.Null);
            author.Invoke(null, new object[] { saved.Root, id });
            Assert.That(author.Invoke(null, new object[] { saved.Root, id }), Is.EqualTo(false), "Boundary fitting is idempotent on the saved course.");
            foreach (var entry in retained)
                Assert.That(EditorJsonUtility.ToJson(entry.Key), Is.EqualTo(entry.Value), id + "/" + entry.Key.name);
        }

        [TestCaseSource(nameof(Worlds))]
        public void ActivitiesAndTravelStayOnTheAuthoredRoad(string id)
        {
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == id);
            using var saved = ExplorationWorldAudit.OpenCourse.Open(id);
            var view = saved.Root.GetComponent<PlatformerAdventureView>();
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var arrival = points.Single(point => point.Matches(id, "arrival"));
            var passage = points.Single(point => point.Matches(id, map.CampaignCompletionNodeId));
            var player = Read<Rigidbody2D>(arrival, "_player");
            var capsule = player.GetComponent<CapsuleCollider2D>();
            var motor = player.GetComponent<PlatformerMotor>();
            int groundLayers = new SerializedObject(motor).FindProperty("_groundLayers").intValue;
            Vector2 offset = capsule.transform.TransformVector(capsule.offset);
            float footOffset = offset.y - Mathf.Abs(capsule.size.y * capsule.transform.lossyScale.y) * .5f;
            float halfWidth = Mathf.Abs(capsule.size.x * capsule.transform.lossyScale.x) * .5f;
            var solids = view.GetComponentsInChildren<BoxCollider2D>(true).Where(box => box.enabled && !box.isTrigger &&
                (groundLayers & (1 << box.gameObject.layer)) != 0 && ActiveBelow(box.transform, view.transform))
                .Select(TopSpan).Where(span => span.Flat).OrderBy(span => span.Left).ToArray();

            foreach (var point in points)
            {
                var checkpoint = Read<Transform>(point, "_checkpoint");
                Assert.That(checkpoint, Is.Not.Null, id + "/" + point.name);
                Assert.That(Read<Rigidbody2D>(point, "_player"), Is.SameAs(player), id + "/" + point.name);
                foreach (var anchor in new[] { checkpoint, Read<Transform>(point, "_entry") }.Where(anchor => anchor != null).Distinct())
                {
                    var position = anchor.position;
                    Assert.That(HasSupport(position.x + offset.x - halfWidth, position.x + offset.x + halfWidth, position.y + footOffset),
                        Is.True, id + "/" + point.name + "/" + anchor.name + " needs solid ground under its full capsule.");
                }
            }

            var first = Read<Transform>(arrival, "_entry").position;
            var last = Read<Transform>(passage, "_checkpoint").position;
            Assert.That(last.x, Is.GreaterThan(first.x), id + " must lead east to its forward passage.");
            Assert.That(HasSupport(first.x, last.x, first.y + footOffset, onlyRoad: true), Is.True,
                id + " must have a continuous ground route from the entry through the forward landing.");

            bool HasSupport(float from, float to, float height, bool onlyRoad = false)
            {
                float covered = from;
                foreach (var span in solids)
                {
                    if (span.Right < covered || Mathf.Abs(span.Top - height) > GroundTolerance || (onlyRoad && span.OneWay)) continue;
                    if (span.Left > covered + SeamTolerance) return false;
                    covered = Mathf.Max(covered, span.Right);
                    if (covered >= to - SeamTolerance) return true;
                }
                return false;
            }
        }

        private static string[] Worlds() => RealmAdventureContent.WorldIds;

        private static T Read<T>(PlatformerStoryPoint point, string field) where T : Object =>
            (T)new SerializedObject(point).FindProperty(field).objectReferenceValue;

        private static bool ActiveBelow(Transform item, Transform root)
        {
            for (var current = item; current != root; current = current.parent)
                if (current == null || !current.gameObject.activeSelf) return false;
            return true;
        }

        private static (float Left, float Right, float Top, bool Flat, bool OneWay) TopSpan(BoxCollider2D box)
        {
            Vector2 top = box.offset + Vector2.up * (box.size.y * .5f);
            Vector3 left = box.transform.TransformPoint(top - Vector2.right * (box.size.x * .5f));
            Vector3 right = box.transform.TransformPoint(top + Vector2.right * (box.size.x * .5f));
            return (Mathf.Min(left.x, right.x), Mathf.Max(left.x, right.x), left.y,
                Mathf.Abs(left.y - right.y) < SeamTolerance, box.usedByEffector);
        }
    }
}
