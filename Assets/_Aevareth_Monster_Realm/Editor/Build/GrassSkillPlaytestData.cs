using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit export of disposable device saves; never runs in the player.</summary>
    public static class GrassSkillPlaytestData
    {
        public static readonly string[] Monsters = { "leafkit", "barkskip", "bramblekin" };
        public static readonly string[] Skills = { "grass-leaf-dart", "grass-verdant-surge", "grass-seed-lance" };

        public static void Export()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a scoped batch Editor for playtest data.");
            string directory = Path.Combine(JourneySavePaths.DirectoryPath, "GrassSkillDeviceSave");
            Create(directory);
            Debug.Log("GRASS_PLAYTEST_DATA " + directory);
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
                equippedSkills = Monsters.Select(id => new Equipment { monsterId = id, skillIds = Skills.Concat(new[] { "" }).ToArray() }).ToArray()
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
            public int coins = 999999;
            public Position[] currentNodes;
            public Experience[] monsterExperience;
            public Equipment[] equippedSkills;
        }
        [Serializable] private sealed class Position { public string mapId, nodeId; public int facing = 0; }
        [Serializable] private sealed class Experience { public string monsterId; public int experience; }
        [Serializable] private sealed class Equipment { public string monsterId; public string[] skillIds; }
    }
}
