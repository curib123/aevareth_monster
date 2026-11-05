using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit read-only capture of the pre-migration definitions and Unity asset identities.</summary>
    public static class GameDataBaselineCapture
    {
        [Serializable] private sealed class AssetRecord { public string path, guid, json, sha256; }
        [Serializable] private sealed class SkillRecord
        {
            public string Id, DisplayName, Description;
            public MapElement Element;
            public SkillKind Kind;
            public StatusKind Status;
            public SkillBehavior Behavior;
            public int EnergyCost, MaxUses, PowerPercent, DurationTurns, DurationHits, CooldownTurns, UnlockLevel;
            public int MinimumOffence, MinimumDefence, MinimumEvolutionStage;
        }
        [Serializable] private sealed class StatRecord { public string id; public int level, hp, offence, defence; public float critical; }
        [Serializable] private sealed class Capture
        {
            public string unity;
            public AssetRecord[] assets;
            public SkillRecord[] skills;
            public StatRecord[] stats;
        }

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")))
                throw new InvalidOperationException("Capture from an idle batch Editor with an explicit AEVARETH_TEST_SESSION.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve dirty scenes before capturing definitions.");
            string[] types = { "MonsterDefinition", "MapDefinition", "RealmWorldStory", "RealmAdventureCatalog", "StoryDialogueCatalog", "CommerceCatalog", "GameBalance" };
            string[] paths = types.SelectMany(type => AssetDatabase.FindAssets("t:" + type, new[] { "Assets/_Aevareth_Monster_Realm" }))
                .Distinct().Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            var monsters = paths.Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(monster => monster != null).ToArray();
            var result = new Capture
            {
                unity = Application.unityVersion,
                assets = paths.Select(path => new AssetRecord { path = path, guid = AssetDatabase.AssetPathToGUID(path),
                    json = JsonUtility.ToJson(AssetDatabase.LoadMainAssetAtPath(path)), sha256 = Hash(File.ReadAllBytes(path)) }).ToArray(),
                skills = BattleSkills.All.Select(skill => new SkillRecord { Id = skill.Id, DisplayName = skill.DisplayName,
                    Description = skill.Description, Element = skill.Element, Kind = skill.Kind, Status = skill.Status,
                    Behavior = skill.Behavior, EnergyCost = skill.EnergyCost, MaxUses = skill.MaxUses, PowerPercent = skill.PowerPercent,
                    DurationTurns = skill.DurationTurns, DurationHits = skill.DurationHits, CooldownTurns = skill.CooldownTurns,
                    UnlockLevel = skill.UnlockLevel, MinimumOffence = skill.MinimumOffence, MinimumDefence = skill.MinimumDefence,
                    MinimumEvolutionStage = skill.MinimumEvolutionStage }).ToArray(),
                stats = monsters.SelectMany(monster => Enumerable.Range(1, MonsterGrowth.MaxLevel).Select(level =>
                {
                    var stats = MonsterStats.For(monster, level);
                    return new StatRecord { id = monster.Id, level = level, hp = stats.MaxHp, offence = stats.Offence,
                        defence = stats.Defence, critical = stats.CriticalChance };
                })).ToArray()
            };
            Directory.CreateDirectory("Logs/GameDataArchitecture");
            File.WriteAllText("Logs/GameDataArchitecture/baseline-definitions.json", JsonUtility.ToJson(result, true));
            Debug.Log($"Captured {result.assets.Length} definition assets, {result.skills.Length} skills and {result.stats.Length} stat results without changing assets.");
        }
        private static string Hash(byte[] bytes)
        { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant(); }
    }
}
