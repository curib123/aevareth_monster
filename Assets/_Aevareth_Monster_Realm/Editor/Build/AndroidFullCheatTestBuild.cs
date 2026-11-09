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
        private const string Atlas = Root + "Art/VFX/LightningStrike/lightning-strike-atlas.png";
        private const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_electric-lightning-strike.png";
        private const string AudioRoot = Root + "Audio/Skills/V2/electric-lightning-strike-";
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
                AuthorLightningStrikePrefab();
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

            var skills = BattleSkills.All.Select(skill => skill.Id).Concat(new[] { StrikeId }).ToArray();
            if (skills.Length != 9 || BattleSkills.Find(StrikeId) == null)
                throw new InvalidOperationException("Enable the isolated skill_showcase session.");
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

        private static void AuthorLightningStrikePrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(Icon) == null)
                throw new InvalidOperationException("Import yellow Lightning Strike ZIP first: missing skill icon.");
            foreach (string phase in new[] { "charge", "release", "impact", "recovery" })
                if (AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") == null)
                    throw new InvalidOperationException("Import yellow Lightning Strike ZIP first: " + phase + " SFX missing.");
            var frames = ImportFrames(Atlas, "lightning-strike");
            if (frames.Length != 16) throw new InvalidOperationException("Lightning Strike must have 16 atlas frames.");

            string iconPath = ResourcesFolder + "/rune_electric-lightning-strike.png";
            AssetDatabase.CopyAsset(Icon, iconPath);
            AssetDatabase.ImportAsset(iconPath);
            string output = ResourcesFolder + "/" + StrikeId + ".prefab";
            var root = new GameObject("Lightning Strike Test Presentation",
                typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var sequence = root.AddComponent<SkillAuthoredSequence>();
                // Stationary caster; visible charging occurs ABOVE TARGET,
                // then a vertical strike lands and golden contact sparks fade.
                sequence.CasterAdvance = Curve(0, 0, 1, 0);
                sequence.CasterLift = Curve(0, 0, 1, 0);
                sequence.CasterLean = Curve(0, 0, 1, 0);
                sequence.CameraZoom = Curve(0, 1, .5f, 1.02f, .74f, 1.07f, 1, 1);
                sequence.CameraShake = Curve(0, 0, .69f, 0, .74f, 14, .84f, 4, 1, 0);
                sequence.Sprites = new[]
                {
                    Track(root, "Electric buildup overhead", frames.Take(6).ToArray(),
                        SkillAuthoredSequence.Anchor.Target, .02f, .49f,
                        new Vector2(430, 430), new Vector2(0, 260), 8, false, false,
                        Curve(0, .60f, 1, 1), Curve(0, 0, .24f, 1, 1, 1)),
                    Track(root, "Golden bolt descending", frames.Skip(6).Take(6).ToArray(),
                        SkillAuthoredSequence.Anchor.Target, .49f, .74f,
                        new Vector2(460, 630), new Vector2(0, 140), 18, false, false,
                        Curve(0, .82f, .6f, 1.12f, 1, 1),
                        Curve(0, 1, 1, 1)),
                    Track(root, "Lightning impact and recovery", frames.Skip(12).Take(4).ToArray(),
                        SkillAuthoredSequence.Anchor.Target, .74f, 1,
                        new Vector2(440, 410), Vector2.zero, 12, false, false,
                        Curve(0, 1.15f, 1, .95f), Curve(0, 1, .7f, .65f, 1, 0))
                };
                var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon);
                view.Configure(BattleSkills.Find(StrikeId), null, null, icon,
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "charge.wav"),
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "release.wav"),
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "impact.wav"),
                    2.6f,
                    // Reuse the original impact clip for blocked strikes until a
                    // dedicated fifth block SFX is authored.
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "impact.wav"),
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "recovery.wav"));
                view.ConfigureSequence(null, .10f, .49f, .74f, .86f, 1f, .05f);
                view.ConfigureAuthoredSequence(sequence);
                SkillPresentationPolishAuthoring.PolishLightningStrike(root, view);
                sequence.ResetEffect();
                if (PrefabUtility.SaveAsPrefabAsset(root, output) == null)
                    throw new InvalidOperationException("Failed to author the Lightning Strike test prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
