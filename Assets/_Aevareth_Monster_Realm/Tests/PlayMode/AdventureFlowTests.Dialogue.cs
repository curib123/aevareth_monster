using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static readonly string[] InvestigationWorlds = RealmAdventureContent.WorldIds.Skip(4).ToArray();

        [UnityTest, Timeout(300000)]
        public IEnumerator RegionalInvestigationsRequireThePlayersDecisionAtTheSavedSite(
            [ValueSource(nameof(InvestigationWorlds))] string worldId)
        {
            ValidationSession.RequireSafeStorage();
            var chapter = FallingStarStory.Find(worldId);
            var flags = chapter.Beats.Take(4).Select(beat => AdventureFlags.Done(beat.Id))
                .Concat(new[] { AdventureFlags.Initialized, FallingStarStory.MigratedFlag, "adventure-system-initialized" });
            string quoted = string.Join(",", flags.Select(flag => "\"" + flag + "\""));
            System.IO.File.WriteAllText(WorldPath, "{\"version\":15,\"currentMapId\":\"" + worldId +
                "\",\"currentNodes\":[{\"mapId\":\"" + worldId + "\",\"nodeId\":\"arrival\"}],\"storyFlags\":[" + quoted + "]}");
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var session = AppRoot.Instance.World;
            var dialogue = SceneComponent<StoryDialogueView>();
            foreach (var task in LocalAdventure.Investigations(chapter.Index))
            {
                string id = task.Id(worldId);
                var activity = RealmAdventureCatalog.Load().FindActivity(id);
                Assert.That(ExplorationGuidance.Destination(session, map)?.Id, Is.EqualTo(task.SiteNode));
                yield return ReachCourseLocation(map.Nodes.Single(n => n.Id == task.SiteNode));
                var actions = dialogue.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                    .Where(b => b.name.StartsWith("Investigation Action ")).OrderBy(b => b.name).ToArray();
                Assert.That(actions.Length, Is.EqualTo(2));
                for (int taps = 0; taps < 28 && !actions[0].gameObject.activeInHierarchy; taps++)
                {
                    yield return new WaitForSecondsRealtime(.15f);
                    yield return Click(dialogue);
                }
                Assert.That(actions.All(b => b.gameObject.activeInHierarchy), Is.True, id);
                int correct = System.Array.FindIndex(activity.Choices, choice => choice.Correct);
                yield return Click(actions[1 - correct]);
                Assert.That(new WorldSession(WorldPath).IsAdventureComplete(id), Is.False, "Wrong intervention saved progress at " + id);
                Assert.That(session.LastError, Is.EqualTo(activity.Choices[1 - correct].Response));
                yield return Click(actions[correct]);
                Assert.That(new WorldSession(WorldPath).IsAdventureComplete(id), Is.True, id);
                yield return FinishStorySection();
                yield return WaitFor(() => !CurrentMapScreen().IsModalOpen, "The next investigation is accessible after the response.");
            }
            Assert.That(ExplorationGuidance.Destination(session, map)?.Id, Is.EqualTo(chapter.Beats[4].NodeId));
        }

        [UnityTest] public IEnumerator PlatformerNotificationsUseDialogueAndWaitForTheCurrentConversation()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var dialogue = SceneComponent<StoryDialogueView>();
            var feedback = typeof(WorldMapScreen).GetMethod("ShowFeedback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var notice = typeof(WorldMapScreen).GetMethod("QueuePlatformerNotice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(feedback, Is.Not.Null);
            Assert.That(notice, Is.Not.Null);
            dialogue.Open(new[] { new DialogueLine { Speaker = "Traveler", Text = "An existing conversation." } },
                () => { feedback.Invoke(screen, new object[] { "The route is ready." }); return true; });
            notice.Invoke(screen, new object[] { "Treasure", "+10 coins" });
            Assert.That(dialogue.CurrentText, Is.EqualTo("An existing conversation."));
            yield return FinishStorySection();
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText == "+10 coins",
                "A committed reward must wait until the current conversation ends.");
            yield return FinishStorySection();
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText == "The route is ready.",
                "Course notices must remain in order after the reward.");
            Assert.That(screen.IsModalOpen, Is.True);
            yield return FinishStorySection();
            Assert.That(dialogue.IsOpen, Is.False);
        }

        [UnityTest] public IEnumerator PendingNoticeWaitsUntilTrainerEncounterIsPresented()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var map = screen.CurrentMap;
            var trainer = map.Nodes.Single(n => n.Id == "sentinel");
            CompleteRequirements(map, trainer, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, trainer);
            yield return ReloadExploration();
            screen = CurrentMapScreen();
            yield return ReachCourseLocation(trainer);
            var dialogue = SceneComponent<StoryDialogueView>();
            var queue = typeof(WorldMapScreen).GetMethod("QueuePlatformerNotice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            queue.Invoke(screen, new object[] { "Journey", "A waiting notice." });
            yield return FinishStorySection();
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText.Contains("LEVEL"),
                "The trainer encounter must appear before any pending course notice.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null);
            dialogue.OnCancel(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText == "A waiting notice.",
                "Cancelling the encounter must show the pending course notice.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            yield return FinishStorySection();
        }

        [UnityTest] public IEnumerator VerdantTrainerPresentsTheMatchingPortraitBeforeTheBattlePrompt()
        {
            yield return OpenMap(legacyRoute: true);
            var map = CurrentMapScreen().CurrentMap;
            var trainer = map.Nodes.Single(n => n.Id == "sentinel");
            CompleteRequirements(map, trainer, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, trainer);
            yield return ReloadExploration();
            yield return ReachCourseLocation(trainer);
            var world = AppRoot.Instance.World;
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True, "The trainer's authored conversation must precede the encounter.");
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var portrait = (UnityEngine.UI.Image)typeof(StoryDialogueView).GetField("_portrait", flags).GetValue(dialogue);
            var speaker = (UnityEngine.UI.Text)typeof(StoryDialogueView).GetField("_speaker", flags).GetValue(dialogue);
            Assert.That(speaker.text, Is.EqualTo("The Shrine Sentinel"));
            Assert.That(portrait.sprite, Is.SameAs(trainer.Portrait));
            Assert.That(portrait.sprite, Is.Not.Null);
            Assert.That(dialogue.CurrentText, Is.EqualTo(trainer.Dialogue));
            yield return FinishStorySection();
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText.Contains(world.Encounter.Enemy.DisplayName),
                "Acknowledging the trainer's dialogue must open the shared battle prompt.");
            Assert.That(portrait.sprite, Is.SameAs(world.Encounter.Enemy.GetFrontForLevel(world.Encounter.Level)));
            Assert.That(world.Encounter.Node.Id, Is.EqualTo(trainer.Id));
            Assert.That(world.Progress.HasCompleted(map.Id, trainer.Id), Is.False);
        }

        [UnityTest] public IEnumerator TrainerIntroductionStillReturnsToExplorationWithoutCompletingTheEncounter()
        {
            yield return OpenMap(); var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var trainer = map.Nodes.Single(n => n.Id == "sentinel");
            string id = trainer.Id;
            CompleteRequirements(map, trainer, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, trainer); yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap; var world = AppRoot.Instance.World;
            int coins = world.Progress.Coins;
            yield return ReachCourseLocation(trainer); Assert.That(world.Encounter, Is.Not.Null);
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return PressCollectionKey(Key.Escape);
            Assert.That(world.Encounter, Is.Null); Assert.That(world.Progress.HasCompleted(map.Id, id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            yield return WaitFor(() => screen.IsPlatformerOpen && !screen.IsModalOpen, "Encounter deferral restores exploration.");
        }

        [UnityTest] public IEnumerator InterruptedTrainerIntroductionCanResume()
        {
            yield return OpenMap(legacyRoute: true);
            var map = CurrentMapScreen().CurrentMap;
            var trainer = map.Nodes.Single(n => n.Id == "sentinel");
            CompleteRequirements(map, trainer, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, trainer);
            yield return ReloadExploration();
            yield return ReachCourseLocation(trainer);
            var screen = CurrentMapScreen();
            var encounter = AppRoot.Instance.World.Encounter;
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True);
            screen.enabled = false;
            yield return null;
            screen.enabled = true;
            yield return null;
            Assert.That(AppRoot.Instance.World.Encounter, Is.SameAs(encounter));
            Assert.That(dialogue.IsOpen, Is.True, "An interrupted trainer conversation must be available again.");
            yield return FinishStorySection();
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText.Contains(encounter.Enemy.DisplayName),
                "The resumed conversation must still lead to the battle prompt.");
        }

        private IEnumerator FinishStorySection()
        {
            var dialogue = Object.FindAnyObjectByType<StoryDialogueView>();
            Assert.That(dialogue, Is.Not.Null, "The authored dialogue must be visible.");
            yield return UiAuditRecorder.Capture("dialogue-before-acknowledgement");
            string initial = dialogue.CurrentText;
            // A conversation may have several short turns; a new conversation starts at line 0 with new text.
            for (int taps = 0; taps < 100 && dialogue.IsOpen && !(dialogue.LineIndex == 0 && dialogue.CurrentText != initial); taps++)
            {
                yield return new WaitForSecondsRealtime(.14f);
                yield return Click(dialogue);
            }
            Assert.That(!dialogue.IsOpen || dialogue.CurrentText != initial, Is.True, "Tap acknowledgement must complete this conversation section.");
            yield return null;
        }

        private IEnumerator FinishTrainerIntroductionIfPresent()
        {
            var dialogue = SceneComponent<StoryDialogueView>();
            var node = AppRoot.Instance.World.Encounter?.Node;
            if (node != null && node.Trigger == NodeTrigger.Trainer && node.Portrait != null && !string.IsNullOrWhiteSpace(node.Dialogue))
            {
                Assert.That(dialogue.IsOpen, Is.True, node.Id + " must show its trainer before battle.");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var portrait = (UnityEngine.UI.Image)typeof(StoryDialogueView).GetField("_portrait", flags).GetValue(dialogue);
                var speaker = (UnityEngine.UI.Text)typeof(StoryDialogueView).GetField("_speaker", flags).GetValue(dialogue);
                Assert.That(speaker.text, Is.EqualTo(node.Speaker), node.Id);
                Assert.That(portrait.sprite, Is.SameAs(node.Portrait), node.Id);
                yield return FinishStorySection();
                yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText.Contains(AppRoot.Instance.World.Encounter.Enemy.DisplayName),
                    "The shared battle prompt must follow the trainer's conversation.");
            }
        }
    }
}
