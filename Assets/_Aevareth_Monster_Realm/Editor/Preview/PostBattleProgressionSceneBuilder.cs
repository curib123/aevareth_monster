using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>
    /// Camera previews of the saved Battle Victory card while it presents each progression phase: two fighters'
    /// EXP shares, a level-up, the in-card evolution, and the Skill Unlock modal (reveal, free-slot equip, full
    /// loadout choice). Previews use read-only sample receipts and never open a session or write a save.
    /// </summary>
    public static class PostBattleProgressionSceneBuilder
    {
        public static void RenderPreviews()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Progression previews require a closed batch Editor and AEVARETH_TEST_SESSION.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set an external preview directory.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(AdventureUiBuilder.Root + "/Scenes/Battle/Battle.unity", OpenSceneMode.Single);
                Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                    .Single(value => value.name == "Battle Canvas");
                BattleScreen screen = canvas.GetComponent<BattleScreen>();
                var controller = canvas.GetComponentInChildren<ProgressionSequenceController>(true);
                var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { AdventureUiBuilder.Root + "/Data/Adventure/Monsters" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdventureUiBuilder.Root + "/Data/Adventure/Maps/verdant-reach.asset");
                MonsterDefinition lead = monsters.First(value => value.Id == "flampio");
                MonsterDefinition partner = monsters.First(value => value.Id == "leafkit");
                int before = MonsterGrowth.ExperienceForLevel(9), after = MonsterGrowth.ExperienceForLevel(10) + 40;
                var records = new[] { MonsterProgressionRecord.Preview(lead, before, after),
                    MonsterProgressionRecord.Preview(partner, MonsterGrowth.ExperienceForLevel(7) + 10, MonsterGrowth.ExperienceForLevel(7) + 90) };
                var learnset = SkillLearning.Progression(lead).Where(skill => skill != records[0].NewSkills.FirstOrDefault()).ToArray();
                var two = learnset.Take(2).ToArray();
                var four = learnset.Take(4).ToArray();

                Capture("1-exp-second-fighter", 1, ProgressionPhase.Experience, .55f, null);
                Capture("2-level-up", 0, ProgressionPhase.LevelUp, .5f, null);
                Capture("3-evolving", 0, ProgressionPhase.Evolution, .55f, null);
                Capture("4-evolved", 0, ProgressionPhase.EvolutionComplete, 1f, null);
                Capture("5-skill-reveal", 0, ProgressionPhase.SkillUnlocked, .45f, two);
                Capture("6-skill-equipped", 0, ProgressionPhase.SkillLearned, 1f, two);
                Capture("7-skill-choice", 0, ProgressionPhase.SkillChoice, 1f, four);
                Capture("8-skill-kept", 0, ProgressionPhase.SkillLearned, 1f, four);
                Capture("9-summary", 1, ProgressionPhase.Summary, 1f, null);
                Capture("tall-skill-choice", 0, ProgressionPhase.SkillChoice, 1f, four, 1080, 2400);
                Capture("tablet-skill-equipped", 0, ProgressionPhase.SkillLearned, 1f, two, 1536, 2048);
                Capture("tall-evolved", 0, ProgressionPhase.EvolutionComplete, 1f, null, 1080, 2400);
                Capture("short-level-up", 0, ProgressionPhase.LevelUp, .5f, null, 1080, 1620);

                void Capture(string name, int index, ProgressionPhase phase, float time, BattleSkill[] loadout,
                    int width = 1080, int height = 1920)
                {
                    var record = records[index];
                    var monster = index == 0 ? lead : partner;
                    RenderPreview(canvas, canvas.worldCamera, width, height, Path.Combine(output, "progression-" + name + ".png"), () =>
                    {
                        canvas.GetComponent<PortraitFrame>().ApplyLayout();
                        screen.PreviewBattle(map, map.EncounterPool[0], monster, false, record.AfterExperience, 1);
                        screen.PreviewResultModal(monster, phase == ProgressionPhase.Summary ? record.FinalLevel : record.BeforeLevel, true);
                        controller.Preview(record, phase, time, loadout);
                        screen.PreviewResultProgression(records, phase == ProgressionPhase.Summary ? -1 : index, .2f);
                    });
                }
                Debug.Log("PROGRESSION_PREVIEWS 13 camera images at " + output);
            }
            finally
            {
                if (previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
