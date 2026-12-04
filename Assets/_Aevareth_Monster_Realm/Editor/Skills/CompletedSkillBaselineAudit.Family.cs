using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class CompletedSkillBaselineAudit
    {
        private const string FamilyAuditHeader = "family,displayName,kind,element,primaryLearnsetElement,assetGuid," +
            "playableForms,retainedForms,baseHp,baseOffence,baseDefence,baseCriticalPercent,passive,skillProgression," +
            "skillUnlockLevels,resolvedUnlocks,nativeSkills,foreignSkills,primaryElementSkills,attackSkills,supportSkills,startingAttack," +
            "startingAttackLevel,startingAttackUses,firstNativeAttackLevel,freeMilestones,longestLevelGap,setupAndPayoff," +
            "intrinsicPayoffs,missingFamilySetups,payoffsBeforeSetups," +
            "sampledInstanceAdditions,usesBySkill,combatProfile,matchingLearnsets,issues,recommendations";
        private const int InstanceSampleCount = 16;
        private const int SimilarityThresholdPercent = 85;

        [MenuItem("Tools/Aevareth/Skills/Export Family Skill Audit")]
        public static void ExportFamilySkillAudit()
        {
            var families = LoadActiveFamilies();
            var definitions = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
            if (definitions.Any(family => family == null) || families.Any(family => family == null || family.IsRetired) ||
                !new HashSet<MonsterDefinition>(definitions.Where(family => !family.IsRetired)).SetEquals(families))
                throw new InvalidOperationException("The active monster manifest and MonsterDefinition roster disagree.");

            string output = Path.Combine(ResolveInventoryOutput(), "skill-family-audit.csv");
            var rows = families.Select(family => FamilyAuditRow(family, families)).Prepend(FamilyAuditHeader);
            File.WriteAllText(output, string.Join("\n", rows) + "\n");
            Debug.Log($"AEVARETH_FAMILY_SKILL_AUDIT wild={families.Count(family => family.Kind == MonsterKind.Wild)} " +
                $"divine={families.Count(family => family.Kind == MonsterKind.Divine)} retired={definitions.Count(family => family.IsRetired)} output={output}");
        }

        private static string FamilyAuditRow(MonsterDefinition family, MonsterDefinition[] families)
        {
            var ids = family.SkillProgression ?? Array.Empty<string>();
            var levels = family.SkillUnlockLevels ?? Array.Empty<int>();
            var issues = new List<string>();
            var followups = new List<string>();
            void Flag(string problem, string followup)
            {
                issues.Add(problem);
                followups.Add(followup);
            }

            if (ids.Length != ids.Distinct(StringComparer.Ordinal).Count()) Flag("DuplicateSkillIds", "Keep one entry per learned ID.");
            if (ids.Length > SkillLearning.MaximumAutomaticSkills || levels.Length != 0 && levels.Length != ids.Length ||
                levels.Length > 0 && (levels[0] != 1 || !levels.SequenceEqual(levels.Distinct().OrderBy(level => level))))
                Flag("InvalidMilestoneArray", "Restore matching, ordered skill IDs and milestone levels.");
            if (ids.Any(id => !BattleSkills.IsAvailable(id))) Flag("InvalidSkillReference", "Resolve every authored ID against the published registry.");

            var moves = SkillLearning.Progression(family).Select(skill => (Skill: skill, Level: SkillLearning.UnlockLevel(family, skill)))
                .OrderBy(move => move.Level).ToArray();
            if (moves.Any(move => move.Level <= 0)) Flag("UnreachableUnlock", "Use level 1 or a five-level milestone through 100.");
            moves = moves.Where(move => move.Level > 0).ToArray();
            MapElement primary = ElementalLearnsets.PrimaryLearnsetElement(family);
            var attacks = moves.Where(move => move.Skill.DealsDamage).ToArray();
            var opening = attacks.FirstOrDefault(move => move.Skill.Type == SkillType.Attack && move.Skill.PowerPercent > 0);
            int? firstNativeAttack = attacks.Where(move => move.Skill.Element == family.Element && move.Skill.Type == SkillType.Attack)
                .Select(move => (int?)move.Level).FirstOrDefault();
            if (opening.Skill == null || opening.Level != 1)
                Flag("NoLevelOneAttack", "Add an accessible attack through an open milestone after checking saved loadouts.");
            if (opening.Skill != null && opening.Skill.Element != primary)
                Flag("OffElementStarter", "Check that the opening attack fits the intended family arsenal.");
            if (moves.Count(move => move.Skill.Element == primary) * 2 <= moves.Length)
                Flag("NoPrimaryElementMajority", "Favor primary-element moves in future grants while keeping existing unlocks.");

            var pairs = new List<string>();
            var missingSetups = new List<string>();
            var lateSetups = new List<string>();
            foreach (var payoff in attacks.Where(move => (move.Skill.Effects?.Exploits ?? ElementalCondition.None) != ElementalCondition.None ||
                         move.Skill.Effects?.ConsumesPoison == true))
            {
                var setups = moves.Where(move => move.Skill != payoff.Skill && HasAuthoredSetup(move.Skill, payoff.Skill)).ToArray();
                if (setups.Length == 0) missingSetups.Add(payoff.Skill.Id);
                else if (setups[0].Level > payoff.Level) lateSetups.Add($"{payoff.Skill.Id}@{payoff.Level}>{setups[0].Level}");
                foreach (var setup in setups)
                    pairs.Add($"{setup.Skill.Id}>{payoff.Skill.Id}@{Math.Max(setup.Level, payoff.Level)}");
            }
            if (missingSetups.Count > 0)
                Flag("ConditionalPayoffNeedsExternalSetup", "Measure cross-companion setup or consider an existing setup at a free family milestone.");
            if (lateSetups.Count > 0)
                Flag("ConditionalPayoffUnlocksBeforeSetup", "Consider an alternate earlier setup while preserving both existing unlock levels.");

            var intrinsicPayoffs = new List<string>();
            foreach (var setup in moves.Where(move => (move.Skill.Effects?.Applies ?? ElementalCondition.None) != ElementalCondition.None))
            {
                var condition = setup.Skill.Effects.Applies;
                var payoffs = attacks.Where(payoff => payoff.Skill != setup.Skill && BenefitsFromCondition(payoff.Skill, condition));
                foreach (var payoff in payoffs)
                    intrinsicPayoffs.Add($"{setup.Skill.Id}>{payoff.Skill.Id}@{Math.Max(setup.Level, payoff.Level)}");
            }

            var signature = new HashSet<string>(ids, StringComparer.Ordinal);
            var matching = families.Where(other => other != family)
                .Select(other => (other.Id, Similarity: MovePoolSimilarity(signature, other.SkillProgression ?? Array.Empty<string>())))
                .Where(other => other.Similarity >= SimilarityThresholdPercent)
                .Select(other => $"{other.Id}:{other.Similarity}%").ToArray();
            if (matching.Length > 0)
                Flag("SimilarMovePool", "Use future milestone additions to differentiate families where their current roles overlap.");

            var learnedLevels = moves.Select(move => move.Level).ToHashSet();
            var free = Enumerable.Range(0, MonsterGrowth.MaxLevel / 5 + 1).Select(step => step == 0 ? 1 : step * 5)
                .Where(level => !learnedLevels.Contains(level));
            var milestones = learnedLevels.Append(1).Append(MonsterGrowth.MaxLevel).Distinct().OrderBy(level => level).ToArray();
            int longest = milestones.Zip(milestones.Skip(1), (start, end) => end - start).Max();
            var instance = Enumerable.Range(1, InstanceSampleCount).SelectMany(seed => ElementalLearnsets.ForInstance(family, seed))
                .Select(unlock => (unlock.Level, unlock.SkillId)).Distinct().OrderBy(unlock => unlock.Level)
                .ThenBy(unlock => unlock.SkillId, StringComparer.Ordinal).Select(unlock => $"{unlock.SkillId}@{unlock.Level}");

            return CsvRow(new object[]
            {
                family.Id, family.DisplayName, family.Kind, family.Element, primary, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(family)),
                Join(Enumerable.Range(1, MonsterGrowth.MaxEvolutionStage).Where(family.HasEvolutionStage).Select(stage => $"{stage}:{family.GetFormName(stage)}")),
                Join(Enumerable.Range(1, family.EvolutionFront?.Length ?? 0).Where(stage => !family.HasEvolutionStage(stage))
                    .Select(stage => $"{stage}:{family.GetFormName(stage)}")),
                family.MaxHp, family.Attack, family.Defence, family.CritPercent, family.Passive, Join(ids), Join(levels),
                Join(moves.Select(move => $"{move.Skill.Id}@{move.Level}")),
                Join(moves.Where(move => move.Skill.Element == family.Element).Select(move => move.Skill.Id)),
                Join(moves.Where(move => move.Skill.Element != family.Element).Select(move => move.Skill.Id)),
                Join(moves.Where(move => move.Skill.Element == primary).Select(move => move.Skill.Id)),
                Join(attacks.Select(move => move.Skill.Id)), Join(moves.Where(move => move.Skill.Type != SkillType.Attack).Select(move => move.Skill.Id)),
                opening.Skill?.Id, opening.Skill == null ? (int?)null : opening.Level, opening.Skill?.MaxUses, firstNativeAttack, Join(free), longest,
                Join(pairs), Join(intrinsicPayoffs), Join(missingSetups), Join(lateSetups), Join(instance),
                Join(moves.Select(move => $"{move.Skill.Id}:{move.Skill.MaxUses}")),
                Join(moves.GroupBy(move => move.Skill.Category).OrderBy(group => group.Key).Select(group => $"{group.Key}:{group.Count()}")),
                Join(matching), Join(issues), Join(followups)
            });
        }

        private static bool HasAuthoredSetup(BattleSkill setup, BattleSkill payoff) =>
            payoff.Effects.ConsumesPoison && setup.Status == StatusKind.Poison ||
            payoff.Effects.Exploits != ElementalCondition.None && setup.Effects?.Applies == payoff.Effects.Exploits;

        private static bool BenefitsFromCondition(BattleSkill skill, ElementalCondition condition) => condition switch
        {
            ElementalCondition.Soaked => skill.Element == MapElement.Electric,
            ElementalCondition.Frostbite => skill.Behavior == SkillBehavior.Piercing,
            ElementalCondition.Rooted => skill.Kind == SkillKind.Direct,
            ElementalCondition.Mark => true,
            _ => false
        };

        private static int MovePoolSimilarity(HashSet<string> skills, string[] other)
        {
            int union = skills.Union(other, StringComparer.Ordinal).Count();
            return union == 0 ? 0 : 100 * skills.Intersect(other, StringComparer.Ordinal).Count() / union;
        }

        private static string Join<T>(IEnumerable<T> values) => string.Join(";", values);
    }
}
