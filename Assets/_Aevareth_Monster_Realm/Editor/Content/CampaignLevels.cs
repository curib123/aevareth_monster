using System;
namespace Aevareth.Adventure
{
    /// <summary>Explicit authoring of the full Atlas curve, retaining encounter identities and the opening tutorial.</summary>
    public static class CampaignLevels
    {
        public static int Chapter(MapDefinition map, RealmAdventureCatalog catalog = null)
        {
            if (map == null || map.IsEndless) return 0;
            var worlds = (catalog ?? RealmAdventureCatalog.Load())?.Worlds;
            return worlds == null ? 0 : Array.FindIndex(worlds, world => world != null && world.Id == map.Id) + 1;
        }

        public static bool IsCampaignBattle(MapNodeDefinition node) => node != null && !node.IsRetired &&
            !node.EndlessGameplay && !node.RequiresCapture && node.FixedMonster?.Kind != MonsterKind.Divine &&
            string.IsNullOrEmpty(node.ScenarioEncounterId) &&
            (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss) &&
            !(node.Id ?? string.Empty).StartsWith("postgame-", StringComparison.Ordinal) &&
            (!(node.Id ?? string.Empty).StartsWith("adv-", StringComparison.Ordinal) ||
                node.Id.EndsWith("-trial-a", StringComparison.Ordinal) || node.Id.EndsWith("-trial-b", StringComparison.Ordinal));

        public static int At(int world,double fraction)
        {
            var rules=GameBalance.Current;int low=rules.CampaignMinimum(world),high=rules.CampaignMaximum(world);
            return low+(int)Math.Round((high-low)*Math.Max(0,Math.Min(1,fraction)),MidpointRounding.AwayFromZero);
        }
        public static int For(MapDefinition map,MapNodeDefinition node,RealmAdventureCatalog catalog)
        {
            int chapter = Chapter(map, catalog);
            if (chapter < 1 || !IsCampaignBattle(node)) return node.Level;
            // Verdant's tutorial and later return duel have deliberately authored levels and team reserves.
            if (map.Id == "verdant-reach") return node.Level;
            int world = chapter - 1;
            var rules = GameBalance.Current;
            if (node.Trigger == NodeTrigger.Boss) return rules.CampaignBossLevel(chapter);
            int level;
            switch(node.Id)
            {
                case "wild-meadow":level=At(world,.10);break;
                case "wild-canopy":level=At(world,.40);break;
                case "wild-ruins":level=At(world,.70);break;
                case "sentinel":return At(world,.85);
                case "sparring":return At(world,.35);
                case "rival":return At(world,.60);
                default:
                    int offset = NodeNumber(node.Id) - 1;
                    if ((node.Id ?? string.Empty).StartsWith("habitat-", StringComparison.Ordinal))
                        offset = Array.IndexOf(Array.FindAll(map.Nodes, item => item.Id.StartsWith("habitat-", StringComparison.Ordinal)), node);
                    if ((node.Id ?? string.Empty).StartsWith("roaming-wild-", StringComparison.Ordinal))
                    {
                        int number = NodeNumber(node.Id);
                        level = number <= 2 ? rules.CampaignMinimum(world) : At(world, .70);
                        break;
                    }
                    if ((node.Id ?? string.Empty).StartsWith("adv-", StringComparison.Ordinal))
                    {
                        var trials = Array.FindAll(map.Nodes, item => item.Id.StartsWith("adv-", StringComparison.Ordinal) &&
                            (item.Id.EndsWith("-trial-a", StringComparison.Ordinal) || item.Id.EndsWith("-trial-b", StringComparison.Ordinal)));
                        int trial = Math.Max(0, Array.IndexOf(trials, node));
                        return At(world, new[] { .15, .25, .40, .50, .65, .75 }[Math.Min(trial, 5)]);
                    }
                    return rules.CampaignEncounterLevel(chapter, node.Trigger,
                        node.Trigger == NodeTrigger.Trainer ? NodeNumber(node.Id) / 3 : Math.Max(0, offset),
                        node.PostgameRole == PostgameTrainerRole.Elite);
            }
            return Math.Min(rules.CampaignBossLevel(chapter) - 3, level);
        }

        public static bool Apply(MapDefinition map, RealmAdventureCatalog catalog)
        {
            int chapter = Chapter(map, catalog);
            if (chapter < 1) return false;
            bool changed = false;
            foreach (var node in map.Nodes)
            {
                if (!IsCampaignBattle(node)) continue;
                int before = node.Level, after = For(map, node, catalog);
                if (before != after) { node.Level = after; changed = true; }
                if (map.Id != "verdant-reach")
                    foreach (var member in node.TrainerTeam ?? Array.Empty<TrainerTeamMember>())
                    {
                        int maximum = GameBalance.Current.CampaignBossLevel(chapter) +
                            (node.Trigger == NodeTrigger.Boss ? 0 : node.PostgameRole == PostgameTrainerRole.Elite ? 2 : -1);
                        int level = Math.Max(1, Math.Min(Math.Min(MonsterGrowth.MaxLevel, maximum), after + member.Level - before));
                        if (member.Level != level) { member.Level = level; changed = true; }
                        int stage = Math.Min(member.Stage, member.Monster.GetEvolutionStage(member.Monster.ResolveEncounterLevel(level)));
                        if (member.Stage != stage) { member.Stage = stage; changed = true; }
                    }
                if (node.GuaranteedWildEvolutionStage > 0 && node.FixedMonster != null)
                {
                    int stage = Math.Min(node.GuaranteedWildEvolutionStage, node.FixedMonster.GetEvolutionStage(node.FixedMonster.ResolveEncounterLevel(after)));
                    if (node.GuaranteedWildEvolutionStage != stage) { node.GuaranteedWildEvolutionStage = stage; changed = true; }
                }
                // Keep the tutorial's zero payout and authored story duels; ordinary wilds and standalone sites use the chapter rate.
                bool tutorialWild = map.Id == "verdant-reach" && node.Id == "wild-meadow";
                // A world's Guardian first clear follows its own rising schedule, whether or not its story authored the payout.
                bool guardian = node.Id == map.GuardianChallengeNodeId;
                if (guardian || node.Trigger == NodeTrigger.Wild && !tutorialWild ||
                    !node.IsStory && !node.Id.StartsWith("adv-", StringComparison.Ordinal) || node.Trigger == NodeTrigger.Boss && node.RewardCoins == 0)
                {
                    int coins = guardian ? GameBalance.Current.CampaignGuardianCoins(chapter) : GameBalance.Current.CampaignCoins(chapter, node.Trigger);
                    if (node.RewardCoins != coins) { node.RewardCoins = coins; changed = true; }
                }
            }
            return changed;
        }

        private static int NodeNumber(string id) => !string.IsNullOrEmpty(id) &&
            int.TryParse(id.Substring(id.LastIndexOf('-') + 1), out int number) ? Math.Max(1, number) : 1;
    }
}
