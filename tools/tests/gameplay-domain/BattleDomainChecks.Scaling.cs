using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using UnityEngine;

public static partial class BattleDomainChecks
{
    private const string AdventureData = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";

    private static void ScalingAndOpeningRouteChecks()
    {
        var monster = LoadAuthoredMonster("leafkit");
        foreach (EnemyStrategy strategy in Enum.GetValues(typeof(EnemyStrategy)))
        {
            var previousAllocation = new StatAllocation();
            for (int budget = 0; budget <= 200; budget++)
            {
                var allocation = GameBalance.EnemyAllocation(budget, strategy);
                Require(allocation.Total == budget, "enemy training conserves its budget " + strategy + "/" + budget);
                Require(allocation.Hp >= previousAllocation.Hp && allocation.Offence >= previousAllocation.Offence &&
                    allocation.Defence >= previousAllocation.Defence && allocation.Critical >= previousAllocation.Critical,
                    "an additional training point cannot steal an earlier point " + strategy + "/" + budget);
                previousAllocation = allocation;
            }
            for (int tier = 0; tier <= 5; tier++)
            {
                var previous = GameBalance.Current.EnemyStats(monster, 1, strategy, tier);
                for (int level = 2; level <= MonsterGrowth.MaxLevel; level++)
                {
                    var current = GameBalance.Current.EnemyStats(monster, level, strategy, tier);
                    Require(current.MaxHp >= previous.MaxHp && current.Offence >= previous.Offence &&
                        current.Defence >= previous.Defence && current.CriticalChance >= previous.CriticalChance,
                        "level growth is monotonic " + strategy + "/" + tier + "/" + level);
                    previous = current;
                }
            }
        }
        int maps = 0;
        foreach (string path in Directory.EnumerateFiles(AdventureData + "Maps", "*.asset"))
        {
            string text = File.ReadAllText(path);
            Require(!Regex.IsMatch(text, @"(?m)^  CommonWildBaseHpCap: [1-9]"), "ordinary wild HP cap removed: " + path);
            var offence = Regex.Match(text, @"(?m)^  CommonWildOffencePercent: (\d+)");
            Require(!offence.Success || offence.Groups[1].Value == "100", "ordinary wild offence retained: " + path);
            maps++;
        }
        Require(maps >= 24, "scan the authored campaign, not just Verdant");

        string verdant = File.ReadAllText(AdventureData + "Maps/verdant-reach.asset");
        var openingBlock = Regex.Match(verdant, @"(?ms)^  - Id: gameplay-wild-006\r?\n.*?(?=^  - Id:|^  Routes:)").Value;
        Require(openingBlock.Length > 0, "authored required wild exists");
        Require(Regex.IsMatch(openingBlock, @"(?m)^    Level: 3$"), "required wild truthfully displays level 3");
        Require(openingBlock.Contains("732c083347ce3c1458d4424f6cddbdd0"), "opening fixture retains authored Bramblekin");
        string ruleText = File.ReadAllText("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Adventure/GameBalance.asset");
        var configured = Regex.Match(ruleText, @"(?m)^  - MapId: verdant-reach\r?\n    NodeId: gameplay-wild-006\r?\n    StartLevel: (\d+)\r?\n    TargetLevel: (\d+)");
        Require(configured.Success, "the first-clear battle milestone is explicitly authored");
        var rules = GameBalance.Current;
        var previousMilestones = rules.FirstClearExperienceMilestones;
        var milestone = new CampaignExperienceMilestone { MapId = "verdant-reach", NodeId = "gameplay-wild-006",
            StartLevel = int.Parse(configured.Groups[1].Value), TargetLevel = int.Parse(configured.Groups[2].Value) };
        Require(milestone.StartLevel == rules.StarterLevel && milestone.TargetLevel == rules.GuardianReadyLevel(0), "opening milestone follows campaign readiness");
        Require(ruleText.Contains("  OpeningEnemyMapId: " + milestone.MapId) && ruleText.Contains("  OpeningEnemyNodeId: " + milestone.NodeId),
            "tutorial assistance has one explicit authored address");
        rules.FirstClearExperienceMilestones = new[] { milestone };
        string directory = Path.Combine(Path.GetTempPath(), "godmon-opening-domain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (string id in new[] { "leafkit", "aquafin", "flampio" })
            for (int seed = 1; seed <= 12; seed++)
                OpeningSession(Path.Combine(directory, id + seed + ".json"), id, seed, milestone, false);
            OpeningSession(Path.Combine(directory, "shared-party.json"), "leafkit", 19, milestone, true);
        }
        finally
        {
            rules.FirstClearExperienceMilestones = previousMilestones;
            Directory.Delete(directory, true);
        }
    }

    private static void OpeningSession(string path, string starterId, int seed, CampaignExperienceMilestone milestone, bool sharedParty)
    {
        var starter = LoadAuthoredMonster(starterId);
        var enemy = LoadAuthoredMonster("bramblekin");
        var members = sharedParty ? new[] { starter, LoadAuthoredMonster("aquafin"), LoadAuthoredMonster("flampio"), LoadAuthoredMonster("barkskip") } : new[] { starter };
        var monsters = members.Concat(new[] { enemy }).ToArray();
        var map = ScriptableObject.CreateInstance<MapDefinition>();
        map.Id = milestone.MapId; map.GuardianChallengeNodeId = "guardian"; map.EncounterPool = new[] { enemy };
        var firstWild = new MapNodeDefinition { Id = milestone.NodeId, Trigger = NodeTrigger.Wild, StandaloneGameplay = true,
            FixedMonster = enemy, WildPool = new[] { enemy }, Level = 3, RespawnPolicy = WildRespawnPolicy.RepeatableTraining };
        map.Nodes = new[] { new MapNodeDefinition { Id = "arrival" },
            new MapNodeDefinition { Id = "gameplay-guide-001", Trigger = NodeTrigger.Npc, StandaloneGameplay = true }, firstWild,
            new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, TrainerMonster = LoadAuthoredMonster("tuskroot"),
                Level = 12, Strategy = EnemyStrategy.Adaptive, DifficultyTier = 1 } };
        var story = ScriptableObject.CreateInstance<RealmWorldStory>(); story.WorldId = map.Id;
        story.GameplayObjectives = new[] {
            new GameplayObjectiveDefinition { Id = "trail-guide", Title = "Find the guide", Kind = GameplayObjectiveKind.Main,
                Requirements = new ScenarioRequirements { All = new[] { new ScenarioCondition { Kind = ScenarioConditionKind.DiscoveredLocation, Key = "gameplay-guide-001" } } } },
            new GameplayObjectiveDefinition { Id = "verdant-hunt", Title = "Resolve the wild encounter", Kind = GameplayObjectiveKind.Main,
                PrerequisiteIds = new[] { "trail-guide" }, Requirements = new ScenarioRequirements { All = new[] {
                    new ScenarioCondition { Kind = ScenarioConditionKind.ResolvedEncounter, Key = firstWild.Id } } } } };
        var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>(); catalog.Worlds = new[] { map };
        typeof(RealmAdventureCatalog).GetField("_worldStories", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(catalog, new[] { story });
        var commerce = CommerceCatalog.CreateDefaults();
        int starting = MonsterGrowth.ExperienceForLevel(milestone.StartLevel);
        string ids = string.Join(",", members.Select(member => "\"" + member.Id + "\""));
        File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":7,\"activeMonsterId\":\"" + starterId + "\"," +
            "\"capturedMonsterIds\":[" + ids + "],\"equippedMonsterIds\":[" + ids + "],\"monsterExperience\":[" +
            string.Join(",", members.Select(member => "{\"monsterId\":\"" + member.Id + "\",\"experience\":" + starting + "}")) + "]}");
        WorldSession Load()
        {
            var result = new WorldSession(path) { ExplorationContent = false };
            Require(result.TryInitializeAdventure(catalog, commerce, starterId, monsters, new[] { map }), result.LastError);
            result.SelectMap(map);
            return result;
        }
        var session = Load();
        string Next() => session.GetGameplayObjectives(map).First(objective => !objective.Optional && !objective.Completed && objective.Available).LocationId;
        void Arrive(string id)
        {
            Require(session.TryBeginPlatformerTravel(map, id), session.LastError);
            Require(session.ArriveAtNode(), session.LastError);
        }
        Require(Next() == "gameplay-guide-001", "current route starts at guide");
        Arrive("gameplay-guide-001");
        Require(session.Progress.GetMonsterExperience(starterId) == starting, "discovery grants no combat experience");
        Require(Next() == firstWild.Id, "guide advances to required wild");
        Arrive(firstWild.Id);
        Require(session.VisitNode(map, firstWild.Id, seed) == NodeVisitResult.Battle, session.LastError);
        var battle = session.CreateBattle(starterId, monsters, seed);
        if (seed == 1)
        {
            Require(session.TryBattleRetreat(battle), session.LastError);
            Require(session.Progress.GetMonsterExperience(starterId) == starting, "retreat cannot claim the milestone");
            session = Load();
            Require(Next() == firstWild.Id, "retreat preserves objective and reward eligibility");
            Require(session.VisitNode(map, firstWild.Id, seed) == NodeVisitResult.Battle, session.LastError);
            battle = session.CreateBattle(starterId, monsters, seed);
        }
        FinishOpening(session, battle);
        Require(battle.Victory && battle.PlayerHp > 0, "opening is feasible for " + starterId + " seed " + seed);
        int pool = MonsterGrowth.ExperienceForLevel(milestone.TargetLevel) - starting;
        int total = members.Sum(member => session.Progress.GetMonsterExperience(member.Id) - starting);
        Require(total == pool, "milestone shares exactly one bounded EXP pool");
        if (!sharedParty) Require(session.Progress.GetMonsterLevel(starterId) == milestone.TargetLevel, "solo battle prepares target level");
        else Require(members.Skip(1).All(member => session.Progress.GetMonsterExperience(member.Id) > starting), "reserves share the pool");
        Require(Next() == "guardian", "real battle advances the gameplay objective");
        Require(session.ResolveBattle(battle), session.LastError);
        Require(members.Sum(member => session.Progress.GetMonsterExperience(member.Id) - starting) == total, "committed win retry cannot duplicate EXP");
        session = Load();
        Require(members.Sum(member => session.Progress.GetMonsterExperience(member.Id) - starting) == total, "milestone survives reload exactly once");
        if (sharedParty)
        {
            // The lead remains below the target after sharing; a second milestone would therefore be detectable.
            Require(session.Progress.GetMonsterLevel(starterId) < milestone.TargetLevel, "repeat check retains unfilled target headroom");
            Require(session.VisitNode(map, firstWild.Id, seed + 1) == NodeVisitResult.Battle, session.LastError);
            battle = session.CreateBattle(starterId, monsters, seed + 1);
            FinishOpening(session, battle);
            Require(battle.Victory, "trained repeat remains winnable");
            int ordinary = BattleExperienceDistribution.EncounterReward(battle, firstWild.Trigger, true);
            Require(members.Sum(member => session.Progress.GetMonsterExperience(member.Id) - starting) == total + ordinary,
                "repeated battle receives ordinary EXP only, not another catch-up budget");
        }
        var plain = new MapNodeDefinition { Id = "unconfigured-wild", Trigger = NodeTrigger.Wild, Level = 3 };
        Require(CampaignBattleExperience.ForFirstVictory(map, plain, 0, 37) == 37, "unconfigured first wins retain ordinary rewards");
        var normal = GameBalance.Current.EnemyStats(enemy, 3, EnemyStrategy.Balanced, 0);
        Require(GameBalance.Current.EnemyStats(map, plain, enemy, 3).MaxHp == normal.MaxHp, "tutorial HP allowance does not leak to another wild");
        Require(GameBalance.Current.EnemyStats(map, firstWild, enemy, 3).MaxHp < normal.MaxHp, "only the configured opening receives allowance");
    }

    private static void FinishOpening(WorldSession session, BattleState battle)
    {
        while (!battle.IsOver && battle.TurnNumber < 40)
        {
            int pick = -1, damage = Math.Max(1, battle.PlayerAttack - battle.EnemyDefence / 2);
            for (int index = 0; index < battle.Skills.Count; index++)
                if (battle.CanUseSkill(index) && battle.PreviewSkillDamage(index) > damage)
                { pick = index; damage = battle.PreviewSkillDamage(index); }
            Require(pick < 0 ? session.TryBattleAttack(battle) : session.TryUseBattleSkill(battle, pick), session.LastError);
        }
    }
}
