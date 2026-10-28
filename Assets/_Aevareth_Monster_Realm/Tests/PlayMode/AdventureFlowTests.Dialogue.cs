using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator TrainerIntroductionStillReturnsToExplorationWithoutCompletingTheEncounter()
        {
            yield return OpenMap(); var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var trainer = map.Nodes.First(n => n.Trigger == NodeTrigger.Trainer && !n.IsStory && string.IsNullOrEmpty(n.AdventureId));
            string id = trainer.Id;
            CompleteRequirements(map, trainer, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, trainer); yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap; var world = AppRoot.Instance.World;
            int coins = world.Progress.Coins;
            screen.VisitNode(id); yield return null; Assert.That(world.Encounter, Is.Not.Null);
            yield return Click(FindButton("DialogueBackButton"));
            Assert.That(world.Encounter, Is.Null); Assert.That(world.Progress.HasCompleted(map.Id, id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            yield return WaitFor(() => screen.IsFieldOpen && !screen.IsModalOpen, "Encounter deferral restores exploration.");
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
    }
}
