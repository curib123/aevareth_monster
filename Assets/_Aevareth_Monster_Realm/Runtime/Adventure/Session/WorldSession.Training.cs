using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class AllocationData
        { public string monsterId; public int offence, defence, hp, critical; }
        [Serializable] private sealed class SkillData
        { public string monsterId; public string[] skillIds; }

        public bool TryAllocateStat(string monsterId, MonsterStat stat, string starterId, MonsterDefinition[] catalog)
        {
            if (!TryTrainingMonster(monsterId, starterId, catalog, out MonsterDefinition monster)) return false;
            if (!Enum.IsDefined(typeof(MonsterStat), stat)) return TrainingError("Choose a valid training stat.");
            if (Progress.GetFreeStatPoints(monster) <= 0) return TrainingError("This companion has no unspent stat points.");
            if (stat == MonsterStat.Critical && Progress.GetMonsterStats(monster).CriticalChance >= .5f)
                return TrainingError("Critical chance has reached its 50% cap.");
            StatAllocation allocation = Progress.GetAllocation(monsterId);
            switch (stat)
            {
                case MonsterStat.Offence: allocation.Offence++; break;
                case MonsterStat.Defence: allocation.Defence++; break;
                case MonsterStat.Hp: allocation.Hp++; break;
                case MonsterStat.Critical: allocation.Critical++; break;
            }
            if (_recoveryCatalog != null && !TryUpdateRecovery()) return false;
            WorldProgress updated = Progress.Copy();
            updated.SetAllocation(monsterId, allocation);
            updated.MaterializeSkills(monster);
            if (stat == MonsterStat.Hp)
            {
                int oldMaximum = Progress.GetMonsterStats(monster).MaxHp;
                int newMaximum = updated.GetMonsterStats(monster).MaxHp;
                int hp = Progress.GetMonsterHp(monster);
                if (hp > 0)
                    updated.SetMonsterHp(monsterId, (int)Math.Min(newMaximum, (long)hp + Math.Max(0, newMaximum - oldMaximum)));
                if (newMaximum != oldMaximum) updated.ReconcileRecovery(monster, RecoveryNow);
            }
            if (!CommitTraining(updated)) return false;
            if (stat == MonsterStat.Hp) RecoveryRevision++;
            return true;
        }

        public bool TryLearnSkill(string monsterId, string skillId, string starterId, MonsterDefinition[] catalog)
        {
            if (!TryTrainingMonster(monsterId, starterId, catalog, out MonsterDefinition monster)) return false;
            BattleSkill skill = BattleSkills.Find(skillId);
            if (skill == null) return TrainingError("Choose a skill from the training library.");
            if (!SkillLearning.Eligible(skill, monster, Progress.GetMonsterLevel(monsterId), Progress.GetMonsterStats(monster)))
                return TrainingError("This skill is not unlocked in this companion's progression.");
            foreach (string known in Progress.GetKnownSkillIds(monster))
                if (known == skill.Id) { LastError = string.Empty; return true; }
            WorldProgress updated = Progress.Copy(); updated.MaterializeSkills(monster); updated.LearnSkill(monsterId, skill.Id);
            return CommitTraining(updated);
        }

        public bool TryEquipSkill(string monsterId, string skillId, int slot, string starterId, MonsterDefinition[] catalog)
        {
            if (!TryTrainingMonster(monsterId, starterId, catalog, out MonsterDefinition monster)) return false;
            if (slot < 0 || slot >= 4) return TrainingError("Choose one of the four skill slots.");
            BattleSkill skill = BattleSkills.Find(skillId);
            if (!SkillLearning.Eligible(skill, monster, Progress.GetMonsterLevel(monsterId), Progress.GetMonsterStats(monster)))
                return TrainingError("This skill is unavailable at the companion's current level.");
            bool learned = false;
            foreach (string known in Progress.GetKnownSkillIds(monster)) if (known == skillId) { learned = true; break; }
            if (!learned) return TrainingError("Learn this skill before equipping it.");
            IReadOnlyList<BattleSkill> equipped = Progress.GetEquippedSkills(monster);
            for (int i = 0; i < equipped.Count; i++)
                if (equipped[i] != null && equipped[i].Id == skillId)
                {
                    if (i == slot) { LastError = string.Empty; return true; }
                    return TrainingError("Each equipped move must be distinct. This skill is already in slot " + (i + 1) + ".");
                }
            WorldProgress updated = Progress.Copy(); updated.MaterializeSkills(monster); updated.SetEquippedSkill(monster, skillId, slot);
            return CommitTraining(updated);
        }

        private bool TryTrainingMonster(string monsterId, string starterId, MonsterDefinition[] catalog, out MonsterDefinition monster)
        {
            monster = null;
            if (!string.IsNullOrEmpty(_loadError)) return TrainingError(_loadError);
            if (IsTravelling || Encounter != null || HasPendingBattle) return TrainingError("Finish or cancel the current journey action before training.");
            foreach (MonsterDefinition owned in GetOwnedMonsters(starterId, catalog))
                if (owned.Id == monsterId) { monster = owned; return true; }
            return TrainingError("Choose an owned companion from your collection to train.");
        }
        private bool TrainingError(string message) { LastError = message; return false; }
        private bool CommitTraining(WorldProgress updated)
        { if (!TrySave(updated)) return false; Progress = updated; return true; }

        private static bool ValidAllocations(AllocationData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (AllocationData record in records)
            {
                if (record == null || !ValidMonsterId(record.monsterId) || !ids.Add(record.monsterId) ||
                    record.offence < 0 || record.defence < 0 || record.hp < 0 || record.critical < 0 ||
                    record.offence > 1000 || record.defence > 1000 || record.hp > 1000 || record.critical > 1000 ||
                    (long)record.offence + record.defence + record.hp + record.critical > 1000) return false;
            }
            return true;
        }
        private static bool ValidSkills(SkillData[] records, bool equipped)
        {
            if (records == null) return true;
            var monsters = new HashSet<string>(StringComparer.Ordinal);
            foreach (SkillData record in records)
            {
                if (record == null || !ValidMonsterId(record.monsterId) || !monsters.Add(record.monsterId) ||
                    record.skillIds == null || (equipped && record.skillIds.Length != 4)) return false;
                var skills = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in record.skillIds)
                {
                    if (equipped && string.IsNullOrEmpty(id)) continue;
                    if (!ValidMonsterId(id) || !skills.Add(id)) return false;
                }
            }
            return true;
        }
        private static IEnumerable<KeyValuePair<string, StatAllocation>> ReadAllocations(AllocationData[] records)
        {
            if (records != null)
                foreach (AllocationData record in records)
                    yield return new KeyValuePair<string, StatAllocation>(record.monsterId, new StatAllocation
                        { Offence = record.offence, Defence = record.defence, Hp = record.hp, Critical = record.critical });
        }
        private static IEnumerable<KeyValuePair<string, List<string>>> ReadLearnedSkills(SkillData[] records)
        {
            if (records != null)
                foreach (SkillData record in records)
                    yield return new KeyValuePair<string, List<string>>(record.monsterId, new List<string>(record.skillIds));
        }
        private static IEnumerable<KeyValuePair<string, string[]>> ReadEquippedSkills(SkillData[] records)
        {
            if (records != null)
                foreach (SkillData record in records)
                    yield return new KeyValuePair<string, string[]>(record.monsterId, (string[])record.skillIds.Clone());
        }
        private static AllocationData[] ToAllocations(WorldProgress progress)
        {
            var records = new List<AllocationData>();
            foreach (var record in progress.StatAllocations)
                records.Add(new AllocationData { monsterId = record.Key, offence = record.Value.Offence,
                    defence = record.Value.Defence, hp = record.Value.Hp, critical = record.Value.Critical });
            return records.ToArray();
        }
        private static SkillData[] ToLearnedSkills(WorldProgress progress)
        {
            var records = new List<SkillData>();
            foreach (var record in progress.LearnedSkills)
                records.Add(new SkillData { monsterId = record.Key, skillIds = record.Value.ToArray() });
            return records.ToArray();
        }
        private static SkillData[] ToEquippedSkills(WorldProgress progress)
        {
            var records = new List<SkillData>();
            foreach (var record in progress.EquippedSkills)
                records.Add(new SkillData { monsterId = record.Key, skillIds = (string[])record.Value.Clone() });
            return records.ToArray();
        }
    }
}
