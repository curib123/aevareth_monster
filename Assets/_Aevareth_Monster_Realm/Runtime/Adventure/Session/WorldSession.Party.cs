using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public const int PartyCapacity = 4;
#if AEVARETH_ANDROID_CHEAT_TEST
        // All 80 species are preloaded in the separate Android test APK.
        public const int CollectionCapacity = 1000;
        public const int ElementCollectionCapacity = 1000;
#else
        public const int CollectionCapacity = 50;
        public const int ElementCollectionCapacity = 5;
#endif
        private MonsterDefinition[] _battleCollectionCatalog;

        // These authored species are removed from the roster; their saved ownership and growth remain intact.
        private static bool IsRemovedMonster(string id) => id == "oakwarden" || id == "abysswarden" ||
            id == "emberwarden" || id == "galewarden" || id == "stormwarden" || id == "glacierwarden" ||
            id == "dawnwarden" || id == "duskwarden" || id == "thornwarden" || id == "mindwarden" ||
            id == "fengyra" || id == "garuvia" || id == "raijun" || id == "skadyr" ||
            id == "simuriel" || id == "naginara" || id == "quetzelle";

        private static bool ValidEquippedParty(string[] ids)
        {
            if (ids == null) return true;
            if (ids.Length > PartyCapacity) return false;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
                if (!ValidMonsterId(id) || !unique.Add(id)) return false;
            return true;
        }

        /// <summary>Resolve the saved party; old saves retain their previously active companion.</summary>
        public IReadOnlyList<MonsterDefinition> GetEquippedMonsters(string starterId, MonsterDefinition[] catalog)
        {
            var owned = GetOwnedMonsters(starterId, catalog);
            var result = new List<MonsterDefinition>(PartyCapacity);
            foreach (string id in Progress.EquippedMonsterIds)
                foreach (var monster in owned)
                    if (monster.Id == id && !result.Contains(monster)) { result.Add(monster); break; }
            if (result.Count == 0)
            {
                var active = GetActiveMonster(starterId, catalog);
                if (active != null) result.Add(active);
            }
            return result.AsReadOnly();
        }

        public bool IsMonsterEquipped(string id, string starterId, MonsterDefinition[] catalog)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var monster in GetEquippedMonsters(starterId, catalog))
                if (monster.Id == id) return true;
            return false;
        }

        /// <summary>Use the selected awake lead when healthy, otherwise an awake equipped reserve.</summary>
        public MonsterDefinition GetBattleReadyMonster(string starterId, MonsterDefinition[] catalog)
        {
            var party = GetEquippedMonsters(starterId, catalog);
            var active = GetActiveMonster(starterId, catalog);
            foreach (var monster in party)
                if (active != null && monster.Id == active.Id && IsReadyForBattle(monster)) return monster;
            foreach (var monster in party)
                if (IsReadyForBattle(monster)) return monster;
            return null;
        }

        private bool IsReadyForBattle(MonsterDefinition monster) =>
            !IsMonsterInBattle(monster.Id) && !IsMonsterSleeping(monster);

        public bool TryEquipMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (IsTravelling || Encounter != null || HasPendingBattle)
            { LastError = "Finish or cancel the current journey before changing your party."; return false; }
            if (!CanEditParty(starterId, catalog)) return false;
            bool owned = false;
            foreach (var monster in GetOwnedMonsters(starterId, catalog))
                if (monster.Id == monsterId) { owned = true; break; }
            if (!owned) { LastError = "Choose an owned companion."; return false; }
            var ids = new List<string>();
            foreach (var monster in GetEquippedMonsters(starterId, catalog)) ids.Add(monster.Id);
            if (ids.Contains(monsterId)) { LastError = string.Empty; return true; }
            if (ids.Count >= PartyCapacity) { LastError = "Your battle party is full."; return false; }
            ids.Add(monsterId);
            var updated = Progress.Copy(); updated.SetEquippedMonsters(ids);
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        public bool TryUnequipMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (IsTravelling || Encounter != null || HasPendingBattle)
            { LastError = "Finish or cancel the current journey before changing your party."; return false; }
            if (!CanEditParty(starterId, catalog)) return false;
            var ids = new List<string>();
            foreach (var monster in GetEquippedMonsters(starterId, catalog)) ids.Add(monster.Id);
            if (!ids.Contains(monsterId)) { LastError = "Choose an equipped companion."; return false; }
            if (ids.Count <= 1) { LastError = "Keep at least one companion in your party."; return false; }
            ids.Remove(monsterId);
            var updated = Progress.Copy(); updated.SetEquippedMonsters(ids);
            if (updated.ActiveMonsterId == monsterId || string.IsNullOrEmpty(updated.ActiveMonsterId))
                updated.ActiveMonsterId = ids[0];
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        /// <summary>Remove a captured companion while preserving its discovery and progression.</summary>
        public bool TryRemoveMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (IsTravelling || Encounter != null || HasPendingBattle)
            { LastError = "Finish or cancel the current journey before removing a companion."; return false; }
            if (!CanEditParty(starterId, catalog)) return false;
            if (string.IsNullOrEmpty(monsterId))
            { LastError = "Choose an owned companion from your collection."; return false; }
            if (monsterId == starterId)
            { LastError = "Your starter companion cannot be removed."; return false; }
            if (HasPendingProgressionFor(monsterId))
            { LastError = "Finish this companion's progression before removing it."; return false; }
            bool owned = false;
            foreach (var monster in GetOwnedMonsters(starterId, catalog))
                if (monster.Id == monsterId) { owned = true; break; }
            bool captured = false;
            foreach (string id in Progress.CapturedMonsterIds)
                if (id == monsterId) { captured = true; break; }
            if (!owned || !captured)
            { LastError = "Choose an owned companion from your collection."; return false; }
            var ids = new List<string>();
            foreach (var monster in GetEquippedMonsters(starterId, catalog)) ids.Add(monster.Id);
            if (ids.Count == 0)
            { LastError = "A saved party companion is unavailable. Your party has been preserved."; return false; }
            bool equipped = ids.Contains(monsterId);
            if (equipped && ids.Count == 1)
            { LastError = "Keep at least one companion in your party."; return false; }
            if (equipped) ids.Remove(monsterId);
            var updated = Progress.Copy();
            if (!updated.RemoveCapturedMonster(monsterId))
            { LastError = "Choose an owned companion from your collection."; return false; }
            if (equipped) updated.SetEquippedMonsters(ids);
            if (updated.ActiveMonsterId == monsterId) updated.ActiveMonsterId = ids[0];
            for (int slot = 0; slot < WorldProgress.FarmCapacity; slot++)
                if (updated.GetFarmMonster(slot) == monsterId) updated.SetFarmMonster(slot, string.Empty);
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        private bool CanEditParty(string starterId, MonsterDefinition[] catalog)
        {
            if (!string.IsNullOrEmpty(_loadError)) { LastError = _loadError; return false; }
            var owned = GetOwnedMonsters(starterId, catalog);
            foreach (string id in Progress.EquippedMonsterIds)
            {
                if (IsRemovedMonster(id)) continue;
                bool found = false;
                foreach (var monster in owned) if (monster.Id == id) { found = true; break; }
                if (!found)
                { LastError = "A saved party companion is unavailable. Your party has been preserved."; return false; }
            }
            return true;
        }

        /// <summary>Evaluate acquisition without changing ownership or consuming resources.</summary>
        public string CollectionCapacityError(MonsterDefinition candidate, string starterId, MonsterDefinition[] catalog) =>
            CollectionCapacityError(candidate, starterId, catalog, Progress);

        private static string CollectionCapacityError(MonsterDefinition candidate, string starterId,
            MonsterDefinition[] catalog, WorldProgress progress)
        {
            if (candidate == null || !ValidMonsterId(candidate.Id) || !Elements.IsValid(candidate.Element))
                return "This companion is unavailable.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (ValidMonsterId(starterId)) ids.Add(starterId);
            foreach (string id in progress.CapturedMonsterIds) if (!IsRemovedMonster(id)) ids.Add(id);
            if (ids.Contains(candidate.Id)) return string.Empty;
            if (ids.Count >= CollectionCapacity) return "Your monster collection is full.";
            var byId = new Dictionary<string, MonsterDefinition>(StringComparer.Ordinal);
            if (catalog != null) foreach (var monster in catalog)
                if (monster != null && ValidMonsterId(monster.Id) && !byId.ContainsKey(monster.Id)) byId.Add(monster.Id, monster);
            int sameElement = 0;
            foreach (string id in ids)
            {
                // Unknown legacy entries count conservatively so they cannot bypass the cap.
                if (!byId.TryGetValue(id, out var owned) || !Elements.IsValid(owned.Element) || owned.Element == candidate.Element)
                    sameElement++;
            }
            return sameElement >= ElementCollectionCapacity ? "You already own five monsters of this element." : string.Empty;
        }

        private static MonsterDefinition[] CollectionCatalogFromMaps(MapDefinition[] maps, MonsterDefinition candidate)
        {
            var definitions = new List<MonsterDefinition>();
            if (candidate != null) definitions.Add(candidate);
            if (maps != null) foreach (var map in maps)
            {
                if (map == null) continue;
                if (map.EncounterPool != null) definitions.AddRange(map.EncounterPool);
                if (map.Nodes == null) continue;
                foreach (var node in map.Nodes)
                {
                    if (node == null) continue;
                    if (node.WildPool != null) definitions.AddRange(node.WildPool);
                    if (node.TrainerMonster != null) definitions.Add(node.TrainerMonster);
                }
            }
            return definitions.ToArray();
        }
    }
}
