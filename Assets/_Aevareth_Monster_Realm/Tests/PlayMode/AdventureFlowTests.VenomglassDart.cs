using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator VenomglassDartReducedMotionAndFlashKeepPosesStillAndCommitOnce()
        {
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool had = PlayerPrefs.HasKey(key);
            int value = PlayerPrefs.GetInt(key);
            bool motion = AevarethUiPreferences.ReducedMotion;
            try
            {
                PlayerPrefs.SetInt(key, 1);
                AevarethUiPreferences.ReducedMotion = true;
                yield return NewSkillCastsOnceAtContact("poison-venomglass-dart", 10, false, true);
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = motion;
                if (had) PlayerPrefs.SetInt(key, value); else PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTest]
        public IEnumerator VenomglassDartLiveCastsRenderFromBothSides()
            => CaptureLiveSkillCasts(new[] { "poison-venomglass-dart" }, true, MapElement.Grass, true, stillTolerance: 10f);

        [UnityTest]
        public IEnumerator VenomglassDartPoisonFollowsHitsSurvivesReopenAndClearsAtBattleEnd()
        {
            yield return OpenAuthoredSkillBattle("bramblekin", "poison-venomglass-dart", 60,
                additionalSkills: new[] { "grass-leaf-dart", "grass-grove-focus", "grass-thornbind" });
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var statuses = screen.GetComponent<SkillStatusController>();
            yield return Click(FindButton("BattleMoveButton0"));
            TestContext.WriteLine("VENOMGLASS_QA application: " + battle.PlayerHp + "/" + battle.EnemyHp);
            yield return WaitForBattleAction();
            Assert.That(battle.IsOver, Is.False);
            var view = statuses.Find(true, StatusKind.Poison);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SourceSkillId, Is.EqualTo("poison-venomglass-dart"));
            Assert.That(view.RemainingHits, Is.EqualTo(3));
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.Artwork.VisibleLoops, Is.EqualTo(1));
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.EqualTo(3), "Idle time never spends a charge.");
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            if (!string.IsNullOrEmpty(directory)) CaptureSkillFrame(cinematic, directory, "venomglass-dart", "persistent-poison");

            yield return Click(FindButton("BattleMoveButton2"));
            TestContext.WriteLine("VENOMGLASS_QA support: " + battle.PlayerHp + "/" + battle.EnemyHp);
            yield return WaitForBattleAction();
            Assert.That(view.RemainingHits, Is.EqualTo(3), "A buff on the caster never triggers Poison on its opponent.");
            yield return Click(FindButton("BattleMoveButton1"));
            TestContext.WriteLine("VENOMGLASS_QA next hit: " + battle.PlayerHp + "/" + battle.EnemyHp);
            yield return WaitForBattleAction();
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.LastPlayerPoisonDamage, Is.GreaterThan(0));
            Assert.That(view.RemainingHits, Is.EqualTo(2));
            int hp = battle.EnemyHp, turn = battle.TurnNumber;
            string saved = File.ReadAllText(WorldPath);
            screen.enabled = false;
            yield return null;
            Assert.That(statuses.ActiveCount, Is.Zero);
            Assert.That(view.Artwork.Voice.isPlaying, Is.False);
            screen.enabled = true;
            yield return null;
            Assert.That(statuses.Find(true, StatusKind.Poison).RemainingHits, Is.EqualTo(2));
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));

            yield return Click(FindButton("BattleMoveButton3"));
            TestContext.WriteLine("VENOMGLASS_QA replacement: " + battle.PlayerHp + "/" + battle.EnemyHp);
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(true, StatusKind.Poison), Is.Zero);
            Assert.That(statuses.Find(true, StatusKind.Poison), Is.Null);
            Assert.That(battle.IsOver, Is.True, "The final follow-up defeats this encounter's weakened target.");
            Assert.That(statuses.ActiveCount, Is.Zero, "Battle end clears both the old Poison and the final attack's status.");
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That(view.gameObject.activeSelf, Is.False);
            Assert.That(view.Artwork.Voice.isPlaying, Is.False);
        }
    }
}
