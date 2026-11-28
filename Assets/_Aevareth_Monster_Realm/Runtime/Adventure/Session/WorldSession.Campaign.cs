using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private RealmAdventureCatalog _campaignCatalog;

        private MapDefinition[] CampaignWorlds => _adventureCatalog?.Worlds?.Length > 0
            ? _adventureCatalog.Worlds
            : (_campaignCatalog ??= RealmAdventureCatalog.Load())?.Worlds ?? Array.Empty<MapDefinition>();

        private int CampaignWorldIndex(MapDefinition map) => Array.IndexOf(CampaignWorlds, map);

        private MapDefinition CampaignPredecessor(MapDefinition map)
        {
            int index = CampaignWorldIndex(map);
            return index > 0 ? CampaignWorlds[index - 1] : null;
        }

        public bool CampaignCompleted
        {
            get
            {
                var worlds = CampaignWorlds;
                for (int index = worlds.Length - 1; index >= 0; index--)
                    if (worlds[index] != null && !worlds[index].IsEndless)
                        return IsCampaignWorldCompleted(worlds[index], Progress);
                return false;
            }
        }

        private bool IsCampaignWorldCompleted(MapDefinition map, WorldProgress progress)
        {
            if (map.IsEndless) return false;
            if (progress.HasStoryFlag(LegacyCampaignCompletionFlag(map.Id))) return true;
            var boss = CampaignBoss(map);
            return boss != null && progress.HasGameplayEncounterVictory(map.Id, boss.Id) &&
                (progress.HasCommerceClaim(WorldCompletionClaim(map)) || RequiredGameplayObjectivesMet(map, progress));
        }

        private static MapNodeDefinition CampaignBoss(MapDefinition map)
        {
            var node = map != null ? FindNode(map, map.GuardianChallengeNodeId) : null;
            return node?.Trigger == NodeTrigger.Boss && !node.IsRetired ? node : null;
        }

        internal bool IsCampaignBossEncounter(MapDefinition map, MapNodeDefinition node) =>
            map?.IsEndless != true && CampaignWorldIndex(map) >= 0 && node != null && CampaignBoss(map) == node &&
            !IsRegionalPostgameSlot(Progress, map, node);

        private bool TryGetCampaignLockedReason(MapDefinition map, WorldProgress progress, out string reason)
        {
            reason = string.Empty;
            int index = CampaignWorldIndex(map);
            if (index < 0) return false;
            if (index == 0 || progress.HasStoryFlag(LegacyCampaignAccessFlag(map.Id))) return true;
            var previous = CampaignWorlds[index - 1];
            if (previous == null) reason = "The previous world is unavailable.";
            else if (!IsCampaignWorldCompleted(previous, progress))
                reason = "Complete the required objectives and defeat the boss of " + previous.DisplayName + " to unlock this world.";
            return true;
        }

        private bool IsScenarioWorldAvailable(WorldProgress progress, string worldId)
        {
            var map = Array.Find(ScenarioCatalog?.Worlds ?? Array.Empty<MapDefinition>(), item => item != null && item.Id == worldId);
            return map != null ? !map.IsEndless && TryGetCampaignLockedReason(map, progress, out string reason) && reason.Length == 0
                : progress.IsScenarioWorldUnlocked(worldId);
        }

        private static string LegacyCampaignAccessFlag(string mapId) => "campaign-legacy-access:" + mapId;
        private static string LegacyCampaignCompletionFlag(string mapId) => "campaign-legacy-completion:" + mapId;

        private static void MigrateCampaignAccess(WorldProgress progress, int version)
        {
            var worlds = RealmAdventureCatalog.Load()?.Worlds ?? Array.Empty<MapDefinition>();
            bool hadCampaign = version >= CampaignFoundationSaveVersion;
            for (int index = 0; index < worlds.Length; index++)
            {
                var world = worlds[index];
                if (world == null) continue;
                bool hadPassage = FindNode(world, world.CampaignCompletionNodeId)?.Trigger == NodeTrigger.Portal;
                if ((hadCampaign || hadPassage) && HasReachedWorld(progress, world.Id))
                    progress.GrantStoryFlag(LegacyCampaignAccessFlag(world.Id));
                if (world.IsEndless) continue;
                var boss = CampaignBoss(world);
                if (boss != null && progress.HasCompleted(world.Id, boss.Id) &&
                    progress.HasStoryFlag(WorldUnlockEarnedFlag(world.Id, boss.Id)))
                    progress.RecordGameplayEncounterVictory(world.Id, boss.Id);

                // Retain finished chapters and the access they had already earned. A position
                // at a gate records a visit, while a completion record belongs to the old rules.
                bool finished = (hadCampaign || hadPassage) && progress.HasCompleted(world.Id, world.CampaignCompletionNodeId) ||
                    progress.HasCompleted(world.Id, world.CampaignGuardianNodeId);
                if (hadCampaign && !finished && progress.IsScenarioWorldCompleted(world.Id))
                    finished = index == 0 || progress.HasStoryFlag(LegacyCampaignAccessFlag(world.Id));
                if (!finished) continue;
                progress.GrantStoryFlag(LegacyCampaignCompletionFlag(world.Id));
                if (index + 1 < worlds.Length && worlds[index + 1] != null)
                    progress.GrantStoryFlag(LegacyCampaignAccessFlag(worlds[index + 1].Id));
            }
        }

        private bool IsEndlessConvergencePassage(MapDefinition source, MapNodeDefinition node,
            MapDefinition destination, bool fromPlatformer) =>
            fromPlatformer && ReferenceEquals(source, destination) && source.IsEndless &&
            CampaignWorldIndex(source) >= 0 && node.Id == "convergence-gate" && node.TargetNodeId == "arrival";

        private void AdvanceEndlessConvergence(WorldProgress updated, MapDefinition map, string checkpointId)
        {
            var previous = updated.Endless ?? new EndlessProgress(SkillLearning.Seed(Progress.SkillSeed, map.Id), 0, 0, checkpointId);
            updated.Endless = previous.Advance(checkpointId);
            if (!updated.Endless.PostgameActive) return;
            var origin = updated.Endless.GetPostgameWorld(map.Id);
            if (origin != null) updated.Endless = updated.Endless.WithPostgameWorld(origin.NextObjectiveRound());
            int depth = updated.Endless.Depth;
            int interval = GameBalance.Current.EndlessMilestoneDepths;
            int rotation = GameBalance.Current.PostgameInvasionCycles;
            foreach (var world in CampaignWorlds)
            {
                if (world == null || world.IsEndless) continue;
                var reason = PostgameRegenerationPolicy.Convergence;
                if (interval > 0 && depth % interval == 0) reason |= PostgameRegenerationPolicy.Milestone;
                if (rotation > 0 && depth % rotation == 0) reason |= PostgameRegenerationPolicy.RotatingEvent;
                RegeneratePostgameWorld(updated, world, reason, depth);
            }
        }

        internal bool TrySaveEndlessCheckpoint(MapDefinition map, int runSeed, int depth, string checkpointId)
        {
            if (map == null || !map.IsEndless || CampaignWorldIndex(map) < 0 || !IsWorldUnlocked(map) ||
                Progress.CurrentMapId != map.Id || IsTravelling || Encounter != null || HasPendingBattle)
                return CommerceFail("Enter the unlocked endless world before saving a run.");
            int bestDepth = Math.Max(Progress.Endless?.BestDepth ?? 0, depth);
            var old = Progress.Endless;
            if (HasPublishedEndlessSlots(map) &&
                (runSeed != EndlessRunSeed(map) || depth != EndlessDepth))
                return CommerceFail("Advance this run through the convergence gate.");
            var checkpoint = old != null && old.RunSeed == runSeed && old.Depth == depth
                ? old.WithCheckpoint(checkpointId) : new EndlessProgress(runSeed, depth, bestDepth, checkpointId);
            if (!checkpoint.IsValid) return CommerceFail("The endless checkpoint is invalid.");
            var updated = Progress.Copy();
            updated.Endless = checkpoint;
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }
    }
}
