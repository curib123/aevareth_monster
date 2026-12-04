using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class SkillSeedData { public string monsterId; public int seed; }
        [Serializable] private sealed class InstanceSkillsData { public string monsterId; public InstanceSkillData[] unlocks; }
        [Serializable] private struct InstanceSkillData { public string skillId; public int level; }

        /// <summary>Explicit spawn initialization; reading training/collection never writes or rerolls.</summary>
        public bool InitializeCompanionSkills(string starterId, MonsterDefinition[] catalog)
        {
            if (!string.IsNullOrEmpty(_loadError)) return TrainingError(_loadError);
            if (IsTravelling || Encounter != null || HasPendingBattle) return true;
            WorldProgress updated = Progress.Copy();
            bool changed = false;
            foreach (MonsterDefinition monster in GetOwnedMonsters(starterId, catalog))
                changed |= updated.MaterializeSkills(monster);
            if (!changed) { LastError = string.Empty; return true; }
            return CommitTraining(updated);
        }

        private bool WasCaptured(string id)
        {
            foreach (string captured in Progress.CapturedMonsterIds) if (captured == id) return true;
            return false;
        }

        private static bool ValidSkillSeeds(SkillSeedData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in records)
                if (record == null || !ValidMonsterId(record.monsterId) || record.seed <= 0 || !ids.Add(record.monsterId)) return false;
            return true;
        }

        private static IEnumerable<KeyValuePair<string, int>> ReadSkillSeeds(SkillSeedData[] records)
        {
            if (records != null)
                foreach (var record in records) yield return new KeyValuePair<string, int>(record.monsterId, record.seed);
        }

        private static SkillSeedData[] ToSkillSeeds(WorldProgress progress)
        {
            var records = new List<SkillSeedData>();
            foreach (var record in progress.MonsterSkillSeeds)
                records.Add(new SkillSeedData { monsterId = record.Key, seed = record.Value });
            return records.ToArray();
        }

        private static bool ValidInstanceSkills(InstanceSkillsData[] records)
        {
            if (records == null) return true;
            var monsters = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in records)
            {
                if (record == null || !ValidMonsterId(record.monsterId) || !monsters.Add(record.monsterId) ||
                    record.unlocks == null || record.unlocks.Length > ElementalLearnsets.MaximumInstanceSkills) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                int previousLevel = 0;
                foreach (var unlock in record.unlocks)
                {
                    if (!ValidMonsterId(unlock.skillId) || !ids.Add(unlock.skillId) || unlock.level <= previousLevel ||
                        !SkillLearning.ValidMilestone(unlock.level))
                        return false;
                    previousLevel = unlock.level;
                }
            }
            return true;
        }

        private static IEnumerable<KeyValuePair<string, IReadOnlyList<InstanceSkillUnlock>>> ReadInstanceSkills(InstanceSkillsData[] records)
        {
            if (records == null) yield break;
            foreach (var record in records)
            {
                var unlocks = new InstanceSkillUnlock[record.unlocks.Length];
                for (int slot = 0; slot < unlocks.Length; slot++)
                    unlocks[slot] = new InstanceSkillUnlock(record.unlocks[slot].skillId, record.unlocks[slot].level);
                yield return new KeyValuePair<string, IReadOnlyList<InstanceSkillUnlock>>(record.monsterId, unlocks);
            }
        }

        private static InstanceSkillsData[] ToInstanceSkills(WorldProgress progress)
        {
            var records = new List<InstanceSkillsData>();
            foreach (var record in progress.InstanceSkillUnlocks)
            {
                var unlocks = new InstanceSkillData[record.Value.Count];
                for (int slot = 0; slot < unlocks.Length; slot++)
                    unlocks[slot] = new InstanceSkillData { skillId = record.Value[slot].SkillId, level = record.Value[slot].Level };
                records.Add(new InstanceSkillsData { monsterId = record.Key, unlocks = unlocks });
            }
            return records.ToArray();
        }
    }
}
