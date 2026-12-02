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
            "grass-leaf-dart", "electric-lightning-dash", "grass-grovebark-bulwark", "water-restoring-current",
            "grass-thornbind", "grass-seed-lance", "water-pressure-needle", "electric-lightning-strike"
        };

        public static readonly string[] TestMonsterIds = { "leafkit", "voltalet", "aquafin" };

        public static readonly string[][] EquippedLoadouts =
        {
            new[] { "grass-leaf-dart", "grass-grovebark-bulwark", "grass-thornbind", "grass-seed-lance" },
            new[] { "electric-lightning-strike", "electric-lightning-dash", "electric-static-interference", "electric-stormveil-surge" },
            new[] { "water-pressure-needle", "water-restoring-current", "water-riptide-lance", "water-tidal-hammerfin" }
        };

        [Serializable] private sealed class ExperienceRecord { public string monsterId; public int experience; }
        [Serializable] private sealed class SkillRecord { public string monsterId; public string[] skillIds; }
        [Serializable] private sealed class WorldPosition { public string mapId, nodeId; }

        [Serializable]
        private sealed class WorldFixture
        {
            public int version = WorldSession.CurrentSaveVersion;
            public string currentMapId = "verdant-reach";
            public int coins = 100000;
            public string activeMonsterId = "leafkit";
            public string[] capturedMonsterIds;
            public string[] seenMonsterIds;
            public string[] equippedMonsterIds;
            public string[] storyFlags;
            public WorldPosition[] currentNodes;
            public ExperienceRecord[] monsterExperience;
            public SkillRecord[] learnedSkills;
            public SkillRecord[] equippedSkills;
        }

        public static MonsterDefinition LoadMonster(int slot)
        {
            if (slot < 0 || slot >= TestMonsterIds.Length) throw new ArgumentOutOfRangeException(nameof(slot));
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(MonsterFolder + TestMonsterIds[slot] + ".asset");
            if (monster == null || monster.Id != TestMonsterIds[slot] || monster.IsRetired)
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
                throw new InvalidOperationException("The test party must cover all eight showcase skills.");
            var monsters = Enumerable.Range(0, TestMonsterIds.Length).Select(LoadMonster).ToArray();
            foreach (int index in Enumerable.Range(0, monsters.Length)) Loadout(index);
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[]
                { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(map => map.Id, StringComparer.Ordinal).ToArray();
            if (maps.Length != PlatformerCourseAudit.WorldIds.Length || maps.Any(map => map == null || map.Nodes == null ||
                !map.Nodes.Any(node => node != null && !string.IsNullOrWhiteSpace(node.Id))) ||
                maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != PlatformerCourseAudit.WorldIds.Length ||
                !maps.Any(map => map.Id == "verdant-reach"))
                throw new InvalidOperationException("The skill test requires every registered world entrance.");

            var data = new WorldFixture
            {
                storyFlags = PreviewAccessFlags(maps),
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

        // Reuse the access carried by migrated journey saves without claiming chapter completions.
        internal static string[] PreviewAccessFlags(IEnumerable<MapDefinition> maps) =>
            maps.Select(map => "campaign-legacy-access:" + map.Id).ToArray();

        /// <summary>Authoring check: each named skill must have the intended saved sequence.</summary>
        public static string[] MissingAuthoredSequences()
        {
            return CompletedSkillIds.Where(id =>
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
            if (loaded.LoadedSaveVersion != WorldSession.CurrentSaveVersion ||
                !loaded.Progress.EquippedMonsterIds.SequenceEqual(TestMonsterIds) ||
                AssetDatabase.FindAssets("t:MapDefinition", new[]
                    { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Any(map => !loaded.IsWorldUnlocked(map)))
                throw new InvalidOperationException("The isolated skill/map cheat fixture could not be loaded.");
            EditorUtility.DisplayDialog("Skill Showcase Ready",
                "The three test companions have eight showcase skills, including Lightning Strike. " +
                "The registered world entrances were installed in the isolated test session. " +
                "Press Play from Home to inspect the Atlas and test the equipped moves.",
                "OK");
        }
    }
}
