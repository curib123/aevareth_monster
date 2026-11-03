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
        public void JournalIsAbsentFromTheHeader(string path)
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path);
                var headers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)).ToArray();
                Assert.That(headers, Is.Not.Empty);
                foreach (var header in headers)
                    Assert.That(new SerializedObject(header).FindProperty("_journalButton").objectReferenceValue, Is.Null);
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
