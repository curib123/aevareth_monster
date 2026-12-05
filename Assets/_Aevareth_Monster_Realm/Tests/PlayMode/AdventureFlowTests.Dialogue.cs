using System.Collections;
using System.IO;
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
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var map = screen.CurrentMap;
            var trainer = PilotNode(map, "gameplay-trainer-001", NodeTrigger.Trainer);
            yield return WalkToPilotActorAndTap(map, trainer);
            var dialogue = SceneComponent<StoryDialogueView>();
            var encounter = AppRoot.Instance.World.Encounter;
            Assert.That(encounter?.Node, Is.SameAs(trainer));
            var queue = typeof(WorldMapScreen).GetMethod("QueuePlatformerNotice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            queue.Invoke(screen, new object[] { "Journey", "A waiting notice." });
            yield return null;
            Assert.That(dialogue.IsOpen && dialogue.CurrentText.Contains(encounter.Enemy.DisplayName), Is.True,
                "A queued notice must leave the genuine trainer offer visible.");
            dialogue.OnCancel(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText == "A waiting notice.",
                "Cancelling the encounter must show the pending course notice.");
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            yield return FinishStorySection();
        }

        [UnityTest] public IEnumerator VerdantTrainerPresentsItsAuthoredActorAndTheMatchingLeadInTheBattlePrompt()
        {
            File.WriteAllText(WorldPath, LessonWorld("arrival", null,
                ",\"scenarios\":{\"achievements\":[\"gameplay-proof/wild-resolved/verdant-reach/" + GameBalance.Current.OpeningEnemyNodeId + "\"]}"));
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var trainer = PilotNode(map, "gameplay-trainer-001", NodeTrigger.Trainer);
            yield return WalkToPilotActorAndTap(map, trainer);
            var world = AppRoot.Instance.World;
            var dialogue = SceneComponent<StoryDialogueView>();
            var presentation = ActiveCampaignCourse().GetComponent<PlatformerStoryPresentation>();
            Bounds actor = default;
            yield return WaitFor(() => presentation.TryGetVisibleBounds(map.Id, trainer.Id, out actor),
                "The unlocked Trail Trainer's authored actor is visible at the encounter.");
            Assert.That(actor.size.x, Is.GreaterThan(0f));
            Assert.That(dialogue.IsOpen && dialogue.CurrentText.Contains(world.Encounter.Enemy.DisplayName), Is.True);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var portrait = (UnityEngine.UI.Image)typeof(StoryDialogueView).GetField("_portrait", flags).GetValue(dialogue);
            Assert.That(portrait.sprite, Is.Not.Null);
            Assert.That(portrait.sprite, Is.SameAs(world.Encounter.Enemy.GetFrontForStage(world.Encounter.Stage)));
            Assert.That(world.Encounter.Node.Id, Is.EqualTo(trainer.Id));
            Assert.That(world.Progress.HasCompleted(map.Id, trainer.Id), Is.False);
        }

        [UnityTest] public IEnumerator TrainerIntroductionStillReturnsToExplorationWithoutCompletingTheEncounter()
        {
            yield return OpenMap(); var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var trainer = PilotNode(map, "gameplay-trainer-001", NodeTrigger.Trainer);
            string id = trainer.Id;
            var world = AppRoot.Instance.World;
            int coins = world.Progress.Coins;
            yield return WalkToPilotActorAndTap(map, trainer);
            Assert.That(world.Encounter?.Node, Is.SameAs(trainer));
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return PressCollectionKey(Key.Escape);
            Assert.That(world.Encounter, Is.Null); Assert.That(world.Progress.HasCompleted(map.Id, id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            yield return WaitFor(() => screen.IsPlatformerOpen && !screen.IsModalOpen, "Encounter deferral restores exploration.");
        }

        [UnityTest] public IEnumerator InterruptedTrainerIntroductionCanResume()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var trainer = PilotNode(map, "gameplay-trainer-001", NodeTrigger.Trainer);
            yield return WalkToPilotActorAndTap(map, trainer);
            var screen = CurrentMapScreen();
            var encounter = AppRoot.Instance.World.Encounter;
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True);
            screen.enabled = false;
            yield return null;
            screen.enabled = true;
            yield return null;
            Assert.That(AppRoot.Instance.World.Encounter, Is.SameAs(encounter));
            yield return WaitFor(() => dialogue.IsOpen && dialogue.CurrentText.Contains(encounter.Enemy.DisplayName),
                "An interrupted trainer offer must still present the same opponent.");
            yield return FinishStorySection();
            yield return WaitForScene(BattlePath);
            Assert.That(CurrentBattleScreen().State.EnemyMonster, Is.SameAs(encounter.Enemy));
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
