using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class MonsterStageSizingAuthoring
    {
        /// <summary>Disposable saved-scene camera evidence; no battle authority or player saves are run.</summary>
        public static void RenderBattleSizes()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            output = Path.GetFullPath(output);
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(
                Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Preview output must remain outside Assets.");
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Choose a fresh preview directory.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            int shots = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>(); var stage = screen.GetComponent<BattleStageLayout>();
                foreach (string world in RealmAdventureContent.WorldIds)
                {
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world + ".asset");
                    var common = map.EncounterPool.First(monster => monster.Type == MonsterType.Common);
                    for (int form = 1; form <= MonsterGrowth.MaxEvolutionStage; form++)
                    {
                        int level = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(value => common.GetEvolutionStage(value) == form);
                        Render(map, common, level, 540, 960, "stage-" + form);
                    }
                    Render(map, common, 100, 540, 1200, "stage-3-tall");
                    Render(map, common, 100, 660, 880, "stage-3-compact");
                    foreach (MonsterType type in new[] { MonsterType.Rare, MonsterType.Legendary, MonsterType.AncientGuardian })
                        Render(map, families.Single(monster => monster.Element == map.Element && monster.Type == type), 100, 540, 960, type.ToString().ToLowerInvariant());
                }
                void Render(MapDefinition map, MonsterDefinition monster, int level, int width, int height, string label)
                {
                    screen.PreviewBattle(map, monster, monster, true, MonsterGrowth.ExperienceForLevel(level), level);
                    StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, width, height,
                        Path.Combine(output, map.Id + "-" + label + ".png"), stage.RefreshItemDrawerLayout);
                    shots++;
                }
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && !string.IsNullOrEmpty(item.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            File.WriteAllText(Path.Combine(output, "evidence.txt"), "Native saved battle camera previews; no gameplay, device or save verification.\n" +
                "Unity=" + Application.unityVersion + "\nSession=" + Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION") +
                "\nShots=" + shots + "\nAll ten elements; both battle sides; three ordinary stages; Stage 3 tall/compact; Rare, Legendary and locked Ancient.\n");
            Debug.Log("MONSTER_BATTLE_PREVIEWS: " + shots + " at " + output);
        }
    }
}
