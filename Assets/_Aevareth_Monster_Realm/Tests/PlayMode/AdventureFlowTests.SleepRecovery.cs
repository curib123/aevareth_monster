using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        /// <summary>
        /// The sleeping silhouette, Zzz and recovery feedback follow the real HP authority: a partial reveal, one announcement
        /// per real gain with its actual amount, nothing on plain refreshes, a single full-recovery confirmation while still
        /// asleep, Reduced Motion, and the original artwork restored on wake. Recovery rates and sleep rules are not touched.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator SleepingHeroAndCardRevealRealHpAndAnnounceEachGainOnce()
        {
            File.WriteAllText(WorldPath, "{\"version\":14,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":4}]}");
            yield return LoadScene(HomePath);
            var world = AppRoot.Instance.World;
            var monster = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(item => item.Id == "flampio");
            int maximum = world.Progress.GetMonsterStats(monster).MaxHp;
            Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(4));
            Assert.That(maximum, Is.GreaterThan(12), "The scenario needs room for a partial recovery.");
            var hero = CurrentVisibleUi<Image>("Starter Portrait");
            var reveal = hero.GetComponent<MonsterRecoveryReveal>();
            var fx = hero.GetComponentInChildren<SleepRecoveryFx>(true);
            Assert.That(reveal, Is.Not.Null, "The hero carries the authored recovery reveal.");
            Assert.That(fx, Is.Not.Null, "The hero carries the authored sleep overlay.");
            Assert.That(reveal.IsRevealing, Is.False, "An awake monster keeps its original artwork.");
            Assert.That(hero.material, Is.SameAs(hero.defaultMaterial));

            yield return Click(CurrentVisibleUi<Button>("Home Sleep Toggle"));
            Assert.That(world.IsMonsterSleeping(monster), Is.True);
            float asleepAt = Time.unscaledTime;
            // Eased states are awaited (bounded), never sampled at a fixed instant: a slow batch frame must not decide the result.
            yield return WaitFor(() => reveal.Amount >= .999f, "Falling asleep eases the silhouette fully in.", 5f);
            Assert.That(reveal.IsRevealing, Is.True, "A sleeping monster is drawn as its recovering silhouette.");
            Assert.That(reveal.Reveal, Is.EqualTo(4f / maximum).Within(.01f), "The colour reveal matches current HP over maximum HP.");
            Assert.That(fx.ZOpacity, Is.GreaterThan(.5f), "The Zzz is clearly visible while asleep.");
            Assert.That(fx.VisibleMotes, Is.GreaterThan(0), "Recovery motes rise continuously while asleep.");
            Assert.That(fx.IsShowingGain || fx.IsShowingRecovered, Is.False, "Falling asleep raises no recovery feedback.");
            var card = CurrentHomeCard("flampio");
            var cardReveal = card.GetComponentsInChildren<MonsterRecoveryReveal>(true).Single();
            yield return WaitFor(() => cardReveal.IsRevealing, "The equipped rest card shows the same sleeping recovery.");
            Assert.That(cardReveal.Reveal, Is.EqualTo(4f / maximum).Within(.01f));
            yield return UiAuditRecorder.Capture("home-sleep-recovery-partial");
            CaptureRestFrame("sleep-recovery-partial");

            // Real recovery after the gentle pulse gap announces the actual HP gained, once.
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, SleepPresentation.PulseGapSeconds + .4f - (Time.unscaledTime - asleepAt)));
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(1)), Is.True);
            int recovered = world.Progress.GetMonsterHp(monster);
            Assert.That(recovered, Is.GreaterThan(4).And.LessThan(maximum), "One minute of sleep recovers part of the missing HP.");
            yield return WaitFor(() => fx.IsShowingGain, "A real HP increase shows its gain.", 5f);
            Assert.That(fx.GainText, Is.EqualTo("+" + (recovered - 4) + " HP"), "The text shows the actual HP gained.");
            Assert.That(fx.VisibleBurstMotes, Is.GreaterThan(0), "The gain releases a recovery burst.");
            Assert.That(reveal.Pulse, Is.GreaterThan(0f), "The recovery boundary brightens briefly.");
            yield return new WaitForSecondsRealtime(.3f);
            CaptureRestFrame("sleep-recovery-gain");
            Assert.That(world.IsMonsterSleeping(monster), Is.True);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(reveal.Reveal, Is.EqualTo((float)recovered / maximum).Within(.01f), "The colour rises smoothly to the new HP.");
            Assert.That(fx.IsShowingGain, Is.False);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(fx.IsShowingGain || fx.VisibleBurstMotes > 0, Is.False, "Refreshes without an HP change never repeat the feedback.");

            // Full recovery while still asleep: one confirmation; the monster keeps sleeping and keeps its Zzz.
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(30)), Is.True);
            Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(maximum));
            yield return WaitFor(() => fx.IsShowingRecovered, "Full recovery is confirmed.", 5f);
            Assert.That(fx.GainText, Is.EqualTo("+" + (maximum - recovered) + " HP"));
            Assert.That(world.IsMonsterSleeping(monster), Is.True, "Sleep rules are unchanged: a recovered monster sleeps until woken.");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(fx.IsShowingRecovered, Is.True);
            yield return UiAuditRecorder.Capture("home-sleep-recovery-full");
            CaptureRestFrame("sleep-recovery-full");
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(reveal.Reveal, Is.EqualTo(1f).Within(.01f));
            Assert.That(reveal.IsRevealing, Is.True, "Still asleep at full HP: fully coloured, still the sleeping presentation.");
            Assert.That(fx.ZOpacity, Is.GreaterThan(.5f), "A fully recovered sleeper keeps its Zzz.");
            Assert.That(fx.IsShowingRecovered, Is.False, "The confirmation plays once.");

            // Reduced Motion keeps the cues readable but still.
            AevarethUiPreferences.ReducedMotion = true;
            yield return null; yield return null;
            Assert.That(fx.VisibleMotes, Is.Zero, "Reduced Motion removes drifting motes.");
            Assert.That(fx.ZOpacity, Is.GreaterThan(.5f), "Reduced Motion keeps a still Zzz.");
            AevarethUiPreferences.ReducedMotion = false;

            // Waking restores the original front artwork and material regardless of HP.
            yield return Click(CurrentVisibleUi<Button>("Home Sleep Toggle"));
            Assert.That(world.IsMonsterSleeping(monster), Is.False);
            yield return WaitFor(() => !reveal.IsRevealing && fx.ZOpacity == 0f, "Waking restores the original artwork and hides the sleep overlay.", 5f);
            Assert.That(hero.material, Is.SameAs(hero.defaultMaterial), "Awake: the original sprite material.");
            Assert.That(hero.sprite, Is.SameAs(monster.GetFrontForLevel(world.Progress.GetMonsterLevel(monster.Id))));
            yield return WaitFor(() => !cardReveal.IsRevealing, "The rest card wakes with its monster.");
        }
    }
}
