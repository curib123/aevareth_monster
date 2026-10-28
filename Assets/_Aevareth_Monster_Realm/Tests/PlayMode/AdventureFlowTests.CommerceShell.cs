using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator HomeMonsterDetailsUsesTheSameCodexViewAndKeepsLockedFormsBlack()
        {
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();string saved=System.IO.File.ReadAllText(WorldPath);
            home.OpenActiveMonsterDetails();yield return null;
            var codex=SceneComponent<MonsterCodexView>();
            Assert.That(codex.IsDetailOpen,Is.True);Assert.That(home.CollectionView.TrainingView.IsOpen,Is.False);
            codex.SelectForm(1);yield return null;
            Assert.That(codex.GetComponentsInChildren<UnityEngine.UI.Image>().Single(image=>image.name=="CodexMonsterArt").color,Is.EqualTo(UnityEngine.Color.black));
            Assert.That(codex.GetComponentsInChildren<Button>().Any(button=>button.name=="CodexBackArtButton"),Is.False);
            codex.Close();yield return null;
            Assert.That(home.IsCollectionOpen,Is.False);Assert.That(System.IO.File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator HomeHasNoManualRestControls()
        {
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();var realm=SceneComponent<RealmAdventureHost>();
            Assert.That(home.GetComponentsInChildren<Button>().Any(button=>button.name=="Realm Rest Button"),Is.False);
            realm.OpenRest();Assert.That(realm.IsOpen,Is.False);
        }

        [UnityTest]
        public IEnumerator HomeContinueResumesTheSavedField()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();
            var map=UnityEngine.Resources.FindObjectsOfTypeAll<Aevareth.Adventure.MapDefinition>().First(m=>m.Id=="verdant-reach");
            var world=Aevareth.Core.AppRoot.Instance.World;world.SelectMap(map);Assert.That(world.LastError,Is.Empty);
            string node=world.GetCurrentNode(map).Id;home.Explore();
            yield return WaitForScene(MapPath);yield return null;
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True);Assert.That(CurrentMapScreen().IsWorldSelectionOpen,Is.False);
            Assert.That(world.GetCurrentNode(map).Id,Is.EqualTo(node));
        }

        [UnityTest]
        public IEnumerator SavedCommerceShellSurvivesReopenAndHostEnableCycles()
        {
            yield return LoadScene(HomePath);
            var host = SceneComponent<CommerceHost>();
            var shell = host.transform.Find("Commerce Overlay");
            Assert.That(shell, Is.Not.Null);
            Assert.That(shell.gameObject.activeSelf, Is.False);
            var controls = shell.GetComponentsInChildren<Button>(true);
            var preferences = shell.GetComponentsInChildren<Slider>(true);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                host.OpenInventory(); yield return null;
                Assert.That(host.IsOpen, Is.True);
                foreach (var control in controls)
                    Assert.That(shell.GetComponentsInChildren<Button>(true), Does.Contain(control));
                host.Close(); host.enabled = false; yield return null; host.enabled = true;
                Assert.That(host.IsOpen, Is.False);
            }
            host.OpenInventory(); yield return null;
            yield return Click(ActiveCommerceButton("Commerce Gear"));
            Assert.That(host.IsOpen, Is.True);
            Assert.That(host.GetComponentsInChildren<Text>().Single(text=>text.name=="Settings Title").text, Is.EqualTo("Settings"));
            Assert.That(shell.GetComponentsInChildren<Slider>(true), Is.EqualTo(preferences));
            yield return Click(ActiveCommerceButton("How to Play"));
            Assert.That(host.GetComponentsInChildren<Text>().Single(text=>text.name=="Settings Title").text, Is.EqualTo("How to Play"));
            yield return Click(ActiveCommerceButton("Back to Settings"));
            Assert.That(shell.GetComponentsInChildren<Slider>(true), Is.EqualTo(preferences));
            yield return Click(ActiveCommerceButton("Close Settings"));
            Assert.That(host.IsOpen, Is.False);
            Assert.That(host.transform.Cast<UnityEngine.Transform>().Count(child => child.name == "Commerce Overlay"), Is.EqualTo(1));
        }
    }
}
