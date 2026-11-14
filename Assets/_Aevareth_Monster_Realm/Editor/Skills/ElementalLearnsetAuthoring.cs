using System;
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

        internal static void Write(MonsterDefinition monster, string[] progression)
        {
            var serialized = new SerializedObject(monster);
            var list = serialized.FindProperty("SkillProgression");
            list.arraySize = progression.Length;
            for (int i = 0; i < progression.Length; i++) list.GetArrayElementAtIndex(i).stringValue = progression[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(monster);
        }
    }
}
