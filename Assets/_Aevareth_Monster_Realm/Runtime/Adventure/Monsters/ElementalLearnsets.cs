using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>Explicit authoring helpers for curated, native-priority mixed-element progressions.</summary>
    public static class ElementalLearnsets
    {
        public const int StarterSkills = 4;

        /// <summary>The element of a regular production or code-ready pipeline skill.</summary>
        public static MapElement? ElementOf(string skillId)
        {
            var skill = BattleSkills.Find(skillId) ?? BattleSkillPipeline.Find(skillId);
            return skill == null || skill.IsDivineSignature ? (MapElement?)null : skill.Element;
        }

        /// <summary>Retain distinct known choices in authored order; migrate retired support identifiers.</summary>
        public static string[] Order(MapElement element, IReadOnlyList<string> progression)
        {
            if (progression == null) return Array.Empty<string>();
            return progression.Select(BattleSkills.MigrateRetiredId).Where(id => ElementOf(id).HasValue)
                .Distinct(StringComparer.Ordinal).Take(SkillLearning.MaximumAutomaticSkills).ToArray();
        }

        /// <summary>
        /// Adds an explicitly selected skill while a slot remains. Promotion never selects families automatically.
        /// </summary>
        public static string[] Add(MapElement element, IReadOnlyList<string> progression, string skillId)
        {
            var current = Order(element, progression).ToList();
            if (ElementOf(skillId).HasValue && !current.Contains(skillId) && current.Count < SkillLearning.MaximumAutomaticSkills)
                current.Add(skillId);
            return current.ToArray();
        }

        /// <summary>True when entries are unique, known choices within the learnable limit.</summary>
        public static bool IsOrdered(MapElement element, IReadOnlyList<string> progression)
        {
            return progression == null || progression.SequenceEqual(Order(element, progression));
        }

        /// <summary>New elements without admitted skills retain the compatible arsenal authored on their definition.</summary>
        public static MapElement PrimaryLearnsetElement(MonsterDefinition monster)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            if (BattleSkills.NativeLearnset(monster.Element).Count > 0) return monster.Element;
            return monster.SkillProgression?.Select(BattleSkills.Find)
                .FirstOrDefault(skill => skill != null && !skill.IsDivineSignature && skill.DealsDamage)?.Element ?? monster.Element;
        }

        /// <summary>
        /// Explicit Editor authoring: retain the family's native arsenal and draft roughly one foreign move per three native
        /// moves. The family ID and authoring seed make the draft repeatable. Saved assets own the result; reads never reroll.
        /// Supports remain role-limited (at most two total), foreign elements do not repeat, and attacks keep their power tiers.
        /// </summary>
        public static string[] Randomize(MonsterDefinition monster, int authoringSeed)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            MapElement primary = PrimaryLearnsetElement(monster);
            var native = Order(primary, monster.SkillProgression).Select(BattleSkills.Find)
                .Where(s => s != null && s.Element == primary)
                .OrderBy(s => s.UnlockLevel).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
            if (!native.Any(s => s.Type == SkillType.Attack)) throw new ArgumentException("A family needs a native attacking starter.");
            var random = new Random(SkillLearning.Seed(authoringSeed, monster.Id));
            var selected = new List<BattleSkill>(native);
            var foreignElements = new HashSet<MapElement>();
            int signatureSlots = monster.Kind == MonsterKind.Divine && BattleSkills.DivineSignatureFor(monster.Id) != null ? 1 : 0;
            int quota = Math.Min((native.Count + 1) / 3, SkillLearning.MaximumAutomaticSkills - native.Count - signatureSlots);
            for (int i = 0; i < quota; i++)
            {
                bool support = selected.Count(s => s.Type != SkillType.Attack) < 2 && i == quota - 1 && random.Next(3) == 0;
                var candidates = BattleSkills.All.Where(s => !s.IsDivineSignature && s.Element != primary && !foreignElements.Contains(s.Element) &&
                    (support ? s.Type != SkillType.Attack : s.Type == SkillType.Attack) &&
                    (i == 0 ? s.UnlockLevel <= 35 : s.UnlockLevel >= 15)).OrderBy(s => s.Id, StringComparer.Ordinal).ToArray();
                if (candidates.Length == 0) continue;
                var choice = candidates[random.Next(candidates.Length)];
                selected.Add(choice); foreignElements.Add(choice.Element);
            }
            var starter = native.First(s => s.Type == SkillType.Attack);
            // A random tie-break within an unlock tier varies families while native moves win equal-tier priority.
            var ordered = selected.Where(s => s != starter).Select(s => new { Skill = s, Tie = random.Next() })
                .OrderBy(s => s.Skill.UnlockLevel).ThenBy(s => s.Skill.Element != primary).ThenBy(s => s.Tie)
                .Select(s => s.Skill.Id);
            return new[] { starter.Id }.Concat(ordered).ToArray();
        }
    }
}
