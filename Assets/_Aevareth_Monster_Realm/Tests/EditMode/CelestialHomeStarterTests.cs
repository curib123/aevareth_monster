using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CelestialHomeStarterTests
    {
        private SceneSetup[] _previous;
        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void TearDown()
        {
            if (_previous.Any(s => s.isLoaded && s.isActive && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        private static Canvas Open(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/" + sceneName + "/" + sceneName + ".unity");
            return scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Single(c => c.transform.parent == null);
        }
        [Test] public void PartyRefreshKeepsBothDisplayOnlyCurrenciesAtZero()
        {
            Canvas canvas = Open("Home");
            canvas.GetComponent<HomeHubScreen>().RefreshParty(new WorldSession(), null);
            Text coin = canvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Celestial Coin Balance");
            Text crystal = canvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Celestial Crystal Balance");
            Assert.That(coin, Is.Not.Null, "Home uses the display-only currency component rather than live game balances.");
            Assert.That(crystal, Is.Not.Null);
            Assert.That(coin.text, Is.EqualTo("0"));
            Assert.That(crystal.text, Is.EqualTo("0"));
        }
        [Test] public void AutomaticRestTemplateUsesReusableLandscapeMonsterPanel()
        {
            Canvas canvas = Open("Home");
            MonsterRestCard rest = canvas.GetComponentInChildren<MonsterRestCard>(true);
            Assert.That(rest, Is.Not.Null);
            Assert.That(rest.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "MonsterCardPanel"), Is.True,
                "Automatic rest must bind the shared monster panel without removing its recovery presenter.");
            var layout = rest.GetComponent<LayoutElement>();
            Assert.That(layout.preferredWidth, Is.GreaterThan(400f), "Home cards reserve enough width for the approved landscape art.");
        }
        [Test] public void DestinationHighlightDoesNotMoveKeyboardFocus()
        {
            Canvas canvas = Open("Home");
            var navigation = canvas.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().Name == "CelestialNavigation");
            Assert.That(navigation, Is.Not.Null);
            var home = navigation.GetComponentsInChildren<Button>(true).Single(b => b.name == "HomeButton");
            var events = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            Assert.That(events, Is.Not.Null, "The authored scene retains its native EventSystem.");
            events.SetSelectedGameObject(home.gameObject);
            navigation.GetType().GetMethod("SetActiveDestination").Invoke(navigation, new object[] { 2 });
            Assert.That(events.currentSelectedGameObject, Is.SameAs(home.gameObject), "Active destination is separate from keyboard focus.");
            Assert.That((int)navigation.GetType().GetProperty("ActiveDestination").GetValue(navigation), Is.EqualTo(2));
        }
        [Test] public void StarterChoicePanelsKeepThreeExistingChoiceButtonsAndConfirm()
        {
            Canvas canvas = Open("Starter Selection");
            var screen = new SerializedObject(canvas.GetComponent<ChoiceSelectionScreen>());
            var ids = screen.FindProperty("_choiceIds");
            var buttons = screen.FindProperty("_choiceButtons");
            Assert.That(ids.arraySize, Is.EqualTo(3));
            Assert.That(buttons.arraySize, Is.EqualTo(3));
            Assert.That(screen.FindProperty("_confirmButton").objectReferenceValue, Is.Not.Null);
            for (int i = 0; i < 3; i++)
            {
                var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(button.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "MonsterCardPanel"), Is.True,
                    "The original starter button must own the shared panel so selection and confirmation retain their existing input path.");
            }
        }
        [Test] public void StarterDefinitionBindingsSurviveSceneAuthoring()
        {
            Canvas canvas = Open("Starter Selection");
            var screen = new SerializedObject(canvas.GetComponent<ChoiceSelectionScreen>());
            var monsters = screen.FindProperty("_choiceMonsters");
            var ids = screen.FindProperty("_choiceIds");
            var cards = screen.FindProperty("_choiceCards");
            Assert.That(monsters.arraySize, Is.EqualTo(3));
            for (int i = 0; i < 3; i++)
            {
                var monster = monsters.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition;
                Assert.That(monster, Is.Not.Null, "The authored starter definition must remain an asset reference after Home closes.");
                Assert.That(monster.Id, Is.EqualTo(ids.GetArrayElementAtIndex(i).stringValue));
                var card = (MonsterCardPanel)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(card.Portrait.sprite, Is.SameAs(monster.GetFrontForLevel(1)), "A first companion is a known choice, never an undiscovered Codex placeholder.");
                Assert.That(new SerializedObject(card).FindProperty("_starterPortraitMagnification").floatValue, Is.EqualTo(1.5f));
            }
        }
        [Test] public void HeaderAvatarRemainsCircularOnTabletHosts()
        {
            Canvas canvas = Open("Home");
            var target = new RenderTexture(1536, 2048, 24);
            try
            {
                canvas.worldCamera.targetTexture = target;
                Canvas.ForceUpdateCanvases(); canvas.GetComponent<HomeHubScreen>().ApplyLayout(); Canvas.ForceUpdateCanvases();
                var avatar = canvas.GetComponentsInChildren<Image>(true).Single(i => i.name == "Celestial Avatar Mask" && i.gameObject.activeInHierarchy);
                Assert.That(avatar.rectTransform.rect.width, Is.EqualTo(avatar.rectTransform.rect.height).Within(1), "The avatar crop must stay circular when the safe portrait becomes wider.");
            }
            finally { canvas.worldCamera.targetTexture = null; Object.DestroyImmediate(target); }
        }
    }
}
