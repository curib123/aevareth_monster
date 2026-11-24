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
            if (progress.HasCompleted(map.Id, map.CampaignCompletionNodeId)) return true;
            if (ScenariosEnabled && progress.IsScenarioWorldCompleted(map.Id) &&
                TryGetCampaignLockedReason(map, progress, out string reason) && reason.Length == 0) return true;
            return progress.HasCompleted(map.Id, map.CampaignGuardianNodeId) &&
                (!ExplorationContent || HasCompletedWorldStory(map.Id));
        }

        private bool TryGetCampaignLockedReason(MapDefinition map, WorldProgress progress, out string reason)
        {
            reason = string.Empty;
            int index = CampaignWorldIndex(map);
            if (index < 0) return false;
            if (map.IsEndless)
            {
                var finale = CampaignPredecessor(map);
                if (finale == null) reason = "The final chapter is unavailable.";
                else if (!IsCampaignWorldCompleted(finale, progress))
                    reason = "Complete " + finale.DisplayName + " to unlock this world.";
                return true;
            }
            if (index == 0 || progress.HasStoryFlag(LegacyCampaignAccessFlag(map.Id))) return true;
            var previous = CampaignWorlds[index - 1];
            if (!IsCampaignWorldCompleted(previous, progress))
                reason = "Complete " + previous.DisplayName + " to unlock this world.";
            return true;
        }

        private bool IsScenarioWorldAvailable(WorldProgress progress, string worldId)
        {
            var map = Array.Find(ScenarioCatalog?.Worlds ?? Array.Empty<MapDefinition>(), item => item != null && item.Id == worldId);
            return map != null ? !map.IsEndless && TryGetCampaignLockedReason(map, progress, out string reason) && reason.Length == 0
                : progress.IsScenarioWorldUnlocked(worldId);
        }

        private static string LegacyCampaignAccessFlag(string mapId) => "campaign-legacy-access:" + mapId;

        private static void MigrateCampaignAccess(WorldProgress progress)
        {
            var worlds = RealmAdventureCatalog.Load()?.Worlds ?? Array.Empty<MapDefinition>();
            foreach (var world in worlds)
            {
                // The 22 previously released worlds end at a passage. Only old crossing checkpoints
                // can credit a finish; an ordinary visit only preserves the world it actually reached.
                if (world == null || FindNode(world, world.CampaignCompletionNodeId)?.Trigger != NodeTrigger.Portal ||
                    !HasReachedWorld(progress, world.Id)) continue;
                progress.GrantStoryFlag(LegacyCampaignAccessFlag(world.Id));
                if (progress.GetCurrentNodeId(world.Id) == world.CampaignCompletionNodeId)
                    progress.RecordCompletedNode(world.Id, world.CampaignCompletionNodeId);
            }
        }

        internal bool CanCompleteCampaignPassage(MapDefinition map, MapNodeDefinition node) =>
            map != null && node?.Trigger == NodeTrigger.Portal && map.CampaignCompletionNodeId == node.Id &&
            !ScenariosEnabled && (!ExplorationContent || string.IsNullOrEmpty(map.CampaignGuardianNodeId)) &&
            CampaignWorldIndex(map) >= 0 && !IsCampaignWorldCompleted(map, Progress) && Progress.CurrentMapId == map.Id &&
            CanReachPlatformerLocation(map, node, out _);

        internal bool TryCompleteCampaignPassage(MapDefinition map, MapNodeDefinition node)
        {
            if (!CanCompleteCampaignPassage(map, node)) return CommerceFail("Finish the current course at its passage.");
            var updated = Progress.Copy();
            RecordCampaignCompletion(updated, map, node);
            updated.SetCurrentNode(map.Id, node.Id);
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        private void RecordCampaignCompletion(WorldProgress updated, MapDefinition map, MapNodeDefinition node)
        {
            updated.RecordCompletedNode(map.Id, node.Id);
            updated.GrantStoryFlag(WorldUnlockEarnedFlag(map.Id, node.Id));
            SnapshotWorldUnlockHistory(Progress, updated, map.Id, node.Id);
        }

        private bool IsEndlessConvergencePassage(MapDefinition source, MapNodeDefinition node,
            MapDefinition destination, bool fromPlatformer) =>
            fromPlatformer && ReferenceEquals(source, destination) && source.IsEndless &&
            CampaignWorldIndex(source) >= 0 && node.Id == "convergence-gate" && node.TargetNodeId == "arrival";

        private void AdvanceEndlessConvergence(WorldProgress updated, MapDefinition map, string checkpointId)
        {
            var previous = Progress.Endless;
            int depth = (previous?.Depth ?? 0) + 1;
            updated.Endless = new EndlessProgress(previous?.RunSeed ?? SkillLearning.Seed(Progress.SkillSeed, map.Id),
                depth, Math.Max(previous?.BestDepth ?? 0, depth), checkpointId);
        }

        internal bool TrySaveEndlessCheckpoint(MapDefinition map, int runSeed, int depth, string checkpointId)
        {
            if (map == null || !map.IsEndless || CampaignWorldIndex(map) < 0 || !CampaignCompleted ||
                Progress.CurrentMapId != map.Id || IsTravelling || Encounter != null || HasPendingBattle)
                return CommerceFail("Enter the unlocked endless world before saving a run.");
            int bestDepth = Math.Max(Progress.Endless?.BestDepth ?? 0, depth);
            var checkpoint = new EndlessProgress(runSeed, depth, bestDepth, checkpointId);
            if (!checkpoint.IsValid) return CommerceFail("The endless checkpoint is invalid.");
            var updated = Progress.Copy();
            updated.Endless = checkpoint;
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }
    }
}
