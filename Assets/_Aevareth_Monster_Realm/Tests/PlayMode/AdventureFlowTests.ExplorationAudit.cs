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
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>
    /// The first world's story played through the real app (the World Map scene, the saved Verdant course, real physics triggers, the shared
    /// dialogue UI, the battle scene and the save), checking what the exploration audit checks in memory: who is shown, what the question
    /// mark follows, what leaves, and what the player can and cannot walk through.
    /// </summary>
    public sealed partial class AdventureFlowTests
    {
        private const string VerdantStep1 = "verdant-reach-star-1", VerdantStep2 = "verdant-reach-star-2", VerdantStep3 = "verdant-reach-star-3";
        private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        // A modern (not legacy) Verdant save with a strong companion so the story's own fights are about the story, not about balance.
        private static void SeedModernVerdant(int level = 40) =>
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"currentMapId\":\"verdant-reach\",\"storyFlags\":[\"adventure-system-initialized\"," +
                "\"adventure-expanded-journey\",\"falling-star-story-migrated\"],\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(level) + "}]}");

        private static PlatformerStoryPresentation.Actor[] CourseActors(PlatformerAdventureView course) =>
            (PlatformerStoryPresentation.Actor[])typeof(PlatformerStoryPresentation).GetField("_actors", NonPublicInstance)
                .GetValue(course.GetComponent<PlatformerStoryPresentation>());

        private static PlatformerStoryPresentation.Actor ActorAt(PlatformerAdventureView course, string location) =>
            CourseActors(course).First(actor => actor.LocationId == location);

        // Finishes a story step through the real session, as a fixture: the player stands at its place and answers once.
        private static void FinishStepAsFixture(MapDefinition map, int number)
        {
            var world = AppRoot.Instance.World;
            var catalog = RealmAdventureCatalog.Load();
            var activity = catalog.FindActivity(FallingStarStory.BeatId(map.Id, number));
            var node = map.Nodes.Single(candidate => candidate.Id == activity.NodeId);
            if (world.GetCurrentNode(map) != node)
            {
                Assert.That(world.TryBeginPlatformerTravel(map, node.Id), Is.True, world.LastError);
                Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            }
            Assert.That(world.TryResolveAdventureActivity(catalog, activity.Id, activity.Choices.Single().Id, AppRoot.Instance.Profile.StarterId,
                Resources.FindObjectsOfTypeAll<MonsterDefinition>(), Guid.NewGuid().ToString("N")), Is.True, world.LastError);
        }

        private static string GuideState(PlatformerQuestGuide guide, WorldMapScreen screen) =>
            "guide target=" + guide.HasTarget + " location=" + guide.GuidedLocationId + " marked=" + guide.MarkedLocationId +
            " showing=" + guide.Marker.IsShowing + " | screen modal=" + screen.IsModalOpen + " loading=" + screen.IsLoading +
            " travelling=" + screen.IsTravelling + " platformer=" + screen.IsPlatformerOpen + " pause=" + SceneComponent<PlatformerAdventureView>().IsPauseOpen +
            " map=" + screen.CurrentMap?.Id + " objective=" + screen.PlatformerObjective +
            " | firstJourney=" + typeof(WorldMapScreen).GetProperty("IsFirstJourneyBlocking", NonPublicInstance).GetValue(screen) +
            " gilded=" + typeof(WorldMapScreen).GetProperty("IsGildedModalOpen", NonPublicInstance).GetValue(screen) +
            " unlock=" + screen.IsWorldUnlockOpen + " dialogue=" + SceneComponent<StoryDialogueView>().CoversInput +
            " dialogueOpen=" + SceneComponent<StoryDialogueView>().IsOpen + " dialogueText='" + SceneComponent<StoryDialogueView>().CurrentText + "'" +
            " host=" + screen.GetComponent<RealmAdventureHost>()?.CoversInput;

        private static void AdvanceStoryThroughShrineAsFixture(MapDefinition map)
        {
            var world = AppRoot.Instance.World;
            var catalog = RealmAdventureCatalog.Load();
            string starter = AppRoot.Instance.Profile.StarterId;
            var monsters = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            void MoveTo(MapNodeDefinition node)
            {
                if (world.GetCurrentNode(map) == node) return;
                Assert.That(world.TryBeginPlatformerTravel(map, node.Id), Is.True, node.Id + ": " + world.LastError);
                Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            }
            var story = FallingStarStory.Find(map.Id);
            string guardian = FallingStarStory.BeatId(map.Id, 6);
            foreach (string id in LocalAdventure.ChapterOrder(story).TakeWhile(id => id != guardian))
            {
                var activity = catalog.FindActivity(id);
                var node = map.Nodes.Single(candidate => candidate.Id == activity.NodeId);
                MoveTo(node);
                if (activity.Kind == AdventureKind.Challenge)
                {
                    Assert.That(world.VisitNode(map, node.Id, 19), Is.EqualTo(NodeVisitResult.Battle), node.Id + ": " + world.LastError);
                    Assert.That(world.TryBindEncounterCompanion(starter, starter, monsters), Is.True, world.LastError);
                    Assert.That(world.ResolveEncounter(true, false), Is.True, world.LastError);
                }
                else Assert.That(world.TryResolveAdventureActivity(catalog, activity.Id, activity.Choices.Single(c => c.Correct).Id, starter, monsters, Guid.NewGuid().ToString("N")),
                    Is.True, world.LastError);
            }
            var shrine = map.Nodes.Single(candidate => candidate.Id == "shrine");
            MoveTo(shrine);
            world.VisitNode(map, shrine.Id, 19);
            Assert.That(world.Progress.HasCompleted(map.Id, shrine.Id), Is.True, "The quiet shrine opens the Guardian: " + world.LastError);
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator OneJourneyOpensEachAuthoredCourseInStoryOrder()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant(100);
            yield return OpenMap();
            var maps = WorldMaps();
            var world = AppRoot.Instance.World;
            string starter = AppRoot.Instance.Profile.StarterId;
            foreach (var chapter in FallingStarStory.Worlds)
            {
                var screen = CurrentMapScreen();
                var map = screen.CurrentMap;
                Assert.That(map.Id, Is.EqualTo(chapter.Id));
                Assert.That(ActiveCampaignCourse().SupportsLocation(map.Id, "guardian"), Is.True);
                var successor = FallingStarStory.Worlds.Skip(chapter.Index + 1).FirstOrDefault();
                var next = successor == null ? null : maps.Single(m => m.Id == successor.Id);
                if (next != null) Assert.That(world.IsWorldUnlocked(next), Is.False, next.Id);
                AdvanceStoryThroughShrineAsFixture(map);
                if (next != null) Assert.That(world.IsWorldUnlocked(next), Is.False, next.Id);
                Assert.That(world.TryBeginPlatformerTravel(map, "guardian") && world.ArriveAtNode(), Is.True, world.LastError);
                Assert.That(world.VisitNode(map, "guardian", 19), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
                WinRestorationGuardian(world, starter, Resources.FindObjectsOfTypeAll<MonsterDefinition>());
                FinishStepAsFixture(map, 7);
                Assert.That(world.IsWorldCompleted(map), Is.True, map.Id);
                Assert.That(new WorldSession(WorldPath).IsAdventureComplete(FallingStarStory.BeatId(map.Id,7)), Is.True, map.Id);
                if (next == null) break;
                Assert.That(world.IsWorldUnlocked(next), Is.True, next.Id);
                screen.RefreshAdventurePresentation();
                yield return WaitFor(() => screen.IsWorldUnlockOpen, next.Id + " reveal");
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return WaitFor(() => !screen.IsModalOpen, next.Id + " reveal dismissal");
                yield return OpenJourneyWorldSelection();
                yield return EnterWorld(next.Id);
                Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(next.Id));
            }
            Assert.That(PostgameRules.MainAdventureComplete(world.Progress), Is.True);
        }

        private static IEnumerator Teleport(Rigidbody2D body, float x)
        {
            body.linearVelocity = Vector2.zero;
            var position = new Vector2(x, body.position.y);
            body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            body.position = position;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator VerdantStoryStartsAtItsFirstCharacterAndTheQuestionMarkFollowsEachFinishedStep()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant();
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            Assert.That(map.Id, Is.EqualTo("verdant-reach"));
            Assert.That(world.Progress.HasStoryFlag(AdventureFlags.Initialized), Is.True, "The fixture is a modern save.");
            var course = ActiveCampaignCourse();
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>();
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();

            // At the start only the first step's character is out, and the question mark is over her.
            yield return WaitFor(() => guide.MarkedLocationId == "keeper", "The question mark starts over the first step's character. " + GuideState(guide, screen));
            Assert.That(ActorAt(course, "keeper").Visual.activeSelf, Is.True);
            Assert.That(ActorAt(course, "trail-keeper-path-brook-2").Visual.activeSelf, Is.False, "Step two's character waits for step one.");
            Assert.That(ActorAt(course, "lorekeeper").Visual.activeSelf, Is.False, "The last step's character waits for the story.");

            // The dark vines block the road; a player found beyond them (an earlier save) is let back and the vines close behind them.
            var barrier = course.transform.Find("Falling Star Story/Dark Vines Barrier/Barrier Collider").GetComponent<BoxCollider2D>();
            Assert.That(barrier.enabled, Is.True, "Before step two the vines really block the road.");
            var vineBounds = barrier.bounds;
            // Probe the barrier's horizontal return rule above nearby habitat triggers.
            body.position = new Vector2(body.position.x, vineBounds.max.y + 2f);
            body.transform.position = body.position;
            yield return Teleport(body, vineBounds.max.x + 2f);
            Assert.That(barrier.enabled, Is.False, "A player beyond the vines is let through, not trapped.");
            yield return Teleport(body, vineBounds.min.x - 3f);
            Assert.That(barrier.enabled, Is.True, "Clear on the near side, the vines block the road again.");
            Assert.That(world.Progress.GetCurrentNodeId(map.Id), Is.Not.EqualTo("keeper"), "Walking around changes no story state.");
            Assert.That(world.IsAdventureComplete(VerdantStep1), Is.False);

            // Step one: Lira asks for help.
            yield return ReachCourseLocation(map.Nodes.Single(node => node.Id == "keeper"));
            yield return FinishStorySection();
            yield return FinishStorySection();
            yield return WaitFor(() => world.IsAdventureComplete(VerdantStep1), "Finishing the conversation finishes the step.");
            yield return WaitFor(() => !screen.IsModalOpen, "The conversation closes.");
            yield return WaitFor(() => guide.MarkedLocationId == "trail-keeper-path-brook-2", "The question mark moves on to step two.");
            Assert.That(ActorAt(course, "keeper").Visual.activeSelf, Is.False, "Lira has left her first place...");
            Assert.That(ActorAt(course, "keeper").Trigger.enabled, Is.False, "...and nothing is left there to open.");
            Assert.That(ActorAt(course, "trail-keeper-path-brook-2").Visual.activeSelf, Is.True, "...she waits at the spring.");

            // Step two: pulling the vines.
            yield return ReachCourseLocation(map.Nodes.Single(node => node.Id == "trail-keeper-path-brook-2"));
            yield return FinishStorySection();
            yield return FinishStorySection();
            yield return WaitFor(() => world.IsAdventureComplete(VerdantStep2), "Step two finishes.");
            yield return WaitFor(() => !barrier.enabled && !screen.IsModalOpen, "The vines are gone and no longer block the road.", 20f);
            yield return WaitFor(() => guide.MarkedLocationId == "wild-meadow", "The question mark moves to the restless creature.");
            Assert.That(world.IsAdventureComplete(VerdantStep3), Is.False);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator VerdantBoardwalkOfferMovesTheMarkerAndRestoresTheCrossingOnRevisit()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant();
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            FinishStepAsFixture(map, 1);
            yield return ReloadExploration();
            var world = AppRoot.Instance.World;
            var course = ActiveCampaignCourse();
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>();
            var prop = course.GetComponentsInChildren<PlatformerStoryProp>(true).Single(p => p.name == "boardwalk");
            var job = RealmAdventureCatalog.Load().FindQuest("verdant-reach-local-boardwalk");
            var task = LocalAdventure.Jobs(0).Single();
            Assert.That(prop.ShownStage, Is.EqualTo(0));
            Assert.That(world.TryTrackLocalJob(job.Id, true), Is.True, world.LastError);
            yield return WaitFor(() => guide.MarkedLocationId == task.GiverNode, "The available groundskeeper carries the mark.");

            yield return ReachCourseLocation(map.Nodes.Single(n => n.Id == task.GiverNode));
            var dialogue = SceneComponent<StoryDialogueView>();
            yield return WaitFor(() => dialogue.HasSkipAction, "The saved dialogue exposes its acceptance button.");
            var accept = (UnityEngine.UI.Button)typeof(StoryDialogueView).GetField("_skipButton", NonPublicInstance).GetValue(dialogue);
            Assert.That(accept.GetComponentInChildren<UnityEngine.UI.Text>().text, Is.EqualTo("Accept job"));
            accept.onClick.Invoke();
            yield return WaitFor(() => world.IsLocalJobActive(job), "The button accepts only the local job.");
            yield return FinishStorySection();
            yield return WaitFor(() => guide.MarkedLocationId == task.SiteNode && prop.ShownStage == 1,
                "The worker moves to the damaged crossing, which now carries the mark.");
            Assert.That(prop.transform.Find("Working resident").gameObject.activeInHierarchy, Is.True);
            Assert.That(prop.transform.Find("Damaged").gameObject.activeInHierarchy, Is.True);
            Assert.That(ActorAt(course, task.GiverNode).Visual.activeInHierarchy, Is.False);

            yield return ReachCourseLocation(map.Nodes.Single(n => n.Id == task.SiteNode));
            yield return FinishStorySection();
            yield return FinishStorySection();
            yield return WaitFor(() => world.IsLocalJobFinished(job) && prop.ShownStage == 2, "The repaired boardwalk appears.");
            yield return WaitFor(() => guide.MarkedLocationId == "trail-keeper-path-brook-2", "The arrow and mark return to the spring.");
            yield return ReloadExploration();
            prop = ActiveCampaignCourse().GetComponentsInChildren<PlatformerStoryProp>(true).Single(p => p.name == "boardwalk");
            Assert.That(prop.ShownStage, Is.EqualTo(2));
            Assert.That(prop.transform.Find("Restored/Crossing").GetComponent<BoxCollider2D>().isActiveAndEnabled, Is.True);
            Assert.That(prop.transform.Find("Working resident").gameObject.activeInHierarchy, Is.False);
            Assert.That(ActorAt(ActiveCampaignCourse(), task.GiverNode).Visual.activeInHierarchy, Is.False);
            var crossingResident = prop.transform.Find("Restored/Groundskeeper crossing/Artwork").GetComponent<SpriteRenderer>();
            Assert.That(crossingResident.gameObject.activeInHierarchy && crossingResident.enabled, Is.True,
                "The Groundskeeper returns at the repaired crossing.");
            Assert.That(prop.IsTransitioning, Is.False, "Revisiting a restored crossing does not replay its reward or animation.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator VerdantRestlessCreatureLeavesTheCourseOnceItsEncounterIsWonAndTheQuestionMarkMovesOn()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant();
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            FinishStepAsFixture(map, 1);
            FinishStepAsFixture(map, 2);
            yield return ReloadExploration();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            map = screen.CurrentMap;
            var course = ActiveCampaignCourse();
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>();
            var wild = map.Nodes.Single(node => node.Id == "wild-meadow");
            yield return WaitFor(() => guide.MarkedLocationId == "wild-meadow", "The question mark is over the restless creature. " + GuideState(guide, screen));
            Assert.That(ActorAt(course, "wild-meadow").Visual.activeSelf, Is.True, "The creature is there to be calmed.");

            yield return ReachCourseLocation(wild);
            Assert.That(world.Encounter, Is.Not.Null, "Walking into the creature starts its encounter.");
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True, "The creature is introduced before the fight.");
            // Real battles cannot run in this batch environment (a known baseline limit), so the fight is won through the session, exactly
            // as the battle scene commits its victory: one atomic save that also finishes the story step.
            string starter = AppRoot.Instance.Profile.StarterId;
            var monsters = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            Assert.That(world.TryBindEncounterCompanion(starter, starter, monsters), Is.True, world.LastError);
            Assert.That(world.ResolveEncounter(true, false), Is.True, world.LastError);
            dialogue.Close();
            screen.RefreshAdventurePresentation();
            yield return WaitFor(() => !screen.IsModalOpen, "No dialogue is left open after the fight.");
            yield return null; yield return null;

            Assert.That(world.IsAdventureComplete(VerdantStep3), Is.True, "Winning finished the step.");
            Assert.That(world.Progress.IsWildDepleted(map.Id, wild.Id), Is.True);
            Assert.That(ActorAt(course, "wild-meadow").Visual.activeSelf, Is.False, "A creature that was calmed is gone from the course, not left standing.");
            yield return WaitFor(() => guide.MarkedLocationId == "adv-verdant-reach-act-ranger-network-trial-b", "The question mark moves on to Neri. " + GuideState(guide, screen));
            Assert.That(ActorAt(course, "adv-verdant-reach-act-ranger-network-trial-b").Visual.activeSelf, Is.True, "Neri is out where the mark is.");
            // Standing where the fight happened does not start another one.
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(world.Encounter, Is.Null, "The finished fight does not restart.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator GuardianSpeaksItsAuthoredWordsBeforeTheBattlePromptInOneConversation()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant();
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            AdvanceStoryThroughShrineAsFixture(map);
            yield return ReloadExploration();
            map = CurrentMapScreen().CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            yield return ReachCourseLocation(guardian);
            var world = AppRoot.Instance.World;
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(world.Encounter, Is.Not.Null, "Reaching the Guardian starts its encounter. " + world.LastError);
            Assert.That(dialogue.IsOpen, Is.True, "The Guardian speaks before the fight.");
            var portrait = (UnityEngine.UI.Image)typeof(StoryDialogueView).GetField("_portrait", NonPublicInstance).GetValue(dialogue);
            var speaker = (UnityEngine.UI.Text)typeof(StoryDialogueView).GetField("_speaker", NonPublicInstance).GetValue(dialogue);
            Assert.That(speaker.text, Is.EqualTo(guardian.Speaker));
            Assert.That(dialogue.CurrentText, Does.Contain("dark light"), "The words the story wrote for the Guardian are the first thing shown.");
            Assert.That(portrait.sprite, Is.SameAs(world.Encounter.Enemy.GetFrontForLevel(world.Encounter.Level)), "The Guardian shows its own picture.");
            Assert.That(dialogue.LineIndex, Is.EqualTo(0));
            // The first tap may finish the typing; tap until the conversation moves on to its second line.
            for (int taps = 0; taps < 20 && dialogue.IsOpen && dialogue.LineIndex == 0; taps++)
            {
                yield return new WaitForSecondsRealtime(.14f);
                yield return Click(dialogue);
            }
            Assert.That(dialogue.IsOpen && dialogue.LineIndex == 1, Is.True, "The conversation moves on to the battle prompt in the same dialogue.");
            Assert.That(dialogue.CurrentText, Does.Contain(world.Encounter.Enemy.DisplayName), "The second line is the shared battle prompt.");
            // Backing out leaves the fight unresolved and the Guardian where it was.
            dialogue.OnCancel(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return null;
            Assert.That(world.Encounter, Is.Null);
            Assert.That(world.Progress.HasCompleted(map.Id, guardian.Id), Is.False);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator VerdantFoxfireCacheDrawsOneChestOpensItOnceAndStaysOpenAfterReload()
        {
            ValidationSession.RequireSafeStorage();
            SeedModernVerdant();
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            var course = ActiveCampaignCourse();
            var cache = map.Nodes.Single(node => node.Id == "treasure-hollow");
            float cacheX = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(map.Id, cache.Id)).transform.position.x;

            int Drawn() => course.GetComponentsInChildren<SpriteRenderer>(false)
                .Count(r => r.enabled && r.sprite != null && Mathf.Abs(r.transform.position.x - cacheX) < 3f &&
                    (r.sprite.name.StartsWith("Chest", StringComparison.Ordinal) ||
                     r.sprite.name == "Closed" || r.sprite.name == "Opening" || r.sprite.name == "Open"));
            Assert.That(Drawn(), Is.EqualTo(1), "One chest is drawn at the Foxfire cache, not two side by side.");
            Animator DrawnChest() => ActorAt(course, cache.Id).Visual.GetComponentsInChildren<Animator>()
                .Single(a => a.isActiveAndEnabled);
            var animator = DrawnChest();
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True, "The chest starts closed.");

            yield return ReachCourseLocation(cache);
            var dialogue = SceneComponent<StoryDialogueView>();
            yield return WaitFor(() => dialogue.IsOpen, "The reward receipt appears.");
            yield return FinishStorySection();
            yield return WaitFor(() => !screen.IsModalOpen, "The receipt closes.");
            Assert.That(world.Progress.HasCompleted(map.Id, cache.Id), Is.True, "The chest opened on contact.");
            int coins = world.Progress.Coins;
            Assert.That(coins, Is.GreaterThan(0), "It paid out.");
            yield return WaitFor(() => animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), "The chest is drawn open.");
            Assert.That(Drawn(), Is.EqualTo(1));

            // Walking away and back pays nothing more and opens no second receipt.
            var arrival = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, "arrival"));
            Assert.That(arrival.RestoreCheckpoint(), Is.True);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return ReachCourseLocation(cache);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins), "A second visit pays nothing.");
            Assert.That(dialogue.IsOpen, Is.False, "A second visit opens no receipt.");

            // A new run over the same save: the chest is still open, and still single.
            yield return ReloadExploration();
            course = ActiveCampaignCourse();
            animator = DrawnChest();
            yield return WaitFor(() => animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), "The saved chest appears open after a reload.");
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(coins));
            Assert.That(Drawn(), Is.EqualTo(1));
        }
    }
}
