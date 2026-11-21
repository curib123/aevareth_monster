using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class StartupFlowTests
    {
        [UnityTest] public IEnumerator StarterDetailsBlockBrowseAndSaveUntilAnExplicitConfirmation()
        {
            yield return LaunchStarterDetailsScreen();
            yield return ChooseStarter("aquafin");
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            var details = StarterField<Button>(screen, "_starterDetailsButton");
            var close = StarterField<Button>(screen, "_starterDetailsCloseButton");
            var browse = StarterField<GameObject[]>(screen, "_starterBrowseOnly");
            var visibility = browse.Select(item => item.activeSelf).ToArray();
            var carousel = StarterField<CompanionCarousel>(screen, "_companionCarousel");
            string saved = File.ReadAllText(ProfilePath), world = StarterSaveContents(WorldPath);
            yield return Click(details);
            Assert.That(screen.StarterDetailsOpen, Is.True);
            Assert.That(browse.All(item => !item.activeSelf), Is.True);
            Assert.That(carousel.isActiveAndEnabled, Is.False);
            Assert.That(StarterField<Button>(screen, "_confirmButton").gameObject.activeInHierarchy, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(close.gameObject));
            screen.SelectChoice(2);
            screen.ConfirmSelection();
            yield return null;
            Assert.That(screen.StarterDetailsOpen, Is.True, "Inspection remains open until the player closes it.");
            Assert.That(screen.SelectedId, Is.EqualTo("aquafin"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("aquafin"), "Details cannot replace the unconfirmed draft.");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.StarterScene));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(saved));
            Assert.That(StarterSaveContents(WorldPath), Is.EqualTo(world));
            yield return Click(close);
            Assert.That(screen.StarterDetailsOpen, Is.False);
            Assert.That(browse.Select(item => item.activeSelf), Is.EqualTo(visibility));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(details.gameObject));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(saved), "Closing Details is not a starter confirmation.");
            yield return Click(StarterField<Button>(screen, "_confirmButton"));
            yield return WaitScene(JourneyStartup.WorldScene);
            Assert.That(new JourneyProfileStore(ProfilePath).Load().StarterId, Is.EqualTo("aquafin"));
        }

        [UnityTest] public IEnumerator StarterDetailsEscapeAndControllerCancelReturnFocusWithoutSaving()
        {
            yield return LaunchStarterDetailsScreen();
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            var details = StarterField<Button>(screen, "_starterDetailsButton");
            string saved = File.ReadAllText(ProfilePath);
            yield return Click(details);
            Assert.That(screen.StarterDetailsOpen, Is.True);
            yield return Press(Key.Escape);
            Assert.That(screen.StarterDetailsOpen, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(details.gameObject));
            yield return Click(details);
            Assert.That(screen.StarterDetailsOpen, Is.True);
            var pad = InputSystem.AddDevice<Gamepad>(); _extraDevices.Add(pad);
            yield return PressPad(pad, GamepadButton.East);
            Assert.That(screen.StarterDetailsOpen, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(details.gameObject));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(saved));
            Assert.That(AppRoot.Instance.SavedProfile.StarterId, Is.Empty);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.StarterScene));
        }

        [UnityTest] public IEnumerator StarterDetailsRefreshForANewChoiceAndReenableReturnsToBrowse()
        {
            yield return LaunchStarterDetailsScreen();
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            var close = StarterField<Button>(screen, "_starterDetailsCloseButton");
            string saved = File.ReadAllText(ProfilePath);
            OpenAndAssertStarterDetailsIdentity(screen, 0);
            yield return Click(close);
            yield return ChooseStarter("flampio");
            var browse = StarterField<GameObject[]>(screen, "_starterBrowseOnly");
            var visibility = browse.Select(item => item.activeSelf).ToArray();
            OpenAndAssertStarterDetailsIdentity(screen, 2);
            screen.gameObject.SetActive(false);
            yield return null;
            screen.gameObject.SetActive(true);
            yield return null;
            Assert.That(screen.StarterDetailsOpen, Is.False);
            Assert.That(StarterField<GameObject>(screen, "_starterDetailsPanel").activeSelf, Is.False);
            Assert.That(browse.Select(item => item.activeSelf), Is.EqualTo(visibility));
            Assert.That(screen.SelectedId, Is.EqualTo("flampio"));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(FindButton("StarterChoice_flampio").gameObject));
            OpenAndAssertStarterDetailsIdentity(screen, 2);
            yield return Click(close);
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(saved));
            Assert.That(AppRoot.Instance.SavedProfile.StarterId, Is.Empty);
        }

        private IEnumerator LaunchStarterDetailsScreen()
        {
            var profile = new JourneyProfile().WithCharacter("wayfarer").WithCharacterDetails("Aelia", 21).ConfirmCharacter();
            new JourneyProfileStore(ProfilePath).Save(profile);
            yield return Launch();
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            Assert.That(screen, Is.Not.Null);
            Assert.That(StarterField<GameObject>(screen, "_starterDetailsPanel"), Is.Not.Null,
                "Run StarterInsightAuthoring.ApplyBatch before validating the saved Starter screen.");
            Assert.That(screen.StarterDetailsOpen, Is.False);
        }

        private static void OpenAndAssertStarterDetailsIdentity(ChoiceSelectionScreen screen, int index)
        {
            var expectedPortrait = StarterField<MonsterCardPanel[]>(screen, "_choiceCards")[index].Portrait.sprite;
            screen.OpenStarterDetails();
            Assert.That(screen.StarterDetailsOpen, Is.True);
            var monster = StarterField<MonsterDefinition[]>(screen, "_choiceMonsters")[index];
            var title = StarterField<Text>(screen, "_starterDetailsTitle");
            StringAssert.Contains(monster.DisplayName, title.text);
            StringAssert.Contains(Elements.DisplayName(monster.Element), title.text);
            Assert.That(StarterField<Text>(screen, "_starterDetailsLevel").text, Is.EqualTo("Lv " + ChoiceSelectionScreen.StartingLevel));
            var portrait = StarterField<Image>(screen, "_starterDetailsPortrait");
            Assert.That(portrait.sprite, Is.Not.Null);
            Assert.That(portrait.sprite, Is.SameAs(expectedPortrait),
                "Inspection retains the selected card's existing monster artwork.");
        }

        private static T StarterField<T>(ChoiceSelectionScreen screen, string name) where T : class
        {
            var field = typeof(ChoiceSelectionScreen).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            var value = field.GetValue(screen) as T;
            Assert.That(value, Is.Not.Null, name + " requires the authored Starter presentation.");
            return value;
        }

        private static string StarterSaveContents(string path) => File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
