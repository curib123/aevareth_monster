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
            int originalSortingOrder = canvas.sortingOrder;

            yield return Click(FindButton("FieldWalkButton"));
            var course = SceneComponent<PlatformerAdventureView>();
            Assert.That(course.gameObject.activeInHierarchy, Is.True);
            Assert.That(screen.IsFieldOpen, Is.False);
            Assert.That(canvas.worldCamera, Is.EqualTo(course.GetComponentInChildren<Camera>()));
            int highestScenery = course.GetComponentsInChildren<SpriteRenderer>().Max(renderer => renderer.sortingOrder);
            Assert.That(canvas.sortingOrder, Is.GreaterThan(highestScenery), "Story panels must draw above the course scenery.");
            Assert.That(world.GetCurrentNode(map).Id, Is.EqualTo("arrival"));
            Assert.That(System.IO.File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return UiAuditRecorder.Capture("verdant-course-open");

            yield return Click(FindButton("PlatformerJournalButton"));
            Assert.That(screen.IsModalOpen, Is.True);
            yield return UiAuditRecorder.Capture("realm-verdant-course-journal");
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(() => !screen.IsModalOpen, "Closing the journal must return to the course.");
            yield return Click(FindButton("PlatformerLocationsButton"));
            Assert.That(screen.IsFieldOpen, Is.True);
            Assert.That(course.gameObject.activeInHierarchy, Is.False);
            Assert.That(canvas.worldCamera, Is.EqualTo(originalCamera));
            Assert.That(canvas.sortingOrder, Is.EqualTo(originalSortingOrder));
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
            AppRoot.Instance.World.RequestExplorationReturn();
            AppRoot.Instance.World.RequestPlatformerReturn();
            yield return ReloadExploration();
            var screen = CurrentMapScreen();
            Assert.That(AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id, Is.EqualTo("traveler"));
            Assert.That(FindButton("FieldWalkButton", false).gameObject.activeInHierarchy, Is.False);
            yield return Click(SceneComponent<AdventureFieldView>().GetStopButton("traveler"));
            Assert.That(screen.IsModalOpen, Is.True, "A saved side location must still open its original interaction.");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator LeavingAWildBattleReturnsToTheVerdantCourseCheckpoint()
        {
            yield return OpenMap();
            var map = CurrentMapScreen().CurrentMap;
            var wild = map.Nodes.Single(node => node.Id == "wild-meadow");
            CompleteRequirements(map, wild, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, wild);
            yield return ReloadExploration();
            yield return Click(FindButton("FieldWalkButton"));
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, wild.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var screen = CurrentMapScreen();
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null,
                "The physical wild encounter must open. Player=" + body.position + "; trigger=" + point.GetComponent<Collider2D>().bounds +
                "; current=" + AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id + "; can process=" + screen.CanProcessPlatformerStory +
                "; modal=" + screen.IsModalOpen + "; error=" + AppRoot.Instance.World.LastError);
            yield return WaitForScene(BattlePath);
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            var returned = SceneComponent<PlatformerAdventureView>();
            Assert.That(returned.gameObject.activeInHierarchy, Is.True, "Battle return should resume the selected walking route.");
            Assert.That(AppRoot.Instance.World.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(wild.Id));
            var checkpoint = returned.transform.Find("Emerald Falls Checkpoint");
            Assert.That(returned.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position.x,
                Is.EqualTo(checkpoint.position.x).Within(.1f));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator GuardianUnlockRevealReturnsToTheVerdantCourse()
        {
            const int veteranLevel = 40;
            System.IO.File.WriteAllText(WorldPath, "{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(veteranLevel) + "}]}");
            yield return OpenMap(legacyRoute: true);
            var map = CurrentMapScreen().CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            CompleteRequirements(map, guardian, new System.Collections.Generic.HashSet<string>());
            MoveFixtureToNode(map, guardian);
            yield return ReloadExploration();
            yield return Click(FindButton("FieldWalkButton"));
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, guardian.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null);
            yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            yield return WinCurrentBattle();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            var screen = CurrentMapScreen();
            Assert.That(screen.IsWorldUnlockOpen, Is.True);
            yield return Click(FindButton("WorldUnlockSkipButton"));
            yield return WaitFor(() => !screen.IsModalOpen, "The unlock reveal must return control to Verdant.");
            Assert.That(screen.IsWorldSelectionOpen, Is.False);
            Assert.That(SceneComponent<PlatformerAdventureView>().gameObject.activeInHierarchy, Is.True);
            Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, guardian.Id), Is.True);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator VerdantPassageWaitsForTheNextWorldToBeReady()
        {
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var world = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == "guardian");
            var passage = map.Nodes.Single(node => node.Id == "world-passage");
            var water = WorldMaps().Single(worldMap => worldMap.Id == passage.TargetWorldId);
            CompleteFixtureNode(map, guardian, new System.Collections.Generic.HashSet<string>());
            Assert.That(world.TryBeginPlatformerTravel(map, passage.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            Assert.That(world.TryUsePortal(map, passage, water), Is.True, world.LastError);
            Assert.That(world.Progress.HasCompleted(map.Id, passage.Id), Is.True);
            world.SelectMap(map);
            Assert.That(world.TryBeginPlatformerTravel(map, guardian.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            yield return Click(FindButton("FieldWalkButton"));
            var course = SceneComponent<PlatformerAdventureView>();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(p => p.Matches(map.Id, passage.Id));
            var body = course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>();
            var target = new Vector2(point.transform.position.x, body.position.y);
            body.transform.position = new Vector3(target.x, target.y, body.transform.position.z);
            body.position = target;
            Physics2D.SyncTransforms();
            yield return WaitFor(() => course.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                .Any(text => text.text.Contains("exploration is not ready")), "The passage must explain why Tideglass is unavailable.");
            Assert.That(world.Progress.CurrentMapId, Is.EqualTo(map.Id));
            Assert.That(screen.IsSelectingWorld, Is.False);
            Assert.That(course.gameObject.activeInHierarchy, Is.True);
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
            // Re-entering through the atlas starts a fresh visit and clears depletion.
            // Refresh this visit so the native Journal must exercise leaving and returning.
            screen.RefreshAdventurePresentation();yield return null;int coins=world.Progress.Coins;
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
