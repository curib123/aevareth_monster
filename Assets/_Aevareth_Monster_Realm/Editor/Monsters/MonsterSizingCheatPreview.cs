using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Editor-only, non-persistent monster sizing cheat. Shows the real saved scene
    /// presenters with a disposable progress fixture, never the player's WorldSession.
    /// </summary>
    public sealed class MonsterSizingCheatPreview : EditorWindow
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private MonsterDefinition[] _monsters = Array.Empty<MonsterDefinition>();
        private string[] _names = Array.Empty<string>();
        private string[] _showcaseLabels = Array.Empty<string>();
        private int _monsterIndex, _stageIndex;
        private SceneSetup[] _previousScenes;
        private Scene _previewScene;
        private bool _previewOpen;
        private string _fixturePath;

        private enum Screen { Home, MonsterView, Battle }

        [Serializable]
        private sealed class ExperienceEntry
        {
            public string monsterId;
            public int experience;
        }

        [Serializable]
        private sealed class CheatProgress
        {
            public int version = WorldSession.CurrentSaveVersion;
            public string currentMapId = "verdant-reach";
            public int coins = 100000;
            public string activeMonsterId;
            public string[] capturedMonsterIds;
            public string[] equippedMonsterIds;
            public string[] seenMonsterIds;
            public ExperienceEntry[] monsterExperience;
        }

        [MenuItem("Tools/Aevareth/Testing/Monster Size Cheat Preview")]
        public static void ShowWindow()
        {
            GetWindow<MonsterSizingCheatPreview>("Monster Size Cheat").Show();
        }

        private void OnEnable()
        {
            _monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(monster => monster != null && !monster.IsRemovedFromRoster && !string.IsNullOrEmpty(monster.Id))
                .OrderBy(monster => monster.Element).ThenBy(monster => monster.DisplayName, StringComparer.Ordinal)
                .ToArray();
            _names = _monsters.Select(monster =>
                monster.Element + " / " + monster.DisplayName).ToArray();
            _showcaseLabels = MonsterSkillShowcaseCheatData.TestMonsterIds.Select((id, slot) =>
            {
                var monster = _monsters.FirstOrDefault(item => item.Id == id);
                string name = monster != null
                    ? monster.GetFormName(monster.GetEvolutionStage(MonsterSkillShowcaseCheatData.TestLevel))
                    : "Companion";
                return name + " — " + string.Join(", ", MonsterSkillShowcaseCheatData.EquippedLoadouts[slot]
                    .Select(skillId => BattleSkills.Find(skillId)?.DisplayName ?? skillId));
            }).ToArray();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Preview only: cheats grant 100,000 coins, discovery, ownership and the selected evolution level " +
                "in an isolated Temp fixture. No real saves, assets, scenes or APK gameplay are modified.",
                MessageType.Info);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Exit Play Mode before running a presentation preview.", MessageType.Warning);
                return;
            }
            if (_monsters.Length == 0)
            {
                EditorGUILayout.HelpBox("No monster definitions were found.", MessageType.Error);
                if (GUILayout.Button("Reload monsters")) OnEnable();
                return;
            }
            _monsterIndex = Mathf.Clamp(_monsterIndex, 0, _monsters.Length - 1);
            EditorGUI.BeginChangeCheck();
            int selectedIndex = EditorGUILayout.Popup("Monster family", _monsterIndex, _names);
            if (EditorGUI.EndChangeCheck())
            {
                _monsterIndex = selectedIndex;
                _stageIndex = 0;
            }

            MonsterDefinition selected = _monsters[_monsterIndex];
            List<int> levels = AvailableStageLevels(selected);
            if (levels.Count == 0)
            {
                EditorGUILayout.HelpBox("This family has no valid evolution sprite.", MessageType.Error);
                return;
            }
            _stageIndex = Mathf.Clamp(_stageIndex, 0, levels.Count - 1);
            string[] stages = levels.Select(level =>
                "Stage " + selected.GetEvolutionStage(level) + " (Lv " + level + ")").ToArray();
            _stageIndex = EditorGUILayout.Popup("Evolution form", _stageIndex, stages);
            int previewLevel = levels[_stageIndex];

            EditorGUILayout.LabelField("Test level", previewLevel.ToString());
            EditorGUILayout.LabelField("Source sprite", selected.GetFrontForLevel(previewLevel)?.name ?? "(missing)");
            EditorGUILayout.Space();

            if (GUILayout.Button("Preview Home (cheat monster)")) Preview(Screen.Home, selected, previewLevel);
            if (GUILayout.Button("Preview Codex / Monster View")) Preview(Screen.MonsterView, selected, previewLevel);
            if (GUILayout.Button("Preview Battle World (both sides)")) Preview(Screen.Battle, selected, previewLevel);
            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("Eight Completed Skill Showcase", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Preview the eight authored skills across three level 100 loadouts with full uses.",
                MessageType.Info);
            for (int i = 0; i < _showcaseLabels.Length; i++)
            {
                int preset = i;
                if (GUILayout.Button("Preview: " + _showcaseLabels[i]))
                    PreviewShowcase(preset);
            }
            using (new EditorGUI.DisabledScope(!_previewOpen))
                if (GUILayout.Button("Close cheat preview and restore scenes")) RestorePreview();
            if (_previewOpen)
                EditorGUILayout.HelpBox("Inspect the Game tab. The opened preview scene is temporary: do NOT save it. " +
                                        "Use Close cheat preview to restore your original editor scenes.", MessageType.Warning);
        }

        /// <summary>Only stages that are actually obtainable in this family's gameplay data.</summary>
        public static List<int> AvailableStageLevels(MonsterDefinition monster)
        {
            var levels = new List<int>();
            if (monster == null) return levels;
            var seen = new HashSet<int>();
            for (int level = 1; level <= MonsterGrowth.MaxLevel; level++)
            {
                int stage = monster.GetEvolutionStage(level);
                if (stage < 1 || seen.Contains(stage) || monster.GetFrontForLevel(level) == null) continue;
                seen.Add(stage);
                levels.Add(level);
            }
            return levels;
        }

        /// <summary>Pure fixture generator for isolated tests; never touches production saves.</summary>
        public static string BuildFixtureJson(MonsterDefinition selected, int level)
        {
            if (selected == null || string.IsNullOrWhiteSpace(selected.Id))
                throw new ArgumentException("A valid monster is required.", nameof(selected));
            if (level < 1 || level > MonsterGrowth.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(level));
            string[] ids = new[] { "leafkit", "aquafin", "flampio", selected.Id }
                .Distinct(StringComparer.Ordinal).ToArray();
            var data = new CheatProgress
            {
                activeMonsterId = selected.Id,
                capturedMonsterIds = ids,
                equippedMonsterIds = ids,
                seenMonsterIds = ids,
                monsterExperience = ids.Select(id => new ExperienceEntry
                {
                    monsterId = id,
                    experience = MonsterGrowth.ExperienceForLevel(level)
                }).ToArray()
            };
            return JsonUtility.ToJson(data);
        }

        private void PreviewShowcase(int slot)
        {
            var monster = MonsterSkillShowcaseCheatData.LoadMonster(slot);
            var skills = MonsterSkillShowcaseCheatData.Loadout(slot);
            Preview(Screen.Battle, monster, MonsterSkillShowcaseCheatData.TestLevel, skills);
        }

        private void Preview(Screen screen, MonsterDefinition monster, int level,
            IReadOnlyList<BattleSkill> previewSkills = null)
        {
            if (_previewOpen) RestorePreview();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _previousScenes = EditorSceneManager.GetSceneManagerSetup();
            string scenePath = Root + (screen == Screen.Battle ? "Scenes/Battle/Battle.unity" : "Scenes/Home/Home.unity");
            try
            {
                _previewScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                _previewOpen = true;
                if (screen == Screen.Battle)
                {
                    if (previewSkills != null)
                    {
                        _fixturePath = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                            "Temp", "AevarethCheatSizing", Guid.NewGuid().ToString("N") + ".json");
                        Directory.CreateDirectory(Path.GetDirectoryName(_fixturePath));
                        File.WriteAllText(_fixturePath, MonsterSkillShowcaseCheatData.BuildFixtureJson());
                        var testWorld = new WorldSession(_fixturePath);
                        if (testWorld.LoadedSaveVersion != 14)
                            throw new InvalidOperationException("The eight-skill cheat data did not load: " + testWorld.LastError);
                    }
                    PreviewBattle(monster, level, previewSkills);
                }
                else
                    PreviewHomeOrCodex(monster, level, screen == Screen.MonsterView);
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
                Debug.Log("MONSTER_SIZE_CHEAT_PREVIEW: " + screen + " / " + monster.Id +
                          " / stage " + monster.GetEvolutionStage(level) + " / Lv " + level +
                          " (disposable editor-only data, no saved progress)");
            }
            catch (Exception error)
            {
                RestorePreview();
                Debug.LogException(error);
                EditorUtility.DisplayDialog("Monster size preview failed", error.Message, "OK");
            }
        }

        private void PreviewHomeOrCodex(MonsterDefinition monster, int level, bool codex)
        {
            var home = _previewScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<HomeScreen>(true)).Single();
            var hub = home.GetComponent<HomeHubScreen>();
            var view = home.GetComponentInChildren<MonsterCodexView>(true);
            if (hub == null || view == null)
                throw new InvalidOperationException("The saved Home scene must contain HomeHubScreen and MonsterCodexView.");
            _fixturePath = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                "Temp", "AevarethCheatSizing", Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(_fixturePath));
            File.WriteAllText(_fixturePath, BuildFixtureJson(monster, level));
            var session = new WorldSession(_fixturePath);
            if (session.Progress.GetMonsterLevel(monster.Id) != level)
                throw new InvalidOperationException("The temporary cheat level was not loaded correctly.");
            var homeData = new SerializedObject(home);
            var hero = homeData.FindProperty("_starterPortrait")?.objectReferenceValue as Image;
            if (hero != null)
            {
                hero.sprite = monster.GetFrontForLevel(level);
                hero.enabled = hero.sprite != null;
            }
            var title = homeData.FindProperty("_starterName")?.objectReferenceValue as Text;
            if (title != null) title.text = monster.DisplayName;
            hub.RefreshParty(session, monster);
            if (!codex)
            {
                view.Close();
                hub.ApplyLayout();
                return;
            }
            if (!view.OpenDetail(session, monster.Id, monster.Id, null))
                throw new InvalidOperationException("Unable to open the cheat monster's saved Codex entry.");
            view.SelectForm(monster.GetEvolutionStage(level) - 1);
            view.ApplyLayout();
        }

        private void PreviewBattle(MonsterDefinition monster, int level,
            IReadOnlyList<BattleSkill> previewSkills = null)
        {
            var screen = _previewScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)));
            var map = maps.FirstOrDefault(item => item != null && item.Element == monster.Element);
            if (map == null) throw new InvalidOperationException("No authored battle map for " + monster.Element);
            screen.PreviewBattle(map, monster, monster, true, MonsterGrowth.ExperienceForLevel(level),
                level, previewSkills);
            screen.GetComponent<BattleStageLayout>()?.RefreshItemDrawerLayout();
        }

        private void RestorePreview()
        {
            bool wasOpen = _previewOpen;
            Scene scene = _previewScene;
            SceneSetup[] previous = _previousScenes;
            _previewOpen = false;
            _previousScenes = null;
            if (wasOpen && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true); // discard temporary visual changes
                if (previous != null && previous.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
            if (!string.IsNullOrEmpty(_fixturePath) && File.Exists(_fixturePath))
                File.Delete(_fixturePath);
            _fixturePath = null;
        }

        private void OnDestroy()
        {
            // Do not override a scene the user has manually opened since starting the preview.
            if (_previewOpen && _previewScene.IsValid() && _previewScene.isLoaded &&
                SceneManager.GetActiveScene() == _previewScene)
                RestorePreview();
            else if (!string.IsNullOrEmpty(_fixturePath) && File.Exists(_fixturePath))
                File.Delete(_fixturePath);
        }
    }
}
