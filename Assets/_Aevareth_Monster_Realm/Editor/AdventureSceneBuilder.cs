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
        private static readonly string[] RegionIds = { "verdant-reach", "tideglass-coast", "emberfall-peaks" };
        private static readonly string[] ActiveRegionIds = { "verdant-reach", "tideglass-coast" };
        private static readonly string[][] Species =
        {
            new[] { "leafkit", "barkskip", "bramblekin", "mosshellet", "tuskroot" },
            new[] { "aquafin", "mantarill", "rillkit", "ringcoil", "tideclaw" },
            new[] { "flampio", "broncalf", "emberlyn", "glovik", "pyrekit" }
        };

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

        /// <summary>Refreshes only region definitions and the shared scrolling map.</summary>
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

        /// <summary>Refreshes the three worlds and World Map using only the existing monster catalog.</summary>
        public static void BuildWorldSelectionAndRender()
        {
            string output = PreviewDirectory();
            MonsterDefinition[] monsters = RequireBattleCatalog();
            MapDefinition[] maps = CreateRegions(monsters);
            AssetDatabase.SaveAssets();
            // Reacquire persistent definitions after authoring before the scene builder can unload them.
            MapSceneBuilder.Build(maps);
            RenderWorldSelectionTo(output);
            Debug.Log("Aevareth world selection and exploration authored to " + output);
        }

        private static void RenderWorldSelectionTo(string output)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
                Canvas canvas = CanvasInScene();
                WorldMapScreen screen = canvas.GetComponent<WorldMapScreen>();
                MapDefinition map = RequireExistingMaps()[0];
                screen.PreviewWorldSelection(map);
                PrimeText(canvas);
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "world-selection-portrait.png"));
                RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "world-selection-tall.png"));
                RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "world-selection-tablet.png"));
                RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "world-selection-wide.png"));
                foreach (string id in ActiveRegionIds.Skip(1))
                {
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    screen.PreviewWorldSelection(map);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-locked-selection.png"));
                }
                screen.PreviewWorldSelection(RequireExistingMaps()[0], true);
                PrimeText(canvas);
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "world-selection-discovered.png"));
                foreach (string id in ActiveRegionIds)
                {
                    map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
                    screen.PreviewMap(map);
                    screen.PreviewField();
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-exploration.png"));
                }
            }
            finally { RestoreScenes(previous); }
        }

        private static MapDefinition[] CreateRegions(MonsterDefinition[] monsters) => new[]
        {
            Region("verdant-reach", "Verdant Reach", "WORLD I  /  THE AWAKENING GROVE", MapElement.Grass,
                new Color(0.42f, 0.95f, 0.61f), monsters.Take(5).ToArray(), "grass"),
            Region("tideglass-coast", "Tideglass Coast", "WORLD II  /  SONG OF THE TIDES", MapElement.Water,
                new Color(0.24f, 0.82f, 1f), monsters.Skip(5).Take(5).ToArray(), "water")
        };

        public static void Build()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EnsureFolder(Root + "/Data/Adventure/Monsters");
                EnsureFolder(Root + "/Data/Adventure/Maps");
                var monsters = Species.SelectMany((ids, element) => ids.Select(id => Monster(id, (MapElement)element))).ToArray();
                MapDefinition[] maps = CreateRegions(monsters);
                AssetDatabase.SaveAssets();
                MapSceneBuilder.Build(maps);
                monsters = Species.SelectMany(ids => ids.Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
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
                    canvas.GetComponent<WorldMapScreen>().PreviewMap(map);
                    PrimeText(canvas);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-map.png"));
                    if (id == "verdant-reach")
                    {
                        RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "map-tall.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "map-tablet.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, "map-editor.png"));
                        canvas.GetComponent<WorldMapScreen>().FocusNode("wild-ruins", true);
                        RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "map-middle.png"));
                    }
                    canvas.GetComponent<WorldMapScreen>().FocusNode("guardian", true);
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-guardian.png"));
                    canvas.GetComponent<WorldMapScreen>().PreviewField();
                    RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, id + "-field.png"));
                    if (id == "verdant-reach")
                    {
                        RenderPreview(canvas, canvas.worldCamera, 1080, 2400, Path.Combine(output, "field-tall.png"));
                        RenderPreview(canvas, canvas.worldCamera, 1536, 2048, Path.Combine(output, "field-tablet.png"));
                    }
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
            var maps = new MapDefinition[ActiveRegionIds.Length];
            for (int i = 0; i < ActiveRegionIds.Length; i++)
            {
                string id = ActiveRegionIds[i];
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
                    EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                    MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                        Root + "/Data/Adventure/Maps/" + RegionIds[region] + ".asset");
                    MonsterDefinition player = LoadExistingMonster(Species[region][0]);
                    MonsterDefinition enemy = map.EncounterPool[map.EncounterPool.Length > 1 ? 1 : 0];
                    Canvas canvas = CanvasInScene();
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
            layout.Configure(map, enemy, player);
            canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(0f);
            FindInCanvas<Text>(canvas, "EnemyName").text = enemy.DisplayName + "  Lv. 5";
            FindInCanvas<Text>(canvas, "EnemyHp").text = enemy.MaxHp + " / " + enemy.MaxHp;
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

        private static MonsterDefinition Monster(string id, MapElement element)
        {
            var monster = LoadOrCreate<MonsterDefinition>(Root + "/Data/Adventure/Monsters/" + id + ".asset");
            monster.Id = id;
            monster.DisplayName = char.ToUpperInvariant(id[0]) + id.Substring(1);
            monster.Element = element;
            // The existing canonical catalog already contains properly imported front/back battle sprites.
            monster.Front = RequireSprite(Root + "/Art/Monsters/" + id + "/stage_1/front.png");
            monster.Back = RequireSprite(Root + "/Art/Monsters/" + id + "/stage_1/back.png");
            monster.MaxHp = 72;
            monster.Attack = 12;
            EditorUtility.SetDirty(monster);
            return monster;
        }

        private static MapDefinition Region(string id, string name, string subtitle, MapElement element,
            Color accent, MonsterDefinition[] pool, string art)
        {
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
            map.MapArt = ImportSprite(Root + "/Art/Worlds/Reference/" + art + "-map.png");
            map.MapSize = new Vector2(1080f, 1080f * map.MapArt.rect.height / map.MapArt.rect.width);
            Sprite fieldArt = ImportSprite(Root + "/Art/Worlds/Reference/" + art + "-field.png");
            string explorationPath = Root + "/Art/Worlds/V2/" + id + "-exploration.png";
            if (File.Exists(explorationPath)) fieldArt = ImportSprite(explorationPath);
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
            ConfigureReferenceRoute(map);
            Sprite keeperPortrait = ImportSprite(Root + "/Art/UI/Adventure/Reference/guide-lira.png");
            map.Nodes[1].Portrait = keeperPortrait;
            map.Nodes[3].Portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selection/Enhanced/wanderer.png");
            map.Nodes.First(node => node.Id == "lorekeeper").Portrait = keeperPortrait;
            map.Nodes.First(node => node.Id == "villager").Portrait = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selection/Enhanced/wayfarer.png");
            LanternQuestContent.Configure(map);
            LanternFieldGeometry.Configure(map);
            EditorUtility.SetDirty(map);
            return map;
        }

        private static void ConfigureReferenceRoute(MapDefinition map)
        {
            // These waypoints were traced on the shared Reference map artwork, bottom to top.
            // Existing location IDs are retained while new story stops subdivide the same trail.
            Vector2[] trail =
            {
                new Vector2(.417f,.165f), new Vector2(.442f,.193f), new Vector2(.504f,.214f),
                new Vector2(.498f,.233f), new Vector2(.466f,.251f), new Vector2(.419f,.271f),
                new Vector2(.391f,.284f), new Vector2(.365f,.294f), new Vector2(.357f,.316f),
                new Vector2(.454f,.340f), new Vector2(.504f,.350f), new Vector2(.466f,.368f),
                new Vector2(.379f,.389f), new Vector2(.366f,.415f), new Vector2(.376f,.442f),
                new Vector2(.425f,.452f), new Vector2(.517f,.463f), new Vector2(.619f,.474f),
                new Vector2(.728f,.489f), new Vector2(.716f,.513f), new Vector2(.657f,.533f),
                new Vector2(.594f,.550f), new Vector2(.555f,.563f), new Vector2(.489f,.578f),
                new Vector2(.425f,.593f), new Vector2(.369f,.612f), new Vector2(.413f,.634f),
                new Vector2(.382f,.655f), new Vector2(.417f,.676f), new Vector2(.474f,.704f),
                new Vector2(.600f,.716f), new Vector2(.647f,.733f), new Vector2(.720f,.756f),
                new Vector2(.640f,.774f), new Vector2(.584f,.788f), new Vector2(.593f,.806f),
                new Vector2(.552f,.822f), new Vector2(.479f,.833f), new Vector2(.389f,.854f),
                new Vector2(.448f,.879f), new Vector2(.505f,.894f), new Vector2(.584f,.904f),
                new Vector2(.641f,.926f)
            };
            string[] ids = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy",
                "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            int[] indices = { 0, 8, 12, 18, 20, 22, 24, 25, 29, 32, 38, 42 };
            var routes = new System.Collections.Generic.List<MapRouteDefinition>();
            for (int i = 0; i < ids.Length; i++)
            {
                map.Nodes.First(node => node.Id == ids[i]).Position = trail[indices[i]];
                if (i == 0) continue;
                routes.Add(new MapRouteDefinition
                {
                    FromNodeId = ids[i - 1], ToNodeId = ids[i],
                    Waypoints = trail.Skip(indices[i - 1]).Take(indices[i] - indices[i - 1] + 1).ToArray()
                });
            }
            map.Nodes.First(node => node.Id == "traveler").Position = new Vector2(.688f, .329f);
            map.Nodes.First(node => node.Id == "sparring").Position = new Vector2(.262f, .461f);
            map.Nodes.First(node => node.Id == "villager").Position = new Vector2(.702f, .625f);
            map.Nodes.First(node => node.Id == "rival").Position = new Vector2(.274f, .781f);
            routes.Add(new MapRouteDefinition
            {
                FromNodeId = "keeper", ToNodeId = "traveler",
                Waypoints = new[] { trail[8], trail[9], trail[10], new Vector2(.594f,.328f), new Vector2(.688f,.329f) }
            });
            routes.Add(new MapRouteDefinition
            {
                FromNodeId = "wild-meadow", ToNodeId = "sparring",
                Waypoints = new[] { trail[18], trail[17], trail[16], trail[15], trail[14], new Vector2(.341f,.455f), new Vector2(.262f,.461f) }
            });
            routes.Add(new MapRouteDefinition
            {
                FromNodeId = "lorekeeper", ToNodeId = "villager",
                Waypoints = new[] { trail[24], new Vector2(.558f,.611f), new Vector2(.702f,.625f) }
            });
            routes.Add(new MapRouteDefinition
            {
                FromNodeId = "sentinel", ToNodeId = "rival",
                Waypoints = new[] { trail[32], trail[33], trail[34], new Vector2(.422f,.784f), new Vector2(.274f,.781f) }
            });
            map.Routes = routes.ToArray();

            // The close exploration art uses a separate continuous painted path. Every stop has a
            // permanent position, so progressing never slides a four-stop window across the terrain.
            Vector2[] fieldTrail =
            {
                new Vector2(.494f,.183f), new Vector2(.481f,.225f), new Vector2(.543f,.272f),
                new Vector2(.536f,.315f), new Vector2(.514f,.357f), new Vector2(.576f,.397f),
                new Vector2(.652f,.433f), new Vector2(.727f,.477f), new Vector2(.700f,.507f),
                new Vector2(.625f,.529f), new Vector2(.587f,.559f), new Vector2(.533f,.582f),
                new Vector2(.502f,.605f), new Vector2(.473f,.619f), new Vector2(.499f,.641f),
                new Vector2(.577f,.665f), new Vector2(.638f,.691f), new Vector2(.640f,.714f),
                new Vector2(.566f,.736f), new Vector2(.496f,.757f), new Vector2(.549f,.772f),
                new Vector2(.659f,.788f), new Vector2(.746f,.811f), new Vector2(.786f,.838f)
            };
            var fieldRoutes = new System.Collections.Generic.List<MapRouteDefinition>();
            for (int i = 0; i < ids.Length; i++)
            {
                float y = Mathf.Lerp(fieldTrail[0].y, fieldTrail[fieldTrail.Length - 1].y, i / (float)(ids.Length - 1));
                int upper = Array.FindIndex(fieldTrail, bend => bend.y >= y);
                if (upper < 0) upper = fieldTrail.Length - 1;
                Vector2 point = upper <= 0 ? fieldTrail[0] : Vector2.Lerp(fieldTrail[upper - 1], fieldTrail[upper],
                    Mathf.InverseLerp(fieldTrail[upper - 1].y, fieldTrail[upper].y, y));
                map.Nodes.First(node => node.Id == ids[i]).FieldPosition = point;
                if (i == 0) continue;
                Vector2 previous = map.Nodes.First(node => node.Id == ids[i - 1]).FieldPosition;
                fieldRoutes.Add(new MapRouteDefinition
                {
                    FromNodeId = ids[i - 1], ToNodeId = ids[i],
                    Waypoints = new[] { previous }.Concat(fieldTrail.Where(bend => bend.y > previous.y && bend.y < point.y))
                        .Concat(new[] { point }).ToArray()
                });
            }
            string[] branchIds = { "traveler", "sparring", "villager", "rival" };
            string[] branchOrigins = { "keeper", "wild-meadow", "lorekeeper", "sentinel" };
            float[] clearingX = { .73f, .79f, .45f, .30f };
            for (int i = 0; i < branchIds.Length; i++)
            {
                Vector2 origin = map.Nodes.First(node => node.Id == branchOrigins[i]).FieldPosition;
                // Side clearings leave full-size touch targets apart from the main trail.
                Vector2 clearing = new Vector2(clearingX[i], branchIds[i] == "villager" ? .63f : origin.y + .03f);
                map.Nodes.First(node => node.Id == branchIds[i]).FieldPosition = clearing;
                fieldRoutes.Add(new MapRouteDefinition
                {
                    FromNodeId = branchOrigins[i], ToNodeId = branchIds[i],
                    Waypoints = new[] { origin, new Vector2(Mathf.Lerp(origin.x, clearing.x, .48f), origin.y + .01f), clearing }
                });
            }
            map.FieldRoutes = fieldRoutes.ToArray();
        }

        private static MapRouteDefinition Trace(string from, string to, Vector2[] trail, int start, int end) =>
            new MapRouteDefinition { FromNodeId = from, ToNodeId = to,
                Waypoints = trail.Skip(start).Take(end - start + 1).ToArray() };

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
        private static Canvas CanvasInScene() => UnityEngine.Object.FindFirstObjectByType<Canvas>();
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
