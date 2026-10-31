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
    /// <summary>Read-only native scene captures for the experience review. No saves or authoring.</summary>
    public static class ExperiencePreviewSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        public static void BuildAndRender()
        {
            AdventureSceneBuilder.BuildProgressionAndRender();
            RenderPreviews();
        }
        public static void RenderPreviews()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set an external preview directory.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Canvas canvas = Open("Battle");
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/tideglass-coast.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "/Data/Adventure/Monsters/flampio.asset");
                var screen = canvas.GetComponent<BattleScreen>();
                screen.PreviewBattle(map, map.EncounterPool[0], player, false, 0, 5);
                Capture(canvas, output, "01-battle");
                screen.PreviewBattle(map, map.EncounterPool[0], player, true, 0, 5);
                Capture(canvas, output, "02-skills");
                screen.PreviewBattleGrowth(player, MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(10), 200);
                Capture(canvas, output, "03-evolution");
                canvas = Open("World Map");
                map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
                var world = canvas.GetComponent<WorldMapScreen>();
                world.PreviewWorldSelection(map);
                Capture(canvas, output, "04-worlds");
                canvas = Open("Home");
                Capture(canvas, output, "06-farm");
                HomeSceneBuilder.RenderCollectionPreviews(canvas, output, "07-collection");
                CaptureTrainingStates(canvas, output);
            }
            finally { RestoreScenes(previous); }
        }

        private static void CaptureTrainingStates(Canvas canvas, string output)
        {
            var catalog = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var session = new WorldSession();
            BattleSkill move = BattleSkills.ForElement(MapElement.Water)[0];
            session.TryLearnSkill("leafkit", move.Id, "leafkit", catalog);
            var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
            try
            {
                if (view == null || !view.OpenDetail(session, "leafkit", "leafkit", null))
                    throw new InvalidOperationException("Monster detail preview unavailable.");
                view.SetTab(true);
                InputField input = view.GetComponentsInChildren<InputField>(true).Single(field => field.name == "Monster Skill Search");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                input.text = "Bubble";
                typeof(MonsterCodexView).GetMethod("SkillSearchChanged", flags).Invoke(view, new object[] { input.text });
                int index = Enumerable.Range(0, BattleSkills.All.Count).First(i => BattleSkills.All[i] == move);
                typeof(MonsterCodexView).GetMethod("ChooseMonsterSkill", flags).Invoke(view, new object[] { index });
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "08-training-selected-portrait.png"), view.ApplyLayout);
                input.text = "No matching skill";
                typeof(MonsterCodexView).GetMethod("SkillSearchChanged", flags).Invoke(view, new object[] { input.text });
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "09-training-empty-portrait.png"), view.ApplyLayout);
            }
            finally { view?.Close(); }
        }

        private static Canvas Open(string name)
        {
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + name + "/" + name + ".unity", OpenSceneMode.Single);
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).First();
        }
        private static void Capture(Canvas canvas, string output, string name)
        {
            foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
            {
                if (text.font != null) text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
                text.SetAllDirty();
            }
            RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, name + "-portrait.png"));
            RenderPreview(canvas, canvas.worldCamera, 1920, 1080, Path.Combine(output, name + "-wide.png"));
        }
    }
}
