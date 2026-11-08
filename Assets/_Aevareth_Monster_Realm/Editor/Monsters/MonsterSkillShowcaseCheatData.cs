using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Editor-only cheat data for the eight hand-authored skill presentations.
    /// Uses the actual monster skill progressions and four-slot equipment limits.
    /// Never writes to a player's default save directory.
    /// </summary>
    public static class MonsterSkillShowcaseCheatData
    {
        public const int TestLevel = 100;
        private const string MonsterFolder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
        private const string SkillFolder = "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/";

        public static readonly string[] CompletedSkillIds =
        {
            "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis",
            "grass-thornbind", "grass-verdant-surge", "grass-seed-lance", "water-pressure-needle"
        };

        public static readonly string[] TestMonsterIds = { "leafkit", "barkskip", "aquafin" };

        // Keep the original eight-skill loadouts in normal Unity sessions.
        // Only AEVARETH_TEST_SESSION=skill_showcase equips the ninth experimental
        // Lightning Strike on all three companions, one of four slots each.
        public static readonly string[][] EquippedLoadouts = BattleSkills.LightningStrikeTestSession
            ? new[]
            {
                new[] { "electric-lightning-strike", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis" },
                new[] { "grass-thornbind", "grass-verdant-surge", "grass-seed-lance", "electric-lightning-strike" },
                new[] { "water-pressure-needle", "grass-leaf-dart", "electric-lightning-dash", "electric-lightning-strike" }
            }
            : new[]
            {
                new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis" },
                new[] { "grass-thornbind", "grass-verdant-surge", "grass-seed-lance", "grass-leaf-dart" },
                new[] { "water-pressure-needle", "grass-leaf-dart", "electric-lightning-dash", "grass-root-aegis" }
            };

        public static readonly string[] Labels = BattleSkills.LightningStrikeTestSession
            ? new[]
            {
                "Leafkit — Lightning Strike, Lightning Dash, Grove Focus, Root Aegis",
                "Barkskip — Thornbind, Verdant Surge, Seed Lance, Lightning Strike",
                "Aquafin — Pressure Needle, Leaf Dart, Lightning Dash, Lightning Strike"
            }
            : new[]
            {
                "Leafkit — Leaf Dart, Lightning Dash, Grove Focus, Root Aegis",
                "Barkskip — Thornbind, Verdant Surge, Seed Lance, Leaf Dart",
                "Aquafin — Pressure Needle, Leaf Dart, Lightning Dash, Root Aegis"
            };

        [Serializable] private sealed class ExperienceRecord { public string monsterId; public int experience; }
        [Serializable] private sealed class SkillRecord { public string monsterId; public string[] skillIds; }
        [Serializable] private sealed class WorldPosition { public string mapId, nodeId; }

        [Serializable]
        private sealed class WorldFixture
        {
            public int version = 14;
            public string currentMapId = "verdant-reach";
            public int coins = 100000;
            public string activeMonsterId = "leafkit";
            public string[] capturedMonsterIds;
            public string[] seenMonsterIds;
            public string[] equippedMonsterIds;
            public WorldPosition[] currentNodes;
            public ExperienceRecord[] monsterExperience;
            public SkillRecord[] learnedSkills;
            public SkillRecord[] equippedSkills;
        }

        public static MonsterDefinition LoadMonster(int slot)
        {
            if (slot < 0 || slot >= TestMonsterIds.Length) throw new ArgumentOutOfRangeException(nameof(slot));
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterFolder + TestMonsterIds[slot] + ".asset");
            if (monster == null || monster.Id != TestMonsterIds[slot])
                throw new InvalidOperationException("Missing skill showcase monster " + TestMonsterIds[slot]);
            return monster;
        }

        public static BattleSkill[] Loadout(int slot)
        {
            MonsterDefinition monster = LoadMonster(slot);
            var stats = MonsterStats.For(monster, TestLevel);
            var skills = EquippedLoadouts[slot].Select(id => BattleSkills.Find(id)).ToArray();
            if (skills.Length != 4 || skills.Any(skill => skill == null) ||
                skills.Select(skill => skill.Id).Distinct(StringComparer.Ordinal).Count() != 4 ||
                skills.Any(skill => !SkillLearning.Eligible(skill, monster, TestLevel, stats)))
                throw new InvalidOperationException("Invalid four-skill test loadout for " + monster.DisplayName);
            return skills;
        }

        public static string BuildFixtureJson()
        {
            if (CompletedSkillIds.Distinct(StringComparer.Ordinal).Count() != 8 ||
                CompletedSkillIds.Any(id => !EquippedLoadouts.SelectMany(x => x).Contains(id)))
                throw new InvalidOperationException("The test party must cover all eight original skills even with Lightning Strike equipped.");
            var monsters = Enumerable.Range(0, TestMonsterIds.Length).Select(LoadMonster).ToArray();
            foreach (int index in Enumerable.Range(0, monsters.Length)) Loadout(index);
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[]
                { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(map => map.Id, StringComparer.Ordinal).ToArray();
            if (maps.Length != 10 || maps.Any(map => map == null || map.Nodes == null ||
                !map.Nodes.Any(node => node != null && !string.IsNullOrWhiteSpace(node.Id))) ||
                maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != 10 ||
                !maps.Any(map => map.Id == "verdant-reach"))
                throw new InvalidOperationException("The skill test requires all ten canonical world entrances.");

            var data = new WorldFixture
            {
                // A visited starting location unlocks the atlas without claiming guardians,
                // completing quests, or changing production world progression.
                currentNodes = maps.Select(map => new WorldPosition
                {
                    mapId = map.Id,
                    nodeId = map.Nodes.First(node => node != null &&
                        !string.IsNullOrWhiteSpace(node.Id)).Id
                }).ToArray(),
                capturedMonsterIds = (string[])TestMonsterIds.Clone(),
                seenMonsterIds = (string[])TestMonsterIds.Clone(),
                equippedMonsterIds = (string[])TestMonsterIds.Clone(),
                monsterExperience = monsters.Select(monster => new ExperienceRecord
                {
                    monsterId = monster.Id,
                    experience = MonsterGrowth.ExperienceForLevel(TestLevel)
                }).ToArray(),
                learnedSkills = monsters.Select(monster => new SkillRecord
                {
                    monsterId = monster.Id,
                    skillIds = SkillLearning.Progression(monster).Select(skill => skill.Id).ToArray()
                }).ToArray(),
                equippedSkills = monsters.Select((monster, index) => new SkillRecord
                {
                    monsterId = monster.Id,
                    skillIds = EquippedLoadouts[index].ToArray()
                }).ToArray()
            };
            return JsonUtility.ToJson(data, true);
        }

        /// <summary>Authoring check: each named skill must have the intended saved sequence.</summary>
        public static string[] MissingAuthoredSequences()
        {
            var ids = BattleSkills.LightningStrikeTestSession
                ? CompletedSkillIds.Concat(new[] { "electric-lightning-strike" })
                : CompletedSkillIds.AsEnumerable();
            return ids.Where(id =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkillFolder + id + ".prefab");
                var presentation = prefab != null ? prefab.GetComponent<BattleSkillPresentation>() : null;
                return presentation == null || presentation.SkillId != id ||
                       presentation.AuthoredSequence == null;
            }).ToArray();
        }

        [MenuItem("Tools/Aevareth/Testing/Install Three-Monster Lightning Strike Test")]
        public static void InstallLightningStrikeTest() => InstallIntoIsolatedSession();

        [MenuItem("Tools/Aevareth/Testing/Install Eight Skill Cheat Data (Test Session Only)")]
        public static void InstallIntoIsolatedSession()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Skill showcase", "Exit Play Mode first.", "OK");
                return;
            }
            if (!JourneySavePaths.IsTestSession)
            {
                EditorUtility.DisplayDialog("Isolated test session required",
                    "Restart the Unity Editor with AEVARETH_TEST_SESSION=skill_showcase set in the process environment. " +
                    "The normal player save is deliberately never overwritten.", "OK");
                return;
            }
            string[] missing = MissingAuthoredSequences();
            if (missing.Length > 0)
            {
                EditorUtility.DisplayDialog("Incomplete skill presentations",
                    "These listed skills do not have an authored sequence:\n" + string.Join("\n", missing) +
                    "\nNo test progress was installed.", "OK");
                return;
            }
            string json = BuildFixtureJson();
            if ((File.Exists(JourneySavePaths.WorldPath) || File.Exists(JourneySavePaths.ProfilePath)) &&
                !EditorUtility.DisplayDialog("Replace isolated test progress?",
                    "Replace only the test session's profile and progress in:\n" +
                    JourneySavePaths.DirectoryPath + "\nNormal saves are unaffected.",
                    "Replace test data", "Cancel"))
                return;
            Directory.CreateDirectory(JourneySavePaths.DirectoryPath);
            // Back up any existing test data before replacing it.
            foreach (string existing in new[] { JourneySavePaths.WorldPath, JourneySavePaths.ProfilePath })
                if (File.Exists(existing)) File.Copy(existing, existing + ".backup-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff"), true);
            File.WriteAllText(JourneySavePaths.WorldPath, json);
            new JourneyProfileStore(JourneySavePaths.ProfilePath).Save(
                new JourneyProfile("wanderer", "leafkit", "Skill Tester", 20, JourneyOnboardingStage.Complete));
            var loaded = new WorldSession(JourneySavePaths.WorldPath);
            if (loaded.LoadedSaveVersion != 14 || loaded.Progress.EquippedMonsterIds.Count != 3 ||
                AssetDatabase.FindAssets("t:MapDefinition", new[]
                    { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Any(map => !loaded.IsWorldUnlocked(map)))
                throw new InvalidOperationException("The isolated skill/map cheat fixture could not be loaded.");
            EditorUtility.DisplayDialog("Skill Showcase Ready",
                (BattleSkills.LightningStrikeTestSession
                    ? "Leafkit, Barkskip and Aquafin each have Lightning Strike in their four equipped slots. "
                    : "Three skill-test companions are equipped with the original eight skills. ") +
                "All ten unlocked world entrances were installed in the isolated test session. " +
                "Press Play from Home to inspect the Atlas and test the equipped moves.",
                "OK");
        }
    }
}
