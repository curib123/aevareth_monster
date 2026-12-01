using Aevareth.UI;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Sleep and recovery presentation: eased transitions, a hidden sprite swap, no stuck states, no announcements on first sight.</summary>
    public sealed class SleepPresentationTests
    {
        private const float Dt = 1f / 60f;

        [Test] public void FullHpDoesNotAnnounceFullRecoveryUntilSkillsAreRestored()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 90, 100, 0f, false, false, false);
            sleep.Observe("a", true, 100, 100, 1f, false, true, false);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False);
            sleep.Observe("a", false, 100, 100, 2f, false, true, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out int hp, out bool recovered), Is.True);
            Assert.That(recovered, Is.True); Assert.That(hp, Is.EqualTo(10));
            sleep.Observe("a", false, 100, 100, 3f, false, true, true);
            Assert.That(sleep.TryTakeRecoveryEvent(out _, out _), Is.False);
        }

        [Test] public void FirstSightOfAMonsterSnapsToItsStateWithoutATransition()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 10, 100, 0f, false, true);
            Assert.That(sleep.Blend, Is.EqualTo(1f)); Assert.That(sleep.VisualSleeping, Is.True); Assert.That(sleep.SpriteAlpha, Is.EqualTo(1f));
            sleep.Observe("b", false, 100, 100, 1f, false, true);
            Assert.That(sleep.Blend, Is.Zero); Assert.That(sleep.VisualSleeping, Is.False, "A different monster snaps too.");
            Assert.That(sleep.Flash(1f), Is.Zero);
        }

        [Test] public void FallingAsleepEasesAndSwapsTheArtworkAtTheMidpointInsideTheFade()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", false, 50, 100, 0f, false, false);
            sleep.Observe("a", true, 50, 100, 1f, false, false);
            Assert.That(sleep.Blend, Is.Zero, "Observing alone starts no motion.");
            Assert.That(sleep.VisualSleeping, Is.False);
            int flips = 0; float lowest = 1f; float previous = 0f; bool monotonic = true;
            for (int frame = 0; frame < 90; frame++)
            {
                if (sleep.Tick(Dt, false)) { flips++; Assert.That(sleep.Blend, Is.InRange(.49f, .56f), "The swap happens at the midpoint."); Assert.That(sleep.SpriteAlpha, Is.LessThan(.5f), "The swap is hidden in the fade."); }
                lowest = UnityEngine.Mathf.Min(lowest, sleep.SpriteAlpha);
                monotonic &= sleep.Blend >= previous; previous = sleep.Blend;
            }
            Assert.That(flips, Is.EqualTo(1)); Assert.That(monotonic, Is.True);
            Assert.That(lowest, Is.LessThan(.5f)); Assert.That(sleep.SpriteAlpha, Is.EqualTo(1f));
            Assert.That(sleep.Blend, Is.EqualTo(1f)); Assert.That(sleep.VisualSleeping, Is.True);
        }

        [Test] public void WakingReversesAndInterruptingATransitionNeverLeavesItStuck()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 50, 100, 0f, false, false);
            sleep.Observe("a", false, 50, 100, 1f, false, false);
            for (int frame = 0; frame < 10; frame++) sleep.Tick(Dt, false);
            sleep.Observe("a", true, 50, 100, 2f, false, false);   // changes its mind mid-way
            sleep.Observe("a", false, 50, 100, 2.1f, false, false);
            for (int frame = 0; frame < 120; frame++) sleep.Tick(Dt, false);
            Assert.That(sleep.Blend, Is.Zero); Assert.That(sleep.VisualSleeping, Is.False); Assert.That(sleep.SpriteAlpha, Is.EqualTo(1f));
        }

        [Test] public void ReducedMotionChangesStateImmediately()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", false, 50, 100, 0f, true, false);
            sleep.Observe("a", true, 50, 100, 1f, true, false);
            Assert.That(sleep.Blend, Is.EqualTo(1f)); Assert.That(sleep.VisualSleeping, Is.True);
            sleep.Tick(Dt, true); Assert.That(sleep.SpriteAlpha, Is.EqualTo(1f));
        }

        [Test] public void RecoveryPulsesAreRateLimitedAndFullRecoveryIsDistinct()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", true, 10, 100, 0f, false, false);
            sleep.Observe("a", true, 20, 100, 1f, false, false);
            Assert.That(sleep.Flash(1f), Is.Zero, "Inside the rate limit: no repeated pulse.");
            sleep.Observe("a", true, 30, 100, SleepPresentation.PulseGapSeconds + 1f, false, false);
            float pulse = sleep.Flash(SleepPresentation.PulseGapSeconds + 1f);
            Assert.That(pulse, Is.GreaterThan(.9f));
            sleep.Observe("a", false, 100, 100, SleepPresentation.PulseGapSeconds + 2f, false, false);
            float after = SleepPresentation.PulseGapSeconds + 2f + SleepPresentation.FlashSeconds;
            Assert.That(sleep.Flash(SleepPresentation.PulseGapSeconds + 2f), Is.GreaterThan(.9f));
            Assert.That(sleep.Flash(after), Is.GreaterThan(0f), "The fully-recovered glow lasts longer than a pulse.");
            Assert.That(sleep.Flash(after + 2f), Is.Zero);
            sleep.Observe("a", false, 100, 100, after + 10f, false, false);
            Assert.That(sleep.Flash(after + 10f), Is.Zero, "No repeated recovery trigger once full.");
        }

        [Test] public void AwakeMonstersNeverPulseAndHpLossIsIgnored()
        {
            var sleep = new SleepPresentation();
            sleep.Observe("a", false, 10, 100, 0f, false, false);
            sleep.Observe("a", false, 60, 100, 20f, false, false);
            Assert.That(sleep.Flash(20f), Is.Zero);
            sleep.Observe("a", true, 60, 100, 21f, false, false);
            sleep.Observe("a", true, 40, 100, 40f, false, false);
            Assert.That(sleep.Flash(40f), Is.Zero);
        }
    }
}
