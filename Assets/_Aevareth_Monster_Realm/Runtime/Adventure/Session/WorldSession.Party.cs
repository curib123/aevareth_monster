using System;
using System.Collections.Generic;
using System.Linq;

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

        private static bool IsRetiredMonster(string id, MonsterDefinition[] catalog) =>
            catalog != null && Array.Exists(catalog, monster => monster != null && monster.Id == id && monster.IsRetired);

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

        private List<string> GetPartyIds(string starterId, MonsterDefinition[] catalog) =>
            GetEquippedMonsters(starterId, catalog).Select(monster => monster.Id).ToList();

        public bool TryEquipMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanEditParty(starterId, catalog)) return false;
            if (!GetOwnedMonsters(starterId, catalog).Any(monster => monster.Id == monsterId))
            { LastError = "Choose an owned companion."; return false; }
            var ids = GetPartyIds(starterId, catalog);
            if (ids.Contains(monsterId)) { LastError = string.Empty; return true; }
            if (ids.Count >= PartyCapacity) { LastError = "Your battle party is full."; return false; }
            ids.Add(monsterId);
            var updated = Progress.Copy(); updated.SetEquippedMonsters(ids);
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        public bool TryUnequipMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanEditParty(starterId, catalog)) return false;
            var ids = GetPartyIds(starterId, catalog);
            if (!ids.Contains(monsterId)) { LastError = "Choose an equipped companion."; return false; }
            if (ids.Count <= 1) { LastError = "Keep at least one companion in your party."; return false; }
            ids.Remove(monsterId);
            var updated = Progress.Copy(); updated.SetEquippedMonsters(ids);
            SelectRemainingLead(updated, ids, starterId, catalog);
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        /// <summary>Exchange a reserve for the occupant of a full party slot in one saved transaction.</summary>
        public bool TryReplacePartyMonster(string outgoingId, string incomingId, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanEditParty(starterId, catalog)) return false;
            var ids = GetPartyIds(starterId, catalog);
            int slot = ids.IndexOf(outgoingId);
            if (ids.Count != PartyCapacity || slot < 0 || ids.Contains(incomingId))
            { LastError = "Choose a reserve and a slot in your full party."; return false; }
            if (!GetOwnedMonsters(starterId, catalog).Any(monster => monster.Id == incomingId))
            { LastError = "Choose an owned reserve."; return false; }
            ids[slot] = incomingId;
            var updated = Progress.Copy();
            updated.SetEquippedMonsters(ids);
            SelectRemainingLead(updated, ids, starterId, catalog);
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        private void SelectRemainingLead(WorldProgress updated, List<string> ids, string starterId, MonsterDefinition[] catalog)
        {
            var active = GetActiveMonster(starterId, catalog);
            if (active != null && ids.Contains(active.Id)) { updated.ActiveMonsterId = active.Id; return; }
            foreach (string id in ids)
            {
                var candidate = Array.Find(catalog, monster => monster != null && monster.Id == id);
                if (candidate != null && IsReadyForBattle(candidate)) { updated.ActiveMonsterId = id; return; }
            }
            updated.ActiveMonsterId = ids[0];
        }

        /// <summary>Remove a captured companion while preserving its discovery and progression.</summary>
        public bool TryRemoveMonster(string monsterId, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanEditParty(starterId, catalog)) return false;
            if (string.IsNullOrEmpty(monsterId))
            { LastError = "Choose an owned companion from your collection."; return false; }
            if (monsterId == starterId)
            { LastError = "Your starter companion cannot be released."; return false; }
            if (HasPendingProgressionFor(monsterId))
            { LastError = "Finish this companion's progression before releasing it."; return false; }
            if (!WasCaptured(monsterId) || !GetOwnedMonsters(starterId, catalog).Any(monster => monster.Id == monsterId))
            { LastError = "Choose an owned companion from your collection."; return false; }
            var ids = GetPartyIds(starterId, catalog);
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
            if (equipped || updated.ActiveMonsterId == monsterId) SelectRemainingLead(updated, ids, starterId, catalog);
            for (int slot = 0; slot < WorldProgress.FarmCapacity; slot++)
                if (updated.GetFarmMonster(slot) == monsterId) updated.SetFarmMonster(slot, string.Empty);
            if (!TrySave(updated)) return false;
            Progress = updated; return true;
        }

        private bool CanEditParty(string starterId, MonsterDefinition[] catalog)
        {
            if (IsTravelling || Encounter != null || HasPendingBattle)
            { LastError = "Finish or cancel the current journey before changing your party."; return false; }
            if (!string.IsNullOrEmpty(_loadError)) { LastError = _loadError; return false; }
            var owned = GetOwnedMonsters(starterId, catalog);
            foreach (string id in Progress.EquippedMonsterIds)
            {
                if (IsRetiredMonster(id, catalog)) continue;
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
            if (candidate == null || candidate.IsRetired || !ValidMonsterId(candidate.Id) || !Elements.IsValid(candidate.Element))
                return "This companion is unavailable.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (ValidMonsterId(starterId) && !IsRetiredMonster(starterId, catalog)) ids.Add(starterId);
            foreach (string id in progress.CapturedMonsterIds)
                if (!IsRetiredMonster(id, catalog)) ids.Add(id);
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
