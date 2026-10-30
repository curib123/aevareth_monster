using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator CommerceReviewBattleKeyboardReachesItemsAndRestoresFocus()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return OpenWildBattle(MapElement.Grass);
            var launcher=FindButton("BattleItemsButton");yield return NavigateGildedTo(launcher);yield return PressCollectionKey(Key.Enter);yield return null;
            Assert.That(SceneComponent<BattleItemView>().IsOpen,Is.True);yield return PressCollectionKey(Key.Escape);yield return null;yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(launcher.gameObject));
        }
        [UnityTest] public IEnumerator CommerceReviewHeaderAndDockReachableAfterQuantityAndTargetRebuilds()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":200}");yield return LoadScene(HomePath);var host=SceneComponent<CommerceHost>();host.OpenInventory();yield return null;
            yield return NavigateGildedTo(ActiveCommerceButton("Commerce Gear"));yield return PressCollectionKey(Key.Enter);yield return null;Assert.That(Resources.FindObjectsOfTypeAll<Text>().Any(t=>t.gameObject.activeInHierarchy&&t.name=="Settings Title"),Is.True);
            host.OpenInventory();yield return null;host.InventoryView.ShowShop(true);host.InventoryView.SelectItem(CommerceCatalog.Load().Items.First());host.InventoryView.ChangeQuantity(1);yield return null;
            yield return NavigateGildedTo(ActiveCommerceButton("Commerce Dock Codex"));
            host.Close();yield return null;var home=SceneComponent<HomeScreen>();home.OpenActiveMonsterDetails();yield return null;SceneComponent<MonsterCodexView>().Close();home.OpenMonsterTraining("flampio");yield return null;var training=home.CollectionView.TrainingView;
            var gear=training.GetComponentsInChildren<Button>().Single(b=>b.name=="PresentationSettingsButton");yield return NavigateGildedTo(gear);yield return PressCollectionKey(Key.Enter);yield return null;Assert.That(host.IsOpen,Is.True);Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(host.transform.Find("Commerce Overlay")),Is.True);
        }
        [UnityTest] public IEnumerator CommerceReviewAdventureDockDismissesUnderlyingHomeCodex()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();string profile=File.ReadAllText(ProfilePath);home.OpenCodex();yield return null;var host=SceneComponent<CommerceHost>();host.OpenInventory();yield return null;
            yield return Click(ActiveCommerceButton("Commerce Dock Adventure"));yield return WaitForScene(MapPath);Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CommerceReviewTitleDismissesUnderlyingDirectTraining()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();string profile=File.ReadAllText(ProfilePath);home.OpenActiveMonsterDetails();yield return null;SceneComponent<MonsterCodexView>().Close();home.OpenMonsterTraining("flampio");yield return null;Assert.That(home.CollectionView.TrainingView.IsOpen,Is.True);
            yield return Click(home.CollectionView.TrainingView.GetComponentsInChildren<Button>().Single(b=>b.name=="PresentationSettingsButton"));yield return Click(ActiveCommerceButton("Title Screen"));yield return WaitForScene(JourneyStartup.TitleScene);Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
    }
}
