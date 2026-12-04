using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static IEnumerable<string> MultiHitTimingSkills() => new[] {
            "dark-nightclaw-triple", "light-prism-lance-salvo",
            "poison-venomthorn-spray", "psychic-echo-palm-series", "grass-leafsplit-volley", HeartwoodCadence,
            SpirewindTornado, WhitecragAvalanche, NeedlestormRain };

        private const string SpirewindTornado = "air-spirewind-tornado";
        private const string WhitecragAvalanche = "ice-whitecrag-avalanche";
        private const string NeedlestormRain = "ice-needlestorm-rain";

        private const BindingFlags HitTimingMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static BattleState HitTimingPreview(BattleState battle) =>
            (BattleState)typeof(BattleState).GetMethod("CopyForTransaction", HitTimingMembers).Invoke(battle, null);

        private static void HitTimingShield(BattleState battle, bool enemy, int shield)
        {
            object fighter = NativeField<object>(battle, enemy ? "_enemy" : "_player");
            foreach (var value in new[] { ("Shield", shield), ("ShieldTurns", 3), ("ShieldHits", 0), ("ShieldReflect", 0) })
                fighter.GetType().GetField(value.Item1, HitTimingMembers).SetValue(fighter, value.Item2);
        }

        // Only fixture setup uses a copied resolver: all contacts under test come through the real screen.
        // Leave one extra damage unshielded; Prism also preserves its existing per-strike shield-piercing share.
        private static void HitTimingMixedShield(BattleState battle, int slot, bool enemyCaster = false)
        {
            HitTimingShield(battle, !enemyCaster, 100000);
            var measure = HitTimingPreview(battle);
            Assert.That(measure.TryUseSkill(slot), Is.True);
            int absorbed = enemyCaster ? measure.LastEnemyShieldAbsorbed : measure.LastPlayerShieldAbsorbed;
            Assert.That(absorbed, Is.GreaterThan(1), "The fixture must leave a shielded opening and an HP-damaging final strike.");
            HitTimingShield(battle, !enemyCaster, absorbed - 1);
        }

        private static float[] HitTimingMarkers(BattleSkillPresentation presentation, int hits)
        {
            Assert.That(presentation.AuthoredSequence, Is.Not.Null);
            // Compare saved contact markers with the independently authored rhythm.
            float start = presentation.ContactTime;
            float step = presentation.SkillId == "grass-leafsplit-volley" ? .065f :
                presentation.SkillId == "dark-nightclaw-triple" || presentation.SkillId == "psychic-echo-palm-series" ? .035f : .04f;
            var markers = presentation.SkillId switch
            {
                HeartwoodCadence => new[] { 1.00f / 2.18f, 1.29f / 2.18f, 1.59f / 2.18f },
                SpirewindTornado => new[] { 1.05f / 2.28f, 1.34f / 2.28f, 1.66f / 2.28f },
                WhitecragAvalanche => new[] { 1.07f / 2.28f, 1.57f / 2.28f },
                NeedlestormRain => new[] { 1.14f / 2.48f, 1.39f / 2.48f, 1.64f / 2.48f, 1.89f / 2.48f },
                _ => Enumerable.Range(0, hits).Select(i => start + i * step).ToArray()
            };
            Assert.That(presentation.AuthoredSequence.StrikeMarkers, Is.EqualTo(markers).Within(.0001f));
            Assert.That(markers.Last(), Is.LessThan(presentation.RecoveryTime), "Every real strike has an authored contact before recovery.");
            return markers;
        }

        private static IEnumerator ObserveHitTiming(BattleState battle, BattleCinematicPlayer player,
            BattleSkill skill, bool enemyCaster)
        {
            var markers = HitTimingMarkers(player.Catalog.Find(skill.Id), skill.Effects.Hits);
            int startHp = enemyCaster ? battle.PlayerHp : battle.EnemyHp;
            int previousHp = startHp, previousShield = enemyCaster ? battle.PlayerShield : battle.EnemyShield;
            int previousHits = 0;
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (previousHits < markers.Length && Time.realtimeSinceStartupAsDouble < deadline)
            {
                Assert.That(player.IsPlaying, Is.True, "The cinematic cannot finish before all contacts publish.");
                float time = player.NormalizedTime;
                int hits = enemyCaster ? battle.LastEnemyHits : battle.LastPlayerHits;
                int hp = enemyCaster ? battle.PlayerHp : battle.EnemyHp;
                int shield = enemyCaster ? battle.PlayerShield : battle.EnemyShield;
                if (hits == previousHits)
                {
                    Assert.That(hp, Is.EqualTo(previousHp), "HP changes only on a gameplay contact.");
                    Assert.That(shield, Is.EqualTo(previousShield), "Shield absorption changes only on a gameplay contact.");
                    Assert.That(time, Is.LessThan(markers[previousHits] + .0001f), "A crossed authored contact must publish its strike.");
                }
                else
                {
                    Assert.That(hits, Is.EqualTo(previousHits + 1), "One strike publishes per contact, including slow frames.");
                    Assert.That(time, Is.EqualTo(markers[previousHits]).Within(.0001f), "The clock samples each authored contact marker.");
                    Assert.That(shield, Is.LessThan(previousShield), "Each strike checks and subtracts its own shield absorption.");
                    if (skill.Effects.ShieldPiercePercent == 0)
                        Assert.That(hp, Is.EqualTo(startHp - (hits == markers.Length ? 1 : 0)), "Only the final strike breaks through this fixture's shield.");
                    else Assert.That(hp, Is.LessThan(previousHp), "The authored shield-piercing share lands on every strike.");
                    previousHits = hits;
                    previousHp = hp;
                    previousShield = shield;
                }
                yield return null;
            }
            Assert.That(previousHits, Is.EqualTo(markers.Length), "All gameplay contacts must be observed before timeout.");
            Assert.That(previousShield, Is.Zero);
        }

        [UnityTest]
        public IEnumerator MultiHitPublishesShieldAndHpAtEachAuthoredContact(
            [ValueSource(nameof(MultiHitTimingSkills))] string id)
        {
            var skill = BattleSkills.Find(id); var fixture = Fixture(skill);
            yield return OpenAuthoredSkillBattle(fixture.monster, id, fixture.level);
            var battle = CurrentBattleScreen().State;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(index => battle.Skills[index].Id == id);
            HitTimingMixedShield(battle, slot);
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot);
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return ObserveHitTiming(battle, cinematic, skill, false);
            yield return WaitForBattleAction();
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.LastPlayerHits, Is.EqualTo(skill.Effects.Hits));
            Assert.That(battle.LastPlayerDamage, skill.Effects.ShieldPiercePercent == 0 ? Is.EqualTo(1) : Is.GreaterThan(1));
        }

        [UnityTest]
        public IEnumerator MultiHitCancelBeforeContactSpendsNothingAndAfterContactFlushesSecuredTurn(
            [ValueSource(nameof(MultiHitTimingSkills))] string id)
        {
            var skill = BattleSkills.Find(id); var fixture = Fixture(skill);
            yield return OpenAuthoredSkillBattle(fixture.monster, id, fixture.level);
            var screen = CurrentBattleScreen(); var battle = screen.State;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(index => battle.Skills[index].Id == id);
            HitTimingMixedShield(battle, slot);
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot), hp = battle.EnemyHp, shield = battle.EnemyShield;
            var expected = HitTimingPreview(battle);
            Assert.That(expected.TryUseSkill(slot), Is.True);
            var expectedSnapshot = (BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot", HitTimingMembers).Invoke(expected, null);
            string savedBefore = File.ReadAllText(WorldPath);
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.IsPlaying && cinematic.NormalizedTime >= .15f, "Reach anticipation before contact.");
            Assert.That(cinematic.HasImpacted, Is.False);
            screen.enabled = false; yield return null; screen.enabled = true; yield return null;
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
            Assert.That(battle.LastPlayerHits, Is.Zero);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyShield, Is.EqualTo(shield));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBefore));

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.HasImpacted, "The first contact secures the entire deterministic turn.");
            Assert.That(battle.LastPlayerHits, Is.EqualTo(1), "Later strikes have not published at the first marker.");
            if (skill.Effects.ShieldPiercePercent == 0) Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.EnemyShield, Is.GreaterThan(0).And.LessThan(shield));
            string securedSave = File.ReadAllText(WorldPath);
            var reloaded = new WorldSession(WorldPath);
            var secured = (ItemBattleCheckpoint)typeof(WorldProgress).GetProperty("PendingItemBattle", HitTimingMembers)
                .GetValue(reloaded.Progress);
            Assert.That(secured, Is.Not.Null);
            Assert.That(secured.IsValid, Is.True);
            Assert.That(secured.state.turn, Is.EqualTo(turn + 1));
            Assert.That(JsonUtility.ToJson(secured.state), Is.EqualTo(JsonUtility.ToJson(expectedSnapshot)),
                "The saved checkpoint already contains every strike, enemy response and RNG advance.");

            screen.enabled = false; yield return null;
            Assert.That(battle.LastPlayerHits, Is.EqualTo(skill.Effects.Hits), "Disabling flushes the secured final state.");
            var flushed = (BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot", HitTimingMembers).Invoke(battle, null);
            Assert.That(JsonUtility.ToJson(flushed), Is.EqualTo(JsonUtility.ToJson(secured.state)), "Live state reconciles to the completed checkpoint, including enemy response and RNG.");
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(securedSave), "Flushing publishes; it does not save or resolve again.");
            screen.enabled = true; yield return null; yield return new WaitForSecondsRealtime(.2f);
            Assert.That(cinematic.IsPlaying, Is.False);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(reloaded.Progress.GetSkillUses(battle.PlayerMonster.Id, skill), Is.EqualTo(uses - 1));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(securedSave));
        }

        [UnityTest]
        public IEnumerator EnemyMultiHitAlsoPublishesOnlyAtItsAuthoredContacts(
            [ValueSource(nameof(MultiHitTimingSkills))] string id)
        {
            var skill = BattleSkills.Find(id); var fixture = Fixture(skill);
            yield return OpenAuthoredSkillBattle(fixture.monster, id, fixture.level);
            var battle = CurrentBattleScreen().State;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(index => battle.Skills[index].Id == id);
            // This isolated timing fixture seeds the existing enemy authority. It does not claim canonical loadout/reload coverage.
            typeof(BattleState).GetField("_enemySkills", HitTimingMembers).SetValue(battle, new[] { skill });
            typeof(BattleState).GetField("_enemyUses", HitTimingMembers).SetValue(battle,
                new Dictionary<string, int>(StringComparer.Ordinal) { { id, skill.MaxUses } });
            typeof(BattleState).GetProperty("EnemyIntentSkill", HitTimingMembers).SetValue(battle, skill);
            object enemyFighter = NativeField<object>(battle, "_enemy");
            var enemyStats = (MonsterStats)enemyFighter.GetType().GetField("Stats", HitTimingMembers).GetValue(enemyFighter);
            enemyFighter.GetType().GetField("Stats", HitTimingMembers).SetValue(enemyFighter,
                new MonsterStats(10000, Mathf.Max(enemyStats.Offence, battle.PlayerDefence * 4 + 40), enemyStats.Defence, 0));
            enemyFighter.GetType().GetField("Hp", HitTimingMembers).SetValue(enemyFighter, 10000);
            HitTimingShield(battle, true, 100000);
            HitTimingMixedShield(battle, slot, true);
            int turn = battle.TurnNumber, uses = battle.GetSkillUses(slot);
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var enemyArt = FindImage("Enemy Front Art");
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.IsPlaying && NativeField<UnityEngine.UI.Image>(cinematic, "_caster") == enemyArt,
                "The existing battle screen starts the enemy's response cinematic.");
            Assert.That(battle.LastEnemyHits, Is.Zero, "The response was secured earlier but has not contacted the player.");
            yield return ObserveHitTiming(battle, cinematic, skill, true);
            yield return WaitForBattleAction();
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.LastEnemyHits, Is.EqualTo(skill.Effects.Hits));
            Assert.That(battle.LastEnemyDamage, skill.Effects.ShieldPiercePercent == 0 ? Is.EqualTo(1) : Is.GreaterThan(1));
        }
    }
}
