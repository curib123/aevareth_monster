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
        public static readonly string[][] EquippedLoadouts =
        {
            new[] { "grass-leaf-dart", "grass-seed-lance", "grass-thornbind", "grass-thornspire-barrage" },
            new[] { "grass-leaf-dart", "grass-seed-lance", "grass-bramblequake-stomp", "grass-root-aegis" },
            new[] { "grass-leaf-dart", "grass-thornspire-barrage", "grass-rootfist-barrage", "grass-thornbind" }
        };

        public static void Build()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a scoped batch Editor for the isolated skill test APK.");
            Export();
            AndroidPlaytestBuild.BuildIsolated("com.aevareth.monster.skilltest", "Aevareth Skill Test");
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
            if (maps.Length != PlatformerCourseAudit.WorldIds.Length) throw new InvalidOperationException("Expected every registered Atlas world.");
            var monsters = Monsters.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + id + ".asset")).ToArray();
            for (int index = 0; index < monsters.Length; index++)
            {
                var monster = monsters[index];
                if (monster == null || monster.Id != Monsters[index] || monster.IsRetired ||
                    EquippedLoadouts[index].Length != 4 ||
                    EquippedLoadouts[index].Distinct(StringComparer.Ordinal).Count() != 4 ||
                    EquippedLoadouts[index].Any(id => !SkillLearning.Eligible(BattleSkills.Find(id), monster,
                        MonsterGrowth.MaxLevel, MonsterStats.For(monster, MonsterGrowth.MaxLevel))))
                    throw new InvalidOperationException("The requested loadout is invalid for " + Monsters[index]);
            }
            var data = new DeviceProgress
            {
                storyFlags = MonsterSkillShowcaseCheatData.PreviewAccessFlags(maps),
                currentNodes = maps.Select(map => new Position { mapId = map.Id, nodeId = map.Nodes[0].Id }).ToArray(),
                monsterExperience = Monsters.Select(id => new Experience { monsterId = id, experience = MonsterGrowth.MaxExperience }).ToArray(),
                equippedSkills = Monsters.Select((id, index) => new Equipment { monsterId = id, skillIds = EquippedLoadouts[index] }).ToArray()
            };
            Directory.CreateDirectory(path);
            string worldPath = Path.Combine(path, "world-progress.json");
            File.WriteAllText(worldPath, JsonUtility.ToJson(data, true));
            var session = new WorldSession(worldPath);
            if (session.LastError.Length > 0) throw new InvalidOperationException(session.LastError);
            for (int index = 0; index < monsters.Length; index++)
                if (!session.Progress.GetEquippedSkills(monsters[index]).Select(skill => skill?.Id)
                    .SequenceEqual(EquippedLoadouts[index]))
                    throw new InvalidOperationException("Could not restore the loadout for " + monsters[index].Id);
            if (maps.Any(map => !session.IsWorldUnlocked(map)) || !session.Save())
                throw new InvalidOperationException("Playtest world unlock/save validation failed.");
            new JourneyProfileStore(Path.Combine(path, "journey-profile.json")).Save(
                new JourneyProfile("wanderer", "leafkit", "Grass Skill Test", 20, JourneyOnboardingStage.Complete));
        }

        [Serializable] private sealed class DeviceProgress
        {
            public int version = WorldSession.CurrentSaveVersion;
            public string currentMapId = "verdant-reach", activeMonsterId = "leafkit";
            public string[] capturedMonsterIds = Monsters, equippedMonsterIds = Monsters;
            public int coins = 1000000;
            public string[] storyFlags;
            public Position[] currentNodes;
            public Experience[] monsterExperience;
            public Equipment[] equippedSkills;
        }
        [Serializable] private sealed class Position { public string mapId, nodeId; public int facing = 0; }
        [Serializable] private sealed class Experience { public string monsterId; public int experience; }
        [Serializable] private sealed class Equipment { public string monsterId; public string[] skillIds; }
    }
}
