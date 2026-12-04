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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {

        [UnityTest]
        public IEnumerator SharedEvolutionViewExplainsLeafkitBonusBeforeTheFormUnlocks()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete));
            yield return LoadScene(HomePath);
            var view = SceneComponent<MonsterCodexView>();
            string savedWorld = File.ReadAllText(WorldPath), savedProfile = File.ReadAllText(ProfilePath);
            yield return Click(FindButton("Companion Nameplate"));
            Assert.That(view.IsDetailOpen, Is.True);
            yield return Click(FindButton("Monster Evolution Tab"));
            var label = FindText("CodexFormLabel");
            Assert.That(label.text, Does.Contain("Stage 1").And.Not.Contain("base max HP"));
            yield return Click(FindButton("CodexForm_2"));
            Assert.That(label.text, Does.Contain("Stage 2").And.Contain("+4% base max HP"));
            Assert.That(FindText("CodexDetailTitle").text, Is.EqualTo("Unknown form"));
            Assert.That(FindImage("CodexMonsterArt").color, Is.EqualTo(Color.black));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(savedWorld));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(savedProfile));
        }

        private const int PublicCodexCount = 122;
        private Touchscreen _scrollTouch;
        private Component CodexView()=>SceneComponent<MonsterCodexView>();
        private object CodexValue(string name)=>CodexView().GetType().GetProperty(name).GetValue(CodexView());
        [UnityTest] public IEnumerator ThreeStagesAppearInHomeAndCodexWithoutChangingProgress()
        {
            string[] ids = { "coilfin", "mosshellet", "glasswing", "sharddrake", "prismotter", "gleamgecko", "coilglass",
                "barkhart", "boughowl", "grovetort", "mossleap", "cedarhare",
                "sapphirlynx", "geodepaw", "facetwing", "quartzdrake", "opalume",
                "circuitbun", "voltsable", "neonraptor", "pulsefin", "bytebell",
                "garnetdrake", "cloudcoil", "verdantwing", "jadeplate", "veildrake" };
            yield return VerifyCodexEvolutionPreviews(ids);
        }

        [UnityTest] public IEnumerator MythveilAndSteelcrestFormsAppearInCodex() =>
            VerifyCodexEvolutionPreviews(new[] { "petalpixie", "auroracorn", "halogryph", "blossomvixen", "bloomhart",
                "cogwyrm", "bronzetalon", "hammerclad", "rivetsnout", "anviljack" });

        [UnityTest] public IEnumerator HybridWorldFormsAppearInCodex() =>
            VerifyCodexEvolutionPreviews(new[] { "rimeflare", "frostmane", "torchfrost", "rimecoil", "snowbrand",
                "prismwyrm", "shrineback", "coralaria", "tidepelt", "finflare", "inkspire",
                "thunderbough", "voltgrove", "sparkbloom", "flashplume", "rootshock",
                "dualtalon", "equinohart", "steamwhisk", "duodawn", "tidegem" });

        [UnityTest] public IEnumerator ConvergenceFormsAppearInCodex() =>
            VerifyCodexEvolutionPreviews(new[] { "psionhart", "nexusfennec", "mindstone", "prismcrest", "thoughtcoil",
                "eclipsedrake", "umbrahale", "duskphinx", "novarook", "mooncoil" });

        [UnityTest] public IEnumerator DivineCodexTabShowsUnseenSilhouettesAndSeenArtWithoutSaveChanges()
        {
            File.WriteAllText(WorldPath,"{\"version\":14,\"activeMonsterId\":\"mosswhisp\","+
                "\"capturedMonsterIds\":[\"mosswhisp\",\"kodorei\"],\"equippedMonsterIds\":[\"mosswhisp\",\"kodorei\"],"+
                "\"seenMonsterIds\":[\"divine-aurorhart\"]}");
            yield return LoadScene(HomePath);
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            yield return Click(FindButton("MonsterCodexButton"));
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));
            var view=(MonsterCodexView)CodexView();
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>().Select(card=>card.name),Is.Empty,
                "The only owned companion is equipped, so it sits in the party strip and the reserves are empty.");
            Assert.That(FindText("Party Capacity").text,Is.EqualTo("1 / 4"));
            yield return Click(FindButton("Divine Monsters"));
            var cards=view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>();
            Assert.That(cards,Has.Length.EqualTo(52));
            Assert.That(FindText("CodexProgress").text,Does.EndWith("/ 52 discovered"));
            var divine=Resources.FindObjectsOfTypeAll<MonsterDefinition>().Where(monster=>monster.Kind==MonsterKind.Divine).ToArray();
            Assert.That(cards.Select(card=>card.name),Is.EquivalentTo(divine.Select(monster=>"CodexEntry_"+monster.Id)));
            var seen = cards.Single(card => card.name == "CodexEntry_divine-aurorhart");
            Assert.That(seen.Art.color, Is.EqualTo(Color.white));
            var silhouette = CommerceUiTheme.Load().DivineSilhouette;
            Assert.That(silhouette, Is.Not.Null);
            Assert.That(seen.Art.material, Is.Not.SameAs(silhouette));
            Assert.That(cards.Where(card => card != seen).All(card => card.Art.color == Color.black && card.Art.sprite != null), Is.True);
            Assert.That(cards.Where(card => card != seen).All(card => card.Art.material == silhouette), Is.True);
            var unseen = cards.First(card => card != seen);
            var first=divine.Single(monster=>unseen.name=="CodexEntry_"+monster.Id);
            yield return Click(unseen.Button);
            Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo(first.DisplayName));
            yield return Click(FindButton("Monster Evolution Tab"));
            Assert.That(view.DetailRoot.GetComponentsInChildren<Button>().Count(button=>button.name.StartsWith("CodexForm_",StringComparison.Ordinal)),Is.EqualTo(3));
            for(int stage=1;stage<=3;stage++)
            {
                yield return ClickCodexForm(stage);
                var portrait=FindComponent<Image>("CodexMonsterArt");
                Assert.That(portrait.sprite,Is.SameAs(first.EvolutionFront[stage-1]));
                Assert.That(portrait.color,Is.EqualTo(Color.black));
                Assert.That(portrait.material, Is.SameAs(silhouette));
                Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo(first.GetFormName(stage)));
            }
            yield return Click(FindButton("CodexDetailBack"));
            Assert.That(view.ResultCount,Is.EqualTo(52));
            yield return Click(FindButton("All Monster Codex"));
            Assert.That(view.ResultCount,Is.EqualTo(PublicCodexCount));
            Assert.That(view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>().All(card => card.Art.material != silhouette), Is.True);
            Assert.That(FindText("CodexProgress").text,Does.Contain("discovered"));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));
            Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }

        private IEnumerator VerifyCodexEvolutionPreviews(string[] ids)
        {
            string captured = string.Join(",", ids.Append("coilfin").Distinct().Select(id => "\"" + id + "\""));
            string experience = string.Join(",", ids.Append("coilfin").Distinct().Select(id => "{\"monsterId\":\"" + id + "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(100) + "}"));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"activeMonsterId\":\"coilfin\",\"capturedMonsterIds\":[" + captured + "],\"monsterExperience\":[" + experience + "]}");
            yield return LoadScene(HomePath);
            var coilfin = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(monster => monster.Id == "coilfin");
            Assert.That(FindComponent<Image>("Starter Portrait").sprite, Is.SameAs(coilfin.EvolutionFront[2]));
            string world = File.ReadAllText(WorldPath), profile = File.ReadAllText(ProfilePath);
            yield return Click(FindButton("MonsterCodexButton"));
            int previews = 0;
            for (int family = 0; family < ids.Length; family++)
            {
                yield return RevealCodexEntry(ids[family]);
                yield return Click(FindButton("CodexEntry_" + ids[family]));
                var monster = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(item => item.Id == ids[family]);
                for (int stage = 1; stage <= MonsterGrowth.MaxEvolutionStage; stage++)
                {
                    yield return ClickCodexForm(stage);
                    var art = FindComponent<Image>("CodexMonsterArt");
                    Assert.That(art.sprite, Is.SameAs(monster.EvolutionFront[stage - 1]), ids[family] + " stage " + stage);
                    Assert.That(art.color, Is.EqualTo(Color.white), "Owned stages retain their visible artwork.");
                    Assert.That(monster.EvolutionBack[stage - 1], Is.SameAs(monster.EvolutionFront[stage - 1]),
                        "Retained forms share their canonical artwork reference.");
                    Assert.That(CodexView().GetComponentsInChildren<Button>().Any(button => button.name == "CodexBackArtButton"), Is.False);
                    previews++;
                }
                Assert.That(CodexView().GetComponentsInChildren<Button>().Count(button =>
                    button.name.StartsWith("CodexForm_", StringComparison.Ordinal)), Is.EqualTo(3));
                if (ids[family] == "coilfin") yield return CaptureSanctuaryCodex("coilfin-stage-3.png");
                yield return Click(FindButton("CodexDetailBack"));
            }
            Assert.That(previews, Is.EqualTo(ids.Length * 3));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(world));
            Assert.That(File.ReadAllText(ProfilePath), Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CodexFullCatalogAndProducedFormPreviewsLeaveEverySaveUnchanged()
        {
            new JourneyProfileStore(ProfilePath).Save(new JourneyProfile("wanderer", "leafkit", "Aelia", 21, JourneyOnboardingStage.Complete));
            File.WriteAllText(WorldPath,"{\"version\":10,\"seenMonsterIds\":[\"aquafin\",\"flampio\"],\"capturedMonsterIds\":[\"leafkit\"]}");yield return LoadScene(HomePath);
            string world=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);yield return CaptureSanctuaryCodex("sanctuary-home-native.png");
            yield return Click(FindButton("MonsterCodexButton"));Assert.That(CodexValue("IsOpen"),Is.True);Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));
            Assert.That(FindComponent<InputField>("CodexSearch").isActiveAndEnabled, Is.True);
            Assert.That(FindButton("CodexFilterToggle").isActiveAndEnabled, Is.True);
            yield return CaptureSanctuaryCodex("codex-grid-native.png");yield return RevealCodexEntry("flampio");yield return Click(FindButton("CodexEntry_flampio"));
            Assert.That(CodexValue("IsDetailOpen"),Is.True);yield return ClickCodexForm(2);
            var definition=Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(m=>m.Id=="flampio");
            Assert.That(FindComponent<Image>("CodexMonsterArt").sprite,Is.SameAs(definition.GetFrontForStage(2)));
            Assert.That(FindComponent<Image>("CodexMonsterArt").color,Is.EqualTo(Color.black));
            Assert.That(CodexView().GetComponentsInChildren<Button>().Any(button=>button.name=="CodexBackArtButton"),Is.False);
            yield return CaptureSanctuaryCodex("codex-form-native.png");
            yield return Click(FindButton("Monster Skills Tab"));
            var skills=FindComponent<ScrollRect>("Codex Skill Library").content.GetComponentsInChildren<SkillCardPanel>().Where(p=>p.name.StartsWith("CodexSkill_",StringComparison.Ordinal));
            Assert.That(skills.Select(p=>p.Skill.Id),Is.EqualTo(SkillLearning.Progression(definition).Select(skill=>skill.Id)));
            yield return CaptureSanctuaryCodex("codex-skills-native.png");yield return Click(FindButton("CodexDetailBack"));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("CodexEntry_flampio").gameObject));
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return PressCollectionKey(Key.Escape);yield return WaitFor(() => !(bool)CodexValue("IsOpen"), "The Codex finishes closing.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(world));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CodexCancelRestoresExactCollectionPanAndNavigationFocus()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");
            yield return LoadScene(HomePath);
            ScrollRect farm=FindObject("Monster Collection").GetComponent<ScrollRect>();
            farm.StopMovement();farm.normalizedPosition=new Vector2(.25f,.45f);yield return null;
            Vector2 origin=farm.content.anchoredPosition;string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));yield return null;
            Assert.That(farm.enabled,Is.False);Assert.That(UnityEngine.Object.FindAnyObjectByType<HomeScreen>().IsCollectionOpen,Is.True);
            Assert.That(FindButton("Rest_flampio", false).interactable, Is.False, "The Codex blocks underlying collection actions.");
            yield return Click(FindButton("CodexEntry_aquafin"));
            Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo("Unknown creature"));
            _keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return null;
            Assert.That(CodexValue("IsDetailOpen"),Is.False);Assert.That(CodexValue("IsOpen"),Is.True,"One Cancel must close only the top detail page.");
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;
            InputSystem.QueueStateEvent(_keyboard,new KeyboardState());yield return null;
            yield return WaitFor(() => !(bool)CodexValue("IsOpen"), "The Codex finishes closing.");Assert.That(farm.enabled,Is.True);
            Assert.That(Vector2.Distance(origin,farm.content.anchoredPosition),Is.LessThan(.1f));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("MonsterCodexButton").gameObject));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexContinuousListReusesCardsAndUnknownEntryKeepsItsIdentityHidden()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath),profile=File.ReadAllText(ProfilePath);
            yield return Click(FindButton("MonsterCodexButton"));
            System.Func<Button[]> cards=()=>CodexView().GetComponentsInChildren<Button>(true).Where(b=>b.name.StartsWith("CodexEntry_",StringComparison.Ordinal)).ToArray();
            Button[] original=cards();Assert.That(original.Length,Is.EqualTo(PublicCodexCount));var list=FindComponent<ScrollRect>("Codex Monster Scroll");list.verticalNormalizedPosition=0;yield return null;
            Assert.That(cards(),Is.EqualTo(original));Assert.That(FindComponent<InputField>("CodexSearch").isActiveAndEnabled,Is.True);
            yield return RevealCodexEntry("aquafin");yield return Click(FindButton("CodexEntry_aquafin"));
            Assert.That(FindText("CodexDetailTitle").text,Is.EqualTo("Unknown creature"));yield return CaptureSanctuaryCodex("codex-unknown-native.png");
            _keyboard=InputSystem.AddDevice<Keyboard>();yield return PressCollectionKey(Key.Escape);
            Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));Assert.That(cards(),Is.EqualTo(original));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));Assert.That(File.ReadAllText(ProfilePath),Is.EqualTo(profile));
        }
        [UnityTest] public IEnumerator CodexFiltersAndEscapeCloseOnlyTheTopPage()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));yield return Click(FindButton("CodexFilterToggle"));
            Assert.That(FindComponent<Dropdown>("CodexElementFilter").isActiveAndEnabled, Is.True);
            Assert.That(FindComponent<Dropdown>("CodexDiscoveryFilter").isActiveAndEnabled, Is.True);
            yield return PressCollectionKey(Key.Escape);
            Assert.That(FindComponent<Dropdown>("CodexElementFilter").gameObject.activeInHierarchy, Is.False);
            yield return RevealCodexEntry("aquafin");yield return Click(FindButton("CodexEntry_aquafin"));Assert.That(CodexValue("IsDetailOpen"),Is.True);
            yield return PressCollectionKey(Key.Escape);Assert.That(CodexValue("IsDetailOpen"),Is.False);Assert.That(CodexValue("IsOpen"),Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("CodexEntry_aquafin").gameObject));
            yield return PressCollectionKey(Key.Escape);yield return WaitFor(() => !(bool)CodexValue("IsOpen"), "The Codex finishes closing.");
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(FindButton("MonsterCodexButton").gameObject));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexExternalDisableReleasesHomeAndCanReopenWithoutDuplicateCards()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));CodexView().gameObject.SetActive(false);yield return null;
            Assert.That(UnityEngine.Object.FindAnyObjectByType<HomeScreen>().IsCollectionOpen,Is.False);
            Assert.That(FindObject("Monster Collection").GetComponent<ScrollRect>().enabled,Is.True);
            yield return Click(FindButton("MonsterCodexButton"));Assert.That(CodexValue("ResultCount"),Is.EqualTo(PublicCodexCount));
            Assert.That(CodexView().GetComponentsInChildren<MonsterCodexCard>(true).Length,Is.EqualTo(PublicCodexCount));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexEndOfListAndSkillFocusRevealAndCancelRestoreExactOffset()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            // Home initializes the existing recovery/save schema before this read-only journey.
            string initializedSave=File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));
            var scroll=FindComponent<ScrollRect>("Codex Monster Scroll");
            Assert.That(scroll.verticalScrollbar,Is.Not.Null,"The authored scrollbar binding is retained.");
            Assert.That(scroll.verticalScrollbar.GetComponentsInChildren<Graphic>(true).All(graphic=>!graphic.enabled&&!graphic.raycastTarget),Is.True,"The Codex scroll indicator remains hidden and cannot intercept dragging.");
            scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=Vector2.down});
            Assert.That(scroll.content.anchoredPosition.y,Is.GreaterThan(0),"Wheel scrolling still moves the Codex list.");
            var last=CodexView().GetComponentsInChildren<MonsterCodexCard>(false).Last();
            EventSystem.current.SetSelectedGameObject(last.Button.gameObject);yield return null;yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(scroll.verticalNormalizedPosition,Is.LessThan(.05f),"Controller focus reveals the final species.");
            Vector2 offset=scroll.content.anchoredPosition;
            yield return Click(last.Button);
            ((MonsterCodexView)CodexView()).BackToLibrary();yield return null;
            Assert.That(Vector2.Distance(offset,scroll.content.anchoredPosition),Is.LessThan(.1f));
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(last.Button.gameObject));
            yield return RevealCodexEntry("flampio");
            yield return Click(FindButton("CodexEntry_flampio"));
            yield return Click(FindButton("Monster Skills Tab"));
            var library=FindComponent<ScrollRect>("Codex Skill Library");
            Assert.That(library.verticalScrollbar,Is.Not.Null,"The authored scrollbar binding is retained.");
            Assert.That(library.verticalScrollbar.GetComponentsInChildren<Graphic>(true).All(graphic=>!graphic.enabled&&!graphic.raycastTarget),Is.True,"The Skills scroll indicator stays hidden after the tab layout runs.");
            library.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=Vector2.down});
            Assert.That(library.content.anchoredPosition.y,Is.GreaterThan(0),"Wheel scrolling still moves the Skills list.");
            var finalSkill=library.content.GetComponentsInChildren<SkillCardPanel>().Last(panel=>panel.name.StartsWith("CodexSkill_",StringComparison.Ordinal)).GetComponent<Selectable>();
            EventSystem.current.SetSelectedGameObject(finalSkill.gameObject);yield return null;yield return null;
            Assert.That(library.verticalNormalizedPosition,Is.LessThan(.02f),"Every catalog skill remains reachable through native focus.");
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(initializedSave));
        }
        [UnityTest] public IEnumerator HomeGrowthCloseImmediatelyRestoresInlineCollectionInputBeforeTheNextFrame()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);string saved=File.ReadAllText(WorldPath);
            var home=SceneComponent<HomeScreen>();AssertRetiredUiUnavailable("CompanionsButton");yield return Click(CurrentVisibleUi<Button>("Companion Nameplate"));
            Assert.That(CurrentHomeCard("flampio").GetComponent<Button>().interactable,Is.False);
            SceneComponent<MonsterCodexView>().Close();
            Assert.That(CurrentHomeCard("flampio").GetComponent<Button>().interactable,Is.True,"Closing direct Growth restores inline input synchronously.");
            Assert.That(home.IsCollectionOpen,Is.False);Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexDirectionalFocusStaysInsideItsPageWithoutMovingTheHiddenCollection()
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");yield return LoadScene(HomePath);
            var farm=FindObject("Monster Collection").GetComponent<ScrollRect>();
            yield return Click(FindButton("MonsterCodexButton"));yield return null;
            Vector2 origin=farm.content.anchoredPosition;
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
            Assert.That(Vector2.Distance(origin,farm.content.anchoredPosition),Is.LessThan(.1f));
        }
        [UnityTest] public IEnumerator CodexSearchAndFiltersUseTheSelectedLibraryWithoutRevealingWildNames()
        {
            File.WriteAllText(WorldPath,"{\"version\":15,\"seenMonsterIds\":[\"leafkit\"]}");
            yield return LoadScene(HomePath);
            string saved = File.ReadAllText(WorldPath);
            yield return Click(FindButton("MonsterCodexButton"));
            var view = (MonsterCodexView)CodexView();
            var search = FindComponent<InputField>("CodexSearch");
            Assert.That(search.isActiveAndEnabled, Is.True);
            search.text = "aquafin";
            Assert.That(view.ResultCount, Is.Zero, "A search cannot reveal an unseen Wild name.");
            // Search matches displayed names, not asset ids.
            search.text = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(m => m.Id == "leafkit").DisplayName;
            Assert.That(view.ResultCount, Is.EqualTo(1));
            yield return Click(FindButton("CodexClearSearch"));
            Assert.That(view.ResultCount, Is.EqualTo(PublicCodexCount));
            yield return Click(FindButton("CodexFilterToggle"));
            var discovery = FindComponent<Dropdown>("CodexDiscoveryFilter");
            discovery.value = (int)CodexDiscovery.Discovered;
            Assert.That(view.ResultCount, Is.EqualTo(2), "The starter and observed Wild family are visible.");
            yield return Click(FindButton("Captured Equipped Monsters"));
            Assert.That(search.isActiveAndEnabled, Is.True);
            Assert.That(FindComponent<Dropdown>("CodexElementFilter").isActiveAndEnabled, Is.True);
            Assert.That(discovery.gameObject.activeInHierarchy, Is.False);
            yield return Click(FindButton("Divine Monsters"));
            Assert.That(discovery.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.ResultCount, Is.EqualTo(52));
            string divine = view.LibraryRoot.GetComponentsInChildren<MonsterCodexCard>()[0].name;
            search.text = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(m => "CodexEntry_" + m.Id == divine).DisplayName;
            Assert.That(view.ResultCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
        }
        [UnityTest] public IEnumerator CodexPointerPressDoesNotRevealFocusDuringMouseInteraction() => PointerFocusDoesNotInterruptScroll(false);
        [UnityTest] public IEnumerator CodexPointerPressDoesNotRevealFocusDuringTouchInteraction() => PointerFocusDoesNotInterruptScroll(true);

        [UnityTest] public IEnumerator CodexMouseDragOnAnInteractiveCardScrollsWithoutOpeningIt() => DragCodexCardWithoutOpening(false);
        [UnityTest] public IEnumerator CodexTouchDragOnAnInteractiveCardScrollsWithoutOpeningIt() => DragCodexCardWithoutOpening(true);

        private IEnumerator DragCodexCardWithoutOpening(bool touch)
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var scroll=FindComponent<ScrollRect>("Codex Monster Scroll");
            scroll.StopMovement();scroll.verticalNormalizedPosition=.65f;Canvas.ForceUpdateCanvases();yield return null;
            var canvas=scroll.GetComponentInParent<Canvas>();
            var viewportCorners=new Vector3[4];scroll.viewport.GetWorldCorners(viewportCorners);
            Vector2 viewMin=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,viewportCorners[0]);
            Vector2 viewMax=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,viewportCorners[2]);
            Vector2 start=default;bool found=false;
            foreach(var card in CodexView().GetComponentsInChildren<MonsterCodexCard>(false))
            {
                var corners=new Vector3[4];((RectTransform)card.transform).GetWorldCorners(corners);
                Vector2 low=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,corners[0]);
                Vector2 high=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,corners[2]);
                float left=Mathf.Max(low.x,viewMin.x),right=Mathf.Min(high.x,viewMax.x);
                float bottom=Mathf.Max(low.y,viewMin.y),top=Mathf.Min(high.y,viewMax.y);
                if(right-left<10||top-bottom<10)continue;
                var point=new Vector2((left+right)*.5f,(bottom+top)*.5f);
                if(viewMax.y-point.y<30)continue;
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
                if(hits.Count==0||ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)!=card.Button.gameObject)continue;
                start=point;found=true;break;
            }
            Assert.That(found,Is.True,"An interactive card must be reachable through the actual UI raycaster.");
            Vector2 end=start+Vector2.up*Mathf.Min(120,viewMax.y-start.y-5);
            if(touch)_scrollTouch=InputSystem.AddDevice<Touchscreen>();
            else { InputSystem.QueueStateEvent(_mouse,new MouseState{position=start});yield return null; }
            scroll.StopMovement();float before=scroll.content.anchoredPosition.y;
            if(touch)InputSystem.QueueStateEvent(_scrollTouch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Began,position=start});
            else InputSystem.QueueStateEvent(_mouse,new MouseState{position=start}.WithButton(MouseButton.Left));
            yield return null;
            for(int i=1;i<=4;i++)
            {
                Vector2 position=Vector2.Lerp(start,end,i/4f);
                if(touch)InputSystem.QueueStateEvent(_scrollTouch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Moved,position=position});
                else InputSystem.QueueStateEvent(_mouse,new MouseState{position=position}.WithButton(MouseButton.Left));
                yield return null;
            }
            if(touch)InputSystem.QueueStateEvent(_scrollTouch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Ended,position=end});
            else InputSystem.QueueStateEvent(_mouse,new MouseState{position=end});
            yield return null;
            Assert.That(scroll.content.anchoredPosition.y,Is.GreaterThan(before+2),"Dragging an interactive row must scroll the list.");
            Assert.That(CodexValue("IsDetailOpen"),Is.False,"A swipe must not open the card it started on.");
        }

        private IEnumerator PointerFocusDoesNotInterruptScroll(bool touch)
        {
            File.WriteAllText(WorldPath,"{\"version\":10}");
            yield return LoadScene(HomePath);
            yield return Click(FindButton("MonsterCodexButton"));
            var scroll=FindComponent<ScrollRect>("Codex Monster Scroll");
            var cards=CodexView().GetComponentsInChildren<MonsterCodexCard>(false);
            Assert.That(cards.Length,Is.GreaterThan(1));
            scroll.StopMovement();scroll.verticalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();yield return null;
            var point=new Vector2(-20,-20);
            if(touch)
            {
                _scrollTouch=InputSystem.AddDevice<Touchscreen>();
                InputSystem.QueueStateEvent(_scrollTouch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Began,position=point});
            }
            else InputSystem.QueueStateEvent(_mouse,new MouseState{position=point}.WithButton(MouseButton.Left));
            yield return null;
            scroll.StopMovement();scroll.verticalNormalizedPosition=.5f;Canvas.ForceUpdateCanvases();
            float offset=scroll.content.anchoredPosition.y;
            EventSystem.current.SetSelectedGameObject(cards.Last().Button.gameObject);
            yield return null;
            Assert.That(scroll.content.anchoredPosition.y,Is.EqualTo(offset).Within(.5f),"Pointer-driven focus must not jump the list while a swipe is beginning.");
            if(touch)InputSystem.QueueStateEvent(_scrollTouch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Ended,position=point});
            else InputSystem.QueueStateEvent(_mouse,new MouseState{position=point});
            yield return null;
            EventSystem.current.SetSelectedGameObject(cards.First().Button.gameObject);
            yield return null;
            Assert.That(scroll.verticalNormalizedPosition,Is.GreaterThan(.95f),"Non-pointer focus must still reveal an off-screen card.");
        }

        private static IEnumerator RevealCodexEntry(string id)
        {EventSystem.current.SetSelectedGameObject(FindButton("CodexEntry_"+id).gameObject);yield return null;yield return null;Canvas.ForceUpdateCanvases();}
        private IEnumerator ClickCodexForm(int stage)
        {
            if (!FindObject("CodexForm_" + stage).activeInHierarchy) yield return Click(FindButton("Monster Evolution Tab"));
            var button = FindButton("CodexForm_" + stage);
            var scroll = button.GetComponentInParent<ScrollRect>();
            Assert.That(scroll, Is.Not.Null);
            Canvas.ForceUpdateCanvases();
            var viewport = scroll.viewport;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, button.transform);
            float travel = scroll.content.rect.height - viewport.rect.height;
            scroll.StopMovement();
            if (travel > 0f)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                    (bounds.center.y - viewport.rect.center.y) / travel);
            yield return null;
            yield return Click(button);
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
            yield return UiAuditRecorder.Capture(name);
            if(Application.isEditor&&Application.isBatchMode)yield break;
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SANCTUARY_CAPTURE_DIR");if(string.IsNullOrEmpty(directory))yield break;
            Directory.CreateDirectory(directory);yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));yield return null;
        }
    }
}
