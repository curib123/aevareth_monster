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
            yield return WaitFor(() => FindButton("MapBattleButton", false).gameObject.activeInHierarchy,
                "Acknowledging the trainer's dialogue must open the existing battle prompt.");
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
            yield return WaitFor(() => FindButton("MapBattleButton", false).gameObject.activeInHierarchy,
                "The resumed conversation must still lead to the battle prompt.");
        }

        private IEnumerator FinishStorySection()
        {
            var dialogue = Object.FindAnyObjectByType<StoryDialogueView>();
            Assert.That(dialogue, Is.Not.Null, "The authored dialogue must be visible.");
            yield return UiAuditRecorder.Capture("dialogue-before-acknowledgement");
            string initial = dialogue.CurrentText;
            for (int taps = 0; taps < 100 && dialogue.IsOpen && dialogue.CurrentText == initial; taps++)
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
            if (node != null && node.Trigger == NodeTrigger.Trainer && node.Portrait != null)
            {
                Assert.That(dialogue.IsOpen, Is.True, node.Id + " must show its trainer before battle.");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var portrait = (UnityEngine.UI.Image)typeof(StoryDialogueView).GetField("_portrait", flags).GetValue(dialogue);
                var speaker = (UnityEngine.UI.Text)typeof(StoryDialogueView).GetField("_speaker", flags).GetValue(dialogue);
                Assert.That(speaker.text, Is.EqualTo(node.Speaker), node.Id);
                Assert.That(portrait.sprite, Is.SameAs(node.Portrait), node.Id);
            }
            if (!dialogue.IsOpen) yield break;
            yield return FinishStorySection();
            yield return WaitFor(() => FindButton("MapBattleButton", false).gameObject.activeInHierarchy,
                "The existing battle prompt must follow the trainer's conversation.");
        }
    }
}
