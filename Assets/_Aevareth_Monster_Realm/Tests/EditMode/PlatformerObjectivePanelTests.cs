using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerObjectivePanelTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void EveryCompletedWorldContinuesToTheNextChapterAndKeepsCompletedHistory()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            var session = new WorldSession { ExplorationContent = false };
            for (int index = 0; index < worlds.Length - 1; index++)
            {
                var map = worlds[index];
                ProgressCommand(session.Progress, "SetCurrentMap", map.Id);
                Assert.That(session.GetQuestObjective(), Is.Not.Null.And.Not.Empty, map.Id);
                foreach (var objective in RealmAdventureCatalog.Load().WorldStories.Single(story => story.WorldId == map.Id)
                    .GameplayObjectives.Where(objective => objective.Kind == GameplayObjectiveKind.Main))
                    ProgressCommand(session.Progress, "RecordGameplayObjective", map.Id, objective.Id);
                ProgressCommand(session.Progress, "RecordGameplayEncounterVictory", map.Id, map.GuardianChallengeNodeId);

                var progress = session.Progress;
                Assert.That(session.GetQuestObjective(), Does.Contain(worlds[index + 1].DisplayName), map.Id);
                Assert.That(CampaignJournal.TryGetDestinationFor(session, out string world, out string location), Is.True, map.Id);
                Assert.That(world, Is.EqualTo(map.Id));
                Assert.That(map.Nodes.Single(node => node.Id == location).Trigger, Is.EqualTo(NodeTrigger.Portal));
                Assert.That(session.GetGameplayObjectives(map).Where(objective => !objective.Optional && !objective.Id.StartsWith("continue/"))
                    .All(objective => objective.Completed), Is.True, map.Id);
                Assert.That(session.Progress, Is.SameAs(progress), "Reading objectives must never publish progress.");
            }
            ProgressCommand(session.Progress, "SetCurrentMap", worlds[0].Id);
            Assert.That(session.GetQuestObjective(), Does.Contain(worlds.Last().DisplayName));
            Assert.That(session.GetGameplayObjectives(worlds[0]).Single(objective => objective.Id == "verdant-hunt").Completed, Is.True);
        }

        [Test]
        public void AuthenticatedCompletedWorldsKeepTheirAccessAndHistoryAfterNewObjectivesAreAuthored()
        {
            var session = new WorldSession { ExplorationContent = false };
            var map = RealmAdventureCatalog.Load().Worlds[0];
            ProgressCommand(session.Progress, "SetCurrentMap", map.Id);
            ProgressCommand(session.Progress, "GrantStoryFlag", "campaign-legacy-completion:" + map.Id);
            Assert.That(session.GetQuestObjective(), Does.Contain(RealmAdventureCatalog.Load().Worlds[1].DisplayName));
            Assert.That(session.GetGameplayObjectives(map).Single(objective => objective.Id == "verdant-hunt").Completed, Is.True);
            Assert.That(session.Progress.HasGameplayObjective(map.Id, "verdant-hunt"), Is.False,
                "Displaying grandfathered completion must not invent achievements or rewards.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClearpaneSparringMilestoneNeedsBothProofsAndGrantsOneKit(bool battleFirst)
        {
            ValidationSession.RequireSafeStorage();
            var scenario = RealmAdventureCatalog.Load();
            var map = scenario.Worlds.Single(world => world.Id == "clearpane-terraces");
            const string id = "clearpane-sparring-bond", claim = "scenario-reward:gameplay-objective/clearpane-terraces/" + id;
            string directory = Path.Combine(Aevareth.Core.JourneySavePaths.DirectoryPath, "clearpane-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            try
            {
                File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion +
                    ",\"storyFlags\":[\"campaign-legacy-access:clearpane-terraces\"]}");
                var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                var commerce = CommerceCatalog.Load();
                WorldSession Open()
                {
                    var loaded = new WorldSession(path) { ExplorationContent = false };
                    Assert.That(loaded.TryInitializeAdventure(scenario, commerce, starter.Id, new[] { starter }), Is.True, loaded.LastError);
                    return loaded;
                }

                var session = Open();
                Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                Assert.That(session.GetGameplayObjectives(map).Single(task => task.Id == id).Optional, Is.True);

                void SetupProof(bool battle)
                {
                    if (battle) ProgressCommand(session.Progress, "RecordGameplayEncounterVictory", map.Id, "gameplay-trainer-003");
                    else ProgressCommand(session.Progress, "RecordGameplayBattle", map.Id, "habitat-glasswing", "glasswing", true, true);
                    Assert.That(session.TryEnterWorld(map), Is.True, session.LastError);
                    session = Open();
                }

                SetupProof(battleFirst);
                Assert.That(session.Progress.GetItemCount(ItemIds.FieldRecoveryKit), Is.Zero);
                Assert.That(session.Progress.HasScenarioAchievement(id), Is.False);
                SetupProof(!battleFirst);
                Assert.That(session.Progress.HasScenarioAchievement(id), Is.True);
                Assert.That(File.ReadAllText(path), Does.Contain("\"" + claim + "\""));
                Assert.That(session.GetGameplayObjectives(map).Single(task => task.Id == id).Completed, Is.True);
                Assert.That(session.Progress.GetItemCount(ItemIds.FieldRecoveryKit), Is.EqualTo(1));
                Assert.That(session.IsWorldCompleted(map), Is.False);
                SetupProof(true);
                SetupProof(false);
                Assert.That(session.Progress.GetItemCount(ItemIds.FieldRecoveryKit), Is.EqualTo(1));
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void ProgressCommand(WorldProgress progress, string method, params object[] args) =>
            typeof(WorldProgress).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(progress, args);

        [Test]
        public void LaterCampaignMapsIncreaseRequiredObjectivesWithoutMissingOrDuplicateDefinitions()
        {
            var catalog = RealmAdventureCatalog.Load();
            int previous = 0, first = 0;
            foreach (var map in catalog.Worlds.Where(map => !map.IsEndless))
            {
                var objectives = catalog.WorldStories.Single(story => story.WorldId == map.Id).GameplayObjectives;
                Assert.That(objectives.Select(objective => objective.Id).Distinct().Count(), Is.EqualTo(objectives.Length), map.Id);
                Assert.That(ScenarioValidation.ValidateGameplayObjectives(catalog, map.Id), Is.Empty, map.Id);
                int required = objectives.Count(objective => objective.Kind == GameplayObjectiveKind.Main) + 1;
                if (first == 0) first = required;
                Assert.That(required, Is.GreaterThanOrEqualTo(previous), map.Id);
                previous = required;
            }
            Assert.That(previous, Is.GreaterThan(first + 2));
        }

        [Test]
        public void EverySavedCourseBindsItsObjectiveText()
        {
            var courses = AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(prefab => prefab.GetComponent<PlatformerAdventureView>() != null).ToArray();
            Assert.That(courses.Length, Is.EqualTo(RealmAdventureCatalog.Load().Worlds.Length));
            foreach (var course in courses) AssertObjectiveBinding(course.GetComponent<PlatformerAdventureView>());
        }

        [Test]
        public void AuthoredRequiredObjectivesFitAtTheSavedMinimumSize()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/VerdantCourse.prefab");
            var panel = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
            var objective = (Text)new SerializedObject(panel).FindProperty("_objective").objectReferenceValue;
            Vector2 space = objective.rectTransform.rect.size;
            var settings = objective.GetGenerationSettings(space);
            settings.fontSize = objective.resizeTextMinSize;
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var measured = new TextGenerator();
            foreach (var task in RealmAdventureCatalog.Load().WorldStories.SelectMany(story => story.GameplayObjectives)
                .Where(task => task.Kind == GameplayObjectiveKind.Main))
                Assert.That(measured.GetPreferredHeight(task.Title, settings), Is.LessThanOrEqualTo(space.y * settings.scaleFactor + .5f), task.Title);
        }

        [Test]
        public void EverySavedCourseSceneKeepsItsObjectiveBinding()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { Root + "Scenes/Platformer" }))
            {
                var scene = EditorSceneManager.OpenPreviewScene(AssetDatabase.GUIDToAssetPath(guid));
                try
                {
                    var view = scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    AssertObjectiveBinding(view);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }

        private static void AssertObjectiveBinding(PlatformerAdventureView view)
        {
            var panel = new SerializedObject(view).FindProperty("_objectivePanel").objectReferenceValue as PlatformerObjectivePanel;
            Assert.That(panel, Is.Not.Null, view.name);
            var fields = new SerializedObject(panel);
            var objective = fields.FindProperty("_objective").objectReferenceValue as Text;
            var title = fields.FindProperty("_worldName").objectReferenceValue as Text;
            Assert.That(objective, Is.Not.Null, view.name + " needs an authored objective, not just the world name.");
            Assert.That(objective.transform.parent, Is.SameAs(panel.transform));
            Assert.That(objective.gameObject.activeSelf && objective.enabled, Is.True, view.name);
            Assert.That(objective.raycastTarget, Is.False);
            Assert.That(objective.font, Is.SameAs(title.font));
            Assert.That(objective.fontStyle, Is.EqualTo(FontStyle.Bold), view.name);
            Assert.That(objective.resizeTextForBestFit, Is.True, view.name);
            Assert.That(objective.resizeTextMinSize, Is.GreaterThanOrEqualTo(28), view.name);
            Assert.That(objective.resizeTextMaxSize, Is.InRange(34, title.fontSize), view.name);
            Assert.That(objective.color, Is.EqualTo((Color)new Color32(49, 29, 17, 255)), view.name);
            Assert.That(title.rectTransform.anchoredPosition.y - title.rectTransform.sizeDelta.y * .5f,
                Is.GreaterThan(objective.rectTransform.anchoredPosition.y + objective.rectTransform.sizeDelta.y * .5f), view.name);
        }

        [TestCase("verdant-reach", 960)]
        [TestCase("tideglass-coast", 960)]
        [TestCase("tideglass-coast", 1200)]
        public void SavedObjectiveShowsTheGameplayTaskAndRefreshesForTheBoss(string worldId, int height)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            var ownerObject = new GameObject("Objective test authority");
            ownerObject.SetActive(false);
            try
            {
                var session = new WorldSession { ExplorationContent = false };
                typeof(WorldProgress).GetMethod("SetCurrentMap", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(session.Progress, new object[] { worldId });
                ProgressCommand(session.Progress, "GrantStoryFlag", "campaign-legacy-access:" + worldId); // a fresh session locks every later world
                var owner = ownerObject.AddComponent<WorldMapScreen>();
                SetField(owner, "_session", session);
                SetField(owner, "_currentMap", map);
                var course = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var panel = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
                var objective = new SerializedObject(panel).FindProperty("_objective").objectReferenceValue as Text;
                Assert.That(objective, Is.Not.Null);
                panel.Bind(owner);
                Assert.That(objective.text, Is.EqualTo(session.GetQuestObjective()).And.Not.Empty);

                string directory = Environment.GetEnvironmentVariable("AEVARETH_OBJECTIVE_PREVIEW_DIR");
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                    course.gameObject.SetActive(true);
                    (new SerializedObject(course).FindProperty("_pauseRoot").objectReferenceValue as GameObject)?.SetActive(false);
                    var camera = course.CourseCamera;
                    camera.scene = scene;
                    var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    Action layout = () =>
                    {
                        foreach (var safe in canvas.GetComponentsInChildren<AevarethSafeArea>(true))
                            typeof(AevarethSafeArea).GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(safe, null);
                    };
                    typeof(StartupSceneBuilder).GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic)
                        .Invoke(null, new object[] { canvas, camera, 540, height,
                            Path.Combine(directory, worldId + "-objective-540x" + height + ".png"), layout });
                }

                foreach (var task in RealmAdventureCatalog.Load().WorldStories.Single(story => story.WorldId == worldId)
                    .GameplayObjectives.Where(item => item.Kind == GameplayObjectiveKind.Main))
                    typeof(WorldProgress).GetMethod("RecordGameplayObjective", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(session.Progress, new object[] { worldId, task.Id });
                panel.Refresh();
                Assert.That(objective.text, Is.EqualTo("Defeat the world boss."));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ownerObject);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void ObjectiveCompactsGenericJournalClueWithoutDroppingOtherDirections()
        {
            var format = typeof(PlatformerObjectivePanel).GetMethod("ActionText", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(format.Invoke(null, new object[]
            {
                "A woodland chapter · The Evidence. Follow its clue in the Journey Journal."
            }), Is.EqualTo("The Evidence · check the Journal."));
            Assert.That(format.Invoke(null, new object[]
            {
                "Concord Homecoming — all ten guardians have answered. Follow the passage back to Verdant Reach."
            }), Is.EqualTo("all ten guardians have answered. Follow the passage back to Verdant Reach."));
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
