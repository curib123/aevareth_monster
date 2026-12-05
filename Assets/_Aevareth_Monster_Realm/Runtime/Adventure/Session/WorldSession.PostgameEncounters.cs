using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private int InterconnectedLevel(MapDefinition map, MapNodeDefinition node)
        {
            var band = InterconnectedLevelBand(map, node);
            int minimum = band.MinimumLevel;
            if (node.Trigger == NodeTrigger.Boss || node.Trigger == NodeTrigger.Trainer && node.PostgameRole == PostgameTrainerRole.Elite)
                minimum += (band.MaximumLevel - minimum) / 2;
            return new Random(EndlessSeed(map, node, "level")).Next(minimum, band.MaximumLevel + 1);
        }

        private PostgameLevelBand InterconnectedLevelBand(MapDefinition map, MapNodeDefinition node)
        {
            int tier = (int)Math.Min(int.MaxValue, 1L + EncounterDepth(map, node));
            return GameBalance.Current.PostgameLevelsForTier(tier);
        }

        private EnemyStrategy InterconnectedStrategy(MapDefinition map, MapNodeDefinition node)
        {
            if (node.Strategy != EnemyStrategy.Balanced) return node.Strategy;
            if (node.Trigger == NodeTrigger.Boss || node.PostgameRole == PostgameTrainerRole.Elite)
                return EnemyStrategy.Adaptive;
            if (node.Trigger != NodeTrigger.Trainer) return EnemyStrategy.Balanced;
            if (node.PostgameRole == PostgameTrainerRole.DivineChallenger) return EnemyStrategy.Controller;
            return (EnemyStrategy)new Random(EndlessSeed(map, node, "strategy")).Next((int)EnemyStrategy.Adaptive + 1);
        }

        private MonsterDefinition[] InterconnectedRoster(MapDefinition map, MapNodeDefinition node)
        {
            int cycle = EncounterGeneration(map, node);
            int interval = GameBalance.Current.PostgameInvasionCycles;
            var native = map.EncounterPool ?? Array.Empty<MonsterDefinition>();
            var compatible = map.PostgameRoster ?? Array.Empty<MonsterDefinition>();
            var roster = cycle > 0 && interval > 0 && cycle % interval == 0 ? native.Concat(compatible) : native;
            if (node.Trigger == NodeTrigger.Trainer && node.PostgameRole == PostgameTrainerRole.ElementalSpecialist)
            {
                var converging = map.ConvergingElements;
                var elements = converging?.Length > 0 ? converging : new[] { map.Element };
                var candidates = converging?.Length > 0 ? native.Concat(compatible) : roster;
                var specialists = OrderedPostgameRoster(candidates.Where(monster =>
                    monster != null && elements.Contains(monster.Element)), MonsterKind.Wild);
                if (specialists.Length > 0) return specialists;
            }
            return OrderedPostgameRoster(roster, MonsterKind.Wild);
        }

        private static MonsterDefinition[] OrderedPostgameRoster(IEnumerable<MonsterDefinition> candidates, MonsterKind kind) =>
            candidates.Where(monster => IsEndlessCandidate(monster, kind)).GroupBy(monster => monster.Id, StringComparer.Ordinal)
                .Select(family => family.First()).OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();

        private MonsterDefinition[] InterconnectedDivineRoster(MapDefinition map, MapNodeDefinition node)
        {
            var candidates = map.IsEndless && node.WildPool?.Length > 0 ? node.WildPool : map.PostgameDivineRoster;
            return OrderedPostgameRoster(candidates ?? Array.Empty<MonsterDefinition>(), MonsterKind.Divine);
        }

        private (MonsterDefinition Monster, int Stage) InterconnectedCoverage(MapDefinition map, MapNodeDefinition node)
        {
            var band = InterconnectedLevelBand(map, node);
            int generation = EncounterGeneration(map, node);
            if (node.RequiresCapture)
            {
                var divine = InterconnectedDivineRoster(map, node);
                if (divine.Length == 0) return default;
                int start = SkillLearning.Seed(EndlessRunSeed(map), node.Id + "/divine") % divine.Length;
                var monster = divine[(int)(((long)start + generation) % divine.Length)];
                int maximum = monster.GetEvolutionStage(monster.ResolveEncounterLevel(band.MinimumLevel));
                var forms = EligiblePostgameForms(monster, maximum);
                return forms.Length == 0 ? default : (monster, forms[generation / divine.Length % forms.Length]);
            }

            var roster = OrderedPostgameRoster(map.EncounterPool ?? Array.Empty<MonsterDefinition>(), MonsterKind.Wild);
            if (roster.Length == 0) return default;
            int ordinal = 0;
            foreach (var site in map.Nodes)
            {
                if (ReferenceEquals(site, node)) break;
                if (site != null && !site.IsRetired && site.Trigger == NodeTrigger.Wild && !site.RequiresCapture &&
                    (site.PostgameGameplay || map.IsEndless && site.EndlessGameplay)) ordinal++;
            }
            var pairs = new List<(MonsterDefinition Monster, int Stage)>();
            var stages = roster.Select(monster => EligiblePostgameForms(monster,
                monster.GetEvolutionStage(monster.ResolveEncounterLevel(band.MinimumLevel)))).ToArray();
            for (int round = 0; round < MonsterGrowth.MaxEvolutionStage; round++)
            for (int i = 0; i < roster.Length; i++)
                if (round < stages[i].Length) pairs.Add((roster[i], stages[i][(round + i) % stages[i].Length]));
            if (ordinal >= pairs.Count) return default;
            int offset = SkillLearning.Seed(EndlessRunSeed(map), map.Id + "/native-coverage") % pairs.Count;
            return pairs[(int)(((long)offset + generation + ordinal) % pairs.Count)];
        }

        private static int[] EligiblePostgameForms(MonsterDefinition monster, int maximum) =>
            Enumerable.Range(1, maximum).Where(monster.HasEvolutionStage).ToArray();

        private TrainerTeamMember[] InterconnectedTrainerTeam(MapDefinition map, MapNodeDefinition node)
        {
            var roster = InterconnectedRoster(map, node);
            var divine = node.PostgameRole == PostgameTrainerRole.DivineChallenger ? InterconnectedDivineRoster(map, node) :
                Array.Empty<MonsterDefinition>();
            if (roster.Length == 0) return Array.Empty<TrainerTeamMember>();
            int start = node.Trigger == NodeTrigger.Boss || node.PostgameRole == PostgameTrainerRole.Elite || divine.Length > 0 ? 2 : 1;
            int growth = Math.Min(4, EncounterDepth(map, node) / Math.Max(1, GameBalance.Current.EndlessDepthsPerTeamMember));
            int count = Math.Min(roster.Length + (divine.Length > 0 ? 1 : 0), Math.Min(4, start + growth));
            int level = InterconnectedLevel(map, node);
            var band = InterconnectedLevelBand(map, node);
            var random = new Random(EndlessSeed(map, node, "team"));
            var team = new TrainerTeamMember[count];
            int chosenWilds = 0;
            for (int i = 0; i < team.Length; i++)
            {
                MonsterDefinition monster;
                if (i == 0 && divine.Length > 0) monster = divine[random.Next(divine.Length)];
                else
                {
                    int selected = random.Next(chosenWilds, roster.Length);
                    monster = roster[selected];
                    roster[selected] = roster[chosenWilds];
                    roster[chosenWilds++] = monster;
                }
                int memberLevel = monster.ResolveEncounterLevel(Math.Max(band.MinimumLevel, level - (i == 0 ? 0 : 2)));
                team[i] = new TrainerTeamMember
                {
                    Monster = monster, Level = memberLevel,
                    Stage = monster.RollWildEvolutionStage(memberLevel, random.Next(), node.WildEvolutionStageWeights)
                };
            }
            return team;
        }
    }
}
