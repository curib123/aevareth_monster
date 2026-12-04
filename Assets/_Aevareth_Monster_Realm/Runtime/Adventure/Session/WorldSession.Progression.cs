using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public const int NoPendingSkillUnlock = -2;
        public const int PendingSkillChoice = -1;

        /// <summary>The last successfully committed result. A receipt is never a command to award EXP.</summary>
        public IReadOnlyList<MonsterProgressionRecord> LastBattleProgression { get; private set; } =
            Array.Empty<MonsterProgressionRecord>();

        public bool HasPendingProgression => Progress.PendingProgression.Count > 0;

        public bool HasPendingProgressionFor(string monsterId) =>
            !string.IsNullOrEmpty(monsterId) && Progress.PendingProgression.ContainsKey(monsterId);

        /// <summary>
        /// Saved receipts for the catalog's companions. Parts the current catalog can no longer present are dropped
        /// in memory first (and saved with the next commit) so they can never block a companion indefinitely.
        /// </summary>
        public IReadOnlyList<MonsterProgressionRecord> GetPendingProgression(MonsterDefinition[] catalog)
        {
            if (catalog == null || !HasPendingProgression) return Array.Empty<MonsterProgressionRecord>();
            var records = new List<MonsterProgressionRecord>();
            var discarded = new List<string>();
            foreach (var pending in Progress.PendingProgression.Values)
            {
                var monster = Array.Find(catalog, candidate => candidate != null && candidate.Id == pending.monsterId);
                if (monster == null) continue;
                if (monster.IsRetired) { discarded.Add(pending.monsterId); continue; }
                MonsterProgressionRecord.DiscardUnpresentable(monster, pending, Progress);
                if (pending.IsEmpty) { discarded.Add(pending.monsterId); continue; }
                records.Add(MonsterProgressionRecord.Restore(monster, Progress, pending));
            }
            foreach (string monsterId in discarded) Progress.PendingProgression.Remove(monsterId);
            return records.AsReadOnly();
        }

        public bool HasPendingEvolution(string monsterId, int stage) =>
            HasPendingProgressionFor(monsterId) && Progress.PendingProgression[monsterId].evolutionStages.Contains(stage);

        public int GetPendingSkillUnlockSlot(string monsterId, string skillId) =>
            TryFindPendingUnlock(monsterId, skillId, out var unlock) ? unlock.slot : NoPendingSkillUnlock;

        public bool HasRevealedSkillUnlock(string monsterId, string skillId) =>
            TryFindPendingUnlock(monsterId, skillId, out var unlock) && unlock.revealed;

        public bool TryCompleteEvolution(string monsterId, int stage)
        {
            if (!CanAcknowledgeProgression()) return false;
            if (!HasPendingEvolution(monsterId, stage)) { LastError = string.Empty; return true; }
            var updated = Progress.Copy();
            var pending = updated.PendingProgression[monsterId];
            pending.evolutionStages.Remove(stage);
            return CommitProgression(updated, pending);
        }

        public bool TryRevealSkillUnlock(string monsterId, string skillId)
        {
            if (!CanAcknowledgeProgression()) return false;
            if (!TryFindPendingUnlock(monsterId, skillId, out var unlock) || unlock.revealed)
            { LastError = string.Empty; return true; }
            var updated = Progress.Copy();
            var pending = updated.PendingProgression[monsterId];
            int index = pending.SkillIndex(skillId);
            if (unlock.slot >= 0) pending.skillUnlocks.RemoveAt(index);
            else
            {
                unlock.revealed = true;
                pending.skillUnlocks[index] = unlock;
            }
            return CommitProgression(updated, pending);
        }

        public bool TryResolveSkillUnlock(string monsterId, string skillId, int slot, string expectedSkillId,
            string starterId, MonsterDefinition[] catalog)
        {
            if (!TryTrainingMonster(monsterId, starterId, catalog, out var monster)) return false;
            if (GetPendingSkillUnlockSlot(monsterId, skillId) != PendingSkillChoice)
                return TrainingError("This free skill choice is no longer available.");
            bool skip = slot == PendingSkillChoice;
            if (!skip && !HasRevealedSkillUnlock(monsterId, skillId))
                return TrainingError("Wait for this skill's reveal before equipping it.");
            if (!skip && !ValidateSkillChange(monster, skillId, slot, expectedSkillId)) return false;

            var updated = Progress.Copy();
            if (!skip) updated.SetEquippedSkill(monster, skillId, slot);
            var pending = updated.PendingProgression[monsterId];
            pending.skillUnlocks.RemoveAt(pending.SkillIndex(skillId));
            return CommitProgression(updated, pending);
        }

        private bool CanAcknowledgeProgression()
        {
            if (!string.IsNullOrEmpty(_loadError)) return TrainingError(_loadError);
            return (!IsTravelling && Encounter == null && !HasPendingBattle) ||
                TrainingError("Finish the current journey action first.");
        }

        private bool TryFindPendingUnlock(string monsterId, string skillId, out PendingSkillUnlock unlock)
        {
            if (!string.IsNullOrEmpty(monsterId) && Progress.PendingProgression.TryGetValue(monsterId, out var pending))
            {
                int index = pending.SkillIndex(skillId);
                if (index >= 0) { unlock = pending.skillUnlocks[index]; return true; }
            }
            unlock = default;
            return false;
        }

        private bool CommitProgression(WorldProgress progress, PendingMonsterProgression pending)
        {
            // Every acknowledgement follows the EXP and level presentation, so a resumed receipt skips them.
            pending.growthPresented = true;
            if (pending.IsEmpty) progress.PendingProgression.Remove(pending.monsterId);
            return CommitTraining(progress);
        }

        private static IEnumerable<PendingMonsterProgression> ReadPendingProgression(ProgressData data, bool legacyExperience, ExperienceCurveProfile sourceCurve)
        {
            if (data.version < 15 || data.pendingProgression == null) yield break;
            foreach (var record in data.pendingProgression)
            {
                record.skillUnlocks.RemoveAll(unlock => unlock.skillId == BattleSkills.RemovedCrownwakeRoarId);
                if (legacyExperience)
                {
                    record.beforeExperience = MonsterGrowth.MigrateLegacyExperience(record.beforeExperience);
                    record.afterExperience = MonsterGrowth.MigrateLegacyExperience(record.afterExperience);
                    // Shipped receipts cross a level boundary. A legacy receipt confined to one level
                    // can shrink to zero width when its endpoints are rounded onto the new curve.
                    if (record.beforeExperience == record.afterExperience) continue;
                }
                else if (!sourceCurve.SameCurve(GameBalance.Current.ExperienceCurve))
                {
                    record.beforeExperience = MonsterGrowth.MigrateExperience(record.beforeExperience, sourceCurve, GameBalance.Current.ExperienceCurve);
                    record.afterExperience = MonsterGrowth.MigrateExperience(record.afterExperience, sourceCurve, GameBalance.Current.ExperienceCurve);
                    if (record.beforeExperience == record.afterExperience && !record.IsCappedEvolution(MonsterGrowth.MaxExperience)) continue;
                }
                record.evolutionStages.RemoveAll(stage => stage > MonsterGrowth.MaxEvolutionStage);
                if (!record.IsEmpty) yield return record;
            }
        }

        private static bool ValidPendingProgression(PendingMonsterProgression[] records, ExperienceData[] experience,
            MonsterFormAnchor[] forms, int maximumExperience)
        {
            if (records == null || records.Length == 0) return true;
            if (experience == null) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in records)
            {
                if (record == null || !ValidMonsterId(record.monsterId) || !ids.Add(record.monsterId) ||
                    record.beforeExperience < 0 || record.afterExperience < record.beforeExperience ||
                    record.afterExperience > maximumExperience ||
                    !Array.Exists(experience, saved => saved.monsterId == record.monsterId && saved.experience >= record.afterExperience) ||
                    record.evolutionStages == null || record.skillUnlocks == null || record.IsEmpty) return false;
                // The removed move could share a max-level receipt with an unacknowledged evolution.
                if (record.beforeExperience == record.afterExperience &&
                    ((!record.IsCappedEvolution(maximumExperience) && !IsRetiredUnlockReceipt(record, maximumExperience)) || forms == null ||
                     !Array.Exists(forms, form => form != null && form.monsterId == record.monsterId &&
                         form.level == MonsterGrowth.MaxLevel &&
                         (record.evolutionStages.Count == 0 || form.stage == record.evolutionStages[0])))) return false;
                var stages = new HashSet<int>();
                foreach (int stage in record.evolutionStages)
                    if (stage < 2 || stage > 5 || !stages.Add(stage)) return false;
                var skills = new HashSet<string>(StringComparer.Ordinal);
                foreach (var unlock in record.skillUnlocks)
                    if (!ValidMonsterId(unlock.skillId) || !skills.Add(unlock.skillId) ||
                        unlock.slot < PendingSkillChoice || unlock.slot >= 4 || (unlock.slot >= 0 && unlock.revealed)) return false;
            }
            return true;
        }

        private static bool IsRetiredUnlockReceipt(PendingMonsterProgression record, int maximumExperience) =>
            record.monsterId == "divine-starroar" && record.beforeExperience == maximumExperience &&
            record.afterExperience == maximumExperience && record.growthPresented && record.evolutionStages.Count <= 1 &&
            record.skillUnlocks.Count == 1 && record.skillUnlocks[0].skillId == BattleSkills.RemovedCrownwakeRoarId;
    }
}
