using System;
using System.Globalization;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private static bool IsEndlessSlot(MapDefinition map, MapNodeDefinition node) =>
            map?.IsEndless == true && node?.EndlessGameplay == true;

        private int EndlessDepth => Progress.Endless?.Depth ?? 0;

        private int EndlessRunSeed(MapDefinition map) => Progress.Endless?.RunSeed ?? SkillLearning.Seed(Progress.SkillSeed, map.Id);

        private int EndlessSeed(MapDefinition map, MapNodeDefinition node, string purpose) =>
            SkillLearning.Seed(EndlessRunSeed(map), WorldProgress.NodeKey(map.Id, node.Id) + "/endless/" +
                EndlessDepth.ToString(CultureInfo.InvariantCulture) + "/" + purpose);

        private string EndlessOccurrenceId(MapDefinition map) =>
            EndlessRunSeed(map).ToString(CultureInfo.InvariantCulture) + ":" + EndlessDepth.ToString(CultureInfo.InvariantCulture);

        internal static bool IsGameplayLocationCompleted(WorldProgress progress, MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) ? progress.Endless?.HasResolvedSlot(node.Id) == true : progress.HasCompleted(map.Id, node.Id);

        private bool EndlessSiteOffered(MapDefinition map, MapNodeDefinition node) =>
            node.Trigger == NodeTrigger.Boss || node.EndlessMinimumDepth <= EndlessDepth &&
                (node.EndlessSpawnChancePercent == 100 ||
                    new Random(EndlessSeed(map, node, "availability")).Next(100) < node.EndlessSpawnChancePercent);

        private bool CanOfferEndlessSlot(MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) && CampaignWorldIndex(map) >= 0 && node.StandaloneGameplay &&
                !node.IsRetired && WorldProgress.ValidScenarioId(node.Id) && !node.PracticeReserve && node.RespawnPolicy == WildRespawnPolicy.Legacy &&
                node.EndlessMinimumDepth >= 0 && node.EndlessSpawnChancePercent >= 0 && node.EndlessSpawnChancePercent <= 100 &&
                (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Treasure ||
                    node.Trigger == NodeTrigger.Boss && node.Id == map.GuardianChallengeNodeId) &&
                EndlessSiteOffered(map, node) && !IsGameplayLocationCompleted(Progress, map, node);

        private static bool HasPublishedEndlessSlots(MapDefinition map) =>
            map.Nodes?.Any(node => node?.EndlessGameplay == true && !node.IsRetired) ?? false;

        internal bool ConvergenceBossResolved(MapDefinition map)
        {
            if (!HasPublishedEndlessSlots(map)) return true;
            var boss = FindNode(map, map.GuardianChallengeNodeId);
            return boss != null && !boss.IsRetired && boss.Trigger == NodeTrigger.Boss &&
                IsEndlessSlot(map, boss) && IsGameplayLocationCompleted(Progress, map, boss);
        }

        internal MapNodeDefinition EndlessObjectiveDestination(MapDefinition map) =>
            map?.IsEndless == true && HasPublishedEndlessSlots(map)
                ? FindNode(map, ConvergenceBossResolved(map) ? "convergence-gate" : map.GuardianChallengeNodeId)
                : null;

        private string GetEndlessObjective()
        {
            if (string.IsNullOrEmpty(Progress.CurrentMapId)) return null;
            foreach (var map in CampaignWorlds)
                if (map?.IsEndless == true && map.Id == Progress.CurrentMapId && HasPublishedEndlessSlots(map))
                    return ConvergenceBossResolved(map) ? "Enter the convergence gate." : "Defeat the convergence boss.";
            return null;
        }

        private void UpdateEndlessCheckpoint(WorldProgress updated, MapDefinition map, string location)
        {
            if (!map.IsEndless || !HasPublishedEndlessSlots(map) || !WorldProgress.ValidScenarioId(location)) return;
            var current = updated.Endless ?? new EndlessProgress(EndlessRunSeed(map), 0, 0, location);
            updated.Endless = current.CheckpointId == location ? current : current.WithCheckpoint(location);
        }

        private MonsterDefinition[] EndlessRoster(MapDefinition map, MapNodeDefinition node, MonsterKind kind = MonsterKind.Wild) =>
            (node.WildPool != null && node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool ?? Array.Empty<MonsterDefinition>())
                .Where(monster => IsEndlessCandidate(monster, kind))
                .GroupBy(monster => monster.Id, StringComparer.Ordinal).Select(family => family.First())
                .OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();

        private static bool IsEndlessCandidate(MonsterDefinition monster, MonsterKind kind) =>
            monster != null && !monster.IsRetired && monster.Kind == kind && ValidMonsterId(monster.Id) &&
                monster.HasValidLevelPolicy && monster.Attack > 0 && monster.MaxHp > 0;

        private MonsterDefinition EndlessDivineSpecies(MapDefinition map, MapNodeDefinition node)
        {
            if (node.FixedMonster != null)
                return IsEndlessCandidate(node.FixedMonster, MonsterKind.Divine) ? node.FixedMonster : null;
            if (node.WildPool == null || node.WildPool.Length == 0 || EndlessDepth < node.EndlessMinimumDepth) return null;
            var roster = EndlessRoster(map, node, MonsterKind.Divine);
            if (roster.Length == 0) return null;
            // A seeded starting point followed by a full rotation gives every authored Divine a turn.
            int start = SkillLearning.Seed(EndlessRunSeed(map), WorldProgress.NodeKey(map.Id, node.Id) + "/divine") % roster.Length;
            return roster[(int)(((long)start + EndlessDepth - node.EndlessMinimumDepth) % roster.Length)];
        }

        private MonsterDefinition EndlessWildSpecies(MapDefinition map, MapNodeDefinition node)
        {
            var roster = EndlessRoster(map, node);
            return roster.Length == 0 ? null : roster[new Random(EndlessSeed(map, node, "species")).Next(roster.Length)];
        }

        private int EndlessEncounterLevel(MapDefinition map, MapNodeDefinition node)
        {
            int bonus = Math.Min(Math.Max(0, GameBalance.Current.EndlessMaximumLevelBonus), EndlessDepth);
            int variance = new Random(EndlessSeed(map, node, "level")).Next(3);
            return (int)Math.Min(MonsterGrowth.MaxLevel, Math.Max(1, (long)node.Level + bonus + variance));
        }

        private EnemyStrategy EncounterStrategy(MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) && node.Trigger == NodeTrigger.Boss && EndlessDepth >= 4
                ? EnemyStrategy.Adaptive : node.Strategy;

        private int EncounterDifficulty(MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) ? Math.Min(5, Math.Max(0, Math.Min(5, node.DifficultyTier)) +
                Math.Min(5, EndlessDepth / Math.Max(1, GameBalance.Current.EndlessDepthsPerDifficultyTier))) : node.DifficultyTier;

        private bool TryGetEncounterTeam(MapDefinition map, MapNodeDefinition node, out TrainerTeamMember[] team, out string error)
        {
            if (!IsEndlessSlot(map, node)) return node.TryGetTrainerTeam(out team, out error);
            var roster = EndlessRoster(map, node);
            if (roster.Length == 0)
            {
                error = "This convergence needs an eligible Wild roster.";
                team = Array.Empty<TrainerTeamMember>();
                return false;
            }

            error = string.Empty;
            int startingSize = node.Trigger == NodeTrigger.Boss ? 2 : 1;
            int count = Math.Min(roster.Length, Math.Min(4, startingSize +
                Math.Min(4, EndlessDepth / Math.Max(1, GameBalance.Current.EndlessDepthsPerTeamMember))));
            int level = EndlessEncounterLevel(map, node);
            var random = new Random(EndlessSeed(map, node, "team"));
            team = new TrainerTeamMember[count];
            for (int index = 0; index < count; index++)
            {
                int chosen = random.Next(index, roster.Length);
                var monster = roster[chosen];
                roster[chosen] = roster[index];
                roster[index] = monster;
                team[index] = new TrainerTeamMember
                {
                    Monster = monster,
                    Level = monster.ResolveEncounterLevel(Math.Max(1, level - (index == 0 ? 0 : 2)))
                };
            }
            return true;
        }

        internal bool TryGetEndlessTrainerPreview(MapDefinition map, MapNodeDefinition node,
            out MonsterDefinition monster, out int level, out int stage)
        {
            monster = null;
            level = stage = 0;
            if (!IsEndlessSlot(map, node) || node.Trigger != NodeTrigger.Trainer && node.Trigger != NodeTrigger.Boss ||
                !HasNodeEvent(map, node) || !TryGetEncounterTeam(map, node, out var team, out _)) return false;
            monster = team[0].Monster;
            level = team[0].Level;
            stage = monster.GetEvolutionStage(level);
            return true;
        }

        private bool ValidateEndlessEncounter(MapDefinition map, MapNodeDefinition node, string occurrence) =>
            !IsEndlessSlot(map, node) ? string.IsNullOrEmpty(occurrence) :
                occurrence == EndlessOccurrenceId(map) && CanOfferEndlessSlot(map, node);

        private bool ValidateEndlessCheckpoint(MapDefinition map, MapNodeDefinition node, ItemBattleCheckpoint checkpoint)
        {
            if (!ValidateEndlessEncounter(map, node, checkpoint.endlessOccurrenceId)) return false;
            if (!IsEndlessSlot(map, node)) return true;
            if (checkpoint.state.version != 3 || checkpoint.state.formVersion != 1 ||
                checkpoint.state.seed != EndlessSeed(map, node, "battle")) return false;
            if (node.Trigger != NodeTrigger.Wild)
                return checkpoint.state.trainer && checkpoint.state.enemyTeam != null && checkpoint.state.enemyTeam.Length > 0;
            var enemy = GetWildPreview(map, node, 0);
            return !checkpoint.state.trainer && enemy != null && enemy.Id == checkpoint.enemyId &&
                TryResolveWildForm(map, node, enemy, out int level, out int stage) &&
                checkpoint.state.enemyLevel == level && checkpoint.state.enemyStage == stage;
        }

        private void CompleteEndlessSlot(WorldProgress updated, MapDefinition map, MapNodeDefinition node,
            int? coins = null, ItemGrant[] treasure = null, int crystals = 0)
        {
            var current = updated.Endless ?? new EndlessProgress(EndlessRunSeed(map), 0, 0, node.Id);
            if (current.HasResolvedSlot(node.Id)) return;
            updated.Endless = current.ResolveSlot(node.Id);
            updated.AddCoins(coins ?? node.RewardCoins);
            updated.AddCrystals(crystals);
            if (node.Trigger == NodeTrigger.Treasure)
                foreach (var reward in treasure ?? node.ChestItems) updated.GrantRewardItem(reward.ItemId, reward.Count);
            if (node.Trigger == NodeTrigger.Boss)
            {
                updated.GrantRewardItem(ItemIds.Prism(map.Element), GameBalance.Current.GuardianPrismReward);
                int interval = GameBalance.Current.EndlessMilestoneDepths;
                if (interval > 0 && ((long)current.Depth + 1) % interval == 0)
                    updated.AddCrystals(GameBalance.Current.WorldCompletionCrystalReward);
            }
        }
    }
}
