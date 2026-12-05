using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>
    /// Production rules for skills that are code-ready but still await their original art and audio. Each definition is
    /// generated from its lab prototype (tools/skills/skill_pipeline.py) and stays out of <see cref="BattleSkills"/>, every
    /// learnset and every save until the explicit Editor tool <c>PipelineSkillProduction</c> has built and validated its
    /// presentation and added its id to <see cref="Promoted"/>. Promotion therefore needs assets, never new gameplay code.
    /// </summary>
    public static partial class BattleSkillPipeline
    {
        private sealed class PipelineEntry
        {
            public readonly string PrototypeId;
            public readonly BattleSkill Skill;
            public PipelineEntry(string prototypeId, BattleSkill skill) { PrototypeId = prototypeId; Skill = skill; }
        }

        private static PipelineEntry Entry(string prototypeId, BattleSkill skill) => new PipelineEntry(prototypeId, skill);

        private static readonly PipelineEntry[] Entries = CreateEntries();
        private static readonly Dictionary<string, PipelineEntry> ById = Entries.ToDictionary(e => e.Skill.Id, StringComparer.Ordinal);

        /// <summary>Every code-ready definition, promoted or not, in generator order.</summary>
        public static IReadOnlyList<BattleSkill> All { get; } = Array.AsReadOnly(Entries.Select(e => e.Skill).Where(skill => !skill.IsRetiredSupport).ToArray());

        /// <summary>Ids the production tool has promoted, in promotion order (see BattleSkillPipeline.Roster.cs).</summary>
        public static IReadOnlyList<string> Promoted { get; } = Array.AsReadOnly(RosterIds());

        public static BattleSkill Find(string id) => id != null && ById.TryGetValue(id, out var entry) ? entry.Skill : null;
        public static string PrototypeIdOf(string id) => id != null && ById.TryGetValue(id, out var entry) ? entry.PrototypeId : null;
        public static bool IsPromoted(string id) => id != null && Promoted.Contains(id, StringComparer.Ordinal);

        /// <summary>The promoted definitions <see cref="BattleSkills"/> appends after its hand-authored catalog.</summary>
        internal static IEnumerable<BattleSkill> PromotedSkills()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in RosterIds())
            {
                if (!seen.Add(id)) throw new InvalidOperationException("The pipeline roster lists " + id + " twice.");
                var skill = Find(id) ?? throw new InvalidOperationException("The pipeline roster lists unknown skill " + id + ".");
                if (skill.IsRetiredSupport) throw new InvalidOperationException("Standalone status skills cannot be promoted: " + id);
                yield return skill;
            }
        }
    }
}
