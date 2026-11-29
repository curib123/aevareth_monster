using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

internal static class CollectionDomainChecks
{
    private static readonly DateTime Now = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc);
    private static int _checks;

    public static void Run()
    {
        _checks = 0;
        if (CommerceCatalog.Load() == null) Resources.Register(CommerceCatalog.ResourcePath, CommerceCatalog.CreateDefaults());
        string directory = Path.Combine(Path.GetTempPath(), "AevarethCollectionDomain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "world.json");
        try
        {
            CollectionLimits(path);
            DivineOwnership(path);
            Recovery(path);
            DrawTransactions(path);
            CodexClaims(path);
            Console.WriteLine("Collection/recovery/draw/Codex domain checks passed: " + _checks);
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void CollectionLimits(string path)
    {
        var catalog = Enumerable.Range(0, 7).Select(index => Monster("family-" + index)).ToArray();
        var world = Save(path, catalog.Skip(1).Take(4).Select(monster => monster.Id));
        Check(WorldSession.CollectionCapacity == 1000 && WorldSession.PartyCapacity == 4, "1000 family collection and four party slots");
        Check(world.CollectionCapacityError(catalog[5], catalog[0].Id, catalog) == "", "sixth same-element family is eligible");
        world = Save(path, Enumerable.Range(0, 999).Select(index => "legacy-" + index));
        Check(world.CollectionCapacityError(catalog[5], catalog[0].Id, catalog).Contains("full"), "starter and unknown saved families count toward capacity");
        Check(world.CollectionCapacityError(catalog[0], catalog[0].Id, catalog) == "", "an owned family needs no new collection slot");
        Check(world.Save(), "capacity save persists");
        Check(Open(path).Progress.CapturedMonsterIds.Count == 999, "capacity never discards saved ownership");
        world = Save(path, catalog.Skip(1).Select(monster => monster.Id));
        foreach (var monster in catalog.Skip(1).Take(3)) Check(world.TryEquipMonster(monster.Id, catalog[0].Id, catalog), "equip companion " + monster.Id);
        Check(!world.TryEquipMonster(catalog[4].Id, catalog[0].Id, catalog), "a fifth equipped family is still rejected");
    }

    private static void DivineOwnership(string path)
    {
        var starter = Monster("starter"); var divine = Monster("divine", MonsterKind.Divine);
        var wild = Monster("released-wild"); var seen = Monster("seen-divine", MonsterKind.Divine);
        var retired = Monster("retired-divine", MonsterKind.Divine); retired.IsRetired = true;
        var catalog = new[] { starter, divine, wild, seen, retired };
        var world = Save(path, new[] { divine.Id, wild.Id });
        string saved = File.ReadAllText(path);
        Check(!world.TryRemoveMonster(divine.Id, starter.Id, catalog), "Divine release rejected");
        Check(File.ReadAllText(path) == saved, "Divine release cannot mutate saved progress");
        Check(world.TryRemoveMonster(wild.Id, starter.Id, catalog), "ordinary companion release remains available");
        var skill = BattleSkills.ForElement(MapElement.Grass)[0];
        world = Save(path, Array.Empty<string>(), ",\"seenMonsterIds\":[\"seen-divine\"],\"monsterExperience\":[" +
            "{\"monsterId\":\"divine\",\"experience\":200},{\"monsterId\":\"released-wild\",\"experience\":200},{\"monsterId\":\"retired-divine\",\"experience\":200}]," +
            "\"monsterHealth\":[{\"monsterId\":\"divine\",\"hp\":11}],\"skillUses\":[{\"monsterId\":\"divine\",\"skillId\":\"" + skill.Id + "\",\"spent\":2}]");
        Check(world.TryUpdateRecovery(starter.Id, catalog), "legacy Divine recall persists");
        Check(world.Progress.CapturedMonsterIds.SequenceEqual(new[] { divine.Id }), "recall grants only acquired active Divine");
        Check(world.Progress.GetMonsterExperience(divine.Id) == 200 && world.Progress.GetMonsterHp(divine) == 11, "recall preserves experience and health");
        Check(world.Progress.GetSkillUses(divine.Id, skill) == skill.MaxUses - 2, "recall preserves skill uses");
        world = Open(path);
        Check(world.TryUpdateRecovery(starter.Id, catalog), "recall reload succeeds");
        Check(world.Progress.CapturedMonsterIds.Count == 1, "recall is idempotent across reload");
        saved = File.ReadAllText(path);
        Check(!world.TrySetMonsterSleeping(wild, true) && !world.TrySetMonsterSleeping(seen, false), "released and never-owned families cannot use sleep commands");
        Check(File.ReadAllText(path) == saved, "unowned recovery rejection leaves no save records");

        world = Save(path, Array.Empty<string>(), ",\"monsterExperience\":[{\"monsterId\":\"divine\",\"experience\":200}]");
        var original = world.Progress; saved = File.ReadAllText(path);
        File.Delete(path); Directory.CreateDirectory(path);
        Check(!world.TryUpdateRecovery(starter.Id, catalog), "failed recall save is rejected");
        Check(ReferenceEquals(world.Progress, original) && world.Progress.CapturedMonsterIds.Count == 0, "failed recall never publishes ownership");
        Directory.Delete(path); File.WriteAllText(path, saved);
        Check(world.TryUpdateRecovery(starter.Id, catalog), "failed recall can be retried");
    }

    private static void Recovery(string path)
    {
        var starter = Monster("starter"); var reserve = Monster("reserve"); var enemy = Monster("enemy");
        var catalog = new[] { starter, reserve, enemy };
        var skill = BattleSkills.ForElement(MapElement.Grass)[0];
        var world = Save(path, new[] { reserve.Id }, ",\"monsterHealth\":[{\"monsterId\":\"starter\",\"hp\":0},{\"monsterId\":\"reserve\",\"hp\":0}]," +
            "\"skillUses\":[{\"monsterId\":\"starter\",\"skillId\":\"" + skill.Id + "\",\"spent\":" + skill.MaxUses + "}]");
        Check(world.TryUpdateRecovery(starter.Id, catalog), "register recovery context");
        Check(world.TryEquipMonster(reserve.Id, starter.Id, catalog), "equip fainted reserve");
        Check(world.GetBattleReadyMonster(starter.Id, catalog) == null, "entire exhausted party is not battle ready");
        Check(world.TryRecoverCompanions(starter.Id, catalog), "free spring accepts entirely exhausted party");
        Check(world.Progress.GetMonsterHp(starter) == world.Progress.GetMonsterStats(starter).MaxHp &&
            world.Progress.GetMonsterHp(reserve) == world.Progress.GetMonsterStats(reserve).MaxHp, "free spring restores every owned family");
        Check(world.Progress.GetSkillUses(starter.Id, skill) == skill.MaxUses, "free spring restores exhausted moves");
        Check(world.Progress.Coins == 0 && world.Progress.Crystals == 0, "free spring requires no currency");
        Check(world.GetBattleReadyMonster(starter.Id, catalog) != null, "free spring restores battle eligibility");

        world = Save(path, new[] { reserve.Id }, ",\"monsterHealth\":[{\"monsterId\":\"reserve\",\"hp\":10}]");
        Check(world.TryUpdateRecovery(starter.Id, catalog) && world.TrySetMonsterSleeping(reserve, true), "owned reserve can sleep outside battle");
        var map = ScriptableObject.CreateInstance<MapDefinition>(); map.Id = "recovery-map"; map.EncounterPool = new[] { enemy };
        map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { enemy } } };
        Check(world.VisitNode(map, "wild", 1) == NodeVisitResult.Battle, "start recovery guard encounter");
        world.CreateBattle(starter.Id, catalog, 42);
        Check(!world.IsMonsterInBattle(reserve.Id), "sleeping collection reserve is outside the battle roster");
        string saved = File.ReadAllText(path);
        Check(!world.TrySetMonsterSleeping(reserve, false) && !world.TryRecoverCompanions(starter.Id, catalog), "active battle rejects explicit reserve recovery");
        var reopened = Open(path);
        Check(!reopened.TrySetMonsterSleeping(reserve, false) && !reopened.TryRecoverCompanions(starter.Id, catalog), "suspended battle also rejects recovery");
        Check(File.ReadAllText(path) == saved, "recovery rejection preserves authoritative battle save");
    }

    private static void DrawTransactions(string path)
    {
        var wild = Monster("wild"); var divine = Monster("divine", MonsterKind.Divine);
        divine.AcquisitionMethods = MonsterAcquisitionMethods.WildEncounter;
        var catalog = new[] { wild, divine };
        var map = ScriptableObject.CreateInstance<MapDefinition>(); map.Id = "draw-map"; map.EncounterPool = catalog;
        var maps = new[] { map };
        int seed = Enumerable.Range(1, 1000).First(value => new Random(SkillLearning.Seed(value, "draw:v1:paid:0")).Next(100) < 80);
        var world = Save(path, Array.Empty<string>(), ",\"skillSeed\":" + seed + ",\"crystals\":24,\"inventory\":[{\"itemId\":\"draw-ticket\",\"count\":2}]");
        var quote = world.GetDrawQuote(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, catalog);
        Check(quote.Available, "unowned Wild makes Monster draw available");
        Check(quote.Odds.Single(row => row.Kind == DrawRewardKind.Companion).EligibleMonsters.SequenceEqual(new[] { wild }), "Divine excluded even with Wild acquisition flags");
        Check(world.TryDraw(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, catalog, "first-draw", out var reward), "eligible Monster draw commits");
        Check(reward.MonsterId == wild.Id && world.Progress.Crystals == 12, "eligible draw awards unowned family and charges once");
        string saved = File.ReadAllText(path);
        foreach (var payment in new[] { DrawPayment.Crystals, DrawPayment.Ticket })
        {
            Check(!world.GetDrawQuote(DrawMode.Monster, payment, "starter", maps, catalog).Available, "exhausted Monster quote disabled for " + payment);
            Check(!world.TryDraw(DrawMode.Monster, payment, "starter", maps, catalog, "exhausted-" + payment, out _), "exhausted Monster draw rejected for " + payment);
            Check(world.GetDrawQuote(DrawMode.Item, payment, "starter", maps, catalog).Available &&
                world.GetDrawQuote(DrawMode.Mixed, payment, "starter", maps, catalog).Available, "Item and Mixed remain usable for " + payment);
        }
        Check(File.ReadAllText(path) == saved, "ineligible draws consume neither wallet, tickets nor sequence");
        world = Open(path);
        Check(world.TryDraw(DrawMode.Monster, DrawPayment.Crystals, "starter", maps, catalog, "first-draw", out var retry) && retry.Equals(reward), "draw receipt retries after eligibility is exhausted");
        Check(File.ReadAllText(path) == saved, "receipt retry does not charge again");
        Check(world.TryDraw(DrawMode.Mixed, DrawPayment.Ticket, "starter", maps, catalog, "mixed-after-full", out _), "Mixed draw commits after collecting all eligible Wild");
    }

    private static void CodexClaims(string path)
    {
        var catalog = Enumerable.Range(0, 174).Select(index => Monster("codex-" + index)).ToArray();
        var retired = Monster("retired"); retired.IsRetired = true;
        var expanded = catalog.Concat(new[] { catalog[0], retired }).ToArray();
        Check(CodexMilestones.ForCatalog(expanded).Select(value => value.RequiredOwned).SequenceEqual(new[] { 10, 25, 50, 75, 100, 125, 150, 174 }), "Codex thresholds count unique active families only");
        var world = Save(path, catalog.Skip(1).Select(monster => monster.Id), ",\"commerceClaims\":[\"codex-owned-10\",\"codex-owned-25\",\"codex-owned-50\"]");
        var commerce = CommerceCatalog.CreateDefaults();
        Check(world.TryClaimCodexRewards(commerce, catalog[0].Id, expanded, "new-milestones"), "expanded Codex rewards commit");
        int coins = GameBalance.Current.CodexRewardCoins.Skip(3).Sum(), crystals = GameBalance.Current.CodexRewardCrystals.Skip(3).Sum();
        Check(world.Progress.Coins == coins && world.Progress.Crystals == crystals, "old milestone claims prevent duplicate payouts");
        foreach (var milestone in CodexMilestones.ForCatalog(expanded)) Check(world.Progress.HasCommerceClaim(milestone.ClaimId), "claim persisted: " + milestone.ClaimId);
        world = Open(path);
        Check(world.TryClaimCodexRewards(commerce, catalog[0].Id, catalog.Take(173).ToArray(), "roster-update"), "Codex claim after roster update succeeds");
        Check(world.Progress.Coins == coins && world.Progress.Crystals == crystals, "stable full completion claim prevents second payout after roster change");
        Check(world.Progress.HasStoryFlag("adventure-codex-75") && world.Progress.HasStoryFlag("adventure-codex-full"), "Codex story milestones retain compatible keys");
    }

    private static MonsterDefinition Monster(string id, MonsterKind kind = MonsterKind.Wild)
    {
        var monster = ScriptableObject.CreateInstance<MonsterDefinition>(); monster.Id = monster.DisplayName = id; monster.Kind = kind;
        monster.SkillProgression = BattleSkills.NativeLearnset(monster.Element).Select(skill => skill.Id).ToArray();
        return monster;
    }
    private static WorldSession Open(string path) => new WorldSession(path, () => Now);
    private static WorldSession Save(string path, IEnumerable<string> captured, string extra = "")
    {
        File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[" +
            string.Join(",", captured.Select(id => "\"" + id + "\"")) + "]" + extra + "}");
        return Open(path);
    }
    private static void Check(bool condition, string message)
    { _checks++; if (!condition) throw new InvalidOperationException("Collection domain check failed: " + message); }
}
