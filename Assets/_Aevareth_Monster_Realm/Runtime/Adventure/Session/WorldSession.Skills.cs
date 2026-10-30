using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class SkillSeedData { public string monsterId; public int seed; }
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
    }
}
