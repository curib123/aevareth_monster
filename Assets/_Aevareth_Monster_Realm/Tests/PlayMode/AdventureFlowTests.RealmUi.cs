using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator RealmPrismMenuScrollsAllTenAndCancelLeavesBattleUnchanged()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":10000}");
            yield return OpenWildBattle(MapElement.Grass);var screen=CurrentBattleScreen();var world=AppRoot.Instance.World;
            int turn=screen.State.TurnNumber;string saved=File.ReadAllText(WorldPath);
            yield return Click(ActiveCommerceButton("BattleCaptureButton"));
            var view=SceneComponent<BattleItemView>();Assert.That(view.IsOpen,Is.True);
            var scroll=view.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Battle Item Products");
            var products=scroll.content.GetComponentsInChildren<Button>();Assert.That(products.Length,Is.EqualTo(10));
            Assert.That(products.All(p=>p.GetComponentsInChildren<Graphic>().Any(g=>g.GetType().Name=="PrismIconGraphic")),Is.True);
            scroll.verticalNormalizedPosition=0;yield return null;
            yield return Click(ActiveCommerceButton("BattleItem_prism-psychic"));
            Assert.That(view.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("chance")),Is.True);
            yield return UiAuditRecorder.Capture("realm-ten-prisms-psychic-selection");
            yield return Click(ActiveCommerceButton("Close Battle Items"));
            Assert.That(view.IsOpen,Is.False);Assert.That(screen.State.TurnNumber,Is.EqualTo(turn));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator RealmPuzzleWrongChoiceShowsHintAndCorrectChoiceCompletesOnce()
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
            yield return ClickNodeAndWait(node);
            var host=SceneComponent<RealmAdventureHost>();var activityView=SceneComponent<AdventureActivityView>();
            Assert.That(host.IsOpen,Is.True);Assert.That(activityView.ActivityId,Is.EqualTo(activity.Id));
            Assert.That(world.AdventureActivityError(activity),Is.Empty,"The native world-map dispatch must register and unlock this authored location.");
            var wrong=activity.Choices.First(c=>!c.Correct);int coins=world.Progress.Coins;
            yield return Click(ActiveCommerceButton("AdventureChoice_"+wrong.Id));Assert.That(world.IsAdventureComplete(activity.Id),Is.False);Assert.That(world.Progress.Coins,Is.EqualTo(coins));
            Assert.That(Resources.FindObjectsOfTypeAll<Text>().Any(t=>t.gameObject.activeInHierarchy&&t.text.Contains(wrong.Response)),Is.True);
            yield return UiAuditRecorder.Capture("realm-puzzle-recoverable-hint");
            var correct=activity.Choices.First(c=>c.Correct);yield return Click(ActiveCommerceButton("AdventureChoice_"+correct.Id));Assert.That(world.IsAdventureComplete(activity.Id),Is.True);
            int awarded=world.Progress.Coins;yield return Click(ActiveCommerceButton("Continue Adventure Activity"));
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
            yield return Click(ActiveCommerceButton("Realm Rest Button"));
            Assert.That(home.IsCollectionOpen,Is.True);
            yield return Click(ActiveCommerceButton("Rest All Companions"));
            Assert.That(Resources.FindObjectsOfTypeAll<Text>().Any(t=>t.gameObject.activeInHierarchy&&t.text.Contains("restored")),Is.True);
            yield return Click(ActiveCommerceButton("Close Realm Panel"));
            Assert.That(SceneComponent<RealmAdventureHost>().IsOpen,Is.False,"The modal itself closes immediately; its closing frame remains input-covered.");
            yield return WaitFor(()=>!home.IsCollectionOpen&&FindButton("Realm Journal Button",false).interactable,"Home input and Journal control restore after the one-frame close guard.");
            Assert.That(home.IsCollectionOpen,Is.False);
        }
    }
}

