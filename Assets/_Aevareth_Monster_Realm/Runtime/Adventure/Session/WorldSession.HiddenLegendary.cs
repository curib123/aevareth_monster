namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        /// <summary>Recognizes the authored unique species, not older native-species postgame challenges.</summary>
        public static MonsterDefinition HiddenLegendary(MapNodeDefinition node)
        {
            if (node == null || node.Trigger != NodeTrigger.Wild || node.WildPool == null || node.WildPool.Length != 1)
                return null;
            var monster = node.WildPool[0];
            return monster != null && monster.Type == MonsterType.Legendary &&
                (monster.AcquisitionMethods & MonsterAcquisitionMethods.SecretEncounter) != 0 ? monster : null;
        }

        public static string LegendaryDiscoveredFlag(string monsterId) => "legendary-discovered:" + monsterId;
        public static string LegendaryDefeatedFlag(string monsterId) => "legendary-defeated:" + monsterId;
        public static string LegendaryCapturedFlag(string monsterId) => "legendary-captured:" + monsterId;

        /// <summary>Permanent encounter availability; normal world and exploration gates remain separate.</summary>
        public bool IsHiddenLegendaryAvailable(MapDefinition map, MapNodeDefinition node)
        {
            ValidateNode(map, node);
            var monster = HiddenLegendary(node);
            if (monster == null) return false;
            // Released companions retain their experience entry, even when first acquired at level one.
            // Older completed hidden nodes also retain the already-earned defeat/capture outcome.
            return !Progress.HasStoryFlag(LegendaryDefeatedFlag(monster.Id)) &&
                !Progress.HasStoryFlag(LegendaryCapturedFlag(monster.Id)) &&
                !Progress.HasCompleted(map.Id, node.Id) && !WasCaptured(monster.Id) &&
                !Progress.MonsterExperience.ContainsKey(monster.Id);
        }

        private bool RecordHiddenLegendaryDiscovery(MonsterDefinition monster)
        {
            string flag = LegendaryDiscoveredFlag(monster.Id);
            if (Progress.HasStoryFlag(flag) && Progress.HasSeenMonster(monster.Id))
            {
                LastError = _loadError ?? string.Empty;
                return true;
            }
            var updated = Progress.Copy();
            updated.SeeMonster(monster.Id);
            updated.GrantStoryFlag(flag);
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }
    }
}
