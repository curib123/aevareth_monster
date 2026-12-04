using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

internal static class SkillCatalogStudy
{
    internal static void Export(string output)
    {
        Directory.CreateDirectory(output);
        var attacker = Fighter("skill-audit-attacker", 90, 30, 9);
        var defender = Fighter("skill-audit-defender", 120, 12, 12);
        var response = BattleSkills.Find("grass-leaf-dart");
        defender.SkillProgression = new[] { response.Id };
        var skills = BattleSkills.All.OrderBy(skill => skill.Element).ThenBy(skill => skill.UnlockLevel)
            .ThenBy(skill => skill.Id, StringComparer.Ordinal).ToArray();
        WriteInventory(Path.Combine(output, "skill-inventory.csv"), skills);

        using var samples = File.CreateText(Path.Combine(output, "skill-matchups.csv"));
        samples.WriteLine("skill,level,defender,effectiveness,attack,defence,targetHp,normalDamage,criticalDamage,burnDamage," +
            "healing,shield,remainingCondition,remainingStatusTurns,remainingStatusHits,usesSpent,hits");
        int count = 0;
        foreach (BattleSkill skill in skills)
        {
            attacker.Element = skill.Element;
            attacker.SkillProgression = new[] { skill.Id };
            foreach (int level in new[] { 15, 50, 100 })
            foreach (MapElement element in Elements.All)
            {
                defender.Element = element;
                var attackStats = MonsterStats.For(attacker, level);
                var targetStats = MonsterStats.For(defender, level);
                var normal = ResolveSample(attacker, defender, skill, response, level, attackStats, targetStats, critical: false);
                int criticalDamage = skill.DealsDamage
                    ? ResolveSample(attacker, defender, skill, response, level, attackStats, targetStats, critical: true).LastPlayerDamage : 0;
                bool statusOnDefender = skill.Kind == SkillKind.Debuff;
                samples.WriteLine(string.Join(",", new object[] {
                    skill.Id, level, element, Elements.EffectivenessPercent(skill.Element, element), attackStats.Offence,
                    targetStats.Defence, targetStats.MaxHp, normal.LastPlayerDamage, criticalDamage, normal.LastEnemyBurnDamage,
                    normal.LastPlayerHealing, normal.PlayerShield, normal.EnemyCondition,
                    normal.GetStatusTurns(statusOnDefender, skill.Status), normal.GetStatusHits(statusOnDefender, skill.Status),
                    skill.MaxUses - normal.GetSkillUses(0), normal.LastPlayerHits
                }));
                count++;
            }
        }
        Console.WriteLine(FormattableString.Invariant($"{skills.Length} skill definitions and {count} matchup samples from BattleState."));
        WriteCombos(Path.Combine(output, "combo-payoffs.csv"), skills, attacker, defender, response);
    }

    private static void WriteCombos(string path, BattleSkill[] skills, MonsterDefinition attacker,
        MonsterDefinition defender, BattleSkill response)
    {
        using var rows = File.CreateText(path);
        rows.WriteLine("setup,payoff,defender,seed,comboTriggered,setupThenPayoffDamage,payoffRepeatedDamage,comboCasterHp,payoffOnlyCasterHp");
        const int level = 50;
        int count = 0;
        foreach (BattleSkill payoff in skills)
        {
            foreach (var setup in skills.Where(move => move != payoff && EnemyLoadouts.SetsUp(move, payoff)))
            {
                attacker.Element = payoff.Element;
                attacker.SkillProgression = new[] { setup.Id, payoff.Id };
                var attackStats = MonsterStats.For(attacker, level);
                foreach (MapElement element in Elements.All)
                {
                    defender.Element = element;
                    var targetStats = MonsterStats.For(defender, level);
                    foreach (int seed in new[] { 7, 43, 109 })
                    {
                        var combo = TurnPair(0);
                        var repeat = TurnPair(1);
                        rows.WriteLine(string.Join(",", new object[] { setup.Id, payoff.Id, element, seed, combo.LastPlayerCombo,
                            targetStats.MaxHp - combo.EnemyHp, targetStats.MaxHp - repeat.EnemyHp, combo.PlayerHp, repeat.PlayerHp }));
                        count++;

                        BattleState TurnPair(int firstSlot)
                        {
                            var battle = new BattleState(attacker, defender, false, seed, level, level,
                                playerStats: attackStats, equippedSkills: new[] { setup, payoff },
                                enemyStats: targetStats, enemyEquipment: new[] { response });
                            if (!battle.TryUseSkill(firstSlot) || !battle.IsOver && !battle.TryUseSkill(1))
                                throw new InvalidOperationException("Cannot resolve two-turn comparison for " + payoff.Id);
                            return battle;
                        }
                    }
                }
            }
        }
        Console.WriteLine(FormattableString.Invariant($"{count} matched two-turn setup and payoff comparisons from BattleState."));
    }

    private static void WriteInventory(string path, BattleSkill[] skills)
    {
        using var writer = File.CreateText(path);
        writer.WriteLine("skill,element,kind,power,uses,nominalUnlock,status,duration,application,hits,delivery,condition," +
            "conditionTurns,conditionHits,exploits,bonus,consumes,defencePiercing,shieldPiercing,breakShield,criticalBonus," +
            "finisherThreshold,finisherBonus,healing,lifesteal,shield,reflection,disruption,readiness," +
            "category,target,deliveryMethod,tier,components");
        foreach (BattleSkill skill in skills)
        {
            var effects = skill.Effects;
            writer.WriteLine(string.Join(",", new object[] {
                skill.Id, skill.Element, skill.Kind, skill.PowerPercent, skill.MaxUses, skill.UnlockLevel, skill.Status,
                skill.DurationHits, skill.ApplicationChancePercent, skill.HitCount,
                effects?.Delivery ?? SkillDelivery.Standard, effects?.Applies ?? ElementalCondition.None,
                effects?.ConditionTurns ?? 0, effects?.ConditionHits ?? 0, effects?.Exploits ?? ElementalCondition.None,
                effects?.ExploitBonusPercent ?? 0, effects?.ConsumesCondition ?? false,
                effects?.PiercePercent ?? (skill.Behavior == SkillBehavior.Piercing ? 50 : 0), effects?.ShieldPiercePercent ?? 0,
                skill.Behavior == SkillBehavior.Shatter || effects?.BreakShield == true, effects?.CriticalBonusPoints ?? 0,
                effects?.FinisherThresholdPercent ?? 0, effects?.FinisherBonusPercent ?? 0, effects?.SelfHealPercent ?? 0,
                (effects?.LifestealPercent ?? 0) + (skill.Behavior == SkillBehavior.Drain ? 20 : 0),
                skill.Kind == SkillKind.Shield ? skill.ShieldHpPercent : 0, effects?.ReflectPercent ?? 0,
                effects?.DisruptUses ?? 0, skill.Readiness, skill.Category, skill.Target, skill.DeliveryMethod, skill.Tier,
                skill.EffectComponents.ToString().Replace(", ", "|")
            }));
        }
    }

    private static MonsterDefinition Fighter(string id, int hp, int attack, int defence)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
        monster.Id = monster.DisplayName = id;
        monster.MaxHp = hp;
        monster.Attack = attack;
        monster.Defence = defence;
        monster.CritPercent = 0;
        return monster;
    }

    private static BattleState ResolveSample(MonsterDefinition attacker, MonsterDefinition defender, BattleSkill skill,
        BattleSkill response, int level, MonsterStats attackerStats, MonsterStats defenderStats, bool critical)
    {
        if (critical) attackerStats = new MonsterStats(attackerStats.MaxHp, attackerStats.Offence, attackerStats.Defence, .5f);
        for (int offset = 0; offset < 64; offset++)
        {
            var battle = new BattleState(attacker, defender, false, 100 + offset, level, level, attackerStats.MaxHp / 2,
                attackerStats, new[] { skill }, enemyStats: defenderStats, enemyEquipment: new[] { response });
            if (!battle.TryUseSkill(0) || battle.GetSkillUses(0) != skill.MaxUses - 1)
                throw new InvalidOperationException("Failed to resolve or spend one charge for " + skill.Id);
            if (battle.LastPlayerCritical == critical) return battle;
        }
        throw new InvalidOperationException("No matching critical outcome for " + skill.Id);
    }
}
