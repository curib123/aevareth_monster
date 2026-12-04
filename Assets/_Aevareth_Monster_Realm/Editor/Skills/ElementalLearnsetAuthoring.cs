using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, idempotent migration of every MonsterDefinition.SkillProgression to the hybrid elemental learnset
    /// (<see cref="ElementalLearnsets"/>): the four opening moves stay, own-element skills follow, the others keep their order.
    /// It only reorders the existing authored entries; skill ids, monster ids and the save format are unchanged. Saved
    /// equipment is never rewritten: a move that becomes locked for a monster's current level uses the existing runtime
    /// fallback until the monster reaches its new slot. See docs/battle-skills.md (Elemental learnsets).
    /// </summary>
    public static class ElementalLearnsetAuthoring
    {
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";
        private static readonly (MapElement Element, string SkillId)[] CompletedSupportAssignments =
        {
            (MapElement.Air, "air-eagle-eye"),
            (MapElement.Electric, "electric-static-interference"),
            (MapElement.Fire, "fire-kiln-heart"),
            (MapElement.Ice, "ice-permafrost-seal"),
            (MapElement.Water, "water-restoring-current"),
            (MapElement.Dark, "dark-hollow-curse"),
            (MapElement.Psychic, "psychic-lucid-focus")
        };
        [Serializable] private sealed class Plan { public Family[] monsters; }
        [Serializable] private sealed class Family { public string monsterId; public string[] skills; public int[] levels; }

        public static void RandomizeCrossElementChoices()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!int.TryParse(Environment.GetEnvironmentVariable("AEVARETH_ARSENAL_SEED"), out int seed))
                throw new InvalidOperationException("Set AEVARETH_ARSENAL_SEED to the reviewed authoring seed.");
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Monsters })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(monster => monster != null && !monster.IsRetired).ToArray();
            // Validate the complete draft before mutating any asset.
            var drafts = monsters.Select(m => ElementalLearnsets.Randomize(m,seed)).ToArray();
            for (int m = 0; m < monsters.Length; m++)
            {
                Write(monsters[m], drafts[m], BuildUnlockLevels(drafts[m].Length));
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_MIXED_ARSENALS: " + monsters.Length + " native-priority seeded family drafts saved.");
        }

        /// <summary>Apply reviewed family choices, never a catalog-wide automatic arsenal. Writes only the two Inspector arrays.</summary>
        public static void AuthorReviewedPlan()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string path = Environment.GetEnvironmentVariable("AEVARETH_LEARNSET_PLAN");
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("Set AEVARETH_LEARNSET_PLAN to the reviewed family plan JSON.");
            var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(path));
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Monsters })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToDictionary(m => m.Id);
            if (plan?.monsters == null || plan.monsters.Length != monsters.Count ||
                plan.monsters.Select(f => f.monsterId).Distinct().Count() != monsters.Count)
                throw new InvalidOperationException("Review exactly one arsenal per existing family.");
            foreach (var family in plan.monsters)
            {
                if (!monsters.TryGetValue(family.monsterId, out var monster) || family.skills == null || family.levels == null ||
                    family.skills.Length < 4 || family.skills.Length > SkillLearning.MaximumAutomaticSkills ||
                    family.skills.Length != family.levels.Length || !ElementalLearnsets.IsOrdered(monster.Element, family.skills) ||
                    family.skills.Any(id => !BattleSkills.IsAvailable(id)) || !BattleSkills.Find(family.skills[0]).DealsDamage ||
                    family.levels[0] != 1 || family.levels.Distinct().Count() != family.levels.Length ||
                    !family.levels.SequenceEqual(family.levels.OrderBy(n => n)) ||
                    family.levels.Any(n => n < 1 || n > 100 || n > 1 && n % 5 != 0))
                    throw new InvalidOperationException("Invalid reviewed arsenal: " + family.monsterId);
            }
            foreach (var family in plan.monsters)
            {
                var monster = monsters[family.monsterId];
                if (monster.SkillProgression.SequenceEqual(family.skills) && monster.SkillUnlockLevels.SequenceEqual(family.levels)) continue;
                Write(monster, family.skills, family.levels);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_REVIEWED_ARSENALS: " + monsters.Count + " element-exclusive family arsenals saved.");
        }

        [MenuItem("Tools/Aevareth/Skills/Order Elemental Learnsets")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            int changed = 0, total = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Monsters }))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (monster == null) continue;
                total++;
                string[] ordered = ElementalLearnsets.Order(monster.Element, monster.SkillProgression);
                // A pure reorder: never drop, duplicate or invent an authored entry during this migration.
                if (ordered.Length != monster.SkillProgression.Length || !ordered.OrderBy(id => id, StringComparer.Ordinal)
                        .SequenceEqual(monster.SkillProgression.OrderBy(id => id, StringComparer.Ordinal)))
                    throw new InvalidOperationException(monster.Id + " would lose authored entries; resolve its progression first.");
                if (monster.SkillProgression.SequenceEqual(ordered)) continue;
                Write(monster, ordered);
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_ELEMENTAL_LEARNSETS: " + changed + " of " + total + " monster progressions reordered.");
        }

        /// <summary>
        /// Explicit reviewed admission of the seven completed support skills. Each support is assigned to native families
        /// of its own element only; this is intentionally separate from visual promotion and never fills every catalog slot.
        /// </summary>
        [MenuItem("Tools/Aevareth/Skills/Assign Completed Support Skills To Native Learnsets")]
        public static void AuthorCompletedSupportSkills()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var assignments = CompletedSupportAssignments.ToDictionary(pair => pair.Element, pair => pair.SkillId);
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Monsters })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(monster => monster != null).ToArray();
            int changed = 0, added = 0;
            foreach (var monster in monsters)
            {
                if (!assignments.TryGetValue(monster.Element, out string skillId)) continue;
                var skill = BattleSkills.Find(skillId);
                if (skill == null || skill.Element != monster.Element || !BattleSkills.IsAvailable(skillId))
                    throw new InvalidOperationException("Completed support is not a promoted native skill: " + skillId);
                string[] progression = ElementalLearnsets.Add(monster.Element, monster.SkillProgression, skillId);
                if (!progression.Contains(skillId)) throw new InvalidOperationException("No learnset slot for " + monster.Id + ".");
                if (monster.SkillProgression.Contains(skillId))
                {
                    if (monster.SkillProgression.SequenceEqual(progression) &&
                        monster.SkillUnlockLevels.SequenceEqual(BuildUnlockLevels(progression.Length))) continue;
                }
                else added++;
                Write(monster, progression, BuildUnlockLevels(progression.Length));
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_COMPLETED_SUPPORT_LEARNSETS: assigned " + added + " native support entries across " +
                changed + " family assets.");
        }

        internal static int[] BuildUnlockLevels(int length)
        {
            if (length < 1 || length > SkillLearning.MaximumAutomaticSkills)
                throw new ArgumentOutOfRangeException(nameof(length));
            var levels = new int[length];
            for (int i = 0; i < levels.Length; i++)
                levels[i] = i == 0 ? 1 : i < 4 ? i * 5 :
                    20 + (int)Math.Round((i - 3) * 16.0 / (levels.Length - 4)) * 5;
            return levels;
        }

        internal static void Write(MonsterDefinition monster, string[] progression, int[] levels = null)
        {
            var serialized = new SerializedObject(monster);
            var list = serialized.FindProperty("SkillProgression");
            list.arraySize = progression.Length;
            for (int i = 0; i < progression.Length; i++) list.GetArrayElementAtIndex(i).stringValue = progression[i];
            if (levels != null)
            {
                var unlocks = serialized.FindProperty("SkillUnlockLevels");
                unlocks.arraySize = levels.Length;
                for (int i = 0; i < levels.Length; i++) unlocks.GetArrayElementAtIndex(i).intValue = levels[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(monster);
        }
    }
}
