using System;
using System.Linq;
using System.IO;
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
    public sealed class ExplorationRoadPresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("verdant-reach")] [TestCase("tideglass-coast")] [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")] [TestCase("stormforge-reach")] [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")] [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")] [TestCase("astral-reverie")]
        public void ExplorationArtworkPreservesItsAuthoredSourceResolution(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            Assert.That(map.ExplorationArt, Is.Not.Null, id);
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map.ExplorationArt)) as TextureImporter;
            Assert.That(importer, Is.Not.Null, id);
            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            Assert.That(map.ExplorationArt.texture.width, Is.EqualTo(sourceWidth), id + " source width");
            Assert.That(map.ExplorationArt.texture.height, Is.EqualTo(sourceHeight), id + " source height");
        }

        [Test]
        public void SavedExplorationScreenKeepsThePortraitOrientation()
        {
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var field = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                Assert.That(PlayerSettings.defaultInterfaceOrientation, Is.EqualTo(UIOrientation.Portrait));
                Assert.That(new SerializedObject(field).FindProperty("_allowLandscapeRotation").boolValue, Is.False,
                    "Exploration must not override the portrait player orientation on Android.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void FailedSaveStillExplainsTheErrorInTheExistingDialogueView()
        {
            string temporary = Path.Combine(Path.GetTempPath(), "aevareth-road-error-" + Guid.NewGuid().ToString("N"));
            string blocked = Path.Combine(temporary, "blocked");
            Directory.CreateDirectory(blocked);
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var session = new WorldSession(Path.Combine(blocked, "world.json"));
                Directory.Delete(blocked); File.WriteAllText(blocked, "Prevent save directory creation.");
                session.SelectMap(map);
                Assert.That(session.LastError, Does.Contain("could not be saved"));
                var screen = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(screen, session);
                screen.PreviewMap(map);
                typeof(WorldMapScreen).GetMethod("ShowFeedback", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, new object[] { session.LastError });
                var dialogue = screen.GetComponentInChildren<StoryDialogueView>(true);
                Assert.That(dialogue.IsOpen, Is.True, "Removing guide cards must not hide failed saves.");
                Assert.That(dialogue.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains(session.LastError)), Is.True);
                Assert.That(session.Progress.CurrentMapId, Is.Empty, "The failed save cannot claim success.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                File.Delete(blocked); Directory.Delete(temporary);
            }
        }
        [Test]
        public void ExplorationHasNoFloatingTextGuidesAndMarkersKeepTheirTerrainPositions()
        {
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                screen.PreviewMap(map);
                var field = screen.GetComponentInChildren<AdventureFieldView>(true);
                field.ShowFeedback("Travelling to the next stop");
                field.ApplyLayout();
                typeof(AdventureFieldView).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(field, null);
                string[] guides = { "Field Feedback", "FieldGuideButton", "Field Objective Caption", "Field Objective", "Field Location Nameplate", "Field Location Title", "Field Location Type" };
                Assert.That(field.GetComponentsInChildren<Transform>().Any(t => guides.Contains(t.name)), Is.False);
                foreach (var button in field.GetComponentsInChildren<FieldNodeButton>())
                {
                    var landing = (RectTransform)button.transform.parent;
                    string id = landing.name.Substring("FieldLocation_".Length);
                    Assert.That(landing.parent, Is.SameAs(field.Scroll.content), id + " moved off its terrain.");
                    Assert.That(landing.anchoredPosition, Is.EqualTo(field.GetNodePosition(id)));
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

    }
}
