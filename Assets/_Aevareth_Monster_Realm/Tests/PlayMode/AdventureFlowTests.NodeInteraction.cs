using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        [UnityTest] public IEnumerator OverlappingNativeTouchTargetsChooseTheClosestLandingInsteadOfTheTopmostButton()
        {
            yield return OpenMap(); var screen=CurrentMapScreen(); var map=screen.CurrentMap; var world=AppRoot.Instance.World;
            var keeper=map.Nodes.Single(n=>n.Id=="keeper"); CompleteRequirements(map,keeper,new HashSet<string>());
            MoveFixtureToNode(map,keeper); Assert.That(world.CompleteNode(map,keeper),Is.True); yield return ReloadExploration();
            screen=CurrentMapScreen();map=screen.CurrentMap;var field=SceneComponent<AdventureFieldView>();
            yield return new WaitForSecondsRealtime(.7f);
            var camera=field.GetComponentInChildren<AdventureFieldCamera>();
            camera.FocusDestinations(field.HeroMapPosition,map.Nodes.Where(n=>world.CanTravelTo(map,n,out _)).Select(n=>field.GetNodePosition(n.Id)).ToArray(),true);
            camera.SetPaused(true);yield return null;
            var current=field.GetStopButton("keeper");
            var target=map.Nodes.First(n=>n.Id!="keeper"&&world.CanTravelTo(map,n,out _)&&field.GetStopButton(n.Id).transform.parent.parent==field.Scroll.content);
            var hit=(RectTransform)current.transform; hit.sizeDelta=Vector2.one*10000f;current.transform.parent.SetAsLastSibling();yield return null;
            var rect=(RectTransform)field.GetStopButton(target.Id).transform;
            Vector2 point=RectTransformUtility.WorldToScreenPoint(field.GetComponentInParent<Canvas>().worldCamera,rect.TransformPoint(rect.rect.center));
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            Assert.That(hits.Select(h=>h.gameObject.GetComponentInParent<Button>()).First(b=>b!=null),Is.SameAs(current),"Exercise a foreground hit area covering a different landing.");
            yield return Click(field.GetStopButton(target.Id)); yield return WaitForTravel();
            Assert.That(world.GetCurrentNode(map).Id,Is.EqualTo(target.Id));
        }

        [UnityTest] public IEnumerator NativeCrossingTapsChooseBothBranchesAndLandOnTheirVisibleAnchors()
        {
            yield return OpenMap();
            foreach (string id in new[] { "arrival", "traveler" })
            {
                var screen = CurrentMapScreen(); var map = screen.CurrentMap; var world = AppRoot.Instance.World;
                var keeper = map.Nodes.Single(n => n.Id == "keeper");
                CompleteRequirements(map, keeper, new HashSet<string>());
                MoveFixtureToNode(map, keeper); Assert.That(world.CompleteNode(map, keeper), Is.True);
                yield return ReloadExploration();
                screen = CurrentMapScreen(); map = screen.CurrentMap;
                var field = SceneComponent<AdventureFieldView>(); var destination = map.Nodes.Single(n => n.Id == id);
                var button = field.GetStopButton(id);
                Assert.That(button.gameObject.activeInHierarchy && button.interactable, Is.True, id);
                yield return new WaitForSecondsRealtime(.7f);
                Vector2 endpoint = field.GetNodePosition(id);
                yield return Click(button);
                screen.VisitNode(id == "arrival" ? "traveler" : "arrival");
                Assert.That(screen.IsTravelling, Is.True);
                yield return WaitForTravel();
                Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo(id));
                Assert.That(Vector2.Distance(field.HeroMapPosition, endpoint), Is.LessThan(.1f));
                var landing = (RectTransform)field.GetStopButton(id).transform.parent.Find("Golden Field Landing");
                var avatar = field.GetComponentInChildren<ExplorationAvatarView>();
                Vector3 visible = field.Scroll.content.InverseTransformPoint(landing.TransformPoint(landing.rect.center));
                Vector3 feet = field.Scroll.content.InverseTransformPoint(avatar.GroundPoint);
                Assert.That(Vector3.Distance(visible, feet), Is.LessThan(.1f), "The drawing and saved path share one ground point.");
                Assert.That(avatar.IsWalking, Is.False);
                if (screen.IsModalOpen) yield return FinishStorySection();
                var restored = new Aevareth.Adventure.WorldSession(WorldPath);
                Assert.That(restored.GetCurrentNode(map).Id, Is.EqualTo(id));
            }
        }

        [UnityTest] public IEnumerator ChestArrivalAndRepeatedNativeTapsKeepItsOriginalOneTimeReward()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen(); var map = screen.CurrentMap; var world = AppRoot.Instance.World;
            var chest = map.Nodes.First(n => n.Trigger == Aevareth.Adventure.NodeTrigger.Treasure);
            CompleteRequirements(map, chest, new HashSet<string>());
            MoveFixtureToNode(map, map.Nodes.Single(n => n.Id == chest.NeighborNodeIds[0]));
            string id = chest.Id; yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap; chest = map.Nodes.Single(n => n.Id == id);
            var field = SceneComponent<AdventureFieldView>(); int coins = world.Progress.Coins;
            yield return new WaitForSecondsRealtime(.7f);
            yield return Click(field.GetStopButton(id));
            Assert.That(world.Progress.HasCompleted(map.Id, id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            yield return WaitForTravel();
            Assert.That(world.Progress.HasCompleted(map.Id, id), Is.True);
            int earned = world.Progress.Coins;
            Assert.That(earned, Is.EqualTo(coins + chest.RewardCoins));
            yield return Click(field.GetStopButton(id)); yield return Click(field.GetStopButton(id));
            Assert.That(world.Progress.Coins, Is.EqualTo(earned));
            var restored = new Aevareth.Adventure.WorldSession(WorldPath);
            Assert.That(restored.Progress.HasCompleted(map.Id, id), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
        }

        [UnityTest] public IEnumerator RestoredFieldHeaderAndDockOpenTheirRealDestinationsAndBlockNodeInput()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen(); var field = SceneComponent<AdventureFieldView>();
            var world = AppRoot.Instance.World; var map = screen.CurrentMap;
            foreach (string name in new[] { "_gildedBagButton", "_gildedProfileButton", "_gildedSettingsButton" })
            {
                var button = (Button)typeof(AdventureFieldView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
                Assert.That(button, Is.Not.Null, name + " must bind the shared header action.");
                string saved = System.IO.File.ReadAllText(WorldPath); Vector2 position = field.HeroMapPosition;
                yield return Click(button);
                Assert.That(SceneComponent<CommerceHost>().IsOpen, Is.True, name);
                yield return WaitFor(() => !field.Scroll.enabled, "The shared overlay must block field input.");
                screen.VisitNode("keeper");
                Assert.That(screen.IsTravelling, Is.False);
                Assert.That(field.HeroMapPosition, Is.EqualTo(position));
                Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
                SceneComponent<CommerceHost>().Close();
                yield return WaitFor(() => !screen.IsModalOpen, "Closing shared chrome returns field control.");
            }
            var worlds = (Button)typeof(AdventureFieldView).GetField("_worldButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
            yield return Click(worlds); Assert.That(screen.IsWorldSelectionOpen, Is.True);
            yield return Click(FindButton("WorldNode_" + map.Id));
            yield return WaitFor(() => screen.IsFieldOpen && !screen.IsSelectingWorld, "The dock returns through the existing realm entry.");
            var codex = (Button)typeof(AdventureFieldView).GetField("_codexButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
            yield return Click(codex); Assert.That(SceneComponent<MonsterCodexView>().IsOpen, Is.True);
            SceneComponent<MonsterCodexView>().Close();
            yield return WaitFor(() => !screen.IsModalOpen, "Codex close returns to exploration.");
            var home = (Button)typeof(AdventureFieldView).GetField("_gildedHomeButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
            yield return Click(home); yield return WaitForScene(HomePath);
        }

        [UnityTest] public IEnumerator OptionalNodeDispatchesOnceAfterArrivalAndRetainsItsSavedCompletion()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen(); var map = screen.CurrentMap; var world = AppRoot.Instance.World;
            var traveler = map.Nodes.Single(n => n.Id == "traveler");
            CompleteRequirements(map, traveler, new HashSet<string>());
            MoveFixtureToNode(map, map.Nodes.Single(n => n.Id == "keeper"));
            yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap; traveler = map.Nodes.Single(n => n.Id == "traveler");
            int coins = world.Progress.Coins;
            screen.VisitNode(traveler.Id);
            screen.VisitNode("arrival");
            Assert.That(screen.IsTravelling, Is.True);
            Assert.That(screen.IsModalOpen, Is.False, "No event may open before the walk ends.");
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            yield return WaitForTravel();
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo(traveler.Id), "Overlapping commands cannot change the reserved destination.");
            Assert.That(screen.IsModalOpen, Is.True, "Arrival opens the optional NPC without another Talk/Continue press.");
            Assert.That(SceneComponent<StoryDialogueView>().IsOpen, Is.True);
            Assert.That(world.Progress.HasCompleted(map.Id, traveler.Id), Is.False, "Reading owns no completion reward.");
            yield return FinishStorySection();
            yield return WaitFor(() => !screen.IsModalOpen, "Dialogue completion releases exploration.");
            int earned = world.Progress.Coins;
            Assert.That(world.Progress.HasCompleted(map.Id, traveler.Id), Is.True);
            screen.VisitNode(traveler.Id); screen.VisitNode(traveler.Id);
            Assert.That(world.Progress.Coins, Is.EqualTo(earned));
            var restored = new Aevareth.Adventure.WorldSession(WorldPath);
            Assert.That(restored.GetCurrentNode(map).Id, Is.EqualTo(traveler.Id));
            Assert.That(restored.Progress.HasCompleted(map.Id, traveler.Id), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(earned));
        }
    }
}
