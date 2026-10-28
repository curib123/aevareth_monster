using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        private IEnumerator FinishTutorialPage()
        {
            var tutorial = Object.FindAnyObjectByType<FirstWorldTutorialView>();
            var dialogue = Object.FindAnyObjectByType<StoryDialogueView>();
            Assert.That(tutorial, Is.Not.Null); Assert.That(dialogue, Is.Not.Null);
            int page = tutorial.Page;
            // A failed save also ends this attempt, leaving the same page ready to retry.
            for (int taps = 0; taps < 40 && dialogue.IsOpen && tutorial.Page == page; taps++)
            {
                yield return new WaitForSecondsRealtime(.14f);
                bool lastPage = !dialogue.IsTyping && dialogue.PageIndex + 1 == dialogue.PageCount;
                yield return Click(dialogue);
                if (lastPage) break;
            }
            yield return null;
        }
    }
}
