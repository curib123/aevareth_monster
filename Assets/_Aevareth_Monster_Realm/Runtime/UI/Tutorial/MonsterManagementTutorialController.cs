using System;
using System.Collections;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Guides a journey through the real party controls and offers training tips when the related Codex tools are usable.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonsterManagementTutorialController : MonoBehaviour
    {
        private const float PollSeconds = .1f;
        private const string CodexEntryPrefix = "CodexEntry_";

        [SerializeField] private HomeTutorialSequence _sequence;
        [SerializeField] private TutorialDialogueAdapter _dialogue;
        [SerializeField] private TutorialArrowPresenter _arrow;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private CommerceHost _commerce;
        [SerializeField] private MonsterCodexView _codex;
        [SerializeField] private SaveDialog _skipDialog;
        [SerializeField, Min(0f)] private float _startDelay = .8f;

        private readonly List<MonsterCodexCard> _cards = new List<MonsterCodexCard>();
        private readonly List<MonsterRestCard> _reserveCards = new List<MonsterRestCard>();
        private readonly HashSet<string> _shownTips = new HashSet<string>();
        private readonly Func<Button> _partyAction, _homeReserve;
        private TutorialProgress _progress;
        private Coroutine _run;
        private Button _watched;
        private string _managedId;
        private bool _aborted, _clicked, _skipRequested, _restartStep;
        private bool _showingLesson;

        public bool IsRunning => _showingLesson;
        public TutorialProgress Progress => _progress;
        public HomeTutorialSequence Sequence => _sequence;

        public MonsterManagementTutorialController()
        {
            _partyAction = ResolvePartyAction;
            _homeReserve = ResolveHomeReserve;
        }

        private void OnEnable()
        {
            TutorialTargetRegistry.RegisterResolver("codex.partyAction", _partyAction);
            TutorialTargetRegistry.RegisterResolver("home.reserve", _homeReserve);
            _aborted = false;
            _run = StartCoroutine(Boot());
        }

        private void OnDisable()
        {
            TutorialTargetRegistry.UnregisterResolver("codex.partyAction", _partyAction);
            TutorialTargetRegistry.UnregisterResolver("home.reserve", _homeReserve);
            Stop();
        }

        private IEnumerator Boot()
        {
            yield return null;
            var root = AppRoot.Instance;
            if (_sequence == null || _sequence.Steps.Length == 0 || _home == null || _codex == null || root == null ||
                (!root.SavedProfile.ItemTutorialsOffered && !root.SavedProfile.ShouldOfferLesson(TutorialLesson.MonsterManagement)))
            { _run = null; yield break; }

            if (_startDelay > 0f) yield return new WaitForSecondsRealtime(_startDelay);
            bool offeredParty = false;
            while (isActiveAndEnabled && !_home.IsNavigating)
            {
                if (IsStable())
                {
                    var context = CurrentContext();
                    if (!offeredParty && context == TutorialContext.Home && root.SavedProfile.ShouldOfferLesson(TutorialLesson.MonsterManagement) &&
                        HasCapturedCompanion())
                    {
                        offeredParty = true;
                        _progress = TutorialProgress.ForJourney(root, TutorialLesson.MonsterManagement, _sequence.Steps.Length);
                        _showingLesson = true;
                        _dialogue.Configure(_sequence);
                        yield return Run();
                        _showingLesson = false;
                    }
                    else if ((context == TutorialContext.CodexDetail || context == TutorialContext.CodexOwned) &&
                        root.SavedProfile.ItemTutorialsOffered && !_codex.IsChoosingPartyReplacement)
                    {
                        var tip = GetContextualTip(root.World);
                        if (tip != null)
                        {
                            _showingLesson = true;
                            _dialogue.Configure(_sequence);
                            bool acknowledged = false;
                            _dialogue.Show(tip.Beats[0].Lines, PlayerName(), StarterName(), () => acknowledged = true, () => acknowledged = true);
                            while (!acknowledged && _dialogue.IsOpen) yield return null;
                            if (acknowledged)
                            {
                                _dialogue.Hide();
                                _shownTips.Add(tip.Id);
                                if (!root.World.TryAcknowledgeAdventurePresentation(tip.Id))
                                    Debug.LogWarning("This companion tutorial acknowledgement could not be saved.");
                            }
                            _showingLesson = false;
                        }
                    }
                }
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
            _run = null;
        }

        private TutorialStepDefinition GetContextualTip(WorldSession world)
        {
            foreach (var tip in _sequence.ContextualSteps)
            {
                if (tip == null || string.IsNullOrEmpty(tip.Id) || tip.Beats.Length == 0 ||
                    _shownTips.Contains(tip.Id) || world.HasAdventurePresentation(tip.Id)) continue;
                if (tip.Applies == TutorialStepCondition.UnequippedSkillVisible && _codex.IsShowingUnlockedSkill ||
                    tip.Applies == TutorialStepCondition.StatPointsAvailable && _codex.IsShowingStatPoints ||
                    tip.Applies == TutorialStepCondition.WakeActionVisible && _codex.IsShowingWakeAction ||
                    tip.Applies == TutorialStepCondition.FullPartyWithReserves && _codex.IsOwnedLibraryOpen &&
                        _codex.ResultCount > 0 && EquippedCount() == WorldSession.PartyCapacity) return tip;
            }
            return null;
        }

        private void Stop()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            _showingLesson = false;
            Unwatch();
            if (_arrow != null) _arrow.Hide();
            if (_dialogue != null) _dialogue.Hide();
            if (_skipDialog != null && _skipDialog.IsOpen) _skipDialog.Hide();
        }

        private IEnumerator Run()
        {
            var steps = _sequence.Steps;
            while (!_aborted && _progress.CompletedSteps < steps.Length)
            {
                yield return WaitUntilStable();
                if (_aborted) break;
                var step = steps[_progress.CompletedSteps];
                if (step.Beats.Length == 0) { _progress.CompleteStep(); continue; }
                yield return GuideIntoLibrary(step.Beats[0].Context);
                int firstPoint = FirstPointIndex(step);
                for (int i = 0; i < step.Beats.Length && !_aborted; i++)
                {
                    yield return RunBeat(step.Beats[i]);
                    if (_restartStep)
                    {
                        _restartStep = false;
                        yield return GuideIntoLibrary(step.Beats[0].Context);
                        i = Mathf.Max(-1, firstPoint - 1);
                    }
                }
                if (_aborted) break;
                AevarethUiRuntime.PlayCue("sfx_tutorial_step");
                _progress.CompleteStep();
            }
            if (!_aborted)
            {
                _progress.Complete();
                AevarethUiRuntime.PlayCue("sfx_tutorial_complete");
            }
            if (_arrow != null) _arrow.Hide();
        }

        private IEnumerator GuideIntoLibrary(TutorialContext target)
        {
            if (target != TutorialContext.Codex && target != TutorialContext.CodexOwned) yield break;
            if (CurrentContext() == TutorialContext.Home)
                yield return GuideFrom(TutorialContext.Home, TutorialContext.Codex);
            if (target == TutorialContext.CodexOwned && CurrentContext() == TutorialContext.Codex)
                yield return GuideFrom(TutorialContext.Codex, TutorialContext.CodexOwned);
        }

        private IEnumerator GuideFrom(TutorialContext origin, TutorialContext destination)
        {
            foreach (var step in _sequence.Steps)
                foreach (var beat in step.Beats)
                    if (beat.Kind == TutorialBeatKind.Point && beat.Context == origin && beat.ExpectContext == destination)
                    {
                        yield return RunPoint(beat);
                        yield break;
                    }
        }

        private static int FirstPointIndex(TutorialStepDefinition step)
        {
            if (step == null || step.Beats == null) return 0;
            for (int i = 0; i < step.Beats.Length; i++) if (step.Beats[i].Kind == TutorialBeatKind.Point) return i;
            return 0;
        }

        private IEnumerator RunBeat(TutorialBeat beat)
        {
            if (beat == null) yield break;
            if (beat.Kind == TutorialBeatKind.Say) yield return RunSay(beat);
            else yield return RunPoint(beat);
        }

        private IEnumerator RunSay(TutorialBeat beat)
        {
            if (beat.Lines == null || beat.Lines.Length == 0) yield break;
            yield return WaitUntilStable();
            if (_aborted || beat.Context != TutorialContext.Any && CurrentContext() != beat.Context) yield break;
            yield return Speak(beat.Lines);
        }

        private IEnumerator Speak(string[] pages)
        {
            while (!_aborted)
            {
                while (!_aborted && (_dialogue == null || !_dialogue.IsAvailable)) yield return null;
                if (_aborted || _dialogue == null) yield break;
                bool done = false;
                _skipRequested = false;
                if (_arrow != null) _arrow.Hide();
                if (!_dialogue.Show(pages, PlayerName(), StarterName(), () => done = true, () => _skipRequested = true)) yield break;
                while (!done && !_skipRequested && !_aborted && _dialogue.IsOpen) yield return null;
                if (_aborted || done) yield break;
                if (!_skipRequested) { yield return null; continue; }
                _dialogue.Hide();
                yield return ConfirmSkip();
                if (_aborted) yield break;
            }
        }

        private IEnumerator ConfirmSkip()
        {
            int answer = 0;
            if (_skipDialog == null) answer = 1;
            else
            {
                _skipDialog.Show(_sequence.SkipTitle, _sequence.SkipBody, _sequence.SkipYes, () => answer = 1,
                    null, null, _sequence.SkipNo, () => answer = 2);
                while (answer == 0 && _skipDialog.IsOpen && !_aborted) yield return null;
            }
            if (answer != 1) yield break;
            _progress.Skip();
            _aborted = true;
            if (_arrow != null) _arrow.Hide();
        }

        private IEnumerator RunPoint(TutorialBeat beat)
        {
            float unavailable = 0f, offContext = 0f;
            _clicked = false;
            string activeBefore = _home.ActiveMonster?.Id;
            while (!_aborted)
            {
                if (!IsStable()) { HideArrow(); yield return new WaitForSecondsRealtime(PollSeconds); continue; }
                TutorialContext context = CurrentContext();
                if (_clicked)
                {
                    _clicked = false;
                    if (Met(beat, activeBefore)) break;
                }
                if (beat.Expect == TutorialExpectation.None && beat.ExpectContext != TutorialContext.Any &&
                    beat.ExpectContext != beat.Context && context == beat.ExpectContext) break;
                if (beat.Expect == TutorialExpectation.CompanionEquipped && EquippedCount() >= 2) break;
                bool here = beat.Context == TutorialContext.Any || context == beat.Context;
                RectTransform rect = null; Button button = null;
                if (here) TutorialTargetRegistry.TryResolve(beat.TargetIds, out rect, out button);
                if (rect != null)
                {
                    unavailable = offContext = 0f;
                    Watch(button);
                    _arrow.Show(rect);
                }
                else
                {
                    HideArrow();
                    if (here)
                    {
                        offContext = 0f; unavailable += PollSeconds;
                        if (unavailable >= (beat.Optional ? .6f : _sequence.FallbackSeconds))
                        {
                            if (!beat.Optional && !string.IsNullOrEmpty(beat.FallbackLine)) yield return Speak(new[] { beat.FallbackLine });
                            break;
                        }
                    }
                    else if (beat.Optional)
                    {
                        unavailable += PollSeconds;
                        if (unavailable >= .6f) break;
                    }
                    else
                    {
                        unavailable = 0f;
                        offContext = context == TutorialContext.Home ? offContext + PollSeconds : 0f;
                        if (offContext >= (_sequence.FallbackSeconds > 0f ? _sequence.FallbackSeconds : 4f)) { _restartStep = true; break; }
                    }
                }
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
            HideArrow();
        }

        private bool Met(TutorialBeat beat, string activeBefore)
        {
            if (beat.ExpectContext != TutorialContext.Any && CurrentContext() != beat.ExpectContext) return false;
            if (beat.Expect == TutorialExpectation.CompanionEquipped)
                return AppRoot.Instance.World.IsMonsterEquipped(_managedId, AppRoot.Instance.SavedProfile.StarterId, Catalog());
            if (beat.Expect == TutorialExpectation.ActiveCompanionChanged)
                return _home.ActiveMonster != null && _home.ActiveMonster.Id != activeBefore;
            return true;
        }

        private bool IsStable() => !GildedLoadingScreen.IsVisible && _home != null && _home.isActiveAndEnabled &&
            !_home.IsNavigating && !HomeTutorialController.IsRunning && _dialogue != null && _dialogue.IsAvailable &&
            (_skipDialog == null || !_skipDialog.IsOpen);

        private IEnumerator WaitUntilStable()
        {
            while (!_aborted && !IsStable())
                yield return new WaitForSecondsRealtime(PollSeconds);
        }

        private TutorialContext CurrentContext()
        {
            if (_codex != null && _codex.IsOpen)
                return _codex.IsDetailOpen ? TutorialContext.CodexDetail : _codex.IsOwnedLibraryOpen ? TutorialContext.CodexOwned : TutorialContext.Codex;
            if (_commerce != null && _commerce.IsOpen)
                return _commerce.PageName == "Inventory" ? TutorialContext.Inventory :
                    _commerce.PageName == "Shop" ? TutorialContext.Shop : TutorialContext.Other;
            return _home != null && _home.IsCollectionOpen ? TutorialContext.Other : TutorialContext.Home;
        }

        private void Watch(Button button)
        {
            if (_watched == button) return;
            Unwatch();
            _watched = button;
            if (_watched != null) _watched.onClick.AddListener(OnTargetClicked);
        }

        private void Unwatch()
        {
            if (_watched != null) _watched.onClick.RemoveListener(OnTargetClicked);
            _watched = null;
        }

        private void HideArrow()
        {
            Unwatch();
            if (_arrow != null && !HomeTutorialController.IsRunning) _arrow.Hide();
        }

        private void OnTargetClicked() => _clicked = true;

        private bool HasCapturedCompanion()
        {
            var root = AppRoot.Instance;
            if (root == null || root.World == null || string.IsNullOrEmpty(root.SavedProfile.StarterId)) return false;
            var owned = root.World.GetOwnedMonsters(root.SavedProfile.StarterId, Catalog());
            return owned != null && owned.Count > 1;
        }

        private int EquippedCount()
        {
            var root = AppRoot.Instance;
            return root != null ? root.World.GetEquippedMonsters(root.SavedProfile.StarterId, Catalog()).Count : 0;
        }

        private MonsterDefinition[] Catalog() => _home != null ? _home.MonsterCatalog : Array.Empty<MonsterDefinition>();

        private Button ResolvePartyAction()
        {
            var root = AppRoot.Instance;
            if (_codex == null || !_codex.IsOwnedLibraryOpen || root == null) return null;
            var world = root.World;
            string starter = root.SavedProfile.StarterId;
            var equipped = world.GetEquippedMonsters(starter, Catalog());
            _codex.GetComponentsInChildren(true, _cards);
            foreach (MonsterCodexCard card in _cards)
            {
                if (card == null || !card.gameObject.activeInHierarchy || card.PartyButton == null ||
                    !card.PartyButton.isActiveAndEnabled || !card.PartyButton.IsInteractable() ||
                    !TutorialTargetRegistry.IsOnScreen(card.PartyButton.transform as RectTransform)) continue;
                string id = IdFor(card);
                if (string.IsNullOrEmpty(id) || ContainsMonster(equipped, id)) continue;
                _managedId = id;
                return card.PartyButton;
            }
            return null;
        }

        private static bool ContainsMonster(IReadOnlyList<MonsterDefinition> monsters, string id)
        {
            foreach (var monster in monsters) if (monster.Id == id) return true;
            return false;
        }

        private Button ResolveHomeReserve()
        {
            if (_home == null || !_home.isActiveAndEnabled || _home.IsCollectionOpen) return null;
            MonsterDefinition active = _home.ActiveMonster;
            MonsterRestCard fallback = null;
            var root = AppRoot.Instance;
            if (root == null) return null;
            var equipped = root.World.GetEquippedMonsters(root.SavedProfile.StarterId, Catalog());
            _home.GetComponentsInChildren(true, _reserveCards);
            foreach (MonsterRestCard card in _reserveCards)
            {
                var button = card != null ? card.GetComponent<Button>() : null;
                if (button == null || !button.isActiveAndEnabled || !button.IsInteractable() || card.Monster == null || card.Monster == active ||
                    root.World.IsMonsterSleeping(card.Monster) || !ContainsMonster(equipped, card.Monster.Id) ||
                    !TutorialTargetRegistry.IsOnScreen(button.transform as RectTransform)) continue;
                if (!string.IsNullOrEmpty(_managedId) && card.Monster.Id == _managedId) return button;
                fallback ??= card;
            }
            return fallback != null ? fallback.GetComponent<Button>() : null;
        }

        private static string IdFor(MonsterCodexCard card)
        {
            string name = card != null ? card.name : string.Empty;
            return name.StartsWith(CodexEntryPrefix, StringComparison.Ordinal) ? name.Substring(CodexEntryPrefix.Length) : string.Empty;
        }

        private string PlayerName()
        {
            var root = AppRoot.Instance;
            return root != null && !string.IsNullOrEmpty(root.SavedProfile.CharacterName) ? root.SavedProfile.CharacterName : "Wayfarer";
        }

        private string StarterName()
        {
            MonsterDefinition monster = _home != null ? _home.ActiveMonster : null;
            return monster != null && !string.IsNullOrWhiteSpace(monster.DisplayName) ? monster.DisplayName : "your companion";
        }
    }
}
