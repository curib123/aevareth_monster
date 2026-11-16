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

        private void InitializeTraining(IEnumerable<KeyValuePair<string, StatAllocation>> allocations,
            IEnumerable<KeyValuePair<string, List<string>>> learned, IEnumerable<KeyValuePair<string, string[]>> equipped)
        {
            if (allocations != null)
                foreach (var record in allocations) _statAllocations.Add(record.Key, record.Value);
            // Older saves may contain retired placeholder skill IDs. Accept the
            // save and discard obsolete slots in memory; legal learned skills
            // automatically fill equipment gaps on the next battle.
            if (learned != null)
                foreach (var record in learned)
                {
                    var valid=new List<string>();
                    foreach (string id in record.Value)
                        { string current = BattleSkills.MigrateRetiredId(id);
                            if (BattleSkills.IsAvailable(current) && !valid.Contains(current)) valid.Add(current); }
                    _learnedSkills.Add(record.Key,valid);
                }
            if (equipped != null)
                foreach (var record in equipped)
                {
                    var valid=(string[])record.Value.Clone();
                    for(int i=0;i<valid.Length;i++)
                        { valid[i]=BattleSkills.MigrateRetiredId(valid[i]);
                            if(!BattleSkills.IsAvailable(valid[i])) valid[i]=string.Empty; }
                    _equippedSkills.Add(record.Key,valid);
                }
        }

        public StatAllocation GetAllocation(string monsterId) => !string.IsNullOrEmpty(monsterId) &&
            _statAllocations.TryGetValue(monsterId, out StatAllocation allocation) ? allocation : default;

        public MonsterStats GetMonsterStats(MonsterDefinition monster)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            return MonsterStats.For(monster, GetMonsterLevel(monster.Id), GetAllocation(monster.Id));
        }

        public int GetFreeStatPoints(MonsterDefinition monster)
        {
            if (monster == null) return 0;
            int stages = Math.Max(1, monster.EvolutionFront?.Length ?? 1);
            return Math.Max(0, MonsterGrowth.PointBudget(GetMonsterLevel(monster.Id), stages) - GetAllocation(monster.Id).Total);
        }

        /// <summary>Learned skills are derived from the authored progression and current level.</summary>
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

        /// <summary>Unknown saved slots are preserved on disk and use distinct, learned fallbacks at runtime.</summary>
        public IReadOnlyList<BattleSkill> GetEquippedSkills(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<BattleSkill>();
            var moves = new BattleSkill[4];
            var used = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<string> knownIds = GetKnownSkillIds(monster);
            var known = new HashSet<string>(knownIds, StringComparer.Ordinal);
            int level = GetMonsterLevel(monster.Id);
            MonsterStats stats = GetMonsterStats(monster);
            if (_equippedSkills.TryGetValue(monster.Id, out string[] saved))
                for (int i = 0; i < moves.Length && i < saved.Length; i++)
                {
                    BattleSkill skill = BattleSkills.Find(saved[i]);
                    if (skill != null && SkillLearning.Eligible(skill, monster, level, stats) && known.Contains(skill.Id) && used.Add(skill.Id)) moves[i] = skill;
                }
            var native = new List<BattleSkill>();
            foreach (string id in knownIds)
            {
                BattleSkill skill = BattleSkills.Find(id);
                if (skill != null) native.Add(skill);
            }
            for (int i = 0; i < moves.Length; i++)
                if (moves[i] == null)
                    foreach (BattleSkill skill in native)
                        if (known.Contains(skill.Id) && used.Add(skill.Id)) { moves[i] = skill; break; }
            return Array.AsReadOnly(moves);
        }

        internal bool MaterializeSkills(MonsterDefinition monster)
        {
            if (monster == null) return false;
            bool changed = false;
            IReadOnlyList<BattleSkill> equipment = GetEquippedSkills(monster);
            var known = new List<string>(GetKnownSkillIds(monster));
            if (!_learnedSkills.TryGetValue(monster.Id, out var stored) || !SameSkills(stored, known))
            {
                _learnedSkills[monster.Id] = known;
                changed = true;
            }
            var slots = new string[4];
            for (int i = 0; i < slots.Length; i++) slots[i] = equipment[i]?.Id ?? string.Empty;
            if (!_equippedSkills.TryGetValue(monster.Id, out var saved) || !SameSkills(saved, slots))
            {
                _equippedSkills[monster.Id] = slots;
                changed = true;
            }
            return changed;
        }

        private static bool SameSkills(IReadOnlyList<string> left, IReadOnlyList<string> right)
        {
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++) if (left[i] != right[i]) return false;
            return true;
        }

        internal void SetAllocation(string monsterId, StatAllocation allocation) => _statAllocations[monsterId] = allocation;
        internal void LearnSkill(string monsterId, string skillId)
        {
            if (!_learnedSkills.TryGetValue(monsterId, out List<string> learned))
            { learned = new List<string>(); _learnedSkills.Add(monsterId, learned); }
            if (!learned.Contains(skillId)) learned.Add(skillId);
        }
        internal void SetEquippedSkill(MonsterDefinition monster, string skillId, int slot)
        {
            if (!_equippedSkills.TryGetValue(monster.Id, out string[] slots))
            {
                IReadOnlyList<BattleSkill> initial = GetEquippedSkills(monster);
                slots = new string[4];
                for (int i = 0; i < slots.Length; i++) slots[i] = initial[i]?.Id ?? string.Empty;
                _equippedSkills.Add(monster.Id, slots);
            }
            slots[slot] = skillId;
        }
        internal IEnumerable<KeyValuePair<string, StatAllocation>> StatAllocations => _statAllocations;
        internal IEnumerable<KeyValuePair<string, List<string>>> LearnedSkills => _learnedSkills;
        internal IEnumerable<KeyValuePair<string, string[]>> EquippedSkills => _equippedSkills;
    }
}
