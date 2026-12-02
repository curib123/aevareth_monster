using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

internal static class ProgressionDomainChecks
{
    public static void Run()
    {
        var rules = GameBalance.Current;
        Require(rules.IsValid, "production defaults are valid");
        CheckCourseRules();
        for (int chapter = 1; chapter <= 24; chapter++)
        {
            int boss = 12 + (int)Math.Round(88.0 * (chapter - 1) / 23, MidpointRounding.AwayFromZero);
            Require(rules.CampaignBossLevel(chapter) == boss, "chapter " + chapter + " boss curve");
            for (int offset = -10; offset <= 60; offset++)
            {
                int wild = rules.CampaignEncounterLevel(chapter, NodeTrigger.Wild, offset);
                int trainer = rules.CampaignEncounterLevel(chapter, NodeTrigger.Trainer, offset);
                int elite = rules.CampaignEncounterLevel(chapter, NodeTrigger.Trainer, offset, true);
                Require(wild >= 1 && wild <= boss - 3, "wild below boss");
                Require(trainer >= 1 && trainer <= boss - 1, "trainer below boss");
                Require(elite >= 1 && elite <= Math.Min(100, boss + 2), "bounded elite");
            }
            Require(rules.CampaignCoins(chapter, NodeTrigger.Wild) == 12 + 2 * (chapter - 1), "wild coins");
            Require(rules.CampaignCoins(chapter, NodeTrigger.Trainer) == 22 + 4 * (chapter - 1), "trainer coins");
            Require(rules.CampaignCoins(chapter, NodeTrigger.Boss) == 40 + 8 * (chapter - 1), "boss coins");
        }
        Require(rules.CampaignCoins(int.MinValue, NodeTrigger.Wild) == 12, "chapter underflow clamps to opening income");
        Require(rules.CampaignCoins(int.MaxValue, NodeTrigger.Wild) == 58, "chapter overflow clamps to final income");

        var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
        monster.Id = "progression-fixture";
        monster.EvolutionFront = new Sprite[3];
        for (int level = 1; level <= 100; level++)
        {
            Require(monster.GetEvolutionStage(level) == (level >= 40 ? 3 : level >= 15 ? 2 : 1), "new evolution eligibility");
            int originalPoints = level - 1 + 5 * ((level >= 10 ? 1 : 0) + (level >= 20 ? 1 : 0) + (level >= 40 ? 1 : 0) + (level >= 80 ? 1 : 0));
            Require(MonsterGrowth.PointBudget(level) == originalPoints, "historical training points preserved at " + level);
            var progress = Progress(monster.Id, level);
            progress.MigrateLegacyEvolutionStages();
            int expected = level >= 20 ? 3 : level >= 10 ? 2 : 1;
            Require(progress.GetMonsterStage(monster) == expected, "legacy earned form at " + level);
            progress.MigrateLegacyEvolutionStages();
            Require(progress.Copy().GetMonsterStage(monster) == expected, "idempotent migration and transactional copy");
        }

        // A high-level stage-one capture earns only one subsequent form per gained level, under either curve.
        for (int level = 30; level <= 32; level++)
        {
            var progress = Progress(monster.Id, level, new MonsterFormAnchor { monsterId = monster.Id, stage = 1, level = 30 });
            progress.MigrateLegacyEvolutionStages();
            Require(progress.GetMonsterStage(monster) == level - 29, "capture anchor progression retained");
        }
        var released = Progress(monster.Id, 20);
        released.MigrateLegacyEvolutionStages();
        released.Capture(monster.Id);
        released.SetCapturedMonsterForm(monster, 1, 20);
        Require(released.GetMonsterStage(monster) == 3, "released and reacquired legacy form survives");
        monster.EvolutionFront = new Sprite[1];
        Require(released.GetMonsterStage(monster) == 1, "single-form species clamp migrated anchors");
        monster.EvolutionFront = new Sprite[3];
        AuthoringRetuneIsIdempotent(monster);
        LegacyExperienceLoadsBeforeEvolutionMigration(monster);
        Console.WriteLine("Progression: 24 chapter curves, economy, 100 evolution levels, preserved training, legacy EXP/form migration and authoring idempotence passed.");
    }

    private static void CheckCourseRules()
    {
        var malformed = new (string Label, Action<GameBalance> Set)[]
        {
            ("missing chapter one population", rules => rules.CampaignPopulationTargets = new[] { new CampaignPopulationTarget(2, 5, 1, 2) }),
            ("duplicate population anchor", rules => rules.CampaignPopulationTargets[1].Chapter = 1),
            ("population beyond Atlas", rules => rules.CampaignPopulationTargets[5].Chapter = 25),
            ("negative Origin population", rules => rules.EndlessPopulation.WildCount = -1),
            ("objective below two steps", rules => rules.CampaignObjectiveTargets[0].Steps = 1),
            ("missing objective pattern", rules => rules.ObjectiveStepKinds = Array.Empty<ObjectiveStepKind>()),
            ("invalid objective kind", rules => rules.ObjectiveStepKinds[0] = (ObjectiveStepKind)99),
            ("invalid backward share", rules => rules.BackwardStepPercent = 101),
            ("non-finite objective leg", rules => rules.MaxStepLegUnits = float.NaN),
            ("zero convergence team stride", rules => rules.EndlessDepthsPerTeamMember = 0),
            ("zero convergence difficulty stride", rules => rules.EndlessDepthsPerDifficultyTier = 0),
            ("excess convergence level bonus", rules => rules.EndlessMaximumLevelBonus = MonsterGrowth.MaxLevel + 1),
            ("negative convergence reward interval", rules => rules.EndlessMilestoneDepths = -1),
            ("zero convergence objective stride", rules => rules.EndlessDepthsPerObjectiveStep = 0),
            ("inverted convergence objective range", rules => rules.EndlessMaxObjectiveSteps = 2),
        };
        foreach (var (label, set) in malformed)
        {
            var rules = ScriptableObject.CreateInstance<GameBalance>();
            set(rules);
            Require(!rules.IsValid, label + " fails configuration validation");
        }
        var valid = ScriptableObject.CreateInstance<GameBalance>();
        valid.EndlessMilestoneDepths = 0;
        valid.EndlessDepthsPerObjectiveStep = 1;
        Require(valid.IsValid, "zero disables convergence milestones with an otherwise valid configuration");
        Require(valid.EndlessObjectiveStepsFor(int.MaxValue) == valid.EndlessMaxObjectiveSteps, "convergence route saturates at extreme saved depth");
    }

    private static void AuthoringRetuneIsIdempotent(MonsterDefinition monster)
    {
        var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
        catalog.Worlds = Enumerable.Range(1, 24).Select(chapter =>
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            map.Id = chapter == 1 ? "verdant-reach" : "chapter-" + chapter;
            map.GuardianChallengeNodeId = "guardian";
            int oldLevel = chapter == 1 ? 5 : 99;
            map.Nodes = new[]
            {
                new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, TrainerMonster = monster, Level = chapter == 1 ? 12 : 99 },
                new MapNodeDefinition { Id = "gameplay-wild-001", Trigger = NodeTrigger.Wild, FixedMonster = monster, Level = oldLevel, GuaranteedWildEvolutionStage = 3 },
                new MapNodeDefinition { Id = "gameplay-trainer-003", Trigger = NodeTrigger.Trainer, TrainerMonster = monster, Level = oldLevel,
                    TrainerTeam = new[] { new TrainerTeamMember { Monster = monster, Level = oldLevel }, new TrainerTeamMember { Monster = monster, Level = oldLevel + 1 } } },
                new MapNodeDefinition { Id = "adv-champion", Trigger = NodeTrigger.Trainer, TrainerMonster = monster, Level = 95, RewardCoins = 300 },
                new MapNodeDefinition { Id = "gameplay-divine-001", Trigger = NodeTrigger.Wild, FixedMonster = monster, RequiresCapture = true, Level = 75 }
            };
            return map;
        }).ToArray();
        for (int index = 0; index < catalog.Worlds.Length; index++)
        {
            var map = catalog.Worlds[index];
            var ids = map.Nodes.Select(node => node.Id).ToArray();
            Require(CampaignLevels.Apply(map, catalog), "initial chapter retune changes stale authored values");
            Require(map.Nodes.Select(node => node.Id).SequenceEqual(ids), "retune preserves node IDs");
            Require(map.Nodes[0].Level == GameBalance.Current.CampaignBossLevel(index + 1), "retuned boss level");
            Require(map.Nodes[1].HasValidWildFormConfiguration, "retuned reserved form remains eligible");
            Require(map.Nodes[2].TryGetTrainerTeam(out var team, out _), "retuned trainer team validates");
            Require(team.Length == 2 && team.All(member => member.Monster == monster), "team membership retained");
            if (index > 0) Require(team.All(member => member.Level < map.Nodes[0].Level), "trainer members stay below chapter boss");
            else Require(team[0].Level == 5 && team[1].Level == 6, "opening trained reserves unchanged");
            Require(map.Nodes[3].Level == 95 && map.Nodes[3].RewardCoins == 300 && map.Nodes[4].Level == 75, "optional postgame and Divine exceptions retained");
            Require(!CampaignLevels.Apply(map, catalog), "second authoring pass changes nothing");
        }
    }

    private static void LegacyExperienceLoadsBeforeEvolutionMigration(MonsterDefinition monster)
    {
        string directory = Path.Combine(Path.GetTempPath(), "aevareth-progression-domain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (int level in new[] { 14, 20, 39, 100 })
            {
                int legacyFloor = 10 * (level - 1) * (level + 2);
                int legacyExperience = level == 100 ? legacyFloor : legacyFloor + (10 * level * (level + 3) - legacyFloor) / 2;
                string path = Path.Combine(directory, "level-" + level + ".json");
                string json = "{\"version\":15,\"monsterExperience\":[{\"monsterId\":\"" + monster.Id + "\",\"experience\":" + legacyExperience +
                    "}],\"statAllocations\":[{\"monsterId\":\"" + monster.Id + "\",\"offence\":5,\"hp\":3}]}";
                File.WriteAllText(path, json);
                var session = new WorldSession(path);
                Require(string.IsNullOrEmpty(session.LastError), "legacy EXP document loads: " + session.LastError);
                Require(File.ReadAllText(path) == json, "loading retains original legacy document");
                Require(session.Progress.GetMonsterLevel(monster.Id) == level, "EXP migration precedes form migration");
                Require(session.Progress.GetMonsterStage(monster) == (level >= 20 ? 3 : 2), "earlier earned form survives EXP conversion");
                Require(session.Progress.GetAllocation(monster.Id).Total == 8, "legacy allocated training preserved");
                int free = session.Progress.GetFreeStatPoints(monster);
                Require(session.Save(), "migrated document saves: " + session.LastError);
                var loaded = new WorldSession(path);
                Require(string.IsNullOrEmpty(loaded.LastError) && loaded.Progress.GetMonsterLevel(monster.Id) == level &&
                    loaded.Progress.GetMonsterStage(monster) == session.Progress.GetMonsterStage(monster) &&
                    loaded.Progress.GetFreeStatPoints(monster) == free, "migrated EXP, form and training survive reload");
            }
        }
        finally { Directory.Delete(directory, true); }
    }

    private static WorldProgress Progress(string id, int level, MonsterFormAnchor form = null) => new WorldProgress(
        string.Empty, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
        monsterExperience: new[] { new KeyValuePair<string, int>(id, MonsterGrowth.ExperienceForLevel(level)) },
        monsterForms: form == null ? null : new[] { form });

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("Progression check failed: " + message); }
}
