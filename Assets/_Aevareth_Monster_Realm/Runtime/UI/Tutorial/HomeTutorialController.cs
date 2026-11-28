using System;
using System.Collections;
using System.Collections.Generic;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Runs the interactive Home tutorial: dialogue, then a blinking arrow on the real control, then the player's own tap.
    /// It reads game state and listens to the real buttons; it never clicks for the player and never changes gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HomeTutorialController : MonoBehaviour
    {
        private const float PollSeconds = .1f;

        [SerializeField] private HomeTutorialSequence _sequence;
        [SerializeField] private TutorialDialogueAdapter _dialogue;
        [SerializeField] private TutorialArrowPresenter _arrow;
        [SerializeField] private HomeScreen _home;
        [SerializeField] private CommerceHost _commerce;
        [SerializeField] private MonsterCodexView _codex;
        [SerializeField] private SaveDialog _skipDialog;
        [SerializeField, Min(0)] private float _startDelay = .8f;

        private static HomeTutorialController _active;
        private readonly List<MonsterCodexCard> _cards = new List<MonsterCodexCard>();
        private readonly Func<Button> _codexEntry, _inventoryPrism, _shopProduct;
        private TutorialProgress _progress;
        private Coroutine _run;
        private Button _watched;
        private bool _clicked, _aborted, _awaitingNavigation, _finishedByNavigation, _restartStep, _skipRequested;
        private bool _subscribed;

        public static bool IsRunning => _active != null && _active._run != null;
        public bool IsActive => _run != null;
        public TutorialProgress Progress => _progress;
        public HomeTutorialSequence Sequence => _sequence;
        public TutorialArrowPresenter Arrow => _arrow;

        public HomeTutorialController()
        {
            _codexEntry = ResolveCodexEntry;
            _inventoryPrism = () => ResolveRow("CommerceItem_", "prism");
            _shopProduct = () => ResolveRow("CommerceItem_", null) ?? ResolveRow("ShopMonster_", null);
        }

        private void OnEnable()
        {
            // Only one tutorial controller may exist; a duplicate disables itself and does nothing.
            if (_active != null && _active != this) { enabled = false; return; }
            _active = this;
            Subscribe();
            if (_dialogue != null) _dialogue.Configure(_sequence);
            _run = StartCoroutine(Boot());
        }

        private void OnDisable()
        {
            if (_active == this) _active = null;
            Stop();
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            if (_home != null) _home.NavigationStarted += OnNavigationStarted;
            TutorialTargetRegistry.RegisterResolver("codex.entry", _codexEntry);
            TutorialTargetRegistry.RegisterResolver("inventory.prism", _inventoryPrism);
            TutorialTargetRegistry.RegisterResolver("shop.product", _shopProduct);
            HomeTutorialLauncher.Attach(Replay);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            if (_home != null) _home.NavigationStarted -= OnNavigationStarted;
            TutorialTargetRegistry.UnregisterResolver("codex.entry", _codexEntry);
            TutorialTargetRegistry.UnregisterResolver("inventory.prism", _inventoryPrism);
            TutorialTargetRegistry.UnregisterResolver("shop.product", _shopProduct);
            HomeTutorialLauncher.Detach(Replay);
        }

        // Starts a resumed journey tutorial, a replay requested from another screen, or nothing.
        private IEnumerator Boot()
        {
            yield return null;
            while (GildedLoadingScreen.IsVisible || _home == null || !_home.isActiveAndEnabled || _home.IsNavigating) yield return null;
            yield return new WaitForSecondsRealtime(_startDelay);
            _run = null;
            var root = AppRoot.Instance;
            if (_sequence == null || _sequence.Steps == null || _sequence.Steps.Length == 0 || root == null) yield break;
            if (HomeTutorialLauncher.ReplayPending)
            {
                HomeTutorialLauncher.ReplayPending = false;
                Replay();
                yield break;
            }
            var journey = TutorialProgress.ForJourney(root, _sequence.Steps.Length);
            if (journey != null) Begin(journey);
        }

        /// <summary>Settings &gt; Help &gt; Replay. Resumes the real tutorial when one is still owed; otherwise replays without saving.</summary>
        public bool Replay()
        {
            if (!isActiveAndEnabled || _sequence == null || _sequence.Steps.Length == 0) return false;
            if (_run != null && _progress != null && !_aborted) return true;
            var root = AppRoot.Instance;
            var progress = TutorialProgress.ForJourney(root, _sequence.Steps.Length) ?? TutorialProgress.ForReplay(_sequence.Steps.Length);
            Begin(progress);
            return true;
        }

        private void Begin(TutorialProgress progress)
        {
            Stop();
            if (_dialogue != null) _dialogue.Configure(_sequence);
            _progress = progress; _aborted = _finishedByNavigation = _skipRequested = _restartStep = false;
            _run = StartCoroutine(Run());
        }

        private void Stop()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            Unwatch();
            _awaitingNavigation = false;
            if (_arrow != null) _arrow.Hide();
            if (_dialogue != null) _dialogue.Hide();
            if (_skipDialog != null && _skipDialog.IsOpen) _skipDialog.Hide();
        }

        private IEnumerator Run()
        {
            var steps = _sequence.Steps;
            while (!_aborted && _progress.CompletedSteps < steps.Length)
            {
                yield return WaitUntilStable(TutorialContext.Home);
                var step = steps[_progress.CompletedSteps];
                if (step.Applies == TutorialStepCondition.OnlyWhileMonsterSleeping && !_home.IsActiveMonsterSleeping)
                {
                    _progress.CompleteStep();
                    continue;
                }
                int firstPoint = FirstPointIndex(step);
                for (int i = 0; i < step.Beats.Length && !_aborted && !_finishedByNavigation; i++)
                {
                    yield return RunBeat(step.Beats[i]);
                    if (_restartStep)
                    {
                        // The player left the lesson's screen; resume at its first guided tap rather than replaying the talk.
                        _restartStep = false;
                        i = Mathf.Max(-1, firstPoint - 1);
                    }
                }
                if (_aborted || _finishedByNavigation) break;
                AevarethUiRuntime.PlayCue("sfx_tutorial_step");
                _progress.CompleteStep();
            }
            if (_aborted) { _run = null; yield break; }
            if (!_finishedByNavigation)
            {
                _progress.Complete();
                AevarethUiRuntime.PlayCue("sfx_tutorial_complete");
            }
            if (_arrow != null) _arrow.Hide();
            _run = null;
        }

        private static int FirstPointIndex(TutorialStepDefinition step)
        {
            for (int i = 0; i < step.Beats.Length; i++) if (step.Beats[i].Kind == TutorialBeatKind.Point) return i;
            return 0;
        }

        private IEnumerator RunBeat(TutorialBeat beat)
        {
            if (beat.Kind == TutorialBeatKind.Say) yield return RunSay(beat);
            else yield return RunPoint(beat);
        }

        // -------- Dialogue --------

        private IEnumerator RunSay(TutorialBeat beat)
        {
            if (beat.Lines == null || beat.Lines.Length == 0) yield break;
            if (beat.Context == TutorialContext.Home) yield return WaitUntilStable(TutorialContext.Home);
            else
            {
                yield return WaitUntilStable(TutorialContext.Any);
                // Explanations only make sense where they apply; otherwise the beat is skipped, never faked.
                if (beat.Context != TutorialContext.Any && CurrentContext() != beat.Context) yield break;
            }
            yield return Speak(beat.Lines);
        }

        private IEnumerator Speak(string[] pages)
        {
            while (!_aborted)
            {
                bool done = false;
                _skipRequested = false;
                if (_arrow != null) _arrow.Hide();
                if (!_dialogue.Show(pages, PlayerName(), StarterName(), () => done = true, () => _skipRequested = true)) yield break;
                while (!done && !_skipRequested && !_aborted && _dialogue.IsOpen) yield return null;
                if (_aborted || done) yield break;
                if (!_skipRequested) { yield return null; continue; }   // closed externally: present the lines again
                _dialogue.Hide();
                yield return ConfirmSkip();
                if (_aborted) yield break;
            }
        }

        private IEnumerator ConfirmSkip()
        {
            int answer = 0;   // 1 = yes, 2 = no
            if (_skipDialog == null) { answer = 1; }
            else
            {
                _skipDialog.Show(_sequence.SkipTitle, _sequence.SkipBody, _sequence.SkipYes, () => answer = 1,
                    null, null, _sequence.SkipNo, () => answer = 2);
                while (answer == 0 && _skipDialog.IsOpen) yield return null;
            }
            if (answer == 1)
            {
                // Persist only after the player confirms, then hand normal Home input straight back.
                _progress.Skip();
                _aborted = true;
                if (_arrow != null) _arrow.Hide();
            }
        }

        // -------- Guidance --------

        private IEnumerator RunPoint(TutorialBeat beat)
        {
            bool startedSleeping = _home.IsActiveMonsterSleeping;
            float unavailable = 0f, offContext = 0f;
            _clicked = false;
            _awaitingNavigation = beat.Expect == TutorialExpectation.NavigationStarted;
            while (!_aborted && !_finishedByNavigation)
            {
                if (!IsStable()) { HideArrow(); yield return new WaitForSecondsRealtime(PollSeconds); continue; }
                var context = CurrentContext();
                if (beat.Expect == TutorialExpectation.None && beat.ExpectContext != TutorialContext.Any &&
                    beat.ExpectContext != beat.Context && context == beat.ExpectContext) break;
                bool here = beat.Context == TutorialContext.Any || context == beat.Context;
                RectTransform rect = null; Button button = null;
                if (here) TutorialTargetRegistry.TryResolve(beat.TargetIds, out rect, out button);
                if (here && (beat.Expect == TutorialExpectation.MonsterAwake && !_home.IsActiveMonsterSleeping ||
                    IsRecoveryActionUnavailable(beat))) break;
                if (rect != null)
                {
                    unavailable = offContext = 0f;
                    Watch(button);
                    _arrow.Show(rect, beat.PreferArrowFromLeft);
                }
                else
                {
                    HideArrow();
                    if (here)
                    {
                        offContext = 0f;
                        unavailable += PollSeconds;
                        // Optional highlights vanish quickly; required ones give a safe continuation instead of a dead end.
                        if (unavailable >= (beat.Optional ? .6f : _sequence.FallbackSeconds))
                        {
                            if (!beat.Optional && !string.IsNullOrEmpty(beat.FallbackLine)) yield return Speak(new[] { beat.FallbackLine });
                            break;
                        }
                    }
                    else if (beat.Optional)
                    {
                        // An optional highlight for a screen the player is not on simply does not apply.
                        unavailable += PollSeconds;
                        if (unavailable >= .6f) break;
                    }
                    else
                    {
                        unavailable = 0f;
                        // Back on Home while the lesson needs a screen that is now closed: replay the step's first tap.
                        offContext = context == TutorialContext.Home ? offContext + PollSeconds : 0f;
                        if (offContext >= _sequence.FallbackSeconds) { _restartStep = true; break; }
                    }
                }
                if (_clicked)
                {
                    _clicked = false;
                    bool met = false;
                    for (float waited = 0f; waited < .75f && !_aborted; waited += Time.unscaledDeltaTime)
                    {
                        yield return null;
                        if (Met(beat, startedSleeping)) { met = true; break; }
                    }
                    if (met || _finishedByNavigation)
                    {
                        if (!_finishedByNavigation) AevarethUiRuntime.PlayCue("sfx_tutorial_target");
                        break;
                    }
                }
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
            _awaitingNavigation = false;
            HideArrow();
        }

        private bool IsRecoveryActionUnavailable(TutorialBeat beat)
        {
            if (beat.Expect != TutorialExpectation.MonsterSleepChanged && beat.Expect != TutorialExpectation.MonsterAwake)
                return false;
            var monster = _home.ActiveMonster;
            var world = AppRoot.Instance?.World;
            return monster != null && world != null && (world.IsMonsterRecoveringFromFaint(monster) ||
                world.Progress.GetMonsterHp(monster) >= world.Progress.GetMonsterStats(monster).MaxHp);
        }

        private bool Met(TutorialBeat beat, bool startedSleeping)
        {
            if (beat.ExpectContext != TutorialContext.Any && CurrentContext() != beat.ExpectContext) return false;
            switch (beat.Expect)
            {
                case TutorialExpectation.MonsterSleepChanged: return _home.IsActiveMonsterSleeping != startedSleeping;
                case TutorialExpectation.MonsterAwake: return !_home.IsActiveMonsterSleeping;
                case TutorialExpectation.NavigationStarted: return _finishedByNavigation;
                default: return true;
            }
        }

        private void OnNavigationStarted(string path)
        {
            // Only a real transition toward the world counts (never Title). Persist now: this scene is about to unload.
            if (!_awaitingNavigation || _progress == null || path != JourneyStartup.WorldScene) return;
            _awaitingNavigation = false;
            _finishedByNavigation = true;
            _progress.CompleteStep();
            _progress.Complete();
            AevarethUiRuntime.PlayCue("sfx_tutorial_complete");
            if (_arrow != null) _arrow.Hide();
        }

        // -------- State --------

        private TutorialContext CurrentContext()
        {
            if (_home != null && _home.IsRewardsOpen) return TutorialContext.Rewards;
            if (_commerce != null && _commerce.IsOpen)
            {
                if (_commerce.IsDrawOpen)
                    return _commerce.IsDrawResultOpen ? TutorialContext.Other :
                        _commerce.IsDrawDetailsOpen ? TutorialContext.DrawDetails : TutorialContext.Draw;
                bool detail = _commerce.InventoryView != null && _commerce.InventoryView.IsDetailOpen;
                switch (_commerce.PageName)
                {
                    case "Inventory": return detail ? TutorialContext.InventoryDetail : TutorialContext.Inventory;
                    case "Shop": return detail ? TutorialContext.ShopDetail : TutorialContext.Shop;
                    default: return TutorialContext.Other;
                }
            }
            if (_codex != null && _codex.IsOpen) return _codex.IsDetailOpen ? TutorialContext.CodexDetail : TutorialContext.Codex;
            return _home != null && _home.IsCollectionOpen ? TutorialContext.Other : TutorialContext.Home;
        }

        private bool IsStable() =>
            !GildedLoadingScreen.IsVisible && _home != null && !_home.IsNavigating &&
            _dialogue != null && _dialogue.IsAvailable && (_skipDialog == null || !_skipDialog.IsOpen);

        private IEnumerator WaitUntilStable(TutorialContext required)
        {
            while (!_aborted && (!IsStable() || required != TutorialContext.Any && CurrentContext() != required))
                yield return new WaitForSecondsRealtime(PollSeconds);
        }

        private void HideArrow()
        {
            Unwatch();
            if (_arrow != null) _arrow.Hide();
        }

        private void Watch(Button button)
        {
            if (_watched == button) return;
            Unwatch();
            _watched = button;
            if (button != null) button.onClick.AddListener(OnTargetClicked);
        }

        private void Unwatch()
        {
            if (_watched != null) _watched.onClick.RemoveListener(OnTargetClicked);
            _watched = null;
        }

        private void OnTargetClicked() => _clicked = true;

        private string PlayerName()
        {
            var root = AppRoot.Instance;
            return root != null && !string.IsNullOrEmpty(root.SavedProfile.CharacterName) ? root.SavedProfile.CharacterName : "Wayfarer";
        }

        private string StarterName()
        {
            var monster = _home != null ? _home.ActiveMonster : null;
            return monster != null && !string.IsNullOrWhiteSpace(monster.DisplayName) ? monster.DisplayName : "your companion";
        }

        // -------- Dynamic rows --------

        private Button ResolveCodexEntry()
        {
            if (_codex == null || !_codex.IsOpen || _codex.IsDetailOpen) return null;
            string wanted = _home != null && _home.ActiveMonster != null ? "CodexEntry_" + _home.ActiveMonster.Id : null;
            _codex.GetComponentsInChildren(false, _cards);
            // Prefer the companion's own entry; otherwise the first entry that is actually on screen in the list.
            Button first = null;
            foreach (var card in _cards)
            {
                if (card == null || !card.gameObject.activeInHierarchy || card.Button == null ||
                    !TutorialTargetRegistry.IsOnScreen((RectTransform)card.transform)) continue;
                if (wanted != null && card.name == wanted) return card.Button;
                if (first == null) first = card.Button;
            }
            return first;
        }

        private Button ResolveRow(string prefix, string contains)
        {
            if (_commerce == null || !_commerce.IsOpen) return null;
            var view = _commerce.InventoryView;
            var scroll = view != null ? view.ListScroll : null;
            if (scroll == null || scroll.content == null) return null;
            foreach (Transform row in scroll.content)
            {
                if (!row.gameObject.activeSelf || !row.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (contains != null && row.name.IndexOf(contains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (row is RectTransform rect && TutorialTargetRegistry.IsOnScreen(rect)) return row.GetComponent<Button>();
            }
            return null;
        }
    }
}
