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
    /// Teaches the real captured-party controls once a journey owns a second monster. It never changes the party itself:
    /// every step waits for the player to tap the highlighted Codex or Home control, and completed steps are saved.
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
        private readonly Func<Button> _partyAction, _homeReserve;
        private TutorialProgress _progress;
        private Coroutine _run;
        private Button _watched;
        private string _managedId;
        private bool _aborted, _clicked, _skipRequested, _restartStep;

        public bool IsRunning => _run != null;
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
            while (!_aborted && (GildedLoadingScreen.IsVisible || _home == null || !_home.isActiveAndEnabled ||
                _home.IsNavigating || HomeTutorialController.IsRunning || HomeLessonIsStillOwed() || !HasCapturedCompanion()))
                yield return new WaitForSecondsRealtime(PollSeconds);
            if (_aborted) { _run = null; yield break; }
            if (_startDelay > 0f) yield return new WaitForSecondsRealtime(_startDelay);
            var root = AppRoot.Instance;
            if (_sequence == null || _sequence.Steps == null || _sequence.Steps.Length == 0 || root == null)
            { _run = null; yield break; }
            _progress = TutorialProgress.ForJourney(root, TutorialLesson.MonsterManagement, _sequence.Steps.Length);
            if (_progress == null) { _run = null; yield break; }
            if (_dialogue != null) _dialogue.Configure(_sequence);
            _run = StartCoroutine(Run());
        }

        private static bool HomeLessonIsStillOwed()
        {
            var root = AppRoot.Instance;
            return root != null && root.SavedProfile.ShouldOfferHomeTutorial;
        }

        private void Stop()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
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
                yield return WaitUntilStable(TutorialContext.Any);
                if (_aborted) break;
                var step = steps[_progress.CompletedSteps];
                int firstPoint = FirstPointIndex(step);
                for (int i = 0; i < step.Beats.Length && !_aborted; i++)
                {
                    yield return RunBeat(step.Beats[i]);
                    if (_restartStep)
                    {
                        _restartStep = false;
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
            _run = null;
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
            yield return WaitUntilStable(beat.Context);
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
            var root = AppRoot.Instance;
            if (root != null) root.SkipLesson(TutorialLesson.MonsterManagement);
            _aborted = true;
            if (_arrow != null) _arrow.Hide();
        }

        private IEnumerator RunPoint(TutorialBeat beat)
        {
            float unavailable = 0f, offContext = 0f;
            _clicked = false;
            while (!_aborted)
            {
                if (!IsStable()) { HideArrow(); yield return new WaitForSecondsRealtime(PollSeconds); continue; }
                TutorialContext context = CurrentContext();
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
                        if (unavailable >= (_sequence.FallbackSeconds > 0f ? _sequence.FallbackSeconds : 4f))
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
                if (_clicked)
                {
                    _clicked = false;
                    yield return null;
                    if (Met(beat)) break;
                }
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
            HideArrow();
        }

        private bool Met(TutorialBeat beat) =>
            beat.ExpectContext == TutorialContext.Any || CurrentContext() == beat.ExpectContext;

        private bool IsStable() => !GildedLoadingScreen.IsVisible && _home != null && _home.isActiveAndEnabled &&
            !_home.IsNavigating && !HomeTutorialController.IsRunning && _dialogue != null && _dialogue.IsAvailable &&
            (_skipDialog == null || !_skipDialog.IsOpen);

        private IEnumerator WaitUntilStable(TutorialContext required)
        {
            while (!_aborted && (!IsStable() || required != TutorialContext.Any && CurrentContext() != required))
                yield return new WaitForSecondsRealtime(PollSeconds);
        }

        private TutorialContext CurrentContext()
        {
            if (_codex != null && _codex.IsOpen) return _codex.IsDetailOpen ? TutorialContext.CodexDetail : TutorialContext.Codex;
            if (_commerce != null && _commerce.IsOpen)
                return _commerce.PageName == "Inventory" ? TutorialContext.Inventory :
                    _commerce.PageName == "Shop" ? TutorialContext.Shop : TutorialContext.Other;
            return TutorialContext.Home;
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
            if (_arrow != null) _arrow.Hide();
        }

        private void OnTargetClicked() => _clicked = true;

        private bool HasCapturedCompanion()
        {
            var root = AppRoot.Instance;
            if (root == null || root.World == null || string.IsNullOrEmpty(root.SavedProfile.StarterId)) return false;
            var owned = root.World.GetOwnedMonsters(root.SavedProfile.StarterId, Catalog());
            return owned != null && owned.Count > 1;
        }

        private MonsterDefinition[] Catalog()
        {
            return _home != null && _home.MonsterCatalog != null ? _home.MonsterCatalog : FindCatalog();
        }

        private static MonsterDefinition[] FindCatalog()
        {
            // The Home presenter owns the real catalog; a null catalog simply makes the milestone check wait.
            return Array.Empty<MonsterDefinition>();
        }

        private Button ResolvePartyAction()
        {
            if (_codex == null || !_codex.IsOpen || _codex.IsDetailOpen) return null;
            _codex.GetComponentsInChildren(true, _cards);
            Button fallback = null;
            string starter = AppRoot.Instance != null ? AppRoot.Instance.SavedProfile.StarterId : string.Empty;
            foreach (MonsterCodexCard card in _cards)
            {
                if (card == null || !card.gameObject.activeInHierarchy || card.PartyButton == null ||
                    !card.PartyButton.isActiveAndEnabled || !card.PartyButton.IsInteractable()) continue;
                string id = IdFor(card);
                if (!string.IsNullOrEmpty(_managedId) && id == _managedId) return card.PartyButton;
                if (fallback == null && !string.IsNullOrEmpty(id) && id != starter)
                { _managedId = id; fallback = card.PartyButton; }
            }
            return fallback;
        }

        private Button ResolveHomeReserve()
        {
            if (_home == null || !_home.isActiveAndEnabled || _home.IsCollectionOpen) return null;
            MonsterDefinition active = _home.ActiveMonster;
            MonsterRestCard fallback = null;
            foreach (MonsterRestCard card in _home.GetComponentsInChildren<MonsterRestCard>(true))
            {
                var button = card != null ? card.GetComponent<Button>() : null;
                if (button == null || !button.isActiveAndEnabled || !button.IsInteractable() || card.Monster == null || card.Monster == active) continue;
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
