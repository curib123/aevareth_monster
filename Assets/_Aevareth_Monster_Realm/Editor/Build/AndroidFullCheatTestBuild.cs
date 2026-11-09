using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>
    /// Dedicated, separate-package Android test build with fully unlocked disposable
    /// monster data. All generated Resources disappear when the build finishes.
    /// Call with Unity -batchmode -buildTarget Android -executeMethod.
    /// </summary>
    public static class AndroidFullCheatTestBuild
    {
        public const string PackageId = "com.aevareth.monster.fullcheat.test";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ResourcesFolder = Root + "Resources/AevarethTestData";
        private const string MonsterFolder = Root + "Data/Adventure/Monsters";
        private const string MapFolder = Root + "Data/Adventure/Maps";
        private const string StrikeId = "electric-lightning-strike";

        [Serializable] private sealed class MapPosition { public string mapId, nodeId; public int facing; }
        [Serializable] private sealed class MonsterExperience { public string monsterId; public int experience; }
        [Serializable] private sealed class SkillRecord { public string monsterId; public string[] skillIds; }
        [Serializable] private sealed class ProgressFixture
        {
            public int version = 14;
            public string currentMapId = "verdant-reach";
            public string activeMonsterId = "leafkit";
            public int coins = 9999999;
            public string[] capturedMonsterIds, seenMonsterIds, equippedMonsterIds;
            public MapPosition[] currentNodes;
            public MonsterExperience[] monsterExperience;
            public SkillRecord[] learnedSkills, equippedSkills;
        }

        [MenuItem("Tools/Aevareth/Testing/Build Full-Cheat Android Test APK (Batch Only)")]
        public static void Build()
        {
            if (!Application.isBatchMode ||
                Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION") != "skill_showcase")
                throw new InvalidOperationException(
                    "Run in batch mode with AEVARETH_TEST_SESSION=skill_showcase.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Launch Unity with -buildTarget Android.");
            if (Directory.Exists(ResourcesFolder))
                throw new InvalidOperationException(
                    "Leftover AevarethTestData Resources folder found. Inspect and remove it before building.");

            string appId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string product = PlayerSettings.productName;
            string oldFlag = Environment.GetEnvironmentVariable("AEVARETH_ANDROID_CHEAT_BUILD");
            try
            {
                Directory.CreateDirectory(ResourcesFolder);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                CreateTestSave();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
                PlayerSettings.productName = "Aevareth FULL CHEAT TEST";
                Environment.SetEnvironmentVariable("AEVARETH_ANDROID_CHEAT_BUILD", "1");
                AndroidPlaytestBuild.Build();
                Debug.Log("AEVARETH_FULL_CHEAT_TEST_APK_SUCCEEDED package=" + PackageId);
            }
            finally
            {
                Environment.SetEnvironmentVariable("AEVARETH_ANDROID_CHEAT_BUILD", oldFlag);
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, appId);
                PlayerSettings.productName = product;
                if (AssetDatabase.IsValidFolder(ResourcesFolder))
                    AssetDatabase.DeleteAsset(ResourcesFolder);
                else if (Directory.Exists(ResourcesFolder))
                    Directory.Delete(ResourcesFolder, true);
                AssetDatabase.Refresh();
            }
        }

        private static void CreateTestSave()
        {
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { MonsterFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();
            if (monsters.Length != 80 || monsters.Any(monster =>
                monster == null || string.IsNullOrEmpty(monster.Id)) ||
                monsters.Select(monster => monster.Id).Distinct().Count() != 80)
                throw new InvalidOperationException("Expected 80 unique monster families.");
            string[] firstFour = { "leafkit", "barkskip", "aquafin", "bramblekin" };
            if (firstFour.Any(id => !monsters.Any(m => m.Id == id)))
                throw new InvalidOperationException("A test starter monster is missing.");

            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { MapFolder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(map => map.Id, StringComparer.Ordinal).ToArray();
            if (maps.Length != 10 || maps.Any(map => map == null || map.Nodes == null ||
                !map.Nodes.Any(node => node != null && !string.IsNullOrEmpty(node.Id))))
                throw new InvalidOperationException("Expected ten worlds with valid starting nodes.");

            var skills = BattleSkills.All.Select(skill => skill.Id).ToArray();
            if (skills.Length != 8 || BattleSkills.Find(StrikeId) == null)
                throw new InvalidOperationException("Lightning Strike must be in the production skill catalog.");
            var fixture = new ProgressFixture
            {
                capturedMonsterIds = monsters.Select(m => m.Id).ToArray(),
                seenMonsterIds = monsters.Select(m => m.Id).ToArray(),
                equippedMonsterIds = firstFour,
                currentNodes = maps.Select(map => new MapPosition
                {
                    mapId = map.Id,
                    nodeId = map.Nodes.First(n => n != null && !string.IsNullOrEmpty(n.Id)).Id
                }).ToArray(),
                monsterExperience = monsters.Select(m => new MonsterExperience
                {
                    monsterId = m.Id, experience = MonsterGrowth.ExperienceForLevel(100)
                }).ToArray(),
                learnedSkills = monsters.Select(m => new SkillRecord
                {
                    monsterId = m.Id, skillIds = skills
                }).ToArray(),
                equippedSkills = monsters.Select((m, i) => new SkillRecord
                {
                    monsterId = m.Id,
                    skillIds = firstFour.Take(3).Contains(m.Id)
                        ? new[] { StrikeId, "electric-lightning-dash", "grass-leaf-dart", "grass-root-aegis" }
                        : Enumerable.Range(0, 4).Select(offset => skills[(i + offset) % skills.Length]).ToArray()
                }).ToArray()
            };

            File.WriteAllText(ResourcesFolder + "/world-progress.json", JsonUtility.ToJson(fixture, true));
            new JourneyProfileStore(ResourcesFolder + "/journey-profile.json").Save(
                new JourneyProfile("wanderer", "leafkit", "Full Cheat Tester", 20,
                    JourneyOnboardingStage.Complete));
            var validation = new WorldSession(ResourcesFolder + "/world-progress.json");
            if (validation.LoadedSaveVersion != 14 ||
                validation.Progress.CapturedMonsterIds.Count != 80 ||
                validation.Progress.EquippedMonsterIds.Count != 4)
                throw new InvalidOperationException("Full cheat test save validation failed: " + validation.LastError);
        }
    }
}
