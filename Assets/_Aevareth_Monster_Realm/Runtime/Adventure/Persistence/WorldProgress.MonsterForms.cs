using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        private readonly Dictionary<string, MonsterFormAnchor> _monsterForms =
            new Dictionary<string, MonsterFormAnchor>(StringComparer.Ordinal);
        private readonly Dictionary<string, WildEncounterGenerationData> _wildEncounterGenerations =
            new Dictionary<string, WildEncounterGenerationData>(StringComparer.Ordinal);

        public int GetMonsterStage(MonsterDefinition monster, int? level = null)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            int currentLevel = MonsterGrowth.ClampLevel(level ?? GetMonsterLevel(monster.Id));
            if ((monster.Type != MonsterType.AncientGuardian && monster.LockedEvolutionStage > 0) || string.IsNullOrEmpty(monster.Id) ||
                !_monsterForms.TryGetValue(monster.Id, out var anchor)) return monster.GetEvolutionStage(currentLevel);
            if (anchor.stage == 5 && monster.CanUltimateEvolve)
                return currentLevel >= anchor.level ? 5 : monster.GetCompanionEvolutionStage(currentLevel);
            if (anchor.stage == 5 && !monster.HasCompanionEvolutionStage(5))
                return monster.GetCompanionEvolutionStage(currentLevel);
            int eligibleStage = monster.GetCompanionEvolutionStage(currentLevel);

            // A captured form keeps its identity; each later earned level can advance at most one form.
            int stage = Math.Max(anchor.stage, Math.Min(eligibleStage,
                anchor.stage + Math.Max(0, currentLevel - anchor.level)));
            return monster.ResolveCompanionEvolutionStage(currentLevel, stage);
        }

        internal void UnlockUltimateForm(MonsterDefinition monster)
        {
            if (monster == null || !monster.CanUltimateEvolve || GetMonsterStage(monster) != 4)
                throw new InvalidOperationException("Only a stage four companion with ultimate artwork can evolve.");
            _monsterForms[monster.Id] = new MonsterFormAnchor
                { monsterId = monster.Id, stage = 5, level = GetMonsterLevel(monster.Id) };
        }

        internal void SetCapturedMonsterForm(MonsterDefinition monster, int stage, int actualAcquiredLevel)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            if (!IsValidMonsterId(monster.Id)) throw new ArgumentException("The captured monster needs a valid identifier.", nameof(monster));
            if (_monsterForms.ContainsKey(monster.Id)) return;
            if (actualAcquiredLevel < 1 || actualAcquiredLevel > MonsterGrowth.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(actualAcquiredLevel));
            stage = monster.ResolveCompanionEvolutionStage(actualAcquiredLevel, stage);
            _monsterForms.Add(monster.Id, new MonsterFormAnchor
                { monsterId = monster.Id, stage = stage, level = actualAcquiredLevel });
        }

        public int GetWildEncounterGeneration(string mapId, string nodeId) =>
            !string.IsNullOrEmpty(mapId) && !string.IsNullOrEmpty(nodeId) &&
            _wildEncounterGenerations.TryGetValue(NodeKey(mapId, nodeId), out var value) ? value.generation : 0;

        internal void AdvanceWildEncounterGeneration(string mapId, string nodeId)
        {
            if (!IsValidMonsterId(mapId) || !IsValidMonsterId(nodeId))
                throw new ArgumentException("A wild encounter needs valid world and location identifiers.");
            string key = NodeKey(mapId, nodeId);
            if (!_wildEncounterGenerations.TryGetValue(key, out var value))
            {
                value = new WildEncounterGenerationData { mapId = mapId, nodeId = nodeId };
                _wildEncounterGenerations.Add(key, value);
            }
            if (value.generation < int.MaxValue) value.generation++;
        }

        private void InitializeMonsterForms(IEnumerable<MonsterFormAnchor> forms,
            IEnumerable<WildEncounterGenerationData> generations)
        {
            if (forms != null)
                foreach (var form in forms) _monsterForms.Add(form.monsterId, form.Copy());
            if (generations != null)
                foreach (var value in generations)
                    _wildEncounterGenerations.Add(NodeKey(value.mapId, value.nodeId), value.Copy());
        }

        internal IEnumerable<MonsterFormAnchor> MonsterForms => _monsterForms.Values;
        internal IEnumerable<WildEncounterGenerationData> WildEncounterGenerations => _wildEncounterGenerations.Values;
    }

    [Serializable]
    internal sealed class MonsterFormAnchor
    {
        public string monsterId;
        public int stage;
        public int level;
        internal MonsterFormAnchor Copy() => new MonsterFormAnchor { monsterId = monsterId, stage = stage, level = level };
    }

    [Serializable]
    internal sealed class WildEncounterGenerationData
    {
        public string mapId;
        public string nodeId;
        public int generation;
        internal WildEncounterGenerationData Copy() => new WildEncounterGenerationData
            { mapId = mapId, nodeId = nodeId, generation = generation };
    }
}
