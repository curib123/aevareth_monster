using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class TrainerExplorationPresentationTests
    {
        private static string RegisteredScenePath(string world)
        {
            var atlas = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var entries = new SerializedObject(owner).FindProperty("_courseScenes");
                var entry = Enumerable.Range(0, entries.arraySize).Select(entries.GetArrayElementAtIndex).Single(value =>
                    (value.FindPropertyRelative("Map").objectReferenceValue as MapDefinition)?.Id == world);
                return entry.FindPropertyRelative("ScenePath").stringValue;
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }
        }
        public static IEnumerable<int> Courses => Enumerable.Range(0, PlatformerCourseAudit.WorldIds.Length);
        [TestCaseSource(nameof(Courses))]
        public void SavedTrainerActorsUseTheirCharacterAssetsAndRemainGrounded(int index)
        {
            const string root = "Assets/_Aevareth_Monster_Realm/";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/" + PlatformerCourseAudit.WorldIds[index] + ".asset");
            var scene = EditorSceneManager.OpenPreviewScene(RegisteredScenePath(map.Id));
            map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "Data/Adventure/Maps/" + PlatformerCourseAudit.WorldIds[index] + ".asset");
            var course = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlatformerStoryPresentation>(true)).Single().gameObject;
            try
            {
                var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                int trainers = 0;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (actor.FindPropertyRelative("WorldId").stringValue != map.Id) continue;
                    var node = map.Nodes.SingleOrDefault(value => value.Id == actor.FindPropertyRelative("LocationId").stringValue);
                    if (node == null || node.Trigger != NodeTrigger.Trainer) continue;
                    var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    var body = PlatformerWorldSceneAuthoring.TrainerBody(visual);
                    Assert.That(body, Is.Not.Null, map.Id + "/" + node.Id);
                    Assert.That(body.sprite, Is.SameAs(PlatformerWorldSceneAuthoring.TrainerCharacterSprite(map, node, node.Speaker ?? string.Empty)), node.Id);
                    Assert.That(MonsterStageSizing.Load().TryGetForm(body.sprite, out _), Is.False, "Exploration must show the trainer, not their monster.");
                    Assert.That(body.bounds.size.y, Is.InRange(1.5f, 2.3f), node.Id);
                    if (body.transform.parent != null && body.transform.parent.name == "Artwork")
                        Assert.That(Mathf.Abs(body.bounds.min.y - visual.transform.position.y), Is.LessThan(.08f), node.Id);
                    var label = visual.transform.Find("Location Label");
                    var shadow = visual.transform.Find("Location Label Shadow");
                    if (label != null && shadow != null)
                        Assert.That(Vector3.Distance(label.position, shadow.position), Is.LessThan(.04f), "Keep the caption shadow aligned: " + node.Id);
                    trainers++;
                }
                Assert.That(trainers, Is.GreaterThan(0), map.Id + " must retain its authored trainers.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
