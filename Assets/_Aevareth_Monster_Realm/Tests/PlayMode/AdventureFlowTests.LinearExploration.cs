using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator VerdantWalkOpensTheSavedCourseAndReturnsToTheLocationMap()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            Assert.That(world.VisitNode(map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            string saved = System.IO.File.ReadAllText(WorldPath);
            var canvas = screen.GetComponent<Canvas>();
            var originalCamera = canvas.worldCamera;

            yield return Click(FindButton("FieldWalkButton"));
            var course = SceneComponent<PlatformerAdventureView>();
            Assert.That(course.gameObject.activeInHierarchy, Is.True);
            Assert.That(screen.IsFieldOpen, Is.False);
            Assert.That(canvas.worldCamera, Is.EqualTo(course.GetComponentInChildren<Camera>()));
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo("arrival"));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return UiAuditRecorder.Capture("verdant-course-open");

            yield return Click(FindButton("PlatformerJournalButton"));
            Assert.That(screen.IsModalOpen, Is.True);
            yield return UiAuditRecorder.Capture("verdant-course-journal");
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(() => !screen.IsModalOpen, "Closing the journal must return to the course.");
            yield return Click(FindButton("PlatformerLocationsButton"));
            Assert.That(screen.IsFieldOpen, Is.True);
            Assert.That(course.gameObject.activeInHierarchy, Is.False);
            Assert.That(canvas.worldCamera, Is.EqualTo(originalCamera));
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo("arrival"));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return Click(FindButton("FieldWalkButton"));
            yield return Click(FindButton("PlatformerWorldsButton"));
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(course.gameObject.activeInHierarchy, Is.False);
            Assert.That(canvas.worldCamera, Is.EqualTo(originalCamera));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator SavedSideLocationRemainsAvailableInTheExistingLocationMap()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var traveler = map.Nodes.Single(node => node.Id == "traveler");
            CompleteRequirements(map, traveler, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, traveler);
            yield return ReloadExploration();
            var screen = CurrentMapScreen();
            Assert.That(AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id, Is.EqualTo("traveler"));
            Assert.That(FindButton("FieldWalkButton", false).gameObject.activeInHierarchy, Is.False);
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton("traveler"));
            Assert.That(screen.IsModalOpen, Is.True, "A saved side location must still open its original interaction.");
        }

        [UnityTest]
        public IEnumerator UnavailableActivityExplainsWhyTheLocationDidNotOpen()
        {
            yield return OpenMap();
            var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var node = map.Nodes.First(candidate => !string.IsNullOrEmpty(candidate.AdventureId));
            CompleteFixtureNode(map, map.Nodes.Single(candidate => candidate.Id == "keeper"), new System.Collections.Generic.HashSet<string>());
            CompleteRequirements(map, node, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, node); yield return ReloadExploration();
            screen = CurrentMapScreen(); map = screen.CurrentMap;
            var host = screen.GetComponent<RealmAdventureHost>();
            Assert.That(host, Is.Not.Null);
            Object.Destroy(host); yield return null;
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton(node.Id));
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.IsOpen, Is.True, "A failed activity must explain the problem to the player.");
            Assert.That(dialogue.GetComponentsInChildren<TMPro.TMP_Text>().Any(text => text.text.Contains("could not open")), Is.True);
            Assert.That(AppRoot.Instance.World.IsAdventureComplete(node.AdventureId), Is.False);
        }

        [UnityTest]
        public IEnumerator ExplorationHasSharedHeaderAndNavigationInsteadOfAMovementContinueButton()
        {
            yield return OpenMap();var field=SceneComponent<AdventureFieldView>();
            foreach(string name in new[]{"_worldButton","_codexButton","_gildedHomeButton","_gildedProfileButton","_gildedBagButton","_gildedSettingsButton"})
            {
                var button=typeof(AdventureFieldView).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(field) as Button;
                Assert.That(button!=null&&button.gameObject.activeInHierarchy,Is.True,name);
            }
            Assert.That(field.GetComponentInChildren<CelestialHeader>(),Is.Not.Null);
            Assert.That(field.GetComponentInChildren<CelestialNavigation>(),Is.Not.Null);
            Assert.That(field.GetComponentsInChildren<Button>().Any(b=>b.name=="FieldGuideButton"||b.name=="FieldExplorationButton"),Is.False);
        }

        [UnityTest]
        public IEnumerator JournalSelectsAnOptionalVisitWithoutMovingOrChangingTheCanonRoute()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;var world=AppRoot.Instance.World;
            var node=map.Nodes.First(candidate=>candidate.Trigger==NodeTrigger.Npc&&!candidate.IsStory);
            CompleteRequirements(map,node,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,node);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;
            string saved=System.IO.File.ReadAllText(WorldPath);var canon=ExplorationGuidance.NextStep(world,map);
            yield return Click(FindButton("FieldJournalButton"));yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            var journal=SceneComponent<AdventureJournalView>();var entries=journal.GetComponentsInChildren<ScrollRect>().Single(scroll=>scroll.name=="Journal Entries");
            var visit=ActiveCommerceButton("Visit_"+node.Id);CommerceUi.Reveal(entries,visit.gameObject);yield return null;yield return Click(visit);
            Assert.That(journal.IsOpen,Is.False);Assert.That(screen.IsGuidedVisitAtCurrent,Is.True);
            Assert.That(System.IO.File.ReadAllText(WorldPath),Is.EqualTo(saved));Assert.That(ExplorationGuidance.NextStep(world,map),Is.SameAs(canon));
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton(node.Id));Assert.That(screen.IsModalOpen,Is.True);
            yield return FinishStorySection();Assert.That(world.Progress.HasCompleted(map.Id,node.Id),Is.True);
        }

        [UnityTest]
        public IEnumerator WildEncounterAutomaticallyStartsBattleAfterItsPresentation()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;
            wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);float start=Time.realtimeSinceStartup;screen.VisitNode(wild.Id);
            Assert.That(screen.IsModalOpen,Is.True);
            Assert.That(screen.GetComponentsInChildren<Button>().Any(button=>button.name=="MapBattleButton"||button.name=="MapMaybeLaterButton"),Is.False);
            yield return WaitFor(()=>screen==null||screen.IsLoading,"Wild encounters start automatically.");
            Assert.That(Time.realtimeSinceStartup-start,Is.GreaterThanOrEqualTo(2f));
            yield return WaitForScene(BattlePath);Assert.That(CurrentBattleScreen().State,Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator FaintedWildEncounterFocusesRecoveryAndReturnsHomeWithTheKeyboard()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild);CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map,wild);yield return ReloadExploration();screen=CurrentMapScreen();
            var world=AppRoot.Instance.World;typeof(WorldProgress).GetMethod("SetMonsterHp",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(world.Progress,new object[]{AppRoot.Instance.Profile.StarterId,0});
            screen.VisitNode(wild.Id);yield return WaitFor(()=>FindButton("MapDialogueContinueButton",false).isActiveAndEnabled,"A fainted companion must get a Return Home recovery action.");
            var recovery=FindButton("MapDialogueContinueButton");Assert.That(recovery.GetComponentInChildren<Text>().text,Is.EqualTo("Return Home"));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(recovery.gameObject));
            yield return PressCollectionKey(Key.Enter);yield return WaitForScene(HomePath);Assert.That(world.Encounter,Is.Null);
        }

        [UnityTest]
        public IEnumerator JournalKeepsTheExistingOptionalTrainerReachable()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var trainer=map.Nodes.First(node=>node.Trigger==NodeTrigger.Trainer&&!node.IsStory&&string.IsNullOrEmpty(node.AdventureId));
            CompleteRequirements(map,trainer,new System.Collections.Generic.HashSet<string>());MoveFixtureToNode(map,trainer);yield return ReloadExploration();
            yield return Click(FindButton("FieldJournalButton"));yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            Assert.That(ActiveCommerceButton("Visit_"+trainer.Id).interactable,Is.True);
        }

        [UnityTest]
        public IEnumerator JournalRevisitsACompletedStoryHabitatByLeavingAndReturning()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;var world=AppRoot.Instance.World;
            var wild=map.Nodes.First(node=>node.Trigger==NodeTrigger.Wild&&node.IsStory&&node.AllowReplay);
            CompleteRequirements(map,wild,new System.Collections.Generic.HashSet<string>());MoveFixtureToNode(map,wild);
            Assert.That(world.VisitNode(map,wild.Id,17),Is.EqualTo(NodeVisitResult.Battle));Assert.That(world.ResolveEncounter(true,false),Is.True,world.LastError);
            yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;int coins=world.Progress.Coins;
            Assert.That(world.Progress.IsWildDepleted(map.Id,wild.Id),Is.True);
            yield return Click(FindButton("FieldJournalButton"));yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            var journal=SceneComponent<AdventureJournalView>();var entries=journal.GetComponentsInChildren<ScrollRect>().Single(scroll=>scroll.name=="Journal Entries");
            var visit=ActiveCommerceButton("Visit_"+wild.Id);CommerceUi.Reveal(entries,visit.gameObject);yield return null;yield return Click(visit);
            TestContext.WriteLine("Habitat visit selected: "+world.GetCurrentNode(map).Id+" -> "+screen.GuidedNextStep()?.Id);
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton(screen.GuidedNextStep().Id));yield return WaitForTravel();
            Assert.That(world.GetCurrentNode(map).Id,Is.Not.EqualTo(wild.Id));Assert.That(world.Progress.IsWildDepleted(map.Id,wild.Id),Is.False);
            TestContext.WriteLine("Habitat departure: "+world.GetCurrentNode(map).Id+" -> "+screen.GuidedNextStep()?.Id);
            var camp=world.GetAdventureActivity(map,world.GetCurrentNode(map));Assert.That(camp?.Kind,Is.EqualTo(AdventureKind.Camp));
            yield return FinishStorySection();Assert.That(world.IsAdventureComplete(camp.Id),Is.True);
            yield return FinishStorySection();
            yield return WaitFor(()=>!screen.IsModalOpen&&SceneComponent<AdventureFieldView>().GetStopButton(screen.GuidedNextStep().Id).interactable,"The rested camp releases the guided route.");
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton(screen.GuidedNextStep().Id));yield return WaitForTravel();
            Assert.That(world.GetCurrentNode(map).Id,Is.EqualTo(wild.Id),"The guided return must re-enter the selected habitat.");
            Assert.That(world.Encounter,Is.Not.Null,"Re-entering a replayable habitat must present a fresh encounter. "+FindText("Field Status").text);
            TestContext.WriteLine("Habitat re-entered: "+world.Encounter.Node.Id);yield return WaitForScene(BattlePath);
            Assert.That(world.Encounter.Node.Id,Is.EqualTo(wild.Id));Assert.That(world.Progress.Coins,Is.EqualTo(coins));
        }

        [UnityTest]
        public IEnumerator CurrentChestNodeTapClaimsItsRewardAndReloadRetainsItExactlyOnce()
        {
            yield return OpenMap();var screen=CurrentMapScreen();var map=screen.CurrentMap;
            var chest=map.Nodes.First(node=>node.Trigger==NodeTrigger.Treasure);CompleteRequirements(map,chest,new System.Collections.Generic.HashSet<string>());
            string id=chest.Id;MoveFixtureToNode(map,chest);yield return ReloadExploration();screen=CurrentMapScreen();map=screen.CurrentMap;chest=map.Nodes.Single(node=>node.Id==id);
            var world=AppRoot.Instance.World;int coins=world.Progress.Coins;
            Assert.That(world.Progress.HasCompleted(map.Id,id),Is.False);
            var action=SceneComponent<AdventureFieldView>().GetStopButton(id);
            yield return Click(action);
            Assert.That(world.Progress.HasCompleted(map.Id,id),Is.True);int earned=world.Progress.Coins;
            Assert.That(earned,Is.GreaterThanOrEqualTo(coins));screen.VisitNode(id);yield return null;
            Assert.That(world.Progress.Coins,Is.EqualTo(earned));
            var restored=new WorldSession(WorldPath);Assert.That(restored.Progress.HasCompleted(map.Id,id),Is.True);Assert.That(restored.Progress.Coins,Is.EqualTo(earned));
        }
    }
}
