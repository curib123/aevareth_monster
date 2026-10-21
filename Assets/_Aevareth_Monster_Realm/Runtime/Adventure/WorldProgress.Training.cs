using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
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

        /// <summary>Native learning is derived; additional IDs, including future moves, remain saved separately.</summary>
        public IReadOnlyList<string> GetKnownSkillIds(MonsterDefinition monster)
        {
            if (monster == null) return Array.Empty<string>();
            var skills = new List<string>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            int level = GetMonsterLevel(monster.Id);
            foreach (BattleSkill skill in BattleSkills.All)
                if (skill.Element == monster.Element && skill.UnlockLevel <= level && unique.Add(skill.Id)) skills.Add(skill.Id);
            if (_learnedSkills.TryGetValue(monster.Id, out List<string> learned))
                foreach (string id in learned) if (unique.Add(id)) skills.Add(id);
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
                    if (skill != null && skill.UnlockLevel <= level && known.Contains(skill.Id) && used.Add(skill.Id)) moves[i] = skill;
                }
            // The first four native moves are always unlocked, so every slot has a usable fallback.
            IReadOnlyList<BattleSkill> native = BattleSkills.ForElement(monster.Element);
            for (int i = 0; i < moves.Length; i++)
                if (moves[i] == null)
                    foreach (BattleSkill skill in native)
                        if (skill.UnlockLevel <= level && known.Contains(skill.Id) && used.Add(skill.Id)) { moves[i] = skill; break; }
            return Array.AsReadOnly(moves);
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
