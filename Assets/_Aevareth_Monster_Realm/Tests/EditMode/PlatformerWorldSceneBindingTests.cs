using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldSceneBindingTests
    {
        [Test]
        public void SavedWorldSceneContainsTheInactiveCourseBoundToItsAdventureOwner()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var owner = roots.SelectMany(r => r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var courses = roots.SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).ToArray();
                Assert.That(courses.Length, Is.EqualTo(1));
                var course = courses[0];
                Assert.That(course.gameObject.activeSelf, Is.False, "The incomplete course must not replace the live story flow yet.");
                Assert.That(PrefabUtility.IsPartOfPrefabInstance(course), Is.True);
                Assert.That(new SerializedObject(course).FindProperty("_owner").objectReferenceValue, Is.EqualTo(owner));
                Assert.That(new SerializedObject(course).FindProperty("_controls").objectReferenceValue, Is.Not.Null);
                var points = new SerializedObject(course).FindProperty("_storyPoints");
                Assert.That(points.arraySize, Is.EqualTo(29));
                for (int i = 0; i < points.arraySize; i++)
                    Assert.That(points.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
