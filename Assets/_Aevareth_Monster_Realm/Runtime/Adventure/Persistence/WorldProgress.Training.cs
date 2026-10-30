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
                foreach (var record in allocations) _statAllocations.Add(record.Key, CopyAllocation(record.Value));
            if (learned != null)
                foreach (var record in learned) _learnedSkills.Add(record.Key, new List<string>(record.Value));
            if (equipped != null)
                foreach (var record in equipped) _equippedSkills.Add(record.Key, (string[])record.Value.Clone());
        }

        public StatAllocation GetAllocation(string monsterId) => !string.IsNullOrEmpty(monsterId) &&
            _statAllocations.TryGetValue(monsterId, out StatAllocation allocation) ? CopyAllocation(allocation) : new StatAllocation();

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

        /// <summary>Instance choices remain saved; legacy native unlocks stay derived and future records stay intact.</summary>
        public IReadOnlyList<string> GetKnownSkillIds(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<string>();
            var skills = new List<string>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            int level = GetMonsterLevel(monster.Id);
            MonsterStats stats = GetMonsterStats(monster);
            // Saved manual choices take priority over automatic additions at the learned capacity.
            if (_learnedSkills.TryGetValue(monster.Id, out List<string> learned))
                foreach (string id in learned)
                {
                    BattleSkill skill = BattleSkills.Find(id);
                    if ((skill == null || SkillLearning.Eligible(skill, monster, level, stats)) && unique.Add(id)) skills.Add(id);
                }
            IReadOnlyList<BattleSkill> native = HasRandomSkills(monster.Id) ?
                SkillLearning.Generate(monster, level, stats, GetSkillSeed(monster.Id)) : BattleSkills.NativeLearnset(monster.Element);
            bool randomized = HasRandomSkills(monster.Id);
            bool initialized = _learnedSkills.ContainsKey(monster.Id) && _equippedSkills.ContainsKey(monster.Id);
            int count = randomized ? native.Count : 6;
            for (int i = 0; i < count; i++)
            {
                BattleSkill skill = native[i];
                if (randomized && initialized && skill.UnlockLevel == 1) continue;
                if (SkillLearning.Eligible(skill, monster, level, stats) && unique.Add(skill.Id)) skills.Add(skill.Id);
            }
            int usable = 0;
            foreach (string id in skills) if (BattleSkills.Find(id) != null) usable++;
            foreach (BattleSkill fallback in BattleSkills.ForElement(monster.Element))
                if (usable < 4 && unique.Add(fallback.Id)) { skills.Add(fallback.Id); usable++; }
            return skills.AsReadOnly();
        }

        /// <summary>Unknown saved slots are preserved on disk and use distinct, learned fallbacks at runtime.</summary>
        public IReadOnlyList<BattleSkill> GetEquippedSkills(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<BattleSkill>();
            var moves = new BattleSkill[4];
            var used = new HashSet<string>(StringComparer.Ordinal);
            var known = new HashSet<string>(GetKnownSkillIds(monster), StringComparer.Ordinal);
            int level = GetMonsterLevel(monster.Id);
            if (_equippedSkills.TryGetValue(monster.Id, out string[] saved))
                for (int i = 0; i < moves.Length && i < saved.Length; i++)
                {
                    BattleSkill skill = BattleSkills.Find(saved[i]);
                    if (skill != null && SkillLearning.Eligible(skill, monster, level, GetMonsterStats(monster)) && known.Contains(skill.Id) && used.Add(skill.Id)) moves[i] = skill;
                }
            // The first four native moves are always unlocked, so every slot has a usable fallback.
            var native = new List<BattleSkill>();
            IReadOnlyList<BattleSkill> initial = HasRandomSkills(monster.Id) ?
                SkillLearning.Generate(monster, level, GetMonsterStats(monster), GetSkillSeed(monster.Id)) : BattleSkills.ForElement(monster.Element);
            for (int i = 0; i < Math.Min(4, initial.Count); i++)
                if (known.Contains(initial[i].Id)) native.Add(initial[i]);
            foreach (string id in GetKnownSkillIds(monster))
            {
                BattleSkill skill = BattleSkills.Find(id);
                if (skill != null) native.Add(skill);
            }
            for (int i = 0; i < moves.Length; i++)
                if (moves[i] == null)
                    foreach (BattleSkill skill in native)
                        if (skill.UnlockLevel <= level && known.Contains(skill.Id) && used.Add(skill.Id)) { moves[i] = skill; break; }
            return Array.AsReadOnly(moves);
        }

        internal bool MaterializeSkills(MonsterDefinition monster)
        {
            if (monster == null || !HasRandomSkills(monster.Id)) return false;
            bool changed = false;
            IReadOnlyList<BattleSkill> equipment = GetEquippedSkills(monster);
            foreach (string id in GetKnownSkillIds(monster))
            {
                if (!_learnedSkills.TryGetValue(monster.Id, out var stored) || !stored.Contains(id)) changed = true;
                LearnSkill(monster.Id, id);
            }
            if (!_equippedSkills.ContainsKey(monster.Id))
            {
                var slots = new string[4];
                for (int i = 0; i < slots.Length; i++) slots[i] = equipment[i].Id;
                _equippedSkills.Add(monster.Id, slots);
                changed = true;
            }
            return changed;
        }

        private static StatAllocation CopyAllocation(StatAllocation source) => new StatAllocation
        { Offence = source.Offence, Defence = source.Defence, Hp = source.Hp, Critical = source.Critical };

        internal void SetAllocation(string monsterId, StatAllocation allocation) => _statAllocations[monsterId] = CopyAllocation(allocation);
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
                for (int i = 0; i < slots.Length; i++) slots[i] = initial[i].Id;
                _equippedSkills.Add(monster.Id, slots);
            }
            slots[slot] = skillId;
        }
        internal IEnumerable<KeyValuePair<string, StatAllocation>> StatAllocations => _statAllocations;
        internal IEnumerable<KeyValuePair<string, List<string>>> LearnedSkills => _learnedSkills;
        internal IEnumerable<KeyValuePair<string, string[]>> EquippedSkills => _equippedSkills;
    }
}
