using System.Collections;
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
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator SavedVerdantShowsOnlyTheShakingQuestionMarkAndHidesWithPause()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var course = ActiveCampaignCourse();
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The course should be ready for guidance.");
            Assert.That(screen.TryGetPlatformerGuideLocation(out string world, out string location), Is.True);
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            Assert.That(guide, Is.Not.Null, "The loaded course must own its saved guide.");
            var marker = guide.Marker;
            Assert.That(marker != null && marker.HasArtwork, Is.True);
            var backing = marker.GetComponentInChildren<SpriteRenderer>(true);
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(world, location));
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            bool wasEnabled = motor.enabled, wasSimulated = body.simulated;
            bool wasReduced = AevarethUiPreferences.ReducedMotion;
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var arrow = (UnityEngine.UI.Image)typeof(PlatformerQuestGuide).GetField("_arrow", fields).GetValue(guide);
            var fade = (CanvasGroup)typeof(PlatformerQuestGuide).GetField("_fade", fields).GetValue(guide);
            try
            {
                AevarethUiPreferences.ReducedMotion = false;
                // Stand near the actor without firing its trigger. Actor ranges read the Transform.
                motor.enabled = false;
                body.simulated = false;
                Vector2 stand = point.GuidePosition + Vector2.left * 2f;
                body.position = stand;
                body.transform.position = new Vector3(stand.x, stand.y, body.transform.position.z);
                yield return WaitFor(() => marker.IsShowing && backing.enabled, "The complete marker should appear over the objective actor.");
                Assert.That(guide.MarkedLocationId, Is.EqualTo(location));
                Assert.That(presentation.TryGetVisibleBounds(world, location, out Bounds actor), Is.True);
                Assert.That(Vector2.Distance(marker.Anchor, new Vector2(actor.center.x, actor.max.y)), Is.LessThan(.05f));
                Assert.That(arrow.isActiveAndEnabled, Is.False);
                Assert.That(fade.alpha, Is.Zero);
                Assert.That(course.GetComponentsInChildren<TextMesh>(true)
                    .Any(text => text != marker.Label && text.GetComponent<MeshRenderer>().enabled), Is.False);
                yield return WaitFor(() => Quaternion.Angle(marker.Label.transform.localRotation, Quaternion.identity) > 3f,
                    "The parchment and question mark should shake together.");
                AevarethUiPreferences.ReducedMotion = true;
                yield return WaitFor(() => Quaternion.Angle(marker.Label.transform.localRotation, Quaternion.identity) < .05f,
                    "Reduced motion should hold the visible marker still.");
                Assert.That(marker.IsShowing, Is.True);
                var pause = (UnityEngine.UI.Button)typeof(PlatformerAdventureView).GetField("_pauseButton", fields).GetValue(course);
                yield return Click(pause);
                yield return WaitFor(() => course.IsPauseOpen && !marker.IsShowing && !backing.enabled,
                    "Pause must hide the complete marker.");
                yield return PressCollectionKey(Key.Escape);
                yield return WaitFor(() => !course.IsPauseOpen && marker.IsShowing && backing.enabled,
                    "Returning to the course must restore the same objective guidance.");
                guide.enabled = false;
                Assert.That(marker.IsShowing || backing.enabled, Is.False, "A disabled guide must clear its marker in the same frame.");
                marker.Present(true, actor);
                Assert.That(backing.enabled, Is.True);
                var glyph = marker.Label.GetComponent<MeshRenderer>();
                yield return WaitFor(() => !backing.enabled && !glyph.enabled, "The complete marker must fade when presentation stops.");
                guide.enabled = true;
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = wasReduced;
                motor.enabled = wasEnabled;
                body.simulated = wasSimulated;
            }
        }

        [UnityTest, Timeout(LessonTimeoutMilliseconds)]
        public IEnumerator VerdantMovementHintsSaveOnlyAfterPlayerMoves()
        {
            new JourneyProfileStore(ProfilePath).Save(LessonProfile("leafkit", HomeTutorialStatus.Pending,
                HomeTutorialStatus.Pending, false));
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return OpenMap();
            var world = AppRoot.Instance.World;
            var course = ActiveCampaignCourse();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            yield return WaitFor(() => motor.Grounded && CurrentMapScreen().CanProcessPlatformerStory,
                "The first Verdant course should be ready for movement.");
            var arrival = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches("verdant-reach", "arrival"));
            var entry = typeof(PlatformerStoryPoint).GetField("_checkpoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(arrival) as Transform;
            Assert.That(body.position.x, Is.EqualTo(entry.position.x).Within(.1f), "The first objective starts near the village, without a long boundary walk.");
            yield return WaitFor(() => course.transform.Find("Platformer HUD/Safe Controls/World Name Panel/Movement Lesson").gameObject.activeInHierarchy,
                "The saved course should show its optional lesson.");
            Assert.That(world.Progress.HasStoryFlag("adventure-presentation/verdant-move-right"), Is.False);
            Assert.That(world.Progress.HasStoryFlag("adventure-presentation/verdant-jump"), Is.False);
            yield return UiAuditRecorder.Capture("verdant-movement-hint");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D));
            float start = body.position.x;
            yield return WaitFor(() => body.position.x > start + .5f &&
                world.Progress.HasStoryFlag("adventure-presentation/verdant-move-right"), "Walking right should save only after the body moves.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.A));
            yield return WaitFor(() => world.Progress.HasStoryFlag("adventure-presentation/verdant-move-left"), "Walking left should save independently.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D, Key.LeftShift));
            yield return WaitFor(() => world.Progress.HasStoryFlag("adventure-presentation/verdant-run"), "The real run should save.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            yield return WaitFor(() => world.Progress.HasStoryFlag("adventure-presentation/verdant-jump"), "The manually launched jump should save.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return WaitFor(() => motor.Grounded, "Land before sliding.");
            Assert.That(course.GetComponentInChildren<TutorialSwipePresenter>(true).IsShowing, Is.True, "The slide lesson demonstrates the swipe.");
            Assert.That(course.GetComponentInChildren<TutorialArrowPresenter>(true).IsShowing, Is.False, "A tap arrow would point down at a swipe.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.D, Key.LeftCtrl));
            yield return WaitFor(() => world.Progress.HasStoryFlag("adventure-presentation/verdant-slide"), "Sliding along the ground should save.");
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            var saved = new WorldSession(WorldPath);
            foreach (string lesson in new[] { "verdant-move-right", "verdant-move-left", "verdant-run", "verdant-jump", "verdant-slide" })
                Assert.That(saved.Progress.HasStoryFlag("adventure-presentation/" + lesson), Is.True, lesson);
            Assert.That(saved.Progress.DistinctGameplayWildEncounters("verdant-reach"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator VerdantVillageArrivalKeepsTheSeparatePassageEntryAndDoesNotWriteProgress()
        {
            yield return OpenMap();
            var course = ActiveCampaignCourse();
            var body = CampaignPlayerBody(course.GetComponentInChildren<PlatformerMotor>());
            var arrival = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches("verdant-reach", "arrival"));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var checkpoint = (Transform)typeof(PlatformerStoryPoint).GetField("_checkpoint", flags).GetValue(arrival);
            var boundary = (Transform)typeof(PlatformerStoryPoint).GetField("_entry", flags).GetValue(arrival);
            string saved = File.ReadAllText(WorldPath);
            Assert.That(course.TryRestoreSavedLocation(), Is.True);
            Assert.That(body.position.x, Is.EqualTo(checkpoint.position.x).Within(.01f));
            var restore = typeof(PlatformerAdventureView).GetMethod("TryRestoreSavedLocation", flags);
            Assert.That(restore.Invoke(course, new object[] { true }), Is.EqualTo(true));
            Assert.That(body.position.x, Is.EqualTo(boundary.position.x).Within(.01f));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator VerdantGameplayPilotUsesAuthoredActorsAndUnlocksThePhysicalPassage()
        {
            // The veteran fixture exercises normal battle actions without pacing the test around training.
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(25) + "}],\"statAllocations\":[{\"monsterId\":\"flampio\",\"defence\":20}]}");
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var map = screen.CurrentMap;
            var world = AppRoot.Instance.World;
            Assert.That(map.Id, Is.EqualTo("verdant-reach"));
            var wilds = Enumerable.Range(1, 5).Select(i => PilotNode(map, $"gameplay-wild-{i:000}", NodeTrigger.Wild)).ToArray();
            var guide = PilotNode(map, "gameplay-guide-001", NodeTrigger.Npc);
            var westWild = PilotNode(map, "gameplay-wild-006", NodeTrigger.Wild); // the tutorial's battle, in the clearing behind arrival
            var trainer = PilotNode(map, "gameplay-trainer-001", NodeTrigger.Trainer);
            var chest = PilotNode(map, "gameplay-chest-001", NodeTrigger.Treasure);
            var secondChest = PilotNode(map, "gameplay-chest-002", NodeTrigger.Treasure);
            var boss = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
            var portal = map.Nodes.Single(node => node.Trigger == NodeTrigger.Portal && !string.IsNullOrEmpty(node.TargetWorldId));
            var next = WorldMaps().Single(candidate => candidate.Id == portal.TargetWorldId);
            Assert.That(portal.TargetNodeId, Is.EqualTo("arrival"));
            var course = ActiveCampaignCourse();
            Assert.That(screen.IsPlatformerOpen, Is.True);
            Assert.That(course.CourseCamera.isActiveAndEnabled, Is.True);
            Assert.That(screen.GetComponent<Canvas>().worldCamera, Is.SameAs(course.CourseCamera));
            foreach (var node in wilds.Append(guide).Append(westWild).Append(trainer).Append(chest).Append(secondChest).Append(boss))
                Assert.That(course.SupportsLocation(map.Id, node.Id), Is.True, node.Id);
            Assert.That(world.IsWorldUnlocked(next), Is.False);
            AssertPilotObjectiveTarget(course, guide.Id);

            var passage = CoursePassage(course, map, next);
            yield return PlacePlayerAtPassage(course, passage);
            Assert.That(PassageLabel(passage), Does.Contain("Locked"));
            yield return UiAuditRecorder.Capture("verdant-pilot-passage-locked");
            yield return TapCoursePassage(course, passage, touch: false);
            Assert.That(screen.CurrentMap, Is.SameAs(map), "A physical tap cannot skip the locked chapter.");
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().CurrentText.Contains(world.GetWorldLockedReason(next)),
                "The locked passage explains the progression requirement.");
            yield return FinishStorySection();

            var first = wilds[0];
            var second = wilds[1];
            Assert.That(first.FixedMonster, Is.Not.Null, first.Id);
            Assert.That(second.FixedMonster, Is.Not.Null, second.Id);
            Assert.That(first.FixedMonster, Is.Not.SameAs(second.FixedMonster));
            yield return OpenPilotWildBattle(map, first);
            yield return UiAuditRecorder.Capture("verdant-pilot-first-wild-battle");
            yield return ConfirmBattleRetreat();
            yield return WaitForBattleAction();
            yield return ReturnFromBattle();
            yield return WaitForScene(MapPath);
            Assert.That(world.Progress.GetWildEncounterGeneration(map.Id, first.Id), Is.Zero);
            Assert.That(world.Progress.DistinctGameplayWildEncounters(map.Id), Is.Zero);

            yield return OpenPilotWildBattle(map, first);
            yield return WinAndReturnFromPilotBattle();
            Assert.That(world.Progress.GetWildEncounterGeneration(map.Id, first.Id), Is.EqualTo(1));
            Assert.That(world.Progress.HasGameplayEncounterVictory(map.Id, first.Id), Is.True);
            Assert.That(world.Progress.DistinctGameplayWildEncounters(map.Id), Is.EqualTo(1));
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.False);

            yield return OpenPilotWildBattle(map, second);
            yield return WinAndReturnFromPilotBattle();
            Assert.That(world.Progress.GetWildEncounterGeneration(map.Id, second.Id), Is.EqualTo(1));
            Assert.That(world.Progress.HasGameplayEncounterVictory(map.Id, second.Id), Is.True);
            Assert.That(world.Progress.DistinctGameplayWildEncounters(map.Id), Is.EqualTo(2));
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.False,
                "Two nearby wins are not the tutorial's battle step.");

            // The tutorial's three steps: the Guide, a wild battle in the west clearing, then the Guardian.
            Assert.That(world.GetQuestObjective(), Is.EqualTo("Talk to the Trail Guide."));
            yield return WalkToPilotActorAndTap(map, guide);
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().IsOpen, "The Trail Guide speaks.");
            yield return FinishStorySection();
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "trail-guide"), Is.True);
            Assert.That(world.GetQuestObjective(), Is.EqualTo("Win a wild battle."));
            Assert.That(CampaignJournal.TryGetDestinationFor(world, out _, out string nextLocation), Is.True);
            Assert.That(nextLocation, Is.EqualTo(westWild.Id), "The quest marker targets the wild in the west clearing.");
            AssertPilotObjectiveTarget(ActiveCampaignCourse(), westWild.Id);

            yield return OpenPilotWildBattle(map, westWild);
            yield return WinAndReturnFromPilotBattle();
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.True);
            Assert.That(world.GetQuestObjective(), Is.EqualTo("Defeat the world boss."));
            AssertPilotObjectiveTarget(ActiveCampaignCourse(), boss.Id);
            Assert.That(world.IsWorldUnlocked(next), Is.False, "The completed hunt still requires the guardian.");

            int coins = world.Progress.Coins;
            yield return WalkToPilotActorAndTap(map, chest);
            yield return WaitFor(() => world.Progress.HasCompleted(map.Id, chest.Id), "The chest animation awards its supplies.");
            Assert.That(world.Progress.Coins - coins, Is.InRange(chest.RandomTreasureRewards.MinimumCoins,
                chest.RandomTreasureRewards.MaximumCoins));
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-trail-supplies"), Is.True);
            Assert.That(world.Progress.HasGameplayObjective(map.Id, "verdant-second-cache"), Is.False);
            yield return WaitFor(() => SceneComponent<StoryDialogueView>().IsOpen, "The chest presents its saved reward card.");
            yield return UiAuditRecorder.Capture("verdant-pilot-chest-reward");
            yield return FinishStorySection();

            yield return WalkToPilotActorAndTap(map, trainer);
            yield return EnterPilotBattle(trainer);
            yield return WinAndReturnFromPilotBattle();
            Assert.That(world.Progress.HasGameplayEncounterVictory(map.Id, trainer.Id), Is.True);
            Assert.That(world.IsWorldUnlocked(next), Is.False);

            yield return ReachCourseLocation(boss);
            yield return EnterPilotBattle(boss);
            // The Guardian can outlast the ordinary encounter budget even in the veteran fixture.
            yield return WinAndReturnFromPilotBattle(turnLimit: 16);
            Assert.That(world.Progress.HasGameplayEncounterVictory(map.Id, boss.Id), Is.True);
            Assert.That(world.IsWorldCompleted(map), Is.True);
            Assert.That(world.IsWorldUnlocked(next), Is.True);

            screen = CurrentMapScreen();
            if (screen.IsWorldUnlockOpen) yield return Click(FindButton("WorldUnlockSkipButton"));
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The guardian victory returns control to the course.");
            course = ActiveCampaignCourse();
            AssertPilotObjectiveTarget(course, portal.Id);
            passage = CoursePassage(course, map, next);
            yield return PlacePlayerAtPassage(course, passage);
            Assert.That(PassageLabel(passage), Does.Contain("Tap / click to travel"));
            yield return UiAuditRecorder.Capture("verdant-pilot-passage-ready");
            yield return TapCoursePassage(course, passage, touch: true);
            yield return WaitFor(() => screen.IsPlatformerOpen && screen.CurrentMap == next && !screen.IsSelectingWorld,
                "The physical Verdant passage loads the unlocked course.", 90f);
            yield return SkipAdventureCinematic("first-visit-" + next.Id);
            AssertPassageLanding(ActiveCampaignCourse(), next, portal.TargetNodeId, firstEntry: true);
            var saved = new WorldSession(WorldPath);
            Assert.That(saved.Progress.CurrentMapId, Is.EqualTo(next.Id));
            Assert.That(saved.Progress.GetCurrentNodeId(next.Id), Is.EqualTo(portal.TargetNodeId));
            Assert.That(saved.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.True);
            Assert.That(saved.Progress.HasGameplayObjective(map.Id, "verdant-trail-supplies"), Is.True);
            Assert.That(saved.Progress.HasGameplayEncounterVictory(map.Id, boss.Id), Is.True);
        }

        private static MapNodeDefinition PilotNode(MapDefinition map, string id, NodeTrigger trigger)
        {
            var node = map.Nodes.SingleOrDefault(candidate => candidate.Id == id);
            Assert.That(node, Is.Not.Null, "The saved Verdant pilot needs " + id);
            Assert.That(node.StandaloneGameplay && node.Trigger == trigger, Is.True, id);
            return node;
        }

        private IEnumerator OpenPilotWildBattle(MapDefinition map, MapNodeDefinition node)
        {
            var world = AppRoot.Instance.World;
            Assert.That(world.TryGetWildEncounterPreview(map, node, out var monster, out int level, out int stage), Is.True);
            Assert.That(monster, Is.SameAs(node.FixedMonster));
            Assert.That(stage, Is.EqualTo(node.GuaranteedWildEvolutionStage));
            yield return WalkToPilotActorAndTap(map, node);
            yield return WaitFor(() => world.Encounter != null, "Touching the habitat starts the authored wild encounter at " + node.Id);
            Assert.That(world.Encounter.Enemy, Is.SameAs(monster));
            Assert.That(world.Encounter.Level, Is.EqualTo(level));
            Assert.That(world.Encounter.Stage, Is.EqualTo(stage));
            yield return EnterPilotBattle(node);
        }

        private IEnumerator EnterPilotBattle(MapNodeDefinition node)
        {
            var world = AppRoot.Instance.World;
            var screen = CurrentMapScreen();
            yield return WaitFor(() => world.Encounter?.Node == node && !screen.IsPlatformerDiscoveryPlaying &&
                SceneComponent<StoryDialogueView>().IsOpen, "The saved actor opens the battle invitation at " + node.Id);
            yield return FinishTrainerIntroductionIfPresent();
            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            yield return WaitFor(() => CurrentBattleScreen().AwaitingPlayerChoice &&
                FindButton("BattleRetreatButton", false).IsInteractable(),
                "The opening deployment must release battle controls.");
        }

        private IEnumerator WinAndReturnFromPilotBattle(int turnLimit = 12)
        {
            yield return WinCurrentBattle(turnLimit: turnLimit);
            yield return FinishResultProgression();
            yield return ReturnFromBattle();
            yield return WaitForScene(MapPath);
        }

        private IEnumerator WalkToPilotActorAndTap(MapDefinition map, MapNodeDefinition node)
        {
            var screen = CurrentMapScreen();
            var course = ActiveCampaignCourse();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(candidate => candidate.Matches(map.Id, node.Id));
            Assert.That(point.RequiresTap, Is.EqualTo(node.RequiresTap), node.Id);
            Assert.That(point.RestoreCheckpoint(), Is.True, "The saved encounter has a nearby standing point.");
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return WaitFor(() => screen.CanProcessPlatformerStory, "The active course accepts input at " + node.Id);

            yield return WalkCourseIntoInteractionRange(course, point, .3f);
            yield return null;
            course.CourseCamera.GetComponent<PlatformerCamera>().SnapToTarget();
            yield return UiAuditRecorder.Capture("verdant-pilot-" + node.Id);
            if (point.RequiresTap) yield return TapCoursePassage(course, point, touch: false);
            else yield return WalkCourseOntoTrigger(course, point); // Wild monsters, trainers and guardians trigger on contact.
        }

        private static void AssertPilotObjectiveTarget(PlatformerAdventureView course, string location)
        {
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            Assert.That(guide, Is.Not.Null);
            guide.RefreshTarget();
            Assert.That(guide.HasTarget, Is.True);
            Assert.That(guide.GuidedLocationId, Is.EqualTo(location));
            Assert.That(guide.Marker != null && guide.Marker.HasArtwork, Is.True);
        }

        private static IEnumerator WalkCourseOntoTrigger(PlatformerAdventureView course, PlatformerStoryPoint point)
        {
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            var body = CampaignPlayerBody(motor);
            var trigger = point.GetComponent<BoxCollider2D>();
            var player = body.GetComponent<Collider2D>();
            var controls = course.GetComponentInChildren<PlatformerTouchControls>();
            bool restoreControls = controls.enabled;
            controls.enabled = false;
            motor.SetInputEnabled(true);
            motor.SetMove(Mathf.Sign(trigger.bounds.center.x - body.position.x));
            try
            {
                float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                while (!trigger.bounds.Intersects(player.bounds) && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(trigger.bounds.Intersects(player.bounds), Is.True, "Walking reaches the trigger of " + point.name);
            }
            finally
            {
                motor.ClearInput();
                controls.enabled = restoreControls;
            }
        }
    }
}
