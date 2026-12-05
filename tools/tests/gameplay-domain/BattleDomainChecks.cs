using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using UnityEngine;

// Exercises the actual gameplay assembly with data-only Unity adapters. Native Editor tests remain necessary
// for Unity serialization/import/rendering. The damage study intentionally uses a fixed, disclosed player policy.
public static partial class BattleDomainChecks
{
    private static int _checks;
    private static readonly MethodInfo Replan = typeof(BattleState).GetMethod("PlanEnemyIntent", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void Run()
    {
        _checks = 0;
        ExperienceChecks();
        EnemyEquipmentChecks();
        UtilityChecks();
        ScalingAndOpeningRouteChecks();
        VerdantGuardianReadinessChecks();
        Console.WriteLine("PASS battle domain: " + _checks + " EXP/utility/scaling/route assertions.");
    }

    private static void Require(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException("Battle domain: " + message);
    }

    private static MonsterDefinition Monster(string id, params string[] moves)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
        monster.Id = monster.DisplayName = id; monster.MaxHp = 120; monster.Attack = 12;
        monster.Defence = 3; monster.CritPercent = 0; monster.SkillProgression = moves;
        monster.SkillUnlockLevels = Enumerable.Repeat(1, moves.Length).ToArray();
        return monster;
    }

    private static BattleState Party(out MonsterDefinition lead, out MonsterDefinition reserve, out MonsterDefinition enemy,
        int leadLevel = 15, int reserveLevel = 15)
    {
        lead = Monster("exp-lead", "grass-leaf-dart"); reserve = Monster("exp-reserve", "grass-leaf-dart");
        enemy = Monster("exp-enemy", "grass-leaf-dart"); enemy.MaxHp = 1000; enemy.Attack = 1;
        var stats = new MonsterStats(120, 12, 3, 0);
        var battle = new BattleState(lead, enemy, false, 72, leadLevel, 1, playerStats: stats);
        battle.ConfigurePlayerParty(new[] { new BattlePartyMember(lead, leadLevel, 120, stats, battle.Skills),
            new BattlePartyMember(reserve, reserveLevel, 120, stats, new[] { BattleSkills.Find("grass-leaf-dart") }) });
        return battle;
    }

    private static void ExperienceChecks()
    {
        var battle = Party(out var lead, out var reserve, out var enemy);
        battle.Attack(false);
        Require(BattleExperienceDistribution.Calculate(100, battle, new WorldProgress()).SequenceEqual(new[] { 80, 20 }),
            "40% party / 60% contribution must include an unused reserve");
        var saved = battle.CaptureSnapshot();
        var restored = BattleState.RestorePartySnapshot(saved, enemy, new[] { lead, reserve });
        Require(BattleExperienceDistribution.Calculate(113, restored, new WorldProgress()).SequenceEqual(
            BattleExperienceDistribution.Calculate(113, battle, new WorldProgress())), "EXP must survive reload");

        var capped = new WorldProgress(); capped.AddMonsterExperience(lead, MonsterGrowth.MaxExperience);
        Require(BattleExperienceDistribution.Calculate(100, battle, capped).SequenceEqual(new[] { 0, 100 }),
            "a capped sole contributor must not strand the contribution pool");
        capped = new WorldProgress(); capped.AddMonsterExperience(lead, MonsterGrowth.MaxExperience - 2);
        capped.AddMonsterExperience(reserve, MonsterGrowth.MaxExperience - 3);
        Require(BattleExperienceDistribution.Calculate(int.MaxValue, battle, capped).SequenceEqual(new[] { 2, 3 }),
            "capacity and arithmetic must hold for int.MaxValue rewards");

        battle = Party(out lead, out reserve, out enemy, 30, 10);
        Require(BattleExperienceDistribution.Calculate(300, battle, new WorldProgress()).SequenceEqual(new[] { 100, 200 }),
            "catch-up doubles weight inside an unchanged pool");
        saved = battle.CaptureSnapshot();
        foreach (var member in saved.playerParty) { member.meaningfulActions = 1; member.damageDealt = 10; }
        restored = BattleState.RestorePartySnapshot(saved, enemy, new[] { lead, reserve });
        Require(BattleExperienceDistribution.Calculate(300, restored, new WorldProgress()).SequenceEqual(new[] { 100, 200 }),
            "catch-up must also affect contribution weights");
        battle = Party(out lead, out reserve, out enemy, 99, 1);
        Require(BattleExperienceDistribution.Calculate(300, battle, new WorldProgress()).SequenceEqual(new[] { 100, 200 }),
            "even the widest level gap must cap catch-up at 2x");
        battle = Party(out lead, out reserve, out enemy, 100, 15);
        Require(BattleExperienceDistribution.Calculate(100, battle, new WorldProgress()).SequenceEqual(new[] { 0, 100 }),
            "a frozen max-level member cannot receive experience even before progress catches up");

        battle = Party(out lead, out reserve, out enemy);
        Require(BattleExperienceDistribution.Calculate(7, battle, new WorldProgress()).SequenceEqual(new[] { 4, 3 }),
            "small remainders must be stable in party order");
        saved = battle.CaptureSnapshot(); saved.playerParty[0].meaningfulActions = 1; saved.playerParty[0].damageDealt = 10;
        saved.playerParty[1].damageReceived = 29;
        restored = BattleState.RestorePartySnapshot(saved, enemy, new[] { lead, reserve });
        Require(BattleExperienceDistribution.Calculate(100, restored, new WorldProgress())[1] == 20, "trivial defence earns only the party share");
        saved.playerParty[1].damageReceived = 30;
        restored = BattleState.RestorePartySnapshot(saved, enemy, new[] { lead, reserve });
        Require(BattleExperienceDistribution.Calculate(100, restored, new WorldProgress())[1] > 20, "substantial defence earns contribution credit");

        var four = new[] { lead, reserve, Monster("exp-third", "grass-leaf-dart"), Monster("exp-fourth", "grass-leaf-dart") };
        var partyStats = new MonsterStats(120, 12, 3, 0);
        battle = new BattleState(lead, enemy, false, 72, 15, 1, playerStats: partyStats);
        battle.ConfigurePlayerParty(four.Select(member => new BattlePartyMember(member, 15, 120, partyStats,
            new[] { BattleSkills.Find("grass-leaf-dart") })).ToArray());
        saved = battle.CaptureSnapshot(); int[] dealt = { 60, 30, 10, 0 };
        for (int i = 0; i < four.Length; i++) { saved.playerParty[i].damageDealt = dealt[i]; saved.playerParty[i].meaningfulActions = dealt[i] > 0 ? 1 : 0; }
        restored = BattleState.RestorePartySnapshot(saved, enemy, four);
        Require(BattleExperienceDistribution.Calculate(1000, restored, new WorldProgress()).SequenceEqual(new[] { 460, 280, 160, 100 }),
            "four companions must receive the distinct shared and 60/30/10 contribution pools");

        // Different capped recipients, contribution mixes and reward sizes exercise redistribution rather than
        // merely restating the percentage formula. Totals must equal the available pool and no recipient overflows.
        var random = new Random(8721);
        for (int i = 0; i < 400; i++)
        {
            battle = Party(out lead, out reserve, out enemy, random.Next(1, 100), random.Next(1, 100));
            saved = battle.CaptureSnapshot();
            foreach (var member in saved.playerParty)
            {
                member.meaningfulActions = random.Next(0, 2); member.damageDealt = random.Next(0, 10000);
                member.damageReceived = random.Next(0, 200); member.healingPerformed = random.Next(0, 200);
            }
            restored = BattleState.RestorePartySnapshot(saved, enemy, new[] { lead, reserve });
            var progress = new WorldProgress();
            int firstCapacity = random.Next(0, 5000), secondCapacity = random.Next(0, 5000);
            progress.AddMonsterExperience(lead, MonsterGrowth.MaxExperience - firstCapacity);
            progress.AddMonsterExperience(reserve, MonsterGrowth.MaxExperience - secondCapacity);
            int reward = i % 20 == 0 ? int.MaxValue : random.Next(0, 20000);
            var awards = BattleExperienceDistribution.Calculate(reward, restored, progress);
            Require(awards[0] >= 0 && awards[0] <= firstCapacity && awards[1] >= 0 && awards[1] <= secondCapacity,
                "randomized EXP capacity invariant " + i);
            Require((long)awards[0] + awards[1] == Math.Min((long)reward, (long)firstCapacity + secondCapacity),
                "randomized EXP pool conservation " + i);
        }
    }

    private static BattleState AiBattle(int seed, int tier, out MonsterDefinition player, out MonsterDefinition enemy, params string[] moves)
    {
        player = Monster("ai-player", "grass-leaf-dart"); enemy = Monster("ai-enemy", moves);
        return new BattleState(player, enemy, true, seed, 50, 50,
            playerStats: new MonsterStats(1000, 20, 20, 0), enemyStats: new MonsterStats(1000, 100, 20, 0),
            difficultyTier: tier, enemyEquipment: moves.Select(BattleSkills.Find).ToArray());
    }

    private static BattleState Restore(BattleSnapshot state, MonsterDefinition player, MonsterDefinition enemy) =>
        BattleState.RestoreSnapshot(state, player, enemy, state.playerStats.Stats);

    private static void EnemyEquipmentChecks()
    {
        var move = BattleSkills.Find("grass-leaf-dart");
        var locked = BattleSkills.Find("grass-seed-lance");
        var retired = BattleSkillPipeline.Find("dark-hollow-curse");
        var player = Monster("equipment-player", move.Id);
        var enemy = Monster("equipment-enemy", move.Id, locked.Id, retired.Id);
        enemy.SkillUnlockLevels = new[] { 1, 5, 1 };

        foreach (var moves in new[] { new[] { locked }, new[] { retired }, new[] { BattleSkills.Find("unknown") }, new[] { move, move } })
        {
            bool rejected = false;
            try { _ = new BattleState(player, enemy, true, 7, 1, 1, enemyEquipment: moves); }
            catch (ArgumentException ex) when (ex.ParamName == "enemyEquipment") { rejected = true; }
            Require(rejected, "live enemy equipment rejects " + string.Join(", ", moves.Select(skill => skill?.Id ?? "unknown")));
        }

        var battle = new BattleState(player, enemy, true, 7, 1, 5, enemyEquipment: new[] { move, locked });
        Require(battle.EnemySkills.SequenceEqual(new[] { move, locked }), "enemy equipment accepts both attacks once learned");
    }

    private static void UtilityChecks()
    {
        const string debuff = "grass-thornbind", buff = "water-riptide-lance", drain = "dark-moonclaw-rend";
        var passiveUtility = typeof(BattleState).GetMethod("AttackStatUtility", BindingFlags.Instance | BindingFlags.NonPublic);
        double PassiveScore(BattleState state, string id, double landed) =>
            (double)passiveUtility.Invoke(state, new object[] { BattleSkills.Find(id), landed });
        var battle = AiBattle(9, 3, out var player, out var enemy, debuff, "grass-leaf-dart");
        Require(PassiveScore(battle, debuff, 1) > 0 && PassiveScore(battle, debuff, 0) == 0,
            "the AI values an available attack debuff only when its damage can reach HP");
        var state = battle.CaptureSnapshot();
        state.enemyMoves[0].uses = state.enemyMoves[1].uses = 0;
        Require(Restore(state, player, enemy).EnemyIntentSkill == null, "depleted moves fall back to Quick strike");

        battle = AiBattle(4, 4, out player, out enemy, buff, drain);
        state = battle.CaptureSnapshot();
        state.enemy.shield = 200; state.enemy.shieldTurns = 1;
        Require(PassiveScore(Restore(state, player, enemy), buff, 1) > 0, "an active shield leaves the buff slot available");
        state.enemy.statuses[(int)StatusKind.Guard] = 1;
        state.enemy.supportSkillId = buff;
        Require(PassiveScore(Restore(state, player, enemy), buff, 1) == 0, "an active buff removes the refresh bonus");
        state.enemyStats.hp = int.MaxValue;
        state.enemy.hp = int.MaxValue / 5;
        Require(Restore(state, player, enemy).EnemyIntentSkill?.Id == drain, "damage and draining recovery remain useful at saturated HP");

        battle = AiBattle(11, 3, out player, out enemy, "grass-leaf-dart");
        state = battle.CaptureSnapshot(); state.player.hp = 80;
        Require(Restore(state, player, enemy).EnemyIntentSkill == null && state.enemyMoves[0].uses > 0,
            "basic strike must beat a charged weak move when only the basic attack guarantees a knockout");

        battle = AiBattle(31, 3, out player, out enemy, "grass-leaf-dart", "psychic-orbitfall-breaker", buff);
        state = battle.CaptureSnapshot(); state.player.hp = 10; state.player.shield = 500; state.player.shieldTurns = 1; state.enemy.hp = 200;
        Require(Restore(state, player, enemy).EnemyIntentSkill.Id == "psychic-orbitfall-breaker", "shield break must see a real knockout behind a shield");

        var choices = new HashSet<string>();
        for (int seed = 0; seed < 64; seed++)
        {
            battle = AiBattle(seed, 2, out player, out enemy, "grass-leaf-dart", "grass-seed-lance");
            choices.Add(battle.EnemyIntentSkill?.Id ?? "basic"); state = battle.CaptureSnapshot();
            string intent = battle.EnemyIntent;
            for (int repeat = 0; repeat < 3; repeat++) Replan.Invoke(battle, null);
            Require(battle.EnemyIntent == intent && battle.CaptureSnapshot().randomPosition == state.randomPosition,
                "planning cannot reroll intent or advance combat RNG");
            var resumed = Restore(state, player, enemy);
            Require(resumed.EnemyIntent == intent, "new utility decisions must round-trip through snapshots");
            battle.Attack(false); resumed.Attack(false);
            Require(resumed.PlayerHp == battle.PlayerHp && resumed.EnemyHp == battle.EnemyHp &&
                resumed.CaptureSnapshot().randomPosition == battle.CaptureSnapshot().randomPosition,
                "post-reload battle outcomes and randomness must agree");
            Require(AiBattle(seed, 5, out player, out enemy, "grass-leaf-dart", "grass-seed-lance").EnemyIntentSkill?.Id != "grass-leaf-dart",
                "higher difficulty narrows the good-move band");
        }
        Require(choices.SetEquals(new[] { "grass-leaf-dart", "grass-seed-lance", "basic" }), "weighted choices must vary across seeds");
        battle = AiBattle(7, 2, out player, out enemy, "grass-leaf-dart", "grass-seed-lance");
        state = battle.CaptureSnapshot(); state.rules.useUtilityTactics = false;
        Require(Restore(state, player, enemy).EnemyIntentSkill.Id == "grass-seed-lance", "old snapshots retain previous scoring");
        Require(!Restore(state, player, enemy).CaptureSnapshot().rules.useUtilityTactics, "old utility flag remains false after reload");
    }

    public static void RunDamageSimulation()
    {
        string[] ids = { "leafkit", "rillkit", "flampio", "zephyrlynx", "sparkit", "grovetort", "prismcrest", "divine-cometantler" };
        var monsters = ids.Select(LoadAuthoredMonster).ToArray();
        foreach (int level in new[] { 3, 15, 40, 70, 100 })
        {
            int wins = 0, stalls = 0; var turns = new List<int>();
            foreach (var player in monsters)
            foreach (var enemy in monsters)
            foreach (var strategy in new[] { EnemyStrategy.Balanced, EnemyStrategy.Aggressive, EnemyStrategy.Guardian })
            for (int seed = 0; seed < 8; seed++)
            {
                int budget = MonsterGrowth.PointBudget(level, Math.Max(1, player.EvolutionFront.Length));
                var allocation = new StatAllocation { Offence = budget * 35 / 100, Defence = budget * 25 / 100, Critical = budget / 10 };
                allocation.Hp = budget - allocation.Offence - allocation.Defence - allocation.Critical;
                var stats = MonsterStats.For(player, level, allocation);
                var equipment = EnemyLoadouts.For(player, level, stats, seed, EnemyStrategy.Balanced);
                int tier = level < 15 ? 0 : level < 40 ? 2 : level < 70 ? 3 : level < 100 ? 4 : 5;
                var battle = new BattleState(player, enemy, true, seed, level, level, playerStats: stats,
                    equippedSkills: equipment, enemyStats: GameBalance.Current.EnemyStats(enemy, level, strategy, tier),
                    strategy: strategy, difficultyTier: tier);
                while (!battle.IsOver && battle.TurnNumber < 60)
                {
                    int best = -1, damage = 0;
                    for (int skill = 0; skill < battle.Skills.Count; skill++)
                        if (battle.CanUseSkill(skill) && battle.PreviewSkillDamage(skill) > damage)
                        { best = skill; damage = battle.PreviewSkillDamage(skill); }
                    if (best < 0) battle.Attack(false); else battle.TryUseSkill(best);
                }
                turns.Add(battle.TurnNumber); if (battle.Victory) wins++; if (!battle.IsOver) stalls++;
            }
            turns.Sort();
            Console.WriteLine("DAMAGE_STUDY level=" + level + " battles=" + turns.Count + " median=" + turns[turns.Count / 2] +
                " p90=" + turns[(int)(turns.Count * .9)] + " winPercent=" + (100.0 * wins / turns.Count).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                " stalled60=" + stalls);
        }
    }

    private static MonsterDefinition LoadAuthoredMonster(string id)
    {
        string text = File.ReadAllText(Path.Combine("Assets", "_Aevareth_Monster_Realm", "Data", "Adventure", "Monsters", id + ".asset"));
        int Field(string name, int fallback = 0)
        { var match = Regex.Match(text, "(?m)^  " + name + ": (\\d+)"); return match.Success ? int.Parse(match.Groups[1].Value) : fallback; }
        var skills = Regex.Match(text, @"(?m)^  SkillProgression:\r?\n((?:  - [^\r\n]+\r?\n)+)").Groups[1].Value
            .Split('\n').Where(line => line.StartsWith("  - ", StringComparison.Ordinal)).Select(line => line.Substring(4).Trim()).ToArray();
        var monster = Monster(id, skills);
        monster.MaxHp = Field("MaxHp", 60); monster.Attack = Field("Attack", 12); monster.Defence = Field("Defence", 6);
        monster.CritPercent = Field("CritPercent", 5); monster.Element = (MapElement)Field("Element"); monster.Kind = (MonsterKind)Field("Kind");
        monster.Passive = (PassiveKind)Field("Passive");
        monster.EvolutionHpPercent = Field("EvolutionHpPercent");
        monster.EvolutionDefencePercent = Field("EvolutionDefencePercent");
        monster.EvolutionCriticalPoints = Field("EvolutionCriticalPoints");
        var levels = Regex.Match(text, "(?m)^  SkillUnlockLevels: ([0-9a-f]+)");
        monster.SkillUnlockLevels = levels.Success ? Enumerable.Range(0, levels.Groups[1].Value.Length / 8)
            .Select(i => BitConverter.ToInt32(Convert.FromHexString(levels.Groups[1].Value.Substring(i * 8, 8)), 0)).ToArray() : Array.Empty<int>();
        int forms = Regex.Matches(Regex.Match(text, @"(?m)^  EvolutionFront:\r?\n((?:  - [^\r\n]+\r?\n)+)").Groups[1].Value, "fileID").Count;
        monster.EvolutionFront = new Sprite[Math.Max(1, forms)];
        return monster;
    }
}
