using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        /// <summary>Assigns missing eligible family and stage pairs to new playable habitat slots.</summary>
        public static (MonsterDefinition Family, int Stage)[] PlanWildCoverage(IReadOnlyList<MonsterDefinition> nativeWildFamilies,
            IReadOnlyList<int> newSlotLevels, IEnumerable<MapNodeDefinition> existingPlayableWilds)
        {
            var families = nativeWildFamilies.Where(IsOrdinaryWildFamily)
                .GroupBy(family => family.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(family => family.Id, StringComparer.Ordinal).ToArray();
            var covered = GuaranteedExistingForms(existingPlayableWilds);
            var slots = Enumerable.Range(0, newSlotLevels.Count).ToArray();
            var options = families.Select((family, index) =>
            {
                var limits = slots.Select(slot => family.GetEvolutionStage(family.ResolveEncounterLevel(newSlotLevels[slot]))).ToArray();
                var available = Enumerable.Range(1, MonsterGrowth.MaxEvolutionStage)
                    .Where(stage => family.HasEvolutionStage(stage) && !covered.Contains((family.Id, stage)))
                    .Select(stage => (Family: family, Stage: stage, Slots: slots.Where(slot => limits[slot] >= stage).ToArray()))
                    .Where(pair => pair.Slots.Length > 0).ToArray();
                // Rotate the starting stage so a small population can cover several forms
                // while its first pass gives each family a chance at a slot.
                int offset = index % Math.Max(1, available.Length);
                return available.Skip(offset).Concat(available.Take(offset)).ToArray();
            }).ToArray();
            var pairs = (from round in Enumerable.Range(0, MonsterGrowth.MaxEvolutionStage)
                         from family in options
                         where round < family.Length
                         select family[round]).ToArray();
            var slotOwners = Enumerable.Repeat(-1, newSlotLevels.Count).ToArray();

            // Prefer new slots first. If a later form needs an occupied slot, move that
            // slot's current form along an eligible path without losing existing coverage.
            for (int pair = 0; pair < pairs.Length; pair++)
                TryAssign(pair, new bool[newSlotLevels.Count]);

            return slotOwners.Select(owner => owner >= 0 ? (pairs[owner].Family, pairs[owner].Stage) : default).ToArray();

            bool TryAssign(int pair, bool[] visited)
            {
                foreach (int slot in pairs[pair].Slots)
                {
                    if (slotOwners[slot] >= 0 || visited[slot]) continue;
                    slotOwners[slot] = pair;
                    return true;
                }
                foreach (int slot in pairs[pair].Slots)
                {
                    if (visited[slot]) continue;
                    visited[slot] = true;
                    if (!TryAssign(slotOwners[slot], visited)) continue;
                    slotOwners[slot] = pair;
                    return true;
                }
                return false;
            }
        }

        private static HashSet<(string Family, int Stage)> GuaranteedExistingForms(IEnumerable<MapNodeDefinition> nodes)
        {
            var result = new HashSet<(string, int)>();
            foreach (var node in nodes ?? Array.Empty<MapNodeDefinition>())
            {
                if (node == null || node.Trigger != NodeTrigger.Wild || node.IsRetired || node.PracticeReserve ||
                    node.RequiresCapture || !string.IsNullOrEmpty(node.ScenarioEncounterId) || !node.HasValidWildFormConfiguration)
                    continue;
                var family = node.FixedMonster;
                if (family == null && node.WildPool?.Length == 1) family = node.WildPool[0];
                if (!IsOrdinaryWildFamily(family)) continue;
                if (node.GuaranteedWildEvolutionStage > 0)
                {
                    result.Add((family.Id, node.GuaranteedWildEvolutionStage));
                    continue;
                }
                int maximum = family.GetEvolutionStage(family.ResolveEncounterLevel(node.Level));
                if (family.LockedEvolutionStage > 0)
                {
                    result.Add((family.Id, maximum));
                    continue;
                }
                int[] weights = node.WildEvolutionStageWeights?.Length > 0 ? node.WildEvolutionStageWeights :
                    GameBalance.Current.WildEvolutionStageWeights;
                if (weights.Take(maximum).Count(weight => weight > 0) == 1)
                    result.Add((family.Id, 1));
            }
            return result;
        }

        private static bool IsOrdinaryWildFamily(MonsterDefinition family) => family != null && !family.IsRetired &&
            family.Kind == MonsterKind.Wild && family.HasValidLevelPolicy && !string.IsNullOrWhiteSpace(family.Id);
    }
}
