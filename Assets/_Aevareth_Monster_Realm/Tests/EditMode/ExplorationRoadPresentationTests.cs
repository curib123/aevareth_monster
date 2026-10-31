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
        public void SavedAdventureKeepsThePortraitOrientation()
        {
            Assert.That(PlayerSettings.defaultInterfaceOrientation, Is.EqualTo(UIOrientation.Portrait));
        }

        [Test]
        public void FailedSaveStillExplainsTheErrorInTheExistingDialogueView()
        {
            string temporary = Path.Combine(Path.GetTempPath(), "aevareth-road-error-" + Guid.NewGuid().ToString("N"));
            string blocked = Path.Combine(temporary, "blocked");
            Directory.CreateDirectory(blocked);
            var scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            var courseScene = EditorSceneManager.OpenScene(Root + "Scenes/Platformer/Verdant Reach.unity", OpenSceneMode.Additive);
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
                var course = courseScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                course.gameObject.SetActive(true);
                course.Bind(screen);
                typeof(WorldMapScreen).GetMethod("ShowFeedback", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, new object[] { session.LastError });
                var dialogue = screen.GetComponentInChildren<StoryDialogueView>(true);
                Assert.That(dialogue.IsOpen, Is.True, "Removing guide cards must not hide failed saves.");
                Assert.That(dialogue.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains(session.LastError)), Is.True);
                Assert.That(session.Progress.CurrentMapId, Is.Empty, "The failed save cannot claim success.");
            }
            finally
            {
                EditorSceneManager.CloseScene(courseScene, true);
                EditorSceneManager.CloseScene(scene, true);
                File.Delete(blocked); Directory.Delete(temporary);
            }
        }
    }
}
