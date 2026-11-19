#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private Action _motorTick, _observePosition, _refreshActors;
        private float _footOffset, _jumpHeight, _distance, _directDistance;
        private int _steps, _jumps;
        private string _world, _objective;

        [UnityTearDown]
        public IEnumerator UnloadCourseScenes()
        {
            CloseCourse();
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            if (_sourceScene.IsValid() && _sourceScene.isLoaded) yield return SceneManager.UnloadSceneAsync(_sourceScene);
            _scene = _sourceScene = default;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AllSavedWorldsReachEveryStoryTreasureAndLegendaryCheckpointWithoutTeleporting(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            yield return RunSavedCourse(worldId, false);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FirstVisitWinsTheRuinsBattleAndWalksToTheHiddenLegendary(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            yield return RunSavedCourse(worldId, false, discoverLegendary: true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FirstClearFollowsLegalTerrainAndOptionalRoutesReturnToTheRoad(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string worldId)
        {
            // Prove actual mandatory distance on a clean run before measuring any voluntary branch changes in elevation.
            _directDistance = float.NaN;
            yield return RunSavedCourse(worldId, true, direct: true);
            yield return RunSavedCourse(worldId, true);
        }

        private IEnumerator RunSavedCourse(string worldId, bool firstClear, bool direct = false, bool discoverLegendary = false)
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
                OpenCourse(map, _sourceScene, restored: !discoverLegendary);
                yield return SceneManager.UnloadSceneAsync(_sourceScene);
                _sourceScene = default;
                try
                {
                    var points = _course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    if (discoverLegendary) yield return DiscoverHiddenRefuge(map, points);
                    else if (firstClear) MeasureFirstClear(map, points, direct);
                    else
                    {
                        string evidence = GroundingEvidenceDirectory();
                        var objectives = map.Nodes.Select(node => new {
                            Node = node, Point = points.Single(point => point.Matches(map.Id, node.Id))
                        }).OrderBy(entry => entry.Node.Id == "arrival" ? 0 : 1)
                          .ThenBy(entry => entry.Point.transform.position.x).ToArray();
                        Assert.That(objectives, Is.Not.Empty);
                        int visited = 0, treasures = 0, legendaries = 0;
                        foreach (var objective in objectives)
                        {
                            _objective = objective.Node.Id;
                            WalkTo(objective.Point);
                            visited++;
                            if (objective.Node.Trigger == NodeTrigger.Treasure) treasures++;
                            bool legendary = objective.Node.Legendary && (objective.Node.WildPool ?? Array.Empty<MonsterDefinition>())
                                .Any(monster => monster != null && monster.Type == MonsterType.Legendary);
                            if (legendary) legendaries++;
                            // Yield only between destinations: motor movement uses the real authored physics at .02 second steps.
                            yield return null;
                            if (evidence != null)
                            {
                                if (_objective == "arrival") yield return CaptureArrivalMotion(evidence);
                                else if (_objective == "guardian" || legendary)
                                {
                                    yield return PlatformerAvatarTests.WaitForState(_motor.GetComponentInChildren<Animator>(), "Idle", 2f);
                                    CaptureGroundedPose(evidence, legendary ? "legendary" : "guardian");
                                }
                            }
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
                }
                finally { CloseCourse(); }
                yield return UnloadCourseScenes();
            }
            finally
            {
                CloseCourse();
                Time.fixedDeltaTime = previousStep;
            }
        }

        private static string GroundingEvidenceDirectory()
        {
            string requested = Environment.GetEnvironmentVariable("AEVARETH_PLATFORMER_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(requested)) return null;
            string directory = Path.GetFullPath(requested);
            string logs = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")) + Path.DirectorySeparatorChar;
            Assert.That(directory.StartsWith(logs, StringComparison.OrdinalIgnoreCase), Is.True,
                "Grounding evidence belongs in a new directory under Logs.");
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null),
                "Grounding evidence requires a graphics-enabled batch Editor.");
            return directory;
        }

        private IEnumerator CaptureArrivalMotion(string directory)
        {
            var avatar = _motor.GetComponentInChildren<Animator>();
            var sprite = avatar.GetComponent<SpriteRenderer>();
            yield return PlatformerAvatarTests.WaitForState(avatar, "Idle", 2f);
            CaptureGroundedPose(directory, "arrival-standing");
            foreach (bool run in new[] { false, true })
            {
                _motor.ClearInput();
                _motor.SetRunning(run);
                // Reverse across the tread already walked so a narrow arrival stays grounded.
                _motor.SetMove(run ? -1f : 1f);
                for (int tick = 0; tick < 10; tick++)
                {
                    Step();
                    yield return new WaitForFixedUpdate();
                    if (run && Mathf.Abs(_body.linearVelocity.x) > _motor.MoveSpeed) break;
                }
                yield return PlatformerAvatarTests.WaitForState(avatar, "Walk", 2f);
                yield return null;
                Assert.That(Mathf.Abs(_body.linearVelocity.x), Is.GreaterThan(run ? _motor.MoveSpeed : .05f),
                    Context(run ? "run input must exceed walking speed" : "walk input must move the player"));
                StringAssert.StartsWith("Platformer_WalkCycle", sprite.sprite.name, Context("capture the moving sprite"));
                CaptureGroundedPose(directory, run ? "arrival-running" : "arrival-walking");
            }
            _motor.ClearInput();
        }

        private void CaptureGroundedPose(string directory, string pose)
        {
            var support = _surfaces.FirstOrDefault(SupportedBy);
            Assert.That(support != null && _motor.Grounded, Is.True, Context(pose + " must have actual terrain contact"));
            var avatar = _motor.GetComponentInChildren<Animator>();
            Assert.That(avatar.GetBool("Grounded"), Is.True, Context(pose + " must use the grounded animation"));
            var sprite = avatar.GetComponent<SpriteRenderer>();
            var camera = _course.GetComponent<PlatformerAdventureView>().CourseCamera;
            camera.scene = _scene;
            var parallax = _course.GetComponentsInChildren<PlatformerParallax>();
            var move = typeof(PlatformerParallax).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            void UpdateScenery()
            {
                foreach (var layer in parallax) move.Invoke(layer, null);
            }

            foreach (int height in new[] { 960, 1200 })
            {
                string shot = $"{_world}-{pose}-540x{height}";
                PlatformerAvatarTests.RenderCamera(camera, directory, shot, _body.transform, 540, height, UpdateScenery);
                TestContext.WriteLine(FormattableString.Invariant(
                    $"GROUNDING_SHOT {shot} position={_body.position:F3} speed={_body.linearVelocity.x:F3} sprite={sprite.sprite.name} feet={_shape.bounds.min.y:F3} support={support.name}"));
            }
        }

        private void WalkTo(PlatformerStoryPoint point)
        {
            var checkpoint = Read<Transform>(point, "_checkpoint");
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
                    checkpoint.position.x <= surface.bounds.max.x && Mathf.Abs(TopAt(surface, checkpoint.position.x) - checkpointFeet) < .15f)
                .OrderBy(surface => Mathf.Abs(TopAt(surface, checkpoint.position.x) - checkpointFeet)).FirstOrDefault();
            Assert.That(support, Is.Not.Null, Context("checkpoint has no saved support"));
            ReachTrigger(point, support);
        }

        private IEnumerator DiscoverHiddenRefuge(MapDefinition map, PlatformerStoryPoint[] points)
        {
            var refuge = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            var legendary = WorldSession.HiddenLegendary(refuge);
            var owner = _ownerObject.GetComponent<WorldMapScreen>();
            const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
            var sessionField = typeof(WorldMapScreen).GetField("_session", fields);
            var commandFrame = typeof(WorldMapScreen).GetField("_lastNodeCommandFrame", fields);
            typeof(WorldMapScreen).GetField("_currentMap", fields).SetValue(owner, map);
            var cast = _course.GetComponent<PlatformerStoryPresentation>();
            _refreshActors = (Action)Delegate.CreateDelegate(typeof(Action), cast,
                typeof(PlatformerStoryPresentation).GetMethod("LateUpdate", fields));
            var props = _course.GetComponentsInChildren<PlatformerStoryProp>(true);
            var colliders = _course.GetComponentsInChildren<BoxCollider2D>(true).Where(collider => !collider.isTrigger).ToArray();
            var visited = new List<string>();
            float startDistance = _distance;

            void Approach(WorldSession session, MapDefinition actual, MapNodeDefinition node)
            {
                Assert.That(actual, Is.SameAs(map));
                sessionField.SetValue(owner, session);
                // Let the battle policy resolve reached story or camp stops, while keeping real eligibility and terrain.
                commandFrame.SetValue(owner, Time.frameCount);
                _refreshActors();
                foreach (var prop in props) prop.PreviewStage(prop.SavedStage());
                Physics2D.SyncTransforms();
                _surfaces = colliders.Where(collider => collider.isActiveAndEnabled).ToArray();
                if (visited.Count == 0)
                {
                    Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo("arrival"), map.Id);
                    Assert.That(session.IsNodeVisible(map, refuge), Is.False, map.Id + " the refuge is hidden before the ruins battle.");
                }
                _objective = node.Id;
                var point = points.Single(candidate => candidate.Matches(map.Id, node.Id));
                WalkTo(point);
                visited.Add(node.Id);
                if (node != refuge) return;

                Assert.That(session.Progress.HasCompleted(map.Id, "wild-ruins"), Is.True, map.Id);
                Assert.That(session.Encounter, Is.Null, map.Id + " approaching the refuge leaves it undisturbed.");
                commandFrame.SetValue(owner, -1);
                Assert.That(point.TryTap(), Is.True, Context("physically reached hiding object must respond to a tap"));
                Assert.That(owner.IsPlatformerDiscoveryPlaying, Is.True, map.Id);
                Assert.That(session.Encounter?.Enemy, Is.SameAs(legendary), map.Id);
                Assert.That(session.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(legendary.Id)), Is.True, map.Id);
            }

            var audit = Type.GetType("Aevareth.Editor.RealmCampaignStrategyAudit, Aevareth.Editor", true);
            var reach = audit.GetMethod("ReachHiddenRefuge");
            Action<WorldSession, MapDefinition, MapNodeDefinition> approach = Approach;
            try { reach.Invoke(null, new object[] { map.Id, approach }); }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            }
            float deadline = Time.realtimeSinceStartup + 4f;
            while (owner.IsPlatformerDiscoveryPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(owner.IsPlatformerDiscoveryPlaying, Is.False, map.Id + " the reveal should release its interaction lock.");
            Assert.That(visited, Does.Contain("wild-ruins"), map.Id);
            Assert.That(visited.Last(), Is.EqualTo(refuge.Id), map.Id);
            Assert.That(_distance - startDistance, Is.GreaterThan(1f), map.Id + " the player must move from arrival to the refuge.");
            TestContext.WriteLine(FormattableString.Invariant(
                $"HIDDEN_REFUGE_MOTOR {map.Id}/{refuge.Id} distance={_distance:F2} jumps={_jumps} stops={string.Join(",", visited)}"));
        }

        private void MeasureFirstClear(MapDefinition map, PlatformerStoryPoint[] points, bool direct)
        {
            var byNode = map.Nodes.ToDictionary(n => n.Id, n => points.Single(p => p.Matches(map.Id, n.Id)));
            var owner = _ownerObject.GetComponent<WorldMapScreen>();
            var sessionField = typeof(WorldMapScreen).GetField("_session", BindingFlags.NonPublic | BindingFlags.Instance);
            var props = _course.GetComponentsInChildren<PlatformerStoryProp>(true);
            var colliders = _course.GetComponentsInChildren<BoxCollider2D>(true).Where(c => !c.isTrigger).ToArray();
            var chapter = FallingStarStory.Find(map.Id);
            typeof(WorldMapScreen).GetField("_currentMap", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(owner, map);
            // Keep real quest eligibility and presentation, while the guided session alone dispatches progression.
            typeof(WorldMapScreen).GetField("_lastNodeCommandFrame", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(owner,Time.frameCount);
            var cast = _course.GetComponent<PlatformerStoryPresentation>();
            _refreshActors = (Action)Delegate.CreateDelegate(typeof(Action), cast,
                typeof(PlatformerStoryPresentation).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance));
            var entrances = new Dictionary<string, BoxCollider2D[]>();
            var treadArt = new Dictionary<BoxCollider2D,SpriteRenderer>();
            foreach (var branch in _course.GetComponentsInChildren<Transform>(true))
            {
                if (!branch.name.StartsWith("Discovery - ", StringComparison.Ordinal)) continue;
                var ledges = branch.GetComponentsInChildren<BoxCollider2D>(true);
                var starts = new[] {"Ascent ", "Return Ledge "}.Select(prefix => ledges
                    .Where(c => c.name.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(Top).FirstOrDefault())
                    .Where(c => c != null).ToArray();
                if (starts.Length > 0) entrances[branch.name.Substring("Discovery - ".Length)] = starts;
                foreach (var start in starts) treadArt[start] = start.transform.Find("Platform Artwork")?.GetComponent<SpriteRenderer>();
            }
            var visited = new List<string>();
            var counted = new HashSet<string>();
            float startDistance = _distance, longest = 0f, storyDistance = 0f, optionalDistance = 0f;
            var detours = new List<string>();
            float sideDistance = 0f;
            var forks = new List<string>();
            string lastStop = "arrival", widest = "";
            float lastX = _body.position.x;
            var overBudget = new List<string>();
            var unavailableForks = new List<string>();
            float gapBudget = 30 - chapter.Index;
            Func<float,float,string> eligibleAlong = null;
            bool reachedPassage = false;
            float previousStop = _distance;
            void Credit(string node)
            {
                float roadDistance = _distance - sideDistance;
                float gap = roadDistance - previousStop;
                if (gap > longest) { longest = gap; widest = lastStop+" to "+node; }
                if (gap > gapBudget + .05f)
                    overBudget.Add(FormattableString.Invariant($"{lastStop}@{lastX:F2} to {node}@{_body.position.x:F2}, {gap:F2} motor units; eligible={eligibleAlong?.Invoke(lastX, _body.position.x)}"));
                lastX = _body.position.x;
                previousStop = roadDistance;
                lastStop = node;
                counted.Add(node);
            }
            void Go(string node) { _objective = node; WalkTo(byNode[node]); }

            void Observe(WorldSession session, MapDefinition current, MapNodeDefinition resolved, string phase)
            {
                if (reachedPassage || current.Id != map.Id || session.Progress.CurrentMapId != map.Id) return;
                sessionField.SetValue(owner, session);
                _refreshActors();
                foreach (var prop in props) prop.PreviewStage(prop.SavedStage());
                Physics2D.SyncTransforms();
                _surfaces = colliders.Where(c => c.enabled && c.gameObject.activeInHierarchy).ToArray();
                bool finale = session.IsAdventureComplete(FallingStarStory.BeatId(map.Id, 7));
                string onwardWorld = RealmAdventureContent.WorldIds[(chapter.Index + 1) % RealmAdventureContent.WorldIds.Length];
                var target = finale ? map.Nodes.Single(n => n.Trigger == NodeTrigger.Portal && n.TargetWorldId == onwardWorld)
                    : ExplorationGuidance.Destination(session, map) ?? ExplorationGuidance.NextStep(session, map);
                if (target == null) return;
                if (direct)
                {
                    Go(target.Id);
                    visited.Add(target.Id);
                    if (finale)
                    {
                        reachedPassage = true;
                        _directDistance = _distance - startDistance;
                    }
                    return;
                }
                var opportunities = map.Nodes.Where(n => session.IsNodeVisible(map, n) && session.IsUnlocked(map, n)
                    && session.HasNodeEvent(map, n) && !n.Legendary).Where(n =>
                {
                    var activity = session.GetAdventureActivity(map, n);
                    return activity == null ? n.Trigger != NodeTrigger.None && n.Trigger != NodeTrigger.Portal
                        : !session.IsAdventureComplete(activity.Id) && (!activity.Postgame || session.PostgameUnlocked)
                            && PostgameRules.HasFlags(session.Progress, activity.RequiredFlags);
                }).Select(n => (n.Id, point: byNode[n.Id], hitbox: byNode[n.Id].GetComponent<Collider2D>(),
                    radius: Read<float>(byNode[n.Id], "_interactionDistance"))).ToArray();
                eligibleAlong = (a,b) => string.Join(", ", opportunities.Where(o => o.point.GuidePosition.x >= Mathf.Min(a,b) &&
                    o.point.GuidePosition.x <= Mathf.Max(a,b)).OrderBy(o => o.point.GuidePosition.x)
                    .Select(o => FormattableString.Invariant($"{o.Id}@{o.point.GuidePosition.x:F2}/{o.point.GuidePosition.y:F2}, tapRadius={o.radius:F2}")));
                var testedForks = new HashSet<string>();
                // A roadside fork counts only after a real climb reaches the legal encounter and returns to this same supported point.
                void SamplePosition()
                {
                    if (!_motor.Grounded) return;
                    foreach (var o in opportunities)
                    {
                        if (o.hitbox.isActiveAndEnabled && Mathf.Abs(o.hitbox.bounds.center.x - _body.position.x) <= o.hitbox.bounds.extents.x + _shape.bounds.extents.x &&
                            o.hitbox.Distance(_shape).isOverlapped && (!o.point.RequiresTap || Vector2.Distance(_body.position,o.point.GuidePosition) <= o.radius))
                            Credit(o.Id);
                        if (!entrances.TryGetValue(o.Id, out var starts) || testedForks.Contains(o.Id)) continue;
                        var tread = Array.Find(starts, c => c.isActiveAndEnabled && treadArt[c] != null && treadArt[c].enabled && treadArt[c].gameObject.activeInHierarchy &&
                            treadArt[c].sprite != null && treadArt[c].color.a > .05f &&
                            Mathf.Abs(c.bounds.center.x - _body.position.x) <= c.bounds.extents.x + _shape.bounds.extents.x);
                        if (tread == null) continue;
                        var road = _surfaces.FirstOrDefault(p => SupportedBy(p) && TopAt(p, _body.position.x) <= Top(tread) + .13f);
                        if (road == null || Top(tread) - TopAt(road, _body.position.x) > _jumpHeight) continue;
                        testedForks.Add(o.Id);
                        Vector2 departure = _body.position;
                        float before = _distance;
                        string objective = _objective;
                        _observePosition = null;
                        bool reachedEncounter = false;
                        try
                        {
                            Go(o.Id);
                            reachedEncounter = true;
                        }
                        catch (AssertionException e) { unavailableForks.Add(o.Id + " approach: " + e.Message); }
                        _objective = "return from " + o.Id;
                        bool returned = ReturnToRoad(departure, tread);
                        if (!returned) unavailableForks.Add(Context("could not rejoin the supported road at " + departure + " from " + _body.position));
                        // Charge the physical displacement between departure and rejoin to the required road leg.
                        sideDistance += Mathf.Max(0f, _distance - before - Vector2.Distance(departure, _body.position));
                        if (reachedEncounter && returned)
                        {
                            forks.Add(o.Id);
                            Credit(o.Id);
                        }
                        _objective = objective;
                        _observePosition = SamplePosition;
                    }
                }
                _observePosition = SamplePosition;
                try { Go(target.Id); } finally { _observePosition = null; }
                Credit(target.Id);
                visited.Add(target.Id);
                if (!finale) return;
                reachedPassage = true;
                storyDistance = _distance - startDistance - sideDistance;
                // The chapter is clear and all local jobs remain unaccepted. Each legal treasure and giver is a separate detour from the passage.
                const string medicineCamp = "adv-venomfen-marsh-act-clinic-samples-trial-b-camp";
                var destinations = map.Nodes.Where(n => n.Trigger == NodeTrigger.Treasure || n.Legendary || n.Id == medicineCamp ||
                    LocalAdventure.Jobs(chapter.Index).Any(job => job.GiverNode == n.Id));
                foreach (var n in destinations.Where(n => session.IsNodeVisible(map,n) && session.IsUnlocked(map,n) && session.HasNodeEvent(map,n)))
                {
                    Go(n.Id); Go(target.Id); detours.Add(n.Id);
                }
                var jobGivers = LocalAdventure.Jobs(chapter.Index).Select(job => job.GiverNode);
                Assert.That(detours, Is.SupersetOf(jobGivers), "Every authored optional resident can be reached and the player can return to the passage.");
                if (map.Id == "venomfen-marsh") Assert.That(detours, Does.Contain(medicineCamp), "The Medicine Landing Camp is a reachable rest stop.");
                optionalDistance = _distance - startDistance - storyDistance;
            }

            // PlayMode players do not reference the Editor assembly. This Editor-only physical fixture reuses its normal session walk.
            var harness = Type.GetType("Aevareth.Editor.GuidedCampaignWalk, Aevareth.Editor", true);
            var walk = harness.GetMethods().Single(m => m.Name == "Play" && m.GetParameters().Length == 3);
            Action<WorldSession,MapDefinition,MapNodeDefinition,string> observe = Observe;
            try { walk.Invoke(null,new object[] {"route-a",null,observe}); }
            catch (TargetInvocationException e) when (e.InnerException != null) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
            if (direct)
            {
                Assert.That(reachedPassage, Is.True, map.Id + " direct mandatory clearance");
                TestContext.WriteLine(FormattableString.Invariant($"DIRECT_FIRST_CLEAR_MOTOR {map.Id} distance={_directDistance:F2} destinations={string.Join(",",visited)}"));
                return;
            }
            TestContext.WriteLine(FormattableString.Invariant($"FIRST_CLEAR_MOTOR {map.Id} distance={_directDistance:F2} maxGap={longest:F2} legalStops={counted.Count} detours={detours.Count} detourUnits={optionalDistance:F2} forkVisits={forks.Count} forkUnits={sideDistance:F2} mixedRequiredUnits={storyDistance:F2} forks={string.Join(",",forks.Distinct())} worst={widest} stops={string.Join(",",visited)} destinations={string.Join(",",detours)}"));
            foreach (var span in overBudget) TestContext.WriteLine("OVER_BUDGET " + map.Id + " " + span);
            foreach (var failure in unavailableForks) TestContext.WriteLine("UNREACHED_FORK " + map.Id + " " + failure);
            Assert.That(reachedPassage, Is.True, map.Id);
            Assert.That(unavailableForks, Is.Empty, "A sampled optional fork must physically reach its interaction and rejoin its supported road.");
            Assert.That(_directDistance, Is.LessThanOrEqualTo(180 + 20 * chapter.Index + .05f), "Uninterrupted first-clear legal walking budget.");
            Assert.That(longest, Is.LessThanOrEqualTo(gapBudget + .05f), widest);
        }

        private void OpenCourse(MapDefinition map, Scene sourceScene, bool restored)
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
            foreach (var prop in _course.GetComponentsInChildren<PlatformerStoryProp>(true))
            {
                prop.PreviewStage(restored ? prop.StageCount - 1 : 0);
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
            _refreshActors = _observePosition = null;
            _course = _ownerObject = null;
        }

        private void ReachSurface(BoxCollider2D target, float targetX, bool exactHeight)
        {
            int budget = 800 + Mathf.CeilToInt(Mathf.Abs(targetX - _body.position.x) / (_motor.MoveSpeed * Tick) * 3f);
            float targetTop = TopAt(target, targetX);
            float? escapeX = null;
            for (int tick = 0; tick < budget; tick++)
            {
                float feet = _shape.bounds.min.y;
                if (_motor.Grounded && Mathf.Abs(_body.position.x - targetX) < .1f &&
                    (Mathf.Abs(feet - targetTop) < .13f || !exactHeight && feet >= targetTop - .13f))
                { _motor.ClearInput(); return; }
                float aim = targetX;
                if (escapeX.HasValue)
                {
                    if (_motor.Grounded && feet <= targetTop + .13f) escapeX = null;
                    else aim = escapeX.Value;
                }
                if (!escapeX.HasValue && exactHeight && _motor.Grounded && feet > targetTop + .15f)
                {
                    var current = _surfaces.Where(SupportedBy).OrderBy(surface => Mathf.Abs(feet - TopAt(surface, _body.position.x))).FirstOrDefault();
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
                                if (ledge.usedByEffector && Top(ledge) > targetTop + .13f &&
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
                    float rise = targetTop - feet;
                    float gap = Mathf.Max(0f, Mathf.Abs(targetX - _body.position.x) - target.bounds.extents.x + _shape.bounds.extents.x);
                    if (rise > .13f && rise < _jumpHeight - .03f && gap < 1.35f) Jump();
                    else JumpOverBlocker(aim);
                }
                Step();
            }
            Assert.Fail(Context("could not walk/jump to " + target.transform.parent.name + "/" + target.name +
                " at " + targetX + ", top " + targetTop + "; player " + _body.position + ", feet " + _shape.bounds.min.y +
                ", grounded " + _motor.Grounded + ", supports " + string.Join(", ", _surfaces.Where(SupportedBy)
                    .Select(surface => surface.transform.parent.name + "/" + surface.name))));
        }

        // A one-way staircase can cover the departure x across several elevations. Walk off the nearest
        // exposed edge onto the actual main road before retracing the approach to the same fork mouth.
        private bool ReturnToRoad(Vector2 departure, BoxCollider2D tread)
        {
            bool IsRoad(BoxCollider2D s)
            {
                string parent = s.transform.parent?.name ?? "";
                return !parent.StartsWith("Discovery - ", StringComparison.Ordinal) &&
                       !parent.StartsWith("Hidden Refuge - ", StringComparison.Ordinal);
            }
            float departureFeet = departure.y + _footOffset;
            float half = _shape.bounds.extents.x;
            bool IsOpenRoad(float x)
            {
                var support = _surfaces.Where(s => IsRoad(s) && s.bounds.min.x + half <= x && s.bounds.max.x - half >= x &&
                        Mathf.Abs(TopAt(s, x) - departureFeet) <= _jumpHeight)
                    .OrderByDescending(s => TopAt(s, x)).FirstOrDefault();
                if (support == null) return false;
                float y = TopAt(support, x);
                return !_surfaces.Any(s => s != support && s.bounds.min.x < x + half + .06f &&
                    s.bounds.max.x > x - half - .06f && TopAt(s, x) > y + .1f);
            }
            bool Walk(float x, bool requireMainRoad)
            {
                var acceptable = _surfaces.Where(s => !requireMainRoad || IsRoad(s)).ToArray();
                int budget = 500 + Mathf.CeilToInt(Mathf.Abs(x - _body.position.x) / (_motor.MoveSpeed * Tick) * 3f);
                for (int step = 0; step < budget; step++)
                {
                    if (Mathf.Abs(_body.position.x - x) <= half && _motor.Grounded && acceptable.Any(SupportedBy) &&
                        (requireMainRoad || _shape.bounds.min.y <= Mathf.Max(departureFeet, Top(tread)) + .18f &&
                            _shape.bounds.min.y >= departureFeet - _jumpHeight))
                    { _motor.ClearInput(); return true; }
                    Steer(x);
                    if (_motor.Grounded && Mathf.Abs(_body.position.x - x) > half) JumpOverBlocker(x, allowOneWay: true);
                    Step();
                }
                return false;
            }
            float side = Mathf.Sign(departure.x - _body.position.x);
            float? first = null, opposite = null;
            for (int i = 1; i <= 36 && (!first.HasValue || !opposite.HasValue); i++)
            {
                float a = departure.x + side * i * .45f, b = departure.x - side * i * .45f;
                if (!first.HasValue && IsOpenRoad(a)) first = a;
                if (!opposite.HasValue && IsOpenRoad(b)) opposite = b;
            }
            if (first.HasValue && Walk(first.Value, true) && Walk(departure.x, false)) return true;
            if (opposite.HasValue && Walk(opposite.Value, true) && Walk(departure.x, false)) return true;
            return false;
        }

        private void ReachTrigger(PlatformerStoryPoint point, BoxCollider2D checkpointFloor)
        {
            var target = point.GetComponent<Collider2D>();
            bool needsTap = point.RequiresTap;
            bool usedStair = false;
            int stalledTicks = 0;
            float lastX = _body.position.x;
            float tapRange = needsTap ? Read<float>(point, "_interactionDistance") : 0;
            int budget = 600 + Mathf.CeilToInt(Mathf.Abs(point.GuidePosition.x - _body.position.x) / (_motor.MoveSpeed * Tick) * 3f);
            for (int tick = 0; tick < budget; tick++)
            {
                // Nearest-resident selection can enable a remote socket while the player is approaching.
                // Its collider has no bounds until then. Aim at the authored guide and keep driving the real cast.
                bool active = point.isActiveAndEnabled && target.isActiveAndEnabled;
                float aim = active ? target.bounds.center.x : point.GuidePosition.x;
                if (active && _motor.Grounded && target.Distance(_shape).isOverlapped &&
                    (!needsTap || Vector2.Distance(_body.position, point.GuidePosition) <= tapRange) &&
                    _surfaces.Any(SupportedBy)) { _motor.ClearInput(); return; }
                if (active && _motor.Grounded && _shape.bounds.min.y >= target.bounds.max.y &&
                    Mathf.Abs(_body.position.x - target.bounds.center.x) < .5f)
                {
                    // A restored boardwalk may now be the true walkable surface over a ground-level task.
                    // Land on the highest supporting surface within the trigger's actual reach.
                    float x = target.bounds.center.x;
                    var approach = _surfaces.Where(s => x >= s.bounds.min.x && x <= s.bounds.max.x &&
                        TopAt(s,x) < target.bounds.max.y - .02f && TopAt(s,x) + _shape.bounds.size.y > target.bounds.min.y + .02f &&
                        (!needsTap || Vector2.Distance(new Vector2(x, TopAt(s,x) - _footOffset), point.GuidePosition) <= tapRange))
                        .OrderByDescending(s => TopAt(s,x)).FirstOrDefault();
                    ReachSurface(approach ?? checkpointFloor, x, true);
                }
                if (Mathf.Abs(_body.position.x - lastX) < .006f) stalledTicks++;
                else stalledTicks = 0;
                lastX = _body.position.x;
                if (!usedStair && _motor.Grounded && stalledTicks >= 10 && Mathf.Abs(aim - lastX) > 1f)
                {
                    float feet = _shape.bounds.min.y;
                    var tread = _surfaces.Where(s => s.usedByEffector && Top(s) > feet + .13f && Top(s) < feet + _jumpHeight &&
                        Mathf.Abs(s.bounds.center.x - lastX) <= s.bounds.extents.x + 1f).OrderBy(Top).FirstOrDefault();
                    if (tread != null)
                    {
                        usedStair = true;
                        ReachSurface(tread, tread.bounds.center.x, true);
                    }
                }
                Steer(aim);
                if (_motor.Grounded)
                {
                    if (active && Mathf.Abs(aim - _body.position.x) < .35f && target.bounds.min.y > _shape.bounds.max.y - .03f) Jump();
                    else JumpOverBlocker(aim, allowOneWay: true);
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
            // A tilted boardwalk's bounding box includes its high end. Compare the actual entering lip to the jump.
            float EntryHeight(BoxCollider2D surface) => TopAt(surface, direction > 0f ? surface.bounds.min.x : surface.bounds.max.x);
            var blocker = _surfaces.Where(surface => (!surface.usedByEffector || allowOneWay && (stalled || Mathf.Abs(surface.transform.rotation.z) > .001f)) &&
                    EntryHeight(surface) > feet + .12f &&
                    surface.bounds.min.y < _shape.bounds.max.y - .1f &&
                    (direction > 0 ? surface.bounds.min.x >= edge - .08f && surface.bounds.min.x < edge + .8f :
                        surface.bounds.max.x <= edge + .08f && surface.bounds.max.x > edge - .8f))
                .OrderBy(surface => Mathf.Abs(surface.bounds.center.x - _body.position.x)).FirstOrDefault();
            if (blocker != null && EntryHeight(blocker) - feet < _jumpHeight - .03f) Jump();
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
            _refreshActors?.Invoke();
            _observePosition?.Invoke();
            Assert.That(_steps, Is.LessThan(200000), Context("route exceeded the physical traversal budget"));
        }

        private bool SupportedBy(BoxCollider2D platform) => platform.isActiveAndEnabled &&
            _shape.bounds.max.x > platform.bounds.min.x + .01f && _shape.bounds.min.x < platform.bounds.max.x - .01f &&
            Mathf.Abs(_shape.bounds.min.y - TopAt(platform, _body.position.x)) < .13f &&
            platform.Distance(_shape).distance <= .035f;
        private string Context(string detail) => _world + "/" + _objective + ": " + detail;
        private static float Top(BoxCollider2D collider) => collider.bounds.max.y;
        private static float TopAt(BoxCollider2D collider, float x)
        {
            var transform = collider.transform;
            if (Mathf.Abs(transform.rotation.z) < .0001f) return Top(collider);
            Vector2 half = collider.size * .5f;
            Vector2 a = transform.TransformPoint(collider.offset + new Vector2(-half.x, half.y));
            Vector2 b = transform.TransformPoint(collider.offset + half);
            return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, x));
        }
        private static T Read<T>(object owner, string field) =>
            (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
    }
}
#endif
