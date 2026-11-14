using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>
    /// The hybrid elemental learnset rule shared by the explicit learnset tool, skill promotion and tests. A monster keeps its
    /// first <see cref="StarterSkills"/> authored entries (its opening moves never change), then learns every skill of its own
    /// element, then the remaining skills in their existing relative order. Learn levels still come from the slot (index x 5)
    /// and only the first <see cref="SkillLearning.MaximumAutomaticSkills"/> entries are learnable, so when a progression is
    /// full the last other-element skills give way to the monster's own element. The authored MonsterDefinition data stays the
    /// source of truth; this class only decides an order.
    /// </summary>
    public static class ElementalLearnsets
    {
        public const int StarterSkills = 4;

        /// <summary>The element of a production or code-ready pipeline skill, or null for an unknown id.</summary>
        public static MapElement? ElementOf(string skillId) =>
            (BattleSkills.Find(skillId) ?? BattleSkillPipeline.Find(skillId))?.Element;

        /// <summary>Starters first, then own-element skills, then the rest in their existing order, capped and de-duplicated.</summary>
        public static string[] Order(MapElement element, IReadOnlyList<string> progression)
        {
            if (progression == null) return Array.Empty<string>();
            var unique = progression.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).ToList();
            var starters = unique.Take(StarterSkills).ToList();
            var later = unique.Skip(StarterSkills).ToList();
            var own = later.Where(id => ElementOf(id) == element);
            var rest = later.Where(id => ElementOf(id) != element);
            return starters.Concat(own).Concat(rest).Take(SkillLearning.MaximumAutomaticSkills).ToArray();
        }

        /// <summary>
        /// Adds a newly promoted skill: at the end of the own-element block for a monster of its element, otherwise appended
        /// while a learnable slot remains. Returns the progression unchanged when the skill is already present or does not fit.
        /// </summary>
        public static string[] Add(MapElement element, IReadOnlyList<string> progression, string skillId)
        {
            var current = (progression ?? Array.Empty<string>()).ToList();
            if (string.IsNullOrEmpty(skillId) || current.Contains(skillId)) return current.ToArray();
            if (ElementOf(skillId) != element)
            {
                if (current.Count >= SkillLearning.MaximumAutomaticSkills) return current.ToArray();
                current.Add(skillId);
                return current.ToArray();
            }
            int insert = Math.Min(StarterSkills, current.Count);
            while (insert < current.Count && ElementOf(current[insert]) == element) insert++;
            current.Insert(insert, skillId);
            return current.Take(SkillLearning.MaximumAutomaticSkills).ToArray();
        }

        /// <summary>True when every own-element skill after the starters comes before every other skill after the starters.</summary>
        public static bool IsOrdered(MapElement element, IReadOnlyList<string> progression)
        {
            if (progression == null) return true;
            bool seenOther = false;
            for (int i = StarterSkills; i < progression.Count; i++)
            {
                bool own = ElementOf(progression[i]) == element;
                if (own && seenOther) return false;
                seenOther |= !own;
            }
            return progression.Count <= SkillLearning.MaximumAutomaticSkills;
        }
    }
}
