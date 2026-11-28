using System;
using System.Globalization;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public bool IsPostgameAdventureActive => Progress.Endless?.PostgameActive == true;
        public string PostgameCampaignReturnWorldId => Progress.Endless?.CampaignReturnWorldId ?? string.Empty;
        public bool IsPostgameAdventureAvailable
        {
            get
            {
                var worlds = CampaignWorlds;
                return worlds.Length > 1 && worlds.All(world => world != null &&
                    (world.IsEndless ? HasPublishedEndlessSlots(world) : IsCampaignWorldCompleted(world, Progress))) &&
                    worlds.Any(world => !world.IsEndless && world.Nodes != null && world.Nodes.Any(node => node?.PostgameGameplay == true));
            }
        }

        private bool UsesInterconnectedPostgame(MapDefinition map) =>
            IsPostgameAdventureActive && map != null && Progress.Endless.GetPostgameWorld(map.Id) != null && CampaignWorldIndex(map) >= 0;

        private static bool IsRegionalPostgameSlot(WorldProgress progress, MapDefinition map, MapNodeDefinition node) =>
            map != null && !map.IsEndless && node != null && (node.PostgameGameplay || node.EndlessGameplay) &&
            progress.Endless?.PostgameActive == true && progress.Endless.GetPostgameWorld(map.Id) != null;

        public int GetPostgameWorldGeneration(MapDefinition map) => Progress.Endless?.GetPostgameWorld(map?.Id)?.Generation ?? 0;

        private int EncounterDepth(MapDefinition map, MapNodeDefinition node) =>
            IsRegionalPostgameSlot(Progress, map, node) ? EffectivePostgameSlot(map, node).challengeDepth : EndlessDepth;

        public bool TryLeavePostgameAdventure(MapDefinition campaignWorld)
        {
            if (!IsPostgameAdventureActive || campaignWorld == null || campaignWorld.IsEndless ||
                CampaignWorldIndex(campaignWorld) < 0 || !IsWorldUnlocked(campaignWorld))
                return CommerceFail("Select an unlocked campaign world to return to.");
            string blocked = GetCrossWorldTravelBlockedReason();
            if (!string.IsNullOrEmpty(blocked)) return CommerceFail(blocked);
            if (!string.IsNullOrEmpty(_loadError)) return CommerceFail(_loadError);
            var landing = FindNode(campaignWorld, Progress.GetCampaignCheckpointId(campaignWorld.Id)) ??
                FindNode(campaignWorld, "arrival");
            if (landing == null) return CommerceFail("The campaign has no saved landing.");
            var updated = Progress.Copy();
            updated.Endless = updated.Endless.SetPostgameMode(false, null);
            updated.SetCurrentMap(campaignWorld.Id);
            updated.SetCurrentNode(campaignWorld.Id, landing.Id);
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        public string GetPostgameEntryCheckpointId(MapDefinition map)
        {
            if (map == null) return string.Empty;
            string location = Progress.Endless?.GetPostgameWorld(map.Id)?.CheckpointId;
            if (string.IsNullOrEmpty(location) && map.IsEndless) location = Progress.Endless?.CheckpointId;
            return !string.IsNullOrEmpty(location) ? location : FindNode(map, "arrival")?.Id ?? string.Empty;
        }

        private void PreparePostgameArrival(WorldProgress updated, MapDefinition map, bool activate)
        {
            string from = updated.CurrentMapId;
            if (!IsPostgameAdventureActive && activate && map.IsEndless && CampaignWorldIndex(map) >= 0 && IsPostgameAdventureAvailable)
            {
                var previous = updated.Endless ?? new EndlessProgress(EndlessRunSeed(map), 0, 0, "arrival");
                var worlds = previous.GetPostgameWorld(map.Id) != null ? null :
                    CampaignWorlds.Select(world => new PostgameWorldProgress(world.Id,
                        world.IsEndless ? previous.CheckpointId : null)).ToArray();
                string returnWorld = CampaignWorlds.Any(world => world.Id == from && !world.IsEndless) ? from : CampaignWorlds[0].Id;
                updated.Endless = previous.SetPostgameMode(true, returnWorld, worlds);
            }
            var entering = updated.Endless?.PostgameActive == true && !map.IsEndless ? updated.Endless.GetPostgameWorld(map.Id) : null;
            if (entering != null && string.IsNullOrEmpty(entering.CheckpointId))
                updated.Endless = updated.Endless.WithPostgameWorld(entering.WithInitialChallengeDepth(updated.Endless.Depth));
            if (activate && updated.Endless?.PostgameActive == true && !string.IsNullOrEmpty(from) && from != map.Id && !map.IsEndless)
                RegeneratePostgameWorld(updated, map, PostgameRegenerationPolicy.WorldRevisit, updated.Endless.Depth);
        }

        private PostgameSlotProgress EffectivePostgameSlot(MapDefinition map, MapNodeDefinition node)
        {
            var world = Progress.Endless.GetPostgameWorld(map.Id);
            var slot = world.GetSlot(node.Id);
            long deadline = PostgameCooldownDeadline(node, slot);
            if (world.Generation == int.MaxValue || deadline == 0 || EncounterUtcNow < deadline) return slot;
            return FreshPostgameSlot(node, slot.generation + 1, EndlessDepth);
        }

        private static long PostgameCooldownDeadline(MapNodeDefinition node, PostgameSlotProgress slot) =>
            !slot.Resolved || (node.PostgameRegeneration & PostgameRegenerationPolicy.Cooldown) == 0 || node.RespawnCooldownSeconds <= 0
                ? 0 : Math.Min(DateTime.MaxValue.Ticks,
                    slot.resolvedAtUtcTicks + node.RespawnCooldownSeconds * TimeSpan.TicksPerSecond);

        private static PostgameSlotProgress FreshPostgameSlot(MapNodeDefinition node, int generation, int depth) =>
            new PostgameSlotProgress { slotId = node.Id, generation = generation, challengeDepth = depth };

        private bool PreparePostgameInteraction(MapDefinition map, MapNodeDefinition node)
        {
            if (!IsRegionalPostgameSlot(Progress, map, node)) return true;
            var world = Progress.Endless.GetPostgameWorld(map.Id);
            var old = world.GetSlot(node.Id);
            var next = EffectivePostgameSlot(map, node);
            if (old.generation == next.generation) return true;
            var updated = Progress.Copy();
            updated.Endless = updated.Endless.WithPostgameWorld(world.WithSlot(next).AdvanceGeneration());
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        private int PostgameSlotGeneration(MapDefinition map, MapNodeDefinition node) => EffectivePostgameSlot(map, node).generation;

        private int EncounterGeneration(MapDefinition map, MapNodeDefinition node) =>
            IsRegionalPostgameSlot(Progress, map, node) ? PostgameSlotGeneration(map, node) : EndlessDepth;

        private string EndlessOccurrenceId(MapDefinition map, MapNodeDefinition node) =>
            IsRegionalPostgameSlot(Progress, map, node)
                ? EndlessRunSeed(map).ToString(CultureInfo.InvariantCulture) + ":" + PostgameSlotGeneration(map, node).ToString(CultureInfo.InvariantCulture)
                : EndlessOccurrenceId(map);

        private void RegeneratePostgameWorld(WorldProgress updated, MapDefinition map, PostgameRegenerationPolicy trigger,
            int challengeDepth, string exceptSlot = null)
        {
            var world = updated.Endless?.GetPostgameWorld(map.Id);
            if (world == null || world.Generation == int.MaxValue) return;
            var initial = world;
            foreach (var node in map.Nodes ?? Array.Empty<MapNodeDefinition>())
            {
                if (!IsRegionalPostgameSlot(updated, map, node) || node.IsRetired || !WorldProgress.ValidScenarioId(node.Id) || node.Id == exceptSlot ||
                    (node.PostgameRegeneration & trigger) == 0) continue;
                var slot = world.GetSlot(node.Id);
                if (!slot.Resolved) continue;
                world = world.WithSlot(FreshPostgameSlot(node, slot.generation + 1, challengeDepth));
            }
            if (!ReferenceEquals(initial, world)) world = world.AdvanceGeneration();
            if ((trigger & (PostgameRegenerationPolicy.Convergence | PostgameRegenerationPolicy.Milestone)) != 0)
                world = world.NextObjectiveRound();
            if (!ReferenceEquals(initial, world)) updated.Endless = updated.Endless.WithPostgameWorld(world);
        }

        private long NextPostgameRespawnUtcTicks(MapDefinition map, long now)
        {
            var world = Progress.Endless?.GetPostgameWorld(map.Id);
            if (!IsPostgameAdventureActive || world == null || world.Generation == int.MaxValue) return 0;
            long next = 0;
            foreach (var node in map.Nodes ?? Array.Empty<MapNodeDefinition>())
            {
                if (!IsRegionalPostgameSlot(Progress, map, node) || node.IsRetired) continue;
                long deadline = PostgameCooldownDeadline(node, world.GetSlot(node.Id));
                if (deadline > now && (next == 0 || deadline < next)) next = deadline;
            }
            return next;
        }

        private void CompleteRegionalPostgameSlot(WorldProgress updated, MapDefinition map, MapNodeDefinition node,
            int? coins, ItemGrant[] treasure, int crystals)
        {
            var world = updated.Endless.GetPostgameWorld(map.Id);
            var slot = world.GetSlot(node.Id);
            if (slot.Resolved) return;
            slot.resolvedAtUtcTicks = Math.Max(1L, EncounterUtcNow);
            updated.Endless = updated.Endless.WithPostgameWorld(world.WithSlot(slot).RecordObjectiveSlot(node.Id));
            GrantEndlessSlotRewards(updated, map, node, coins, treasure, crystals);
            if (node.Trigger == NodeTrigger.Boss)
                RegeneratePostgameWorld(updated, map, PostgameRegenerationPolicy.WorldBoss, EndlessDepth, node.Id);
            OnPostgameSlotResolved(updated, map, node);
        }
    }
}
