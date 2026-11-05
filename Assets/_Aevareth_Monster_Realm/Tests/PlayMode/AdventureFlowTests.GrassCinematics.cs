using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator LeafDartResolvesOnceThroughBattleControls()
            => VerifyGrassCinematic("leafkit", "grass-leaf-dart");
        [UnityTest] public IEnumerator VerdantSurgeResolvesOnceThroughBattleControls()
            => VerifyGrassCinematic("barkskip", "grass-verdant-surge");
        [UnityTest] public IEnumerator SeedLanceResolvesOnceThroughBattleControls()
            => VerifyGrassCinematic("bramblekin", "grass-seed-lance");

        private IEnumerator VerifyGrassCinematic(string monsterId, string skillId)
        {
            yield return OpenAuthoredSkillBattle(monsterId, skillId, 100);
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var prefab = cinematic.Catalog.Find(skillId);
            var caster = FindImage("Player Back Art");
            var target = FindImage("Enemy Front Art");
            var arena = NativeField<RectTransform>(cinematic, "_arena");
            Vector2 origin = caster.rectTransform.anchoredPosition, targetOrigin = target.rectTransform.anchoredPosition;
            Vector2 arenaOrigin = arena.anchoredPosition; Vector3 arenaScale = arena.localScale;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == skillId);
            int uses = battle.GetSkillUses(slot), turn = battle.TurnNumber, hp = battle.EnemyHp;
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(cinematic.IsPlaying, Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            screen.enabled = false; yield return null; screen.enabled = true; yield return null;
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(origin));
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaOrigin));

            yield return Click(FindButton("BattleMoveButton" + slot));
            int commits = 0, previousTurn = turn; bool moved = false, observedBeforeImpact = false;
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (cinematic.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
            {
                // The clock restarts for the opponent's reply after the player's result commits.
                if (battle.TurnNumber == turn && cinematic.NormalizedTime < prefab.ContactTime)
                {
                    observedBeforeImpact = true;
                    Assert.That(battle.EnemyHp, Is.EqualTo(hp));
                    Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
                }
                if (battle.TurnNumber != previousTurn) { commits++; previousTurn = battle.TurnNumber; }
                moved |= Vector2.Distance(caster.rectTransform.anchoredPosition, origin) > 3;
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(observedBeforeImpact && moved, Is.True);
            Assert.That(commits, Is.EqualTo(1));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(battle.EnemyHp, Is.LessThan(hp));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(origin));
            Assert.That(target.rectTransform.anchoredPosition, Is.EqualTo(targetOrigin));
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaOrigin));
            Assert.That(arena.localScale, Is.EqualTo(arenaScale));
            Assert.That(cinematic.IsPlaying, Is.False);
            foreach (var track in arena.GetComponentsInChildren<SkillAuthoredSequence>(true).SelectMany(score => score.Particles))
                Assert.That(track.System.particleCount, Is.Zero);
        }
    }
}
