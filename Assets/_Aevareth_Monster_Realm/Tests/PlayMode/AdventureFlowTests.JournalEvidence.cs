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
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator AtlasHeaderShopOpensAndClosesWithoutChangingSaves()
        {
            yield return LoadScene(MapPath);
            var screen=CurrentMapScreen();var atlas=SceneComponent<WorldSelectionView>();
            Assert.That(screen.IsWorldSelectionOpen,Is.True);
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            var shop=ActiveCommerceButton("Celestial Shop Button");
            Assert.That(shop.transform.IsChildOf(atlas.transform),Is.True);
            yield return Click(shop);
            var host=SceneComponent<CommerceHost>();
            Assert.That(host.IsOpen,Is.True);
            Assert.That(host.InventoryView.IsShop,Is.True);
            host.Close();
            yield return WaitFor(()=>!host.IsOpen,"Closing the shop must return to the Atlas.");
            Assert.That(screen.IsWorldSelectionOpen,Is.True);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator JournalEscapeReturnsHomeAndReopensTheSameSideQuestWithoutChangingSaves()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"currentMapId\":\"clearpane-terraces\",\"storyFlags\":[\"campaign-legacy-access:clearpane-terraces\"]}");
            yield return LoadScene(HomePath);
            var opener = ActiveCommerceButton("Realm Journal Button");
            string saved = File.ReadAllText(WorldPath);
            string profile = File.ReadAllText(ProfilePath);
            yield return Click(opener);
            var journal = SceneComponent<AdventureJournalView>();
            var entries = journal.GetComponentsInChildren<UnityEngine.UI.ScrollRect>().Single(scroll => scroll.name == "Journal Entries");
            Assert.That(entries.viewport.rect.height, Is.GreaterThanOrEqualTo(entries.content.rect.height - .5f));
            Assert.That(journal.GetComponentsInChildren<UnityEngine.UI.Text>().Any(label => label.name == "Current Quest Objective"), Is.False);
            yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            Assert.That(FindObject("CampaignObjective_clearpane-sparring-bond").activeInHierarchy, Is.True);

            yield return PressCollectionKey(Key.Escape);
            Assert.That(journal.IsOpen, Is.False);
            Assert.That(SceneComponent<RealmAdventureHost>().IsOpen, Is.False);
            yield return WaitFor(() => opener.interactable, "The Journal returns control to Home.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(opener.gameObject));

            yield return PressCollectionKey(Key.Escape);
            Assert.That(journal.IsOpen, Is.False);
            yield return Click(opener);
            var row = FindObject("CampaignObjective_clearpane-sparring-bond");
            Assert.That(row.activeInHierarchy, Is.True);
            Assert.That(row.GetComponentsInChildren<UnityEngine.UI.Text>().Select(label => label.text),
                Does.Contain("Bond a Glissel and win the sparring match."));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }
    }
}
