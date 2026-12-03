#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Exercises the selected saved course's physics and presentation without advancing a journey.</summary>
    public sealed class ElementalWorldCourseTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private GameObject _course, _ownerObject;
        private MapDefinition _map;
        private PlatformerAdventureView _view;
        private PlatformerMotor _motor;
        private Rigidbody2D _body;
        private Collider2D _shape;
        private float _previousTimeScale, _footOffset;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Run native course checks with AEVARETH_TEST_SESSION.");
            _previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            string worldId = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (string.IsNullOrWhiteSpace(worldId)) worldId = "tideglass-coast";
            Assert.That(RealmAdventureContent.WorldIds, Does.Contain(worldId));
            _map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
            Assert.That(_map, Is.Not.Null, worldId);
            string prefabPath = Root + "Prefabs/" + (worldId == "verdant-reach" ? "VerdantCourse" :
                worldId == "tideglass-coast" ? "TideglassPlaceholder" : _map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null, prefabPath);
            _course = Object.Instantiate(prefab);
            _course.SetActive(false);
            _view = _course.GetComponent<PlatformerAdventureView>();
            _motor = _course.GetComponentInChildren<PlatformerMotor>(true);
            _body = Read<Rigidbody2D>(_motor, "_body") ?? _motor.GetComponent<Rigidbody2D>();
            _shape = _body.GetComponent<Collider2D>();
            Assert.That(_view, Is.Not.Null);
            Assert.That(_shape, Is.Not.Null);
            // Direct motor inputs need sole ownership during the physics fixture.
            _course.GetComponentInChildren<PlatformerTouchControls>(true).enabled = false;
            _ownerObject = new GameObject("Course fixture owner");
            _ownerObject.SetActive(false);
            var owner = _ownerObject.AddComponent<WorldMapScreen>();
            _view.Bind(owner);
            _course.SetActive(true);
            _motor.SetInputEnabled(true);
            for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            _footOffset = _shape.bounds.min.y - _body.position.y;
            Assert.That(_motor.Grounded, Is.True, worldId + " must start on its saved ground.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_course != null) _course.SetActive(false);
            Time.timeScale = _previousTimeScale;
            if (_course != null) Object.Destroy(_course);
            if (_ownerObject != null) Object.Destroy(_ownerObject);
            yield return null;
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator SavedMotorMovesJumpsAndPauseRestoresAirbornePhysics()
        {
            float start = _body.position.x;
            const int movementTicks = 12;
            float movementWindow = movementTicks * Time.fixedDeltaTime;
            _motor.SetMove(1f);
            for (int tick = 0; tick < movementTicks; tick++) yield return new WaitForFixedUpdate();
            Assert.That(_body.position.x - start, Is.GreaterThan(_motor.MoveSpeed * movementWindow * .6f),
                "The saved speed and acceleration must produce sustained rightward travel.");
            float turnAround = _body.position.x;
            _motor.SetMove(-1f);
            for (int tick = 0; tick < movementTicks; tick++) yield return new WaitForFixedUpdate();
            Assert.That(turnAround - _body.position.x, Is.GreaterThan(_motor.MoveSpeed * movementWindow * .3f),
                "Reversing must overcome acceleration and move back along the course.");
            Assert.That(_body.linearVelocity.x, Is.LessThan(-_motor.MoveSpeed * .8f));
            _motor.ClearInput();
            _motor.RequestJump();
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(_body.linearVelocity.y, Is.GreaterThan(0f), "The saved motor must launch a real physics jump.");
            var pause = Read<Button>(_view, "_pauseButton");
            var backdrop = Read<Button>(_view, "_pauseBackdropButton");
            Assert.That(pause, Is.Not.Null);Assert.That(backdrop, Is.Not.Null);
            pause.onClick.Invoke();
            Assert.That(_view.IsPauseOpen, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Vector2 frozen = _body.position;
            yield return new WaitForSecondsRealtime(.12f);
            Assert.That(_body.position, Is.EqualTo(frozen));
            backdrop.onClick.Invoke();
            Assert.That(_view.IsPauseOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(_body.position.y, Is.GreaterThan(frozen.y));
            pause.onClick.Invoke();
            Assert.That(_view.IsPauseOpen, Is.True);
            _course.SetActive(false);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Closing a world while paused must restore game time.");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ThreeDepthsStaySeamlessAfterLongReverseAndPortraitCameraMovement()
        {
            var camera = _view.CourseCamera;
            camera.aspect = 540f / 960f;
            camera.GetComponent<PlatformerCamera>().enabled = false;
            _body.simulated = false;
            var parallax = _course.GetComponent<PlatformerParallax>();
            Assert.That(parallax, Is.Not.Null);
            var layers = Read<PlatformerParallax.Layer[]>(parallax, "_layers");
            var depths = layers.GroupBy(layer => layer.Factor.x).ToArray();
            Assert.That(depths.Length, Is.EqualTo(3), "The saved course must retain three independent scroll speeds.");
            var samples = depths.Select(depth => depth.First()).ToArray();
            var starts = samples.Select(layer => layer.Transform.position.x).ToArray();
            Vector3 origin = camera.transform.position;
            camera.transform.position = origin + Vector3.right * .5f;
            yield return null;yield return null;
            for (int i = 0; i < samples.Length; i++)
                Assert.That(samples[i].Transform.position.x - starts[i], Is.EqualTo(.5f * samples[i].Factor.x).Within(.01f));
            float width = Read<Rect>(camera.GetComponent<PlatformerCamera>(), "_bounds").width;
            Assert.That(width, Is.GreaterThan(100f));
            foreach (float travel in new[] { width * 1.7f, -width * 2.2f, width * .35f, 0f })
            {
                camera.transform.position = origin + new Vector3(travel, travel == 0f ? 0f : 1.2f, 0f);
                yield return null;yield return null;
                AssertCovered(layers, camera);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator OptionalBranchAndHiddenRefugeAreReachableThroughAuthoredJumps()
        {
            if (_map.Id == "verdant-reach") Assert.Ignore("The preserved Verdant route has its own course and hidden-canopy physics fixtures.");
            var presentation = _course.transform.Find("Elemental Presentation");
            Assert.That(presentation, Is.Not.Null, _map.Id + " must have its authored elemental course.");
            var branches = presentation.GetComponentsInChildren<Transform>(true);
            var secret = branches.SingleOrDefault(branch => branch.name.StartsWith("Hidden Refuge - ", StringComparison.Ordinal));
            var optional = branches.Where(branch => branch.name.StartsWith("Discovery - ", StringComparison.Ordinal))
                .OrderByDescending(branch => Top(branch.Find("Discovery Shelf").GetComponent<BoxCollider2D>())).FirstOrDefault();
            Assert.That(secret, Is.Not.Null, "The course retains its physical hidden refuge.");
            Assert.That(optional, Is.Not.Null, "The world needs a physical optional discovery.");
            foreach (var branch in new[] { optional, secret })
            {
                var ascents = branch.GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(collider => collider.name.StartsWith("Ascent ", StringComparison.Ordinal))
                    .OrderBy(Top).ToArray();
                Assert.That(ascents, Is.Not.Empty, branch.name);
                var first = ascents[0];
                var ground = _course.GetComponentsInChildren<BoxCollider2D>(true)
                    .Where(collider => collider.enabled && !collider.isTrigger && !collider.usedByEffector &&
                        collider.bounds.min.x < first.bounds.center.x && collider.bounds.max.x > first.bounds.center.x &&
                        Top(collider) < Top(first) - .1f).OrderByDescending(Top).FirstOrDefault();
                Assert.That(ground, Is.Not.Null, branch.name + " needs a ground approach.");
                Place(new Vector2(first.bounds.center.x, Top(ground) - _footOffset + .03f));
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                Assert.That(_motor.Grounded, Is.True, branch.name + " starts on real course terrain.");
                foreach (var ascent in ascents) yield return JumpTo(ascent);
                var shelf = branch.Find("Discovery Shelf").GetComponent<BoxCollider2D>();
                yield return JumpTo(shelf, true);
                Assert.That(_shape.bounds.min.y, Is.EqualTo(Top(shelf)).Within(.12f), branch.name);
                Assert.That(_body.position.x, Is.InRange(shelf.bounds.min.x, shelf.bounds.max.x), branch.name);
            }
            string secretId = secret.name.Substring("Hidden Refuge - ".Length);
            Assert.That(_map.Nodes.Single(node => node.Id == secretId).IsRetired, Is.True);
            var points = _course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Assert.That(points.Any(item => item.Matches(_map.Id, secretId)), Is.False);
            yield return AssertStableCheckpoint(points.Single(item => item.Matches(_map.Id, "arrival")));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator SavedArrivalAndBossCheckpointsRestoreAndRetiredRefugeHasNoEncounter()
        {
            var secret = _map.Nodes.Single(node => node.IsRetired);
            Assert.That(secret.Id, Does.StartWith("secret-"));
            Assert.That(new WorldSession().HasNodeEvent(_map, secret), Is.False);
            string guardian = _map.Nodes.Single(node => node.Trigger == NodeTrigger.Boss).Id;
            foreach (string id in new[] { "arrival", guardian })
            {
                var point = _course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(_map.Id, id));
                yield return AssertStableCheckpoint(point);
            }
        }

        private IEnumerator AssertStableCheckpoint(PlatformerStoryPoint point)
        {
            var checkpoint = Read<Transform>(point, "_checkpoint");
            Assert.That(checkpoint, Is.Not.Null, point.name);
            _motor.ClearInput();
            Place(new Vector2(checkpoint.position.x + 3f, checkpoint.position.y + 4f));
            Assert.That(point.RestoreCheckpoint(), Is.True, point.name);
            Assert.That(_body.position, Is.EqualTo((Vector2)checkpoint.position));
            for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.That(_motor.Grounded, Is.True, point.name + " must land on authored support after restoring.");
            Assert.That(_body.position.x, Is.EqualTo(checkpoint.position.x).Within(.03f), point.name);
            Assert.That(_body.position.y, Is.EqualTo(checkpoint.position.y).Within(.12f), point.name);
            Place(new Vector2(checkpoint.position.x + 1f, -15f));
            Assert.That(_course.GetComponent<PlatformerRespawn>().ReturnToCheckpoint(), Is.True);
            for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            Assert.That(_motor.Grounded, Is.True, point.name + " must remain safe after a fall return.");
            Assert.That(_body.position.x, Is.EqualTo(checkpoint.position.x).Within(.03f), point.name);
        }

        private IEnumerator JumpTo(BoxCollider2D target, bool requireTarget = false)
        {
            Assert.That(_motor.Grounded, Is.True, target.name + " requires a grounded takeoff.");
            // Existing course ledges may catch a jump before its intended intermediate landing.
            var supports = _course.GetComponentsInChildren<BoxCollider2D>(true).Where(collider => collider.enabled && !collider.isTrigger).ToArray();
            bool Reached() => SupportedBy(target) || !requireTarget && supports.Any(platform =>
                Top(platform) >= Top(target) - .12f && SupportedBy(platform));
            if (Reached()) { _motor.ClearInput();yield break; }
            _motor.RequestJump();
            bool airborne = false;
            float deadline = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                float distance = target.bounds.center.x - _body.position.x;
                _motor.SetMove(Mathf.Abs(distance) < .07f ? 0f : Mathf.Sign(distance));
                yield return new WaitForFixedUpdate();
                airborne |= !_motor.Grounded;
                if (airborne && _motor.Grounded && Reached())
                {
                    _motor.ClearInput();
                    yield break;
                }
            }
            Assert.Fail("A normal motor jump could not land on " + target.transform.parent.name + "/" + target.name +
                "; player=" + _body.position + ", target=" + target.bounds.center + ", feet=" + _shape.bounds.min.y);
        }

        private bool SupportedBy(BoxCollider2D platform) =>
            Mathf.Abs(_shape.bounds.min.y - Top(platform)) < .12f &&
            _body.position.x >= platform.bounds.min.x && _body.position.x <= platform.bounds.max.x;

        private void Place(Vector2 position)
        {
            _motor.ClearInput();
            _body.linearVelocity = Vector2.zero;
            _body.transform.position = new Vector3(position.x, position.y, _body.transform.position.z);
            _body.position = position;
            Physics2D.SyncTransforms();
        }

        private static void AssertCovered(PlatformerParallax.Layer[] layers, Camera camera)
        {
            float left = camera.transform.position.x - camera.orthographicSize * camera.aspect;
            float right = camera.transform.position.x + camera.orthographicSize * camera.aspect;
            float bottom = camera.transform.position.y - camera.orthographicSize;
            foreach (var depth in layers.GroupBy(layer => layer.Factor.x))
            {
                var tiles = depth.Select(layer => layer.Transform.GetComponent<SpriteRenderer>()).OrderBy(renderer => renderer.bounds.min.x).ToArray();
                Assert.That(tiles.Length, Is.GreaterThanOrEqualTo(3));
                Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(left + .02f), "Missing west coverage at depth " + depth.Key);
                Assert.That(tiles.Last().bounds.max.x, Is.GreaterThanOrEqualTo(right - .02f), "Missing east coverage at depth " + depth.Key);
                for (int i = 1; i < tiles.Length; i++)
                    Assert.That(tiles[i].bounds.min.x, Is.LessThanOrEqualTo(tiles[i - 1].bounds.max.x + .03f), "A visible gap exists between repeated scenery tiles.");
                if (depth.Key == layers.Max(layer => layer.Factor.x))
                {
                    Assert.That(tiles[0].bounds.min.y, Is.LessThanOrEqualTo(bottom + .02f));
                    Assert.That(tiles[0].bounds.max.y, Is.GreaterThanOrEqualTo(camera.transform.position.y + camera.orthographicSize - .02f));
                }
                else
                {
                    float visibleLowerHeight = Mathf.Min(tiles[0].bounds.max.y, camera.transform.position.y) -
                        Mathf.Max(tiles[0].bounds.min.y, bottom);
                    Assert.That(visibleLowerHeight, Is.GreaterThan(.1f),
                        "Middle and foreground scenery must remain visible in the lower portrait view at depth " + depth.Key);
                }
            }
        }

        private static float Top(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.up * collider.size.y * .5f).y;
        private static T Read<T>(object owner, string field) => (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    }
}
#endif
