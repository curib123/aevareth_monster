namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private static MonsterDefinition EncounterHiddenLegendary(EncounterContext encounter) =>
            !string.IsNullOrEmpty(encounter?.Node?.ScenarioEncounterId)
                ? encounter.Enemy != null && encounter.Enemy.Type == MonsterType.Legendary ? encounter.Enemy : null
                : HiddenLegendary(encounter?.Node);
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

        /// <summary>Encounter availability for this visit, including permanent capture claims.</summary>
        public bool IsHiddenLegendaryAvailable(MapDefinition map, MapNodeDefinition node)
        {
            ValidateNode(map, node);
            var monster = HiddenLegendary(node);
            return monster != null && !Progress.IsLegendaryDepleted(map.Id, node.Id) && !HasClaimedHiddenLegendary(monster);
        }

        // Released companions retain their experience entry, even when first acquired at level one.
        private bool HasClaimedHiddenLegendary(MonsterDefinition monster) => monster != null &&
            (Progress.HasStoryFlag(LegendaryCapturedFlag(monster.Id)) || WasCaptured(monster.Id) ||
                Progress.MonsterExperience.ContainsKey(monster.Id));

        /// <summary>Ends a course visit while preserving the saved location for re-entry.</summary>
        public bool TryLeaveWorld(MapDefinition map)
        {
            ValidateMap(map);
            if (Progress.CurrentMapId != map.Id) return true;
            var updated = Progress.Copy();
            if (!updated.ClearLegendaryDepletion(map.Id)) return true;
            if (IsTravelling || Encounter != null || HasPendingBattle)
            {
                LastError = "Finish or cancel the current journey before leaving the world.";
                return false;
            }
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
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
