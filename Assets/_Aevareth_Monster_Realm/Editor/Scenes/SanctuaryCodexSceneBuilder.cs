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
    public static class SanctuaryCodexSceneBuilder
    {
        public static void BuildAndRender(){HomeSceneBuilder.Build();RenderPreviews();}

        /// <summary>Renders the saved monster skills view without changing scenes or player saves.</summary>
        public static void RenderSkillsPreview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string sessionToken = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrEmpty(sessionToken) || string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");

            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(AdventureUiBuilder.Root + "/Scenes/Home/Home.unity", OpenSceneMode.Single);
                var canvas = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Canvas>()).Single();
                var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
                if (canvas.worldCamera == null || view == null || !view.OpenDetail(new WorldSession(), "flampio", "flampio", null))
                    throw new InvalidOperationException("The saved Home monster details preview is incomplete.");
                view.SetTab(true);
                RenderPreview(canvas, canvas.worldCamera, 540, 960, Path.Combine(output, "codex-skills.png"), view.ApplyLayout);
            }
            finally { RestoreScenes(previous); }
        }

        public static void RenderPreviews()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (!Aevareth.Core.JourneySavePaths.IsTestSession || string.IsNullOrWhiteSpace(output) ||
                Path.GetFullPath(output).StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use a scoped test session and an output directory outside Assets.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(AdventureUiBuilder.Root + "/Scenes/Home/Home.unity", OpenSceneMode.Single);
                var canvas = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Canvas>()).Single();
                foreach (var panel in canvas.GetComponentsInChildren<AdsTestPanel>(true)) panel.gameObject.SetActive(false);
                var hub = canvas.GetComponent<HomeHubScreen>();
                var view = canvas.GetComponentInChildren<MonsterCodexView>(true);
                var sizes = new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200), new Vector2Int(768, 1024), new Vector2Int(1280, 720) };
                void Draw(string name, Action layout)
                {
                    foreach (var size in sizes)
                        RenderPreview(canvas, canvas.worldCamera, size.x, size.y,
                            Path.Combine(output, name + "-" + size.x + "x" + size.y + ".png"), layout);
                }
                void Invoke(string name, params object[] args) => typeof(MonsterCodexView)
                    .GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, args);

                Draw("home", hub.ApplyLayout);
                var catalog = canvas.GetComponent<HomeScreen>().MonsterCatalog;
                var divine = catalog.First(monster => monster != null && !monster.IsRetired && monster.Kind == MonsterKind.Divine);
                // Plain save data exercises the same legacy load and recovery paths as a player's journey.
                string path = Path.Combine(output, "preview-" + Guid.NewGuid().ToString("N") + ".json");
                File.WriteAllText(path, "{\"version\":14,\"activeMonsterId\":\"flampio\",\"equippedMonsterIds\":[\"leafkit\",\"flampio\"]," +
                    "\"capturedMonsterIds\":[\"leafkit\",\"aquafin\",\"bramblekin\",\"sparkit\",\"" + divine.Id + "\"]," +
                    "\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":0},{\"monsterId\":\"leafkit\",\"hp\":10}]}");
                var session = new WorldSession(path);
                session.TrySetMonsterSleeping(catalog.First(monster => monster != null && monster.Id == "leafkit"), true);
                view.Open(session, "flampio", null);
                Draw("codex-grid", view.ApplyLayout);
                Invoke("ShowOwnedLibrary");
                Draw("codex-party", view.ApplyLayout);
                Invoke("ShowDivineLibrary");
                Draw("codex-divine", view.ApplyLayout);
                if (!view.OpenDetail(session, "flampio", divine.Id, null)) throw new InvalidOperationException("Missing Divine detail.");
                view.SelectForm(2);
                Draw("divine-evolution", view.ApplyLayout);
                if (!view.OpenDetail(session, "flampio", "leafkit", null)) throw new InvalidOperationException("Missing owned detail.");
                Draw("codex-detail", view.ApplyLayout);
                Invoke("RequestCollectionRemoval");
                Draw("codex-release", view.ApplyLayout);
                Invoke("CancelCollectionRemoval");
                view.SelectForm(4);
                Draw("codex-essence", view.ApplyLayout);
                view.SetTab(true);
                Draw("codex-skills", view.ApplyLayout);
                Invoke("ShowMonsterTab", 2);
                Draw("codex-growth", view.ApplyLayout);
                view.Open(session, "flampio", null);
                view.SetFilter("no such monster", -1, CodexDiscovery.All);
                Draw("codex-empty", view.ApplyLayout);
                // A full party shows every slot state, and equipping a reserve then opens the replacement choice.
                session.TryEquipMonster("bramblekin", "flampio", catalog);
                session.TryEquipMonster("sparkit", "flampio", catalog);
                view.Open(session, "flampio", null);
                Invoke("ShowOwnedLibrary");
                Draw("codex-party-full", view.ApplyLayout);
                var instance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var index = (MonsterCodexIndex)typeof(MonsterCodexView).GetField("_index", instance).GetValue(view);
                Invoke("BindPartyOverview");
                Invoke("BeginPartyReplacement", index.Entries.First(entry => entry.Id == "aquafin"), null);
                var third = ((Array)typeof(MonsterCodexView).GetField("_partySlots", instance).GetValue(view)).GetValue(2);
                ((UnityEngine.UI.Button)third.GetType().GetField("Candidate").GetValue(third)).onClick.Invoke();
                Draw("codex-replace", view.ApplyLayout);
                view.Close();
            }
            finally { RestoreScenes(previous); }
        }
    }
}
