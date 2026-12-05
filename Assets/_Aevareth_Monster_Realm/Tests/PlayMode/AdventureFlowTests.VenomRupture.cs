using System.Collections;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private const string VenomRuptureId = "poison-venom-rupture";

        [UnityTest]
        public IEnumerator VenomRuptureReducedMotionAndFlashKeepPosesStillAndCommitOnce()
        {
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool had = PlayerPrefs.HasKey(key);
            int value = PlayerPrefs.GetInt(key);
            bool motion = AevarethUiPreferences.ReducedMotion;
            try
            {
                PlayerPrefs.SetInt(key, 1);
                AevarethUiPreferences.ReducedMotion = true;
                yield return NewSkillCastsOnceAtContact(VenomRuptureId, 8, false, true);
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = motion;
                if (had) PlayerPrefs.SetInt(key, value); else PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTest]
        public IEnumerator VenomRuptureLiveCastsRenderFromBothSides()
            => CaptureLiveSkillCasts(new[] { VenomRuptureId }, false, MapElement.Poison, true, stillTolerance: 10f);

        /// <summary>
        /// A plain Rupture (no Poison on the target) commits one hit at contact and plays the normal impact cue.
        /// </summary>
        [UnityTest]
        public IEnumerator VenomRuptureWithoutPoisonPlaysTheNormalImpactCueAtContact()
        {
            yield return OpenAuthoredSkillBattle("venslug", VenomRuptureId, 100,
                encounterNodeId: "gameplay-wild-001", encounterWorldId: "eclipse-eternum", battleSeed: 1);
            var screen = CurrentBattleScreen();
            var player = SceneComponent<BattleCinematicPlayer>();
            var presentation = player.Catalog.Find(VenomRuptureId);
            bool muted = player.Muted;
            player.Muted = false;
            try
            {
                yield return CastRuptureAndInspect(screen.State, player, screen.GetComponent<SkillStatusController>(),
                    NativeField<AudioSource[]>(player, "_voices"), presentation, 0, 0, false);
            }
            finally { player.Muted = muted; }
        }

        /// <summary>
        /// After Venomglass Dart sets up Poison, Rupture consumes it: the windup never spends the indicator, the confirmed hit
        /// ends it at contact with no extra tick, the combo cue replaces the normal impact on the same voice, and exactly one
        /// gameplay hit and one use are committed.
        /// </summary>
        [UnityTest]
        public IEnumerator VenomRuptureConsumesPoisonAtContactAndPlaysTheComboCueOnTheSameVoice()
        {
            yield return OpenAuthoredSkillBattle("venslug", "poison-venomglass-dart", 100,
                additionalSkills: new[] { VenomRuptureId, "electric-chainspark-lash" },
                encounterNodeId: "gameplay-wild-001", encounterWorldId: "eclipse-eternum", battleSeed: 1);
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var player = SceneComponent<BattleCinematicPlayer>();
            var statuses = screen.GetComponent<SkillStatusController>();
            var presentation = player.Catalog.Find(VenomRuptureId);
            var voices = NativeField<AudioSource[]>(player, "_voices");
            Assert.That(battle.Skills[1].Id, Is.EqualTo(VenomRuptureId));
            SetBuffIndicatorFixtureDamage(battle, false);
            SetBuffIndicatorFixtureDamage(battle, true);
            SetShieldFixtureEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            Assert.That(presentation.ComboImpactCue, Is.Not.Null.And.Not.SameAs(presentation.Cue(2)));
            bool muted = player.Muted;
            player.Muted = false;
            try
            {
                yield return Click(FindButton("BattleMoveButton0"));
                yield return WaitForBattleAction();
                Assert.That(battle.IsOver, Is.False, "The dart alone must leave the encounter standing.");
                var view = statuses.Find(true, StatusKind.Poison);
                Assert.That(view, Is.Not.Null);
                Assert.That(view.RemainingHits, Is.EqualTo(3));
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3), "Idle time never spends a charge.");

                yield return CastRuptureAndInspect(battle, player, statuses, voices, presentation, 1, 3, true);
            }
            finally { player.Muted = muted; }
        }

        private IEnumerator CastRuptureAndInspect(BattleState battle, BattleCinematicPlayer player, SkillStatusController statuses,
            AudioSource[] voices, BattleSkillPresentation presentation, int slot, int charges, bool expectCombo)
        {
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot), hp = battle.EnemyHp;
            yield return Click(FindButton("BattleMoveButton" + slot));
            bool impacted = false;
            AudioClip heard = null;
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (player.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (!impacted && !player.HasImpacted && battle.TurnNumber == turn)
                {
                    Assert.That(battle.EnemyHp, Is.EqualTo(hp), "No damage before contact.");
                    Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(charges), "The windup never spends Poison.");
                    if (charges > 0) Assert.That(statuses.Find(true, StatusKind.Poison)?.RemainingHits, Is.EqualTo(charges));
                }
                if (!impacted && player.HasImpacted)
                {
                    impacted = true;
                    yield return null;
                    Assert.That(player.NormalizedTime, Is.LessThan(presentation.RecoveryTime), "Inspect at the contact boundary, before recovery.");
                    heard = voices[2].clip;
                    Assert.That(battle.LastPlayerHits, Is.EqualTo(1), "Decorative strikes and particles never add a hit.");
                    Assert.That(battle.LastPlayerCombo, Is.EqualTo(expectCombo));
                    Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
                    Assert.That(statuses.Find(true, StatusKind.Poison), Is.Null, "Consumed Poison ends at the contact boundary.");
                    Assert.That(battle.LastPlayerPoisonDamage, Is.Zero, "Consumed charges never tick.");
                }
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(impacted, Is.True);
            Assert.That(heard, Is.SameAs(expectCombo ? presentation.ComboImpactCue : presentation.Cue(2)),
                expectCombo ? "A confirmed Poison consumption plays the combo cue." : "A plain hit keeps the normal impact cue.");
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1 - battle.LastEnemyDisrupted),
                "The player spends one charge. An enemy effect may disrupt the last move used.");
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(player.IsPlaying, Is.False);
            foreach (var voice in voices) Assert.That(voice.isPlaying, Is.False, "Every cue voice is silenced when the cast ends.");
            TestContext.WriteLine("VENOM_RUPTURE_QA combo=" + expectCombo + " damage=" + battle.LastPlayerDamage + " hp=" + hp + "->" + battle.EnemyHp);
        }
    }
}
