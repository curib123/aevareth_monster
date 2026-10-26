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
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private Action _restoreAtlasPreferences;

        [UnityTest]
        public IEnumerator WorldAtlasJournalPreservesTheManuallyPannedCamera()
        {
            yield return LoadScene(MapPath);
            var atlas=SceneComponent<WorldSelectionView>();
            atlas.RestoreCamera(new Vector2(-1450,-180));
            yield return null;
            Vector2 camera=atlas.Scroll.content.anchoredPosition;
            MapDefinition inspected=atlas.InspectedMap;
            string saved=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            Vector2 avatar=atlas.AvatarPosition;
            yield return Click(FindButton("Realm Journal Button"));
            Assert.That(CurrentMapScreen().IsModalOpen,Is.True);
            Assert.That(SceneComponent<AdventureJournalView>().IsOpen,Is.True);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"Closing the Journal must restore the same atlas.");
            yield return WaitFor(()=>FindButton("Realm Journal Button",false).isActiveAndEnabled&&FindButton("Realm Journal Button",false).IsInteractable(),
                "The Journal's closing-frame guard must restore its native button before focus is checked.");
            Assert.That(atlas.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(atlas.InspectedMap,Is.SameAs(inspected));
            Assert.That(atlas.AvatarPosition,Is.EqualTo(avatar));
            yield return WaitFor(()=>EventSystem.current.currentSelectedGameObject==FindButton("Realm Journal Button").gameObject,
                "Journal close must restore keyboard focus after the closing-frame input guard.");
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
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
            MapDefinition locked=WorldMaps()[1];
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

        [UnityTest]
        public IEnumerator WorldUnlockAnimatedRevealFinishesAndReturnsWithoutMovingThePlayer()
        {
            const string motion="Aevareth.Presentation.ReducedMotion";
            bool existed=PlayerPrefs.HasKey(motion); int previous=PlayerPrefs.GetInt(motion);
            _restoreAtlasPreferences=()=> { if(existed) PlayerPrefs.SetInt(motion,previous); else PlayerPrefs.DeleteKey(motion); };
            PlayerPrefs.SetInt(motion,0);
            yield return PrepareLiveWorldUnlock();
            var reveal=SceneComponent<WorldUnlockReveal>();
            var field=SceneComponent<AdventureFieldView>();
            Vector2 camera=field.Scroll.content.anchoredPosition,hero=field.HeroMapPosition;
            yield return WaitFor(()=>reveal.Progress>.6f,"The seal must give way to the illuminated realm.");
            Assert.That(FindComponent<RawImage>("Unlock Realm Terrain").color,Is.EqualTo(Color.white));
            yield return CaptureAtlasIfRequested("unlock-illuminated");
            yield return WaitFor(()=>!reveal.IsOpen,"The animated reveal must return automatically.");
            yield return null;
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True);
            Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(field.HeroMapPosition,Is.EqualTo(hero));
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockSkipReturnsToTheExactFieldWithoutReplayingTheNotice()
        {
            yield return PrepareLiveWorldUnlock();
            WorldMapScreen screen=CurrentMapScreen();
            AdventureFieldView field=SceneComponent<AdventureFieldView>();
            Vector2 camera=field.Scroll.content.anchoredPosition, hero=field.HeroMapPosition;
            string node=AppRoot.Instance.World.GetCurrentNode(screen.CurrentMap).Id;
            int coins=AppRoot.Instance.World.Progress.Coins;
            yield return CaptureAtlasIfRequested("unlock-sealed");
            yield return Click(FindButton("WorldUnlockSkipButton"));
            yield return null;
            Assert.That(screen.IsFieldOpen,Is.True);
            Assert.That(screen.IsWorldSelectionOpen || screen.IsModalOpen,Is.False);
            Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(field.HeroMapPosition,Is.EqualTo(hero));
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
            var field=SceneComponent<AdventureFieldView>();
            Vector2 camera=field.Scroll.content.anchoredPosition;
            yield return PressCollectionKey(Key.Escape);
            yield return null;
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True,"Cancel must dismiss only the reveal.");
            Assert.That(CurrentMapScreen().IsWorldSelectionOpen || CurrentMapScreen().IsWorldUnlockOpen,Is.False);
            Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(camera));
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockInterruptedByDisableRemainsPendingAndCanBeSkippedAfterResume()
        {
            yield return PrepareLiveWorldUnlock();
            WorldMapScreen screen=CurrentMapScreen();
            MapDefinition pending=AppRoot.Instance.World.PendingWorldUnlock(WorldMaps());
            string saved=File.ReadAllText(WorldPath);
            screen.enabled=false; yield return null;
            Assert.That(SceneComponent<WorldUnlockReveal>().IsOpen,Is.False);
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            Assert.That(new WorldSession(WorldPath).PendingWorldUnlock(WorldMaps()),Is.SameAs(pending));
            screen.enabled=true; yield return null;
            Assert.That(screen.IsWorldUnlockOpen,Is.True);
            yield return Click(FindButton("WorldUnlockSkipButton"));
            Assert.That(screen.IsFieldOpen,Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        [UnityTest]
        public IEnumerator WorldUnlockFailedAcknowledgmentStillReturnsToFieldAndKeepsTheUnlock()
        {
            yield return PrepareLiveWorldUnlock();
            MapDefinition pending=AppRoot.Instance.World.PendingWorldUnlock(WorldMaps());
            string saved=File.ReadAllText(WorldPath);
            File.Delete(WorldPath); Directory.CreateDirectory(WorldPath);
            _restoreBlockedWorldPath=()=> { if(Directory.Exists(WorldPath)) Directory.Delete(WorldPath); File.WriteAllText(WorldPath,saved); };
            yield return Click(FindButton("WorldUnlockSkipButton"));
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True);
            Assert.That(CurrentMapScreen().IsWorldUnlockOpen,Is.False);
            Assert.That(AppRoot.Instance.World.IsWorldUnlocked(pending),Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.SameAs(pending));
            _restoreBlockedWorldPath(); _restoreBlockedWorldPath=null;
            Assert.That(AppRoot.Instance.World.TryAcknowledgeWorldUnlock(pending),Is.True);
        }

        [UnityTest]
        public IEnumerator WorldUnlockReducedMotionMuteAndAutomaticFinishRespectPresentationPreferences()
        {
            const string motion="Aevareth.Presentation.ReducedMotion", muted="Aevareth.Presentation.Muted";
            bool hadMotion=PlayerPrefs.HasKey(motion),hadMuted=PlayerPrefs.HasKey(muted);
            int oldMotion=PlayerPrefs.GetInt(motion),oldMuted=PlayerPrefs.GetInt(muted);
            _restoreAtlasPreferences=()=> {
                if(hadMotion) PlayerPrefs.SetInt(motion,oldMotion); else PlayerPrefs.DeleteKey(motion);
                if(hadMuted) PlayerPrefs.SetInt(muted,oldMuted); else PlayerPrefs.DeleteKey(muted);
            };
            PlayerPrefs.SetInt(motion,1); PlayerPrefs.SetInt(muted,1);
            yield return PrepareLiveWorldUnlock();
            WorldUnlockReveal reveal=SceneComponent<WorldUnlockReveal>();
            Assert.That(FindComponent<RawImage>("Unlock Realm Terrain").color,Is.EqualTo(Color.white));
            Assert.That(reveal.GetComponent<AudioSource>().isPlaying,Is.False);
            yield return CaptureAtlasIfRequested("unlock-reduced-motion");
            yield return WaitFor(()=>!reveal.IsOpen,"The reveal must finish on its own without blocking the adventure.");
            yield return null;
            Assert.That(CurrentMapScreen().IsFieldOpen,Is.True);
            Assert.That(AppRoot.Instance.World.PendingWorldUnlock(WorldMaps()),Is.Null);
        }

        private IEnumerator PrepareLiveWorldUnlock()
        {
            yield return OpenMap(legacyRoute:true);
            WorldMapScreen screen=CurrentMapScreen();
            WorldSession session=AppRoot.Instance.World;
            MapDefinition map=screen.CurrentMap;
            MapNodeDefinition guardian=map.Nodes.Single(n=>n.Trigger==NodeTrigger.Boss);
            CompleteRequirements(map,guardian,new HashSet<string>());
            MoveFixtureToNode(map,guardian);
            yield return ReloadExploration();
            screen=CurrentMapScreen();
            yield return DragMap(SceneComponent<AdventureFieldView>().Scroll,.12f);
            Assert.That(session.VisitNode(map,guardian.Id,0),Is.EqualTo(NodeVisitResult.Battle),session.LastError);
            Assert.That(session.ResolveEncounter(true,false),Is.True,session.LastError);
            Assert.That(session.PendingWorldUnlock(WorldMaps()),Is.Not.Null);
            // The notice fixture starts at a settled view. Resuming interrupted automatic
            // framing is covered separately; it must not look like a cancel-induced camera write.
            var field=SceneComponent<AdventureFieldView>();
            field.EndTravel();field.FocusNode(guardian.Id,true);
            Vector2 settled=field.Scroll.content.anchoredPosition;
            yield return null;
            Assert.That(field.Scroll.content.anchoredPosition,Is.EqualTo(settled),"Settle automatic framing before sealing the unlock notice.");
            screen.enabled=false; yield return null;
            screen.enabled=true; yield return null;
            Assert.That(screen.IsWorldUnlockOpen,Is.True);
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
