using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        // Additive story flags keep schema-9 and older unlocked saves compatible. Old victories
        // have no earned notice, so opening an existing adventure never replays its whole campaign.
        private static string WorldUnlockEarnedFlag(string worldId, string nodeId)
            => "atlas-unlock-earned-" + worldId + "-" + nodeId;

        private static string WorldUnlockSeenFlag(MapDefinition map) => "atlas-unlock-seen-" + map.Id;

        private bool HasEarnedWorldUnlock(MapDefinition map)
            => map != null && !string.IsNullOrWhiteSpace(map.RequiredWorldId) &&
               Progress.HasStoryFlag(WorldUnlockEarnedFlag(map.RequiredWorldId,
                   string.IsNullOrWhiteSpace(map.RequiredWorldNodeId) ? "guardian" : map.RequiredWorldNodeId));

        /// <summary>Read-only pending presentation, in campaign order. Browsing never writes a save.</summary>
        public MapDefinition PendingWorldUnlock(IReadOnlyList<MapDefinition> maps)
        {
            if (maps == null) return null;
            foreach (MapDefinition map in maps)
                if (HasEarnedWorldUnlock(map) && !WasVisitedBeforeWorldUnlock(map) &&
                    !Progress.HasStoryFlag(WorldUnlockSeenFlag(map)) && IsWorldUnlocked(map))
                    return map;
            return null;
        }

        private static string PriorWorldVisitFlag(string sourceId,string nodeId,string destinationId)
            => "atlas-prior-visit-"+sourceId+"-"+nodeId+"-"+destinationId;

        private bool WasVisitedBeforeWorldUnlock(MapDefinition map)
        {
            string node=string.IsNullOrWhiteSpace(map.RequiredWorldNodeId) ? "guardian" : map.RequiredWorldNodeId;
            return Progress.HasStoryFlag(PriorWorldVisitFlag(map.RequiredWorldId,node,map.Id));
        }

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
            if (!HasEarnedWorldUnlock(map) || !IsWorldUnlocked(map))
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
