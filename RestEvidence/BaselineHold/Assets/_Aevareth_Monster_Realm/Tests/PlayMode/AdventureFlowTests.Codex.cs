using System;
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
        private Component CodexView()=>Resources.FindObjectsOfTypeAll<MonoBehaviour>().First(view=>view.GetType().Name=="MonsterCodexView"&&view.gameObject.scene.IsValid());
        private object CodexValue(string name)=>CodexView().GetType().GetProperty(name).GetValue(CodexView());
        [UnityTest] public IEnumerator CodexFiltersAndProducedFormPreviewsLeaveEverySaveUnchanged()
        {
            File.WriteAllText(WorldPath,"{\"version\":10,\"seenMonsterIds\":[\"aquafin\"],\"capturedMonsterIds\":[\"leafkit\"]}");
            yield return LoadScene(HomePath);
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            yield return CaptureSanctuaryCodex("sanctuary-home-native.png");
            yield return Click(FindButton("MonsterCodexButton"));
            Assert.That(CodexValue("IsOpen"),Is.True);Assert.That(CodexValue("ResultCount"),Is.EqualTo(50));
            yield return CaptureSanctuaryCodex("codex-grid-native.png");
            FindComponent<InputField>("CodexSearch").text="  FLAMPIO  ";
            yield return null;
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(1));
            yield return Click(FindButton("CodexEntry_flampio"));
            Assert.That(CodexValue("IsDetailOpen"),Is.True);
            yield return Click(FindButton("CodexForm_2"));
            MonsterDefinition definition=Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(m=>m.Id=="flampio");
            Assert.That(FindComponent<Image>("CodexMonsterArt").sprite,Is.SameAs(definition.GetFrontForLevel(10)));
            yield return Click(FindButton("CodexBackArtButton"));
            Assert.That(FindComponent<Image>("CodexMonsterArt").sprite,Is.SameAs(definition.GetBackForLevel(10)));
            yield return CaptureSanctuaryCodex("codex-form-native.png");
            yield return Click(FindButton("CodexSkillsTab"));
            Assert.That(FindText("CodexDetailBody").text,Does.Contain("reference"));
            yield return CaptureSanctuaryCodex("codex-skills-native.png");
            yield return Click(FindButton("CodexDetailBack"));
            yield return Click(FindButton("CodexCloseButton"));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CodexCancelRestoresExactFarmPanAndNavigationFocus()
        {
            File.WriteAllText(WorldPath,"{\"version\":10,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":5}]}");
            yield return LoadScene(HomePath);
            SanctuaryScreen farm=UnityEngine.Object.FindFirstObjectByType<SanctuaryScreen>();
            farm.Scroll.StopMovement();farm.Scroll.normalizedPosition=new Vector2(.25f,.45f);yield return null;
            Vector2 origin=farm.Scroll.content.anchoredPosition;string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));yield return null;
            Assert.That(farm.Scroll.enabled,Is.False);Assert.That(UnityEngine.Object.FindFirstObjectByType<HomeScreen>().IsCollectionOpen,Is.True);
            farm.Rest();farm.OpenPaddock(0);Assert.That(farm.IsAssignmentOpen,Is.False,"The Codex must block underlying farm actions.");
            yield return Click(FindButton("CodexEntry_aquafin"));
            Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo("Unknown creature"));
            _keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return null;
            Assert.That(CodexValue("IsDetailOpen"),Is.False);Assert.That(CodexValue("IsOpen"),Is.True,"One Cancel must close only the top detail page.");
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return null;
            Assert.That(CodexValue("IsOpen"),Is.False);Assert.That(farm.Scroll.enabled,Is.True);
            Assert.That(Vector2.Distance(origin,farm.Scroll.content.anchoredPosition),Is.LessThan(.1f));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("MonsterCodexButton").gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexPagingReusesCardsAndUnknownNameSearchHasAnHonestEmptyState()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            Func<Button[]> cards=()=>CodexView().GetComponentsInChildren<Button>(true).Where(b=>b.name.StartsWith("CodexEntry_",StringComparison.Ordinal)).ToArray();
            Button[] original=cards();Assert.That(original.Length,Is.EqualTo(9));
            yield return Click(FindButton("CodexNextPage"));Assert.That(cards(),Is.EqualTo(original));
            yield return Click(FindButton("CodexPreviousPage"));
            FindComponent<InputField>("CodexSearch").text="aquafin";yield return null;
            Assert.That(CodexValue("ResultCount"),Is.Zero,"Searching cannot reveal an unknown species name.");
            Assert.That(FindText("CodexEmptyState").gameObject.activeInHierarchy,Is.True);
            yield return CaptureSanctuaryCodex("codex-empty-native.png");
            yield return Click(FindButton("CodexClearSearch"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(50));
            FindComponent<Dropdown>("CodexElementFilter").value=3;yield return null;
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(5));
            FindComponent<Dropdown>("CodexDiscoveryFilter").value=2;yield return null;
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator CodexNativeDropdownConsumesCancelAndSelectsAnElementWithoutClosingTheScreen()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var dropdown=FindComponent<CodexDropdown>("CodexElementFilter");
            yield return ClickCodexControl(dropdown);Assert.That(dropdown.IsOpen,Is.True);
            yield return CaptureSanctuaryCodex("codex-filter-native.png");
            yield return PressCollectionKey(Key.Escape);yield return new WaitForSecondsRealtime(.22f);
            Assert.That(dropdown.IsOpen,Is.False);Assert.That(CodexValue("IsOpen"),Is.True,"Filter Cancel must not also close the parent screen.");
            yield return ClickCodexControl(dropdown);
            Assert.That(dropdown.IsOpen,Is.True,"The element popup must reopen after Cancel.");
            Toggle fire=Resources.FindObjectsOfTypeAll<Toggle>().Single(toggle=>toggle.isActiveAndEnabled&&toggle.GetComponentInChildren<Text>()?.text=="Fire");
            yield return ClickCodexControl(fire);yield return new WaitForSecondsRealtime(.22f);
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(5));Assert.That(dropdown.captionText.text,Is.EqualTo("Fire"));
        }
        [UnityTest] public IEnumerator CodexExternalDisableReleasesHomeAndCanReopenWithoutDuplicateCards()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));CodexView().gameObject.SetActive(false);yield return null;
            Assert.That(UnityEngine.Object.FindFirstObjectByType<HomeScreen>().IsCollectionOpen,Is.False);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<SanctuaryScreen>().Scroll.enabled,Is.True);
            yield return Click(FindButton("MonsterCodexButton"));Assert.That(CodexValue("ResultCount"),Is.EqualTo(50));
            Assert.That(CodexView().GetComponentsInChildren<MonsterCodexCard>(true).Length,Is.EqualTo(9));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexReadingButtonAdvancesOneVisiblePageWithoutSkippingText()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            FindComponent<InputField>("CodexSearch").text="flampio";yield return null;
            yield return Click(FindButton("CodexEntry_flampio"));yield return Click(FindButton("CodexSkillsTab"));
            Canvas.ForceUpdateCanvases();var scroll=FindComponent<ScrollRect>("Codex Reading Area");
            Assert.That(scroll.content.rect.height-scroll.viewport.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            float before=scroll.content.anchoredPosition.y;
            yield return Click(FindButton("CodexReadMore"));
            float advance=scroll.content.anchoredPosition.y-before;
            Assert.That(advance,Is.InRange(scroll.viewport.rect.height*.8f,scroll.viewport.rect.height),"Reading advances at most one viewport, with a small overlap.");
            for(int page=0;page<20&&scroll.verticalNormalizedPosition>.001f;page++)yield return Click(FindButton("CodexReadMore"));
            Assert.That(scroll.verticalNormalizedPosition,Is.LessThan(.001f));
            yield return Click(FindButton("CodexReadMore"));Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(1).Within(.001f));
        }
        [UnityTest] public IEnumerator HomeCollectionCloseImmediatelyRestoresFarmInputBeforeTheNextFrame()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            var home=UnityEngine.Object.FindFirstObjectByType<HomeScreen>();home.OpenCompanions();yield return null;
            Assert.That(FindButton("FarmSpringButton",false).interactable,Is.False);
            home.CloseCompanions();
            Assert.That(FindButton("FarmSpringButton",false).interactable,Is.True,"Closing a Home modal restores the farm synchronously.");
        }
        [UnityTest] public IEnumerator CodexDirectionalFocusStaysInsideItsPageWithoutMovingTheHiddenFarm()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            var farm=UnityEngine.Object.FindFirstObjectByType<SanctuaryScreen>();
            yield return Click(FindButton("MonsterCodexButton"));yield return null;
            Vector2 origin=farm.Scroll.content.anchoredPosition;
            var card=CodexView().GetComponentsInChildren<MonsterCodexCard>(false)[0].Button;
            var directions=new[]{MoveDirection.Right,MoveDirection.Left,MoveDirection.Down,MoveDirection.Up};
            Selectable current=card;
            foreach(var direction in directions)
            {
                EventSystem.current.SetSelectedGameObject(current.gameObject);
                for(int step=0;step<4;step++)
                {
                    var move=new AxisEventData(EventSystem.current){moveDir=direction};
                    ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,move,ExecuteEvents.moveHandler);
                    GameObject selected=EventSystem.current.currentSelectedGameObject;
                    Assert.That(selected!=null&&selected.transform.IsChildOf(CodexView().transform),Is.True,"Directional focus must not choose hidden farm controls.");
                    current=selected.GetComponent<Selectable>();yield return null;
                }
            }
            Assert.That(Vector2.Distance(origin,farm.Scroll.content.anchoredPosition),Is.LessThan(.1f));
        }
        [UnityTest] public IEnumerator CodexSearchEndEditConsumesTheSameFrameCancelBeforeTheParentPollsIt()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));var search=FindComponent<InputField>("CodexSearch");
            yield return ClickCodexControl(search);Assert.That(search.isFocused,Is.True);search.text="flampio";
            _keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.Escape));InputSystem.Update();
            // Native InputField handles text cancellation before the parent LateUpdate. Reproduce that ordering explicitly.
            search.DeactivateInputField();CodexView().SendMessage("LateUpdate");
            Assert.That(CodexValue("IsOpen"),Is.True,"Ending search editing must consume the same Cancel instead of also exiting the journal.");
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return null;
        }
        private IEnumerator ClickCodexControl(Selectable control)
        {
            Canvas.ForceUpdateCanvases();var rect=(RectTransform)control.transform;Canvas canvas=control.GetComponentInParent<Canvas>();
            Vector2 position=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position}.WithButton(MouseButton.Left));yield return null;
            InputSystem.QueueStateEvent(_mouse,new MouseState{position=position});yield return null;
        }
        private static IEnumerator CaptureSanctuaryCodex(string name)
        {
            if(Application.isEditor&&Application.isBatchMode)yield break;
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SANCTUARY_CAPTURE_DIR");if(string.IsNullOrEmpty(directory))yield break;
            Directory.CreateDirectory(directory);yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));yield return null;
        }
    }
}
