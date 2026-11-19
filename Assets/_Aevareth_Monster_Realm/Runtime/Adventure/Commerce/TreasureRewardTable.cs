using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class TreasureRewardEntry
    {
        public string ItemId;
        [Tooltip("Use the existing Prism belonging to the chest's world.")]
        public bool UseWorldPrism;
        [Min(1)] public int Weight = 1;
        [Min(1)] public int MinimumCount = 1, MaximumCount = 1;
        public string ResolveItem(MapElement element) => UseWorldPrism ? ItemIds.Prism(element) : ItemId;
    }

    /// <summary>Authored optional-chest economy. Existing fixed treasure rewards remain unchanged.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Treasure Reward Table")]
    public sealed class TreasureRewardTable : ScriptableObject
    {
        [Min(0)] public int MinimumCoins = 25, MaximumCoins = 45;
        [Tooltip("Zero keeps this chest Crystal-free, as every existing table already is.")]
        [Min(0)] public int MinimumCrystals = 0, MaximumCrystals = 0;
        [Range(0, 2)] public int ItemRolls = 1;
        public TreasureRewardEntry[] Entries = Array.Empty<TreasureRewardEntry>();

        public bool IsValid(CommerceCatalog catalog)
        {
            if (MinimumCoins < 0 || MaximumCoins < MinimumCoins || MaximumCoins == int.MaxValue ||
                MinimumCrystals < 0 || MaximumCrystals < MinimumCrystals || MaximumCrystals == int.MaxValue ||
                ItemRolls < 0 || ItemRolls > 2 || Entries == null || catalog == null || !catalog.IsValid ||
                ItemRolls > 0 && Entries.Length == 0) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            long weight = 0;
            foreach (var entry in Entries)
            {
                if (entry == null || entry.Weight < 1 || entry.MinimumCount < 1 || entry.MaximumCount < entry.MinimumCount ||
                    entry.MaximumCount > int.MaxValue / 2 || !ids.Add(entry.UseWorldPrism ? "<world-prism>" : entry.ItemId ?? string.Empty)) return false;
                weight += entry.Weight;
                if (weight > int.MaxValue) return false;
                if (entry.UseWorldPrism)
                {
                    if (!string.IsNullOrWhiteSpace(entry.ItemId)) return false;
                    foreach (var element in Elements.All) if (!ValidRewardItem(catalog.FindItem(ItemIds.Prism(element)))) return false;
                }
                else if (!ValidRewardItem(catalog.FindItem(entry.ItemId))) return false;
            }
            return MinimumCoins > 0 || MaximumCoins > 0 || MaximumCrystals > 0 || ItemRolls > 0;
        }

        private static bool ValidRewardItem(ItemDefinition item) => item != null && item.IsValid && item.Icon != null &&
            (item.Effect == ItemEffect.Heal || item.IsPrism || item.IsFieldOnly);
    }
}
