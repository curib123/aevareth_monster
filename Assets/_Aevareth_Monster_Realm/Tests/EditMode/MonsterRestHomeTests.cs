using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterRestHomeTests
    {
        private SceneSetup[] _previous;
        private Canvas _canvas;
        [SetUp] public void SetUp()
        {
            _previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            _canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
        }
        [TearDown] public void TearDown()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [Test] public void HomeProvidesHorizontalMonsterCollectionWithoutFarmNavigation()
        {
            var collection = _canvas.GetComponentsInChildren<ScrollRect>(true).FirstOrDefault(item => item.name == "Monster Collection");
            Assert.That(collection, Is.Not.Null, "Home must show the automatic resting collection directly.");
            Assert.That(collection.horizontal && !collection.vertical, Is.True);
            Assert.That(collection.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            Assert.That(_canvas.GetComponentsInChildren<Button>(true).Any(button => button.name == "SanctuaryButton" && button.gameObject.activeInHierarchy), Is.False);
            Assert.That(_canvas.GetComponent<SanctuaryScreen>(), Is.Null, "Retired farm actions must not be reachable from Home.");
            Assert.That(_canvas.GetComponentsInChildren<CompanionCollectionView>(true).Length, Is.EqualTo(1), "Selection and training remain available.");
        }
    }
}
