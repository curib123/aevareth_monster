using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static Aevareth.UI.PlatformerRoutePlanner;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The arrow must follow real platforms in either direction and never point through terrain.</summary>
    public sealed class PlatformerRoutePlannerTests
    {
        private static Graph Flat() => new Graph(new[]
        {
            new Surface(0, 10, 0), new Surface(10, 20, 0), new Surface(20, 30, 0)
        }, null, Reach.Default);

        [Test]
        public void TouchingStripsAtOneHeightBecomeOneWalkableRun()
        {
            Assert.That(Flat().SurfaceCount, Is.EqualTo(1));
        }

        [Test]
        public void LedgesAtAlmostTheSameHeightFarApartStaySeparatePlatforms()
        {
            // Regression: staircases authored at 1.200 and 1.215 once swallowed each other.
            var graph = new Graph(new[]
            {
                new Surface(225f, 226.8f, 1.2f, true), new Surface(-532f, -530.2f, 1.215f, true),
                new Surface(-173f, -171f, 1.215f, true), new Surface(-170f, -169f, 1.2f, true)
            }, null, Reach.Default);
            Assert.That(graph.SurfaceCount, Is.EqualTo(4));
            Assert.That(graph.SurfaceAt(new Vector2(-172f, 1.3f)), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void ObjectiveToTheLeftPointsLeftEvenAfterMovingRight()
        {
            var graph = Flat();
            Assert.That(graph.TryNext(new Vector2(25, 0), new Vector2(4, 0), out var next, out _), Is.True);
            Assert.That(next.x, Is.LessThan(25));
            Assert.That(PlatformerQuestGuide.Classify(next - new Vector2(25, 0), 1.4f, .45f, false),
                Is.EqualTo(PlatformerQuestGuide.Aim.Left));
        }

        [Test]
        public void ReversingDirectionFlipsTheArrowWithoutAnyMemoryOfTheLastObjective()
        {
            var graph = Flat();
            graph.TryNext(new Vector2(12, 0), new Vector2(28, 0), out var east, out _);
            graph.TryNext(new Vector2(12, 0), new Vector2(2, 0), out var west, out _);
            Assert.That(east.x, Is.GreaterThan(12));
            Assert.That(west.x, Is.LessThan(12));
        }

        [Test]
        public void ReplanningReusesItsWorkspaceAcrossReversalsAndUnreachableTargets()
        {
            var graph = new Graph(new[] { new Surface(0, 2, 0), new Surface(3, 5, 0), new Surface(6, 8, 0), new Surface(20, 22, 0) }, null, Reach.Default);
            var left = new Vector2(1, 0);
            var right = new Vector2(7, 0);
            var island = new Vector2(21, 0);
            bool Run()
            {
                bool forward = graph.TryNext(left, right, out var east, out var eastHops) && east.x > left.x && eastHops == 2;
                bool unreachable = !graph.TryNext(left, island, out var fallback, out var noHops) && fallback == island && noHops == 0;
                bool backward = graph.TryNext(right, left, out var west, out var westHops) && west.x < right.x && westHops == 2;
                return forward && unreachable && backward;
            }
            Assert.That(Run(), Is.True);
            long calibration = System.GC.GetAllocatedBytesForCurrentThread();
            System.GC.KeepAlive(new byte[1024]);
            bool sensitive = System.GC.GetAllocatedBytesForCurrentThread() > calibration;
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            bool allMatched = true;
            for (int i = 0; i < 256; i++) allMatched &= Run();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.WriteLine($"COURSE_REPLAN searches=768 byteCounterSensitive={sensitive} bytes={bytes}");
            Assert.That(allMatched, Is.True);
            if (sensitive) Assert.That(bytes, Is.Zero);
        }

        [Test]
        public void ARaisedLedgeIsReachedThroughItsStairsAndTheArrowPointsUpAtTheJump()
        {
            var graph = new Graph(new[]
            {
                new Surface(0, 20, 0),
                new Surface(8, 9.2f, .55f, true), new Surface(10, 11.2f, 1.1f, true), new Surface(12, 16, 1.65f, true)
            }, null, Reach.Default);
            Assert.That(graph.TryNext(new Vector2(2, 0), new Vector2(14, 1.65f), out var toStairs, out int hops), Is.True);
            Assert.That(hops, Is.GreaterThanOrEqualTo(3));
            Assert.That(toStairs.x, Is.InRange(8f, 9.3f), "Walk to the first step before jumping.");
            Assert.That(graph.TryNext(new Vector2(8.7f, .55f), new Vector2(14, 1.65f), out var toNext, out _), Is.True);
            Assert.That(toNext.x, Is.GreaterThanOrEqualTo(10f));
            Assert.That(PlatformerQuestGuide.Classify(new Vector2(0f, 1.1f), 0f, .45f, false), Is.EqualTo(PlatformerQuestGuide.Aim.Up));
        }

        [Test]
        public void ADescentPointsDownAndAFallReplansFromTheGround()
        {
            var graph = new Graph(new[] { new Surface(0, 30, 0), new Surface(10, 14, 3f, true) }, new[] { new Ladder(11, 0, 3f) }, Reach.Default);
            Assert.That(graph.TryNext(new Vector2(12, 3f), new Vector2(2, 0), out var down, out _), Is.True);
            Assert.That(PlatformerQuestGuide.Classify(down - new Vector2(12, 3f), 0f, .45f, false),
                Is.EqualTo(PlatformerQuestGuide.Aim.Down).Or.EqualTo(PlatformerQuestGuide.Aim.Left));
            // After falling to the ground the same objective is simply ahead on the ground again.
            Assert.That(graph.TryNext(new Vector2(12, 0), new Vector2(2, 0), out var afterFall, out _), Is.True);
            Assert.That(afterFall.x, Is.LessThan(12));
        }

        [Test]
        public void LaddersConnectLevelsThatAJumpCannot()
        {
            var surfaces = new[] { new Surface(0, 20, 0), new Surface(8, 14, 4f) };
            var without = new Graph(surfaces, null, Reach.Default);
            Assert.That(without.TryNext(new Vector2(2, 0), new Vector2(12, 4f), out _, out _), Is.False);
            var with = new Graph(surfaces, new[] { new Ladder(9, -.2f, 4.2f) }, Reach.Default);
            Assert.That(with.TryNext(new Vector2(2, 0), new Vector2(12, 4f), out var next, out _), Is.True);
            Assert.That(next.x, Is.InRange(8.5f, 9.5f), "Walk to the ladder first.");
        }

        [Test]
        public void AnUnreachableObjectiveReportsNoRouteSoTheGuideKeepsItsStraightFallback()
        {
            var graph = new Graph(new[] { new Surface(0, 10, 0), new Surface(30, 40, 0) }, null, Reach.Default);
            Assert.That(graph.TryNext(new Vector2(2, 0), new Vector2(35, 0), out var next, out _), Is.False);
            Assert.That(next, Is.EqualTo(new Vector2(35, 0)));
        }

        [TestCase(0f, 0f, PlatformerQuestGuide.Aim.Arrived)]
        [TestCase(5f, 0f, PlatformerQuestGuide.Aim.Right)]
        [TestCase(-5f, 0f, PlatformerQuestGuide.Aim.Left)]
        [TestCase(.3f, 3f, PlatformerQuestGuide.Aim.Up)]
        [TestCase(-.3f, -3f, PlatformerQuestGuide.Aim.Down)]
        [TestCase(8f, .2f, PlatformerQuestGuide.Aim.Right)]
        public void AimFollowsTheObjectiveNotTheDirectionOfTravel(float x, float y, PlatformerQuestGuide.Aim expected)
        {
            Assert.That(PlatformerQuestGuide.Classify(new Vector2(x, y), 1.4f, .45f, false), Is.EqualTo(expected));
        }

        [Test]
        public void DirectlyAboveOrBelowKeepsTheLastHorizontalSideInsteadOfFlickering()
        {
            Assert.That(PlatformerQuestGuide.Classify(new Vector2(.05f, .2f), 0f, .45f, true), Is.EqualTo(PlatformerQuestGuide.Aim.Left));
            Assert.That(PlatformerQuestGuide.Classify(new Vector2(.05f, .2f), 0f, .45f, false), Is.EqualTo(PlatformerQuestGuide.Aim.Right));
        }

        private static readonly string[] Courses =
        {
            "VerdantCourse", "TideglassPlaceholder", "EmberfallPeaksCourse", "ZephyrHeightsCourse", "StormforgeReachCourse",
            "FrostveilExpanseCourse", "DawnspireSanctuaryCourse", "UmbralHollowCourse", "VenomfenMarshCourse", "AstralReverieCourse"
        };

        [TestCaseSource(nameof(Courses))]
        public void EverySavedStoryPointIsReachableFromEveryOtherInBothDirections(string name)
        {
            var course = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/" + name + ".prefab");
            try
            {
                var graph = PlatformerRoutePlanner.FromCourse(course.transform, includeInactive: true);
                Assert.That(graph.SurfaceCount, Is.GreaterThan(0), name + " has no platforms.");
                var motor = course.GetComponentInChildren<PlatformerMotor>(true);
                var start = (Vector2)motor.transform.position;
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true)
                    .Select(p => (name: p.name, at: p.GuidePosition)).OrderBy(p => p.at.x).ToList();
                var failures = new List<string>();
                void Check(string label, Vector2 from, Vector2 to)
                {
                    if (!graph.TryNext(from, to, out _, out _)) failures.Add(label);
                }
                foreach (var point in points)
                {
                    Check("start -> " + point.name, start, point.at);
                    Check(point.name + " -> start", point.at, start);
                }
                for (int i = 1; i < points.Count; i++)
                {
                    Check(points[i - 1].name + " -> " + points[i].name, points[i - 1].at, points[i].at);
                    Check(points[i].name + " -> " + points[i - 1].name, points[i].at, points[i - 1].at);
                }
                Assert.That(failures, Is.Empty, name + " has " + failures.Count + " unreachable routes, first: " +
                    string.Join("; ", failures.Take(6)));
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }
    }
}
