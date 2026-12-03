using System;
using System.Globalization;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private bool IsEndlessSlot(MapDefinition map, MapNodeDefinition node) =>
            IsOriginEndlessSlot(map, node) || IsRegionalPostgameSlot(Progress, map, node);

        private static bool IsOriginEndlessSlot(MapDefinition map, MapNodeDefinition node) =>
            map?.IsEndless == true && node?.EndlessGameplay == true;

        internal bool IsEndlessGameplayLocation(MapDefinition map, MapNodeDefinition node) => IsEndlessSlot(map, node);

        private int EndlessDepth => Progress.Endless?.Depth ?? 0;

        private int EndlessRunSeed(MapDefinition map) => Progress.Endless?.RunSeed ?? SkillLearning.Seed(Progress.SkillSeed, map.Id);

        private int EndlessSeed(MapDefinition map, MapNodeDefinition node, string purpose) =>
            EndlessSeed(map, node, purpose, EncounterGeneration(map, node));

        private int EndlessSeed(MapDefinition map, MapNodeDefinition node, string purpose, int generation) =>
            SkillLearning.Seed(EndlessRunSeed(map), WorldProgress.NodeKey(map.Id, node.Id) + "/endless/" +
                generation.ToString(CultureInfo.InvariantCulture) + "/" + purpose);

        private string EndlessOccurrenceId(MapDefinition map) =>
            EndlessRunSeed(map).ToString(CultureInfo.InvariantCulture) + ":" + EndlessDepth.ToString(CultureInfo.InvariantCulture);

        internal static bool IsGameplayLocationCompleted(WorldProgress progress, MapDefinition map, MapNodeDefinition node) =>
            IsOriginEndlessSlot(map, node) ? progress.Endless?.HasResolvedSlot(node.Id) == true :
                IsRegionalPostgameSlot(progress, map, node)
                    ? progress.Endless.GetPostgameWorld(map.Id).GetSlot(node.Id).Resolved : progress.HasCompleted(map.Id, node.Id);

        private bool EndlessSiteOffered(MapDefinition map, MapNodeDefinition node) =>
            node.Trigger == NodeTrigger.Boss || node.EndlessMinimumDepth <= EndlessDepth &&
                PassesEndlessOfferRoll(map, node, EncounterGeneration(map, node));

        private bool PassesEndlessOfferRoll(MapDefinition map, MapNodeDefinition node, int generation) =>
            node.EndlessSpawnChancePercent == 100 ||
            new Random(EndlessSeed(map, node, "availability", generation)).Next(100) < node.EndlessSpawnChancePercent;

        private bool CanOfferEndlessSlot(MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) && CampaignWorldIndex(map) >= 0 &&
                (node.StandaloneGameplay || IsRegionalPostgameSlot(Progress, map, node)) &&
                !node.IsRetired && WorldProgress.ValidScenarioId(node.Id) &&
                (IsRegionalPostgameSlot(Progress, map, node) || !node.PracticeReserve && node.RespawnPolicy == WildRespawnPolicy.Legacy) &&
                node.EndlessMinimumDepth >= 0 && node.EndlessSpawnChancePercent >= 0 && node.EndlessSpawnChancePercent <= 100 &&
                (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Treasure ||
                    node.Trigger == NodeTrigger.Boss && node.Id == map.GuardianChallengeNodeId) &&
                EndlessSiteOffered(map, node) && (IsRegionalPostgameSlot(Progress, map, node)
                    ? !EffectivePostgameSlot(map, node).Resolved : !IsGameplayLocationCompleted(Progress, map, node));

        private static bool HasPublishedEndlessSlots(MapDefinition map) =>
            map.Nodes?.Any(node => node?.EndlessGameplay == true && !node.IsRetired) ?? false;

        internal bool ConvergenceBossResolved(MapDefinition map)
        {
            if (!HasPublishedEndlessSlots(map)) return true;
            var boss = FindNode(map, map.GuardianChallengeNodeId);
            return boss != null && !boss.IsRetired && boss.Trigger == NodeTrigger.Boss &&
                IsEndlessSlot(map, boss) && IsGameplayLocationCompleted(Progress, map, boss);
        }

        internal MapNodeDefinition EndlessObjectiveDestination(MapDefinition map)
        {
            if (map?.IsEndless == true && HasPublishedEndlessSlots(map))
                return ConvergenceBossResolved(map) ? FindNode(map, "convergence-gate") :
                    NextOriginObjective(map, out _) ?? FindNode(map, map.GuardianChallengeNodeId);
            return UsesInterconnectedPostgame(map) ? FindRegionalPostgameObjective(map) : null;
        }

        /// <summary>
        /// The next unfinished step of this convergence's route: its Guide until met (once, ever), then its first offered sites,
        /// as many as the depth asks for. The Champion and the gate follow. The route only guides; nothing gates the Champion on it.
        /// </summary>
        private MapNodeDefinition NextEndlessStep(MapDefinition map)
        {
            if (map.EndlessRoute == null || map.EndlessRoute.Length == 0) return null;
            int window = GameBalance.Current.EndlessObjectiveStepsFor(EndlessDepth) - 1;
            int counted = 0;
            foreach (string id in map.EndlessRoute)
            {
                var node = FindNode(map, id);
                if (node == null || node.IsRetired) continue;
                if (node.Trigger == NodeTrigger.Npc)
                {
                    if (!Progress.HasGameplayDiscovery(map.Id, node.Id)) return node;
                    continue;
                }
                if (!IsOriginEndlessSlot(map, node) || !EndlessSiteOffered(map, node)) continue;
                if (counted++ >= window) break;
                if (!IsGameplayLocationCompleted(Progress, map, node)) return node;
            }
            return null;
        }

        private static string EndlessStepTitle(MapNodeDefinition node) =>
            node.Trigger == NodeTrigger.Npc ? "Talk to the " + (string.IsNullOrWhiteSpace(node.Title) ? "Guide" : node.Title) + "." :
            node.Trigger == NodeTrigger.Trainer ? "Defeat the " + (string.IsNullOrWhiteSpace(node.Title) ? "trainer" : node.Title) + "." :
            "Win a wild battle.";

        private MapNodeDefinition NextOriginObjective(MapDefinition map, out string title)
        {
            var step = NextEndlessStep(map);
            var rules = GameBalance.Current;
            if (step?.Trigger != NodeTrigger.Npc && rules.EndlessObjectiveStepsFor(EndlessDepth) == rules.EndlessMaxObjectiveSteps &&
                UsesInterconnectedPostgame(map) && FindRegionalPostgameObjective(map) is MapNodeDefinition objective)
            {
                title = GetRegionalPostgameObjective(map);
                return objective;
            }
            title = step != null ? EndlessStepTitle(step) : "Defeat the convergence boss.";
            return step;
        }

        private string GetEndlessObjective()
        {
            if (string.IsNullOrEmpty(Progress.CurrentMapId)) return null;
            var map = Array.Find(CampaignWorlds, candidate => candidate?.Id == Progress.CurrentMapId);
            return GetEndlessObjective(map);
        }

        internal string GetEndlessObjective(MapDefinition map)
        {
            if (map?.IsEndless == true && HasPublishedEndlessSlots(map))
            {
                if (ConvergenceBossResolved(map)) return "Enter the convergence gate.";
                NextOriginObjective(map, out string title);
                return title;
            }
            return UsesInterconnectedPostgame(map) ? GetRegionalPostgameObjective(map) : null;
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
            if (UsesInterconnectedPostgame(map)) return InterconnectedCoverage(map, node).Monster;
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
            var covered = UsesInterconnectedPostgame(map) ? InterconnectedCoverage(map, node).Monster : null;
            if (covered != null) return covered;
            var roster = UsesInterconnectedPostgame(map) ? InterconnectedRoster(map, node) : EndlessRoster(map, node);
            int seed=SkillLearning.Seed(EndlessRunSeed(map),WorldProgress.NodeKey(map.Id,node.Id)+"/species-bag");
            return EncounterShuffleBag.Pick(roster,seed,EncounterGeneration(map,node));
        }

        private int EndlessEncounterLevel(MapDefinition map, MapNodeDefinition node)
        {
            if (UsesInterconnectedPostgame(map)) return InterconnectedLevel(map, node);
            int bonus = Math.Min(Math.Max(0, GameBalance.Current.EndlessMaximumLevelBonus), EndlessDepth);
            int variance = new Random(EndlessSeed(map, node, "level")).Next(3);
            return (int)Math.Min(MonsterGrowth.MaxLevel, Math.Max(1, (long)node.Level + bonus + variance));
        }

        private EnemyStrategy EncounterStrategy(MapDefinition map, MapNodeDefinition node)
        {
            if (!IsEndlessSlot(map, node)) return node.Strategy;
            var fallback=UsesInterconnectedPostgame(map)?InterconnectedStrategy(map,node):
                node.Trigger==NodeTrigger.Boss&&EndlessDepth>=4?EnemyStrategy.Adaptive:node.Strategy;
            return EndlessChallenge.Strategy(EncounterChallenge(map,node),fallback);
        }

        private EndlessChallengeKind EncounterChallenge(MapDefinition map,MapNodeDefinition node) => !IsEndlessSlot(map,node) ?
            EndlessChallengeKind.None : EndlessChallenge.For(EncounterDepth(map,node),
                SkillLearning.Seed(EndlessRunSeed(map),map.Id+"/challenge"), teamFormations: node.Trigger == NodeTrigger.Boss);

        public string GetEndlessChallengeDescription(MapDefinition map, MapNodeDefinition node)
        {
            if (map == null || node == null || !IsEndlessSlot(map, node)) return string.Empty;
            var accepted = Progress.PendingItemBattle;
            var challenge = accepted?.state != null && accepted.mapId == map.Id && accepted.nodeId == node.Id
                ? (EndlessChallengeKind)accepted.state.endlessChallenge : EncounterChallenge(map, node);
            return EndlessChallenge.Description(challenge);
        }

        private MonsterStats EncounterEnemyStats(MonsterDefinition monster, int level, EnemyStrategy strategy, int difficulty, int stage, bool reserve = false)
        {
            var rules = GameBalance.Current;
            var map = Encounter.Map;
            var node = Encounter.Node;
            var challenge = EncounterChallenge(map, node);
            var stats = EndlessChallenge.Apply(rules.EnemyStats(map, node, monster, level, strategy, difficulty, stage), challenge, reserve);
            return reserve && map.IsEndless && node.Trigger == NodeTrigger.Boss && challenge != EndlessChallengeKind.None
                ? rules.ScaleOriginChampionReserve(stats) : stats;
        }

        private int EncounterDifficulty(MapDefinition map, MapNodeDefinition node) =>
            IsEndlessSlot(map, node) ? Math.Min(5, Math.Max(0, Math.Min(5, node.DifficultyTier)) +
                Math.Min(5, EncounterDepth(map, node) / Math.Max(1, GameBalance.Current.EndlessDepthsPerDifficultyTier))) : node.DifficultyTier;

        private bool TryGetEncounterTeam(MapDefinition map, MapNodeDefinition node, out TrainerTeamMember[] team, out string error)
        {
            if (!IsEndlessSlot(map, node)) return node.TryGetTrainerTeam(out team, out error);
            if (UsesInterconnectedPostgame(map))
            {
                team = InterconnectedTrainerTeam(map, node);
                error = team.Length > 0 ? string.Empty : "This convergence needs an eligible Wild roster.";
                return team.Length > 0;
            }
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
            stage = monster.ResolveEvolutionStage(level, team[0].Stage);
            return true;
        }

        internal int EncounterTeamCount(EncounterContext encounter)
        {
            if (encounter == null || !encounter.IsTrainer) return 0;
            var accepted = Progress.PendingItemBattle;
            if (accepted != null && accepted.encounterId == encounter.InstanceId && accepted.state?.enemyTeam?.Length > 0)
                return accepted.state.enemyTeam.Length;
            return TryGetEncounterTeam(encounter.Map, encounter.Node, out var team, out _) ? team.Length : 1;
        }

        private bool ValidateEndlessEncounter(EncounterContext encounter)
        {
            var map = encounter.Map;
            var node = encounter.Node;
            if (!IsEndlessSlot(map, node)) return string.IsNullOrEmpty(encounter.EndlessOccurrenceId);
            var saved = Progress.PendingItemBattle;
            if (saved == null) return encounter.EndlessOccurrenceId == EndlessOccurrenceId(map, node) && CanOfferEndlessSlot(map, node);
            return saved.encounterId == encounter.InstanceId && saved.enemyId == encounter.Enemy.Id &&
                saved.endlessOccurrenceId == encounter.EndlessOccurrenceId && ValidateEndlessCheckpoint(map, node, saved);
        }

        private bool ValidateEndlessCheckpoint(MapDefinition map, MapNodeDefinition node, ItemBattleCheckpoint checkpoint)
        {
            if (!IsEndlessSlot(map, node)) return string.IsNullOrEmpty(checkpoint.endlessOccurrenceId);
            if (!checkpoint.IsValid || checkpoint.mapId != map.Id || checkpoint.nodeId != node.Id || node.IsRetired ||
                CampaignWorldIndex(map) < 0 || IsGameplayLocationCompleted(Progress, map, node) ||
                checkpoint.state.version != 3 || checkpoint.state.formVersion != 1) return false;

            // Battle entry persisted the accepted generation before saving the battle. Later offer rolls and
            // balance changes only govern new encounters, including generations that have not been accepted.
            int generation = IsRegionalPostgameSlot(Progress, map, node)
                ? Progress.Endless.GetPostgameWorld(map.Id).GetSlot(node.Id).generation : EndlessDepth;
            string occurrence = EndlessRunSeed(map).ToString(CultureInfo.InvariantCulture) + ":" + generation.ToString(CultureInfo.InvariantCulture);
            if (checkpoint.endlessOccurrenceId != occurrence || checkpoint.state.seed != EndlessSeed(map, node, "battle", generation))
                return false;

            var state = checkpoint.state;
            if (node.Trigger == NodeTrigger.Wild)
                return !state.trainer && (state.enemyTeam == null || state.enemyTeam.Length == 0) &&
                    state.enemySkillSeed == SkillLearning.Seed(state.seed, checkpoint.enemyId);
            return (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss && node.Id == map.GuardianChallengeNodeId) &&
                state.trainer && state.enemyTeam?.Length > 0 && state.enemyTeam[0].monsterId == checkpoint.enemyId;
        }

        private static readonly EndlessChallengeKind[] OriginChampionConditions = {
            EndlessChallengeKind.Assault, EndlessChallengeKind.Bulwark, EndlessChallengeKind.Vitality,
            EndlessChallengeKind.Precision, EndlessChallengeKind.Vanguard, EndlessChallengeKind.Rearguard
        };
        private const string OriginChampionMasteryId = "origin-champion-mastery";
        private static string OriginChampionProof(EndlessChallengeKind condition) => "origin-champion/" + condition;

        public int OriginChampionConditionsMastered => Array.FindAll(OriginChampionConditions,
            condition => Progress.HasScenarioAchievement(OriginChampionProof(condition))).Length;
        public int OriginChampionConditionCount => OriginChampionConditions.Length;
        public bool HasOriginChampionMastery => Progress.HasScenarioAchievement(OriginChampionMasteryId);

        private static void RecordOriginChampionCondition(WorldProgress updated, EndlessChallengeKind condition)
        {
            if (Array.IndexOf(OriginChampionConditions, condition) < 0) return;
            updated.GrantScenarioAchievement(OriginChampionProof(condition));
            if (updated.HasScenarioAchievement(OriginChampionMasteryId) ||
                !Array.TrueForAll(OriginChampionConditions, kind => updated.HasScenarioAchievement(OriginChampionProof(kind)))) return;
            updated.GrantScenarioAchievement(OriginChampionMasteryId);
            int kits = GameBalance.Current.OriginChampionMasteryKitReward;
            if (kits > 0) updated.GrantRewardItem(ItemIds.FieldRecoveryKit, kits);
        }

        private void CompleteEndlessSlot(WorldProgress updated, MapDefinition map, MapNodeDefinition node,
            int? coins = null, ItemGrant[] treasure = null, int crystals = 0, EndlessChallengeKind challenge = EndlessChallengeKind.None)
        {
            if (IsRegionalPostgameSlot(updated, map, node))
            {
                CompleteRegionalPostgameSlot(updated, map, node, coins, treasure, crystals);
                return;
            }
            var current = updated.Endless ?? new EndlessProgress(EndlessRunSeed(map), 0, 0, node.Id);
            if (current.HasResolvedSlot(node.Id)) return;
            updated.Endless = current.ResolveSlot(node.Id);
            GrantEndlessSlotRewards(updated, map, node, coins, treasure, crystals);
            if (node.Trigger == NodeTrigger.Boss)
            {
                if (map.IsEndless) RecordOriginChampionCondition(updated, challenge);
                int interval = GameBalance.Current.EndlessMilestoneDepths;
                if (interval > 0 && ((long)current.Depth + 1) % interval == 0)
                    updated.AddCrystals(GameBalance.Current.WorldCompletionCrystalReward);
            }
            if (UsesInterconnectedPostgame(map))
            {
                var world = updated.Endless.GetPostgameWorld(map.Id);
                updated.Endless = updated.Endless.WithPostgameWorld(world.RecordObjectiveSlot(node.Id));
                OnPostgameSlotResolved(updated, map, node);
            }
        }

        private void GrantEndlessSlotRewards(WorldProgress updated, MapDefinition map, MapNodeDefinition node,
            int? coins, ItemGrant[] treasure, int crystals)
        {
            long coinReward = coins ?? node.RewardCoins;
            if (updated.Endless?.PostgameActive == true)
            {
                var rules = GameBalance.Current;
                int depth = map.IsEndless ? updated.Endless.Depth : updated.Endless.GetPostgameWorld(map.Id)?.GetSlot(node.Id).challengeDepth ?? 0;
                int tier = Math.Min(5, depth / Math.Max(1, rules.EndlessDepthsPerDifficultyTier));
                coinReward += (long)rules.PostgameCoinsPerDifficultyTier * tier;
            }
            updated.AddCoins((int)Math.Min(int.MaxValue, coinReward));
            updated.AddCrystals(crystals);
            if (node.Trigger == NodeTrigger.Treasure)
                foreach (var reward in treasure ?? node.ChestItems) updated.GrantRewardItem(reward.ItemId, reward.Count);
            if (node.Trigger == NodeTrigger.Boss)
                updated.GrantRewardItem(ItemIds.Prism(map.Element), GameBalance.Current.GuardianPrismReward);
            AddEarnedAdOffer(updated, map.IsEndless ? Core.Advertising.AdOpportunity.OriginReward : Core.Advertising.AdOpportunity.EndlessReward);
        }
    }
}
