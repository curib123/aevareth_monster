using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit export of disposable device saves; never runs in the player.</summary>
    public static class GrassSkillPlaytestData
    {
        public static readonly string[] Monsters = { "leafkit", "barkskip", "bramblekin" };
        public static readonly string[] Skills = { "grass-leaf-dart", "electric-lightning-dash", "grass-seed-lance" };
        public static readonly string[] SupportSkills = { "grass-grove-focus", "grass-root-aegis", "grass-thornbind" };

        public static void Build()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a scoped batch Editor for the isolated skill test APK.");
            Export();
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string product = PlayerSettings.productName;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.aevareth.monster.skilltest");
                PlayerSettings.productName = "Aevareth Skill Test";
                AndroidPlaytestBuild.Build();
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, identifier);
                PlayerSettings.productName = product;
            }
        }

        public static void Export()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a scoped batch Editor for playtest data.");
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "GrassSkillDeviceSave");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PLAYTEST_DATA");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_PLAYTEST_DATA to a new export directory.");
            output = Path.GetFullPath(output);
            if (Directory.Exists(output) || File.Exists(output) ||
                (output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The export must use a new directory outside Assets.");
            Create(directory);
            Directory.CreateDirectory(output);
            foreach (string name in new[] { "journey-profile.json", "world-progress.json" })
                File.Copy(Path.Combine(directory, name), Path.Combine(output, name));
            Debug.Log("GRASS_PLAYTEST_DATA " + output);
        }

        public static void Create(string directory)
        {
            if (!JourneySavePaths.IsTestSession) throw new InvalidOperationException("A test session is required.");
            string path = Path.GetFullPath(directory);
            string scope = Path.GetFullPath(JourneySavePaths.DirectoryPath) + Path.DirectorySeparatorChar;
            if (!path.StartsWith(scope, StringComparison.OrdinalIgnoreCase) || Directory.Exists(path))
                throw new InvalidOperationException("Choose a new directory inside this Editor test session.");
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(map => map.Id).ToArray();
            if (maps.Length != 10) throw new InvalidOperationException("Expected the ten canonical worlds.");
            var data = new DeviceProgress
            {
                currentNodes = maps.Select(map => new Position { mapId = map.Id, nodeId = map.Nodes[0].Id }).ToArray(),
                monsterExperience = Monsters.Select(id => new Experience { monsterId = id, experience = MonsterGrowth.MaxExperience }).ToArray(),
                equippedSkills = Monsters.Select((id, index) => new Equipment { monsterId = id, skillIds = Skills.Concat(new[] { SupportSkills[index] }).ToArray() }).ToArray()
            };
            Directory.CreateDirectory(path);
            string worldPath = Path.Combine(path, "world-progress.json");
            File.WriteAllText(worldPath, JsonUtility.ToJson(data, true));
            var session = new WorldSession(worldPath);
            if (session.LastError.Length > 0) throw new InvalidOperationException(session.LastError);
            var catalog = Monsters.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + id + ".asset")).ToArray();
            foreach (var monster in catalog)
                for (int slot = 0; slot < Skills.Length; slot++)
                    if (session.Progress.GetEquippedSkills(monster)[slot]?.Id != Skills[slot])
                        throw new InvalidOperationException("The requested skill is not eligible for " + monster.Id);
            if (maps.Any(map => !session.IsWorldUnlocked(map)) || !session.Save())
                throw new InvalidOperationException("Playtest world unlock/save validation failed.");
            new JourneyProfileStore(Path.Combine(path, "journey-profile.json")).Save(
                new JourneyProfile("wanderer", "leafkit", "Grass Skill Test", 20, JourneyOnboardingStage.Complete));
        }

        [Serializable] private sealed class DeviceProgress
        {
            public int version = 14;
            public string currentMapId = "verdant-reach", activeMonsterId = "leafkit";
            public string[] capturedMonsterIds = Monsters, equippedMonsterIds = Monsters;
            public int coins = 1000000;
            public Position[] currentNodes;
            public Experience[] monsterExperience;
            public Equipment[] equippedSkills;
        }
        [Serializable] private sealed class Position { public string mapId, nodeId; public int facing = 0; }
        [Serializable] private sealed class Experience { public string monsterId; public int experience; }
        [Serializable] private sealed class Equipment { public string monsterId; public string[] skillIds; }
    }
}
