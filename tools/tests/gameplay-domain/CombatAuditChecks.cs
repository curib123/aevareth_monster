using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

internal static class CombatAuditChecks
{
    private static int _checks;

    public static void Run()
    {
        _checks = 0;
        DoubleKnockouts();
        ExperienceOrder();
        ConditionAndReflectionCredit();
        string directory = Path.Combine(Path.GetTempPath(), "AevarethCombatAudit", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            DoubleKnockoutTransaction(Path.Combine(directory, "reflection.json"), false);
            DoubleKnockoutTransaction(Path.Combine(directory, "burn.json"), true);
        }
        finally { Directory.Delete(directory, true); }
        Console.WriteLine("PASS combat audit: " + _checks + " knockout, EXP order, support and transaction assertions.");
        CombatInteractionChecks.Run();
    }

    private static void Check(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException("Combat audit: " + message);
    }

    private static MonsterDefinition Monster(string id, params string[] moves)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
        monster.Id = monster.DisplayName = id;
        monster.MaxHp = 1000; monster.Attack = 100; monster.Defence = 0; monster.CritPercent = 0;
        monster.SkillProgression = moves.Length > 0 ? moves : new[] { "grass-leaf-dart" };
        monster.SkillUnlockLevels = Enumerable.Repeat(1, monster.SkillProgression.Length).ToArray();
        return monster;
    }

    private static void ArrangeDoubleKnockout(BattleSnapshot state, bool burn)
    {
        state.player.hp = burn ? state.playerStats.hp / 20 + 1 : 10;
        state.enemy.hp = burn ? state.enemyStats.hp / 20 + 1 : 20;
        state.playerStats.critical = state.enemyStats.critical = 0;
        state.playerStats.defence = state.enemyStats.defence = 0;
        if (burn)
        {
            state.playerStats.offence = state.enemyStats.offence = 1;
            state.player.condition = state.enemy.condition = (int)ElementalCondition.Burn;
            state.player.conditionTurns = state.enemy.conditionTurns = 2;
        }
        else
        {
            state.playerStats.offence = 100;
            state.enemy.shield = 50; state.enemy.shieldTurns = 2; state.enemy.shieldReflect = 30;
        }
        state.playerParty[0].fighter = state.player.Copy();
        state.playerParty[0].stats = state.playerStats.Copy();
        state.enemyTeam[0].fighter = state.enemy.Copy();
        state.enemyTeam[0].stats = state.enemyStats.Copy();
    }

    private static void DoubleKnockouts()
    {
        var lead = Monster("knockout-lead"); var reserve = Monster("knockout-reserve");
        var enemy = Monster("knockout-enemy"); var enemyReserve = Monster("knockout-enemy-reserve");
        var catalog = new[] { lead, reserve, enemy, enemyReserve };
        var stats = new MonsterStats(1000, 100, 0, 0);
        var skills = new[] { BattleSkills.Find("grass-leaf-dart") };
        foreach (bool burn in new[] { false, true })
        foreach (bool playerReserve in new[] { false, true })
        foreach (bool trainerReserve in new[] { false, true })
        foreach (bool legacy in new[] { false, true })
        {
            var battle = new BattleState(lead, enemy, true, 123, 50, 50,
                playerStats: stats, enemyStats: stats, equippedSkills: skills, enemyEquipment: skills);
            var party = new[] { new BattlePartyMember(lead, 50, 1000, stats, skills), new BattlePartyMember(reserve, 50, 1000, stats, skills) };
            battle.ConfigurePlayerParty(party.Take(playerReserve ? 2 : 1).ToArray());
            var team = new[] { new BattleEnemyMember(enemy, 50, stats, battle.EnemySkillSeed, skills: skills),
                new BattleEnemyMember(enemyReserve, 50, stats, 42, skills: skills) };
            battle.ConfigureTrainerTeam(team.Take(trainerReserve ? 2 : 1).ToArray());
            var state = battle.CaptureSnapshot();
            if (legacy) { state.rules.version = 2; state.rules.useUtilityTactics = false; state.rules.divineCaptureProtection = false; }
            ArrangeDoubleKnockout(state, burn);
            Check(state.IsValid, "double-knockout arrangement must be a valid accepted checkpoint");
            battle = BattleState.RestorePartySnapshot(state, enemy, catalog);
            battle.Attack(false);
            Check(battle.PlayerHp == 0 && battle.GetEnemyTeamMember(0).Hp == 0, "both original fighters faint");
            Check(burn ? battle.LastPlayerBurnDamage > 0 && battle.LastEnemyBurnDamage > 0 : battle.LastPlayerReflected == 10,
                "the expected resolved damage source causes the knockout");
            if (!trainerReserve)
            {
                Check(battle.IsOver && battle.Victory && !battle.NeedsPlayerReplacement, "final-enemy mutual knockout keeps victory");
                continue;
            }
            Check(battle.ActiveEnemyIndex == 1, "trainer advances exactly once");
            if (!playerReserve)
            {
                Check(battle.IsOver && !battle.Victory, "no player reserve means defeat against the next opponent");
                continue;
            }
            Check(!battle.IsOver && battle.NeedsPlayerReplacement, "both reserve teams require a player replacement");
            var checkpoint = battle.CaptureSnapshot();
            Check(checkpoint.IsValid, "double knockout must produce a resumable checkpoint");
            var resumed = BattleState.RestorePartySnapshot(checkpoint, enemy, catalog);
            Check(resumed.NeedsPlayerReplacement && resumed.ActiveEnemyIndex == 1, "resume retains both knockout decisions");
            int turn = resumed.TurnNumber, hp = resumed.GetPartyMember(1).Hp;
            Check(resumed.TrySwitchPlayer(1), "healthy reserve replaces fainted player");
            Check(resumed.TurnNumber == turn && resumed.PlayerHp == hp && !resumed.LastEnemyActed,
                "forced replacement costs no turn and grants no extra enemy attack");
            Check(resumed.CaptureSnapshot().IsValid, "replacement remains checkpointable");
        }
    }

    private static BattleState WonExperienceBattle(bool weakLead, int strongLevel, int enemyLevel, bool resume)
    {
        var weak = Monster("experience-weak"); var strong = Monster("experience-strong"); var enemy = Monster("experience-enemy");
        var weakStats = new MonsterStats(100, 1, 0, 0); var strongStats = new MonsterStats(1000, 100, 0, 0);
        var enemyStats = new MonsterStats(200, 1, 0, 0); var skills = new[] { BattleSkills.Find("grass-leaf-dart") };
        var battle = new BattleState(weakLead ? weak : strong, enemy, false, 123, weakLead ? 1 : strongLevel, enemyLevel,
            playerStats: weakLead ? weakStats : strongStats, enemyStats: enemyStats,
            equippedSkills: skills, enemyEquipment: skills, difficultyTier: 3);
        var low = new BattlePartyMember(weak, 1, 100, weakStats, skills);
        var high = new BattlePartyMember(strong, strongLevel, 1000, strongStats, skills);
        battle.ConfigurePlayerParty(weakLead ? new[] { low, high } : new[] { high, low });
        if (weakLead) Check(battle.TrySwitchPlayer(1), "weak lead can switch to the carrier");
        if (resume) battle = BattleState.RestorePartySnapshot(battle.CaptureSnapshot(), enemy, new[] { weak, strong, enemy });
        while (!battle.IsOver && battle.TurnNumber < 10) battle.Attack(false);
        Check(battle.Victory, "controlled carrier battle must finish");
        return battle;
    }

    private static void ExperienceOrder()
    {
        foreach (int enemyLevel in new[] { 20, 50, 100 })
        foreach (int strongLevel in new[] { 50, 100 })
        {
            var first = WonExperienceBattle(false, strongLevel, enemyLevel, false);
            var reordered = WonExperienceBattle(true, strongLevel, enemyLevel, false);
            var resumed = WonExperienceBattle(true, strongLevel, enemyLevel, true);
            int reward = BattleExperienceDistribution.EncounterReward(first, NodeTrigger.Wild);
            Check(reward == BattleExperienceDistribution.EncounterReward(reordered, NodeTrigger.Wild), "party ordering cannot inflate EXP");
            Check(reward == BattleExperienceDistribution.EncounterReward(resumed, NodeTrigger.Wild), "reload preserves the same budget");
            Check(reward == MonsterGrowth.RewardExperience(enemyLevel, false, false, strongLevel, 3), "strongest accepted level controls the pool");
            Check(BattleExperienceDistribution.Calculate(reward, reordered, new WorldProgress()).Sum() == reward, "distribution retains the fixed budget");
        }
    }

    private static BattleState SupportBattle(string skillId, int seed, out MonsterDefinition[] catalog)
    {
        var lead = Monster("support-lead", skillId); var reserve = Monster("support-reserve"); var enemy = Monster("support-enemy");
        var stats = new MonsterStats(1000, 10, 0, 0); var enemyStats = new MonsterStats(2000, 1, 0, 0);
        var skill = BattleSkills.Find(skillId); var attack = BattleSkills.Find("grass-leaf-dart");
        var battle = new BattleState(lead, enemy, false, seed, 50, 50, playerStats: stats, enemyStats: enemyStats,
            equippedSkills: new[] { skill }, enemyEquipment: new[] { attack });
        battle.ConfigurePlayerParty(new[] { new BattlePartyMember(lead, 50, 1000, stats, new[] { skill }),
            new BattlePartyMember(reserve, 50, 1000, stats, new[] { attack }) });
        catalog = new[] { lead, reserve, enemy };
        return battle;
    }

    private static void ConditionAndReflectionCredit()
    {
        const string condition = "water-waterlogged-drag";
        var battle = SupportBattle(condition, 1, out var catalog);
        Check(battle.TryUseSkill(0) && battle.EnemyCondition == ElementalCondition.Soaked, "Waterlogged Drag actually applies");
        Check(battle.GetPartyContribution(0).SupportActions == 1 && battle.GetPartyContribution(0).MeaningfulActions == 1,
            "one cast credits its condition alongside its damage");
        battle = BattleState.RestorePartySnapshot(battle.CaptureSnapshot(), catalog[2], catalog);
        Check(battle.GetPartyContribution(0).SupportActions == 1, "condition contribution survives reload");
        Check(battle.TryUseSkill(0) && battle.LastPlayerDebuffApplied == true, "the same condition can be refreshed normally");
        Check(battle.GetPartyContribution(0).SupportActions == 1 && battle.GetPartyContribution(0).MeaningfulActions == 2,
            "repeated hits still count as damage without farming extra support credit");
        Check(battle.TrySwitchPlayer(1), "support caster can leave the field"); battle.Attack(false);
        int[] shares = BattleExperienceDistribution.Calculate(100, battle, new WorldProgress());
        Check(shares[0] > 20 && shares.Sum() == 100, "successful support earns more than the inactive party share without creating EXP");

        battle = SupportBattle(condition, 1, out catalog);
        var state = battle.CaptureSnapshot(); state.enemy.shield = 100; state.enemy.shieldTurns = 2;
        battle = BattleState.RestorePartySnapshot(state, catalog[2], catalog);
        Check(battle.TryUseSkill(0) && battle.EnemyCondition == ElementalCondition.None, "shield blocks the condition");
        Check(battle.GetPartyContribution(0).SupportActions == 0 &&
            battle.GetPartyContribution(0).DamageDealt == 0 && battle.GetPartyContribution(0).DamageToShield > 0 &&
            battle.GetPartyContribution(0).MeaningfulActions == 1,
            "a fully blocked attack earns shield damage credit without support credit");

        int resistedSeed = Enumerable.Range(0, 1000).First(seed => new Random(seed).NextDouble() >= .65);
        battle = SupportBattle(condition, resistedSeed, out catalog);
        Check(battle.TryUseSkill(0) && battle.LastPlayerDebuffApplied == false, "application roll can resist Soaked");
        Check(battle.GetPartyContribution(0).SupportActions == 0 && battle.GetPartyContribution(0).DamageDealt > 0,
            "a failed condition grants damage credit only");

        battle = SupportBattle("water-waterlogged-drag", 1, out catalog);
        Check(battle.TryUseSkill(0) && battle.EnemyCondition == ElementalCondition.Soaked, "damaging condition actually applies");
        Check(battle.GetPartyContribution(0).SupportActions == 1 && battle.GetPartyContribution(0).DamageDealt > 0,
            "mixed damage and condition skills retain both resolved outcomes");

        battle = SupportBattle("fire-ember-mantle", 1, out catalog);
        state = battle.CaptureSnapshot(); state.enemyStats.offence = 100;
        battle = BattleState.RestorePartySnapshot(state, catalog[2], catalog);
        Check(battle.TryUseSkill(0) && battle.LastEnemyReflected > 0, "enemy attack triggers a real reflected hit");
        Check(battle.GetPartyContribution(0).DamageDealt == battle.LastEnemyReflected, "reflection damage belongs to the shielding fighter");
        Check(BattleExperienceDistribution.Calculate(100, battle, new WorldProgress()).Sum() == 100, "reflection credit stays inside the reward pool");
    }

    private static void DoubleKnockoutTransaction(string path, bool burn)
    {
        var hero = Monster("transaction-hero"); var reserve = Monster("transaction-reserve");
        var enemy = Monster("transaction-enemy"); var enemyReserve = Monster("transaction-enemy-reserve");
        var catalog = new[] { hero, reserve, enemy, enemyReserve };
        var map = ScriptableObject.CreateInstance<MapDefinition>(); map.Id = "transaction-map"; map.EncounterPool = new[] { enemy, enemyReserve };
        map.Nodes = new[] { new MapNodeDefinition { Id = "trainer", Trigger = NodeTrigger.Trainer, TrainerMonster = enemy,
            FixedMonster = enemy, StandaloneGameplay = true, Level = 50,
            TrainerTeam = new[] { new TrainerTeamMember { Monster = enemy, Level = 50 }, new TrainerTeamMember { Monster = enemyReserve, Level = 50 } } } };
        int experience = MonsterGrowth.ExperienceForLevel(50);
        File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":7,\"activeMonsterId\":\"transaction-hero\"," +
            "\"equippedMonsterIds\":[\"transaction-hero\",\"transaction-reserve\"],\"capturedMonsterIds\":[\"transaction-reserve\"]," +
            "\"monsterExperience\":[{\"monsterId\":\"transaction-hero\",\"experience\":" + experience + "}," +
            "{\"monsterId\":\"transaction-reserve\",\"experience\":" + experience + "}]}");
        var world = new WorldSession(path); Check(world.LastError.Length == 0, world.LastError);
        world.SelectMap(map); Check(world.VisitNode(map, "trainer", 0) == NodeVisitResult.Battle, world.LastError);
        var battle = world.CreateBattle(hero.Id, catalog, 123);
        var state = battle.CaptureSnapshot(); ArrangeDoubleKnockout(state, burn);
        Check(state.IsValid, "transaction starts from an accepted state");
        battle.PublishTransaction(BattleState.RestorePartySnapshot(state, enemy, catalog));
        Check(world.TryBattleAttack(battle), "double-knockout turn must commit: " + world.LastError);
        Check(battle.NeedsPlayerReplacement && world.Progress.PendingItemBattle?.IsValid == true, "transaction saves the required replacement");
        var loaded = new WorldSession(path); Check(loaded.LastError.Length == 0, loaded.LastError);
        Check(loaded.TryResumeItemBattle(new[] { map }, catalog, hero.Id), loaded.LastError);
        battle = loaded.CreateBattle(hero.Id, catalog, 999);
        Check(battle.NeedsPlayerReplacement && battle.ActiveEnemyIndex == 1, "disk reload preserves the intermediate trainer state");
        int turn = battle.TurnNumber;
        Check(loaded.TrySwitchBattleMonster(battle, 1, "forced-reserve", turn), loaded.LastError);
        Check(battle.TurnNumber == turn && !battle.NeedsPlayerReplacement, "saved forced replacement does not advance the turn");
    }
}
