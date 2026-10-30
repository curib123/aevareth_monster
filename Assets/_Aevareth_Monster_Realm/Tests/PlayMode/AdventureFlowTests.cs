using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private const string MapPath =
            "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const string BattlePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string HomePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const float TimeoutSeconds = 12f;
        // Functional scene activation budget: measured cold Battle loads took up to
        // 87 seconds under Editor memory/I/O pressure. This is not a scene-load performance certification.
        private const float SceneLoadTimeoutSeconds = 180f;
        private static readonly MapElement[] VerticalMapElements =
            { MapElement.Grass, MapElement.Water };
        private JourneyProfileFileScope _profileFiles;
        private JourneyProfileFileScope _worldFiles;
        private BackgroundInputScope _inputScope;
        private Mouse _mouse;
        private Keyboard _keyboard;
        private Action<InputEventPtr, InputDevice> _ignoreHostState;
        private Action _restoreBlockedWorldPath;
        private Action _restoreMotionPreference;

        private static string ProfilePath => JourneySavePaths.ProfilePath;
        private static string WorldPath => JourneySavePaths.WorldPath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return DestroyAppRoots();
            try
            {
                // VFX scenarios need a reproducible preference, scoped to this validation identity.
                bool hadMotion=PlayerPrefs.HasKey(AevarethUiPreferences.ReducedMotionKey);int motion=PlayerPrefs.GetInt(AevarethUiPreferences.ReducedMotionKey,0);
                _restoreMotionPreference=()=>{if(hadMotion)PlayerPrefs.SetInt(AevarethUiPreferences.ReducedMotionKey,motion);else PlayerPrefs.DeleteKey(AevarethUiPreferences.ReducedMotionKey);PlayerPrefs.Save();};AevarethUiPreferences.ReducedMotion=false;
                // Each scope preserves the original document and existing store backups independently.
                _profileFiles = new JourneyProfileFileScope(ProfilePath);
                _worldFiles = new JourneyProfileFileScope(WorldPath);
                new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "flampio", "Aelia", 21, JourneyOnboardingStage.Complete));
                _inputScope = new BackgroundInputScope();
                _mouse = InputSystem.AddDevice<Mouse>();
                _ignoreHostState = (eventPtr, device) =>
                {
                    if (device != _mouse && device != _keyboard &&
                        (eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>()))
                        eventPtr.handled = true;
                };
                InputSystem.onEvent += _ignoreHostState;
            }
            catch
            {
                DisposeFixture();
                throw;
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _restoreAtlasPreferences?.Invoke(); _restoreAtlasPreferences=null;
            try
            {
                // Unload views before restoring saves so no view coroutine can write into restored data.
                Scene previous = SceneManager.GetActiveScene();
                Scene cleanup = SceneManager.CreateScene("AdventureFlowCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(cleanup);
                if (previous.IsValid() && previous.isLoaded)
                {
                    AsyncOperation unloading = SceneManager.UnloadSceneAsync(previous);
                    if (unloading != null)
                        yield return unloading;
                }
                yield return DestroyAppRoots();
            }
            finally
            {
                DisposeFixture();
            }
        }

        [UnityTest]
        public IEnumerator WorldSelectionStartsWithTenWorldStatesAndReadOnlyHoverFocusPreviews()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadScene(MapPath);
            string initializedSave = File.ReadAllText(WorldPath);
            WorldMapScreen screen = CurrentMapScreen();
            MapDefinition[] maps = WorldMaps();
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(screen.IsFieldOpen || screen.IsSelectingWorld, Is.False);
            Assert.That(maps, Has.Length.EqualTo(10));
            Assert.That(WorldNodeStatus(maps[0]), Is.EqualTo("CURRENT"));
            Assert.That(WorldNodeStatus(maps[1]), Is.EqualTo("LOCKED"));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.Empty);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave));
            EventSystem.current.SetSelectedGameObject(FindButton("WorldNode_" + maps[0].Id).gameObject);
            yield return PressCollectionKey(Key.DownArrow);
            Assert.That(FindText("WorldDescriptionTitle").text, Is.EqualTo(maps[1].DisplayName));
            Assert.That(FindText("WorldDescription").text, Is.EqualTo(maps[1].Description));
            yield return Hover(FindButton("WorldNode_" + maps[1].Id));
            Assert.That(FindText("WorldDescriptionTitle").text, Is.EqualTo(maps[1].DisplayName));
            Assert.That(FindText("WorldDescription").text, Is.EqualTo(maps[1].Description));
            for (int index = 0; index < 5; index++)
            {
                Assert.That(FindImage("WorldMonsterPortrait" + index).sprite, Is.SameAs(maps[1].EncounterPool[index].Front));
                Assert.That(FindImage("WorldMonsterPortrait" + index).color, Is.EqualTo(Color.black));
                Assert.That(FindText("WorldMonsterName" + index).text, Is.EqualTo("???"));
            }
            Assert.That(FindButton("WorldSelectionExploreButton", false).interactable, Is.False);
            Vector2 avatar = SceneComponent<WorldSelectionView>().AvatarPosition;
            yield return Click(FindButton("WorldNode_" + maps[1].Id));
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(screen.IsSelectingWorld || screen.IsFieldOpen, Is.False);
            Assert.That(SceneComponent<WorldSelectionView>().AvatarPosition, Is.EqualTo(avatar));
            Assert.That(FindText("World Selection Feedback").text, Does.Contain("Verdant Reach"));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.Empty);
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave), "Inspecting or choosing a locked world must not change initialized companion progress.");
        }

        // This isolated cold-start case observed 194 seconds of scene activation before input.
        // Keep normal 12-second interaction waits; only the framework's total case budget changes.
        [UnityTest, Timeout(240000)]
        public IEnumerator JournalIsReadOnlyWhileContinueDispatchesAndTravelsOnce()
        {
            yield return OpenMap();
            WorldMapScreen screen = CurrentMapScreen();
            var field = SceneComponent<AdventureFieldView>();
            MapDefinition map = screen.CurrentMap;
            MapNodeDefinition entry = AppRoot.Instance.World.GetCurrentNode(map);
            string saved = File.ReadAllText(WorldPath);
            Vector2 avatar = field.HeroMapPosition;
            Assert.That(field.GetComponentsInChildren<Text>().Any(t => t.name == "Field Objective"), Is.False);
            Button journal = FindButton("FieldJournalButton");
            var journalRect = (RectTransform)journal.transform;
            var point = RectTransformUtility.WorldToScreenPoint(journal.GetComponentInParent<Canvas>().worldCamera,
                journalRect.TransformPoint(journalRect.rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(journal),
                "Journal hit testing: " + string.Join(", ", hits.Select(hit => hit.gameObject.name)));
            yield return Click(FindButton("FieldJournalButton"));
            Assert.That(screen.IsModalOpen, Is.True);
            yield return WaitFor(() => !field.Scroll.enabled, "Journal must pause field browsing.");
            Assert.That(field.Scroll.enabled, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(() => !screen.IsModalOpen, "The Journey Journal must release the original field after native Close.");
            Assert.That(screen.IsModalOpen, Is.False);
            yield return Click(field.GetStopButton(entry.Id));
            Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id,entry.Id), Is.True);
            Assert.That(field.GetComponentsInChildren<Button>(true).Any(b => b.name == "FieldExplorationButton" && b.gameObject.activeInHierarchy), Is.False);
            saved = File.ReadAllText(WorldPath);
            int coins=AppRoot.Instance.World.Progress.Coins;
            var keeper = map.Nodes.Single(node => node.Id == "keeper");
            Assert.That(screen.IsModalOpen, Is.False, "The completed arrival must release native field input before the next stop.");
            Assert.That(AppRoot.Instance.World.CanTravelTo(map, keeper, out string reason), Is.True, reason);
            // Completing arrival changes the camera's next-destination framing. Finish that
            // public focus operation before sampling a fixed native pointer position.
            field.FocusNode(keeper.Id, true);yield return null;
            yield return Click(field.GetStopButton(keeper.Id));
            yield return WaitFor(() => screen.IsTravelling || AppRoot.Instance.World.GetCurrentNode(map).Id == keeper.Id,
                "The native keeper click must start travel before waiting for its completion.");
            yield return WaitForTravel();
            Assert.That(AppRoot.Instance.World.GetCurrentNode(map).Id,Is.EqualTo("keeper"));
            Assert.That(screen.IsModalOpen,Is.True);
            Assert.That(File.ReadAllText(WorldPath),Is.Not.EqualTo(saved));
            Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(coins),"Walking must not auto-complete or reward the keeper conversation.");
        }

        [UnityTest]
        public IEnumerator WorldSelectionKeyboardRevealsTheLastRealmWithoutUnlockingOrSavingIt()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadScene(MapPath);
            string initializedSave = File.ReadAllText(WorldPath);
            MapDefinition[] maps = WorldMaps();
            WorldSelectionView selection = SceneComponent<WorldSelectionView>();
            Vector2 before = selection.Scroll.content.anchoredPosition;
            EventSystem.current.SetSelectedGameObject(FindButton("WorldNode_" + maps[0].Id).gameObject);
            yield return PressCollectionKey(Key.UpArrow);
            Assert.That(selection.InspectedMap, Is.SameAs(maps[9]));
            Assert.That(Vector2.Distance(before, selection.Scroll.content.anchoredPosition), Is.GreaterThan(1f));
            var target = (RectTransform)FindButton("WorldNode_" + maps[9].Id).transform;
            Assert.That(selection.Scroll.viewport.rect.Contains(selection.Scroll.viewport.InverseTransformPoint(
                target.TransformPoint(target.rect.center))), Is.True);
            yield return PressCollectionKey(Key.Enter);
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.True);
            Assert.That(CurrentMapScreen().IsSelectingWorld, Is.False);
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.Empty);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave));
        }

        [UnityTest]
        public IEnumerator WorldSelectionAnimatesBeforeCommitAndDisableRollsTheAvatarBack()
        {
            yield return LoadScene(MapPath);
            string initializedSave = File.ReadAllText(WorldPath);
            WorldMapScreen screen = CurrentMapScreen();
            WorldSelectionView selection = SceneComponent<WorldSelectionView>();
            MapDefinition first = WorldMaps()[0];
            Vector2 origin = selection.AvatarPosition;
            yield return Click(FindButton("WorldNode_" + first.Id));
            yield return WaitFor(() => screen.IsSelectingWorld && Vector2.Distance(selection.AvatarPosition, origin) > 0.1f,
                "Selecting a world must visibly move the character before committing the destination.");
            Assert.That(screen.IsFieldOpen, Is.False);
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.Empty);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave));
            Assert.That(FindButton("WorldNode_" + first.Id, false).IsInteractable(), Is.False);
            Assert.That(FindButton("WorldSelectionExploreButton", false).IsInteractable(), Is.False);
            Assert.That(FindButton("Realm Journal Button", false).IsInteractable(), Is.False);
            Assert.That(selection.Scroll.enabled, Is.False);
            Assert.That(screen.CanOpenCommerce, Is.False);
            Assert.That(Resources.FindObjectsOfTypeAll<Button>().Any(button => button.gameObject.scene == SceneManager.GetActiveScene() &&
                (button.name == "WorldSelectionHomeButton" || button.name == "WorldSelectionCompanionsButton") && button.gameObject.activeInHierarchy), Is.False,
                "Retired footer scaffolding is not a visible travel control.");
            screen.GoHome(); screen.OpenCodex();
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MapPath));
            Assert.That(screen.IsSelectingWorld, Is.True); Assert.That(screen.IsModalOpen, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave));
            screen.enabled = false;
            yield return null;
            Assert.That(screen.IsSelectingWorld, Is.False);
            Assert.That(Vector2.Distance(selection.AvatarPosition, origin), Is.LessThan(0.01f));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.Empty);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(initializedSave));
            screen.enabled = true;
            yield return null;
            yield return EnterWorld(first.Id);
            Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(first.Id));
            Assert.That(AppRoot.Instance.World.Progress.CompletedNodes, Is.Empty,
                "Entering a world must wait for the player to visit its arrival stop.");
        }

        [UnityTest]
        public IEnumerator GuardianVictoryUnlocksTheNextWorldAndCompletedWorldsCanBeRevisited()
        {
            // This fixture proves native unlock/revisit behavior, not a level-one boss balance claim.
            const int veteranLevel = 40;
            File.WriteAllText(WorldPath, "{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(veteranLevel) + "}]}");
            yield return OpenMap(legacyRoute: true);
            MapDefinition grass = CurrentMapScreen().CurrentMap;
            MapDefinition water = WorldMaps().Single(map => map.Element == MapElement.Water);
            Assert.That(AppRoot.Instance.World.IsWorldUnlocked(water), Is.False);
            MapNodeDefinition guardian = grass.Nodes.Single(node => node.Trigger == NodeTrigger.Boss);
            CompleteRequirements(grass, guardian, new HashSet<string>());
            MoveFixtureToNode(grass, guardian);
            yield return ReloadExploration();
            yield return ClickNodeAndWait(guardian);
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            Assert.That(CurrentBattleScreen().State.PlayerLevel, Is.EqualTo(veteranLevel));
            Assert.That(CurrentBattleScreen().State.EnemyLevel, Is.EqualTo(guardian.Level));
            yield return WinCurrentBattle();
            Assert.That(AppRoot.Instance.World.IsWorldCompleted(grass), Is.True);
            Assert.That(AppRoot.Instance.World.IsWorldUnlocked(water), Is.True);
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(CurrentMapScreen().IsFieldOpen, Is.True);
            yield return OpenJourneyWorldSelection();
            Assert.That(WorldNodeStatus(water), Is.EqualTo("AVAILABLE"));
            yield return EnterWorld(water.Id);
            yield return OpenJourneyWorldSelection();
            Assert.That(WorldNodeStatus(grass), Is.EqualTo("COMPLETED"));
            Assert.That(WorldNodeStatus(water), Is.EqualTo("CURRENT"));
            yield return EnterWorld(grass.Id);
            Assert.That(AppRoot.Instance.World.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(guardian.Id));
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.HasCompleted(grass.Id, guardian.Id), Is.True);
        }

        [UnityTest]
        public IEnumerator ActualBattleDiscoversItsSpeciesAfterRetreatAndSelectorReload()
        {
            yield return OpenMap();
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition wild = map.Nodes.Single(node => node.Id == "wild-meadow");
            CompleteRequirements(map, wild, new HashSet<string>());
            MoveFixtureToNode(map, wild);
            yield return ReloadExploration();
            var seen = new HashSet<string>(AppRoot.Instance.World.Progress.SeenMonsterIds);
            yield return ClickNodeAndWait(wild);
            seen.Add(AppRoot.Instance.World.Encounter.Enemy.Id);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.True);
            Assert.That(new WorldSession(WorldPath).Progress.SeenMonsterIds, Is.EquivalentTo(seen),
                "Showing the actual creature in the map invitation must save its discovery.");
            string afterPresentation = File.ReadAllText(WorldPath);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(afterPresentation));
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds, Is.EquivalentTo(seen),
                "The timed presentation preserves discovery without completing the encounter.");
            string encountered = AppRoot.Instance.World.Encounter.Enemy.Id;
            seen.Add(encountered);
            Assert.That(seen.Count, Is.InRange(1, 5), "Field sightings and encounters discover the local pool without capturing it.");
            Assert.That(new WorldSession(WorldPath).Progress.SeenMonsterIds, Is.EquivalentTo(seen));
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            Assert.That(new WorldSession(WorldPath).Progress.HasSeenMonster(encountered), Is.True);
            Assert.That(AppRoot.Instance.World.Progress.CapturedMonsterIds, Is.Empty);
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            Assert.That(CurrentBattleScreen().State.IsOver, Is.True,
                "The native retreat must commit before Return becomes available. " + AppRoot.Instance.World.LastError);
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(CurrentMapScreen().IsFieldOpen, Is.True);
            yield return OpenJourneyWorldSelection();
            var returnedSeen = new HashSet<string>(new WorldSession(WorldPath).Progress.SeenMonsterIds);
            Assert.That(seen.All(returnedSeen.Contains), Is.True,
                "Returning to exploration must preserve every earlier sighting.");
            Assert.That(returnedSeen.Except(seen).All(id => map.EncounterPool.Any(monster => monster.Id == id)), Is.True,
                "The reopened field may add actual native sightings, never unrelated species.");
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds, Is.EquivalentTo(returnedSeen));
            TestContext.WriteLine("DISCOVERY_RETURN before=" + string.Join(",", seen) + " after=" + string.Join(",", returnedSeen));
            seen = returnedSeen;
            for (int index = 0; index < map.EncounterPool.Length; index++)
            {
                MonsterDefinition monster = map.EncounterPool[index];
                Assert.That(FindImage("WorldMonsterPortrait" + index).color,
                    Is.EqualTo(seen.Contains(monster.Id) ? Color.white : Color.black));
                Assert.That(FindText("WorldMonsterName" + index).text,
                    Is.EqualTo(seen.Contains(monster.Id) ? monster.DisplayName : "???"));
            }
            Assert.That(FindText("World Discovery Count").text, Does.Contain(seen.Count + " OF 5"));
            Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, wild.Id), Is.False);
            yield return DestroyAppRoots();
            yield return LoadScene(MapPath);
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.True);
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds, Is.EquivalentTo(seen));
            for (int index = 0; index < map.EncounterPool.Length; index++)
            {
                MonsterDefinition monster = map.EncounterPool[index];
                Assert.That(FindImage("WorldMonsterPortrait" + index).color,
                    Is.EqualTo(seen.Contains(monster.Id) ? Color.white : Color.black));
                Assert.That(FindText("WorldMonsterName" + index).text,
                    Is.EqualTo(seen.Contains(monster.Id) ? monster.DisplayName : "???"));
            }
            Assert.That(AppRoot.Instance.World.Progress.CapturedMonsterIds, Is.Empty);
        }

        [UnityTest]
        public IEnumerator FieldStopsStayFixedWhileTheStorySkipsOptionalTrainerBranches()
        {
            // This is a veteran's native route/position fixture, not a fresh campaign
            // progression or a claim that a level-one greedy bot can defeat every stop.
            SeedLegacyFieldRouteVeteranWorld();
            yield return OpenMap(legacyRoute: true);
            TrainLegacyFieldRouteVeteran();
            MapDefinition map = CurrentMapScreen().CurrentMap;
            Assert.That(map.Nodes, Has.Length.GreaterThan(22));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.None), Is.GreaterThanOrEqualTo(24));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Wild && !node.Legendary), Is.EqualTo(3));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Wild && node.Legendary), Is.EqualTo(1));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Trainer && node.Id.Contains("-act-")), Is.EqualTo(6));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && node.IsStory), Is.EqualTo(2));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && !node.IsStory), Is.EqualTo(2));
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Trainer && !node.IsStory && !node.Id.StartsWith("adv-", StringComparison.Ordinal)), Is.EqualTo(2));
            var positions = map.Nodes.ToDictionary(node => node.Id,
                node => SceneComponent<AdventureFieldView>().GetNodePosition(node.Id));
            string[] mainIds = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            MapNodeDefinition[] story = mainIds.Select(id => map.Nodes.Single(node => node.Id == id)).ToArray();
            Assert.That(story, Has.Length.EqualTo(12));
            AssertLegacyFieldRouteVictoryPrecondition(map, story);
            foreach (MapNodeDefinition node in story)
            {
                PinLegacyFieldRouteWildSelection(map, node);
                yield return ClickNodeAndWait(node);
                if (node.Trigger == NodeTrigger.Npc)
                    yield return FinishStorySection();
                else if (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss)
                {
                    BattleState preparedBattle = PrepareLegacyFieldRouteBattle();
                    if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
                    yield return WaitForScene(BattlePath);
                    yield return WinCurrentBattle(preparedBattle);
                    yield return Click(FindButton("BattleReturnButton"));
                    yield return WaitForScene(MapPath);
                    if (CurrentMapScreen().IsWorldUnlockOpen)
                    {
                        yield return Click(FindButton("WorldUnlockSkipButton"));
                        yield return null;
                    }
                    Assert.That(CurrentMapScreen().IsFieldOpen, Is.True);
                    // Drain can preserve HP while finite move uses still need recovery.
                    yield return RecoverAutomaticallyAtHome(map.Id);
                }
                Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, node.Id), Is.True, node.Id);
                AdventureFieldView field = SceneComponent<AdventureFieldView>();
                AssertFieldJunctionBindings(field, map);
                foreach (MapNodeDefinition stop in map.Nodes)
                {
                    Assert.That(Vector2.Distance(field.GetNodePosition(stop.Id), positions[stop.Id]), Is.LessThan(0.01f),
                        "Advancing the story must not move persistent locations across the terrain.");
                }
                if (node.Id == "keeper")
                {
                    MapNodeDefinition ambient = map.Nodes.Single(stop => stop.Id == "traveler");
                    CurrentMapScreen().GuideTo(ambient.Id);
                    yield return ClickNodeAndWait(ambient);
                    yield return FinishStorySection();
                    int coins = AppRoot.Instance.World.Progress.Coins;
                    yield return ClickNodeAndWait(ambient);
                    Assert.That(CurrentMapScreen().IsModalOpen, Is.True, "Ambient greetings repeat after completion.");
                    yield return FinishStorySection();
                    Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(coins));
                    yield return ClickNodeAndWait(node);
                }
                if (node.Id == "wild-meadow")
                {
                    MapNodeDefinition optional = map.Nodes.Single(stop => stop.Id == "sparring");
                    yield return ClickNodeAndWait(optional);
                    Assert.That(AppRoot.Instance.World.Encounter.IsTrainer, Is.True);
                    yield return RetreatFromPresentedEncounter();
                    Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, optional.Id), Is.False);
                    yield return ClickNodeAndWait(node);
                    yield return RetreatFromPresentedEncounter();
                    yield return RecoverAutomaticallyAtHome(map.Id);
                }
            }
            Assert.That(AppRoot.Instance.World.IsWorldCompleted(map), Is.True);
            foreach (MapNodeDefinition optional in map.Nodes.Where(node => !node.IsStory && node.Id != "traveler" && !node.Id.StartsWith("trail-")))
                Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, optional.Id), Is.False);
            Assert.That(AppRoot.Instance.World.Progress.Coins,
                Is.EqualTo(story.Where(node=>node.Trigger!=NodeTrigger.None).Sum(node => node.RewardCoins) + map.Nodes.Single(node => node.Id == "traveler").RewardCoins));
        }

        [UnityTest]
        public IEnumerator PointerVisitsRestDialogueAndWildEncounterThenReturnsToTheSameMap()
        {
            yield return OpenMap(legacyRoute: true);
            AppRoot root = AppRoot.Instance;
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition entry = EntryNode(map);
            MapNodeDefinition guide = map.Nodes.First(node => node.Trigger == NodeTrigger.Npc && node.IsStory &&
                RequiresNode(node, entry.Id));
            MapNodeDefinition brook = map.Nodes.Single(node => node.Id == "path-brook");
            MapNodeDefinition wild = map.Nodes.Single(node => node.Id == "wild-meadow");

            Assert.That(root.World.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(root.World.IsUnlocked(map, guide), Is.False);
            Assert.That(root.World.IsUnlocked(map, wild), Is.False);
            yield return ClickNodeAndWait(entry);
            yield return WaitFor(() => root.World.Progress.HasCompleted(map.Id, entry.Id),
                "Visiting the initial rest node should immediately save its completion.");
            Assert.That(new WorldSession(WorldPath).Progress.HasCompleted(map.Id, entry.Id), Is.True);
            Assert.That(root.World.IsUnlocked(map, guide), Is.True);
            Assert.That(root.World.IsUnlocked(map, wild), Is.False);

            yield return ClickNodeAndWait(guide);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.True);
            Assert.That(CurrentMapScreen().PendingNode, Is.SameAs(guide));
            Assert.That(root.World.Progress.HasCompleted(map.Id, guide.Id), Is.False);
            yield return FinishStorySection();
            yield return WaitFor(() => !CurrentMapScreen().IsModalOpen,
                "Confirming the dialogue should close it after saving the story node.");
            Assert.That(root.World.Progress.HasCompleted(map.Id, guide.Id), Is.True);
            if (!string.IsNullOrEmpty(guide.GrantedStoryFlag))
                Assert.That(new WorldSession(WorldPath).Progress.HasStoryFlag(guide.GrantedStoryFlag), Is.True);

            yield return ClickNodeAndWait(brook);
            Assert.That(root.World.Progress.HasCompleted(map.Id, brook.Id), Is.True);
            yield return ClickNodeAndWait(wild);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.True);
            Assert.That(root.World.Encounter.Map, Is.SameAs(map));
            Assert.That(map.EncounterPool, Does.Contain(root.World.Encounter.Enemy));
            Assert.That(root.World.Progress.HasCompleted(map.Id, wild.Id), Is.False);
            EncounterContext encounter = root.World.Encounter;
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            Assert.That(CurrentBattleScreen().State, Is.Not.Null);
            Assert.That(root.World.Encounter, Is.SameAs(encounter),
                "The battle scene must consume the map's pending encounter.");
            Assert.That(FindImage("Enemy Front Art").sprite, Is.SameAs(encounter.Enemy.GetFrontForLevel(encounter.Level)));
            Assert.That(FindImage("Player Back Art").sprite, Is.Not.Null);
            Assert.That(FindImage("Battle Environment").sprite, Is.SameAs(map.BattleArt));

            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            Assert.That(CurrentBattleScreen().State.IsOver, Is.True);
            Assert.That(CurrentBattleScreen().State.Victory, Is.False);
            Assert.That(root.World.Encounter, Is.Null);
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(map.Id));
            Assert.That(AppRoot.Instance, Is.SameAs(root));
            Assert.That(root.World.Progress.HasCompleted(map.Id, wild.Id), Is.False);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            Assert.That(root.World.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(wild.Id));
        }

        [UnityTest]
        public IEnumerator PointerAttackAndSkillDefeatTrainerAndSaveCompletionWithoutAllowingCapture()
        {
            yield return OpenMap();
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition trainer = map.Nodes.First(node => node.Trigger == NodeTrigger.Trainer);
            CompleteRequirements(map, trainer, new HashSet<string>());
            MoveFixtureToNode(map, trainer);
            yield return ReloadExploration();
            yield return ClickNodeAndWait(trainer);
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            BattleState state = CurrentBattleScreen().State;
            Assert.That(state, Is.Not.Null);
            Assert.That(FindButton("BattleCaptureButton", false).interactable, Is.False);
            var captureItems=CommerceCatalog.Load().Items.Where(item=>item.IsPrism).ToArray();
            var captureStock=captureItems.Select(item=>AppRoot.Instance.World.Progress.GetItemCount(item.Id)).ToArray();
            int captureTurn=state.TurnNumber;
            int initialPlayerHp = state.PlayerHp;
            int initialEnemyHp = state.EnemyHp;
            yield return Click(FindButton("BattleCaptureButton", false), false);
            Assert.That(state.PlayerHp, Is.EqualTo(initialPlayerHp));
            Assert.That(state.EnemyHp, Is.EqualTo(initialEnemyHp));
            Assert.That(state.Captured, Is.False);
            Assert.That(SceneComponent<BattleItemView>().IsOpen,Is.False);
            Assert.That(captureItems.Select(item=>AppRoot.Instance.World.Progress.GetItemCount(item.Id)),Is.EqualTo(captureStock));
            Assert.That(state.TurnNumber,Is.EqualTo(captureTurn));

            yield return Click(FindButton("BattleMoveButton0"));
            yield return WaitForBattleAction();
            Assert.That(state.EnemyHp, Is.LessThan(initialEnemyHp));
            Assert.That(FindText("EnemyHp").text, Is.EqualTo($"{state.EnemyHp} / {state.EnemyMaxHp}"));
            Assert.That(FindText("PlayerHp").text, Is.EqualTo($"{state.PlayerHp} / {state.PlayerMaxHp}"));
            Assert.That(state.IsOver, Is.False, "The sample trainer should survive one basic strike.");
            int afterBasic = state.EnemyHp;
            Assert.That(SceneComponent<BattleSkillPanel>().IsOpen,Is.True);
            Assert.That(state.EnemyHp, Is.EqualTo(afterBasic), "Browsing skills must not consume a turn.");
            yield return Click(FindButton("BattleMoveButton1"));
            yield return WaitForBattleAction();
            Assert.That(state.EnemyHp, Is.LessThan(afterBasic));

            for (int turn = 0; turn < 12 && !state.IsOver; turn++)
            {
                if (state.CanUseSkill(1))
                {
                    Assert.That(SceneComponent<BattleSkillPanel>().IsOpen,Is.True);
                    yield return Click(FindButton("BattleMoveButton1"));
                }
                else yield return Click(FindButton("BattleMoveButton0"));

                yield return WaitForBattleAction();
            }
            Assert.That(state.IsOver, Is.True);
            Assert.That(state.Victory, Is.True, "The sample trainer must be beatable by the saved starter.");
            Assert.That(state.Captured, Is.False);
            WorldProgress saved = new WorldSession(WorldPath).Progress;
            Assert.That(saved.HasCompleted(map.Id, trainer.Id), Is.True);
            Assert.That(saved.CapturedMonsterIds, Is.Empty);
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(map.Id));
        }

        [UnityTest]
        public IEnumerator PointerWildCaptureEitherSavesTheSpeciesOrRetaliatesBeforeRetreat()
        {
            yield return OpenWildBattle(MapElement.Grass);
            WorldSession world=AppRoot.Instance.World;EncounterContext encounter=world.Encounter;
            string mapId=encounter.Map.Id,nodeId=encounter.Node.Id,enemyId=encounter.Enemy.Id;
            BattleState state=CurrentBattleScreen().State;var catalog=CommerceCatalog.Load();
            var prism=catalog.Items.First(item=>item.IsPrism&&world.Progress.GetItemCount(item.Id)>0);
            int quantity=world.Progress.GetItemCount(prism.Id),turn=state.TurnNumber,enemyHp=state.EnemyHp;
            Assert.That(CurrentBattleScreen().PrismCaptureChance(prism),Is.GreaterThan(0));
            yield return Click(FindButton("BattleCaptureButton"));Assert.That(SceneComponent<BattleItemView>().IsPrismSelection,Is.True);
            yield return Click(ActiveCommerceButton("BattleItem_"+prism.Id));
            Assert.That(SceneComponent<BattleItemView>().GetComponentsInChildren<Text>().Any(t=>t.text.Contains("% capture chance")),Is.True);
            yield return Click(ActiveCommerceButton("Use Battle Item"));yield return WaitForBattleAction();
            Assert.That(state.TurnNumber,Is.EqualTo(turn+1));Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(FindText("BattleMessage").text,Is.EqualTo(state.LastMessage));Assert.That(state.LastMessage,Is.Not.Empty);
            Assert.That(state.EnemyHp,Is.EqualTo(enemyHp),"A Prism attempt does not damage the wild monster.");
            bool captured=state.Captured;
            yield return UiAuditRecorder.Capture(captured?"realm-prism-attempt-success":"realm-prism-attempt-failure");
            if(captured)
            {
                Assert.That(state.Victory&&state.IsOver,Is.True);var saved=new WorldSession(WorldPath).Progress;
                Assert.That(saved.CapturedMonsterIds,Does.Contain(enemyId));Assert.That(saved.HasCompleted(mapId,nodeId),Is.True);
            }
            else
            {
                Assert.That(state.LastEnemyActed,Is.True);Assert.That(world.Progress.HasCompleted(mapId,nodeId),Is.False);
                if(!state.IsOver)
                {
                    int hp=state.PlayerHp,remainingEnemyHp=state.EnemyHp,savedTurn=state.TurnNumber;
                    yield return DestroyAppRoots();yield return SceneManager.LoadSceneAsync(MapPath);yield return WaitForScene(BattlePath);
                    world=AppRoot.Instance.World;state=CurrentBattleScreen().State;
                    Assert.That(state.PlayerHp,Is.EqualTo(hp));Assert.That(state.EnemyHp,Is.EqualTo(remainingEnemyHp));Assert.That(state.TurnNumber,Is.EqualTo(savedTurn));
                    Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));Assert.That(world.Encounter.Node.Id,Is.EqualTo(nodeId));
                    yield return Click(FindButton("BattleRetreatButton"));yield return WaitForBattleAction();
                }
            }
            yield return Click(FindButton("BattleReturnButton"));
            if(captured)
            {
                yield return WaitForScene(MapPath);yield return DestroyAppRoots();yield return LoadScene(HomePath);
                Assert.That(Object.FindObjectsByType<MonsterRestCard>().Count(card=>card.Monster!=null&&card.Monster.Id==enemyId),Is.EqualTo(1),"A real accepted capture survives reload without duplicate species cards.");
                Assert.That(AppRoot.Instance.World.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            }
            else
            {
                yield return WaitForScene(state.PlayerHp<=0?HomePath:MapPath);
                Assert.That(AppRoot.Instance.World.Encounter,Is.Null);Assert.That(AppRoot.Instance.World.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            }
        }

        [UnityTest]
        public IEnumerator PointerRegionSwitchChangesArtAndFiveSpeciesPoolsAndRestoresTheSavedRegion()
        {
            yield return OpenMap(legacyRoute: true);
            var maps = new List<MapDefinition>();
            foreach (MapElement element in VerticalMapElements)
            {
                yield return EnterElementWorld(element);
                MapDefinition map = CurrentMapScreen().CurrentMap;
                maps.Add(map);
                Assert.That(CurrentMapScreen().IsFieldOpen, Is.True);
                Assert.That(FindImage("Exploration Field Environment").sprite,
                    Is.SameAs(SceneComponent<AdventureFieldView>().GetEnvironmentSprite(element)));
                Assert.That(map.BattleArt, Is.Not.Null);
                Assert.That(map.EncounterPool, Has.Length.EqualTo(5));
                Assert.That(map.EncounterPool.Select(monster => monster.Id).Distinct().Count(), Is.EqualTo(5));
                Assert.That(map.EncounterPool.All(monster => monster.Element == map.Element), Is.True);
            }
            Assert.That(maps.Select(map => map.Id).Distinct().Count(), Is.EqualTo(2));
            Assert.That(maps.Select(map => map.MapArt).Distinct().Count(), Is.EqualTo(2));
            Assert.That(maps.Select(map => map.BattleArt).Distinct().Count(), Is.EqualTo(2));
            MapDefinition selected = maps[0];
            CurrentMapScreen().OpenWorldSelection();
            yield return EnterWorld(maps[1].Id);
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(maps[1].Id));
            CurrentMapScreen().OpenWorldSelection();
            yield return EnterWorld(selected.Id);
            Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(selected.Id));
            yield return DestroyAppRoots();
            yield return LoadScene(MapPath);
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen, Is.True);
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(selected.Id));
            yield return EnterWorld(selected.Id);
            Assert.That(FindImage("Exploration Field Environment").sprite,
                Is.SameAs(SceneComponent<AdventureFieldView>().GetEnvironmentSprite(selected.Element)));
            Assert.That(AppRoot.Instance.Profile.CharacterName, Is.EqualTo("Aelia"));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("flampio"));
        }

        [UnityTest]
        public IEnumerator DirectBattleWithoutAnEncounterOffersPointerReturnToTheMap()
        {
            yield return LoadScene(BattlePath);
            Assert.That(CurrentBattleScreen().State, Is.Null);
            Assert.That(FindObject("Battle Result Overlay").activeInHierarchy, Is.True);
            Assert.That(FindText("BattleMessage").text, Does.Contain("No encounter"));
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);

            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(CurrentMapScreen().CurrentMap, Is.Not.Null);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
        }

        [UnityTest]
        public IEnumerator EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesGrass() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Grass);

        [UnityTest]
        public IEnumerator EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesWater() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Water);

        [UnityTest] public IEnumerator BattleStageGroundingFire() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Fire);
        [UnityTest] public IEnumerator BattleStageGroundingAir() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Air);
        [UnityTest] public IEnumerator BattleStageGroundingElectric() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Electric);
        [UnityTest] public IEnumerator BattleStageGroundingIce() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Ice);
        [UnityTest] public IEnumerator BattleStageGroundingLight() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Light);
        [UnityTest] public IEnumerator BattleStageGroundingDark() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Dark);
        [UnityTest] public IEnumerator BattleStageGroundingPoison() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Poison);
        [UnityTest] public IEnumerator BattleStageGroundingPsychic() => EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement.Psychic);

        private IEnumerator EveryBattleStageKeepsBothCompanionsGroundedAcrossDisplayShapesFor(MapElement element)
        {
            yield return OpenWildBattle(element);
            MapDefinition map = AppRoot.Instance.World.Encounter.Map;
            Image environment = FindImage("Battle Stage Environment");
            Image painting = FindImage("Battle Environment");
            Assert.That(environment.enabled,Is.False);Assert.That(painting.enabled,Is.True);
            RectTransform content = FindComponent<RectTransform>("Battle Arena");
            Image enemy = FindImage("Enemy Front Art");
            Image player = FindImage("Player Back Art");
            RectTransform enemyShadow = FindComponent<RectTransform>("Enemy Contact Shadow");
            RectTransform playerShadow = FindComponent<RectTransform>("Player Contact Shadow");
            Assert.That(environment.sprite, Is.SameAs(map.BattleArt));
            foreach (RectTransform rect in new[]
                     { environment.rectTransform, enemy.rectTransform, player.rectTransform, enemyShadow, playerShadow })
                Assert.That(rect.parent, Is.SameAs(content),
                    "The arena geometry, companions and contact shadows share the portrait composition.");
            Assert.That(enemyShadow.GetSiblingIndex(), Is.LessThan(enemy.transform.GetSiblingIndex()));
            Assert.That(playerShadow.GetSiblingIndex(), Is.LessThan(player.transform.GetSiblingIndex()));
            AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
            Vector2 enemyGround = GroundPointInStage(environment, enemy.rectTransform);
            Vector2 playerGround = GroundPointInStage(environment, player.rectTransform);
            Assert.That(enemyGround.y, Is.GreaterThan(playerGround.y),
                "The opponent must stand farther into the arena than the player's companion.");
            Assert.That(environment.rectTransform.rect.Contains(
                environment.rectTransform.InverseTransformPoint(enemy.transform.position)), Is.True);
            Assert.That(environment.rectTransform.rect.Contains(
                environment.rectTransform.InverseTransformPoint(player.transform.position)), Is.True);

            float idleDeadline = Time.realtimeSinceStartup + 0.65f;
            while (Time.realtimeSinceStartup < idleDeadline)
            {
                yield return null;
                AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
                AssertGroundPoint(environment, enemy.rectTransform, enemyGround);
                AssertGroundPoint(environment, player.rectTransform, playerGround);
            }

            Canvas canvas = environment.GetComponentInParent<Canvas>();
            Camera camera = canvas.worldCamera;
            Assert.That(camera, Is.Not.Null, "The authored battle must use its portrait camera.");
            RenderTexture previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            var targets = new List<RenderTexture>();
            try
            {
                foreach (Vector2Int size in new[]
                         { new Vector2Int(360, 640), new Vector2Int(360, 800),
                             new Vector2Int(768, 1024), new Vector2Int(960, 540) })
                {
                    var target = new RenderTexture(size.x, size.y, 24);
                    targets.Add(target);
                    target.Create();
                    camera.targetTexture = target;
                    camera.aspect = (float)size.x / size.y;
                    yield return null;
                    canvas.GetComponent<PortraitFrame>().ApplyLayout();
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
                    AssertGroundPoint(environment, enemy.rectTransform, enemyGround);
                    AssertGroundPoint(environment, player.rectTransform, playerGround);
                    AssertArenaMeshCoverage(CaptureRenderedGraphic(painting), painting);
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                canvas.GetComponent<PortraitFrame>().ApplyLayout();
                Canvas.ForceUpdateCanvases();
                foreach (RenderTexture target in targets)
                {
                    target.Release();
                    Object.Destroy(target);
                }
            }
        }

        [UnityTest]
        public IEnumerator BattleStrikesMoveContactShadowsAndDisablingRestoresTheGroundedPose()
        {
            yield return OpenWildBattle(MapElement.Grass);
            BattleScreen screen = CurrentBattleScreen();
            BattleState state = screen.State;
            Image enemy = FindImage("Enemy Front Art");
            Image player = FindImage("Player Back Art");
            RectTransform enemyShadow = FindComponent<RectTransform>("Enemy Contact Shadow");
            RectTransform playerShadow = FindComponent<RectTransform>("Player Contact Shadow");
            Vector2 enemyOrigin = enemy.rectTransform.anchoredPosition;
            Vector2 playerOrigin = player.rectTransform.anchoredPosition;
            int initialEnemyHp = state.EnemyHp;
            bool sawPlayerStrike = false;
            bool sawEnemyStrike = false;

            yield return Click(FindButton("BattleMoveButton1"));
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!FindButton("BattleMoveButton1", false).interactable &&
                   Time.realtimeSinceStartup < deadline)
            {
                AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
                sawPlayerStrike |= Vector2.Distance(player.rectTransform.anchoredPosition, playerOrigin) > 1f;
                sawEnemyStrike |= Vector2.Distance(enemy.rectTransform.anchoredPosition, enemyOrigin) > 1f;
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(state.LastPlayerDamage, Is.GreaterThan(0), "The pointer action must execute the live strike even when the enemy heals on its response.");
            Assert.That(state.EnemyHpAfterPlayerAction, Is.LessThan(initialEnemyHp));
            Assert.That(state.IsOver, Is.False, "The fixture encounter must permit an interrupted second action.");
            Assert.That(sawPlayerStrike, Is.True, "The player's contact point must move during its strike.");
            Assert.That(sawEnemyStrike, Is.True, "The opponent's contact point must move during retaliation.");
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin);

            yield return Click(FindButton("BattleMoveButton1"));
            yield return WaitFor(() => Vector2.Distance(player.rectTransform.anchoredPosition, playerOrigin) > 1f,
                "The second strike must be in motion before the battle view is disabled.");
            AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
            screen.enabled = false;
            yield return null;
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin, true);
            yield return null;
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin, true);
            screen.enabled = true;
            yield return null;
            Assert.That(FindButton("BattleMoveButton1", false).interactable, Is.True,
                "Reenabling the battle must release the cancelled animation and restore the action controls.");
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin);
        }

        [UnityTest]
        public IEnumerator BattleAtmosphereMovesNativeMeshesAndKeepsThePaintedFootingStillGrass() => BattleAtmosphereMovesNativeMeshesAndKeepsThePaintedFootingStillFor(MapElement.Grass);

        [UnityTest]
        public IEnumerator BattleAtmosphereMovesNativeMeshesAndKeepsThePaintedFootingStillWater() => BattleAtmosphereMovesNativeMeshesAndKeepsThePaintedFootingStillFor(MapElement.Water);

        private IEnumerator BattleAtmosphereMovesNativeMeshesAndKeepsThePaintedFootingStillFor(MapElement element)
        {
            yield return OpenWildBattle(element);
            BattleEnvironmentMotion motion = SceneComponent<BattleEnvironmentMotion>();
            Image environment = FindImage("Battle Environment");
            BattleBackdropMesh backdrop = environment.GetComponent<BattleBackdropMesh>();
            Image enemy = FindImage("Enemy Front Art");
            Image player = FindImage("Player Back Art");
            RectTransform enemyShadow = FindComponent<RectTransform>("Enemy Contact Shadow");
            RectTransform playerShadow = FindComponent<RectTransform>("Player Contact Shadow");
            BattleAtmosphereGraphic[] layers = SceneAtmosphereLayers();
            Assert.That(backdrop, Is.Not.Null, "The authored arena must render through its native depth mesh.");
            Assert.That(motion.Element, Is.EqualTo(element));
            Assert.That(layers, Has.Length.EqualTo(2));
            Assert.That(layers.Select(layer => layer.Foreground), Is.EquivalentTo(new[] { false, true }));
            foreach (BattleAtmosphereGraphic layer in layers)
            {
                Assert.That(layer.Element, Is.EqualTo(element));
                Assert.That(layer.raycastTarget, Is.False);
                Assert.That(layer.transform.parent, Is.SameAs(player.transform.parent));
                if (layer.Foreground)
                    Assert.That(layer.transform.GetSiblingIndex(), Is.GreaterThan(player.transform.GetSiblingIndex()));
                else
                    Assert.That(layer.transform.GetSiblingIndex(), Is.LessThan(enemy.transform.GetSiblingIndex()));
                Assert.That(layer.canvasRenderer.absoluteDepth,
                    Is.LessThan(FindButton("BattleMoveButton0").GetComponent<Image>().canvasRenderer.absoluteDepth),
                    "Ambient geometry must stay beneath the battle controls.");
            }
            Assert.That(environment.raycastTarget, Is.False);
            Vector2 enemyOrigin = enemy.rectTransform.anchoredPosition;
            Vector2 playerOrigin = player.rectTransform.anchoredPosition;
            Vector2 enemyPoint = environment.rectTransform.InverseTransformPoint(enemy.transform.position);
            Vector2 playerPoint = environment.rectTransform.InverseTransformPoint(player.transform.position);

            yield return WaitFor(() => motion.IsAnimating && motion.Phase > 0.05f,
                "A live encounter should start its own ambient clock.");
            RenderedGraphicSnapshot liveBefore = CaptureRenderedGraphic(environment);
            float phaseBefore = motion.Phase;
            yield return WaitFor(() => motion.Phase > phaseBefore + 0.16f,
                "The live ambient clock must advance without a preview call.");
            RenderedGraphicSnapshot liveAfter = CaptureRenderedGraphic(environment);
            Assert.That(MaximumUvChange(liveBefore, liveAfter), Is.GreaterThan(0.00001f),
                "Live animation must change the mesh used by CanvasRenderer, rather than only a reported phase.");
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin);

            // Stop the automatic clock so two authored samples compare exactly the same rendered surface.
            motion.enabled = false;
            RenderedGraphicSnapshot still = CaptureRenderedGraphic(environment);
            AssertArenaMeshCoverage(still, environment);
            Vector2 stillEnemyUv = RenderedUvAt(still, enemyPoint);
            Vector2 stillPlayerUv = RenderedUvAt(still, playerPoint);
            motion.PreviewAt(1.25f);
            RenderedGraphicSnapshot early = CaptureRenderedGraphic(environment);
            RenderedGraphicSnapshot[] earlyLayers = layers.Select(CaptureRenderedGraphic).ToArray();
            motion.PreviewAt(8.5f);
            RenderedGraphicSnapshot late = CaptureRenderedGraphic(environment);
            RenderedGraphicSnapshot[] lateLayers = layers.Select(CaptureRenderedGraphic).ToArray();
            Assert.That(MaximumUvChange(early, late), Is.GreaterThan(0.0001f),
                "Two ambient times should create visible parallax in the rendered background UVs.");
            CollectionAssert.AreEqual(still.Vertices, late.Vertices,
                "Parallax must retain the arena's covered geometry.");
            foreach (RenderedGraphicSnapshot sampled in new[] { early, late })
            {
                AssertArenaMeshCoverage(sampled, environment);
                Assert.That(Vector2.Distance(RenderedUvAt(sampled, enemyPoint), stillEnemyUv), Is.LessThan(0.000001f),
                    "Interpolated native UVs under the distant fighter must stay pinned to the painted ground.");
                Assert.That(Vector2.Distance(RenderedUvAt(sampled, playerPoint), stillPlayerUv), Is.LessThan(0.000001f),
                    "Interpolated native UVs under the player's feet must stay pinned to the painted ground.");
            }
            for (int index = 0; index < layers.Length; index++)
            {
                AssertVisibleElementAtmosphere(earlyLayers[index], element);
                AssertVisibleElementAtmosphere(lateLayers[index], element);
                Assert.That(GeometryChanged(earlyLayers[index], lateLayers[index]), Is.True,
                    "Each depth layer must move visible native geometry over time.");
            }
            AssertBattleOrigins(enemy, player, enemyShadow, playerShadow, enemyOrigin, playerOrigin);
        }

        [UnityTest]
        public IEnumerator BattleAtmosphereResetsAcrossDisabledFinishedAndMissingEncountersAndKeepsPointerActionsWorking()
        {
            yield return OpenWildBattle(MapElement.Grass);
            BattleScreen screen = CurrentBattleScreen();
            BattleState state = screen.State;
            BattleEnvironmentMotion motion = SceneComponent<BattleEnvironmentMotion>();
            Image environment = FindImage("Battle Environment");
            BattleAtmosphereGraphic[] layers = SceneAtmosphereLayers();
            yield return WaitFor(() => motion.IsAnimating && motion.Phase > 0.08f,
                "The encounter must animate before testing its lifecycle.");

            screen.enabled = false;
            yield return null;
            AssertAtmosphereStopped(motion, layers);
            RenderedGraphicSnapshot disabled = CaptureRenderedGraphic(environment);
            yield return new WaitForSecondsRealtime(0.12f);
            AssertAtmosphereStopped(motion, layers);
            Assert.That(MaximumUvChange(disabled, CaptureRenderedGraphic(environment)), Is.EqualTo(0f));
            screen.enabled = true;
            yield return WaitFor(() => motion.IsAnimating && motion.Phase > 0.05f,
                "Reenabling the battle owner must restart the atmosphere.");

            motion.enabled = false;
            AssertAtmosphereStopped(motion, layers);
            motion.enabled = true;
            Assert.That(motion.Phase, Is.EqualTo(0f), "Enabling the ambient component must begin from its rest sample.");
            yield return WaitFor(() => motion.IsAnimating && motion.Phase > 0.05f,
                "Reenabling the ambient component must resume a live encounter.");
            int enemyHp = state.EnemyHp;
            yield return Click(FindButton("BattleMoveButton0"));
            yield return WaitForBattleAction();
            Assert.That(state.LastPlayerDamage, Is.GreaterThan(0),
                "The pointer must resolve a strike even when an enemy passive restores HP on its response.");
            Assert.That(state.EnemyHpAfterPlayerAction, Is.LessThan(enemyHp));
            Assert.That(state.IsOver, Is.False, "The fixture should allow retreat after the pointer attack.");
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            AssertAtmosphereStopped(motion, layers);
            RenderedGraphicSnapshot finished = CaptureRenderedGraphic(environment);
            yield return new WaitForSecondsRealtime(0.12f);
            AssertAtmosphereStopped(motion, layers);
            Assert.That(MaximumUvChange(finished, CaptureRenderedGraphic(environment)), Is.EqualTo(0f));

            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(SceneAtmosphereLayers(), Is.Empty, "Battle effects must not appear in the world map.");
            Assert.That(Resources.FindObjectsOfTypeAll<BattleEnvironmentMotion>().Count(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene()), Is.EqualTo(0));
            yield return LoadScene(BattlePath);
            Assert.That(CurrentBattleScreen().State, Is.Null);
            motion = SceneComponent<BattleEnvironmentMotion>();
            layers = SceneAtmosphereLayers();
            environment = FindImage("Battle Environment");
            AssertAtmosphereStopped(motion, layers);
            RenderedGraphicSnapshot missing = CaptureRenderedGraphic(environment);
            yield return new WaitForSecondsRealtime(0.12f);
            AssertAtmosphereStopped(motion, layers);
            Assert.That(MaximumUvChange(missing, CaptureRenderedGraphic(environment)), Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator LockedAndNonAdjacentStopsRejectTapsWithoutMovingOrOpeningAnEvent()
        {
            yield return OpenMap();
            WorldSession session = AppRoot.Instance.World;
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition entry = session.GetCurrentNode(map);
            MapNodeDefinition locked = map.Nodes.First(node => node != null &&
                !session.IsUnlocked(map, node) && entry.NeighborNodeIds.Contains(node.Id));
            string savedPosition = session.Progress.GetCurrentNodeId(map.Id);
            string original = File.ReadAllText(WorldPath);

            yield return RevealNode(locked);
            Assert.That(NodeButton(locked).interactable, Is.False);
            NodeButton(locked).onClick.Invoke();
            CurrentMapScreen().VisitNode(locked.Id);
            yield return null;

            Assert.That(CurrentMapScreen().IsTravelling, Is.False);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            Assert.That(CurrentMapScreen().PendingNode, Is.Null);
            Assert.That(FindText("Field Status").text, Is.Not.Empty);
            Assert.That(FindText("Field Status").text, Does.Contain(entry.Title));
            Assert.That(session.Progress.HasCompleted(map.Id, locked.Id), Is.False);
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(savedPosition));
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(original)));

            MapNodeDefinition distant = map.Nodes.First(node => node != null && node.Id != entry.Id &&
                !entry.NeighborNodeIds.Contains(node.Id));
            CompleteRequirements(map, distant, new HashSet<string>());
            yield return ReloadExploration();
            Assert.That(session.IsUnlocked(map, distant), Is.True);
            original = File.ReadAllText(WorldPath);
            Assert.That(SceneComponent<AdventureFieldView>().GetStopButton(distant.Id), Is.Null,
                "A distant location has no tappable marker in the current junction.");
            CurrentMapScreen().VisitNode(distant.Id);
            yield return null;

            Assert.That(CurrentMapScreen().IsTravelling, Is.False);
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            Assert.That(session.Encounter, Is.Null);
            Assert.That(FindText("Field Status").text, Is.Not.Empty);
            Assert.That(session.GetCurrentNode(map).Id, Is.EqualTo(entry.Id));
            Assert.That(session.Progress.HasCompleted(map.Id, distant.Id), Is.False);
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(original)));
        }

        [UnityTest]
        public IEnumerator AdjacentPointerTravelAnimatesBeforeSavingArrivalAndOpeningDialogue()
        {
            yield return OpenMap();
            AppRoot root = AppRoot.Instance;
            WorldMapScreen screen = CurrentMapScreen();
            MapDefinition map = screen.CurrentMap;
            MapNodeDefinition entry = root.World.GetCurrentNode(map);
            MapNodeDefinition guide = map.Nodes.First(node => node != null && node.Trigger == NodeTrigger.Npc &&
                entry.NeighborNodeIds.Contains(node.Id) && node.NeighborNodeIds.Contains(entry.Id));
            yield return ClickNodeAndWait(entry);
            Assert.That(root.World.IsUnlocked(map, guide), Is.True);
            Vector2 startPosition = SceneComponent<AdventureFieldView>().HeroMapPosition;
            string savedBeforeTravel = File.ReadAllText(WorldPath);
            yield return RevealNode(guide);
            RectTransform target = (RectTransform)NodeButton(guide).transform;
            ScrollRect routeScroll = FindComponent<ScrollRect>("Exploration Field Viewport");
            Vector2 targetPosition = routeScroll.content.InverseTransformPoint(target.TransformPoint(target.rect.center));
            yield return Click(NodeButton(guide));
            yield return WaitFor(() => screen.IsTravelling, "Tapping an adjacent node should start visible travel.");
            yield return WaitFor(() => (SceneComponent<AdventureFieldView>().HeroMapPosition - startPosition).sqrMagnitude > 0.0001f,
                "The companion should move through an intermediate route position.");

            Assert.That(screen.IsTravelling, Is.True);
            Assert.That(root.World.IsTravelling, Is.True);
            Assert.That(root.World.TravelTarget, Is.SameAs(guide));
            Assert.That(Vector2.Distance(SceneComponent<AdventureFieldView>().HeroMapPosition, targetPosition), Is.GreaterThan(0.01f),
                "A travelling frame must precede the final arrival position.");
            Assert.That(screen.IsModalOpen, Is.False, "Dialogue must wait until the companion arrives.");
            Assert.That(root.World.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeTravel));
            Assert.That(FindButton("FieldJournalButton", false).interactable, Is.False);
            yield return Click(FindButton("FieldJournalButton", false), false);
            Assert.That(screen.CurrentMap, Is.SameAs(map));
            Assert.That(root.World.TravelTarget, Is.SameAs(guide));

            yield return WaitForTravel();
            Assert.That(screen.IsModalOpen, Is.True);
            Assert.That(screen.PendingNode, Is.SameAs(guide));
            Assert.That(root.World.GetCurrentNode(map), Is.SameAs(guide));
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(map.Id), Is.EqualTo(guide.Id));
            Assert.That(root.World.Progress.HasCompleted(map.Id, guide.Id), Is.False);
            Vector2 arrivedPosition = SceneComponent<AdventureFieldView>().HeroMapPosition;
            Assert.That((arrivedPosition - startPosition).sqrMagnitude, Is.GreaterThan(0.0001f));
            yield return FinishStorySection();
            yield return WaitFor(() => !screen.IsModalOpen, "Dialogue confirmation should release the map.");

            yield return DestroyAppRoots();
            yield return ReloadExploration();
            Assert.That(AppRoot.Instance.World.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(guide.Id));
            Assert.That(AppRoot.Instance.World.Progress.HasCompleted(map.Id, guide.Id), Is.True);
            Assert.That(Vector2.Distance(SceneComponent<AdventureFieldView>().HeroMapPosition, arrivedPosition), Is.LessThan(0.05f));
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator NativeWheelAndDragCannotMoveTheGameControlledExplorationCameraOrSavedPlayer()
        {
            yield return OpenMap();
            WorldMapScreen screen = CurrentMapScreen();
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            MapDefinition map = screen.CurrentMap;
            WorldSession session = AppRoot.Instance.World;
            ScrollRect scroll = field.Scroll;
            yield return RevealFieldNode(session.GetCurrentNode(map));
            string savedNode = session.Progress.GetCurrentNodeId(map.Id);
            Vector2 playerPosition = field.HeroMapPosition;
            // Isolate camera-only writes from the existing visible-wild discovery feature.
            Assert.That(session.RecordVisibleMonsters(map,map.EncounterPool.Select(m=>m.Id)),Is.True);
            string original = File.ReadAllText(WorldPath);
            // Manual-input assertions start after game-controlled focus has reached its target.
            field.ApplyLayout();field.FocusNode(session.GetCurrentNode(map).Id, true);yield return null;
            Vector2 initialScroll = scroll.content.anchoredPosition;
            Assert.That(scroll.movementType, Is.EqualTo(ScrollRect.MovementType.Clamped));
            Assert.That(FindImage("Exploration Field Environment").transform.parent, Is.SameAs(scroll.content));
            Assert.That(FindComponent<RectTransform>("Field Player").parent, Is.SameAs(scroll.content));
            Assert.That(NodeButton(session.GetCurrentNode(map)).transform.IsChildOf(scroll.content), Is.True);
            AssertNoDottedRoutes(scroll.content);
            yield return ScrollAt(scroll, 120f);
            if ((scroll.content.anchoredPosition - initialScroll).sqrMagnitude < 0.01f)
                yield return ScrollAt(scroll, -120f);
            Assert.That((scroll.content.anchoredPosition - initialScroll).sqrMagnitude, Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(field.HeroMapPosition, playerPosition), Is.LessThan(0.001f));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(savedNode));
            Assert.That(screen.IsTravelling || screen.IsModalOpen, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(original));
            foreach (float amount in new[] { 100000f, -100000f })
            {
                yield return ScrollAt(scroll, amount);
                Assert.That(Vector2.Distance(scroll.content.anchoredPosition, initialScroll), Is.LessThan(.01f));
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, FindImage("Exploration Painted Coverage").rectTransform);
                Bounds quest=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,FindComponent<RectTransform>("FieldJournalButton"));
                Bounds dock=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,field.GetComponentInChildren<CelestialNavigation>().transform);
                Assert.That(quest.min.y,Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin-1f));
                Assert.That(quest.max.y,Is.LessThanOrEqualTo(scroll.viewport.rect.yMax+1f),"The authored Journal icon stays inside the upper field corner.");
                Assert.That(dock.max.y,Is.LessThanOrEqualTo(scroll.viewport.rect.yMin+1f),"Navigation clears the field viewport.");
                Assert.That(bounds.min.x,Is.LessThanOrEqualTo(scroll.viewport.rect.xMin+1f));
                Assert.That(bounds.max.x,Is.GreaterThanOrEqualTo(scroll.viewport.rect.xMax-1f));
                Assert.That(bounds.min.y,Is.LessThanOrEqualTo(scroll.viewport.rect.yMin+1f));
                Assert.That(bounds.max.y,Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMax-1f));
            }
            Vector2 beforeDrag = scroll.content.anchoredPosition;
            yield return DragMap(scroll, scroll.verticalNormalizedPosition > 0.5f ? 0.3f : -0.3f);
            Assert.That((scroll.content.anchoredPosition - beforeDrag).sqrMagnitude, Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(field.HeroMapPosition, playerPosition), Is.LessThan(0.001f));
            Assert.That(session.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(savedNode));
            Assert.That(screen.IsTravelling || screen.IsModalOpen, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(original));
        }

        [UnityTest]
        public IEnumerator EveryWorldRejectsManualBrowsingAndTravelsOnItsTerrainPathGrass() => EveryWorldRejectsManualBrowsingAndTravelsOnItsTerrainPathFor(MapElement.Grass);

        [UnityTest]
        public IEnumerator EveryWorldRejectsManualBrowsingAndTravelsOnItsTerrainPathWater() => EveryWorldRejectsManualBrowsingAndTravelsOnItsTerrainPathFor(MapElement.Water);

        private IEnumerator EveryWorldRejectsManualBrowsingAndTravelsOnItsTerrainPathFor(MapElement element)
        {
            yield return OpenMap(legacyRoute: element != MapElement.Grass);
            yield return EnterElementWorld(element);
            WorldMapScreen screen = CurrentMapScreen();
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            MapDefinition map = screen.CurrentMap;
            WorldSession session = AppRoot.Instance.World;
            Assert.That(map.Element, Is.EqualTo(element));
            ScrollRect scroll = field.Scroll;
            Canvas.ForceUpdateCanvases();
            Assert.That(scroll.vertical, Is.False);
            Assert.That(scroll.horizontal, Is.False);
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(FindImage("Exploration Field Environment").sprite, Is.SameAs(field.GetEnvironmentSprite(element)));
            Assert.That(FindComponent<RectTransform>("Field Player").parent, Is.SameAs(scroll.content));
            AssertFieldJunctionBindings(field, map);
            var positions = new List<Vector2>();
            foreach (MapNodeDefinition node in map.Nodes)
            {
                Vector2 position = field.GetNodePosition(node.Id);
                positions.Add(position);
                Assert.That(Vector2.Distance(position, Vector2.Scale(node.FieldPosition, scroll.content.rect.size)), Is.LessThan(0.1f));
            }
            Assert.That(positions, Has.Count.EqualTo(map.Nodes.Length));
            Assert.That(positions.Max(position => position.y) - positions.Min(position => position.y),
                Is.GreaterThan(scroll.content.rect.height * 0.6f),
                "The complete route must span the native field rather than a moving group of nearby stops.");
            MapNodeDefinition entry = session.GetCurrentNode(map);
            yield return RevealFieldNode(entry);
            // Reveal can leave a readable current stop in place while the camera is still easing.
            field.ApplyLayout();field.FocusNode(entry.Id, true);yield return null;
            Vector2 playerBeforeScroll = field.HeroMapPosition;
            Vector2 viewportBeforeScroll = scroll.content.anchoredPosition;
            string savedBeforeScroll = File.ReadAllText(WorldPath);
            yield return ScrollAt(scroll, 120f);
            if ((scroll.content.anchoredPosition - viewportBeforeScroll).sqrMagnitude < 0.01f)
                yield return ScrollAt(scroll, -120f);
            Assert.That((scroll.content.anchoredPosition - viewportBeforeScroll).sqrMagnitude, Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(field.HeroMapPosition, playerBeforeScroll), Is.LessThan(0.001f));
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(savedBeforeScroll)));
            MapNodeDefinition guide = map.Nodes.Single(node => node.Id == "keeper");
            yield return RevealNode(guide);
            Assert.That(NodeButton(guide).interactable, Is.False);
            NodeButton(guide).onClick.Invoke();
            screen.VisitNode(guide.Id);
            yield return null;
            Assert.That(screen.IsTravelling || screen.IsModalOpen, Is.False);
            Assert.That(FindText("Field Status").text, Does.Contain(entry.Title));
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(savedBeforeScroll)));
            yield return ClickNodeAndWait(entry);
            Assert.That(session.Progress.HasCompleted(map.Id, entry.Id), Is.True,
                "The current-node action must commit before its neighbor unlocks. " + session.LastError);
            Assert.That(session.IsUnlocked(map, guide), Is.True,
                "The completed current-node action must unlock the keeper. " + session.LastError);
            yield return RevealNode(guide);
            Vector2 start = field.HeroMapPosition, finish = field.GetNodePosition(guide.Id);
            Vector2[] terrainRoute = TerrainRouteSamples(map, entry, guide, scroll.content);
            string savedBeforeTravel = File.ReadAllText(WorldPath);
            yield return Click(NodeButton(guide));
            yield return WaitFor(() => screen.IsTravelling, "Selecting an unlocked field stop must animate travel.");
            int intermediateFrames = 0;
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (screen.IsTravelling && Time.realtimeSinceStartup < deadline)
            {
                Vector2 position = field.HeroMapPosition;
                if (Vector2.Distance(position, start) > 40f && Vector2.Distance(position, finish) > 40f)
                {
                    intermediateFrames++;
                    Assert.That(terrainRoute.Min(point => Vector2.Distance(point, position)), Is.LessThan(45f));
                }
                Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
                Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeTravel));
                Assert.That(screen.IsModalOpen, Is.False);
                yield return null;
            }
            yield return WaitForTravel();
            Assert.That(intermediateFrames, Is.GreaterThan(1));
            Assert.That(Vector2.Distance(field.HeroMapPosition, finish), Is.LessThan(0.05f));
            Assert.That(screen.IsModalOpen, Is.True);
            Assert.That(screen.PendingNode, Is.SameAs(guide));
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(map.Id), Is.EqualTo(guide.Id));
            yield return FinishStorySection();
            Assert.That(session.Progress.HasCompleted(map.Id, guide.Id), Is.True);
        }

        [UnityTest]
        public IEnumerator ExploreTabScrollsWithoutSavingAndTravelsOnTheFieldTrailBeforeCompletingDialogue()
        {
            yield return OpenMap();
            yield return OpenJourneyWorldSelection();
            WorldMapScreen screen = CurrentMapScreen();
            WorldSession session = AppRoot.Instance.World;
            MapDefinition map = screen.CurrentMap;
            MapNodeDefinition entry = session.GetCurrentNode(map);
            MapNodeDefinition guide = map.Nodes.First(node => node != null && node.Trigger == NodeTrigger.Npc &&
                node.IsStory && entry.NeighborNodeIds.Contains(node.Id) && node.NeighborNodeIds.Contains(entry.Id));
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            Assert.That(field.IsOpen, Is.False, "The authored map must begin in its world overview.");
            Assert.That(session.RecordVisibleMonsters(map,map.EncounterPool.Select(m=>m.Id)),Is.True);
            string savedBeforeBrowse = File.ReadAllText(WorldPath);

            yield return Click(FindButton("WorldSelectionExploreButton"));
            yield return WaitFor(() => screen.IsFieldOpen && !screen.IsSelectingWorld, "Selecting the current world must reopen its field.");
            Assert.That(screen.IsFieldOpen && field.IsOpen, Is.True,
                "The Explore tab must open the native exploration view.");
            Assert.That(screen.IsModalOpen || screen.IsTravelling, Is.False,
                "Opening exploration must not visit the current location automatically.");
            Assert.That(session.Progress.HasCompleted(map.Id, entry.Id), Is.False);
            ScrollRect scroll = FindComponent<ScrollRect>("Exploration Field Viewport");
            RectTransform hero = FindComponent<RectTransform>("Field Player");
            Vector2 heroBeforeBrowse = hero.anchoredPosition;
            Vector2 scrollBeforeBrowse = scroll.content.anchoredPosition;
            yield return ScrollAt(scroll, 120f);
            if ((scroll.content.anchoredPosition - scrollBeforeBrowse).sqrMagnitude < 0.01f)
                yield return ScrollAt(scroll, -120f);
            Assert.That((scroll.content.anchoredPosition - scrollBeforeBrowse).sqrMagnitude, Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(hero.anchoredPosition, heroBeforeBrowse), Is.LessThan(0.001f));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeBrowse));

            yield return RevealFieldNode(guide);
            Assert.That(FieldNodeButton(guide).interactable, Is.False);
            FieldNodeButton(guide).onClick.Invoke();
            screen.VisitNode(guide.Id);
            yield return null;
            Assert.That(screen.IsTravelling || screen.IsModalOpen, Is.False);
            Assert.That(FindText("Field Status").text, Does.Contain(entry.Title),
                "The visible field must explain a locked location through the shared controller.");
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeBrowse));

            yield return RevealFieldNode(entry);
            yield return Click(FieldNodeButton(entry));
            yield return WaitFor(() => session.Progress.HasCompleted(map.Id, entry.Id),
                "The current field stop must dispatch and save its rest event.");
            Assert.That(session.IsUnlocked(map, guide), Is.True);
            Assert.That(new WorldSession(WorldPath).Progress.HasCompleted(map.Id, entry.Id), Is.True);
            yield return RevealFieldNode(guide);
            Vector2 start = hero.anchoredPosition;
            RectTransform destination = (RectTransform)FieldNodeButton(guide).transform;
            Vector2 finish = scroll.content.InverseTransformPoint(destination.TransformPoint(destination.rect.center));
            Vector2[] terrainTrail = TerrainRouteSamples(map, entry, guide, scroll.content);
            string savedBeforeTravel = File.ReadAllText(WorldPath);
            yield return Click(FieldNodeButton(guide));
            yield return WaitFor(() => screen.IsTravelling, "The connected field stop must begin real map travel.");
            Assert.That(FindButton("FieldJournalButton", false).interactable, Is.False);
            int intermediateFrames = 0;
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (screen.IsTravelling && Time.realtimeSinceStartup < deadline)
            {
                Vector2 position = hero.anchoredPosition;
                if (Vector2.Distance(position, start) > 40f && Vector2.Distance(position, finish) > 40f)
                {
                    intermediateFrames++;
                    Assert.That(terrainTrail.Min(point => Vector2.Distance(point, position)), Is.LessThan(45f),
                        "The field avatar must retain the authored terrain path after removing its dotted overlay.");
                }
                Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
                Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeTravel),
                    "Travel must not save an arrival or trigger dialogue during an intermediate frame.");
                Assert.That(screen.IsModalOpen, Is.False);
                yield return null;
            }
            yield return WaitForTravel();
            Assert.That(intermediateFrames, Is.GreaterThan(1));
            Assert.That(screen.IsFieldOpen && screen.IsModalOpen, Is.True);
            Assert.That(screen.PendingNode, Is.SameAs(guide));
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(map.Id), Is.EqualTo(guide.Id));
            Assert.That(session.Progress.HasCompleted(map.Id, guide.Id), Is.False);

            yield return FinishStorySection();
            yield return WaitFor(() => !screen.IsModalOpen, "Confirming the keeper must close dialogue over the field.");
            WorldProgress saved = new WorldSession(WorldPath).Progress;
            Assert.That(saved.HasCompleted(map.Id, guide.Id), Is.True);
            if (!string.IsNullOrEmpty(guide.GrantedStoryFlag))
                Assert.That(saved.HasStoryFlag(guide.GrantedStoryFlag), Is.True);
            Assert.That(screen.IsFieldOpen, Is.True);
            AssertFieldOwnsFocus(field);
            yield return OpenJourneyWorldSelection();
            Assert.That(screen.IsFieldOpen, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindButton("WorldNode_" + map.Id).gameObject),
                "Returning must focus the current world in the selector.");

            string savedBeforeReopen = File.ReadAllText(WorldPath);
            yield return Click(FindButton("WorldSelectionExploreButton"));
            yield return WaitFor(() => screen.IsFieldOpen && !screen.IsSelectingWorld, "Selecting the current world must reopen its field.");
            Assert.That(screen.IsFieldOpen, Is.True);
            Assert.That(screen.IsModalOpen || screen.IsTravelling, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeReopen),
                "Reopening the field must not replay or save its current event.");
            yield return OpenJourneyWorldSelection();
        }

        [UnityTest]
        public IEnumerator DisabledMapControllerBlocksFieldVisitsUntilItIsReenabled()
        {
            yield return OpenMap();
            WorldMapScreen screen = CurrentMapScreen();
            WorldSession session = AppRoot.Instance.World;
            MapDefinition map = screen.CurrentMap;
            MapNodeDefinition entry = session.GetCurrentNode(map);
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            string savedBeforeDisable = File.ReadAllText(WorldPath);
            screen.enabled = false;
            yield return null;
            Assert.That(field.IsOpen, Is.True);
            Assert.That(FieldNodeButton(entry).interactable, Is.False,
                "An exploration view must suspend its actions when its map controller is disabled.");
            Assert.That(FindButton("FieldJournalButton", false).interactable, Is.False);
            yield return RevealFieldNode(entry);
            yield return Click(FieldNodeButton(entry), false);
            Assert.That(session.Progress.HasCompleted(map.Id, entry.Id), Is.False);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(entry));
            Assert.That(screen.IsModalOpen || screen.IsTravelling, Is.False);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedBeforeDisable));

            screen.enabled = true;
            yield return null;
            Assert.That(FieldNodeButton(entry).interactable, Is.True);
            AssertFieldOwnsFocus(field);
            yield return Click(FieldNodeButton(entry));
            yield return WaitFor(() => session.Progress.HasCompleted(map.Id, entry.Id),
                "Reenabling the controller must restore the field's existing pointer actions.");
            Assert.That(new WorldSession(WorldPath).Progress.HasCompleted(map.Id, entry.Id), Is.True);
            yield return OpenJourneyWorldSelection();
        }

        [UnityTest]
        public IEnumerator EveryExplorationBiomeKeepsTerrainStopsAndAvatarInOneUndistortedGuidedFieldGrass() => EveryExplorationBiomeKeepsTerrainStopsAndAvatarInOneUndistortedGuidedFieldFor(MapElement.Grass);

        [UnityTest]
        public IEnumerator EveryExplorationBiomeKeepsTerrainStopsAndAvatarInOneUndistortedGuidedFieldWater() => EveryExplorationBiomeKeepsTerrainStopsAndAvatarInOneUndistortedGuidedFieldFor(MapElement.Water);

        private IEnumerator EveryExplorationBiomeKeepsTerrainStopsAndAvatarInOneUndistortedGuidedFieldFor(MapElement element)
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return OpenMap(legacyRoute: element != MapElement.Grass);
            yield return EnterElementWorld(element);
            WorldMapScreen screen = CurrentMapScreen();
            MapDefinition map = screen.CurrentMap;
            Assert.That(map.Element, Is.EqualTo(element));
            MapNodeDefinition entry = AppRoot.Instance.World.GetCurrentNode(map);
            string savedBeforeOpen = File.ReadAllText(WorldPath);
            string[] seenBefore = AppRoot.Instance.World.Progress.SeenMonsterIds.ToArray();
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            ScrollRect scroll = FindComponent<ScrollRect>("Exploration Field Viewport");
            Image environment = FindImage("Exploration Field Environment");
            RectTransform hero = FindComponent<RectTransform>("Field Player");
            Canvas.ForceUpdateCanvases();
            Assert.That(environment.sprite, Is.Not.Null);
            Assert.That(environment.sprite.name, Is.EqualTo(map.Id + "-exploration"));
            Assert.That(FindComponent<RectTransform>("Field Compass Rim").gameObject.activeSelf, Is.False,
                "Exploration no longer shows the minimap.");
            Button retiredBack = FindComponent<Button>("FieldReturnToMapButton");
            Assert.That(retiredBack.gameObject.activeSelf, Is.False,
                "Exploration uses the shared dock instead of a back button.");
            foreach (Button button in field.GetComponentsInChildren<Button>())
            {
                Navigation navigation = button.navigation;
                Assert.That(new[] { navigation.selectOnUp, navigation.selectOnDown,
                    navigation.selectOnLeft, navigation.selectOnRight }, Has.No.Member(retiredBack),
                    button.name + " must not direct focus to the retired back button.");
            }
            float sourceAspect = environment.sprite.rect.width / environment.sprite.rect.height;
            Assert.That(environment.rectTransform.rect.width / environment.rectTransform.rect.height,
                Is.EqualTo(sourceAspect).Within(0.0001f), "The field art must keep its original aspect ratio.");
            Assert.That(environment.rectTransform.rect.width, Is.EqualTo(scroll.content.rect.width).Within(0.01f));
            Assert.That(environment.rectTransform.rect.height, Is.EqualTo(scroll.content.rect.height).Within(0.01f));
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(scroll.horizontal, Is.False);
            Assert.That(scroll.vertical, Is.False);
            Assert.That(scroll.movementType, Is.EqualTo(ScrollRect.MovementType.Clamped));
            Assert.That(environment.transform.parent, Is.SameAs(scroll.content));
            Assert.That(hero.parent, Is.SameAs(scroll.content));
            Assert.That(field.GetComponentInChildren<ExplorationAvatarView>().Portrait.sprite, Is.Not.Null);
            var buttons = field.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("FieldStop_")).ToArray();
            var expected=FieldJunctionNodes(map,entry).Where(node=>AppRoot.Instance.World.IsNodeVisible(map,node))
                .Select(node=>"FieldStop_"+node.Id).ToArray();
            Assert.That(buttons.Length, Is.EqualTo(expected.Length));
            Assert.That(buttons.Select(button => button.name), Is.EquivalentTo(expected),
                "The field shows its current reciprocal junction; distant destinations remain in the Journal.");
            AssertFieldJunctionBindings(field, map);
            foreach (Button button in buttons)
                Assert.That(button.transform.IsChildOf(scroll.content), Is.True);
            AssertNoDottedRoutes(scroll.content);
            // Finish game-controlled framing before measuring the effect of manual input.
            field.ApplyLayout();field.FocusNode(entry.Id, true);yield return null;
            Vector2 heroBefore = hero.anchoredPosition;
            Vector2 scrollBefore = scroll.content.anchoredPosition;
            yield return ScrollAt(scroll, 120f);
            if ((scroll.content.anchoredPosition - scrollBefore).sqrMagnitude < 0.01f)
                yield return ScrollAt(scroll, -120f);
            Assert.That((scroll.content.anchoredPosition - scrollBefore).sqrMagnitude, Is.LessThan(0.01f));
            Assert.That(Vector2.Distance(hero.anchoredPosition, heroBefore), Is.LessThan(0.001f));
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(savedBeforeOpen)));
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds.All(id => seenBefore.Contains(id) ||
                map.EncounterPool.Any(monster => monster.Id == id)), Is.True, "Only native wild companions may be discovered while browsing this field.");
            yield return PressCollectionKey(Key.Escape);
            Assert.That(screen.IsFieldOpen, Is.False, "Escape must return from an idle field to its world map.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindButton("WorldNode_" + map.Id).gameObject));
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)), Is.EqualTo(WithoutSightings(savedBeforeOpen)));
            Assert.That(AppRoot.Instance.World.Progress.SeenMonsterIds.All(id => seenBefore.Contains(id) ||
                map.EncounterPool.Any(monster => monster.Id == id)), Is.True, "Only native wild companions may be discovered while browsing this field.");
        }

        [UnityTest]
        public IEnumerator MapReturnsHomeForInlineCompanionSelectionAndPreservesTheSavedFieldLocation()
        {
            File.WriteAllText(WorldPath,"{\"version\":2,\"capturedMonsterIds\":[\"aquafin\"]}");yield return OpenMap();
            var map=CurrentMapScreen().CurrentMap;string mapId=map.Id,nodeId=AppRoot.Instance.World.Progress.GetCurrentNodeId(map.Id),profile=File.ReadAllText(ProfilePath);int coins=AppRoot.Instance.World.Progress.Coins;
            AssertRetiredUiUnavailable("FieldCompanionsButton","WorldSelectionCompanionsButton");
            yield return ReturnHomeFromJourney();yield return WaitForScene(HomePath);
            AssertRetiredUiUnavailable("CompanionsButton");yield return RevealCurrentHomeCard("aquafin");yield return SelectCurrentHomeCardWithPointer("aquafin");
            Assert.That(new WorldSession(WorldPath).Progress.ActiveMonsterId,Is.EqualTo("aquafin"));
            yield return Click(FindButton("ExploreButton"));yield return WaitForScene(MapPath);yield return EnterWorld(mapId);
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True);Assert.That(AppRoot.Instance.World.Progress.GetCurrentNodeId(mapId),Is.EqualTo(nodeId));
            Assert.That(AppRoot.Instance.World.Progress.ActiveMonsterId,Is.EqualTo("aquafin"));Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(coins));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));AssertFieldOwnsFocus(SceneComponent<AdventureFieldView>());
        }

        private IEnumerator RevealFieldNode(MapNodeDefinition node)
        {
            AdventureFieldView field = SceneComponent<AdventureFieldView>();
            var screen=CurrentMapScreen();
            if(!screen.isActiveAndEnabled||!AppRoot.Instance.World.CanTravelTo(screen.CurrentMap,node,out _))yield break;
            var button=FieldNodeButton(node);
            Canvas.ForceUpdateCanvases();
            RectTransform rect = (RectTransform)button.transform;
            Vector2 point=RectTransformUtility.WorldToScreenPoint(button.GetComponentInParent<Canvas>().worldCamera,rect.TransformPoint(rect.rect.center));
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            bool tappable=button.gameObject.activeInHierarchy&&button.interactable&&hits.Count>0&&hits[0].gameObject.GetComponentInParent<Button>()==button;
            if(!tappable)
            {
                // Route fixtures select a destination directly; the native Journal visit is exercised separately.
                if(!screen.HasGuidedVisit&&node.Trigger!=NodeTrigger.None)screen.GuideTo(node.Id);
                field.FocusNode(node.Id,true);yield return null;
            }
        }

        private static Button FieldNodeButton(MapNodeDefinition node)
        {
            Button button=SceneComponent<AdventureFieldView>().GetStopButton(node.Id);
            Assert.That(button, Is.Not.Null, "Exploration must retain the authored stop " + node.Id + ".");
            return button;
        }

        private static IEnumerable<MapNodeDefinition> FieldJunctionNodes(MapDefinition map, MapNodeDefinition current) =>
            map.Nodes.Where(node => node == current || current.NeighborNodeIds.Contains(node.Id) && node.NeighborNodeIds.Contains(current.Id));

        private static void AssertFieldJunctionBindings(AdventureFieldView field, MapDefinition map)
        {
            var junction = new HashSet<MapNodeDefinition>(FieldJunctionNodes(map, AppRoot.Instance.World.GetCurrentNode(map)));
            foreach (var node in map.Nodes)
            {
                var button = field.GetStopButton(node.Id);
                Assert.That(button != null, Is.EqualTo(junction.Contains(node)), node.Id + " current-junction binding");
                if (button != null) Assert.That(button.transform.IsChildOf(field.Scroll.content), Is.True, node.Id);
            }
        }

        private static void AssertFieldOwnsFocus(AdventureFieldView field)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null);
            Assert.That(selected.activeInHierarchy && selected.transform.IsChildOf(field.transform), Is.True,
                "Keyboard focus must stay inside the active field after a map refresh.");
        }

        private static void AssertNoDottedRoutes(RectTransform content)
        {
            Canvas.ForceUpdateCanvases();
            foreach (MapRouteGraphic route in content.GetComponentsInChildren<MapRouteGraphic>())
            {
                Mesh mesh = route.canvasRenderer.GetMesh();
                if (mesh == null) continue;
                Assert.That(mesh.vertexCount, Is.Zero,
                    "Adventure maps must not draw the retired dotted route overlay.");
            }
        }

        private static Vector2[] TerrainRouteSamples(MapDefinition map, MapNodeDefinition from,
            MapNodeDefinition to, RectTransform content)
        {
            AssertNoDottedRoutes(content);
            Vector2[] path = MapRoutePath.BuildField(map, from, to, content.sizeDelta);
            return Enumerable.Range(0, 257).Select(i => MapRoutePath.Evaluate(path, i / 256f)).ToArray();
        }

        [UnityTest]
        public IEnumerator PointerBossEncounterDisablesCaptureAndRetreatPreservesItsSavedLocation()
        {
            yield return OpenMap(legacyRoute: true);
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition boss = map.Nodes.First(node => node.Trigger == NodeTrigger.Boss);
            CompleteRequirements(map, boss, new HashSet<string>());
            MoveFixtureToNode(map, boss);
            yield return ReloadExploration();
            yield return ClickNodeAndWait(boss);
            Assert.That(AppRoot.Instance.World.Encounter.IsTrainer, Is.True);
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            BattleState state = CurrentBattleScreen().State;
            Assert.That(state, Is.Not.Null);
            int playerHp = state.PlayerHp;
            int enemyHp = state.EnemyHp;
            Assert.That(FindButton("BattleCaptureButton", false).interactable, Is.False);

            yield return Click(FindButton("BattleCaptureButton", false), false);

            Assert.That(state.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(state.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(state.Captured, Is.False);
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            WorldSession session = AppRoot.Instance.World;
            Assert.That(session.GetCurrentNode(CurrentMapScreen().CurrentMap).Id, Is.EqualTo(boss.Id));
            Assert.That(session.Progress.HasCompleted(map.Id, boss.Id), Is.False);
            Assert.That(session.Progress.CapturedMonsterIds, Is.Empty);
            Assert.That(session.Encounter, Is.Null);
        }

        [UnityTest]
        public IEnumerator HomeInlineCollectionOpensGrowthAndRestoresNavigationWhenClosed()
        {
            yield return LoadScene(HomePath);string profile=File.ReadAllText(ProfilePath),saved=File.ReadAllText(WorldPath);
            AssertRetiredUiUnavailable("CompanionsButton");var home=SceneComponent<HomeScreen>();
            Assert.That(CurrentHomeCard("flampio").gameObject.activeInHierarchy,Is.True);
            yield return Click(CurrentVisibleUi<Button>("Companion Nameplate"));
            Assert.That(SceneComponent<MonsterCodexView>().IsDetailOpen,Is.True);
            yield return Click(FindButton("CodexTrainButton"));
            Assert.That(home.CollectionView.TrainingView.IsOpen&&home.IsCollectionOpen,Is.True);
            Assert.That(home.CollectionView.IsOpen,Is.False,"The supported detail route opens Growth directly above the inline collection.");
            Assert.That(FindButton("ExploreButton",false).interactable,Is.False);
            Assert.That(CurrentHomeCard("flampio").GetComponent<Button>().interactable,Is.False);
            yield return Click(FindButton("CloseCompanionTrainingButton"));
            Assert.That(home.IsCollectionOpen,Is.False);Assert.That(FindButton("ExploreButton").interactable,Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(CurrentVisibleUi<Button>("Companion Nameplate").gameObject));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator HomeRestCardsPreserveInjuriesAndSelectionAcrossReload()
        {
            File.WriteAllText(WorldPath, "{\"version\":7,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":5}]}");
            yield return LoadScene(HomePath);
            var card = Object.FindObjectsByType<MonsterRestCard>().Single(item => item.Monster.Id == "flampio");
            Assert.That(card.IsSleeping, Is.True);
            yield return Click(card.GetComponent<Button>());
            Assert.That(AppRoot.Instance.World.Progress.GetMonsterHp(card.Monster), Is.LessThan(card.Monster.MaxHp));
            yield return DestroyAppRoots(); yield return LoadScene(HomePath);
            card = Object.FindAnyObjectByType<MonsterRestCard>();
            Assert.That(card.IsSleeping, Is.True);
            Assert.That(Object.FindAnyObjectByType<SanctuaryScreen>(), Is.Null);
        }

        [UnityTest]
        public IEnumerator HomeHpRecoveryPreservesFiniteMoveUses()
        {
            BattleSkill move = BattleSkills.ForElement(MapElement.Fire)[0];
            File.WriteAllText(WorldPath, "{\"version\":9,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":5}],\"skillUses\":[{\"monsterId\":\"flampio\",\"skillId\":\"" + move.Id + "\",\"spent\":3}]}");
            yield return LoadScene(HomePath);
            var card = Object.FindAnyObjectByType<MonsterRestCard>(); int coins = AppRoot.Instance.World.Progress.Coins;
            Assert.That(AppRoot.Instance.World.Progress.GetSkillUses("flampio", move), Is.EqualTo(move.MaxUses - 3));
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(card.IsSleeping, Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.GetSkillUses("flampio", move), Is.EqualTo(move.MaxUses - 3));
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(coins));
        }

        [UnityTest]
        public IEnumerator EvolvedRestCardLabelsKeepLevelAndHpInsideTheirCard()
        {
            File.WriteAllText(WorldPath, "{\"version\":9,\"capturedMonsterIds\":[\"bramblekin\"],\"farmSlots\":[\"bramblekin\",\"\",\"\"],\"monsterExperience\":[{\"monsterId\":\"bramblekin\",\"experience\":" + MonsterGrowth.ExperienceForLevel(40) + "}]}");
            yield return LoadScene(HomePath);
            var card = Object.FindObjectsByType<MonsterRestCard>().Single(item => item.Monster.Id == "bramblekin");
            Text label = card.transform.Find("Monster Name").GetComponent<Text>();
            Text condition = card.transform.Find("Rest Status").GetComponent<Text>();
            Text health = card.GetComponentsInChildren<Text>(true).Single(text => text.name == "Rest ETA");
            Assert.That(label.text, Is.EqualTo("Bramblekin"));
            Assert.That(condition.text, Does.Contain("Lv. 40").And.Contain("Ready"));
            int maximum = AppRoot.Instance.World.Progress.GetMonsterStats(card.Monster).MaxHp;
            Assert.That(health.text, Is.EqualTo(maximum + " / " + maximum + " HP"));
            foreach (Text text in new[] { label, condition, health })
            {
                Assert.That(text.isActiveAndEnabled, Is.True);
                var settings = text.GetGenerationSettings(text.rectTransform.rect.size);
                settings.resizeTextForBestFit = false; settings.fontSize = text.resizeTextMinSize;
                float needed = text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit;
                Assert.That(needed, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), text.name + " must remain inside its shared card band.");
            }
            yield return CaptureFarmIfRequested("home-evolved-rest-card");
        }

        private static IEnumerator CaptureFarmIfRequested(string name)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_FARM_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory)) yield break;
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory,name+".png");
            yield return null;
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(File.Exists(path), Is.True, "Requested native player capture must finish.");
        }

        [UnityTest]
        public IEnumerator FailedAutomaticRecoveryKeepsInjuryVisibleAndCanBeRetried()
        {
            string original = "{\"version\":9,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":5}]}";
            File.WriteAllText(WorldPath, original); yield return LoadScene(HomePath);
            var card = Object.FindAnyObjectByType<MonsterRestCard>();
            _restoreBlockedWorldPath = () => { if (Directory.Exists(WorldPath)) Directory.Delete(WorldPath); File.WriteAllText(WorldPath, original); };
            File.Delete(WorldPath); Directory.CreateDirectory(WorldPath);
            try
            {
                Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.False);
                Object.FindAnyObjectByType<HomeScreen>().RefreshParty();
                Assert.That(FindText("Error").text, Does.Contain("could not be saved"));
                Assert.That(AppRoot.Instance.World.Progress.GetMonsterHp(card.Monster), Is.EqualTo(5));
            }
            finally { RestoreBlockedWorldPath(); }
            Assert.That(AppRoot.Instance.World.TryUpdateRecovery(), Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(card.IsSleeping, Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterHp(card.Monster), Is.EqualTo(card.Monster.MaxHp));
        }

        [UnityTest]
        public IEnumerator HomeGrowthClosesWithEscapeWithoutChangingProgress()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath);
            AssertRetiredUiUnavailable("CompanionsButton");yield return Click(CurrentVisibleUi<Button>("Companion Nameplate"));
            Assert.That(SceneComponent<MonsterCodexView>().IsDetailOpen,Is.True);
            yield return Click(FindButton("CodexTrainButton"));
            Assert.That(SceneComponent<HomeScreen>().CollectionView.TrainingView.IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);Assert.That(SceneComponent<HomeScreen>().IsCollectionOpen,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(CurrentVisibleUi<Button>("Companion Nameplate").gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));Assert.That(SceneComponent<HomeHubScreen>().IsSanctuary,Is.False);
        }

        [UnityTest]
        public IEnumerator DefeatSavesZeroHpAndReturnsHomeForAutomaticRecovery()
        {
            File.WriteAllText(WorldPath, "{\"version\":7,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":1}]}");
            yield return OpenWildBattle(MapElement.Grass);
            yield return Click(FindButton("BattleMoveButton0")); yield return WaitForBattleAction();
            Assert.That(CurrentBattleScreen().State.PlayerHp, Is.Zero);
            Assert.That(FindButton("BattleReturnButton").GetComponentInChildren<Text>().text, Is.EqualTo("RETURN HOME"));
            int coins = AppRoot.Instance.World.Progress.Coins;
            yield return Click(FindButton("BattleReturnButton")); yield return WaitForScene(HomePath);
            Assert.That(Object.FindAnyObjectByType<MonsterRestCard>().IsSleeping, Is.True);
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.True);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Object.FindAnyObjectByType<MonsterRestCard>().IsSleeping, Is.False);
            Assert.That(new WorldSession(WorldPath).Progress.Coins, Is.EqualTo(coins));
        }

        [UnityTest]
        public IEnumerator CapturedCompanionCanBeSelectedReloadedAndUsedInTheNextBattle()
        {
            yield return OpenMap();
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition wild = map.Nodes.First(node => node.Trigger == NodeTrigger.Wild);
            CompleteRequirements(map, wild, new HashSet<string>());
            MoveFixtureToNode(map, wild);
            WorldSession world = AppRoot.Instance.World;
            Assert.That(world.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle));
            MonsterDefinition captured = world.Encounter.Enemy;
            Assert.That(captured.Id, Is.Not.EqualTo("flampio"));
            // Seed a successful capture through the production result path; the random capture roll
            // itself is covered in BattleState tests and must not make this UI journey flaky.
            Assert.That(world.ResolveEncounter(true, true), Is.True, world.LastError);
            string profileBefore = File.ReadAllText(ProfilePath);

            yield return LoadScene(HomePath);
            AssertRetiredUiUnavailable("CompanionsButton");
            yield return RevealCurrentHomeCard(captured.Id);yield return SelectCurrentHomeCardWithPointer(captured.Id);
            Assert.That(FindText("StarterName").text, Is.EqualTo(captured.DisplayName));
            Assert.That(FindImage("Starter Portrait").sprite, Is.SameAs(captured.Front));
            Assert.That(new WorldSession(WorldPath).Progress.ActiveMonsterId, Is.EqualTo(captured.Id));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profileBefore));

            yield return DestroyAppRoots();
            yield return LoadScene(HomePath);
            Assert.That(FindText("StarterName").text, Is.EqualTo(captured.DisplayName));
            Assert.That(AppRoot.Instance.Profile.StarterId, Is.EqualTo("flampio"));
            yield return Click(FindButton("ExploreButton"));
            yield return WaitForScene(MapPath);
            yield return EnterWorld(CurrentMapScreen().CurrentMap.Id);
            map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition trainer = map.Nodes.First(node => node.Trigger == NodeTrigger.Trainer);
            CompleteRequirements(map, trainer, new HashSet<string>());
            MoveFixtureToNode(map, trainer);
            yield return ReloadExploration();
            yield return ClickNodeAndWait(trainer);
            Assert.That(AppRoot.Instance.World.Encounter.Node.Id, Is.EqualTo(trainer.Id));
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);

            int capturedLevel = AppRoot.Instance.World.Progress.GetMonsterLevel(captured.Id);
            Assert.That(CurrentBattleScreen().State, Is.Not.Null,
                "The selected companion must enter a live battle. Result: " + FindText("ResultTitle").text +
                " / " + FindText("ResultDescription").text);
            Assert.That(FindText("PlayerName").text, Is.EqualTo(captured.DisplayName.ToUpperInvariant() + "  LV. " + capturedLevel));
            Assert.That(FindImage("Player Back Art").sprite,
                Is.SameAs(captured.GetBackForLevel(capturedLevel)));
            Assert.That(CurrentBattleScreen().State.PlayerLevel, Is.EqualTo(capturedLevel));
            Assert.That(CurrentBattleScreen().State.PlayerMaxHp,
                Is.EqualTo(AppRoot.Instance.World.Progress.GetMonsterStats(captured).MaxHp));
            int enemyHp = CurrentBattleScreen().State.EnemyHp;
            yield return Click(FindButton("BattleMoveButton0"));
            yield return WaitForBattleAction();
            BattleState turn = CurrentBattleScreen().State;
            Assert.That(turn.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(turn.EnemyHp, Is.EqualTo(Math.Max(0, enemyHp - turn.LastPlayerDamage - turn.LastPlayerPoisonDamage) + turn.LastEnemyHealing));
            yield return Click(FindButton("BattleRetreatButton"));
            yield return WaitForBattleAction();
            Assert.That(new WorldSession(WorldPath).Progress.ActiveMonsterId, Is.EqualTo(captured.Id),
                "Resolving an encounter must preserve the selected companion.");
        }

        [UnityTest]
        public IEnumerator InlineCollectionScrollAndKeyboardSelectionRevealEveryOwnedCompanionAndGrowthRestoresFocus()
        {
            File.WriteAllText(WorldPath,"{\"version\":2,\"capturedMonsterIds\":[\"aquafin\",\"barkskip\",\"bramblekin\",\"broncalf\",\"emberlyn\",\"glovik\",\"leafkit\",\"mantarill\",\"mosshellet\",\"pyrekit\",\"rillkit\",\"ringcoil\",\"tideclaw\",\"tuskroot\"]}");
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(HomePath);AssertRetiredUiUnavailable("CompanionsButton");
            var scroll=CurrentVisibleUi<ScrollRect>("Monster Collection");Assert.That(scroll.horizontal,Is.True);Assert.That(scroll.content.rect.width,Is.GreaterThan(scroll.viewport.rect.width));
            // A middle UI offset leaves room in both wheel directions; no game/save state is changed.
            scroll.StopMovement();scroll.horizontalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();yield return null;scroll.StopMovement();
            var canvas=scroll.GetComponentInParent<Canvas>();Vector2 wheelPoint=Vector2.zero;bool hasWheelTarget=false;string hitName=string.Empty;
            foreach(var fraction in new[]{new Vector2(.5f,.5f),new Vector2(.25f,.25f),new Vector2(.75f,.25f),new Vector2(.25f,.75f),new Vector2(.75f,.75f)})
            {
                var rect=scroll.viewport.rect;Vector2 candidate=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,scroll.viewport.TransformPoint(new Vector3(rect.xMin+rect.width*fraction.x,rect.yMin+rect.height*fraction.y,0)));
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=candidate},hits);
                if(hits.Count==0||ExecuteEvents.GetEventHandler<IScrollHandler>(hits[0].gameObject)!=scroll.gameObject)continue;
                wheelPoint=candidate;hitName=hits[0].gameObject.name;hasWheelTarget=true;break;
            }
            Assert.That(hasWheelTarget,Is.True,"The actual inline viewport must expose a native ScrollRect wheel handler.");
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=wheelPoint});yield return null;
            Vector2 before=scroll.content.anchoredPosition;string wheelSave=File.ReadAllText(WorldPath);
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=wheelPoint,scroll=new Vector2(0,120f)});yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=wheelPoint});yield return null;scroll.StopMovement();yield return null;
            TestContext.WriteLine("INLINE_WHEEL hit="+hitName+" before="+before+" after="+scroll.content.anchoredPosition+" enabled="+scroll.enabled+" sensitivity="+scroll.scrollSensitivity);
            Assert.That((scroll.content.anchoredPosition-before).sqrMagnitude,Is.GreaterThan(1),"Native wheel input browses the horizontal inline collection.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(wheelSave),"Native collection wheel browsing is read-only.");
            var cards=scroll.content.GetComponentsInChildren<MonsterRestCard>();Assert.That(cards.Length,Is.EqualTo(15));
            EventSystem.current.SetSelectedGameObject(cards[0].gameObject);yield return null;
            for(int i=1;i<cards.Length;i++){yield return PressCollectionKey(Key.RightArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(cards[i].gameObject));}
            var last=cards.Last();var row=(RectTransform)last.transform;Vector3 center=scroll.viewport.InverseTransformPoint(row.TransformPoint(row.rect.center));
            Assert.That(scroll.viewport.rect.Contains(center),Is.True,"Directional focus reveals the last owned companion.");
            yield return PressCollectionKey(Key.Enter);Assert.That(new WorldSession(WorldPath).Progress.ActiveMonsterId,Is.EqualTo(last.Monster.Id));
            yield return Click(last.DetailsButton);yield return Click(FindButton("CodexTrainButton"));Assert.That(SceneComponent<HomeScreen>().CollectionView.TrainingView.IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);Assert.That(SceneComponent<HomeScreen>().IsCollectionOpen,Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(last.DetailsButton.gameObject));Assert.That(FindButton("ExploreButton").interactable,Is.True);
        }

        [UnityTest]
        public IEnumerator ElementalSkillsShowFourMovesAndAnimateTheSelectedCompanionGrass() => ElementalSkillsShowFourMovesAndAnimateTheSelectedCompanionFor(MapElement.Grass);

        [UnityTest]
        public IEnumerator ElementalSkillsShowFourMovesAndAnimateTheSelectedCompanionWater() => ElementalSkillsShowFourMovesAndAnimateTheSelectedCompanionFor(MapElement.Water);

        private IEnumerator ElementalSkillsShowFourMovesAndAnimateTheSelectedCompanionFor(MapElement element)
        {
            string starter = element == MapElement.Grass ? "leafkit" : element == MapElement.Water ? "aquafin" : "flampio";
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", starter, "Aelia", 21, JourneyOnboardingStage.Complete));
            yield return OpenWildBattle(element);
            BattleState state = CurrentBattleScreen().State;
            BattleSkillPanel panel = SceneComponent<BattleSkillPanel>();
            BattleSkillGraphic effect = SceneComponent<BattleSkillGraphic>();
            Assert.That(state.PlayerElement, Is.EqualTo(element));
            int enemyHp = state.EnemyHp;
            int playerHp = state.PlayerHp;
            Assert.That(panel.Inline,Is.True);
            Assert.That(panel.IsOpen, Is.True);
            Assert.That(state.GetSkillUses(1), Is.EqualTo(state.Skills[1].MaxUses));
            Assert.That(state.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(state.PlayerHp, Is.EqualTo(playerHp));
            Assert.That(Resources.FindObjectsOfTypeAll<Button>().Any(button=>button.gameObject.scene==SceneManager.GetActiveScene() && (button.name=="BattleFightButton" || button.name=="BattleSkillButton")),Is.False);
            for (int index = 0; index < 4; index++)
            {
                string label = string.Join(" ", FindButton("BattleMoveButton" + index)
                    .GetComponentsInChildren<Text>().Select(text => text.text));
                Assert.That(label, Does.Contain(state.Skills[index].DisplayName));
                var card=FindButton("BattleMoveButton"+index).GetComponent<SkillCardPanel>();Assert.That(card,Is.Not.Null);Assert.That(card.Skill,Is.SameAs(state.Skills[index]));
                Assert.That(card.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Uses").text,Is.EqualTo(state.GetSkillUses(index)+" / "+state.Skills[index].MaxUses+" uses"));
                Assert.That(card.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill State").text,Does.Contain("Ready"));Assert.That(card.Icon.enabled,Is.True);
            }
            int damage = state.PreviewSkillDamage(1);
            yield return Click(FindButton("BattleMoveButton1"));
            Assert.That(panel.IsOpen, Is.True,"Equipped cards stay visible during the cast.");
            Assert.That(state.EnemyHpAfterPlayerAction, Is.EqualTo(enemyHp - state.LastPlayerDamage - state.LastPlayerPoisonDamage));
            Assert.That(state.GetSkillUses(1), Is.EqualTo(state.Skills[1].MaxUses-1));
            bool sawEffect = false;
            bool sawVisibleColor = false;
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!FindButton("BattleMoveButton0", false).interactable && Time.realtimeSinceStartup < deadline)
            {
                BattleSkillGraphic activeEffect = SceneComponent<BattleCinematicPlayer>().ActiveGraphic;
                RenderedGraphicSnapshot mesh = CaptureRenderedGraphic(activeEffect != null ? activeEffect : effect);
                if (mesh.Vertices.Length > 0)
                {
                    sawEffect = true;
                    Assert.That(mesh.Vertices.Length, Is.LessThan(12000));
                    sawVisibleColor |= mesh.Colors.Any(color => color.a > 40);
                    Assert.That(effect.raycastTarget, Is.False);
                }
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(sawEffect, Is.True, "A real skill action must render its elemental effect.");
            Assert.That(sawVisibleColor, Is.True, "The effect must be visible before it fades out.");
            Assert.That(CaptureRenderedGraphic(effect).Vertices, Is.Empty, "Completed effects must clear.");
            Assert.That(state.GetSkillUses(1), Is.EqualTo(state.Skills[1].MaxUses-1), "One click spends one use.");
            Assert.That(new WorldSession(WorldPath).Progress.GetSkillUses(starter,state.Skills[1]),Is.EqualTo(state.GetSkillUses(1)));
        }

        [UnityTest]
        public IEnumerator InlineBattleNavigationReachesAllTwoByTwoCardsAndVisibleActions()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return OpenWildBattle(MapElement.Grass);
            EventSystem.current.SetSelectedGameObject(FindButton("BattleMoveButton0").gameObject);
            yield return PressCollectionKey(Key.UpArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleMoveButton0").gameObject));
            yield return PressCollectionKey(Key.RightArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleMoveButton1").gameObject));
            yield return PressCollectionKey(Key.DownArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleMoveButton3").gameObject));
            yield return PressCollectionKey(Key.LeftArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleMoveButton2").gameObject));
            yield return PressCollectionKey(Key.DownArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleCaptureButton").gameObject));
            yield return PressCollectionKey(Key.RightArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleItemsButton").gameObject));
            yield return PressCollectionKey(Key.RightArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleRetreatButton").gameObject));
            yield return PressCollectionKey(Key.UpArrow);Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleMoveButton3").gameObject));
            Assert.That(CurrentBattleScreen().State.TurnNumber,Is.Zero);
        }

        [UnityTest]
        public IEnumerator InlineNavigationStillReachesCaptureAfterCompletingAMove()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return OpenWildBattle(MapElement.Grass);
            BattleState state = CurrentBattleScreen().State;
            yield return Click(FindButton("BattleMoveButton0"));
            yield return WaitForBattleAction();
            Assert.That(state.IsOver, Is.False, "The first wild encounter must survive this opening move.");
            Assert.That(FindButton("BattleCaptureButton").interactable, Is.True);
            var ready=Enumerable.Range(0,4).Select(i=>FindButton("BattleMoveButton"+i,false)).First(button=>button.interactable);EventSystem.current.SetSelectedGameObject(ready.gameObject);
            yield return NavigateGildedTo(FindButton("BattleCaptureButton"));
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(FindButton("BattleCaptureButton").gameObject));
            yield return PressCollectionKey(Key.RightArrow);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleItemsButton").gameObject));
            yield return PressCollectionKey(Key.RightArrow);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(FindButton("BattleRetreatButton").gameObject));
            yield return PressCollectionKey(Key.LeftArrow);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleItemsButton").gameObject));
            yield return PressCollectionKey(Key.LeftArrow);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(FindButton("BattleCaptureButton").gameObject));
            Assert.That(state.TurnNumber, Is.EqualTo(1), "Navigating the actions must not advance combat.");
        }

        [UnityTest]
        public IEnumerator ExhaustedSkillsStayVisibleAndRetreatReturnsHome()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer","aquafin","Aelia",21,JourneyOnboardingStage.Complete));
            string records=string.Join(",",BattleSkills.ForElement(MapElement.Water).Select(skill =>
                "{\"monsterId\":\"aquafin\",\"skillId\":\""+skill.Id+"\",\"spent\":"+skill.MaxUses+"}"));
            File.WriteAllText(WorldPath,"{\"version\":9,\"skillUses\":["+records+"]}");
            yield return OpenWildBattle(MapElement.Water);
            BattleState state=CurrentBattleScreen().State;
            Assert.That(SceneComponent<BattleSkillPanel>().IsOpen,Is.True);
            for(int i=0;i<4;i++)
            {
                var button=FindButton("BattleMoveButton"+i,false);
                Assert.That(button.gameObject.activeInHierarchy,Is.True); Assert.That(button.interactable,Is.False);
                Assert.That(button.GetComponent<SkillCardPanel>().GetComponentsInChildren<Text>().Single(t=>t.name=="Skill State").text,Does.Contain("Depleted").And.Contain("Rest"));
                Assert.That(button.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Uses").text,Is.EqualTo("0 / "+state.Skills[i].MaxUses+" uses"));
            }
            yield return Click(FindButton("BattleMoveButton0",false),false); Assert.That(state.TurnNumber,Is.Zero);
            yield return Click(FindButton("BattleRetreatButton")); yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton")); yield return WaitForScene(HomePath);
            foreach (var skill in BattleSkills.ForElement(MapElement.Water))
                Assert.That(new WorldSession(WorldPath).Progress.GetSkillUses("aquafin", skill), Is.Zero);
            Assert.That(AppRoot.Instance.World.Encounter,Is.Null);
        }

        [UnityTest]
        public IEnumerator SkillKeyboardCancelAndInterruptedAnimationRestoreUsableControls()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>(); yield return OpenWildBattle(MapElement.Grass);
            BattleScreen screen=CurrentBattleScreen(); BattleState state=screen.State;
            var panel=SceneComponent<BattleSkillPanel>(); var effect=SceneComponent<BattleSkillGraphic>();
            Assert.That(panel.Inline && panel.IsOpen,Is.True);
            for(int i=0;i<6;i++)
            {
                yield return PressCollectionKey(Key.DownArrow);
                GameObject selected=EventSystem.current.currentSelectedGameObject;
                Assert.That(selected.transform.IsChildOf(panel.transform) || selected.name=="BattleCaptureButton" || selected.name=="BattleRetreatButton",Is.True);
            }
            yield return PressCollectionKey(Key.Escape);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("BattleRetreatButton").gameObject));
            Assert.That(state.TurnNumber,Is.Zero);
            EventSystem.current.SetSelectedGameObject(FindButton("BattleMoveButton0").gameObject);
            yield return PressCollectionKey(Key.Enter);
            int uses=state.Skills[0].MaxUses-1; Assert.That(state.GetSkillUses(0),Is.EqualTo(uses));
            int hp=state.EnemyHp; screen.enabled=false; yield return null;
            Assert.That(CaptureRenderedGraphic(effect).Vertices,Is.Empty);
            screen.ChooseSkill(0); Assert.That(state.GetSkillUses(0),Is.EqualTo(uses));
            screen.enabled=true; yield return null;
            Assert.That(state.GetSkillUses(0),Is.EqualTo(uses)); Assert.That(state.EnemyHp,Is.EqualTo(hp));
            Assert.That(FindButton("BattleMoveButton0", false).interactable, Is.EqualTo(state.CanUseSkill(0)),
                "Interrupting presentation must preserve the committed cooldown.");
            int next = Enumerable.Range(0, state.Skills.Count).First(state.CanUseSkill);
            int remaining = state.GetSkillUses(next);
            yield return Click(FindButton("BattleMoveButton" + next)); yield return WaitForBattleAction();
            Assert.That(state.GetSkillUses(next),Is.EqualTo(remaining-1),"Reenable must not duplicate move listeners.");
        }

        [UnityTest]
        public IEnumerator VictoryLevelsTheParticipantAndPersistsGrowthIntoCollectionAndNextBattle()
        {
            int initialExperience=MonsterGrowth.ExperienceForLevel(2)-1;
            File.WriteAllText(WorldPath,"{\"version\":12,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":"+initialExperience+"}]}");
            yield return OpenWildBattle(MapElement.Grass);
            BattleScreen screen = CurrentBattleScreen();
            BattleState firstBattle = screen.State;
            EncounterContext encounter = AppRoot.Instance.World.Encounter;
            Assert.That(encounter.CompanionId, Is.EqualTo("flampio"));
            Assert.That(firstBattle.PlayerLevel, Is.EqualTo(1));
            Assert.That(firstBattle.EnemyLevel, Is.EqualTo(MonsterGrowth.ClampLevel(encounter.Level)));
            Assert.That(firstBattle.EnemyMaxHp,
                Is.EqualTo(GameBalance.Current.EnemyStats(encounter.Enemy,encounter.Level,encounter.Node.Strategy,encounter.Node.DifficultyTier).MaxHp));
            int reward = MonsterGrowth.RewardExperience(encounter.Level, false, false,firstBattle.PlayerLevel);
            int afterFirst=initialExperience+reward;
            int coinsBefore = AppRoot.Instance.World.Progress.Coins;
            string profileBefore = File.ReadAllText(ProfilePath);
            yield return WinCurrentBattle();
            Assert.That(firstBattle.PlayerLevel, Is.EqualTo(1), "A battle keeps its starting stat snapshot.");
            WorldProgress saved = new WorldSession(WorldPath).Progress;
            Assert.That(saved.GetMonsterExperience("flampio"), Is.EqualTo(afterFirst));
            int newLevel = MonsterGrowth.LevelFromExperience(afterFirst);
            Assert.That(newLevel, Is.GreaterThan(1));
            Assert.That(FindText("BattleGrowthSummary").text, Does.Contain("+" + reward + " XP"));
            Assert.That(FindText("BattleGrowthSummary").text, Does.Contain("LEVEL UP!"));
            yield return WaitFor(() => FindText("BattleGrowthProgress").text.StartsWith("XP "), "Committed XP must finish filling across the level boundary.");
            Assert.That(FindText("BattleGrowthProgress").text,
                Is.EqualTo("XP " + MonsterGrowth.ExperienceIntoLevel(afterFirst) + " / " + MonsterGrowth.ExperienceToNextLevel(afterFirst)));
            RectTransform fill = FindComponent<RectTransform>("Battle XP Fill");
            Assert.That(fill.anchorMax.x, Is.EqualTo((float)MonsterGrowth.ExperienceIntoLevel(afterFirst) /
                MonsterGrowth.ExperienceToNextLevel(afterFirst)).Within(0.001f));
            screen.enabled = false;
            yield return null;
            screen.enabled = true;
            yield return null;
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterExperience("flampio"), Is.EqualTo(afterFirst));
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            yield return ReturnHomeFromJourney();yield return WaitForScene(HomePath);
            AssertRetiredUiUnavailable("CompanionsButton");var row=CurrentHomeCard("flampio");
            Assert.That(string.Join(" ",row.GetComponentsInChildren<Text>().Select(t=>t.text)),Does.Contain("Lv. "+newLevel));
            Assert.That(AppRoot.Instance.World.Progress.GetMonsterExperience("flampio"),Is.EqualTo(afterFirst));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profileBefore));

            yield return DestroyAppRoots();
            yield return LoadScene(HomePath);
            AssertRetiredUiUnavailable("CompanionsButton");
            Assert.That(string.Join(" ",CurrentHomeCard("flampio").GetComponentsInChildren<Text>().Select(t=>t.text)),Does.Contain("Lv. "+newLevel));
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.True);
            Object.FindAnyObjectByType<HomeScreen>().RefreshParty();
            yield return OpenWildBattle(MapElement.Grass);
            BattleState replay = CurrentBattleScreen().State;
            Assert.That(replay.PlayerLevel, Is.EqualTo(newLevel));
            Assert.That(replay.PlayerMaxHp, Is.GreaterThan(firstBattle.PlayerMaxHp));
            int repeatReward=MonsterGrowth.RewardExperience(replay.EnemyLevel,false,false,replay.PlayerLevel);
            yield return WinCurrentBattle();
            saved = new WorldSession(WorldPath).Progress;
            Assert.That(saved.GetMonsterExperience("flampio"), Is.EqualTo(afterFirst+repeatReward));
            Assert.That(saved.Coins, Is.EqualTo(coinsBefore + encounter.Node.RewardCoins + GameBalance.Current.RepeatCoins(false,false)),
                "Replays grant configured repeat coins/participant EXP while authored location rewards remain once-only.");
        }

        [UnityTest]
        public IEnumerator FailedBattleSaveHidesGrowthAndReturnRetriesTheSameRewardOnce()
        {
            yield return OpenWildBattle(MapElement.Grass);
            int reward = MonsterGrowth.RewardExperience(AppRoot.Instance.World.Encounter.Level, false, false,AppRoot.Instance.World.Progress.GetMonsterLevel("flampio"));
            BattleScreen screen=CurrentBattleScreen(); BattleState state=screen.State;
            screen.enabled=false;
            // Prepare a terminal domain snapshot without the presenter committing it immediately.
            // Native per-cast writes are covered separately; this scenario isolates result retry.
            for(int turn=0;turn<12 && !state.IsOver;turn++)
            {
                int choice=Enumerable.Range(0,state.Skills.Count).Where(state.CanUseSkill)
                    .OrderByDescending(state.PreviewSkillDamage).First();
                Assert.That(state.TryUseSkill(choice),Is.True);
            }
            Assert.That(state.Victory,Is.True,"The authored encounter must remain winnable.");
            string original=File.ReadAllText(WorldPath);
            _restoreBlockedWorldPath=() =>
            {
                if(Directory.Exists(WorldPath)) Directory.Delete(WorldPath);
                File.WriteAllText(WorldPath,original);
            };
            File.Delete(WorldPath); Directory.CreateDirectory(WorldPath);
            try
            {
                screen.enabled=true;
                yield return null;
                Assert.That(AppRoot.Instance.World.Progress.GetMonsterExperience("flampio"), Is.Zero);
                Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null);
                Assert.That(FindText("BattleGrowthSummary").gameObject.activeInHierarchy, Is.False);
                Assert.That(FindText("ResultDescription").text, Does.Contain("could not be saved"));
                yield return Click(FindButton("BattleReturnButton"));
                Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(BattlePath));
                Assert.That(AppRoot.Instance.World.Progress.GetMonsterExperience("flampio"), Is.Zero);
                Assert.That(FindText("BattleGrowthSummary").gameObject.activeInHierarchy, Is.False);
            }
            finally
            {
                RestoreBlockedWorldPath();
            }
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
            if (CurrentMapScreen().IsWorldUnlockOpen)
            {
                yield return Click(FindButton("WorldUnlockSkipButton"));
                yield return null;
            }
            Assert.That(AppRoot.Instance.World.Encounter, Is.Null);
            Assert.That(new WorldSession(WorldPath).Progress.GetMonsterExperience("flampio"), Is.EqualTo(reward));
        }

        private IEnumerator WinCurrentBattle(BattleState preparedBattle = null)
        {
            BattleState state = CurrentBattleScreen().State;
            if (preparedBattle != null)
                Assert.That(state, Is.SameAs(preparedBattle), "The native presenter must use the actual seeded authoritative battle.");
            for (int turn = 0; turn < 12 && !state.IsOver; turn++)
            {
                int choice = HighestDamageSampleSkill(state);
                int beforeTurn = state.TurnNumber;
                int beforeUses = state.GetSkillUses(choice);
                Assert.That(SceneComponent<BattleSkillPanel>().IsOpen,Is.True);
                yield return Click(FindButton("BattleMoveButton" + choice));
                yield return WaitForBattleAction();
                Assert.That(state.TurnNumber, Is.EqualTo(beforeTurn + 1), "One native skill click must commit exactly one turn.");
                Assert.That(state.GetSkillUses(choice), Is.EqualTo(beforeUses - 1), "One accepted native cast must spend exactly one move use.");
            }
            var encounter = AppRoot.Instance.World.Encounter;
            Assert.That(state.IsOver && state.Victory && !state.Captured && state.EnemyHp == 0, Is.True,
                "The sample fixture must earn a real combat victory. " + encounter?.Map.Id + "/" + encounter?.Node.Id +
                " turn=" + state.TurnNumber + " ended=" + state.IsOver + " player=" + state.PlayerHp + " HP/Lv." + state.PlayerLevel +
                " enemy=" + state.EnemyHp + " HP/Lv." + state.EnemyLevel + " skills=" + string.Join(",", state.Skills.Select(skill => skill.Id)));
        }

        private MonsterDefinition ActiveDefinition()
        {
            var root = AppRoot.Instance;
            var catalog = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            return root.World.GetActiveMonster(root.Profile.StarterId,catalog);
        }

        private IEnumerator RecoverAutomaticallyAtHome(string worldId)
        {
            CurrentMapScreen().GoHome(); yield return WaitForScene(HomePath);
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.True);
            Object.FindAnyObjectByType<HomeScreen>().RefreshParty();
            // This journey checks navigation, not move-use attrition. Provision only its finite-use fixture after HP has recovered naturally.
            var session = AppRoot.Instance.World;
            var catalog = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            var active = session.GetActiveMonster(AppRoot.Instance.Profile.StarterId, catalog);
            Assert.That(session.Progress.GetMonsterHp(active), Is.EqualTo(session.Progress.GetMonsterStats(active).MaxHp));
            var restoreUses = typeof(WorldProgress).GetMethod("RestoreSkillUses", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var owned in session.GetOwnedMonsters(AppRoot.Instance.Profile.StarterId, catalog)) restoreUses.Invoke(session.Progress, new object[] { owned.Id });
            Assert.That(session.Save(), Is.True);
            yield return Click(FindButton("ExploreButton")); yield return WaitForScene(MapPath);
            yield return EnterWorld(worldId);
            Assert.That(CurrentMapScreen().CurrentMap.Id, Is.EqualTo(worldId));
        }

        private IEnumerator PressCollectionKey(Key key)
        {
            if(_keyboard==null||!_keyboard.added)_keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private static string WithoutSightings(string json) =>
            System.Text.RegularExpressions.Regex.Replace(json, "\"seenMonsterIds\"\\s*:\\s*\\[[^\\]]*\\]", "\"seenMonsterIds\": []");

        private static bool RequiresNode(MapNodeDefinition node, string nodeId)
        {
            return node.PrerequisiteNodeIds != null && node.PrerequisiteNodeIds.Contains(nodeId);
        }

        private static MapNodeDefinition EntryNode(MapDefinition map)
        {
            return map.Nodes.First(node => node.Trigger == NodeTrigger.None &&
                (node.PrerequisiteNodeIds == null || node.PrerequisiteNodeIds.Length == 0) &&
                string.IsNullOrEmpty(node.RequiredStoryFlag));
        }

        private static void CompleteRequirements(MapDefinition map, MapNodeDefinition node, HashSet<string> visiting)
        {
            Assert.That(visiting.Add(node.Id), Is.True, "The sample route must not contain a prerequisite cycle: " + map.Id + "/" + node.Id);
            if (node.PrerequisiteNodeIds != null)
                foreach (string id in node.PrerequisiteNodeIds)
                    CompleteFixtureNode(map, map.Nodes.Single(candidate => candidate.Id == id), visiting);
            if (!string.IsNullOrEmpty(node.RequiredStoryFlag) &&
                !AppRoot.Instance.World.Progress.HasStoryFlag(node.RequiredStoryFlag))
            {
                MapNodeDefinition grant = map.Nodes.Single(candidate => candidate.GrantedStoryFlag == node.RequiredStoryFlag);
                CompleteFixtureNode(map, grant, visiting);
            }
            visiting.Remove(node.Id);
        }

        private static void CompleteFixtureNode(MapDefinition map, MapNodeDefinition node, HashSet<string> visiting)
        {
            WorldSession session = AppRoot.Instance.World;
            if (session.Progress.HasCompleted(map.Id, node.Id)) return;
            CompleteRequirements(map, node, visiting);
            if (node.Id == "guardian")
                Assert.That(PostgameRules.IsLegacy(session.Progress), Is.True,
                    "Legacy presentation helpers must not bypass a fresh guardian's authored investigations.");
            Assert.That(session.CompleteNode(map, node), Is.True,
                "The test route fixture must save prerequisite " + map.Id + "/" + node.Id +
                "; currentMap=" + session.Progress.CurrentMapId + "; legacy=" + PostgameRules.IsLegacy(session.Progress) +
                "; reason=" + session.LastError + "; gate=" + session.GetLockedReason(map, node));
            Assert.That(session.Progress.HasCompleted(map.Id, node.Id), Is.True,
                "The fixture's accepted prerequisite must appear in committed progress: " + map.Id + "/" + node.Id);
        }

        private static void MoveFixtureToNode(MapDefinition map, MapNodeDefinition destination)
        {
            WorldSession session = AppRoot.Instance.World;
            MapNodeDefinition start = session.GetCurrentNode(map);
            var previous = new Dictionary<string, MapNodeDefinition> { { start.Id, null } };
            var queue = new Queue<MapNodeDefinition>();
            queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(destination.Id))
            {
                MapNodeDefinition current = queue.Dequeue();
                foreach (string id in current.NeighborNodeIds)
                {
                    MapNodeDefinition next = map.Nodes.Single(candidate => candidate.Id == id);
                    if (next.Id.StartsWith("adv-", StringComparison.Ordinal) || !next.NeighborNodeIds.Contains(current.Id) || previous.ContainsKey(next.Id)) continue;
                    previous.Add(next.Id, current);
                    queue.Enqueue(next);
                }
            }
            Assert.That(previous.ContainsKey(destination.Id), Is.True,
                "The sample route must connect the fixture destination with reciprocal edges.");
            var route = new Stack<MapNodeDefinition>();
            for (MapNodeDefinition node = destination; node != start; node = previous[node.Id])
                route.Push(node);
            while (route.Count > 0)
            {
                MapNodeDefinition next = route.Pop();
                CompleteRequirements(map, next, new HashSet<string>());
                Assert.That(session.TryBeginTravel(map, next.Id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
            }
            Assert.That(session.GetCurrentNode(map), Is.SameAs(destination));
        }

        private IEnumerator ClickNodeAndWait(MapNodeDefinition node)
        {
            MapDefinition map = CurrentMapScreen().CurrentMap;
            MapNodeDefinition start = AppRoot.Instance.World.GetCurrentNode(map);
            var queue = new Queue<MapNodeDefinition>();
            var previous = new Dictionary<string, MapNodeDefinition> { [start.Id] = null };
            queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(node.Id))
            {
                MapNodeDefinition current = queue.Dequeue();
                foreach (string id in current.NeighborNodeIds)
                {
                    MapNodeDefinition next = map.Nodes.Single(candidate => candidate.Id == id);
                    if (next.Id.StartsWith("adv-", StringComparison.Ordinal) || previous.ContainsKey(id) || (next.Trigger != NodeTrigger.None && id != node.Id)) continue;
                    previous.Add(id, current);
                    queue.Enqueue(next);
                }
            }
            Assert.That(previous.ContainsKey(node.Id), Is.True, "A quiet trail must connect this fixture destination.");
            var route = new Stack<MapNodeDefinition>();
            for (MapNodeDefinition next = node; next != start; next = previous[next.Id]) route.Push(next);
            if (route.Count == 0) route.Push(node);
            while (route.Count > 0)
            {
                MapNodeDefinition next = route.Pop();
                CurrentMapScreen().GuideTo(next.Id);
                yield return RevealNode(next);
                SceneComponent<AdventureFieldView>().FocusNode(next.Id,true);
                yield return null;
                yield return Click(SceneComponent<AdventureFieldView>().GetStopButton(next.Id));
                yield return WaitForTravel();
                Assert.That(AppRoot.Instance.World.GetCurrentNode(map), Is.SameAs(next),
                    "Expected " + next.Id + ", current " + AppRoot.Instance.World.GetCurrentNode(map).Id +
                    "; " + FindText("Field Status").text);
                if (next != node && CurrentMapScreen().IsModalOpen && AppRoot.Instance.World.GetAdventureActivity(map,next) != null)
                    yield return ResolveTransitActivity(next);
            }
            if (node.Trigger == NodeTrigger.Boss && !AppRoot.Instance.World.Progress.HasCompleted(map.Id, node.Id))
                Assert.That(AppRoot.Instance.World.Encounter, Is.Not.Null,
                    "Guardian interaction: " + FindText("Field Status").text + "; " + AppRoot.Instance.World.LastError);
        }

        private static IEnumerator WaitForTravel()
        {
            yield return WaitFor(() => !CurrentMapScreen().IsTravelling && !AppRoot.Instance.World.IsTravelling,
                "The companion should arrive before the map event can be inspected.");
            yield return null;
        }

        private IEnumerator RevealNode(MapNodeDefinition node)
        {
            if (CurrentMapScreen().IsWorldSelectionOpen)
                yield return EnterWorld(CurrentMapScreen().CurrentMap.Id);
            yield return RevealFieldNode(node);
        }

        private IEnumerator DragMap(ScrollRect scroll, float heightFraction)
        {
            Canvas.ForceUpdateCanvases();
            Canvas canvas = scroll.GetComponentInParent<Canvas>();
            Rect bounds = scroll.viewport.rect;
            Vector2 localStart = new Vector2(bounds.xMin + bounds.width * 0.1f, bounds.center.y);
            Vector2 start = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(localStart));
            Vector2 end = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(localStart + Vector2.up * (bounds.height * heightFraction)));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = start });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = start }.WithButton(MouseButton.Left));
            yield return null;
            Vector2 previous = start;
            for (int step = 1; step <= 4; step++)
            {
                Vector2 position = Vector2.Lerp(start, end, step / 4f);
                InputSystem.QueueStateEvent(_mouse,
                    new MouseState { position = position, delta = position - previous }.WithButton(MouseButton.Left));
                previous = position;
                yield return null;
            }
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = end });
            yield return null;
            scroll.StopMovement();
            yield return null;
        }

        private IEnumerator ScrollAt(ScrollRect scroll, float amount)
        {
            Canvas.ForceUpdateCanvases();
            Canvas canvas = scroll.GetComponentInParent<Canvas>();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                scroll.viewport.TransformPoint(scroll.viewport.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point, scroll = new Vector2(0f, amount) });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            scroll.StopMovement();
            yield return null;
        }

        private IEnumerator RetreatFromPresentedEncounter()
        {
            if(AppRoot.Instance.World.Encounter.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);yield return Click(FindButton("BattleRetreatButton"));yield return WaitForBattleAction();
            yield return Click(FindButton("BattleReturnButton"));yield return WaitForScene(MapPath);
        }

        private IEnumerator OpenJourneyWorldSelection()
        {
            yield return Click(FindButton("FieldJournalButton"));
            yield return Click(ActiveCommerceButton("Journal World Map"));
            yield return WaitFor(() => CurrentMapScreen().IsWorldSelectionOpen && !CurrentMapScreen().IsModalOpen,
                "Journal navigation must return to the world atlas.");
        }

        private IEnumerator ReturnHomeFromJourney()
        {
            if(CurrentMapScreen().IsFieldOpen)
            {
                yield return Click(FindButton("FieldJournalButton"));
                yield return Click(ActiveCommerceButton("Journal Return Home"));
            }
            else yield return Click(FindButton("WorldSelectionHomeButton"));
        }
        private IEnumerator OpenWildBattle(MapElement element)
        {
            yield return OpenMap(legacyRoute: element != MapElement.Grass);
            yield return EnterElementWorld(element);
            MapDefinition map = CurrentMapScreen().CurrentMap;
            Assert.That(map.Element, Is.EqualTo(element));
            MapNodeDefinition wild = map.Nodes.First(node => node.Trigger == NodeTrigger.Wild);
            CompleteRequirements(map, wild, new HashSet<string>());
            MoveFixtureToNode(map, wild);
            WorldSession session = AppRoot.Instance.World;
            if (session.Progress.IsWildDepleted(map.Id, wild.Id))
            {
                MoveFixtureToNode(map, map.Nodes.Single(node => node.Id == wild.NeighborNodeIds[0]));
                MoveFixtureToNode(map, wild);
            }
            yield return ReloadExploration();
            yield return ClickNodeAndWait(wild);
            EncounterContext encounter = session.Encounter;
            Assert.That(encounter, Is.Not.Null);
            Assert.That(encounter.Node.Id, Is.EqualTo(wild.Id));
            if(AppRoot.Instance.World.Encounter?.Node.Trigger!=NodeTrigger.Wild)yield return Click(FindButton("MapBattleButton"));
            yield return WaitForScene(BattlePath);
            Assert.That(CurrentBattleScreen().State, Is.Not.Null);
            Assert.That(session.Encounter, Is.SameAs(encounter));
            Assert.That(FindImage("Enemy Front Art").sprite, Is.SameAs(encounter.Enemy.GetFrontForLevel(encounter.Level)));
        }

        private static void AssertBattleContacts(Image enemy, Image player,
            RectTransform enemyShadow, RectTransform playerShadow)
        {
            foreach (var pair in new[]
                     { (art: enemy, shadow: enemyShadow), (art: player, shadow: playerShadow) })
            {
                Assert.That(Vector2.Distance(pair.art.rectTransform.anchoredPosition, pair.shadow.anchoredPosition),
                    Is.LessThan(0.05f), "Each companion's visible foot pivot must stay on its contact shadow.");
                Assert.That(Vector3.Distance(pair.art.transform.position, pair.shadow.position), Is.LessThan(0.05f),
                    "Scaling or refitting the portrait must preserve the shared world contact point.");
            }
        }

        private static void AssertBattleOrigins(Image enemy, Image player, RectTransform enemyShadow,
            RectTransform playerShadow, Vector2 enemyOrigin, Vector2 playerOrigin, bool requireUnitScale = false)
        {
            AssertBattleContacts(enemy, player, enemyShadow, playerShadow);
            Assert.That(Vector2.Distance(enemy.rectTransform.anchoredPosition, enemyOrigin), Is.LessThan(0.05f));
            Assert.That(Vector2.Distance(player.rectTransform.anchoredPosition, playerOrigin), Is.LessThan(0.05f));
            if (requireUnitScale)
            {
                Assert.That(Vector3.Distance(enemy.transform.localScale, Vector3.one), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(player.transform.localScale, Vector3.one), Is.LessThan(0.001f));
            }
        }

        private static Vector2 GroundPointInStage(Image stage, RectTransform art)
        {
            Vector2 local = stage.rectTransform.InverseTransformPoint(art.position);
            Rect rect = stage.rectTransform.rect;
            return new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
        }

        private static void AssertGroundPoint(Image stage, RectTransform art, Vector2 expected)
        {
            Assert.That(Vector2.Distance(GroundPointInStage(stage, art), expected), Is.LessThan(0.0001f),
                "Idle animation and display changes must keep the feet on the same painted arena ground.");
        }

        private static BattleAtmosphereGraphic[] SceneAtmosphereLayers() =>
            Resources.FindObjectsOfTypeAll<BattleAtmosphereGraphic>().Where(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene()).OrderBy(candidate => candidate.Foreground).ToArray();

        private static RenderedGraphicSnapshot CaptureRenderedGraphic(Graphic graphic)
        {
            Canvas.ForceUpdateCanvases();
            Mesh mesh = graphic.canvasRenderer.GetMesh();
            return new RenderedGraphicSnapshot(mesh);
        }

        private static void AssertAtmosphereStopped(BattleEnvironmentMotion motion, BattleAtmosphereGraphic[] layers)
        {
            Assert.That(motion.IsAnimating, Is.False);
            Assert.That(motion.Phase, Is.EqualTo(0f));
            foreach (BattleAtmosphereGraphic layer in layers)
            {
                Assert.That(layer.MotionStrength, Is.EqualTo(0f));
                Assert.That(CaptureRenderedGraphic(layer).Vertices, Is.Empty,
                    "Inactive encounters must clear the native atmosphere mesh.");
            }
        }

        private static float MaximumUvChange(RenderedGraphicSnapshot first, RenderedGraphicSnapshot second)
        {
            Assert.That(second.Uvs.Length, Is.EqualTo(first.Uvs.Length));
            float maximum = 0f;
            for (int index = 0; index < first.Uvs.Length; index++)
                maximum = Mathf.Max(maximum, Vector2.Distance(first.Uvs[index], second.Uvs[index]));
            return maximum;
        }

        private static bool GeometryChanged(RenderedGraphicSnapshot first, RenderedGraphicSnapshot second)
        {
            if (first.Vertices.Length != second.Vertices.Length) return true;
            for (int index = 0; index < first.Vertices.Length; index++)
                if (Vector3.Distance(first.Vertices[index], second.Vertices[index]) > 0.01f) return true;
            return false;
        }

        private static void AssertArenaMeshCoverage(RenderedGraphicSnapshot mesh, Image image)
        {
            Assert.That(mesh.Vertices.Length, Is.GreaterThan(4), "Depth motion needs a subdivided native surface.");
            Assert.That(mesh.Triangles.Length, Is.GreaterThan(6));
            Rect bounds = image.GetPixelAdjustedRect();
            Assert.That(mesh.Vertices.Min(point => point.x), Is.EqualTo(bounds.xMin).Within(0.001f));
            Assert.That(mesh.Vertices.Max(point => point.x), Is.EqualTo(bounds.xMax).Within(0.001f));
            Assert.That(mesh.Vertices.Min(point => point.y), Is.EqualTo(bounds.yMin).Within(0.001f));
            Assert.That(mesh.Vertices.Max(point => point.y), Is.EqualTo(bounds.yMax).Within(0.001f));
            foreach (Vector2 uv in mesh.Uvs)
            {
                Assert.That(uv.x, Is.InRange(0f, 1f));
                Assert.That(uv.y, Is.InRange(0f, 1f));
            }
            Vector2 left = RenderedUvAt(mesh, new Vector2(bounds.xMin, bounds.center.y));
            Vector2 right = RenderedUvAt(mesh, new Vector2(bounds.xMax, bounds.center.y));
            Vector2 bottom = RenderedUvAt(mesh, new Vector2(bounds.center.x, bounds.yMin));
            Vector2 top = RenderedUvAt(mesh, new Vector2(bounds.center.x, bounds.yMax));
            float horizontalTexelsPerUnit = (right.x - left.x) * image.sprite.texture.width / bounds.width;
            float verticalTexelsPerUnit = (top.y - bottom.y) * image.sprite.texture.height / bounds.height;
            Assert.That(horizontalTexelsPerUnit, Is.EqualTo(verticalTexelsPerUnit).Within(0.001f),
                "The arena must cover its rectangle without stretching the painted image.");
        }

        private static Vector2 RenderedUvAt(RenderedGraphicSnapshot mesh, Vector2 point)
        {
            for (int index = 0; index < mesh.Triangles.Length; index += 3)
            {
                int ia = mesh.Triangles[index];
                int ib = mesh.Triangles[index + 1];
                int ic = mesh.Triangles[index + 2];
                Vector2 a = mesh.Vertices[ia];
                Vector2 b = mesh.Vertices[ib];
                Vector2 c = mesh.Vertices[ic];
                Vector2 ab = b - a;
                Vector2 ac = c - a;
                Vector2 ap = point - a;
                float determinant = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(determinant) < 0.00001f) continue;
                float u = (ap.x * ac.y - ap.y * ac.x) / determinant;
                float v = (ab.x * ap.y - ab.y * ap.x) / determinant;
                if (u < -0.0001f || v < -0.0001f || u + v > 1.0001f) continue;
                return mesh.Uvs[ia] * (1f - u - v) + mesh.Uvs[ib] * u + mesh.Uvs[ic] * v;
            }
            Assert.Fail("The rendered arena must cover the sampled ground or boundary point " + point + ".");
            return Vector2.zero;
        }

        private static void AssertVisibleElementAtmosphere(RenderedGraphicSnapshot mesh, MapElement element)
        {
            Assert.That(mesh.Vertices.Length, Is.InRange(12, 12000), "Ambient geometry must be visible and bounded.");
            Assert.That(mesh.Triangles.Length, Is.GreaterThan(6));
            Vector3 total = Vector3.zero;
            float weight = 0f;
            int visible = 0;
            foreach (Color32 color in mesh.Colors)
            {
                if (color.a <= 4) continue;
                visible++;
                float alpha = color.a / 255f;
                total += new Vector3(color.r, color.g, color.b) / 255f * alpha;
                weight += alpha;
            }
            Assert.That(visible, Is.GreaterThan(8), "Atmosphere needs visible colored vertices in each depth layer.");
            Vector3 tint = total / weight;
            if (element == MapElement.Water)
            {
                Assert.That(tint.z, Is.GreaterThan(tint.x + 0.08f), "Water mist and spray must carry a cool blue tint.");
                Assert.That(tint.y, Is.GreaterThan(tint.x));
            }
            else if (element == MapElement.Fire)
            {
                Assert.That(tint.x, Is.GreaterThan(tint.y + 0.2f), "Fire embers and glow must carry a warm tint.");
                Assert.That(tint.y, Is.GreaterThan(tint.z + 0.1f));
            }
            else
            {
                Assert.That(tint.y, Is.GreaterThan(tint.z + 0.08f), "Grass leaves and haze must carry a green and gold tint.");
                Assert.That(tint.x, Is.GreaterThan(tint.z));
            }
        }

        private sealed class RenderedGraphicSnapshot
        {
            public readonly Vector3[] Vertices;
            public readonly Vector2[] Uvs;
            public readonly Color32[] Colors;
            public readonly int[] Triangles;

            public RenderedGraphicSnapshot(Mesh mesh)
            {
                Vertices = mesh != null ? mesh.vertices : Array.Empty<Vector3>();
                Uvs = mesh != null ? mesh.uv : Array.Empty<Vector2>();
                Colors = mesh != null ? mesh.colors32 : Array.Empty<Color32>();
                Triangles = mesh != null ? mesh.triangles : Array.Empty<int>();
            }
        }

        private IEnumerator OpenMap(bool legacyRoute = false)
        {
            if (legacyRoute) SeedLegacyRouteWorld();
            yield return LoadScene(MapPath);
            Assert.That(AppRoot.Instance, Is.Not.Null);
            Assert.That(CurrentMapScreen().CurrentMap, Is.Not.Null,
                "The world must initialize before entering its field. reason=" + AppRoot.Instance.World.LastError +
                "; recovery=" + Resources.FindObjectsOfTypeAll<Button>().Any(button =>
                    button.gameObject.scene == SceneManager.GetActiveScene() && button.name == "Retry Journey Save" && button.gameObject.activeInHierarchy));
            Assert.That(CurrentMapScreen().IsModalOpen, Is.False);
            yield return EnterWorld(CurrentMapScreen().CurrentMap.Id);
        }

        private IEnumerator ReloadExploration()
        {
            yield return LoadScene(MapPath);
            if (CurrentMapScreen().IsWorldSelectionOpen)
                yield return EnterWorld(CurrentMapScreen().CurrentMap.Id);
            Assert.That(CurrentMapScreen().IsFieldOpen, Is.True);
        }

        private IEnumerator EnterWorld(string worldId)
        {
            WorldMapScreen screen = CurrentMapScreen();
            if(screen.IsFieldOpen&&screen.CurrentMap.Id==worldId)yield break;
            Assert.That(screen.IsWorldSelectionOpen, Is.True, "A different world is entered from its selection node.");
            var atlas = SceneComponent<WorldSelectionView>();
            MapDefinition destination = WorldMaps().Single(map => map.Id == worldId);
            WorldSession session = AppRoot.Instance.World;
            Assert.That(session.IsWorldUnlocked(destination), Is.True, session.GetWorldLockedReason(destination));
            // Center through the same authored atlas action as Recenter, away from the overlaid guide panel.
            atlas.FocusRealm(destination);
            atlas.RestoreFocus(destination);
            yield return null;
            Button button = FindButton("WorldNode_" + worldId);
            var hits = new List<RaycastResult>();
            yield return WaitFor(() =>
            {
                Canvas.ForceUpdateCanvases();
                var rect = (RectTransform)button.transform;
                var pointer = new PointerEventData(EventSystem.current)
                { position = RectTransformUtility.WorldToScreenPoint(button.GetComponentInParent<Canvas>().worldCamera,
                    rect.TransformPoint(rect.rect.center)) };
                hits.Clear(); EventSystem.current.RaycastAll(pointer, hits);
                return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button;
            }, "The selected realm node must receive native pointer input: " + worldId);
            yield return Click(button);
            float entryStarted = Time.realtimeSinceStartup;
            float entryUnscaled = Time.unscaledTime;
            int entryFrame = Time.frameCount;
            Func<string> entryState = () => "WORLD_ENTRY target=" + worldId + "; current=" + screen.CurrentMap.Id +
                "; saved=" + session.Progress.CurrentMapId + "; selecting=" + screen.IsSelectingWorld +
                "; field=" + screen.IsFieldOpen + "; atlas=" + screen.IsWorldSelectionOpen +
                "; modal=" + screen.IsModalOpen + "; sessionTravel=" + session.IsTravelling +
                "; active=" + screen.isActiveAndEnabled + "; loading=" + screen.IsLoading +
                "; realtime=" + (Time.realtimeSinceStartup-entryStarted).ToString("F3") +
                "; unscaled=" + (Time.unscaledTime-entryUnscaled).ToString("F3") +
                "; frames=" + (Time.frameCount-entryFrame) + "; scale=" + Time.timeScale +
                "; avatar=" + atlas.AvatarPosition + "; destination=" + atlas.ArrivalPosition(destination) +
                "; reason=" + session.LastError + "; feedback=" + FindText("World Selection Feedback").text;
            TestContext.WriteLine(entryState());
            bool entryReported = false;
            yield return WaitFor(() =>
            {
                bool arrived = !screen.IsSelectingWorld && screen.IsFieldOpen && screen.CurrentMap.Id == worldId;
                if (!entryReported && (arrived || Time.realtimeSinceStartup-entryStarted >= TimeoutSeconds))
                { TestContext.WriteLine(entryState()); entryReported = true; }
                return arrived;
            },
                "The avatar must arrive at the selected world before its exploration field opens.");
            Assert.That(screen.IsWorldSelectionOpen, Is.False);
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.EqualTo(worldId));
            yield return null;
        }

        private IEnumerator EnterElementWorld(MapElement element)
        {
            if (CurrentMapScreen().CurrentMap.Element == element && CurrentMapScreen().IsFieldOpen) yield break;
            MapDefinition destination = WorldMaps().Single(map => map.Element == element);
            // Battle presentation fixtures need a particular biome. Unlock its predecessors through
            // the production completion rules; dedicated selector tests exercise the locked entrance.
            foreach (MapDefinition earlier in WorldMaps().OrderBy(map => map.Element).TakeWhile(map => map != destination))
                CompleteFixtureNode(earlier, earlier.Nodes.Single(node => node.Trigger == NodeTrigger.Boss), new HashSet<string>());
            CurrentMapScreen().OpenWorldSelection();
            yield return null;
            yield return EnterWorld(destination.Id);
        }

        private IEnumerator OpenWorldCompanions()
        {
            if (CurrentMapScreen().IsFieldOpen)
                yield return OpenJourneyWorldSelection();
            yield return Click(FindButton("WorldSelectionCompanionsButton"));
        }

        private static MapDefinition[] WorldMaps() => SceneComponent<WorldSelectionView>()
            .GetComponentsInChildren<WorldSelectionNodeView>(true).Select(node => node.Map)
            .Where(map => map != null).OrderBy(map => map.Element).ToArray();

        private static IEnumerator LoadScene(string path)
        {
            Assert.That(Application.CanStreamedLevelBeLoaded(path), Is.True, "The adventure scene must be enabled: " + path);
            AsyncOperation loading = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null);
            yield return loading;
            yield return WaitForScene(path);
            RecoveryTestClock.FreezeSystemClock(AppRoot.Instance?.World);
        }

        private static IEnumerator WaitForScene(string path)
        {
            // Scene loading can remain asynchronous beyond an interaction deadline.
            // After activation, keep overlay and native-input readiness on their
            // normal 12-second budgets rather than spending the scene-load budget.
            Action<string, float> report = (phase, started) => TestContext.WriteLine(
                "SCENE_TRANSITION phase=" + phase + " target=" + path +
                " actual=" + SceneManager.GetActiveScene().path +
                " loaderVisible=" + GildedLoadingScreen.IsVisible +
                " phaseBudgetSeconds=" + (phase == "activation" ? SceneLoadTimeoutSeconds : TimeoutSeconds) +
                " phaseElapsedSeconds=" + (Time.realtimeSinceStartup - started).ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            float phaseStarted = Time.realtimeSinceStartup;
            bool reported = false;
            yield return WaitFor(() =>
            {
                bool ready = SceneManager.GetActiveScene().path == path;
                if (!reported && (ready || Time.realtimeSinceStartup - phaseStarted >= SceneLoadTimeoutSeconds))
                { report("activation", phaseStarted); reported = true; }
                return ready;
            }, "The requested adventure scene should become active: " + path, SceneLoadTimeoutSeconds);
            phaseStarted = Time.realtimeSinceStartup;
            reported = false;
            yield return WaitFor(() =>
            {
                bool ready = !GildedLoadingScreen.IsVisible;
                if (!reported && (ready || Time.realtimeSinceStartup - phaseStarted >= TimeoutSeconds))
                { report("loader-hidden", phaseStarted); reported = true; }
                return ready;
            }, "The activated adventure scene should finish its loading overlay: " + path);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(path), "Dismissing the loading overlay must retain the requested destination.");
            yield return null;
            yield return WaitFor(() => EventSystem.current != null &&
                EventSystem.current.currentInputModule != null && EventSystem.current.currentInputModule.isActiveAndEnabled,
                "The authored scene should enable its native UI input module.");
            yield return WaitFor(() => Resources.FindObjectsOfTypeAll<CanvasGroup>()
                    .Where(group => group.gameObject.scene == SceneManager.GetActiveScene() &&
                        group.isActiveAndEnabled && group.GetComponent<Canvas>() != null)
                    .All(group => group.alpha >= 0.99f),
                "The visible scene entrance should finish before pointer interaction.");
            yield return null;
        }

        private static IEnumerator WaitForBattleAction()
        {
            yield return WaitFor(() => CurrentBattleScreen().State.IsOver
                    ? FindObject("Battle Result Overlay").activeInHierarchy
                    : FindButton("BattleRetreatButton", false).interactable,
                "The battle action should finish its feedback and enable the next action or result.");
            yield return null;
        }

        private IEnumerator Click(Selectable button, bool requireInteractable = true)
        {
            Assert.That(button.isActiveAndEnabled, Is.True, button.name + " must be visible.");
            if (requireInteractable)
                Assert.That(button.interactable, Is.True, button.name + " must be ready for a pointer click.");
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(_mouse,
                new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position });
            yield return null;
        }

        private IEnumerator Hover(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
            yield return null;
            yield return null;
        }

        private static string WorldNodeStatus(MapDefinition map) => FindButton("WorldNode_" + map.Id)
            .GetComponentsInChildren<Text>(true).Single(text => text.name == "World Node Status").text;

        private static Button NodeButton(MapNodeDefinition node) => FieldNodeButton(node);

        private static Button FindButton(string name, bool requireInteractable = true)
        {
            Button button = FindComponent<Button>(name);
            if (requireInteractable)
                Assert.That(button.isActiveAndEnabled && button.interactable, Is.True, name + " must be ready.");
            return button;
        }

        private static Image FindImage(string name) => FindComponent<Image>(name);
        private static Text FindText(string name) => FindComponent<Text>(name);

        private static T FindComponent<T>(string name) where T : Component
        {
            T component = Resources.FindObjectsOfTypeAll<T>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(component, Is.Not.Null, "The active scene should expose " + name + ".");
            return component;
        }

        private static GameObject FindObject(string name)
        {
            GameObject found = Resources.FindObjectsOfTypeAll<GameObject>().SingleOrDefault(candidate =>
                candidate.scene == SceneManager.GetActiveScene() && candidate.name == name);
            Assert.That(found, Is.Not.Null, "The active scene should expose " + name + ".");
            return found;
        }

        private static WorldMapScreen CurrentMapScreen() => SceneComponent<WorldMapScreen>();
        private static BattleScreen CurrentBattleScreen() => SceneComponent<BattleScreen>();

        private static T SceneComponent<T>() where T : Component
        {
            T component = Resources.FindObjectsOfTypeAll<T>().SingleOrDefault(candidate =>
                candidate.gameObject.scene == SceneManager.GetActiveScene());
            Assert.That(component, Is.Not.Null, "The active scene must own " + typeof(T).Name + ".");
            return component;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message, float timeoutSeconds = TimeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(condition(), Is.True, message);
        }

        private static IEnumerator DestroyAppRoots()
        {
            foreach (AppRoot root in Resources.FindObjectsOfTypeAll<AppRoot>().Where(root =>
                         root.gameObject.scene.IsValid() && root.gameObject.scene.isLoaded))
                Object.Destroy(root.gameObject);
            yield return null;
        }

        private void RestoreBlockedWorldPath()
        {
            Action restore = _restoreBlockedWorldPath; _restoreBlockedWorldPath = null; restore?.Invoke();
        }

        private void DisposeFixture()
        {
            _restoreMotionPreference?.Invoke();_restoreMotionPreference=null;
            RestoreBlockedWorldPath();
            if (_ignoreHostState != null) InputSystem.onEvent -= _ignoreHostState;
            _ignoreHostState = null;
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            _mouse = null;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            _keyboard = null;
            _inputScope?.Dispose();
            _inputScope = null;
            try { _worldFiles?.Dispose(); }
            finally
            {
                _worldFiles = null;
                _profileFiles?.Dispose();
                _profileFiles = null;
            }
        }

        private sealed class BackgroundInputScope : IDisposable
        {
            private readonly InputSettings _settings = InputSystem.settings;
            private readonly InputSettings.BackgroundBehavior _background;
            private readonly InputSettings.EditorInputBehaviorInPlayMode _editorInput;

            public BackgroundInputScope()
            {
                _background = _settings.backgroundBehavior;
                _editorInput = _settings.editorInputBehaviorInPlayMode;
                _settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                _settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }

            public void Dispose()
            {
                _settings.backgroundBehavior = _background;
                _settings.editorInputBehaviorInPlayMode = _editorInput;
            }
        }
    }
}
