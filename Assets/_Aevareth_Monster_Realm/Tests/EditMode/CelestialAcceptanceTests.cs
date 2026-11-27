using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CelestialAcceptanceTests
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
        [Test] public void CodexProvidesOneContinuousVerticalListForAllPublicWildSpecies()
        {
            var view = _canvas.GetComponentInChildren<MonsterCodexView>(true);
            view.Open(new WorldSession(), "flampio", null);
            var scroll = view.GetComponentsInChildren<ScrollRect>().FirstOrDefault(s => s.name == "Codex Monster Scroll");
            Assert.That(scroll, Is.Not.Null, "The approved Codex replaces pagination with a real vertical scroll.");
            Assert.That(scroll.vertical && !scroll.horizontal, Is.True);
            int familyCount=Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters().Count(family=>family.kind==MonsterKind.Wild&&!family.retired);
            Assert.That(scroll.content.GetComponentsInChildren<MonsterCodexCard>().Length,Is.EqualTo(familyCount));
            Assert.That(view.GetComponentsInChildren<Button>().Any(b => b.name == "CodexNextPage"), Is.False);
        }
        [Test] public void HomeHasCircularAvatarAndInertCurrencyAndBagComponents()
        {
            var images = _canvas.GetComponentsInChildren<Image>(true);
            var avatar = images.FirstOrDefault(i => i.name == "Celestial Avatar Mask");
            Assert.That(avatar, Is.Not.Null);
            Assert.That(avatar.GetComponent<Mask>(), Is.Not.Null);
            var bag = _canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Celestial Inventory Bag");
            Assert.That(bag, Is.Not.Null);
            Assert.That(bag.onClick.GetPersistentEventCount(), Is.Zero);
            Assert.That(_canvas.GetComponentsInChildren<Text>(true).Any(t => t.name == "Celestial Crystal Balance"), Is.True);
        }
    }
}
