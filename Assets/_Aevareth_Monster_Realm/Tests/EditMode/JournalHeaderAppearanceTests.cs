using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class JournalHeaderAppearanceTests
    {
        [TestCase("Home/Home.unity")]
        [TestCase("World Map/World Map.unity")]
        public void JournalUsesTheDarkTealHeaderInk(string path)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path);
                var header = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true))
                    .Single(item => new SerializedObject(item).FindProperty("_journalButton").objectReferenceValue != null);
                var button = (Button)new SerializedObject(header).FindProperty("_journalButton").objectReferenceValue;
                var icon = button.GetComponentsInChildren<Image>(true).Single(image => image.name.Contains("Action Icon"));
                Assert.That(icon.sprite.name, Is.EqualTo("nav_journal"));
                Assert.That(icon.color, Is.EqualTo(new Color(.063f, .173f, .188f)));
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
