using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(1200000)]
        public IEnumerator VerdantStoryWithATrainedCompanionReachesItsGuardianAndUnlocksTideglass()
        {
            System.IO.File.WriteAllText(WorldPath, "{\"version\":13,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(40) + "}]}");
            yield return OpenMap();
            var catalog = RealmAdventureCatalog.Load();
            var chapter = catalog.Chapters.Single(c => c.MapId == "verdant-reach");
            var world = AppRoot.Instance.World;
            var tideglass = WorldMaps().Single(m => m.Id == "tideglass-coast");
            Assert.That(world.Progress.HasStoryFlag(AdventureFlags.Initialized), Is.True);
            Assert.That(world.IsWorldUnlocked(tideglass), Is.False);

            yield return VisitVerdantStop("keeper", false);
            foreach (string id in chapter.MainActivityIds)
            {
                if (id == "verdant-reach-main-3")
                {
                    yield return VisitVerdantStop("path-brook", false);
                    yield return VisitVerdantStop("trail-wild-meadow-path-brook-1", false);
                    yield return VisitVerdantStop("wild-meadow", true);
                }
                if (id == "verdant-reach-main-4")
                {
                    yield return VisitVerdantStop("path-bridge", false);
                    yield return VisitVerdantStop("trail-path-bridge-wild-canopy-1", false);
                    yield return VisitVerdantStop("wild-canopy", true);
                }
                if (id == "verdant-reach-main-5")
                {
                    yield return VisitVerdantStop("lorekeeper", false);
                    yield return VisitVerdantStop("trail-wild-ruins-lorekeeper-1", false);
                    yield return VisitVerdantStop("wild-ruins", true);
                }
                var activity = catalog.FindActivity(id);
                yield return VisitVerdantStop(activity.NodeId, false);
                Assert.That(world.IsAdventureComplete(id), Is.True, id);
                Assert.That(world.IsWorldUnlocked(tideglass), Is.False, id);
                if (id == "verdant-reach-main-2")
                {
                    string choice = world.Progress.HasStoryFlag("adventure-choice-verdant-reach-main-2-route-a") ? "route-a" : "route-b";
                    yield return VisitVerdantStop("adv-" + choice, false);
                }
                string trial = id.EndsWith("-mechanism") ? "a" : id.EndsWith("-balance") ? "b" : null;
                if (trial != null)
                {
                    string section = id.Contains("-ranger-network-") ? "ranger-network" : id.Contains("-willow-refuge-") ? "willow-refuge" : "hollow-witness";
                    string trialId = "adv-verdant-reach-act-" + section + "-trial-" + trial;
                    yield return VisitVerdantStop(trialId + "-camp", false);
                    yield return VisitVerdantStop(trialId, true);
                }
            }
            yield return VisitVerdantStop("path-rise", false);
            yield return VisitVerdantStop("trail-sentinel-path-rise-1", false);
            yield return VisitVerdantStop("sentinel", true);
            yield return VisitVerdantStop("shrine", false);
            yield return VisitVerdantStop("trail-shrine-guardian-1", false);
            yield return VisitVerdantStop("guardian", true);
            Assert.That(world.IsWorldUnlocked(tideglass), Is.True);
            Assert.That(new WorldSession(WorldPath).IsWorldUnlocked(tideglass), Is.True);
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo("verdant-reach"));
            Assert.That(new WorldSession(WorldPath).PendingWorldUnlock(WorldMaps()), Is.Null,
                "The acknowledged reveal must not replay after reloading.");
            CurrentMapScreen().ShowWorldMap();
            yield return EnterWorld(tideglass.Id);
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo(tideglass.Id));
            Assert.That(world.IsWorldCompleted(tideglass), Is.False);
            Assert.That(world.IsWorldUnlocked(WorldMaps().Single(m => m.Id == "emberfall-peaks")), Is.False);
        }

        private IEnumerator VisitVerdantStop(string id, bool battle)
        {
            var map = CurrentMapScreen().CurrentMap;
            var node = map.Nodes.Single(n => n.Id == id);
            yield return ReachCourseLocation(node);
            if (battle)
            {
                if (node.Trigger != NodeTrigger.Wild)
                {
                    yield return FinishTrainerIntroductionIfPresent();
                    yield return FinishStorySection();
                }
                else yield return FinishStorySection();
                yield return WaitForScene(BattlePath);
                yield return WinCurrentBattle();
                yield return FinishResultProgression();
                yield return Click(FindButton("BattleReturnButton"));
                yield return WaitForScene(MapPath);
                yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen || CurrentMapScreen().IsWorldUnlockOpen,
                    "The course must reopen after " + id, 30);
                if (CurrentMapScreen().IsWorldUnlockOpen)
                {
                    yield return Click(FindButton("WorldUnlockSkipButton"));
                    yield return WaitFor(() => !CurrentMapScreen().IsModalOpen, "The reveal must return to Verdant.");
                }
            }
            else
            {
                for (int section = 0; section < 20 && CurrentMapScreen().IsModalOpen; section++)
                    yield return FinishStorySection();
                yield return WaitFor(() => !CurrentMapScreen().IsModalOpen, "The interaction must close at " + id);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CourseJournalAndWorldNavigationPreserveTheSavedLocation()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            string saved = System.IO.File.ReadAllText(WorldPath);
            var course = SceneComponent<PlatformerAdventureView>();
            var canvas = screen.GetComponent<Canvas>();
            Assert.That(screen.IsPlatformerOpen, Is.True);
            Assert.That(canvas.worldCamera, Is.EqualTo(course.CourseCamera));
            int highestScenery = course.GetComponentsInChildren<SpriteRenderer>().Max(renderer => renderer.sortingOrder);
            Assert.That(canvas.sortingOrder, Is.GreaterThan(highestScenery), "Story panels must draw above course scenery.");
            screen.ShowMapDetails();
            yield return null;
            Assert.That(screen.IsModalOpen, Is.True);
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(() => !screen.IsModalOpen, "Closing the journal must return to the course.");
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return Click(CoursePauseButton("Pause Button"));
            yield return Click(CoursePauseButton("Adventure"));
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(course.gameObject.activeInHierarchy, Is.False);
            Assert.That(canvas.worldCamera, Is.Not.EqualTo(course.CourseCamera));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return EnterWorld(map.Id);
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo("arrival"));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator UnsupportedSavedSideLocationStaysOnAtlasWithoutChangingProgress()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            CurrentMapScreen().OpenWorldSelection();
            var traveler = map.Nodes.Single(node => node.Id == "traveler");
            CompleteRequirements(map, traveler, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, traveler);
            AppRoot.Instance.World.RequestExplorationReturn();
            yield return LoadScene(MapPath);
            var screen = CurrentMapScreen();
            string saved = System.IO.File.ReadAllText(WorldPath);
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(screen.IsPlatformerOpen, Is.False);
            Assert.That(screen.CanEnterPlatformerWorld(map), Is.False);
            screen.SelectWorld(map.Id);
            yield return null;
            Assert.That(screen.IsSelectingWorld, Is.False);
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(AppRoot.Instance.World.GetCurrentNode(map).Id, Is.EqualTo(traveler.Id));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator HiddenKodoreiRequiresAMilestoneAndJumpAndReturnsToTheCourse()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var map = screen.CurrentMap;
            var secret = map.Nodes.Single(node => node.Id == "secret-kodorei-canopy");
            var world = AppRoot.Instance.World;
            Assert.That(world.Progress.HasCompleted(map.Id, "wild-ruins"), Is.False);

            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>()
                .Single(candidate => candidate.Matches(map.Id, secret.Id));
            var checkpoint = (Transform)typeof(PlatformerStoryPoint)
                .GetField("_checkpoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(point);
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = motor.GetComponent<Rigidbody2D>();
            body.linearVelocity = Vector2.zero;
            body.transform.position = new Vector3(point.transform.position.x, checkpoint.position.y + .05f, body.transform.position.z);
            body.position = body.transform.position;
            Physics2D.SyncTransforms();
            yield return WaitFor(() => motor.Grounded, "The player must settle on the ground beneath the canopy.");
            for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
            Assert.That(motor.Grounded, Is.True, "The player must remain grounded before jumping.");
            var inputEnabled = typeof(PlatformerMotor).GetField("_inputEnabled", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(inputEnabled, Is.Not.Null);
            var initialDialogue = SceneComponent<StoryDialogueView>();
            float inputDeadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while ((!screen.CanProcessPlatformerStory || !(bool)inputEnabled.GetValue(motor)) &&
                   Time.realtimeSinceStartup < inputDeadline)
            {
                if (initialDialogue.IsOpen)
                {
                    Assert.That(world.Encounter, Is.Null, "The locked canopy cannot start an encounter.");
                    yield return FinishStorySection();
                }
                else yield return null;
            }
            Assert.That(screen.CanProcessPlatformerStory && (bool)inputEnabled.GetValue(motor), Is.True,
                $"The course must accept input: modal={screen.IsModalOpen}, dialogue={initialDialogue.IsOpen}, " +
                $"loading={screen.IsLoading}, travelling={screen.IsTravelling}, motorEnabled={inputEnabled.GetValue(motor)}, " +
                $"current={world.GetCurrentNode(map)?.Id}, encounter={world.Encounter?.Node?.Id}");

            float groundY = body.position.y;
            motor.RequestJump();
            float peakY = groundY;
            for (int i = 0; i < 100; i++)
            {
                yield return new WaitForFixedUpdate();
                peakY = Mathf.Max(peakY, body.position.y);
                Assert.That(world.Encounter, Is.Null, "The hidden trigger must remain unavailable before its milestone.");
                if (i > 2 && motor.Grounded) break;
            }
            Assert.That(peakY, Is.GreaterThan(groundY + .2f), "The locked check must exercise a real jump.");
            Assert.That(motor.Grounded, Is.True, "The player must land before retrying.");

            CompleteRequirements(map, secret, new System.Collections.Generic.HashSet<string>());
            Assert.That(world.Progress.HasCompleted(map.Id, "wild-ruins"), Is.True);
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Assert.That(world.Encounter, Is.Null, "Standing below the canopy must not open an encounter.");
            Assert.That(motor.Grounded, Is.True, "The player must still be grounded before the unlocked jump.");
            Assert.That((bool)inputEnabled.GetValue(motor), Is.True, "The course must still accept player input.");
            motor.RequestJump();
            for (int i = 0; i < 100 && world.Encounter == null; i++) yield return new WaitForFixedUpdate();
            Assert.That(world.Encounter, Is.Not.Null, "A normal jump must reach the unlocked authored trigger.");
            Assert.That(world.Encounter.Enemy.Id, Is.EqualTo("kodorei"));
            Assert.That(world.Encounter.Level, Is.EqualTo(1));
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo(secret.Id));
            float entryX = body.position.x;

            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen, "The course must resume after retreat.");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MapPath));
            Assert.That(world.Encounter, Is.Null, "Returning must not immediately reopen the hidden encounter.");
            Assert.That(world.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(secret.Id));
            var returned = SceneComponent<PlatformerAdventureView>();
            var returnedBody = returned.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            Assert.That(returnedBody.position.x, Is.EqualTo(entryX).Within(.1f));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator LeavingAWildBattleRestoresTheExactCoursePositionWithoutRetriggering()
        {
            yield return OpenMap(legacyRoute: true);
            var map = CurrentMapScreen().CurrentMap;
            var wild = map.Nodes.Single(node => node.Id == "wild-meadow");
            CompleteRequirements(map, wild, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, wild);
            yield return ReloadExploration();
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, wild.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var screen = CurrentMapScreen();
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null,
                "The physical wild encounter must open. Player=" + body.position + "; trigger=" + point.GetComponent<Collider2D>().bounds +
                "; current=" + AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id + "; can process=" + screen.CanProcessPlatformerStory +
                "; modal=" + screen.IsModalOpen + "; error=" + AppRoot.Instance.World.LastError);
            var enemyElement=AppRoot.Instance.World.Encounter.Enemy.Element;
            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton"));
            var overlay=UnityEngine.Object.FindAnyObjectByType<GildedLoadingScreen>();
            Assert.That(overlay,Is.Not.Null);
            var returnIris=overlay.GetComponentInChildren<BattleIrisGraphic>(true);
            Assert.That(returnIris.gameObject.activeInHierarchy,Is.True,
                "Returning from a wild battle must close the same iris before restoring the course.");
            Assert.That((Color)typeof(BattleIrisGraphic).GetField("_elementColor",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(returnIris),
                Is.EqualTo(MapElementGraphic.ElementColor(enemyElement)),"The returning iris keeps the encountered monster's element.");
            yield return WaitForScene(MapPath);
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path, Is.EqualTo(MapPath),
                "Returning inside an encounter trigger must not immediately reopen battle.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            var returned = SceneComponent<PlatformerAdventureView>();
            Assert.That(returned.gameObject.activeInHierarchy, Is.True, "Battle return should resume the selected walking route.");
            Assert.That(AppRoot.Instance.World.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(wild.Id));
            Assert.That(returned.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position.x,
                Is.EqualTo(target.x).Within(.1f), "The iris must reopen at the player's actual saved position.");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator GuardianUnlockRevealReturnsToTheVerdantCourse()
        {
            const int veteranLevel = 40;
            System.IO.File.WriteAllText(WorldPath, "{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(veteranLevel) + "}]}");
            yield return OpenMap(legacyRoute: true);
            var map = CurrentMapScreen().CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            CompleteRequirements(map, guardian, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, guardian);
            yield return ReloadExploration();
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, guardian.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null);
            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            yield return WinCurrentBattle();
            yield return FinishResultProgression();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            var screen = CurrentMapScreen();
            Assert.That(screen.IsWorldUnlockOpen, Is.True);
            yield return Click(FindButton("WorldUnlockSkipButton"));
            yield return WaitFor(() => !screen.IsModalOpen, "The unlock reveal must return control to Verdant.");
            Assert.That(screen.IsWorldSelectionOpen, Is.False);
            Assert.That(SceneComponent<PlatformerAdventureView>().gameObject.activeInHierarchy, Is.True);
            Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, guardian.Id), Is.True);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator LegacyCompletedGuardianRematchUsesAuthoredCourseAndClaimsOnce()
        {
            System.IO.File.WriteAllText(WorldPath, "{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(40) + "}]}");
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var map = screen.CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            var world = AppRoot.Instance.World;
            CompleteFixtureNode(map, guardian, new System.Collections.Generic.HashSet<string>());
            Assert.That(world.Progress.HasCompleted(map.Id, guardian.Id), Is.True);
            Assert.That(world.HasNodeEvent(map, guardian), Is.True);
            MoveFixtureToNode(map, guardian);
            yield return ReloadExploration();
            screen = CurrentMapScreen();
            map = screen.CurrentMap;
            guardian = map.Nodes.Single(node => node.Id == "guardian");
            world = AppRoot.Instance.World;
            Assert.That(screen.TryGetPlatformerActorState(map.Id, guardian.Id, out bool visible, out bool needed), Is.True);
            Assert.That(visible, Is.True, "A legacy completed guardian must offer its unclaimed reward.");
            Assert.That(needed, Is.True);
            yield return ReachCourseLocation(guardian);
            Assert.That(world.Encounter, Is.Not.Null);
            Assert.That(world.Encounter.Enemy.Id, Is.EqualTo("oakwarden"));
            yield return FinishTrainerIntroductionIfPresent();
            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            yield return WinCurrentBattle();
            Assert.That(new WorldSession(WorldPath).Progress.CapturedMonsterIds, Does.Contain("oakwarden"));
            yield return FinishResultProgression();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            screen = CurrentMapScreen();
            Assert.That(screen.TryGetPlatformerActorState(map.Id, guardian.Id, out visible, out needed), Is.True);
            Assert.That(visible, Is.False, "A claimed guardian is no longer an unfinished interaction.");
            Assert.That(needed, Is.False);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator MissingCourseSceneDoesNotCommitAtlasTravel()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            CompleteFixtureNode(map, map.Nodes.Single(node => node.Id == "guardian"), new System.Collections.Generic.HashSet<string>());
            screen.ShowWorldMap();
            var entries = (System.Array)typeof(WorldMapScreen).GetField("_courseScenes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
            object tideglass = entries.GetValue(1);
            var path = tideglass.GetType().GetField("ScenePath");
            string original = (string)path.GetValue(tideglass);
            string saved = System.IO.File.ReadAllText(WorldPath);
            try
            {
                path.SetValue(tideglass, "Assets/missing-tideglass.unity");
                Assert.That(screen.SelectWorld("tideglass-coast"), Is.True);
                yield return WaitFor(() => !screen.IsSelectingWorld, "A missing scene must return control to the Atlas.");
                Assert.That(screen.IsWorldSelectionOpen, Is.True);
                Assert.That(world.Progress.CurrentMapId, Is.EqualTo(map.Id));
                Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            }
            finally { path.SetValue(tideglass, original); }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator UnlockedTideglassIsEnteredManuallyAndCannotCompleteItsPlaceholder()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var verdant = screen.CurrentMap;
            var guardian = verdant.Nodes.Single(node => node.Id == "guardian");
            CompleteFixtureNode(verdant, guardian, new System.Collections.Generic.HashSet<string>());
            screen.RefreshAdventurePresentation();
            yield return null;
            if (screen.IsWorldUnlockOpen) { yield return Click(FindButton("WorldUnlockSkipButton")); yield return null; }
            var maps = WorldMaps();
            var tideglass = maps.Single(map => map.Id == "tideglass-coast");
            var emberfall = maps.Single(map => map.Id == "emberfall-peaks");
            Assert.That(world.IsWorldUnlocked(tideglass), Is.True);
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo(verdant.Id));
            screen.ShowWorldMap();
            yield return EnterWorld(tideglass.Id);
            var placeholder = Resources.FindObjectsOfTypeAll<PlatformerAdventureView>()
                .Single(view => view.gameObject.scene == SceneManager.GetActiveScene() && view.gameObject.activeInHierarchy);
            Assert.That(placeholder.SupportsLocation(tideglass.Id, "arrival"), Is.True);
            Assert.That(placeholder.GetComponentsInChildren<PlatformerStoryPoint>(true), Is.Empty);
            Assert.That(world.IsWorldCompleted(tideglass), Is.False);
            Assert.That(world.IsWorldUnlocked(emberfall), Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(tideglass.Id));
            world.RequestExplorationReturn();
            yield return LoadScene(MapPath);
            screen = CurrentMapScreen();
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap.Id == tideglass.Id,
                "The saved placeholder entry must reopen without changing its checkpoint.");
            Assert.That(Resources.FindObjectsOfTypeAll<PlatformerAdventureView>().Any(view =>
                view.gameObject.scene == SceneManager.GetActiveScene() && view.SupportsLocation(verdant.Id, "arrival")), Is.False,
                "Resuming Tideglass must not require loading Verdant's independent course.");
            Assert.That(AppRoot.Instance.World.IsWorldUnlocked(emberfall), Is.False);
            screen.ShowWorldMap();
            yield return EnterWorld(verdant.Id);
            Assert.That(screen.CurrentMap.Id, Is.EqualTo(verdant.Id));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AReadyPassageDoesNotAutomaticallyTravelToAnotherWorld()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            var passage = map.Nodes.Single(node => node.Id == "world-passage");
            CompleteFixtureNode(map, guardian, new System.Collections.Generic.HashSet<string>());
            Assert.That(world.TryBeginPlatformerTravel(map, passage.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            var destination = ScriptableObject.CreateInstance<MapDefinition>();
            var mapsField = typeof(WorldMapScreen).GetField("_maps", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var originalMaps = (MapDefinition[])mapsField.GetValue(screen);
            string originalTarget = passage.TargetWorldId;
            try
            {
                destination.Id = map.Id;
                destination.Nodes = new[] { map.Nodes.Single(node => node.Id == "arrival"), passage };
                mapsField.SetValue(screen, new[] { destination });
                passage.TargetWorldId = destination.Id;
                Assert.That(screen.CanEnterPlatformerWorld(destination), Is.True);
                typeof(WorldMapScreen).GetMethod("DispatchNode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(screen, new object[] { passage, false });
                Assert.That(screen.IsSelectingWorld, Is.False, "A passage must never begin an automatic world transfer.");
                Assert.That(world.Progress.HasCompleted(map.Id, passage.Id), Is.True, "Reaching the passage must save its story milestone without travelling.");
                yield return null;
                Assert.That(world.Progress.CurrentMapId, Is.EqualTo(map.Id));
                Assert.That(screen.IsPlatformerOpen, Is.True);
            }
            finally
            {
                passage.TargetWorldId = originalTarget;
                mapsField.SetValue(screen, originalMaps);
                Object.Destroy(destination);
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator VerdantPassageWaitsForTheNextWorldToBeReady()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            var passage = map.Nodes.Single(node => node.Id == "world-passage");
            var water = WorldMaps().Single(worldMap => worldMap.Id == passage.TargetWorldId);
            CompleteFixtureNode(map, guardian, new System.Collections.Generic.HashSet<string>());
            Assert.That(world.TryBeginPlatformerTravel(map, passage.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            Assert.That(world.TryUsePortal(map, passage, water), Is.True, world.LastError);
            Assert.That(world.Progress.HasCompleted(map.Id, passage.Id), Is.True);
            world.SelectMap(map);
            Assert.That(world.TryBeginPlatformerTravel(map, guardian.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, passage.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return WaitFor(() => course.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                .Any(text => text.text.Contains("World Map to choose")), "The passage must direct the player to choose a destination on the Atlas.");
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo(map.Id));
            Assert.That(screen.IsSelectingWorld, Is.False);
            Assert.That(course.gameObject.activeInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator UnavailableActivityExplainsWhyTheLocationDidNotOpen()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var node = map.Nodes.First(candidate => !string.IsNullOrEmpty(candidate.AdventureId));
            CompleteFixtureNode(map, map.Nodes.Single(candidate => candidate.Id == "keeper"), new System.Collections.Generic.HashSet<string>());
            CompleteRequirements(map, node, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, node); yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap;
            var host = screen.GetComponent<RealmAdventureHost>();
            Assert.That(host, Is.Not.Null);
            Object.Destroy(host); yield return null;
            yield return ReachCourseLocation(node);
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True, "A failed activity must explain the problem to the player.");
            Assert.That(dialogue.GetComponentsInChildren<TMPro.TMP_Text>().Any(text => text.text.Contains("could not open")), Is.True);
            Assert.That(AppRoot.Instance.World.IsAdventureComplete(node.AdventureId), Is.False);
        }

        [UnityTest]
        public IEnumerator WildEncounterShowsItsFrontSpriteInDialogueBeforeBattle()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;
            wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);
            string guidance=(string)typeof(WorldMapScreen).GetMethod("FirstBattleGuidance",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(screen,null);
            yield return ReachCourseLocation(wild);
            var dialogue=SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen,Is.True);
            var encounter=AppRoot.Instance.World.Encounter;
            var portrait=(Image)typeof(StoryDialogueView).GetField("_portrait",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(dialogue);
            Assert.That(portrait.sprite,Is.SameAs(encounter.Enemy.GetFrontForLevel(encounter.Level)));
            Assert.That(dialogue.CurrentText,Does.Contain(encounter.Enemy.DisplayName));
            Assert.That(screen.IsLoading,Is.False,"The player can read the encounter before battle begins.");
            yield return FinishStorySection();
            yield return WaitFor(()=>screen==null||screen.IsLoading,"Acknowledging the encounter starts battle.");
            var overlay=UnityEngine.Object.FindAnyObjectByType<GildedLoadingScreen>();
            Assert.That(overlay,Is.Not.Null,"Wild encounters use the existing loading owner.");
            var iris=overlay.GetComponentInChildren<BattleIrisGraphic>(true);
            Assert.That(iris,Is.Not.Null);Assert.That(iris.gameObject.activeInHierarchy,Is.True);
            Assert.That((Color)typeof(BattleIrisGraphic).GetField("_elementColor",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(iris),
                Is.EqualTo(MapElementGraphic.ElementColor(AppRoot.Instance.World.Encounter.Enemy.Element)));
            Assert.That(screen.IsModalOpen,Is.False,"The iris closes over the course without the old encounter delay.");
            yield return WaitForScene(BattlePath);Assert.That(CurrentBattleScreen().State,Is.Not.Null);
            if (!string.IsNullOrEmpty(guidance))
            {
                Assert.That(FindText("BattleMessage").text,Is.EqualTo(guidance.Trim()),"The first battle guidance must remain visible in battle.");
                Assert.That(FindText("BattleMessage").isActiveAndEnabled,Is.True);
            }
        }

        [UnityTest]
        public IEnumerator WildEncounterWithAnUnavailableBattleSceneOffersRetry()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;
            wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);
            var path=typeof(WorldMapScreen).GetField("_battleScenePath",BindingFlags.Instance|BindingFlags.NonPublic);
            string original=(string)path.GetValue(screen);
            path.SetValue(screen,"Assets/missing-wild-battle.unity");
            try
            {
                yield return ReachCourseLocation(wild);
                var dialogue=SceneComponent<StoryDialogueView>();
                var error=(Text)typeof(StoryDialogueView).GetField("_error",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(dialogue);
                for(int taps=0;taps<100&&string.IsNullOrEmpty(error.text);taps++)
                {yield return new WaitForSecondsRealtime(.14f);yield return Click(dialogue);}
                Assert.That(error.text,Does.Contain("unavailable"),"An unavailable battle must offer a retry in the same dialogue.");
                Assert.That(screen.IsLoading,Is.False);
                Assert.That(AppRoot.Instance.World.Encounter,Is.Not.Null);
                Assert.That(screen.IsModalOpen,Is.True);
                path.SetValue(screen,original);
                yield return FinishStorySection();
                yield return WaitForScene(BattlePath);
                Assert.That(CurrentBattleScreen().State,Is.Not.Null);
            }
            finally { if (screen != null) path.SetValue(screen,original); }
        }

        [UnityTest]
        public IEnumerator WildEncounterCanBeDeferredFromTheSharedDialogue()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;
            wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);
            yield return ReachCourseLocation(wild);
            Assert.That(SceneComponent<StoryDialogueView>().IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);
            Assert.That(AppRoot.Instance.World.Encounter,Is.Null);
            Assert.That(screen.IsLoading,Is.False);
            Assert.That(screen.IsPlatformerOpen,Is.True);
        }

        [UnityTest]
        public IEnumerator FaintedWildEncounterFocusesRecoveryAndReturnsHomeWithTheKeyboard()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();
            var world=AppRoot.Instance.World;typeof(WorldProgress).GetMethod("SetMonsterHp",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(world.Progress,new object[]{AppRoot.Instance.Profile.StarterId,0});
            yield return ReachCourseLocation(wild);yield return FinishStorySection();
            var dialogue=SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen,Is.True);
            Assert.That(dialogue.CurrentText,Does.Contain("return home"));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(dialogue.gameObject));
            yield return FinishStorySection();yield return WaitForScene(HomePath);Assert.That(world.Encounter,Is.Null);
        }

    }
}
