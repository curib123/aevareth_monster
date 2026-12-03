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
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator GildedHomeArtworkTrainsNonActiveMonsterAndReopeningDoesNotDuplicateSpending()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();
            File.WriteAllText(WorldPath,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"aquafin\"],\"equippedMonsterIds\":[\"flampio\",\"aquafin\"],\"monsterExperience\":[{\"monsterId\":\"aquafin\",\"experience\":"+MonsterGrowth.ExperienceForLevel(10)+"}],\"monsterHealth\":[{\"monsterId\":\"aquafin\",\"hp\":7}]}");
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();var session=AppRoot.Instance.World;
            var card=Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster!=null&&c.Monster.Id=="aquafin");
            var trainee=card.Monster;int points=session.Progress.GetFreeStatPoints(trainee);
            string profile=File.ReadAllText(ProfilePath);
            Assert.That(card.DetailsButton,Is.Not.Null);
            yield return Click(card.DetailsButton);yield return Click(FindButton("Monster Growth Tab"));
            Assert.That(SceneComponent<MonsterCodexView>().IsDetailOpen,Is.True);
            Assert.That(home.IsCollectionOpen,Is.True);
            Assert.That(home.CollectionView.IsOpen,Is.False,"Training is available directly without the removed Companions page.");
            Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo("flampio"));
            Assert.That(FindButton("ExploreButton",false).interactable,Is.False);
            yield return Click(FindButton("Monster Allocate Hp"));
            Assert.That(session.Progress.GetAllocation("aquafin").Hp,Is.EqualTo(1));
            Assert.That(session.Progress.GetFreeStatPoints(trainee),Is.EqualTo(points-1));
            yield return UiAuditRecorder.Capture("gilded-home-direct-training");
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !home.IsCollectionOpen, "The shared details must finish closing.");
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(card.DetailsButton.gameObject));
            yield return Click(card.DetailsButton);yield return Click(FindButton("Monster Growth Tab"));
            yield return Click(FindButton("Monster Allocate Offence"));
            Assert.That(session.Progress.GetAllocation("aquafin").Total,Is.EqualTo(2));
            Assert.That(session.Progress.GetFreeStatPoints(trainee),Is.EqualTo(points-2));
            SceneComponent<MonsterCodexView>().gameObject.SetActive(false);yield return null;
            Assert.That(home.IsCollectionOpen,Is.False);
            Assert.That(FindButton("ExploreButton").interactable,Is.True);
            Assert.That(session.Progress.ActiveMonsterId,Is.EqualTo("flampio"));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator GildedHomeCardBodySelectsSavedEvolutionWithoutOpeningTraining()
        {
            File.WriteAllText(WorldPath,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"activeMonsterId\":\"flampio\",\"capturedMonsterIds\":[\"aquafin\"],\"equippedMonsterIds\":[\"flampio\",\"aquafin\"],\"monsterExperience\":[{\"monsterId\":\"aquafin\",\"experience\":"+MonsterGrowth.ExperienceForLevel(15)+"}]}");
            yield return LoadScene(HomePath);
            var home=SceneComponent<HomeScreen>();var card=Object.FindObjectsByType<MonsterRestCard>().Single(c=>c.Monster!=null&&c.Monster.Id=="aquafin");
            yield return RevealCurrentHomeCard("aquafin");
            yield return SelectCurrentHomeCardWithPointer("aquafin");
            Assert.That(AppRoot.Instance.World.Progress.ActiveMonsterId,Is.EqualTo("aquafin"));
            Assert.That(home.IsCollectionOpen,Is.False);
            Assert.That(AppRoot.Instance.World.Progress.GetMonsterStage(card.Monster), Is.EqualTo(2));
            Assert.That(FindImage("Starter Portrait").sprite,Is.SameAs(card.Monster.GetFrontForStage(2)));
            Assert.That(FindText("Gilded Hero Level").text,Is.EqualTo("Lv. 15"));
            var dock=Object.FindObjectsByType<CelestialNavigation>().First(n=>n.transform.parent.name=="Hub Safe Area");
            Assert.That(dock.GetComponentsInChildren<Button>().Length,Is.EqualTo(3));
            Assert.That(dock.GetComponentsInChildren<Text>().Select(t=>t.text),Does.Not.Contain("Companions"));
            yield return UiAuditRecorder.Capture("gilded-home-selected-evolution");
        }

        [UnityTest]
        public IEnumerator GildedAtlasCodexAndSettingsRestoreCameraAndKeepBothSavesUnchanged()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(MapPath);
            var screen=CurrentMapScreen();var atlas=SceneComponent<WorldSelectionView>();
            Vector2 camera=atlas.Scroll.content.anchoredPosition;
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var codex=SceneComponent<MonsterCodexView>();Assert.That(codex.IsOpen&&screen.IsModalOpen,Is.True);
            Assert.That(atlas.IsOpen,Is.True);
            yield return UiAuditRecorder.Capture("gilded-atlas-codex");
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !codex.IsOpen, "Escape must close the Codex after its card transition.");
            Assert.That(Vector2.Distance(camera,atlas.Scroll.content.anchoredPosition),Is.LessThan(.1f));
            yield return Click(VisibleGildedSettingsButton());
            var settings=SceneComponent<CommerceHost>();Assert.That(settings.IsOpen&&screen.IsModalOpen,Is.True);
            yield return UiAuditRecorder.Capture("gilded-atlas-settings");
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !settings.IsOpen && !screen.IsModalOpen, "The settings transition must restore the Atlas.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
            Assert.That(Vector2.Distance(camera,atlas.Scroll.content.anchoredPosition),Is.LessThan(.1f));
        }

        private IEnumerator ClickGildedAt(RectTransform rect,Vector2 normalized)
        {
            Canvas.ForceUpdateCanvases();var canvas=rect.GetComponentInParent<Canvas>();
            Vector2 local=rect.rect.min+Vector2.Scale(rect.rect.size,normalized);
            Vector2 position=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(local));
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position}.WithButton(MouseButton.Left));yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
        }

        [UnityTest]
        public IEnumerator KeyboardReachesAtlasSettingsAndCourseJournalWithoutJourneyWrites()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return LoadScene(MapPath);
            var screen=CurrentMapScreen();var atlas=SceneComponent<WorldSelectionView>();
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            yield return NavigateGildedTo(FindButton("MonsterCodexButton"));
            yield return PressCollectionKey(Key.Enter);
            var codex=SceneComponent<MonsterCodexView>();Assert.That(codex.IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !codex.IsOpen, "Escape must close the Codex after its card transition.");
            yield return NavigateGildedTo(VisibleGildedSettingsButton());
            yield return PressCollectionKey(Key.Enter);
            Assert.That(SceneComponent<CommerceHost>().IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !screen.IsModalOpen, "The settings transition must restore Atlas input.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
            yield return NavigateGildedTo(FindButton("WorldNode_"+WorldMaps()[0].Id));
            yield return PressCollectionKey(Key.Enter);
            Assert.That(screen.IsWorldSelectionOpen && !screen.IsSelectingWorld, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(FindButton("WorldSelectionExploreButton").gameObject));
            yield return PressCollectionKey(Key.Enter);
            yield return WaitFor(()=>screen.IsPlatformerOpen&&!screen.IsSelectingWorld,"Keyboard activation of the preview action must enter the field.");
            yield return SkipAdventureCinematic("first-visit-" + screen.CurrentMap.Id);
            var course=SceneComponent<PlatformerAdventureView>();
            var motor=course.GetComponentInChildren<PlatformerMotor>();
            yield return WaitFor(() => screen.CanProcessPlatformerStory && motor.Grounded, "The arrival must settle before opening the course menu.");
            EventSystem.current.SetSelectedGameObject(CoursePauseButton("Pause Button").gameObject);
            yield return null;
            var player=motor.GetComponent<Rigidbody2D>();
            Vector2 hero=player.position;world=File.ReadAllText(WorldPath);
            yield return PressCollectionKey(Key.Enter);
            Assert.That(course.IsPauseOpen, Is.True);
            EventSystem.current.SetSelectedGameObject(CoursePauseButton("Codex").gameObject);
            yield return PressCollectionKey(Key.Enter);Assert.That(SceneComponent<MonsterCodexView>().IsOpen,Is.True);
            yield return PressCollectionKey(Key.Escape);
            yield return WaitFor(() => !SceneComponent<MonsterCodexView>().IsOpen, "Closing the Codex must restore the course.");
            Assert.That(screen.IsPlatformerOpen,Is.True);
            Assert.That(player.position.x,Is.EqualTo(hero.x));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        private static Button VisibleGildedSettingsButton() => Resources.FindObjectsOfTypeAll<Button>().Single(button =>
            button.name == "PresentationSettingsButton" && button.isActiveAndEnabled &&
            button.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        private IEnumerator NavigateGildedTo(Selectable target)
        {
            for(int step=0;step<24;step++)
            {
                var selected=EventSystem.current.currentSelectedGameObject;
                Assert.That(selected,Is.Not.Null,"The owning presenter must establish initial keyboard focus.");
                var start=selected.GetComponent<Selectable>();if(start==target)yield break;
                var queue=new System.Collections.Generic.Queue<Selectable>();
                var paths=new System.Collections.Generic.Dictionary<Selectable,Key>();queue.Enqueue(start);paths[start]=Key.None;
                while(queue.Count>0&&!paths.ContainsKey(target))
                {
                    var current=queue.Dequeue();var n=current.navigation;
                    Selectable[] next={n.selectOnUp,n.selectOnDown,n.selectOnLeft,n.selectOnRight};
                    Key[] keys={Key.UpArrow,Key.DownArrow,Key.LeftArrow,Key.RightArrow};
                    for(int i=0;i<next.Length;i++)if(next[i]!=null&&next[i].IsActive()&&next[i].IsInteractable()&&!paths.ContainsKey(next[i]))
                    {paths[next[i]]=current==start?keys[i]:paths[current];queue.Enqueue(next[i]);}
                }
                Assert.That(paths.ContainsKey(target),Is.True,"No directional route from "+start.name+" to "+target.name);
                yield return PressCollectionKey(paths[target]);
            }
            Assert.Fail("Keyboard navigation did not arrive at "+target.name);
        }
    }
}
