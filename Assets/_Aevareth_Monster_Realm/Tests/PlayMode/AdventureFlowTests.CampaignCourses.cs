using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator ColdVerdantAtlasRestoresSceneOnlyHabitat() =>
            CheckColdVerdantCheckpoint("gameplay-wild-006", false);

        [UnityTest, Timeout(300000)]
        public IEnumerator ColdVerdantHomeRestoresSceneOnlyTreasure() =>
            CheckColdVerdantCheckpoint("gameplay-chest-002", true);

        [UnityTest, Timeout(300000)]
        public IEnumerator ColdVerdantAtlasRestoresSceneOnlyTrainer() =>
            CheckColdVerdantCheckpoint("gameplay-trainer-001", false);

        private IEnumerator CheckColdVerdantCheckpoint(string node, bool fromHome)
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            const string world = "verdant-reach";
            WriteVerdantCheckpoint(node);
            int coins = new WorldSession(WorldPath).Progress.Coins;
            if (fromHome)
            {
                yield return LoadScene(HomePath);
                yield return Click(FindButton("ExploreButton"));
                yield return WaitForScene(MapPath);
            }
            else
            {
                yield return LoadScene(MapPath);
                yield return EnterWorld(world);
            }
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "Cold continuation must load the saved scene checkpoint.", 30);
            var course = ActiveCampaignCourse();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => motor.Grounded, "The restored checkpoint must support the player.");
            var body = CampaignPlayerBody(motor);
            var checkpoint = CampaignCheckpoint(course, world, node);
            Assert.That(Vector2.Distance(body.position, checkpoint), Is.LessThan(.2f));
            var persisted = new WorldSession(WorldPath).Progress;
            Assert.That(persisted.CurrentMapId, Is.EqualTo(world));
            Assert.That(persisted.GetCurrentNodeId(world), Is.EqualTo(node));
            Assert.That(persisted.Coins, Is.EqualTo(coins));
            Assert.That(persisted.HasGameplayObjective(world, "trail-guide"), Is.False);
            string save = File.ReadAllText(WorldPath);
            body.position = new Vector2(checkpoint.x + 3f, checkpoint.y - 25f);
            body.linearVelocity = Vector2.down * 8f;
            yield return WaitFor(() => motor.Grounded && Vector2.Distance(body.position, checkpoint) < .2f,
                "The saved course must return the player to the same grounded checkpoint after a fall.");
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(save));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ColdVerdantAtlasPreservesUnknownCheckpoint()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            const string world = "verdant-reach", future = "future-unauthored-checkpoint";
            WriteVerdantCheckpoint(future);
            yield return LoadScene(MapPath);
            var screen = CurrentMapScreen();
            string saved = File.ReadAllText(WorldPath);
            Assert.That(screen.CanEnterPlatformerWorld(screen.CurrentMap), Is.False);
            Assert.That(screen.SelectWorld(world), Is.False);
            yield return null;
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(screen.IsPlatformerOpen, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            var persisted = new WorldSession(WorldPath).Progress;
            Assert.That(persisted.CurrentMapId, Is.EqualTo(world));
            Assert.That(persisted.GetCurrentNodeId(world), Is.EqualTo(future));
        }

        private static void WriteVerdantCheckpoint(string node)
        {
            // A previously visited location exercises disk restoration independently of its original unlocking quest.
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[" +
                "{\"mapId\":\"verdant-reach\",\"nodeId\":\"" + node + "\",\"facing\":0}],\"completedNodes\":[" +
                "\"verdant-reach/arrival\",\"verdant-reach/" + node + "\"]}");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WarmedSavedCourseActorTrackingReusesBoundRendererArrays()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            const string guide = "gameplay-guide-001";
            WriteVerdantCheckpoint(guide);
            yield return OpenMap();
            var course = ActiveCampaignCourse();
            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var actors = (PlatformerStoryPresentation.Actor[])typeof(PlatformerStoryPresentation).GetField("_actors", flags).GetValue(presenter);
            var player = course.GetComponentInChildren<PlatformerMotor>().transform;
            var start = player.position;
            var update = (System.Action)typeof(PlatformerStoryPresentation).GetMethod("Refresh", flags).CreateDelegate(typeof(System.Action), presenter);
            update();
            var actor = actors.Single(a => a.LocationId == guide);
            Assert.That(presenter.TryGetVisibleBounds(actor.WorldId, actor.LocationId, out _), Is.True);
            var cache = (Dictionary<GameObject, (SpriteRenderer[] Sprites, Renderer[] Labels)>)
                typeof(PlatformerStoryPresentation).GetField("_renderers", flags).GetValue(presenter);
            var originalParts = cache[actor.Visual];
            long calibrationStart = System.GC.GetAllocatedBytesForCurrentThread();
            System.GC.KeepAlive(new byte[1024]);
            bool byteCounterWorks = System.GC.GetAllocatedBytesForCurrentThread() > calibrationStart;
            const int samples = 128;
            bool alwaysVisible = true;
            int controlRenderers = 0;
            var arrays = new HashSet<Renderer[]>();
            long Sample(bool walking, bool uncached)
            {
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < samples; i++)
                {
                    if (walking) player.position = start + Vector3.right * ((i & 1) * .3f);
                    update();
                    alwaysVisible &= presenter.TryGetVisibleBounds(actor.WorldId, actor.LocationId, out _);
                    if (uncached)
                    {
                        var sprites = actor.Visual.GetComponentsInChildren<SpriteRenderer>();
                        var parts = actor.Visual.GetComponentsInChildren<Renderer>();
                        controlRenderers += sprites.Length + parts.Length;
                        arrays.Add(sprites);
                        arrays.Add(parts);
                    }
                }
                return System.GC.GetAllocatedBytesForCurrentThread() - before;
            }
            try
            {
                Sample(true, true);
                arrays.Clear();
                long stationary = Sample(false, false);
                long walking = Sample(true, false);
                long uncached = Sample(true, true);
                TestContext.WriteLine($"COURSE_ACTOR_ALLOCATION world={actor.WorldId} actor={actor.LocationId} actors={actors.Length} samples={samples} byteCounterSensitive={byteCounterWorks} stationaryBytes={stationary} walkingBytes={walking} repeatedRendererQueryBytes={uncached} distinctControlArrays={arrays.Count}");
                Assert.That(alwaysVisible, Is.True);
                Assert.That(controlRenderers, Is.GreaterThan(0));
                Assert.That(arrays.Count, Is.EqualTo(samples * 2), "Both uncached hierarchy queries return new arrays every time.");
                Assert.That(cache[actor.Visual].Sprites, Is.SameAs(originalParts.Sprites));
                Assert.That(cache[actor.Visual].Labels, Is.SameAs(originalParts.Labels));
                if (byteCounterWorks)
                {
                    Assert.That(stationary, Is.Zero);
                    Assert.That(walking, Is.Zero);
                }
            }
            finally { player.position = start; }
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator AllTenAtlasWorldsLoadIndependentCoursesAndResumeTheirSavedCheckpoints()
        {
            ValidationSession.RequireSafeStorage();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            // Previously visited legacy locations isolate navigation from modern campaign unlock tests.
            string positions = string.Join(",", RealmAdventureContent.WorldIds.Select(id =>
                "{\"mapId\":\"" + id + "\",\"nodeId\":\"arrival\",\"facing\":0}"));
            string completedArrivals = string.Join(",", RealmAdventureContent.WorldIds.Select(id => "\"" + id + "/arrival\""));
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[" + positions + "],\"completedNodes\":[" + completedArrivals + "]}");
            yield return LoadScene(MapPath);
            var session = AppRoot.Instance.World;
            Assert.That(PostgameRules.IsLegacy(session.Progress), Is.True);
            var courses = new HashSet<PlatformerAdventureView>();
            Vector2 lastCheckpoint = default;
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                var map = WorldMaps().Single(candidate => candidate.Id == worldId);
                yield return EnterWorld(worldId);
                var course = ActiveCampaignCourse();
                Assert.That(courses.Add(course), Is.True, "Each world loads its own authored course root: " + worldId);
                AssertCampaignCourseBindings(course, map);
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                var body = CampaignPlayerBody(motor);
                Vector2 checkpoint = CampaignCheckpoint(course, worldId, "arrival");
                var screen = CurrentMapScreen();
                try
                {
                    yield return WaitFor(() => motor.Grounded && screen.CanProcessPlatformerStory,
                        "The " + worldId + " checkpoint must settle and accept course input.");
                }
                finally
                {
                    var dialogue = screen.GetComponentsInChildren<StoryDialogueView>(true).FirstOrDefault(view => view.IsOpen);
                    TestContext.WriteLine("CAMPAIGN_CHECKPOINT world=" + worldId + "; body=" + body.position + "; checkpoint=" + checkpoint +
                        "; velocity=" + body.linearVelocity + "; grounded=" + motor.Grounded + "; process=" + screen.CanProcessPlatformerStory +
                        "; modal=" + screen.IsModalOpen + "; loading=" + screen.IsLoading + "; travelling=" + screen.IsTravelling +
                        "; scale=" + Time.timeScale + "; dialogue=" + (dialogue != null ? dialogue.CurrentText : "closed"));
                }
                Assert.That(Vector2.Distance(body.position, checkpoint), Is.LessThan(.2f), worldId + " restores its own physical checkpoint.");
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
                float before = body.position.x;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.RightArrow));yield return null;
                for (int frame = 0; frame < 6; frame++) yield return new WaitForFixedUpdate();
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null;
                yield return new WaitForFixedUpdate();
                Assert.That(body.position.x, Is.GreaterThan(before + .1f), worldId + " uses the live platformer motor and keyboard input.");
                Vector3 visible = course.CourseCamera.WorldToViewportPoint(body.GetComponent<Collider2D>().bounds.center);
                Assert.That(visible.x, Is.InRange(0f, 1f));Assert.That(visible.y, Is.InRange(0f, 1f));
                Assert.That(session.Progress.GetCurrentNodeId(worldId), Is.EqualTo("arrival"));
                yield return ChooseCampaignDestination(course, "Adventure");
                Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.True);
                Assert.That(course.gameObject.activeInHierarchy, Is.False);
                Assert.That(CurrentMapScreen().GetComponent<Canvas>().worldCamera, Is.Not.SameAs(course.CourseCamera));
                yield return EnterWorld(worldId);
                Assert.That(ActiveCampaignCourse(), Is.SameAs(course), "Atlas re-entry reuses the correct cached course.");
                yield return WaitFor(() => motor.Grounded, worldId + " must settle after Atlas re-entry.");
                Assert.That(Vector2.Distance(body.position, checkpoint), Is.LessThan(.2f), "Atlas re-entry restores the saved checkpoint.");
                AssertCampaignCourseBindings(course, map);
                lastCheckpoint = checkpoint;
                yield return ChooseCampaignDestination(course, worldId == RealmAdventureContent.WorldIds.Last() ? "Home" : "Adventure");
            }
            Assert.That(courses.Count, Is.EqualTo(10));
            string lastWorld = RealmAdventureContent.WorldIds.Last();
            yield return WaitForScene(HomePath);
            Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(lastWorld));
            yield return Click(FindButton("ExploreButton"));yield return WaitForScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen && CurrentMapScreen().CurrentMap.Id == lastWorld,
                "Home continuation must reopen the saved world's authored course.");
            var resumed = ActiveCampaignCourse();
            AssertCampaignCourseBindings(resumed, CurrentMapScreen().CurrentMap);
            var resumedMotor = resumed.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => resumedMotor.Grounded, "The Home continuation checkpoint must settle.");
            Assert.That(Vector2.Distance(CampaignPlayerBody(resumedMotor).position, lastCheckpoint), Is.LessThan(.2f));
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(lastWorld), Is.EqualTo("arrival"));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TideglassLateWildVictoryReturnsToLiveCoursePositionWithCoveredScenery()
        {
            ValidationSession.RequireSafeStorage();
            const string worldId = "tideglass-coast", wildId = "gameplay-wild-009";
            var earlier = RealmAdventureCatalog.Load().Worlds.TakeWhile(world => world.Id != worldId);
            string completions = string.Join(",", earlier.Select(world => "\"" + world.Id + "/" + world.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"currentMapId\":\"" + worldId + "\",\"completedNodes\":[" + completions +
                "],\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"" + wildId + "\"}]," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(40) + "}]}");
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            Assert.That(map.Id, Is.EqualTo(worldId));
            var wild = map.Nodes.Single(node => node.Id == wildId);
            var course = ActiveCampaignCourse();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(candidate => candidate.Matches(map.Id, wild.Id));
            Assert.That(point.transform.position.x, Is.GreaterThan(50f), "The fixture must exercise scenery far east of its authored spawn.");
            AssertCampaignSceneryCoversViewport(course);
            yield return ReachCourseLocation(wild);
            float expectedX = CampaignPlayerBody(course.GetComponentInChildren<PlatformerMotor>()).position.x;
            Assert.That(Mathf.Abs(expectedX - CampaignCheckpoint(course, map.Id, wild.Id).x), Is.GreaterThan(.3f),
                "Battle return must distinguish the live encounter position from its authored checkpoint.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null);
            yield return FinishStorySection();yield return WaitForScene(BattlePath);
            yield return WinCurrentBattle();yield return FinishResultProgression();
            yield return ReturnFromBattle();yield return WaitForScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "Victory must reopen the saved Tideglass course.");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MapPath), "Returning inside the wild trigger must not reopen battle.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            var returned = ActiveCampaignCourse();
            AssertCampaignCourseBindings(returned, CurrentMapScreen().CurrentMap);
            Assert.That(CampaignPlayerBody(returned.GetComponentInChildren<PlatformerMotor>()).position.x, Is.EqualTo(expectedX).Within(.1f),
                "Victory returns to the live battle-entry position, not the checkpoint or course spawn.");
            AssertCampaignSceneryCoversViewport(returned);
            var saved = new WorldSession(WorldPath);
            Assert.That(saved.Progress.CurrentMapId, Is.EqualTo(map.Id));
            Assert.That(saved.GetCurrentNode(map).Id, Is.EqualTo(wild.Id));
            yield return UiAuditRecorder.Capture("tideglass-late-wild-victory-return");
        }

        private static void AssertCampaignSceneryCoversViewport(PlatformerAdventureView course)
        {
            var camera = course.CourseCamera;
            var parallax = course.GetComponent<PlatformerParallax>();
            Assert.That(parallax, Is.Not.Null, "The returned course retains its authored parallax owner.");
            var layers = (PlatformerParallax.Layer[])typeof(PlatformerParallax)
                .GetField("_layers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(parallax);
            var depths = layers.GroupBy(layer => layer.Factor.x).ToArray();
            Assert.That(depths.Length, Is.EqualTo(3), "Battle return retains three independent scenery depths.");
            float farFactor = depths.Max(depth => depth.Key);
            foreach (var group in depths)
            {
                var tiles = group.Select(layer => layer.Transform.GetComponent<SpriteRenderer>())
                    .OrderBy(renderer => renderer.bounds.min.x).ToArray();
                Assert.That(tiles.Length, Is.GreaterThanOrEqualTo(3));
                foreach (var tile in tiles)
                {
                    Assert.That(tile.sprite, Is.Not.Null);
                    Assert.That(tile.enabled && tile.gameObject.activeInHierarchy, Is.True);
                    Assert.That(tile.transform.IsChildOf(course.transform), Is.True, "The active world owns its scenery tiles.");
                }
                float depth = tiles[0].transform.position.z - camera.transform.position.z;
                Vector3 lower = camera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
                Vector3 upper = camera.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
                Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(lower.x + .02f), "Scenery covers the viewport's west edge at depth " + group.Key);
                Assert.That(tiles.Last().bounds.max.x, Is.GreaterThanOrEqualTo(upper.x - .02f), "Scenery covers the viewport's east edge at depth " + group.Key);
                for (int i = 1; i < tiles.Length; i++)
                    Assert.That(tiles[i].bounds.min.x, Is.LessThanOrEqualTo(tiles[i - 1].bounds.max.x + .02f), "Repeated scenery has no horizontal gap.");
                if (group.Key == farFactor)
                {
                    Assert.That(tiles[0].bounds.min.y, Is.LessThanOrEqualTo(lower.y + .02f), "Far scenery covers the viewport's lower edge.");
                    Assert.That(tiles[0].bounds.max.y, Is.GreaterThanOrEqualTo(upper.y - .02f), "Far scenery covers the viewport's upper edge.");
                }
                else
                {
                    float visibleHeight = Mathf.Min(tiles[0].bounds.max.y, camera.transform.position.y) -
                        Mathf.Max(tiles[0].bounds.min.y, lower.y);
                    Assert.That(visibleHeight, Is.GreaterThan(.1f), "Lower scenery remains visible after battle return at depth " + group.Key);
                }
            }
        }

        private static PlatformerAdventureView ActiveCampaignCourse() =>
            Resources.FindObjectsOfTypeAll<PlatformerAdventureView>().Single(course =>
                course.gameObject.scene == SceneManager.GetActiveScene() && course.gameObject.activeInHierarchy);

        private static void AssertCampaignCourseBindings(PlatformerAdventureView course, MapDefinition map)
        {
            var screen = CurrentMapScreen();
            Assert.That(screen.IsPlatformerOpen, Is.True);
            Assert.That(screen.CurrentMap.Id, Is.EqualTo(map.Id));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.EqualTo(map.Id));
            Assert.That(course.CourseCamera.isActiveAndEnabled, Is.True);
            Assert.That(course.CourseCamera.transform.IsChildOf(course.transform), Is.True);
            Assert.That(screen.GetComponent<Canvas>().worldCamera, Is.SameAs(course.CourseCamera));
            Assert.That(course.GetComponentsInChildren<PlatformerMotor>().Length, Is.EqualTo(1));
            Assert.That(course.GetComponentsInChildren<PlatformerTouchControls>().Single().isActiveAndEnabled, Is.True);
            Assert.That(course.GetComponent<PlatformerRespawn>(), Is.Not.Null);
            Assert.That(course.GetComponentsInChildren<PlatformerStoryPoint>(true).Length, Is.GreaterThan(1));
            var required = map.Nodes.Where(node => node != null && !node.IsRetired && (node.Id == "arrival" ||
                node.Id == map.GuardianChallengeNodeId || node.PostgameGameplay || node.EndlessGameplay ||
                node.Trigger == NodeTrigger.Portal && !string.IsNullOrEmpty(node.TargetWorldId)));
            foreach (var node in required)
                Assert.That(course.SupportsLocation(map.Id, node.Id), Is.True, map.Id + "/" + node.Id);
            var hud = course.GetComponentsInChildren<Canvas>().Single(canvas => canvas.name == "Platformer HUD");
            Assert.That(hud.isActiveAndEnabled, Is.True);
            if (hud.renderMode != RenderMode.ScreenSpaceOverlay) Assert.That(hud.worldCamera, Is.SameAs(course.CourseCamera));
            Assert.That(hud.GetComponentsInChildren<Text>().Any(text => text.text == map.DisplayName), Is.True,
                "The active HUD names the world bound to this course.");
        }

        private static Rigidbody2D CampaignPlayerBody(PlatformerMotor motor) =>
            (Rigidbody2D)typeof(PlatformerMotor).GetField("_body", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(motor)
                ?? motor.GetComponent<Rigidbody2D>();

        private static Vector2 CampaignCheckpoint(PlatformerAdventureView course, string worldId, string nodeId)
        {
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(candidate => candidate.Matches(worldId, nodeId));
            var checkpoint = (Transform)typeof(PlatformerStoryPoint).GetField("_checkpoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(point);
            Assert.That(checkpoint.IsChildOf(course.transform), Is.True, "The checkpoint must belong to this world's course.");
            return checkpoint.position;
        }

        private IEnumerator ChooseCampaignDestination(PlatformerAdventureView course, string destination)
        {
            var buttons = course.GetComponentsInChildren<Button>(true);
            yield return Click(buttons.Single(button => button.name == "Pause Button"));
            var action = buttons.Single(button => button.name == destination);
            yield return WaitForRaycastDepth(action);
            yield return Click(action);
            if (destination == "Adventure") yield return WaitFor(() => CurrentMapScreen().IsWorldSelectionOpen,
                "The course pause action must return to the Atlas.");
        }
    }
}
