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
            if (monster.LockedEvolutionStage > 0 || string.IsNullOrEmpty(monster.Id) ||
                !_monsterForms.TryGetValue(monster.Id, out var anchor)) return monster.GetEvolutionStage(currentLevel);
            int eligibleStage = monster.GetCompanionEvolutionStage(currentLevel);

            // A captured form keeps its identity; each later earned level can advance at most one form.
            int stage = Math.Max(anchor.stage, Math.Min(eligibleStage,
                anchor.stage + Math.Max(0, currentLevel - anchor.level)));
            // Legacy level-derived anchors may belong to species with fewer than three authored forms.
            stage = Math.Min(stage, Math.Max(1, Math.Min(MonsterGrowth.MaxEvolutionStage, monster.EvolutionFront?.Length ?? 1)));
            return monster.ResolveCompanionEvolutionStage(currentLevel, stage);
        }

        /// <summary>Freeze forms earned under the earlier 10/20 thresholds before applying the 15/40 curve.</summary>
        internal void MigrateLegacyEvolutionStages()
        {
            // Released companions retain experience and form records; they must keep their earned form on reacquisition.
            var ids = new HashSet<string>(_monsterExperience.Keys, StringComparer.Ordinal);
            ids.UnionWith(_monsterForms.Keys);
            foreach (string id in ids)
            {
                int level = GetMonsterLevel(id);
                int eligible = MonsterGrowth.LegacyEvolutionStageForLevel(level);
                int stage = eligible;
                if (_monsterForms.TryGetValue(id, out var anchor))
                    stage = Math.Max(anchor.stage, Math.Min(eligible, anchor.stage + Math.Max(0, level - anchor.level)));
                _monsterForms[id] = new MonsterFormAnchor
                    { monsterId = id, stage = Math.Min(MonsterGrowth.MaxEvolutionStage, stage), level = level };
            }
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

        internal int CappedEvolutionTarget(MonsterDefinition monster)
        {
            if (monster == null || monster.LockedEvolutionStage > 0 || GetMonsterLevel(monster.Id) < MonsterGrowth.MaxLevel)
                return 0;
            int next = GetMonsterStage(monster) + 1;
            return next <= monster.GetCompanionEvolutionStage(MonsterGrowth.MaxLevel) ? next : 0;
        }

        internal void AdvanceCappedEvolution(MonsterDefinition monster, int stage)
        {
            var signature = BattleSkills.DivineSignatureFor(monster.Id);
            int level = MonsterGrowth.MaxLevel;
            bool unlockSignature = SkillLearning.Eligible(signature, monster, level, default, stage: stage) &&
                !SkillLearning.Eligible(signature, monster, level, default, stage: GetMonsterStage(monster));
            if (unlockSignature) MaterializeSkills(monster);
            _monsterForms[monster.Id] = new MonsterFormAnchor
                { monsterId = monster.Id, stage = stage, level = level };
            var pending = new PendingMonsterProgression
            {
                monsterId = monster.Id,
                beforeExperience = MonsterGrowth.MaxExperience,
                afterExperience = MonsterGrowth.MaxExperience,
                growthPresented = true,
                evolutionStages = { stage }
            };
            if (unlockSignature) RecordSkillUnlock(monster, signature, level, stage, pending);
            PendingProgression[monster.Id] = pending;
        }

        public int GetWildEncounterGeneration(string mapId, string nodeId) =>
            !string.IsNullOrEmpty(mapId) && !string.IsNullOrEmpty(nodeId) &&
            _wildEncounterGenerations.TryGetValue(NodeKey(mapId, nodeId), out var value) ? value.generation : 0;

        internal bool IsAwaitingWorldRevisit(string mapId, string nodeId) =>
            _wildEncounterGenerations.TryGetValue(NodeKey(mapId, nodeId), out var value) && value.awaitingWorldRevisit;

        internal long GetEncounterRespawnUtcTicks(string mapId, string nodeId) =>
            _wildEncounterGenerations.TryGetValue(NodeKey(mapId, nodeId), out var value) ? value.respawnAtUtcTicks : 0;

        internal void AdvanceWildEncounterGeneration(string mapId, string nodeId, bool awaitingWorldRevisit = false,
            long respawnAtUtcTicks = 0)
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
            value.awaitingWorldRevisit = awaitingWorldRevisit;
            value.respawnAtUtcTicks = respawnAtUtcTicks;
        }

        private void ClearEncounterRevisitDepletion(string mapId)
        {
            foreach (var record in _wildEncounterGenerations.Values)
                if (record.mapId == mapId) record.awaitingWorldRevisit = false;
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
        public bool awaitingWorldRevisit;
        public long respawnAtUtcTicks;
        internal WildEncounterGenerationData Copy() => new WildEncounterGenerationData
        {
            mapId = mapId, nodeId = nodeId, generation = generation,
            awaitingWorldRevisit = awaitingWorldRevisit, respawnAtUtcTicks = respawnAtUtcTicks
        };
    }
}
