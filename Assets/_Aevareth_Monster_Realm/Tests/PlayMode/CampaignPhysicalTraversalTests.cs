#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Automated saved-geometry traversal; story decisions and battle authority have separate journey tests.</summary>
    public sealed class CampaignPhysicalTraversalTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const float Tick = .02f;
        private GameObject _course, _ownerObject;
        private Scene _scene, _sourceScene;
        private PhysicsScene2D _physics;
        private PlatformerMotor _motor;
        private Rigidbody2D _body;
        private Collider2D _shape;
        private BoxCollider2D[] _surfaces;
        private Action _motorTick;
        private float _footOffset, _jumpHeight, _distance;
        private int _steps, _jumps;
        private string _world, _objective;

        [UnityTest, Timeout(300000)]
        public IEnumerator AllSavedWorldsReachEveryStoryTreasureAndLegendaryCheckpointWithoutTeleporting(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a fresh AEVARETH_TEST_SESSION in the closed batch Editor.");
            float previousStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = Tick;
            try
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
                Assert.That(map, Is.Not.Null);
                string scenePath = Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
                // The runtime scene is authoritative: Verdant owns its presenter and additional
                // artwork sockets as scene overrides rather than in the shared course prefab.
                var loading = SceneManager.LoadSceneAsync(scenePath,
                    new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
                Assert.That(loading, Is.Not.Null, scenePath);
                yield return loading;
                _sourceScene = SceneManager.GetSceneByPath(scenePath);
                Assert.That(_sourceScene.IsValid() && _sourceScene.isLoaded, Is.True, scenePath);
                OpenCourse(map, _sourceScene);
                yield return SceneManager.UnloadSceneAsync(_sourceScene);
                _sourceScene = default;
                try
                {
                    var points = _course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    var objectives = map.Nodes.Select(node => new {
                        Node = node, Point = points.Single(point => point.Matches(map.Id, node.Id))
                    }).OrderBy(entry => entry.Node.Id == "arrival" ? 0 : 1)
                      .ThenBy(entry => entry.Point.transform.position.x).ToArray();
                    Assert.That(objectives, Is.Not.Empty);
                    int visited = 0, treasures = 0, legendaries = 0;
                    foreach (var objective in objectives)
                    {
                        _objective = objective.Node.Id;
                        var checkpoint = Read<Transform>(objective.Point, "_checkpoint");
                        Assert.That(checkpoint, Is.Not.Null, Context("missing authored checkpoint"));
                        var branch = _course.GetComponentsInChildren<Transform>(true).FirstOrDefault(transform =>
                            transform.name == "Discovery - " + _objective || transform.name == "Hidden Refuge - " + _objective);
                        var shelf = branch?.Find("Discovery Shelf")?.GetComponent<BoxCollider2D>();
                        if (shelf != null && shelf.isActiveAndEnabled)
                        {
                            var ledges = branch.GetComponentsInChildren<BoxCollider2D>(true).Where(c => c.isActiveAndEnabled).ToArray();
                            var stair = ledges.Where(c => c.name.StartsWith("Ascent ", StringComparison.Ordinal)).OrderBy(Top).ToArray();
                            var reverse = ledges.Where(c => c.name.StartsWith("Return Ledge ", StringComparison.Ordinal)).OrderBy(Top).ToArray();
                            if (reverse.Length > 0 && (stair.Length == 0 || Mathf.Abs(_body.position.x - reverse[0].bounds.center.x) <
                                Mathf.Abs(_body.position.x - stair[0].bounds.center.x))) stair = reverse;
                            foreach (var ascent in stair)
                                ReachSurface(ascent, ascent.bounds.center.x, false);
                            ReachSurface(shelf, shelf.bounds.center.x, true);
                        }

                        float checkpointFeet = checkpoint.position.y + _footOffset;
                        var support = _surfaces.Where(surface => checkpoint.position.x >= surface.bounds.min.x &&
                                checkpoint.position.x <= surface.bounds.max.x && Mathf.Abs(Top(surface) - checkpointFeet) < .15f)
                            .OrderBy(surface => Mathf.Abs(Top(surface) - checkpointFeet)).FirstOrDefault();
                        Assert.That(support, Is.Not.Null, Context("checkpoint has no saved support"));
                        ReachTrigger(objective.Point, support);
                        visited++;
                        if (objective.Node.Trigger == NodeTrigger.Treasure) treasures++;
                        if (objective.Node.Legendary && (objective.Node.WildPool ?? Array.Empty<MonsterDefinition>())
                            .Any(monster => monster != null && monster.Type == MonsterType.Legendary)) legendaries++;
                        // Yield only between destinations: motor movement uses the real authored physics at .02 second steps.
                        yield return null;
                    }
                    Assert.That(visited, Is.EqualTo(map.Nodes.Length));
                    Assert.That(treasures, Is.GreaterThan(0), worldId);
                    Assert.That(legendaries, Is.EqualTo(1), worldId + " must retain its canonical hidden Legendary.");
                    Assert.That(_jumps, Is.GreaterThan(0), worldId + " must exercise physical jumps.");
                    TestContext.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0}: physically reached {1} map interaction triggers on legal supports, including {2} treasures and {3} canonical Legendary; " +
                        "{4:F1} units traveled, {5} jumps, {6} physics ticks. No position writes or respawns during traversal.",
                        worldId, visited, treasures, legendaries, _distance, _jumps, _steps));
                }
                finally { CloseCourse(); }
                if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            }
            finally
            {
                CloseCourse();
                if (_scene.IsValid() && _scene.isLoaded) SceneManager.UnloadSceneAsync(_scene);
                if (_sourceScene.IsValid() && _sourceScene.isLoaded) SceneManager.UnloadSceneAsync(_sourceScene);
                Time.fixedDeltaTime = previousStep;
            }
        }

        private void OpenCourse(MapDefinition map, Scene sourceScene)
        {
            _world = map.Id; _objective = "authored spawn"; _distance = 0f; _steps = _jumps = 0;
            var roots = sourceScene.GetRootGameObjects();
            Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)), Is.Empty,
                "Load the course scene directly, without a production gameplay owner.");
            Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<AppRoot>(true)), Is.Empty,
                "Physical traversal does not load a bootstrap scene or create a player profile.");
            var view = roots.SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
            _course = view.gameObject;
            Assert.That(_course.transform.parent, Is.Null, "The saved course must remain its authored scene root.");
            foreach (var root in roots) root.SetActive(false);
            _scene = SceneManager.CreateScene("Physical traversal - " + map.Id, new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            _physics = _scene.GetPhysicsScene2D();
            // Moving the complete root preserves all scene-owned hierarchies and serialized references.
            SceneManager.MoveGameObjectToScene(_course, _scene);
            _motor = _course.GetComponentInChildren<PlatformerMotor>(true);
            Assert.That(_motor, Is.Not.Null);
            _body = Read<Rigidbody2D>(_motor, "_body") ?? _motor.GetComponent<Rigidbody2D>();
            _shape = _body.GetComponent<Collider2D>();
            foreach (var controls in _course.GetComponentsInChildren<PlatformerTouchControls>(true)) controls.enabled = false;
            foreach (var camera in _course.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var respawn in _course.GetComponentsInChildren<PlatformerRespawn>(true)) respawn.enabled = false;
            _ownerObject = new GameObject("Inactive physical traversal owner");
            _ownerObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(_ownerObject, _scene);
            view.Bind(_ownerObject.AddComponent<WorldMapScreen>());
            _course.SetActive(true);
            // This walk includes postgame stops. Use their restored terrain with the same colliders used when revisiting a cleared world.
            foreach (var prop in _course.GetComponentsInChildren<PlatformerStoryProp>(true))
            {
                prop.PreviewStage(prop.StageCount - 1);
                prop.enabled = false;
            }
            // Disable Unity's scheduled tick so this local physics scene has exactly one motor update per simulation step.
            _motor.enabled = false;
            _motor.SetInputEnabled(true);
            _motorTick = (Action)Delegate.CreateDelegate(typeof(Action), _motor,
                typeof(PlatformerMotor).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic));
            _surfaces = _course.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(collider => collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger).ToArray();
            Physics2D.SyncTransforms();
            _footOffset = _shape.bounds.min.y - _body.position.y;
            float gravity = Mathf.Abs(Physics2D.gravity.y * _body.gravityScale);
            float jumpSpeed = Read<float>(_motor, "_jumpSpeed");
            Assert.That(gravity, Is.GreaterThan(0f));
            _jumpHeight = jumpSpeed * jumpSpeed / (2f * gravity);
            for (int tick = 0; tick < 10; tick++) Step();
            Assert.That(_motor.Grounded, Is.True, Context("authored spawn must stand on terrain"));
        }

        private void CloseCourse()
        {
            if (_course != null) { _course.SetActive(false); Object.Destroy(_course); }
            if (_ownerObject != null) Object.Destroy(_ownerObject);
            _course = _ownerObject = null;
        }

        private void ReachSurface(BoxCollider2D target, float targetX, bool exactHeight)
        {
            int budget = 800 + Mathf.CeilToInt(Mathf.Abs(targetX - _body.position.x) / (_motor.MoveSpeed * Tick) * 3f);
            float? escapeX = null;
            for (int tick = 0; tick < budget; tick++)
            {
                float feet = _shape.bounds.min.y;
                if (_motor.Grounded && Mathf.Abs(_body.position.x - targetX) < .1f &&
                    (Mathf.Abs(feet - Top(target)) < .13f || !exactHeight && feet >= Top(target) - .13f))
                { _motor.ClearInput(); return; }
                float aim = targetX;
                if (escapeX.HasValue)
                {
                    if (_motor.Grounded && feet <= Top(target) + .13f) escapeX = null;
                    else aim = escapeX.Value;
                }
                if (!escapeX.HasValue && exactHeight && _motor.Grounded && feet > Top(target) + .15f)
                {
                    var current = _surfaces.Where(SupportedBy).OrderBy(surface => Mathf.Abs(feet - Top(surface))).FirstOrDefault();
                    if (current != null && targetX + _shape.bounds.extents.x > current.bounds.min.x &&
                        targetX - _shape.bounds.extents.x < current.bounds.max.x)
                    {
                        // Clear the whole staircase before turning around. Reversing in midair can put the
                        // player straight back onto the next overlapping tread of the same habitat.
                        float edge = current.bounds.max.x;
                        float before;
                        do
                        {
                            before = edge;
                            foreach (var ledge in _surfaces)
                                if (ledge.usedByEffector && Top(ledge) > Top(target) + .13f &&
                                    ledge.bounds.min.x <= edge + _shape.bounds.size.x + .2f && ledge.bounds.max.x > edge)
                                    edge = ledge.bounds.max.x;
                        } while (edge > before);
                        escapeX = edge + _shape.bounds.extents.x + .28f;
                        aim = escapeX.Value;
                    }
                }
                Steer(aim);
                if (_motor.Grounded && !escapeX.HasValue)
                {
                    float rise = Top(target) - feet;
                    float gap = Mathf.Max(0f, Mathf.Abs(targetX - _body.position.x) - target.bounds.extents.x + _shape.bounds.extents.x);
                    if (rise > .13f && rise < _jumpHeight - .03f && gap < 1.35f) Jump();
                    else JumpOverBlocker(aim);
                }
                Step();
            }
            Assert.Fail(Context("could not walk/jump to " + target.transform.parent.name + "/" + target.name +
                " at " + targetX + ", top " + Top(target) + "; player " + _body.position + ", feet " + _shape.bounds.min.y +
                ", grounded " + _motor.Grounded + ", supports " + string.Join(", ", _surfaces.Where(SupportedBy)
                    .Select(surface => surface.transform.parent.name + "/" + surface.name))));
        }

        private void ReachTrigger(PlatformerStoryPoint point, BoxCollider2D checkpointFloor)
        {
            var target = point.GetComponent<Collider2D>();
            bool needsTap = point.RequiresTap;
            float tapRange = needsTap ? Read<float>(point, "_interactionDistance") : 0;
            int budget = 600 + Mathf.CeilToInt(Mathf.Abs(target.bounds.center.x - _body.position.x) / (_motor.MoveSpeed * Tick) * 3f);
            for (int tick = 0; tick < budget; tick++)
            {
                if (_motor.Grounded && target.Distance(_shape).isOverlapped &&
                    (!needsTap || Vector2.Distance(_body.position, point.GuidePosition) <= tapRange) &&
                    _surfaces.Any(SupportedBy)) { _motor.ClearInput(); return; }
                if (_motor.Grounded && _shape.bounds.min.y >= target.bounds.max.y &&
                    Mathf.Abs(_body.position.x - target.bounds.center.x) < .5f)
                {
                    // A restored boardwalk may now be the true walkable surface over a ground-level task.
                    // Land on the highest supporting surface within the trigger's actual reach.
                    float x = target.bounds.center.x;
                    var approach = _surfaces.Where(s => x >= s.bounds.min.x && x <= s.bounds.max.x &&
                        Top(s) < target.bounds.max.y - .02f && Top(s) + _shape.bounds.size.y > target.bounds.min.y + .02f &&
                        (!needsTap || Vector2.Distance(new Vector2(x, Top(s) - _footOffset), point.GuidePosition) <= tapRange))
                        .OrderByDescending(Top).FirstOrDefault();
                    ReachSurface(approach ?? checkpointFloor, x, true);
                }
                Steer(target.bounds.center.x);
                if (_motor.Grounded)
                {
                    if (Mathf.Abs(target.bounds.center.x - _body.position.x) < .35f && target.bounds.min.y > _shape.bounds.max.y - .03f) Jump();
                    else JumpOverBlocker(target.bounds.center.x, allowOneWay: true);
                }
                Step();
            }
            Assert.Fail(Context("could not physically touch story trigger; player " + _body.position + ", target " + target.bounds +
                ", nearby surfaces " + string.Join(", ", _surfaces.Where(s => s.bounds.SqrDistance(_body.position) < 1f)
                    .Select(s => s.transform.parent.name + "/" + s.name + " " + s.bounds))));
        }

        private void JumpOverBlocker(float targetX, bool allowOneWay = false)
        {
            float direction = Mathf.Sign(targetX - _body.position.x);
            if (Mathf.Abs(targetX - _body.position.x) < .1f) return;
            float edge = direction > 0 ? _shape.bounds.max.x : _shape.bounds.min.x;
            float feet = _shape.bounds.min.y;
            // A restored one-way deck can meet a grounded capsule at its edge. From the west the motor can
            // auto-jump; a player approaching from the east can press Jump when horizontal movement stalls.
            bool stalled = Mathf.Abs(_body.linearVelocity.x) < .05f;
            var blocker = _surfaces.Where(surface => (!surface.usedByEffector || allowOneWay && stalled) && Top(surface) > feet + .12f &&
                    surface.bounds.min.y < _shape.bounds.max.y - .1f &&
                    (direction > 0 ? surface.bounds.min.x >= edge - .08f && surface.bounds.min.x < edge + .8f :
                        surface.bounds.max.x <= edge + .08f && surface.bounds.max.x > edge - .8f))
                .OrderBy(surface => Mathf.Abs(surface.bounds.center.x - _body.position.x)).FirstOrDefault();
            if (blocker != null && Top(blocker) - feet < _jumpHeight - .03f) Jump();
        }

        private void Steer(float x)
        {
            float distance = x - _body.position.x;
            _motor.SetMove(Mathf.Abs(distance) < .05f ? 0f : Mathf.Clamp(distance * 5f, -1f, 1f));
        }

        private void Jump() { _motor.RequestJump(); _jumps++; }

        private void Step()
        {
            Vector2 previous = _body.position;
            _motorTick();
            Assert.That(_physics.Simulate(Tick), Is.True, Context("local physics simulation"));
            float traveled = Vector2.Distance(previous, _body.position);
            Assert.That(traveled, Is.LessThan(.8f), Context("unexpected position jump; traversal cannot use respawning"));
            Assert.That(_body.position.y, Is.GreaterThan(-4.5f), Context("fell outside the course"));
            _distance += traveled; _steps++;
            Assert.That(_steps, Is.LessThan(200000), Context("route exceeded the physical traversal budget"));
        }

        private bool SupportedBy(BoxCollider2D platform) => Mathf.Abs(_shape.bounds.min.y - Top(platform)) < .13f &&
            _shape.bounds.max.x > platform.bounds.min.x + .01f && _shape.bounds.min.x < platform.bounds.max.x - .01f;
        private string Context(string detail) => _world + "/" + _objective + ": " + detail;
        private static float Top(BoxCollider2D collider) => collider.bounds.max.y;
        private static T Read<T>(object owner, string field) =>
            (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    }
}
#endif
