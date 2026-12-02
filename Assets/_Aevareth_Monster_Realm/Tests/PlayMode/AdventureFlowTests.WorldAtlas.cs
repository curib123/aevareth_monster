using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private Action _restoreAtlasPreferences;

        [UnityTest]
        public IEnumerator CurrentAtlasMarkerPulsesAndRespectsReducedMotionAndFlash()
        {
            string motion = AevarethUiPreferences.ReducedMotionKey, flash = AevarethUiPreferences.ReducedFlashKey;
            bool hadMotion = PlayerPrefs.HasKey(motion), hadFlash = PlayerPrefs.HasKey(flash);
            int oldMotion = PlayerPrefs.GetInt(motion), oldFlash = PlayerPrefs.GetInt(flash);
            _restoreAtlasPreferences = () =>
            {
                if (hadMotion) PlayerPrefs.SetInt(motion, oldMotion); else PlayerPrefs.DeleteKey(motion);
                if (hadFlash) PlayerPrefs.SetInt(flash, oldFlash); else PlayerPrefs.DeleteKey(flash);
            };
            PlayerPrefs.SetInt(motion, 0); PlayerPrefs.SetInt(flash, 0);
            yield return LoadScene(MapPath);
            var atlas = SceneComponent<WorldSelectionView>();
            var node = atlas.GetNode(CurrentMapScreen().CurrentMap);
            var glow = node.transform.Find("World Island Visual/World Island Glow").GetComponent<Image>();
            Assert.That(glow.enabled, Is.True, "The playable current world needs visible guidance.");
            float low = 1f, high = 0f, end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                low = Mathf.Min(low, glow.color.a); high = Mathf.Max(high, glow.color.a);
                yield return null;
            }
            Assert.That(high - low, Is.GreaterThan(.04f), "Guidance must visibly pulse over time.");
            foreach (string preference in new[] { motion, flash })
            {
                PlayerPrefs.SetInt(preference, 1);
                yield return null;
                Color still = glow.color; Vector3 scale = glow.rectTransform.localScale;
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(glow.color, Is.EqualTo(still), preference);
                Assert.That(glow.rectTransform.localScale, Is.EqualTo(scale), preference);
                PlayerPrefs.SetInt(preference, 0);
            }
        }

        [UnityTest]
        public IEnumerator AtlasEntryOpensTheAuthoredPlatformAdventureDirectly()
        {
            yield return LoadScene(MapPath);
            var screen = CurrentMapScreen();
            var verdant = FindButton("WorldNode_verdant-reach");
            yield return WaitForAtlasNodePointer(verdant);
            yield return Click(verdant);
            Assert.That(screen.IsWorldSelectionOpen && !screen.IsSelectingWorld, Is.True);
            yield return Click(FindButton("WorldSelectionExploreButton"));
            yield return WaitFor(() => !screen.IsSelectingWorld, "Atlas travel must finish.");
            Assert.That(screen.IsWorldSelectionOpen, Is.False);
            var course = SceneComponent<PlatformerAdventureView>();
            Assert.That(course.gameObject.activeInHierarchy, Is.True, "Atlas entry must open the platformer without a second Walk action.");
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.EqualTo("verdant-reach"));
            Assert.That(Resources.FindObjectsOfTypeAll<MonoBehaviour>().Any(owner => owner != null &&
                owner.gameObject.scene == screen.gameObject.scene && owner.GetType().Name == "AdventureFieldView"), Is.False,
                "The retired top-down adventure must be absent from the saved screen.");
        }

        [UnityTest]
        public IEnumerator AtlasInspectsConvergenceWorldsAndEndlessWithoutWritingProgress() =>
            InspectLockedConvergenceWorlds();

        [UnityTest, Timeout(600000)]
        public IEnumerator UnlockedConvergenceCoursesEnterReenterAndContinueFromHome()
        {
            // Version 22 stored chapter completion at the passage. Migration turns those
            // real receipts into campaign progress before the test opens the Atlas.
            string completions = string.Join(",", RealmAdventureCatalog.Load().Worlds.Where(map => !map.IsEndless)
                .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\""));
            File.WriteAllText(WorldPath, "{\"version\":22,\"completedNodes\":[" + completions + "]}");
            yield return LoadScene(MapPath);
            var loaded = new HashSet<PlatformerAdventureView>();
            foreach (string id in new[] { "psionic-crystal-nexus", "eclipse-eternum", "aevareth-origin-realm" })
            {
                var map = WorldMaps().Single(candidate => candidate.Id == id);
                Assert.That(AppRoot.Instance.World.IsWorldUnlocked(map), Is.True);
                Assert.That(CurrentMapScreen().CanEnterPlatformerWorld(map), Is.True);
                yield return EnterWorld(id);
                if (map.IsEndless)
                {
                    yield return SkipAdventureCinematic("first-visit-" + id);
                    yield return AcknowledgeAdventureGuide("endless-welcome", "Origin reconnects");
                }
                var course = ActiveCampaignCourse();
                Assert.That(loaded.Add(course), Is.True, "Each convergence world loads its own saved course.");
                AssertCampaignCourseBindings(course, map);
                var motor = course.GetComponentInChildren<PlatformerMotor>();
                yield return WaitFor(() => motor.Grounded && CurrentMapScreen().CanProcessPlatformerStory,
                    id + " arrival must settle and release pause input.");
                AssertPassageLanding(course, map, "arrival", firstEntry: true);
                yield return ChooseCampaignDestination(course, "Adventure");
                if (map.IsEndless) yield return AcknowledgeAdventureGuide("endless-atlas", "Adventure Atlas");
                yield return EnterWorld(id);
                Assert.That(ActiveCampaignCourse(), Is.SameAs(course), "Atlas re-entry keeps this world's cached course.");
                yield return WaitFor(() => motor.Grounded && CurrentMapScreen().CanProcessPlatformerStory,
                    id + " re-entry must settle and release pause input.");
                AssertPassageLanding(course, map, "arrival", firstEntry: true);
                yield return ChooseCampaignDestination(course, "Home");
                yield return WaitForScene(HomePath);
                Assert.That(new WorldSession(WorldPath).Progress.CurrentMapId, Is.EqualTo(id));
                yield return Click(FindButton("ExploreButton"));
                yield return WaitForScene(MapPath);
                yield return WaitFor(() => CurrentMapScreen().IsPlatformerOpen && CurrentMapScreen().CurrentMap.Id == id,
                    "Home continues the saved convergence course.", 90f);
                var resumed = ActiveCampaignCourse();
                AssertCampaignCourseBindings(resumed, CurrentMapScreen().CurrentMap);
                var resumedMotor = resumed.GetComponentInChildren<PlatformerMotor>();
                yield return WaitFor(() => resumedMotor.Grounded && CurrentMapScreen().CanProcessPlatformerStory,
                    id + " Home checkpoint must settle and release pause input.");
                AssertPassageLanding(resumed, CurrentMapScreen().CurrentMap, "arrival", firstEntry: true);
                Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(id), Is.EqualTo("arrival"));
                yield return ChooseCampaignDestination(resumed, "Adventure");
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator HomePreservesAnUnsupportedConvergenceCheckpointOnTheAtlas()
        {
            const string id = "eclipse-eternum", checkpoint = "future-unauthored-checkpoint";
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"currentMapId\":\"" + id +
                "\",\"currentNodes\":[{\"mapId\":\"" + id + "\",\"nodeId\":\"" + checkpoint + "\",\"facing\":0}]," +
                "\"completedNodes\":[\"twinfold-confluence/world-passage\",\"psionic-crystal-nexus/campaign-completion\"]}");
            yield return LoadScene(HomePath);
            string saved = File.ReadAllText(WorldPath);
            yield return Click(FindButton("ExploreButton"));
            yield return WaitForScene(MapPath);
            var screen = CurrentMapScreen();
            Assert.That(screen.CurrentMap.Id, Is.EqualTo(id));
            Assert.That(screen.IsWorldSelectionOpen, Is.True);
            Assert.That(screen.IsPlatformerOpen, Is.False);
            Assert.That(screen.CanEnterPlatformerWorld(screen.CurrentMap), Is.False);
            Assert.That(screen.SelectWorld(id), Is.False);
            yield return null;
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(new WorldSession(WorldPath).Progress.GetCurrentNodeId(id), Is.EqualTo(checkpoint));
        }

        private IEnumerator InspectLockedConvergenceWorlds()
        {
            yield return LoadScene(MapPath);
            string saved = File.ReadAllText(WorldPath), profile = File.ReadAllText(ProfilePath);
            var atlas = SceneComponent<WorldSelectionView>();
            var screen = CurrentMapScreen();
            Vector2 avatar = atlas.AvatarPosition;
            var description = FindText("WorldDescription");
            var status = FindText("WorldStatus");
            var previewWell = FindImage("WorldMonsterPortrait0").transform.parent.gameObject;
            var continents = atlas.Scroll.content.GetComponentsInChildren<AtlasContinent>(true);
            foreach (var (id, label) in new[]
            {
                ("psionic-crystal-nexus", "Psychic + Crystal"),
                ("eclipse-eternum", "Light + Dark"),
                ("aevareth-origin-realm", "Origin")
            })
            {
                var map = WorldMaps().Single(candidate => candidate.Id == id);
                atlas.FocusRealm(map);
                var marker = atlas.GetNode(map).Button;
                yield return WaitForAtlasNodePointer(marker);
                yield return Click(marker);

                Assert.That(atlas.InspectedMap, Is.SameAs(map));
                Assert.That(FindText("WorldDescriptionTitle").text, Is.EqualTo(map.DisplayName));
                Assert.That(status.isActiveAndEnabled, Is.True);
                Assert.That(status.text, Does.Contain(label).And.EndWith("Locked"));
                Assert.That(description.isActiveAndEnabled, Is.True);
                Assert.That(description.text, Is.EqualTo(AppRoot.Instance.World.GetWorldLockedReason(map)).And.Not.Empty);
                Assert.That(previewWell.activeInHierarchy, Is.EqualTo((map.EncounterPool ?? Array.Empty<MonsterDefinition>())
                    .Any(monster => monster != null && !monster.IsRetired && monster.Kind == MonsterKind.Wild && monster.Front != null)));
                var continent = continents.Single(candidate => candidate.Map == map);
                Assert.That(continent.Artwork, Is.SameAs(map.MapArt));
                var seal = (Color)typeof(AtlasContinent).GetField("_sealedColor", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(continent);
                Assert.That(continent.GetComponent<Image>().color, Is.EqualTo(seal));
                Assert.That(seal.grayscale, Is.GreaterThan(.45f), "Locked islands retain recognizable artwork.");
                Assert.That(screen.IsWorldSelectionOpen, Is.True);
                Assert.That(screen.IsSelectingWorld || screen.IsPlatformerOpen, Is.False);
                Assert.That(atlas.AvatarPosition, Is.EqualTo(avatar));
            }

            atlas.Inspect(WorldMaps().Single(map => map.Id == "verdant-reach"));
            Assert.That(description.isActiveAndEnabled, Is.True);
            Assert.That(previewWell.activeInHierarchy, Is.True);
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator WorldAtlasCodexPreservesTheManuallyPannedCameraAndZoom()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();
            yield return LoadScene(MapPath);
            var atlas=SceneComponent<WorldSelectionView>();
            atlas.SetCinematic(true);
            atlas.SetCinematic(false);
            foreach(string name in new[]{"Realm Journal Button","WorldSelectionRecenterButton","Atlas Overview","Atlas Current"})
                Assert.That(Resources.FindObjectsOfTypeAll<Button>().Any(button=>button.name==name&&
                    button.gameObject.scene==atlas.gameObject.scene&&button.gameObject.activeInHierarchy),Is.False,
                    name+" must remain hidden after an Atlas cinematic.");
            atlas.SetAtlasZoom(atlas.AtlasMaximumZoom);
            atlas.RestoreCamera(new Vector2(-1450,-180));
            yield return null;
            Vector2 camera=atlas.Scroll.content.anchoredPosition;
            float zoom = atlas.AtlasZoom;
            MapDefinition inspected=atlas.InspectedMap;
            string saved=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            Vector2 avatar=atlas.AvatarPosition;
            yield return Click(FindButton("MonsterCodexButton"));
            Assert.That(CurrentMapScreen().IsModalOpen,Is.True);
            Assert.That(SceneComponent<MonsterCodexView>().IsOpen,Is.True);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"Closing the Codex must restore the same atlas.");
            Assert.That(atlas.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(atlas.AtlasZoom, Is.EqualTo(zoom));
            Assert.That(atlas.InspectedMap,Is.SameAs(inspected));
            Assert.That(atlas.AvatarPosition,Is.EqualTo(avatar));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));

            yield return Click(FindButton("MonsterCodexButton"));
            yield return Click(FindButton("Codex AdventureDockButton"));
            yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"Leaving the Codex by the Adventure dock restores the same atlas.");
            Assert.That(atlas.Scroll.content.anchoredPosition, Is.EqualTo(camera));
            Assert.That(atlas.AtlasZoom, Is.EqualTo(zoom));
            Assert.That(atlas.InspectedMap, Is.SameAs(inspected));
        }

        [UnityTest]
        public IEnumerator WorldAtlasCollectionDetailsReturnToCollectionThenRestoreAtlas()
        {
            yield return LoadScene(MapPath);
            var map=CurrentMapScreen();var atlas=SceneComponent<WorldSelectionView>();
            atlas.RestoreCamera(new Vector2(-1450,-180));yield return null;
            Vector2 camera=atlas.Scroll.content.anchoredPosition;var inspected=atlas.InspectedMap;
            string saved=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            map.OpenCompanions();yield return null;
            var collection=SceneComponent<CompanionCollectionView>();Assert.That(collection.IsOpen,Is.True);
            var row=collection.GetComponentsInChildren<Button>(true).First(button=>button.name.StartsWith("Companion_",StringComparison.Ordinal)&&button.gameObject.activeInHierarchy);
            var details=row.transform.Find("TrainButton").GetComponent<Button>();
            EventSystem.current.SetSelectedGameObject(details.gameObject);details.onClick.Invoke();yield return null;
            var codex=SceneComponent<MonsterCodexView>();
            Assert.That(codex.IsDetailOpen,Is.True);Assert.That(collection.IsOpen,Is.True);
            Assert.That(row.interactable,Is.False);
            codex.Close();yield return null;
            Assert.That(collection.IsOpen,Is.True);Assert.That(row.interactable,Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(details.gameObject));
            collection.Close();yield return null;
            Assert.That(atlas.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(atlas.InspectedMap,Is.SameAs(inspected));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator WorldAtlasNativeDragOverRealmAndTerrainMovesBothAxesWithoutChoosingOrSaving()
        {
            yield return LoadScene(MapPath);
            string initialSave=File.ReadAllText(WorldPath);
            WorldSelectionView atlas=SceneComponent<WorldSelectionView>();
            MapDefinition first=WorldMaps()[0];
            atlas.FocusRealm(first);
            yield return null;
            Vector2 avatar=atlas.AvatarPosition, before=atlas.Scroll.content.anchoredPosition;
            Canvas canvas=atlas.GetComponentInParent<Canvas>();
            Vector2 start=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,atlas.GetNode(first).transform.position);
            yield return DragAtlas(atlas.Scroll,start,new Vector2(-130,-90));
            Vector2 after=atlas.Scroll.content.anchoredPosition;
            Assert.That(Mathf.Abs(after.x-before.x),Is.GreaterThan(20));
            Assert.That(Mathf.Abs(after.y-before.y),Is.GreaterThan(20));
            Assert.That(CurrentMapScreen().IsSelectingWorld,Is.False,"Dragging a realm button must suppress its click.");
            Assert.That(atlas.AvatarPosition,Is.EqualTo(avatar));
            start=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                atlas.Scroll.viewport.TransformPoint(atlas.Scroll.viewport.rect.center));
            yield return DragAtlas(atlas.Scroll,start,new Vector2(-90,70));
            Assert.That(Vector2.Distance(after,atlas.Scroll.content.anchoredPosition),Is.GreaterThan(20));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(initialSave));
            Assert.That(AppRoot.Instance.World.Progress.CurrentMapId,Is.Empty);
            yield return CaptureAtlasIfRequested("atlas-native-pan");
        }

        [UnityTest]
        public IEnumerator WorldAtlasPointerInspectionOfPartiallyVisibleLockedRealmNeverSnapsTheCamera()
        {
            yield return LoadScene(MapPath);
            string initialSave=File.ReadAllText(WorldPath);
            WorldSelectionView atlas=SceneComponent<WorldSelectionView>();
            MapDefinition locked=RealmAdventureCatalog.Load().Worlds[1];
            atlas.FocusRealm(locked);
            Vector2 camera=atlas.Scroll.content.anchoredPosition;
            camera.x=60-atlas.GetNode(locked).Position.x*atlas.Scroll.content.localScale.x;
            atlas.RestoreCamera(camera);
            yield return null;
            camera=atlas.Scroll.content.anchoredPosition;
            yield return Click(FindButton("WorldNode_"+locked.Id));
            Assert.That(atlas.InspectedMap,Is.SameAs(locked));
            Assert.That(atlas.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(CurrentMapScreen().IsSelectingWorld,Is.False);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(initialSave));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WorldUnlockAnimatedRevealFinishesAndReturnsWithoutMovingThePlayer()
        {
            string motion = AevarethUiPreferences.ReducedMotionKey, muted = AevarethUiPreferences.MutedKey;
            string volume = AevarethUiPreferences.WorldSfxVolumeKey;
            bool hadMotion = PlayerPrefs.HasKey(motion), hadMuted = PlayerPrefs.HasKey(muted), hadVolume = PlayerPrefs.HasKey(volume);
            int oldMotion = PlayerPrefs.GetInt(motion), oldMuted = PlayerPrefs.GetInt(muted);
            float oldVolume = PlayerPrefs.GetFloat(volume);
            _restoreAtlasPreferences = () =>
            {
                if (hadMotion) PlayerPrefs.SetInt(motion, oldMotion); else PlayerPrefs.DeleteKey(motion);
                if (hadMuted) PlayerPrefs.SetInt(muted, oldMuted); else PlayerPrefs.DeleteKey(muted);
                if (hadVolume) PlayerPrefs.SetFloat(volume, oldVolume); else PlayerPrefs.DeleteKey(volume);
            };
            PlayerPrefs.SetInt(motion, 0);
            PlayerPrefs.SetInt(muted, 0);
            PlayerPrefs.SetFloat(volume, .4f);
            yield return PrepareLiveWorldUnlock();
            var reveal=SceneComponent<WorldUnlockReveal>();
            var island=FindComponent<Image>("Unlock Continent Artwork");
            var audio = reveal.GetComponent<AudioSource>();
            Assert.That(audio.clip, Is.SameAs(ReadUnlockField<AudioClip>(reveal, "_chargeCue")));
            float authoredVolume = ReadUnlockField<float>(reveal, "_audioVolume");
            float gain = ReadUnlockField<float>(reveal, "_sfxGain");
            Assert.That(audio.volume, Is.EqualTo(authoredVolume * gain * .4f).Within(.001f));
            var target=WorldMaps().Single(map=>map.Id=="terra-crown-badlands");
            var atlasIsland=Resources.FindObjectsOfTypeAll<AtlasContinent>().Single(c=>c.gameObject.scene==SceneManager.GetActiveScene()&&c.Map==target);
            Assert.That(island.enabled,Is.True);
            Assert.That(island.sprite,Is.SameAs(atlasIsland.Artwork),"The reveal must use the selected continent's actual Atlas artwork.");
            var course=SceneComponent<PlatformerAdventureView>();
            Vector3 camera=course.CourseCamera.transform.position;
            Vector2 hero=course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position;
            yield return WaitFor(() => reveal.Progress >= .24f, "The seal must open.");
            Assert.That(audio.clip, Is.SameAs(ReadUnlockField<AudioClip>(reveal, "_sealBreakCue")));
            yield return WaitFor(()=>reveal.Progress>.6f,"The seal must give way to the illuminated realm.");
            Assert.That(audio.clip, Is.SameAs(ReadUnlockField<AudioClip>(reveal, "_resolveCue")));
            Assert.That(FindComponent<RawImage>("Unlock Realm Terrain").color,Is.EqualTo(Color.white));
            Assert.That(island.color,Is.EqualTo(Color.white));
            Assert.That(Vector2.Distance(course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position,hero),Is.LessThan(.001f),
                "The player must remain still throughout the reveal.");
            yield return CaptureAtlasIfRequested("unlock-illuminated");
            yield return WaitFor(()=>!reveal.IsOpen,"The animated reveal must return automatically.");
            yield return null;
            Assert.That(CurrentMapScreen().IsPlatformerOpen,Is.True);
            Assert.That(audio.clip, Is.Null, "Finishing the reveal clears its cue.");
            Assert.That(audio.volume, Is.EqualTo(authoredVolume));
            Assert.That(Vector3.Distance(course.CourseCamera.transform.position,camera),Is.LessThan(.001f));
            Assert.That(Vector2.Distance(course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position,hero),Is.LessThan(.05f));
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockSkipReturnsToTheExactCourseWithoutReplayingTheNotice()
        {
            yield return PrepareLiveWorldUnlock();
            WorldMapScreen screen=CurrentMapScreen();
            var audio = SceneComponent<WorldUnlockReveal>().GetComponent<AudioSource>();
            var course=SceneComponent<PlatformerAdventureView>();
            Vector3 camera=course.CourseCamera.transform.position;
            Vector2 hero=course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position;
            string node=AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id;
            int coins=AppRoot.Instance.World.Progress.Coins;
            Assert.That(Time.timeScale, Is.Zero);
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(Vector2.Distance(course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position,hero),Is.LessThan(.001f),
                "The player must not drift while the reveal is open.");
            yield return CaptureAtlasIfRequested("unlock-sealed");
            yield return Click(FindButton("WorldUnlockSkipButton"));
            yield return null;
            Assert.That(screen.IsPlatformerOpen,Is.True);
            Assert.That(screen.IsWorldSelectionOpen || screen.IsModalOpen,Is.False);
            Assert.That(Vector3.Distance(course.CourseCamera.transform.position,camera),Is.LessThan(.001f));
            Assert.That(Vector2.Distance(course.GetComponentInChildren<PlatformerMotor>().GetComponent<Rigidbody2D>().position,hero),Is.LessThan(.05f));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(audio.clip, Is.Null);
            Assert.That(AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id,Is.EqualTo(node));
            Assert.That(AppRoot.Instance.World.Progress.Coins,Is.EqualTo(coins));
            Assert.That(new WorldSession(WorldPath).PendingWorldUnlock(WorldMaps()),Is.Null);
            yield return CaptureAtlasIfRequested("unlock-returned-field");
            screen.enabled=false; yield return null; screen.enabled=true; yield return null;
            Assert.That(screen.IsWorldUnlockOpen,Is.False);
        }

        [UnityTest]
        public IEnumerator WorldUnlockEscapeConsumesCancelAndLeavesExplorationOpen()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();
            yield return PrepareLiveWorldUnlock();
            var course=SceneComponent<PlatformerAdventureView>();
            Vector3 camera=course.CourseCamera.transform.position;
            yield return PressCollectionKey(Key.Escape);
            yield return null;
            Assert.That(CurrentMapScreen().IsPlatformerOpen,Is.True,"Cancel must dismiss only the reveal.");
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen || CurrentMapScreen().IsWorldUnlockOpen,Is.False);
            Assert.That(Vector3.Distance(course.CourseCamera.transform.position,camera),Is.LessThan(.001f));
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockInterruptedByDisableRemainsPendingAndCanBeSkippedAfterResume()
        {
            yield return PrepareLiveWorldUnlock();
            WorldMapScreen screen=CurrentMapScreen();
            var audio = SceneComponent<WorldUnlockReveal>().GetComponent<AudioSource>();
            MapDefinition pending=AppRoot.Instance.World.PendingWorldUnlock(WorldMaps());
            string saved=File.ReadAllText(WorldPath);
            screen.enabled=false; yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Interrupting the reveal must resume simulation.");
            Assert.That(SceneComponent<WorldUnlockReveal>().IsOpen,Is.False);
            Assert.That(audio.clip, Is.Null);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(new WorldSession(WorldPath).PendingWorldUnlock(WorldMaps()),Is.SameAs(pending));
            screen.enabled=true; yield return null;
            Assert.That(screen.IsWorldUnlockOpen,Is.True);
            yield return Click(FindButton("WorldUnlockSkipButton"));
            Assert.That(screen.IsPlatformerOpen,Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockFailedAcknowledgmentStillReturnsToCourseAndKeepsTheUnlock()
        {
            yield return PrepareLiveWorldUnlock();
            MapDefinition pending=AppRoot.Instance.World.PendingWorldUnlock(WorldMaps());
            string saved=File.ReadAllText(WorldPath);
            File.Delete(WorldPath); Directory.CreateDirectory(WorldPath);
            _restoreBlockedWorldPath=()=> { if(Directory.Exists(WorldPath)) Directory.Delete(WorldPath); File.WriteAllText(WorldPath,saved); };
            yield return Click(FindButton("WorldUnlockSkipButton"));
            Assert.That(CurrentMapScreen().IsPlatformerOpen,Is.True);
            Assert.That(CurrentMapScreen().IsWorldUnlockOpen,Is.False);
            Assert.That(AppRoot.Instance.World.IsWorldUnlocked(pending),Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.SameAs(pending));
            _restoreBlockedWorldPath(); _restoreBlockedWorldPath=null;
            Assert.That(AppRoot.Instance.World.TryAcknowledgeWorldUnlock(pending),Is.True);
        }

        [UnityTest]
        public IEnumerator WorldUnlockReducedMotionMuteAndAutomaticFinishRespectPresentationPreferences()
        {
            string motion=AevarethUiPreferences.ReducedMotionKey, muted=AevarethUiPreferences.MutedKey;
            bool hadMotion=PlayerPrefs.HasKey(motion),hadMuted=PlayerPrefs.HasKey(muted);
            int oldMotion=PlayerPrefs.GetInt(motion),oldMuted=PlayerPrefs.GetInt(muted);
            _restoreAtlasPreferences=()=> {
                if(hadMotion) PlayerPrefs.SetInt(motion,oldMotion); else PlayerPrefs.DeleteKey(motion);
                if(hadMuted) PlayerPrefs.SetInt(muted,oldMuted); else PlayerPrefs.DeleteKey(muted);
            };
            PlayerPrefs.SetInt(motion,1); PlayerPrefs.SetInt(muted,0);
            yield return PrepareLiveWorldUnlock();
            WorldUnlockReveal reveal=SceneComponent<WorldUnlockReveal>();
            var audio = reveal.GetComponent<AudioSource>();
            Assert.That(audio.clip, Is.SameAs(ReadUnlockField<AudioClip>(reveal, "_resolveCue")),
                "Reduced motion starts at the final reveal cue.");
            Assert.That(FindComponent<RawImage>("Unlock Realm Terrain").color,Is.EqualTo(Color.white));
            var island=FindComponent<Image>("Unlock Continent Artwork");
            Assert.That(island.color,Is.EqualTo(Color.white));
            Assert.That(reveal.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1f),"Reduced motion must not fade the screen.");
            Vector3 scale=island.rectTransform.localScale;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(island.rectTransform.localScale,Is.EqualTo(scale),"Reduced motion must keep the artwork still.");
            PlayerPrefs.SetInt(muted, 1);
            yield return WaitFor(() => audio.clip == null, "Muting must clear the active unlock cue.");
            Assert.That(audio.isPlaying, Is.False);
            yield return CaptureAtlasIfRequested("unlock-reduced-motion");
            yield return WaitFor(()=>!reveal.IsOpen,"The reveal must finish on its own without blocking the adventure.");
            yield return null;
            Assert.That(CurrentMapScreen().IsPlatformerOpen,Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        private static T ReadUnlockField<T>(WorldUnlockReveal reveal, string field) =>
            (T)typeof(WorldUnlockReveal).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(reveal);

        private IEnumerator PrepareLiveWorldUnlock()
        {
            // At the level cap, the boss result can be followed by the unlock reveal alone.
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" +
                MonsterGrowth.MaxExperience + "}]}");
            yield return OpenMap(legacyRoute: true);
            var screen = CurrentMapScreen();
            var session = AppRoot.Instance.World;
            var map = screen.CurrentMap;
            var guardian = map.Nodes.Single(node => node.Id == map.GuardianChallengeNodeId);
            var next = WorldMaps().Single(world => world.Id == "terra-crown-badlands");
            yield return CompleteVerdantHuntFixture(map);
            Assert.That(session.IsWorldUnlocked(next), Is.False, "The reveal must follow the Guardian victory.");

            var course = ActiveCampaignCourse();
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>().Single(item => item.Matches(map.Id, guardian.Id));
            Assert.That(point.RestoreCheckpoint(), Is.True, "The Guardian has an authored standing point.");
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            var motor = course.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => motor.Grounded, "The checkpoint must settle on its authored platform before opening the reveal.");
            course.CourseCamera.GetComponent<PlatformerCamera>().SnapToTarget();
            WinCampaignEncounterFixture(map, guardian);
            Assert.That(session.PendingWorldUnlock(WorldMaps()), Is.SameAs(next));
            screen.RefreshAdventurePresentation();
            yield return null;
            Assert.That(screen.IsWorldUnlockOpen,Is.True);
            Assert.That(screen.IsPlatformerOpen, Is.True);
            Assert.That(screen.IsWorldSelectionOpen, Is.False, "The course stays behind the transition.");
            Assert.That(FindButton("WorldUnlockSkipButton").interactable,Is.True,"Skip is available from the first frame.");
            Assert.That(FindObject("Atlas Header").activeInHierarchy,Is.False,"The unlock scene must not compete with atlas headings.");
            Assert.That(FindObject("Atlas Realm Guide").activeInHierarchy,Is.False);
        }

        private IEnumerator DragAtlas(ScrollRect scroll,Vector2 start,Vector2 delta)
        {
            InputSystem.QueueStateEvent(_mouse,new MouseState {position=start}); yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState {position=start}.WithButton(MouseButton.Left)); yield return null;
            for(int i=1;i<=5;i++)
            {
                Vector2 point=start+delta*(i/5f);
                InputSystem.QueueStateEvent(_mouse,new MouseState {position=point,delta=delta/5}.WithButton(MouseButton.Left)); yield return null;
            }
            InputSystem.QueueStateEvent(_mouse,new MouseState {position=start+delta}); yield return null;
            scroll.StopMovement(); yield return null;
        }
        private static IEnumerator CaptureAtlasIfRequested(string name)
        {
            string directory=Environment.GetEnvironmentVariable("AEVARETH_ATLAS_CAPTURE_DIR");
            if(string.IsNullOrEmpty(directory)) yield break;
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,name+".png");
            yield return null;
            ScreenCapture.CaptureScreenshot(path);
            float deadline=Time.realtimeSinceStartup+3;
            while(!File.Exists(path)&&Time.realtimeSinceStartup<deadline) yield return null;
            Assert.That(File.Exists(path),Is.True,"Requested native atlas capture must finish.");
        }
    }
}
