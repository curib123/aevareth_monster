using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        private readonly int _skillSeed;
        private readonly Dictionary<string, int> _monsterSkillSeeds = new Dictionary<string, int>(StringComparer.Ordinal);
        internal int SkillSeed => _skillSeed;
        internal IEnumerable<KeyValuePair<string, int>> MonsterSkillSeeds => _monsterSkillSeeds;
        public bool HasRandomSkills(string monsterId) => _skillSeed > 0 || _monsterSkillSeeds.ContainsKey(monsterId);
        internal int GetSkillSeed(string monsterId) => _monsterSkillSeeds.TryGetValue(monsterId, out int seed) ? seed : SkillLearning.Seed(_skillSeed, monsterId);
        internal void SetSkillSeed(string monsterId, int seed) => _monsterSkillSeeds[monsterId] = seed;

        private readonly Dictionary<string, StatAllocation> _statAllocations = new Dictionary<string, StatAllocation>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _learnedSkills = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _equippedSkills = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly HashSet<string> _fixedSkillSlots = new HashSet<string>(StringComparer.Ordinal);

        private void InitializeTraining(IEnumerable<KeyValuePair<string, StatAllocation>> allocations,
            IEnumerable<KeyValuePair<string, List<string>>> learned, IEnumerable<KeyValuePair<string, string[]>> equipped,
            IEnumerable<string> fixedSlots)
        {
            if (allocations != null)
                foreach (var record in allocations) _statAllocations.Add(record.Key, record.Value);
            if (learned != null)
                foreach (var record in learned)
                    foreach (string id in record.Value)
                    {
                        string current = BattleSkills.MigrateRetiredId(id);
                        if (!string.IsNullOrEmpty(current)) RecordUnlockedSkill(record.Key, current);
                    }
            if (equipped != null)
                foreach (var record in equipped)
                {
                    var slots = (string[])record.Value.Clone();
                    var used = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < slots.Length; i++)
                    {
                        slots[i] = BattleSkills.MigrateRetiredId(slots[i]) ?? slots[i] ?? string.Empty;
                        if (!used.Add(slots[i])) slots[i] = string.Empty;
                    }
                    _equippedSkills.Add(record.Key, slots);
                }
            if (fixedSlots != null) _fixedSkillSlots.UnionWith(fixedSlots);
        }

        public StatAllocation GetAllocation(string monsterId) => !string.IsNullOrEmpty(monsterId) &&
            _statAllocations.TryGetValue(monsterId, out StatAllocation allocation) ? allocation : default;

        public MonsterStats GetMonsterStats(MonsterDefinition monster)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            return MonsterStats.For(monster, GetMonsterLevel(monster.Id), GetAllocation(monster.Id), GetMonsterStage(monster));
        }

        public int GetFreeStatPoints(MonsterDefinition monster) =>
            monster == null ? 0 : GetFreeStatPoints(monster, GetMonsterLevel(monster.Id));

        internal int GetFreeStatPoints(MonsterDefinition monster, int level)
        {
            int stages = Math.Max(1, monster.EvolutionFront?.Length ?? 1);
            return Math.Max(0, MonsterGrowth.PointBudget(level, stages) - GetAllocation(monster.Id).Total);
        }

        /// <summary>Previously unlocked skills stay in the library after any loadout change.</summary>
        public IReadOnlyList<string> GetKnownSkillIds(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<string>();
            var skills = new List<string>();
            int level = GetMonsterLevel(monster.Id);
            MonsterStats stats = GetMonsterStats(monster);
            foreach (BattleSkill skill in SkillLearning.Progression(monster))
                if (SkillLearning.Eligible(skill, monster, level, stats)) skills.Add(skill.Id);
            return skills.AsReadOnly();
        }

        internal List<BattleSkill> FindSkillUnlocks(MonsterDefinition monster, int beforeLevel, MonsterStats beforeStats)
        {
            var skills = new List<BattleSkill>();
            int level = GetMonsterLevel(monster.Id);
            MonsterStats stats = GetMonsterStats(monster);
            foreach (var skill in SkillLearning.Generate(monster, level, stats, 0))
                if (!SkillLearning.Eligible(skill, monster, beforeLevel, beforeStats)) skills.Add(skill);
            return skills;
        }

        /// <summary>Legacy gaps receive their original fallbacks until their first fixed loadout is saved.</summary>
        public IReadOnlyList<BattleSkill> GetEquippedSkills(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<BattleSkill>();
            _equippedSkills.TryGetValue(monster.Id, out string[] saved);
            BattleSkill[] moves = ResolveSkillSlots(monster, saved, !HasFixedSkillSlots(monster.Id));
            // A fixed loadout whose every saved move was later retired would leave the companion unable to battle.
            // Read its unlocked fallbacks without rewriting the saved slots.
            if (Array.TrueForAll(moves, move => move == null)) moves = ResolveSkillSlots(monster, saved, true);
            return Array.AsReadOnly(moves);
        }

        private BattleSkill[] ResolveSkillSlots(MonsterDefinition monster, string[] saved, bool fillGaps)
        {
            var moves = new BattleSkill[4];
            var used = new HashSet<string>(StringComparer.Ordinal);
            int level = GetMonsterLevel(monster.Id);
            MonsterStats stats = GetMonsterStats(monster);
            if (saved != null)
                for (int i = 0; i < moves.Length && i < saved.Length; i++)
                {
                    BattleSkill skill = BattleSkills.Find(saved[i]);
                    if (SkillLearning.Eligible(skill, monster, level, stats) && used.Add(skill.Id)) moves[i] = skill;
                }
            if (fillGaps)
                foreach (BattleSkill skill in SkillLearning.Generate(monster, level, stats, 0))
                {
                    int slot = Array.IndexOf(moves, null);
                    if (slot < 0) break;
                    if (used.Add(skill.Id)) moves[slot] = skill;
                }
            return moves;
        }

        internal bool MaterializeSkills(MonsterDefinition monster)
        {
            if (monster == null) return false;
            bool changed = false;
            foreach (string id in GetKnownSkillIds(monster))
                changed |= RecordUnlockedSkill(monster.Id, id);
            if (!HasFixedSkillSlots(monster.Id))
            {
                _equippedSkills[monster.Id] = SkillSlotIds(GetEquippedSkills(monster));
                _fixedSkillSlots.Add(monster.Id);
                changed = true;
            }
            return changed;
        }

        private static string[] SkillSlotIds(IReadOnlyList<BattleSkill> equipment)
        {
            var ids = new string[4];
            for (int slot = 0; slot < ids.Length; slot++) ids[slot] = equipment[slot]?.Id ?? string.Empty;
            return ids;
        }

        internal void SetAllocation(string monsterId, StatAllocation allocation) => _statAllocations[monsterId] = allocation;

        private bool RecordUnlockedSkill(string monsterId, string skillId)
        {
            if (!_learnedSkills.TryGetValue(monsterId, out var unlocked))
                _learnedSkills.Add(monsterId, unlocked = new List<string>());
            if (unlocked.Contains(skillId)) return false;
            unlocked.Add(skillId);
            return true;
        }

        internal void SetEquippedSkill(MonsterDefinition monster, string skillId, int slot) =>
            _equippedSkills[monster.Id][slot] = skillId;

        internal void SetCapturedSkillLoadout(MonsterDefinition monster, IReadOnlyList<BattleSkill> captured)
        {
            var ids = new string[4];
            for (int i = 0; i < ids.Length && i < captured.Count; i++) ids[i] = captured[i].Id;
            _equippedSkills[monster.Id] = SkillSlotIds(ResolveSkillSlots(monster, ids, true));
        }

        internal bool HasFixedSkillSlots(string monsterId) => _fixedSkillSlots.Contains(monsterId);
        internal IEnumerable<KeyValuePair<string, StatAllocation>> StatAllocations => _statAllocations;
        internal IEnumerable<KeyValuePair<string, List<string>>> LearnedSkills => _learnedSkills;
        internal IEnumerable<KeyValuePair<string, string[]>> EquippedSkills => _equippedSkills;
    }
}
