using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private void CompleteConfiguredNode(WorldProgress updated, MapDefinition map, MapNodeDefinition node)
        {
            var table = node.RandomTreasureRewards;
            if (node.Trigger != NodeTrigger.Treasure || table == null || updated.HasCompleted(map.Id, node.Id))
            {
                updated.Complete(map, node);
                return;
            }
            // The existing persisted campaign seed and stable node key make retries/reloads identical.
            // Rolling never changes shared RNG state or adds another save document/claim authority.
            var random = new Random(SkillLearning.Seed(updated.SkillSeed, "treasure:" + WorldProgress.NodeKey(map.Id, node.Id)));
            int coins = random.Next(table.MinimumCoins, table.MaximumCoins + 1);
            int crystals = random.Next(table.MinimumCrystals, table.MaximumCrystals + 1);
            int totalWeight = 0;
            foreach (var entry in table.Entries) totalWeight += entry.Weight;
            var grants = new List<ItemGrant>(table.ItemRolls);
            for (int roll = 0; roll < table.ItemRolls; roll++)
            {
                int ticket = random.Next(totalWeight);
                foreach (var entry in table.Entries)
                {
                    ticket -= entry.Weight;
                    if (ticket >= 0) continue;
                    string item = entry.ResolveItem(map.Element);
                    int count = random.Next(entry.MinimumCount, entry.MaximumCount + 1);
                    var existing = grants.Find(grant => grant.ItemId == item);
                    if (existing != null) existing.Count += count;
                    else grants.Add(new ItemGrant { ItemId = item, Count = count });
                    break;
                }
            }
            updated.Complete(map, node, coins, grants.ToArray(), crystals);
        }
    }
}
