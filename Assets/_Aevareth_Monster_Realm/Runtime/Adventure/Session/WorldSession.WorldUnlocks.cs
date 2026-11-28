using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private const string AdventurePresentationPrefix = "adventure-presentation/";
        private const string RealmArrivalPrefix = "realm-arrival/";

        internal static string RealmArrivalReceipt(MapDefinition map) => "first-visit-" + map.Id;

        internal bool HasPendingRealmArrival(MapDefinition map) => map != null &&
            Progress.HasStoryFlag(RealmArrivalPrefix + map.Id) && !HasAdventurePresentation(RealmArrivalReceipt(map));

        private void QueueRealmArrival(WorldProgress updated, MapDefinition map)
        {
            if (CampaignWorldIndex(map) >= 0 && !HasReachedWorld(Progress, map.Id))
                updated.GrantStoryFlag(RealmArrivalPrefix + map.Id);
        }

        internal bool HasVisitedWorld(MapDefinition map) => map != null && HasReachedWorld(Progress, map.Id);

        internal bool HasAdventurePresentation(string id) =>
            WorldProgress.ValidScenarioId(id) && Progress.HasStoryFlag(AdventurePresentationPrefix + id);

        /// <summary>Records a presentation receipt independently of any journey outcome.</summary>
        internal bool TryAcknowledgeAdventurePresentation(string id)
        {
            if (!WorldProgress.ValidScenarioId(id)) return CommerceFail("The adventure presentation is invalid.");
            if (HasAdventurePresentation(id)) return true;
            if (IsTravelling) return CommerceFail("Finish traveling before saving this presentation.");
            var updated = Progress.Copy();
            updated.GrantStoryFlag(AdventurePresentationPrefix + id);
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        // Additive story flags keep schema-9 and older unlocked saves compatible. Old victories
        // have no earned notice, so opening an existing adventure never replays its whole campaign.
        private static string WorldUnlockEarnedFlag(string worldId, string nodeId)
            => "atlas-unlock-earned-" + worldId + "-" + nodeId;

        private static string WorldUnlockSeenFlag(MapDefinition map) => "atlas-unlock-seen-" + map.Id;

        internal bool HasAcknowledgedWorldUnlock(MapDefinition map) =>
            map != null && Progress.HasStoryFlag(WorldUnlockSeenFlag(map));

        private bool TryGetEarnedWorldUnlock(MapDefinition map, out string sourceId, out string nodeId)
        {
            var source = map != null ? CampaignPredecessor(map) : null;
            sourceId = source != null ? source.Id : map?.RequiredWorldId;
            nodeId = source != null ? source.CampaignCompletionNodeId : map?.RequiredWorldNodeId;
            if (string.IsNullOrWhiteSpace(sourceId)) return false;
            if (string.IsNullOrWhiteSpace(nodeId)) nodeId = "guardian";
            if (Progress.HasStoryFlag(WorldUnlockEarnedFlag(sourceId, nodeId))) return true;
            nodeId = CampaignBoss(source)?.Id;
            return !string.IsNullOrWhiteSpace(nodeId) && Progress.HasStoryFlag(WorldUnlockEarnedFlag(sourceId, nodeId));
        }

        /// <summary>Read-only pending presentation, in campaign order. Browsing never writes a save.</summary>
        public MapDefinition PendingWorldUnlock(IReadOnlyList<MapDefinition> maps)
        {
            if (maps == null) return null;
            foreach (MapDefinition map in maps)
                if (TryGetEarnedWorldUnlock(map, out string sourceId, out string nodeId) &&
                    !Progress.HasStoryFlag(PriorWorldVisitFlag(sourceId, nodeId, map.Id)) &&
                    !Progress.HasStoryFlag(WorldUnlockSeenFlag(map)) && IsWorldUnlocked(map))
                    return map;
            return null;
        }

        private static string PriorWorldVisitFlag(string sourceId,string nodeId,string destinationId)
            => "atlas-prior-visit-"+sourceId+"-"+nodeId+"-"+destinationId;

        private static void SnapshotWorldUnlockHistory(WorldProgress previous,WorldProgress updated,string sourceId,string nodeId)
        {
            var visited=new HashSet<string>(System.StringComparer.Ordinal);
            if(!string.IsNullOrEmpty(previous.CurrentMapId)) visited.Add(previous.CurrentMapId);
            foreach(var position in previous.CurrentNodes)
                if(!string.IsNullOrEmpty(position.Value)) visited.Add(position.Key);
            foreach(string completed in previous.CompletedNodes)
            {
                int separator=completed.IndexOf('/');
                if(separator>0) visited.Add(System.Uri.UnescapeDataString(completed.Substring(0,separator)));
            }
            foreach(string destination in visited)
                updated.GrantStoryFlag(PriorWorldVisitFlag(sourceId,nodeId,destination));
        }

        /// <summary>Finish and Skip both acknowledge only the presentation, leaving location and rewards intact.</summary>
        public bool TryAcknowledgeWorldUnlock(MapDefinition map)
        {
            if (!TryGetEarnedWorldUnlock(map, out _, out _) || !IsWorldUnlocked(map))
            { LastError = "This realm has no earned unlock to acknowledge."; return false; }
            if (Progress.HasStoryFlag(WorldUnlockSeenFlag(map))) return true;
            if (Encounter != null || IsTravelling)
            { LastError = "Finish your current journey action first."; return false; }
            WorldProgress updated = Progress.Copy();
            updated.GrantStoryFlag(WorldUnlockSeenFlag(map));
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }
    }
}
