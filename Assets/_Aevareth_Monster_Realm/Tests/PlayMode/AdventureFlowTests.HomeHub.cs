using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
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
        [UnityTest, Timeout(600000)]
        public IEnumerator AdventureTabOpensAtlasWhileContinueResumesTheSavedWorld()
        {
            File.WriteAllText(WorldPath, "{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"arrival\"}]}");
            yield return LoadScene(HomePath);
            string saved = File.ReadAllText(WorldPath);
            yield return Click(CurrentVisibleUi<Button>("AdventureDockButton"));
            yield return WaitForScene(MapPath);
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.True, "The Adventure tab is world selection, even with a saved checkpoint.");
            Assert.That(CurrentMapScreen().IsPlatformerOpen, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            CurrentMapScreen().GoHome(); yield return WaitForScene(HomePath);
            yield return Click(FindButton("ExploreButton")); yield return WaitForScene(MapPath);
            Assert.That(CurrentMapScreen().IsPlatformerOpen, Is.True, "Continue Adventure resumes the saved course.");
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator HomeHubShowsTheSavedActiveEvolutionAndCollectionPreservesProgress()
        {
            File.WriteAllText(WorldPath, "{\"version\":10,\"coins\":137,\"activeMonsterId\":\"bramblekin\",\"capturedMonsterIds\":[\"bramblekin\"],\"monsterExperience\":[{\"monsterId\":\"bramblekin\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(40) + "}],\"monsterHealth\":[{\"monsterId\":\"bramblekin\",\"hp\":5}]}");
            yield return LoadScene(HomePath);
            var hub = Object.FindAnyObjectByType<HomeHubScreen>();
            Assert.That(hub.IsSanctuary, Is.False);
            var monster = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(item => item.Id == "bramblekin");
            Assert.That(FindObject("Starter Portrait").GetComponent<Image>().sprite, Is.SameAs(monster.GetFrontForLevel(40)));
            Assert.That(CurrentVisibleUi<Text>("Gilded Hero Level").text,Is.EqualTo("Lv. 40"));
            Assert.That(CurrentVisibleUi<Text>("Gilded Hero Health").text,Does.StartWith("5/"));
            Assert.That(CurrentVisibleUi<Text>("Celestial Coin Balance").text,Is.EqualTo("137"),"The current visible wallet reflects the saved coins.");
            Assert.That(Resources.FindObjectsOfTypeAll<Text>().Any(t=>t.gameObject.activeInHierarchy&&t.gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene()&&t.name=="Celestial Crystal Balance"),Is.False);
            string worldBefore = File.ReadAllText(WorldPath), profileBefore = File.ReadAllText(ProfilePath);
            yield return Click(FindButton("Companion Nameplate"));yield return Click(FindButton("CodexTrainButton"));
            Assert.That(Object.FindAnyObjectByType<HomeScreen>().CollectionView.TrainingView.IsOpen, Is.True);
            yield return UiAuditRecorder.Capture("home-direct-training-open");
            yield return Click(FindButton("CloseCompanionTrainingButton"));
            Assert.That(hub.IsSanctuary, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindButton("Companion Nameplate").gameObject));
            yield return Click(FindButton("HomeButton"));
            Assert.That(hub.IsSanctuary, Is.False);
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(137));
            Assert.That(AppRoot.Instance.World.Progress.GetMonsterLevel("bramblekin"), Is.EqualTo(40));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profileBefore));
            yield return CaptureFarmIfRequested("rpg-home-native");
        }

        [UnityTest]
        public IEnumerator HomeHubSettingsBlockBackgroundTabChangesAndRestoreFocus()
        {
            yield return LoadScene(HomePath);
            var hub = Object.FindAnyObjectByType<HomeHubScreen>();
            var settings=SceneComponent<CommerceHost>();
            Button launch=CurrentVisibleUi<Button>("PresentationSettingsButton");
            yield return Click(launch);
            Assert.That(settings.IsOpen, Is.True);
            Assert.That(CurrentVisibleUi<Text>("Settings Title").text,Is.EqualTo("Settings"));
            yield return UiAuditRecorder.Capture("home-settings-open");
            hub.ShowSanctuary();
            Assert.That(hub.IsSanctuary, Is.False);
            Assert.That(FindButton("Rest_flampio", false).interactable, Is.False);
            yield return Click(CurrentVisibleUi<Button>("Close Settings"));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(launch.gameObject));
            yield return CaptureFarmIfRequested("rpg-sanctuary-native");
        }
    }
}
