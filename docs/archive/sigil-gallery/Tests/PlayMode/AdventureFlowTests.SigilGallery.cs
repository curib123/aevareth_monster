using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator SharedHomeCardsSelectAndPersistTheActualCompanion()
        {
            File.WriteAllText(WorldPath,"{\"version\":11,\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"]}");
            yield return LoadScene(HomePath);
            var card=Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id=="leafkit");
            EventSystem.current.SetSelectedGameObject(card.gameObject);yield return null;yield return null;
            yield return Click(card.GetComponent<Button>());
            Assert.That(AppRoot.Instance.World.Progress.ActiveMonsterId,Is.EqualTo("leafkit"));
            Assert.That(card.GetComponent<MonsterCardPanel>().IsSelected,Is.True);
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id=="flampio").GetComponent<MonsterCardPanel>().IsSelected,Is.False);
            yield return LoadScene(HomePath);
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster.Id=="leafkit").GetComponent<MonsterCardPanel>().IsSelected,Is.True);
        }
        [UnityTest] public IEnumerator DockDistinguishesKeyboardFocusFromCurrentDestination()
        {
            yield return LoadScene(HomePath);
            var dock=Object.FindAnyObjectByType<GameBottomNavigation>();
            EventSystem.current.SetSelectedGameObject(FindButton("AdventureDockButton").gameObject);yield return null;
            Assert.That(dock.SelectedDestination,Is.Zero,"Focusing Adventure does not make it the current screen.");
            var home=Object.FindAnyObjectByType<HomeScreen>();home.OpenCompanions();yield return null;
            Assert.That(dock.SelectedDestination,Is.EqualTo(2));
            home.CloseCompanions();yield return null;Assert.That(dock.SelectedDestination,Is.Zero);
        }
        [UnityTest] public IEnumerator StarterSharedCardsKeepSelectionAndConfirmationInSync()
        {
            yield return LoadScene("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity");
            var screen=Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            Assert.That(Object.FindObjectsByType<MonsterCardPanel>().Length,Is.EqualTo(3));
            screen.SelectChoice(1);yield return null;
            Assert.That(screen.SelectedId,Is.EqualTo("aquafin"));
            Assert.That(Object.FindObjectsByType<MonsterCardPanel>().Single(p=>p.NameLabel.text=="Aquafin").IsSelected,Is.True);
            screen.ConfirmSelection();yield return WaitForScene(MapPath);
            Assert.That(AppRoot.Instance.Profile.StarterId,Is.EqualTo("aquafin"));
        }
    }
}
