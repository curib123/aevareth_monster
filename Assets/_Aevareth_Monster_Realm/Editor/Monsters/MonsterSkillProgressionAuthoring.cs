using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit Editor tools for authored family skill progressions.</summary>
    public static class MonsterSkillProgressionAuthoring
    {
        private const string MonsterDirectory = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";
        private static readonly string[] NativeStarterIds =
        {
            "wood-acorn-knock", "wood-bough-lever", "wood-sapwood-mend", "wood-woven-bark", "wood-briar-tangle",
            "metal-rivet-cast", "metal-seam-wedge", "metal-anneal-crack", "metal-plate-latch", "metal-tempered-focus",
            "glass-razor-refract", "glass-sliver-step", "glass-hairline-trace", "glass-mirror-petals", "glass-clear-facet",
            "crystal-lattice-spear", "crystal-cleavage-step", "crystal-facet-alignment", "crystal-geode-shell", "crystal-fracture-mark",
            "tech-pulse-jammer", "tech-servo-feint", "tech-offset-scan", "tech-partition-field", "tech-clock-sync",
            "terra-bedrock-stance", "dragonic-scale-temper", "mythic-storyweave"
        };

        public static IReadOnlyList<string> NativeStarterSkillIds { get; } = Array.AsReadOnly(NativeStarterIds);

        public static string[] For(MonsterDefinition monster)
        {
            if(monster==null)throw new ArgumentNullException(nameof(monster));
            var ids=BattleSkills.All.Select(skill=>skill.Id).ToArray();
            if(monster.Element==MapElement.Water)
            {
                string water=ids[7];
                Array.Copy(ids,0,ids,1,7);
                ids[0]=water;
            }
            return ids;
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Skill Progressions")]
        [MenuItem("Tools/Aevareth/Skills/Apply Eight-Skill Prototype Progressions")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var guids=AssetDatabase.FindAssets("t:MonsterDefinition", new[]{MonsterDirectory});
            if(guids.Length!=80)throw new InvalidOperationException("Expected 80 monster families.");
            foreach(string guid in guids)
            {
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if(monster==null)throw new InvalidOperationException("Missing monster asset.");
                var selected=For(monster);
                if(selected.Length!=8 || selected.Distinct().Count()!=8 ||
                    selected.Any(id=>!BattleSkills.IsAvailable(id)))
                    throw new InvalidOperationException("Invalid eight-skill progression.");
                if(monster.SkillProgression.SequenceEqual(selected))continue;
                Undo.RecordObject(monster,"Apply Eight Authored Skills");
                monster.SkillProgression=selected;
                EditorUtility.SetDirty(monster);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Skills/Assign Native Starter Skills")]
        public static void AuthorNativeStarterSkills()
        {
            string selection = Environment.GetEnvironmentVariable("AEVARETH_NATIVE_STARTER_SKILLS");
            string[] ids = string.IsNullOrWhiteSpace(selection) ? NativeStarterIds : SelectedSkillIds(selection);
            if (ids.Any(id => !NativeStarterIds.Contains(id)))
                throw new InvalidOperationException("Select only reviewed native starter ids in AEVARETH_NATIVE_STARTER_SKILLS.");
            AuthorNativeSkills(ids);
        }

        [MenuItem("Tools/Aevareth/Skills/Assign Native Expansion Skills")]
        public static void AuthorNativeExpansionSkills()
        {
            string selection = Environment.GetEnvironmentVariable("AEVARETH_NATIVE_EXPANSION_SKILLS");
            if (string.IsNullOrWhiteSpace(selection))
                throw new InvalidOperationException("Select the published skill IDs in AEVARETH_NATIVE_EXPANSION_SKILLS.");
            AuthorNativeSkills(SelectedSkillIds(selection));
        }

        private static string[] SelectedSkillIds(string selection) =>
            selection.Split(',').Select(id => id.Trim()).Distinct(StringComparer.Ordinal).ToArray();

        private static void AuthorNativeSkills(string[] ids)
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skills = ids.Select(BattleSkills.Find).ToArray();
            if (skills.Any(skill => skill == null || skill.Readiness == SkillReadiness.ReadyForVisualProduction))
                throw new InvalidOperationException("Publish the selected skills before assigning them.");

            var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { MonsterDirectory })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(monster => monster != null && !monster.IsRetired).ToArray();
            var familiesByElement = families.ToLookup(monster => monster.Element);
            var drafts = new List<(MonsterDefinition family, string[] ids, int[] levels)>();
            foreach (var group in skills.GroupBy(skill => skill.Element))
            {
                if (!familiesByElement.Contains(group.Key))
                    throw new InvalidOperationException("No active family for the " + group.Key + " native starters.");
                var additions = group.ToArray();
                foreach (var family in familiesByElement[group.Key])
                {
                    var draft = AddNativeSkills(family, additions);
                    if (!family.SkillProgression.SequenceEqual(draft.ids))
                        drafts.Add((family, draft.ids, draft.levels));
                }
            }

            // Validate every family before writing, so a full learnset cannot leave a partial assignment.
            foreach (var draft in drafts)
                ElementalLearnsetAuthoring.Write(draft.family, draft.ids, draft.levels);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_NATIVE_STARTER_LEARNSETS: " + skills.Length + " selected skills, " + drafts.Count + " family assets updated.");
        }

        public static (string[] ids, int[] levels) AddNativeSkills(MonsterDefinition family, IReadOnlyList<BattleSkill> additions)
        {
            if (family == null) throw new ArgumentNullException(nameof(family));
            if (additions == null) throw new ArgumentNullException(nameof(additions));
            if (additions.Any(skill => skill == null || skill.Element != family.Element ||
                BattleSkills.Find(skill.Id) != skill))
                throw new ArgumentException("Only a published regular skill of the family's element can be added.", nameof(additions));
            var ids = family.SkillProgression ?? Array.Empty<string>();
            var levels = family.SkillUnlockLevels is { Length: > 0 } ? family.SkillUnlockLevels :
                Enumerable.Range(0, ids.Length).Select(index => index == 0 ? 1 : index * 5).ToArray();
            if (ids.Length != levels.Length || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
                ids.Any(id => BattleSkills.Find(id) == null) ||
                (levels.Length > 0 && levels[0] != 1) || !levels.SequenceEqual(levels.OrderBy(level => level)) ||
                levels.Distinct().Count() != levels.Length ||
                levels.Any(level => level < 1 || level > MonsterGrowth.MaxLevel || (level != 1 && level % 5 != 0)))
                throw new InvalidOperationException(family.Id + " has invalid authored skill milestones.");

            var missing = additions.Where(skill => !ids.Contains(skill.Id)).Distinct()
                .OrderBy(skill => skill.UnlockLevel).ThenBy(skill => skill.Id, StringComparer.Ordinal).ToArray();
            if (ids.Length + missing.Length > SkillLearning.MaximumAutomaticSkills)
                throw new InvalidOperationException(family.Id + " has too few free skill milestones.");

            var progression = new SortedDictionary<int, string>();
            for (int i = 0; i < ids.Length; i++)
                progression.Add(levels[i], ids[i]);

            var available = new[] { 1 }.Concat(Enumerable.Range(1, MonsterGrowth.MaxLevel / 5).Select(index => index * 5))
                .Where(level => !progression.ContainsKey(level)).ToList();
            foreach (var skill in missing)
            {
                int next = available.FindIndex(level => level >= skill.UnlockLevel);
                int index = next < 0 ? 0 : next;
                progression.Add(available[index], skill.Id);
                available.RemoveAt(index);
            }
            return (progression.Values.ToArray(), progression.Keys.ToArray());
        }
    }
}
