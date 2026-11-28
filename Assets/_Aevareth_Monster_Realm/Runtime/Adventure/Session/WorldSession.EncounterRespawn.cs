using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private long EncounterUtcNow => _utcNow().ToUniversalTime().Ticks;

        private bool ConfiguredEncounterAvailable(MapDefinition map, MapNodeDefinition node)
        {
            switch (node.RespawnPolicy)
            {
                case WildRespawnPolicy.Once: return !Progress.HasCompleted(map.Id, node.Id);
                case WildRespawnPolicy.Revisit: return !Progress.IsAwaitingWorldRevisit(map.Id, node.Id);
                case WildRespawnPolicy.Cooldown: return Progress.GetEncounterRespawnUtcTicks(map.Id, node.Id) <= EncounterUtcNow;
                case WildRespawnPolicy.RepeatableTraining: return true;
                default: return false;
            }
        }

        private void RecordEncounterRespawn(WorldProgress updated, EncounterContext encounter)
        {
            var node = encounter.Node;
            long respawnAt = node.RespawnPolicy == WildRespawnPolicy.Cooldown
                ? Math.Min(DateTime.MaxValue.Ticks, EncounterUtcNow + node.RespawnCooldownSeconds * TimeSpan.TicksPerSecond)
                : 0;
            updated.AdvanceWildEncounterGeneration(encounter.Map.Id, node.Id,
                node.RespawnPolicy == WildRespawnPolicy.Revisit, respawnAt);
        }

        internal long NextEncounterRespawnUtcTicks(MapDefinition map)
        {
            if (map == null) return 0;
            long now = EncounterUtcNow, next = NextPostgameRespawnUtcTicks(map, now);
            foreach (var node in map.Nodes ?? Array.Empty<MapNodeDefinition>())
            {
                if (node == null || node.IsRetired || node.RespawnPolicy != WildRespawnPolicy.Cooldown ||
                    !node.HasValidRespawnPolicy) continue;
                long deadline = Progress.GetEncounterRespawnUtcTicks(map.Id, node.Id);
                if (deadline > now && (next == 0 || deadline < next)) next = deadline;
            }
            return next;
        }

        internal bool HasEncounterRespawnDeadlineElapsed(long deadline) => deadline > 0 && EncounterUtcNow >= deadline;
    }
}
