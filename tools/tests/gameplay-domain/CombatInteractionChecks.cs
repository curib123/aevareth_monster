using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

internal static class CombatInteractionChecks
{
    private static int _checks;

    public static void Run()
    {
        _checks = 0;
        PoisonOwnership();
        PrismReceipts();
        EnemyComboCheckpoint();
        Console.WriteLine("PASS combat interactions: " + _checks + " Poison, Prism and enemy combo checkpoint assertions.");
    }

    private static void EnemyComboCheckpoint()
    {
        var player = Monster("combo-target", MapElement.Grass, "grass-leaf-dart");
        var enemy = Monster("combo-caster", MapElement.Electric, "electric-lightning-dash");
        enemy.SkillProgression = new[] { "electric-lightning-dash", "electric-chainspark-lash",
            "electric-voltstride-knee", "electric-faraday-lattice", "grass-thornbind" };
        enemy.SkillUnlockLevels = new[] { 80, 15, 65, 45, 10 };
        var playerStats = new MonsterStats(1000, 20, 20, 0);
        var battle = new BattleState(player, enemy, true, 11, 80, 80, playerStats: playerStats,
            enemyStats: new MonsterStats(1000, 80, 20, 0), strategy: EnemyStrategy.Controller, difficultyTier: 5);
        battle.Attack(false);
        Check(battle.PlayerCondition == ElementalCondition.Shock, "advanced Controller sets up Shock");
        var checkpoint = battle.CaptureSnapshot();
        var resumed = BattleState.RestoreSnapshot(checkpoint, player, enemy, playerStats);
        Check(resumed.EnemyIntentSkill?.Id == "electric-voltstride-knee", "accepted checkpoint retains the legal payoff");
        resumed.Attack(false);
        Check(resumed.LastEnemyCombo && resumed.PlayerCondition == ElementalCondition.None, "resumed payoff consumes Shock");
        Check(resumed.CaptureSnapshot().enemyMoves.Single(move => move.id == "electric-voltstride-knee").uses ==
            BattleSkills.Find("electric-voltstride-knee").MaxUses - 1, "payoff spends exactly one charge after reload");
    }

    internal static void PoisonOwnership()
    {
        var poison = new[] { BattleSkills.Find("poison-venomglass-dart") };
        var attack = new[] { BattleSkills.Find("grass-leaf-dart") };
        var first = Monster("poison-first", MapElement.Poison, poison[0].Id);
        var second = Monster("poison-second", MapElement.Poison, poison[0].Id);
        var enemy = Monster("poison-target", MapElement.Grass, attack[0].Id);
        var catalog = new[] { first, second, enemy };
        var stats = new MonsterStats(10000, 100, 0, 0);
        foreach (bool refreshSucceeds in new[] { false, true })
        foreach (bool reloadBefore in new[] { false, true })
        foreach (bool reloadAfter in new[] { false, true })
        {
            var battle = new BattleState(first, enemy, false, refreshSucceeds ? 1 : 7, 50, 50,
                playerStats: stats, enemyStats: new MonsterStats(10000, 1, 0, 0), equippedSkills: poison, enemyEquipment: attack);
            battle.ConfigurePlayerParty(new[] { new BattlePartyMember(first, 50, stats.MaxHp, stats, poison),
                new BattlePartyMember(second, 50, stats.MaxHp, stats, poison) });
            Check(battle.TryUseSkill(0) && battle.LastPlayerDebuffApplied == true, "first caster applies Poison");
            Check(battle.CaptureSnapshot().enemyPoisonOwnerIndex == 0, "initial Poison belongs to its caster");
            Check(battle.TrySwitchPlayer(1), "second caster enters");
            if (reloadBefore) battle = BattleState.RestorePartySnapshot(battle.CaptureSnapshot(), enemy, catalog);
            int firstBefore = battle.GetPartyContribution(0).DamageDealt;
            Check(battle.TryUseSkill(0) && battle.LastPlayerDebuffApplied == refreshSucceeds, "deterministic refresh result");
            Check(battle.LastPlayerPoisonDamage > 0 && battle.GetPartyContribution(0).DamageDealt - firstBefore == battle.LastPlayerPoisonDamage,
                "Poison already present on the refresh hit still credits its original caster");
            var checkpoint = battle.CaptureSnapshot();
            Check(checkpoint.IsValid, "refresh produces an accepted checkpoint");
            int owner = refreshSucceeds ? 1 : 0;
            Check(checkpoint.enemyPoisonOwnerIndex == owner, "only a successful refresh transfers Poison ownership");
            Check(battle.GetStatusHits(true, StatusKind.Poison) == (refreshSucceeds ? 3 : 2), "application and hit duration stay unchanged");
            if (reloadAfter) battle = BattleState.RestorePartySnapshot(checkpoint, enemy, catalog);
            firstBefore = battle.GetPartyContribution(0).DamageDealt;
            int secondBefore = battle.GetPartyContribution(1).DamageDealt;
            battle.Attack(false);
            Check(battle.LastPlayerPoisonDamage > 0, "next attack resolves real Poison damage");
            Check(battle.GetPartyContribution(0).DamageDealt - firstBefore == (owner == 0 ? battle.LastPlayerPoisonDamage : 0),
                "original caster keeps future Poison credit after a resisted refresh, including reload");
            Check(battle.GetPartyContribution(1).DamageDealt - secondBefore == battle.LastPlayerDamage + (owner == 1 ? battle.LastPlayerPoisonDamage : 0),
                "new caster earns direct damage and only successfully refreshed Poison");
            Check(BattleExperienceDistribution.Calculate(1000, battle, new WorldProgress()).Sum() == 1000, "ownership never expands the EXP pool");
        }
    }

    internal static void PrismReceipts()
    {
        string directory = Path.Combine(Path.GetTempPath(), "AevarethPrismReceipts", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (bool captured in new[] { false, true })
            foreach (bool legacy in new[] { false, true })
                PrismReceipt(Path.Combine(directory, captured + "-" + legacy + ".json"), captured, legacy);
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void PrismReceipt(string path, bool captured, bool legacy)
    {
        var hero = Monster("receipt-hero", MapElement.Grass, "grass-leaf-dart");
        var enemy = Monster("receipt-target", MapElement.Grass, "grass-leaf-dart");
        enemy.Attack = 1; enemy.Kind = MonsterKind.Divine;
        var catalog = new[] { hero, enemy };
        var map = ScriptableObject.CreateInstance<MapDefinition>(); map.Id = "receipt-map"; map.EncounterPool = new[] { enemy };
        map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, FixedMonster = enemy,
            StandaloneGameplay = true, RequiresCapture = true } };
        string prismId = ItemIds.Prism(MapElement.Grass), token = "prism-retry";
        File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":7,\"activeMonsterId\":\"receipt-hero\"," +
            "\"inventory\":[{\"itemId\":\"" + prismId + "\",\"count\":3}]}");
        var world = new WorldSession(path); world.SelectMap(map);
        Check(world.VisitNode(map, "wild", 0) == NodeVisitResult.Battle, world.LastError);
        int seed = captured ? Enumerable.Range(0, 10000).First(value => new Random(value).NextDouble() < .01) : 0;
        var battle = world.CreateBattle(hero.Id, catalog, seed);
        int turn = battle.TurnNumber;
        string operation = "battle-item:" + prismId + ":" + world.Encounter.InstanceId + ":" + turn + ":-1";
        Check(world.TryCapturePrism(battle, prismId, token, turn), world.LastError);
        Check(battle.Captured == captured && battle.IsOver == captured, "seeded capture outcome");
        Check(world.Progress.FindCommerceReceipt(token, out string recorded) && recorded == operation, "Prism uses the canonical battle-item receipt");
        int acceptedTurn = battle.TurnNumber, acceptedHp = battle.PlayerHp;
        string acceptedDocument = File.ReadAllText(path);
        Check(world.TryCapturePrism(battle, prismId, token, turn), "exact accepted Prism request retries: " + world.LastError);
        Check(!world.TryCapturePrism(battle, prismId, token, turn + 1), "a receipt cannot confirm another turn");
        Check(!world.TryCapturePrism(battle, ItemIds.Prism(MapElement.Fire), token, turn), "a receipt cannot confirm another Prism");
        Check(world.TryCapturePrism(battle, prismId, token, turn) && world.LastError.Length == 0, "valid retry clears the previous rejection");
        Check(battle.TurnNumber == acceptedTurn && battle.PlayerHp == acceptedHp, "retries do not repeat a turn or enemy response");
        Check(world.Progress.GetItemCount(prismId) == 2 && File.ReadAllText(path) == acceptedDocument, "retries do not consume another Prism or save again");

        if (legacy)
        {
            operation = operation.Substring(0, operation.Length - 3);
            File.WriteAllText(path, acceptedDocument.Replace(recorded, operation));
        }
        var loaded = new WorldSession(path);
        Check(loaded.LastError.Length == 0 && loaded.Progress.FindCommerceReceipt(token, out recorded) && recorded == operation,
            "canonical and legacy receipts load without a save-format change");
        Check(loaded.Progress.GetItemCount(prismId) == 2 && loaded.Progress.GetDivineCaptureFailures(enemy.Id) == (captured ? 0 : 1),
            "saved inventory and capture protection reflect exactly one attempt");
        if (captured)
        {
            Check(loaded.Progress.CapturedMonsterIds.Contains(enemy.Id) && loaded.Progress.PendingItemBattle == null, "terminal capture persists once");
            return;
        }
        Check(loaded.TryResumeItemBattle(new[] { map }, catalog, hero.Id), loaded.LastError);
        var resumed = loaded.CreateBattle(hero.Id, catalog, 999);
        int randomPosition = resumed.CaptureSnapshot().randomPosition;
        acceptedDocument = File.ReadAllText(path);
        Check(loaded.TryCapturePrism(resumed, prismId, token, turn), "saved exact receipt retries: " + loaded.LastError);
        Check(!loaded.TryCapturePrism(resumed, prismId, "stale-unused-request", turn), "unaccepted old turn stays invalid");
        Check(!loaded.TryCapturePrism(resumed, prismId, token, turn + 1), "legacy compatibility remains tied to the original turn");
        Check(resumed.TurnNumber == acceptedTurn && resumed.PlayerHp == acceptedHp && resumed.CaptureSnapshot().randomPosition == randomPosition,
            "reload retry does not advance combat or RNG");
        Check(loaded.Progress.GetItemCount(prismId) == 2 && loaded.Progress.GetDivineCaptureFailures(enemy.Id) == 1 &&
            File.ReadAllText(path) == acceptedDocument, "reload retry preserves inventory, protection and save bytes");
    }

    private static MonsterDefinition Monster(string id, MapElement element, string move)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); monster.Id = monster.DisplayName = id; monster.Element = element;
        monster.MaxHp = 10000; monster.Attack = 100; monster.Defence = 0; monster.CritPercent = 0;
        monster.SkillProgression = new[] { move }; monster.SkillUnlockLevels = new[] { 1 };
        return monster;
    }

    private static void Check(bool condition, string message)
    { _checks++; if (!condition) throw new InvalidOperationException("Combat interactions: " + message); }
}
