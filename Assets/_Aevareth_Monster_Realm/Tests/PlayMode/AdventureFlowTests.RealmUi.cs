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
        [UnityTest] public IEnumerator RealmPrismMenuScrollsAllElementsAndCancelLeavesBattleUnchanged()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":10000}");
            yield return OpenWildBattle(MapElement.Grass);var screen=CurrentBattleScreen();var world=AppRoot.Instance.World;
            int turn=screen.State.TurnNumber;string saved=File.ReadAllText(WorldPath);
            yield return Click(ActiveCommerceButton("BattleItemsButton"));
            var view=SceneComponent<BattleItemView>();Assert.That(view.IsOpen,Is.True);
            var scroll=view.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Battle Item Products");
            var products=scroll.content.GetComponentsInChildren<Button>();
            Assert.That(products.Count(p => p.name.StartsWith("BattleItem_prism-")), Is.EqualTo(Elements.All.Count));
            var catalog=CommerceCatalog.Load();
            foreach(var element in Elements.All)
            {
                var prism=catalog.PrismFor(element);var product=products.Single(p=>p.name=="BattleItem_"+prism.Id);
                var artwork=product.transform.Find("Item Icon").GetComponent<Image>();
                Assert.That(artwork.gameObject.activeSelf&&artwork.enabled,Is.True,prism.Id);
                Assert.That(artwork.sprite,Is.SameAs(prism.Icon),prism.Id+" uses its canonical Battle artwork");
            }
            Assert.That(products.Any(p=>p.name=="BattleItem_"+ItemIds.WeakeningVial),Is.True,"Regular items and Prisms share the Item drawer.");
            Canvas.ForceUpdateCanvases();
            float top=scroll.content.anchoredPosition.y;
            scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=Vector2.down});
            Assert.That(scroll.content.anchoredPosition.y-top,Is.GreaterThan(20f),"One wheel step moves the authored product list by a useful amount.");
            scroll.verticalNormalizedPosition=0;yield return null;
            Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.01f),"Touch scrolling must remain in place until focus changes.");
            // The drawer also lists the newer revival, renewal and support items, so the last Prism is not always at the bottom: bring it into view before tapping it.
            CommerceUi.Reveal(scroll,ActiveCommerceButton("BattleItem_prism-psychic").gameObject);yield return null;
            yield return Click(ActiveCommerceButton("BattleItem_prism-psychic"));
            Assert.That(view.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("chance")),Is.True);
            var selected=view.GetComponentsInChildren<Image>(true).Single(image=>image.name=="Selected Item Artwork");
            Assert.That(selected.gameObject.activeSelf&&selected.enabled,Is.True);
            Assert.That(selected.sprite,Is.SameAs(catalog.PrismFor(MapElement.Psychic).Icon));
            yield return UiAuditRecorder.Capture("realm-ten-prisms-psychic-selection");
            yield return Click(ActiveCommerceButton("Close Battle Items"));
            yield return WaitFor(() => !view.IsOpen, "Closing items must return to the current battle.");Assert.That(screen.State.TurnNumber,Is.EqualTo(turn));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator RealmPuzzleContinuesTheCanonChoiceAndCompletesOnce()
        {
            var catalog=RealmAdventureCatalog.Load();var activity=catalog.Activities.First(a=>a.MapId=="verdant-reach"&&a.Kind==AdventureKind.Puzzle);
            // This puzzle UI fixture represents an earned chapter prefix. The complete
            // fresh campaign is traversed separately through the actual guidance authority.
            var prefix=catalog.Chapters.Single(c=>c.MapId==activity.MapId).MainActivityIds.TakeWhile(id=>id!=activity.Id).Select(AdventureFlags.Done);
            string flags=string.Join(",",activity.RequiredFlags.Concat(prefix).Distinct().Select(f=>"\""+f+"\""));
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\""+activity.NodeId+"\"}],\"storyFlags\":["+flags+"]}");
            yield return LoadScene(MapPath);var world=AppRoot.Instance.World;
            if(CurrentMapScreen().IsWorldSelectionOpen)yield return EnterWorld(activity.MapId);
            var map=CurrentMapScreen().CurrentMap;var node=map.Nodes.Single(n=>n.Id==activity.NodeId);
            CompleteRequirements(map,node,new System.Collections.Generic.HashSet<string>());
            yield return ReachCourseLocation(node);
            var host=SceneComponent<RealmAdventureHost>();var activityView=SceneComponent<AdventureActivityView>();
            Assert.That(host.IsOpen,Is.True);Assert.That(activityView.ActivityId,Is.EqualTo(activity.Id));
            Assert.That(world.AdventureActivityError(activity),Is.Empty,"The native world-map dispatch must register and unlock this authored location.");
            Object.FindAnyObjectByType<StoryDialogueView>().enabled=false;yield return null;yield return null;
            Assert.That(host.IsOpen,Is.False,"Interrupted dialogue must release its host controls.");
            Assert.That(world.IsAdventureComplete(activity.Id),Is.False,"Interruption cannot accept a story choice.");
            Assert.That(host.OpenActivity(activity),Is.True);yield return null;
            Assert.That(activityView.GetComponentsInChildren<Button>().Count(button=>button.name.StartsWith("AdventureChoice_")),Is.Zero);
            var correct=activity.Choices.First(c=>c.Correct);yield return FinishStorySection();Assert.That(world.IsAdventureComplete(activity.Id),Is.True);
            Assert.That(world.Progress.HasStoryFlag(AdventureFlags.Choice(activity.Id,correct.Id)),Is.True);
            yield return UiAuditRecorder.Capture("realm-puzzle-canon-response");
            int awarded=world.Progress.Coins;yield return FinishStorySection();
            Assert.That(world.Progress.Coins,Is.EqualTo(awarded));Assert.That(host.IsOpen,Is.False);
        }
        [UnityTest] public IEnumerator RealmJournalAndRestAreNativeReachableAndRestoreHomeFocus()
        {
            yield return LoadScene(HomePath);var home=SceneComponent<HomeScreen>();
            yield return Click(ActiveCommerceButton("Realm Journal Button"));
            Assert.That(home.IsCollectionOpen,Is.True);
            Assert.That(Resources.FindObjectsOfTypeAll<MonoBehaviour>().Any(c=>c.GetType().Name=="AdventureJournalView"&&c.gameObject.activeInHierarchy),Is.True);
            yield return UiAuditRecorder.Capture("realm-journal-campaign");
            yield return Click(ActiveCommerceButton("Close Realm Panel"));
            Assert.That(SceneComponent<RealmAdventureHost>().IsOpen,Is.False,"The modal itself closes immediately; its closing frame remains input-covered.");
            yield return WaitFor(()=>!home.IsCollectionOpen&&FindButton("Realm Journal Button",false).interactable,"Home input and Journal control restore after the one-frame close guard.");
            Assert.That(home.IsCollectionOpen,Is.False);
            SceneComponent<RealmAdventureHost>().OpenRest();
            Assert.That(SceneComponent<RealmAdventureHost>().IsOpen,Is.False,"Home has no manual-rest modal.");
        }
    }
}

