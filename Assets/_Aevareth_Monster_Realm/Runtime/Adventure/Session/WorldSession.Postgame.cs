using System;
using System.Globalization;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private const string EndlessWelcomeEarnedFlag = "endless-welcome-earned";
        internal bool HasEarnedEndlessWelcome => Progress.HasStoryFlag(EndlessWelcomeEarnedFlag);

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
                if (worlds != null) updated.GrantStoryFlag(EndlessWelcomeEarnedFlag);
            }
            var entering = updated.Endless?.PostgameActive == true && !map.IsEndless ? updated.Endless.GetPostgameWorld(map.Id) : null;
            if (entering != null && entering.InitialVisitUtcTicks == 0)
                updated.Endless = updated.Endless.WithPostgameWorld(
                    entering.WithInitialVisit(updated.Endless.Depth, Math.Max(1L, EncounterUtcNow)));
            if (activate && !string.IsNullOrEmpty(entering?.CheckpointId) && !string.IsNullOrEmpty(from) && from != map.Id)
                RegeneratePostgameWorld(updated, map, PostgameRegenerationPolicy.WorldRevisit, updated.Endless.Depth);
        }

        private PostgameSlotProgress EffectivePostgameSlot(MapDefinition map, MapNodeDefinition node) =>
            EffectivePostgameSlot(map, node, Progress.Endless.GetPostgameWorld(map.Id), EncounterUtcNow, out _);

        private PostgameSlotProgress EffectivePostgameSlot(MapDefinition map, MapNodeDefinition node, PostgameWorldProgress world,
            long now, out long nextCheck)
        {
            var slot = world.GetSlot(node.Id);
            nextCheck = 0;
            if (world.Generation == int.MaxValue || (node.PostgameRegeneration & PostgameRegenerationPolicy.Cooldown) == 0 ||
                node.RespawnCooldownSeconds <= 0 || node.EndlessMinimumDepth > EndlessDepth ||
                node.EndlessSpawnChancePercent <= 0 || (!slot.Resolved && !WasAbsentPostgameOffer(map, node, slot))) return slot;

            long anchor = slot.Resolved ? slot.resolvedAtUtcTicks :
                slot.generationUtcTicks > 0 ? slot.generationUtcTicks : world.InitialVisitUtcTicks;
            if (anchor == 0 || anchor == DateTime.MaxValue.Ticks) return slot;
            long period = node.RespawnCooldownSeconds * TimeSpan.TicksPerSecond;
            long elapsed = Math.Min((long)int.MaxValue - slot.generation, Math.Max(0L, now - anchor) / period);
            // A visible cooldown offer remains the first successful roll, even after more time passes.
            for (long cycle = 1; cycle <= elapsed; cycle++)
            {
                int generation = (int)(slot.generation + cycle);
                if (PassesEndlessOfferRoll(map, node, generation))
                    return FreshPostgameSlot(node, generation, Math.Max(slot.challengeDepth, slot.nextChallengeDepth), anchor + cycle * period);
            }
            if (slot.generation + elapsed < int.MaxValue && now < DateTime.MaxValue.Ticks)
                nextCheck = Math.Min(DateTime.MaxValue.Ticks, anchor + (elapsed + 1) * period);
            return slot;
        }

        private bool WasAbsentPostgameOffer(MapDefinition map, MapNodeDefinition node, PostgameSlotProgress slot) =>
            node.Trigger != NodeTrigger.Boss && node.EndlessMinimumDepth <= EndlessDepth &&
            node.EndlessSpawnChancePercent > 0 && node.EndlessSpawnChancePercent < 100 &&
            !PassesEndlessOfferRoll(map, node, slot.generation);

        private static PostgameSlotProgress FreshPostgameSlot(MapNodeDefinition node, int generation, int depth, long utcTicks) =>
            new PostgameSlotProgress { slotId = node.Id, generation = generation, challengeDepth = depth, generationUtcTicks = utcTicks };

        private bool PreparePostgameInteraction(MapDefinition map, MapNodeDefinition node)
        {
            if (!IsRegionalPostgameSlot(Progress, map, node)) return true;
            var world = Progress.Endless.GetPostgameWorld(map.Id);
            var old = world.GetSlot(node.Id);
            var next = EffectivePostgameSlot(map, node);
            if (old.generation == next.generation) return true;
            var updated = Progress.Copy();
            updated.Endless = updated.Endless.WithPostgameWorld(world.WithSlot(next).AdvanceGeneration(next.generation));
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
            int latestSlotGeneration = 0;
            long now = Math.Max(1L, EncounterUtcNow);
            foreach (var node in map.Nodes ?? Array.Empty<MapNodeDefinition>())
            {
                if (!IsRegionalPostgameSlot(updated, map, node) || node.IsRetired || !WorldProgress.ValidScenarioId(node.Id) || node.Id == exceptSlot ||
                    (node.PostgameRegeneration & trigger) == 0) continue;
                var slot = world.GetSlot(node.Id);
                var refreshed = EffectivePostgameSlot(map, node, world, now, out _);
                if (refreshed.generation == slot.generation)
                {
                    if (!slot.Resolved && !WasAbsentPostgameOffer(map, node, slot)) continue;
                    refreshed = FreshPostgameSlot(node, slot.generation + 1, challengeDepth, now);
                }
                latestSlotGeneration = Math.Max(latestSlotGeneration, refreshed.generation);
                world = world.WithSlot(refreshed);
            }
            if (!ReferenceEquals(initial, world)) world = world.AdvanceGeneration(latestSlotGeneration);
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
                EffectivePostgameSlot(map, node, world, now, out long deadline);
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
            slot.nextChallengeDepth = EndlessDepth;
            updated.Endless = updated.Endless.WithPostgameWorld(world.WithSlot(slot).RecordObjectiveSlot(node.Id));
            GrantEndlessSlotRewards(updated, map, node, coins, treasure, crystals);
            if (node.Trigger == NodeTrigger.Boss)
                RegeneratePostgameWorld(updated, map, PostgameRegenerationPolicy.WorldBoss, EndlessDepth, node.Id);
            OnPostgameSlotResolved(updated, map, node);
        }
    }
}
