using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerCoursePacingTests
    {
        private static readonly string[] Worlds = RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SavedCourseKeepsEveryCheckpointAndFitsTheStoryWalk(string id)
        {
            var world = FallingStarStory.Find(id);
            using var course = ExplorationWorldAudit.OpenCourse.Open(id);
            var view = course.Root.GetComponent<PlatformerAdventureView>();
            var follow = course.Root.GetComponentInChildren<PlatformerCamera>(true);
            var bounds = new SerializedObject(follow).FindProperty("_bounds").rectValue;
            Assert.That(view.CourseWidth, Is.EqualTo(PlatformerCoursePacing.DefaultWidth(world.Index)).Within(.05f));
            Assert.That(bounds.width, Is.EqualTo(view.CourseWidth).Within(.01f));
            var waymarks = course.Root.transform.Find("District Waymarks");
            Assert.That(waymarks, Is.Not.Null);
            var names = waymarks.GetComponentsInChildren<TextMesh>(true).Select(text => text.text).ToArray();
            Assert.That(names.Length, Is.EqualTo(3 + world.Index / 3));
            Assert.That(names, Is.Unique);
            var points = course.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
            var supports = course.Root.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(c => c.enabled && !c.isTrigger && c.GetComponentInParent<PlatformerMotor>() == null)
                .Select(c => (left: c.transform.TransformPoint(c.offset - Vector2.right * c.size.x * .5f).x,
                    right: c.transform.TransformPoint(c.offset + Vector2.right * c.size.x * .5f).x,
                    top: c.transform.TransformPoint(c.offset + Vector2.up * c.size.y * .5f).y)).ToArray();
            foreach (var node in map.Nodes)
            {
                var p = points.Single(x => x.Matches(id, node.Id));
                var checkpoint = (Transform)new SerializedObject(p).FindProperty("_checkpoint").objectReferenceValue;
                Assert.That(checkpoint.position.x, Is.InRange(bounds.xMin, bounds.xMax), node.Id);
                Assert.That(supports.Any(s => checkpoint.position.x >= Mathf.Min(s.left, s.right) - .02f &&
                    checkpoint.position.x <= Mathf.Max(s.left, s.right) + .02f && Mathf.Abs(s.top - checkpoint.position.y) < .12f),
                    Is.True, "No supporting surface at " + id + "/" + node.Id + " " + checkpoint.position);
            }

            var route = new List<string> { "arrival" };
            foreach (var beat in world.Beats)
            {
                if (beat.Number == 5) route.AddRange(LocalAdventure.Investigations(world.Index).Select(t => t.SiteNode));
                if (beat.Number == 6) route.Add("shrine");
                route.Add(beat.NodeId);
            }
            route.Add(id == "tideglass-coast" ? "sigil-passage" : "world-passage");
            var positions = route.Select(n => points.Single(p => p.Matches(id, n)).GuidePosition).ToArray();
            float walk = 0;
            for (int i = 1; i < positions.Length; i++)
                walk += Mathf.Abs(positions[i].x - positions[i - 1].x) + Mathf.Abs(positions[i].y - positions[i - 1].y);
            Assert.That(walk, Is.LessThanOrEqualTo(view.StoryWalkBudget), id);
            if (world.Index == 0) Assert.That(walk, Is.InRange(160f, 180f));
            Assert.That(view.StoryWalkBudget, Is.EqualTo(PlatformerCoursePacing.DefaultWalk(world.Index)).Within(.01f));
            Debug.Log("SAVED_COURSE_DISTANCE " + id + " " + walk + " units, " + map.Nodes.Length + " checkpoints");
        }
    }
}
