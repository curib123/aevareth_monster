using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit, repeatable sample adventure authoring. Run in an isolated project.</summary>
    public static class AdventureSceneBuilder
    {
        private const string Root = AdventureUiBuilder.Root;
        private const string MapPath = Root + "/Scenes/World Map/World Map.unity";
        private const string BattlePath = Root + "/Scenes/Battle/Battle.unity";
        private static readonly string[] RegionIds = ElementalWorldContent.WorldIds;
        private static readonly string[][] Species = ElementalWorldContent.SpeciesByElement();

        public static void BuildAndRender()
        {
            string output = PreviewDirectory();
            Build();
            RenderTo(output);
        }

        /// <summary>Refreshes only the shared battle scene using the existing adventure catalog.</summary>
        public static void BuildBattleAndRender()
        {
            string output = PreviewDirectory();
            MonsterDefinition[] monsters = RequireBattleCatalog();
            BattleSceneBuilder.Build(monsters);
            RenderBattlesTo(output);
            RenderBattleMotionTo(output);
        }

        /// <summary>Authors only Battle and captures the live elemental chooser and attack phases.</summary>
        public static void BuildBattleSkillsAndRender()
        {
            string output = PreviewDirectory();
            BattleSceneBuilder.Build(RequireBattleCatalog());
            RenderBattleSkillsTo(output);
        }

        /// <summary>Authors only the battle progression panel against the existing immutable catalog.</summary>
        public static void BuildBattleProgressionAndRender()
        {
            BattleSceneBuilder.Build(RequireBattleCatalog());
            PostBattleProgressionSceneBuilder.RenderPreviews();
        }

        /// <summary>Patch only the existing saved progression owner with its authored skill reveal socket.</summary>
        public static void AuthorBattleProgressionPresentation() => PostBattleProgressionBuilder.AuthorExistingSceneBatch();

        [MenuItem("Tools/Aevareth/Project/Bind Journey Progression Presentation")]
        public static void BindJourneyProgressionPresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PostBattleProgressionBuilder.StandalonePath);
            if (prefab == null || prefab.GetComponent<ProgressionSequenceController>() == null)
                throw new InvalidOperationException("Author the progression sequence prefab before binding journey screens.");

            BindJourneyProgression<HomeScreen>(Root + "/Scenes/Home/Home.unity", prefab);
            BindJourneyProgression<WorldMapScreen>(MapPath, prefab);
        }

        private static void BindJourneyProgression<TOwner>(string path, GameObject prefab) where TOwner : MonoBehaviour
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TOwner>(true)).Single();
                var fields = new SerializedObject(owner);
                var binding = fields.FindProperty("_progression");
                if (binding.objectReferenceValue != null) return;
                var canvas = owner.GetComponentInParent<Canvas>();
                if (canvas == null) throw new InvalidOperationException("The progression owner has no canvas in " + path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
                binding.objectReferenceValue = instance.GetComponent<ProgressionSequenceController>();
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the progression binding in " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Authors progression UI using existing definitions; never recreates regions or monsters.</summary>
        public static void BuildProgressionAndRender()
        {
            string output = PreviewDirectory();
            MonsterDefinition[] monsters = RequireBattleCatalog();
            BattleSceneBuilder.Build(monsters);
            HomeSceneBuilder.Build();
            // Scene creation can unload definitions retained only by managed references.
            MapSceneBuilder.Build(RequireExistingMaps());
            RenderProgressionTo(output);
            HomeSceneBuilder.RenderPreviewsTo(output);
            RenderMapCollectionTo(output);
            Debug.Log("Aevareth progression UI authored and previews exported to " + output);
        }

        /// <summary>Captures progression UI without authoring scenes or opening player saves.</summary>
        public static void RenderProgressionPreviews()
        {
            string output = PreviewDirectory();
            RequireBattleCatalog();
            RenderProgressionTo(output);
            HomeSceneBuilder.RenderPreviewsTo(output);
            RenderMapCollectionTo(output);
        }

        /// <summary>Captures skill UI without reauthoring scenes or touching saved progression.</summary>
        public static void RenderBattleSkillPreviews()
        {
            string output = PreviewDirectory();
            RequireBattleCatalog();
            RenderBattleSkillsTo(output);
        }

        /// <summary>Renders the battle scene without rebuilding adventure assets or scenes.</summary>
        public static void RenderBattlePreviews()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Battle previews require Edit Mode.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Battle previews require clean saved scenes so unsaved work is preserved.");
            string output = PreviewDirectory();
            RequireBattleCatalog();
            RenderBattlesTo(output);
        }

        /// <summary>Exports deterministic battle animation phases and six-second frame sequences.</summary>
        public static void RenderBattleMotionPreviews()
        {
            string output = PreviewDirectory();
            RequireBattleCatalog();
            RenderBattleMotionTo(output);
        }

        /// <summary>Refreshes region definitions and data bindings on the existing World Map scene.</summary>
        public static void BuildMapsAndRender()
        {
            string output = PreviewDirectory();
            MonsterDefinition[] monsters = Species.SelectMany(ids => ids.Select(id =>
                AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + id + ".asset"))).ToArray();
            if (monsters.Any(monster => monster == null))
                throw new InvalidOperationException("Author the adventure monster catalog before refreshing its maps.");
            MapDefinition[] maps = CreateRegions(monsters);
            AssetDatabase.SaveAssets();
            MapSceneBuilder.Build(maps);
            RenderTo(output);
        }

        /// <summary>Refreshes all ten worlds and World Map using only the existing monster catalog.</summary>
        public static void BuildWorldSelectionAndRender()
        {
            string output = PreviewDirectory();
            MonsterDefinition[] monsters = RequireBattleCatalog();
            MapDefinition[] maps = CreateRegions(monsters);
            AssetDatabase.SaveAssets();
            // Reacquire persistent definitions after authoring before the scene builder can unload them.
            MapSceneBuilder.Build(maps);
            RenderWorldSelectionTo(output);
            Debug.Log("Aevareth world selection bindings refreshed; previews exported to " + output);
        }

        /// <summary>Refreshes World Map data bindings; preserves the authored screens, world data and GUIDs.</summary>
        public static void BuildExistingWorldsAndRender()
        {
            string output=PreviewDirectory();
            MapSceneBuilder.Build(RequireExistingMaps());
            RenderWorldSelectionTo(output);
        }

        private static void RenderWorldSelectionTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
                Canvas canvas = CanvasInScene();
                WorldMapScreen screen = canvas.GetComponent<WorldMapScreen>();
                WorldSelectionView selection = canvas.GetComponentInChildren<WorldSelectionView>(true);
                if (selection == null) throw new InvalidOperationException("The World Map scene has no world selection view.");
                MapDefinition map = RequireExistingMaps()[0];
                screen.PreviewWorldSelection(map);
                PrimeText(canvas);
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "world-selection-portrait.png"), selection.ApplyLayout);
                RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "world-selection-tall.png"), selection.ApplyLayout);
                RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "world-selection-tablet.png"), selection.ApplyLayout);
                RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "world-selection-wide.png"), selection.ApplyLayout);
                foreach (string id in RegionIds.Skip(1))
                {
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    screen.PreviewWorldSelection(map);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-locked-selection.png"), selection.ApplyLayout);
                }
                screen.PreviewWorldSelection(RequireExistingMaps()[0], true);
                PrimeText(canvas);
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "world-selection-discovered.png"), selection.ApplyLayout);
            }
            finally { RestoreScenes(previous); }
        }

        public static void RenderWorldSelectionPreviews() => RenderWorldSelectionTo(PreviewDirectory());

        private static MapDefinition[] CreateRegions(MonsterDefinition[] monsters)
        {
            RequireRealmPaintings();
            MonsterDefinition[] Pool(MapElement element) => monsters.Where(monster => monster != null && monster.Type == MonsterType.Common && monster.Element == element).ToArray();
            var maps = new System.Collections.Generic.List<MapDefinition>
            {
                Region("verdant-reach", "Verdant Reach", "WORLD I  /  THE AWAKENING GROVE", MapElement.Grass,
                    new Color(0.42f, 0.95f, 0.61f), Pool(MapElement.Grass), "grass"),
                Region("tideglass-coast", "Tideglass Coast", "WORLD II  /  SONG OF THE TIDES", MapElement.Water,
                    new Color(0.24f, 0.82f, 1f), Pool(MapElement.Water), "water")
            };
            ElementalWorldContent.AttachSigilPassage(maps[1]);
            foreach (ElementalWorldContent.Realm realm in ElementalWorldContent.SigilRealms)
            {
                var map = LoadOrCreate<MapDefinition>(Root + "/Data/Adventure/Maps/" + realm.Id + ".asset");
                string fieldPath = ElementalWorldContent.ExplorationArtPath(realm.Id);
                string battlePath = ElementalWorldContent.BattleArtPath(realm.Id);
                if (!File.Exists(fieldPath) || !File.Exists(battlePath))
                    throw new InvalidOperationException("Author both original environment paintings before building " + realm.Name +
                        ". Required: " + fieldPath + " and " + battlePath);
                map.MapArt = map.ExplorationArt = ImportSprite(fieldPath);
                map.BattleArt = ImportSprite(battlePath);
                if (map.ExplorationArt == null || map.BattleArt == null)
                    throw new InvalidOperationException("The realm paintings must import as sprites: " + realm.Id);
                ElementalWorldContent.ConfigureSigilRealm(map, realm, Pool((MapElement)realm.ElementIndex));
                EditorUtility.SetDirty(map);
                maps.Add(map);
            }
            return maps.ToArray();
        }

        /// <summary>Authors definitions only. Scene builders and previews remain separate explicit operations.</summary>
        public static MapDefinition[] BuildContent()
        {
            RequireRealmPaintings();
            EnsureFolder(Root + "/Data/Adventure/Monsters");
            EnsureFolder(Root + "/Data/Adventure/Maps");
            var manifest = ElementalWorldContent.ReadProductionMonsters().ToDictionary(item => item.id, StringComparer.Ordinal);
            var monsters = Species.SelectMany((ids, element) => ids.Select(id => Monster(id, (MapElement)element, manifest[id]))).ToArray();
            MapDefinition[] maps = CreateRegions(monsters);
            AssetDatabase.SaveAssets();
            return maps;
        }

        private static void RequireRealmPaintings()
        {
            string[] missing = ElementalWorldContent.SigilRealms.SelectMany(realm => new[]
                { ElementalWorldContent.ExplorationArtPath(realm.Id), ElementalWorldContent.BattleArtPath(realm.Id) })
                .Where(path => !File.Exists(path)).ToArray();
            if (missing.Length > 0)
                throw new InvalidOperationException("Author every realm's original exploration and arena painting before rebuilding content. Missing:\n" +
                    string.Join("\n", missing));
        }

        public static void Build()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                MapDefinition[] maps = BuildContent();
                MapSceneBuilder.Build(maps);
                MonsterDefinition[] monsters = Species.SelectMany(ids => ids.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    Root + "/Data/Adventure/Monsters/" + id + ".asset"))).ToArray();
                BattleSceneBuilder.Build(monsters);
                ConnectJourney();
                HomeSceneBuilder.Build();
                var scenes = EditorBuildSettings.scenes.ToList();
                foreach (string path in new[] { MapPath, BattlePath })
                {
                    int index = scenes.FindIndex(item => item.path == path);
                    if (index >= 0) scenes[index] = new EditorBuildSettingsScene(path, true);
                    else scenes.Add(new EditorBuildSettingsScene(path, true));
                }
                EditorBuildSettings.scenes = scenes.ToArray();
                AssetDatabase.SaveAssets();
                Debug.Log("Aevareth adventure authored: Companion -> World Map -> shared Battle -> World Map.");
            }
            finally { RestoreScenes(previous); }
        }

        public static void RenderPreviews() => RenderTo(PreviewDirectory());

        private static void RenderTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string id in RegionIds)
                {
                    EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    Canvas canvas = CanvasInScene();
                    WorldMapScreen screen = canvas.GetComponent<WorldMapScreen>();
                    screen.PreviewWorldSelection(map);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-map.png"));
                    if (id == "verdant-reach")
                    {
                        RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "map-tall.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "map-tablet.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "map-editor.png"));
                    }
                    screen.PreviewMap(map);
                    canvas.GetComponent<WorldMapScreen>().PreviewDialogue(map.Nodes.First(node => node.Trigger == NodeTrigger.Npc));
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-dialogue.png"));
                    EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    canvas = CanvasInScene();
                    ConfigureBattlePreview(canvas, map, map.EncounterPool[0], LoadExistingMonster("flampio"));
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-battle.png"));
                    if (id == "verdant-reach")
                    {
                        RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "battle-tall.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "battle-tablet.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "battle-editor.png"));
                    }
                }
                EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity", OpenSceneMode.Single);
                Canvas homeCanvas = CanvasInScene();
                RenderPreview(homeCanvas, homeCanvas.worldCamera, 1080, 1920, Path.Combine(output, "home-portrait.png"));
                RenderPreview(homeCanvas, homeCanvas.worldCamera, 1920, 1080, Path.Combine(output, "home-editor.png"));
            }
            finally { RestoreScenes(previous); }
        }

        private static MonsterDefinition[] RequireBattleCatalog()
        {
            MonsterDefinition[] monsters = Species.SelectMany(ids => ids.Select(LoadExistingMonster)).ToArray();
            if (monsters.Any(monster => monster == null || monster.Front == null || monster.Back == null))
                throw new InvalidOperationException("Battle authoring requires the existing complete front/back monster catalog.");
            RequireExistingMaps();
            return monsters;
        }

        private static MapDefinition[] RequireExistingMaps()
        {
            var maps = new MapDefinition[RegionIds.Length];
            for (int i = 0; i < RegionIds.Length; i++)
            {
                string id = RegionIds[i];
                MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                if (map == null || map.BattleArt == null || map.EncounterPool == null ||
                    map.EncounterPool.Length == 0 || map.EncounterPool.Any(monster => monster == null))
                    throw new InvalidOperationException("Battle authoring requires an existing battle backdrop and encounter pool for " + id + ".");
                maps[i] = map;
            }
            return maps;
        }

        private static void RenderProgressionTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int region = 0; region < RegionIds.Length; region++)
                {
                    var scene = EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                        Root + "/Data/Adventure/Maps/" + RegionIds[region] + ".asset");
                    MonsterDefinition player = LoadExistingMonster(Species[region][0]);
                    MonsterDefinition enemy = map.EncounterPool[map.EncounterPool.Length > 1 ? 1 : 0];
                    Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                        .Single(value => value.name == "Battle Canvas");
                    BattleScreen screen = canvas.GetComponent<BattleScreen>();
                    if (screen == null || !canvas.GetComponentsInChildren<Text>(true)
                        .Any(text => text.name == "BattleGrowthSummary"))
                        throw new InvalidOperationException("Rebuild Battle before capturing its progression result.");
                    string element = map.Element.ToString().ToLowerInvariant();
                    screen.PreviewBattle(map, enemy, player, false, 0, 5);
                    canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(0f);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "progression-" + element + "-battle-lv1-vs-lv5.png"));

                    screen.PreviewBattleGrowth(player, 0, 70, 70);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "progression-" + element + "-result-levelup.png"));
                    if (region != 0) continue;
                    RenderPreview(canvas, canvas.worldCamera, 1080, 2400,
                        Path.Combine(output, "progression-result-tall.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1536, 2048,
                        Path.Combine(output, "progression-result-tablet.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1920, 1080,
                        Path.Combine(output, "progression-result-wide.png"));

                    screen.PreviewBattleGrowth(player, 40, 70, 30);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "progression-result-no-levelup.png"));
                    screen.PreviewBattleGrowth(player, MonsterGrowth.MaxExperience, MonsterGrowth.MaxExperience, 0);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "progression-result-max-level.png"));
                }
            }
            finally { RestoreScenes(previous); }
        }

        private static void RenderMapCollectionTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
                Canvas canvas = CanvasInScene();
                MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                    Root + "/Data/Adventure/Maps/" + RegionIds[0] + ".asset");
                canvas.GetComponent<WorldMapScreen>().PreviewMap(map);
                PrimeText(canvas);
                HomeSceneBuilder.RenderCollectionPreviews(canvas, output, "map-companions");
            }
            finally { RestoreScenes(previous); }
        }

        private static void RenderBattleSkillsTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int region = 0; region < RegionIds.Length; region++)
                {
                    EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                        Root + "/Data/Adventure/Maps/" + RegionIds[region] + ".asset");
                    MonsterDefinition player = LoadExistingMonster(Species[region][0]);
                    MonsterDefinition enemy = map.EncounterPool[map.EncounterPool.Length > 1 ? 1 : 0];
                    Canvas canvas = CanvasInScene();
                    BattleScreen screen = canvas.GetComponent<BattleScreen>();
                    if (screen == null || canvas.GetComponentInChildren<BattleSkillPanel>(true) == null)
                        throw new InvalidOperationException("Rebuild Battle before capturing its elemental skill panel.");
                    string element = map.Element.ToString().ToLowerInvariant();

                    // PreviewBattle uses the same BattleState and panel refresh as gameplay.
                    // It never creates AppRoot, a saved encounter, or a player preference.
                    screen.PreviewBattle(map, enemy, player, false);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "skills-" + element + "-actions.png"));

                    screen.PreviewBattle(map, enemy, player, true);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                        Path.Combine(output, "skills-" + element + "-portrait.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1080, 2400,
                        Path.Combine(output, "skills-" + element + "-tall.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1536, 2048,
                        Path.Combine(output, "skills-" + element + "-tablet.png"));
                    RenderPreview(canvas, canvas.worldCamera, 1920, 1080,
                        Path.Combine(output, "skills-" + element + "-wide.png"));

                    foreach (float phase in new[] { 0.18f, 0.52f, 0.82f })
                    {
                        screen.PreviewBattle(map, enemy, player, false);
                        canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(phase * 4f);
                        screen.PreviewSkillEffect(3, phase);
                        PrimeText(canvas);
                        RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                            Path.Combine(output, "skills-" + element + "-effect-" +
                                Mathf.RoundToInt(phase * 100).ToString("D2") + ".png"));
                    }
                }
                Debug.Log("Aevareth elemental skill previews exported to " + output);
            }
            // Preview state belongs only to the loaded scene instances.
            finally { RestoreScenes(previous); }
        }

        private static void RenderBattlesTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int region = 0; region < RegionIds.Length; region++)
                {
                    string id = RegionIds[region];
                    EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    Canvas canvas = CanvasInScene();
                    ConfigureBattlePreview(canvas, map, map.EncounterPool[0], LoadExistingMonster("flampio"));
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-battle.png"));
                    // Check every authored environment in both common and tall portrait
                    // crops: horizon and contact points differ for each painting.
                    RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, id + "-battle-tall.png"));
                    if (region == 0)
                    {
                        RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "battle-tall.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "battle-tablet.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "battle-editor.png"));
                    }
                    foreach (string species in Species[region])
                    {
                        MonsterDefinition monster = LoadExistingMonster(species);
                        ConfigureBattlePreview(canvas, map, monster, monster);
                        RenderPreview(canvas, canvas.worldCamera, 1080, 1920,
                            Path.Combine(output, "battle-species-" + species + ".png"));
                    }
                }
            }
            finally { RestoreScenes(previous); }
        }

        private static void ConfigureBattlePreview(Canvas canvas, MapDefinition map,
            MonsterDefinition enemy, MonsterDefinition player)
        {
            BattleStageLayout layout = canvas.GetComponent<BattleStageLayout>();
            if (layout == null)
                throw new InvalidOperationException("Rebuild the shared battle scene before rendering its stage previews.");
            FindInCanvas<Image>(canvas, "Battle Environment").sprite = map.BattleArt;
            int enemyLevel = map.Nodes.First(node=>node.Trigger == NodeTrigger.Wild).Level;
            layout.Configure(map, enemy, player, enemyLevel, 1);
            canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(0f);
            FindInCanvas<Text>(canvas, "EnemyName").text = enemy.DisplayName + "  Lv. " + enemyLevel;
            int enemyHp = MonsterGrowth.ScaleMaxHp(enemy.MaxHp,enemyLevel);
            FindInCanvas<Text>(canvas, "EnemyHp").text = enemyHp + " / " + enemyHp;
            FindInCanvas<Text>(canvas, "PlayerName").text = player.DisplayName;
            FindInCanvas<Text>(canvas, "PlayerHp").text = player.MaxHp + " / " + player.MaxHp;
            FindInCanvas<Text>(canvas, "BattleLocation").text = map.DisplayName.ToUpperInvariant();
            canvas.GetComponent<PortraitFrame>().ApplyLayout();
            PrimeText(canvas);
        }

        private static void RenderBattleMotionTo(string output)
        {
            const int frameCount = 90;
            const float duration = 6f;
            string motionOutput = Path.Combine(output, "battle-motion");
            Directory.CreateDirectory(motionOutput);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string id in RegionIds)
                {
                    EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                        Root + "/Data/Adventure/Maps/" + id + ".asset");
                    Canvas canvas = CanvasInScene();
                    ConfigureBattlePreview(canvas, map, map.EncounterPool[0], LoadExistingMonster("flampio"));
                    BattleEnvironmentMotion motion = canvas.GetComponent<BattleEnvironmentMotion>();
                    if (motion == null)
                        throw new InvalidOperationException("Rebuild the shared battle scene before rendering its animated atmosphere.");
                    string regionOutput = Path.Combine(motionOutput, id);
                    Directory.CreateDirectory(regionOutput);

                    foreach (int phase in new[] { 0, 2, 4, 6 })
                        RenderBattleMotionFrame(canvas, motion, phase, 1080, 1920,
                            Path.Combine(regionOutput, "phase-" + phase + "s.png"));

                    for (int frame = 0; frame < frameCount; frame++)
                        RenderBattleMotionFrame(canvas, motion, frame * duration / frameCount, 540, 960,
                            Path.Combine(regionOutput, "frame-" + frame.ToString("D3") + ".png"));
                    motion.PreviewAt(0f);
                }
                File.WriteAllText(Path.Combine(motionOutput, "capture-settings.json"),
                    "{\n  \"width\": 540,\n  \"height\": 960,\n  \"frameRate\": 15,\n" +
                    "  \"frameCount\": 90,\n  \"durationSeconds\": 6,\n" +
                    "  \"phaseSeconds\": [0, 2, 4, 6]\n}\n");
                Debug.Log("Aevareth battle motion previews exported to " + motionOutput);
            }
            // Captures only affect loaded scene instances. Reopening the saved setup
            // discards preview phase and biome changes without serializing them.
            finally { RestoreScenes(previous); }
        }

        private static void RenderBattleMotionFrame(Canvas canvas, BattleEnvironmentMotion motion,
            float seconds, int width, int height, string path)
        {
            motion.PreviewAt(seconds);
            Canvas.ForceUpdateCanvases();
            RenderPreview(canvas, canvas.worldCamera, width, height, path);
        }

        private static MonsterDefinition LoadExistingMonster(string id) =>
            AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + id + ".asset");

        private static MonsterDefinition Monster(string id, MapElement element, ElementalWorldContent.ProductionMonster production)
        {
            bool existing = LoadExistingMonster(id) != null;
            var monster = LoadOrCreate<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + id + ".asset");
            monster.Id = id;
            monster.DisplayName = production.name;
            monster.Element = element;
            // The existing canonical catalog already contains properly imported front/back battle sprites.
            monster.Front = RequireSprite(Root + "/Art/Monsters/" + id + "/stage_1/front.png");
            monster.Back = RequireSprite(Root + "/Art/Monsters/" + id + "/stage_1/back.png");
            var fronts = new System.Collections.Generic.List<Sprite>();
            var backs = new System.Collections.Generic.List<Sprite>();
            for (int stage = 1; stage <= production.finalStage; stage++)
            {
                string folder = Root + "/Art/Monsters/" + id + "/stage_" + stage;
                fronts.Add(RequireSprite(folder + "/front.png"));
                backs.Add(RequireSprite(folder + "/back.png"));
            }
            monster.EvolutionFront = fronts.ToArray(); monster.EvolutionBack = backs.ToArray();
            int variant = Array.IndexOf(Species[(int)element], id);
            if (!existing)
            {
                monster.MaxHp = 66 + variant * 6;
                monster.Attack = 11 + (4 - variant);
                monster.Defence = 5 + variant * 2;
                monster.CritPercent = 4 + (4 - variant);
            }
            else
            {
                if (monster.MaxHp < 1) monster.MaxHp = 72;
                if (monster.Attack < 1) monster.Attack = 12;
                if (monster.Defence < 1) monster.Defence = 5 + variant * 2;
                if (monster.CritPercent < 1) monster.CritPercent = 5;
            }
            PassiveKind[] passives = { PassiveKind.Renewal, PassiveKind.Siphon, PassiveKind.Momentum,
                PassiveKind.Stonehide, PassiveKind.Precision, PassiveKind.LastStand };
            if (monster.Passive == PassiveKind.None) monster.Passive = passives[((int)element + variant) % passives.Length];
            EditorUtility.SetDirty(monster);
            return monster;
        }

        private static MapDefinition Region(string id, string name, string subtitle, MapElement element,
            Color accent, MonsterDefinition[] pool, string art)
        {
            if (element != MapElement.Grass && element != MapElement.Water)
                throw new ArgumentException("Only the two preserved lantern realms use the original authoring path.", nameof(element));
            var map = LoadOrCreate<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
            map.Id = id;
            map.DisplayName = name;
            map.Subtitle = subtitle;
            map.Description = element == MapElement.Grass
                ? "Follow ancient forest paths, meet the grove's keepers and awaken its forgotten shrine."
                : element == MapElement.Water
                    ? "Cross pearlwater shoals, hear the tidekeepers' stories and reach the crown above the coast."
                    : "Climb the ember trails, discover the mountain's old vows and challenge its flame guardian.";
            map.RequiredWorldId = element == MapElement.Water ? "verdant-reach" :
                element == MapElement.Fire ? "tideglass-coast" : string.Empty;
            map.RequiredWorldNodeId = string.IsNullOrEmpty(map.RequiredWorldId) ? string.Empty : "guardian";
            map.Element = element;
            map.Accent = accent;
            Sprite fieldArt = ImportSprite(Root + "/Art/Worlds/V2/" + id + "-exploration.png");
            if (fieldArt == null) throw new InvalidOperationException("Missing exploration environment art: " + id);
            map.MapArt = fieldArt;
            map.MapSize = new Vector2(1080f, 1080f * fieldArt.rect.height / fieldArt.rect.width);
            if (fieldArt == null) throw new InvalidOperationException("Missing exploration environment art: " + id);
            map.FieldSize = new Vector2(1080f, 1080f * fieldArt.rect.height / fieldArt.rect.width);
            map.ExplorationArt = fieldArt;
            map.BattleArt = ImportSprite(Root + "/Art/Battle/" + art + "-battle.png");
            if (map.MapArt == null || map.BattleArt == null) throw new InvalidOperationException("Missing region environment art: " + id);
            map.EncounterPool = pool;
            string guide = element == MapElement.Grass ? "Lira, Grove Keeper" : element == MapElement.Water ? "Mira, Tide Keeper" : "Kael, Ember Keeper";
            map.Nodes = new[]
            {
                Node("arrival", "Arrival Gate", 0.45f, 0.03f, NodeTrigger.None, true),
                Node("keeper", "Keeper's Welcome", 0.68f, 0.16f, NodeTrigger.Npc, true, "arrival", guide,
                    "Welcome to " + name + ". The old shrine is stirring. Follow the wild paths and meet the sentinel; a new bond may be the key.", id + "-welcomed"),
                Node("wild-meadow", "Wild Crossing", 0.38f, 0.31f, NodeTrigger.Wild, true, "path-brook"),
                Node("traveler", "A Traveler's Tale", 0.73f, 0.43f, NodeTrigger.Npc, false, "keeper", "Rowan, Traveling Scholar",
                    "Every creature has a story. Weaken a wild companion before offering a capture orb. Trainers' partners already have a home."),
                Node("sparring", "Friendly Challenge", 0.24f, 0.52f, NodeTrigger.Trainer, false, "wild-meadow", "Ari, Wandering Trainer",
                    "Care for a friendly match? Let's see what your companion can do.", trainer: pool[1]),
                Node("wild-ruins", "Whispering Ruins", 0.65f, 0.63f, NodeTrigger.Wild, true, "lorekeeper"),
                Node("sentinel", "Shrine Sentinel", 0.36f, 0.77f, NodeTrigger.Trainer, true, "path-rise", "The Shrine Sentinel",
                    "A patient heart and a brave companion. Show me your bond, and the shrine will open.", id + "-sentinel", pool[4]),
                Node("shrine", "Elemental Shrine", 0.60f, 0.88f, NodeTrigger.None, true, "sentinel", granted: id + "-shrine"),
                Node("guardian", "Crown Guardian", 0.40f, 0.99f, NodeTrigger.Boss, true, "shrine", "The Crown Guardian",
                    "Beyond the shrine, an ancient guardian awaits. Prove the strength of your bond.", id + "-guardian", pool[4]),
                Node("path-brook", "Brook Path", .4f, .36f, NodeTrigger.None, true, "keeper"),
                Node("path-bridge", "Old Bridge", .6f, .53f, NodeTrigger.None, true, "wild-meadow"),
                Node("wild-canopy", "Hidden Wilds", .5f, .56f, NodeTrigger.Wild, true, "path-bridge"),
                Node("lorekeeper", "The Old Promise", .4f, .59f, NodeTrigger.Npc, true, "wild-canopy", guide,
                    "Long ago, the shrine's guardian pledged to protect every creature of " + name +
                    ". The sentinel still honors that promise. Carry it with you on the path ahead.", id + "-lorekeeper"),
                Node("path-rise", "High Trail", .5f, .70f, NodeTrigger.None, true, "wild-ruins"),
                Node("villager", "Local Greeting", .7f, .65f, NodeTrigger.Npc, false, "lorekeeper", "Neri, Local Villager",
                    "A good day to you and your companion! The view is lovely today. Take your time and enjoy the trail."),
                Node("rival", "Trailside Duel", .3f, .79f, NodeTrigger.Trainer, false, "sentinel", "Finn, Trail Trainer",
                    "I train here for the view and the challenge. Shall our companions practice together?", trainer: pool[2])
            };
            map.Nodes[6].RequiredStoryFlag = id + "-welcomed";
            map.Nodes[7].RequiredStoryFlag = id + "-sentinel";
            map.Nodes[8].RequiredStoryFlag = id + "-shrine";
            string[] locationNames = element == MapElement.Grass
                ? new[] { "Mossmere Village", "Whispering Forest", "Emerald Falls", "Wanderer's Rest", "Forest Clearing",
                    "Ancient Grove", "Verdant Shrine", "Skyward Chapel", "Crown Sanctuary" }
                : element == MapElement.Water
                    ? new[] { "Tideglass Harbor", "Coral Watch", "Pearlwater Shoals", "Driftwood Rest", "Moonlit Reef",
                        "Sunken Ruins", "Tidal Causeway", "Azure Shrine", "Tidekeeper's Crown" }
                    : new[] { "Emberfall Outpost", "Cinder Lookout", "Sparksong Pass", "Ashen Rest", "Obsidian Grove",
                        "Molten Ruins", "Flameward Gate", "Ember Shrine", "Inferno Crown" };
            for (int i = 0; i < locationNames.Length; i++)
                map.Nodes[i].Title = locationNames[i];
            string[] addedNames = element == MapElement.Grass
                ? new[] { "Fernbrook Path", "Willow Bridge", "Canopy Hollow", "Grovekeeper's Promise", "Mossy Rise", "Birchside Neighbor", "Ranger's Challenge" }
                : element == MapElement.Water
                    ? new[] { "Seabreeze Path", "Pearlwater Bridge", "Foamveil Cove", "The Tidebound Promise", "Coral Rise", "Harbor Neighbor", "Surfer's Challenge" }
                    : new[] { "Cinderbrook Path", "Basalt Bridge", "Ember Canopy", "The Flamebound Promise", "Obsidian Rise", "Outpost Neighbor", "Climber's Challenge" };
            for (int i = 0; i < addedNames.Length; i++) map.Nodes[i + 9].Title = addedNames[i];
            // Prerequisites govern unlocking; reciprocal links govern physical travel and revisits.
            foreach (MapNodeDefinition node in map.Nodes)
            {
                node.NeighborNodeIds = map.Nodes.Where(other => other.Id != node.Id &&
                    (node.PrerequisiteNodeIds.Contains(other.Id) || other.PrerequisiteNodeIds.Contains(node.Id)))
                    .Select(other => other.Id).ToArray();
                node.AllowReplay = node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer ||
                    (node.Trigger == NodeTrigger.Npc && !node.IsStory);
                node.RewardCoins = node.Trigger == NodeTrigger.Boss ? 250 : node.Trigger == NodeTrigger.Wild ? 40 :
                    node.Trigger == NodeTrigger.Trainer ? 75 : node.Trigger == NodeTrigger.Npc ? 20 : 10;
                node.EventId = id + "/" + node.Id;
                node.QuestId = node.IsStory ? id + "-awakening" : string.Empty;
            }
            Sprite keeperPortrait = ImportSprite(Root + "/Art/UI/Adventure/Reference/guide-lira.png");
            map.Nodes[1].Portrait = keeperPortrait;
            map.Nodes[3].Portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selection/Enhanced/wanderer.png");
            map.Nodes.First(node => node.Id == "lorekeeper").Portrait = keeperPortrait;
            map.Nodes.First(node => node.Id == "villager").Portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selection/Enhanced/wayfarer.png");
            LanternQuestContent.Configure(map);
            map.Nodes.First(node => node.Id == "wild-meadow").WildPool = new[] { pool[0], pool[1] };
            map.Nodes.First(node => node.Id == "wild-canopy").WildPool = new[] { pool[2], pool[3] };
            map.Nodes.First(node => node.Id == "wild-ruins").WildPool = new[] { pool[4], pool[3] };
            int startLevel = element == MapElement.Water ? 5 : 2;
            foreach (MapNodeDefinition node in map.Nodes)
            {
                if (node.Id == "wild-meadow") node.Level = startLevel;
                else if (node.Id == "wild-canopy" || node.Id == "sparring") node.Level = startLevel + 1;
                else if (node.Id == "wild-ruins" || node.Id == "rival") node.Level = startLevel + 2;
                else if (node.Id == "sentinel") node.Level = startLevel + 3;
                else if (node.Id == "guardian") node.Level = startLevel + 4;
                else if (node.Id == "root-warden") node.Level = 9;
            }
            LanternFieldGeometry.Configure(map);
            ExplorationPacing.Configure(map);
            EditorUtility.SetDirty(map);
            return map;
        }

        private static MapNodeDefinition Node(string id, string title, float x, float y, NodeTrigger trigger,
            bool story, string prerequisite = null, string speaker = null, string dialogue = null,
            string granted = null, MonsterDefinition trainer = null) => new MapNodeDefinition
        {
            Id = id, Title = title, Position = new Vector2(x, y), Trigger = trigger, IsStory = story,
            PrerequisiteNodeIds = prerequisite == null ? Array.Empty<string>() : new[] { prerequisite },
            Speaker = speaker, Dialogue = dialogue, GrantedStoryFlag = granted, TrainerMonster = trainer, Level = 5
        };

        private static void ConnectJourney()
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Starter Selection/Starter Selection.unity", OpenSceneMode.Single);
            var selection = CanvasInScene().GetComponent<ChoiceSelectionScreen>();
            var serialized = new SerializedObject(selection);
            serialized.FindProperty("_nextScenePath").stringValue = MapPath;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T item = AssetDatabase.LoadAssetAtPath<T>(path);
            if (item != null) return item;
            item = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(item, path);
            return item;
        }

        private static Sprite RequireSprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>().OrderByDescending(sprite => sprite.rect.width * sprite.rect.height).FirstOrDefault()
            ?? throw new InvalidOperationException("Missing canonical sprite: " + path);
        private static Canvas CanvasInScene() => UnityEngine.Object.FindAnyObjectByType<Canvas>();
        private static T FindInCanvas<T>(Canvas canvas, string name) where T : Component =>
            canvas.GetComponentsInChildren<T>(true).Single(value => value.name == name);
        private static void PrimeText(Canvas canvas)
        {
            foreach (Text text in canvas.GetComponentsInChildren<Text>())
                if (text.font != null) text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            foreach (Text text in canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases();
        }
        private static string PreviewDirectory()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            output = Path.GetFullPath(string.IsNullOrWhiteSpace(output) ? Path.Combine(Application.dataPath, "../Logs/AdventurePreviews") : output);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must be outside Assets.");
            Directory.CreateDirectory(output);
            return output;
        }
    }
}
