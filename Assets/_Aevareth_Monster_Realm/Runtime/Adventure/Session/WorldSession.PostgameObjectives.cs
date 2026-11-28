using System;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private PostgameObjective PostgameObjectiveFor(MapDefinition map, PostgameWorldProgress world)
        {
            var rotation = map.PostgameObjectiveRotation?.Length > 0 ? map.PostgameObjectiveRotation :
                GameBalance.Current.PostgameObjectiveRotation;
            var eligible = (rotation ?? Array.Empty<PostgameObjective>()).Where(objective => objective.IsValid &&
                map.Nodes.Count(node => CountsForPostgameObjective(map, node, objective.Trigger)) >= objective.Count).ToArray();
            if (eligible.Length == 0) return default;
            int offset = SkillLearning.Seed(EndlessRunSeed(map), map.Id + "/objective") % eligible.Length;
            return eligible[(int)(((long)world.ObjectiveRound + offset) % eligible.Length)];
        }

        private static bool CountsForPostgameObjective(MapDefinition map, MapNodeDefinition node, NodeTrigger trigger) =>
            node != null && !node.IsRetired && node.Trigger == trigger && (node.PostgameGameplay || node.EndlessGameplay) &&
            (trigger != NodeTrigger.Boss || node.Id == map.GuardianChallengeNodeId);

        private void OnPostgameSlotResolved(WorldProgress updated, MapDefinition map, MapNodeDefinition node)
        {
            var world = updated.Endless?.GetPostgameWorld(map.Id);
            if (world == null) return;
            if (world.ObjectiveClaimed)
            {
                if (node.Trigger != NodeTrigger.Boss) return;
                world = world.NextObjectiveRound();
                if (world.ObjectiveClaimed) return;
            }
            world = world.RecordObjectiveSlot(node.Id);
            var target = PostgameObjectiveFor(map, world);
            int completed = CountPostgameObjective(map, world, target.Trigger);
            if (!target.IsValid || completed < target.Count)
            {
                updated.Endless = updated.Endless.WithPostgameWorld(world);
                return;
            }

            updated.Endless = updated.Endless.WithPostgameWorld(world.ClaimObjective());
            updated.AddCoins(target.Coins);
            updated.AddCrystals(target.Crystals);
            RegeneratePostgameWorld(updated, map, PostgameRegenerationPolicy.WorldObjective, EndlessDepth, node.Id);
        }

        private static int CountPostgameObjective(MapDefinition map, PostgameWorldProgress world, NodeTrigger trigger) =>
            map.Nodes.Count(node => CountsForPostgameObjective(map, node, trigger) && world.HasObjectiveSlot(node.Id));

        private MapNodeDefinition FindRegionalPostgameObjective(MapDefinition map)
        {
            var world = Progress.Endless.GetPostgameWorld(map.Id);
            if (world == null || world.ObjectiveClaimed) return null;
            var target = PostgameObjectiveFor(map, world);
            return target.IsValid ? map.Nodes.FirstOrDefault(node => CountsForPostgameObjective(map, node, target.Trigger) &&
                !world.HasObjectiveSlot(node.Id) && HasNodeEvent(map, node)) : null;
        }

        private string GetRegionalPostgameObjective(MapDefinition map)
        {
            var world = Progress.Endless?.GetPostgameWorld(map.Id);
            if (world == null || world.ObjectiveClaimed) return null;
            var target = PostgameObjectiveFor(map, world);
            if (!target.IsValid) return null;
            int current = CountPostgameObjective(map, world, target.Trigger);
            return target.Trigger switch
            {
                NodeTrigger.Wild => $"Resolve wild encounters ({current}/{target.Count}).",
                NodeTrigger.Trainer => $"Defeat trainers ({current}/{target.Count}).",
                NodeTrigger.Treasure => $"Open chests ({current}/{target.Count}).",
                NodeTrigger.Boss => "Defeat the world boss.",
                _ => null
            };
        }

        internal (int Coins, int Crystals) GetRegionalPostgameObjectiveRewards(MapDefinition map)
        {
            var world = UsesInterconnectedPostgame(map) && !map.IsEndless ? Progress.Endless.GetPostgameWorld(map.Id) : null;
            if (world == null || world.ObjectiveClaimed) return default;
            var objective = PostgameObjectiveFor(map, world);
            return (objective.Coins, objective.Crystals);
        }
    }
}
